using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using LibreMetaverse;
using LibreMetaverse.ImportExport;
using LibreMetaverse.Rendering;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Assets;
using OpenSimGateway.Application.Inventory;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.WorldEvents;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// Canlı agent oturumu (adapter kaydı): grid istemcisi + olay köprüsü. Köprü,
/// login öncesi bağlanır (SimConnected login sırasında gelir) ve logout'ta
/// ayrılır; localId → UUID izleme tablosu köprüyle yaşar.
/// </summary>
internal sealed record ActiveGridSession(GridClient Client, LibreMetaverseEventBridge Bridge, Guid AppUserId);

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
public sealed partial class LibreMetaverseSessionAdapter(
    IOptions<OpenSimAdapterOptions> options,
    IOpenSimCredentialStore credentialStore,
    ILogger<LibreMetaverseSessionAdapter> logger,
    Application.Ports.IWorldEventModerationFilter? moderationFilter = null) : IOpenSimSessionAdapter, IAssetContentSource, IInventorySource, IInventoryCacheInvalidator, Application.Ports.IAgentDirectory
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
        var bridge = new LibreMetaverseEventBridge(client, sessionId, appUserId, events, logger, this, moderationFilter);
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
            _sessions[sessionId] = new ActiveGridSession(client, bridge, appUserId);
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

        // Envanter klasör önbelleği oturumla birlikte düşer (bellek sızıntısı yok — Faz 10).
        _inventoryCache.TryRemove(sessionId, out _);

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

    /// <summary>
    /// Askıdaki oturumun grid bağlantısını yeniden kullanır (Faz 12 — prompts/12
    /// Görev 5 resume): LMV bağlantısı ve olay abonelikleri KORUNUR, olay akışı
    /// yeni havuza döner. WS koptuğunda EndGridConnectionAsync ÇAĞRILMAMIŞTIR
    /// (SessionService suspend kullanır); bağlantı yoksa false (yeni login gerekir).
    /// </summary>
    public Task<bool> TryResumeGridConnectionAsync(Guid sessionId, IWorldEventSink events, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            logger.LogInformation("Resume yok: canlı grid bağlantısı bulunamadı: SessionId: {SessionId}", sessionId);
            return Task.FromResult(false);
        }

        session.Bridge.SetSink(events);
        logger.LogInformation("Oturum resume edildi (grid bağlantısı korundu): SessionId: {SessionId}", sessionId);
        return Task.FromResult(true);
    }

    /// <summary>
    /// Teleport başarısızlık mesajını sözleşmeli hata koduna çevirir (Faz 12 Görev 6).
    /// LMV/grid mesajı serbest metindir; bilinen desenler sözleşmeli kodlara
    /// eşlenir, kalanı TELEPORT_FAILED. Heuristik olduğunu PHASE-12 §güvenlik
    /// notlar — gerçek grid mesajları env-gated testlerle rafine edilir.
    /// </summary>
    internal static string ClassifyTeleportFailure(string message)
    {
        var m = (message ?? string.Empty).ToLowerInvariant();
        if (m.Contains("full"))
        {
            return "DESTINATION_FULL";
        }
        if (m.Contains("denied") || m.Contains("banned") || m.Contains("no access"))
        {
            return "ACCESS_DENIED";
        }
        if (m.Contains("not found") || m.Contains("no region") || m.Contains("unknown region") || m.Contains("unable to find"))
        {
            return "DESTINATION_NOT_FOUND";
        }
        if (m.Contains("timed out") || m.Contains("timeout"))
        {
            return "TELEPORT_TIMEOUT";
        }
        if (m.Contains("not supported") || m.Contains("unsupported"))
        {
            return "TELEPORT_UNSUPPORTED";
        }
        if (m.Contains("grid") || m.Contains("login"))
        {
            return "GRID_UNAVAILABLE";
        }
        return "TELEPORT_FAILED";
    }

    public async Task<CommandOutcome> ExecuteCommandAsync(
        Guid sessionId,
        WorldCommand command,
        CancellationToken cancellationToken = default)
    {
        // Komut yalnızca bu oturumun canlı grid bağlantısında yürütülür (ownership
        // WorldCommandService'te kontrol edildi; burada oturum kaynağı aranır).
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            return CommandOutcome.NotActive;
        }

        try
        {
            var outcome = command switch
            {
                AvatarMoveCommand move => ExecuteMove(session.Client, move),
                AvatarLookCommand look => ExecuteLook(session.Client, look),
                ChatSendCommand chat => ExecuteChat(session.Client, chat),
                HeartbeatCommand => CommandOutcome.Accepted, // yalnız etkinlik damgası; grid'e gitmez
                FriendsOfferCommand offer => ExecuteFriendOffer(session.Client, offer),
                FriendsAcceptCommand accept => ExecuteFriendAccept(session.Client, accept),
                FriendsDeclineCommand decline => ExecuteFriendDecline(session.Client, decline),
                FriendsRemoveCommand remove => ExecuteFriendRemove(session.Client, remove),
                ObjectTouchCommand touch => ExecuteTouch(session.Client, touch),
                AvatarSitCommand sit => ExecuteSit(session.Client, sit),
                AvatarStandCommand => ExecuteStand(session.Client),
                AvatarAnimationStartCommand start => ExecuteAnimation(session.Client, start.Animation, start: true),
                AvatarAnimationStopCommand stop => ExecuteAnimation(session.Client, stop.Animation, start: false),
                DialogReplyCommand reply => ExecuteDialogReply(session.Client, reply),
                TeleportRequestCommand teleport => await ExecuteTeleportAsync(session.Client, teleport, cancellationToken),
                _ => CommandOutcome.Unsupported,
            };
            if (outcome == CommandOutcome.Accepted)
            {
                // Sohbet içeriği ve hareket verisi loglanmaz (docs/04): yalnız tür.
                logger.LogDebug(
                    "Komut yürütüldü: SessionId: {SessionId} | Tür: {Type}",
                    sessionId, command.Type);
            }
            return outcome;
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                "Komut yürütme hatası: SessionId: {SessionId} | Tür: {Type} | İstisna tipi: {ExceptionType}",
                sessionId, command.Type, ex.GetType().Name);
            return CommandOutcome.Failed;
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

    // ── Arkadaşlık komutları (Faz 09): LibreMetaverse Friends yöneticisi; UUID'ler grid'e gider, loglanmaz ──

    private static CommandOutcome ExecuteFriendOffer(GridClient client, FriendsOfferCommand command)
    {
        if (command.Message is { Length: > 0 } message)
        {
            client.Friends.OfferFriendship(new UUID(command.AgentId), message);
        }
        else
        {
            client.Friends.OfferFriendship(new UUID(command.AgentId));
        }

        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteFriendAccept(GridClient client, FriendsAcceptCommand command)
    {
        client.Friends.AcceptFriendship(new UUID(command.FriendId), new UUID(command.ImSessionId));
        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteFriendDecline(GridClient client, FriendsDeclineCommand command)
    {
        client.Friends.DeclineFriendship(new UUID(command.FriendId), new UUID(command.ImSessionId));
        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteFriendRemove(GridClient client, FriendsRemoveCommand command)
    {
        client.Friends.TerminateFriendship(new UUID(command.FriendId));
        return CommandOutcome.Accepted;
    }

    // ── Etkileşim/animasyon yürütme (Faz 11) — LibreMetaverse Self yöneticisi ──

    /// <summary>
    /// İzinli animasyon adı → OpenSim animasyon UUID eşlemesi (adapter katalog —
    /// prompts/11 §4 "OpenSim animation state eşleşmesi ayrı adapter'da tut").
    /// Yalnız <see cref="AllowedAnimations"/> ile uyumlu adlar çözülür; katalog
    /// dışı ad buraya gelmez (doğrulama katmanı eler; savunma: Unsupported).
    /// </summary>
    internal static UUID ResolveAnimationUuid(string name) => name switch
    {
        // SL/OpenSim standart UUID'leri: "wave" gesture'ı protokolde HELLO olarak bilinir.
        "wave" => Animations.HELLO,
        "dance" => Animations.DANCE1,
        _ => UUID.Zero,
    };

    /// <summary>Ters eşleme (olay tarafı): bilinen UUID → sözleşme adı; bilinmeyen → null.</summary>
    internal static string? ResolveAnimationName(UUID animation) => animation switch
    {
        var uuid when uuid == Animations.HELLO => "wave",
        var uuid when uuid == Animations.DANCE1 => "dance",
        _ => null,
    };

    private static CommandOutcome ExecuteTouch(GridClient client, ObjectTouchCommand command)
    {
        // LSL touch event: yalnız localId gönderilir; script yanıt ayrı olaylarla gelir.
        client.Self.Touch(command.ObjectLocalId);
        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteSit(GridClient client, AvatarSitCommand command)
    {
        if (command.ObjectId is { } objectId)
        {
            client.Self.RequestSit(new UUID(objectId), Vector3.Zero);
        }
        else
        {
            client.Self.SitOnGround();
        }

        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteStand(GridClient client)
    {
        client.Self.Stand();
        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteAnimation(GridClient client, string animation, bool start)
    {
        var uuid = ResolveAnimationUuid(animation);
        if (uuid == UUID.Zero)
        {
            return CommandOutcome.Unsupported; // savunma: doğrulama katmanı zaten elemeli
        }

        if (start)
        {
            client.Self.AnimationStart(uuid, reliable: true);
        }
        else
        {
            client.Self.AnimationStop(uuid, reliable: true);
        }

        return CommandOutcome.Accepted;
    }

    private static CommandOutcome ExecuteDialogReply(GridClient client, DialogReplyCommand command)
    {
        // Yanıt sunucunun gönderdiği butona geri döner; istemci yeni düğme uyduramaz
        // (buttonLabel doğrulamada sunucu diyalogundan gelen etiketle eşleşir).
        client.Self.ReplyToScriptDialog(command.Channel, command.ButtonIndex, command.ButtonLabel, new UUID(command.ObjectId));
        return CommandOutcome.Accepted;
    }

    /// <summary>
    /// Teleport (Faz 12 — GERÇEK: Self.TeleportAsync). Komut kabulü yalnızca
    /// isteğin grid'e iletildiği ANLAMINA gelir; teleportun kendisi teleport.state
    /// olay akışıyla bildirilir (Requested→Progress→Finished/Failed/Cancelled) —
    /// sahte "varıldı" üretilemez. 30 sn komut tavanı: donanım kilidi olmadan WS
    /// alım döngüsü bloklanmaz (timeoutta istemci TELEPORT_TIMEOUT... hayır:
    /// LMV kendi zaman aşımını TeleportProgress(Failed) ile bildirir; buradaki
    /// tavan yalnızca savunma amaçlıdır ve Failed olarak sonuçlanır).
    /// </summary>
    private static async Task<CommandOutcome> ExecuteTeleportAsync(GridClient client, TeleportRequestCommand command, CancellationToken cancellationToken)
    {
        var position = new Vector3(
            (float)(command.X ?? 128),
            (float)(command.Y ?? 128),
            (float)(command.Z ?? 20));
        var region = command.Region;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await client.Self.TeleportAsync(region, position, timeoutCts.Token).ConfigureAwait(false);
            return CommandOutcome.Accepted;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Komut tavanı doldu; LMV ayrıca TeleportProgress(Failed) bildirir.
            return CommandOutcome.Failed;
        }
    }

    /// <summary>Test gözlemi (InternalsVisibleTo): canlı grid oturum sayısı.</summary>
    /// <summary>Aktif grid oturumu sayısı (Faz 15: /metrics gözlemlenebilirliği).</summary>
    public int ActiveSessionCount => _sessions.Count;

    // ── Faz 14: agent dizini (moderasyon filtreleri için) ─────────────────

    /// <summary>Agent UUID → app kullanıcı (yalnız aktif oturumlar; çevrimdışı kullanıcı çözülmez).</summary>
    public Guid? FindAppUserIdByAgentId(Guid openSimAgentId)
    {
        var target = new UUID(openSimAgentId);
        foreach (var session in _sessions.Values)
        {
            if (session.Client.Self.AgentID == target)
            {
                return session.AppUserId;
            }
        }

        return null;
    }

    /// <summary>Oturum sahibi kullanıcı kimliği.</summary>
    public Guid? FindAppUserIdBySessionId(Guid sessionId) =>
        _sessions.TryGetValue(sessionId, out var session) ? session.AppUserId : null;

    /// <summary>
    /// Asset hattı (Faz 08 — IAssetContentSource): canlı oturumun region'ında
    /// assetId (prim UUID) ile prim arar; bulunan parametrik primi LibreMetaverse
    /// MeshFoundry → GltfExporter hattıyla GLB'ye çevirir (Faz 00/06 spike'ında
    /// kanıtlanan üretim hattının adapter'a taşınması).
    ///
    /// Sınırlar: sculpt/mesh içeriği (Faz 09+ dizgi işi) ve avatar/terrain
    /// desteklenmez → Unsupported; prim bulunamazsa NotFound (sahte GLB üretilmez).
    /// Üretilen GLB bellekte tutulur; boyut üst sınırı endpoint'te çift kontrol edilir.
    /// </summary>
    public async Task<AssetFetchResult> GetGlbAsync(Guid sessionId, Guid assetId, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var active))
        {
            logger.LogInformation(
                "Asset talebi: canlı oturum yok: SessionId: {SessionId}", sessionId);
            return AssetFetchResult.NotFound();
        }

        var client = active.Client;
        var currentSim = client.Network.CurrentSim;
        if (currentSim is null)
        {
            return AssetFetchResult.NotFound();
        }

        // Region'daki primlerden UUID eşleşmesi (ObjectsPrimitives localId anahtarlı;
        // asset sözleşmesi UUID'dir — tarama gerekli, bölge prim sayısı sınırlı).
        Primitive? prim = null;
        var targetId = new UUID(assetId);
        foreach (var candidate in currentSim.ObjectsPrimitives.Values)
        {
            if (candidate.ID == targetId)
            {
                prim = candidate;
                break;
            }
        }

        if (prim is null)
        {
            logger.LogInformation(
                "Asset talebi: prim bulunamadı: SessionId: {SessionId}", sessionId);
            return AssetFetchResult.NotFound();
        }

        // Sculpt/mesh/tree içeriği bu sürümde GLB hattına girmez (Faz 09+).
        if (prim.PrimData.PCode != PCode.Prim || prim.Sculpt is { Type: not SculptType.None })
        {
            return AssetFetchResult.Unsupported();
        }

        try
        {
            return await Task.Run(() =>
            {
                FacetedMesh? faceted = _meshRenderer.GenerateFacetedMesh(prim, DetailLevel.High);
                if (faceted is null || faceted.Faces.Count == 0)
                {
                    return AssetFetchResult.Unsupported();
                }

                var exporter = new GltfExporter();
                exporter.Add(faceted);
                var glb = exporter.ToGlb();
                return AssetFetchResult.Found(glb);
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw; // endpoint timeout katmanı 504 döner
        }
        catch (Exception ex)
        {
            // İçerik üretimi başarısız: kullanıcıya sahte başarı yok, desteklenmeyen olarak raporlanır.
            logger.LogWarning(
                "Prim→GLB üretimi başarısız: SessionId: {SessionId} | İstisna tipi: {ExceptionType}",
                sessionId, ex.GetType().Name);
            return AssetFetchResult.Unsupported();
        }
    }

    /// <summary>MeshFoundry örneği (İplik güvenli kullanım: her çağrı bağımsız facet üretir).</summary>
    private readonly MeshFoundry _meshRenderer = new();
}
