"""Izgara şifre konsolu (Scene09) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyGridConsole.obj + .mtl
Ayakta duran çelik konsol: alçak kaide, gövde, üstte izleyiciye doğru ~33° eğik panel. Panelde 5x5 tuş ızgarası
(sütunlar soldan sağa A-E, satırlar yukarıdan aşağı 1-5; harfler ızgaranın üstünde, rakamlar solunda), panelin
ortasında. Şifre Unity'de GridCodePanel'de verilir (tuş malzemesi model içe aktarıcısında ışıyan malzemeye bağlanır).
Ön yüz +Z; pivot zeminde, kaidenin ortası.

Gruplar (Unity her grubu ayrı alt nesne yapar):
  Govde          - kaide, gövde, eğik panel, ızgara plakası, harfler, rakamlar
  Tus_A1..Tus_E5 - tuşlar (panel normali boyunca basılır)
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Panel normali ve köşesi script sonunda
Unity koordinatıyla yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir: önden bakınca izleyicinin sağı
OBJ'de +X, Unity'de yerel -X).
Kullanım: python Tools/generate_grid_console.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

NAME = "LowPolyGridConsole"

MATERIALS = {
    "Izg_Govde": ((0.33, 0.36, 0.39), 0.45, 60),   # boyalı çelik
    "Izg_Panel": ((0.19, 0.21, 0.23), 0.40, 50),   # panel yüzü
    "Izg_Koyu":  ((0.08, 0.09, 0.10), 0.30, 30),   # ızgara plakası, çerçeveler, menfezler
    "Izg_Yazi":  ((0.90, 0.91, 0.87), 0.10, 10),   # harf / rakam / ok baskısı
    "Izg_Sari":  ((0.93, 0.74, 0.12), 0.30, 30),   # kaide şeridi
    "Izg_Tus":   ((0.80, 0.81, 0.80), 0.30, 40),   # tuşlar (Unity'de ışıyan malzeme)
}

COLS = "ABCDE"
ROWS = 5

# Eğik panelin profili (z, y): ön üst kenar F1'den arka üst kenar B1'e
FZ, FY = 0.25, 0.86
BZ, BY = -0.25, 1.18
HW = 0.32                         # panel yarı genişlik
F1 = (0.0, FY, FZ)
_run, _rise = FZ - BZ, BY - FY
PL = math.hypot(_run, _rise)      # panel boyu (eğim boyunca)
U = (1.0, 0.0, 0.0)               # panel sağı (izleyicinin sağı)
V = (0.0, _rise / PL, -_run / PL)  # panel yukarısı (arkaya doğru)
N = cross(U, V)                   # panel normali (yukarı-öne)
M = cols(U, V, N)

# Izgara
PITCH, KEY = 0.068, 0.056
GRID_U0 = 0.02                    # ızgara merkezinin u'su (solda rakamlara yer)
GRID_V_TOP = 0.45                 # 1. satırın üst kenarı (ızgara + harfler panelde ortalı)
PLATE_H = 0.004
KEY_H0, KEY_H1 = PLATE_H, 0.018


def col_u(c):
    return GRID_U0 + (c - 2) * PITCH


def row_v(r):  # r = 0 en üst satır (1)
    return GRID_V_TOP - PITCH / 2 - r * PITCH


def on_panel(build):
    """build() panelin yerel çerçevesinde (x=u, y=v, z=h) kurar; sonra panele taşınır."""
    m = mark()
    build()
    transform(m, M, F1)


# --- Govde ---
group("Govde")
box("Izg_Koyu", -0.31, 0.31, 0.0, 0.06, -0.25, 0.23)              # kaide
box("Izg_Sari", -0.29, 0.29, 0.012, 0.048, 0.23, 0.236, skip=("-z",))  # kaidenin ön şeridi
box("Izg_Govde", -0.27, 0.27, 0.06, 0.80, -0.22, 0.16)              # gövde
for k in range(4):                                                  # ön menfez yarıkları
    y = 0.36 + k * 0.07
    box("Izg_Koyu", -0.17, 0.17, y, y + 0.03, 0.16, 0.166, skip=("-z",))
box("Izg_Koyu", -0.22, 0.22, 0.10, 0.13, 0.16, 0.166, skip=("-z",))  # tekme lastiği

# eğik üst kutu: profil X boyunca uzatılır
prof = [(-HW, 0.80, FZ), (-HW, FY, FZ), (-HW, BY, BZ), (-HW, 0.80, BZ)]
extrude("Izg_Govde", prof, (2 * HW, 0, 0))
# panel yüzü (üst eğik yüzün hemen üstünde, kenarlarda 1 cm pay)
on_panel(lambda: box("Izg_Panel", -HW + 0.012, HW - 0.012, 0.012, PL - 0.012, 0.0, 0.002, skip=("-z",)))


def grid_plate():
    u0, u1 = col_u(0) - PITCH / 2 - 0.012, col_u(4) + PITCH / 2 + 0.012
    v0, v1 = row_v(4) - PITCH / 2 - 0.012, GRID_V_TOP + 0.012
    box("Izg_Koyu", u0, u1, v0, v1, 0.0, PLATE_H, skip=("-z",))
    # harfler (sütun başları) ve rakamlar (satır başları)
    px = 0.0058
    for c, ch in enumerate(COLS):
        pixel_text("Izg_Yazi", ch, (col_u(c), GRID_V_TOP + 0.038, 0.0025), (1, 0, 0), (0, 1, 0), px)
    for r in range(ROWS):
        pixel_text("Izg_Yazi", str(r + 1), (u0 - 0.028, row_v(r), 0.0025), (1, 0, 0), (0, 1, 0), px)


on_panel(grid_plate)

# --- tuşlar ---
for r in range(ROWS):
    for c, ch in enumerate(COLS):
        group(f"Tus_{ch}{r + 1}")
        u, v = col_u(c), row_v(r)
        on_panel(lambda u=u, v=v: box("Izg_Tus", u - KEY / 2, u + KEY / 2, v - KEY / 2, v + KEY / 2, KEY_H0, KEY_H1, skip=("-z",)))

write_obj(NAME, MATERIALS, "Tools/generate_grid_console.py")
n_unity = (-N[0] + 0.0, N[1], N[2])
print(f"Panel normali (Unity yerel): ({n_unity[0]:.4f}, {n_unity[1]:.4f}, {n_unity[2]:.4f}); "
      f"eğim {math.degrees(math.atan2(_rise, _run)):.1f}°; ön üst kenar (0, {FY}, {FZ}); panel boyu {PL:.4f}")
