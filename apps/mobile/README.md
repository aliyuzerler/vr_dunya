# OpenSim Dünyası — Mobil İstemci

OpenSimulator tabanlı sosyal 3D dünya istemcisinin React Native (Expo) uygulaması. Üst kurallar ve mimari: repo kökündeki `AGENTS.md` ve `docs/`.

## Kurulum

```bash
npm install
cp .env.example .env   # yerel ortam değişkenleri (EXPO_PUBLIC_API_BASE_URL, ...)
```

Not: `@opensim-client/contracts` bir `file:` bağımlılığıdır (symlink → `packages/contracts`);
sözleşme tipleri tek kaynaktan import edilir. Metro bu paketi `metro.config.js` içindeki
`watchFolders` ile izler.

## Çalıştırma

```bash
npm run start          # Metro geliştirme sunucusu
npm run android        # Android (development build / cihaz veya emülatör)
npm run ios            # iOS (macOS + Xcode gerekir)
```

> Bu proje Expo Go ile sınırlı DEĞİL: 3D motoru (Faz 06 sonrası) native modül gerektirdiğinden
> Development Build / prebuild yaklaşımı kullanılır (TECH_STACK_DECISION.md D2).

## Kalite kapıları

```bash
npm run lint           # ESLint (eslint-config-expo)
npm run typecheck      # TypeScript strict (tsc --noEmit)
npm run test           # Jest + jest-expo + RNTL (94 test; src/__tests__/)
npm run format         # Prettier
npm run format:check   # Prettier (CI modu)
npx expo export --platform android   # Metro bundle doğrulaması (derlemesiz smoke)
```

## Yapı (Faz 05)

```
src/app/            Expo Router ekranlar: splash (index), login, home (lobi),
                    world (3D yer tutucu — MOCK etiketli), profile, friends, settings
src/components/     ConnectionStatusBadge (5 durum), ErrorBoundary + CrashReporter
                    arayüzü, ScreenContainer (safe area + responsive), themed-*
src/hooks/          use-sessions (sunucu state'i — React Query)
src/lib/            privacy-safe logger (redaksiyon)
src/services/       api/ (GatewayApiClient REST), auth/ (SecureStore token storage),
                    ws/ (WorldSocket durum makinesi + WorldConnectionController)
src/state/           auth-store, connection-store (Zustand — client/realtime state)
src/validation/     login formu doğrulaması (saf fonksiyonlar)
src/__tests__/      Jest testleri (ekran kodundan AYRI — expo-router require.context
                    yalnız src/app/ içindeki dosyaları rota sayar)
```

## Mimari notlar

- **State ayrımı** (TECH_STACK_DECISION.md D4): sunucu state'i React Query
  (`use-sessions`), client/realtime state Zustand (`auth-store`, `connection-store`).
- **Kimlik doğrulama**: `/dev/login` YALNIZCA gateway'in Development ortamında açıktır;
  mobil ekran bu ucu açıkça "geliştirme auth'u" olarak etiketler. Erişim anahtarı
  `expo-secure-store` (Keystore/Keychain) içinde saklanır, asla AsyncStorage'a düz metin
  yazılmaz ve hiçbir log'a girmez.
- **WS bağlantısı**: `WorldSocket` taşıma durum makinesi (disconnected/connecting/
  connected/reconnecting/failed), Authorization başlıklı handshake, heartbeat (30 sn),
  üstel geri çekilmeli yeniden bağlanma (deneme sınırı sonrası failed).
- **Olay tipleri**: `@opensim-client/contracts` (EventEnvelope/CommandEnvelope) —
  kopya tipler YOKTUR.

Gezinme: Expo Router (TECH_STACK_DECISION.md D3).
