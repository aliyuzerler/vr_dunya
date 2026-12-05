# UI / UX Tasarım Rehberi

## Görsel yön

Özgün, modern, sosyal oyun estetiği. Club Cooee veya Second Life ekranlarını birebir kopyalama. Tasarımda kaliteli avatar portreleri, net tipografi, kart tabanlı sosyal alanlar ve sade oyun HUD'u kullan.

## Ana ekranlar

1. Splash / bakım / sürüm kontrolü.
2. Giriş / hesap bağlama.
3. Ana lobi: önerilen mekânlar, arkadaşlar, etkinlikler.
4. Dünya/region yükleme.
5. 3D world view.
6. Chat drawer.
7. Avatar profile.
8. Friends list.
9. Inventory / wardrobe.
10. Settings / account / privacy.
11. Store / wallet (ekonomi fazında).
12. Report / block / mute.

## World HUD

- Sol alt: joystick veya sanal hareket kontrolü.
- Sağ alt: etkileşim, otur, dans/gesture, jump (grid destekliyorsa).
- Sağ üst: profil, arkadaşlar, envanter.
- Alt/yan panel: chat.
- Üst alan: region adı, bağlantı durumu ve geri dön.

Kontroller kullanıcı tarafından yeniden düzenlenebilir olmalı; ekranı kapatmamalı.

## State'ler

Her ekran için loading, empty, offline, reconnecting, error, permission denied ve success state tasarla. 3D dünya yüklenirken retry ve bağlantı kalitesi göster.

## Erişilebilirlik

- Dynamic font / ekran okuyucu etiketleri.
- Yeterli kontrast.
- Büyük touch target.
- Renk tek başına durum anlatmasın.
- Haptics isteğe bağlı.
