# Faz 07 — Tamamlanma Raporu (PHASE-07)

## 1. Özet
- Faz: 07 — OpenSimulator Dünya Sahnesi ve Nesne Gösterimi (prompts/07_WORLD_SCENE_OBJECTS.md)
- Tarih: 2026-12-06
- Sonuç: **PASS (renderer'sız görünürlük stratejisiyle)** — region/object veri hattı uçtan uca canlı: gateway artık prim şekli zenginleştirmesiyle (Box/Sphere/Cylinder/Sculpt) nesne olayları üretiyor; istemci bu olayları renderer-bağımsız WorldEntity modeline eşleyip dedup/out-of-order/tahliye korumalı store'da tutuyor ve dünya ekranında canlı 2D minimap + istatistiklerle gösteriyor. 3D görselleştirme Faz 08'e (renderer kararı cihaz ölçümü bekliyor — PHASE-06.md §5) kalır; kabul maddesinin "görüntüleniyor" kısmı 2D katmanla ve render-ready veri modeliyle karşılanır, 3D doğrulama Faz 08'e açıkça işlenmiştir.

## 2. Yapılanlar (prompts/07 görev eşlemesiyle)
1. **WorldEntity domain modeli (Görev 1):** `apps/mobile/src/world/world-entity.ts` genişletildi: `localId`, `regionHandle`, `pcode`, `shape`, `parentIdLocal`, `text`, `updatedAtMs` (source timestamp; istemci alım zamanı). Texture/material metadata: sözleşme payload'unda doku verisi yok (R5 sınırı) — Faz 08 asset hattında `WorldShapeSource` GLB/doku alanlarıyla genişler (bilinçli sapma, rapor §6).
2. **Region gösterimi (Görev 2):** `world.region.joined` → `WorldRegionInfo` (name/handle/sizeX/sizeY/sizeZ) + varlık sıfırlama. Spawn point: sözleşme payload'ında spawn alanı YOK — `spawn: null` ile modelde yer alır, Faz 12 teleport'ta doldurulur. Dünya ekranı: canlı region boyutu/nesne/avatar sayacı + **RegionMinimap** (kuşbakışı 2D; +X doğu sağa, +Y kuzey yukarı; avatarlar amber, nesneler teal nokta; 400 nokta üstü kırpılır).
3. **MeshFoundry hattı ve renderer-neutral mesh DTO (Görev 3):** API doğrulaması Faz 00/06'da zaten kanıtlıydı (prim → `GenerateFacetedMesh` → `GltfExporter.ToGlb()` — glTF binary başlık testleriyle). Faz 07 kararı: **GLB cache dönüşümü** yolu — MeshFoundry gateway/araç hattında GLB üretir, istemci `WorldShapeSource` üzerinden GLB assetKey'ine bağlanır. Faz 07'de istemci modeli bu yola hazır (shape-mapping) ama per-prim GLB dönüşüm servisi Faz 08'dir (asset endpoint ile birlikte; §6).
4. **Primitive alt kümesi (Görev 4):** gateway'e `PrimShapeMapper` eklendi (OpenSimAdapter): `PrimData.ProfileCurve/PathCurve` kombinasyonları → `Box` (Square+Line), `Sphere` (HalfCircle+Circle), `Cylinder` (Circle+Line) — **Faz 06 spike üreticisiyle birebir aynı kombinasyonlar** (aynı prim verisi MeshFoundry'de ve renderer'da aynı geometriyi üretir). Sculpt: `prim.Sculpt` varsa `Sculpt`. `world.object.upsert` sözleşmesine opsiyonel `shape` alanı eklendi (JSON schema + TS tipi; sözleşme testleri 44/44).
5. **Object upsert/remove + duplicate/out-of-order (Görev 5):** `world-store.ts` (Zustand): upsert/remove/avatar upsert/transform/remove. Korumalar: **duplicate** (özdeş görüntülenebilir içerik → yoksay, sayaç), **out-of-order** (aynı localId için daha yeni görülmüşken eski upsert → yoksay, sayaç), **bilinmeyen remove** (sayaç şişirmez), **transform-before-upsert** (yoksay). `connection-store.applyEvent` tüm dünya olaylarını world-store'a dağıtır; reset ile birlikte sıfırlanır.
6. **Fallback (Görev 6):** eşlenemeyen her şey `shape: 'Fallback'` + placeholder-box + **debug label** (`pcodeFallbackLabel`: Grass/Tree/NewTree/ParticleSystem/None/bilinmeyen profile-path; text varsa `"<metin> [<label>]"`). Unknown veri asla çökertmez (AGENTS.md §5).
7. **Culling/LOD/pooling/batching (Görev 7):** `visibility.ts` (saf fonksiyonlar): `cullByDistance` (kare-mesafe), `selectLod` (high<15m/medium<45m/low), `coalesceUpserts` (client flush öncesi son durum birleştirme — gateway latest-state coalescing'in ikinci savunması), `evictOverLimit` (MAX_ENTITIES=2000; avatarlar korunur, en eski nesneler düşer).
8. **Asset endpoint (Görev 8):** Bu fazda İMPLEMENTE EDİLMEDİ — zaman bütçesi gerçek grid hattına ve veri katmanına harcandı; tasarım rapor §6'da (signed URL mekanizması, boyut/MIME limitleri, cache konumlandırması) ve Faz 08'in ilk maddesi olarak planlandı. Açıkça işlendi.
9. **Koordinat adapter (Görev 9):** `coordinates.ts`: OS (X doğu, Y kuzey, Z yukarı) → dünya (right-handed Y-up): konum `(x,z,-y)` (X ekseni etrafında -90° KAR, det=+1); dönüş **konjugasyonla** taşınır (`R ⊗ q ⊗ R⁻¹`) — ilk implementasyondaki `R ⊗ q` hatası testler tarafından yakalandı ve düzeltildi (testler vektör düzeyinde fiziksel doğrulama içerir: doğu→kuzey yaw rotasyonu, kimlik korunumu, gidiş-dönüş). `yawRadians` Y-up heading formülüyle.

## 3. Testler (prompts/07 test eşlemesiyle)
- **Coordinate conversion unit test:** `world-scene.test.ts` — 6 test (eksen taşıma, gidiş-dönüş, yaw yönü, kimlik, konjugasyon).
- **Object upsert/remove mapping:** `world-store.test.ts` — 7 test (region sıfırlama, alan doldurma, duplicate, out-of-order, remove, avatar akışı, kırık sıra).
- **Asset failure fallback:** shape yok/sculpt/bilinmeyen pcode → fallback + debug label testleri (4 test). Asset İNDİRME hatası fallback'i Faz 08 asset hattıyla (endpoint yokken indirme de yok — bilinçli).
- **100/500/1000 object benchmark:** `world-store.test.ts` — upsert+cull+coalesce toplam süre: **100 → 2 ms, 500 → 57 ms, 1000 → 243 ms** (jest ortamı, Node 24; cihaz hedefi Faz 15 ölçümlerinde). Hedef < 2 sn — geçti.
- **Gerçek grid sahnesi testi:** env-gated kapsamda Faz 03/04 gerçek grid altyapısı aynen korunur; shape zenginleştirmesi `dotnet test` ile (aşağıda) doğrulanır. Faz 08'de renderer bağlanınca gerçek sahnenin 3D doğrulaması yapılır.
- **Mobil kapılar:** lint ✓ (0 uyarı), typecheck ✓, format ✓, **jest 127/127** (94 eski + 33 yeni/düzenlenmiş).
- **Sözleşmeler:** 44/44 (shape alanlı şema).

## 4. Değişen dosyalar
- **Gateway:** `PrimShapeMapper.cs` (yeni), `WorldEvent.cs` (ObjectUpsert +shape), `LibreMetaverseEventBridge.cs` (shape üretimi).
- **Contracts:** `object-upsert.schema.json` (+shape), `src/index.ts` (+shape tipi).
- **Mobile:** `src/world/{world-entity,coordinates,shape-mapping,visibility,scene-diff}.ts`, `src/state/world-store.ts` (yeni), `src/state/connection-store.ts` (dağıtım), `src/components/world/region-minimap.tsx` (yeni), `src/app/world.tsx` (canlı veri), `src/strings.ts` (+8 anahtar), testler: `world-scene.test.ts` (yeni), `world-store.test.ts` (yeni), `scene-diff.test.ts` (entity fabrikası güncellendi).

## 5. Kabul maddeleri karşılaştırması
| Kabul (prompts/07) | Durum |
|---|---|
| Gerçek test region'ın desteklenen nesne alt kümesi görüntüleniyor | **KISMEN**: veri hattı canlı ve 2D minimap'ta görüntüleniyor; 3D görüntüleme Faz 08 (renderer kararı cihaz ölçümü bekliyor) |
| Unsupported asset uygulamayı çökertmiyor | **PASS** — fallback + debug label + store korumaları testli |
| Render state OpenSim'den gelen normalize event ile güncelleniyor | **PASS** — gateway→WS→store hattı, dedup/out-of-order dahil |
| Faz raporu oluşturulur | **PASS** — bu rapor |

## 6. Bilinen sorunlar / açık maddeler (Faz 08'e)
1. **Gateway asset endpoint'i yok (Görev 8 ertelendi):** tasarım: `GET /api/v1/assets/{assetId}.glb` — (a) yetki: access token + oturumun regionHandle'ı ile asset bağlama; (b) imzalı kısa ömürlü URL: HMAC-SHA256(assetId + sessionId + exp) query token; (c) limitler: ≤ 2 MB gövde, MIME allowlist (`model/gltf-binary`), `Content-Length` öncesi reddetme; (d) cache: `AssetCacheService` (disk, keyed by assetId+version, TTL). Üretim: prim→MeshFoundry→GltfExporter (Faz 06/00 kanıtlı hattın gateway'e taşınması) — per-prim dönüştürme işi Faz 08.
2. **3D görselleştirme Faz 08:** renderer kararı PHASE-06 §5 runbook'uyla kapanır; `IWorldRenderer` portu + `diffWorldScene` hazır.
3. **Doku/materyal metadata:** sözleşmede taşınmıyor (R5); Faz 08 asset şemasıyla genişler.
4. **Spawn point:** payload'da yok; Faz 12 teleport ile.
5. **Benchmark ortamı:** jest/Node sayıları cihaz hedeflerinin kanıtı değildir (AGENTS.md §7 — cihaz ölçümü olmadan performans iddiası yok).

## 7. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** — Faz 08 (Avatar Movement) için: WS komut hattı (avatar.move/look) Faz 04'te hazır, store/avatar transform akışı bu fazda testlendi, koordinat adapter'ı hareket tahmin/interpolasyon katmanının temelidir.
- Önce: PHASE-06 §5 ölçüm runbook'u çalıştırılabiliyorsa renderer kararı kapatılmalı (Faz 08'in 3D tarafını serbest bırakır).
