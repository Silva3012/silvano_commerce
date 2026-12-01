
using SilvanoCommerce.Api.Marketing;
using SilvanoCommerce.Application.Marketing;
using SilvanoCommerce.Infrastructure.Marketing;
using SilvanoCommerce.Infrastructure.Orders;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using DotNetEnv;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SilvanoCommerce.Api.Accounts;
using SilvanoCommerce.Api.Auth;
using SilvanoCommerce.Domain.Entities;
using SilvanoCommerce.Api.Email;
using SilvanoCommerce.Api.Payments;
using SilvanoCommerce.Application.Payments;
using SilvanoCommerce.Infrastructure.Payments;
using SilvanoCommerce.Api.RateLimiting;
using SilvanoCommerce.Api.Stores;
using SilvanoCommerce.Api.Tenancy;
using SilvanoCommerce.Application.Stores;
using SilvanoCommerce.Infrastructure.Tenancy;
using SilvanoCommerce.Application.Abstractions;
using SilvanoCommerce.Application.Accounts;
using SilvanoCommerce.Application.Ai;
using SilvanoCommerce.Application.Auth;
using SilvanoCommerce.Application.Categories;
using SilvanoCommerce.Application.Customers;
using SilvanoCommerce.Application.Drops;
using SilvanoCommerce.Application.Email;
using SilvanoCommerce.Application.Images;
using SilvanoCommerce.Application.Inventories;
using SilvanoCommerce.Application.Orders;
using SilvanoCommerce.Application.Products;
using SilvanoCommerce.Application.Settings;
using SilvanoCommerce.Application.Videos;
using SilvanoCommerce.Application.StorePolicies;
using SilvanoCommerce.Application.Team;
using SilvanoCommerce.Application.Tokens;
using SilvanoCommerce.Infrastructure.Ai;
using SilvanoCommerce.Infrastructure.Email;
using SilvanoCommerce.Infrastructure.Persistence;
using SilvanoCommerce.Infrastructure.Storage;

// Load the repo-root .env into real process environment variables (e.g. Ai__ApiKey) before
// configuration is built, so appsettings/env-var binding sees them regardless of how/where
// dotnet is launched from. A production deployment injects env vars directly and has no .env
// file to find, so this is a no-op there.
if (Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") != "Production")
{
    Env.TraversePath().Load();
}

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddControllers();
// Probed by Azure Container Apps (see infra/environment.bicep). "ready" checks the database; "live" only
// checks the process answers, so a database outage takes replicas out of rotation rather than restarting them.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<SilvanoCommerceDbContext>("database", tags: ["ready"]);
builder.Services.AddOpenApi();
builder.Services.AddDbContext<SilvanoCommerceDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<SilvanoCommerceDbContext>());
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<StoreService>();
builder.Services.AddScoped<StoreSignupService>();
builder.Services.AddScoped<AbandonedSignupService>();
// Registered as itself too, so tests can resolve it and run one pass directly.
builder.Services.AddSingleton<AbandonedSignupCleanup>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<AbandonedSignupCleanup>());
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<TeamService>();
builder.Services.AddScoped<CustomerAccountService>();
builder.Services.AddScoped<CustomerService>();
builder.Services.AddScoped<DropService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<ProductVariantService>();
builder.Services.AddScoped<ProductImageService>();
builder.Services.AddScoped<StoreSettingsService>();
builder.Services.AddScoped<StoreVideoService>();
builder.Services.AddScoped<StorePolicyService>();
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<OrderNotificationService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<OrderTrackingService>();
builder.Services.AddSingleton<IOrderStatusKeys, DataProtectionOrderStatusKeys>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<ITokenGenerator, JwtTokenGenerator>();
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection(AiOptions.SectionName));
builder.Services.AddSingleton<IAiProvider, AnthropicAiProvider>();
builder.Services.Configure<ImageStorageOptions>(builder.Configuration.GetSection(ImageStorageOptions.SectionName));
builder.Services.AddSingleton<IImageStorage, AzureBlobImageStorage>();
builder.Services.AddSingleton(TimeProvider.System);
// Emails that must not slow down or fail the request that triggers them (order emails) are queued and
// sent in the background.
builder.Services.AddSingleton<ChannelEmailOutbox>();
builder.Services.AddSingleton<IEmailOutbox>(sp => sp.GetRequiredService<ChannelEmailOutbox>());
builder.Services.AddHostedService<EmailOutboxWorker>();
// Emailed links point at the frontend; without its URL every link would be broken, so fail fast.
var frontendBaseUrl = builder.Configuration[$"{FrontendOptions.SectionName}:BaseUrl"];
if (!Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out _))
{
    throw new InvalidOperationException(
        "Frontend:BaseUrl must be the storefront's absolute URL (set the Frontend__BaseUrl environment variable).");
}
builder.Services.Configure<FrontendOptions>(builder.Configuration.GetSection(FrontendOptions.SectionName));
builder.Services.AddSingleton<IAccountLinks, FrontendAccountLinks>();
builder.Services.AddScoped<OneTimeTokenService>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
// Mailpit (SMTP) locally, Azure Communication Services in staging/production. Unset → the app still
// starts and only sending fails, the same posture as an unset AI key.
switch (builder.Configuration[$"{EmailOptions.SectionName}:Provider"])
{
    case "Smtp":
        builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
        break;
    case "AzureCommunicationServices":
        builder.Services.AddSingleton<IEmailSender, AzureCommunicationEmailSender>();
        break;
    default:
        builder.Services.AddSingleton<IEmailSender, UnconfiguredEmailSender>();
        break;
}
// Payments (beta: sandbox/test keys only, ADR-016, ADR-020). Each store connects its own gateway accounts; the platform never
// holds money. Gateway credentials are encrypted with Data Protection, whose keys live in the database so every
// replica and restart can decrypt them.
builder.Services.AddDataProtection()
    .SetApplicationName("SilvanoCommerce")
    .PersistKeysToDbContext<SilvanoCommerceDbContext>();
builder.Services.AddSingleton<ISecretProtector, DataProtectionSecretProtector>();
builder.Services.Configure<PayFastOptions>(builder.Configuration.GetSection(PayFastOptions.SectionName));
if (builder.Configuration[$"{PayFastOptions.SectionName}:BaseUrl"] is { } payFastBaseUrl
    && payFastBaseUrl.TrimEnd('/') != PayFastOptions.SandboxBaseUrl)
{
    throw new InvalidOperationException("During the beta, payments only run in PayFast's sandbox (Payments:PayFast:BaseUrl).");
}
// Every gateway adapter, in the order the admin page lists them (ADR-020). Typed HttpClients, each also registered as
// an IPaymentGateway for the registry. Yoco accepts only test keys during the beta (YocoGateway refuses sk_live_).
builder.Services.Configure<YocoOptions>(builder.Configuration.GetSection(YocoOptions.SectionName));
builder.Services.AddHttpClient<PayFastGateway>(client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddHttpClient<YocoGateway>(client => client.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<PayFastGateway>());
builder.Services.AddTransient<IPaymentGateway>(sp => sp.GetRequiredService<YocoGateway>());
builder.Services.AddScoped<PaymentGatewayRegistry>();
// Gateways post their payment confirmations here, so a wrong value means orders are never marked paid.
var publicApiUrl = builder.Configuration[$"{PublicApiOptions.SectionName}:PublicBaseUrl"];
if (!Uri.TryCreate(publicApiUrl, UriKind.Absolute, out _))
{
    throw new InvalidOperationException(
        "Api:PublicBaseUrl must be this API's absolute public URL (set the Api__PublicBaseUrl environment variable).");
}
builder.Services.Configure<PublicApiOptions>(builder.Configuration.GetSection(PublicApiOptions.SectionName));
builder.Services.AddSingleton<IPaymentLinks, FrontendPaymentLinks>();
// Marketing emails (ADR-018): queued in the database and sent gradually by a background worker, each with its own
// unsubscribe link (sealed with the same Data Protection keys as the payment credentials).
builder.Services.AddSingleton(builder.Configuration.GetSection(MarketingLimits.SectionName).Get<MarketingLimits>() ?? new MarketingLimits());
builder.Services.Configure<MarketingWorkerOptions>(builder.Configuration.GetSection(MarketingWorkerOptions.SectionName));
builder.Services.AddSingleton<IMarketingLinks, MarketingLinks>();
builder.Services.AddSingleton<IUnsubscribeTokens, DataProtectionUnsubscribeTokens>();
builder.Services.AddScoped<MarketingMessageFactory>();
builder.Services.AddScoped<MarketingEmailService>();
builder.Services.AddScoped<MarketingDispatchService>();
builder.Services.AddScoped<UnsubscribeService>();
builder.Services.AddSingleton<MarketingEmailWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MarketingEmailWorker>());
builder.Services.AddScoped<PaymentConnectionService>();
builder.Services.AddScoped<PaymentCheckoutService>();
builder.Services.AddScoped<PaymentService>();
// Registered as itself too, so tests can resolve it and run one pass directly.
builder.Services.AddSingleton<UnpaidOrderExpiry>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<UnpaidOrderExpiry>());
builder.Services.AddScoped<AiSearchService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IRecommendationCache, MemoryRecommendationCache>();
builder.Services.AddScoped<AiRecommendationService>();
builder.Services.AddScoped<AiAdminAssistantService>();
builder.Services.AddScoped<ProductDraftService>();

// Fail fast on a missing/weak signing key rather than issuing tokens that are trivially forgeable.
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwtOptions.Secret) < 32)
{
    throw new InvalidOperationException(
        "Jwt:Secret must be configured and at least 32 bytes long (set the Jwt__Secret environment variable).");
}
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Secret)),
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Email,
            RoleClaimType = ClaimTypes.Role,
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.StoreAdmin, policy => policy.RequireAuthenticatedUser()
        .RequireRole(nameof(UserRole.Owner), nameof(UserRole.Staff)))
    .AddPolicy(Policies.StoreOwner, policy => policy.RequireAuthenticatedUser()
        .RequireRole(nameof(UserRole.Owner)))
    .AddPolicy(Policies.Customer, policy => policy.RequireAuthenticatedUser()
        .RequireRole(Roles.Customer));

// Azure Container Apps' ingress is the only way in and appends the caller's IP to X-Forwarded-For,
// so the last hop it adds is trustworthy (ForwardLimit = 1). Used by the per-IP rate limits below.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
var emailPermitLimit = builder.Configuration.GetValue("RateLimiting:EmailSendingPerWindow", 5);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // AI endpoints cost money per call: per-caller limits plus a per-store ceiling (see AiRateLimiting).
    options.GlobalLimiter = AiRateLimiting.Create(builder.Configuration);
    options.AddPolicy(RateLimits.EmailSending, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = emailPermitLimit, Window = TimeSpan.FromMinutes(15) }));
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

// Applies pending EF Core migrations on startup, in every environment. Without this, a freshly
// provisioned Staging/Production database stays empty forever - nothing else in this deployment
// ever runs `dotnet ef database update` against it. Idempotent (a no-op once already current),
// so safe to run on every container start, not just the first.
{
    using var migrationScope = app.Services.CreateScope();
    await migrationScope.ServiceProvider.GetRequiredService<SilvanoCommerceDbContext>().Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "SilvanoCommerce.Api v1");
    });
    using var devScope = app.Services.CreateScope();
    await DbSeeder.SeedAsync(await DefaultStoreDbContextAsync(devScope));
}

// Local dev only: gives the default store an owner login from appsettings (Admin:Email/Password).
// Everywhere else, stores and their owners come from self-service signup, and staff from invites.
// Idempotent - a no-op once that email already exists in the store.
if (app.Environment.IsDevelopment())
{
    using var adminScope = app.Services.CreateScope();
    var adminEmail = app.Configuration["Admin:Email"];
    var adminPassword = app.Configuration["Admin:Password"];
    if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
    {
        await DbSeeder.SeedAdminAsync(
            await DefaultStoreDbContextAsync(adminScope),
            adminScope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
            adminEmail,
            adminPassword);
    }
}

app.UseForwardedHeaders();
// After the proxy's X-Forwarded-For: the frontend's own forwarded shopper IP is more specific.
app.UseMiddleware<TrustedClientIpMiddleware>();
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
// After authentication (it checks the token's store claim), before authorization and endpoints.
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
// Outside /api, so no X-Store header is needed. They only say Healthy/Unhealthy: no details for the public.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.Run();

// Startup seeding runs outside any request, so it has no store until one is set explicitly. The
// default store is created by the AddStores migration (existing single-store data was backfilled
// into it).
async Task<SilvanoCommerceDbContext> DefaultStoreDbContextAsync(IServiceScope scope)
{
    var slug = app.Configuration["Tenancy:DefaultStoreSlug"] ?? "silvano";
    var store = await scope.ServiceProvider.GetRequiredService<StoreService>().GetBySlugAsync(slug)
        ?? throw new InvalidOperationException($"Default store '{slug}' does not exist.");
    scope.ServiceProvider.GetRequiredService<ITenantContext>().SetStore(store.Id);
    return scope.ServiceProvider.GetRequiredService<SilvanoCommerceDbContext>();
}

// Makes the top-level-statement Program type referenceable by WebApplicationFactory<Program>
// in SilvanoCommerce.IntegrationTests - no runtime behavior change.
public partial class Program;
