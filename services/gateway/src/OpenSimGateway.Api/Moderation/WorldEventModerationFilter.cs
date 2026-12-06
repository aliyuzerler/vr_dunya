using OpenSimGateway.Application.Moderation;
using OpenSimGateway.Application.Ports;

namespace OpenSimGateway.Api.Moderation;

/// <summary>
/// Olay hattı moderasyon filtresi implementasyonu (Faz 14): singleton'dır;
/// çağrı başına scope açıp scoped <see cref="PrivacyService"/> ile çalışır
/// (cache'li IModerationPolicy sayesinde hot-path'te DB sorgusu yapılmaz).
/// Hata durumunda güvenli taraf: KAPALI (false) — filtre hatası chat'i
/// bloklamak için değil, istismarı önlemek içindir; hata loglanır.
/// </summary>
public sealed class WorldEventModerationFilter(IServiceScopeFactory scopeFactory) : IWorldEventModerationFilter
{
    public async Task<bool> IsChatVisibleAsync(Guid recipientAppUserId, Guid senderAppUserId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
            return await privacy.IsChatVisibleAsync(recipientAppUserId, senderAppUserId, cancellationToken);
        }
        catch (Exception)
        {
            // Filtre hatasında olayı sessizce geçirme: güvenli taraf reddi.
            return false;
        }
    }

    public async Task<bool> CanSeeOnlineStatusAsync(Guid subjectAppUserId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
            return await privacy.CanSeeOnlineStatusAsync(subjectAppUserId, cancellationToken);
        }
        catch (Exception)
        {
            return false; // gizlilik hatasında durum sızmaz
        }
    }

    public async Task<bool> CanSendFriendRequestAsync(Guid senderAppUserId, Guid recipientAppUserId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
            return await privacy.CanSendFriendRequestAsync(senderAppUserId, recipientAppUserId, cancellationToken);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
