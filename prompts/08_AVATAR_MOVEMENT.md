# FAZ 08 — Avatar Varlığı, Hareket ve Senkronizasyon

## Hedef

Oyuncunun ve yakındaki avatarların sahnede görünmesini, hareket etmesini ve rotasyon güncellemelerini senkronize et.

## Görevler

1. İlk aşamada kendi lisanslı GLB placeholder avatarını kullan; OpenSim klasik avatar wearables tam uyumluluğunu iddia etme.
2. Avatar entity'sini OpenSim Agent UUID ile eşleştir.
3. Agent position/rotation/velocity event'lerini normalize et ve coordinate conversion uygula.
4. Mobil hareket input'unu `avatar.move` komutuna dönüştür. Server/OpenSim authoritative state kabul et.
5. Interpolation/extrapolation ve jitter buffer uygula; teleport/region crossing'te eski interpolation state'i temizle.
6. Joystick ve kamera kontrollerini oluştur. Solak kontrol ve hassasiyet ayarı sun.
7. Kendi avatarın ve diğer avatarların state'ini ayır; local prediction yalnız görsel yumuşatma olarak kullan.
8. Movement flood/cheat input için gateway rate limit ve server validation ekle.

## Testler

- Two-user same-region test.
- Move/stop/turn/teleport edge cases.
- Packet delay/loss simulation.
- Coordinate conversion.
- Android gerçek cihaz input latency.

## Kabul

- İki test avatarı aynı region'da birbirini görür ve hareketi makul akıcılıkta izler.
- Server state ile local state drift toparlanır.
- Disconnect sonrası avatar session temizliği doğrulanır.
- Faz raporu oluşturulur.
