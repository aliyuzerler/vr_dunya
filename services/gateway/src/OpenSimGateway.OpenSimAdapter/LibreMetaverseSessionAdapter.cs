using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using LibreMetaverse;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.WorldEvents;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// Canlı agent oturumu (adapter kaydı): grid istemcisi + olay köprüsü. Köprü,
/// login öncesi bağlanır (SimConnected login sırasında gelir) ve logout'ta
/// ayrılır; localId → UUID izleme tablosu köprüyle yaşar.
/// </summary>
internal sealed record ActiveGridSession(GridClient Client, LibreMetaverseEventBridge Bridge);

/// <summary>
/// GERÇEK OpenSimulator grid adapter'ı (Faz 03: login/logout; Faz 04: olay köprüsü
/// + komut yürütme): oturum başına bir <c>GridClient</c>. Protokol yükü (LLUDP
/// circuit, caps, retransmission) tamamen LibreMetaverse'e emanettir; ikinci bir
/// UDP stack yazılmaz (AGENTS.md §5). Normalleştirilmiş olaylar köprü aracılığıyla
/// oturumun olay havuzuna akar; istemci komutları (allowlist) burada yürütülür.
///
/// Kayıt yaşam döngüsü: başarılı login → registry'de tutulur; EndGridConnectionAsync
/// → köprü ayrılır + logout + Dispose. Adapter SINGLETON olarak kaydedilmelidir
/// (registry süreç ömründedir; WS bağlantıları istek kapsamlarını aşar).
///
/// Log kuralı (AGENTS.md §5 + docs/04): login URI'si, seed capability URL'leri,
/// circuit code, session key, parola, agent kimliği ve sohbet içeriği loglara
/// YAZILMAZ — yalnız oturum kimliği + sonuç kodu (LoggingRedactionTests +
/// GridLoginIntegrationTests güvencesi).
/// </summary>
public sealed class LibreMetaverseSessionAdapter(
    IOptions<OpenSimAdapterOptions> options,
    IOpenSimCredentialStore credentialStore,
    ILogger<LibreMetaverseSessionAdapter> logger) : IOpenSimSessionAdapter
{
    private readonly OpenSimAdapterOptions _options = options.Value;

    // Oturum kimliği → canlı agent oturumu. Süreç ömrü boyunca yaşar.
    private readonly ConcurrentDictionary<Guid, ActiveGridSession> _sessions = new();

    public async Task<GridConnectionResult> BeginGridConnectionAsync(
        Guid sessionId,
        Guid appUserId,
        string openSimGridId,
        IWorldEventSink events,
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

        // 5) Login (LibreMetaverse): oturum başına yeni GridClient + olay köprüsü.
        //    Köprü login ÖNCESİ bağlanır: SimConnected/region.joined login sırasında gelir.
        var client = new GridClient();
        var bridge = new LibreMetaverseEventBridge(client, sessionId, events, logger);
        try
        {
            bridge.Attach();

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
                // değer — yansımayla doğrulandı); kurtarılamaz kabul edilir. Hata metni
                // loglanmaz (grid metni değişkendir; parola sızıntısı riski sıfır kalır).
                logger.LogWarning(
                    "Grid login reddedildi: SessionId: {SessionId} | LoginStatusCode: {StatusCode}",
                    sessionId, client.Network.LoginStatusCode);
                return GridConnectionResult.Rejected;
            }

            // Başarılı: agent oturumu registry'ye alınır. Agent kimliği yalnız domain'e
            // taşınır; loglara yazılmaz.
            _sessions[sessionId] = new ActiveGridSession(client, bridge);
            logger.LogInformation(
                "Grid oturumu bağlandı: SessionId: {SessionId} | Grid: {GridId}",
                sessionId, openSimGridId);
            return GridConnectionResult.Connected(client.Self.AgentID.ToString());
        }
        catch
        {
            bridge.Dispose();
            client.Dispose();
            throw;
        }
    }

    public async Task EndGridConnectionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryRemove(sessionId, out var session))
        {
            return; // idempotent: bu oturum için canlı grid bağlantısı yok
        }

        try
        {
            // Önce olay akışı kapatılır (logout sırasında gelen olaylar gönderilmez).
            session.Bridge.Dispose();

            // Düzgün logout: server'a CloseCircuit gönderilir, caps kapanır (docs/03 P0).
            // Logout kendi iç zaman aşımıyla sınırlanır; WS kapanışını bloklamaz.
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));
            await session.Client.Network.LogoutAsync(timeoutCts.Token).ConfigureAwait(false);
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
            session.Client.Dispose();
        }
    }

    public Task<CommandOutcome> ExecuteCommandAsync(
        Guid sessionId,
        WorldCommand command,
        CancellationToken cancellationToken = default)
    {
        // Komut yalnızca bu oturumun canlı grid bağlantısında yürütülür (ownership
        // WorldCommandService'te kontrol edildi; burada oturum kaynağı aranır).
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            return Task.FromResult(CommandOutcome.NotActive);
        }

        try
        {
            var outcome = command switch
            {
                AvatarMoveCommand move => ExecuteMove(session.Client, move),
                AvatarLookCommand look => ExecuteLook(session.Client, look),
                ChatSendCommand chat => ExecuteChat(session.Client, chat),
                HeartbeatCommand => CommandOutcome.Accepted, // yalnız etkinlik damgası; grid'e gitmez
                _ => CommandOutcome.Unsupported,
            };
            if (outcome == CommandOutcome.Accepted)
            {
                // Sohbet içeriği ve hareket verisi loglanmaz (docs/04): yalnız tür.
                logger.LogDebug(
                    "Komut yürütüldü: SessionId: {SessionId} | Tür: {Type}",
                    sessionId, command.Type);
            }
            return Task.FromResult(outcome);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Komut yürütme hatası: SessionId: {SessionId} | Tür: {Type} | İstisna tipi: {ExceptionType}",
                sessionId, command.Type, ex.GetType().Name);
            return Task.FromResult(CommandOutcome.Failed);
        }
    }

    /// <summary>Hareket bayrakları (basılı tutma semantiği): her komut tam bayrak kümesini yazar (idempotent).</summary>
    private static CommandOutcome ExecuteMove(GridClient client, AvatarMoveCommand command)
    {
        var movement = client.Self.Movement;
        movement.AtPos = command.Forward;
        movement.AtNeg = command.Backward;
        movement.LeftPos = command.Left;
        movement.LeftNeg = command.Right;
        movement.UpPos = command.Up;
        movement.UpNeg = command.Down;
        movement.AlwaysRun = command.Run;
        movement.Fly = command.Fly;
        movement.SendUpdate();
        return CommandOutcome.Accepted;
    }

    /// <summary>Bakış: -1..1 yön oranı → dönüş/eğim bayrakları (basılı tutma semantiği).</summary>
    private static CommandOutcome ExecuteLook(GridClient client, AvatarLookCommand command)
    {
        var movement = client.Self.Movement;
        movement.TurnLeft = command.Yaw < 0;
        movement.TurnRight = command.Yaw > 0;
        movement.PitchPos = command.Pitch > 0;
        movement.PitchNeg = command.Pitch < 0;
        movement.SendUpdate();
        return CommandOutcome.Accepted;
    }

    /// <summary>Yerel sohbet (kanal 0): içerik loglanmaz.</summary>
    private static CommandOutcome ExecuteChat(GridClient client, ChatSendCommand command)
    {
        var chatType = Enum.TryParse<ChatType>(command.ChatType, out var parsed) ? parsed : ChatType.Normal;
        client.Self.Chat(command.Message, 0, chatType);
        return CommandOutcome.Accepted;
    }

    /// <summary>Test gözlemi (InternalsVisibleTo): canlı grid oturum sayısı.</summary>
    internal int ActiveSessionCount => _sessions.Count;
}
