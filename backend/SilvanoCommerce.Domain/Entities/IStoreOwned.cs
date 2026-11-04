namespace SilvanoCommerce.Domain.Entities
{
    /// <summary>Marks an entity as belonging to a single <see cref="Store"/>; isolation is enforced centrally by the DbContext.</summary>
    public interface IStoreOwned
    {
        Guid StoreId { get; set; }
    }
}
