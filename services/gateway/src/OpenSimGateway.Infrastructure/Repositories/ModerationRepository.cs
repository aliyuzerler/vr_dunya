using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OpenSimGateway.Application.Moderation;
using OpenSimGateway.Domain.Moderation;
using OpenSimGateway.Infrastructure.Persistence;

namespace OpenSimGateway.Infrastructure.Repositories;

/// <summary>
/// Moderasyon/gizlilik EF repository'si (Faz 14). Ban sorguları aktiflik
/// (RevokedAt + BannedUntil) filtresiyle çalışır; login denetimi yalnız
/// <see cref="BanScope.Full"/> kayıtlarına bakar (ChatOnly = sohbet yasağı).
/// </summary>
public sealed class ModerationRepository(GatewayDbContext db) : IModerationRepository
{
    public Task<ModerationCase?> FindCaseAsync(Guid caseId, CancellationToken cancellationToken = default) =>
        db.ModerationCases.SingleOrDefaultAsync(c => c.Id == caseId, cancellationToken);

    public async Task<IReadOnlyList<ModerationCase>> ListCasesAsync(ModerationCaseStatus? status, int take, CancellationToken cancellationToken = default)
    {
        // Sıralama istemci tarafında: SQLite DateTimeOffset ORDER BY desteklemez;
        // moderatör kuyruğu ≤ take satırla sınırlıdır (varsayılan 100).
        var items = await db.ModerationCases.AsNoTracking()
            .Where(c => status == null || c.Status == status)
            .ToListAsync(cancellationToken);
        return items
            .OrderBy(c => c.Status == ModerationCaseStatus.Open ? 0 : 1)
            .ThenBy(c => c.CreatedAt)
            .Take(take)
            .ToList();
    }

    public async Task<IReadOnlyList<ModerationCase>> ListCasesForReporterAsync(Guid reporterAppUserId, int take, CancellationToken cancellationToken = default)
    {
        // Sıralama istemci tarafında: SQLite DateTimeOffset ORDER BY desteklemez.
        var items = await db.ModerationCases.AsNoTracking()
            .Where(c => c.ReporterAppUserId == reporterAppUserId)
            .ToListAsync(cancellationToken);
        return items.OrderByDescending(c => c.CreatedAt).Take(take).ToList();
    }

    public async Task AddCaseAsync(ModerationCase moderationCase, CancellationToken cancellationToken = default) =>
        await db.ModerationCases.AddAsync(moderationCase, cancellationToken);

    public async Task AddActionAsync(ModerationAction action, CancellationToken cancellationToken = default) =>
        await db.ModerationActions.AddAsync(action, cancellationToken);

    public async Task<IReadOnlyList<ModerationAction>> ListActionsForCaseAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        var items = await db.ModerationActions.AsNoTracking()
            .Where(a => a.CaseId == caseId)
            .ToListAsync(cancellationToken);
        return items.OrderBy(a => a.CreatedAt).ToList();
    }

    public Task<UserBlock?> FindBlockAsync(Guid appUserId, Guid blockedAppUserId, CancellationToken cancellationToken = default) =>
        db.UserBlocks.SingleOrDefaultAsync(b => b.AppUserId == appUserId && b.BlockedAppUserId == blockedAppUserId, cancellationToken);

    public async Task<IReadOnlyList<UserBlock>> ListBlocksAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        await db.UserBlocks.AsNoTracking().Where(b => b.AppUserId == appUserId).ToListAsync(cancellationToken);

    public async Task AddBlockAsync(UserBlock block, CancellationToken cancellationToken = default) =>
        await db.UserBlocks.AddAsync(block, cancellationToken);

    public Task RemoveBlockAsync(UserBlock block, CancellationToken cancellationToken = default)
    {
        db.UserBlocks.Remove(block);
        return Task.CompletedTask;
    }

    public Task<UserMute?> FindMuteAsync(Guid appUserId, Guid mutedAppUserId, CancellationToken cancellationToken = default) =>
        db.UserMutes.SingleOrDefaultAsync(m => m.AppUserId == appUserId && m.MutedAppUserId == mutedAppUserId, cancellationToken);

    public async Task<IReadOnlyList<UserMute>> ListMutesAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        await db.UserMutes.AsNoTracking().Where(m => m.AppUserId == appUserId).ToListAsync(cancellationToken);

    public async Task AddMuteAsync(UserMute mute, CancellationToken cancellationToken = default) =>
        await db.UserMutes.AddAsync(mute, cancellationToken);

    public Task RemoveMuteAsync(UserMute mute, CancellationToken cancellationToken = default)
    {
        db.UserMutes.Remove(mute);
        return Task.CompletedTask;
    }

    public async Task<BanRecord?> FindActiveBanAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        // Login denetimi: yalnız TAM ban (ChatOnly sohbet yasağı girişi engellemez).
        // SQLite DateTimeOffset KARŞILAŞTIRMASI çeviremez: aktiflik istemci tarafında.
        var now = DateTimeOffset.UtcNow;
        // Tracked: Unban yolu Revoke + SaveChanges ile kalıcılaştırır.
        var candidates = await db.Bans
            .Where(b => b.AppUserId == appUserId && b.Scope == BanScope.Full && b.RevokedAt == null)
            .ToListAsync(cancellationToken);
        return candidates.FirstOrDefault(b => b.BannedUntil is null || b.BannedUntil > now);
    }

    public async Task<IReadOnlyList<BanRecord>> ListActiveBansForUserAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var items = await db.Bans.AsNoTracking()
            .Where(b => b.AppUserId == appUserId && b.RevokedAt == null)
            .ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        return items.Where(b => b.BannedUntil == null || b.BannedUntil > now).ToList();
    }

    public async Task AddBanAsync(BanRecord ban, CancellationToken cancellationToken = default) =>
        await db.Bans.AddAsync(ban, cancellationToken);

    public Task<PrivacySettings?> FindPrivacySettingsAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        db.PrivacySettings.SingleOrDefaultAsync(p => p.AppUserId == appUserId, cancellationToken);

    public async Task AddPrivacySettingsAsync(PrivacySettings settings, CancellationToken cancellationToken = default) =>
        await db.PrivacySettings.AddAsync(settings, cancellationToken);

    public Task<AccountDeletionRequest?> FindPendingDeletionRequestAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        db.DeletionRequests.SingleOrDefaultAsync(d =>
            d.AppUserId == appUserId && d.Status == DeletionRequestStatus.Scheduled, cancellationToken);

    public async Task AddDeletionRequestAsync(AccountDeletionRequest request, CancellationToken cancellationToken = default) =>
        await db.DeletionRequests.AddAsync(request, cancellationToken);

    /// <summary>
    /// Anonimleştirme: gizlilik ayarları varsayılana döner, block/mute
    /// kayıtları temizlenir. Ledger/orders değişmez kalır (yasal saklama);
    /// moderation_actions audit zinciri de saklanır (denetlenebilirlik).
    /// </summary>
    public async Task AnonymizeUserAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var settings = await db.PrivacySettings.SingleOrDefaultAsync(p => p.AppUserId == appUserId, cancellationToken);
        if (settings is null)
        {
            // Ayar satırı hiç yoksa: anonim (tam kapalı) satır oluştur.
            settings = PrivacySettings.Defaults(appUserId, DateTimeOffset.UtcNow);
            db.PrivacySettings.Add(settings);
        }

        settings.Update(
            DirectMessagePermission.None, showOnlineStatus: false,
            FriendListVisibility.Private, showLocation: false, DateTimeOffset.UtcNow);

        var blocks = await db.UserBlocks.Where(b => b.AppUserId == appUserId).ToListAsync(cancellationToken);
        db.UserBlocks.RemoveRange(blocks);
        var mutes = await db.UserMutes.Where(m => m.AppUserId == appUserId).ToListAsync(cancellationToken);
        db.UserMutes.RemoveRange(mutes);
    }

    public async Task<T> ExecuteTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await operation(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);
}
