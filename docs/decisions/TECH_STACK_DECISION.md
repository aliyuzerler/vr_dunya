# Teknoloji Yığını Kararı (TECH_STACK_DECISION.md)

- Doküman tarihi: 2026-12-05 (Faz 00)
- Karar durumu: **ONAYLI** (Faz 06 spike'ı 3D renderer nihai kararını ölçümle netleştirir)
- Doğrulama yöntemi: Tüm bulgular aşağıdaki kaynaklardan 2026-12-05 tarihinde canlı olarak doğrulandı; sürümler NuGet/npm kayıt API'lerinden, .NET destek tablosu Microsoft'un resmi destek politikası sayfasından okundu. LibreMetaverse API yüzeyi kaynak kod + doğrulama spike'ı ile test edildi (bkz. §3).

## 1. Doğrulanmış gerçekler

### 1.1 .NET destek durumu (kaynak: https://dotnet.microsoft.com/en-us/platform/support/policy, erişim 2026-12-05; sayfa güncellemesi 2026-11-10)

| Sürüm | Tür | Durum | Destek sonu |
|---|---|---|---|
| .NET 8 | LTS | **Destek dışı** (tablodan çıktı) | ~2026-11-10 |
| .NET 9 | STS | **Destek dışı** | ~2025-11 |
| **.NET 10** | **LTS** | **Aktif** (son yama 10.0.15, 2026-11-10) | **2028-11-14** |
| .NET 11 | STS | Aktif (2026-11-10 çıktı) | 2028-11-14 |

Sonuç: AGENTS.md §3'teki öneri doğrulandı — yeni gateway **.NET 10 LTS** üzerinde olmalı. `.NET 11 STS`, AGENTS.md'in LTS tercihine aykırı olduğundan seçilmedi.

### 1.2 LibreMetaverse (kaynaklar: NuGet kayıt API'si + https://github.com/cinderblocks/libremetaverse, erişim 2026-12-05)

| Özellik | Doğrulanmış değer |
|---|---|
| Güncel sürüm | **3.5.0** (paket ailesinin tamamı 3.5.0: LibreMetaverse, .Assets, .Protocol, .Transport, .Types, .StructuredData, .Imaging.Abstractions, .Rendering.MeshFoundry, .ModelFormats, .PrimMesher) |
| Lisans | BSD-3-Clause (nuspec + LICENSE.txt) |
| Hedef TFM'ler | net8.0, net9.0, **net10.0**, .NETFramework4.8.1, .NETStandard2.1 |
| Bakım etkinliği | Repo son push: 2026-11-25; 103 star, 84 fork, arşivlenmemiş |
| .NET 10 uyumu | **Spike ile KANITLANDI** (§3): paket NuGet'ten iner, net10.0 üzerinde derlenir ve çalışır |
| İstemci API yüzeyi | Spike + QUICK_REFERENCE.md ile derleme düzeyinde doğrulandı: `Network.LoginAsync/Logout/LogoutAsync`, `Network.DefaultLoginParams`, `Network.LoginProgress/Disconnected`, `Self.Chat`, `Self.ChatFromSimulator`, `Self.IM`, `Self.Movement.AtPos/SendUpdate`, `Self.TeleportAsync`, `Objects.ObjectUpdate`, `Inventory.Store`, `Assets.RequestImageAsync` |
| DI desteği | `IGridClient` + `builder.Services.AddGridClient(...)` (ASP.NET Core IServiceCollection) — QUICK_REFERENCE.md |
| Test ikamesi | `FakeGridClient` (QUICK_REFERENCE.md'de belgeli; ad alanı Faz 02'de test yazımında doğrulanacak) |
| Mesh geometri | `LibreMetaverse.Rendering.MeshFoundry` 3.5.0: `IRendering.GenerateFacetedMesh(prim, DetailLevel)` → `FacetedMesh` (yüz bazlı, normal + skin weight + TexCoord1/PBR); `TerrainMesh`, `MeshSubMeshAsConvexHulls`, `TransformTexCoords` |
| GLB çıktısı | `LibreMetaverse.ModelFormats` 3.5.0: `GltfExporter.Add(FacetedMesh)` → `Build()/ToGlb()/Save(path)` → **glTF 2.0 binary**; ayrıca OBJ/Collada export, glTF/OBJ/Collada yükleme |
| Önemli sınırlar | `GltfExporter` yalnızca yüz rengi/opaklık/doku export eder; texture tekrarı, offset, glow, bump map vb. glTF'ye **taşınmaz** (kaynak koddaki XML doc). Doku sağlamak `ImageProvider` ile JPEG2000 → yeniden kodlama gerektirir. |

### 1.3 React Native (kaynaklar: npm kayıt API'si + https://reactnative.dev/docs/set-up-your-environment + https://reactnative.dev/blog, erişim 2026-12-05)

| Özellik | Doğrulanmış değer |
|---|---|
| Güncel sürüm | **0.88.1** (2026-10-27, MIT) |
| Mimari | **0.82'den (2025-10) itibaren yalnız New Architecture** — "A New Era"; 0.84'te legacy kod kaldırımı sürdü. RN 0.88'de legacy mimari yoktur. |
| JS motoru | **Hermes V1 varsayılan** (0.84, 2026-02'den beri) |
| Son kırılma | 0.87 (2026-08): Strict TypeScript API varsayılan; **Node 22, AGP 9, Kotlin 2.0+** minimum araç zinciri. 0.88: kırılma yok. |
| Android ortam gereksinimleri | Node ≥ 22.11.0; **JDK 17 önerilir** ("JDK'nın üstü sürümlerinde sorun yaşayabilirsiniz" notu); Android 15 (API 35) SDK Platform; Build-Tools 36.0.0; ANDROID_HOME ayarlı |
| iOS ortam gereksinimleri | **macOS + Xcode (güncel) + CocoaPods zorunlu** — "iOS için native kodlu proje derlemek Mac gerektirir" (resmi) |
| Watchman | Önerilir (Linux/macOS) |

### 1.4 Expo (kaynak: https://docs.expo.dev/develop/development-builds/introduction/, erişim 2026-12-05)

- Güncel SDK: **58.1.1** (expo npm, 2026-12-02).
- **Development build** = `expo-dev-client` ile derlenen kendi "Expo Go"nuz: "herhangi bir native kütüphaneyi kullanma ve native yapılandırmayı değiştirme özgürlüğü".
- **Expo Go**, rastgele native modül eklenemez (3D motoru gibi C++ içeren kütüphaneler için uygun değil) → AGENTS.md §3'teki "Expo Go'ya bağımlı kalma" kuralı ile uyumlu olarak **Development Build / CNG (prebuild)** seçilir.
- Prebuild/CNG: `npx expo prebuild --clean` ile `android/` + `ios/` native klasörleri üretimden üretilir; native kütüphane eklendiğinde yeniden üretilir.

### 1.5 3D renderer adayları (detaylı plan: RENDERER_SPIKE_PLAN.md)

| Aday | Doğrulanmış durum (2026-12-05) |
|---|---|
| `@react-three/native` | **KULLANILAMAZ:** npm'de paket yok (registry 404); GitHub repo `pmndrs/native` 18 star, son push 2026-01-25, yayıncılık durmuş. KAYNAKLAR.md'deki kaynak güncelliğini yitirmiş — bu kararla not edilmiştir. |
| `@react-three/fiber` (Three.js yolu) | 9.8.2 (2026-10-14, MIT; repo son push 2026-12-04 — çok aktif). peerDependencies: `react-native >=0.78`, `expo >=43`, **`expo-gl >=11`**, `expo-asset`, `expo-file-system` → React Native yolu **expo-gl üzerinden** doğrudan desteklenir. three 0.187.0 (MIT). |
| `react-native-filament` | 1.11.0 (2026-05-27, MIT; 1435 star; repo son push 2026-05-27 — ~6 ay sessiz, aktivite riski var). Native C++ (Google Filament, Apache-2.0) + bullet3 fizik (zlib). **GLB doğrudan destekli** ("sadece .glb destekleniyor"); "eski ve yeni mimariyi destekler"; render ayrı thread'te; iOS'ta Metal, Android'de Vulkan/OpenGL; npm paketi ~400MB (app'e ~4MB); `react-native-worklets-core` 1.6.3 (MIT) zorunlu; Metro'da `glb` asset uzantısı ve Babel worklets eklentisi gerekir; `<FilamentView>` içine RN bileşeni gömülmez, absolute overlay kullanılır. |
| Mesh hattı (backend) | **Spike ile KANITLANDI:** `Primitive`(kutu) → `MeshFoundry.GenerateFacetedMesh` (6 yüz) → `GltfExporter.ToGlb()` → geçerli glTF 2.0 binary (5420 bayt, magic/version/uzunluk doğrulandı). Özel GLB dönüştürücü katmanı **gerekmez**. |

## 2. Kararlar

| # | Karar | Gerekçe |
|---|---|---|
| D1 | Mobil: React Native 0.88.x + TypeScript (strict), Hermes V1, New Architecture | Güncel kararlı sürüm; 0.88 kırılmasız; New Architecture tek mimari (0.82+); Hermes V1 varsayılan (0.84+). |
| D2 | Native yaklaşımlaşma: **Expo Development Build + CNG (prebuild)**; Expo Go kullanılmaz | 3D motorları native C++ içerir; Expo Go native modül eklenmez (resmi doküman). `npx expo prebuild --clean` workflow'u; bare RN'e dönüş yolu CNG ile her zaman açık. |
| D3 | Navigasyon: **Expo Router** | D2'deki Expo CNG yaklaşımıyla en uyumlu; üstünde React Navigation tabanlı dosya bazlı yönlendirme; SDK 58 ile resmi destekli. React Navigation doğrudan kullanımı gerekirse geçiş düşük maliyetli (Expo Router zaten onu kullanır). |
| D4 | State: **TanStack/React Query (sunucu state) + Zustand (app/world state)** — tek app-state çözümü Zustand | docs/02'deki event yoğunluğu (avatar transform, obje update) yüksek frekanslı store güncellemesi gerektirir; Zustand'ın seçici abonelik modeli bu yükü UI'ye minimum taşır; Redux Toolkit bu senaryoda daha ağır standart kalıp getirir. Sunucu state'i React Query ile ayrı tutulur (AGENTS.md §3). |
| D5 | 3D: **Renderer Adapter (`IWorldRenderer` portu, apps/mobile/src/world) arkasında iki aday**: A) `@react-three/fiber` 9.8.2 (native entry) + `expo-gl` + `three` 0.187.0, B) `react-native-filament` 1.11.0 + `react-native-worklets-core` 1.6.3. **Faz 06 spike yürütüldü (PARTIAL)**: iki adayın JS zinciri kanıtlandı (TS strict typecheck + Metro bundle: A 3.2MB / B 1.6MB Hermes + expo prebuild); **nihai karar cihaz ölçümü BEKLİYOR** (sandbox'ta cihaz yok; FPS/bellek/build kanıtı → CI spike-builds + gerçek cihaz runbook'u, PHASE-06.md). Bağımlılık tüm uygulamaya yayılmaz | AGENTS.md §2.5; RENDERER_SPIKE_PLAN.md ("ölçüm yapılmadan nihai karar verilmez"); @react-three/native npm'de yok → native entry `@react-three/fiber/native` (npm peer'larıyla doğrulandı: expo-gl≥11/RN≥0.78, hepsi opsiyonel peer); filament son sürüm 2026-05-27 (bakım sessizliği takipte). |
| D6 | Gateway: **ASP.NET Core (.NET 10 LTS)**, C# nullable on, OpenAPI, yerleşik WebSocket; **LibreMetaverse 3.5.0 per-agent oturum**; DI: `AddGridClient` | Tek destekli LTS (2028-11-14); LibreMetaverse net10.0 hedefi spike ile kanıtlandı; `IGridClient` DI entegrasyonu resmi belgeli. |
| D7 | Mesh hattı: **MeshFoundry → GltfExporter → GLB → renderer**; procedural prim fallback ilk prototipte kalsın | Spike ile uçtan uca kanıtlandı (§3.2); docs/02'de varsayılan "GLB export API doğrula, yoksa dönüştürücü yaz" endişesi çözüldü — dönüştürücü gerekmez. Export sınırları (doku parametreleri taşınmaz) risk kaydında R5. |
| D8 | DB: **PostgreSQL** (sürüm Faz 02'de sabitlenir); Redis yalnız gerektiğinde cache/pub-sub | AGENTS.md §3; PostgreSQL lisansı permissive (bkz. DEPENDENCIES_AND_LICENSES.md). |
| D9 | Test: Jest, React Native Testing Library, xUnit (+ `FakeGridClient`), Maestro (mobil E2E), Storybook for RN (kurulabilirse), gerçek grid testleri OPEN_SIM_TEST_PROFILE.md ile | docs/06 ile hizalı. |
| D10 | Paket yöneticisi: **npm** (lockfile ile sabit) | Sandbox'ta npm 11.21.3 var, yarn/pnpm yok; RN 0.87+ Node 22+ gerektirir — sandbox Node 24.23 uyumlu. |
| D11 | Gateway çalışma zamanı ayrıntısı: `InvariantGlobalization=true` **kullanılmaz** | Spike bulgusu: LibreMetaverse `Utils` statik kurucusu "en-us" kültürü ister; invariant modda `TypeInitializationException` fırlatıyor (bkz. §3.3). |

## 3. Doğrulama spike'ı (scripts/phase00-lmv-spike/)

### 3.1 Kurulum

- .NET SDK 10.0.404 resmi `dotnet-install.sh` ile sandbox'a kuruldu; runtime 10.0.15 ile çalıştırıldı.
- Spike projesi: `scripts/phase00-lmv-spike/Phase00Spike.csproj` (net10.0, nullable on) — paketler: LibreMetaverse 3.5.0, LibreMetaverse.Rendering.MeshFoundry 3.5.0, LibreMetaverse.ModelFormats 3.5.0.
- Program: `scripts/phase00-lmv-spike/Program.cs`. Çalıştırma: `dotnet run` (repo kökünden: `dotnet run --project scripts/phase00-lmv-spike`).
- Çıktı logu: `scripts/phase00-lmv-spike/spike_output.txt`.

### 3.2 Sonuçlar (PASS)

```
Faz 00 spike — .NET 10.0.15
loginParams.URI = https://login.agni.lindenlab.com/cgi-bin/login.cgi
login/logout imzaları derlendi: LoginAsync, Logout, LogoutAsync
hareket imzası derlendi: SendUpdate
sohbet imzası derlendi: Chat
teleport imzası derlendi: TeleportAsync
WARN: Inventory.Store bağlantı öncesi null döndü
FacetedMesh üretildi: 6 yüz
GLB üretildi: 5420 bayt
GLB başlık: magic=0x46546C67 version=2 length=5420
PASS: prim -> MeshFoundry FacetedMesh -> GltfExporter GLB hattı çalışıyor
```

GLB dosyası bağımsız doğrulandı (Python ile): magic `0x46546C67` ('glTF'), sürüm 2, başlık uzunluğu = dosya boyutu (5420), JSON chunk `asset.version = "2.0"`, `generator = "LibreMetaverse.ModelFormats"`, 1 mesh / 3 node / 23 accessor / 1 material.

Kanıtlar:
- LibreMetaverse 3.5.0 ailesi NuGet'ten iner ve **net10.0'da derlenir/çalışır**.
- Dokümante istemci API yüzeyi (login, logout, hareket, sohbet, IM, teleport, obje update olayı) derleme düzeyinde mevcut. **Ağ çağrısı yapılmadı** — gerçek grid login/logout/movement/chat testi Faz 03'te yapılır; bu spike yalnızca paket + API yüzeyi doğrulamasıdır.
- Prim → GLB hattı uçtan uca çalışır; bu, renderer spike'ının (Faz 06) test varlıklarını da üretecek altyapıdır.

### 3.3 Spike'tan çıkan ek bulgular (gateway tasarımına girdi)

1. `InvariantGlobalization=true` LibreMetaverse'i kırar → gateway projesinde kapalı tutulur (D11).
2. `Inventory.Store` login öncesi `null` döner → gateway oturum yaşam döngüsü null durumunu yönetmeli.
3. `Network.DefaultLoginParams` varsayılan URI'si SL üretim login'i (`login.agni.lindenlab.com`) — OpenSim grid'inde mutlaka `loginParams.URI` açıkça set edilmeli; varsayılanla kalması sessiz başarısızlık riski taşır.

## 4. Değerlendirilen ve reddedilen alternatifler

| Alternatif | Reddedilme nedeni |
|---|---|
| LLUDP/EventQueue protokolünü React Native (TypeScript) içinde baştan uygulamak | AGENTS.md §2.2 ile zaten reddedildi; teknik olarak da: paket güvenilirliği, circuit/ack yönetimi, capability discovery ve reconnect karmaşıklığı JS katmanında yüksek riskli (docs/02 gerekçesi). LibreMetaverse bu yükü kanıtlanmış biçimde üstleniyor. |
| Gateway olmadan doğrudan viewer protokolüne WS köprüsü | UDP'nin tarayıcı/mobil WS'ye çevrilmesi aynı karmaşıklığı gateway'e taşımaz, aksine mobil tarafda ikinci bir protokol katmanı doğurur; yetkilendirme, rate-limit ve log redaction merkezi bir gateway gerektirir (docs/04). |
| Mevcut hazır mobil OpenSim viewer kullanmak | OpenSimulator resmi uyumlu viewer listesinde mobil tam 3D viewer yok; "Mobile Grid Client" metin tabanlı istemci olarak listelenir (KAYNAKLAR.md; opensimulator.dev uyumlu viewer sayfası). Ürün hedefi için uygun değil. |
| Unity/Godot yerine RN | Ürün kararı React Native (AGENTS.md §1); 3D motoru renderer adapter arkasında izole edildiğinden gerek de yok. |
| `@react-three/native` | npm'de yok (404), proje yayıncılığı durmuş (§1.5). R3F yolu `@react-three/fiber` + `expo-gl` üzerinden izlenir. |
| .NET 11 STS | AGENTS.md LTS ister; STS 2 yıllık pencere uzun vadeli bakım için yetersiz; işlevsel kazancı yok. |
| .NET 8/9 | Destek dışı (§1.1) — güvenlik yaması almaz. |

## 5. Build ortamı (bu sandbox + hedef geliştirme ortamı)

### Sandbox (Linux, bu repo) — mevcut durum ve gerekenler

| Araç | Sandbox durumu (2026-12-05) | Gereken aksiyon |
|---|---|---|
| Node | v24.23.0 | ✓ (RN ≥ 22.11 gereksinimini karşılar) |
| npm | 11.21.3 | ✓ (D10) |
| JDK | OpenJDK 21.0.13.1 | ⚠ RN resmi önerisi JDK 17 ("üstü sürümlerde sorun olabilir"); RN 0.87+ AGP 9/Kotlin 2.0+ ister. İlk Android build'de Gradle/AGP 9 ile Java 21 denenir; sorun çıkarsa JDK 17 kurulur (R7 risk kaydı) |
| Android SDK | **Yok** (ANDROID_HOME boş) | Kurulum gerekli: cmdline-tools + Platform 35 + Build-Tools 36.0.0 (Faz 05 öncesi) |
| Emülatör/cihaz | Yok; KVM durumu doğrulanmadı | Fiziksel cihaz (USB/adb) veya CI önerilir; Faz 05'te netleştirilir |
| .NET SDK | **Yoktu → 10.0.404 kuruldu** (spike için, /tmp) | Gateway geliştirme için kalıcı kurulum Faz 02'de yapılır |
| macOS/Xcode | **Yok** | **iOS build bu sandbox'ta yapılamaz** — macOS runner/CI veya kullanıcı makinesi gerekir (bilinen sınırlama, blokaj değil) |

### Hedef geliştirme ortamı gereksinimleri (resmi, RN 0.88)

- Android: Node ≥ 22.11.0, JDK 17 (öneri), Android SDK Platform 35 (Android 15), Build-Tools 36.0.0, ANDROID_HOME; Watchman önerilir.
- iOS: macOS + güncel Xcode + Command Line Tools + CocoaPods; simülatör Xcode'dan.

## 6. Sonraki fazlara etkiler

- Faz 01 (monorepo): kararlar D1–D11 klasör yapısına `apps/mobile` (Expo CNG), `services/gateway` (net10.0), `packages/contracts` olarak yansır; LibreMetaverse 3.5.0 sürümü `Directory.Packages.props` ile merkezi sabitlenir.
- Faz 02 (gateway): `AddGridClient` DI, `FakeGridClient` birim testleri, PostgreSQL sürüm sabitleme, log redaction altyapısı.
- Faz 03 (login): OPEN_SIM_TEST_PROFILE.md doldurulmadan gerçek login testi başlamaz; `loginParams.URI` açıkça set edilir (§3.3/3).
- Faz 06 (renderer spike): RENDERER_SPIKE_PLAN.md yürütülür; GLB test varlıkları spike hattı (D7) ile üretilir.
- Blokajlar: test grid bilgisi (TBD) ve iOS build ortamı (macOS yok) — ikisi de Faz 03/05'e kadar çözülmesi beklenen açık maddeler (risk kaydı R1, R13).
