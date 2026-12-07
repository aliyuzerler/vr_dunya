#!/usr/bin/env python3
"""Faz 14 ekran önizlemesi: Gizlilik ve Güvenlik (ayarlar + engellenenler +
şikâyet + hesap silme). TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir."""

import os

OUT = "/tmp/screens-html"
os.makedirs(OUT, exist_ok=True)

BG = "#000000"
EL = "#212225"
SEL = "#2E3135"
TXT = "#ffffff"
SEC = "#B0B4BA"
TEAL = "#38BDF8"
DANGER = "#F87171"

CSS = f"""
* {{ margin:0; padding:0; box-sizing:border-box; }}
body {{ width:390px; height:844px; background:{BG}; color:{TXT};
  font-family:-apple-system,'Segoe UI',Roboto,sans-serif; overflow:hidden;
  display:flex; flex-direction:column; position:relative; }}
.statusbar {{ display:flex; justify-content:space-between; padding:8px 18px 2px;
  font-size:12px; color:{SEC}; }}
.screen {{ flex:1; padding:12px 20px; overflow:hidden; }}
h1 {{ font-size:21px; font-weight:700; margin-bottom:10px; }}
.card {{ background:{EL}; border-radius:12px; padding:12px; margin-bottom:10px; }}
.card.sel {{ background:{SEL}; border-radius:8px; padding:8px 10px; margin:6px 0 0; }}
.section {{ font-size:13.5px; font-weight:700; margin:12px 0 6px; }}
.rowline {{ display:flex; justify-content:space-between; align-items:center;
  padding:6px 0; }}
.lbl {{ font-size:13.5px; }}
.sub {{ color:{SEC}; font-size:11px; margin-top:2px; }}
.row {{ color:{SEC}; font-size:12px; margin-top:4px; }}
.chip {{ background:{SEL}; border-radius:10px; padding:7px 12px; font-size:11.5px;
  font-weight:700; display:inline-block; margin-right:6px; margin-top:6px; }}
.chip.teal {{ background:{TEAL}; color:#000; }}
.chip.on {{ background:{TEAL}; color:#000; }}
.chip.danger {{ background:{DANGER}; color:#000; }}
.switch {{ width:44px; height:26px; border-radius:13px; background:{TEAL};
  position:relative; }}
.switch.off {{ background:{SEL}; }}
.knob {{ position:absolute; top:3px; right:3px; width:20px; height:20px;
  border-radius:10px; background:#fff; }}
.switch.off .knob {{ right:auto; left:3px; }}
.notecard {{ background:{SEL}; border-radius:10px; padding:10px; margin-bottom:10px;
  font-size:12.5px; font-weight:700; }}
.guide {{ color:{SEC}; font-size:10.5px; margin-top:4px; }}
input {{ background:{SEL}; border:1px solid #3A3E44; border-radius:8px; padding:9px 10px;
  color:#fff; font-size:12.5px; width:100%; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
"""

SETTINGS = f"""
<div class="notecard">Ayarlar kaydedildi.</div>
<div class="section">Gizlilik Ayarları</div>
<div class="card">
  <div class="rowline"><span class="lbl">Çevrimiçi durumum görünsün</span>
    <span class="switch"><span class="knob"></span></span></div>
  <div class="rowline"><span class="lbl">Bulunduğum bölge görünsün</span>
    <span class="switch off"><span class="knob"></span></span></div>
  <div class="sub">Kimler mesaj gönderebilsin</div>
  <div><span class="chip">Herkes</span><span class="chip on">Sadece arkadaşlar</span><span class="chip">Kimse</span></div>
  <div class="sub">Arkadaş listem görünsün</div>
  <div><span class="chip">Herkes</span><span class="chip on">Sadece arkadaşlar</span><span class="chip">Gizli</span></div>
  <div><span class="chip teal">Kaydet</span></div>
</div>
<div class="section">Engellenen Kullanıcılar</div>
<div class="card">
  <div class="rowline"><span class="lbl">22222222-2222…</span>
    <span class="chip">Kaldır</span></div>
  <div class="sub">Kullanıcı kimliğiyle engelle</div>
  <div class="card sel" style="margin:6px 0 0">33333333-3333-4333…</div>
  <div><span class="chip">Engelle</span></div>
  <div class="guide">Engellenen kullanıcının mesajları sana iletilmez; sana arkadaşlık teklifi gönderemez.</div>
</div>"""

REPORT = f"""
<div class="section">Şikâyet Gönder</div>
<div class="card">
  <div class="sub">Kullanıcı kimliği</div>
  <div class="card sel" style="margin:6px 0">22222222-2222-4222-8222-222222222222</div>
  <div class="sub">Gerekçe</div>
  <div><span class="chip on">Taciz</span><span class="chip">Spam</span><span class="chip">Uygunsuz içerik</span><span class="chip">Diğer</span></div>
  <div class="sub">Açıklama (isteğe bağlı)</div>
  <div class="card sel" style="margin:6px 0">Sohbette tekrar tekrar taciz edici mesajlar gönderiyor.</div>
  <div><span class="chip teal">Şikâyeti Gönder</span></div>
</div>
<div class="section">Şikâyetlerim</div>
<div class="card">
  <div class="rowline"><span class="lbl">Spam</span><span class="lbl" style="color:{TEAL}">İnceleniyor</span></div>
  <div class="row">2026-12-07 12:40:00Z</div>
</div>"""

ACCOUNT = f"""
<div class="section">Verilerim</div>
<div class="card">
  <div><span class="chip">Verilerimi indir (JSON)</span></div>
  <div class="guide">Gizlilik ayarların, engellerin, şikâyetlerin, cüzdan özetin.</div>
</div>
<div class="section">Hesabım</div>
<div class="card">
  <div><span class="chip danger">Hesabımı Sil (7 gün bekleme)</span></div>
  <div class="guide">Talep 7 gün sonra uygulanır; bu sürede vazgeçebilirsin. Ekonomi kayıtları yasal saklama nedeniyle kalır.</div>
</div>
<div class="card sel" style="text-align:center">Ayarlara Dön</div>"""

def page(title: str, body: str) -> str:
    return f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title} (Faz 14)</title><style>{CSS}</style></head>
<body>
<div class="statusbar"><span>21:14</span><span>▲ ⌾ ▮▮▮</span></div>
<div class="screen">
  <h1>{title}</h1>
{body}
</div>
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 14)</div>
</body></html>"""

for name, title, body in (
    ("17-gizlilik", "Gizlilik ve Güvenlik", SETTINGS),
    ("18-gizlilik-sikayet", "Gizlilik ve Güvenlik", REPORT),
    ("19-gizlilik-hesap", "Gizlilik ve Güvenlik", ACCOUNT),
):
    path = os.path.join(OUT, f"{name}.html")
    with open(path, "w") as f:
        f.write(page(title, body))
    print("yazıldı:", path)
