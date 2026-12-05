# FAZ 06 — 3D Renderer Teknik Spike ve Seçim

## Hedef

React Native içinde sürdürülebilir 3D render yolu seçmek. Bu fazı benchmark yapmadan geçme.

## Adaylar

- `@react-three/native` + Three.js.
- `react-native-filament`.

## Görevler

1. Her iki kütüphanenin güncel bakım durumu, lisansı, React Native/New Architecture uyumu, Expo prebuild gereksinimi, Android/iOS build koşullarını kontrol et.
2. Aynı test sahnesini iki renderer'da oluştur: kamera, ışık, 20 primitive, 2 GLB model, 1 rigged animated GLB (kütüphane destekliyorsa), texture, touch raycast/picking.
3. Android düşük/orta sınıf fiziksel cihazda ve iOS cihaz/simülatöründe build test et. Simülatör sonucu gerçek cihazın yerine geçmez.
4. FPS/frame time, startup, memory, asset load time, texture quality, touch interaction ve crash ölç.
5. `IWorldRenderer` arayüzü ve renderer bağımsız world entity modelini tasarla.
6. Seçim ADR'si oluştur. Bir aday çalışmazsa nedeni ve fallback planı yaz.

## Yasaklar

- Expo Go'da native module sorunsuz çalışır diye varsayma.
- Sadece emulator screenshot'ına bakarak performans kararı verme.
- Renderer API'sini bütün ekranlara sızdırma.

## Kabul

- İki adayın karşılaştırma tablosu ve build kanıtı.
- Nihai renderer kararı ve nedenleri.
- Renderer adapter arayüzü.
- Faz raporu oluşturulur.
