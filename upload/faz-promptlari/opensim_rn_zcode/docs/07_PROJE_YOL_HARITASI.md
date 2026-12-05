# Faz Yol Haritası

| Faz | İçerik | Ana teslimat |
|---|---|---|
| 00 | Repo/SDK/protokol doğrulaması | Teknik karar kaydı ve riskler |
| 01 | Monorepo ve kurallar | Çalışan iskelet, CI, contracts |
| 02 | Gateway iskeleti | API, auth temel yapısı, health |
| 03 | LibreMetaverse login | Gerçek OpenSim login/logout |
| 04 | WebSocket event bridge | Normalized events ve command contracts |
| 05 | React Native temel | Navigation, auth, connection state |
| 06 | 3D renderer spike | R3F Native vs Filament kararı |
| 07 | World scene | Region ve temel prim/mesh gösterimi |
| 08 | Avatar ve hareket | Placeholder avatar + movement |
| 09 | Chat ve friends | Mesajlaşma ve arkadaş akışları |
| 10 | Inventory / appearance | Kademeli envanter ve appearance |
| 11 | Interactions / animations | Nesne etkileşimi ve gesture |
| 12 | Regions / teleport | Region geçişi ve reconnect |
| 13 | Wallet / store | Ayrı güvenli sanal ekonomi |
| 14 | Moderation / privacy | Report, block, mute, retention |
| 15 | QA / optimize / release | Android/iOS release candidate |

Her faz ayrı prompt olarak çalıştırılır. Bir sonraki faza geçmeden önce önceki fazın raporu ve kabul koşulları incelenir.
