using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Tenancy;
using Xunit;

namespace SilvanoCommerce.IntegrationTests
{
    /// <summary>
    /// The listing assistant over HTTP on real Postgres, with the AI faked: staff only, a multipart photo reaches the
    /// provider, the store's own categories ground the draft, nothing is saved, and the per-user rate limit applies.
    /// </summary>
    [Collection("Postgres")]
    public class ProductDraftTests(PostgresWebApplicationFactory factory)
    {
        private const string Password = "Draft-Store-Pass-123!";

        /// <summary>Answers with a draft naming the first category id it finds in the prompt, and keeps the photo it got.</summary>
        private class PhotoReadingProvider : IAiProvider
        {
            public AiImage? Image { get; private set; }

            public Task<string> GenerateStructuredOutputAsync(string systemPrompt, string userMessage, string jsonSchema, CancellationToken cancellationToken = default) =>
                GenerateStructuredOutputAsync(systemPrompt, userMessage, jsonSchema, null, cancellationToken);

            public Task<string> GenerateStructuredOutputAsync(string systemPrompt, string userMessage, string jsonSchema, AiImage? image, CancellationToken cancellationToken = default)
            {
                Image = image;
                var categoryId = System.Text.RegularExpressions.Regex.Match(systemPrompt, "\"id\":\"([0-9a-f-]{36})\"").Groups[1].Value;
                return Task.FromResult($$"""
                    {"name":"Beaded Sun Dress","description":"A light dress. Made of 100% silk.","categoryId":"{{categoryId}}",
                     "newCategoryName":null,"price":899,"variants":[{"colour":"Sand","texture":null,"size":"M","length":null}]}
                    """);
            }

            public Task<string> RunToolConversationAsync(string systemPrompt, string userMessage, List<AiToolDefinition> tools,
                Func<string, string, CancellationToken, Task<string>> executeToolAsync, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
        }

        private SilvanoCommerceDbContext Db(Guid storeId)
        {
            var tenant = new TenantContext();
            tenant.SetStore(storeId);
            return new SilvanoCommerceDbContext(
                new DbContextOptionsBuilder<SilvanoCommerceDbContext>().UseNpgsql(factory.ConnectionString).Options, tenant);
        }

        private static MultipartFormDataContent Form(string? notes, byte[]? photo = null, string type = "image/jpeg")
        {
            var form = new MultipartFormDataContent();
            if (notes is not null) form.Add(new StringContent(notes), "notes");
            if (photo is not null)
            {
                var file = new ByteArrayContent(photo);
                file.Headers.ContentType = new MediaTypeHeaderValue(type);
                form.Add(file, "image", "photo.jpg");
            }
            return form;
        }

        [Fact]
        public async Task StaffGetADraftFromNotesAndAPhoto_WithinTheirLimit_AndNothingIsSaved()
        {
            var storeId = Guid.NewGuid();
            var slug = $"draft-{storeId:N}"[..22];
            var staff = $"staff@{slug}.test";
            var categoryId = Guid.NewGuid();
            var hasher = new Pbkdf2PasswordHasher();
            await using (var db = Db(storeId))
            {
                db.Stores.Add(new Store { Id = storeId, Slug = slug, Name = "Draft Store", Status = StoreStatus.Active });
                db.Users.Add(new User { Id = Guid.NewGuid(), Email = staff, PasswordHash = hasher.Hash(Password), Role = UserRole.Staff });
                db.Customers.Add(new Customer { Id = Guid.NewGuid(), Name = "Buyer", Email = $"buyer@{slug}.test", PasswordHash = hasher.Hash(Password), EmailVerifiedAt = DateTime.UtcNow });
                db.Categories.Add(new Category { Id = categoryId, Name = "Dresses", IsActive = true });
                await db.SaveChangesAsync();
            }

            var ai = new PhotoReadingProvider();
            var app = factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("RateLimiting:ProductDraftsPerHour", "2");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IAiProvider>();
                    services.AddSingleton<IAiProvider>(ai);
                });
            });
            HttpClient Client(string? token = null)
            {
                var client = app.CreateClient();
                client.DefaultRequestHeaders.Remove("X-Store");
                client.DefaultRequestHeaders.Add("X-Store", slug);
                if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                return client;
            }
            async Task<string> TokenAsync(string email, string path)
            {
                var login = await (await Client().PostAsJsonAsync(path, new LoginRequest(email, Password))).Content.ReadFromJsonAsync<LoginResponse>();
                return login!.AccessToken;
            }

            // Only the store's own people.
            Assert.Equal(HttpStatusCode.Unauthorized, (await Client().PostAsync("/api/ai/product-draft", Form("A dress"))).StatusCode);
            var customer = Client(await TokenAsync($"buyer@{slug}.test", "/api/account/login"));
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsync("/api/ai/product-draft", Form("A dress"))).StatusCode);

            var staffClient = Client(await TokenAsync(staff, "/api/auth/login"));
            byte[] photo = [0xFF, 0xD8, 0xFF, 0xE0, 9, 8, 7, 6];

            // A wrong photo type is refused (and counts toward the limit, like any call).
            Assert.Equal(HttpStatusCode.BadRequest, (await staffClient.PostAsync("/api/ai/product-draft", Form(null, photo, "image/gif"))).StatusCode);

            var response = await staffClient.PostAsync("/api/ai/product-draft", Form("Beaded sun dress, R899, size M", photo));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var draft = (await response.Content.ReadFromJsonAsync<ProductDraftDto>())!;
            Assert.Equal(categoryId, draft.CategoryId);
            Assert.Equal(899m, draft.Price);
            Assert.Equal("A light dress.", draft.Description); // the silk claim wasn't in the notes
            Assert.Equal("BSD-SAN-M", Assert.Single(draft.Variants).Sku);
            Assert.Equal(photo, ai.Image!.Data);
            Assert.Equal("image/jpeg", ai.Image.MediaType);

            // Drafting saved nothing.
            await using (var db = Db(storeId))
            {
                Assert.Empty(await db.Products.ToListAsync());
            }

            // The third call in the hour is over this user's limit of 2.
            Assert.Equal(HttpStatusCode.TooManyRequests, (await staffClient.PostAsync("/api/ai/product-draft", Form("Another"))).StatusCode);
        }
    }
}
