using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;

namespace SilvanoCommerce.Application.Stores
{
    public class StoreService(IAppDbContext dbContext)
    {
        // Stores themselves aren't store-owned, so this lookup isn't tenant-filtered - it's how a
        // request finds out which store it's for in the first place.
        public async Task<StoreDto?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
        {
            var normalised = slug.Trim().ToLowerInvariant();
            return await dbContext.Stores
                .Where(s => s.Slug == normalised)
                .Select(s => new StoreDto(s.Id, s.Slug, s.Name, s.Status.ToString()))
                .SingleOrDefaultAsync(cancellationToken);
        }
    }
}
