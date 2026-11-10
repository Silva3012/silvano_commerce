using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using SilvanoCommerce.Application.Images;

namespace SilvanoCommerce.Infrastructure.Storage;

public class AzureBlobImageStorage : IImageStorage
{
    /// <summary>
    /// Every upload gets a new, unique blob name, and replacing a product's photo creates a new URL, so a
    /// given URL's content never changes: browsers (and the Next.js image optimizer) can keep it for a year
    /// without checking back.
    /// </summary>
    public const string CacheControl = "public, max-age=31536000, immutable";

    private readonly BlobContainerClient _containerClient;
    private readonly string? _publicBaseUrl;

    public AzureBlobImageStorage(IOptions<ImageStorageOptions> options)
    {
        var serviceClient = new BlobServiceClient(options.Value.ConnectionString);
        _containerClient = serviceClient.GetBlobContainerClient(options.Value.ContainerName);
        _publicBaseUrl = options.Value.PublicBaseUrl;
    }

    public async Task<string> UploadAsync(Guid productId, Stream content, string contentType, string fileName, CancellationToken cancellationToken)
    {
        await _containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: cancellationToken);

        var extension = Path.GetExtension(fileName);
        var blobName = $"{productId}/{Guid.NewGuid()}{extension}";
        var blobClient = _containerClient.GetBlobClient(blobName);

        await blobClient.UploadAsync(
            content,
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType, CacheControl = CacheControl } },
            cancellationToken);

        return string.IsNullOrWhiteSpace(_publicBaseUrl)
            ? blobClient.Uri.ToString()
            : $"{_publicBaseUrl.TrimEnd('/')}/{_containerClient.Name}/{blobName}";
    }

    public async Task DeleteAsync(string imageUrl, CancellationToken cancellationToken)
    {
        var blobName = GetBlobNameFromUrl(imageUrl);
        if (blobName is null)
        {
            return;
        }

        await _containerClient.GetBlobClient(blobName).DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    private string? GetBlobNameFromUrl(string imageUrl)
    {
        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var containerPrefix = $"/{_containerClient.Name}/";
        var index = uri.AbsolutePath.IndexOf(containerPrefix, StringComparison.OrdinalIgnoreCase);
        return index < 0 ? null : uri.AbsolutePath[(index + containerPrefix.Length)..];
    }
}
