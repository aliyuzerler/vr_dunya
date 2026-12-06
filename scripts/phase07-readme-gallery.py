#!/usr/bin/env python3
"""README_TR.md'ye Ekran Görüntüleri galerisi ekler (idempotent)."""

p = "/home/z/my-project/README_TR.md"
s = open(p).read()

if "## Ekran Görüntüleri" in s:
    print("galeri zaten var")
else:
    gallery = """
## Ekran Görüntüleri

> **Not:** Bunlar uygulamanın gerçek ekranlarının (gerçek tema, metin ve bileşen düzeniyle) hazırlanmış **taslak HTML önizlemeleridir** — cihaz/emülatör ekran görüntüsü DEĞİLDİR (sandbox'ta cihaz yok). Her görüntüde "TASLAK ÖNİZLEME" etiketi bulunur. Faz 08'de 3D sahne, cihaz çalışmalarıyla gerçek ekran görüntüleri gelir.

| Splash | Giriş | Lobi |
|---|---|---|
| ![Splash](screenshots/01-splash.png) | ![Giriş](screenshots/02-login.png) | ![Lobi](screenshots/03-lobi.png) |

| Dünya (canlı region + minimap) | Profil | Arkadaşlar |
|---|---|---|
| ![Dünya](screenshots/04-dunya.png) | ![Profil](screenshots/05-profil.png) | ![Arkadaşlar](screenshots/06-arkadaslar.png) |
"""
    # Ekleme noktası: "Sıradaki faz" bloğunun bittiği satırın sonrası
    anchor = "asset endpoint Faz 08"
    k = s.index(anchor)
    j = s.index("\n", s.index("\n", k) + 1)  # bloğun son satırının sonuna git
    s = s[:j] + "\n" + gallery.rstrip() + "\n" + s[j:].lstrip("\n")
    open(p, "w").write(s)
    print("galeri eklendi")
