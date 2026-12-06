using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Store;
using OpenSimGateway.Domain.Moderation;

namespace OpenSimGateway.Application.Moderation;

/// <summary>
/// Hesap senaryoları (Faz 14 — prompts/14 Görev 5): veri dışa aktarma
/// (KVKK/GDPR taşınabilirlik) + hesap silme talebi (anonimleştirme akışı).
/// Ekonomi kayıtları (değişmez ledger) saklanır; kişisel görünümlü veriler
/// (gizlilik ayarları, block/mute listeleri) anonimleştirilir (PHASE-14 §retention).
/// </summary>
public sealed class AccountService(
    IModerationRepository moderation,
    IStoreRepository store,
    ILogger<AccountService> logger)
{
    /// <summary>
    /// Kullanıcı verisinin dışa aktarılması (JSON; REST ucu ham döner).
    /// Yalnız kullanıcının KENDİ verisi — başkasının verisi sızdırılamaz.
    /// </summary>
    public async Task<AccountExport> ExportUserDataAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var settings = await moderation.FindPrivacySettingsAsync(appUserId, cancellationToken);
        var blocks = await moderation.ListBlocksAsync(appUserId, cancellationToken);
        var mutes = await moderation.ListMutesAsync(appUserId, cancellationToken);
        var reports = await moderation.ListCasesForReporterAsync(appUserId, 50, cancellationToken);
        var wallet = await store.FindWalletAsync(appUserId, cancellationToken);
        var entitlements = await store.ListAllEntitlementsForUserAsync(appUserId, cancellationToken);
        var activeBan = await moderation.FindActiveBanAsync(appUserId, cancellationToken);

        return new AccountExport(
            AppUserId: appUserId,
            Privacy: settings is null
                ? null
                : new PrivacyExport(
                    (DirectMessagePermission)settings.AllowDirectMessages,
                    settings.ShowOnlineStatus,
                    settings.FriendListVisibility,
                    settings.ShowLocation),
            Blocks: blocks.Select(b => new BlockExport(b.BlockedAppUserId, b.CreatedAt)).ToList(),
            Mutes: mutes.Select(m => new MutedUserExport(m.MutedAppUserId, m.CreatedAt)).ToList(),
            ReportsFiled: reports.Select(r => new ReportExport(r.Id, r.TargetType.ToString(), r.ReasonCode.ToString(), r.Status.ToString(), r.CreatedAt)).ToList(),
            Wallet: wallet is null ? null : new WalletExport(wallet.Balance, wallet.Currency),
            Entitlements: entitlements
                .Where(e => e.RevokedAt is null)
                .Select(e => new EntitlementExport(e.ProductId, e.GrantedAt))
                .ToList(),
            ActiveBan: activeBan is null
                ? null
                : new BanExport(activeBan.ReasonCode.ToString(), activeBan.Scope.ToString(), activeBan.BannedUntil, activeBan.CaseId));
    }

    /// <summary>
    /// Hesap silme talebi: bekleme süresiyle planlanır (vazgeçme penceresi).
    /// Süre bitmeden anonimleştirme uygulanamaz (yanlışlıkla/kötü niyetle tetiklenemez).
    /// </summary>
    public async Task<AccountDeletionRequest> RequestDeletionAsync(Guid appUserId, TimeSpan gracePeriod, CancellationToken cancellationToken = default)
    {
        if (await moderation.FindPendingDeletionRequestAsync(appUserId, cancellationToken) is not null)
        {
            throw new ModerationException("DELETION_ALREADY_SCHEDULED", "Silme talebi zaten bekliyor.");
        }

        var now = DateTimeOffset.UtcNow;
        var request = AccountDeletionRequest.Schedule(appUserId, now + gracePeriod, now);
        await moderation.AddDeletionRequestAsync(request, cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Hesap silme talebi: AppUserId: {AppUserId} | Bitiş: {GraceEnds}", appUserId, request.GracePeriodEndsAt);
        return request;
    }

    /// <summary>Silme talebini vazgeçme (bekleme süresi içinde).</summary>
    public async Task CancelDeletionAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var request = await moderation.FindPendingDeletionRequestAsync(appUserId, cancellationToken)
            ?? throw new ModerationException("DELETION_REQUEST_NOT_FOUND", "Bekleyen silme talebi yok.");

        try
        {
            request.Cancel(DateTimeOffset.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            throw new ModerationException("DELETION_NOT_CANCELLABLE", ex.Message);
        }

        await moderation.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Silme talebi vazgeçildi: AppUserId: {AppUserId}", appUserId);
    }

    /// <summary>
    /// Bekleyen talebi uygular: anonimleştirme. Bekleme süresi DOLMUŞ olmalı
    /// (Complete alanı denetler); değişmez ekonomi kayıtları saklanır.
    /// </summary>
    public async Task CompleteDeletionAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var request = await moderation.FindPendingDeletionRequestAsync(appUserId, cancellationToken)
            ?? throw new ModerationException("DELETION_REQUEST_NOT_FOUND", "Bekleyen silme talebi yok.");

        try
        {
            request.Complete(DateTimeOffset.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            throw new ModerationException("DELETION_GRACE_NOT_ELAPSED", ex.Message);
        }

        await moderation.ExecuteTransactionAsync(async ct =>
        {
            await moderation.AnonymizeUserAsync(appUserId, ct);
            await moderation.SaveChangesAsync(ct);
            return 0;
        }, cancellationToken);

        logger.LogInformation("Hesap anonimleştirildi: AppUserId: {AppUserId}", appUserId);
    }

    public Task<AccountDeletionRequest?> GetPendingDeletionRequestAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        moderation.FindPendingDeletionRequestAsync(appUserId, cancellationToken);
}

// ── Dışa aktarma görünümü (ham JSON; PHASE-14 §retention) ────────────────

public sealed record AccountExport(
    Guid AppUserId,
    PrivacyExport? Privacy,
    IReadOnlyList<BlockExport> Blocks,
    IReadOnlyList<MutedUserExport> Mutes,
    IReadOnlyList<ReportExport> ReportsFiled,
    WalletExport? Wallet,
    IReadOnlyList<EntitlementExport> Entitlements,
    BanExport? ActiveBan);

public sealed record PrivacyExport(
    DirectMessagePermission AllowDirectMessages,
    bool ShowOnlineStatus,
    FriendListVisibility FriendListVisibility,
    bool ShowLocation);

public sealed record BlockExport(Guid BlockedAppUserId, DateTimeOffset BlockedAt);

public sealed record MutedUserExport(Guid MutedAppUserId, DateTimeOffset MutedAt);

public sealed record ReportExport(Guid CaseId, string TargetType, string ReasonCode, string Status, DateTimeOffset FiledAt);

public sealed record WalletExport(decimal Balance, string Currency);

public sealed record EntitlementExport(Guid ProductId, DateTimeOffset GrantedAt);

public sealed record BanExport(string ReasonCode, string Scope, DateTimeOffset? BannedUntil, Guid CaseId);
