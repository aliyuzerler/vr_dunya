using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using LibreMetaverse;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Ports;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// GERÇEK OpenSimulator grid adapter'ı (Faz 03 — LibreMetaverse 3.5.0):
/// oturum başına bir <c>GridClient</c> ile login/logout (docs/03 "Authentication /
/// login" + "Logout / session cleanup" P0). Protokol yükü (LLUDP circuit, caps,
/// retransmission) tamamen LibreMetaverse'e emanettir; ikinci bir UDP stack yazılmaz
/// (AGENTS.md §5).
///
/// Kayıt yaşam döngüsü: başarılı login → registry'de tutulur; EndGridConnectionAsync
/// → logout + Dispose. Adapter SINGLETON olarak kaydedilmelidir (registry süreç
/// ömründedir; WS bağlantıları istek kapsamlarını aşar).
///
/// Log kuralı (AGENTS.md §5 + docs/04): login URI'si, seed capability URL'leri,
/// circuit code, session key, parola ve agent kimliği loglara YAZILMAZ — yalnız
/// oturum kimliği + sonuç kodu (LoggingRedactionTests + GridLoginIntegrationTests
/// güvencesi).
/// </summary>
public sealed class LibreMetaverseSessionAdapter(
    IOptions<OpenSimAdapterOptions> options,
    IOpenSimCredentialStore credentialStore,
    ILogger<LibreMetaverseSessionAdapter> logger) : IOpenSimSessionAdapter
{
    private readonly OpenSimAdapterOptions _options = options.Value;

    // Oturum kimliği → canlı GridClient (agent oturumu). Süreç ömrü boyunca yaşar.
    private readonly ConcurrentDictionary<Guid, GridClient> _sessions = new();

    public async Task<GridConnectionResult> BeginGridConnectionAsync(
        Guid sessionId,
        Guid appUserId,
        string openSimGridId,
        CancellationToken cancellationToken = default)
    {
        // 1) Yapılandırma: login URI yoksa bağlantı iddiası yok (değer uydurulmaz).
        if (string.IsNullOrWhiteSpace(_options.LoginUri))
        {
            logger.LogInformation(
                "Grid bağlantısı yok: OpenSim:LoginUri yapılandırılmamış: SessionId: {SessionId}",
                sessionId);
            return GridConnectionResult.NotAvailable;
        }

        // 2) Grid kimliği: Faz 03'te tek varsayılan grid vardır (kayıt defteri Faz 04+).
        if (!string.Equals(openSimGridId, _options.DefaultGridId, StringComparison.Ordinal))
        {
            logger.LogInformation(
                "Bilinmeyen grid kimliği (Faz 03: tek varsayılan grid): SessionId: {SessionId} | Grid: {GridId}",
                sessionId, openSimGridId);
            return GridConnectionResult.NotAvailable;
        }

        // 3) Eşzamanlı agent oturumu üst sınırı (docs/02 R9).
        if (_sessions.Count >= _options.MaxConcurrentGridSessions)
        {
            logger.LogWarning(
                "Eşzamanlı grid oturumu üst sınırına ulaşıldı: Sınır: {Limit} | SessionId: {SessionId}",
                _options.MaxConcurrentGridSessions, sessionId);
            return GridConnectionResult.LimitReached;
        }

        // 4) Sunucu tarafındaki hesap eşlemesi (docs/02: credential istemciden alınmaz).
        var credentials = credentialStore.Resolve(appUserId, openSimGridId);
        if (credentials is null)
        {
            logger.LogInformation(
                "Kullanıcının bağlı OpenSim hesabı yok: SessionId: {SessionId} | AppUserId: {AppUserId}",
                sessionId, appUserId);
            return GridConnectionResult.NotAvailable;
        }

        // 5) Login (LibreMetaverse): oturum başına yeni GridClient.
        var client = new GridClient();
        try
        {
            var loginParams = client.Network.DefaultLoginParams(
                credentials.FirstName, credentials.LastName, credentials.Password,
                _options.Channel, _options.Version);
            loginParams.URI = _options.LoginUri;
            loginParams.Start = "last";

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.LoginTimeoutSeconds));

            bool loggedIn;
            try
            {
                loggedIn = await client.Network.LoginAsync(loginParams, timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Yalnızca kendi login zaman aşımımız tetiklendi (arayan taraf iptal etmedi).
                logger.LogWarning(
                    "Grid login zaman aşımı: SessionId: {SessionId} | Sınır: {TimeoutSeconds} sn",
                    sessionId, _options.LoginTimeoutSeconds);
                return GridConnectionResult.TemporarilyFailed;
            }
            catch (Exception ex) when (ex is SocketException or HttpRequestException or TaskCanceledException)
            {
                // Ağ katmanı hatası: geçici kabul edilir (yeniden denenebilir).
                logger.LogWarning(
                    "Grid login ağ hatası: SessionId: {SessionId} | İstisna tipi: {ExceptionType}",
                    sessionId, ex.GetType().Name);
                return GridConnectionResult.TemporarilyFailed;
            }

            if (!loggedIn)
            {
                // Grid reddetti (ör. kimlik bilgileri kabul edilmedi). LibreMetaverse 3.5.0
                // LoginStatus'ta reddin NEDENİNİ ayırt eden kod yoktur (Failed = -1 tek olumsuz
                // değer — yansımayla doğrulandı); kurtarılamaz kabul edilir (Faz 04'te gözden
                // geçirilir). Hata metni loglanmaz (grid metni değişkendir; parola sızıntısı
                // riski sıfır kalır).
                logger.LogWarning(
                    "Grid login reddedildi: SessionId: {SessionId} | LoginStatusCode: {StatusCode}",
                    sessionId, client.Network.LoginStatusCode);
                return GridConnectionResult.Rejected;
            }

            // Başarılı: agent oturumu registry'ye alınır. Agent kimliği yalnız domain'e
            // taşınır; loglara yazılmaz.
            _sessions[sessionId] = client;
            logger.LogInformation(
                "Grid oturumu bağlandı: SessionId: {SessionId} | Grid: {GridId}",
                sessionId, openSimGridId);
            return GridConnectionResult.Connected(client.Self.AgentID.ToString());
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task EndGridConnectionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryRemove(sessionId, out var client))
        {
            return; // idempotent: bu oturum için canlı grid bağlantısı yok
        }

        try
        {
            // Düzgün logout: server'a CloseCircuit gönderilir, caps kapanır (docs/03 P0).
            // Logout kendi iç zaman aşımıyla sınırlanır; WS kapanışını bloklamaz.
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            await client.Network.LogoutAsync(timeoutCts.Token).ConfigureAwait(false);
            logger.LogInformation("Grid oturumu düzgünce kapatıldı: SessionId: {SessionId}", sessionId);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Grid logout hatası (oturum yine kapatılır): SessionId: {SessionId} | İstisna tipi: {ExceptionType}",
                sessionId, ex.GetType().Name);
        }
        finally
        {
            client.Dispose();
        }
    }

    /// <summary>Test gözlemi (InternalsVisibleTo): canlı grid oturum sayısı.</summary>
    internal int ActiveSessionCount => _sessions.Count;
}
