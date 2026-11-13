using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using SilvanoCommerce.Application.Videos;
using Xunit;

namespace SilvanoCommerce.Application.Tests.Videos
{
    public class StoreVideoServiceTests
    {
        private static TestDbContext CreateContext() =>
            new(new DbContextOptionsBuilder<TestDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options);

        private static SaveStoreVideoRequest Request(string title, string id) => new(title, $"https://youtu.be/{id}");

        [Fact]
        public async Task CreateAsync_StoresOnlyTheVideoId_AndAppendsLast()
        {
            var dbContext = CreateContext();
            var sut = new StoreVideoService(dbContext);

            var first = await sut.CreateAsync(new SaveStoreVideoRequest("  Summer mix  ", "https://www.youtube.com/watch?v=aaaaaaaaaaa&t=5s"));
            var second = await sut.CreateAsync(Request("Live set", "bbbbbbbbbbb"));

            Assert.Equal("Summer mix", first.Title);
            Assert.Equal("aaaaaaaaaaa", first.VideoId);
            Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa", first.Url);
            Assert.True(first.IsActive);
            Assert.Equal(0, first.DisplayOrder);
            Assert.Equal(1, second.DisplayOrder);
            Assert.Equal("aaaaaaaaaaa", (await dbContext.StoreVideos.SingleAsync(v => v.Id == first.Id)).YouTubeVideoId);
        }

        [Theory]
        [InlineData("https://vimeo.com/123")]
        [InlineData("<iframe src=\"https://www.youtube.com/embed/aaaaaaaaaaa\"></iframe>")]
        [InlineData("")]
        public async Task CreateAsync_InvalidUrl_IsRejected_AndNothingIsSaved(string url)
        {
            var dbContext = CreateContext();
            var sut = new StoreVideoService(dbContext);

            var ex = await Assert.ThrowsAsync<ValidationException>(() => sut.CreateAsync(new SaveStoreVideoRequest("Mix", url)));

            Assert.Contains("YouTube", ex.Message);
            Assert.Equal(0, await dbContext.StoreVideos.CountAsync());
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task CreateAsync_BlankTitle_IsRejected(string title)
        {
            var sut = new StoreVideoService(CreateContext());

            await Assert.ThrowsAsync<ValidationException>(() => sut.CreateAsync(Request(title, "aaaaaaaaaaa")));
        }

        [Fact]
        public async Task CreateAsync_TitleTooLong_IsRejected()
        {
            var sut = new StoreVideoService(CreateContext());

            await Assert.ThrowsAsync<ValidationException>(() =>
                sut.CreateAsync(Request(new string('x', StoreVideoService.MaxTitleLength + 1), "aaaaaaaaaaa")));
        }

        [Fact]
        public async Task GetVideosAsync_ReturnsActiveVideosInDisplayOrder_UnlessInactiveAreRequested()
        {
            var sut = new StoreVideoService(CreateContext());
            var a = await sut.CreateAsync(Request("A", "aaaaaaaaaaa"));
            var b = await sut.CreateAsync(Request("B", "bbbbbbbbbbb"));
            var c = await sut.CreateAsync(Request("C", "ccccccccccc"));
            await sut.ReorderAsync(new ReorderStoreVideosRequest([c.Id, a.Id, b.Id]));
            await sut.DeactivateAsync(a.Id);

            var publicList = await sut.GetVideosAsync();
            var adminList = await sut.GetVideosAsync(includeInactive: true);

            Assert.Equal(["C", "B"], publicList.Select(v => v.Title));
            Assert.Equal(["C", "A", "B"], adminList.Select(v => v.Title));
            Assert.False(adminList.Single(v => v.Id == a.Id).IsActive);
        }

        [Fact]
        public async Task UpdateAsync_ChangesTitleAndVideo_KeepsOrderAndState()
        {
            var sut = new StoreVideoService(CreateContext());
            await sut.CreateAsync(Request("First", "aaaaaaaaaaa"));
            var video = await sut.CreateAsync(Request("Old title", "bbbbbbbbbbb"));

            var updated = await sut.UpdateAsync(video.Id, new SaveStoreVideoRequest("New title", "https://www.youtube.com/shorts/ccccccccccc"));

            Assert.Equal("New title", updated.Title);
            Assert.Equal("ccccccccccc", updated.VideoId);
            Assert.Equal(1, updated.DisplayOrder);
            Assert.True(updated.IsActive);
        }

        [Fact]
        public async Task UpdateAsync_InvalidUrl_IsRejected_AndTheVideoIsUnchanged()
        {
            var sut = new StoreVideoService(CreateContext());
            var video = await sut.CreateAsync(Request("Mix", "aaaaaaaaaaa"));

            await Assert.ThrowsAsync<ValidationException>(() =>
                sut.UpdateAsync(video.Id, new SaveStoreVideoRequest("Mix 2", "https://example.com/video")));

            var stored = (await sut.GetVideosAsync()).Single();
            Assert.Equal("Mix", stored.Title);
            Assert.Equal("aaaaaaaaaaa", stored.VideoId);
        }

        [Fact]
        public async Task DeactivateAndReactivate_ToggleVisibility()
        {
            var sut = new StoreVideoService(CreateContext());
            var video = await sut.CreateAsync(Request("Mix", "aaaaaaaaaaa"));

            await sut.DeactivateAsync(video.Id);
            Assert.Empty(await sut.GetVideosAsync());

            await sut.ReactivateAsync(video.Id);
            Assert.Single(await sut.GetVideosAsync());
        }

        [Fact]
        public async Task DeleteAsync_RemovesTheVideo()
        {
            var dbContext = CreateContext();
            var sut = new StoreVideoService(dbContext);
            var keep = await sut.CreateAsync(Request("Keep", "aaaaaaaaaaa"));
            var remove = await sut.CreateAsync(Request("Remove", "bbbbbbbbbbb"));

            await sut.DeleteAsync(remove.Id);

            Assert.Equal([keep.Id], await dbContext.StoreVideos.Select(v => v.Id).ToListAsync());
        }

        [Fact]
        public async Task ReorderAsync_RenumbersInTheGivenOrder()
        {
            var sut = new StoreVideoService(CreateContext());
            var a = await sut.CreateAsync(Request("A", "aaaaaaaaaaa"));
            var b = await sut.CreateAsync(Request("B", "bbbbbbbbbbb"));
            var c = await sut.CreateAsync(Request("C", "ccccccccccc"));

            var result = await sut.ReorderAsync(new ReorderStoreVideosRequest([b.Id, c.Id, a.Id]));

            Assert.Equal(["B", "C", "A"], result.Select(v => v.Title));
            Assert.Equal([0, 1, 2], result.Select(v => v.DisplayOrder));
            Assert.Equal(["B", "C", "A"], (await sut.GetVideosAsync()).Select(v => v.Title));
        }

        public static IEnumerable<object?[]> BadOrders()
        {
            yield return [null];
            yield return [new List<int> { 0, 1 }];        // one missing
            yield return [new List<int> { 0, 1, 2, -1 }]; // an id that isn't one of the store's videos
            yield return [new List<int> { 0, 1, 1 }];     // a duplicate, one missing
        }

        [Theory]
        [MemberData(nameof(BadOrders))]
        public async Task ReorderAsync_ListThatIsntExactlyTheStoresVideos_IsRejected_AndOrderIsUnchanged(List<int>? positions)
        {
            var sut = new StoreVideoService(CreateContext());
            var videos = new[]
            {
                await sut.CreateAsync(Request("A", "aaaaaaaaaaa")),
                await sut.CreateAsync(Request("B", "bbbbbbbbbbb")),
                await sut.CreateAsync(Request("C", "ccccccccccc")),
            };
            var ids = positions?.Select(i => i < 0 ? Guid.NewGuid() : videos[i].Id).ToList();

            await Assert.ThrowsAsync<ValidationException>(() => sut.ReorderAsync(new ReorderStoreVideosRequest(ids)));

            Assert.Equal(["A", "B", "C"], (await sut.GetVideosAsync()).Select(v => v.Title));
        }

        [Fact]
        public async Task UnknownVideo_IsNotFound_ForEveryChange()
        {
            var sut = new StoreVideoService(CreateContext());
            var id = Guid.NewGuid();

            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.UpdateAsync(id, Request("Mix", "aaaaaaaaaaa")));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.DeactivateAsync(id));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.ReactivateAsync(id));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => sut.DeleteAsync(id));
        }
    }
}
