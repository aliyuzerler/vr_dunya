# WebSocket Sözleşmesi — v1

Faz 02 iskeleti + Faz 03 gerçek grid bağlantısı: kimlik doğrulamalı handshake, oturum yaşam döngüsü, `session.state` olayı ve **gerçek OpenSimulator login/logout** (LibreMetaverse adapter). **OpenSimulator olay akışı (avatar hareketi, sohbet, teleport…) Faz 04'te eklenir**; bu belge Faz 03'te gerçek olarak çalışan kısmı tanımlar.

## Bağlantı

- **Adres**: `GET /ws` (HTTP 1.1 Upgrade). `Authorization: Bearer <JWT>` başlığı zorunludur (mobil React Native WebSocket istemcisi özel başlık destekler; tarayıcı istemcilerinde ileride `?access_token=` sorgu parametresi değerlendirilebilir — karar Faz 05).
- İsteğe bağlı sorgu parametresi: `?grid=<grid-kimliği>` (yoksa `default`; Faz 03 kısıtı: tek varsayılan grid — `OpenSim:LoginUri`'de yapılandırılan. Başka grid kimliği `AwaitingGrid` ile sonuçlanır; çoklu grid kayıt defteri Faz 04+).
- **Reddetme biçimleri**:
  - Token yok/geçersiz → `401` (yükseltme yok)
  - Kullanıcı başına 2 eşzamanlı bağlantı aşılmışsa → `429` + `RATE_LIMITED` hata zarfı
  - Banlı kullanıcı (Faz 14, tam ban): `403` `USER_BANNED` — token geçerli olsa bile WS reddedilir (login reddi yalnız başına yeterli değildir)
  - WebSocket yükseltmesi olmayan istek → `400` + `WEBSOCKET_REQUIRED`
- Sunucu, HTTP düzeyinde 30 sn'de bir ping çerçevesi gönderir (`KeepAliveInterval`).

## İlk olay: `session.state`

Bağlantı kurulunca gateway bir **oturum** açar (domain: `AppSession`; kalıcılık: `gateway.sessions` tablosu) ve istemciye ilk olayı gönderir:

```json
{
  "eventId": "f77c82a0-23ce-4991-91cf-c6275d4736a8",
  "type": "session.state",
  "schemaVersion": 1,
  "sessionId": "447eee71-4f3b-4251-b033-71dfde1b1c46",
  "occurredAt": "2026-12-05T01:37:38.7722516+00:00",
  "payload": {
    "status": "AwaitingGrid",
    "reconnectState": "Pending",
    "agentId": null
  }
}
```

- Zarf sözleşmesi (tek kaynak): `packages/contracts/schemas/v1/event-envelope.schema.json`; `session.state` payload sözleşmesi: `schemas/v1/events/session-state.schema.json`.
- `eventId` UUID v4'tür; istemci tekilleştirme (deduplication) için kullanır.
- **Faz 08**: payload'da opsiyonel `agentId` (OpenSim agent UUID'si) — oturum grid'e bağlandığında (Active) dolu, diğer durumlarda `null`. İstemci kendi avatarını `world.avatar.*` olaylarındaki `avatarId` ile eşleştirip sahnedeki kendi placeholder avatarını işaretlemek için kullanır; başka kimlik amacı taşımaz.
- **Faz 03 gerçeği**: WS açılışında sunucu GERÇEK grid login'i yapar (LibreMetaverse; kimlik bilgileri sunucu tarafından eşlenir — `IOpenSimCredentialStore`; istemciden ASLA alınmaz). Login süresi WS handshake'i bloklar (`OpenSim:LoginTimeoutSeconds`, varsayılan 15 sn; Faz 04'te olay bazlı akışa döner). Sonuçlara göre ilk olay:
  - login başarılı → `status: "Active"`, `reconnectState: "None"` (gerçek agent oturumu açılır; kanıt: `GridLoginIntegrationTests`)
  - grid reddetti (ör. yanlış hesap) → `status: "Failed"`, `reconnectState: "Aborted"`
  - grid yapılandırılmamış / geçici ağ koşulu / eşzamanlı oturum sınırı → `status: "AwaitingGrid"`, `reconnectState: "Pending"` (sahte "bağlandı" üretilmez)

### Oturum durum makinesi (Domain: `SessionStatus`)

| Durum | Anlam |
|---|---|
| `AwaitingGrid` | Oturum açıldı; grid bağlantısı bekleniyor (grid yapılandırılmamış/geçici koşul/oturum sınırı dolu) |
| `ConnectingGrid` | Grid login süreci sürüyor (Faz 03'te login senkron bloklar; bu ara durum kalıcılaşmaz, Faz 04'te gözlemlenebilir olur) |
| `Active` | Grid bağlantısı ve olay akışı açık (Faz 03+) |
| `Closed` | Oturum kapandı (istemci/sunucu) |
| `Failed` | Kurtarılamayan hata |

### Yeniden bağlanma durumu (`ReconnectState`)

`None` (sorun yok) → `Pending` (bağlantı bekleniyor) → `Reconnecting` (deneme sürüyor) → `Aborted` (vazgeçildi). Kapalı oturumda `Aborted`.

## İstemciden sunucuya mesajlar (Faz 04: komut sözleşmesi)

Komut zarfı: `packages/contracts/schemas/v1/commands/command-envelope.schema.json`

```json
{
  "commandId": "aabbccdd-1111-4222-8333-777788889900",
  "type": "chat.send",
  "schemaVersion": 1,
  "sessionId": "447eee71-4f3b-4251-b033-71dfde1b1c46",
  "sentAt": "2026-12-05T12:00:00Z",
  "payload": { "message": "merhaba", "chatType": "Normal" }
}
```

**Allowlist (Faz 04 + Faz 09)**: `avatar.move` (bayraklar: forward/backward/left/right/up/down/run/fly — basılı tutma semantiği), `avatar.look` (yaw/pitch: -1..1), `chat.send` (message ≤1024, chatType: Normal/Whisper/Shout), `heartbeat` (boş payload; yalnız etkinlik damgası tazeler), `friends.offer` (agentId UUID, message opsiyonel ≤255 — GERÇEK: Friends.OfferFriendship), `friends.accept` / `friends.decline` (friendId + imSessionId — friends.offer olayından geri gönderilir; GERÇEK: Accept/DeclineFriendship), `friends.remove` (friendId — GERÇEK: TerminateFriendship). `object.touch` (objectLocalId 0..u32 — GERÇEK: Self.Touch; LSL touch event), `avatar.sit` (objectId opsiyonel UUID — GERÇEK: RequestSit / SitOnGround), `avatar.stand` (GERÇEK: Self.Stand), `avatar.animation.start` / `avatar.animation.stop` (animation: yalnız izinli katalog adları wave/dance — GERÇEK: AnimationStart/Stop; UUID eşlemesi adapter kataloğunda), `dialog.reply` (channel + buttonIndex 0..31 + buttonLabel ≤64 + objectId — GERÇEK: ReplyToScriptDialog; buton yalnız sunucunun gönderdiğiyle), `teleport.request` (region 1..64 + opsiyonel x/y/z sayısal — GERÇEK: Self.TeleportAsync; durum teleport.state ile bildirilir, komut kabulü varış DEĞİLDİR). Diğer komut türleri (inventory.request…) sonraki fazlarda.

**İşlem hattı**: JSON çözümleme → allowlist → şema sürümü → **session ownership** (zarftaki sessionId bağlantının oturumuyla eşleşmeli) → tür bazlı payload doğrulama → tür bazlı rate limit → adapter'da yürütme. Kabul edilen komut için ack olayı YOKTUR (sonucu olay akışı taşır); reddedilen her komut sözleşmeli `command.rejected` olayıyla döner.

**Rate limit (oturum+tür başına)**: avatar.move/look 30/sn, chat.send 20/dk, heartbeat 5/sn, friends.offer 5/dk, friends.accept/decline 10/dk, friends.remove 5/dk, object.touch 10/dk (input spam), avatar.sit/stand 10/dk, avatar.animation.start/stop 12/dk, dialog.reply 20/dk (Faz 11), teleport.request 6/dk (Faz 12).

### Red kodları (command.rejected)

| Kod | Anlam |
|---|---|
| `MALFORMED_JSON` | Komut geçerli JSON değil |
| `SCHEMA_VERSION_UNSUPPORTED` | Yalnız v1 desteklenir |
| `COMMAND_UNKNOWN` | Allowlist dışı komut türü |
| `SESSION_MISMATCH` | Zarftaki sessionId bağlantıyla eşleşmiyor (komut enjeksiyonu engellenir) |
| `VALIDATION_FAILED` | Payload alanları geçersiz (tür/aralık/uzunluk) |
| `RATE_LIMITED` | Komut sınıra ulaştı |
| `NOT_ACTIVE` | Oturumun canlı grid bağlantısı yok |
| `EXECUTION_FAILED` | Grid tarafında yürütme hatası |
| `POLICY_VIOLATION` | Moderasyon/gizlilik politikası komutu reddeder (Faz 14: hedef kullanıcı göndereni engellemiş → `friends.offer` reddi) |

Bilinmeyen içerik çökertmez (AGENTS.md §5); her zaman sözleşmeli red veya sessiz kabul.

## Sunucudan istemciye olay akışı (Faz 04)

### Moderasyon/gizlilik filtreleri (Faz 14 — prompts/14)

Olay hattı köprüde (LibreMetaverseEventBridge) politika filtresinden geçer:

- **chat.message**: gönderen alıcının **block/mute** listesindeyse ya da gönderende moderatör **sohbet yasağı** (ChatOnly ban) varsa mesaj o kullanıcıya İLETİLMEZ (olay sessizce düşürülür; blok tek yönlüdür).
- **friends.online / friends.offline**: kullanıcının `showOnlineStatus=false` ayarı varsa presence olayları o kullanıcının oturumuna İLETİLMEZ (çevrimiçi durumu sızdırılmaz).
- **friends.offer**: hedef kullanıcı göndereni engellemişse komut `POLICY_VIOLATION` red koduyla döner.
- Filtre önbelleği ~30 sn TTL + yazma yollarında anında geçersizleştirme (block/ban/ayar değişikliği anında etkilidir).

Normalleştirilmiş olaylar (LLUDP paket biçimi İSTEMCİYE SIZMAZ — docs/01 kuralı):
`session.state` (Faz 02), `world.region.joined`, `chat.message`, `world.avatar.upsert/transform/remove`, `world.object.upsert/remove`, `friends.snapshot/online/offline/offer/response/removed` (Faz 09), `inventory.changed` (Faz 10), `system.warning|error|info`, `command.rejected`. Şemaları: `schemas/v1/events/`.

**Reconnect/resume (Faz 12 — prompts/12 Görev 5)**: WS koptuğunda oturum hemen kapanmaz; `Gateway:ReconnectGraceSeconds` (varsayılan 45 sn) içinde **aynı sessionId** sorgusuyla (`/ws?sessionId=<uuid>`) dönülürse grid bağlantısı KORUNUR (resume — logout yok, LMV oturumu sürer; `session.state` aynı sessionId ile döner). Grace dolarsa ya da bağlantı düşmüşse yeni login (güvenli re-login) açılır ve eskisi kapanır. Resume sahiplik denetimlidir (başka kullanıcının oturumu resume edilemez); test fabrikasında grace 0'dır (tam kapanış — eski davranış).

**Uygulama durumu (sahte olay üretimi yoktur)**: GERÇEK kaynaklar — SimConnected→region.joined; ChatFromSimulator→chat.message; AvatarUpdate→avatar.upsert/transform; TerseObjectUpdate→avatar.transform (hareket seli); ObjectUpdate→object.upsert; KillObjects→remove (yalnız izlenen localId; UUID uydurulmaz); Disconnected→system.warning(GRID_DISCONNECTED); friendsListReady→friends.snapshot (tam görüntü); FriendOnline/FriendOffline→friends.online/offline; FriendshipOffered→friends.offer (imSessionId kabul/red komutlarında geri gönderilir); FriendshipResponse→friends.response; FriendshipTerminated→friends.removed; ItemReceived→inventory.changed(ItemCreated), FolderUpdated→inventory.changed(FolderChanged) — snapshot verisi REST ucuyla alınır (API.md), olay yalnız yeniden çekme sinyalidir. ScriptDialog→world.object.dialog (mesaj DÜZ METİN; URL'ler bağlantıya dönüştürülmez); AnimationsChanged→world.avatar.animation (self gesture onayı; optimistic pending→confirmed). ScriptDialog→world.object.dialog (mesaj DÜZ METİN; URL'ler bağlantıya dönüştürülmez); AnimationsChanged→world.avatar.animation (self gesture onayı; optimistic pending→confirmed). Faz 12'den GERÇEK: TeleportProgress→teleport.state (LMV TeleportStatus: Start→Requested, Progress, Finished, Failed+errorCode, Cancelled); SimConnected/SimChanged→region.joined payload'ında epoch (her login/region değişiminde artar — istemci değişiminde eski region entity'lerini temizler, aynı epoch'ta reset atlar); epoch ayrıca SimChanged'te izleme tablosunu temizler. Nesne HAREKET akışı (prim terse) Faz 07'ye; DİĞER avatarların animasyon dağıtımı (AvatarAnimation) 3D sahne fazına (PHASE-11.md matris).

**Backpressure ve coalescing**: olay kanalı 256 kapasiteli bounded (DropOldest — en eski düşer, en yeni durum korunur); gönderim döngüsü partiyi (≤32) latest-state stratejisiyle katlar: aynı avatar/object için yalnız en yeni olay kalır, sıra korunur. Remove, aynı partide transform'lardan sonra gelirse kazanır.

**Kalp atışı ve reconnect**: her istemci mesajı etkinlik damgasını tazeler; `Gateway:SessionIdleTimeoutSeconds` (900 sn) sessizlikte bağlantıyı kapatır (heartbeat komutu bunu önler). Sunucu HTTP ping çerçevesi 30 sn'de bir. v1 reconnect stratejisi: istemci YENİ oturumla bağlanır (olay tekrarı/resume yok — Faz 05+ değerlendirilir).

## Bağlantı kapanışı ve boşta kalma

- İstemci Close çerçevesi gönderirse sunucu önce GERÇEK grid logout'unu yapar (LibreMetaverse `LogoutAsync`), sonra oturumu kapatır. Grid logout'u hata verse bile oturum kapanır (hata yutulmaz, uyarıyla loglanır).
- `Gateway:SessionIdleTimeoutSeconds` (varsayılan 900 sn) boyunca mesaj gelmezse sunucu bağlantıyı kapatır.
- Bağlantı hangi yolla düşerse düşsün sunucu oturumu `Closed` yapar (idempotent) — `GET /api/v1/sessions/{id}` üzerinden doğrulanabilir.

## Güvenlik kuralları

- Handshake kimlik doğrulaması zorunludur; her WS olayı için yetkilendirme denetimi oturum sahipliğiyle yapılır (başkasının oturumuna erişim 404).
- Kullanıcı başına 2 eşzamanlı bağlantı sınırı (rate limit `ws` politikası).
- Gizli protokol verisi (circuit code, session key, caps URL) WS olay zarflarına asla girmez.
