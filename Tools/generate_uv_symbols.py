"""Eczane (Scene06) kuzey duvarındaki UV mürekkebi sembolleri: Assets/Textures/UvSemboller.png

Duvardaki lambaya fenerin UV ampulü takılınca mor ışıkta görünen, elle çizilmiş karışım tarifi. Yazı yok;
tezgahtaki sıvıların damlaları, oklar (adım sırası yalnız oklarla gösterilir), karıştırma işareti, şişeler ve son adımda
ısıtma dolabı (medical_equipment_003_Acilir). UV mürekkebi floresan parlar, her damla kendi sıvısının parlak tonundadır.

Doku duvarda 3.2 x 2.15 m'lik bir dörtgene oturur (x -1.6..1.6, y 1.0..3.15, Scene06 kuzey duvarı); ortadaki tablo
(picture_016) ve sağ alttaki saksılar boş bırakılır. Yerleşim: sol üst 1. adım, sol alt 2., tablonun altı 3.,
sağ üst 4. (ısıtma). Tarif RECIPE'te; değiştirirsen MixingStation.steps (Scene06 MainRoom/KarisimTezgahi) da aynı
olmalı.

Elle düzenleme; bu script'i değiştirip yeniden çalıştır:  python Tools/generate_uv_symbols.py
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "UvSemboller.png")

# Duvardaki dörtgen (metre) ve doku çözünürlüğü
WALL_X0, WALL_X1, WALL_Y0, WALL_Y1 = -1.6, 1.6, 1.0, 3.15
W, H = 2048, 1376
PX = W / (WALL_X1 - WALL_X0)  # piksel / metre

# Sıvıların UV altındaki parlak tonları (tezgahtaki Sivi_* malzemeleri)
LIQUIDS = {
    "kirmizi": (255, 70, 40),   # Sivi_Kirmizi
    "sari": (255, 240, 90),     # Sivi_FFEB39
    "yesil": (90, 255, 110),    # Sivi_4AAE4D
    "mavi": (80, 170, 255),     # Sivi_Mavi (dolaptaki şişe)
    "pembe": (255, 80, 150),    # Sivi_E92763 (tarifte yok)
    "mor": (190, 120, 255),     # Sivi_7E58C3 (tarifte yok)
}
INK = (200, 230, 255)    # oklar, şişeler, rozetler
HEAT = (255, 150, 60)    # ısıtma dalgaları
SERUM = (210, 120, 255)  # pişmiş serum (HeatingCabinet.productColor)

# Adım: (rozet, [(sıvı, damla sayısı)], karıştırma turu). 4. adım (ısıtma) ayrıca çizilir.
RECIPE = [
    (1, [("kirmizi", 2), ("sari", 1)], 0),
    (2, [("yesil", 1)], 3),
    (3, [("mavi", 2)], 0),
]

random.seed(317)
STROKE = 11


def px(x, y):
    """Duvar metresi -> doku pikseli (üst sol 0,0)."""
    return ((x - WALL_X0) * PX, (WALL_Y1 - y) * PX)


def wobble(points, amount=2.2, steps=6):
    """Çizgiyi elle çizilmiş gibi titretir: her parçayı bölüp küçük sapmalar ekler."""
    out = []
    for (ax, ay), (bx, by) in zip(points, points[1:]):
        for i in range(steps):
            t = i / steps
            out.append((ax + (bx - ax) * t + random.uniform(-amount, amount),
                        ay + (by - ay) * t + random.uniform(-amount, amount)))
    out.append(points[-1])
    return out


def line(d, pts, color, width=STROKE):
    pts = wobble(pts)
    d.line(pts, fill=color + (255,), width=width, joint="curve")
    r = width / 2
    for x, y in (pts[0], pts[-1]):
        d.ellipse((x - r, y - r, x + r, y + r), fill=color + (255,))


def circle_pts(cx, cy, r, a0=0.0, a1=360.0, n=28):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy - r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def drop(d, cx, cy, size, color):
    """Damla: üstte sivri, altta yuvarlak; içi taralı."""
    pts = [(cx, cy - size * 1.25)] + [(cx + size * 0.62 * math.cos(math.radians(a)),
                                       cy + size * 0.12 + size * 0.62 * math.sin(math.radians(a)))
                                      for a in range(-20, 201, 12)] + [(cx, cy - size * 1.25)]
    line(d, pts, color)
    for k in range(3):  # tarama
        yy = cy + size * (0.05 + k * 0.22)
        half = size * 0.48 * math.sqrt(max(0.0, 1 - ((yy - cy - size * 0.12) / (size * 0.62)) ** 2))
        if half > 4:
            line(d, [(cx - half, yy), (cx + half, yy)], color, width=STROKE - 4)


def badge(d, cx, cy, n):
    """Adım rozeti: daire içinde zar noktaları."""
    r = 42
    line(d, circle_pts(cx, cy, r, 10, 370), INK)
    spots = {1: [(0, 0)], 2: [(-14, -14), (14, 14)], 3: [(-19, -19), (0, 0), (19, 19)],
             4: [(-15, -15), (15, -15), (-15, 15), (15, 15)]}[n]
    for ox, oy in spots:
        d.ellipse((cx + ox - 7, cy + oy - 7, cx + ox + 7, cy + oy + 7), fill=INK + (255,))


def plus(d, cx, cy, s=22):
    line(d, [(cx - s, cy), (cx + s, cy)], INK)
    line(d, [(cx, cy - s), (cx, cy + s)], INK)


def arrow(d, pts, color=INK, head=26):
    line(d, pts, color)
    (ax, ay), (bx, by) = pts[-2], pts[-1]
    ang = math.atan2(by - ay, bx - ax)
    for s in (-1, 1):
        a = ang + math.pi + s * 0.5
        line(d, [(bx, by), (bx + head * math.cos(a), by + head * math.sin(a))], color)


def flask(d, cx, cy, h, color=INK, glow=False):
    """Erlenmeyer: boyun + gövde, içinde sıvı seviyesi tarası. (cx, cy) tabanın ortası."""
    w = h * 0.9
    neck = h * 0.16
    pts = [(cx - neck, cy - h), (cx - neck, cy - h * 0.62), (cx - w / 2, cy), (cx + w / 2, cy),
           (cx + neck, cy - h * 0.62), (cx + neck, cy - h)]
    line(d, pts, INK)
    line(d, [(cx - neck * 1.5, cy - h), (cx + neck * 1.5, cy - h)], INK)
    for k in range(3):
        yy = cy - h * (0.12 + k * 0.12)
        half = (w / 2) * (1 - (cy - yy) / (h * 0.62)) + neck * (cy - yy) / (h * 0.62) - 8
        line(d, [(cx - half, yy), (cx + half, yy)], color, width=STROKE - 4)
    if glow:
        for i in range(8):
            a = math.radians(90 + (i - 3.5) * 22)
            r0, r1 = h * 0.75, h * 1.0
            line(d, [(cx + r0 * math.cos(a), cy - h * 0.45 - r0 * math.sin(a)),
                     (cx + r1 * math.cos(a), cy - h * 0.45 - r1 * math.sin(a))], color, width=STROKE - 3)


def stir(d, cx, cy, turns):
    """Karıştırma: dairesel ok + altında tur sayısı kadar çentik."""
    r = 44
    arrow(d, circle_pts(cx, cy, r, 120, 420, 30))
    for i in range(turns):
        x = cx + (i - (turns - 1) / 2) * 28
        line(d, [(x, cy + r + 22), (x, cy + r + 52)], INK)


def drops_row(d, cx, cy, doses):
    """Damlalar (+ ile ayrılmış sıvılar); son damlanın sağındaki x'i döndürür."""
    first = True
    for name, count in doses:
        if not first:
            plus(d, cx, cy)
            cx += 64
        for _ in range(count):
            drop(d, cx, cy, 34, LIQUIDS[name])
            cx += 76
        first = False
    return cx


def step_vertical(d, x0, y0, n, doses, turns):
    """Rozet + damlalar üstte, ok aşağı, şişe altta."""
    drops_row(d, x0 + 140, y0 + 120, doses)
    arrow(d, [(x0 + 200, y0 + 180), (x0 + 200, y0 + 270)])
    flask(d, x0 + 200, y0 + 450, 160)
    if turns:
        stir(d, x0 + 360, y0 + 370, turns)


def step_horizontal(d, x0, y0, n, doses, turns):
    """Rozet, damlalar, ok, şişe (ve karıştırma) yan yana."""
    cx = drops_row(d, x0 + 140, y0 + 120, doses)
    arrow(d, [(cx - 10, y0 + 120), (cx + 70, y0 + 120)])
    flask(d, cx + 150, y0 + 190, 150)
    if turns:
        stir(d, cx + 290, y0 + 110, turns)


def cabinet(d, x0, y0, w, h):
    """Isıtma dolabı: dikdörtgen gövde, üstte ekran, iki raf, içinde ısı dalgaları."""
    line(d, [(x0, y0), (x0 + w, y0), (x0 + w, y0 + h), (x0, y0 + h), (x0, y0)], INK)
    line(d, [(x0 + w * 0.55, y0 + 22), (x0 + w * 0.85, y0 + 22), (x0 + w * 0.85, y0 + 52),
             (x0 + w * 0.55, y0 + 52), (x0 + w * 0.55, y0 + 22)], INK, width=STROKE - 4)
    for k in (0.42, 0.72):
        line(d, [(x0 + 12, y0 + h * k), (x0 + w - 12, y0 + h * k)], INK, width=STROKE - 3)
    for i in range(3):  # ısı dalgaları
        x = x0 + w * (0.28 + i * 0.22)
        pts = [(x + 9 * math.sin(t * 1.4), y0 + h * 0.66 - t * 9) for t in range(0, 11)]
        line(d, pts, HEAT, width=STROKE - 3)


def step_heat(d, x0, y0):
    """4. adım: hazır şişe → dolap (ısıtma) → serum."""
    flask(d, x0 + 150, y0 + 300, 140)
    arrow(d, [(x0 + 225, y0 + 220), (x0 + 310, y0 + 220)])
    cabinet(d, x0 + 340, y0 + 60, 210, 330)
    arrow(d, [(x0 + 445, y0 + 410), (x0 + 445, y0 + 500)])
    flask(d, x0 + 445, y0 + 680, 140, color=SERUM, glow=True)


def main():
    strokes = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(strokes)

    # 1. sol üst (dikey), 2. sol alt (yatay), 3. tablonun altı (yatay), 4. sağ üst (ısıtma)
    x, y = px(-1.52, 3.10)
    step_vertical(d, x, y, *RECIPE[0])
    x, y = px(-1.58, 1.98)
    step_horizontal(d, x, y, *RECIPE[1])
    x, y = px(-0.44, 1.72)
    step_horizontal(d, x, y, *RECIPE[2])
    x, y = px(0.52, 3.10)
    step_heat(d, x, y)

    # Adımları bağlayan oklar
    a, b = px(-1.20, 2.30), px(-1.40, 2.05)
    arrow(d, [a, (a[0] - 20, (a[1] + b[1]) / 2), b])
    a, b = px(-0.72, 1.62), px(-0.47, 1.62)
    arrow(d, [a, ((a[0] + b[0]) / 2, a[1] - 25), b])
    a, b = px(0.46, 1.40), px(0.66, 2.32)
    arrow(d, [a, (b[0] + 10, a[1] - 10), b])

    # Neon görünümü: bulanık hale + keskin çizgi
    glow = strokes.filter(ImageFilter.GaussianBlur(14))
    r, g, b_, alpha = glow.split()
    glow = Image.merge("RGBA", (r, g, b_, alpha.point(lambda v: int(v * 0.55))))
    out = Image.alpha_composite(glow, strokes)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    out.save(OUT)
    try:
        import sys
        sys.stdout.reconfigure(encoding="utf-8")
    except (AttributeError, ValueError):
        pass
    print(f"{OUT}: {W}x{H}, duvar {WALL_X0}..{WALL_X1} x {WALL_Y0}..{WALL_Y1} m")
    for n, doses, turns in RECIPE:
        print(f"  {n}. " + " + ".join(f"{c}x {s}" for s, c in doses) + (f", {turns} tur karıştır" if turns else ""))
    print("  4. ısıtma dolabında pişir")


if __name__ == "__main__":
    main()
