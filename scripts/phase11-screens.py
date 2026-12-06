#!/usr/bin/env python3
"""Faz 11 ekran önizlemesi: Dünya ekranı Etkileşim paneli (yakındaki nesneler +
gesture'lar + script diyalog kartı). TASLAK ÖNİZLEME — cihaz ekran görüntüsü
değildir (etiket korunur). PNG agent-browser ile çekilir (ayrı adım)."""

import os

OUT = "/tmp/screens-html"
os.makedirs(OUT, exist_ok=True)

BG = "#000000"
EL = "#212225"
SEL = "#2E3135"
TXT = "#ffffff"
SEC = "#B0B4BA"
GREEN = "#22C55E"
TEAL = "#38BDF8"
AMBER = "#FBBF24"

CSS = f"""
* {{ margin:0; padding:0; box-sizing:border-box; }}
body {{ width:390px; height:844px; background:{BG}; color:{TXT};
  font-family:-apple-system,'Segoe UI',Roboto,sans-serif; overflow:hidden;
  display:flex; flex-direction:column; position:relative; }}
.statusbar {{ display:flex; justify-content:space-between; padding:8px 18px 2px;
  font-size:12px; color:{SEC}; }}
.screen {{ flex:1; padding:12px 20px; overflow:hidden; }}
h1 {{ font-size:22px; font-weight:700; margin-bottom:8px; }}
.card {{ background:{EL}; border-radius:12px; padding:11px; margin-bottom:10px; }}
.card.sel {{ background:{SEL}; }}
.cardtitle {{ font-size:14px; font-weight:600; margin-bottom:6px; }}
.badge {{ display:inline-flex; align-items:center; gap:6px; font-size:13px;
  font-weight:600; }}
.dot {{ width:8px; height:8px; border-radius:4px; display:inline-block; }}
.row {{ color:{SEC}; font-size:12px; margin:3px 0; }}
.row b {{ color:{TXT}; font-weight:600; }}
.objrow {{ display:flex; align-items:center; justify-content:space-between;
  gap:8px; padding:6px 0; border-bottom:1px solid #2E3135; }}
.objrow:last-of-type {{ border-bottom:none; }}
.objname {{ font-size:13px; font-weight:600; color:{TXT}; }}
.objmeta {{ font-size:11.5px; color:{SEC}; }}
.btns {{ display:flex; gap:6px; }}
.chip {{ background:#2E3135; border-radius:10px; padding:6px 12px; font-size:12px;
  font-weight:700; text-align:center; display:inline-block; }}
.gestures {{ display:flex; flex-wrap:wrap; gap:6px; margin-top:8px; }}
.status {{ color:{SEC}; font-size:11.5px; margin-top:8px; }}
.status .ok {{ color:{GREEN}; font-weight:700; }}
.status .rej {{ color:{AMBER}; font-weight:700; }}
.dlgmsg {{ font-size:13px; margin:6px 0; }}
.dlgplain {{ color:{SEC}; font-size:11px; margin:4px 0 8px 0; }}
.hud {{ display:flex; gap:8px; margin-bottom:10px; }}
.hudbox {{ flex:1; background:{EL}; border-radius:10px; padding:10px;
  text-align:center; font-size:12px; color:{SEC}; font-weight:600; }}
.hudbox b {{ display:block; font-size:16px; color:{TXT}; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
"""

html = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Dünya — Etkileşim (Faz 11)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Dünya</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{GREEN}"></span>
      <span style="color:{GREEN}">Bağlantı açık</span>
      <span class="row" style="margin:0 0 0 8px">Oturum: Active · Region: Deneme Adası</span></div>
  </div>
  <div class="hud">
    <div class="hudbox"><b>▲▼◀▶</b>Hareket HUD</div>
    <div class="hudbox"><b>◈</b>Bakış</div>
  </div>
  <div class="card">
    <div class="cardtitle">Etkileşim</div>
    <div class="row">Yakındaki nesneler (3D raycast yerine mesafe listesi):</div>
    <div class="objrow">
      <div><div class="objname">Nesne #777 · Ödeme terminali</div>
        <div class="objmeta">≈2.0 m</div></div>
      <div class="btns"><span class="chip">Dokun</span><span class="chip">Otur</span></div>
    </div>
    <div class="objrow">
      <div><div class="objname">Nesne #812</div>
        <div class="objmeta">≈5.4 m</div></div>
      <div class="btns"><span class="chip">Dokun</span><span class="chip">Otur</span></div>
    </div>
    <div class="row" style="margin-top:8px">Gesture'lar:</div>
    <div class="gestures">
      <span class="chip">Yere Otur</span><span class="chip">Ayağa Kalk</span>
      <span class="chip">Elle Salla</span><span class="chip">Dans Et</span>
      <span class="chip">Animasyonu Bitir</span>
    </div>
    <div class="status">touch:777 · <span class="ok">onaylandı</span></div>
    <div class="status">dance · <span class="rej">reddedildi (RATE_LIMITED)</span></div>
    <div class="status">Etkin animasyonlar: wave</div>
  </div>
  <div class="card sel">
    <div class="cardtitle">Nesne diyalogu · Ödeme terminali</div>
    <div class="dlgmsg">Toplam 25 L$ ödenecek, onaylıyor musun?</div>
    <div class="dlgplain">Mesaj düz metindir; bağlantılara dönüştürülmez.</div>
    <div class="btns"><span class="chip" style="background:{TEAL};color:#000">Evet</span>
      <span class="chip">İptal</span></div>
  </div>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 11)</div>
</body></html>"""

path = os.path.join(OUT, "12-etkilesim.html")
with open(path, "w") as f:
    f.write(html)
print("yazıldı:", path)
