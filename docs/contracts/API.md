# Gateway REST API Sözleşmesi — v1

Faz 02 itibarıyla geçerli REST uçları. Oturum durumu ve WS akışı: [WEBSOCKET.md](./WEBSOCKET.md). Ortak hata zarfı ve sürümleme: `packages/contracts/` (tek kaynak: `schemas/v1/error.schema.json`).

## Genel kurallar

- **Temel adres**: yapılandırmaya bağlı (yerel geliştirme: `http://localhost:5000`).
- **Kimlik doğrulama**: korumalı tüm uçlar `Authorization: Bearer <JWT>` ister. Token: HS256 imzalı, `opensim-gateway` issuer / `opensim-mobile` audience, ömür 15 dk (yapılandırılabilir: `Auth:AccessTokenLifetimeMinutes`). Refresh token sistemi kullanıcı hesap sistemiyle birlikte Faz 05'te gelir.
- **Sürümleme**: REST yolları `/api/v1/` önekiyle sürümlenir; yanıtlarda `schemaVersion: 1`.
- **Correlation ID**: her yanıtta `X-Correlation-ID` başlığı döner; istemci aynı adla gönderirse aynen yansıtılır.
- **Yapılandırılmış hatalar**: tüm hatalar ortak hata zarfıyla döner:

```json
{
  "schemaVersion": 1,
  "code": "SESSION_NOT_FOUND",
  "message": "Oturum bulunamadı.",
  "correlationId": "…",
  "occurredAt": "2026-12-05T12:00:00Z",
  "details": null
}
```

### Hata kodları (Faz 02)

| Kod | HTTP | Anlam |
|---|---|---|
| `INTERNAL_ERROR` | 500 | İşlenmeyen sunucu hatası (ayrıntı sızdırılmaz) |
| `RATE_LIMITED` | 429 | Politika sınırı aşıldı (`Retry-After` başlığı sabit pencerede döner) |
| `INVALID_CREDENTIALS` | 401 | Dev login: kullanıcı adı/parola hatalı |
| `INVALID_REQUEST` | 400 | Eksik/geçersiz istek gövdesi |
| `SESSION_NOT_FOUND` | 404 | Oturum yok **veya** başkasının oturumu (varlık sızıntısı yok) |
| `WEBSOCKET_REQUIRED` | 400 | `/ws` uçsuz WebSocket olmayan istek |

## Uçlar

| Yol | Yöntem | Kimlik | Açıklama |
|---|---|---|---|
| `/` | GET | - | Servis kimliği/durum JSON'u |
| `/health` | GET | - | **Liveness**: süreç ayakta mı (DB'den bağımsız 200/`Healthy`) |
| `/health/ready` | GET | - | **Readiness**: PostgreSQL erişilebilir mi (503/`Unhealthy` ise hazır değil) |
| `/dev/login` | POST | - | **YALNIZCA Development**: `{username, password}` → `{accessToken, tokenType}`. Üretimde eşlenmez (404). |
| `/api/v1/sessions` | GET | Bearer | Kullanıcının son oturumları: `{items: AppSessionDto[], count}` |
| `/api/v1/sessions/{id}` | GET | Bearer | Oturum detayı; **ownership denetimi** başkasının oturumunda `SESSION_NOT_FOUND` (404) |
| `/api/v1/sessions/{sessionId}/assets/{assetId}/signed-url` | POST | Bearer | **Faz 08**: kendi oturumu için kısa ömürlü imzalı asset URL'si üretir → `{url, expiresAtUnixSeconds, assetId, sessionId, ttlSeconds}`. Başkasının oturumu 404; `Assets:SigningKey` yapılandırılmamışsa 503. |
| `/api/v1/assets/{assetId}.glb` | GET | İmza (anonim) | **Faz 08**: imzalı URL'den GLB indirme — `?sessionId=&exp=&sig=` (HMAC-SHA256, unix saniye exp). MIME allowlist: yalnız `model/gltf-binary`; gövde ≤ `Assets:MaxGlbBytes` (2 MB); `assets` rate limit; disk cache TTL'li. Hata kodları: `ASSET_REQUEST_INVALID` (400), `ASSET_SIGNATURE_EXPIRED` (401), `ASSET_SIGNATURE_INVALID` (403), `ASSET_NOT_FOUND` (404), `ASSET_TOO_LARGE` (413), `ASSET_UNSUPPORTED` (422), `ASSET_SOURCE_TIMEOUT` (504), `ASSET_SIGNING_UNAVAILABLE` (503). |
| `/api/v1/sessions/{sessionId}/inventory/folders[/{folderId}]` | GET | Bearer | **Faz 10**: grid envanteri klasör sayfası (snapshot okuma). `folderId` yoksa kök klasör; `?page=&pageSize=` (page ≥1, pageSize 1..100, varsayılan 50). Yanıt: `{folder, agentId, page, pageSize, totalEntries, hasMore, entries[]}` (§aşağıda). WS `inventory.changed` sinyali bayatlar → yeniden çekme. Kaynak: LibreMetaverse Store yerel ağacı + FolderContentsAsync caps hattı; sahte veri yok. Hata kodları: `SESSION_NOT_FOUND` (404 sahiplik), `FOLDER_NOT_FOUND` (404 — üst klasörü hiç açılmamış klasöre doğrudan istek; kökten gezinme akışı bunu yaşamaz), `INVENTORY_NOT_ACTIVE` (409 canlı grid bağlantısı yok), `INVENTORY_UNAVAILABLE` (502 grid servisi yanıt vermedi). Öğe asset İNDİRME bu fazda yok — `assetFetchable` bilgilendirmedir. |
| `/ws` | GET (upgrade) | Bearer | WebSocket — bkz. [WEBSOCKET.md](./WEBSOCKET.md) |
| `/openapi/v1.json` | GET | - | OpenAPI dokümanı (yalnız Development) |
| `/dev/error` | GET | - | Yalnız Development: hata zarfını denemek için kasıtlı 500 |

### AppSessionDto (public oturum görünümü)

```json
{
  "id": "447eee71-4f3b-4251-b033-71dfde1b1c46",
  "openSimGridId": "default",
  "status": "AwaitingGrid",
  "reconnectState": "Pending",
  "createdAt": "2026-12-05T01:37:38Z",
  "lastActivityAt": "2026-12-05T01:37:38Z",
  "closedAt": null
}
```

**Kapsam kuralı**: `AppSessionDto` yalnız oturum ömrü/durumunu taşır. OpenSimulator protokolünün gizli verileri (circuit code, session key, seed capability URL'leri, grid parolası) bu DTO'da ve hiçbir public sözleşmede **yoktur**; bunlar Faz 03'te yalnız OpenSimAdapter katmanının içinde yaşayacak. `openSimAgentId` de (avatar UUID) Faz 03 kararına kadar bilinçli olarak DTO dışıdır.

### InventoryFolderPage (Faz 10 — envanter klasör sayfası)

```json
{
  "folder": { "folderId": "d7a9e1f2-...", "name": "My Inventory", "parentId": null, "descendentCount": 3, "ownedBySession": true },
  "agentId": "11111111-1111-4111-8111-111111111111",
  "page": 1,
  "pageSize": 50,
  "totalEntries": 3,
  "hasMore": false,
  "entries": [
    { "id": "c7a9e1f2-...", "kind": "Folder", "name": "Kıyafetler", "parentId": "d7a9e1f2-...",
      "ownerId": "11111111-...", "assetId": null, "assetType": null, "inventoryType": "Folder",
      "descendentCount": 3, "permissions": null, "assetFetchable": false },
    { "id": "8f8c1d2e-...", "kind": "Item", "name": "not defteri", "parentId": "d7a9e1f2-...",
      "ownerId": "11111111-...", "assetId": "9a9d2e3f-...", "assetType": "Notecard",
      "inventoryType": "Notecard", "descendentCount": null,
      "permissions": { "canCopy": true, "canModify": true, "canTransfer": false },
      "assetFetchable": true }
  ]
}
```

**Ownership ayrımı**: `assetFetchable` yalnız öğenin sahibi oturum agent'ıysa (`ownerId == agentId`) ve asset kimliği varsa doğrudur; kütüphane klasörlerinde `folder.ownedBySession=false` döner. Enum'lar string serileştirilir (`kind`, `inventoryType`, `assetType`). Cache: gateway tarafında oturum+klasör TTL 45 sn; `inventory.changed` olayları anında düşürür.

## Mağaza ve Cüzdan (Faz 13 — prompts/13)

Uygulama içi sanal ekonomi: OpenSimulator para modülünden **bağımsız** (AGENTS.md §2-8; grid bakiyesi ile aynı sistem DEĞİLDİR). Para birimi `APP` (uygulama kredisi; gerçek para değildir). Defter **immutable double-entry**: her işlem bir `debit` + bir `credit` satırı üretir; bakiye yazımı ile aynı DB transaction'ında. Gerçek paraya dönüşüm, P2P nakit, blockchain bu fazın kapsamı DIŞINDIR; creator payout ayrı ürün kararı olarak belgelenmiştir (PHASE-13).

### GET /api/v1/wallet?page=&pageSize=
Bearer zorunlu. Kullanıcının cüzdanını getirir (yoksa bakiye 0 cüzdan açılır). Yanıt: `{ walletId, balance, currency, transactions: { items: [{ reference, kind: Topup|Purchase|Refund|Adjustment, amount, createdAt, orderId }], page, pageSize } }`.

### POST /api/v1/wallet/sandbox-topup
**SANDBOX (test/geliştirme)** — GERÇEK ÖDEME DEĞİLDİR. Yalnız `Store:SandboxTopupEnabled=true` (Development) iken açıktır; üretimde 409 `PROVIDER_UNAVAILABLE` (gerçek ödeme sağlayıcısı bu fazda entegre değildir). Gövde: `{ amount (0<a≤100000), idempotencyKey (1..128) }` → sağlayıcı receipt'i SUNUCU tarafında doğrulanır, sonra bakiye + ledger AYNI transaction'da yazılır. İdempotent: aynı anahtar yeniden oynatılırsa mevcut işlem döner. Geçersiz receipt 400 `RECEIPT_INVALID`.

### GET /api/v1/store/catalog
Aktif ürünler: `{ currency: "APP", products: [{ sku, kind: AvatarCosmetic|Accessory|AnimationEntitlement|RoomDecoration, name, description, price, currency, owned }] }`. **Fiyat yalnız sunucudan** — satın alma isteğinde fiyat alanı gönderilemez.

### GET /api/v1/store/entitlements
Kullanıcının ETKİN yetkileri: `{ items: [{ sku, kind, name, grantedAt }] }` (revoked olanlar listelenmez).

### POST /api/v1/store/purchase
Bakiyeden satın alma. Gövde: `{ sku (1..64), idempotencyKey (1..128) }` — **`price` alanı istemciden gelirse 400 `VALIDATION_FAILED` (katı red — client tampering)**. Yanıt: `{ orderId, sku, price, currency, status, balance }`. Hatalar: 404 `PRODUCT_NOT_FOUND`, 409 `INSUFFICIENT_FUNDS`, 409 `CONCURRENCY_CONFLICT` (eşzamanlı double-spend denemesi), 409 `ORDER_NOT_REFUNDABLE` vb. Aynı `(kullanıcı, idempotencyKey)` yeniden oynatımı AYNI siparişi döndürür (yeni harcama yok).

### POST /api/v1/store/orders/{orderId}/refund
Iade simülasyonu (sandbox; sağlayıcı iadesi/itiraz sinyalinin karşılığı). Gövde: `{ reason: "provider_refund" | "chargeback" }` → bakiyeye iade + yetki geri alma + sipariş `Refunded`. İdempotent (ikinci iade kredi üretmez). Yalnız sandbox ayarı açıkken.

### POST /api/v1/store/orders/{orderId}/revoke
Ürün yetkisi geri alma (product revoke — operasyonel/ihlal): yetki kalkar, **bakiye iadesi YOK**. Sahip olmayan kullanıcıya 404 `ORDER_NOT_FOUND` (varlık sızıntısı yok).

### Ledger kuralları
- `wallet_transactions`: `reference` ve `idempotency_key` DB düzeyinde TEKİL; `amount > 0` check.
- `ledger_entries`: `(transaction_reference, direction)` TEKİL; satırlar güncellenemez (yalnız eklenir).
- `wallets.balance >= 0` check constraint + EF concurrency token (double-spend: paralel yazmada ikinci UPDATE 0 satır etkiler → 409).
- Denetim: `Σcredit − Σdebit == balance` (StoreEconomyTests doğrular).

## Moderasyon ve Gizlilik (Faz 14 — prompts/14)

### POST /api/v1/moderation/reports
Şikâyet raporu: gövde `{ targetType: "User"|"Object"|"ChatMessage", targetReference? (≤128, agent/nesne UUID ya da mesaj kaynağı), targetAppUserId? (GUID), reasonCode (katalog: Harassment|Hate|Spam|InappropriateContent|Cheating|PrivacyViolation|Other), description (≤2000) }`. Yanıt `{ caseId, status: "Open", targetType, reasonCode, createdAt }`. Katalog dışı gerekçe 400 `VALIDATION_FAILED`. Rate limit 20/dk.

### GET /api/v1/moderation/reports
Kullanıcının KENDİ raporları + durumları (şeffaflık): `{ items: [{ caseId, status, targetType, reasonCode, createdAt, updatedAt }] }`.

### Block / mute (self-servis)
- `POST /api/v1/moderation/blocks` gövde `{ appUserId }` → engelle (idempotent; kendini engelleme 400). `DELETE /api/v1/moderation/blocks/{appUserId}` → çöz. `GET /api/v1/moderation/blocks` → liste.
- `POST /api/v1/moderation/mutes` / `DELETE .../mutes/{appUserId}` / `GET .../mutes` → sessize alma (yalnız sohbet görünürlüğü).
- Politika etkisi (WS hattında uygulanır): **block** → engellenen kullanıcının chat mesajları engelleyene İLETİLMEZ + arkadaşlık teklifi `POLICY_VIOLATION` ile reddedilir + DM kesilir; **mute** → yalnız chat görünürlüğü. Tek yönlüdür (B, A'yı engellemişse A'nın mesajları B'ye gider).

### GET/PUT /api/v1/privacy/settings
Kullanıcının gizlilik ayarları (yalnız kendi): `{ allowDirectMessages: "Everyone"|"Friends"|"None", showOnlineStatus, friendListVisibility: "Everyone"|"Friends"|"Private", showLocation, updatedAt }`. Varsayılan güvenli taraf: DM=Friends, konum kapalı. `showOnlineStatus=false` → `friends.online/offline` presence olayları o kullanıcı için İLETİLMEZ (köprü filtresi).

### POST /api/v1/moderation/cases/{caseId}/appeal
Yaptırım hedefi kullanıcının itirazı: `{ appealText (1..2000) }` → vaka `Appealed` durumuna geçer. Yalnız hedef itiraz edebilir (başkası 404 `CASE_NOT_FOUND`); yalnız `Actioned` vakaya itiraz edilir (409 `APPEAL_NOT_ALLOWED`).

### Moderatör uçları (RBAC: `app_role` claim'i "moderator" ya da "admin")
- `GET /api/v1/moderation/cases?status=` — vaka kuyruğu.
- `POST /api/v1/moderation/cases/{caseId}/actions` — gövde `{ action: Claim|Note|Mute|Unmute|Ban|Unban|Dismiss|Resolve, notes (ZORUNLU 1..2000 — keyfi işlem engeli), reasonCode?, banUntil? }`. Mute = süreli sohbet yasağı (ChatOnly ban; `banUntil` zorunlu), Ban = giriş engeli. Yaptırım + vaka güncellemesi + audit kaydı AYNI DB transaction'ında.
- `GET /api/v1/moderation/cases/{caseId}/actions` — vakanın değişmez audit zinciri (kim, ne zaman, ne, hangi gerekçeyle).
- Normal kullanıcı token'ı ile moderatör uçları **403** (rol izolasyonu test edildi).

### Ban etkisi
Banlı kullanıcı: login 403 `USER_BANNED`; geçerli token'ı varsa bile WS `/ws` bağlantısı 403. Süreli ban dolunca kısıt kalkar. `Unban` yalnız moderatör eylemiyle (audit'e yazılır).

### GET /api/v1/account/export
Kullanıcı verisinin JSON dışa aktarılması (KVKK/GDPR taşınabilirlik): gizlilik ayarları, engel/sessiz listeleri, açtığı şikâyetler, cüzdan özeti, etkin yetkiler, aktif ban bilgisi. Yalnız KENDİ verisi.

### Hesap silme (Görev 5)
- `POST /api/v1/account/deletion-request` → talep `Scheduled` (7 gün bekleme penceresi; ikinci talep 409 `DELETION_ALREADY_SCHEDULED`).
- `DELETE /api/v1/account/deletion-request` → vazgeçme.
- `POST /api/v1/account/deletion-request/complete` → bekleme DOLMUŞSA anonimleştirme uygulanır (erken çağrı 409 `DELETION_GRACE_NOT_ELAPSED`). Gizlilik ayarları tam kapalıya döner, block/mute kayıtları temizlenir; **ekonomi kayıtları değişmez ledger'da saklanır** (yasal saklama — docs/PRIVACY_RETENTION.md).

## Rate limit (Faz 02)
- Moderasyon/gizlilik yazma uçları (Faz 14): rapor/block/mute/itiraz/silme talebi — **20/dk** (`moderation` policy).

| Politika | Kapsam | Sınır |
|---|---|---|
| `auth` (`/dev/login`) | IP başına | 5 istek/dk (sabit pencere, kuyruksuz) |
| `api` (`/api/v1/*`) | Kullanıcı başına (anonimde IP) | 100 istek/dk |
| `ws` (`/ws`) | Kullanıcı başına | 2 eşzamanlı bağlantı |
| `assets` (`/api/v1/assets/*`) | Kullanıcı başına (anonimde IP) | 30 istek/dk (Faz 08) |
| `store` (mağaza YAZMA uçları: `sandbox-topup`, `purchase`, `refund`, `revoke`) | Kullanıcı başına | 20 istek/dk (Faz 13) |

Sınır aşıldığında 429 + `RATE_LIMITED` hata zarfı; sabit pencereli politikalarda `Retry-After` (saniye) başlığı döner.

## Üretim kuralları

- Development dışında `/dev/*` uçları hiç eşlenmez; `IDevUserStore` DI'da kayıtlı değildir.
- Development dışında varsayılan geliştirme imza anahtarıyla açılış **reddedilir** (`Auth:SigningKey` zorunlu; örn. `AUTH__SIGNINGKEY` ortam değişkeni).
- Parola, token ve capability URL'leri hiçbir log'a yazılmaz (test kapsamı: `LoggingRedactionTests`; caps URL kapsamı Faz 03'te adapter'a genişletilecek).
