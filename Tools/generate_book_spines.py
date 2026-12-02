"""Scene07 kitap bulmacasının sırt resmini üretir: Assets/Textures/KitapSirtlari.png

Tek bir panorama: soldan sağa dört boş kadran, onları kaska bağlayan kablo, kasklı baş ve hepsinin altından geçen beyin
dalgası (Lazarus Nöral Rezonans Cihazı). BookShelfPuzzleBuilder bu resmi kitapların genişliğine göre dilimler; doğru
sırada dizilince çizgiler birleşir. Her ek yerinde dalganın yüksekliği farklıdır (script bunu kontrol eder), kadranlar
da ek yerlerine ortalıdır ve ibreleri farklıdır; böylece yanlış komşu fark edilir.

Kitap sırası veya genişlikleri değişirse WIDTHS'i builder'daki CorrectOrder ile aynı tut.
Pillow ve numpy gerekir. Çalıştırma: python Tools/generate_book_spines.py
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw

OUT_PATH = os.path.join(os.path.dirname(__file__), "..", "Assets", "Textures", "KitapSirtlari.png")

# Doğru sırada, soldan sağa kitap sırtı genişlikleri (metre)
WIDTHS = {
    "Book_4": 0.0658, "Book_8": 0.1085, "Book_1": 0.0813, "Book_5": 0.0658, "MedBook": 0.0586,
    "Book_2": 0.0813, "Book_10": 0.0516, "Book_9": 0.1085, "Book_3": 0.0813, "Book_7": 0.0658,
}
TOTAL_WIDTH = sum(WIDTHS.values())
TOTAL_HEIGHT = 0.33  # builder'daki ArtHeight; en kısa kitap 0.256, çizim 0.24'ün altında kalır

OUT_W = 2048
OUT_H = round(OUT_W * TOTAL_HEIGHT / TOTAL_WIDTH)
SS = 3  # kenar yumuşatma için çizim bu kadar büyük yapılır
SCALE = OUT_W * SS / TOTAL_WIDTH

LINE = 0.0030  # çizgi kalınlığı (metre)
HALO = 0.0058  # koyu kitaplarda da okunsun diye altındaki koyu kenar


def seams():
    x, result = 0.0, []
    for w in list(WIDTHS.values())[:-1]:
        x += w
        result.append(x)
    return result


# Dalganın ek yerlerindeki yüksekliği (metre); hepsi birbirinden en az 4 mm farklı
SEAM_HEIGHTS = [0.055, 0.026, 0.062, 0.034, 0.070, 0.022, 0.048, 0.066, 0.030]


def wave(x):
    """Ek yerlerinde SEAM_HEIGHTS'tan geçer; aradaki titreşim ek yerlerinde sıfırdır."""
    xs = [0.0] + seams() + [TOTAL_WIDTH]
    ys = [0.045] + SEAM_HEIGHTS + [0.045]
    i = min(int(np.searchsorted(xs, x, side="right")) - 1, len(xs) - 2)
    t = (x - xs[i]) / (xs[i + 1] - xs[i])
    base = ys[i] + (ys[i + 1] - ys[i]) * t * t * (3.0 - 2.0 * t)
    return base + 0.008 * math.sin(3.0 * math.pi * t)


def px(x, y):
    return (x * SCALE, (TOTAL_HEIGHT - y) * SCALE)


def polyline(draw, points, width):
    r = width * SCALE * 0.5
    pts = [px(*p) for p in points]
    draw.line(pts, fill=255, width=max(1, round(width * SCALE)), joint="curve")
    for p in (pts[0], pts[-1]):
        draw.ellipse((p[0] - r, p[1] - r, p[0] + r, p[1] + r), fill=255)


def arc(cx, cy, r, start_deg, end_deg, steps=64, squash=1.0):
    return [(cx + r * math.cos(math.radians(a)), cy + r * squash * math.sin(math.radians(a)))
            for a in np.linspace(start_deg, end_deg, steps)]


def strokes():
    """Tüm çizim, polyline listesi olarak (metre, y yukarı)."""
    result = []
    s = seams()

    # Alttaki kesintisiz beyin dalgası
    result.append([(x, wave(x)) for x in np.linspace(0.0, TOTAL_WIDTH, 700)])

    # Dört kadran: ek yerlerine ortalı; yükseklikleri ve ibreleri farklı
    dials = [(s[0], 0.158, 62), (s[1], 0.136, 148), (s[3], 0.164, 208), (s[5], 0.140, 318)]
    radius = 0.040
    bus_y = 0.226
    for cx, cy, needle in dials:
        result.append(arc(cx, cy, radius, 0, 360))
        result.append(arc(cx, cy, radius * 0.72, 0, 360))
        result.append([(cx, cy), (cx + radius * 0.66 * math.cos(math.radians(needle)),
                                  cy + radius * 0.66 * math.sin(math.radians(needle)))])
        result.append([(cx, cy + radius), (cx, bus_y)])
        for a in range(0, 360, 45):  # kadran çentikleri
            ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
            result.append([(cx + radius * ca, cy + radius * sa), (cx + radius * 1.14 * ca, cy + radius * 1.14 * sa)])

    # Kadranları kaska bağlayan kablo
    head_x, head_y, head_r = 0.612, 0.150, 0.058
    helmet_r = head_r * 1.22
    left_tip = (head_x + helmet_r * 1.16 * math.cos(math.radians(130)), head_y + helmet_r * 1.16 * math.sin(math.radians(130)))
    result.append([(s[0], bus_y), (left_tip[0] - 0.012, bus_y), (left_tip[0] - 0.0025, left_tip[1] + 0.0025)])

    # Sola bakan baş (profil): kafa yayı, alın, burun, çene, boyun
    result.append(arc(head_x, head_y, head_r, 150, -70))
    result.append([
        (head_x - head_r * 0.87, head_y + head_r * 0.50),
        (head_x - head_r * 1.00, head_y + head_r * 0.10),
        (head_x - head_r * 1.28, head_y - head_r * 0.28),
        (head_x - head_r * 0.98, head_y - head_r * 0.36),
        (head_x - head_r * 1.04, head_y - head_r * 0.62),
        (head_x - head_r * 0.92, head_y - head_r * 0.92),
        (head_x - head_r * 0.42, head_y - head_r * 1.02),
        (head_x - head_r * 0.34, head_y - head_r * 1.42),
    ])
    result.append([(head_x + head_r * 0.34, head_y - head_r * 0.94), (head_x + head_r * 0.52, head_y - head_r * 1.42)])

    # Göz
    result.append(arc(head_x - head_r * 0.58, head_y + head_r * 0.08, head_r * 0.13, 0, 360, 24))

    # Kask: başın üstünde ikinci yay, alt bandı, elektrotlar
    result.append(arc(head_x, head_y, helmet_r, 165, 15))
    result.append([(head_x - helmet_r * 0.97, head_y + helmet_r * 0.26), (head_x + helmet_r * 0.97, head_y + helmet_r * 0.26)])
    for a in (130, 90, 50):
        ca, sa = math.cos(math.radians(a)), math.sin(math.radians(a))
        tip = (head_x + helmet_r * 1.16 * ca, head_y + helmet_r * 1.16 * sa)
        result.append([(head_x + helmet_r * ca, head_y + helmet_r * sa), tip])
        result.append(arc(tip[0], tip[1], 0.0035, 0, 360, 16))

    # Kasktan arkaya, son kitaplara inen kablo
    cable_start = (head_x + helmet_r * 0.97, head_y + helmet_r * 0.26)
    result.append([(x, cable_start[1] - 0.012 * math.sin((x - cable_start[0]) / 0.10 * math.pi) - (x - cable_start[0]) * 0.20)
                   for x in np.linspace(cable_start[0], TOTAL_WIDTH, 80)])

    return result


def check_seams():
    heights = [wave(x) for x in seams()]
    closest = min(abs(a - b) for i, a in enumerate(heights) for b in heights[i + 1:])
    print("Ek yerlerinde dalga yükseklikleri (cm):", " ".join(f"{h * 100:.1f}" for h in heights))
    print(f"En yakın iki ek yeri farkı: {closest * 100:.2f} cm")
    if closest < 0.003:
        raise SystemExit("Dalga iki ek yerinde neredeyse aynı yükseklikte; wave() değerlerini değiştir.")


def main():
    check_seams()

    size = (OUT_W * SS, OUT_H * SS)
    line_img = Image.new("L", size, 0)
    halo_img = Image.new("L", size, 0)
    line_draw = ImageDraw.Draw(line_img)
    halo_draw = ImageDraw.Draw(halo_img)
    for stroke in strokes():
        polyline(halo_draw, stroke, HALO)
        polyline(line_draw, stroke, LINE)

    line = np.asarray(line_img.resize((OUT_W, OUT_H), Image.LANCZOS), dtype=np.float32) / 255.0
    halo = np.asarray(halo_img.resize((OUT_W, OUT_H), Image.LANCZOS), dtype=np.float32) / 255.0

    # Altın yaldız çizgi, altında yarı saydam koyu kenar
    cream = np.array([244, 226, 170], dtype=np.float32)
    dark = np.array([20, 14, 8], dtype=np.float32)
    halo_alpha = halo * 0.55
    alpha = line + halo_alpha * (1.0 - line)
    safe = np.maximum(alpha, 1e-4)[..., None]
    rgb = (cream * line[..., None] + dark * (halo_alpha * (1.0 - line))[..., None]) / safe
    rgb[alpha < 1e-3] = cream

    out = np.dstack([rgb, alpha * 255.0]).clip(0, 255).astype(np.uint8)
    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    Image.fromarray(out, "RGBA").save(OUT_PATH)
    print(f"{OUT_PATH} ({OUT_W}x{OUT_H})")


if __name__ == "__main__":
    main()
