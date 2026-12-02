# -*- coding: utf-8 -*-
"""
Lazarus konsol ekranındaki sembol karoları (Scene09, SymbolDialPuzzle): açık gri, kenarı koyu çerçeveli,
hafif gölgeli kare karo üstünde kalın, elle çizilmiş gibi titrek siyah çizgi.

Çıktı: Assets/Textures/KonsolSemboller.png, yatay atlas, hücre sırası CELLS'te:
  0 boş karo, 1 Göz, 2 Spiral, 3 Üçgen, 4 Dalga
SymbolDialPuzzle.symbolCells kadran konumunu (0 Göz, 1 Spiral, 2 Üçgen, 3 Dalga) hücreye eşler; hücre
eklenir/sırası değişirse Inspector'daki atlasColumns ve symbolCells de güncellenmeli.

  python Tools/generate_console_symbols.py
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "KonsolSemboller.png")

S = 512                 # çizim hücresi (2x), çıktı 256
OUT_CELL = 256
TILE = (214, 214, 204)
TILE_EDGE = (40, 36, 30)
INK = (26, 24, 22)
STROKE = 30


def wobble_line(d, pts, width, seed):
    """Noktalar arasında hafif titreyen, uçları yuvarlak kalın çizgi (elle çizilmiş görünüm)."""
    rnd = random.Random(seed)
    dense = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 6))
        for i in range(n):
            t = i / n
            dense.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
    dense.append(pts[-1])
    phase, amp = rnd.uniform(0, 6), 2.2
    out = []
    for i, (x, y) in enumerate(dense):
        o = amp * math.sin(i * 0.17 + phase) + rnd.uniform(-0.6, 0.6)
        out.append((x + o, y + o * 0.6))
    for i, (x, y) in enumerate(out):
        w = width * (0.92 + 0.08 * math.sin(i * 0.05 + phase))   # kalem baskısı
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=INK)


def tile(img, ox):
    d = ImageDraw.Draw(img)
    m = 22
    # gölge, koyu çerçeve, açık yüz, üstte hafif ışık
    d.rectangle([ox + m + 10, m + 12, ox + S - m + 6, S - m + 10], fill=(70, 62, 52))
    d.rectangle([ox + m, m, ox + S - m, S - m], fill=TILE_EDGE)
    d.rectangle([ox + m + 14, m + 14, ox + S - m - 14, S - m - 14], fill=TILE)
    d.rectangle([ox + m + 14, m + 14, ox + S - m - 14, m + 30], fill=(228, 228, 220))
    d.rectangle([ox + m + 14, S - m - 30, ox + S - m - 14, S - m - 14], fill=(196, 196, 186))


def circle_pts(cx, cy, rx, ry, a0=0, a1=360, n=90):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def goz(d, ox):
    cx, cy = ox + S / 2, S / 2
    top = [(cx - 150 + 300 * i / 60, cy - 95 * math.sin(math.pi * i / 60)) for i in range(61)]
    bot = [(cx - 150 + 300 * i / 60, cy + 95 * math.sin(math.pi * i / 60)) for i in range(61)]
    wobble_line(d, top, STROKE, 1)
    wobble_line(d, bot, STROKE, 2)
    wobble_line(d, circle_pts(cx, cy, 48, 48), STROKE * 0.9, 3)
    d.ellipse([cx - 16, cy - 16, cx + 16, cy + 16], fill=INK)


def spiral(d, ox):
    cx, cy = ox + S / 2, S / 2 + 6
    pts = []
    turns = 2.6
    for i in range(240):
        t = i / 239
        a = -math.pi / 2 + t * turns * 2 * math.pi
        r = 18 + 130 * t
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    wobble_line(d, pts, STROKE, 4)


def ucgen(d, ox):
    cx, cy = ox + S / 2, S / 2 + 14
    a, b, c = (cx, cy - 135), (cx + 140, cy + 105), (cx - 140, cy + 105)
    wobble_line(d, [a, b, c, a, (a[0] + 6, a[1] + 10)], STROKE, 5)


def dalga(d, ox):
    cx, cy = ox + S / 2, S / 2
    pts = [(cx - 150 + 300 * i / 120, cy + 55 * math.sin(i / 120 * 2 * math.pi * 1.5 - 0.2)) for i in range(121)]
    wobble_line(d, pts, STROKE, 6)


CELLS = [None, goz, spiral, ucgen, dalga]


def main():
    img = Image.new("RGBA", (S * len(CELLS), S), (0, 0, 0, 0))
    for k, fn in enumerate(CELLS):
        ox = k * S
        tile(img, ox)
        if fn:
            fn(ImageDraw.Draw(img), ox)
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    img = img.resize((OUT_CELL * len(CELLS), OUT_CELL), Image.LANCZOS)
    img.save(OUT)
    print("yazildi:", os.path.relpath(OUT, ROOT), img.size)


if __name__ == "__main__":
    main()
