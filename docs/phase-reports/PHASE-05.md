# Faz 05 — Tamamlanma Raporu (PHASE-05)

## 1. Özet
- Faz: 05 — React Native Mobil Uygulama Temeli (yol haritası: "Navigation, auth, connection state")
- Tarih: 2026-12-05
- Sonuç: **PASS** — Mobil 94/94 test (jest-expo 58 + Jest 30 + RNTL 14.1); lint 0 hata/0 uyarı; TypeScript strict typecheck; Prettier temiz; Metro bundle doğrulaması (android Hermes 3.1MB). Android `assembleDebug` sandbox kısıtlarıyla ilgili durum §5/§8'de.

## 2. Yapılanlar (prompts/05 görev eşlemesiyle)
1. **Ortam (Görev 1):** Bağımlılıklar SDK eşleşmeli kuruldu (`npx expo install`): expo-secure-store ~58.0.3, expo-crypto ~58.0.9, jest-expo ~58.0.16; ayrıca zustand ^5.1.0, @tanstack/react-query ^5.108.4, jest ^30.5.2 + @types/jest + @testing-library/react-native ^14.1.1. `@opensim-client/contracts` **file:** bağımlılığı olarak bağlandı (npm symlink) — sözleşme tipleri tek kaynaktan import edilir; Metro `metro.config.js` watchFolders + Jest transformIgnorePatterns izin listesiyle çözülür.
2. **Navigation/theme/typography/spacing/i18n/safe area/responsive (Görev 2):** Expo Router Stack (D3): splash (`index`) → login → home (lobi) → world → profile → friends → settings. ScreenContainer (SafeAreaView + MaxContentWidth 800, duyarlı); mevcut tema/spacing tipografisi korundu; `strings.ts` tüm yeni anahtarlarla genişletildi (tr-TR tek sözlük — tam i18n kütüphanesi gerektiğinde aynı arayüz arkasına).
3. **Ekranlar (Görev 3):** Splash (kalıcı oturum geri yükleme + yönlendirme), Login/Account Connect (form + doğrulama + hata durumları), Home/Lobby (bağlantı kartı + dünyaya giriş + hızlı erişim + "önerilen mekânlar" yer tutucusu), World Loading (3D sahne alanı **açıkça MOCK etiketli** yer tutucu — canlı olay verisi kartıyla), Profile (gateway oturumları — sunucu state'i React Query; loading/offline/error/empty/veri durumları), Friends (bilinçli boş durum, Faz 09 etiketi), Settings (yapılandırma + hesap + oturum kapatma).
4. **Auth API client + güvenli token depolama (Görev 4):** `GatewayApiClient` (fetch; GatewayOfflineError ayrıştırması; ErrorEnvelope'lı GatewayApiError code/status/correlationId; 10 sn timeout; token yalnızca Authorization başlığında — loglara ASLA girmez, testli). `TokenStorage` arayüzü: `SecureStoreTokenStorage` (expo-secure-store → Android Keystore/iOS Keychain; tek anahtar; JSON) + `MemoryTokenStorage` (testler). AsyncStorage'da düz metin YOK. Giriş ucu: `/dev/login` — gateway'de YALNIZCA Development'ta açık; ekran açıkça "geliştirme kimlik doğrulaması" olarak etiketler.
5. **API state ↔ realtime state ayrımı (Görev 5):** Sunucu state'i React Query (`use-sessions`; retry: 0 — offline UI'da net), client/realtime state Zustand (`auth-store`, `connection-store` — tek client-state çözümü, D4).
6. **Connection status (Görev 6):** `WorldSocket` taşıma durum makinesi: disconnected → connecting → connected; kopuşta reconnecting (üstel geri çekilme: 1 sn taban, 30 sn tavan, 6 deneme → failed); kullanıcı kapatması reconnect planlamaz. Authorization başlıklı handshake (RN WebSocket 3. argüman — tipli cast); heartbeat 30 sn (yalnız sessionId bilindikten sonra — SESSION_MISMATCH önlenir, testli); bozuk/bilinmeyen mesaj çökertmez (log + yok sayma, testli). `ConnectionStatusBadge`: 5 durum, nokta + metin + erişilebilirlik etiketi (renk tek başına durum anlatmaz). `WorldConnectionController`: oturum yoksa bağlanmaz (sahte "bağlandı" üretmez).
7. **Sağlamlık (Görev 7):** `ErrorBoundary` (sınıf bileşeni + reset) + `CrashReporter` arayüzü (noop adapter — üretim adapter'i ileride) + `PrivacySafeLogger` (yalnız __DEV__'de konsol; anahtar adına göre redaksiyon: token/password/secret/authorization/credential; `Bearer …` maskesi; derinlik sınırı; mutasyon yok — testli).
8. **Storybook RN (Görev 8):** **ERTELENDİ (bilinçli karar).** Gerekçe: (a) Storybook RN'nin RN 0.88 + Expo 58 + React 19.3 + expo-router CNG zinciriyle uyumu bu sandbox'ta doğrulanamaz (repo kuralı: sabit sürüm varsayma); (b) mevcut sunum bileşeni seti küçük ve RNTL ile kapsanıyor; (c) gömülü gezinme + ikinci dev sunucu CNG hattına bakım yükü ekler. Faz 07/08'de HUD bileşenleri çoğaldığında yeniden değerlendirilir.

## 3. Değişen dosyalar
- **Yapılandırma:** `apps/mobile/package.json` (+8 bağımlılık, `test` script'i; jest-expo devDependencies'te), `package-lock.json`, `jest.config.js` (yeni), `jest.setup.js` (yeni; expo-router + safe-area-context taklitleri), `metro.config.js` (yeni; watchFolders), `tsconfig.json` (+`types: [node, jest]` — @types'in TS 6 altında açık listelenmesi gerekiyor), `.env.example` (açıklama güncellemesi), `app.json` (expo install: secure-store plugin + prebuild paket adı — CNG kaynağı).
- **Kaynak (yeni):** `src/lib/logger.ts`; `src/services/auth/token-storage.ts`; `src/services/api/gateway-client.ts`; `src/services/ws/world-socket.ts`; `src/services/ws/world-connection.ts`; `src/services/index.ts`; `src/state/auth-store.ts`; `src/state/connection-store.ts`; `src/hooks/use-sessions.ts`; `src/components/connection-status-badge.tsx`; `src/components/error-boundary.tsx`; `src/components/crash-reporter.ts`; `src/components/screen-container.tsx`; `src/validation/login.ts`; `src/app/providers.tsx`; `src/app/home.tsx`; `src/app/world.tsx`; `src/app/profile.tsx`; `src/app/friends.tsx`.
- **Kaynak (güncellenen):** `src/app/index.tsx` (splash gate), `src/app/login.tsx` (form), `src/app/settings.tsx`, `src/app/_layout.tsx`, `src/strings.ts`.
- **Testler:** `src/__tests__/` altında 12 dosya (app/login, app/profile, app/screens-smoke, components/badge, components/error-boundary, lib/logger, services/api/gateway-client, services/auth/token-storage, services/ws/world-socket, state/auth-store, state/connection-store, validation/login) + `src/test/test-utils.tsx`, `src/test/css-stub.js`.
- **Dokümanlar:** `apps/mobile/README.md`, `README_TR.md`, risk kaydı (Faz 05 bulguları), bu rapor.

## 4. Mimari / teknik kararlar
1. **State ayrımı (D4 uygulaması):** REST sorguları React Query; auth/bağlantı durumu Zustand. Store'lar fabrika fonksiyonu (`createAuthStore(deps)`) — testler sahte servislerle AYRI örnek kurar; uygulama tekil örneği kullanır.
2. **Testler `src/__tests__/` altında (ekran kodundan AYRI):** expo-router `require.context` src/app içindeki HER dosyayı rota sayar — `*.test.tsx` orada kalırsa rota kirliliği + Metro bundle bozulması olur (Metro export sırasında keşfedildi ve düzeltildi). Testler `@/...` takma adlarıyla aynı modülleri import eder.
3. **WS istemcisi:** RN WebSocket çalışma zamanı 3. argümandan `headers` alır (kaynak: Libraries/WebSocket) ama DOM lib tipi bilmez → tipli constructor cast. Socket fabrikası enjekte edilebilir (testte FakeSocket).
4. **Heartbeat ilkesi:** sessionId ancak ilk `session.state` olayından sonra bilinir; bilinmeden komut gönderilmez (SESSION_MISMATCH sözleşmesi). commandId: expo-crypto randomUUID (UUID v4 biçimi).
5. **Splash gate:** restore yalnız `unknown` durumunda çalışır (idempotent); splash UI'ı token geri yüklenirken görünür.
6. **RNTL v14 uyarlama bulguları (belgelendi):** `render` async; `fireEvent.press` Pressable'da çalışmaz → tüm basma etkileşimleri `userEvent.press`; `fireEvent.changeText` sonrası `userEvent.press` kırılır → form akışları `userEvent.type` (delay: 0); `react-native-safe-area-context` native provider'ı yeni test-renderer altında çocuk render etmez → jest.setup'da saf JS taklidi; `userEvent.setup({delay: null})` tip hatası → `delay: 0`.
7. **Jest + @types/jest (TS 6):** ambient @types otomatik yüklenmiyor → tsconfig'e `types: [node, jest]` (node, process.env için).

## 5. Testler
| Komut / Test | Sonuç | Not |
|---|---|---|
| `npm --prefix apps/mobile run lint` | **PASS** | 0 hata, 0 uyarı (eslint-config-expo) |
| `npm --prefix apps/mobile run typecheck` | **PASS** | TypeScript strict |
| `npm --prefix apps/mobile run format:check` | **PASS** | Prettier |
| `npm --prefix apps/mobile test` | **PASS 94/94** | 12 paket: login validation (11), logger redaksiyon (10), token storage (9), api client (7), world-socket durum makinesi (9), auth-store (10), connection-store (6), badge (7), ErrorBoundary (3), login ekranı (6), profil durumları (6), ekran/nav smoke (11) |
| `npx expo export --platform android` | **PASS** | Metro bundle: Hermes 3.1MB — contracts file: bağımlılığı dahil tüm zincir derlenir |
| `npm --prefix packages/contracts test` | **PASS 44/44** | Dokunulmadı; node_modules sandbox recycle sonrası yeniden kuruldu (ci) |
| `apps/mobile`: `expo prebuild -p android --no-install` | **PASS** | CNG üretimi: android/ (gitignore'da) |
| `./gradlew assembleDebug` (sandbox, /tmp/android-sdk + JDK 21) | **FAIL (kaynak kısıtı — §8.1)** | 3 deneme, hepsi Gradle daemon'unun OOM kill'i; RAM tavanı 4GB (sistem ~2.3-2.9GB). CI android-build işi gerekli (16GB runner) |
| `dotnet` gateway testleri | Bu fazda DEĞİŞİKLİK YOK | Gateway kodu değişmedi (dosya seti §3'te); Faz 04 sonucu geçerli |

## 6. OpenSimulator uyumluluk matrisi
Uygulama durumu değişmedi (gateway tarafı dokunulmadı). Mobil istemci tarafı (risk kaydı matrisine ek):
| Alan (mobil istemci) | Durum | Kanıt |
|---|---|---|
| REST: /dev/login, /api/v1/sessions | **supported** (birim) / **not-tested** (gerçek) | GatewayApiClient testleri; gerçek gateway'e bağlantı manuel adımlarda |
| WS: handshake + session.state + region.joined tüketimi | **implemented** (birim, FakeSocket) / **not-tested** (cihaz) | world-socket + connection-store testleri; gerçek cihaz smoke §9 |
| WS komutları: heartbeat | **implemented** (birim) | allowlist'in geri kalanı (move/look/chat.send) Faz 08/09 |

## 7. Güvenlik ve performans bulguları
- Token yalnız SecureStore'da (tek anahtar) + bellekte; hiçbir log'a yazılmaz — logger redaksiyonu testli, api client "istek başarısız" logu yalnız method/path taşır (kimlik bilgisi/Authorization header YOK; testli).
- Parola alanı secureTextEntry; giriste Authorization başlığı yok (testli).
- GatewayOfflineError/GatewayApiError ayrışımı → kullanıcıya net offline/hatalı kimlik/beklenmedik hata mesajı (i18n).
- Performans iddiası yok (ölçüm yok); WS backpressure gateway tarafında (Faz 04) — mobilde olay akışı Faz 06+.

## 8. Bilinen sorunlar / borç
1. **Android assembleDebug sandbox'ta tamamlanamadı (RAM tavanı):** Sandbox 4GB RAM / 2 CPU (sistem tabanı ~2.3-2.9GB; emülatör yok, R13). Üç deneme: (1) varsayılan ayarlar (~40. görev, NDK indirmesiyle çakıştı), (2) 1 worker + in-process Kotlin + 1.3GB heap (NDK 27.1 kurulduktan sonra ~54. görevde), (3) 1GB heap (aynı nokta: Expo modül konfigürasyonu). Tümü "daemon disappeared" = çekirdek OOM kill'i; üçü de aynı fazda öldü. Kurulum tamamlandı: /tmp/android-sdk (cmdline-tools + platform-tools + platforms;android-35 + build-tools;36.0.0 + NDK 27.1.12297006). **Doğrulama yolu CI android-build işi** (.github/workflows/ci.yml — GitHub runner 16GB; ilk gerçek çalıştırma push sonrası, R13). Sandbox kısıt ayarları yalnız üretilen `android/gradle.properties`'te (repoya girmez). |
2. **Gerçek cihaz smoke testi yapılamadı** (sandbox'ta cihaz/emülatör yok — R13). Manuel adımlar §9'da.
3. RNTL v14 + jest-expo 58 uyarlama notları §4.6'da — gelecek fazlarda tekrar karşılaşılacak.
4. Splash'in yönlendirme davranışı jest taklidinde Redirect=null nedeniyle ancak "yükleniyor" durumuyla test edilebiliyor; gerçek yönlendirme cihazda doğrulanmalı.
5. `apps/mobile/node_modules` ve `packages/contracts/node_modules` sandbox recycle'da siliniyor — her oturumda `npm ci` gerekli (check-all.sh'ye kurulum adımı eklenmesi düşünülebilir).

## 9. Manuel test adımları
1. Kurulum: `npm --prefix apps/mobile ci`; `cp apps/mobile/.env.example apps/mobile/.env`.
2. Gateway + grid (Development): `bash scripts/dev/opensim-setup.sh` → `dotnet run --project services/gateway/src/OpenSimGateway.Api` (appsettings.Development LoginUri hazır — Faz 03).
3. Cihazda localhost erişimi: `adb reverse tcp:5000 tcp:5000` (ya da .env'e makine IP'si).
4. `npm --prefix apps/mobile run android` (development build) → uygulama açılır → splash → giriş ekranı.
5. Giriş: gateway'in IDevUserStore hesaplarıyla (Faz 03) → lobiye yönlendirilir. Yanlış parola → "hatalı" mesajı; gateway kapalıyken → offline mesajı.
6. Lobi → "Bağlan" → ConnectionStatusBadge: Bağlanıyor → Bağlantı açık; oturum durumu "Aktif"; dünyaya gir → bölge adı (world.region.joined) kartta; 3D alan MOCK yer tutucu (gerçek değil).
7. Profil: oturum listesi (loading/empty/veri); Ayarlar → "Oturumu kapat" → giriş ekranı.
8. Android debug APK (sandbox dışı): `cd apps/mobile && npx expo prebuild -p android && cd android && ./gradlew assembleDebug` (JDK 17+; CI'da doğrulanır).

## 10. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** (Faz 06 — 3D renderer spike; RENDERER_SPIKE_PLAN.md yürütülür).
- Gerekçe: Mobil kabuk hazır (gezinti, auth, bağlantı durumu, sunucu/realtime state ayrımı, hata/offline state'leri); WS istemcisi birim testli ve Faz 04'te kanıtlanmış gerçek gateway sözleşmesine (Authorization başlıklı /ws, session.state, heartbeat) tam uyumlu. 3D renderer spike'ı WorldRenderer adapter'ı arkasında ölçülür; mobil iskelet ona hazır.
- Taşınan borç: §8 maddeleri (cihaz doğrulaması, CI android-build ilk çalıştırması).
