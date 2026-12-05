# Güvenlik, Gizlilik ve Ekonomi Kuralları

## Kimlik ve oturum

- Mobile app OpenSimulator şifresini mümkünse kullanıcıdan doğrudan istemesin; hesap bağlama akışını gateway üzerinden güvenli yap.
- Grid credential gerekiyorsa secret manager / encrypted-at-rest kullan; uygulama DB'sinde düz metin saklama.
- Access token kısa ömürlü, refresh token rotation'lı olsun.
- WebSocket bağlantısında token doğrula ve her komutta session ownership kontrol et.
- OpenSim session key, circuit code, seed caps URL ve capability URL loglardan redakte edilsin.

## Ağ ve komut güvenliği

- Allowlist komut türleri; bilinmeyen event/command reddedilsin.
- Movement/chat/friend request/teleport/interaction rate limit uygula.
- Reconnect ve duplicate event senaryolarını idempotent tasarla.
- Server'dan gelen asset URL'lerini doğrula; private network/localhost SSRF koruması; dosya boyutu ve MIME limitleri.
- TLS zorunlu; websocket `wss`.

## Sohbet ve topluluk güvenliği

- Block, mute, report, ban ve appeal iş akışı.
- Spam, flood, hakaret ve link abuse için backend kontrolleri.
- Kullanıcı tarafından oluşturulan isim, metin, görsel, mesh ve scriptler moderasyon/kontrol sürecine tabi.
- Çocuk güvenliği, yaş derecelendirmesi, içerik raporlama ve mağaza politikaları ürün tasarımına dahil edilmeli.

## Sanal ekonomi

- Wallet bakiyesi sadece backend ledger'dan okunur.
- Debit/credit atomik DB transaction içinde uygulanır.
- `idempotencyKey`, işlem referansı, ürün entitlement ve audit trail bulunur.
- Her para hareketi için double-entry ledger tercih edilir.
- Fiyat ve sahiplik istemciden güvenilir kabul edilmez.
- Sanal para ile OpenSimulator'ın L$ benzeri grid para birimini aynı sayma.
- Real-money cash-out, P2P fiat transfer veya token/crypto MVP dışıdır.
- Mobil dijital içerik ödemelerinde App Store / Google Play kuralları ve ülkeden ülkeye değişen dış ödeme koşulları yayın öncesi kontrol edilir.
