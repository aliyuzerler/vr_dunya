using System.Text.Json;
using OpenSimGateway.Api.Authorization;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Moderation;
using OpenSimGateway.Domain.Moderation;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Moderasyon uçları (Faz 14 — prompts/14 Görev 1, 2, 6, 8).
///
/// Katmanlar:
/// - SELF-SERVİS (her kimlik doğrulanmış kullanıcı): rapor gönderme, kendi
///   raporlarının durumu, block/mute listesi yönetimi, itiraz;
/// - MODERATÖR (RBAC policy): vaka kuyruğu, vaka eylemleri, audit zinciri —
///   her eylem zorunlu notla audit trail'e yazılır (keyfi erişim engeli);
/// - Ban login/WS girişinde reddedilir (USER_BANNED).
/// </summary>
public static class ModerationEndpoints
{
    public static IEndpointRouteBuilder MapModerationEndpoints(this IEndpointRouteBuilder app)
    {
        // ── Rapor gönderme (self-servis) ──────────────────────────────────
        app.MapPost("/api/v1/moderation/reports", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var body = await ReadBodyAsync(http);
            if (body is null)
            {
                return ModerationError(http, "VALIDATION_FAILED", "İstek gövdesi okunamadı.", 400);
            }

            var targetType = ParseEnum<ModerationTargetType>(body, "targetType");
            var reasonCode = ParseEnum<ModerationReasonCode>(body, "reasonCode");
            if (targetType is null || reasonCode is null)
            {
                return ModerationError(http, "VALIDATION_FAILED",
                    "targetType (User/Object/ChatMessage) ve reasonCode (katalog) zorunludur.", 400);
            }

            Guid? targetAppUserId = null;
            if (body.RootElement.TryGetProperty("targetAppUserId", out var targetUser)
                && targetUser.ValueKind == JsonValueKind.String)
            {
                if (!Guid.TryParse(targetUser.GetString(), out var parsed))
                {
                    return ModerationError(http, "VALIDATION_FAILED", "targetAppUserId geçersiz GUID.", 400);
                }

                targetAppUserId = parsed;
            }

            var targetReference = body.RootElement.TryGetProperty("targetReference", out var targetRef)
                && targetRef.ValueKind == JsonValueKind.String
                ? targetRef.GetString()!.Trim()
                : null;
            if (targetReference is { Length: > 128 })
            {
                return ModerationError(http, "VALIDATION_FAILED", "targetReference en fazla 128 karakter.", 400);
            }

            var description = body.RootElement.TryGetProperty("description", out var descriptionElement)
                && descriptionElement.ValueKind == JsonValueKind.String
                ? descriptionElement.GetString()!
                : string.Empty;

            try
            {
                var report = await moderation.ReportAsync(
                    userId.Value, targetType.Value, targetAppUserId, targetReference, reasonCode.Value, description, http.RequestAborted);
                return Results.Ok(new
                {
                    caseId = report.Id,
                    status = report.Status.ToString(),
                    targetType = report.TargetType.ToString(),
                    reasonCode = report.ReasonCode.ToString(),
                    createdAt = report.CreatedAt,
                });
            }
            catch (ModerationException ex)
            {
                return ModerationError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
            catch (ArgumentOutOfRangeException)
            {
                return ModerationError(http, "VALIDATION_FAILED", "Açıklama en fazla 2000 karakter.", 400);
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        // ── Kendi raporlarım (şeffaf durum takibi) ─────────────────────────
        app.MapGet("/api/v1/moderation/reports", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var reports = await moderation.ListMyReportsAsync(userId.Value, http.RequestAborted);
            return Results.Ok(new
            {
                items = reports.Select(r => new
                {
                    caseId = r.Id,
                    status = r.Status.ToString(),
                    targetType = r.TargetType.ToString(),
                    reasonCode = r.ReasonCode.ToString(),
                    createdAt = r.CreatedAt,
                    updatedAt = r.UpdatedAt,
                }),
            });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── Block listem ──────────────────────────────────────────────────
        app.MapPost("/api/v1/moderation/blocks", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var target = await ReadUserAsync(http);
            if (target is null)
            {
                return ModerationError(http, "VALIDATION_FAILED", "appUserId (GUID) zorunludur.", 400);
            }

            try
            {
                await moderation.BlockAsync(userId.Value, target.Value, http.RequestAborted);
                var blocks = await moderation.ListBlocksAsync(userId.Value, http.RequestAborted);
                return Results.Ok(new { blocked = blocks.Select(b => b.BlockedAppUserId) });
            }
            catch (ModerationException ex)
            {
                return ModerationError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        app.MapDelete("/api/v1/moderation/blocks/{appUserId:guid}", async Task<IResult> (
            Guid appUserId,
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            await moderation.UnblockAsync(userId.Value, appUserId, http.RequestAborted);
            var blocks = await moderation.ListBlocksAsync(userId.Value, http.RequestAborted);
            return Results.Ok(new { blocked = blocks.Select(b => b.BlockedAppUserId) });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        app.MapGet("/api/v1/moderation/blocks", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var blocks = await moderation.ListBlocksAsync(userId.Value, http.RequestAborted);
            return Results.Ok(new
            {
                items = blocks.Select(b => new { appUserId = b.BlockedAppUserId, blockedAt = b.CreatedAt }),
            });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── Mute listem (yalnız sohbet görünürlüğü) ────────────────────────
        app.MapPost("/api/v1/moderation/mutes", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var target = await ReadUserAsync(http);
            if (target is null)
            {
                return ModerationError(http, "VALIDATION_FAILED", "appUserId (GUID) zorunludur.", 400);
            }

            try
            {
                await moderation.MuteAsync(userId.Value, target.Value, http.RequestAborted);
                return Results.Ok();
            }
            catch (ModerationException ex)
            {
                return ModerationError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        app.MapDelete("/api/v1/moderation/mutes/{appUserId:guid}", async Task<IResult> (
            Guid appUserId,
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            await moderation.UnmuteAsync(userId.Value, appUserId, http.RequestAborted);
            return Results.Ok();
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        app.MapGet("/api/v1/moderation/mutes", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var mutes = await moderation.ListMutesAsync(userId.Value, http.RequestAborted);
            return Results.Ok(new
            {
                items = mutes.Select(m => new { appUserId = m.MutedAppUserId, mutedAt = m.CreatedAt }),
            });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── Itiraz (yaptırımın hedefi; sahiplik denetimli) ─────────────────
        app.MapPost("/api/v1/moderation/cases/{caseId:guid}/appeal", async Task<IResult> (
            Guid caseId,
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var body = await ReadBodyAsync(http);
            var appealText = body?.RootElement.TryGetProperty("appealText", out var textElement) == true
                && textElement.ValueKind == JsonValueKind.String
                ? textElement.GetString()!
                : null;
            if (string.IsNullOrWhiteSpace(appealText))
            {
                return ModerationError(http, "VALIDATION_FAILED", "appealText zorunludur.", 400);
            }

            try
            {
                var appealed = await moderation.FileAppealAsync(userId.Value, caseId, appealText, http.RequestAborted);
                return Results.Ok(new { caseId, status = appealed.Status.ToString() });
            }
            catch (ModerationException ex)
            {
                return ModerationError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        // ── MODERATÖR: vaka kuyruğu (RBAC — Görev 6) ───────────────────────
        app.MapGet("/api/v1/moderation/cases", async Task<IResult> (
            HttpContext http,
            ModerationService moderation) =>
        {
            var statusParam = http.Request.Query["status"].ToString();
            ModerationCaseStatus? status = null;
            if (!string.IsNullOrEmpty(statusParam)
                && !Enum.TryParse<ModerationCaseStatus>(statusParam, out var parsed))
            {
                return ModerationError(http, "VALIDATION_FAILED", "status bilinmeyen değer.", 400);
            }
            else if (!string.IsNullOrEmpty(statusParam))
            {
                status = Enum.Parse<ModerationCaseStatus>(statusParam);
            }

            var cases = await moderation.ListCasesAsync(status, http.RequestAborted);
            return Results.Ok(new
            {
                items = cases.Select(c => new
                {
                    caseId = c.Id,
                    status = c.Status.ToString(),
                    targetType = c.TargetType.ToString(),
                    targetAppUserId = c.TargetAppUserId,
                    targetReference = c.TargetReference,
                    reasonCode = c.ReasonCode.ToString(),
                    description = c.Description,
                    reporterAppUserId = c.ReporterAppUserId,
                    assignedModeratorId = c.AssignedModeratorId,
                    createdAt = c.CreatedAt,
                    appealedAt = c.AppealedAt,
                }),
            });
        })
        .RequireAuthorization(ModerationPolicies.Moderator)
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── MODERATÖR: vaka eylemi (audit trail'e zorunlu notla yazılır) ──
        app.MapPost("/api/v1/moderation/cases/{caseId:guid}/actions", async Task<IResult> (
            Guid caseId,
            HttpContext http,
            ModerationService moderation) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var body = await ReadBodyAsync(http);
            if (body is null)
            {
                return ModerationError(http, "VALIDATION_FAILED", "İstek gövdesi okunamadı.", 400);
            }

            var actionKind = ParseEnum<ModerationActionKind>(body, "action");
            var notes = body.RootElement.TryGetProperty("notes", out var notesElement)
                && notesElement.ValueKind == JsonValueKind.String
                ? notesElement.GetString()!
                : null;
            if (actionKind is null || string.IsNullOrWhiteSpace(notes))
            {
                return ModerationError(http, "VALIDATION_FAILED",
                    "action (katalog) ve notes (zorunlu — keyfi işlem yapılamaz) gereklidir.", 400);
            }

            ModerationReasonCode? reasonCode = null;
            if (body.RootElement.TryGetProperty("reasonCode", out var reasonElement)
                && reasonElement.ValueKind == JsonValueKind.String)
            {
                if (!Enum.TryParse<ModerationReasonCode>(reasonElement.GetString(), out var parsedReason))
                {
                    return ModerationError(http, "VALIDATION_FAILED", "reasonCode bilinmeyen değer.", 400);
                }

                reasonCode = parsedReason;
            }

            DateTimeOffset? banUntil = null;
            if (body.RootElement.TryGetProperty("banUntil", out var untilElement)
                && untilElement.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(untilElement.GetString(), out var parsedUntil))
            {
                banUntil = parsedUntil;
            }

            try
            {
                var action = await moderation.ActOnCaseAsync(
                    userId.Value, caseId, actionKind.Value, reasonCode, notes, banUntil, http.RequestAborted);
                return Results.Ok(new
                {
                    caseId,
                    actionId = action.Id,
                    action = action.ActionKind.ToString(),
                    recordedAt = action.CreatedAt,
                });
            }
            catch (ModerationException ex)
            {
                return ModerationError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization(ModerationPolicies.Moderator)
        .RequireRateLimiting(RateLimitSetup.ModerationPolicy);

        // ── MODERATÖR: vakanın audit zinciri ───────────────────────────────
        app.MapGet("/api/v1/moderation/cases/{caseId:guid}/actions", async Task<IResult> (
            Guid caseId,
            HttpContext http,
            ModerationService moderation) =>
        {
            var actions = await moderation.ListCaseActionsAsync(caseId, http.RequestAborted);
            return Results.Ok(new
            {
                items = actions.Select(a => new
                {
                    actionId = a.Id,
                    action = a.ActionKind.ToString(),
                    moderatorAppUserId = a.ModeratorAppUserId,
                    reasonCode = a.ReasonCode?.ToString(),
                    notes = a.Notes,
                    recordedAt = a.CreatedAt,
                }),
            });
        })
        .RequireAuthorization(ModerationPolicies.Moderator)
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        return app;
    }

    // ── Yardımcılar ──────────────────────────────────────────────────────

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

    private static async Task<Guid?> ReadUserAsync(HttpContext http)
    {
        var body = await ReadBodyAsync(http);
        return body?.RootElement.TryGetProperty("appUserId", out var userElement) == true
            && userElement.ValueKind == JsonValueKind.String
            && Guid.TryParse(userElement.GetString(), out var parsed)
            ? parsed
            : null;
    }

    private static T? ParseEnum<T>(JsonDocument body, string property)
        where T : struct, Enum
    {
        return body.RootElement.TryGetProperty(property, out var element)
            && element.ValueKind == JsonValueKind.String
            && Enum.TryParse<T>(element.GetString(), out var parsed)
            ? parsed
            : null;
    }

    private static IResult ModerationError(HttpContext http, string code, string message, int statusCode) =>
        Results.Json(
            ErrorEnvelope.Create(
                code: code,
                message: message,
                correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                    ?? Guid.NewGuid().ToString()),
            statusCode: statusCode);

    private static int StatusOf(string code) => code switch
    {
        "CASE_NOT_FOUND" => StatusCodes.Status404NotFound,
        "ALREADY_BANNED" or "NOT_BANNED" or "APPEAL_NOT_ALLOWED" or "CASE_CLOSED" or "DELETION_ALREADY_SCHEDULED"
            or "DELETION_REQUEST_NOT_FOUND" or "DELETION_NOT_CANCELLABLE" or "DELETION_GRACE_NOT_ELAPSED"
            or "ACTION_INAPPLICABLE" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
