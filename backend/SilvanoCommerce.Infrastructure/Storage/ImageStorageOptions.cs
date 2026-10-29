namespace SilvanoCommerce.Infrastructure.Storage;

public class ImageStorageOptions
{
    public const string SectionName = "Storage";

    public string ConnectionString { get; set; } = string.Empty;
    public string ContainerName { get; set; } = "product-images";

    /// <summary>
    /// Overrides the host used in URLs returned to API clients (e.g. "http://localhost:10000/devstoreaccount1"
    /// for local Docker, where the Blob SDK itself must reach Azurite via the "azurite" service name, but a
    /// browser outside the Docker network needs the host-mapped port instead). Leave empty to use the Blob
    /// SDK's own resolved URI directly - correct in every real Azure environment, where the Storage Account's
    /// blob endpoint is already a single publicly-resolvable hostname.
    /// </summary>
    public string? PublicBaseUrl { get; set; }
}
