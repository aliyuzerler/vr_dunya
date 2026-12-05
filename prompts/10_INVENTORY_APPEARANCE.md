# FAZ 10 — Envanter ve Kademeli Avatar Görünümü

## Hedef

Grid envanterini okuyabilmek ve avatar görünümünü sınırlı ama test edilmiş kapsamda göstermek.

## Görevler

1. Inventory folder/item fetch API ve capabilities'i seçilen OpenSimulator sürümünde doğrula.
2. Inventory tree DTO'su oluştur; item UUID, asset UUID, type, permissions, parent folder ve ownership ayrımını koru.
3. Büyük envanterde pagination/lazy load ve cache uygula.
4. Asset permission ve erişim hatalarını ele al.
5. Avatar appearance protokolünü ayrı spike ile çözümle: wearables request/update, visual parameters, baked textures, upload/download ve diğer avatarlara dağıtım.
6. Appearance pipeline tam tamamlanamıyorsa wardrobe preview için uygulama tarafından yönetilen GLB kıyafet kombinlerini kullan; OpenSim inventory ile eşleşmediği açık olsun.
7. Asset cache encryption/privacy ihtiyacını incele; kullanıcı varlıklarını herkese açık CDN'e kopyalama.

## Testler

- Inventory folder traversal.
- Large inventory pagination.
- Permission denied / missing asset.
- Appearance compatibility test on real grid.

## Kabul

- Envanterin desteklenen alt kümesi görüntüleniyor.
- Tam avatar appearance için uyumluluk durumu belgelenmiş.
- Baked texture akışı çalışmıyorsa kullanıcıya sahte başarı gösterilmiyor.
- Faz raporu oluşturulur.
