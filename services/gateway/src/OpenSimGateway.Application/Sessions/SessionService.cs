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
