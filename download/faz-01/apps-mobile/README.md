# OpenSim Dünyası — Mobil İstemci

OpenSimulator tabanlı sosyal 3D dünya istemcisinin React Native (Expo) uygulaması. Üst kurallar ve mimari: repo kökündeki `AGENTS.md` ve `docs/`.

## Kurulum

```bash
npm install
cp .env.example .env   # yerel ortam değişkenleri (EXPO_PUBLIC_API_BASE_URL, ...)
```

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
npm run format         # Prettier
npm run format:check   # Prettier (CI modu)
```

## Yapı

```
src/app/        Expo Router dosya bazlı ekranlar (_layout, index, login, settings)
src/components/ Temel bileşenler (themed-text, themed-view, collapsible)
src/constants/  Tema renkleri, yazı tipleri, boşluklar
src/env.ts      EXPO_PUBLIC_* ortam değişkenleri — tip güvenli erişim
src/strings.ts  Türkçe metinler (i18n anahtar yapısı)
```

Gezinme: Expo Router (TECH_STACK_DECISION.md D3). State yönetimi: Zustand + React Query (Faz 05'te bağlanır).
