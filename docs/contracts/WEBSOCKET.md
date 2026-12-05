# WebSocket Sözleşmesi — v1

Faz 02 iskeleti + Faz 03 gerçek grid bağlantısı: kimlik doğrulamalı handshake, oturum yaşam döngüsü, `session.state` olayı ve **gerçek OpenSimulator login/logout** (LibreMetaverse adapter). **OpenSimulator olay akışı (avatar hareketi, sohbet, teleport…) Faz 04'te eklenir**; bu belge Faz 03'te gerçek olarak çalışan kısmı tanımlar.

## Bağlantı

- **Adres**: `GET /ws` (HTTP 1.1 Upgrade). `Authorization: Bearer <JWT>` başlığı zorunludur (mobil React Native WebSocket istemcisi özel başlık destekler; tarayıcı istemcilerinde ileride `?access_token=` sorgu parametresi değerlendirilebilir — karar Faz 05).
- İsteğe bağlı sorgu parametresi: `?grid=<grid-kimliği>` (yoksa `default`; Faz 03 kısıtı: tek varsayılan grid — `OpenSim:LoginUri`'de yapılandırılan. Başka grid kimliği `AwaitingGrid` ile sonuçlanır; çoklu grid kayıt defteri Faz 04+).
- **Reddetme biçimleri**:
  - Token yok/geçersiz → `401` (yükseltme yok)
  - Kullanıcı başına 2 eşzamanlı bağlantı aşılmışsa → `429` + `RATE_LIMITED` hata zarfı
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
    "reconnectState": "Pending"
  }
}
```

- Zarf sözleşmesi (tek kaynak): `packages/contracts/schemas/v1/event-envelope.schema.json`; `session.state` payload sözleşmesi: `schemas/v1/events/session-state.schema.json`.
- `eventId` UUID v4'tür; istemci tekilleştirme (deduplication) için kullanır.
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

## İstemciden sunucuya mesajlar (Faz 02)

- **Komut sözleşmesi yoktur** (Faz 04'te `CommandEnvelope` ile gelir). Gönderilen her metin mesajı yalnız oturumun etkinlik damgasını (`lastActivityAt`) tazeler.
- Bilinmeyen mesajlar **yok sayılır ve çökertmez** (AGENTS.md §5).

## Bağlantı kapanışı ve boşta kalma

- İstemci Close çerçevesi gönderirse sunucu önce GERÇEK grid logout'unu yapar (LibreMetaverse `LogoutAsync`), sonra oturumu kapatır. Grid logout'u hata verse bile oturum kapanır (hata yutulmaz, uyarıyla loglanır).
- `Gateway:SessionIdleTimeoutSeconds` (varsayılan 900 sn) boyunca mesaj gelmezse sunucu bağlantıyı kapatır.
- Bağlantı hangi yolla düşerse düşsün sunucu oturumu `Closed` yapar (idempotent) — `GET /api/v1/sessions/{id}` üzerinden doğrulanabilir.

## Güvenlik kuralları

- Handshake kimlik doğrulaması zorunludur; her WS olayı için yetkilendirme denetimi oturum sahipliğiyle yapılır (başkasının oturumuna erişim 404).
- Kullanıcı başına 2 eşzamanlı bağlantı sınırı (rate limit `ws` politikası).
- Gizli protokol verisi (circuit code, session key, caps URL) WS olay zarflarına asla girmez.
