# Faz 06 — Tamamlanma Raporu (PHASE-06)

## 1. Özet
- Faz: 06 — 3D Renderer Teknik Spike ve Seçim (yol haritası: "R3F Native vs Filament kararı")
- Tarih: 2026-12-05
- Sonuç: **PARTIAL (bilinçli)** — Spike eksiksiz kuruldu ve iki adayın **JS zinciri kanıtlandı**; ancak planın kendi kuralı gereği ("ölçüm yapılmadan nihai karara varılmaz", RENDERER_SPIKE_PLAN.md) FPS/bellek ölçümü gerçek cihaz gerektirir ve sandbox'ta cihaz/emülatör YOK (R13). Nihai renderer kararı ölçüm bekliyor; ölçüm için her şey hazır (iki spike uygulaması + 60 sn senaryo + CSV dökümü + CI build işi + runbook).

## 2. Yapılanlar (prompts/06 görev eşlemesiyle)
1. **Aday doğrulama (Görev 1):** npm kayıt defterinden: `@react-three/fiber` 9.8.2 (peer'lar: expo-gl≥11, react-native≥0.78, expo≥43, three≥0.156 — hepsi opsiyonel peer; **native entry paketin içinde**: `@react-three/fiber/native` çözümlendi; `@react-three/native` npm'de YOK — Faz 00 bulgusu teyit); `react-native-filament` 1.11.0 (peer: worklets-core≥1.3.2; son sürüm 2026-05-27 → ~6 ay sessiz); `three` 0.187.0; `expo-gl` 58.0.4 (SDK eşleşmeli kurulum `npx expo install` ile).
2. **Test sahnesi iki renderer'da (Görev 2):** GLB varlıkları ÜRETİLDİ (plan §3; LibreMetaverse Faz 00 hattıyla — `scripts/phase06-spike-assets`): box/sphere/cylinder/linkset_20_obj(20 prim)/terrain(10×10 yükseklik ızgarası; TerrainMesh entegrasyonu gerçek arazi verisiyle Faz 07'de — sapma raporlandı)/scene_stress(~100 prim). Animasyonlu avatar: `scripts/phase06-animated-avatar.py` (pygltflib; node-TRS animasyon — gövde bob + kafa sallanma, 25 kare/2 sn; **skin/rig DEĞİL** — GltfExporter kemik export etmez, skin testi Faz 10; spike'ın animasyon oynatıcı ölçüm hedefi için yeterli). Doku: plan §3 kararıyla Faz 07'ye. İki spike uygulaması **aynı sahne** (arazi + 20 prim halkası + linkset + animasyonlu avatar + stres geçişi + otomatik yörünge kamera 20 sn periyot): `apps/spike-r3f` (Canvas/useFrame/useLoader+use-assets, raycast picking), `apps/spike-filament` (FilamentScene/FilamentView/Model/Animator/Camera, Model onPress picking).
3. **Build testi (Görev 3):** sandbox'ta fiziksel cihaz/emülatör yok; Android `assembleDebug` RAM tavanıyla (4GB, PHASE-05.md §8.1) yerelde engelli → **CI `spike-builds` işi eklendi** (matrix: iki aday; prebuild + gradlew assembleDebug, GitHub runner). iOS: macOS yok → not-tested.
4. **Ölçüm düzenği (Görev 4):** her iki uygulamada aynı 60 sn senaryo + saniyelik FPS/ort-kare-süresi/max-kare-süresi + özet satırı (medyan FPS) konsol CSV dökümü + HUD. Metodoloji farkları dürüstçe etiketli: A — useFrame (vsync'e bağlı JS kare geri çağrısı); B — FilamentView renderCallback worklet'i (FrameInfo) → SharedValue sayaçları → 1 sn JS okuması; B kamerası 10 Hz state ile döner (deklaratif `<Camera>` prop'u; manipulator API spike kapsamı dışı); ışık eşlemesi yapılmadı (A: ambient+directional; B: DefaultLight). FPS/bellek/paket boyutu ölçümleri: **not-tested (cihaz yok)** — çalıştırma kılavuzu §9.
5. **IWorldRenderer arayüzü (Görev 5):** `apps/mobile/src/world/`: `world-entity.ts` (renderer'dan bağımsız entity/scene modeli; geometri tipleri sözleşmelerden: Vector3/Quaternion), `world-renderer.ts` (`IWorldRenderer` portu + `WorldRendererStats`), `scene-diff.ts` (`diffWorldScene` — ekle/güncelle/kaldır; renderer her karede tüm sahneyi kurmaz). 9/9 birim test.
6. **Karar ADR'si (Görev 6):** D5 güncellendi (TECH_STACK_DECISION.md): spike PARTIAL, nihai karar ölçüm bekliyor; iki adayın build/paket kanıtı ve entegrasyon bulguları tablosu burada ve §5'te. Kaybeden adayın kodu silinmez (plan §7.4).

## 3. Değişen dosyalar
- **Yeni:** `apps/spike-r3f/` (App.tsx + yapılandırma + assets/glb), `apps/spike-filament/` (App.tsx + worklets/metro babel yapılandırması + assets/glb), `spike-assets/glb/*.glb` (7 dosya; iki spike'a birebir kopya — md5 aynı), `scripts/phase06-spike-assets/` (C# üretici), `scripts/phase06-animated-avatar.py`, `apps/mobile/src/world/{world-entity,world-renderer,scene-diff}.ts`, `apps/mobile/src/__tests__/world/scene-diff.test.ts`, CI `spike-builds` işi.
- **Güncellenen:** `Directory.Packages.props` (+MeshFoundry/ModelFormats CPM satırları), `TECH_STACK_DECISION.md` (D5), bu rapor.

## 4. Karşılaştırma tablosu (ölçülebilir kısmı — kanıtlı; ölçüm sütunları not-tested)
| Ölçüt | Aday A: R3F+expo-gl | Aday B: Filament | Kanıt |
|---|---|---|---|
| Sürüm/lisans | @react-three/fiber 9.8.2 + three 0.187.0 + expo-gl 58.0.4 (MIT) | react-native-filament 1.11.0 + worklets-core 1.6.3 (MIT; Filament Apache-2.0) | npm |
| Bakım (2026-12-05) | çok aktif | son sürüm 2026-05-27 (~6 ay) | npm time.modified |
| TS strict typecheck | **PASS** | **PASS** | bu faz |
| Metro bundle (android) | **PASS** (Hermes 3.2MB) | **PASS** (Hermes 1.6MB) | expo export |
| expo prebuild (CNG) | **PASS** | **PASS** | bu faz |
| assembleDebug (gerçek) | not-tested (sandbox RAM; CI spike-builds) | not-tested (aynı) | §5 |
| FPS/bellek/yükleme | not-tested (cihaz yok) | not-tested (cihaz yok) | §9 runbook |
| Entegrasyon sürtünmesi | use-assets ek bağımlılığı + tip bildirimi (küçük) | **worklets Babel eklentisi 5 ek @babel paketi + --legacy-peer-deps gerektirdi** (babel-preset-expo ile peer çatışması; metro'da 'glb' assetExts zorunlu) | bu faz (gerçek bulgu) |
| Picking | yerleşik raycast (onPointerDown) | Model onPress (yerleşik) | tip düzeyinde doğrulandı |

## 5. Ölçüm runbook'u (kararın tamamlanması için — plan §4/§6/§7)
1. Push sonrası CI `spike-builds` işinin yeşil olduğunu doğrula (iki adayın Android build kanıtı — "üretemeyen elenir" maddesi).
2. Cihazda: `cd apps/spike-r3f && npx expo run:android` → "Ölçümü başlat (60 sn)" → stres açık/kapalı tekrar; aynı adımlar `apps/spike-filament` için. CSV: `adb logcat | grep "csv,"` ve `summary,` satırları.
3. Bellek: `adb shell dumpsys meminfo <paket>` (JS+native ayrımı); düşük ve orta sınıf cihazda (plan §5) 3 tekrar, medyan.
4. Eşikler plan §6: düşük cihaz ≥24 FPS medyan, orta ≥30 FPS, 100-objelik sahne <5 sn yükleme.
5. Sonuçları PHASE-06.md §4 tablosuna işle → D5'e nihai kararı yaz (rubrik plan §7: eşit geçişte öncelik: düşük cihaz FPS > GLB+animasyon uyumu > build güvenilirliği > bakım > entegrasyon karmaşıklığı).

## 6. Bilinen sorunlar / sapmalar
1. **Nihai karar verilemedi (bilinçli):** plan "benchmark yapmadan geçme" diyor; sandbox'ta cihaz yok. Karar ölçüm sonrası §5 runbook'uyla tamamlanır — Faz 06 PARTIAL kapanır.
2. terrain.glb: MeshFoundry **TerrainMesh** API'si yerine prim-tabanlı 10×10 yükseklik ızgarası (aynı üretim hattı: prim→FacetedMesh→GltfExporter); gerçek arazi verisiyle TerrainMesh entegrasyonu Faz 07'de.
3. Avatar GLB node-TRS animasyonludur; skinned/rigged testi Faz 10 (GltfExporter sınırı — R5).
4. spike-filament'in babel eklenti seti `--legacy-peer-deps` ile kuruldu (peer çatışması babel-preset-expo 58.0.28'in @babel/core sabitlemesiyle); CI `npm ci` lockfile ile çözülür — ilk CI çalıştırmasında doğrulanmalı (R13 benzeri).
5. Sandbox'ta node_modules'ler turn'lar arası siliniyor (Faz 05'te de oldu) — spike'larda da `npm ci` gerekiyor.

## 7. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET, koşullu** (Faz 07 — World Scene) — `IWorldRenderer` portu + entity modeli + GLB hattı hazır; Faz 07 rendereri bu port arkasında geliştirir. **Nihai renderer kararı ölçüm gelmeden D5'e işlenmez**; Faz 07 başlangıcında ölçüm sonuçları varsa karar önce kapatılır (plan §7 ölçüm tablosu), yoksa adapter deseni sayesinde iki aday da Faz 07 geliştirmesini engellemez.
- Gerekçe: spike'ın kurulum/bağ/entegrasyon kısmı tamam ve kanıtlı; ölçüm dış kaynaklı (cihaz) blokaj, plan kuralının uygulanması.
