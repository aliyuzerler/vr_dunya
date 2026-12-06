/**
 * OpenSimClient sözleşmeleri — v1.
 *
 * Tek kaynak stratejisi (bkz. README.md): WebSocket olay/komut sözleşmelerinin
 * kaynağı bu paketteki JSON Schema dosyalarıdır (schemas/v1). Buradaki TypeScript
 * tipleri şemalarla birebir eşleşir; `npm test` şema-tutarlılığını ajv ile doğrular.
 * REST API sözleşmesinin kaynağı ise gateway'in .NET tarafından üretilen OpenAPI
 * dokümanıdır (Faz 02+); bu paket yalnız REST tarafının ortak hata zarfını taşır.
 *
 * Faz 04: normalleştirilmiş dünya olayları (world.*, chat.*, system.*) ve komut
 * sözleşmesi (allowlist: avatar.move / avatar.look / chat.send / heartbeat).
 * Uygulama durumu (gerçek/şema-only) docs/contracts/WEBSOCKET.md'de tutulur.
 */

/** Sözleşme ana sürümü. Kırıcı değişiklikte v2 açılır, mevcut şema bozulmaz. */
export const SCHEMA_VERSION = 1 as const;

/** Zarfın zorunlu ortak alanları (docs/02_MIMARI.md 'Event sözleşmesi'). */
export interface EventEnvelopeBase {
  /** Olay başına benzersiz UUID v4 — istemci deduplication için. */
  readonly eventId: string;
  /** ISO 8601 UTC zaman damgası. */
  readonly occurredAt: string;
  /** Sözleşme ana sürümü. */
  readonly schemaVersion: typeof SCHEMA_VERSION;
  /** Gateway app oturum kimliği; oturum dışı olaylarda null. */
  readonly sessionId: string | null;
}

/** Gateway → mobil normalleştirilmiş olay zarfı. */
export interface EventEnvelope<TType extends string = string, TPayload = unknown>
  extends EventEnvelopeBase {
  /** Örn. 'session.state', 'world.avatar.transform', 'chat.message'. */
  readonly type: TType;
  /** Olay türüne özgü yük. */
  readonly payload: TPayload;
}

// ── Geometri ortak tipleri ───────────────────────────────────────────────────

export interface Vector3 {
  readonly x: number;
  readonly y: number;
  readonly z: number;
}

export interface Quaternion {
  readonly x: number;
  readonly y: number;
  readonly z: number;
  readonly w: number;
}

// ── Olay payload'ları (Faz 04; şemalar: schemas/v1/events/) ──────────────────

/** session.state — oturum durum makinesi (Faz 02'den). */
export interface SessionStatePayload {
  readonly status: 'AwaitingGrid' | 'ConnectingGrid' | 'Active' | 'Closed' | 'Failed';
  readonly reconnectState: 'None' | 'Pending' | 'Reconnecting' | 'Aborted';
  /**
   * OpenSim agent UUID'si (Faz 08). Oturum grid'e bağlandığında dolu (Active),
   * diğer durumlarda null. İstemci kendi avatarını sahnede eşleştirmek için kullanır.
   */
  readonly agentId?: string | null;
}

/** world.region.joined — avatar bir region'a girdi (GERÇEK: SimConnected). */
export interface RegionJoinedPayload {
  readonly name: string;
  readonly handle: string;
  readonly sizeX: number;
  readonly sizeY: number;
  /** Opsiyonel: LibreMetaverse Simulator çalışma zamanında X/Y boyutunu bildirir. */
  readonly sizeZ?: number;
  /**
   * Region kuşak sayacı (Faz 12): her login/region değişiminde artar. İstemci
   * değişiminde eski region entity'lerini temizler; yoksa (eski olaylar) 0 sayılır.
   */
  readonly epoch?: number;
}

// ── Arkadaşlık olay payload'ları (Faz 09; GERÇEK: LibreMetaverse Friends olayları) ──

/** Tek arkadaş kaydı (friends.snapshot içinde). */
export interface FriendEntry {
  readonly friendId: string;
  /** Görünen ad; grid henüz çözmediyse null (FriendNames sonrası dolar). */
  readonly name: string | null;
  readonly online: boolean;
}

/** friends.snapshot — arkadaş listesi tamamlandı (GERÇEK: friendsListReady). */
export interface FriendsSnapshotPayload {
  readonly friends: readonly FriendEntry[];
}

/** friends.online / friends.offline — arkadaş çevrim durumu değişimi. */
export interface FriendPresencePayload {
  readonly friendId: string;
  readonly name: string | null;
}

/** friends.offer — gelen arkadaşlık teklifi (GERÇEK: FriendshipOffered). */
export interface FriendOfferPayload {
  readonly friendId: string;
  readonly name: string | null;
  /** IM oturum kimliği — friends.accept/friends.decline komutlarında geri gönderilir. */
  readonly imSessionId: string;
  readonly message: string | null;
}

/** friends.response — gönderdiğimiz teklife verilen yanıt (GERÇEK: FriendshipResponse). */
export interface FriendResponsePayload {
  readonly friendId: string;
  readonly name: string | null;
  readonly accepted: boolean;
}

/** friends.removed — arkadaşlık sonlandırıldı (GERÇEK: FriendshipTerminated). */
export interface FriendRemovedPayload {
  readonly friendId: string;
  readonly name: string | null;
}

/** friends.offer — arkadaşlık teklifi gönder (GERÇEK: Friends.OfferFriendship). */
export interface FriendsOfferPayload {
  readonly agentId: string;
  /** Opsiyonel teklif mesajı (≤255 karakter). */
  readonly message?: string;
}

/** friends.accept / friends.decline — gelen teklife yanıt (GERÇEK: AcceptFriendship/DeclineFriendship). */
export interface FriendsRespondPayload {
  readonly friendId: string;
  readonly imSessionId: string;
}

/** friends.remove — arkadaşlığı sonlandır (GERÇEK: Friends.TerminateFriendship). */
export interface FriendsRemovePayload {
  readonly friendId: string;
}

/** chat.message — yerel sohbet (GERÇEK: ChatFromSimulator). */export interface ChatMessagePayload {
  readonly from: string;
  readonly fromAgentId: string | null;
  readonly sourceType: 'Agent' | 'Object' | 'System';
  readonly chatType: 'Whisper' | 'Normal' | 'Shout' | 'OwnerSay' | 'RegionSay' | 'StartTyping' | 'StopTyping' | 'Debug';
  readonly audibleLevel: 'Fully' | 'Barely' | 'Not';
  readonly message: string;
  readonly position: Vector3;
}

/** world.avatar.upsert — yakın avatar ilk kez göründü (GERÇEK: AvatarUpdate IsNew). */
export interface AvatarUpsertPayload {
  readonly avatarId: string;
  readonly localId: number;
  readonly name: string | null;
  readonly position: Vector3;
  readonly rotation: Quaternion;
}

/** world.avatar.transform — avatar konum/dönüş akışı (GERÇEK; latest-state coalescing'li). */
export interface AvatarTransformPayload {
  readonly avatarId: string;
  readonly localId: number;
  readonly position: Vector3;
  readonly rotation: Quaternion;
}

/** world.avatar.remove — avatar görünürlükten çıktı (GERÇEK: KillObjects). */
export interface AvatarRemovePayload {
  readonly avatarId: string;
  readonly localId: number;
}

/** world.object.upsert — prim/mesh nesnesi göründü/güncellendi (GERÇEK: ObjectUpdate). */
export interface ObjectUpsertPayload {
  readonly objectId: string;
  readonly localId: number;
  readonly pcode: 'None' | 'Prim' | 'Avatar' | 'Grass' | 'NewTree' | 'ParticleSystem' | 'Tree';
  readonly position: Vector3;
  readonly rotation: Quaternion;
  readonly scale: Vector3;
  readonly parentId: number;
  readonly text?: string | null;
  readonly clickAction?: string | null;
  /** Renderer-eşlenebilir prim şekli (Faz 07); eşlenemezse null/eksik → fallback. */
  readonly shape?: 'Box' | 'Sphere' | 'Cylinder' | 'Sculpt' | null;
}

/** world.object.remove — nesne kaldırıldı (GERÇEK: KillObjects). */
export interface ObjectRemovePayload {
  readonly objectId: string;
  readonly localId: number;
}

/** system.warning / system.error — bildirim (GERÇEK: örn. grid kopuşu). */
export interface SystemNotificationPayload {
  readonly level: 'info' | 'warning' | 'error';
  readonly code: string;
  readonly message: string;
}

/** command.rejected — istemci komutu reddedildi (GERÇEK: komut hattı). */
export type CommandRejectionCode =
  | 'MALFORMED_JSON'
  | 'SCHEMA_VERSION_UNSUPPORTED'
  | 'COMMAND_UNKNOWN'
  | 'SESSION_MISMATCH'
  | 'VALIDATION_FAILED'
  | 'RATE_LIMITED'
  | 'NOT_ACTIVE'
  | 'EXECUTION_FAILED';

export interface CommandRejectedPayload {
  readonly commandId: string;
  readonly code: CommandRejectionCode;
  readonly message: string;
}

/** teleport.state — Faz 12'den GERÇEK: Self.TeleportProgress. */
export interface TeleportStatePayload {
  readonly phase: 'Requested' | 'Progress' | 'Finished' | 'Failed' | 'Cancelled';
  readonly message?: string | null;
  readonly targetRegion?: string | null;
  readonly position?: Vector3 | null;
  /** Yalnız Failed fazında: hata sınıfı (gateway kataloğu). */
  readonly errorCode?: TeleportErrorCode | null;
}

/** teleport.state Failed hata sınıfları (Faz 12 Görev 6 — LMV mesaj desenlerinden). */
export type TeleportErrorCode =
  | 'DESTINATION_FULL'
  | 'ACCESS_DENIED'
  | 'DESTINATION_NOT_FOUND'
  | 'TELEPORT_TIMEOUT'
  | 'TELEPORT_UNSUPPORTED'
  | 'GRID_UNAVAILABLE'
  | 'TELEPORT_FAILED';

/** inventory.changed — ŞEMA-ONLY (Faz 04'te üretilmez; envanter Faz 10). */
export interface InventoryChangedPayload {
  readonly kind: 'Snapshot' | 'Updated' | 'FolderChanged' | 'ItemCreated' | 'ItemRemoved';
  readonly folderId?: string | null;
  readonly itemId?: string | null;
}

// ── REST DTO'ları: cüzdan + mağaza (Faz 13; services/gateway StoreEndpoints) ──

/** Ürün türü (prompts/13 Görev 5). */
export type StoreProductKind =
  | 'AvatarCosmetic'
  | 'Accessory'
  | 'AnimationEntitlement'
  | 'RoomDecoration';

/** Mağaza ürünü (fiyat SUNUCUDAN — istemciden fiyat asla gönderilmez). */
export interface StoreProduct {
  readonly sku: string;
  readonly kind: StoreProductKind;
  readonly name: string;
  readonly description: string;
  readonly price: number;
  readonly currency: 'APP';
  /** Kullanıcının etkin yetkisi var mı (satın alma UI göstergesi). */
  readonly owned: boolean;
}

/** Katalog görünümü (GET /api/v1/store/catalog). */
export interface StoreCatalogView {
  readonly currency: 'APP';
  readonly products: readonly StoreProduct[];
}

/** Cüzdan işlemi (double-entry ledger'in kullanıcı görünümü). */
export interface WalletTransactionEntry {
  readonly reference: string;
  readonly kind: 'Topup' | 'Purchase' | 'Refund' | 'Adjustment';
  readonly amount: number;
  readonly createdAt: string;
  readonly orderId: string | null;
}

/** Cüzdan görünümü (GET /api/v1/wallet). */
export interface WalletView {
  readonly walletId: string;
  readonly balance: number;
  readonly currency: 'APP';
  readonly transactions: {
    readonly items: readonly WalletTransactionEntry[];
    readonly page: number;
    readonly pageSize: number;
  };
}

/** Sandbox kredi yükleme sonucu (GERÇEK ÖDEME DEĞİLDİR — yalnız test/geliştirme). */
export interface SandboxTopupResult {
  readonly reference: string;
  readonly amount: number;
  readonly balance: number;
  readonly currency: 'APP';
}

/** Satın alma sonucu (POST /api/v1/store/purchase — fiyat sunucudan). */
export interface PurchaseResult {
  readonly orderId: string;
  readonly sku: string;
  readonly price: number;
  readonly currency: 'APP';
  readonly status: 'Pending' | 'Completed' | 'Failed' | 'Refunded' | 'Revoked';
  readonly balance: number;
}

/** Sahip olunan ürün yetkisi (GET /api/v1/store/entitlements). */
export interface EntitlementEntry {
  readonly sku: string;
  readonly kind: StoreProductKind;
  readonly name: string;
  readonly grantedAt: string;
}

// ── REST DTO'ları: moderasyon + gizlilik (Faz 14; StoreEndpoints) ──────────

/** Şikâyet gerekçe kataloğu (sözleşmeli; serbest metin gerekçe yok). */
export type ModerationReasonCode =
  | 'Harassment'
  | 'Hate'
  | 'Spam'
  | 'InappropriateContent'
  | 'Cheating'
  | 'PrivacyViolation'
  | 'Other';

/** Raporlanan hedef türü. */
export type ModerationTargetType = 'User' | 'Object' | 'ChatMessage';

/** Vaka durumu (Open→UnderReview→Actioned/Dismissed/Resolved; Actioned→Appealed). */
export type ModerationCaseStatus =
  | 'Open'
  | 'UnderReview'
  | 'Actioned'
  | 'Dismissed'
  | 'Resolved'
  | 'Appealed';

/** Kullanıcının kendi rapor özeti (GET /api/v1/moderation/reports). */
export interface ModerationReportSummary {
  readonly caseId: string;
  readonly status: ModerationCaseStatus;
  readonly targetType: ModerationTargetType;
  readonly reasonCode: ModerationReasonCode;
  readonly createdAt: string;
  readonly updatedAt: string;
}

/** Engellenen kullanıcı girişi (GET /api/v1/moderation/blocks). */
export interface BlockedUserEntry {
  readonly appUserId: string;
  readonly blockedAt: string;
}

/** Sessize alınan kullanıcı girişi (GET /api/v1/moderation/mutes). */
export interface MutedUserEntry {
  readonly appUserId: string;
  readonly mutedAt: string;
}

/** DM izni (prompts/14 Görev 4). */
export type DirectMessagePermission = 'Everyone' | 'Friends' | 'None';

/** Arkadaş listesi görünürlüğü. */
export type FriendListVisibility = 'Everyone' | 'Friends' | 'Private';

/** Gizlilik ayarları görünümü (GET/PUT /api/v1/privacy/settings). */
export interface PrivacySettingsView {
  readonly allowDirectMessages: DirectMessagePermission;
  readonly showOnlineStatus: boolean;
  readonly friendListVisibility: FriendListVisibility;
  readonly showLocation: boolean;
  readonly updatedAt: string;
}

/** Hesap verisi dışa aktarma görünümü (GET /api/v1/account/export). */
export interface AccountExportView {
  readonly appUserId: string;
  readonly privacy: {
    allowDirectMessages: DirectMessagePermission;
    showOnlineStatus: boolean;
    friendListVisibility: FriendListVisibility;
    showLocation: boolean;
  } | null;
  readonly blocks: ReadonlyArray<{ blockedAppUserId: string; blockedAt: string }>;
  readonly mutes: ReadonlyArray<{ mutedAppUserId: string; mutedAt: string }>;
  readonly reportsFiled: ReadonlyArray<{
    caseId: string;
    targetType: string;
    reasonCode: string;
    status: string;
    filedAt: string;
  }>;
  readonly wallet: { balance: number; currency: 'APP' } | null;
  readonly entitlements: ReadonlyArray<{ productId: string; grantedAt: string }>;
  readonly activeBan: {
    reasonCode: string;
    scope: string;
    bannedUntil: string | null;
    caseId: string;
  } | null;
}

/** Hesap silme talebi görünümü. */
export interface DeletionRequestView {
  readonly requestId: string;
  readonly status: 'Scheduled' | 'Completed' | 'Cancelled';
  readonly gracePeriodEndsAt: string;
}

// ── Tipli olay zarfları (kolaylık) ──────────────────────────────────────────

export type SessionStateEvent = EventEnvelope<'session.state', SessionStatePayload>;
export type RegionJoinedEvent = EventEnvelope<'world.region.joined', RegionJoinedPayload>;
export type ChatMessageEvent = EventEnvelope<'chat.message', ChatMessagePayload>;
export type FriendsSnapshotEvent = EventEnvelope<'friends.snapshot', FriendsSnapshotPayload>;
export type FriendOnlineEvent = EventEnvelope<'friends.online', FriendPresencePayload>;
export type FriendOfflineEvent = EventEnvelope<'friends.offline', FriendPresencePayload>;
export type FriendOfferEvent = EventEnvelope<'friends.offer', FriendOfferPayload>;
export type FriendResponseEvent = EventEnvelope<'friends.response', FriendResponsePayload>;
export type FriendRemovedEvent = EventEnvelope<'friends.removed', FriendRemovedPayload>;
export type AvatarUpsertEvent = EventEnvelope<'world.avatar.upsert', AvatarUpsertPayload>;
export type AvatarTransformEvent = EventEnvelope<'world.avatar.transform', AvatarTransformPayload>;
export type AvatarRemoveEvent = EventEnvelope<'world.avatar.remove', AvatarRemovePayload>;
export type ObjectUpsertEvent = EventEnvelope<'world.object.upsert', ObjectUpsertPayload>;
export type ObjectRemoveEvent = EventEnvelope<'world.object.remove', ObjectRemovePayload>;
export type SystemNotificationEvent = EventEnvelope<'system.warning' | 'system.error' | 'system.info', SystemNotificationPayload>;
export type CommandRejectedEvent = EventEnvelope<'command.rejected', CommandRejectedPayload>;

// ── Komut sözleşmesi (mobil → gateway; Faz 04) ───────────────────────────────

/** Allowlist (docs/contracts/WEBSOCKET.md); diğer türler reddedilir. */
export type WorldCommandType =
  | 'avatar.move'
  | 'avatar.look'
  | 'chat.send'
  | 'heartbeat'
  | 'friends.offer'
  | 'friends.accept'
  | 'friends.decline'
  | 'friends.remove'
  | 'object.touch'
  | 'avatar.sit'
  | 'avatar.stand'
  | 'avatar.animation.start'
  | 'avatar.animation.stop'
  | 'dialog.reply'
  | 'teleport.request';

/** object.touch — LSL touch event (Faz 11): localId world.object.upsert'ten. */
export interface ObjectTouchPayload {
  readonly objectLocalId: number;
}

/** avatar.sit — nesneye ya da zemine otur (Faz 11). */
export interface AvatarSitPayload {
  /** Opsiyonel: nesne UUID'si (world.object.upsert objectId); yoksa zeminde oturulur. */
  readonly objectId?: string;
}

/** avatar.animation.start/stop — yalnız izinli katalog adları (wave/dance; Faz 11). */
export interface AvatarAnimationPayload {
  readonly animation: 'wave' | 'dance';
}

/** dialog.reply — world.object.dialog butonuna yanıt (Faz 11). */
export interface DialogReplyPayload {
  readonly channel: number;
  readonly buttonIndex: number;
  /** Yalnız sunucunun gönderdiği etiket (istemci uydurmaz). */
  readonly buttonLabel: string;
  readonly objectId: string;
}

/** teleport.request — region'a ışınlan (Faz 12; GERÇEK: Self.TeleportAsync). */
export interface TeleportRequestPayload {
  readonly region: string;
  readonly x?: number;
  readonly y?: number;
  readonly z?: number;
}

/** avatar.move — basılı tutma semantiğinde hareket bayrakları (tümü opsiyonel). */
export interface AvatarMovePayload {
  readonly forward?: boolean;
  readonly backward?: boolean;
  readonly left?: boolean;
  readonly right?: boolean;
  readonly up?: boolean;
  readonly down?: boolean;
  readonly run?: boolean;
  readonly fly?: boolean;
}

/** avatar.look -1..1 yön oranı (basılı tutma semantiği). */
export interface AvatarLookPayload {
  readonly yaw: number;
  readonly pitch: number;
}

/** chat.send — yerel sohbet mesajı. */
export interface ChatSendPayload {
  readonly message: string;
  readonly chatType?: 'Normal' | 'Whisper' | 'Shout';
}

/** heartbeat — etkinlik damgasını tazeler (yanıt/ack beklenmez). */
export interface HeartbeatPayload {}

/** Tüm allowlist komut payload'larının birleşimi (gönderim tarafı tiplemesi). */
export type CommandPayload =
  | AvatarMovePayload
  | AvatarLookPayload
  | ChatSendPayload
  | HeartbeatPayload
  | FriendsOfferPayload
  | FriendsRespondPayload
  | FriendsRemovePayload
  | ObjectTouchPayload
  | AvatarSitPayload
  | AvatarAnimationPayload
  | DialogReplyPayload
  | TeleportRequestPayload;

/** Mobil → gateway normalleştirilmiş komut zarfı. */
export interface CommandEnvelope {
  /** İstemci üretimli UUID; command.rejected buna referans verir. */
  readonly commandId: string;
  readonly type: WorldCommandType;
  readonly schemaVersion: typeof SCHEMA_VERSION;
  /** Bağlantının oturum kimliği; eşleşmezse SESSION_MISMATCH. */
  readonly sessionId: string;
  /** İstemci saati ISO 8601 (sunucu doğrulamaz). */
  readonly sentAt: string;
  readonly payload: CommandPayload;
}

/**
 * Ortak hata zarfı — REST hata yanıtları ve WS 'system.error' olaylarında
 * aynı şekli kullanır. Şema: schemas/v1/error.schema.json.
 */
export interface ErrorEnvelope {
  readonly schemaVersion: typeof SCHEMA_VERSION;
  /** Makine tarafından okunur kod. Örn. 'INTERNAL_ERROR'. */
  readonly code: string;
  /** Kullanıcıya gösterilebilir mesaj; hassas veri içermez. */
  readonly message: string;
  /** Gateway X-Correlation-ID değeri. */
  readonly correlationId: string;
  /** ISO 8601 UTC zaman damgası. */
  readonly occurredAt: string;
  /** İsteğe bağlı ek alanlar. */
  readonly details?: Record<string, unknown> | null;
}
