using Microsoft.Extensions.Logging;
using OpenSimGateway.Domain.Moderation;

namespace OpenSimGateway.Application.Moderation;

/// <summary>
/// Gizlilik senaryoları (Faz 14 — prompts/14 Görev 4): ayar okuma/yazma +
/// politika denetimleri (DM izni / çevrimiçi durum / arkadaş görünürlüğü /
/// konum). Politika denetimleri REST uçları ve WS köprüsü tarafından
/// kullanılır; sorgu başına cache'li anlık görüntüden çalışır.
/// </summary>
public sealed class PrivacyService(
    IModerationRepository moderation,
    IModerationPolicy policy,
    ILogger<PrivacyService> logger)
{
    public async Task<PrivacySettings> GetOrCreateSettingsAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var settings = await moderation.FindPrivacySettingsAsync(appUserId, cancellationToken);
        if (settings is not null)
        {
            return settings;
        }

        settings = PrivacySettings.Defaults(appUserId, DateTimeOffset.UtcNow);
        await moderation.AddPrivacySettingsAsync(settings, cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);
        return settings;
    }

    public async Task<PrivacySettings> UpdateSettingsAsync(
        Guid appUserId,
        DirectMessagePermission allowDirectMessages,
        bool showOnlineStatus,
        FriendListVisibility friendListVisibility,
        bool showLocation,
        CancellationToken cancellationToken = default)
    {
        var settings = await GetOrCreateSettingsAsync(appUserId, cancellationToken);
        settings.Update(allowDirectMessages, showOnlineStatus, friendListVisibility, showLocation, DateTimeOffset.UtcNow);
        await moderation.SaveChangesAsync(cancellationToken);
        policy.Invalidate(appUserId);
        logger.LogInformation(
            "Gizlilik ayarı güncellendi: AppUserId: {AppUserId} | DM: {Dm} | Online: {Online} | Arkadaş listesi: {Friends} | Konum: {Location}",
            appUserId, allowDirectMessages, showOnlineStatus, friendListVisibility, showLocation);
        return settings;
    }

    /// <summary>
    /// Sohbet görünürlüğü denetimi (köprü OnChat filtresi): gönderen alıcının
    /// block/mute listesindeyse ya da gönderenin moderatör sohbet yasağı
    /// (ChatOnly ban) varsa mesaj alıcıya İLETİLMEZ.
    /// </summary>
    public async Task<bool> IsChatVisibleAsync(
        Guid recipientAppUserId,
        Guid senderAppUserId,
        CancellationToken cancellationToken = default)
    {
        if (recipientAppUserId == senderAppUserId)
        {
            return true; // kendi mesajı
        }

        var snapshot = await policy.GetSnapshotAsync(recipientAppUserId, cancellationToken);
        if (snapshot.BlockedUserIds.Contains(senderAppUserId) || snapshot.MutedUserIds.Contains(senderAppUserId))
        {
            return false;
        }

        return !await policy.IsChatSuppressedAsync(senderAppUserId, cancellationToken);
    }

    /// <summary>
    /// Çevrimiçi durum görünürlüğü (köprü friends.online/offline filtresi):
    /// kullanıcının ShowOnlineStatus=false ise presence olayı iletilmez.
    /// </summary>
    public async Task<bool> CanSeeOnlineStatusAsync(Guid subjectAppUserId, CancellationToken cancellationToken = default)
    {
        var snapshot = await policy.GetSnapshotAsync(subjectAppUserId, cancellationToken);
        return snapshot.ShowOnlineStatus;
    }

    /// <summary>
    /// Doğrudan mesaj izni (DM): gönderenin hedefe DM atabilmesi. Block her
    /// durumda reddeder; izin ayarı kalan trafiği belirler (DM kanalı bu fazda
    /// YOK — sözleşme hazır: ileride DM akışında bu denetim kullanılır).
    /// </summary>
    public async Task<bool> CanDirectMessageAsync(
        Guid senderAppUserId,
        Guid recipientAppUserId,
        bool areFriends,
        CancellationToken cancellationToken = default)
    {
        if (senderAppUserId == recipientAppUserId)
        {
            return false; // kendine DM yok
        }

        var snapshot = await policy.GetSnapshotAsync(recipientAppUserId, cancellationToken);
        if (snapshot.BlockedUserIds.Contains(senderAppUserId))
        {
            return false; // politika: block DM'i her durumda keser
        }

        return snapshot.DirectMessagePermission switch
        {
            DirectMessagePermission.Everyone => true,
            DirectMessagePermission.Friends => areFriends,
            DirectMessagePermission.None => false,
            _ => false,
        };
    }

    /// <summary>Arkadaşlık teklifi denetimi: bloklu kullanıcıya teklif reddedilir.</summary>
    public async Task<bool> CanSendFriendRequestAsync(
        Guid senderAppUserId,
        Guid recipientAppUserId,
        CancellationToken cancellationToken = default)
    {
        if (senderAppUserId == recipientAppUserId)
        {
            return false;
        }

        var snapshot = await policy.GetSnapshotAsync(recipientAppUserId, cancellationToken);
        return !snapshot.BlockedUserIds.Contains(senderAppUserId);
    }
}
