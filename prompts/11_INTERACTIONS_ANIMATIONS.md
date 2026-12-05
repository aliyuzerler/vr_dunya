# FAZ 11 — Nesne Etkileşimleri, Animasyonlar ve Gesture

## Hedef

Mobil kullanıcının sahnedeki nesnelerle ve avatar animasyonlarıyla etkileşim kurması.

## Görevler

1. OpenSimulator object/prim click, sit target, touch event ve script dialog davranışlarını test grid'de destek matrisiyle doğrula.
2. 3D raycast ile seçilen object UUID/local ID'yi gateway interaction command'a dönüştür.
3. Server response gelmeden etkileşimi başarılı gösterme. Optimistic UI varsa geri alma davranışı ekle.
4. Animasyon asset/UUID akışını doğrula. İlk sürümde izinli GLB animation set kullan ve OpenSim animation state eşleşmesini ayrı adapter'da tut.
5. Sit/stand, wave, dance gibi örnek gesture'ları yalnız protokol/asset akışı doğrulandıysa bağla.
6. Script dialog ve object media gibi özellikleri izin, güvenlik ve URL validation ile ele al.
7. Kullanıcı input spam ve kötü amaçlı scripted object riskini azalt.

## Testler

- Object select/pick.
- Sit/stand interaction.
- Animation start/stop synchronization.
- Unsupported script interaction fallback.

## Kabul

- En az bir gerçek object interaction ve bir animasyon gerçek grid üzerinde doğrulanmış.
- Herhangi bir LSL/OSSL script mobilde keyfi native kod çalıştıramaz.
- Faz raporu oluşturulur.
