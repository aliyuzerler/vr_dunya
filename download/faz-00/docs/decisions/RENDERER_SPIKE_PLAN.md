# 3D Renderer Spike Planı (RENDERER_SPIKE_PLAN.md)

- Doküman tarihi: 2026-12-05 (Faz 00, plan; yürütme Faz 06)
- Amaç: `WorldRenderer` adapter arayüzü arkasındaki iki adayı **ölçülebilir, tekrarlanabilir** kıyaslamayla ayırt etmek ve tek birine ölçüm verisiyle karar vermek (AGENTS.md §2.5: "Karşılaştırma yapılmadan bağımlılığı tüm uygulamaya yayma").
- Kural: Bu plan Faz 06'da `prompts/06_3D_RENDERER_SPIKE.md` ile yürütülür; ölçüm yapılmadan nihai karara varılmaz. Sayılar buraya tahmin olarak yazılmaz.

## 1. Adaylar

| | Aday A | Aday B |
|---|---|---|
| Yığın | `@react-three/fiber` 9.8.2 + `expo-gl` (≥11) + `three` 0.187.0 | `react-native-filament` 1.11.0 + `react-native-worklets-core` 1.6.3 |
| Lisans | MIT + MIT | MIT + MIT (Google Filament: Apache-2.0; bullet3: zlib) |
| Render yeri | JS thread GL bağlamı (expo-gl; üçüncü parti karşılaştırma notları) | Native C++ filament, ayrı render thread havuzu (resmi README) |
| GLB desteği | three.js GLTFLoader ile (JS) | Doğrudan, kutudan çıktığı gibi ("yalnız .glb destekleniyor") |
| Animasyon | three.js AnimationMixer (JS tarafında; ölçümle doğrulanacak) | `Animator` kılavuzu mevcut (resmi docs; API detayı spike'ta doğrulanacak) |
| Platform notları | iOS'ta expo-gl deprecated OpenGL ES kullanıyor (filament README karşılaştırması) | iOS: Metal; Android: Vulkan/OpenGL (resmi README) |
| Kurulum yükü | expo-gl + expo-asset; Metro asset yapılandırması | `react-native-worklets-core` Babel eklentisi (`processNestedWorklets`), Metro'da `glb` assetExts, iOS `pod install`; npm paketi ~400 MB (app'e ~4 MB) |
| Bilinen mimari notlar | R3F'in RN 0.82+ (new-arch-only) ile expo-gl uyumu **not verified** — spike'ın P0 ölçüm maddesi | "Eski ve yeni mimariyi destekler" (README); `<FilamentView>` içine RN bileşeni gömülmez — HUD overlay deseni şart |
| Aktivite (2026-12-05) | Çok aktif (repo push 2026-12-04) | ~6 ay sessiz (son sürüm 2026-05-27) — bakım riski takip edilir |

## 2. Ortak zemin (iki adayda da aynı)

- React Native 0.88.x, Expo SDK 58 dev build (CNG/prebuild), TypeScript strict, Hermes V1.
- Aynı cihaz matrisi, aynı GLB test seti, aynı senaryo betikleri, aynı ölçüm yöntemi.
- Spike uygulamaları: `apps/spike-r3f` ve `apps/spike-filament` (monorepo dışı/kenarında izole; Faz 06'da belirtilir) — core uygulamaya bağımlılık yayılmaz.

## 3. Test varlıkları (aynı set, iki adayda birebir aynı dosyalar)

GLB üretimi Faz 00 spike hattıyla yapılır (TECH_STACK_DECISION.md §3): `MeshFoundry.GenerateFacetedMesh` → `GltfExporter.ToGlb()`:

| Varlık | Amaç |
|---|---|
| `box.glb`, `sphere.glb`, `cylinder.glb` | Procedural primler; ilk sahneye hızlı yükleme (docs/02 fallback senaryosu) |
| `linkset_20_obj.glb` | 20 primli linkset (Add ile çoklu mesh; batch/instancing davranışı) |
| `terrain.glb` | Yükseklik alanı (MeshFoundry `TerrainMesh`) — arazi senaryosu |
| `avatar_placeholder_animated.glb` | Rig'li + animasyonlu GLB avatar (animasyon oynatma testi; MVP placeholder'ı) |
| `scene_stress.glb` | ~100 obje (karışık prim geometrileri) — stres/yük testi |

Not: doku export'u GltfExporter'da `ImageProvider` (JPEG2000 decode + yeniden kodlama) gerektirir; spike'ta **dokusuz** geometri kullanılır, doku pipeline'ı ayrı madde olarak Faz 07'de ele alınır (export sınırları: bkz. DEPENDENCIES_AND_LICENSES.md LibreMetaverse satırı).

## 4. Ölçüm matrisi

| Metrik | Yöntem | Kayıt |
|---|---|---|
| FPS / frame time P50-P95 | Cihazda 60 sn sabit senaryo (dönen kamera + avatar animasyonu) | Her cihaz için CSV; 3 tekrar, medyan alınır |
| Soğuk sahne yükleme süresi | GLB parse + GPU upload başlangıç-bitiş damgaları | ms |
| Bellek | Android: `adb shell dumpsys meminfo`; iOS: Xcode Instruments (macOS gerekir — yoksa Android cihaz ölçümü ana kriter) | JS + native ayrımı |
| GLB animasyon oynatma | `avatar_placeholder_animated.glb` 60 sn; drop-frame sayımı | ekran kaydı + sayaç |
| Touch picking / raycast | Ekrandan obje seçimi (her iki API ile) | çalışır/çalışmaz + gecikme |
| Kamera kontrolü | Orbit/first-person sürükleme | öznel puan + frame drop |
| Build güvenilirliği | Temiz makinede `npx expo prebuild --clean` + Android debug/release build; hata sayısı | build logu |
| Paket boyutu | APK/IPA boyutu, native lib katkısı | MB |
| Entegrasyon karmaşıklığı | Worklets/Metro/overlay gibi zorunlu yapılandırma adımları; hata ayıklanabilirlik notları | spike günlüğü |

Ölçüm yapamama durumunda (cihaz/ortam yokluğu) metrik **`not-tested`** olarak işaretlenir ve gerekçe yazılır; tahmin yazılmaz.

## 5. Cihaz matrisi (docs/06_TEST_STRATEJISI.md hedefleriyle hizalı)

| Sınıf | Örnek hedef | Not |
|---|---|---|
| Düşük Android | ~4 GB RAM, ~2-4 yıl önceki orta segment | FPS tabanı buradan alınır |
| Orta Android | Güncel orta segment | ana hedef |
| iOS | Desteklenen bir iPhone | macOS/Xcode gerekli; yoksa `not-tested` işaretlenir ve Faz 15'te tamamlanır |

## 6. Kabul eşikleri (başlangıç hedefi — garanti değil; Faz 15'te yeniden gözden geçirilir)

| Kriter | Eşik |
|---|---|
| Düşük Android cihazda sabit senaryo FPS | ≥ 24 FPS medyan, P95 frame time < 60 ms |
| Orta Android | ≥ 30 FPS medyan |
| Animasyonlu GLB | 60 sn boyunca drop yok denecek kadar az (<%1 frame drop) |
| Soğuk yükleme (100 objelik sahne) | < 5 sn |
| Bellek | Cihaz sınıfı başına üst limit ölçümde netleştirilir; ilk referans: düşük cihazda < 400 MB toplam |
| Build | İki aday da temiz prebuild + release build üretmeli; üretemeyen elenir |

Eşikler aşılırsa: her iki aday da başarısızsa `WorldRenderer` için üçüncü seçenek değerlendirmesi (procedural prim-only MVP render'ı) devreye girer ve karar yeni bir spike turuna kalır — karar tahminle verilmez.

## 7. Karar rubriği

1. Zorunlu geçiş: ölçülebilen tüm metriklerde eşik sağlamak (ölçülemeyenler `not-tested` gerekçesiyle raporlanır).
2. Eşit geçişte öncelik sırası: (1) düşük cihaz FPS, (2) GLB+animasyon uyumu (docs/02 MVP hattıyla birebir), (3) build güvenilirliği, (4) aktivite/bakım sinyali, (5) entegrasyon karmaşıklığı.
3. Sonuç `docs/phase-reports/PHASE-06.md`'ye ölçüm tablosuyla yazılır; karar `TECH_STACK_DECISION.md` D5 maddesine işlenir.
4. Kaybeden adayın kodu silinmez; spike dizininde etiketli kalır (geri dönüş senaryosu).
