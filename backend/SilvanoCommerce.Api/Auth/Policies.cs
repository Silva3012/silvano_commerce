namespace SilvanoCommerce.Api.Auth
{
    public static class Policies
    {
        /// <summary>Anyone who works in the store: products, categories, inventory, orders, the AI assistant.</summary>
        public const string StoreAdmin = "StoreAdmin";

        /// <summary>The store's owner only: store settings and the team.</summary>
        public const string StoreOwner = "StoreOwner";

        /// <summary>A signed-in shopper: their own profile and order history.</summary>
        public const string Customer = "Customer";
    }
}
