using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Domain.Sessions;

namespace OpenSimGateway.Application.Sessions;

/// <summary>
/// Oturum kullanım senaryoları (Faz 02): WS bağlantısında oturum açma/kapatma ve
/// ownership denetimli sorgulama. Grid bağlantısını OpenSimAdapter port'u üzerinden
/// başlatır (Faz 02'de NullAdapter: bağlantı kurulamaz, oturum beklemede kalır).
/// </summary>
public sealed class SessionService(
    ISessionRepository repository,
    IOpenSimSessionAdapter openSimAdapter,
    ILogger<SessionService> logger)
{
    /// <summary>
    /// Yeni oturum açar: domain kaydı + adapter'a grid bağlantısı isteği.
    /// Faz 03: gerçek adapter grid'e login olur; sonuç oturum durum makinesine
    /// işlenir (Connected → Active, Rejected → Failed, diğerleri → AwaitingGrid).
    /// </summary>
    public async Task<AppSession> OpenSessionAsync(Guid appUserId, string openSimGridId, CancellationToken cancellationToken = default)
    {
        var session = AppSession.Start(appUserId, openSimGridId, DateTimeOffset.UtcNow);

        // Adapter'a grid bağlantısı bildirilir (Faz 03: LibreMetaverse login).
        // Grid kimlik bilgileri adapter'ın kendi deposundan çözülür; istemciden alınmaz.
        var result = await openSimAdapter.BeginGridConnectionAsync(session.Id, appUserId, openSimGridId, cancellationToken);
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

        await repository.AddAsync(session, cancellationToken);
        await repository.SaveAsync(cancellationToken);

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
    /// cleanup" P0), sonra oturum kaydı Closed yapılır. Logout başarısız olsa
    /// bile oturum kapanır; hata yutulmaz, uyarıyla loglanır.
    /// </summary>
    public async Task CloseSessionAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        var session = await repository.FindForOwnerAsync(sessionId, ownerAppUserId, cancellationToken);
        if (session is null)
        {
            return; // idempotent: olmayan/yetkisiz oturum için sessizce çık
        }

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

        session.Close(DateTimeOffset.UtcNow);
        await repository.SaveAsync(cancellationToken);
        logger.LogInformation("Oturum kapatıldı: SessionId: {SessionId} | AppUserId: {AppUserId}", session.Id, ownerAppUserId);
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
