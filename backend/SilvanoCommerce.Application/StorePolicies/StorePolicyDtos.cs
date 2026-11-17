using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.StorePolicies;

/// <summary>A published policy. <c>Kind</c> is its URL name: "privacy", "returns" or "terms".</summary>
public record StorePolicyDto(string Kind, string Title, string Body, DateTime UpdatedAt);

/// <summary>A published policy without its text, for the footer and checkout links.</summary>
public record StorePolicySummary(string Kind, string Title, DateTime UpdatedAt);

public record SaveStorePolicyRequest(string? Body);

public record StorePolicyTemplate(string Kind, string Title, string Body);

/// <summary>The URL names and titles of the policy kinds.</summary>
public static class StorePolicyKinds
{
    public static readonly IReadOnlyList<StorePolicyKind> All = [StorePolicyKind.Privacy, StorePolicyKind.Returns, StorePolicyKind.Terms];

    public static string Slug(StorePolicyKind kind) => kind.ToString().ToLowerInvariant();

    public static string Title(StorePolicyKind kind) => kind switch
    {
        StorePolicyKind.Privacy => "Privacy policy",
        StorePolicyKind.Returns => "Returns and refunds",
        StorePolicyKind.Terms => "Terms and conditions",
        _ => kind.ToString(),
    };

    /// <summary>"privacy" → Privacy. Only the three URL names are accepted (not "0", not "Privacy ").</summary>
    public static bool TryParse(string? slug, out StorePolicyKind kind)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(Slug(candidate), slug, StringComparison.OrdinalIgnoreCase))
            {
                kind = candidate;
                return true;
            }
        }
        kind = default;
        return false;
    }
}
