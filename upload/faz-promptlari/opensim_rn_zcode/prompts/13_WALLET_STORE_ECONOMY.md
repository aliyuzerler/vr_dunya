# FAZ 13 — Uygulama Cüzdanı, Sanal Mağaza ve Ürün Sahipliği

## Hedef

OpenSimulator'ın varsayılan para modülüne doğrudan bağımlı olmayan, güvenli uygulama içi sanal ekonomi temeli oluştur.

## Önemli

Bu fazda real-money cash-out, P2P nakit transferi, blockchain veya kripto varlık oluşturma. OpenSimulator para bakiyesini uygulama cüzdanı ile aynı kabul etme.

## Görevler

1. Wallet, transaction, product, order ve entitlement domain modelini tasarla.
2. PostgreSQL üzerinde immutable double-entry ledger uygula. Her debit/credit atomik transaction, idempotency key ve unique reference ile korunsun.
3. Fiyat, ürün sahipliği ve bakiye yalnız backend'de doğrulansın.
4. Catalog/store API ve React Native mağaza ekranları oluştur.
5. Ürün türleri: avatar cosmetic, accessory, animation entitlement, room decoration. İlk sürümde OpenSim grid'e asset upload otomatik yapma; ürün entitlement app-level veya kontrollü inventory mapping olsun.
6. Satın alma akışını provider adapter arkasında tut. Test/sandbox purchase ile gerçek ödeme ayrımını kesin yap.
7. Digital goods için Apple App Store / Google Play Billing güncel kurallarını bölge bazında kontrol et. Native billing ve server receipt verification gerekliliğini değerlendir.
8. Refund, duplicate receipt, cancelled purchase, chargeback ve product revoke senaryolarını ele al.
9. Kullanıcı pazaryeri/creator payout bu fazın dışında; sonraki ürün kararı olarak belgelenir.

## Testler

- Double spend / concurrent purchase.
- Idempotent transaction replay.
- Invalid receipt.
- Refund/revoke.
- Client tampering.

## Kabul

- Ledger tutarlı ve audit edilebilir.
- İstemci doğrudan bakiye artıramaz.
- Store purchase için gerçek provider test doğrulaması veya sandbox-only sınırlaması açık.
- Faz raporu oluşturulur.
