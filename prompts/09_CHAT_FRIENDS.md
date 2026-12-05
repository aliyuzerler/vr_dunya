# FAZ 09 — Sohbet ve Arkadaşlık

## Hedef

Grid'in gerçekten desteklediği chat türlerini gateway üzerinden mobil uygulamaya sun.

## Görevler

1. LibreMetaverse/OpenSimulator test grid'de local chat, whisper/shout range, IM ve group chat desteğini tek tek doğrula.
2. Chat eventlerini normalize et: sender, recipient/channel, text, timestamp, messageId, region/session context.
3. Chat send komutunu gateway üzerinden uygula; istemcinin başka kullanıcının kimliğine bürünmesini engelle.
4. Mesaj geçmişini saklama gereksinimini belirle; privacy/retention tasarla. OpenSim IM ve app chat ayrımını açık tut.
5. Arkadaşlık durumunu önce OpenSim friends service üzerinden doğrula; eksikse app-level friends sistemi ayrı bounded context olsun ve sync davranışı belgelensin.
6. Block/mute/report için ilk arayüz ve backend sözleşmesini hazırla (tam moderasyon Faz 14).
7. Spam, flood, link abuse ve max message length kontrolleri ekle.

## UI

- World chat drawer.
- Direct message screen.
- Message delivery state.
- Online/offline friend list.
- Block/mute actions.

## Testler

- Two-user chat round trip.
- Permission/session isolation.
- Rate limit and spam.
- Offline/reconnect behavior.

## Kabul

- Gerçek grid üzerinde en az local chat round-trip çalışıyor.
- Desteklenmeyen chat özelliği UI'da varmış gibi gösterilmiyor.
- Faz raporu oluşturulur.
