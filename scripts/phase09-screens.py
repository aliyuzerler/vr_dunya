#!/usr/bin/env python3
"""Faz 09 ekran önizlemeleri: Sohbet ekranı (yeni) + Arkadaşlar ekranı (canlı
liste + teklif akışı — Faz 05 boş halinin güncellenmişi). Gerçek strings/layout
ile mockup; CIHAZ EKRAN GÖRÜNTÜSÜ DEĞİLDİR — açık etiket korunur.
PNG'ler agent-browser ile çekilir (ayrı adım)."""

import os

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
h1 {{ font-size:22px; font-weight:700; margin-bottom:8px; }}
h2 {{ font-size:14px; font-weight:600; margin-bottom:6px; }}
.card {{ background:{EL}; border-radius:12px; padding:11px; margin-bottom:10px; }}
.badge {{ display:inline-flex; align-items:center; gap:6px; font-size:13px;
  font-weight:600; }}
.dot {{ width:8px; height:8px; border-radius:4px; display:inline-block; }}
.row {{ color:{SEC}; font-size:12px; margin:3px 0; }}
.row b {{ color:{TXT}; font-weight:600; }}
.msg {{ padding:5px 0; }}
.msg .from {{ font-size:13px; font-weight:700; }}
.msg .text {{ font-size:13px; color:{TXT}; }}
.msg.dim {{ opacity:0.65; }}
.listbox {{ background:{EL}; border-radius:12px; padding:11px; height:300px;
  margin-bottom:10px; overflow:hidden; }}
.chip {{ background:#2E3135; border-radius:10px; padding:6px 14px; font-size:12px;
  font-weight:700; text-align:center; display:inline-block; }}
.chip.active {{ background:{TEAL}; color:#04283A; }}
.input {{ border:1px solid {TEAL}; border-radius:10px; padding:10px 12px;
  color:{SEC}; font-size:13px; flex:1; min-height:42px; }}
.send {{ background:{TEAL}; color:#04283A; border-radius:10px; padding:12px 18px;
  font-size:13px; font-weight:700; text-align:center; min-width:80px; }}
.send.disabled {{ background:{EL}; color:{SEC}; }}
.frow {{ display:flex; align-items:center; justify-content:space-between;
  padding:6px 0; gap:8px; }}
.fname {{ font-size:13px; font-weight:700; }}
.fstatus {{ font-size:12px; color:{SEC}; }}
.online {{ color:{GREEN}; }}
.offline {{ color:{SEC}; }}
.smallchip {{ background:#2E3135; border-radius:8px; padding:5px 10px;
  font-size:11px; font-weight:700; display:inline-block; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
.link {{ color:{TEAL}; font-size:12px; font-weight:600; margin-top:8px; display:inline-block; }}
"""

# ── Sohbet ekranı ────────────────────────────────────────────────────────────
messages = """
<div class="msg"><div class="from">Dost Bir</div><div class="text">merhaba! bölgede yeni yerleşim yerini gördün mü?</div></div>
<div class="msg"><div class="from">InWorld Lab · nesne</div><div class="text">Hoş geldiniz! (nesne sohbeti — sönük gösterilir)</div></div>
<div class="msg dim"><div class="from">Gezgin İki · Fısıltı</div><div class="text">yanındayım, fısıldıyorum</div></div>
<div class="msg"><div class="from">Dost Bir</div><div class="text">simülasyon kenarına doğru yürüyelim</div></div>
<div class="msg"><div class="from">Dost Bir · Bağırma</div><div class="text">MERHABA BÖLGE!</div></div>
"""

chat = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Sohbet (Faz 09)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Sohbet</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{GREEN}"></span>
      <span style="color:{GREEN}">Bağlantı açık</span></div>
  </div>
  <div class="listbox">
    {messages}
  </div>
  <div style="display:flex;gap:8px;margin-bottom:8px">
    <span class="chip active">Normal</span><span class="chip">Fısıltı</span><span class="chip">Bağırma</span>
  </div>
  <div style="display:flex;gap:8px;align-items:flex-end">
    <div class="input">Mesaj yaz…</div>
    <div class="send">Gönder</div>
  </div>
  <span class="link">← Dünya ekranına dön</span>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 09)</div>
</body></html>"""

# ── Arkadaşlar ekranı (canlı — Faz 09) ───────────────────────────────────────
friends = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Arkadaşlar (Faz 09)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>Arkadaşlar</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{GREEN}"></span>
      <span style="color:{GREEN}">Bağlantı açık</span></div>
    <div class="row">Dost Bir arkadaşlık teklifini kabul etti.</div>
  </div>
  <div class="card">
    <h2>Liste</h2>
    <div class="frow">
      <div><div class="fname">Dost Bir</div><div class="fstatus online">çevrimiçi</div></div>
      <span class="smallchip">Arkadaşlığı bitir</span>
    </div>
    <div class="frow">
      <div><div class="fname">Gezgin İki</div><div class="fstatus offline">çevrimdışı</div></div>
      <span class="smallchip">Arkadaşlığı bitir</span>
    </div>
  </div>
  <div class="card">
    <h2>Gelen teklifler</h2>
    <div class="row"><b>Yeni Komşu</b> — arkadaş olalım mı?</div>
    <div style="display:flex;gap:8px;margin-top:6px">
      <span class="chip active">Kabul et</span><span class="chip">Reddet</span>
    </div>
  </div>
  <div class="card">
    <h2>Arkadaş ekle</h2>
    <div class="input" style="margin-bottom:8px">Avatar UUID</div>
    <div class="input" style="margin-bottom:8px">Mesaj (opsiyonel)</div>
    <span class="chip">Teklif gönder</span>
  </div>
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 09)</div>
</body></html>"""

for name, html in [("09-sohbet", chat), ("06-arkadaslar", friends)]:
    path = os.path.join(OUT, f"{name}.html")
    with open(path, "w") as f:
        f.write(html)
    print("yazıldı:", path)
