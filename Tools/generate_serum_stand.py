"""Lazarus serum askısı (L-7 enjeksiyon modülü) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolySerumStand.obj + .mtl
Koltuğun yanına konan tekerlekli serum askısı: beş kollu taban, krom direk, tepede iki kancalı askı ve
direğe kelepçeli koyu lacivert enjeksiyon modülü. Modülün üstünde serum tüpünün oturduğu açık kap (üç
çubuklu tutucu), kabın ağzında ve modülün önünde mor ışıyan "L-7" yazısı: oyuncu eczanede yaptığı
"Serum L-7"nin buraya takılacağını anlasın diye. Modülün altından çıkan hortumu sahnede Cable çizer.
Ön yüz +Z; pivot zeminde, direğin dibi.

Gruplar:
  Govde      - taban, tekerlekler, direk, askı, kelepçe, modül gövdesi, tutucu çubukları
  Isik       - kabın ağız halkası + "L-7" yazısı + modülün LED şeridi (ışıyan malzeme)
  Ekran      - modülün küçük ekranı
Malzeme adları Lazarus cihazıyla aynı (Laz_*): Unity'de cihazın malzemeleri adla atanır.
Kullanım: python Tools/generate_serum_stand.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

NAME = "LowPolySerumStand"

MATERIALS = {
    "Laz_Gri":      ((0.62, 0.64, 0.66), 0.60, 80),
    "Laz_Koyu":     ((0.12, 0.13, 0.15), 0.25, 30),
    "Laz_Lacivert": ((0.10, 0.16, 0.32), 0.30, 40),
    "Laz_Isik":     ((0.75, 0.45, 1.00), 0.10, 10),
    "Laz_Ekran":    ((0.05, 0.08, 0.10), 0.80, 120),
}

POLE_R = 0.016
POLE_TOP = 1.95
# Modül: direğin önünde (+Z), kelepçeyle tutturulmuş
MX0, MX1 = -0.085, 0.085
MY0, MY1 = 1.02, 1.24
MZ0, MZ1 = 0.04, 0.17
CUP_C = (0.0, MY1, (MZ0 + MZ1) * 0.5)   # tutucunun tabanı (tüp buraya oturur)

group("Govde")
# beş kollu taban + tekerlekler
for k in range(5):
    a = math.radians(90 + 72 * k)
    tip = (0.26 * math.cos(a), 0.06, 0.26 * math.sin(a))
    cyl("Laz_Gri", (0, 0.08, 0), tip, 0.014, seg=6)
    cyl("Laz_Koyu", add(tip, (0, -0.035, 0)), add(tip, (0, 0.0, 0)), 0.012, seg=6)
    cyl("Laz_Koyu", add(tip, (-0.02, -0.035, 0)), add(tip, (0.02, -0.035, 0)), 0.028, seg=8)
cyl("Laz_Gri", (0, 0.05, 0), (0, 0.12, 0), 0.045, seg=10)
# direk
cyl("Laz_Gri", (0, 0.12, 0), (0, POLE_TOP, 0), POLE_R, seg=10)
cone("Laz_Gri", (0, POLE_TOP, 0), (0, POLE_TOP + 0.03, 0), POLE_R, 0.006, seg=10)
# tepede askı: iki kol, uçlarda kanca
for s in (-1, 1):
    end = (s * 0.22, POLE_TOP - 0.06, 0)
    cyl("Laz_Gri", (0, POLE_TOP - 0.06, 0), end, 0.008, seg=6)
    tube("Laz_Gri", [end, add(end, (0, -0.04, 0)), add(end, (-s * 0.02, -0.06, 0)), add(end, (-s * 0.035, -0.045, 0))], 0.004, seg=5)
# modül kelepçesi
cyl("Laz_Koyu", (0, MY0 + 0.05, 0), (0, MY0 + 0.17, 0), POLE_R + 0.012, seg=10)
box("Laz_Koyu", -0.03, 0.03, MY0 + 0.07, MY0 + 0.15, 0.0, MZ0)
# modül gövdesi
box("Laz_Lacivert", MX0, MX1, MY0, MY1, MZ0, MZ1)
box("Laz_Koyu", MX0 + 0.012, MX1 - 0.012, MY0 - 0.012, MY0, MZ0 + 0.015, MZ1 - 0.015)   # alt kapak
cyl("Laz_Koyu", (0, MY0 - 0.012, CUP_C[2]), (0, MY0 - 0.05, CUP_C[2]), 0.012, seg=8)     # hortum çıkışı
# tutucu: alt halka + üç çubuk (tüp aralarına oturur)
cyl("Laz_Koyu", CUP_C, add(CUP_C, (0, 0.012, 0)), 0.05, seg=14)
for k in range(3):
    a = math.radians(90 + 120 * k)
    px, pz = CUP_C[0] + 0.044 * math.cos(a), CUP_C[2] + 0.044 * math.sin(a)
    cyl("Laz_Gri", (px, MY1, pz), (px, MY1 + 0.10, pz), 0.005, seg=6, caps=(False, True))

group("Isik")
m = mark()
annulus((0, 0), 0.052, 0.043, 0.0, 0.010, 16, "Laz_Isik", "Laz_Isik", "Laz_Isik")
transform(m, rot_x(-90), add(CUP_C, (0, 0.10, 0)))
# önde "L-7" yazısı ve altında LED şeridi
pixel_text("Laz_Isik", "L-7", (0.0, MY1 - 0.055, MZ1 + 0.0015), (1, 0, 0), (0, 1, 0), 0.011)
box("Laz_Isik", MX0 + 0.02, MX1 - 0.02, MY0 + 0.022, MY0 + 0.030, MZ1, MZ1 + 0.002)

group("Ekran")
poly("Laz_Ekran", [(-0.055, MY0 + 0.045, MZ1 + 0.001), (0.055, MY0 + 0.045, MZ1 + 0.001),
                   (0.055, MY0 + 0.105, MZ1 + 0.001), (-0.055, MY0 + 0.105, MZ1 + 0.001)], (0, 0, 1))

PIVOTS["Oturma"] = (add(CUP_C, (0, 0.012, 0)), (0, 1, 0), "serum tüpünün tabanı buraya oturur (yukarıdan iner)")
PIVOTS["Hortum"] = ((0, MY0 - 0.05, CUP_C[2]), (0, -1, 0), "hortumun (Cable) başlangıcı")

write_obj(NAME, MATERIALS, "Tools/generate_serum_stand.py")
