# OpenSimulator Uyumlu React Native Sosyal Dünya İstemcisi — ZCode Geliştirme Paketi

Bu paket, OpenSimulator tabanlı bir sosyal sanal dünya istemcisini React Native ile fazlar halinde geliştirmek için hazırlanmış ZCode promptları ve proje kurallarını içerir.

## Proje durumu

- **Faz 00 tamamlandı (2026-12-05, PASS)** — teknik doğrulama ve kararlar: `docs/phase-reports/PHASE-00.md`, karar kayıtları: `docs/decisions/`. Özet: LibreMetaverse 3.5.0 ailesi .NET 10 spike'ında doğrulandı (prim → GLB hattı çalışıyor); 3D renderer kararı Faz 06 ölçümüne ertelendi (`@react-three/native` npm'de yayında değil — bkz. `references/KAYNAKLAR.md` düzeltme notu); test grid bilgisi `docs/decisions/OPEN_SIM_TEST_PROFILE.md` içinde hâlâ TBD.
- Sıradaki faz: **Faz 01 — Monorepo ve kurallar** (`prompts/01_MONOREPO_TEMELI.md`).

## Önemli mimari kararı

Bu ürün, OpenSimulator'ın kendisini React Native'e çevirmek değildir. OpenSimulator sunucu tarafında kalır. Mobil uygulama React Native ile geliştirilir. React Native uygulaması, kendi ASP.NET Core Gateway servisine WebSocket/HTTPS üzerinden bağlanır. Gateway, OpenSimulator viewer protokolünü LibreMetaverse gibi .NET istemci kütüphanesiyle yürütür.

**Önerilen ilk mimari:**

- Mobil istemci: React Native + TypeScript, Android ve iOS.
- 3D katmanı: Renderer Adapter arayüzü. İlk teknik kanıtlamada `@react-three/native` / Three.js ile `react-native-filament` karşılaştırılır. Tek bir renderer'a erken kilitlenilmez.
- Gateway: ASP.NET Core, C#/.NET 10 LTS (05.12.2026 itibarıyla önerilen destekli LTS); Faz 00’da güncel destek tablosunu yeniden doğrula.
- OpenSimulator bağlantısı: LibreMetaverse; gerçek paket ve sürüm uyumluluğu ilk fazda doğrulanır.
- Gerçek zamanlı mobil iletişim: WebSocket; kimlik doğrulama ve yönetim API'leri HTTPS.
- Veri katmanı: PostgreSQL; kısa ömürlü oturum / cache için gerektiği ölçüde Redis.
- İlk sürümde uygulama içi cüzdan, OpenSimulator'ın varsayılan para modülüyle aynı şey değildir. Ayrı, sunucu kontrollü bir ekonomi servisi olarak tasarlanır.

## OpenSimulator uyumluluk sınırı

OpenSimulator bir 3D viewer uygulaması değildir. Standart OpenSimulator uyumlu viewer'lar masaüstü odaklıdır. React Native ile mobil viewer geliştirmek mümkündür ancak protokol, sahne oluşturma, prim/mesh/texture yükleme, avatar görünümü, animasyon ve bölge geçişleri ayrıca uygulanmalıdır.

OpenSimulator viewer trafiği LLUDP ve HTTP Capabilities/Event Queue bileşimidir. Bazı grid'lerde desteklenen capabilities farklı olabilir. Avatar görünümü (wearables, baked textures, avatar appearance) çok adımlıdır ve MVP'nin ilk teslimatına dahil edilmemelidir.

Bu nedenle paket, tam Second Life/Firestorm viewer eşdeğerliği vaat etmez. Kademeli uyumluluk hedefler:

1. Login / logout / session lifecycle.
2. Region bilgisi ve avatar konumu.
3. Basit dünya nesneleri ve GLB tabanlı prototip avatar.
4. Hareket ve temel senkronizasyon.
5. Yerel/global sohbet ve arkadaşlık gibi desteklenen işlevler.
6. Envanter ve kademeli avatar görünümü.
7. Animasyonlar, etkileşimler, teleport, mağaza ve ekonomi.

## Kullanım

1. ZIP'i çıkar.
2. `AGENTS.md` dosyasını proje köküne koy veya mevcut kök talimat dosyanla birleştir.
3. `docs/` klasörünü proje kökünde tut.
4. ZCode'da önce `prompts/00_ANALIZ_VE_TEKNIK_DOGRULAMA.md` promptunu çalıştır.
5. Her fazı sırayla ve ayrı bir ZCode görevi olarak çalıştır. Bir fazın kabul kriterleri geçmeden sonraki faza geçme.
6. ZCode her faz sonunda `templates/PHASE_REPORT_TEMPLATE.md` biçiminde rapor üretmeli.

## ZCode'a verilecek ana talimat

`AGENTS.md` içindeki kuralları uygula. Çalışmaya başlamadan önce mevcut repo yapısını incele. Mevcut çalışan kodu sebepsiz yere yeniden yazma. Her fazda önce plan çıkar, sonra küçük ve test edilebilir adımlarla uygula. Varsayım veya uyumluluk belirsizliğini gizleme; doğrula ve raporla.

## Paket dizini

- `AGENTS.md` — ZCode için kalıcı proje kuralları.
- `docs/` — Ürün kapsamı, mimari, uyumluluk, güvenlik, UI/UX ve test stratejisi.
- `prompts/` — Sıralı geliştirme fazları.
- `templates/` — Faz sonu rapor şablonu.
- `references/` — Doğrulanması gereken birincil kaynaklar ve teknik bağlantılar.

## Gerçekçi beklenti

Bu çalışma paketinin amacı, ZCode'un projeyi fazlar halinde kurmasına rehberlik etmektir. Promptlar, OpenSimulator'ın tüm protokolünü veya bütün avatar sistemini otomatik olarak tamamlanmış kabul etmez. Çalışan protokol kapsamı, seçilen OpenSimulator sürümü ve kullanılan grid ile gerçek test ortamında doğrulanmalıdır.
