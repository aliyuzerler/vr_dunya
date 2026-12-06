#!/usr/bin/env python3
"""Faz 12 ekran önizlemeleri: Dünya ekranı — teleport formu, loading curtain ve
hata kartı. TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (etiket korunur)."""

import os

OUT = "/tmp/screens-html"
os.makedirs(OUT, exist_ok=True)

BG = "#000000"
EL = "#212225"
SEL = "#2E3135"
TXT = "#ffffff"
SEC = "#B0B4BA"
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
.cardtitle {{ font-size:14px; font-weight:600; margin-bottom:6px; }}
.card.sel {{ background:{SEL}; }}
.row {{ color:{SEC}; font-size:12px; margin:3px 0; }}
.badge {{ display:flex; align-items:center; gap:6px; font-size:13px; font-weight:600; }}
.dot {{ width:8px; height:8px; border-radius:4px; display:inline-block; }}
.chip {{ background:{SEL}; border-radius:10px; padding:7px 14px; font-size:12px;
  font-weight:700; text-align:center; display:inline-block; }}
.formrow {{ display:flex; gap:8px; align-items:center; margin:8px 0; }}
.input {{ flex:1; border-radius:10px; border:1px solid #3A3D42;
  background:#17181B; color:#fff; padding:8px 10px; font-size:13px; }}
.hint {{ color:{SEC}; font-size:11.5px; }}
.curtain {{ background:{SEL}; border-radius:14px; padding:22px 16px;
  align-items:center; text-align:center; gap:8px; display:flex;
  flex-direction:column; }}
.curttitle {{ font-size:17px; font-weight:700; }}
.spinner {{ width:26px; height:26px; border-radius:13px; border:3px solid #555;
  border-top-color:{TEAL}; animation:spin 1s linear infinite; margin-bottom:2px; }}
@keyframes spin {{ to {{ transform:rotate(360deg); }} }}
.errcode {{ color:{AMBER}; font-weight:700; font-size:13px; }}
.btnrow {{ display:flex; flex-wrap:wrap; gap:8px; margin-top:10px; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
"""

CURTAIN = f"""  <div class="curtain">
    <div class="spinner"></div>
    <div class="curttitle">Işınlanıyor…</div>
    <div class="row">Hedef: KomsuBolge</div>
    <div class="row">Teleport tamamlanana kadar dünya yüklenecek; kısa bir perde göreceksin.</div>
  </div>"""

FORM = f"""  <div class="card">
    <div class="cardtitle">Işınlanma</div>
    <div class="formrow">
      <div class="input">KomsuBolge</div>
      <span class="chip">Işınlan</span>
    </div>
    <div class="hint">Konum opsiyonel (x/y/z boşsa region varsayılanı)</div>
  </div>"""

ERROR = f"""  <div class="card sel">
    <div class="cardtitle">Işınlanma başarısız</div>
    <div class="row" style="color:#fff; font-size:13px">
      Hedef region dolu <span class="errcode">(DESTINATION_FULL)</span>
    </div>
    <div class="btnrow">
      <span class="chip" style="background:{TEAL};color:#000">Yeniden dene</span>
      <span class="chip">Lobiye dön</span>
      <span class="chip">Tamam</span>
    </div>
  </div>"""

def page(body: str) -> str:
    return f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Dünya — Teleport (Faz 12)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:12</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Dünya</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:#22C55E"></span>
      <span style="color:#22C55E">Bağlantı açık</span>
      <span class="row" style="margin:0 0 0 8px">Oturum: Active · Region: TestDunya</span></div>
  </div>
{body}
  <div class="card">
    <div class="cardtitle">Etkileşim</div>
    <div class="row">Gesture'lar: Elle Salla · Dans Et · Ayağa Kalk</div>
  </div>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 12)</div>
</body></html>"""

for name, body in (("form", FORM), ("curtain", CURTAIN), ("error", ERROR)):
    path = os.path.join(OUT, f"13-teleport-{name}.html")
    with open(path, "w") as f:
        f.write(page(body))
    print("yazıldı:", path)
