using SilvanoCommerce.Application.Abstractions;

namespace SilvanoCommerce.Infrastructure.Tenancy
{
    public class TenantContext : ITenantContext
    {
        public Guid? StoreId { get; private set; }

        public void SetStore(Guid storeId)
        {
            // Switching stores mid-request would mean data from two stores flowing through one unit
            // of work - always a bug, so refuse it rather than silently allow it.
            if (StoreId is not null && StoreId != storeId)
            {
                throw new InvalidOperationException("The store for this request has already been set to a different store.");
            }
            StoreId = storeId;
        }
    }
}
