using Microsoft.Extensions.Caching.Memory;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Ai;

namespace SilvanoCommerce.Infrastructure.Ai
{
    /// <summary>
    /// In-process cache of recommended product ids, keyed by store and product, kept for an hour. Each API
    /// replica has its own copy, which only means a few extra AI calls after a scale-out.
    /// </summary>
    public class MemoryRecommendationCache(IMemoryCache cache, ITenantContext tenant) : IRecommendationCache
    {
        public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

        public bool TryGet(Guid productId, out IReadOnlyList<Guid> recommendedProductIds)
        {
            if (cache.TryGetValue(Key(productId), out IReadOnlyList<Guid>? ids) && ids is not null)
            {
                recommendedProductIds = ids;
                return true;
            }
            recommendedProductIds = [];
            return false;
        }

        public void Set(Guid productId, IReadOnlyList<Guid> recommendedProductIds) =>
            cache.Set(Key(productId), recommendedProductIds, Lifetime);

        private string Key(Guid productId)
        {
            var storeId = tenant.StoreId ?? throw new InvalidOperationException("No store is set for this request.");
            return $"recommendations:{storeId}:{productId}";
        }
    }
}
