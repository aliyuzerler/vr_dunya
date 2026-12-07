using Microsoft.AspNetCore.Mvc;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Auth;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Development'a özgü yerel geliştirme kimlik doğrulama ucu.
/// YALNIZCA Development ortamında eşlenir (Program.cs koşullu çağırır) —
/// diğer ortamlarda 404 döner; "Gateway prod ortamında Development auth
/// kullanamaz" kabulü burada sağlanır (prompts/02 Görev 3 + kabul maddeleri).
/// </summary>
public static class DevAuthEndpoints
{
    public sealed record DevLoginRequest(string? Username, string? Password);

    public static IEndpointRouteBuilder MapDevAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/dev/login", async Task<IResult> (
            [FromBody] DevLoginRequest request,
            IDevUserStore devUsers,
            ITokenService tokens,
            Application.Moderation.ModerationService moderation) =>
        {
            if (string.IsNullOrEmpty(request.Username) || string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest(ErrorEnvelope.Create(
                    code: "INVALID_REQUEST",
                    message: "username ve password zorunludur.",
                    correlationId: Guid.NewGuid().ToString()));
            }

            // Not: istek gövdesindeki kimlik bilgileri hiçbir log'a yazılmaz.
            var appUserId = devUsers.VerifyCredentials(request.Username, request.Password);
            if (appUserId is null)
            {
                Application.Observability.GatewayMetrics.LoginAttempt("invalid");
                return Results.Json(
                    ErrorEnvelope.Create(
                        code: "INVALID_CREDENTIALS",
                        message: "Kullanıcı adı veya parola hatalı.",
                        correlationId: Guid.NewGuid().ToString()),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            // Ban denetimi (Faz 14 — prompts/14 Görev 1): banlı kullanıcı giriş yapamaz.
            var ban = await moderation.GetActiveBanAsync(appUserId.Value);
            if (ban is not null)
            {
                Application.Observability.GatewayMetrics.LoginAttempt("banned");
                return Results.Json(
                    ErrorEnvelope.Create(
                        code: "USER_BANNED",
                        message: "Hesabınız moderasyon kararıyla kapatılmış. İtiraz için destek kanallarını kullanın.",
                        correlationId: Guid.NewGuid().ToString()),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            // RBAC (Faz 14): rol çözümü → token'a "app_role" claim (least privilege).
            var accessToken = tokens.CreateAccessToken(appUserId.Value, devUsers.GetRole(appUserId.Value));
            Application.Observability.GatewayMetrics.LoginAttempt("ok");
            return Results.Ok(new { accessToken, tokenType = "Bearer" });
        }).RequireRateLimiting(RateLimitSetup.AuthPolicy);

        return app;
    }
}
