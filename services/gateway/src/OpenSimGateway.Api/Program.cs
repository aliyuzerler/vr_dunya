using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Endpoints;
using OpenSimGateway.Api.Health;
using OpenSimGateway.Api.Handlers;
using OpenSimGateway.Api.Middleware;
using OpenSimGateway.Api.Moderation;
using OpenSimGateway.Api.Authorization;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Auth;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Application.WorldEvents;
using OpenSimGateway.Infrastructure;
using OpenSimGateway.Infrastructure.Auth;
using OpenSimGateway.OpenSimAdapter;
using OpenSimGateway.Api.Options;

var builder = WebApplication.CreateSlimBuilder(args);

// ── Katman DI ────────────────────────────────────────────────────────────────
// Infrastructure: EF Core/PostgreSQL, repository, JWT, dev kullanıcı deposu
builder.Services.AddInfrastructure(builder.Configuration);

// Application: kullanım senaryoları
builder.Services.AddScoped<SessionService>();
builder.Services.AddScoped<OpenSimGateway.Application.Store.WalletService>(); // Faz 13: cüzdan + sandbox topup
builder.Services.AddScoped<OpenSimGateway.Application.Store.PurchaseService>(); // Faz 13: katalog + satın alma/iade/yetki
builder.Services.AddScoped<OpenSimGateway.Application.Moderation.ModerationService>(); // Faz 14: rapor/block/ban/vaka
builder.Services.AddScoped<OpenSimGateway.Application.Moderation.PrivacyService>(); // Faz 14: gizlilik ayarları + politika
builder.Services.AddScoped<OpenSimGateway.Application.Moderation.AccountService>(); // Faz 14: export + hesap silme

// Faz 04: WS komut işleme hattı (allowlist + doğrulama + ownership + rate limit).
// Scoped: her WS bağlantısı (istek) kendi oturum rate-limit durumuyla izole olur;
// bağlantı kapanınca ForgetSession durumu temizler.
builder.Services.AddScoped<WorldCommandService>();

// OpenSimAdapter: gerçek LibreMetaverse grid adapter'ı (Faz 03 — login/logout).
// REST yanıtlarında enum'lar AD olarak serileştirilir (Faz 10: inventory
// entry kind = "Folder"/"Item" — istemci sözleşmesi metin tabanlıdır).
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});

// SINGLETON: oturum registry'si (GridClient'lar) süreç ömründe yaşar; WS bağlantıları
// istek kapsamlarını aşar. Faz 08: aynı örnek IAssetContentSource'u da karşılar
// (canlı oturumun region'ındaki prim → MeshFoundry → GLB hattı).
// Faz 10: aynı örnek IInventorySource/IInventoryCacheInvalidator'ü de karşılar
// (Store yerel ağacı + FolderContentsAsync caps hattı; bridge değişim olaylarında cache düşürür).
builder.Services.AddSingleton<LibreMetaverseSessionAdapter>();
builder.Services.AddSingleton<IOpenSimSessionAdapter>(sp => sp.GetRequiredService<LibreMetaverseSessionAdapter>());
builder.Services.AddSingleton<OpenSimGateway.Application.Assets.IAssetContentSource>(sp =>
    sp.GetRequiredService<LibreMetaverseSessionAdapter>());
builder.Services.AddSingleton<OpenSimGateway.Application.Inventory.IInventorySource>(sp =>
    sp.GetRequiredService<LibreMetaverseSessionAdapter>());
builder.Services.AddSingleton<OpenSimGateway.Application.Inventory.IInventoryCacheInvalidator>(sp =>
    sp.GetRequiredService<LibreMetaverseSessionAdapter>());
builder.Services.AddSingleton<OpenSimGateway.Application.Inventory.InventoryService>();

// Faz 14 — moderasyon/gizlilik: olay hattı filtresi (singleton; çağrı başına
// scope açar) + agent dizini (adapter'ın ikinci arayüzü).
builder.Services.AddSingleton<OpenSimGateway.Application.Ports.IWorldEventModerationFilter, WorldEventModerationFilter>();
builder.Services.AddSingleton<OpenSimGateway.Application.Ports.IAgentDirectory>(sp =>
    sp.GetRequiredService<LibreMetaverseSessionAdapter>());

// Grid bağlantı ayarları ("OpenSim" bölümü — LoginUri boşken adapter dürüstçe
// NotAvailable döner; grid yapılandırılmadan sahte bağlantı üretilemez).
builder.Services
    .AddOptions<OpenSimAdapterOptions>()
    .BindConfiguration(OpenSimAdapterOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// OpenSim hesap eşlemesi (server-side mapping; docs/02). Development: DevAuth
// yapılandırmasındaki bağlı hesaplar; üretim: hesap bağlama akışı Faz 05+ (o zamana
// kadar boş depo — dürüst "bağlı hesap yok").
builder.Services.AddSingleton<IOpenSimCredentialStore, EmptyOpenSimCredentialStore>();
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IOpenSimCredentialStore, ConfigOpenSimCredentialStore>();
}

// Dev auth YALNIZCA Development'ta kayıtlıdır — üretimde IDevUserStore hiç çözülemez
// ("Gateway prod ortamında Development auth kullanamaz" kabulü).
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddOptions<DevAuthOptions>()
        .BindConfiguration(DevAuthOptions.SectionName)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    builder.Services.AddSingleton<IDevUserStore, ConfigDevUserStore>();
}

// ── Merkezi hata modeli ──────────────────────────────────────────────────────
// GlobalExceptionHandler işlenmeyen özel durumlarda hata zarfı sözleşmesini üretir;
// AddProblemDetails parametresiz UseExceptionHandler'ın açılış denetimini karşılar
// (yedek güvenlik ağı — handler her isteği ele alır).
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// ── Yapılandırma ve seçenek doğrulama ────────────────────────────────────────
builder.Services
    .AddOptions<GatewayOptions>()
    .BindConfiguration(GatewayOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ── JWT kimlik doğrulama ─────────────────────────────────────────────────────
// Ayarlar Infrastructure'ın AuthOptions'ı (Api → Infrastructure referans yönü).
var authOptions = builder.Configuration
    .GetSection(AuthOptions.SectionName)
    .Get<AuthOptions>() ?? new AuthOptions();

// ── RBAC yetkilendirme politikaları (Faz 14 — prompts/14 Görev 6) ───────────
// "app_role" claim'ine dayanır (JWT): moderator uçları için "moderator"+"admin",
// admin uçları için yalnız "admin". Least privilege: rolü olmayan → "user".
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(ModerationPolicies.Moderator, policy =>
        policy.RequireClaim("app_role", "moderator", "admin"));
    options.AddPolicy(ModerationPolicies.Admin, policy =>
        policy.RequireClaim("app_role", "admin"));
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = authOptions.Issuer,
            ValidAudience = authOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(authOptions.SigningKey)),
            ValidateIssuerSigningKey = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(authOptions.ClockSkewMinutes),
            NameClaimType = "app_user_id",
        };
    });

// ── Health + rate limiting ───────────────────────────────────────────────────
// Liveness (/health) yalnız sürecin ayakta olduğunu söyler; readiness
// (/health/ready) PostgreSQL erişimini de sınar.
builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"]);

builder.Services.AddGatewayRateLimiting();

// ── Yapısal günlük kaydı ─────────────────────────────────────────────────────
if (builder.Environment.IsDevelopment())
{
    builder.Logging.AddSimpleConsole(o =>
    {
        o.SingleLine = true;
        o.TimestampFormat = "HH:mm:ss ";
    });
}
else
{
    builder.Logging.AddJsonConsole(o =>
    {
        o.UseUtcTimestamp = true;
    });
}

var app = builder.Build();

// ── Üretim koruması ──────────────────────────────────────────────────────────
// "Gateway prod ortamında Development auth kullanamaz" (kabul maddesi):
// Development dışında varsayılan geliştirme imza anahtarı reddedilir.
if (!app.Environment.IsDevelopment())
{
    var effectiveAuth = app.Services.GetRequiredService<IOptions<AuthOptions>>().Value;
    if (effectiveAuth.IsUsingDefaultSigningKey())
    {
        throw new InvalidOperationException(
            "Üretim ortamında varsayılan Development imza anahtarı kullanılamaz. Auth:SigningKey yapılandırın (ör. AUTH__SIGNINGKEY ortam değişkeni).");
    }
}

// ── Boru hattı ──────────────────────────────────────────────────────────────
// ÖNEMLİ (minimal hosting kuralı): UseRouting/UseAuthorization açıkça çağrılmazsa
// WebApplication bunları kullanıcı middleware'lerinden ÖNCE otomatik yerleştirir;
// bu durumda kimlik doğrulamamız yetkilendirmeden SONRA kalır ve tüm token'lu
// istekler anonim 401 döner. Bu yüzden sıra açıkça şöyledir:
// correlation → exception → routing → authentication → rate limit → authorization → ws.
app.UseCorrelationId();       // correlation ID en başta üretilir/kullanılır
app.UseExceptionHandler();    // işlenmeyen özel durumlar → GlobalExceptionHandler
app.UseRouting();             // uç seçimi açıkça erken yapılır
app.UseAuthentication();      // JWT doğrulaması: User doldurulur
app.UseRateLimiter();         // "auth"/"api"/"ws" politikaları (kullanıcı/IP bölümlemesi)
app.UseAuthorization();       // uç yetkilendirmesi kimlikten SONRA değerlendirilir
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });

var gatewayOptions = app.Services
    .GetRequiredService<IOptions<GatewayOptions>>()
    .Value;

// Grid login URI değeri loglanmaz (AGENTS.md §5: geçici oturum verisi);
// yalnızca yapılandırılmış olup olmadığı bildirilir.
var openSimOptions = app.Services
    .GetRequiredService<IOptions<OpenSimAdapterOptions>>()
    .Value;

app.Logger.LogInformation(
    "Gateway başlatılıyor: {ApiName} | Ortam: {Environment} | Grid: {GridDurumu}",
    gatewayOptions.ApiName,
    app.Environment.EnvironmentName,
    string.IsNullOrWhiteSpace(openSimOptions.LoginUri) ? "yapılandırılmamış (oturumlar AwaitingGrid'te kalır)" : "yapılandırılmış (gerçek login etkin)");

// ── Uçlar ───────────────────────────────────────────────────────────────────
app.MapGet("/", () => Results.Ok(new
{
    name = gatewayOptions.ApiName,
    status = "ok",
    schemaVersion = ErrorEnvelope.CurrentSchemaVersion,
}));

app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    // Liveness: yalnız sürecin ayakta olup olmadığı; hazır olma (readiness)
    // kontrolleri liveness'ı düşürmemelidir.
    Predicate = check => !check.Tags.Contains("ready"),
});
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
});

app.MapSessionEndpoints();
app.MapAssetEndpoints(); // Faz 08: imzalı asset URL + GLB indirme (PHASE-07 §6 tasarımı)
app.MapInventoryEndpoints(); // Faz 10: envanter klasör okuma (REST snapshot) + inventory.changed WS sinyali
app.MapStoreEndpoints(); // Faz 13: cüzdan + mağaza (ledger, katalog, satın alma, iade/yetki)
app.MapModerationEndpoints(); // Faz 14: rapor/block/mute/ban/itiraz + moderatör vaka uçları
app.MapPrivacyEndpoints(); // Faz 14: gizlilik ayarları + export + hesap silme
app.MapMetricsEndpoints(); // Faz 15: Prometheus /metrics
app.MapWebSocketEndpoint(); // /ws — kimlik doğrulamalı WS iskeleti (Faz 02 Görev 6)

if (app.Environment.IsDevelopment())
{
    // Dev auth uçları yalnız Development'ta eşlenir — üretimde 404.
    app.MapDevAuthEndpoints();

    // OpenAPI dokümanı yalnız geliştirme ortamında açılır.
    app.MapOpenApi();

    // Yalnız test amaçlı: global exception handler'ı ve hata zarfını uçtan uca doğrulamak için
    // kasıtlı olarak özel durum fırlatır (xUnit testleri kullanır).
    app.MapGet("/dev/error", (HttpContext _) =>
        throw new InvalidOperationException("Kasıtlı test hatası (development uç noktası)"));
}

app.Run();

/// <summary>WebApplicationFactory&lt;Program&gt; için giriş noktası işareti.</summary>
public partial class Program { }
