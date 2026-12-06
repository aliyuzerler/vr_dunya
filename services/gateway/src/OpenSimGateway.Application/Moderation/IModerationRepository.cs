using OpenSimGateway.Domain.Moderation;

namespace OpenSimGateway.Application.Moderation;

/// <summary>
/// Moderasyon/gizlilik veri portu (Faz 14). EF implementasyonu Infrastructure'da.
/// Yaptırım yazımları (ban/mute) vaka eylemiyle AYNI DB transaction'ında
/// yürütülür: vaka dışı yaptırım uygulanamaz (keyfi erişim engeli — Görev 8).
/// </summary>
public interface IModerationRepository
{
    // ── Şikâyetler / vakalar ──────────────────────────────────────────────
    Task<ModerationCase?> FindCaseAsync(Guid caseId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModerationCase>> ListCasesAsync(ModerationCaseStatus? status, int take, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModerationCase>> ListCasesForReporterAsync(Guid reporterAppUserId, int take, CancellationToken cancellationToken = default);

    Task AddCaseAsync(ModerationCase moderationCase, CancellationToken cancellationToken = default);

    // ── Moderatör audit trail (değişmez) ─────────────────────────────────
    Task AddActionAsync(ModerationAction action, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ModerationAction>> ListActionsForCaseAsync(Guid caseId, CancellationToken cancellationToken = default);

    // ── Block / mute (kullanıcı güvenliği) ───────────────────────────────
    Task<UserBlock?> FindBlockAsync(Guid appUserId, Guid blockedAppUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserBlock>> ListBlocksAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default);

    Task RemoveBlockAsync(UserBlock block, CancellationToken cancellationToken = default);

    Task<UserMute?> FindMuteAsync(Guid appUserId, Guid mutedAppUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserMute>> ListMutesAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default);

    Task RemoveMuteAsync(UserMute mute, CancellationToken cancellationToken = default);

    // ── Ban (giriş engeli) ───────────────────────────────────────────────
    /// <summary>Kullanıcının şu an GEÇERLİ ban kaydı (yoksa null; süresi dolmuş/iptal edilmiş sayılmaz).</summary>
    Task<BanRecord?> FindActiveBanAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BanRecord>> ListActiveBansForUserAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task AddBanAsync(BanRecord ban, CancellationToken cancellationToken = default);

    // ── Gizlilik ayarları ────────────────────────────────────────────────
    Task<PrivacySettings?> FindPrivacySettingsAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task AddPrivacySettingsAsync(PrivacySettings settings, CancellationToken cancellationToken = default);

    // ── Hesap silme talebi ───────────────────────────────────────────────
    Task<AccountDeletionRequest?> FindPendingDeletionRequestAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task AddDeletionRequestAsync(AccountDeletionRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kullanıcı verilerini anonimleştirir (hesap silme): gizlilik ayarları
    /// sıfırlanır, block/mute kayıtları temizlenir. Ekonomi kayıtları (ledger)
    /// değişmez kalır — yasal saklama (PHASE-14 §retention).
    /// </summary>
    Task AnonymizeUserAsync(Guid appUserId, CancellationToken cancellationToken = default);

    // ── Atomiklik ────────────────────────────────────────────────────────
    Task<T> ExecuteTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Hot-path moderasyon politikası (Faz 14): chat/presence/arkadaşlık teklifi
/// FİLTRELERİ her olayda sorgulanır — implementasyon kısa TTL önbellekle
/// çalışır (IModerationRepository'yi per-event sorgulatmaz).
/// </summary>
public interface IModerationPolicy
{
    /// <summary>
    /// Alıcının görünüm politikası: engellediği/sessize aldığı kullanıcılar +
    /// gizlilik ayarları (cache'li anlık görüntü; ~30 sn TTL).
    /// </summary>
    Task<ModerationPolicySnapshot> GetSnapshotAsync(Guid appUserId, CancellationToken cancellationToken = default);

    /// <summary>Gönderenin moderatör sohbet yasağı (ChatOnly ban) var mı — mesaj yayılmaz.</summary>
    Task<bool> IsChatSuppressedAsync(Guid senderAppUserId, CancellationToken cancellationToken = default);

    /// <summary>Block/mute/privacy/ban değişiminde önbelleği düşürür (yazma yolları çağırır).</summary>
    void Invalidate(Guid appUserId);
}

/// <summary>Bir kullanıcının moderasyon/gizlilik anlık görüntüsü (hot-path okuma).</summary>
public sealed record ModerationPolicySnapshot(
    IReadOnlySet<Guid> BlockedUserIds,
    IReadOnlySet<Guid> MutedUserIds,
    Domain.Moderation.DirectMessagePermission DirectMessagePermission,
    bool ShowOnlineStatus,
    bool ShowLocation);
