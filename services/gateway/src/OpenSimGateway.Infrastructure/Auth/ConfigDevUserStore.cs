using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Auth;

namespace OpenSimGateway.Infrastructure.Auth;

/// <summary>
/// Development ortamı için yapılandırmadan okunan dev kullanıcı deposu.
/// Kimlik doğrulama girişimleri loglanırken KULLANICI ADI ve PAROLA yazılmaz —
/// yalnızca sonuç (prompts/02 kabul: "Token, password, caps URL loglanmaz").
/// </summary>
public sealed class ConfigDevUserStore(IOptions<DevAuthOptions> options, ILogger<ConfigDevUserStore> logger) : IDevUserStore
{
    private readonly DevAuthOptions _options = options.Value;

    public Guid? VerifyCredentials(string username, string password)
    {
        var user = _options.Users.FirstOrDefault(u =>
            string.Equals(u.Username, username, StringComparison.Ordinal) &&
            string.Equals(u.Password, password, StringComparison.Ordinal));

        if (user is null)
        {
            // Kimlik bilgileri (kullanıcı adı/parola) loglanmaz.
            logger.LogInformation("Dev kimlik doğrulama başarısız (Development).");
            return null;
        }

        logger.LogInformation("Dev kimlik doğrulama başarılı: AppUserId: {AppUserId} (Development)", user.AppUserId);
        return user.AppUserId;
    }

    /// <summary>RBAC rolü (Faz 14): config'ten; bilinmeyen kullanıcı → "user" (least privilege).</summary>
    public string GetRole(Guid appUserId)
    {
        var user = _options.Users.FirstOrDefault(u => u.AppUserId == appUserId);
        return user?.Role is "moderator" or "admin" ? user.Role : "user";
    }
}
