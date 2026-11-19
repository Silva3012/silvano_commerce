using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Settings
{
    public class StoreSettingsService(IAppDbContext dbContext)
    {
        // Returned whenever no settings row exists, so every fresh environment (staging, production,
        // a new customer) starts out business-agnostic with no seeding step.
        public static readonly StoreSettingsDto Defaults = new(
            StoreName: "Silvano Commerce",
            HeroEyebrow: "Welcome",
            HeroHeadline: "Find what you're looking for.",
            HeroSubtext: "Browse the catalogue, or describe what you need and we'll help you find it.",
            SearchPlaceholder: "Describe what you're looking for…",
            BusinessDescription: "an online store",
            HomepageSections: HomepageSections.Default,
            SpotlightProductId: null,
            HeroProductId: null,
            Contact: StoreContactDetails.Empty,
            DropsLabel: HomepageSections.DefaultDropsLabel,
            Fulfilment: StoreFulfilmentSettings.Default);

        public async Task<StoreSettingsDto> GetAsync(CancellationToken cancellationToken = default)
        {
            var settings = await dbContext.StoreSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            return settings is null ? Defaults : ToDto(settings);
        }

        public async Task<StoreSettingsDto> UpdateAsync(UpdateStoreSettingsRequest request, CancellationToken cancellationToken = default)
        {
            Validate(request);

            var settings = await dbContext.StoreSettings.FirstOrDefaultAsync(cancellationToken);
            if (settings is null)
            {
                settings = new StoreSettings { Id = Guid.NewGuid() };
                dbContext.StoreSettings.Add(settings);
            }

            settings.StoreName = request.StoreName.Trim();
            settings.HeroEyebrow = request.HeroEyebrow.Trim();
            settings.HeroHeadline = request.HeroHeadline.Trim();
            settings.HeroSubtext = request.HeroSubtext.Trim();
            settings.SearchPlaceholder = request.SearchPlaceholder.Trim();
            settings.BusinessDescription = request.BusinessDescription.Trim();
            settings.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
            return ToDto(settings);
        }

        /// <summary>Saves the homepage layout only; the text settings are left as they are.</summary>
        public async Task<StoreSettingsDto> UpdateHomepageAsync(UpdateHomepageRequest request, CancellationToken cancellationToken = default)
        {
            var sections = (request.HomepageSections ?? []).Select(s => s?.Trim().ToLowerInvariant() ?? string.Empty).ToList();
            if (sections.Count == 0)
                throw new ValidationException("Choose at least one homepage section.");
            var unknown = sections.FirstOrDefault(s => !HomepageSections.All.Contains(s));
            if (unknown is not null)
                throw new ValidationException($"'{unknown}' is not a homepage section.");
            if (sections.Distinct().Count() != sections.Count)
                throw new ValidationException("Each homepage section can only appear once.");

            // The products query filter keeps this to the current store, so another store's product can't be used.
            if (request.SpotlightProductId is { } productId
                && !await dbContext.Products.AnyAsync(p => p.Id == productId, cancellationToken))
                throw new ValidationException("The spotlight product was not found.");
            if (request.HeroProductId is { } heroId
                && !await dbContext.Products.AnyAsync(p => p.Id == heroId, cancellationToken))
                throw new ValidationException("The hero image product was not found.");

            // Spaces tidied; blank (or the default spelled out) goes back to the default, so it follows any future change.
            var dropsLabel = string.Join(' ', (request.DropsLabel ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (dropsLabel.Length > HomepageSections.MaxDropsLabelLength)
                throw new ValidationException($"The name for drops can be at most {HomepageSections.MaxDropsLabelLength} characters.");

            var settings = await dbContext.StoreSettings.FirstOrDefaultAsync(cancellationToken);
            if (settings is null)
            {
                settings = NewSettingsFromDefaults();
                dbContext.StoreSettings.Add(settings);
            }

            settings.HomepageSections = sections;
            settings.SpotlightProductId = request.SpotlightProductId;
            settings.HeroProductId = request.HeroProductId;
            settings.DropsLabel = dropsLabel.Length == 0 || dropsLabel == HomepageSections.DefaultDropsLabel ? null : dropsLabel;
            settings.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
            return ToDto(settings);
        }

        /// <summary>Saves the contact details shown in the storefront footer, replacing all of them; the rest is left as it is.</summary>
        public async Task<StoreSettingsDto> UpdateContactAsync(StoreContactDetails request, CancellationToken cancellationToken = default)
        {
            var contact = StoreContactRules.Normalise(request);

            var settings = await dbContext.StoreSettings.FirstOrDefaultAsync(cancellationToken);
            if (settings is null)
            {
                settings = NewSettingsFromDefaults();
                dbContext.StoreSettings.Add(settings);
            }

            settings.ContactEmail = contact.Email;
            settings.ContactPhone = contact.Phone;
            settings.WhatsAppNumber = contact.WhatsApp;
            settings.Address = contact.Address;
            settings.InstagramUrl = contact.InstagramUrl;
            settings.FacebookUrl = contact.FacebookUrl;
            settings.TikTokUrl = contact.TikTokUrl;
            settings.YouTubeUrl = contact.YouTubeUrl;
            settings.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
            return ToDto(settings);
        }

        /// <summary>Saves how shoppers can get their orders (collection, delivery, what each says); the rest is left as it is.</summary>
        public async Task<StoreSettingsDto> UpdateFulfilmentAsync(StoreFulfilmentSettings request, CancellationToken cancellationToken = default)
        {
            var fulfilment = request.Normalised();

            var settings = await dbContext.StoreSettings.FirstOrDefaultAsync(cancellationToken);
            if (settings is null)
            {
                settings = NewSettingsFromDefaults();
                dbContext.StoreSettings.Add(settings);
            }

            settings.OffersCollection = fulfilment.OffersCollection;
            settings.OffersDelivery = fulfilment.OffersDelivery;
            settings.CollectionDetails = fulfilment.CollectionDetails;
            settings.DeliveryDetails = fulfilment.DeliveryDetails;
            settings.UpdatedAt = DateTime.UtcNow;

            await dbContext.SaveChangesAsync(cancellationToken);
            return ToDto(settings);
        }

        /// <summary>A settings row with the default text, for when a store saves its layout or contact details first.</summary>
        private static StoreSettings NewSettingsFromDefaults() => new()
        {
            Id = Guid.NewGuid(),
            StoreName = Defaults.StoreName,
            HeroEyebrow = Defaults.HeroEyebrow,
            HeroHeadline = Defaults.HeroHeadline,
            HeroSubtext = Defaults.HeroSubtext,
            SearchPlaceholder = Defaults.SearchPlaceholder,
            BusinessDescription = Defaults.BusinessDescription,
        };

        private static void Validate(UpdateStoreSettingsRequest request)
        {
            Require(request.StoreName, nameof(request.StoreName), 100);
            Require(request.HeroEyebrow, nameof(request.HeroEyebrow), 100);
            Require(request.HeroHeadline, nameof(request.HeroHeadline), 200);
            Require(request.HeroSubtext, nameof(request.HeroSubtext), 500);
            Require(request.SearchPlaceholder, nameof(request.SearchPlaceholder), 200);
            Require(request.BusinessDescription, nameof(request.BusinessDescription), 500);
        }

        private static void Require(string? value, string field, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ValidationException($"{field} is required.");
            if (value.Trim().Length > maxLength)
                throw new ValidationException($"{field} must be {maxLength} characters or fewer.");
        }

        private static StoreSettingsDto ToDto(StoreSettings s) => new(
            s.StoreName, s.HeroEyebrow, s.HeroHeadline, s.HeroSubtext, s.SearchPlaceholder, s.BusinessDescription,
            s.HomepageSections is { Count: > 0 } sections ? sections : HomepageSections.Default,
            s.SpotlightProductId,
            s.HeroProductId,
            new StoreContactDetails(
                s.ContactEmail, s.ContactPhone, s.WhatsAppNumber, s.Address,
                s.InstagramUrl, s.FacebookUrl, s.TikTokUrl, s.YouTubeUrl),
            s.DropsLabel ?? HomepageSections.DefaultDropsLabel,
            new StoreFulfilmentSettings(s.OffersCollection, s.OffersDelivery, s.CollectionDetails, s.DeliveryDetails));
    }
}
