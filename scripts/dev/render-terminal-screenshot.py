#!/usr/bin/env python3
"""Yakalanan gerçek gateway çıktısını terminal görünümlü PNG'ye dönüştürür.

Kaynak: scripts/dev/capture-gateway-output.sh → /tmp/gateway_terminal.txt
Çıktı: /home/z/my-project/download/gateway-api-ciktisi.png
"""
from PIL import Image, ImageDraw, ImageFont

SRC = "/tmp/gateway_terminal.txt"
OUT = "/home/z/my-project/download/gateway-api-ciktisi.png"

FONT_PATH = "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf"
FONT_SIZE = 15
LINE_H = 24
MARGIN = 24
CHARS_PER_LINE = 96

BG = (24, 26, 32)          # terminal arka planı
TITLE_BG = (44, 48, 58)
FG = (222, 226, 232)       # normal çıktı
GREEN = (140, 214, 140)    # komut satırı ($ ...)
GRAY = (150, 156, 166)     # yorum satırı (# ...)
CYAN = (120, 190, 220)     # başlık
GOLD = (230, 192, 120)     # WS olayı


def wrap(line: str, width: int = CHARS_PER_LINE):
    parts = []
    while len(line) > width:
        parts.append(line[:width])
        line = "    " + line[width:]
    parts.append(line)
    return parts


def main():
    with open(SRC, encoding="utf-8") as f:
        raw = [l.rstrip("\n") for l in f]

    # Satırları sar + renk seç
    lines = []
    for line in raw:
        if not line.strip():
            lines.append(("", FG))
            continue
        color = FG
        if line.lstrip().startswith("$ "):
            color = GREEN
        elif line.lstrip().startswith("#"):
            color = GRAY
        elif "İlk WS olayı" in line or '"type":"session.state"' in line:
            color = GOLD
        elif line.startswith("02:") or line.startswith("HTTP "):
            color = GRAY
        for chunk in wrap(line):
            lines.append((chunk, color))

    font = ImageFont.truetype(FONT_PATH, FONT_SIZE)
    title_font = ImageFont.truetype(FONT_PATH, FONT_SIZE)

    title = "OpenSimGateway — gerçek çalışma çıktısı (Faz 02 · .NET 10 · Development)"
    # Genişlik: EN UZUN SATIRIN gerçek piksel ölçümü (taşma olmasın)
    longest = max((font.getlength(text) for text, _ in lines), default=0)
    width = max(MARGIN * 2 + int(longest) + 8, MARGIN * 2 + int(font.getlength(title)) + 110)
    height = MARGIN * 2 + 40 + LINE_H * len(lines) + 26

    img = Image.new("RGB", (width, height), BG)
    d = ImageDraw.Draw(img)

    # Başlık çubuğu
    d.rounded_rectangle([0, 0, width, 40], radius=0, fill=TITLE_BG)
    for i, c in enumerate([(237, 106, 94), (245, 191, 79), (97, 197, 84)]):
        d.ellipse([14 + i * 26, 14, 26 + i * 26, 26], fill=c)
    d.text((100, 11), title, font=title_font, fill=CYAN)

    y = 56
    for text, color in lines:
        if text:
            d.text((MARGIN, y), text, font=font, fill=color)
        y += LINE_H

    img.save(OUT)
    print(f"yazıldı: {OUT} — {img.size}, {len(lines)} satır")


if __name__ == "__main__":
    main()
