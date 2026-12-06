#!/usr/bin/env python3
"""Faz 07 ekran önizlemeleri: uygulamanın gerçek ekranlarını (gerçek
strings/theme değerleriyle) telefon çerçevesinde HTML mockup üretir.
CIHAZ EKRAN GÖRÜNTÜSÜ DEĞİLDİR — her ekranda açık etiket bulunur.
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

BASE_CSS = f"""
* {{ margin:0; padding:0; box-sizing:border-box; }}
body {{ width:390px; height:844px; background:{BG}; color:{TXT};
  font-family:-apple-system,'Segoe UI',Roboto,sans-serif; overflow:hidden;
  display:flex; flex-direction:column; }}
.statusbar {{ display:flex; justify-content:space-between; padding:10px 18px 4px;
  font-size:12px; color:{SEC}; }}
.screen {{ flex:1; padding:16px 20px; overflow:hidden; }}
h1 {{ font-size:26px; font-weight:700; margin-bottom:6px; }}
h2 {{ font-size:17px; font-weight:600; margin-bottom:10px; }}
.sub {{ color:{SEC}; font-size:13px; margin-bottom:16px; }}
.card {{ background:{EL}; border-radius:12px; padding:16px; margin-bottom:14px; }}
.card.selected {{ background:{SEL}; }}
.row {{ color:{SEC}; font-size:13px; margin:5px 0; }}
.row b {{ color:{TXT}; font-weight:600; }}
.badge {{ display:inline-flex; align-items:center; gap:6px; font-size:13px;
  font-weight:600; margin-bottom:8px; }}
.dot {{ width:8px; height:8px; border-radius:4px; display:inline-block; }}
.btn {{ background:{EL}; border-radius:10px; padding:13px; text-align:center;
  font-size:14px; font-weight:600; margin-top:8px; }}
.btn.primary {{ background:{TEAL}; color:#04283A; }}
.input {{ background:{EL}; border:1px solid {SEL}; border-radius:8px; padding:11px;
  margin-top:5px; color:{SEC}; font-size:14px; }}
.label {{ font-size:12px; font-weight:600; margin-top:12px; }}
.link {{ color:{TEAL}; font-size:14px; font-weight:600; margin-top:14px; }}
.notice {{ background:{SEL}; border-radius:12px; padding:12px 14px; font-size:12px;
  color:{SEC}; margin-bottom:14px; line-height:1.45; }}
.watermark {{ position:absolute; bottom:10px; left:50%; transform:translateX(-50%);
  background:{SEL}; color:{SEC}; font-size:10px; padding:4px 12px;
  border-radius:10px; white-space:nowrap; }}
body {{ position:relative; }}
.spin {{ width:26px; height:26px; border:3px solid {SEL}; border-top-color:{TEAL};
  border-radius:50%; animation:sp 1s linear infinite; margin:0 auto 14px; }}
@keyframes sp {{ to {{ transform:rotate(360deg); }} }}
.center {{ flex:1; display:flex; flex-direction:column; align-items:center;
  justify-content:center; text-align:center; padding:0 32px; }}
.logo {{ width:84px; height:84px; border-radius:24px; background:{TEAL};
  color:#04283A; font-size:34px; font-weight:800; display:flex; align-items:center;
  justify-content:center; margin-bottom:18px; }}
.empty {{ min-height:160px; display:flex; flex-direction:column; gap:8px;
  align-items:center; justify-content:center; text-align:center; }}
.links {{ display:flex; gap:16px; flex-wrap:wrap; margin-top:4px; }}
.quick {{ display:flex; gap:10px; margin-top:6px; }}
.quick .q {{ flex:1; background:{EL}; border-radius:10px; padding:12px 6px;
  font-size:11px; text-align:center; color:{TEAL}; font-weight:600; }}
"""


def page(name, title, body):
    html = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title}</title><style>{BASE_CSS}</style></head>
<body>
<div class="statusbar"><span>21:07</span><span>▲ ⌾ ▮▮▮</span></div>
{body}
<div class="watermark">TASLAK ÖNİZLEME — cihaz ekran görüntüsü değildir (Faz 07)</div>
</body></html>"""
    with open(os.path.join(OUT, name), "w") as f:
        f.write(html)
    print("yazıldı:", name)


# 1. SPLASH (index.tsx: app.name/tagline + splash.loading)
page("01-splash.html", "Splash", """
<div class="center">
  <div class="logo">OS</div>
  <h1 style="margin-bottom:8px">OpenSim Dünyası</h1>
  <div class="sub" style="margin-bottom:26px">Mobil sanal dünya istemcisi — geliştirme sürümü</div>
  <div class="spin"></div>
  <div class="sub">Yükleniyor…</div>
</div>""")

# 2. LOGIN (login.tsx gerçek akış)
page("02-login.html", "Giriş", """
<div class="screen">
  <h1>Giriş</h1>
  <div class="notice">Bu ekran gateway’in yalnızca geliştirme (Development) ortamında
    açık olan /dev/login ucunu kullanır — geliştirme amaçlı kimlik doğrulamasıdır.</div>
  <div class="label">Kullanıcı adı</div><div class="input">test_kullanici</div>
  <div class="label">Parola</div><div class="input">••••••••••</div>
  <div class="btn primary">Giriş yapılıyor…</div>
  <div class="link">← Geri dön</div>
</div>""")

# 3. HOME / LOBİ (home.tsx gerçek kartlar)
page("03-lobi.html", "Ana Ekran", """
<div class="screen">
  <h1>OpenSim Dünyası</h1>
  <div class="sub">Sosyal 3D dünya istemcisi — erken iskelet (Faz 05)</div>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{G}"></span>
      <span style="color:{G}">Bağlantı açık</span></div>
    <div class="row">Oturum durumu: <b>Active</b></div>
    <div class="row">Bölge: <b>Demo Bölgesi (örnek)</b></div>
    <div class="btn">Dünyaya gir →</div>
    <div class="btn">Bağlantıyı kes</div>
  </div>
  <div class="card">
    <h2 style="margin-bottom:6px">Önerilen mekânlar</h2>
    <div class="row">Mekân önerileri, etkinlikler ve sosyal akış ilerleyen fazlarda geliyor.</div>
  </div>
  <div class="card">
    <h2 style="margin-bottom:2px">Hızlı erişim</h2>
    <div class="quick"><div class="q">Profili aç</div>
      <div class="q">Arkadaşları aç</div><div class="q">Ayarları aç</div></div>
  </div>
</div>""".replace("{G}", GREEN))

# 4. WORLD (app/world.tsx Faz 07 canlı kartları + minimap)
dots = []
import random
random.seed(7)
for i in range(12):
    dots.append(f'<div class="mdot" style="left:{random.randint(6,90)}%;top:{random.randint(8,88)}%;background:{TEAL}"></div>')
for i in range(3):
    dots.append(f'<div class="mdot" style="left:{random.randint(15,75)}%;top:{random.randint(15,70)}%;background:{AMBER};width:7px;height:7px"></div>')
minimap = f'<div class="map">{"".join(dots)}</div>'

page("04-dunya.html", "Dünya", f"""
<div class="screen">
  <h1 style="font-size:22px">Dünya</h1>
  <div class="card">
    <div class="badge"><span class="dot" style="background:{GREEN}"></span>
      <span style="color:{GREEN}">Bağlantı açık</span></div>
    <div class="row">Oturum: <b>Active</b></div>
    <div class="row">Oturum: <b>9a4e1f2c-47b8-4a2d-8c11-3f0e5d6a7b88</b></div>
    <div class="row">Bölge: <b>Demo Bölgesi (örnek)</b></div>
    <div class="row">Boyut: <b>256 × 256 m</b></div>
    <div class="row">Nesne: <b>12</b> · Avatar: <b>3</b></div>
    <div class="row">Olay sayacı: <b>upsert 14, dup 2, eski 1, kaldırma 0, tahliye 0</b></div>
  </div>
  <div class="card">
    <h2 style="margin-bottom:8px">Region haritası (2D, kuşbakışı)</h2>
    {minimap}
    <div style="display:flex;justify-content:space-between;color:{SEC};font-size:11px;margin-top:6px">
      <span>K = kuzey · D = doğu</span><span style="color:{AMBER}">● avatar</span>
      <span style="color:{TEAL}">● nesne</span></div>
  </div>
  <div class="card" style="border:2px dashed {SEC}">
    <h2 style="margin-bottom:4px">3D dünya — yer tutucu (mock)</h2>
    <div class="row">Burada Faz 08 sonrası gerçek 3D sahne görünecek. Şu an canlı region
      verisi 2D minimap ve istatistiklerle gösterilir.</div>
  </div>
</div>
<style>.map {{ width:100%; aspect-ratio:1; background:#E5E7EB; border-radius:8px;
  position:relative; overflow:hidden; min-height:170px }}
.mdot {{ position:absolute; width:6px; height:6px; border-radius:3px; }}</style>""")

# 5. PROFILE (profile.tsx gerçek kartlar)
page("05-profil.html", "Profil", """
<div class="screen">
  <h1 style="font-size:22px">Profil</h1>
  <div class="card">
    <h2 style="margin-bottom:8px">Gateway oturumları</h2>
    <div class="row" style="color:#fff">● Active — 06.12.2026 21:03 <span style="color:#B0B4BA">(örnek)</span></div>
    <div class="row" style="color:#fff">○ Closed — 06.12.2026 20:41 <span style="color:#B0B4BA">(örnek)</span></div>
  </div>
  <div class="card">
    <h2 style="margin-bottom:4px">Avatar profili</h2>
    <div class="row">Avatar görünümü ve detayları ilerleyen fazlarda burada olacak.</div>
  </div>
</div>""")

# 6. FRIENDS (friends.tsx: bilinçli boş state — sahte liste üretilmez)
page("06-arkadaslar.html", "Arkadaşlar", """
<div class="screen">
  <h1 style="font-size:22px">Arkadaşlar</h1>
  <div class="card empty">
    <div style="font-size:14px;font-weight:600">Arkadaş listesi henüz yok.</div>
    <div class="row" style="text-align:center">Arkadaşlık akışları Faz 09’da geliyor:
      ekleme, kaldırma, çevrimiçi durumu.</div>
  </div>
</div>""")

print("TAMAM — 6 HTML mockup:", OUT)
