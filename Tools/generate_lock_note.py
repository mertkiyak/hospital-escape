"""Scene07 kitap bulmacasının ödülü Not_Lazarus için kurşun kalem asma kilit çizimi.

Çıktı: Assets/Textures/NotKilit.png (600 x 840, kâğıt rengi arka plan, 0.15 x 0.21 m'lik notun tamamı).
Çizim Scene05 alet dolabının kilidini gösterir: U halka, pirinç gövde, yan yana dört şifre çarkı.
Yazı yok; kod ("1368") Unity'de 3D TMP olarak çizimin altına yazılır.
Kullanım: python Tools/generate_lock_note.py
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "NotKilit.png")
W, H = 600, 840
PAPER = (219, 209, 173)
PENCIL = (58, 56, 62)
rnd = random.Random(7)


def stroke(d, pts, width=3, passes=2, jitter=1.6):
    """Kurşun kalem çizgisi: hafif kaymalı birkaç geçiş."""
    for p in range(passes):
        j = [(x + rnd.uniform(-jitter, jitter), y + rnd.uniform(-jitter, jitter)) for x, y in pts]
        d.line(j, fill=PENCIL + (170 - 40 * p,), width=width, joint="curve")


def arc_pts(cx, cy, r, a0, a1, n=40):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def main():
    img = Image.new("RGBA", (W, H), PAPER + (255,))
    # kâğıt lekesi / lif
    n = Image.effect_noise((W, H), 18).convert("L")
    img = Image.blend(img.convert("RGB"), Image.merge("RGB", (n, n, n)), 0.05).convert("RGBA")
    d = ImageDraw.Draw(img, "RGBA")

    # U halka (iki paralel çizgi + üstte yarım daire)
    cx = W / 2
    for off in (0, 22):
        r = 92 - off * 0.5
        stroke(d, [(cx - 92 + off, 330)] + arc_pts(cx, 270, r, 180, 360)[1:-1] + [(cx + 92 - off, 330)], 4)
    # gövde (yuvarlak köşeli)
    bx0, by0, bx1, by1 = 130, 330, 470, 600
    body = [(bx0 + 24, by0)] + arc_pts(bx1 - 24, by0 + 24, 24, 270, 360, 8) + \
           arc_pts(bx1 - 24, by1 - 24, 24, 0, 90, 8) + arc_pts(bx0 + 24, by1 - 24, 24, 90, 180, 8) + \
           arc_pts(bx0 + 24, by0 + 24, 24, 180, 270, 8) + [(bx0 + 24, by0)]
    stroke(d, body, 5, passes=3)
    # dört çark: yan yana dikdörtgen pencereler, her birinde rakam şeridi için kısa çizgiler
    wx = 160
    ww, gap = 56, 14
    for i in range(4):
        x0 = wx + i * (ww + gap)
        y0, y1 = 390, 540
        stroke(d, [(x0, y0), (x0 + ww, y0), (x0 + ww, y1), (x0, y1), (x0, y0)], 4)
        for k in range(1, 5):                       # çarkın yan yüzündeki rakam aralıkları
            yy = y0 + k * (y1 - y0) / 5
            stroke(d, [(x0 + 8, yy), (x0 + ww - 8, yy)], 2, passes=1)
        # ortadaki işaret (okuma çizgisi) ve her çarkın üstünde küçük ok
        stroke(d, [(x0 + ww / 2 - 8, 368), (x0 + ww / 2, 378), (x0 + ww / 2 + 8, 368)], 3, passes=1)
    # okuma çizgisi: tüm çarkların ortasından
    stroke(d, [(wx - 10, 465), (wx + 4 * ww + 3 * gap + 10, 465)], 2, passes=1)
    # alt kenarda anahtar deliği benzeri küçük çentik yok; gövdeyi gölgele
    for k in range(9):
        stroke(d, [(bx0 + 30 + k * 36, by1 + 6), (bx0 + 18 + k * 36, by1 + 22)], 2, passes=1, jitter=1.0)
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    img.convert("RGB").save(OUT)
    print("OK ->", OUT)


if __name__ == "__main__":
    main()
