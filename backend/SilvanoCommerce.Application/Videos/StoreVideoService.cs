using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Domain.Entities;

namespace SilvanoCommerce.Application.Videos
{
    /// <summary>
    /// The YouTube videos a store shows on its storefront. Every query goes through the store filter, so a store only
    /// ever sees and changes its own videos.
    /// </summary>
    public class StoreVideoService(IAppDbContext dbContext)
    {
        public const int MaxTitleLength = 200;

        public async Task<List<StoreVideoDto>> GetVideosAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
        {
            var videos = await dbContext.StoreVideos.AsNoTracking()
                .Where(v => includeInactive || v.IsActive)
                .OrderBy(v => v.DisplayOrder).ThenBy(v => v.CreatedAt)
                .ToListAsync(cancellationToken);
            return videos.Select(ToDto).ToList();
        }

        public async Task<StoreVideoDto> CreateAsync(SaveStoreVideoRequest request, CancellationToken cancellationToken = default)
        {
            var (title, videoId) = Validate(request);

            // New videos go last.
            var last = await dbContext.StoreVideos.MaxAsync(v => (int?)v.DisplayOrder, cancellationToken);
            var video = new StoreVideo
            {
                Id = Guid.NewGuid(),
                Title = title,
                YouTubeVideoId = videoId,
                DisplayOrder = (last ?? -1) + 1,
            };
            dbContext.StoreVideos.Add(video);
            await dbContext.SaveChangesAsync(cancellationToken);
            return ToDto(video);
        }

        public async Task<StoreVideoDto> UpdateAsync(Guid id, SaveStoreVideoRequest request, CancellationToken cancellationToken = default)
        {
            var video = await FindAsync(id, cancellationToken);
            var (title, videoId) = Validate(request);

            video.Title = title;
            video.YouTubeVideoId = videoId;
            video.UpdatedAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            return ToDto(video);
        }

        public Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default) => SetActiveAsync(id, false, cancellationToken);

        public Task ReactivateAsync(Guid id, CancellationToken cancellationToken = default) => SetActiveAsync(id, true, cancellationToken);

        /// <summary>
        /// Removes the video for good. Unlike products, nothing (orders, history) refers to a video, so there's no
        /// reason to keep it; deactivating is there for hiding one temporarily.
        /// </summary>
        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var video = await FindAsync(id, cancellationToken);
            dbContext.StoreVideos.Remove(video);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        /// <summary>Puts the store's videos in the given order. The list must name every one of the store's videos exactly once.</summary>
        public async Task<List<StoreVideoDto>> ReorderAsync(ReorderStoreVideosRequest request, CancellationToken cancellationToken = default)
        {
            var ids = request.VideoIds ?? [];
            var videos = await dbContext.StoreVideos.ToListAsync(cancellationToken);

            if (ids.Count != videos.Count || ids.Distinct().Count() != ids.Count || !videos.All(v => ids.Contains(v.Id)))
                throw new ValidationException("The new order must list each of the store's videos exactly once.");

            var now = DateTime.UtcNow;
            foreach (var video in videos)
            {
                video.DisplayOrder = ids.IndexOf(video.Id);
                video.UpdatedAt = now;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
            return videos.OrderBy(v => v.DisplayOrder).Select(ToDto).ToList();
        }

        private async Task SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
        {
            var video = await FindAsync(id, cancellationToken);
            video.IsActive = isActive;
            video.UpdatedAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        private async Task<StoreVideo> FindAsync(Guid id, CancellationToken cancellationToken) =>
            await dbContext.StoreVideos.FirstOrDefaultAsync(v => v.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"Video '{id}' was not found.");

        private static (string Title, string VideoId) Validate(SaveStoreVideoRequest request)
        {
            var title = request.Title?.Trim() ?? string.Empty;
            if (title.Length == 0)
                throw new ValidationException("Title is required.");
            if (title.Length > MaxTitleLength)
                throw new ValidationException($"Title must be {MaxTitleLength} characters or fewer.");

            if (!YouTubeVideoUrl.TryParse(request.Url, out var videoId))
                throw new ValidationException(
                    "That isn't a YouTube video link. Paste a link like https://www.youtube.com/watch?v=… or https://youtu.be/….");

            return (title, videoId);
        }

        private static StoreVideoDto ToDto(StoreVideo v) =>
            new(v.Id, v.Title, v.YouTubeVideoId, YouTubeVideoUrl.WatchUrl(v.YouTubeVideoId), v.DisplayOrder, v.IsActive);
    }
}
