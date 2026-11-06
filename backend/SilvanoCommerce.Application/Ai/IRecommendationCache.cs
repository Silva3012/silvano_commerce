namespace SilvanoCommerce.Application.Ai
{
    /// <summary>
    /// Remembers which products the AI recommended for a product, so a product page view doesn't have to
    /// call the AI every time. Only ids are kept: products are always re-loaded fresh, so a price change,
    /// stock change or deactivation shows up immediately. Implementations scope entries to the current store.
    /// </summary>
    public interface IRecommendationCache
    {
        bool TryGet(Guid productId, out IReadOnlyList<Guid> recommendedProductIds);

        void Set(Guid productId, IReadOnlyList<Guid> recommendedProductIds);
    }
}
