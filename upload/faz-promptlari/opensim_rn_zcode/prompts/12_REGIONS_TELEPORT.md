# FAZ 12 — Region Geçişleri, Teleport ve Reconnect

## Hedef

Bir region'dan diğerine geçiş ve ağ kesintisinden sonra tutarlı oturum yönetimi.

## Görevler

1. Login seed capability ve region capabilities akışını hardcode etmeden kullan.
2. Teleport state machine oluştur: requested, pending, connecting, arrived, failed, cancelled.
3. Region crossing sırasında avatar position, region handle, simulator endpoint ve capabilities değişimini yönet.
4. Eski region event'lerini yeni region scene'e karıştırma; region epoch/generation ID kullan.
5. Reconnect sırasında session halen geçerliyse resume, değilse kullanıcıya güvenli re-login sun.
6. Timeout, grid down, destination full, access denied ve unsupported teleport hatalarını ayır.
7. UI'da loading curtain, retry ve return to lobby akışı oluştur.

## Testler

- Same simulator region crossing.
- Different simulator teleport.
- Destination offline/full.
- Mobile background/foreground during teleport.
- Gateway restart/reconnect.

## Kabul

- Test grid üzerinde en az bir gerçek teleport tamamlanır veya blokaj ayrıntılı raporlanır.
- Eski region entity/event state temizlenir.
- Session/credential leak yoktur.
- Faz raporu oluşturulur.
