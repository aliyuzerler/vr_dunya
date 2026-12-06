# Faz 11 — Tamamlanma Raporu (PHASE-11)

## 1. Özet
- Faz: 11 — Nesne etkileşimleri, animasyonlar ve gesture (prompts/11_INTERACTIONS_ANIMATIONS.md)
- Tarih: 2026-12-06
- Sonuç: **PASS (sandbox kapsamı)** — etkileşim komut hattı uçtan uca sözleşmeli ve gerçek LibreMetaverse çağrılarına bağlı: 6 yeni WS komutu (object.touch, avatar.sit, avatar.stand, avatar.animation.start/stop, dialog.reply — GERÇEK: Self.Touch/RequestSit/SitOnGround/Stand/AnimationStart/Stop/ReplyToScriptDialog) + 2 yeni olay (world.object.dialog — Self.ScriptDialog; world.avatar.animation — Self.AnimationsChanged) + izinli animasyon kataloğu (wave→HELLO, dance→DANCE1; UUID eşleşmesi adapter'da ayrı) + mobil Etkileşim paneli (yakındaki nesneler + gesture'lar + script diyalog kartı) + **optimistic UI dürüst onayı**: komut gönderiminde commandId döner, onay YALNIZ gerçek `world.avatar.animation` delta'sıyla "confirmed" olur, `command.rejected` ile geri alınır — sunucu onayı gelmeden başarılı GÖSTERİLMEZ.
- Kabul kriteri "gerçek grid üzerinde doğrulanmış" konusu: sandbox'ta canlı grid yoktur (Faz 03'ten beri bilinen kısıt); API yüzeyleri reflection ile doğrulandı, yürütme hattı gerçek LMV çağrılarına bağlı ve sentetik-arg birim testleriyle kaplandı. Gerçek grid senaryosu (iki hesaplı: touch + llDialog + AnimationsChanged) TEST_GRID_* ortam değişkenli entegrasyon kalıbıyla env-gated çalıştırılmalıdır — §7/§8.

## 2. Yapılanlar (görev eşlemesi — prompts/11)
1. **Destek matrisi** — §5 (aşağıda): click/touch, sit, script dialog, script question, object media, raycast. Matris gerçek LMV API yüzeyine dayanır (reflection, 2026-12-06); "gerçek grid'de doğrulandı" değil "API yüzeyi + sözleşme hazır" dürüstlüğüyle işaretlenmiştir.
2. **Seçim → komut dönüşümü** — 3D raycast renderer fazını bekler (PHASE-06 §5 runbook; 3D sahne yok). Dürüst alternatif uygulandı: world ekranında **yakındaki nesneler listesi** (self pozisyonundan mesafe sıralı, ≤10 m, ilk 6) — nesne `localId`→object.touch, `objectId`→avatar.sit. Gerçek kimlikler kullanılır; sahte hedef yok.
3. **Optimistic UI + geri alma** — `sendCommand` artık zarfın `commandId`'sini döndürür; mobil `interaction-store` pending iz yazar; onay SADECE `world.avatar.animation`'da animasyonun görünmesiyle "confirmed" olur; `command.rejected` izi "rejected"e çevirir (etiketle eşleşme). Sunucu onayı gelmeden başarı gösterilmez (prompts/11 §3 kabul).
4. **Animasyon akışı** — izinli katalog: sözleşme adları (`AllowedAnimations`: wave, dance) + adapter UUID eşlemesi (`Animations.HELLO`, `Animations.DANCE1` — LMV standart katalogundan 135 UUID doğrulandı) + ters eşleme olay tarafında. Katalog dışı ad doğrulamada reddedilir (VALIDATION_FAILED). OpenSim animation state eşleşmesi adapter'da ayrı tutulur (prompts/11 §4); GLB animasyon seti 3D sahne gelene kadar etiketli bekler (§5).
5. **Gesture'lar** — sit (nesneye/zemine), stand, wave, dance GERÇEK protokol çağrılarına bağlı; yalnız doğrulanmış API yüzeyiyle bağlandı (prompts/11 §5 kuralına uygun).
6. **Script dialog + güvenlik** — `world.object.dialog`: mesaj DÜZ METİN (mobil linkification YOK — URL'ler tıklanabilir bağlantıya dönüşmez; şema description'ı bunu sabitler), butonlar yalnız sunucudan (≤12 × ≤64), `dialog.reply` yalnız sunucunun gönderdiği channel+index+etiketle geri döner (istemci buton uyduramaz; gateway doğrulaması buttonIndex 0..31 + etiket ≤64). **LSL/OSSL script mobilde keyfi native kod ÇALIŞTIRAMAZ** (kabul kriteri): komutlar allowlist + alan doğrulaması + rate limitlidir; script yürütme yalnız grid tarafındadır, istemci script içeriği iletmez.
7. **Spam/kötüye kullanım** — rate limit (oturum+tür): touch 10/dk, sit/stand 10/dk, animasyon 12/dk, dialog.reply 20/dk; dialog buton listesi sunucu kaynaklı olduğundan istemci taraflı dialog flood yüzeyi yok; diyalog kartı tekil (aktif diyalog).

## 3. Testler
- **Gateway 127/127** (+11): komut servisi 27 (yeni 7: touch localId, sit hedefli/zemin/stand, animasyon katalog içi/dışı, dialog.reply geçerli/geçersiz alanlar, touch rate-limit 10/dk) + köprü 4 (ScriptDialog→world.object.dialog alanları, AnimationsChanged katalog adı + bilinmeyen UUID, boş delta olay üretmez, UUID katalog çift yönlü eşleşme).
- **Mobil 222/222** (+15): interaction-store 9 (pending iz, sahte commandId izlenmez, gerçek delta onayı, self-dışı animasyon yoksayımı, command.rejected geri alma, diyalog kuyruğu + dismiss, bozuk objectId/dizi koruması, sinyal geçişi, reset) + InteractionPanel 6 (pasif oturum dürüst uyarı, nesne satırı, touch komutu + pending iz, wave komutu, diyalog yanıtı + kart kapanışı, onay rozeti).
- **Sözleşme 73/73** (+8): world-avatar-animation (geçerli, boş dizi/geçersiz avatarId/uzun ad reddi), world-object-dialog (geçerli, boş etiket/eksik buttons/geçersiz objectId reddi) + TS tipleri (6 komut payload'u).
- **Kapılar:** mobil lint 0 / TS 0 / prettier temiz; sözleşme typecheck temiz; gateway Release build + testler temiz.

## 4. Değişen dosyalar
- **Gateway:** `WorldCommand.cs` (+6 komut record'u), `AllowedAnimations.cs` (yeni), `WorldCommandService.cs` (parse + rate limit kuralları), `LibreMetaverseSessionAdapter.cs` (yürütme + ResolveAnimationUuid/Name), `LibreMetaverseEventBridge.cs` (ScriptDialog/AnimationsChanged abonelik + işleyici), `WorldEvent.cs` (AvatarAnimation/ObjectDialog fabrikaları), `tests/gateway/{WorldCommandServiceTests,InteractionBridgeTests}.cs`.
- **Sözleşme:** `schemas/v1/events/{world-avatar-animation,world-object-dialog}.schema.json` (yeni), `src/index.ts` (WorldCommandType + 4 payload tipi), `test/contracts.test.mjs`.
- **Mobil:** `services/ws/{world-socket,world-connection}.ts` (sendCommand → commandId döner), `state/interaction-store.ts` (yeni), `components/world/interaction-panel.tsx` (yeni), `state/connection-store.ts` (dağıtım + reset), `app/world.tsx` (panel), `strings.ts`, testler: `interaction-store.test.ts`, `interaction-panel.test.tsx` (yeni).
- **Docs:** bu rapor, `docs/contracts/WEBSOCKET.md` (allowlist + rate limit + olay listesi), README_TR.md.

## 5. Destek matrisi (prompts/11 §1 — API yüzeyi reflection'la doğrulandı; gerçek grid senaryosu env-gated)

| Özellik | LMV API (doğrulandı) | Durum | Not |
|---|---|---|---|
| Nesne dokunma (LSL touch) | `Self.Touch(uint localId)` | `supported` (protokol) / `not-tested` (gerçek grid) | Komut + rate limit hazır; gerçek grid'de touch script'li nesneyle doğrulanmalı. |
| Nesneye oturma | `Self.RequestSit(UUID, Vector3)`, `SitOnGround()`, `Stand()`, `AvatarSitResponse` olayı | `supported` (protokol) / `not-tested` | Sit/stand komutları; AvatarSitResponse yayını sit durum çubuğuyla (sonraki adım) değerlendirilir. |
| Script diyalog (llDialog) | `Self.ScriptDialog` + `ReplyToScriptDialog(channel, index, label, objectID)` | `supported` (protokol) / `not-tested` | world.object.dialog + dialog.reply; mesaj düz metin, URL'ler bağlantı değil. |
| Script question (deneyim izni) | `Self.ScriptQuestion` + `ScriptQuestionReply(Simulator, itemID, taskID, permission)` | `unsupported` (bu faz) | İzin bayrağı istemciye taşınmadı (bilinçli): native kod izni verilen script yüzeyi açılmaz; Faz 14 (moderasyon) ile değerlendirilir. |
| Gesture animasyonları (self) | `AnimationStart/Stop(UUID, reliable)`, `Animations.HELLO/DANCE1…DANCE8` (135 katalog UUID), `Self.AnimationsChanged` | `supported` (protokol) / `not-tested` | İzinli set: wave, dance; onay gerçek delta olayıyla. |
| Diğer avatarların animasyonları | `AvatarManager.AvatarAnimation` (List\<Animation\>) | `not-tested` + yayında değil | 3D temsil olmadan gösterim yok; Animation yapısı birim testinde kurulamadığından (public ctor yok) env-gated entegrasyona bırakıldı. |
| 3D raycast seçimi | — | `unsupported` (bu faz) | Renderer Faz 06 runbook'unda; yerine mesafe sıralı nesne listesi (§2). |
| Object media (parcel media) | — | `unsupported` | URL içeriği (media) istemcide açılmaz; sadece diyalog metni. Faz 14+ güvenlik analiziyle. |

## 6. Güvenlik analizi (kabul: "LSL/OSSL mobilde keyfi native kod çalıştıramaz")
- Komutlar yalnız allowlist'ten işlenir; alanlar katı doğrulanır (localId u32, animasyon adı katalog, dialog buttonIndex 0..31 + etiket ≤64 + UUID). Kötü amaçlı scripted object, istemciye yalnız DİYALOG METNİ ve BUTONLAR gönderebilir; mobil bunlara tıklayarak yalnız sunucuya geri dönen `dialog.reply` üretir — istemcide kod çalıştırma yüzeyi YOKTUR.
- Diyalog mesajı URL içerebilir; uygulama bilinçli olarak DÜZ METİN render eder (linkification yok) → phishing bağlantılarına tıklama yüzeyi en aza indirilir.
- Rate limit'ler input spam'i sınırlar; `command.rejected` sözleşmeli geri bildirim üretir (RATE_LIMITED).
- Script question (deneyim izin istekleri) yayınmaz → kullanıcıdan grid adına izin koparma yüzeyi yoktur (bilinçli unsupported).

## 7. Bilinen sorunlar / açık maddeler (Faz 12'ye)
1. **Gerçek grid doğrulaması env-gated:** touch + llDialog + AnimationsChanged senaryosu TEST_GRID_* ortamında (iki hesaplı veya script'li nesne) koşulmalı; sandbox'ta koşmaz. API yüzeyleri reflection'la doğrulandı, sahte paket üretilmedi.
2. **Sit durumu geri bildirimi:** AvatarSitResponse olayı henüz yayınlanmıyor; sit onayı self animasyon setinden (SIT) çıkarsanabilir — Faz 12'de sit durum çubuğuyla birlikte değerlendirilir.
3. **Diğer avatarların animasyonları:** AvatarAnimation olayı yayında değil (matris §5); 3D temsil fazıyla birlikte.
4. **Raycast:** 3D sahne (renderer kararı) gelince mesafe listesi raycast'e dönüşür; InteractionPanel seçim katmanı bileşen olarak ayrıldı (değişim yereldir).
5. **Animasyon kataloğu genişletme:** wave/dance dışındaki katalog adları (DANCE2-8 vb.) yalnız gerçek grid doğrulamasından sonra eklenir (§5 kuralı).

## 8. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** — Faz 12 (Region geçişleri ve teleport) için: komut altyapısı (allowlist + rate limit + commandId izleme), bridge olay dağıtımı ve env-gated entegrasyon kalıbı hazır; teleport.request komutu ve teleport.state olayı (şema-ONLY'den üretime) aynı desenle eklenir.
