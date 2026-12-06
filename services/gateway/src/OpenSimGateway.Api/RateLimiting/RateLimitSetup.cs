using System.Threading.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Middleware;

namespace OpenSimGateway.Api.RateLimiting;

/// <summary>
/// Rate limiting politikaları (prompts/02 Görev 7; AGENTS.md §6 rate limit listesi):
///  - "auth"  : /dev/login — IP başına sabit pencere (5 istek/dk, kuyruksuz)
///  - "api"   : kimlik doğrulamalı REST — kullanıcı başına sabit pencere (100/dk)
///  - "ws"    : WebSocket — kullanıcı başına EŞZAMANLI bağlantı sınırı (2)
/// Reddedilen istekler 429 + ortak hata zarfıyla yanıtlanır (RATE_LIMITED).
/// </summary>
public static class RateLimitSetup
{
    public const string AuthPolicy = "auth";
    public const string ApiPolicy = "api";
    public const string WsPolicy = "ws";
    public const string AssetsPolicy = "assets";
    public const string StorePolicy = "store";
    public const string ModerationPolicy = "moderation";

    public static IServiceCollection AddGatewayRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                var httpContext = context.HttpContext;
                var correlationId =
                    httpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var value) &&
                    value is string id && !string.IsNullOrWhiteSpace(id)
                        ? id
                        : Guid.NewGuid().ToString();

                // Retry-After: sabit pencerede kalan süre (varsa).
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    httpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                }

                var envelope = ErrorEnvelope.Create(
                    code: "RATE_LIMITED",
                    message: "Çok fazla istek gönderildi. Lütfen kısa bir süre sonra tekrar deneyin.",
                    correlationId: correlationId);
                await httpContext.Response.WriteAsJsonAsync(envelope, cancellationToken);
            };

            options.AddPolicy(AuthPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    PartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 5,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));

            options.AddPolicy(ApiPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    UserPartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));

            options.AddPolicy(WsPolicy, httpContext =>
                RateLimitPartition.GetConcurrencyLimiter(
                    UserPartitionKey(httpContext),
                    _ => new ConcurrencyLimiterOptions
                    {
                        PermitLimit = 2,
                        QueueLimit = 0,
                    }));

            // Asset uçları (Faz 08): imzalı URL kimlik doğrulamasıdır (anonim GET);
            // bölüm anahtarı kullanıcı yoksa IP'ye göre (UserPartitionKey davranışı).
            options.AddPolicy(AssetsPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    UserPartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 30,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));

            // Moderasyon/gizlilik yazma uçları (Faz 14): rapor/block/mute/itiraz
            // spam'i ve hesap ucu istismarı sınırlanır (prompts/14 Görev 3).
            options.AddPolicy(ModerationPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    UserPartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));

            // Mağaza uçları (Faz 13): satın alma/topup/iade yazma uçları — spam
            // satın alma denemeleri ve topup istismarı sınırlanır (AGENTS.md §6).
            options.AddPolicy(StorePolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    UserPartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }));
        });

        return services;
    }

    /// <summary>Kimliği olmayan istemciler için IP temelli bölüm anahtarı.</summary>
    internal static string PartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    /// <summary>Kimlik doğrulanmışsa kullanıcı kimliği; değilse IP.</summary>
    internal static string UserPartitionKey(HttpContext context) =>
        context.User.FindFirst("app_user_id")?.Value ?? PartitionKey(context);
}
