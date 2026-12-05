using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Ports;

namespace OpenSimGateway.Infrastructure.Auth;

/// <summary>
/// Development: app kullanıcısı → yapılandırmadaki bağlı OpenSim hesabı eşlemesi
/// (DevAuth kullanıcı bloğu — Faz 03). Kimlik bilgileri loglanmaz; yalnız sonuç.
/// Faz 03 kısıtı: tek varsayılan grid; kayıt defteri Faz 04+.
/// </summary>
public sealed class ConfigOpenSimCredentialStore(
    IOptions<DevAuthOptions> options,
    ILogger<ConfigOpenSimCredentialStore> logger) : IOpenSimCredentialStore
{
    private readonly DevAuthOptions _options = options.Value;

    public OpenSimCredentials? Resolve(Guid appUserId, string openSimGridId)
    {
        var user = _options.Users.FirstOrDefault(u => u.AppUserId == appUserId);
        if (user?.OpenSim is null)
        {
            logger.LogInformation(
                "Kullanıcıya bağlı OpenSim hesabı yok: AppUserId: {AppUserId} | Grid: {GridId} (Development)",
                appUserId, openSimGridId);
            return null;
        }

        logger.LogInformation(
            "Bağlı OpenSim hesabı bulundu: AppUserId: {AppUserId} | Grid: {GridId} (Development; kimlik bilgileri loglanmaz)",
            appUserId, openSimGridId);
        return new OpenSimCredentials(user.OpenSim.FirstName, user.OpenSim.LastName, user.OpenSim.Password);
    }
}

/// <summary>
/// Üretim: hesap bağlama akışı henüz yok (Faz 05+); hiçbir kullanıcıya bağlı OpenSim
/// hesabı dönmeyen dürüst depo. Sahte bağlantı üretmez.
/// </summary>
public sealed class EmptyOpenSimCredentialStore : IOpenSimCredentialStore
{
    public OpenSimCredentials? Resolve(Guid appUserId, string openSimGridId) => null;
}
