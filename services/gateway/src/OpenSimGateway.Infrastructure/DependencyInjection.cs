using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenSimGateway.Application.Assets;
using OpenSimGateway.Application.Auth;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Application.Store;
using OpenSimGateway.Infrastructure.Assets;
using OpenSimGateway.Infrastructure.Auth;
using OpenSimGateway.Infrastructure.Moderation;
using OpenSimGateway.Infrastructure.Persistence;
using OpenSimGateway.Infrastructure.Repositories;
using OpenSimGateway.Infrastructure.Store;

namespace OpenSimGateway.Infrastructure;

/// <summary>
/// Infrastructure katmanının DI kaydı. Api bu metotla EF Core/PostgreSQL,
/// repository'leri, kimlik ve asset (Faz 08) servislerini alır.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // PostgreSQL (EF Core 10 + Npgsql). Bağlantı dizesi: ConnectionStrings:Gateway
        services.AddDbContext<GatewayDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Gateway")));

        services.AddScoped<ISessionRepository, SessionRepository>();
        services.AddScoped<IStoreRepository, StoreRepository>();

        // Faz 14 — moderasyon/gizlilik: repo + hot-path politika önbelleği
        // (chat/presence olayı başına DB sorgusu yapılmaz; TTL 30 sn + yazmada invalidation).
        services.AddScoped<Application.Moderation.IModerationRepository, ModerationRepository>();
        services.AddScoped<Application.Moderation.IModerationPolicy, ModerationPolicyCache>();

        // Faz 13 — uygulama ekonomisi: AÇIK ETİKETLİ sandbox sağlayıcı (gerçek
        // ödeme DEĞİL; üretimde topup ucu Store:SandboxTopupEnabled=false ile kapalı).
        services.AddOptions<StoreOptions>()
            .BindConfiguration(StoreOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IPurchaseProvider, SandboxPurchaseProvider>();

        // JWT — ayarlar "Auth" bölümünden; doğrulama/lifetime kuralları AuthOptions içinde.
        services.AddOptions<AuthOptions>()
            .BindConfiguration(AuthOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<ITokenService, JwtTokenService>();

        // Asset hattı (Faz 08): HMAC imzalayıcı + disk cache. SigningKey üretimde
        // ortam değişkeni; tanımsızsa uçlar 503 ASSET_SIGNING_UNAVAILABLE döner
        // (sahte başarı yok). İçerik kaynağı LibreMetaverse adapter'ıdır (Program.cs).
        services.AddOptions<AssetOptions>()
            .BindConfiguration(AssetOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IAssetSigner, HmacAssetSigner>();
        services.AddSingleton<IAssetCache, DiskAssetCache>();

        // Not: DevAuthOptions + ConfigDevUserStore kaydı YAPILMAZ; bu kayıt
        // Program.cs tarafından yalnız Development ortamında yapılır (prod'da
        // dev auth hiç çözülemez).

        return services;
    }
}
