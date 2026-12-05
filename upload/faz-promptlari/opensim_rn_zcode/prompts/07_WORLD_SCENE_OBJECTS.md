# FAZ 07 — OpenSimulator Dünya Sahnesi ve Nesne Gösterimi

## Hedef

Test grid'den alınan region ve object update verilerini 3D sahnede göstermek.

## Görevler

1. `WorldEntity` domain modelini tanımla: id, localId, regionId, transform, shape, texture/material metadata, source timestamp.
2. Region info, region dimensions, terrain/basic floor ve spawn point göster.
3. `LibreMetaverse.Rendering.MeshFoundry` güncel paketini incele ve gerçek test verisi üzerinde prim/sculpt/mesh geometry üretimini doğrula. Paketin çıktısını RN renderer'a aktarmak için renderer-neutral mesh DTO veya GLB/glTF cache dönüşümü tasarla. Paket kendi başına glTF export ediyor varsayma; API doğrulaması yap.
4. İlk desteklenen primitive alt kümesini (box, sphere, cylinder gibi gerçekten map edilebilen türler) renderer'da oluştur.
5. Object update / remove olaylarını gateway event'lerinden al; duplicate/out-of-order event handling uygula.
6. Unsupported shape/sculpt/material için fallback geometri ve görünür debug label kullan.
7. Uzak nesne culling, LOD, asset cache, object pooling ve update batching ekle.
8. Mesh/texture asset indirmelerini güvenli Gateway asset endpoint'leri üzerinden yap; signed URL/permission/size limits uygula.
9. World coordinate system, axis, handedness, scale ve OpenSimulator coordinate conversion için testli adapter yaz.

## Testler

- Coordinate conversion unit test.
- Object upsert/remove mapping tests.
- Asset failure fallback.
- 100/500/1000 object benchmark scene (hedef cihaz limitleriyle).
- Gerçek grid sahnesi test.

## Kabul

- Gerçek test region'ın desteklenen nesne alt kümesi görüntüleniyor.
- Unsupported asset uygulamayı çökertmiyor.
- Render state OpenSim'den gelen normalize event ile güncelleniyor.
- Faz raporu oluşturulur.
