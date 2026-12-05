# Faz 01 — Tamamlanma Raporu (PHASE-01)

## 1. Özet
- Faz: 01 — Monorepo, Kod Kalitesi ve CI Temeli
- Tarih: 2026-12-05
- Sonuç: **PASS** (kapsam içi tüm görev/test/kabul maddeleri tamam; Android/iOS **native APK/IPA derlemesi** bu sandbox'ta donanım olmadığından yapılamadı — CI işi kuruldu, yerelde doğrulanamadı; ayrıntı §8)

## 2. Yapılanlar
- **Monorepo yapısı kuruldu:** `apps/mobile/`, `services/gateway/`, `packages/contracts/`, `tests/gateway/`, `docs/` (mevcut), `.github/workflows/`. Faz 00 kararları uygulandı (RN 0.88.1, Expo SDK 58.1.1, expo-router, TypeScript strict, .NET 10, CPM). Mevcut repo korunarak uyarlandı — hiçbir Faz 00 dosyası silinmedi.
- **Mobil (`apps/mobile`):** `create-expo-app` SDK 58 varsayılan şablonundan kuruldu (expo-router + TS strict dahil); şablon demo içerikleri (explore ekranı, demo bileşenler, şablon AGENTS.md/LICENSE/README, reset-project yardımcısı) kaldırıldı; uygulama kabuğu yazıldı (kök layout + `<Slot/>`, ana ekran, giriş/ayarlar iskelet ekranları — Türkçe metinler `src/strings.ts`'te anahtar yapısıyla); `src/env.ts` ile `EXPO_PUBLIC_*` değişkenlerine tip güvenli + URL doğrulamalı erişim; ESLint (eslint-config-expo ~58.0.4, flat config) + Prettier + `typecheck`/`format` scriptleri; `.env.example`.
- **Gateway (`services/gateway`):** ASP.NET Core minimal API iskeleti — `/health` (HealthChecks), `/` (durum), Development'ta `/openapi/v1.json` (.NET 10 yerleşik `Microsoft.AspNetCore.OpenApi`) ve yalnız-test `/dev/error` ucu; global exception handler (`IExceptionHandler`, hata zarfı sözleşmesine uyan JSON), correlation ID middleware'i (X-Correlation-ID okuma/yankı), yapısal günlük (üretimde JSON console, geliştirmede tek satır), `GatewayOptions` DataAnnotations + `ValidateOnStart` ile options validation, DI.
- **Sözleşmeler (`packages/contracts`):** tek kaynak stratejisi kararlaştırıldı ve uygulandı — WS olayları için JSON Schema (v1: `error.schema.json`, `event-envelope.schema.json`), REST için gateway OpenAPI'si; `schemaVersion` + ortak hata zarfı; TS tipleri; ajv ile 8 şema doğrulama testi.
- **Testler (`tests/gateway`):** xUnit + WebApplicationFactory — health, kök yanıt, correlation ID (üretilen + istemciden yankılanan), hata zarfı sözleşme uyumu, istisna sızıntısı yokluğu, üretimde `/dev/error` kapalılığı, options doğrulama (kurallar + açılışta reddetme + yapılandırma bağlama).
- **Kök dosyalar:** orkestrasyon `package.json` (`npm run check`), `.editorconfig`, `.env.example` (değerler TBD olarak), `global.json` (.NET SDK 10.0.404, rollForward latestFeature), `Directory.Build.props` (nullable + ImplicitUsings + InvariantGlobalization=false notu), `Directory.Packages.props` (merkezi paket sabitleme).
- **CI (`.github/workflows/ci.yml`):** 4 iş — contracts, mobile, gateway (bu repoda birebir çalıştırıldı) + android-build (expo prebuild + Gradle; yerelde doğrulanamadı).
- **Yerel geliştirici scripti:** `scripts/dev/check-all.sh` — CI ile aynı adımları tek komutla çalıştırır.

## 3. Değişen dosyalar
- **Eklenen (üretim):** `apps/mobile/` (şablon + özelleştirme: `src/app/{_layout,index,login,settings}.tsx`, `src/{env,strings}.ts`, `eslint.config.js`, `.prettierrc`, `.env.example`, `expo-env.d.ts`, `README.md`), `services/gateway/` (`Program.cs`, `OpenSimGateway.csproj`, `Options/GatewayOptions.cs`, `Middleware/CorrelationIdMiddleware.cs`, `Handlers/GlobalExceptionHandler.cs`, `Contracts/ErrorEnvelope.cs`, `appsettings*.json`, `README.md`), `packages/contracts/` (`package.json`, `tsconfig.json`, `README.md`, `schemas/v1/{error,event-envelope}.schema.json`, `src/index.ts`, `test/contracts.test.mjs`), `tests/gateway/` (`OpenSimGateway.Tests.csproj`, `GatewaySkeletonTests.cs`, `GatewayOptionsTests.cs`), `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `package.json`, `.editorconfig`, `.env.example`, `.github/workflows/ci.yml`, `scripts/dev/check-all.sh`
- **Güncellenen:** `.gitignore` (`.dotnet/` eklendi; Faz 00'da paket girdileri eklenmişti), `README_TR.md` (depo yapısı + hızlı başlangıç)
- **Silinen:** yalnız şablon demo içerikleri (`apps/mobile` içi: explore ekranı, demo bileşenler, şablon AGENTS.md/LICENSE, reset-project.js) — Faz 00 teslimatlarından hiçbiri silinmedi

## 4. Mimari / teknik kararlar
1. **npm workspaces kullanılmadı:** mobil ve contracts bağımsız `npm install` alır; kök `package.json` yalnız orkestrasyon yapar. Gerekçe: Expo/Metro'nun symlink/hoisting kırılganlıkları kaynaklı risk; `@opensim-client/contracts` paketi Faz 05'te (Metro watchFolders + nodeModulesPaths ayarıyla) mobil tarafına bağlanacak — bu fazda yalnız sözleşme doğrulaması var.
2. **REST tek kaynak = gateway OpenAPI; WS tek kaynak = JSON Schema** (`packages/contracts/README.md`): her iki platform için nötr/üretilebilir kaynak seçildi; `schemaVersion` her kanalda zorunlu.
3. **Şema = draft 2020-12 + ajv (Ajv2020):** ajv 8'in varsayılanı draft-07 olduğu için `ajv/dist/2020` giriş noktası kullanılır (test düzeltmesi).
4. **Parameterless `UseExceptionHandler()` + `AddProblemDetails()`:** middleware açılış kontrolü IProblemDetailsService ister (kaynak: ASP.NET Core middleware kaynağından doğrulandı); GlobalExceptionHandler her isteği ele aldığından yanıt hata zarfımız kalır, ProblemDetails yalnız güvenlik ağı.
5. **Expo Development Build/CNG (Faz 00 D2) uygulandı:** CI'da `expo prebuild -p android` ile native proje üretilir; Expo Go hiçbir akışta kullanılmaz.
6. **`InvariantGlobalization=false`** repo geneli sabitlendi (Directory.Build.props) — Faz 00 spike bulgusu.
7. `eslint-config-expo/flat` dizin import'u ESM'de geçersiz olduğundan `flat.js` açık yolu kullanıldı; `"type": "module"` eklenmedi (Metro/Node CJS dosyalarını korumak için).

## 5. Testler
| Komut / Test | Sonuç | Not |
|---|---|---|
| `npm --prefix apps/mobile install` | **PASS** | 315 paket + ESLint paketleri; `package-lock.json` üretildi (CI `npm ci` için) |
| `npm --prefix apps/mobile run lint` | **PASS** | 0 hata (expo lint + flat config) |
| `npm --prefix apps/mobile run typecheck` | **PASS** | TS strict, tsc --noEmit temiz |
| `npm --prefix apps/mobile run format:check` | **PASS** | Prettier temiz |
| `npm --prefix packages/contracts test` | **PASS** | 8/8 (ajv şema doğrulama) |
| `npm --prefix packages/contracts run typecheck` | **PASS** | tsc strict temiz |
| `dotnet build services/gateway/OpenSimGateway.csproj` | **PASS** | 0 uyarı 0 hata |
| `dotnet test tests/gateway/OpenSimGateway.Tests.csproj` | **PASS** | 13/13 (health, hata zarfı, correlation ID, options, ortam ayrımı) |
| `bash scripts/dev/check-all.sh` (CI dry run) | **PASS** | "TÜM KAPILAR GEÇTİ ✔" — CI'daki contracts/mobile/gateway adımlarının aynısı yerelde |
| CI YAML söz dizimi | **PASS** | python yaml.safe_load — 4 iş doğrulandı |
| Android derleme (`android-build` işi) | **NOT-TESTED** | Sandbox'ta Android SDK yok (risk R13); iş CI'da tanımlı, ilk çalıştırmada doğrulanacak |
| iOS build (macOS) | **NOT-TESTED** | macOS yok (risk R2) — Faz 15'e kadar CI/Mac gerekli |

## 6. OpenSimulator uyumluluk matrisi
| Özellik | Durum | Grid / sürüm | Kanıt |
|---|---|---|---|
| (Faz 01'de OpenSim entegrasyonu yok — iskelet fazı) | — | — | — |

Bu faza özgü değişiklik yok; matris Faz 00'daki gibi kalır (`docs/decisions/COMPATIBILITY_RISK_REGISTER.md`). Gateway'in `GatewayOptions.GridLoginUri` alanı Faz 03'te `OPEN_SIM_TEST_PROFILE.md` doldurulunca kullanılacak; şimdi bilinçli olarak boş bırakıldı (uydurma yok).

## 7. Güvenlik ve performans bulguları
- **Secret taraması temiz:** kaynakta parola/anahtar/token yok; gerçek `.env` yalnızca sandbox altyapısına ait ve `.gitignore` kapsamında; proje `.env.example` dosyaları yalnız varsayılan/örnek değerler taşıyor (TBD işaretli).
- **Hata yanıtlarından sızıntı yokluğu test edile:** `Islenmeyen_Ozel_Durum_...` testi, yanıt gövdesinde istisna tipi/satır bilgisi çıkmadığını doğruluyor.
- **Correlation ID** her yanıta yazılıyor; gelecekteki log redaction (Faz 03) bunun üzerinden eşleşecek.
- Performans ölçümü bu fazın kapsamında değil (ölçüm iddiası yok).

## 8. Bilinen sorunlar / blokajlar
1. **Android native derleme sandbox'ta yapılamıyor** (Android SDK yok) — CI'da `android-build` işi hazır; ilk gerçek CI çalıştırması doğrulama fırsatı. JDK 21 ↔ RN önerisi JDK 17 (risk R7) ilk derlemede netleşecek (CI'da JDK 17 sabitlendi).
2. **iOS build imkânsız** (macOS yok) — Faz 15'e kadar macOS CI/makine gerekli (risk R2).
3. **Test grid bilgisi hâlâ TBD** (Faz 03 girdisi) — `docs/decisions/OPEN_SIM_TEST_PROFILE.md`.
4. Node, `eslint.config.js` yüklenirken zararsız `MODULE_TYPELESS_PACKAGE_JSON` performans uyarısı veriyor; bilinçli olarak bırakıldı (karar 7).
5. Mobil birim/UI testleri bu faza dahil değil (prompt kapsamı: install/lint/typecheck); Jest + RNTL, gerçek mantık geldikçe (Faz 05+) eklenecek.
6. `android-build` CI işi yerelde hiç çalıştırılmadığı için ilk push'ta küçük ayar gerekebilir (yml içinde açıkça notlandı).

## 9. Manuel test adımları
1. Kökten: `npm run check` → tüm kapıların geçmesi ve sonda `TÜM KAPILAR GEÇTİ ✔` yazması.
2. Gateway: `dotnet run --project services/gateway` → `curl http://localhost:5000/health` → `Healthy`; `curl -i http://localhost:5000/` → `X-Correlation-ID` başlığı; `ASPNETCORE_ENVIRONMENT=Development` ile `/dev/error` → hata zarfı JSON'u; üretim modunda `/dev/error` → 404.
3. Mobil: `cd apps/mobile && npm run lint && npm run typecheck` → temiz; `npx expo start` (geliştirme sunucusu; cihazda açmak için development build gerekir — Expo Go kullanılmaz).
4. CI YAML: `python3 -c "import yaml; yaml.safe_load(open('.github/workflows/ci.yml'))"` → hata yok.

## 10. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** (Faz 02 — Gateway omurgası için)
- Gerekçe: Faz 01 kabul kriterlerinin tamamı karşılandı:
  1. ✓ Yeni geliştirici README (`README_TR.md` "Hızlı başlangıç") ile projeyi yerelde kurup çalıştırabilir (mobil install/lint/typecheck + gateway run + contracts test komutları tümüyle doğrulandı).
  2. ✓ Secret yok (tarama temiz; `.env` örneği yalnız varsayılan/TBD değerler).
  3. ✓ Mobil ve backend bağımsız derlenir/doğrulanır (mobil: kendi npm projesi, lint/typecheck/format; gateway: kendi dotnet projesi, Release build + 13 test; native APK derlemesi için bkz. §8 donanım sınırları — araç zincirleri bağımsız).
  4. ✓ Faz raporu oluşturuldu (bu dosya).
- Prompt test maddeleri: mobil install/lint/typecheck ✓, gateway build + health testi ✓, contract schema validation ✓, CI dry run ✓ (gerçek CI sonucu push'tan sonra).
- Not: Faz 02 (auth temeli + PostgreSQL) için yeni bağımlılıklar (JWT kütüphanesi, DB sürücüsü) sürüm doğrulamasıyla eklenecek; test grid bilgisi Faz 03 öncesi çözülmeli.
