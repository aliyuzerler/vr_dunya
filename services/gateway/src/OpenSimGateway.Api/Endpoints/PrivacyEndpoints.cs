using System.Text.Json;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Moderation;
using OpenSimGateway.Domain.Moderation;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Gizlilik ve hesap uçları (Faz 14 — prompts/14 Görev 4, 5).
///
/// - Gizlilik ayarları: DM izni / çevrimiçi durum / arkadaş görünürlüğü /
///   konum görünürlüğü (yalnız kullanıcının KENDİ ayarı — sahiplik zorunlu);
/// - Veri dışa aktarma (KVKK/GDPR taşınabilirlik): kullanıcı verisi JSON;
/// - Hesap silme talebi: bekleme süresi + vazgeçme + anonimleştirme
///   (ekonomi kayıtları değişmez ledger'da saklanır — PHASE-14 §retention).
/// </summary>
public static class PrivacyEndpoints
{
    public static IEndpointRouteBuilder MapPrivacyEndpoints(this IEndpointRouteBuilder app)
    {
        // ── Gizlilik ayarları (kendi ayarı) ────────────────────────────────
        app.MapGet("/api/v1/privacy/settings", async Task<IResult> (
            HttpContext http,
            PrivacyService privacy) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var settings = await privacy.GetOrCreateSettingsAsync(userId.Value, http.RequestAborted);
            return Results.Ok(View(settings));
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        app.MapPut("/api/v1/privacy/settings", async Task<IResult> (
            HttpContext http,
            PrivacyService privacy) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var body = await ReadBodyAsync(http);
            if (body is null)
            {
                return PrivacyError(http, "VALIDATION_FAILED", "İstek gövdesi okunamadı.", 400);
            }

            var dm = body.RootElement.TryGetProperty("allowDirectMessages", out var dmElement)
                && dmElement.ValueKind == JsonValueKind.String
                && Enum.TryParse<DirectMessagePermission>(dmElement.GetString(), out var dmParsed)
                ? dmParsed
                : (DirectMessagePermission?)null;
            var visibility = body.RootElement.TryGetProperty("friendListVisibility", out var visibilityElement)
                && visibilityElement.ValueKind == JsonValueKind.String
                && Enum.TryParse<FriendListVisibility>(visibilityElement.GetString(), out var visibilityParsed)
                ? visibilityParsed
                : (FriendListVisibility?)null;
            var showOnline = body.RootElement.TryGetProperty("showOnlineStatus", out var onlineElement)
                && (onlineElement.ValueKind == JsonValueKind.True || onlineElement.ValueKind == JsonValueKind.False)
                ? onlineElement.GetBoolean()
                : (bool?)null;
            var showLocation = body.RootElement.TryGetProperty("showLocation", out var locationElement)
                && (locationElement.ValueKind == JsonValueKind.True || locationElement.ValueKind == JsonValueKind.False)
                ? locationElement.GetBoolean()
                : (bool?)null;

            if (dm is null || visibility is null || showOnline is null || showLocation is null)
            {
                return PrivacyError(http, "VALIDATION_FAILED",
                    "allowDirectMessages/friendListVisibility/showOnlineStatus/showLocation zorunludur.", 400);
            }

            var settings = await privacy.UpdateSettingsAsync(
                userId.Value, dm.Value, showOnline.Value, visibility.Value, showLocation.Value, http.RequestAborted);
            return Results.Ok(View(settings));
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        // ── Veri dışa aktarma (taşınabilirlik — Görev 5) ───────────────────
        app.MapGet("/api/v1/account/export", async Task<IResult> (
            HttpContext http,
            AccountService accounts) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var export = await accounts.ExportUserDataAsync(userId.Value, http.RequestAborted);
            return Results.Ok(export);
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        // ── Hesap silme talebi (bekleme süresiyle) ────────────────────────
        app.MapPost("/api/v1/account/deletion-request", async Task<IResult> (
            HttpContext http,
            AccountService accounts) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            try
            {
                var request = await accounts.RequestDeletionAsync(userId.Value, TimeSpan.FromDays(7), http.RequestAborted);
                return Results.Ok(new
                {
                    requestId = request.Id,
                    status = request.Status.ToString(),
                    gracePeriodEndsAt = request.GracePeriodEndsAt,
                });
            }
            catch (ModerationException ex)
            {
                return PrivacyError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        app.MapDelete("/api/v1/account/deletion-request", async Task<IResult> (
            HttpContext http,
            AccountService accounts) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            try
            {
                await accounts.CancelDeletionAsync(userId.Value, http.RequestAborted);
                return Results.Ok(new { status = "Cancelled" });
            }
            catch (ModerationException ex)
            {
                return PrivacyError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        // ── Silme talebini UYGULA (bekleme süresi dolmuşsa; anonimleştirme) ─
        // Test/operasyon akışı: gerçek üretimde zamanlanmış iş tetikler.
        app.MapPost("/api/v1/account/deletion-request/complete", async Task<IResult> (
            HttpContext http,
            AccountService accounts) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            try
            {
                await accounts.CompleteDeletionAsync(userId.Value, http.RequestAborted);
                return Results.Ok(new { status = "Completed" });
            }
            catch (ModerationException ex)
            {
                return PrivacyError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        return app;
    }

    private static object View(PrivacySettings settings) => new
    {
        allowDirectMessages = settings.AllowDirectMessages.ToString(),
        showOnlineStatus = settings.ShowOnlineStatus,
        friendListVisibility = settings.FriendListVisibility.ToString(),
        showLocation = settings.ShowLocation,
        updatedAt = settings.UpdatedAt,
    };

    private static (IResult? Error, Guid? UserId) Auth(HttpContext http)
    {
        var userId = http.User.GetAppUserId();
        return userId is null ? (Results.Unauthorized(), null) : (null, userId);
    }

    private static async Task<JsonDocument?> ReadBodyAsync(HttpContext http)
    {
        try
        {
            return await JsonDocument.ParseAsync(http.Request.Body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IResult PrivacyError(HttpContext http, string code, string message, int statusCode) =>
        Results.Json(
            ErrorEnvelope.Create(
                code: code,
                message: message,
                correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                    ?? Guid.NewGuid().ToString()),
            statusCode: statusCode);

    private static int StatusOf(string code) => code switch
    {
        "DELETION_ALREADY_SCHEDULED" or "DELETION_REQUEST_NOT_FOUND" or "DELETION_NOT_CANCELLABLE"
            => StatusCodes.Status409Conflict,
        "DELETION_GRACE_NOT_ELAPSED" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
