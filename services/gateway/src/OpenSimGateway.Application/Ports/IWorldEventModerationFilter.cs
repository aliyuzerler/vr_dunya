namespace OpenSimGateway.Application.Ports;

/// <summary>
/// Olay hattı moderasyon filtresi (Faz 14 — prompts/14 Görev 4):
/// WS dünya olayları (chat, presence, arkadaşlık teklifi) bu denetimden geçer.
/// SINGLETON-güvenli olmalıdır: çağrı başına gerekli scope'u kendisi açar
/// (Api implementasyonu IServiceScopeFactory ile PrivacyService'i çözer).
///
/// Politika: block → chat + arkadaşlık teklifi kesilir; mute → yalnız chat
/// görünürlüğü; ShowOnlineStatus=false → presence olayları iletilmez;
/// moderatör sohbet yasağı (ChatOnly ban) → herkese kapalı chat yayını.
/// </summary>
public interface IWorldEventModerationFilter
{
    /// <summary>Gönderenin mesajı alıcıya görünür mü (block/mute/sohbet yasağı).</summary>
    Task<bool> IsChatVisibleAsync(Guid recipientAppUserId, Guid senderAppUserId, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının çevrimiçi durumu presence olarak iletilebilir mi (gizlilik ayarı).</summary>
    Task<bool> CanSeeOnlineStatusAsync(Guid subjectAppUserId, CancellationToken cancellationToken = default);

    /// <summary>Gönderen bu kullanıcıya arkadaşlık teklifi gönderebilir mi (block).</summary>
    Task<bool> CanSendFriendRequestAsync(Guid senderAppUserId, Guid recipientAppUserId, CancellationToken cancellationToken = default);
}
