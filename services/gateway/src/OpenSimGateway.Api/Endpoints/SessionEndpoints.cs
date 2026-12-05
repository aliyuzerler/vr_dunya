using Microsoft.AspNetCore.Authorization;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Sessions;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Oturum REST uçları (v1). Tüm uçlar kimlik doğrulama ve "api" rate limit
/// politikasına tabidir. Ownership denetimi SessionService'te (sorguda
/// app_user_id filtresi) yapılır; başkasının oturumu 404 döner (varlık
/// sızıntısı yok). Bu uçlar bir OpenSimulator entegrasyonu değildir.
/// </summary>
public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/sessions")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // Not: "" (boş) — eğik çizgi olmayan "/api/v1/sessions" tam yolunu eşler
        group.MapGet("", async (HttpContext http, SessionService sessions) =>
        {
            var userId = http.User.GetAppUserId();
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var list = await sessions.ListSessionsAsync(userId.Value, http.RequestAborted);
            return Results.Ok(new { items = list, count = list.Count });
        });

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, SessionService sessions) =>
        {
            var userId = http.User.GetAppUserId();
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            var session = await sessions.GetSessionForOwnerAsync(id, userId.Value, http.RequestAborted);
            return session is null
                ? NotFoundSession(http, id)
                : Results.Ok(AppSessionDto.From(session));
        });

        return app;
    }

    internal static IResult NotFoundSession(HttpContext http, Guid id) =>
        Results.NotFound(ErrorEnvelope.Create(
            code: "SESSION_NOT_FOUND",
            message: "Oturum bulunamadı.",
            correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string ?? Guid.NewGuid().ToString()));
}
