using Microsoft.Extensions.Logging;
using OpenSimGateway.Domain.Moderation;

namespace OpenSimGateway.Application.Moderation;

/// <summary>Moderasyon iş kuralı ihlali (HTTP'ye sözleşmeli kodla taşınır).</summary>
public sealed class ModerationException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// Moderasyon senaryoları (Faz 14 — prompts/14 Görev 1, 2, 6, 8): rapor, block,
/// mute, ban, vaka işleme, itiraz. RBAC ucu (moderator uçları) Api katmanında
/// authorization policy ile kapatılır — service iş mantığını denetler:
/// her yaptırım bir VAKAYA bağlıdır + audit trail'e yazılır (keyfi erişim engeli).
/// </summary>
public sealed class ModerationService(
    IModerationRepository moderation,
    IModerationPolicy policy,
    ILogger<ModerationService> logger)
{
    /// <summary>Şikâyet raporu: yeni vaka açar (reason katalogtan; serbest gerekçe kodu yok).</summary>
    public async Task<ModerationCase> ReportAsync(
        Guid reporterAppUserId,
        ModerationTargetType targetType,
        Guid? targetAppUserId,
        string? targetReference,
        ModerationReasonCode reasonCode,
        string description,
        CancellationToken cancellationToken = default)
    {
        if (description.Length > 2000)
        {
            throw new ModerationException("VALIDATION_FAILED", "Açıklama en fazla 2000 karakter olabilir.");
        }

        var now = DateTimeOffset.UtcNow;
        var moderationCase = ModerationCase.Open(
            reporterAppUserId, targetType, targetAppUserId, targetReference ?? string.Empty, reasonCode, description, now);
        await moderation.AddCaseAsync(moderationCase, cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Rapor alındı: Case: {CaseId} | Tür: {TargetType} | Gerekçe: {Reason} | Bildiren: {Reporter}",
            moderationCase.Id, targetType, reasonCode, reporterAppUserId);
        return moderationCase;
    }

    /// <summary>Kullanıcının kendi raporları + durumları (şeffaflık).</summary>
    public Task<IReadOnlyList<ModerationCase>> ListMyReportsAsync(
        Guid reporterAppUserId, CancellationToken cancellationToken = default) =>
        moderation.ListCasesForReporterAsync(reporterAppUserId, 50, cancellationToken);

    /// <summary>Moderatör kuyruğu (RBAC: uçta moderator policy; service yalnız listeler).</summary>
    public Task<IReadOnlyList<ModerationCase>> ListCasesAsync(
        ModerationCaseStatus? status, CancellationToken cancellationToken = default) =>
        moderation.ListCasesAsync(status, 100, cancellationToken);

    /// <summary>Vakanın işlem zinciri (audit trail — yalnız moderatör uçlarından).</summary>
    public Task<IReadOnlyList<ModerationAction>> ListCaseActionsAsync(
        Guid caseId, CancellationToken cancellationToken = default) =>
        moderation.ListActionsForCaseAsync(caseId, cancellationToken);

    /// <summary>
    /// Moderatör vaka eylemi (Görev 6+8): her eylem vaka + zorunlu not ile
    /// audit trail'e yazılır. Yaptırımlar (Mute/Ban) aynı transaction'da uygulanır.
    /// Least privilege: moderatör SADECE eylem uygular — kullanıcı verisini
    /// okuyamaz/değiştiremez (böyle uç yoktur).
    /// </summary>
    public async Task<ModerationAction> ActOnCaseAsync(
        Guid moderatorAppUserId,
        Guid caseId,
        ModerationActionKind actionKind,
        ModerationReasonCode? reasonCode,
        string notes,
        DateTimeOffset? banUntil,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            throw new ModerationException("VALIDATION_FAILED", "İşlem notu zorunludur (keyfi işlem yapılamaz).");
        }

        var moderationCase = await moderation.FindCaseAsync(caseId, cancellationToken)
            ?? throw new ModerationException("CASE_NOT_FOUND", "Vaka bulunamadı.");

        // Itiraz incelemesi: Appealed durumu → yeniden eylem alınabilir (Resolve/Unban/Dismiss).
        var reviewable = moderationCase.Status
            is ModerationCaseStatus.Open
            or ModerationCaseStatus.UnderReview
            or ModerationCaseStatus.Actioned
            or ModerationCaseStatus.Appealed;
        if (!reviewable)
        {
            throw new ModerationException("CASE_CLOSED", "Kapatılmış vaka üzerinde işlem alınamaz.");
        }

        var now = DateTimeOffset.UtcNow;
        ModerationAction action;
        switch (actionKind)
        {
            case ModerationActionKind.Claim:
                moderationCase.Assign(moderatorAppUserId, now);
                break;

            case ModerationActionKind.Note:
                moderationCase.Assign(moderatorAppUserId, now);
                break;

            case ModerationActionKind.Mute when moderationCase.TargetAppUserId is { } target:
                // Moderatör mute'u: süreli sohbet yasağı (BanScope.ChatOnly) —
                // hedefin mesajları herkese kapalı; giriş serbest kalır.
                moderationCase.Assign(moderatorAppUserId, now);
                moderationCase.MarkActioned(now);
                await moderation.AddBanAsync(
                    BanRecord.Ban(target, reasonCode ?? moderationCase.ReasonCode, caseId, BanScope.ChatOnly,
                        banUntil ?? now.AddDays(1), now), cancellationToken);
                break;

            case ModerationActionKind.Ban when moderationCase.TargetAppUserId is { } target:
                if ((await moderation.ListActiveBansForUserAsync(target, cancellationToken))
                    .Any(b => b.Scope == BanScope.Full))
                {
                    throw new ModerationException("ALREADY_BANNED", "Kullanıcı zaten banlı.");
                }

                moderationCase.Assign(moderatorAppUserId, now);
                moderationCase.MarkActioned(now);
                await moderation.AddBanAsync(
                    BanRecord.Ban(target, reasonCode ?? moderationCase.ReasonCode, caseId, BanScope.Full, banUntil, now),
                    cancellationToken);
                break;

            case ModerationActionKind.Unmute when moderationCase.TargetAppUserId is { } target:
                var chatBan = (await moderation.ListActiveBansForUserAsync(target, cancellationToken))
                    .FirstOrDefault(b => b.Scope == BanScope.ChatOnly);
                if (chatBan is not null)
                {
                    chatBan.Revoke(now);
                }

                break;

            case ModerationActionKind.Unban when moderationCase.TargetAppUserId is { } target:
                var existingBan = await moderation.FindActiveBanAsync(target, cancellationToken);
                if (existingBan is null)
                {
                    throw new ModerationException("NOT_BANNED", "Kullanıcı banlı değil.");
                }

                existingBan.Revoke(now);
                break;

            case ModerationActionKind.Dismiss:
                moderationCase.Assign(moderatorAppUserId, now);
                moderationCase.MarkDismissed(now);
                break;

            case ModerationActionKind.Resolve:
                moderationCase.Assign(moderatorAppUserId, now);
                moderationCase.MarkResolved(now);
                break;

            default:
                // Mute/Ban hedef kullanıcı bilgisi olmayan vakada uygulanamaz.
                throw new ModerationException("ACTION_INAPPLICABLE", "Bu eylem bu vaka türüne uygulanamaz (hedef kullanıcı yok).");
        }

        var recorded = await moderation.ExecuteTransactionAsync(async ct =>
        {
            var audit = ModerationAction.Record(caseId, moderatorAppUserId, actionKind, reasonCode, notes, now);
            await moderation.AddActionAsync(audit, ct);
            await moderation.SaveChangesAsync(ct);
            return audit;
        }, cancellationToken);

        // Yaptırım hedefinin önbelleğini düşür (mute anında etkili olsun).
        if (moderationCase.TargetAppUserId is { } affected)
        {
            policy.Invalidate(affected);
        }

        logger.LogInformation(
            "Moderatör eylemi: Case: {CaseId} | Eylem: {Action} | Moderatör: {Moderator} | Not uzunluğu: {NotesLength}",
            caseId, actionKind, moderatorAppUserId, notes.Length);
        return recorded;
    }

    /// <summary>
    /// Yaptırıma itiraz (appeal — Görev 1): yalnız yaptırımın HEDEFİ yapabilir;
    /// vaka Actioned durumuna döner (moderatör yeniden inceler).
    /// </summary>
    public async Task<ModerationCase> FileAppealAsync(
        Guid appellantAppUserId,
        Guid caseId,
        string appealText,
        CancellationToken cancellationToken = default)
    {
        var moderationCase = await moderation.FindCaseAsync(caseId, cancellationToken)
            ?? throw new ModerationException("CASE_NOT_FOUND", "Vaka bulunamadı.");

        if (moderationCase.TargetAppUserId != appellantAppUserId)
        {
            // Başkasının vakasına itiraz edilemez: vaka onun için "yok"tur.
            throw new ModerationException("CASE_NOT_FOUND", "Vaka bulunamadı.");
        }

        try
        {
            moderationCase.FileAppeal(appealText, DateTimeOffset.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            throw new ModerationException("APPEAL_NOT_ALLOWED", ex.Message);
        }
        catch (ArgumentException ex)
        {
            throw new ModerationException("VALIDATION_FAILED", ex.Message);
        }

        await moderation.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Itiraz alındı: Case: {CaseId} | Kullanıcı: {AppUserId}", caseId, appellantAppUserId);
        return moderationCase;
    }

    // ── Block / mute (self-servis kullanıcı güvenliği — Görev 1) ─────────

    public async Task BlockAsync(Guid appUserId, Guid blockedAppUserId, CancellationToken cancellationToken = default)
    {
        if (appUserId == blockedAppUserId)
        {
            throw new ModerationException("VALIDATION_FAILED", "Kendini engelleyemezsin.");
        }

        if (await moderation.FindBlockAsync(appUserId, blockedAppUserId, cancellationToken) is not null)
        {
            return; // idempotent
        }

        await moderation.AddBlockAsync(UserBlock.Block(appUserId, blockedAppUserId, DateTimeOffset.UtcNow), cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);
        policy.Invalidate(appUserId);
        logger.LogInformation("Engelleme: {AppUserId} → {BlockedAppUserId}", appUserId, blockedAppUserId);
    }

    public async Task UnblockAsync(Guid appUserId, Guid blockedAppUserId, CancellationToken cancellationToken = default)
    {
        var block = await moderation.FindBlockAsync(appUserId, blockedAppUserId, cancellationToken);
        if (block is null)
        {
            return; // idempotent
        }

        await moderation.RemoveBlockAsync(block, cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);
        policy.Invalidate(appUserId);
    }

    public Task<IReadOnlyList<UserBlock>> ListBlocksAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        moderation.ListBlocksAsync(appUserId, cancellationToken);

    public async Task MuteAsync(Guid appUserId, Guid mutedAppUserId, CancellationToken cancellationToken = default)
    {
        if (appUserId == mutedAppUserId)
        {
            throw new ModerationException("VALIDATION_FAILED", "Kendini sessize alamazsın.");
        }

        if (await moderation.FindMuteAsync(appUserId, mutedAppUserId, cancellationToken) is not null)
        {
            return;
        }

        await moderation.AddMuteAsync(UserMute.Mute(appUserId, mutedAppUserId, DateTimeOffset.UtcNow), cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);
        policy.Invalidate(appUserId);
        logger.LogInformation("Sessize alma: {AppUserId} → {MutedAppUserId}", appUserId, mutedAppUserId);
    }

    public async Task UnmuteAsync(Guid appUserId, Guid mutedAppUserId, CancellationToken cancellationToken = default)
    {
        var mute = await moderation.FindMuteAsync(appUserId, mutedAppUserId, cancellationToken);
        if (mute is null)
        {
            return;
        }

        await moderation.RemoveMuteAsync(mute, cancellationToken);
        await moderation.SaveChangesAsync(cancellationToken);
        policy.Invalidate(appUserId);
    }

    public Task<IReadOnlyList<UserMute>> ListMutesAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        moderation.ListMutesAsync(appUserId, cancellationToken);

    /// <summary>Aktif ban denetimi (login/WS girişi): banlı kullanıcı giremez.</summary>
    public async Task<BanRecord?> GetActiveBanAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var ban = await moderation.FindActiveBanAsync(appUserId, cancellationToken);
        return ban is not null && ban.IsActive(DateTimeOffset.UtcNow) ? ban : null;
    }
}
