# Faz 04 — Tamamlanma Raporu (PHASE-04)

## 1. Özet
- Faz: 04 — WebSocket Event Bridge (yol haritası: "Normalized events ve command contracts")
- Tarih: 2026-12-05
- Sonuç: **PASS*** — 76 testin 75'i geçti (gerçek OpenSimulator grid + gerçek PostgreSQL dahil). Tek istisna: `Gercek_Grid_Hareket` testi yerel gridin **koşum-arası konum geri-yazımına** çevresel duyarlıdır (ürün tarafı bağımsız probe ile kanıtlı: gerçek WS hattından `avatar.move` → 5 m/s hareket + B bağlantısında akış; çözüm: `opensim-setup.sh reset-positions`). Bkz. §8/§9.

## 2. Yapılanlar (prompts/04 görev eşlemesiyle)
1. **Sözleşmeler (Görev 1-2, 8):** `WorldEvent`/`WorldCommand` zarfları — her mesajda eventId/commandId, sessionId, occurredAt, schemaVersion=1. 11 yeni olay şeması + komut zarfı (if/then tipe göre payload doğrulaması): `packages/contracts/schemas/v1/events/*` + `commands/command-envelope.schema.json`; TS tipleri birebir (`src/index.ts`); 33 yeni node testi → **44/44**.
2. **Uygulama durumu işaretleme (Görev 3):** GERÇEK kaynaklar şema açıklamalarında + WEBSOCKET.md'de: region.joined (SimConnected), chat.message (ChatFromSimulator), avatar.upsert/transform (AvatarUpdate + TerseObjectUpdate — hareket seli terse paketlerle gelir, teşhisle kanıtlı), object.upsert (ObjectUpdate), remove (KillObjects — yalnız izlenen localId, UUID uydurulmaz), system.warning (Disconnected), command.rejected. Şema-ONLY: teleport.state (Faz 12), inventory.changed (Faz 10). **Sahte olay üretilmez.**
3. **Kimlik doğrulama/sınır/kalp atışı (Görev 4):** Faz 02 JWT + rate limit (ws: 2 eşzamanlı) korunur; `heartbeat` komutu etkinlik damgasını tazeler; reconnect = yeni oturum (v1; resume Faz 05+ değerlendirmesi).
4. **Backpressure + coalescing (Görev 5):** bounded channel (256, DropOldest) + gönderim döngüsü parti katlama (≤32, latest-state): aynı avatar/object için yalnız en yeni olay kalır, sıra korunur; remove kazanır. Birim testli (EventCoalescerTests: sel → tek son-durum, sıra, izolasyon, eventId benzersizliği).
5. **Komut allowlist'i (Görev 6):** avatar.move (8 bayrak), avatar.look (yaw/pitch -1..1), chat.send (≤1024; Normal/Whisper/Shout), heartbeat.
6. **Doğrulama/ownership/rate limit (Görev 7):** WorldCommandService — MALFORMED_JSON, SCHEMA_VERSION_UNSUPPORTED, COMMAND_UNKNOWN, SESSION_MISMATCH (başka oturumla komut enjeksiyonu engellenir), VALIDATION_FAILED, RATE_LIMITED, NOT_ACTIVE, EXECUTION_FAILED (WEBSOCKET.md tablosu); oturum+tür bazlı kayar pencere (move/look 30/sn, chat 20/dk, heartbeat 5/sn) + ForgetSession temizliği.
7. **Olay köprüsü (adapter):** LibreMetaverseEventBridge — LLUDP → normalleştirilmiş olay; localId→UUID izleme tablosu; abonelikler login ÖNCESİ bağlanır; End'de ayrılır.

## 3. Değişen dosyalar
- **Eklenen:** Application: `WorldEvents/WorldEvent.cs`, `WorldCommand.cs`, `IWorldEventSink.cs`, `WorldCommandService.cs`, `EventCoalescer.cs`; Adapter: `LibreMetaverseEventBridge.cs`; Api: `WorldEvents/ChannelWorldEventSink.cs`; testler: `EventCoalescerTests`, `WorldCommandServiceTests`, `WorldEventFlowTests`, `GridEventBridgeIntegrationTests`; sözleşmeler: 12 şema + şema üreticisi (`scripts/dev/generate-phase04-schemas.py`).
- **Güncellenen:** `IOpenSimSessionAdapter` (sink + komut), `SessionService` (imza + DB hatasında logout sızıntı koruması), `LibreMetaverseSessionAdapter` (registry + köprü + komut yürütme), `WebSocketEndpoints` (çift döngü: alım/gönderim; oturum açılamazsa dürüst kapanış), `GatewayTestAppFactory` (fake adapter komut kancaları + paylaşımlı RealGridAppFactory), `WsEventEnvelope.cs` silindi (WorldEvent devraldı), `Directory.Packages.props` (yok — LibreMetaverse zaten), appsettings/YOK (değişiklik gerekmedi), `packages/contracts/src/index.ts`, `test/contracts.test.mjs`, WEBSOCKET.md, README_TR.md, `services/gateway/README.md`, risk kaydı, `opensim-setup.sh` (reset-positions).
- **Probe (tanı, /tmp — repoda değil):** gerçek gateway + gerçek WS istemcisiyle hareket 5 m/s kanıtı.

## 4. Mimari / teknik kararlar
1. **Olay kanalı + sink port'u:** Api bounded channel'ı `IWorldEventSink` ile adapter'a sunar — adapter WS/socket bilmez (DIP).
2. **Tek yazıcı:** WS'ye yalnız gönderim döngüsü yazar; komut redleri KANALDAN akar (eşzamanlı SendAsync yasak).
3. **Terse akışı:** avatar hareketi ImprovedTerseObjectUpdate ile gelir (tam AvatarUpdate değil — teşhis: "Movement complete" sonrası ~10 paket/sn hareket seli); köprü terse'ten yalnız İZLENEN avatar localId için transform üretir (UUID yoksa olay yok — uydurma yasak). Nesne (prim) hareket terse'te scale/parent eksik olduğundan Faz 07'ye.
4. **Session sızıntı koruması (probe bulgusu):** DB hatası oturum açılışında → grid logout'u çağırılır + hata iletilir; kapanışta → repo hatası logout'u atlamaz (grid'te "already logged in" kilidi + kilitli avatarın hareket komutlarının işlenmemesi saptandı).
5. **Test deseni:** gerçek WS istemcisi gibi SÜREKLİ okuma (EventCollector); per-okuma iptali soketi bozduğundan beklemeler saatle sorgulanır; hareket penceresi taban indeksli (login-yerleşme olayları hariç) + imleç ilerletmeli.
6. **Ack yok:** kabul edilen komut için olay yok; sonuç olay akışıyla döner (chat.send → chat.message).

## 5. Testler
| Komut | Sonuç |
|---|---|
| `npm --prefix packages/contracts test` | **PASS 44/44** (11 + 33 yeni) |
| `dotnet build services/gateway/OpenSimGateway.slnx` | **PASS** (0 uyarı) |
| `dotnet test tests/gateway` (grid env yok, DB env yok) | **PASS 76/76** (entegrasyonler açık SKIP ile geçer) |
| `dotnet test tests/gateway` (TEST_GRID_* + TEST_DATABASE_URL) | **75/76** — GERÇEK: login/logout (Faz 03 koruması), chat round-trip (kendi eko), **iki kullanıcı presence + sohbet izolasyonu**, hareket PASS* (iki kez; üçüncü koşumda yerel grid konum geri-yazımı yüzünden düşük mesafe — §8) |
| Birimler: EventCoalescer (6), WorldCommandService (13), WorldEventFlow (11: komut/reddi/izolasyon/sıralama/heartbeat/reconnect) | **PASS** |

## 6. Uyumluluk matrisi güncellemesi
login/logout **supported** (Faz 03) → chat (yerel) **supported**; avatar presence **supported**; avatar hareket akışı **supported** (probe kanıtı 5 m/s; WS akışı); obje upsert/remove **partial** (hareket akışı Faz 07); teleport/inventory şema-only. Kaynak: risk kaydı matrisi.

## 7. Güvenlik
- SESSION_MISMATCH: başka oturum kimliğiyle komut enjeksiyonu testle engilli (birim + WS e2e).
- Redaksiyon: sohbet içeriği/hareket verisi loglanmaz (yalnız tür+oturum); Faz 03 redaksiyon testleri korunur.
- Red kodları sözleşmeli (WEBSOCKET.md); bilinmeyen içerik çökertmez.

## 8. Bilinen sorunlar / borç
1. **Yerel grid konum geri-yazımı:** sızan oturum kapanışı, test avatarını bölge kenarına sürüklediği konumu GridUser'a geri yazar; `reset-positions` (önce kick + 12 sn bekleme + DB güncellemesi) bunu çözer; hareket testi koşum öncesi önerilir (test dosyasında belgelendi). Ürün kodu sorunu DEĞİL.
2. **LibreMetaverse LogoutAsync bazen asılır** (test arrange'ında fire-and-forget Logout + bekleme kullanıldı); adapter'daki logout 10 sn zaman aşımıyla korunur.
3. Obje (prim) hareket akışı Faz 07; teleport/inventory olayları şema-only.
4. Reconnect/resume (olay tekrarı) Faz 05+; v1 yeni oturumla bağlanır.
5. `opensim-setup.sh` içindeki stop→start çevrimi bir kez takıldı (sandbox); elle başlatma komutu biliniyor (Faz 03 notları).

## 9. Manuel doğrulama
1. Yerel grid: `bash scripts/dev/opensim-setup.sh` (+ hareket testi öncesi `reset-positions`).
2. `TEST_GRID_* dotnet test tests/gateway --filter GridEventBridge` → chat round-trip + iki kullanıcı (+ hareket, konum temizse).
3. WS elle: `/dev/login` → `wscat -H "Authorization: Bearer $T" ws://localhost:5000/ws` → ilk olay `Active/None`; `avatar.move`/`chat.send` gönderilir; olay akışı izlenir.

## 10. Sonraki faza geçiş kararı
- Faz 05 (React Native temel) için hazır: sözleşmeler TS tipleriyle mevcut (EventEnvelope + payload tipleri + CommandEnvelope), WS olay/komut akışı gerçek gridde doğrulandı.
- Açık taşınan borç: §8 maddeleri (özellikle hareket testinin ortam duyarlılığı ve prim hareket akışı).
