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
        app.MapPost("/dev/login", async ([FromBody] DevLoginRequest request, IDevUserStore devUsers, ITokenService tokens) =>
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
                return Results.Json(
                    ErrorEnvelope.Create(
                        code: "INVALID_CREDENTIALS",
                        message: "Kullanıcı adı veya parola hatalı.",
                        correlationId: Guid.NewGuid().ToString()),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var accessToken = tokens.CreateAccessToken(appUserId.Value);
            return Results.Ok(new { accessToken, tokenType = "Bearer" });
        }).RequireRateLimiting(RateLimitSetup.AuthPolicy);

        return app;
    }
}
