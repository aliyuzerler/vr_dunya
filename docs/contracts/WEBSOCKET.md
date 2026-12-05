# WebSocket Sözleşmesi — v1

Faz 02 iskeleti: kimlik doğrulamalı handshake, oturum yaşam döngüsü ve `session.state` olayı. **OpenSimulator olay akışı (avatar hareketi, sohbet, teleport…) Faz 04'te eklenir**; bu belge Faz 02'de gerçek olarak çalışan kısmı tanımlar.

## Bağlantı

- **Adres**: `GET /ws` (HTTP 1.1 Upgrade). `Authorization: Bearer <JWT>` başlığı zorunludur (mobil React Native WebSocket istemcisi özel başlık destekler; tarayıcı istemcilerinde ileride `?access_token=` sorgu parametresi değerlendirilebilir — karar Faz 05).
- İsteğe bağlı sorgu parametresi: `?grid=<grid-kimliği>` (yoksa `default`; gerçek grid kayıt defteri Faz 03'te gelir, en fazla 128 karakter).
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
- **Faz 02 gerçeği**: grid bağlantısı henüz yoktur (OpenSimAdapter katmanı Faz 03'te LibreMetaverse ile dolacak). Bu yüzden açılışta `status: "AwaitingGrid"` ve `reconnectState: "Pending"` gönderilir — sahte bir "bağlandı" durumu **üretilmez**.

### Oturum durum makinesi (Domain: `SessionStatus`)

| Durum | Anlam |
|---|---|
| `AwaitingGrid` | Oturum açıldı; grid bağlantısı bekleniyor (Faz 02'de kalıcı durum) |
| `ConnectingGrid` | Grid login süreci sürüyor (Faz 03) |
| `Active` | Grid bağlantısı ve olay akışı açık (Faz 03+) |
| `Closed` | Oturum kapandı (istemci/sunucu) |
| `Failed` | Kurtarılamayan hata |

### Yeniden bağlanma durumu (`ReconnectState`)

`None` (sorun yok) → `Pending` (bağlantı bekleniyor) → `Reconnecting` (deneme sürüyor) → `Aborted` (vazgeçildi). Kapalı oturumda `Aborted`.

## İstemciden sunucuya mesajlar (Faz 02)

- **Komut sözleşmesi yoktur** (Faz 04'te `CommandEnvelope` ile gelir). Gönderilen her metin mesajı yalnız oturumun etkinlik damgasını (`lastActivityAt`) tazeler.
- Bilinmeyen mesajlar **yok sayılır ve çökertmez** (AGENTS.md §5).

## Bağlantı kapanışı ve boşta kalma

- İstemci Close çerçevesi gönderirse sunucu düzgünce kapatır.
- `Gateway:SessionIdleTimeoutSeconds` (varsayılan 900 sn) boyunca mesaj gelmezse sunucu bağlantıyı kapatır.
- Bağlantı hangi yolla düşerse düşsün sunucu oturumu `Closed` yapar (idempotent) — `GET /api/v1/sessions/{id}` üzerinden doğrulanabilir.

## Güvenlik kuralları

- Handshake kimlik doğrulaması zorunludur; her WS olayı için yetkilendirme denetimi oturum sahipliğiyle yapılır (başkasının oturumuna erişim 404).
- Kullanıcı başına 2 eşzamanlı bağlantı sınırı (rate limit `ws` politikası).
- Gizli protokol verisi (circuit code, session key, caps URL) WS olay zarflarına asla girmez.
