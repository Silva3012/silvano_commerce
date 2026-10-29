namespace SilvanoCommerce.Application.Images;

public interface IImageStorage
{
    Task<string> UploadAsync(Guid productId, Stream content, string contentType, string fileName, CancellationToken cancellationToken);

    Task DeleteAsync(string imageUrl, CancellationToken cancellationToken);
}
