#!/usr/bin/env python3
"""Faz 13 ekran önizlemeleri: Mağaza (katalog + bakiye + sandbox kredi) ve
Cüzdan (bakiye + işlem geçmişi). TASLAK ÖNİZLEME — cihaz ekran görüntüsü
değildir (etiket korunur)."""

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
h1 {{ font-size:22px; font-weight:700; margin-bottom:10px; }}
.card {{ background:{EL}; border-radius:12px; padding:12px; margin-bottom:10px; }}
.card.sel {{ background:{SEL}; }}
.balrow {{ display:flex; justify-content:space-between; align-items:center; }}
.bal {{ font-size:15px; font-weight:700; }}
.row {{ color:{SEC}; font-size:12px; margin-top:4px; }}
.chip {{ background:{SEL}; border-radius:10px; padding:8px 14px; font-size:12px;
  font-weight:700; display:inline-block; margin-top:8px; }}
.chip.teal {{ background:{TEAL}; color:#000; }}
.chip.amber {{ background:{AMBER}; color:#000; }}
.prodrow {{ display:flex; justify-content:space-between; gap:8px; }}
.pname {{ font-size:13.5px; font-weight:700; }}
.price {{ font-size:13.5px; font-weight:700; white-space:nowrap; }}
.owned {{ color:{TEAL}; font-size:12.5px; font-weight:700; margin-top:8px;
  display:inline-block; }}
.note {{ color:{SEC}; font-size:10.5px; margin-top:6px; }}
.bigbal {{ font-size:30px; font-weight:800; text-align:center; }}
.center {{ text-align:center; }}
.section {{ font-size:14px; font-weight:700; margin:10px 0 8px; }}
.txrow {{ display:flex; justify-content:space-between; align-items:center; }}
.errcode {{ color:{AMBER}; font-weight:700; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
"""

PRODUCTS = [
    ("Kozmik Saç", "Aksesuar · Baştan yaratılmış parlak saç modeli.", "120", False),
    ("Başlangıç Gözlüğü", "Aksesuar · Sade güneş gözlüğü.", "40", True),
    ("Neon Ceket", "Kozmetik · Gece mürekkebi dokulu ceket kombin parçası.", "240", False),
    ("Gece Yarısı Pelerini", "Kozmetik · Yıldız desenli akışkan pelerin.", "320", False),
    ("Dalga Pro", "Animasyon · Gelişmiş el sallama animasyonu yetkisi.", "60", False),
    ("Fener Masa", "Dekorasyon · Mekâna sıcak ışık veren masa feneri.", "90", False),
]

def product_cards():
    out = []
    for name, desc, price, owned in PRODUCTS:
        if owned:
            action = f'<span class="owned">Sahipsin</span>'
        else:
            action = '<span class="chip">Satın Al</span>'
        out.append(f"""  <div class="card">
    <div class="prodrow">
      <div><div class="pname">{name}</div><div class="row">{desc}</div></div>
      <div class="price">{price} APP</div>
    </div>
    {action}
  </div>""")
    return "\n".join(out)

STORE = f"""  <div class="card">
    <div class="balrow"><span class="row" style="margin:0;color:{SEC}">Bakiye</span>
      <span class="bal">320 APP</span></div>
    <span class="chip amber">SANDBOX kredi yükle (500)</span>
    <div class="note">Sandbox kredi — gerçek ödeme değildir (yalnız geliştirme).</div>
  </div>
{product_cards()}"""

ERROR_CARD = f"""  <div class="card sel">
    <div class="pname">Satın alma başarısız</div>
    <div class="row" style="color:#fff">Bakiye yetersiz <span class="errcode">(INSUFFICIENT_FUNDS)</span></div>
  </div>"""

WALLET = f"""  <div class="card sel center">
    <div class="row" style="margin:0;color:{SEC}">Bakiye</div>
    <div class="bigbal">760 APP</div>
  </div>
  <div class="section">İşlem Geçmişi</div>
  <div class="card"><div class="txrow">
    <div><div class="pname">Kredi Yükleme</div>
      <div class="row">2026-12-06 12:00:00Z</div></div>
    <div class="price" style="color:{TEAL}">+1000 APP</div>
  </div></div>
  <div class="card"><div class="txrow">
    <div><div class="pname">Satın Alma</div>
      <div class="row">2026-12-06 12:01:00Z</div></div>
    <div class="price">-240 APP</div>
  </div></div>
  <div class="card"><div class="txrow">
    <div><div class="pname">İade</div>
      <div class="row">2026-12-06 12:05:00Z</div></div>
    <div class="price" style="color:{TEAL}">+40 APP</div>
  </div></div>"""

def page(title: str, body: str) -> str:
    return f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title} (Faz 13)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:13</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>{title}</h1>
{body}
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 13)</div>
</body></html>"""

for name, title, body in (
    ("14-magaza", "Mağaza", STORE),
    ("15-magaza-hata", "Mağaza", STORE.replace('<span class="chip amber">SANDBOX kredi yükle (500)</span>',
                                                '<span class="chip amber">SANDBOX kredi yükle (500)</span>') + ERROR_CARD),
    ("16-cuzdan", "Cüzdan", WALLET),
):
    path = os.path.join(OUT, f"{name}.html")
    with open(path, "w") as f:
        f.write(page(title, body))
    print("yazıldı:", path)
