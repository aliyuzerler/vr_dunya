# Test ve Kabul Stratejisi

## Otomatik test katmanları

- TypeScript unit: Jest.
- UI: React Native Testing Library.
- 3D renderer: renderer-independent scene conversion tests + device smoke tests.
- Gateway unit: xUnit.
- Gateway integration: gerçek OpenSimulator test grid ve test hesapları.
- Contract tests: JSON schema / generated TS-C# DTO compatibility.
- Mobile E2E: Maestro (login, connect, move, chat, disconnect/reconnect).
- Web admin varsa Playwright.
- UI component katalogu: Storybook for React Native.

## Faz başına kalite kapısı

- Lint ve format pass.
- Typecheck pass.
- Unit tests pass.
- İlgili integration tests pass veya neden çalıştırılamadığı açıkça raporlanmış.
- Android build pass (ilk platform); iOS build macOS runner üzerinde.
- Crash-free startup ve log redaction kontrolü.
- README / env example / test steps güncel.

## OpenSimulator gerçek entegrasyon testleri

Test grid üzerinde test avatarlarıyla:

1. Başarılı login / yanlış parola / logout.
2. Gateway restart ve WebSocket reconnect.
3. Region event ve agent position.
4. İki ayrı mobil kullanıcı aynı region'da birbirini görür.
5. Hareket update ve interpolation.
6. Local chat round-trip.
7. Object update / delete ve unsupported object fallback.
8. App background/foreground.
9. Teleport/region crossing (fazına gelindiğinde).
10. Flood/rate limit ve session ownership.

## Performans hedefleri

Başlangıç hedeflerini benchmark olarak tanımla; garanti gibi sunma. En az bir düşük/orta Android cihaz ve desteklenen bir iPhone üzerinde test yap. FPS, memory, battery, startup time, frame drops, network RTT ve event queue backlog ölç.
