using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.WorldEvents;
using OpenSimGateway.Domain.Sessions;

namespace OpenSimGateway.Application.Sessions;

/// <summary>
/// Oturum kullanım senaryoları: WS bağlantısında oturum açma/kapatma ve
/// ownership denetimli sorgulama. Grid bağlantısını OpenSimAdapter port'u
/// üzerinden başlatır (Faz 03: gerçek login/logout; Faz 04: olay havuzu da
/// adapter'a devredilir).
/// </summary>
public sealed class SessionService(
    ISessionRepository repository,
    IOpenSimSessionAdapter openSimAdapter,
    ILogger<SessionService> logger)
{
    /// <summary>
    /// Yeni oturum açar: domain kaydı + adapter'a grid bağlantısı isteği.
    /// Adapter gerçek grid'e login olur; başarılıysa normalleştirilmiş olayları
    /// <paramref name="events"/> havuzuna yayınlamaya başlar (Faz 04). Sonuç
    /// oturum durum makinesine işlenir (Connected → Active, Rejected → Failed,
    /// diğerleri → AwaitingGrid).
    /// </summary>
    public async Task<AppSession> OpenSessionAsync(Guid appUserId, string openSimGridId, IWorldEventSink events, CancellationToken cancellationToken = default)
    {
        var session = AppSession.Start(appUserId, openSimGridId, DateTimeOffset.UtcNow);

        // Adapter'a grid bağlantısı bildirilir (Faz 03: LibreMetaverse login;
        // Faz 04: olay köprüsü bu havuza yayınlar).
        // Grid kimlik bilgileri adapter'ın kendi deposundan çözülür; istemciden alınmaz.
        var result = await openSimAdapter.BeginGridConnectionAsync(session.Id, appUserId, openSimGridId, events, cancellationToken);
        switch (result.Outcome)
        {
            case GridConnectionOutcome.Connected:
                session.MarkGridConnectionSucceeded(result.AgentId, DateTimeOffset.UtcNow);
                break;
            case GridConnectionOutcome.Rejected:
                session.MarkGridConnectionRejected(DateTimeOffset.UtcNow);
                break;
            case GridConnectionOutcome.NotAvailable:
            case GridConnectionOutcome.TemporarilyFailed:
            case GridConnectionOutcome.LimitReached:
                session.MarkGridConnectionFailed(DateTimeOffset.UtcNow);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(result.Outcome), result.Outcome, "Bilinmeyen grid bağlantı sonucu.");
        }

        // Kalıcılık hatası grid oturumunu YALNIZ BIRAKMAMALI (sızıntı: probe bulgusu —
        // DB düşünce kaydedilemeyen oturum grid'te açık kalır). Kayıt başarısızsa
        // grid bağlantısı kapatılır ve hata çağırana iletilir (yutulmaz).
        try
        {
            await repository.AddAsync(session, cancellationToken);
            await repository.SaveAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Oturum kalıcılığa yazılamadı; grid bağlantısı kapatılıyor: SessionId: {SessionId}",
                session.Id);
            await SafeEndGridSessionAsync(session.Id, cancellationToken);
            throw;
        }

        logger.LogInformation(
            "Oturum açıldı: SessionId: {SessionId} | AppUserId: {AppUserId} | Grid: {GridId} | Sonuç: {Outcome}",
            session.Id, appUserId, openSimGridId, result.Outcome);
        return session;
    }

    /// <summary>
    /// Ownership denetimli oturum getirme. Oturum yoksa YA DA başka bir kullanıcıya
    /// aitse null döner — çağıran taraf her iki durumu da 404 olarak dışa açar
    /// (varlık sızıntısı engellenir).
    /// </summary>
    public async Task<AppSession?> GetSessionForOwnerAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        var session = await repository.FindForOwnerAsync(sessionId, ownerAppUserId, cancellationToken);
        if (session is null)
        {
            // Başkasının oturumuna erişim denemesi de bilgi sızdırmaz biçimde aynı yoldan döner.
            logger.LogInformation("Oturum bulunamadı veya kullanıcıya ait değil: SessionId: {SessionId}", sessionId);
        }
        return session;
    }

    /// <summary>Kullanıcının oturum listesi (en yeni önce).</summary>
    public async Task<IReadOnlyList<AppSessionDto>> ListSessionsAsync(Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        var sessions = await repository.ListForOwnerAsync(ownerAppUserId, cancellationToken: cancellationToken);
        return sessions.Select(AppSessionDto.From).ToList();
    }

    /// <summary>
    /// WS bağlantısı düştü ama grid bağlantısı yaşamaya devam ediyor (Faz 12 —
    /// prompts/12 Görev 5): oturum hemen KAPANMAZ; grace süresi içinde aynı
    /// sessionId ile dönülürse resume edilir. Grace'i aşan askılar tembelce
    /// kapatılır (aşağıdaki sweep — her WS açılışı ve resume denemesinde).
    /// </summary>
    public async Task SuspendSessionAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        AppSession? session = null;
        try
        {
            session = await repository.FindForOwnerAsync(sessionId, ownerAppUserId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Oturum kalıcılıktan okunamadı (suspend yine denenir): SessionId: {SessionId}", sessionId);
        }

        if (session is null)
        {
            return; // bilinmeyen/yetkisiz oturum: sessizce bırak
        }

        session.Suspend(DateTimeOffset.UtcNow);
        try
        {
            await repository.SaveAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Suspend kalıcılığa yazılamadı: SessionId: {SessionId}", sessionId);
        }

        logger.LogInformation(
            "Oturum askıya alındı (grace içinde resume edilebilir): SessionId: {SessionId} | AppUserId: {AppUserId}",
            sessionId, ownerAppUserId);
    }

    /// <summary>
    /// WS açılışı (Faz 12): verilen sessionId resume edilebilirse grid bağlantısı
    /// KORUNARAK yeniden kullanılır (resume = true); edilemiyorsa (yok/sahip değil/
    /// grace aşımı/bağlantı düşmüş) yeni oturum açılır (resume = false — güvenli
    /// re-login). Grace aşımı askılar da burada kapatılır (tembil sweep).
    /// </summary>
    public async Task<(AppSession Session, bool Resumed)> ResumeOrOpenSessionAsync(
        Guid appUserId,
        string openSimGridId,
        Guid? resumeSessionId,
        TimeSpan reconnectGrace,
        IWorldEventSink events,
        CancellationToken cancellationToken = default)
    {
        if (resumeSessionId is { } resumeId && reconnectGrace > TimeSpan.Zero)
        {
            var grace = reconnectGrace;
            var now = DateTimeOffset.UtcNow;
            await SweepExpiredSuspendedAsync(appUserId, grace, now, cancellationToken).ConfigureAwait(false);

            AppSession? candidate = null;
            try
            {
                candidate = await repository.FindForOwnerAsync(resumeId, appUserId, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Resume adayı okunamadı; yeni oturum açılacak: SessionId: {SessionId}", resumeId);
            }

            if (candidate is not null && candidate.IsResumable(grace, now))
            {
                var resumed = await openSimAdapter.TryResumeGridConnectionAsync(resumeId, events, cancellationToken).ConfigureAwait(false);
                if (resumed)
                {
                    candidate.MarkResumed(now);
                    try
                    {
                        await repository.SaveAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Resume kalıcılığa yazılamadı (oturum yine resume edildi): SessionId: {SessionId}", resumeId);
                    }

                    logger.LogInformation(
                        "Oturum RESUME edildi (grid bağlantısı korundu): SessionId: {SessionId} | AppUserId: {AppUserId}",
                        resumeId, appUserId);
                    return (candidate, true);
                }

                // Adapter'da bağlantı yok: askı boş — gerçek kapanış + yeni login.
                await CloseSessionAsync(resumeId, appUserId, cancellationToken).ConfigureAwait(false);
                logger.LogInformation("Resume başarısız (grid bağlantısı yok); yeni oturum açılıyor: SessionId: {SessionId}", resumeId);
            }
        }

        var session = await OpenSessionAsync(appUserId, openSimGridId, events, cancellationToken).ConfigureAwait(false);
        return (session, false);
    }

    /// <summary>
    /// Grace'i aşmış askıda oturumları kapatır (grid logout dahil — kimlik
    /// sızıntısı/oturum sızıntısı yok: prompts/12 "Session/credential leak yok").
    /// Tembil temizlik: yeni WS açılışlarında çağrılır.
    /// </summary>
    private async Task SweepExpiredSuspendedAsync(Guid appUserId, TimeSpan grace, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlyList<AppSession> suspended;
        try
        {
            suspended = (await repository.ListForOwnerAsync(appUserId, cancellationToken: cancellationToken).ConfigureAwait(false))
                .Where(s => s.Status == SessionStatus.Active && s.ReconnectState == ReconnectState.Pending)
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Askı sweep'i okunamadı (atlandı): AppUserId: {AppUserId}", appUserId);
            return;
        }

        foreach (var session in suspended)
        {
            // Grace içinde olanlar değil, yalnız AŞMIŞ olanlar kapanır.
            if (session.IsResumable(grace, now))
            {
                continue;
            }

            logger.LogInformation("Grace aşımı: askıda oturum kapatılıyor: SessionId: {SessionId}", session.Id);
            await CloseSessionAsync(session.Id, appUserId, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Oturumu kapatır (WS bağlantısı düştüğünde çağrılır): önce grid oturumu
    /// düzgünce kapatılır (LibreMetaverse logout — docs/03 "Logout / session
    /// cleanup" P0), sonra oturum kaydı Closed yapılır. Grid logout'u ve kalıcılık
    /// hatası oturum kapanışını ENGELLEMEMELİ (probe bulgusu: DB düşünce logout
    /// atlanırsa grid oturumu sızar); hatalar yutulmaz, uyarıyla loglanır.
    /// </summary>
    public async Task CloseSessionAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        AppSession? session = null;
        var repositoryFailed = false;
        try
        {
            session = await repository.FindForOwnerAsync(sessionId, ownerAppUserId, cancellationToken);
        }
        catch (Exception ex)
        {
            // Kalıcılık okunamıyor (ör. DB yok): kapanış yine denenir — kayıt tutulamazsa
            // grid logout'u atlamak sızıntı üretir (hata loglanır, yutulmaz).
            repositoryFailed = true;
            logger.LogWarning(ex, "Oturum kalıcılıktan okunamadı; kapanış yine uygulanır: SessionId: {SessionId}", sessionId);
        }

        if (session is null && !repositoryFailed)
        {
            return; // idempotent: kesin olmayan/yetkisiz oturum için sessizce çık
        }

        await SafeEndGridSessionAsync(sessionId, cancellationToken);

        if (session is not null)
        {
            session.Close(DateTimeOffset.UtcNow);
            try
            {
                await repository.SaveAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Kapanış kalıcılığa yazılamadı (oturum yine kapalı sayılır): SessionId: {SessionId}", sessionId);
            }
        }

        logger.LogInformation("Oturum kapatıldı: SessionId: {SessionId} | AppUserId: {AppUserId} | Kalıcı: {Persisted}",
            sessionId, ownerAppUserId, session is not null);
    }

    /// <summary>Grid logout'unu en iyi çabayla uygular (idempotent; hatalar loglanır).</summary>
    private async Task SafeEndGridSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        try
        {
            await openSimAdapter.EndGridConnectionAsync(sessionId, cancellationToken);
        }
        catch (Exception ex)
        {
            // Grid logout'u başarısız olsa da app oturumu kapatılır; grid tarafındaki
            // kopuşu OpenSim kendi oturum zaman aşımıyla temizler (Faz 04'te izlenir).
            logger.LogWarning(ex, "Grid oturumu kapatılırken hata: SessionId: {SessionId}", sessionId);
        }
    }

    /// <summary>WS kalp atışı/etkinlik damgası.</summary>
    public async Task TouchSessionAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        var session = await repository.FindForOwnerAsync(sessionId, ownerAppUserId, cancellationToken);
        if (session is null)
        {
            return;
        }
        session.Touch(DateTimeOffset.UtcNow);
        await repository.SaveAsync(cancellationToken);
    }
}
