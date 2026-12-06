using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Assets;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Infrastructure.Assets;
using Microsoft.Extensions.Options;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Asset uçları (Faz 08 — PHASE-07 §6 tasarımının uygulaması).
///
/// Akış: istemci önce kimlik doğrulamalı `POST .../signed-url` ile KISA ÖMÜRLÜ
/// imzalı URL alır (HMAC-SHA256(assetId:sessionId:exp)); ardından o URL'den
/// GLB'yi çeker. GET ucu anonimdir — kimlik doğrulaması imzadır; imza yalnız
/// TTL süresince, yalnız o assetId+sessionId çifti için geçerlidir.
///
/// Sınırlar (docs/04 + PHASE-07 §6): gövde ≤ Assets:MaxGlbBytes (2 MB),
/// MIME allowlist yalnız model/gltf-binary, istek başına timeout, oturum
/// sahipliği signed-url'de repo düzeyinde doğrulanır, GET için rate limit.
/// </summary>
public static class AssetEndpoints
{
    public const string GlbContentType = "model/gltf-binary";

    public static IResult CorrelationError(HttpContext http, string code, string message, int statusCode) =>
        Results.Json(
            ErrorEnvelope.Create(
                code: code,
                message: message,
                correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                    ?? Guid.NewGuid().ToString()),
            statusCode: statusCode);

    public static IResult CorrelationNotFound(HttpContext http, string code, string message) =>
        CorrelationError(http, code, message, StatusCodes.Status404NotFound);

    public static IEndpointRouteBuilder MapAssetEndpoints(this IEndpointRouteBuilder app)
    {
        // ── 1) İmzalı URL üretimi (kimlik doğrulamalı; oturum sahipliği zorunlu) ──
        app.MapPost("/api/v1/sessions/{sessionId:guid}/assets/{assetId:guid}/signed-url",
            async Task<IResult> (
                Guid sessionId,
                Guid assetId,
                HttpContext http,
                SessionService sessions,
                IAssetSigner signer,
                IOptions<AssetOptions> assetOptions) =>
            {
                var userId = http.User.GetAppUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }

                if (!assetOptions.Value.IsSigningConfigured)
                {
                    return CorrelationError(
                        http, "ASSET_SIGNING_UNAVAILABLE",
                        "Asset imzalama anahtarı yapılandırılmamış; asset servisi devre dışı.",
                        StatusCodes.Status503ServiceUnavailable);
                }

                // Ownership: başkasının oturumu için asset URL'si üretilemez (404 — varlık sızıntısı yok).
                var session = await sessions.GetSessionForOwnerAsync(sessionId, userId.Value, http.RequestAborted);
                if (session is null)
                {
                    return NotFoundSessionLike(http, sessionId);
                }

                var expiresAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + assetOptions.Value.SignedUrlTtlSeconds;
                var signature = signer.Sign(sessionId, assetId, expiresAt);
                var url = $"/api/v1/assets/{assetId.ToString("n")}.glb"
                          + $"?sessionId={sessionId.ToString("n")}"
                          + $"&exp={expiresAt.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
                          + $"&sig={signature}";

                return Results.Ok(new
                {
                    url,
                    expiresAtUnixSeconds = expiresAt,
                    assetId = assetId.ToString("n"),
                    sessionId = sessionId.ToString("n"),
                    ttlSeconds = assetOptions.Value.SignedUrlTtlSeconds,
                });
            })
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── 2) GLB indirme (anonim; kimlik doğrulaması = imza + süre + rate limit) ──
        app.MapGet("/api/v1/assets/{assetId:guid}.glb",
            async Task<IResult> (
                Guid assetId,
                HttpContext http,
                IAssetSigner signer,
                IAssetContentSource source,
                IAssetCache cache,
                IOptions<AssetOptions> assetOptions) =>
            {
                if (!assetOptions.Value.IsSigningConfigured)
                {
                    return CorrelationError(
                        http, "ASSET_SIGNING_UNAVAILABLE",
                        "Asset imzalama anahtarı yapılandırılmamış; asset servisi devre dışı.",
                        StatusCodes.Status503ServiceUnavailable);
                }

                // Zarf alanları: sessionId, exp (unix s), sig (hex64). Eksik/bozuk → 400.
                var sessionIdText = http.Request.Query["sessionId"].ToString();
                var expText = http.Request.Query["exp"].ToString();
                var signature = http.Request.Query["sig"].ToString();
                if (!Guid.TryParse(sessionIdText, out var sessionId)
                    || !long.TryParse(expText, System.Globalization.CultureInfo.InvariantCulture, out var exp)
                    || signature.Length != 64)
                {
                    return CorrelationError(
                        http, "ASSET_REQUEST_INVALID",
                        "İmzalı asset URL'si zorunlu alanları (sessionId, exp, sig) taşımalıdır.",
                        StatusCodes.Status400BadRequest);
                }

                var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (exp < nowUnix)
                {
                    return CorrelationError(
                        http, "ASSET_SIGNATURE_EXPIRED",
                        "İmzalı asset URL'sinin süresi doldu; yeni bir imzalı URL alın.",
                        StatusCodes.Status401Unauthorized);
                }

                if (!signer.Validate(sessionId, assetId, exp, signature))
                {
                    return CorrelationError(
                        http, "ASSET_SIGNATURE_INVALID",
                        "Asset URL imzası geçersiz.",
                        StatusCodes.Status403Forbidden);
                }

                // Önbellek isabeti: kaynak (grid) çağrılmaz.
                if (cache.TryGet(assetId, out var cached))
                {
                    return ServeGlb(assetId, cached);
                }

                // Kaynak: canlı grid oturumunun region'ında prim arar (LibreMetaverse hattı).
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(assetOptions.Value.RequestTimeoutSeconds));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, timeout.Token);
                AssetFetchResult fetch;
                try
                {
                    fetch = await source.GetGlbAsync(sessionId, assetId, linked.Token);
                }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested)
                {
                    return CorrelationError(
                        http, "ASSET_SOURCE_TIMEOUT",
                        "Asset kaynağı zaman aşımına uğradı.",
                        StatusCodes.Status504GatewayTimeout);
                }

                return fetch.Status switch
                {
                    AssetFetchStatus.NotFound => CorrelationNotFound(
                        http, "ASSET_NOT_FOUND",
                        "Asset bulunamadı (oturum region'ında bu kimliğe sahip prim yok)."),
                    AssetFetchStatus.Unsupported => CorrelationError(
                        http, "ASSET_UNSUPPORTED",
                        "Bu varlık türü bu sürümde GLB'ye dönüştürülemiyor.",
                        StatusCodes.Status422UnprocessableEntity),
                    AssetFetchStatus.TooLarge => CorrelationError(
                        http, "ASSET_TOO_LARGE",
                        "Asset boyutu üst sınırı (Assets:MaxGlbBytes) aşıyor.",
                        StatusCodes.Status413PayloadTooLarge),
                    AssetFetchStatus.Found when fetch.Content is null || fetch.Content.Length == 0 =>
                        CorrelationNotFound(http, "ASSET_NOT_FOUND", "Asset içeriği boş döndü."),
                    AssetFetchStatus.Found when fetch.Content.Length > assetOptions.Value.MaxGlbBytes =>
                        CorrelationError(
                            http, "ASSET_TOO_LARGE",
                            "Asset boyutu üst sınırı (Assets:MaxGlbBytes) aşıyor.",
                            StatusCodes.Status413PayloadTooLarge),
                    AssetFetchStatus.Found => ServeAndCache(cache, assetId, fetch.Content!),
                    _ => CorrelationError(
                        http, "ASSET_SOURCE_ERROR",
                        "Asset kaynağı beklenmeyen sonuç döndürdü.",
                        StatusCodes.Status502BadGateway),
                };
            })
            .RequireRateLimiting(RateLimitSetup.AssetsPolicy);

        return app;
    }

    private static IResult ServeAndCache(IAssetCache cache, Guid assetId, byte[] content)
    {
        cache.Put(assetId, content);
        return ServeGlb(assetId, content);
    }

    private static IResult ServeGlb(Guid assetId, byte[] content)
    {
        // MIME allowlist: yalnız glTF-binary (docs/04 'asset MIME doğrulaması').
        return Results.File(
            content,
            contentType: GlbContentType,
            fileDownloadName: $"{assetId.ToString("n")}.glb",
            enableRangeProcessing: false);
    }

    private static IResult NotFoundSessionLike(HttpContext http, Guid sessionId) =>
        CorrelationNotFound(
            http, "SESSION_NOT_FOUND",
            $"Oturum bulunamadı ({sessionId}).");
}
