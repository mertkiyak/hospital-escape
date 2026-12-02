"""Deney odası (Scene09 gözlem pencerelerinin arkası) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyExperimentLab.obj + .mtl
Lazarus odasının güney duvarındaki cam pencerelerden görünen, deneyin sürdüğü loş laboratuvar:
ortada üstü çarşafla örtülü denekli ameliyat masası (sarkan kol, serum askısı, kalp monitörü, tavan lambası),
yeşil sıvılı üç numune tüpü (ikisinde süzülen denek, birinde elektrotlu beyin), doğu duvarında LED'li
sunucu dolapları ve kırmızı uyarı lambası, arka duvarda EEG ekranlı kontrol konsolu ve "DENEY ALANI"
tabelası, radyasyon kasası, yerde kablolar ve sarı-siyah tehlike şeridi.

Bu script diğerlerinden farklı olarak doğrudan UNITY koordinatında kurar (x doğu, y yukarı, z kuzey) ve
yazmadan önce OBJ için aynalar; Unity'nin içe aktarıcısı X'i geri çevirdiği için model Unity'de tam
burada kurulduğu gibi çıkar. Yerleşim: modeli dönüşsüz, pencere duvarının arka yüzüne koy
(Scene09: (0, 0.12, -2.6)); oda z = 0'dan z = -DEP'e uzanır.

Kameralar odaya köşelerden (ortografik, 26.88° aşağı) baktığından pencereden görünen hacim eğik bir
kamadır: View_Oda_1 doğu yarıyı (x ~ 1.3 * derinlik), View_Oda_2 batı yarıyı (x ~ -0.77 * derinlik)
görür; derinlik arttıkça görünen yükseklik düşer. Eşyalar bu iki şeride göre dizildi.

Gruplar (Unity'de ayrı alt nesneler; hepsinin pivotu modelin pivotu):
  Oda                     - zemin karoları, duvarlar, süpürgelik, borular, tehlike şeridi, kablolar
  Oda_Serit               - duvarlardaki dikey ışık şeritleri (ışıyan)
  Masa / Masa_Ortu        - ameliyat masası / çarşaf altındaki denek + sarkan kol
  Lamba / Lamba_Isik      - tavandan sarkan ameliyat lambası / ışıyan camı
  Serum_Askisi            - serum askısı, kan torbası, hortum
  Monitor_Arabasi         - kalp monitörü arabası; Monitor_Ekran + Monitor_Dalga (EKG)
  Tup_1..3                - numune tüplerinin metal gövdesi; Tup_n_Sivi (saydam yeşil sıvı),
                            Tup_n_Denek (1, 2: süzülen beden; 3: elektrotlu beyin), Tup_Isik (taban halkaları)
  Kabin_1/2               - sunucu dolapları; Led_Yesil_1..3, Led_Kirmizi_1..2, Led_Amber_1..2 (yanıp söner)
  Konsol / Konsol_Ekran / Konsol_Dalga / Konsol_Dugme - kontrol masası, EEG ekranları, kırmızı düğme
  Sandalye, Radyasyon_Kasasi, Tabela (+ Tabela_Yazi)
  Isaret_Lambasi / Isaret_Lambasi_Kubbe - doğu duvarındaki kırmızı döner uyarı lambası
Kullanım: python Tools/generate_experiment_lab.py
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403
import obj_builder  # noqa: E402

NAME = "LowPolyExperimentLab"

MATERIALS = {
    "Lab_Zemin_A":   ((0.21, 0.24, 0.26), 0.25, 30),
    "Lab_Zemin_B":   ((0.28, 0.31, 0.33), 0.25, 30),
    "Lab_Derz":      ((0.13, 0.15, 0.16), 0.10, 10),   # karo arası, panel derzleri
    "Lab_Duvar":     ((0.36, 0.42, 0.44), 0.15, 20),   # duvar panelleri
    "Lab_Duvar_Alt": ((0.25, 0.30, 0.32), 0.15, 20),   # alt lambri
    "Lab_Celik":     ((0.62, 0.66, 0.69), 0.70, 90),
    "Lab_Koyu":      ((0.10, 0.11, 0.13), 0.30, 40),
    "Lab_Boru":      ((0.40, 0.46, 0.44), 0.40, 50),
    "Lab_Kablo":     ((0.05, 0.05, 0.06), 0.20, 20),
    "Lab_Sari":      ((0.93, 0.74, 0.12), 0.30, 30),
    "Lab_Siyah":     ((0.06, 0.06, 0.07), 0.20, 20),
    "Lab_Ortu":      ((0.80, 0.84, 0.83), 0.05, 10),   # çarşaf
    "Lab_Ten":       ((0.66, 0.71, 0.64), 0.10, 10),   # solgun deri
    "Lab_Kan":       ((0.42, 0.03, 0.05), 0.50, 60),
    "Lab_Denek":     ((0.09, 0.15, 0.12), 0.20, 20),   # tüpteki beden (sıvının ardında siluet)
    "Lab_Beyin":     ((0.86, 0.56, 0.60), 0.30, 30),
    # Işıyan / saydam malzemeler (Unity'de Assets/Materials/DeneyOdasi/ altındakilere bağlanır)
    "Lab_Serit":     ((0.55, 0.95, 0.90), 0.10, 10),
    "Lab_Sivi":      ((0.30, 1.00, 0.45), 0.60, 90),
    "Lab_Isik":      ((1.00, 0.96, 0.85), 0.10, 10),
    "Lab_Ekran":     ((0.02, 0.09, 0.05), 0.80, 120),
    "Lab_Dalga":     ((0.35, 1.00, 0.45), 0.10, 10),
    "Lab_Kirmizi":   ((1.00, 0.12, 0.08), 0.20, 20),
    "Lab_Led_Yesil": ((0.25, 1.00, 0.35), 0.10, 10),
    "Lab_Led_Kirmizi": ((1.00, 0.15, 0.10), 0.10, 10),
    "Lab_Led_Amber": ((1.00, 0.60, 0.10), 0.10, 10),
}

W, DEP, H, T = 3.9, 3.2, 3.6, 0.2    # iç yarı genişlik, derinlik, duvar yüksekliği, duvar kalınlığı
random.seed(9)


# --- derinlik (d, pencereden içeri +) ile çalışan kısayollar; z = -d ---
def P(x, y, d):
    return (x, y, -d)


def bx(m, x0, x1, y0, y1, d0, d1):
    box(m, min(x0, x1), max(x0, x1), min(y0, y1), max(y0, y1), -max(d0, d1), -min(d0, d1))


def disc(m, c, r, normal, seg=16):
    a, t1, t2 = basis(normal)
    pts = [add(c, add(mul(t1, r * math.cos(2 * math.pi * i / seg)), mul(t2, r * math.sin(2 * math.pi * i / seg))))
           for i in range(seg)]
    poly(m, pts, normal)


def quad(m, c, right, up, w, h, normal):
    """c merkezli, right/up yönlerinde w x h dikdörtgen."""
    r, u = mul(right, w / 2), mul(up, h / 2)
    poly(m, [sub(sub(c, r), u), sub(add(c, r), u), add(add(c, r), u), add(sub(c, r), u)], normal)


def sphere(m, c, r, nlat=3, nlon=8):
    dome(m, c, r, nlat, nlon)
    k = mark()
    dome(m, (0, 0, 0), r, nlat, nlon)
    transform(k, rot_x(180), c)


def scale_since(k, s, center):
    """mark()'tan beri eklenenleri center etrafında s = (sx, sy, sz) ile ölçekler."""
    for i in range(k[0], len(obj_builder.verts)):
        v = sub(obj_builder.verts[i], center)
        obj_builder.verts[i] = add(center, (v[0] * s[0], v[1] * s[1], v[2] * s[2]))
    for i in range(k[1], len(obj_builder.norms)):
        n = obj_builder.norms[i]
        obj_builder.norms[i] = norm((n[0] / s[0], n[1] / s[1], n[2] / s[2]))


def ribbon(m, pts, half, origin, right, up, normal):
    """2B çizgiyi (right/up düzleminde) yarı kalınlığı 'half' olan şerit olarak çizer; normal açıkça verilir."""
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        dx, dy = x1 - x0, y1 - y0
        l = math.hypot(dx, dy) or 1.0
        ox, oy = -dy / l * half, dx / l * half
        q = [(x0 - ox, y0 - oy), (x1 - ox, y1 - oy), (x1 + ox, y1 + oy), (x0 + ox, y0 + oy)]
        poly(m, [add(origin, add(mul(right, a), mul(up, b))) for a, b in q], normal)


def raster_n(m, rows, top_left, right, up, px, normal):
    for r, line in enumerate(rows):
        c = 0
        while c < len(line):
            if line[c] != "X":
                c += 1
                continue
            c2 = c
            while c2 + 1 < len(line) and line[c2 + 1] == "X":
                c2 += 1
            p = add(top_left, add(mul(right, c * px), mul(up, -r * px)))
            dx, dy = mul(right, (c2 - c + 1) * px), mul(up, -px)
            poly(m, [p, add(p, dx), add(add(p, dx), dy), add(p, dy)], normal)
            c = c2 + 1


def text_n(m, text, center, right, up, px, normal):
    """3x5 piksel yazı; right = izleyicinin sağı, normal = izleyiciye doğru."""
    w = (4 * len(text) - 1) * px
    left_top = add(center, add(mul(right, -w / 2), mul(up, 2.5 * px)))
    for k, ch in enumerate(text):
        rows = FONT[ch]
        extra = len(rows) - 5
        raster_n(m, rows, add(left_top, add(mul(right, 4 * k * px), mul(up, extra * px))), right, up, px, normal)


RADYASYON = [
    "XX.....XX",
    "XXX...XXX",
    "XXXX.XXXX",
    ".XX...XX.",
    "....X....",
    ".........",
    "...XXX...",
    "..XXXXX..",
    ".XXXXXXX.",
]


def icon_n(m, rows, center, right, up, px, normal):
    h, w = len(rows), len(rows[0])
    raster_n(m, rows, add(center, add(mul(right, -w * px / 2), mul(up, h * px / 2))), right, up, px, normal)


# Ekrana bakan izleyicinin sağı: pencereye (+z) bakan yüzde -x, doğu duvarına (-x) bakan yüzde -z
RIGHT_PZ = (-1, 0, 0)

# =====================================================================================================
# ODA
# =====================================================================================================
group("Oda")
# zemin: derz zemini + biraz yukarıda karolar
bx("Lab_Derz", -W - T, W + T, -0.02, 0.0, -0.3, DEP + T)
TX, TD = 0.6, 0.7
nx, nd = int(round(2 * W / TX)), int(round((DEP + 0.3) / TD))
for i in range(nx):
    for j in range(nd):
        x0, d0 = -W + i * TX, -0.3 + j * TD
        mtl = "Lab_Zemin_A" if (i + j) % 2 == 0 else "Lab_Zemin_B"
        g = 0.012
        poly(mtl, [P(x0 + g, 0.003, d0 + g), P(x0 + TX - g, 0.003, d0 + g),
                   P(x0 + TX - g, 0.003, d0 + TD - g), P(x0 + g, 0.003, d0 + TD - g)], (0, 1, 0))

# duvarlar
bx("Lab_Duvar", W, W + T, 0, H, -0.3, DEP + T)            # doğu
bx("Lab_Duvar", -W - T, -W, 0, H, -0.3, DEP + T)          # batı
bx("Lab_Duvar", -W - T, W + T, 0, H, DEP, DEP + T)        # arka (güney)
# alt lambri + süpürgelik + derzler
for s in (1, -1):
    xi = s * W
    bx("Lab_Duvar_Alt", xi, xi - s * 0.012, 0, 1.0, -0.3, DEP)
    bx("Lab_Koyu", xi, xi - s * 0.03, 0, 0.1, -0.3, DEP)
    bx("Lab_Derz", xi, xi - s * 0.02, 0.98, 1.02, -0.3, DEP)
    d = 0.4
    while d < DEP - 0.1:
        bx("Lab_Derz", xi, xi - s * 0.016, 0.1, H, d - 0.012, d + 0.012)
        d += 0.7
bx("Lab_Duvar_Alt", -W, W, 0, 1.0, DEP, DEP - 0.012)
bx("Lab_Koyu", -W, W, 0, 0.1, DEP, DEP - 0.03)
bx("Lab_Derz", -W, W, 0.98, 1.02, DEP, DEP - 0.02)
x = -W + 0.65
while x < W - 0.2:
    bx("Lab_Derz", x - 0.012, x + 0.012, 0.1, H, DEP, DEP - 0.016)
    x += 0.8

# yan duvarlarda tavan boruları ve kelepçeleri
for s in (1, -1):
    for y, r in ((2.85, 0.07), (3.05, 0.05)):
        cyl("Lab_Boru", P(s * (W - 0.1), y, -0.3), P(s * (W - 0.1), y, DEP), r, seg=8)
    d = 0.2
    while d < DEP:
        bx("Lab_Koyu", s * W, s * (W - 0.2), 2.76, 2.79, d - 0.03, d + 0.03)
        d += 0.9

# yerde tehlike şeridi (masanın çevresi)
SY = 0.006
TX0, TX1, TD0, TD1, SW = -1.4, 1.4, 0.35, 1.65, 0.1
stripes("Lab_Sari", "Lab_Siyah", P(TX0, SY, TD0), (1, 0, 0), (0, 0, -1), TX1 - TX0, SW, 0.08, (0, 1, 0))
stripes("Lab_Sari", "Lab_Siyah", P(TX0, SY, TD1 - SW), (1, 0, 0), (0, 0, -1), TX1 - TX0, SW, 0.08, (0, 1, 0))
stripes("Lab_Sari", "Lab_Siyah", P(TX0, SY, TD0 + SW), (0, 0, -1), (1, 0, 0), TD1 - TD0 - 2 * SW, SW, 0.08, (0, 1, 0))
stripes("Lab_Sari", "Lab_Siyah", P(TX1 - SW, SY, TD0 + SW), (0, 0, -1), (1, 0, 0), TD1 - TD0 - 2 * SW, SW, 0.08, (0, 1, 0))

# yerdeki kablolar (tüplerden masaya, dolaplara, konsola)
CY = 0.03
for pts in (
    [P(1.45, CY, 1.30), P(1.0, CY, 1.15), P(0.55, CY, 1.2), P(0.18, CY, 1.02)],
    [P(1.45, CY, 1.32), P(1.2, CY, 1.6), P(1.6, CY, 2.0), P(2.6, CY, 2.1), P(3.25, CY, 2.2)],
    [P(2.6, CY, 1.17), P(2.9, CY, 1.6), P(3.25, CY, 1.95)],
    [P(-1.5, CY, 1.62), P(-1.6, CY, 2.1), P(-2.0, CY, 2.4), P(-2.3, CY, 2.62)],
    [P(-0.18, CY, 1.0), P(-0.7, CY, 0.95), P(-1.1, CY, 1.05), P(-1.45, CY, 0.95)],
    [P(-1.5, CY, 1.58), P(-0.9, CY, 1.85), P(-0.3, CY, 1.9), P(0.4, CY, 2.3), P(1.6, CY, 2.35), P(3.25, CY, 2.6)],
):
    tube("Lab_Kablo", pts, 0.022, seg=5, steps=4)

# dikey ışık şeritleri
group("Oda_Serit")
for s in (1, -1):
    for d in (0.75, 1.45, 3.05):
        bx("Lab_Serit", s * W, s * (W - 0.025), 1.1, 3.3, d - 0.03, d + 0.03)
for x in (-3.5, -0.95, 0.95, 3.5):
    bx("Lab_Serit", x - 0.03, x + 0.03, 1.1, 3.3, DEP, DEP - 0.025)

# =====================================================================================================
# AMELİYAT MASASI (merkez x = 0, d = 1.0; baş batıda)
# =====================================================================================================
MD = 1.0
group("Masa")
bx("Lab_Koyu", -0.42, 0.42, 0, 0.05, MD - 0.26, MD + 0.26)
bx("Lab_Celik", -0.17, 0.17, 0.05, 0.64, MD - 0.13, MD + 0.13)
bx("Lab_Koyu", -0.5, 0.5, 0.62, 0.67, MD - 0.2, MD + 0.2)
bx("Lab_Celik", -1.0, 1.0, 0.67, 0.76, MD - 0.32, MD + 0.32)
for x in (-0.45, 0.35):
    for dd in (-0.335, 0.335):
        bx("Lab_Koyu", x - 0.05, x + 0.05, 0.6, 0.78, MD + dd - 0.012, MD + dd + 0.012)


def body_h(x):
    """Çarşafın altındaki bedenin x boyunca yüksekliği ve genişliği (baş x = -0.78)."""
    h, w = 0.0, 0.08
    hx = (x + 0.78) / 0.12
    if abs(hx) < 1:
        h, w = 0.16 * math.sqrt(1 - hx * hx), 0.10
    if -0.64 < x < 0.08:
        t = min(1.0, (x + 0.64) / 0.08, (0.08 - x) / 0.1)
        hh = (0.19 + 0.03 * math.exp(-((x + 0.42) / 0.12) ** 2)) * t
        if hh > h:
            h, w = hh, 0.21
    if 0.0 < x < 0.84:
        t = min(1.0, (x - 0.0) / 0.06, (0.84 - x) / 0.04)
        hh = (0.13 - 0.04 * (x / 0.84)) * t
        if hh > h:
            h, w = hh, 0.17
    fx = (x - 0.86) / 0.05
    if abs(fx) < 1:
        hh = 0.19 * math.sqrt(1 - fx * fx)
        if hh > h:
            h, w = hh, 0.13
    return h, w


group("Masa_Ortu")
X0, X1, D0, D1 = -1.03, 1.03, MD - 0.345, MD + 0.345
NX, ND = 30, 12
TOP = 0.772


def sheet_y(x, d):
    h, w = body_h(x)
    t = (d - MD) / w
    return TOP + h * math.exp(-t * t * 1.6)


grid = [[P(X0 + (X1 - X0) * i / NX, sheet_y(X0 + (X1 - X0) * i / NX, D0 + (D1 - D0) * j / ND), D0 + (D1 - D0) * j / ND)
         for j in range(ND + 1)] for i in range(NX + 1)]
for i in range(NX):
    for j in range(ND):
        poly("Lab_Ortu", [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]], (0, 1, 0))
# kenarlardan sarkan etek
HANG = 0.56
for i in range(NX):
    for j, out in ((0, (0, 0, 1)), (ND, (0, 0, -1))):  # d0 (pencere tarafı, +z) ve d1
        a, b = grid[i][j], grid[i + 1][j]
        o = mul(out, 0.03)
        poly("Lab_Ortu", [a, b, add((b[0], HANG, b[2]), o), add((a[0], HANG, a[2]), o)], out)
for j in range(ND):
    for i, out in ((0, (-1, 0, 0)), (NX, (1, 0, 0))):
        a, b = grid[i][j], grid[i][j + 1]
        o = mul(out, 0.03)
        poly("Lab_Ortu", [a, b, add((b[0], HANG, b[2]), o), add((a[0], HANG, a[2]), o)], out)
# çarşafın altından sarkan kol (pencere tarafı)
sh = P(-0.44, 0.79, D0 + 0.03)
el = P(-0.40, 0.58, D0 - 0.05)
wr = P(-0.43, 0.40, D0 - 0.07)
cyl("Lab_Ten", sh, el, 0.038, seg=6)
cyl("Lab_Ten", el, wr, 0.032, seg=6)
sphere("Lab_Ten", el, 0.036, 2, 6)
k = mark()
box("Lab_Ten", -0.035, 0.035, -0.09, 0.0, -0.015, 0.015)
transform(k, rot_z(-8), wr)

# tavan lambası
group("Lamba")
cyl("Lab_Celik", P(0.0, H, MD), P(0.0, 2.62, MD), 0.025, seg=6)
sphere("Lab_Koyu", P(0.0, 2.62, MD), 0.05, 2, 6)
cone("Lab_Celik", P(0.0, 2.6, MD), P(0.0, 2.36, MD), 0.16, 0.44, seg=14, caps=(True, False))
cyl("Lab_Koyu", P(0.0, 2.36, MD), P(0.0, 2.33, MD), 0.45, seg=14, caps=(False, False))
group("Lamba_Isik")
disc("Lab_Isik", P(0.0, 2.345, MD), 0.40, (0, -1, 0), seg=14)

# serum askısı (pencere tarafında, ayak ucu)
group("Serum_Askisi")
SX, SD = 0.62, 0.42
for a in range(5):
    ang = 2 * math.pi * a / 5
    cyl("Lab_Celik", P(SX, 0.06, SD), P(SX + 0.22 * math.cos(ang), 0.03, SD + 0.22 * math.sin(ang)), 0.012, seg=5)
    sphere("Lab_Koyu", P(SX + 0.22 * math.cos(ang), 0.025, SD + 0.22 * math.sin(ang)), 0.025, 2, 6)
cyl("Lab_Celik", P(SX, 0.04, SD), P(SX, 1.95, SD), 0.014, seg=6)
cyl("Lab_Celik", P(SX - 0.14, 1.92, SD), P(SX + 0.14, 1.92, SD), 0.01, seg=5)
bx("Lab_Kan", SX - 0.13, SX - 0.03, 1.52, 1.84, SD - 0.025, SD + 0.025)
bx("Lab_Ortu", SX - 0.125, SX - 0.035, 1.80, 1.86, SD - 0.02, SD + 0.02)
tube("Lab_Kan", [P(SX - 0.08, 1.52, SD), P(SX - 0.1, 1.2, SD + 0.02), P(0.2, 0.86, D0 + 0.05), P(0.05, 0.82, D0 + 0.12)],
     0.006, seg=4, steps=5)

# kalp monitörü arabası (baş ucunda, ekran pencereye bakar)
group("Monitor_Arabasi")
MX, MDp = -1.42, 0.85
for dx in (-0.18, 0.18):
    for dd in (-0.14, 0.14):
        cyl("Lab_Celik", P(MX + dx, 0.05, MDp + dd), P(MX + dx, 0.78, MDp + dd), 0.012, seg=5)
        sphere("Lab_Koyu", P(MX + dx, 0.03, MDp + dd), 0.03, 2, 6)
bx("Lab_Celik", MX - 0.22, MX + 0.22, 0.30, 0.33, MDp - 0.18, MDp + 0.18)
bx("Lab_Celik", MX - 0.22, MX + 0.22, 0.76, 0.80, MDp - 0.18, MDp + 0.18)
bx("Lab_Koyu", MX - 0.2, MX + 0.2, 0.80, 0.86, MDp - 0.1, MDp + 0.12)
k = mark()
box("Lab_Koyu", -0.22, 0.22, 0.0, 0.34, -0.07, 0.07)
transform(k, rot_x(-12), P(MX, 0.86, MDp))
group("Monitor_Ekran")
up_m = mat_apply(rot_x(-12), (0, 1, 0))
nz_m = mat_apply(rot_x(-12), (0, 0, 1))
scr_c = add(P(MX, 0.86, MDp), add(mul(up_m, 0.18), mul(nz_m, 0.072)))
quad("Lab_Ekran", scr_c, RIGHT_PZ, up_m, 0.38, 0.28, nz_m)
group("Monitor_Dalga")
o = add(scr_c, mul(nz_m, 0.003))
ekg = []
for i in range(41):
    t = i / 40.0
    xx = -0.17 + 0.34 * t
    ph = (t * 3.0) % 1.0
    yy = 0.0
    if 0.30 < ph < 0.35: yy = 0.02
    elif 0.40 < ph < 0.43: yy = -0.03
    elif 0.43 < ph < 0.47: yy = 0.10
    elif 0.47 < ph < 0.50: yy = -0.05
    elif 0.62 < ph < 0.72: yy = 0.025
    ekg.append((xx, yy + 0.05))
ribbon("Lab_Dalga", ekg, 0.004, o, RIGHT_PZ, up_m, nz_m)
ribbon("Lab_Dalga", [(-0.17, -0.06), (-0.02, -0.06)], 0.012, o, RIGHT_PZ, up_m, nz_m)
ribbon("Lab_Kirmizi", [(0.04, -0.07), (0.14, -0.07)], 0.018, o, RIGHT_PZ, up_m, nz_m)
group("Led_Kirmizi_1")
bx("Lab_Led_Kirmizi", MX + 0.15, MX + 0.18, 0.825, 0.845, MDp - 0.105, MDp - 0.098)

# =====================================================================================================
# NUMUNE TÜPLERİ
# =====================================================================================================
TUBES = [  # (x, d, içerik, yön)
    (1.45, 1.30, "beden", 15.0),
    (2.62, 1.17, "beden2", -30.0),
    (-1.50, 1.60, "beyin", 0.0),
]
R_OUT, R_LIQ = 0.48, 0.40
Y_BASE, Y_TOP = 0.30, 1.98


def humanoid(m, cx, d, yaw, pose):
    k = mark()
    # baş, boyun
    sphere(m, (0, 1.63, 0), 0.095, 3, 8)
    cyl(m, (0, 1.50, 0), (0, 1.57, 0), 0.04, seg=6)
    # gövde (yassı altıgen prizma)
    kk = mark()
    cone(m, (0, 1.06, 0), (0, 1.49, 0), 0.13, 0.165, seg=6)
    scale_since(kk, (1.0, 1.0, 0.6), (0, 1.25, 0))
    kk = mark()
    cone(m, (0, 0.96, 0), (0, 1.07, 0), 0.12, 0.13, seg=6)
    scale_since(kk, (1.0, 1.0, 0.6), (0, 1.0, 0))
    # kollar
    if pose == 1:
        arms = [((-0.17, 1.46, 0), (-0.30, 1.30, 0.04), (-0.36, 1.12, 0.10)),
                ((0.17, 1.46, 0), (0.27, 1.25, -0.03), (0.30, 1.05, 0.02))]
        legs = [((-0.07, 0.98, 0), (-0.10, 0.73, 0.05), (-0.08, 0.50, 0.0)),
                ((0.07, 0.98, 0), (0.12, 0.75, 0.10), (0.07, 0.53, 0.02))]
    else:
        arms = [((-0.17, 1.46, 0), (-0.24, 1.21, 0.03), (-0.26, 0.99, 0.07)),
                ((0.17, 1.46, 0), (0.25, 1.22, 0.02), (0.29, 1.00, 0.05))]
        legs = [((-0.07, 0.98, 0), (-0.09, 0.73, 0.03), (-0.08, 0.49, 0.0)),
                ((0.07, 0.98, 0), (0.10, 0.75, 0.08), (0.08, 0.52, 0.02))]
    for a, b, c in arms:
        cyl(m, a, b, 0.04, seg=6)
        cyl(m, b, c, 0.034, seg=6)
        sphere(m, a, 0.045, 2, 6)
        sphere(m, c, 0.04, 2, 6)
    for a, b, c in legs:
        cyl(m, a, b, 0.055, seg=6)
        cyl(m, b, c, 0.045, seg=6)
        sphere(m, b, 0.05, 2, 6)
        box(m, c[0] - 0.035, c[0] + 0.035, c[1] - 0.04, c[1] + 0.0, c[2] - 0.02, c[2] + 0.09)
    transform(k, rot_y(yaw), P(cx, 0, d))


def brain(m, cx, d):
    k = mark()
    for (x, y, z, r) in ((-0.07, 1.20, 0.0, 0.12), (0.07, 1.20, 0.0, 0.12), (-0.06, 1.24, 0.07, 0.10),
                         (0.06, 1.24, 0.07, 0.10), (-0.05, 1.14, -0.08, 0.09), (0.05, 1.14, -0.08, 0.09),
                         (0.0, 1.09, -0.02, 0.08)):
        kk = mark()
        sphere(m, (x, y, z), r, 3, 8)
        scale_since(kk, (0.85, 0.8, 1.15), (x, y, z))
    cyl(m, (0, 1.05, -0.05), (0, 0.80, -0.04), 0.025, seg=6)
    transform(k, rot_y(0), P(cx, 0, d))


for n, (cx, d, kind, yaw) in enumerate(TUBES, 1):
    group(f"Tup_{n}")
    cyl("Lab_Koyu", P(cx, 0.0, d), P(cx, 0.24, d), R_OUT, seg=16)
    cyl("Lab_Celik", P(cx, 0.24, d), P(cx, 0.30, d), R_OUT + 0.02, seg=16)
    cyl("Lab_Celik", P(cx, Y_TOP, d), P(cx, Y_TOP + 0.05, d), R_OUT + 0.02, seg=16)
    cyl("Lab_Koyu", P(cx, Y_TOP + 0.05, d), P(cx, Y_TOP + 0.24, d), R_OUT, seg=16)
    dome("Lab_Celik", P(cx, Y_TOP + 0.24, d), 0.30, 3, 12)
    cyl("Lab_Koyu", P(cx, Y_TOP + 0.5, d), P(cx, Y_TOP + 0.62, d), 0.08, seg=8)
    for a in range(4):
        ang = math.pi / 4 + a * math.pi / 2
        px, pd = cx + (R_LIQ + 0.035) * math.cos(ang), d + (R_LIQ + 0.035) * math.sin(ang)
        cyl("Lab_Celik", P(px, Y_BASE, pd), P(px, Y_TOP, pd), 0.022, seg=5, caps=(False, False))
    # tavana çıkan borular
    tube("Lab_Boru", [P(cx, Y_TOP + 0.6, d), P(cx, 2.75, d), P(cx + 0.05, 3.1, d + 0.1), P(cx + 0.1, H, d + 0.2)], 0.05,
         seg=6, steps=4)
    tube("Lab_Kablo", [P(cx + 0.3, Y_TOP + 0.1, d), P(cx + 0.42, Y_TOP + 0.5, d - 0.05), P(cx + 0.35, H, d)], 0.02,
         seg=5, steps=4)
    # taban konsolu: küçük gösterge
    k = mark()
    bx("Lab_Koyu", -0.12, 0.12, 0.06, 0.2, -0.04, 0.0)
    transform(k, rot_y(0), P(cx, 0, d - R_OUT - 0.005))
    group("Tup_Isik")
    cyl("Lab_Serit", P(cx, 0.13, d), P(cx, 0.17, d), R_OUT + 0.005, seg=16, caps=(False, False))
    cyl("Lab_Serit", P(cx, Y_TOP + 0.14, d), P(cx, Y_TOP + 0.17, d), R_OUT + 0.005, seg=16, caps=(False, False))
    group(f"Tup_{n}_Sivi")
    cyl("Lab_Sivi", P(cx, Y_BASE, d), P(cx, Y_TOP - 0.06, d), R_LIQ, seg=18)
    group(f"Tup_{n}_Denek")
    if kind == "beyin":
        brain("Lab_Beyin", cx, d)
        for a in range(5):
            ang = 2 * math.pi * a / 5
            tube("Lab_Kablo", [P(cx + 0.06 * math.cos(ang), 1.26, d + 0.06 * math.sin(ang)),
                               P(cx + 0.12 * math.cos(ang), 1.55, d + 0.12 * math.sin(ang)),
                               P(cx + 0.2 * math.cos(ang), Y_TOP - 0.05, d + 0.2 * math.sin(ang))], 0.008, seg=4, steps=4)
    else:
        humanoid("Lab_Denek", cx, d, yaw, 1 if kind == "beden" else 2)
        # solunum hortumu ve elektrot kabloları tavandan başa
        hx, hd = cx, d - 0.09
        tube("Lab_Kablo", [P(cx + 0.1, Y_TOP - 0.05, d - 0.1), P(cx + 0.05, 1.85, d - 0.14), P(hx, 1.62, hd)], 0.016,
             seg=5, steps=4)
        for dx in (-0.06, 0.06):
            tube("Lab_Kablo", [P(cx + dx * 2, Y_TOP - 0.05, d), P(cx + dx, 1.8, d), P(cx + dx * 0.6, 1.71, d)], 0.006,
                 seg=4, steps=4)

# =====================================================================================================
# SUNUCU DOLAPLARI (doğu duvarı, ön yüz -x)
# =====================================================================================================
LED_GROUPS = {"Lab_Led_Yesil": ["Led_Yesil_1", "Led_Yesil_2", "Led_Yesil_3"],
              "Lab_Led_Kirmizi": ["Led_Kirmizi_1", "Led_Kirmizi_2"],
              "Lab_Led_Amber": ["Led_Amber_1", "Led_Amber_2"]}
leds = []  # (grup, mtl, x0, x1, y0, y1, d0, d1)


def led(mtl, x0, x1, y0, y1, d0, d1):
    leds.append((random.choice(LED_GROUPS[mtl]), mtl, x0, x1, y0, y1, d0, d1))


RACKS = [(1.78, 2.38), (2.42, 3.02)]
FX = 3.28  # ön yüz
for n, (d0, d1) in enumerate(RACKS, 1):
    group(f"Kabin_{n}")
    bx("Lab_Koyu", FX, W, 0, 2.1, d0, d1)
    bx("Lab_Celik", FX - 0.02, FX, 0, 2.1, d0, d0 + 0.03)
    bx("Lab_Celik", FX - 0.02, FX, 0, 2.1, d1 - 0.03, d1)
    bx("Lab_Celik", FX - 0.02, FX, 2.04, 2.1, d0, d1)
    bx("Lab_Celik", FX - 0.02, FX, 0, 0.08, d0, d1)
    y = 0.14
    while y < 1.95:
        hgt = random.choice((0.09, 0.09, 0.18))
        if y + hgt > 2.0:
            break
        bx("Lab_Siyah", FX - 0.015, FX, y + 0.008, y + hgt - 0.008, d0 + 0.04, d1 - 0.04)
        # havalandırma çizgileri
        if hgt > 0.1:
            for i in range(4):
                yy = y + 0.04 + i * 0.03
                bx("Lab_Koyu", FX - 0.02, FX - 0.015, yy, yy + 0.012, d0 + 0.25, d1 - 0.06)
        # LED sırası
        nled = random.randint(2, 6)
        for i in range(nled):
            mtl = random.choice(("Lab_Led_Yesil", "Lab_Led_Yesil", "Lab_Led_Yesil", "Lab_Led_Amber", "Lab_Led_Kirmizi"))
            dd = d0 + 0.07 + i * 0.035
            led(mtl, FX - 0.024, FX - 0.012, y + hgt / 2 - 0.01, y + hgt / 2 + 0.01, dd, dd + 0.02)
        y += hgt

# uyarı lambası (doğu duvarı)
BX, BY, BD = W, 1.92, 1.62
group("Isaret_Lambasi")
bx("Lab_Koyu", BX - 0.18, BX, BY - 0.06, BY, BD - 0.06, BD + 0.06)
cyl("Lab_Koyu", P(BX - 0.11, BY, BD), P(BX - 0.11, BY + 0.05, BD), 0.08, seg=10)
cyl("Lab_Celik", P(BX - 0.11, BY + 0.05, BD), P(BX - 0.11, BY + 0.06, BD), 0.075, seg=10)
group("Isaret_Lambasi_Kubbe")
cyl("Lab_Kirmizi", P(BX - 0.11, BY + 0.06, BD), P(BX - 0.11, BY + 0.14, BD), 0.065, seg=10, caps=(False, False))
dome("Lab_Kirmizi", P(BX - 0.11, BY + 0.14, BD), 0.065, 3, 10)

# =====================================================================================================
# KONTROL KONSOLU (arka duvar, batı yarısı; ekranlar pencereye bakar)
# =====================================================================================================
KX0, KX1, KD0, KD1 = -3.35, -1.30, 2.62, 3.18
group("Konsol")
bx("Lab_Celik", KX0, KX1, 0.74, 0.79, KD0, KD1)
bx("Lab_Koyu", KX0 + 0.04, KX0 + 0.5, 0.0, 0.74, KD0 + 0.05, KD1)
bx("Lab_Koyu", KX1 - 0.5, KX1 - 0.04, 0.0, 0.74, KD0 + 0.05, KD1)
for i, x0 in enumerate((KX0 + 0.1, KX1 - 0.45)):
    for j in range(3):  # çekmece hatları
        bx("Lab_Celik", x0, x0 + 0.35, 0.18 + j * 0.2, 0.2 + j * 0.2, KD0 + 0.04, KD0 + 0.05)
# eğik pano + klavye
k = mark()
box("Lab_Koyu", -0.95, 0.95, 0.0, 0.06, -0.14, 0.14)
transform(k, rot_x(14), P((KX0 + KX1) / 2, 0.80, KD0 + 0.2))
MONS = [(-2.85, 0.0), (-2.32, 0.0), (-1.79, 0.0)]
for mx, _ in MONS:
    bx("Lab_Koyu", mx - 0.25, mx + 0.25, 0.86, 1.22, KD1 - 0.2, KD1 - 0.12)
    bx("Lab_Koyu", mx - 0.03, mx + 0.03, 0.79, 0.86, KD1 - 0.16, KD1 - 0.13)
    bx("Lab_Koyu", mx - 0.1, mx + 0.1, 0.79, 0.805, KD1 - 0.22, KD1 - 0.08)
group("Konsol_Ekran")
for mx, _ in MONS:
    quad("Lab_Ekran", P(mx, 1.04, KD1 - 0.201), RIGHT_PZ, (0, 1, 0), 0.46, 0.32, (0, 0, 1))
group("Konsol_Dalga")
for n, (mx, _) in enumerate(MONS):
    o = P(mx, 1.04, KD1 - 0.204)
    if n == 1:
        # ortadaki ekran: rezonans halkası şeması + nabız çubukları
        ring = [(0.08 * math.cos(2 * math.pi * i / 16), 0.08 * math.sin(2 * math.pi * i / 16) + 0.03) for i in range(17)]
        ribbon("Lab_Dalga", ring, 0.006, o, RIGHT_PZ, (0, 1, 0), (0, 0, 1))
        for i in range(9):
            hh = 0.02 + 0.05 * abs(math.sin(i * 1.7))
            ribbon("Lab_Dalga", [(-0.18 + i * 0.045, -0.13), (-0.18 + i * 0.045, -0.13 + hh)], 0.01, o, RIGHT_PZ,
                   (0, 1, 0), (0, 0, 1))
        ribbon("Lab_Kirmizi", [(0.12, 0.11), (0.19, 0.11)], 0.015, o, RIGHT_PZ, (0, 1, 0), (0, 0, 1))
    else:
        for row in range(4):  # EEG: dört kanal
            pts = []
            for i in range(33):
                xx = -0.2 + 0.4 * i / 32
                yy = 0.1 - row * 0.065 + 0.018 * math.sin(i * (1.3 + row * 0.7) + n) * (1.6 if (i + row * 5) % 11 < 3 else 0.6)
                pts.append((xx, yy))
            ribbon("Lab_Dalga", pts, 0.003, o, RIGHT_PZ, (0, 1, 0), (0, 0, 1))
group("Konsol_Dugme")
cyl("Lab_Koyu", P(-1.55, 0.79, KD0 + 0.12), P(-1.55, 0.82, KD0 + 0.12), 0.06, seg=10)
cyl("Lab_Kirmizi", P(-1.55, 0.82, KD0 + 0.12), P(-1.55, 0.86, KD0 + 0.12), 0.045, seg=10)
for i in range(10):
    xx = -3.2 + i * 0.12
    led(random.choice(("Lab_Led_Yesil", "Lab_Led_Amber", "Lab_Led_Yesil", "Lab_Led_Kirmizi")),
        xx, xx + 0.03, 0.80, 0.815, KD0 + 0.06, KD0 + 0.08)

# tabela
group("Tabela")
bx("Lab_Siyah", -2.95, -1.65, 1.29, 1.52, DEP, DEP - 0.02)
group("Tabela_Yazi")
text_n("Lab_Kirmizi", "DENEY ALANI", P(-2.3, 1.405, DEP - 0.022), RIGHT_PZ, (0, 1, 0), 0.023, (0, 0, 1))

# sandalye
group("Sandalye")
CX, CD = -2.3, 2.12
for a in range(5):
    ang = 2 * math.pi * a / 5 + 0.3
    cyl("Lab_Koyu", P(CX, 0.07, CD), P(CX + 0.25 * math.cos(ang), 0.05, CD + 0.25 * math.sin(ang)), 0.018, seg=5)
    sphere("Lab_Koyu", P(CX + 0.25 * math.cos(ang), 0.03, CD + 0.25 * math.sin(ang)), 0.03, 2, 6)
cyl("Lab_Celik", P(CX, 0.07, CD), P(CX, 0.45, CD), 0.025, seg=6)
bx("Lab_Koyu", CX - 0.23, CX + 0.23, 0.45, 0.52, CD - 0.22, CD + 0.22)
k = mark()
box("Lab_Koyu", -0.21, 0.21, 0.0, 0.5, -0.03, 0.03)
transform(k, rot_x(-10), P(CX, 0.55, CD - 0.24))
cyl("Lab_Celik", P(CX, 0.5, CD - 0.2), P(CX, 0.62, CD - 0.25), 0.02, seg=5)

# radyasyon kasası
group("Radyasyon_Kasasi")
RX0, RX1, RD0, RD1, RH = -1.20, -0.52, 2.30, 2.78, 0.48
bx("Lab_Sari", RX0, RX1, 0.04, RH, RD0, RD1)
for y in (0.0, RH - 0.04):
    bx("Lab_Siyah", RX0 - 0.01, RX1 + 0.01, y, y + 0.05, RD0 - 0.01, RD1 + 0.01)
for x in (RX0 - 0.01, RX1 - 0.05):
    bx("Lab_Siyah", x, x + 0.06, 0.0, RH + 0.01, RD0 - 0.01, RD1 + 0.01)
icon_n("Lab_Siyah", RADYASYON, P((RX0 + RX1) / 2, RH + 0.012, (RD0 + RD1) / 2), (-1, 0, 0), (0, 0, 1), 0.04, (0, 1, 0))
icon_n("Lab_Siyah", RADYASYON, P((RX0 + RX1) / 2, 0.25, RD0 - 0.012), RIGHT_PZ, (0, 1, 0), 0.03, (0, 0, 1))
for x in (RX0 + 0.08, RX1 - 0.08):  # tutamaklar
    bx("Lab_Celik", x - 0.06, x + 0.06, RH, RH + 0.03, (RD0 + RD1) / 2 - 0.015, (RD0 + RD1) / 2 + 0.015)

# LED'ler kendi gruplarına
for g in sorted({l[0] for l in leds}):
    group(g)
    for gg, mtl, x0, x1, y0, y1, d0, d1 in leds:
        if gg == g:
            bx(mtl, x0, x1, y0, y1, d0, d1)


# --- Unity koordinatında kuruldu: OBJ için X'i aynala (içe aktarıcı geri çevirir), sarımı ters çevir ---
obj_builder.verts[:] = [(-v[0], v[1], v[2]) for v in obj_builder.verts]
obj_builder.norms[:] = [(-n[0], n[1], n[2]) for n in obj_builder.norms]
obj_builder.faces[:] = [(g, m, fv[::-1]) for g, m, fv in obj_builder.faces]

write_obj(NAME, MATERIALS, "Tools/generate_experiment_lab.py")
print("Not: X yukarıda OBJ için aynalandı; Unity'deki değerler script'teki değerlerle aynıdır.")
