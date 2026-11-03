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
            BusinessDescription: "an online store");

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
            s.StoreName, s.HeroEyebrow, s.HeroHeadline, s.HeroSubtext, s.SearchPlaceholder, s.BusinessDescription);
    }
}
