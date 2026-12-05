# ZCode MASTER PROMPT — OpenSimulator React Native Client

Bu repoda OpenSimulator uyumlu sosyal sanal dünya mobil istemcisi geliştiriyoruz.

Önce `AGENTS.md`, `README_TR.md` ve `docs/` içeriğini oku. Sonra yalnızca kullanıcının verdiği faz promptunu uygula. Bütün fazları tek seferde yapma.

## Ürün hedefi

React Native ile Android/iOS sosyal 3D dünya uygulaması; OpenSimulator sunucusuna ASP.NET Core Gateway üzerinden bağlanır. Gateway OpenSimulator viewer protokolünü LibreMetaverse üzerinden yönetir. Uygulama; avatar, hareket, dünyadaki nesneler, sohbet, arkadaşlık, envanter, etkileşimler ve sonraki aşamada güvenli sanal mağazayı destekler.

## Kritik kurallar

- React Native tek başına OpenSimulator viewer değildir.
- LLUDP + HTTP capabilities/event queue akışını doğrudan mobil JS içinde yeniden yazma.
- LibreMetaverse API ve grid uyumluluğunu gerçek testle doğrula.
- 3D renderer'ı adaptör arkasında tut; teknik spike ve fiziksel cihaz benchmark'ı yap.
- Placeholder avatar veya mock data kullanırsan etiketle; gerçek OpenSim desteği gibi sunma.
- Avatar appearance ve wearables pipeline'ını kolaymış gibi göstermeden ayrı fazda doğrula.
- Her fazda test, build, dokümantasyon ve rapor üret.
- Faz kabul kriterleri geçmeden bir sonraki faza geçme.

Şimdi kullanıcının eklediği faz promptunu uygula ve faz raporunu oluştur.
