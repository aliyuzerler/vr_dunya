#!/usr/bin/env python3
"""Faz 08 ekran önizlemesi: dünya ekranı mockup'ını hareket HUD'ı + self avatar
işareti + interpolasyon sayaçlarıyla günceller (gerçek strings/layout ile).
CIHAZ EKRAN GÖRÜNTÜSÜ DEĞİLDİR — açık etiket korunur. PNG agent-browser ile
çekilir (ayrı adım). Faz 07 scriptinin devamı niteliğinde; yalnız dünya ekranı."""

import os
import random

OUT = "/tmp/screens-html"
os.makedirs(OUT, exist_ok=True)

# Gerçek theme.ts dark değerleri
BG = "#000000"
EL = "#212225"
SEL = "#2E3135"
TXT = "#ffffff"
SEC = "#B0B4BA"
GREEN = "#22C55E"
TEAL = "#38BDF8"
AMBER = "#F59E0B"

CSS = f"""
* {{ margin:0; padding:0; box-sizing:border-box; }}
body {{ width:390px; height:844px; background:{BG}; color:{TXT};
  font-family:-apple-system,'Segoe UI',Roboto,sans-serif; overflow:hidden;
  display:flex; flex-direction:column; position:relative; }}
.statusbar {{ display:flex; justify-content:space-between; padding:8px 18px 2px;
  font-size:12px; color:{SEC}; }}
.screen {{ flex:1; padding:12px 20px; overflow:hidden; }}
h1 {{ font-size:22px; font-weight:700; margin-bottom:4px; }}
h2 {{ font-size:14px; font-weight:600; margin-bottom:5px; }}
.sub {{ color:{SEC}; font-size:13px; margin-bottom:10px; }}
.card {{ background:{EL}; border-radius:12px; padding:11px; margin-bottom:10px; }}
.row {{ color:{SEC}; font-size:12px; margin:3px 0; }}
.row b {{ color:{TXT}; font-weight:600; }}
.badge {{ display:inline-flex; align-items:center; gap:6px; font-size:13px;
  font-weight:600; margin-bottom:6px; }}
.dot {{ width:8px; height:8px; border-radius:4px; display:inline-block; }}
.btn {{ background:{EL}; border-radius:10px; padding:10px; text-align:center;
  font-size:13px; font-weight:600; margin-top:6px; }}
.btn.primary {{ background:{TEAL}; color:#04283A; }}
.pad {{ background:#2E3135; border-radius:10px; padding:7px 12px; font-size:12px;
  font-weight:700; text-align:center; min-width:78px; }}
.pad.active {{ background:{TEAL}; color:#04283A; }}
.padrow {{ display:flex; gap:8px; justify-content:center; margin-bottom:6px; flex-wrap:wrap; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
.map {{ width:86%; margin:0 auto; aspect-ratio:1; background:#E5E7EB; border-radius:8px;
  position:relative; overflow:hidden; min-height:112px }}
.mdot {{ position:absolute; width:6px; height:6px; border-radius:3px; }}
.selfdot {{ position:absolute; width:10px; height:10px; border-radius:5px;
  background:{TEAL}; border:2px solid #0C4A6E; }}
.selflabel {{ position:absolute; font-size:10px; color:#0C4A6E; font-weight:700; }}
.hint {{ color:{SEC}; font-size:11px; margin-bottom:8px; }}
"""

dots = []
random.seed(7)
for i in range(12):
    dots.append(f'<div class="mdot" style="left:{random.randint(6,90)}%;top:{random.randint(8,88)}%;background:{TEAL}"></div>')
for i in range(3):
    dots.append(f'<div class="mdot" style="left:{random.randint(15,75)}%;top:{random.randint(15,70)}%;background:{AMBER};width:7px;height:7px"></div>')

# Self avatar: merkezde cyan halkalı nokta + "sen" etiketi (Faz 08 agentId işareti)
minimap = f'<div class="map">{"".join(dots)}<div class="selfdot" style="left:50%;top:48%"></div><div class="selflabel" style="left:53%;top:42%">sen</div></div>'

html = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Dünya (Faz 08)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Dünya</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{GREEN}"></span>
      <span style="color:{GREEN}">Bağlantı açık</span></div>
    <div class="row">Oturum: <b>Active</b></div>
    <div class="row">Oturum: <b>9a4e1f2c-47b8-4a2d-8c11-3f0e5d6a7b88</b></div>
    <div class="row">Bölge: <b>Demo Bölgesi (örnek)</b> · Boyut: <b>256 × 256 m</b></div>
    <div class="row">Nesne: <b>12</b> · Avatar: <b>3</b> (biri <b>sen</b>)</div>
    <div class="row">Olay sayacı: <b>upsert 14, dup 2, eski 1, kaldırma 0, tahliye 0</b></div>
    <div class="row">Yumuşatma: <b>interpolasyon 120 ms · dead-reckoning ≤250 ms (örnek)</b></div>
  </div>
  <div class="card">
    <h2>Region haritası (2D, kuşbakışı)</h2>
    {minimap}
    <div style="display:flex;justify-content:space-between;color:{SEC};font-size:11px;margin-top:6px">
      <span>K = kuzey · D = doğu</span><span style="color:{TEAL}">● sen</span>
      <span style="color:{AMBER}">● avatar</span><span>● nesne</span></div>
  </div>
  <div class="card">
    <h2>Hareket</h2>
    <div class="hint">Yön düğmelerini basılı tutun; Koş/Uç aç-kapa çalışır.</div>
    <div class="padrow"><div class="pad active">▲ İleri</div></div>
    <div class="padrow"><div class="pad">◀ Sol</div><div class="pad">▼ Geri</div><div class="pad">▶ Sağ</div></div>
    <div class="padrow"><div class="pad">⤒ Yukarı</div><div class="pad">⤓ Aşağı</div></div>
    <div class="padrow"><div class="pad">Koş</div><div class="pad">Uç</div></div>
  </div>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 08)</div>
</body></html>"""

path = os.path.join(OUT, "08-dunya-hareket.html")
with open(path, "w") as f:
    f.write(html)
print("yazıldı:", path)
