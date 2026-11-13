namespace SilvanoCommerce.Application.Videos;

/// <summary>A storefront video. <c>VideoId</c> is the validated YouTube id the frontend builds its embed from.</summary>
public record StoreVideoDto(
    Guid Id,
    string Title,
    string VideoId,
    string Url,
    int DisplayOrder,
    bool IsActive
);

public record SaveStoreVideoRequest(string Title, string Url);

public record ReorderStoreVideosRequest(List<Guid>? VideoIds);
