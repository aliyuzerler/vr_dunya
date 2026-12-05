# FAZ 04 — WebSocket Event Bridge ve Normalize Dünya Sözleşmeleri

## Hedef

LibreMetaverse/OpenSimulator event'lerini mobil istemcinin kullanacağı güvenli ve versiyonlanmış event akışına dönüştür.

## Görevler

1. `WorldEvent` ve `WorldCommand` sözleşmelerini tanımla. Her mesajda `schemaVersion`, `eventId`, `sessionId`, `occurredAt` alanı olsun.
2. Normalized event türleri: session state, region joined/left, avatar upsert/remove/transform, object upsert/remove, chat message, inventory notification, teleport state, warning/error.
3. İlk turda gerçekten alınabilen event'leri implementation status ile işaretle. Sahte event üretme.
4. WebSocket authentication, authorization, per-user connection limit, heartbeat, reconnect/resume stratejisi ekle.
5. Backpressure ve event coalescing uygula. Transform event flood'unu sınırlamak için latest-state strategy kullan.
6. Komut allowlist'i ekle: avatar move/look ve chat send ilk hedef; diğerleri sonraki faz.
7. Inbound command validation, rate limiting ve session ownership kontrolü yap.
8. WebSocket protokol hata kodlarını belgele.

## Testler

- Event schema contract tests.
- WebSocket reconnect, heartbeat, unauthorized command, session mismatch.
- Event ordering / duplicate handling.
- Two-user isolation integration.

## Kabul

- Mobile client OpenSimulator paket formatlarını bilmez.
- WebSocket event stream sürümlenmiştir.
- Backpressure ve disconnect durumu yönetilir.
- Faz raporu oluşturulur.
