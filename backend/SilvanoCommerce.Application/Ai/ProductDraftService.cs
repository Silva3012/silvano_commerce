using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Ai.Prompts;
using SilvanoCommerce.Application.Settings;

namespace SilvanoCommerce.Application.Ai;

/// <summary>
/// The AI listing assistant (AI-004): drafts a product from the owner's notes and/or a photo. The model only suggests;
/// this service decides. A category must be one of the store's own (else it becomes a suggestion, matched to an
/// existing one when it's nearly the same); a price is kept only if the owner wrote it; there is never stock; SKUs
/// are made here; and claims a photo can't prove are removed unless the notes made them. Nothing is saved.
/// </summary>
public partial class ProductDraftService(IAppDbContext db, IAiProvider ai, StoreSettingsService storeSettings)
{
    public const int MaxNotesLength = 2000;
    public const int MaxImageBytes = 2 * 1024 * 1024;
    public const int MaxVariants = 20;
    private const int MaxNameLength = 200;
    private const int MaxDescriptionLength = 2000;
    private const int MaxAttributeLength = 50;
    private const int MaxSkuLength = 50;

    public static readonly IReadOnlySet<string> ImageTypes = new HashSet<string> { "image/jpeg", "image/png", "image/webp" };

    /// <summary>
    /// Claims a photo can't prove. A sentence with one of these is kept only when the notes say it too; the list is
    /// short on purpose, to catch the obvious cases (it can't catch every claim).
    /// </summary>
    public static readonly IReadOnlyList<string> UnprovableClaims =
    [
        "100%", "human hair", "virgin hair", "remy", "genuine", "real leather", "leather", "silk", "cotton", "wool",
        "cashmere", "linen", "organic", "handmade", "hand-made", "hand made", "made in", "authentic", "original",
        "brazilian", "peruvian", "malaysian", "sterling silver", "solid gold", "waterproof", "hypoallergenic",
    ];

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private record RawDraft(string? Name, string? Description, string? CategoryId, string? NewCategoryName, decimal? Price, List<RawVariant>? Variants);

    private record RawVariant(string? Colour, string? Texture, string? Size, string? Length);

    public async Task<ProductDraftDto> DraftAsync(ProductDraftRequest request, CancellationToken cancellationToken = default)
    {
        var notes = request.Notes?.Trim() ?? string.Empty;
        if (notes.Length == 0 && request.Image is null)
            throw new ValidationException("Add some notes about the product, a photo, or both.");
        if (notes.Length > MaxNotesLength)
            throw new ValidationException($"Notes can be at most {MaxNotesLength} characters.");
        if (request.Image is { } image)
        {
            if (!ImageTypes.Contains(image.MediaType))
                throw new ValidationException("The photo must be a JPEG, PNG or WebP image.");
            if (image.Data.Length == 0 || image.Data.Length > MaxImageBytes)
                throw new ValidationException("The photo must be under 2 MB.");
        }

        var categories = await db.Categories.AsNoTracking()
            .Where(c => c.IsActive == true)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name })
            .ToListAsync(cancellationToken);
        var variants = await db.ProductVariants.AsNoTracking()
            .Select(v => new { v.Sku, v.Colour, v.Texture, v.Size, v.Length })
            .ToListAsync(cancellationToken);
        var settings = await storeSettings.GetAsync(cancellationToken);

        var attributes = new
        {
            colours = Distinct(variants.Select(v => v.Colour)),
            textures = Distinct(variants.Select(v => v.Texture)),
            sizes = Distinct(variants.Select(v => v.Size)),
            lengths = Distinct(variants.Select(v => v.Length)),
        };
        var system = ProductDraftPrompt.Build(
            settings.BusinessDescription,
            JsonSerializer.Serialize(categories.Select(c => new { id = c.Id, name = c.Name })),
            JsonSerializer.Serialize(attributes));
        var userMessage = notes.Length > 0
            ? $"Owner's notes:\n{notes}"
            : "The owner gave no notes: draft from the photo alone, and leave the price null.";

        RawDraft? raw;
        try
        {
            var output = await ai.GenerateStructuredOutputAsync(system, userMessage, ProductDraftPrompt.JsonSchema, request.Image, cancellationToken);
            raw = JsonSerializer.Deserialize<RawDraft>(output, JsonOptions);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new AiProductDraftUnavailableException("The listing assistant is temporarily unavailable.");
        }
        if (raw is null || string.IsNullOrWhiteSpace(raw.Name))
            throw new AiProductDraftUnavailableException("The listing assistant returned an unexpected response.");

        var warnings = new List<string>();

        // Category: only one of the store's own. A made-up id is dropped; a suggested name that's nearly an existing
        // category becomes that category.
        Guid? categoryId = null;
        string? suggestedCategory = null;
        if (Guid.TryParse(raw.CategoryId, out var id) && categories.Any(c => c.Id == id))
        {
            categoryId = id;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(raw.CategoryId))
                warnings.Add("The suggested category isn't one of yours, so no category is chosen.");
            var name = Clip(Tidy(raw.NewCategoryName), 100);
            if (name is not null)
            {
                var match = categories.FirstOrDefault(c => NearlySame(c.Name, name));
                if (match is not null)
                {
                    categoryId = match.Id;
                    warnings.Add($"Used your existing category \"{match.Name}\" rather than a new \"{name}\".");
                }
                else
                {
                    suggestedCategory = name;
                }
            }
        }

        // Price: only one the owner wrote.
        decimal? price = null;
        if (raw.Price is { } suggested)
        {
            if (suggested >= 0 && AmountsIn(notes).Contains(decimal.Round(suggested, 2)))
                price = decimal.Round(suggested, 2);
            else
                warnings.Add("Price left out: it wasn't in your notes. Enter it yourself.");
        }

        // Claims: sentences with a claim the notes didn't make are removed.
        var description = Clip(RemoveUnprovenClaims(Tidy(raw.Description) ?? string.Empty, notes, warnings), MaxDescriptionLength) ?? string.Empty;

        var productName = Clip(Tidy(raw.Name), MaxNameLength)!;
        return new ProductDraftDto(
            productName,
            description,
            categoryId,
            suggestedCategory,
            price,
            BuildVariants(productName, raw.Variants, variants.Select(v => v.Sku), warnings),
            warnings);
    }

    /// <summary>Tidied, deduplicated variants (at most 20, at least one) with SKUs unique in the store and the draft.</summary>
    private static List<ProductDraftVariantDto> BuildVariants(string name, List<RawVariant>? suggested, IEnumerable<string> existingSkus, List<string> warnings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tidy = new List<RawVariant>();
        foreach (var v in suggested ?? [])
        {
            var variant = new RawVariant(Attr(v.Colour), Attr(v.Texture), Attr(v.Size), Attr(v.Length));
            if (seen.Add($"{variant.Colour}|{variant.Texture}|{variant.Size}|{variant.Length}")) tidy.Add(variant);
        }
        if (tidy.Count > MaxVariants)
        {
            warnings.Add($"Only the first {MaxVariants} variants were kept.");
            tidy = tidy.Take(MaxVariants).ToList();
        }
        if (tidy.Count == 0) tidy.Add(new RawVariant(null, null, null, null));

        var taken = new HashSet<string>(existingSkus, StringComparer.OrdinalIgnoreCase);
        var stem = SkuPart(string.Concat(Words(name).Take(3).Select(w => w[0]))) is { Length: > 0 } s ? s : "ITEM";
        return tidy.Select(v =>
        {
            var parts = new[] { stem, SkuPart(v.Colour, 3), SkuPart(v.Texture, 3), SkuPart(v.Size, 4), SkuPart(v.Length, 4) }
                .Where(p => !string.IsNullOrEmpty(p));
            var sku = Unique(Clip(string.Join('-', parts), MaxSkuLength - 3)!, taken);
            return new ProductDraftVariantDto(sku, v.Colour, v.Texture, v.Size, v.Length);
        }).ToList();
    }

    private static string Unique(string sku, HashSet<string> taken)
    {
        var candidate = sku;
        for (var n = 2; !taken.Add(candidate); n++) candidate = $"{sku}-{n}";
        return candidate;
    }

    private static string RemoveUnprovenClaims(string description, string notes, List<string> warnings)
    {
        var kept = new List<string>();
        foreach (var sentence in SentenceEnd().Split(description).Where(s => s.Trim().Length > 0))
        {
            var claim = UnprovableClaims.FirstOrDefault(c => Mentions(sentence, c) && !Mentions(notes, c));
            if (claim is null)
                kept.Add(sentence.Trim());
            else
                warnings.Add($"Removed a sentence claiming \"{claim}\", which your notes didn't say. Add it back only if it's true.");
        }
        return string.Join(' ', kept);
    }

    private static bool Mentions(string text, string claim) =>
        Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(claim)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase);

    /// <summary>Every amount written in the notes: "R450", "450", "R 1 299.00", "1,299", "450,50".</summary>
    public static HashSet<decimal> AmountsIn(string notes)
    {
        var amounts = new HashSet<decimal>();
        foreach (Match m in Amount().Matches(notes))
        {
            var text = m.Value.Replace(" ", "").Replace(" ", "");
            // "1,299" is thousands; "450,50" is decimal comma.
            text = Regex.IsMatch(text, @",\d{2}$") && !text.Contains('.') ? text.Replace(',', '.') : text.Replace(",", "");
            if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
                amounts.Add(decimal.Round(value, 2));
        }
        return amounts;
    }

    /// <summary>Same category name give or take case, spacing, a plural and one or two typing slips.</summary>
    public static bool NearlySame(string a, string b)
    {
        string Key(string s) => Singular(new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()));
        var (x, y) = (Key(a), Key(b));
        if (x == y) return true;
        return Math.Min(x.Length, y.Length) >= 5 && Distance(x, y) <= 2;
    }

    private static string Singular(string s) =>
        s.EndsWith("ies") && s.Length > 4 ? s[..^3] + "y"
        : s.EndsWith("es") && s.Length > 4 && (s.EndsWith("sses") || s.EndsWith("shes") || s.EndsWith("ches") || s.EndsWith("xes")) ? s[..^2]
        : s.EndsWith('s') && !s.EndsWith("ss") && s.Length > 3 ? s[..^1]
        : s;

    private static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }

    private static List<string> Distinct(IEnumerable<string?> values) =>
        values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v).Take(50).ToList();

    private static string? Attr(string? value) => Clip(Tidy(value), MaxAttributeLength);

    private static string? Tidy(string? value)
    {
        var tidy = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return tidy.Length == 0 ? null : tidy;
    }

    private static string? Clip(string? value, int max) => value is null ? null : value.Length <= max ? value : value[..max].TrimEnd();

    private static IEnumerable<string> Words(string text) =>
        Regex.Split(text, @"[^\p{L}\p{N}]+").Where(w => w.Length > 0);

    /// <summary>Letters and digits only, upper case, cut to <paramref name="max"/>.</summary>
    private static string SkuPart(string? value, int max = 10)
    {
        if (value is null) return string.Empty;
        var clean = new string(value.ToUpperInvariant().Where(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9').ToArray());
        return clean.Length <= max ? clean : clean[..max];
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\d{1,3}(?:[  ,]\d{3})+(?:\.\d{1,2})?|\d+(?:[.,]\d{1,2})?")]
    private static partial Regex Amount();
}
