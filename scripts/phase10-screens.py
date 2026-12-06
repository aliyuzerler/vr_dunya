#!/usr/bin/env python3
"""Faz 10 ekran önizlemeleri: Envanter (klasör gezinme + lazy load) + Dolap
(uygulama-yönetimli GLB kombinler — OpenSim eşleşmesi yok etiketi). Gerçek
strings/theme ile mockup; CIHAZ EKRAN GÖRÜNTÜSÜ DEĞİLDİR — açık etiket korunur.
PNG'ler agent-browser ile çekilir (ayrı adım)."""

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

CSS = f"""
* {{ margin:0; padding:0; box-sizing:border-box; }}
body {{ width:390px; height:844px; background:{BG}; color:{TXT};
  font-family:-apple-system,'Segoe UI',Roboto,sans-serif; overflow:hidden;
  display:flex; flex-direction:column; position:relative; }}
.statusbar {{ display:flex; justify-content:space-between; padding:8px 18px 2px;
  font-size:12px; color:{SEC}; }}
.screen {{ flex:1; padding:12px 20px; overflow:hidden; }}
h1 {{ font-size:22px; font-weight:700; margin-bottom:8px; }}
h2 {{ font-size:14px; font-weight:600; margin-bottom:6px; }}
.card {{ background:{EL}; border-radius:12px; padding:11px; margin-bottom:10px; }}
.badge {{ display:inline-flex; align-items:center; gap:6px; font-size:13px;
  font-weight:600; }}
.dot {{ width:8px; height:8px; border-radius:4px; display:inline-block; }}
.row {{ color:{SEC}; font-size:12px; margin:3px 0; }}
.row b {{ color:{TXT}; font-weight:600; }}
.crumb {{ color:{TEAL}; font-size:12px; font-weight:600; margin-bottom:8px; }}
.crumb span {{ color:{TXT}; }}
.listbox {{ background:{EL}; border-radius:12px; padding:11px; margin-bottom:10px;
  overflow:hidden; }}
.frow {{ display:flex; align-items:center; justify-content:space-between;
  padding:6px 0; gap:8px; border-bottom:1px solid #2E3135; }}
.frow:last-child {{ border-bottom:none; }}
.fname {{ font-size:13px; font-weight:700; }}
.fstatus {{ font-size:12px; color:{SEC}; }}
.chip {{ background:#2E3135; border-radius:10px; padding:6px 14px; font-size:12px;
  font-weight:700; text-align:center; display:inline-block; }}
.input {{ border:1px solid {TEAL}; border-radius:10px; padding:10px 12px;
  color:{SEC}; font-size:13px; margin-bottom:8px; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
.note {{ color:{SEC}; font-size:11px; margin-top:6px; }}
"""

inventory = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Envanter (Faz 10)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Envanter</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{GREEN}"></span>
      <span style="color:{GREEN}">Bağlantı açık</span></div>
  </div>
  <div class="crumb">Ana Klasör <span>/ Kıyafetler</span></div>
  <div class="listbox">
    <div class="row">Kıyafetler · 4/6</div>
    <div class="frow">
      <div><div class="fname">📁 Üst Beden</div><div class="fstatus">3 öğe</div></div>
    </div>
    <div class="frow">
      <div><div class="fname">📁 Ayakkabılar</div><div class="fstatus">1 öğe</div></div>
    </div>
    <div class="frow">
      <div><div class="fname">Kızıl tişört</div><div class="fstatus">Texture · kopyalanabilir · devredilebilir</div></div>
    </div>
    <div class="frow">
      <div><div class="fname">Kot pantolon</div><div class="fstatus">Clothing · kopyalanabilir</div></div>
    </div>
    <div class="frow">
      <div><div class="fname">Başkasının şapkası</div><div class="fstatus">Object · kopyalanabilir · devredilebilir</div></div>
    </div>
    <span class="chip" style="margin-top:8px">Daha fazla</span>
  </div>
  <div class="note">Öğe varlıklarının (doku/model) indirilmesi sonraki fazlarda; "assetFetchable" bilgilendirmedir.</div>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 10)</div>
</body></html>"""

wardrobe = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Dolap (Faz 10)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Dolap (önizleme)</h1>
  <div class="card">
    <div class="row" style="color:{SEC}; font-size:12px">Bu dolap <b>UYGULAMA-TARAFINDAN YÖNETİLEN</b> GLB kombinleridir;
    <b>OpenSimulator envanteriyle EŞLEŞMEZ</b>. Tam avatar görünümü (wearables/baked textures) ayrı fazdır.</div>
  </div>
  <div class="listbox">
    <div class="frow">
      <div><div class="fname">Gündüz kıyafeti</div><div class="fstatus">https://cdn.example.com/outfit1.glb</div></div>
      <span class="chip">Kaldır</span>
    </div>
    <div class="frow">
      <div><div class="fname">Sahne provası</div><div class="fstatus">https://cdn.example.com/stage.glb</div></div>
      <span class="chip">Kaldır</span>
    </div>
  </div>
  <div class="card">
    <h2>Kombin ekle</h2>
    <div class="input">Kombin adı</div>
    <div class="input">GLB adresi (https://…)</div>
    <span class="chip">Ekle</span>
  </div>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 10)</div>
</body></html>"""

for name, html in [("10-envanter", inventory), ("11-dolap", wardrobe)]:
    path = os.path.join(OUT, f"{name}.html")
    with open(path, "w") as f:
        f.write(html)
    print("yazıldı:", path)
