using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Inventory;
using OpenSimGateway.Application.Sessions;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Envanter uçları (Faz 10 — prompts/10 §1-3): kimlik doğrulamalı REST okuma
/// hattı. Snapshot verisi buradan alınır; WS `inventory.changed` olayları
/// (bridge: ItemReceived/FolderUpdated) yeniden çekme sinyalidir.
///
/// Kaynak: LibreMetaverse Store yerel ağacı (meta) + FolderContentsAsync caps
/// hattı (çocuklar, timeout'lu). Servis tarafında sayfalama (1..100), ownership
/// ayrımı (agentId == ownerId) ve izin özeti uygulanır; sahte klasör/öğe
/// üretilmez (AGENTS.md §9).
/// </summary>
public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/sessions/{sessionId:guid}/inventory/folders/{folderId:guid?}",
            async Task<IResult> (
                Guid sessionId,
                Guid? folderId,
                HttpContext http,
                SessionService sessions,
                InventoryService inventory,
                [AsParameters] InventoryPageQuery query) =>
            {
                var userId = http.User.GetAppUserId();
                if (userId is null)
                {
                    return Results.Unauthorized();
                }

                // Ownership: başkasının oturumu için envanter okunamaz (404 — varlık sızıntısı yok).
                var session = await sessions.GetSessionForOwnerAsync(sessionId, userId.Value, http.RequestAborted);
                if (session is null)
                {
                    return Results.Json(
                        ErrorEnvelope.Create(
                            code: "SESSION_NOT_FOUND",
                            message: $"Oturum bulunamadı ({sessionId}).",
                            correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                                ?? Guid.NewGuid().ToString()),
                        statusCode: StatusCodes.Status404NotFound);
                }

                var result = await inventory.GetFolderPageAsync(sessionId, folderId, query.Page ?? 1, query.PageSize, http.RequestAborted);
                return result.Status switch
                {
                    InventoryFetchStatus.Found => Results.Ok(new
                    {
                        folder = result.Folder,
                        agentId = result.AgentId,
                        page = result.Page,
                        pageSize = result.PageSize,
                        totalEntries = result.TotalEntries,
                        hasMore = result.HasMore,
                        entries = result.Entries,
                    }),
                    InventoryFetchStatus.NotFound => Results.Json(
                        ErrorEnvelope.Create(
                            code: "FOLDER_NOT_FOUND",
                            message: "Klasör bilinmiyor: üst klasörünü ilk açan istemci (kökten gezinme) bu kimliği görür.",
                            correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                                ?? Guid.NewGuid().ToString()),
                        statusCode: StatusCodes.Status404NotFound),
                    InventoryFetchStatus.NotActive => Results.Json(
                        ErrorEnvelope.Create(
                            code: "INVENTORY_NOT_ACTIVE",
                            message: "Oturumun canlı grid bağlantısı yok; envanter okunamaz.",
                            correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                                ?? Guid.NewGuid().ToString()),
                        statusCode: StatusCodes.Status409Conflict),
                    _ => Results.Json(
                        ErrorEnvelope.Create(
                            code: "INVENTORY_UNAVAILABLE",
                            message: "Grid envanter servisi yanıt vermedi; kısa süre sonra yeniden deneyin.",
                            correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                                ?? Guid.NewGuid().ToString()),
                        statusCode: StatusCodes.Status502BadGateway),
                };
            })
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        return app;
    }
}

/// <summary>Sayfalama sorgusu (Faz 10 §3): page ≥ 1, pageSize 1..100 (servis kelepçeler).
/// [AsParameters] bağlaması için alanlar nullable'dır; varsayılanlar serviste uygulanır.</summary>
public sealed class InventoryPageQuery
{
    public int? Page { get; init; }
    public int? PageSize { get; init; }
}
