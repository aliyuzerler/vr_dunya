# FAZ 03 — LibreMetaverse ile Gerçek OpenSimulator Oturumu

## Hedef

Gateway'den OpenSimulator grid'e gerçek login/logout yapabilmek. Backend hedef framework olarak desteklenen .NET 10 LTS kullan; daha eski hedef ancak bağımlılık uyumluluğu zorunlu kılıyorsa ADR ile seçilebilir. Henüz mobil uygulama login UI'sini tamamlamak zorunda değilsin.

## Görevler

1. Faz 00'da doğrulanan LibreMetaverse paketi ve sürümünü kullan. NuGet target framework ve lisansı kayıt altına al.
2. `IOpenSimClientFactory`, `IOpenSimSession`, `OpenSimSessionManager` ve adapter implementasyonu oluştur.
3. Grid login URI, kullanıcı adı ve credential yönetimini güvenli konfigürasyon/secret yönetimi ile yap. Test credential repoya yazılmasın.
4. Login flow, login response, agent/session identity, region info, simulator connection ve logout event'lerini normalize et.
5. Client instance'larını kullanıcı oturumuyla eşleştir; iki kullanıcı birbirinin oturumunu kullanamasın.
6. Login timeout, invalid credential, grid unavailable, session already active, cancellation ve logout cleanup senaryolarını ele al.
7. LibreMetaverse'in sağladığı reliable UDP/circuit mekanizmasını kullan; kendi UDP stack yazma.
8. Protocol event handler'larında thread-safety ve disposal yönet.

## Testler

- Fake adapter ile unit test.
- Test grid üzerinde gerçek login/logout integration test.
- İki test hesabıyla isolation.
- Gateway restart sonrası orphan session cleanup yaklaşımı.

## Kabul

- Gerçek OpenSimulator test grid'e login/logout kanıtı var.
- Grid URI ve credential mobil uygulamaya gönderilmiyor.
- Session manager leak bırakmadan dispose ediyor.
- Desteklenmeyen grid davranışları belgelenmiş.
- Faz raporu oluşturulur.
