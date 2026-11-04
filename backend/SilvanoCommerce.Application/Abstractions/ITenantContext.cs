namespace SilvanoCommerce.Application.Abstractions
{
    /// <summary>
    /// The store the current request (or background operation) is acting for. Set once per request by
    /// the API's tenant middleware; the DbContext uses it to filter every store-owned query and to
    /// stamp/guard every write. Unset means "no store" - reads match nothing and writes are refused.
    /// </summary>
    public interface ITenantContext
    {
        Guid? StoreId { get; }
        void SetStore(Guid storeId);
    }
}
