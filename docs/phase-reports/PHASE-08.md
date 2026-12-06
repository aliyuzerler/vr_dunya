# Faz 08 — Tamamlanma Raporu (PHASE-08)

## 1. Özet
- Faz: 08 — Avatar ve Hareket (docs/07 "Placeholder avatar + movement") + Faz 07'den devreden asset endpoint (PHASE-07 §6, madde 1)
- Tarih: 2026-12-06
- Sonuç: **PASS** — hareket hattı uçtan uca canlı: dünya ekranına basılı-tutma HUD eklendi (avatar.move/avatar.look, gateway rate limitinin altında 10 komut/sn tavan), authoritative avatar transform'ları interpolasyon + sınırlı dead-reckoning ile yumuşatılıyor (authoritative store alanı ASLA yazılmıyor), session.state'e agentId eklendiği için istemci kendi avatarını minimap'ta işaretleyebiliyor. Faz 07'den ertelenen gateway asset endpoint'i (imzalı URL + ≤2 MB + MIME allowlist + disk cache) ve prim→GLB adapter hattı (MeshFoundry → GltfExporter) implemente edildi ve test edildi. 3D görselleştirme hâlâ AÇIKÇA ETİKETLENMİŞ yer tutucudur: renderer kararı PHASE-06 §5 runbook'u cihaz ölçümü gerektirir ve sandbox'ta cihaz yok — karar bilinçli olarak FAZ SONRASI'na açık bırakıldı (aşağıda §6).

## 2. Yapılanlar
1. **Hareket komut denetleyicisi (`movement-controller.ts` — yeni):** saf, zaman-enjekte-edilebilir mantık: bayrak durumu (forward/backward/left/right/up/down/run/fly), yaw/pitch (-1..1 kırpımlı). Zamanlama: değişim anında komut; aktif bayrak sürerken 250 ms'de bir yeniden gönderim; boşta komut ÜRETİLMEZ (boş trafik yok); hem move hem look değişirse önce move (look bir sonraki tikte). `releaseAll()` çıkışta durdurma komutu üretir. Tavan 10 komut/sn < gateway 30/sn limiti (docs/contracts/WEBSOCKET.md).
2. **Movement HUD (`movement-hud.tsx` — yeni):** basılı tutma düğmeleri (pressIn/pressOut), Koş/Uç aç-kapa, aktif bayrak görsel durumu. Protokol bilmez: yalnız enjekte edilen `onCommand` çağırır (AGENTS.md §4). Bağlantı kapanışı/ekran çıkışında cleanup aktif bayrakları releaseAll ile bırakır (React 18 async cleanup — testler flush ile doğrular). Oturum Active değilken ekran "hareket için bağlı ve aktif oturum gerekir" iletisi gösterir (sahte başarı yok).
3. **İnterpolasyon katmanı (`avatar-interpolation.ts` — yeni):** authoritative örnekler istemci ALIM zamanıyla damgalanır (sunucu saati skew'i önlenir); `sampleAt(now)` = 120 ms görsel gecikme içinde iki örnek arasında lerp + kısa-yol slerp (quaternion normalize güvenli), aşımada ≤250 ms doğrusal dead-reckoning (uzun kopuşta pozisyon birikmez). Out-of-order örnek yoksayılır (sayaç), avatar başına 3 örnek üst sınırı, remove/reset temizliği, bozuk payload çökertmez. `useDisplayEntities` hook'u görüntüleme kopyası üretir — **authoritative world-store değişmez** (AGENTS.md §7); `Date.now()` yalnız effect içinde okunur (react-hooks purity/refs kuralları lint'te doğrulandı).
4. **Self-avatar işareti:** `session.state` payload'una opsiyonel `agentId` eklendi (gateway: `session.OpenSimAgentId`; Active'te dolu, değilse null). Sözleşme: `session-state.schema.json` (+agentId, uuid|null) + TS tipi + node testleri; istemci `connection-store.selfAgentId`; minimap'ta kendi avatarı cyan halkalı büyük nokta (`minimap-self`).
5. **Asset endpoint (gateway — Faz 07 §6 tasarımının uygulaması):**
   - `POST /api/v1/sessions/{sessionId}/assets/{assetId}/signed-url` — JWT + **ownership** (başkasının oturumu 404; SessionService.GetSessionForOwnerAsync), HMAC-SHA256(assetId:sessionId:exp, unix saniye) imzalı ≤60 sn URL döner; anahtar yapılandırılmamışsa 503 `ASSET_SIGNING_UNAVAILABLE` (sahte başarı yok).
   - `GET /api/v1/assets/{assetId}.glb` — anonim (kimlik doğrulaması = imza + süre); `assets` rate-limit politikası (30/dk, kullanıcı yoksa IP); süresi dolmuş → 401, bozuk imza → 403 (sabit-zaman karşılaştırma), eksik zarf → 400; kaynak NotFound→404 / Unsupported→422 / TooLarge→413; yanıt `model/gltf-binary` MIME allowlist; `Assets:MaxGlbBytes` (2 MB) kaynak tarafında da çift kontrol; istek başına 10 sn timeout (504).
   - `DiskAssetCache` (Infrastructure): assetId başına dosya, TTL dosya yazım zamanından (15 dk), atomik yazım (temp+move), bellek-içi isabet haritası (64 parça üst sınır).
   - **Gerçek kaynak hattı:** `LibreMetaverseSessionAdapter` artık `IAssetContentSource` da karşılar: canlı oturumun region'ında prim UUID taraması (`Simulator.ObjectsPrimitives`) → parametrik prim (PCode.Prim, sculpt olmayan) → `MeshFoundry.GenerateFacetedMesh(High)` → `GltfExporter.ToGlb()` — Faz 00/06 spike'larında kanıtlanan üretim hattının adapter'a taşınması. Sculpt/mesh/tree → Unsupported (Faz 09+), prim yok → NotFound; üretim hatası sahte başarıyla MASKELANMAZ.
6. **Ölçü değildir dürüstlük notu:** asset testleri AÇIKÇA ETİKETLENMİŞ `FakeAssetContentSource` ile koşar (sandbox'ta canlı grid yok); gerçek grid hattı derleme + Release build ile doğrulanır, canlı doğrulama env-gated (TEST_GRID_*) kalıbıyla Faz 09+'da yapılır.

## 3. Testler
- **MovementController (10 test):** değişim-anında komut, 250 ms yeniden gönderim, boşta trafik yok, look kırpımı/tekrar no-op, move>look öncelik, releaseAll, bilinmeyen bayrak yoksayılır.
- **AvatarInterpolationBuffer (9 test):** örnek yok → null (sahte pozisyon yok), tek örnek authoritative, lerp orta nokta, dead-reckoning üst sınır kırpımı (500 ms aşım → 250 ms), out-of-order sayacı, örnek üst sınırı, pushFromEvent (upsert/transform/remove), bozuk payload, reset.
- **MovementHud (5 test):** düğmeler görünür, pressIn/pressOut → move komutları, Koş toggle, disabled → komut yok, unmount'ta durdurma + enjekte controller durum paylaşımı (fake timers + act flush).
- **connection-store (+5 test):** agentId → selfAgentId, null güvenliği, interpolasyon tamponu besleme/temizlik, reset.
- **Sözleşmeler:** 45/45 (agentId'li session-state şeması: dolu/null/tip reddi).
- **Gateway (89/89; 13 yeni):** asset uçları (10 test: 401 anonim, 404 ownership, 503 imzasız, URL zarfı, 200+MIME+cache isabeti `Calls==1`, 403 bozuk imza, 400 eksik zarf, 401 süre dolmuş — kaynak çağrılmadan, 404, 413, 422) + session.state agentId (2 test: Active dolu / AwaitingGrid null). Test fabrikasına `FakeAssetContentSource` (etiketli double) + benzersiz disk cache dizini (testler arası cache sızıntısı bulundu, izole edildi).
- **Mobil kapılar:** lint ✓ (react-hooks/refs + purity ihlalleri `useState` initializer + effect-only ref yazımıyla giderildi), typecheck ✓ (0 hata), format ✓, **jest 155/155** (127 eski + 28 yeni). Contracts'a `CommandPayload` birleşimi eklendi; komut gönderim zinciri (HUD→worldConnection→WorldSocket) tam tipli.
- **Gateway kapılar:** `dotnet build` ✓ (Debug + **Release**, 0 uyarı), `dotnet test` ✓ 89/89.

## 4. Değişen dosyalar
- **Gateway:** `WorldEvent.cs` (SessionState+agentId), `WebSocketEndpoints.cs` (agentId geçişi), `Application/Assets/AssetPorts.cs` (yeni), `Infrastructure/Assets/{AssetOptions,HmacAssetSigner,DiskAssetCache}.cs` (yeni), `Infrastructure/DependencyInjection.cs` (asset DI), `OpenSimAdapter/{csproj,LibreMetaverseSessionAdapter.cs}` (IAssetContentSource + MeshFoundry/ModelFormats paketleri), `Api/Endpoints/AssetEndpoints.cs` (yeni), `Api/RateLimiting/RateLimitSetup.cs` (assets politikası), `Api/Program.cs` (kayıt + map), `appsettings*.json` (Assets bölümü; dev SigningKey yalnız Development'ta).
- **Contracts:** `src/index.ts` (SessionStatePayload.agentId, CommandPayload), `schemas/v1/events/session-state.schema.json` (+agentId), `test/contracts.test.mjs` (+1 test).
- **Mobile:** `src/world/{movement-controller,avatar-interpolation,use-display-entities}.ts` (yeni), `src/components/world/{movement-hud}.tsx` (yeni), `region-minimap.tsx` (selfAvatarId), `src/app/world.tsx` (HUD + display entities), `src/state/connection-store.ts` (selfAgentId + tampon besleme), `src/services/ws/{world-socket,world-connection}.ts` (CommandPayload tiplemesi + sendCommand geçişi), `src/strings.ts` (+10 anahtar), testler: `movement-controller.test.ts` (yeni), `avatar-interpolation.test.ts` (yeni), `movement-hud.test.tsx` (yeni), `connection-store.test.ts` (+5).
- **Docs:** bu rapor, `docs/contracts/API.md` (asset uçları + hata kodları), `docs/contracts/WEBSOCKET.md` (agentId notu).

## 5. Kabul maddeleri karşılaştırması (roadmap "Placeholder avatar + movement")
| Madde | Durum |
|---|---|
| Placeholder avatar gösterimi | **PASS** — avatar varlıkları placeholder-box (0.6×1.8×0.6) + minimap; self avatar agentId ile işaretli |
| Hareket komutları grid'e gidiyor | **PASS** — HUD → avatar.move/look → gateway (Faz 04 hattı, allowlist+rate limit+ownership) → LibreMetaverse `Self.Movement` (Faz 04'ten beri gerçek); fake adapter ile komut yürütme testleri + gerçek grid testleri env-gated |
| Hareket yumuşatma (tahmin/interpolasyon) | **PASS** — interpolation + sınırlı dead-reckoning; authoritative store yazılmıyor (AGENTS.md §7) |
| Asset endpoint (Faz 07 §6 devri) | **PASS** — imzalı URL + sınırlar + cache + gerçek kaynak hattı; canlı grid doğrulaması env-gated |
| Faz raporu | **PASS** — bu rapor |

## 6. Bilinen sorunlar / açık maddeler (Faz 09'a)
1. **3D renderer kararı AÇIK:** PHASE-06 §5 runbook'u cihaz (Android/iOS) ölçümü gerektirir; sandbox'ta cihaz/emülatör yok. `IWorldRenderer` portu + `diffWorldScene` + shape/GLB hattı hazır; karar cihaz çalışmalarıyla kapanana kadar dünya ekranı 2D minimap + etiketli 3D yer tutucu gösterir. Ekran görüntüleri taslak HTML önizlemedir (cihaz görüntüsü değil — açık etiketli).
2. **Asset uçlarının canlı grid doğrulaması env-gated:** FakeAssetContentSource ile koşan testler gerçek grid davranışı DEĞİLDİR (AGENTS.md §9); prim→GLB üretimi gerçek region'da TEST_GRID_* ile ayrıca doğrulanmalı (endpoint+auth+404 yolu Faz 09'da env-gated test olarak eklenir).
3. **avatar.look semantiği:** gateway bayrak tabanlı dönüş (TurnLeft/Right/PitchPos/PitchNeg) — sürekli oran (analog joystick) için AgentUpdate yaw/pitch hattı Faz 09+ değerlendirilir; HUD şu an basılı-tutma semantiğinde.
4. **Doku/sculpt GLB:** görsel doku bağlama ve sculpt/mesh içerik GLB hattı Faz 09+ (asset endpoint altyapısı — imza/cache/sınırlar — hazır).
5. **Cihaz ölçümü olmadan performans iddiası yok:** interpolasyon parametreleri (120/250 ms) jenerik varsayım; cihaz benchmark'ı Faz 15'te.

## 7. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** — Faz 09 (Chat ve arkadaşlar) için: chat.send komut hattı + chat.message olay akışı Faz 04'ten beri canlı ve testli; arkadaş akışları (Faz 09 sözleşmesi) scaffold'suz başlar; asset altyapısı Faz 09 avatar/appearance dokularına hazır.
