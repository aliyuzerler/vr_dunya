using System.Text.Json.Serialization;

namespace OpenSimGateway.Application.WorldEvents;

/// <summary>
/// Normalleştirilmiş dünya olayı zarfı (Faz 04) —
/// packages/contracts/schemas/v1/event-envelope.schema.json sözleşmesinin
/// sunucu tarafı temsili. Oluşum anında eventId (UUID v4) ve occurredAt atanır;
/// istemci deduplication için eventId kullanır. Protokol ayrıntısı (LLUDP paketi,
/// caps yanıtı vb.) payload'a ASLA girmez — yalnızca normalleştirilmiş alanlar
/// (docs/02_MIMARI.md 'Event sözleşmesi'; AGENTS.md §5).
/// </summary>
public sealed record WorldEvent
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>Olay başına benzersiz UUID v4 (istemci dedup anahtarı).</summary>
    [JsonPropertyName("eventId")]
    public Guid EventId { get; private init; } = Guid.NewGuid();

    /// <summary>Normalleştirilmiş olay türü (ör. chat.message, world.avatar.transform).</summary>
    [JsonPropertyName("type")]
    public string Type { get; private init; } = string.Empty;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion => CurrentSchemaVersion;

    /// <summary>Oturum kimliği; oturum dışı sistem olaylarında null.</summary>
    [JsonPropertyName("sessionId")]
    public Guid? SessionId { get; private init; }

    [JsonPropertyName("occurredAt")]
    public DateTimeOffset OccurredAt { get; private init; } = DateTimeOffset.UtcNow;

    /// <summary>Olay türüne özgü normalleştirilmiş yük (şemalarla birebir).</summary>
    [JsonPropertyName("payload")]
    public object Payload { get; private init; } = new object();

    /// <summary>
    /// Backpressure coalescing anahtarı (docs/02 'latest-state strategy'): yalnız
    /// yüksek frekanslı akış olaylarında (avatar.transform, avatar.remove,
    /// object.upsert, object.remove) entity kimliği (avatarId/objectId) taşır;
    /// diğerlerinde null. Gönderim döngüsü aynı anahtarlı olayları katlar.
    /// </summary>
    [JsonIgnore]
    public string? CoalescingKey { get; private init; }

    private WorldEvent()
    {
    }

    private static WorldEvent Create(string type, Guid? sessionId, object payload, string? coalescingKey = null) =>
        new() { Type = type, SessionId = sessionId, Payload = payload, CoalescingKey = coalescingKey };

    // ── Fabrikalar: tek kaynak şemalarla birebir payload'lar ────────────────
    // (packages/contracts/schemas/v1/events/*.schema.json + node testleri güvencesi)

    /// <summary>
    /// session.state — Faz 08: payload'a opsiyonel <c>agentId</c> eklendi (OpenSim
    /// agent UUID'si; oturum grid'e bağlandığında dolu, değilse null). İstemci
    /// kendi avatarını dünya sahnesinde işaretlemek için kullanır (sözleşme
    /// session-state.schema.json v1'e agentId alanı eklendi).
    /// </summary>
    public static WorldEvent SessionState(Guid sessionId, string status, string reconnectState, string? agentId = null) =>
        Create("session.state", sessionId, new { status, reconnectState, agentId });

    public static WorldEvent RegionJoined(Guid sessionId, string name, string handle, int sizeX, int sizeY) =>
        Create("world.region.joined", sessionId, new { name, handle, sizeX, sizeY, sizeZ = (int?)null, epoch = 0 });

    public static WorldEvent RegionJoined(Guid sessionId, string name, string handle, int sizeX, int sizeY, int sizeZ) =>
        Create("world.region.joined", sessionId, new { name, handle, sizeX, sizeY, sizeZ, epoch = 0 });

    /// <summary>
    /// world.region.joined — Faz 12: payload'a <c>epoch</c> eklendi (region kuşağı:
    /// her login/region değişiminde artar). İstemci epoch değişiminde eski region
    /// entity'lerini temizler; aynı epoch yeniden gelirse reset atlar (görev §4).
    /// </summary>
    public static WorldEvent RegionJoined(Guid sessionId, string name, string handle, int sizeX, int sizeY, int sizeZ, int epoch) =>
        Create("world.region.joined", sessionId, new { name, handle, sizeX, sizeY, sizeZ, epoch });

    /// <summary>
    /// teleport.state — Faz 12'den GERÇEK: Self.TeleportProgress. Faz makinesi
    /// (prompts/12 Görev 2): Requested/Progress/Finished/Failed/Cancelled.
    /// <paramref name="errorCode"/> yalnız Failed fazında dolu (görev §6 ayrımı:
    /// DESTINATION_FULL/ACCESS_DENIED/DESTINATION_NOT_FOUND/TELEPORT_TIMEOUT/
    /// TELEPORT_UNSUPPORTED/GRID_UNAVAILABLE/TELEPORT_FAILED).
    /// </summary>
    public static WorldEvent TeleportState(Guid sessionId, string phase, string message, string? errorCode) =>
        Create("teleport.state", sessionId, new { phase, message, errorCode, targetRegion = (string?)null, position = (object?)null });

    public static WorldEvent ChatMessage(
        Guid sessionId,
        string from,
        string? fromAgentId,
        string sourceType,
        string chatType,
        string audibleLevel,
        string message,
        double x,
        double y,
        double z) =>
        Create("chat.message", sessionId, new
        {
            from,
            fromAgentId,
            sourceType,
            chatType,
            audibleLevel,
            message,
            position = new { x, y, z },
        });

    // ── Arkadaşlık olayları (Faz 09 — GERÇEK: LibreMetaverse Friends olayları; şemalar: friends-*.schema.json) ──

    public sealed record FriendSnapshotEntry(string FriendId, string? Name, bool Online);

    /// <summary>friends.snapshot — arkadaş listesi tamamlandı (friendsListReady); tam görüntü.</summary>
    public static WorldEvent FriendsSnapshot(Guid sessionId, IReadOnlyList<FriendSnapshotEntry> friends) =>
        Create("friends.snapshot", sessionId, new
        {
            friends = friends.Select(f => new { friendId = f.FriendId, name = f.Name, online = f.Online }).ToList(),
        });

    /// <summary>friends.online / friends.offline — arkadaş çevrim durumu (FriendOnline/FriendOffline).</summary>
    public static WorldEvent FriendPresence(Guid sessionId, string eventType, string friendId, string? name) =>
        Create(eventType, sessionId, new { friendId, name });

    /// <summary>friends.offer — gelen arkadaşlık teklifi (FriendshipOffered).</summary>
    public static WorldEvent FriendOffer(Guid sessionId, string friendId, string? name, string imSessionId, string? message) =>
        Create("friends.offer", sessionId, new { friendId, name, imSessionId, message });

    /// <summary>friends.response — teklifimize verilen yanıt (FriendshipResponse).</summary>
    public static WorldEvent FriendResponse(Guid sessionId, string friendId, string? name, bool accepted) =>
        Create("friends.response", sessionId, new { friendId, name, accepted });

    /// <summary>friends.removed — arkadaşlık sonlandırıldı (FriendshipTerminated).</summary>
    public static WorldEvent FriendRemoved(Guid sessionId, string friendId, string? name) =>
        Create("friends.removed", sessionId, new { friendId, name });

    /// <summary>
    /// inventory.changed — envanter değişim bildirimi (Faz 10'dan GERÇEK: ItemReceived /
    /// FolderUpdated). Snapshot verisi REST ucuyla (GET .../inventory/folders/{id}) alınır;
    /// istemci bu olayı yeniden çekme sinyali olarak kullanır.
    /// </summary>
    public static WorldEvent InventoryChanged(Guid sessionId, string kind, Guid? folderId, Guid? itemId) =>
        Create("inventory.changed", sessionId, new { kind, folderId, itemId });

    /// <summary>
    /// world.avatar.animation — oturum sahibi avatarın animasyon durumu (Faz 11'den
    /// GERÇEK: Self.AnimationsChanged delta'sı). animations: izinli katalog adı
    /// ("wave"/"dance") ya da bilinmeyen UUID metni. İstemci gönderdiği animation
    /// komutunu bu olayla doğrular (optimistic pending → confirmed; sahte başarı yok).
    /// </summary>
    public static WorldEvent AvatarAnimation(Guid sessionId, string avatarId, IReadOnlyList<string> animations) =>
        Create("world.avatar.animation", sessionId, new { avatarId, animations });

    /// <summary>
    /// world.object.dialog — script diyalog kutusu (Faz 11'den GERÇEK: Self.ScriptDialog).
    /// Mesaj DÜZ METİN olarak istemciye gider; URL'ler tıklanabilir bağlantı DEĞİLDİR
    /// (mobil linkification yapmaz — prompts/11 §6 URL validation kararı). Buton
    /// etiketleri yalnız sunucudan gelir; yanıt dialog.reply ile geri döner.
    /// </summary>
    public static WorldEvent ObjectDialog(Guid sessionId, int channel, string message, string objectName, string objectId, IReadOnlyList<string> buttons) =>
        Create("world.object.dialog", sessionId, new { channel, message, objectName, objectId, buttons });

    public static WorldEvent AvatarUpsert(
        Guid sessionId,
        string avatarId,
        uint localId,
        string? name,
        double x,
        double y,
        double z,
        double rx,
        double ry,
        double rz,
        double rw) =>
        Create("world.avatar.upsert", sessionId, new
        {
            avatarId,
            localId,
            name,
            position = new { x, y, z },
            rotation = new { x = rx, y = ry, z = rz, w = rw },
        }, coalescingKey: "avatar:" + avatarId);

    public static WorldEvent AvatarTransform(
        Guid sessionId,
        string avatarId,
        uint localId,
        double x,
        double y,
        double z,
        double rx,
        double ry,
        double rz,
        double rw) =>
        Create("world.avatar.transform", sessionId, new
        {
            avatarId,
            localId,
            position = new { x, y, z },
            rotation = new { x = rx, y = ry, z = rz, w = rw },
        }, coalescingKey: "avatar:" + avatarId);

    public static WorldEvent AvatarRemove(Guid sessionId, string avatarId, uint localId) =>
        Create("world.avatar.remove", sessionId, new { avatarId, localId }, coalescingKey: "avatar:" + avatarId);

    public static WorldEvent ObjectUpsert(
        Guid sessionId,
        string objectId,
        uint localId,
        string pcode,
        double x,
        double y,
        double z,
        double rx,
        double ry,
        double rz,
        double rw,
        double sx,
        double sy,
        double sz,
        uint parentId,
        string? text = null,
        string? shape = null) =>
        Create("world.object.upsert", sessionId, new
        {
            objectId,
            localId,
            pcode,
            position = new { x, y, z },
            rotation = new { x = rx, y = ry, z = rz, w = rw },
            scale = new { x = sx, y = sy, z = sz },
            parentId,
            text,
            shape,
        }, coalescingKey: "object:" + objectId);

    public static WorldEvent ObjectRemove(Guid sessionId, string objectId, uint localId) =>
        Create("world.object.remove", sessionId, new { objectId, localId }, coalescingKey: "object:" + objectId);

    /// <summary>system.warning / system.error / system.info — düzey tipe eşlik eder.</summary>
    public static WorldEvent SystemNotification(Guid? sessionId, string level, string code, string message) =>
        Create("system." + level, sessionId, new { level, code, message });

    /// <summary>İstemci komutu reddedildi (docs/contracts/WEBSOCKET.md hata kodları).</summary>
    public static WorldEvent CommandRejected(Guid sessionId, Guid commandId, string code, string message) =>
        Create("command.rejected", sessionId, new { commandId = commandId.ToString(), code, message });
}
