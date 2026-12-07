using System.Collections.Concurrent;
using LibreMetaverse;
using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Inventory;
using OpenSimGateway.Application.WorldEvents;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// LibreMetaverse → normalleştirilmiş olay köprüsü (Faz 04): oturum başına bir
/// köprü, grid istemcisinin olaylarına abone olur ve bunları WorldEvent
/// fabrikalarıyla (packages/contracts şemalarıyla birebir) olay havuzuna yayınlar.
/// Protokol ayrıntısı (paket, caps, localId ↔ UUID eşleme tablosu) burada kalır;
/// mobil istemci yalnızca normalleştirilmiş olayları görür (docs/01 kural 1).
///
/// İlk tur kapsam (GERÇEK kaynaklar; sahte olay üretilmez — prompts/04 Görev 3):
///   SimConnected → world.region.joined
///   ChatFromSimulator → chat.message
///   AvatarUpdate → world.avatar.upsert (IsNew) / world.avatar.transform
///   ObjectUpdate → world.object.upsert (avatarlar hariç)
///   KillObjects → world.avatar.remove / world.object.remove (yalnız izlenen localId)
///   Disconnected → system.warning (GRID_DISCONNECTED)
///   ItemReceived → inventory.changed(ItemCreated) (Faz 10)
///   FolderUpdated → inventory.changed(FolderChanged) (Faz 10)
/// Bilinmeyen paket/olay: yok sayılır ve çökertmez (AGENTS.md §5).
/// </summary>
internal sealed class LibreMetaverseEventBridge : IDisposable
{
    private readonly GridClient _client;
    private readonly Guid _sessionId;
    private readonly Guid? _appUserId;
    private readonly ILogger _logger;
    private readonly IInventoryCacheInvalidator? _inventoryInvalidator;
    private readonly OpenSimGateway.Application.Ports.IWorldEventModerationFilter? _moderation;
    private readonly LibreMetaverseSessionAdapter? _adapter;

    /// <summary>
    /// Olay havuzu. Readonly DEĞİLDİR (Faz 12 — resume): WS yeniden bağlandığında
    /// <see cref="SetSink"/> ile yeni kanala döner; LMV bağlantısı yaşamaya devam eder.
    /// </summary>
    private IWorldEventSink _sink;

    /// <summary>localId → (UUID, avatar mı). KillObjects yalnız localId verir; UUID bu tablodan çözülür.</summary>
    private readonly ConcurrentDictionary<uint, (string Id, bool IsAvatar)> _tracked = new();

    /// <summary>
    /// Region kuşağı (epoch) sayacı (Faz 12 — prompts/12 Görev 4): her SimConnected/
    /// SimChanged (yeni region: login ya da teleport/crossing) artar. İstemci epoch
    /// değişiminde eski region entity'lerini temizler; eski region olayları yeni
    /// scene'e KARIŞMAZ (aynı epoch içinde gelen upsert'ler tek scene'e aittir).
    /// </summary>
    private int _regionEpoch;

    private int _disposed;

    public LibreMetaverseEventBridge(
        GridClient client,
        Guid sessionId,
        Guid? appUserId,
        IWorldEventSink sink,
        ILogger logger,
        LibreMetaverseSessionAdapter? adapter = null,
        OpenSimGateway.Application.Ports.IWorldEventModerationFilter? moderation = null,
        IInventoryCacheInvalidator? inventoryInvalidator = null)
    {
        _client = client;
        _sessionId = sessionId;
        _appUserId = appUserId;
        _sink = sink;
        _logger = logger;
        _inventoryInvalidator = inventoryInvalidator;
        _moderation = moderation;
        _adapter = adapter;
    }

    /// <summary>
    /// Olay havuzunu yeniden bağlar (Faz 12 resume — adapter TryResumeGridConnectionAsync'tan).
    /// Askıdaki oturumun WS'i yeni kanalla döner; grid bağlantısı ve abonelikler korunur.
    /// </summary>
    public void SetSink(IWorldEventSink sink)
    {
        _sink = sink;
    }

    /// <summary>Olay aboneliklerini bağlar (login ÖNCESİ çağrılır: SimConnected login sırasında gelir).</summary>
    public void Attach()
    {
        _client.Network.SimConnected += OnSimConnected;
        _client.Self.ChatFromSimulator += OnChat;
        _client.Objects.AvatarUpdate += OnAvatarUpdate;
        _client.Objects.ObjectUpdate += OnObjectUpdate;
        _client.Objects.TerseObjectUpdate += OnTerseObjectUpdate;
        _client.Objects.KillObjects += OnKillObjects;
        _client.Network.Disconnected += OnDisconnected;

        // Arkadaşlık olayları (Faz 09 — GERÇEK: Friends yöneticisi).
        _client.Friends.friendsListReady += OnFriendsListReady;
        _client.Friends.FriendOnline += OnFriendOnline;
        _client.Friends.FriendOffline += OnFriendOffline;
        _client.Friends.FriendshipOffered += OnFriendshipOffered;
        _client.Friends.FriendshipResponse += OnFriendshipResponse;
        _client.Friends.FriendshipTerminated += OnFriendshipTerminated;

        // Envanter değişim olayları (Faz 10 — GERÇEK: Inventory yöneticisi).
        _client.Inventory.ItemReceived += OnInventoryItemReceived;
        _client.Inventory.FolderUpdated += OnInventoryFolderUpdated;

        // Etkileşim/animasyon olayları (Faz 11 — GERÇEK: Self yöneticisi).
        _client.Self.ScriptDialog += OnScriptDialog;
        _client.Self.AnimationsChanged += OnAnimationsChanged;

        // Region değişimi + teleport (Faz 12 — GERÇEK: NetworkManager/Self).
        _client.Network.SimChanged += OnSimChanged;
        _client.Self.TeleportProgress += OnTeleportProgress;
    }

    /// <summary>Abonelikleri kaldırır; izleme tablosu temizlenir.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _client.Network.SimConnected -= OnSimConnected;
        _client.Self.ChatFromSimulator -= OnChat;
        _client.Objects.AvatarUpdate -= OnAvatarUpdate;
        _client.Objects.ObjectUpdate -= OnObjectUpdate;
        _client.Objects.TerseObjectUpdate -= OnTerseObjectUpdate;
        _client.Objects.KillObjects -= OnKillObjects;
        _client.Network.Disconnected -= OnDisconnected;

        _client.Friends.friendsListReady -= OnFriendsListReady;
        _client.Friends.FriendOnline -= OnFriendOnline;
        _client.Friends.FriendOffline -= OnFriendOffline;
        _client.Friends.FriendshipOffered -= OnFriendshipOffered;
        _client.Friends.FriendshipResponse -= OnFriendshipResponse;
        _client.Friends.FriendshipTerminated -= OnFriendshipTerminated;

        _client.Inventory.ItemReceived -= OnInventoryItemReceived;
        _client.Inventory.FolderUpdated -= OnInventoryFolderUpdated;

        _client.Self.ScriptDialog -= OnScriptDialog;
        _client.Self.AnimationsChanged -= OnAnimationsChanged;

        _client.Network.SimChanged -= OnSimChanged;
        _client.Self.TeleportProgress -= OnTeleportProgress;
        _tracked.Clear();
    }

    // ── Olay işleyicileri ─────────────────────────────────────────────────────

    private void OnSimConnected(object? sender, SimConnectedEventArgs e)
    {
        try
        {
            // Yeni region bağlantısı (login ya da teleport sonrası): epoch artar —
            // istemci aynı epoch'ta tekrar gelirse reset atlar (Faz 12).
            var epoch = Interlocked.Increment(ref _regionEpoch);
            var sim = e.Simulator;
            Publish(WorldEvent.RegionJoined(
                _sessionId,
                sim.Name ?? "(isimsiz)",
                sim.Handle.ToString(System.Globalization.CultureInfo.InvariantCulture),
                (int)sim.SizeX,
                (int)sim.SizeY,
                0, // OpenSim region 3B boyut bildirmez; sizeZ bilinmiyor
                epoch));
        }
        catch (Exception ex)
        {
            // Bilinmeyen olgu çökertmez (AGENTS.md §5)
            _logger.LogDebug(ex, "region.joined olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>
    /// Region değişimi (teleport/region crossing — Faz 12 Görev 3): yeni simulator
    /// bağlandı. Eski region'ın iz tablosu TEMİZLENİR (localId uzayı yenisiyle
    /// çakışır); epoch artışı istemciye yeni scene sinyalidir. region.joined'ı
    /// SimConnected zaten yayınlar (yeni circuit kurulur); burada yalnız temizlik
    /// + epoch sayacı yapılır — çift yayın yok.
    /// </summary>
    private void OnSimChanged(object? sender, SimChangedEventArgs e)
    {
        try
        {
            Interlocked.Increment(ref _regionEpoch);
            _tracked.Clear();
            _logger.LogInformation(
                "Region değişti (epoch {Epoch}; eski: {Previous}): SessionId: {SessionId}",
                Volatile.Read(ref _regionEpoch), e.PreviousSimulator.Name, _sessionId);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SimChanged işlenirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>
    /// Teleport durum makinesi (Faz 12 Görev 2 — GERÇEK: Self.TeleportProgress):
    /// LMV TeleportStatus → sözleşme fazları; Failed durumunda hata kodu sınıflaması
    /// (Görev 6: timeout/full/denied/desteklenmeyen grid ayrımı) adapter kataloğunda.
    /// </summary>
    private void OnTeleportProgress(object? sender, TeleportEventArgs e)
    {
        try
        {
            var phase = e.Status switch
            {
                TeleportStatus.Start => "Requested",
                TeleportStatus.Progress => "Progress",
                TeleportStatus.Finished => "Finished",
                TeleportStatus.Failed => "Failed",
                TeleportStatus.Cancelled => "Cancelled",
                _ => null,
            };
            if (phase is null)
            {
                return; // None: bilgi taşımaz, yayınlanmaz
            }

            var message = e.Message ?? string.Empty;
            var errorCode = e.Status == TeleportStatus.Failed
                ? LibreMetaverseSessionAdapter.ClassifyTeleportFailure(message)
                : null;

            Publish(WorldEvent.TeleportState(_sessionId, phase, message, errorCode));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "teleport.state olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnChat(object? sender, ChatEventArgs e)
    {
        try
        {
            // Faz 14 — moderasyon/gizlilik filtresi (prompts/14 Görev 4):
            // block/mute listesi ya da moderatör sohbet yasağı varsa mesaj
            // BU KULLANICIYA iletilmez (olay sessizce düşürülür).
            if (_moderation is not null && _adapter is not null && _appUserId is { } recipientUser
                && e.SourceType == ChatSourceType.Agent && e.SourceID != UUID.Zero)
            {
                var senderUser = _adapter.FindAppUserIdByAgentId(UuidToGuid(e.SourceID));
                if (senderUser is { } senderId && senderId != recipientUser
                    && !_moderation.IsChatVisibleAsync(recipientUser, senderId).GetAwaiter().GetResult())
                {
                    return;
                }
            }

            var sourceId = e.SourceID == UUID.Zero ? null : e.SourceID.ToString();
            Publish(WorldEvent.ChatMessage(
                _sessionId,
                e.FromName ?? "(bilinmeyen)",
                sourceId,
                e.SourceType.ToString(),
                e.Type.ToString(),
                e.AudibleLevel.ToString(),
                e.Message ?? string.Empty,
                e.Position.X, e.Position.Y, e.Position.Z));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "chat.message olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>LMV UUID → Guid (IAgentDirectory Guid alanıyla çalışır).</summary>
    private static Guid UuidToGuid(UUID uuid) => new(uuid.GetBytes());

    // ── Arkadaşlık olay işleyicileri (Faz 09) ─────────────────────────────────

    /// <summary>friendsListReady: FriendList tam görüntüsü → friends.snapshot (tek olay; isim null olabilir).</summary>
    private void OnFriendsListReady(object? sender, FriendsReadyEventArgs e)
    {
        try
        {
            var entries = new List<WorldEvent.FriendSnapshotEntry>();
            // FriendList: Dictionary<UUID, FriendInfo> (anahtar friend UUID; değer güncel bilgi).
            foreach (var friend in _client.Friends.FriendList.Values)
            {
                entries.Add(new WorldEvent.FriendSnapshotEntry(
                    friend.UUID.ToString(),
                    ToNullableName(friend.Name),
                    friend.IsOnline));
            }

            Publish(WorldEvent.FriendsSnapshot(_sessionId, entries));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "friends.snapshot olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnFriendOnline(object? sender, FriendInfoEventArgs e) => PublishFriendPresence("friends.online", e);

    private void OnFriendOffline(object? sender, FriendInfoEventArgs e) => PublishFriendPresence("friends.offline", e);

    private void PublishFriendPresence(string eventType, FriendInfoEventArgs e)
    {
        try
        {
            var friend = e.Friend;
            if (friend is null || friend.UUID == UUID.Zero)
            {
                return; // eksik veri: olay üretilmez (sahte kimlik uydurulmaz)
            }

            // Faz 14 — gizlilik: arkadaşın ShowOnlineStatus=false ise presence
            // olayı bu kullanıcıya İLETİLMEZ (çevrimiçi durumu sızdırılmaz).
            if (_moderation is not null && _adapter is not null)
            {
                var subjectUser = _adapter.FindAppUserIdByAgentId(UuidToGuid(friend.UUID));
                if (subjectUser is { } subject
                    && !_moderation.CanSeeOnlineStatusAsync(subject).GetAwaiter().GetResult())
                {
                    return;
                }
            }

            Publish(WorldEvent.FriendPresence(_sessionId, eventType, friend.UUID.ToString(), ToNullableName(friend.Name)));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "{EventType} olayı üretilirken hata: SessionId: {SessionId}", eventType, _sessionId);
        }
    }

    private void OnFriendshipOffered(object? sender, FriendshipOfferedEventArgs e)
    {
        try
        {
            if (e.AgentID == UUID.Zero || e.SessionID == UUID.Zero)
            {
                return;
            }

            // Teklif mesajı bu olay argümanlarında taşınmaz (IM yolu); null gönderilir.
            Publish(WorldEvent.FriendOffer(
                _sessionId, e.AgentID.ToString(), ToNullableName(e.AgentName), e.SessionID.ToString(), null));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "friends.offer olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnFriendshipResponse(object? sender, FriendshipResponseEventArgs e)
    {
        try
        {
            if (e.AgentID == UUID.Zero)
            {
                return;
            }

            Publish(WorldEvent.FriendResponse(_sessionId, e.AgentID.ToString(), ToNullableName(e.AgentName), e.Accepted));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "friends.response olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnFriendshipTerminated(object? sender, FriendshipTerminatedEventArgs e)
    {
        try
        {
            if (e.AgentID == UUID.Zero)
            {
                return;
            }

            Publish(WorldEvent.FriendRemoved(_sessionId, e.AgentID.ToString(), ToNullableName(e.AgentName)));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "friends.removed olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>Boş/boşluklu ad → null (şema: name string|null; sahte ad uydurulmaz).</summary>
    private static string? ToNullableName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : name;

    // ── Envanter değişim işleyicileri (Faz 10) ────────────────────────────────
    // Değişim bildirimidir: snapshot verisi REST ucuyla alınır; istemci yeniden
    // çekme sinyali olarak kullanır. Cache invalidator (adapter) tetiklenir.

    private void OnInventoryItemReceived(object? sender, ItemReceivedEventArgs e)
    {
        try
        {
            var item = e.Item;
            if (item is null || item.UUID == UUID.Zero)
            {
                return;
            }

            var itemId = Guid.Parse(item.UUID.ToString());
            Guid? parentId = item.ParentUUID == UUID.Zero ? null : Guid.Parse(item.ParentUUID.ToString());
            Publish(WorldEvent.InventoryChanged(_sessionId, "ItemCreated", parentId, itemId));
            _inventoryInvalidator?.InvalidateSession(_sessionId);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "inventory.changed(ItemCreated) üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnInventoryFolderUpdated(object? sender, FolderUpdatedEventArgs e)
    {
        try
        {
            if (!e.Success || e.FolderID == UUID.Zero)
            {
                return; // başarısız klasör güncellemesi değişim bildirimi değildir
            }

            Publish(WorldEvent.InventoryChanged(_sessionId, "FolderChanged", Guid.Parse(e.FolderID.ToString()), null));
            _inventoryInvalidator?.InvalidateSession(_sessionId);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "inventory.changed(FolderChanged) üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    // ── Etkileşim/animasyon işleyicileri (Faz 11) ─────────────────────────────

    /// <summary>Script diyalog: LSL llDialog. Butonlar sunucudan; istemci uydurmaz.</summary>
    private void OnScriptDialog(object? sender, ScriptDialogEventArgs e)
    {
        try
        {
            // Boş diyalog yayınlanmaz (sahte event yok); buton listesi üst sınırla kırpılır.
            var buttons = (e.ButtonLabels ?? [])
                .Where(label => !string.IsNullOrWhiteSpace(label))
                .Select(label => label.Trim())
                .Take(12)
                .ToList();

            Publish(WorldEvent.ObjectDialog(
                _sessionId,
                e.Channel,
                e.Message ?? string.Empty,
                e.ObjectName ?? string.Empty,
                e.ObjectID.ToString(),
                buttons));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "world.object.dialog üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>
    /// Self animasyon delta'sı: gönderilen gesture komutunun GERÇEK onayı buradan
    /// gelir (optimistic pending → confirmed; sahte başarı gösterilmez — prompts/11 §3).
    /// </summary>
    private void OnAnimationsChanged(object? sender, AnimationsChangedEventArgs e)
    {
        try
        {
            var animations = (e.Animations ?? new Dictionary<UUID, int>())
                .Keys
                .Where(uuid => uuid != UUID.Zero)
                .Select(uuid => LibreMetaverseSessionAdapter.ResolveAnimationName(uuid) ?? uuid.ToString())
                .ToList();

            if (animations.Count == 0)
            {
                return; // boş delta yayınlanmaz
            }

            Publish(WorldEvent.AvatarAnimation(_sessionId, _client.Self.AgentID.ToString(), animations));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "world.avatar.animation üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnAvatarUpdate(object? sender, AvatarUpdateEventArgs e)
    {
        try
        {
            var avatar = e.Avatar;
            if (avatar is null || avatar.ID == UUID.Zero)
            {
                return; // eksik veri: olay üretilmez (sahte kimlik uydurulmaz)
            }

            var avatarId = avatar.ID.ToString();
            _tracked[avatar.LocalID] = (avatarId, IsAvatar: true);
            var name = string.IsNullOrWhiteSpace(avatar.Name) ? null : avatar.Name;

            var worldEvent = e.IsNew
                ? WorldEvent.AvatarUpsert(
                    _sessionId, avatarId, avatar.LocalID, name,
                    avatar.Position.X, avatar.Position.Y, avatar.Position.Z,
                    avatar.Rotation.X, avatar.Rotation.Y, avatar.Rotation.Z, avatar.Rotation.W)
                : WorldEvent.AvatarTransform(
                    _sessionId, avatarId, avatar.LocalID,
                    avatar.Position.X, avatar.Position.Y, avatar.Position.Z,
                    avatar.Rotation.X, avatar.Rotation.Y, avatar.Rotation.Z, avatar.Rotation.W);
            Publish(worldEvent);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "avatar olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnObjectUpdate(object? sender, PrimEventArgs e)
    {
        try
        {
            var prim = e.Prim;
            if (prim is null || prim.ID == UUID.Zero)
            {
                return;
            }

            // Avatar güncellemeleri AvatarUpdate tarafından ele alınır; buradan
            // gelen avatarlar yoksayılır (çift olay önlenir).
            if (prim.PrimData.PCode == PCode.Avatar)
            {
                return;
            }

            var objectId = prim.ID.ToString();
            _tracked[prim.LocalID] = (objectId, IsAvatar: false);
            var text = string.IsNullOrWhiteSpace(prim.Text) ? null : prim.Text;
            // Renderer-eşlenebilir alt küme (prompts/07 Görev 4): box/sphere/
            // cylinder Faz 06 hattıyla aynı kombinasyonlardan; sculpt ayrıca
            // işaretlenir; kalan her şey null → istemci fallback (Görev 6).
            var shape = PrimShapeMapper.Map(prim.PrimData)
                ?? (prim.Sculpt is not null ? PrimShapeMapper.Sculpt : null);

            Publish(WorldEvent.ObjectUpsert(
                _sessionId, objectId, prim.LocalID, prim.PrimData.PCode.ToString(),
                prim.Position.X, prim.Position.Y, prim.Position.Z,
                prim.Rotation.X, prim.Rotation.Y, prim.Rotation.Z, prim.Rotation.W,
                prim.Scale.X, prim.Scale.Y, prim.Scale.Z,
                prim.ParentID,
                text,
                shape));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "object.upsert olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnKillObjects(object? sender, KillObjectsEventArgs e)
    {
        try
        {
            foreach (var localId in e.ObjectLocalIDs)
            {
                // UUID'siz remove olayı üretilmez: izlenmeyen localId sessizce düşer
                // (sahte objectId uydurulmaz; AGENTS.md §9).
                if (!_tracked.TryRemove(localId, out var tracked))
                {
                    continue;
                }

                var worldEvent = tracked.IsAvatar
                    ? WorldEvent.AvatarRemove(_sessionId, tracked.Id, localId)
                    : WorldEvent.ObjectRemove(_sessionId, tracked.Id, localId);
                Publish(worldEvent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "remove olayı üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>
    /// Hareket akışı (LLUDP ImprovedTerseObjectUpdate): avatar hareketi tam AvatarUpdate
    /// yerine terse paketlerle gelir (teşhis: login sonrası ~5 m/s akış). Yalnız İZLENEN
    /// avatar localId'leri için avatar.transform üretilir — terse pakette UUID yoktur;
    /// kimlik izleme tablosundan çözülür (uydurma yapılmaz). Nesne (prim) hareketi
    /// terse'ten scale/parent alanları eksik olduğundan Faz 07'ye bırakılır.
    /// </summary>
    private void OnTerseObjectUpdate(object? sender, TerseObjectUpdateEventArgs e)
    {
        try
        {
            var update = e.Update;
            if (!update.Avatar)
            {
                return; // nesne hareketi: kapsam dışı (yukarıdaki not)
            }

            if (!_tracked.TryGetValue(update.LocalID, out var tracked) || !tracked.IsAvatar)
            {
                return; // henüz tam AvatarUpdate gelmemiş: UUID çözülemez, olay üretilmez
            }

            Publish(WorldEvent.AvatarTransform(
                _sessionId, tracked.Id, update.LocalID,
                update.Position.X, update.Position.Y, update.Position.Z,
                update.Rotation.X, update.Rotation.Y, update.Rotation.Z, update.Rotation.W));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "terse avatar hareketi işlenirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    private void OnDisconnected(object? sender, DisconnectedEventArgs e)
    {
        try
        {
            // Neden metni loglanmaz (değişken içerik); yalnız durum kodu bildirilir.
            Publish(WorldEvent.SystemNotification(
                _sessionId,
                "warning",
                "GRID_DISCONNECTED",
                "Grid bağlantısı koptu."));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "disconnect bildirimi üretilirken hata: SessionId: {SessionId}", _sessionId);
        }
    }

    /// <summary>Olayı havuza asenkron ve güvenle yayınlar (bağlantı koptuysa sessizce düşer).</summary>
    private void Publish(WorldEvent worldEvent)
    {
        // Faz 15 ölçümü: yayımlanan olay (tür etiketli; PII yok).
        OpenSimGateway.Application.Observability.GatewayMetrics.EventPublished(worldEvent.Type);
        if (Volatile.Read(ref _disposed) == 1)
        {
            return;
        }

        _ = PublishSafeAsync(worldEvent);
    }

    private async Task PublishSafeAsync(WorldEvent worldEvent)
    {
        try
        {
            await _sink.PublishAsync(worldEvent).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Olay havuza yazılamadı: SessionId: {SessionId} | Tür: {Type}", _sessionId, worldEvent.Type);
        }
    }
}
