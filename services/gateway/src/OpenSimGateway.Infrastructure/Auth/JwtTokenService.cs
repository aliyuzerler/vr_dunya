using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenSimGateway.Application.Auth;

namespace OpenSimGateway.Infrastructure.Auth;

/// <summary>
/// HS256 imzalı kısa ömürlü JWT access token üretimi/çözümlemesi.
/// Token ya da kimlik bilgisi hiçbir koşulda loglanmaz (prompts/02 kabul;
/// denetimi LoggingRedactionTests yapar).
/// </summary>
public sealed class JwtTokenService(IOptions<AuthOptions> options, ILogger<JwtTokenService> logger) : ITokenService
{
    private readonly AuthOptions _options = options.Value;

    public string CreateAccessToken(Guid appUserId, string role = "user")
    {
        var normalizedRole = role is "moderator" or "admin" ? role : "user";
        var now = DateTimeOffset.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            NotBefore = now.UtcDateTime,
            IssuedAt = now.UtcDateTime,
            Expires = now.AddMinutes(_options.AccessTokenLifetimeMinutes).UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_options.SigningKey)),
                SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [ClaimTypes.NameIdentifier] = appUserId.ToString(),
                ["app_user_id"] = appUserId.ToString(),
                // RBAC (Faz 14): rol claim'i — authorization policy'ler bunu denetler.
                ["app_role"] = normalizedRole,
            },
        };

        var handler = new JsonWebTokenHandler();
        var token = handler.CreateToken(descriptor);
        // Not: token değeri loglanmaz; yalnız kullanıcı kimliği.
        logger.LogInformation("Access token üretildi: AppUserId: {AppUserId} | Ömür (dk): {Lifetime}", appUserId, _options.AccessTokenLifetimeMinutes);
        return token;
    }

    public async Task<Guid?> GetAppUserIdFromToken(string accessToken)
    {
        var handler = new JsonWebTokenHandler();
        var validationParameters = new TokenValidationParameters
        {
            ValidIssuer = _options.Issuer,
            ValidAudience = _options.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_options.SigningKey)),
            ValidateIssuerSigningKey = true,
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(_options.ClockSkewMinutes),
        };

        try
        {
            var result = await handler.ValidateTokenAsync(accessToken, validationParameters);
            if (!result.IsValid)
            {
                return null;
            }
            var claim = result.ClaimsIdentity.FindFirst("app_user_id") ?? result.ClaimsIdentity.FindFirst(ClaimTypes.NameIdentifier);
            return Guid.TryParse(claim?.Value, out var id) ? id : null;
        }
        catch (SecurityTokenValidationException ex)
        {
            // Hata ayrıntısı (token içeriği) loglanmaz; yalnızca hata tipi.
            logger.LogWarning("Token doğrulanamadı: {ErrorType}", ex.GetType().Name);
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
