# Ürün Kapsamı ve MVP

## Ürün vizyonu

OpenSimulator tabanlı, mobil öncelikli sosyal 3D dünya istemcisi. Oyuncular avatarlarıyla ortak mekânlarda buluşur, hareket eder, sohbet eder, arkadaş ekler, nesnelerle etkileşir ve zamanla kişisel görünümler/ürünler edinir.

## Hedef platformlar

- Android: ilk gerçek cihaz pilotu.
- iOS: aynı React Native kod tabanı; Xcode/macOS üzerinde ayrı build/test süreci.
- PC: ilk ürün hedefi değil. İleride RN Web veya ayrı istemci olarak değerlendirilebilir.

## MVP kapsamı

1. Kullanıcı hesabı ve oturum.
2. OpenSimulator grid'e güvenli bağlantı.
3. Tek test bölgesi / region.
4. Bölge bilgisi ve temel 3D sahne.
5. Basit GLB avatar ve konum/hareket senkronizasyonu.
6. Temel movement controls.
7. Local chat ve private message (grid desteğiyle doğrulanmış olanlar).
8. Temel arkadaşlık/profil katmanı (ilk sürümde uygulama hesabı tabanlı olabilir; OpenSim friends sync ayrı doğrulanır).
9. Nesneye yaklaşma/seçme ve sınırlı etkileşim.
10. Reconnect, logout, hata ve bağlantı durumları.

## MVP dışı

- Firestorm seviyesinde tam viewer parity.
- Tüm LSL/OSSL fonksiyonlarının desteklenmesi.
- Tam klasik avatar wearables/baked texture pipeline.
- Voice chat / spatial voice.
- UGC marketplace ve gerçek para ödemeleri.
- Kullanıcının sınırsız script yüklemesi.
- Hypergrid teleport kapsamının tamamı.
- Tam fizik simülasyonu ve tüm prim/mesh formatları.

## Faz sonrası hedefler

- Inventory ve avatar appearance.
- Gestures/dance/animations.
- Teleport, multiple regions ve region crossing.
- Wallet, virtual store, product entitlements.
- Moderation, report/block/mute.
- Voice service (ayrı teknik karar ve izinlerle).
- User-generated content workflow.
