# FAZ 15 — Uçtan Uca QA, Performans ve Release Candidate

## Hedef

Android/iOS için test edilmiş, gözlemlenebilir ve dağıtıma hazır release candidate oluştur.

## Görevler

1. Tüm test stratejisini çalıştır; başarısız testleri gizleme.
2. Maestro ile kritik mobil E2E: login, connect, region load, move, chat, inventory, disconnect/reconnect.
3. Gerçek OpenSimulator test grid üzerinde iki kullanıcıyla multiplayer test.
4. Android debug/release AAB build al. Keystore ve signing bilgilerini güvenli dış secret olarak yönet.
5. iOS archive/TestFlight hazırlığını macOS/Xcode ortamında yap; signing/profile secret'larını repoya koyma.
6. Renderer performance: low/mid/high device tier ölç; FPS, frame time, memory, network RTT, startup ve battery gözlemle.
7. Crash reporting, gateway metrics, OpenSim session metrics, websocket backlog, error rate ve reconnect rate dashboard/alerts hazırla.
8. Güvenlik kontrolü: dependency audit, secret scan, API auth, WS auth, rate limit, IDOR, replay/idempotency.
9. Store listing, privacy declarations, permissions, data safety, content rating ve moderation disclosures taslağı hazırla.
10. Known limitations ve supported OpenSimulator versions/grids listesi oluştur.

## Kabul

- Release build üretilmiş.
- Kritik E2E testler başarılı veya açık blocker raporu var.
- Gerçek iki kullanıcılı OpenSimulator smoke test kanıtı mevcut.
- Performans ölçümleri gerçek cihazlardan alınmış.
- Bilinen limitler ve mağaza yayın gereksinimleri belgelenmiş.
- Faz raporu oluşturulur.
