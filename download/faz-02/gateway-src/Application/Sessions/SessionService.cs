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
    /// <summary>Yeni oturum açar: domain kaydı + adapter'a grid bağlantı isteği.</summary>
    public async Task<AppSession> OpenSessionAsync(Guid appUserId, string openSimGridId, CancellationToken cancellationToken = default)
    {
        var session = AppSession.Start(appUserId, openSimGridId, DateTimeOffset.UtcNow);

        // Adapter'a grid bağlantısı bildirilir (Faz 02'de daima NotAvailable döner —
        // Null adapter açıkça etiketlidir; gerçek bağlantı Faz 03'te gelir).
        var outcome = await openSimAdapter.BeginGridConnectionAsync(session.Id, openSimGridId, cancellationToken);
        if (outcome is GridConnectionOutcome.NotAvailable)
        {
            session.MarkGridConnectionFailed(DateTimeOffset.UtcNow);
        }

        await repository.AddAsync(session, cancellationToken);
        await repository.SaveAsync(cancellationToken);

        logger.LogInformation(
            "Oturum açıldı: SessionId: {SessionId} | AppUserId: {AppUserId} | Grid: {GridId} | Sonuç: {Outcome}",
            session.Id, appUserId, openSimGridId, outcome);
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

    /// <summary>Oturumu kapatır (WS bağlantısı düştüğünde çağrılır).</summary>
    public async Task CloseSessionAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default)
    {
        var session = await repository.FindForOwnerAsync(sessionId, ownerAppUserId, cancellationToken);
        if (session is null)
        {
            return; // idempotent: olmayan/yetkisiz oturum için sessizce çık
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
