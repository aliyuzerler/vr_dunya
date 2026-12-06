# Faz 10 — Tamamlanma Raporu (PHASE-10)

## 1. Özet
- Faz: 10 — Envanter ve kademeli avatar görünümü (prompts/10_INVENTORY_APPEARANCE.md)
- Tarih: 2026-12-06
- Sonuç: **PASS** — grid envanteri OKUMA hattı uçtan uca canlı: REST snapshot (`GET /api/v1/sessions/{id}/inventory/folders[/{folderId}]`, kimlik doğrulamalı + sahiplik + sayfalama 1..100 + izin özeti + ownership ayrımı) + WS `inventory.changed` değişim sinyali (GERÇEK: ItemReceived/FolderUpdated) + istemci klasör gezinme ekranı (lazy load, breadcrumb, hata kodları açık etiketli). Sahte klasör/öğe ÜRETİLMEZ. Avatar appearance protokolü AYRI SPIKE ile çözümlendi (§5): LibreMetaverse AppearanceManager API yüzeyi probe'landı, uyumluluk matrisi yazıldı; MVP'de wardrobe preview uygulama-yönetimli GLB kombinlerle sınırlandı (OpenSim envanteriyle eşleşmediği ekran ve rapor düzeyinde açık).

## 2. Yapılanlar (görev eşlemesi — prompts/10)
1. **Inventory fetch API doğrulaması** — LibreMetaverse `InventoryManager` API yüzeyi reflection ile probe'landı (gerçek, uydurma yok): `FolderContentsAsync(folder, owner, fetchFolders, fetchItems, order, ct, followLinks)` caps hattı + `Store.TryGetValue` yerel meta ağacı + `ItemReceived`/`FolderUpdated` olayları. Üretimde bu hattın kendisi kullanılır; ikinci bir envanter protokolü yazılmadı (AGENTS §5).
2. **Inventory DTO** — `InventoryEntryData` (id, kind Folder|Item, name, parentId, ownerId, assetId, assetType, inventoryType, descendentCount, permissions, assetFetchable) + `InventoryPermissionsSummary` (CanCopy/CanModify/CanTransfer — `Permissions.OwnerMask` mask'larından). Ownership ayrımı: `assetFetchable` yalnız öğe sahibi oturum agent'ıysa true; `folder.ownedBySession` kütüphane klasörü ayrımı için. REST JSON sözleşmesi API.md'de; enum'lar string serileştirilir (`JsonStringEnumConverter` — kind="Folder"/"Item").
3. **Pagination/lazy load + cache** — servis kelepçesi: page ≥1, pageSize 1..100 (varsayılan 50); klasörönce-sıralama (ada göre, istemciyle tutarlı). İstemci klasör başına lazy load + "Daha fazla" sayfa birleştirme. Gateway cache: oturum+klasör anahtarlı TTL 45 sn; `ItemReceived`/`FolderUpdated` olayları tüm oturum cache'ini düşürür (`IInventoryCacheInvalidator` → bridge→adapter); oturum kapanışında temizlik.
4. **Permission/erişim hataları** — okuma izinleri rozet olarak sunulur (aksiyon bu fazda yok). Sözleşmeli hata kodları: `FOLDER_NOT_FOUND` (404), `INVENTORY_NOT_ACTIVE` (409), `INVENTORY_UNAVAILABLE` (502), `SESSION_NOT_FOUND` (404, sahiplik). Grid envanter servisi hata verirse sahte liste üretilmez; istemci kodları açık metinle gösterir.
5. **Appearance spike** — §5 (aşağıda): LMV `AppearanceManager` yüzeyi (RequestAgentWornAsync/GetWearables/AddToOutfit/ReplaceOutfitAsync/GetCurrentParamValues/ServerBakingRegion/RequestCachedBakes) + `AvatarAppearance` olayı (TextureProvider, COF sürümü) probe'landı; uyumluluk matrisi ve faz kararı.
6. **Wardrobe preview** — UYGULAMA-YÖNETİMLİ GLB kombinler (`wardrobe-store` + Dolap ekranı): isim + https URL ile yerel kombin, duplicate koruması, kaldırma; ekranın en üstünde "OpenSimulator envanteriyle EŞLEŞMEZ" etiketi (AGENTS §9).
7. **Asset cache gizlilik** — §6 (aşağıda): Faz 08 TTL disk cache'inin konum/sahiplik/içerik analizi; herkese açık CDN'e kopyalama YOK.

## 3. Testler
- **Gateway 116/116** (+15):
  - `InventoryServiceTests` (4): sayfalama kelepçesi + hasMore, klasörönce sıralama (tr kültür), ownership ayrımı (yabancı sahipli öğe assetFetchable değil, OwnerId korunur), durum geçişleri (NotFound/NotActive/Unavailable).
  - `InventoryBridgeTests` (5, sentetik arg — public ctor'lar; gerçeğin kanıtı değil): ItemCreated olayı + invalidator, FolderChanged (yalnız Success), başarısız güncelleme olay üretmez, UUID.Zero koruması, invalidator yoksa çökmez.
  - `InventoryApiTests` (6, WS-oturumlu REST entegrasyon; kaynak ETİKETLİ fake): 401, sahiplik 404 SESSION_NOT_FOUND, kök 200 (sayfa alanları + izin + ownership), FOLDER_NOT_FOUND, INVENTORY_NOT_ACTIVE 409, INVENTORY_UNAVAILABLE 502.
- **Mobil 207/207** (+23): inventory-store 8 (lazy load, sayfa birleştirme, breadcrumb, bayatlama — folderId/tümü, sinyal geçişi + bozuk payload yoksayımı, hata kodları, auth yok → istek yok, reset), envanter ekranı 5 (klasör/öğe satırları, klasöre girme + breadcrumb, Daha fazla, aktif oturum yok → açık uyarı + istek yok, hata etiketi), wardrobe-store 6 (ekleme, duplicate, geçersiz girdi reddi, kaldırma + bozuk UUID yoksayımı, doğrulayıcılar, reset), dolap ekranı 4 (disclaimer + boş durum, ekleme, geçersiz URL ipucu, kaldırma).
- **Kapılar:** mobil lint 0 problem / typecheck 0 hata / prettier temiz; sözleşme 65/65 (şema değişikliği yok — inventory.changed v1 Faz 04'ten hazırdı ve Faz 10'da GERÇEK üretim kazandı); gateway Release build temiz.

## 4. Değişen dosyalar
- **Gateway:** `Application/Inventory/InventoryPorts.cs` + `InventoryService.cs` (yeni), `OpenSimAdapter/LibreMetaverseInventorySource.cs` (yeni; adapter partial), `LibreMetaverseSessionAdapter.cs` (partial + interface listesi + kapanış cache temizliği), `LibreMetaverseEventBridge.cs` (ItemReceived/FolderUpdated abonelikleri + işleyiciler + ctor invalidator), `WorldEvent.cs` (InventoryChanged fabrikası), `Api/Endpoints/InventoryEndpoints.cs` (yeni), `Program.cs` (DI + MapInventoryEndpoints + JsonStringEnumConverter), `tests/gateway/{InventoryServiceTests,InventoryBridgeTests,InventoryApiTests,GatewayTestAppFactory}.cs`.
- **Mobile:** `services/api/gateway-client.ts` (getInventoryFolder + 4 DTO), `state/inventory-store.ts` + `state/wardrobe-store.ts` (yeni), `app/inventory.tsx` + `app/wardrobe.tsx` (yeni), `state/connection-store.ts` (sinyal dağıtımı + reset), `app/_layout.tsx` + `app/home.tsx` + `app/world.tsx` (bağlantılar), `strings.ts` (+27 anahtar), testler: `inventory-store.test.ts`, `wardrobe-store.test.ts`, `inventory.test.tsx`, `wardrobe.test.tsx` (yeni).
- **Docs:** bu rapor, `docs/contracts/API.md` (envanter ucu), `docs/contracts/WEBSOCKET.md` (inventory.changed GERÇEK), README_TR.md.

## 5. Avatar appearance uyumluluk matrisi (SPIKE — prompts/10 §5)

Kaynak: LibreMetaverse (paket: 2.7.x; API yüzeyi reflection ile 2026-12-06'da doğrulandı — uydurma API yok). OpenSimulator'da appearance, COF (Current Outfit Folder) + wearable'lara bağlı baked texture üretimiyle çalışır; LL viewer akışının bu alt kümesi bu fazda UYGULANMADI (AGENTS §2.7: MVP yerel GLB avatar + agent transform; tam wearables ayrı faz).

| Yetenek | LMV API yüzeyi | Durum | Not |
|---|---|---|---|
| Giyilen wearable'ları sorgulama | `AppearanceManager.RequestAgentWornAsync`, `GetWearables`, `GetWearablesByType`, `IsItemWorn` | `not-tested` | API var; gerçek OpenSim grid'inde iki hesaplı doğrulama gerekli (env-gated). |
| Giyme/çıkarma/kombin değiştirme | `AddToOutfit`, `RemoveFromOutfit`, `ReplaceOutfitAsync` | `not-tested` | Sözleşme komutu (avatar.wear vb.) bu fazda eklenmedi — faz 11+ (interactions) ile değerlendirilir. |
| Visual parameters | `GetCurrentParamValues`, `RandomizeAppearance`, `ApplyArchetype` | `not-tested` | OpenSim baking parametre setinin SL ile aynı alt kümesi olup olmadığı grid doğrulaması ister. |
| Baked texture isteme (kendi) | `RequestSetAppearance`, `ServerBakingRegion`, `RequestCachedBakes` | `not-tested` | Sunucu baking'i OpenSim sürümüne göre değişken — doğrulama şart. |
| Diğer avatarların görünümü (dağıtım) | `AvatarManager.AvatarAppearance` olayı (`TextureProvider`, `LastUpdateReceivedCOFVersion`) | `partial` (olay hattı var) | Olay argümanları doku sağlayıcıyı verir; baked olmayan/eksik dokular için fallback davranış (sonraki faz) gerekir. |
| MVP görünümü | Yerel GLB avatar + `session.state.agentId` + transform interpolasyonu (Faz 08) | `supported` | Bu fazın viewer'ı değişmedi; baked texture akışı olmadan diğer avatarlar varsayılan GLB temsil edilir. |

**Karar (prompts/10 §6 uyğun):** Baked texture akışı bu fazda tamamlanamadı → wardrobe preview uygulama-yönetimli GLB kombinlerle sınırlı; OpenSim inventory eşleşmesi YOK (ekran etiketi + bu rapor). Kullanıcıya sahte "giyinme başarısı" gösterilmez: dolap kombinleri yalnız yerel kayıttır ve 3D sahneye bu fazda uygulanmaz.

## 6. Asset cache gizlilik analizi (prompts/10 §7)
- Faz 08 GLB disk cache'i: TTL'li, imzalı URL'e bağlı assetId başına tek dosya; süreç kullanıcı veri dizininde yazılır; **herkese açık CDN'e kopyalama yoktur** (dosya yalnız gateway makinesinde).
- İçerik: yalnız region-prim'lerden üretilen GLB (model/gltf-binary); kullanıcı envanter öğe içerikleri (doku/script) bu hatta GİRMEZ (envanter item asset indirme bu fazda yok — §4).
- İmza kapsamı assetId+sessionId+exp; kimliği olmayan istek cache'e erişemez. Şifreleme: disk erişimi zaten gateway süreç sahibine ait olduğundan MVP'de gerek görülmedi; çok kiracılı deployment'ta (Faz 15+ öncesi) disk-anahtarlı şifreleme yeniden değerlendirilir. Retention: TTL dosyası süre sonunda atılır (Faz 08 davranışı korunur).

## 7. Bilinen sorunlar / açık maddeler (Faz 11'e)
1. **Gerçek grid'de envanter senaryosu env-gated:** login sonrası kök klasör + alt klasör gezinme + ItemReceived sinyali gerçek OpenSimulator'da doğrulanmalı (TEST_GRID_* altyapısı Faz 03'ten hazır; sandbox'ta canlı grid yok). Adapter, meta için Store yerel ağacını kullanır: üst klasörü hiç açılmamış bir klasöre doğrudan GET → `FOLDER_NOT_FOUND` (aşağıdan yukarıya gezinme akışı bunu yaşamaz; API.md notlandı).
2. **Envanter YAZMA yok:** klasör/öğe oluşturma, taşıma, silme (LMV CreateFolder/MoveFolder/RemoveFolderAsync API'leri mevcut) bu fazın kapsamı değildir — okuma + değişim sinyali; yazma faz 11+ (interactions ile birlikte) değerlendirilir.
3. **Öğe asset indirme yok:** `assetFetchable` bilgilendirmedir; envanter item asset'leri (doku vb.) için ayrı caps hattı (FetchItem/asset cap) sonraki fazlarda.
4. **Bayatlama UX:** inventory.changed sinyali klasörü "stale" işaretler; ekran otomatik refetch yerine ipucu gösterir (çakışan yüklemeleri önlemek için). Otomatik debounce'lu refetch faz 11+.
5. **Wardrobe ↔ 3D sahne:** kombinler yerel kayıttır; renderer kararı (Faz 06 runbook) kapanmadan 3D uygulamama yapılmaz.

## 8. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** — Faz 11 (Etkileşimler ve animasyonlar) için: avatar.transform hattı + interpolasyon (Faz 08), komut allowlist altyapısı (Faz 04/09/10) ve interaction hedeflerinin envanter/object kaynakları (bu faz) hazır.
