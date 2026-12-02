"""Isıtma dolabının (Scene06, medical_equipment_003_Acilir) iç parçaları: Assets/Models/LowPolyFirinIci.obj

Dolabın kendi yerel çerçevesinde (dolabın köküne (0,0,0) konur): ön +Z (cam kapak), yukarı +Y. İç bölme ölçüleri
sahneden ölçüldü (gövdenin iç yüzleri): x -0.421..0.406, z -0.379..0.279 (arka..kapak), alt göz y 0.751..1.324,
raf 1.324..1.344, üst göz 1.344..1.917. Unity OBJ içe aktarıcısı X'i ters çevirir; bölme neredeyse simetrik olduğundan
merkez x'i ters işaretle yazılır (CX).

Gruplar:
  Kaplama        paslanmaz iç kaplama (arka, yanlar, tavan, taban, raf kaplaması)
  Izgara         üst gözde rafın üstündeki tel ızgara (ürün bunun üstüne oturur: y IZGARA_UST)
  Fan            arka duvarda yuvarlak fan ızgarası
  Rezistans_Ust  üst gözün tavanındaki kıvrımlı rezistans (ısınınca kızarır)
  Rezistans_Alt  alt gözün tabanındaki rezistans
  Lamba          üst gözde arka-sol köşedeki lamba yuvası
  Lamba_Cam      lambanın camı (ısınırken yanar)

Elle düzenleme; bu script'i değiştirip yeniden çalıştır:  python Tools/generate_oven_interior.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: F401,F403

MATERIALS = {
    "Celik": ((0.74, 0.76, 0.78), 0.6, 60),
    "CelikKoyu": ((0.42, 0.44, 0.46), 0.5, 40),
    "Rezistans": ((0.22, 0.2, 0.2), 0.3, 20),
    "LambaCam": ((1.0, 0.86, 0.6), 0.6, 60),
}

X0, X1 = -0.421, 0.406
CX = -(X0 + X1) / 2          # OBJ'de X ters: Unity'deki merkez -CX
HW = (X1 - X0) / 2 - 0.004   # yarı genişlik (kaplamanın iç yüzü)
Z0, Z1 = -0.379, 0.279       # arka, ön (kapak iç yüzü)
Y0, YS0, YS1, Y1 = 0.751, 1.324, 1.344, 1.917
T = 0.004                    # kaplama kalınlığı
IZGARA_UST = YS1 + 0.016

group("Kaplama")
box("Celik", CX - HW - T, CX - HW, Y0, Y1, Z0, Z1 - 0.01)          # yan
box("Celik", CX + HW, CX + HW + T, Y0, Y1, Z0, Z1 - 0.01)          # yan
box("Celik", CX - HW, CX + HW, Y0, Y1, Z0, Z0 + T)                 # arka
box("Celik", CX - HW, CX + HW, Y1 - T, Y1, Z0, Z1 - 0.01)          # tavan
box("Celik", CX - HW, CX + HW, Y0, Y0 + T, Z0, Z1 - 0.01)          # taban
box("Celik", CX - HW, CX + HW, YS0 - 0.002, YS1 + 0.002, Z0, Z1 - 0.01)  # raf
# raf kenarlarında küçük kulaklar (ızgara rayları)
for s in (-1, 1):
    box("CelikKoyu", CX + s * (HW - 0.012) - 0.006, CX + s * (HW - 0.012) + 0.006, YS1, YS1 + 0.012, Z0 + 0.02, Z1 - 0.04)

group("Izgara")
r = 0.0035
zA, zB = Z0 + 0.04, Z1 - 0.05
xa, xb = CX - HW + 0.03, CX + HW - 0.03
y = IZGARA_UST - r
for x in (xa, xb):
    cyl("CelikKoyu", (x, y, zA), (x, y, zB), r, seg=6)
for z in (zA, zB):
    cyl("CelikKoyu", (xa, y, z), (xb, y, z), r, seg=6)
n = 13
for i in range(n):
    x = xa + (xb - xa) * (i + 0.5) / n
    cyl("CelikKoyu", (x, y, zA), (x, y, zB), r * 0.8, seg=6)

group("Fan")
fy, fz, fr = (YS1 + Y1) / 2 + 0.02, Z0 + T + 0.006, 0.13
annulus((CX, fy), fr, fr - 0.012, fz - 0.004, fz + 0.004, 16, "CelikKoyu", "CelikKoyu", "CelikKoyu")
annulus((CX, fy), fr * 0.62, fr * 0.62 - 0.008, fz - 0.003, fz + 0.003, 14, "CelikKoyu", "CelikKoyu", "CelikKoyu")
annulus((CX, fy), 0.03, 0.0, fz - 0.002, fz + 0.008, 10, "CelikKoyu", "CelikKoyu", "CelikKoyu")
for i in range(8):
    a = math.radians(i * 45 + 22.5)
    p0 = (CX + math.cos(a) * 0.03, fy + math.sin(a) * 0.03, fz)
    p1 = (CX + math.cos(a) * (fr - 0.008), fy + math.sin(a) * (fr - 0.008), fz)
    cyl("CelikKoyu", p0, p1, 0.003, seg=5)


def coil(y, z_back, z_front, width, loops, rad):
    """Kıvrımlı (serpantin) rezistans: arkadan girer, x boyunca gidip gelir."""
    pts = [(CX - width / 2, y, z_back - 0.002)]
    for i in range(loops):
        z = z_back + 0.02 + (z_front - z_back - 0.04) * i / max(loops - 1, 1)
        xs = (CX - width / 2, CX + width / 2) if i % 2 == 0 else (CX + width / 2, CX - width / 2)
        pts += [(xs[0], y, z), (xs[1], y, z)]
    pts.append((pts[-1][0], y, z_back - 0.002))
    for a, b in zip(pts, pts[1:]):
        if abs(a[0] - b[0]) + abs(a[2] - b[2]) > 1e-4:
            cyl("Rezistans", a, b, rad, seg=6, caps=(True, True))
    for p in pts[1:-1]:  # dirsekler
        dome("Rezistans", p, rad * 1.05, nlat=2, nlon=6)


group("Rezistans_Ust")
coil(Y1 - 0.03, Z0 + T, Z1 - 0.06, (HW * 2) * 0.82, 5, 0.006)

group("Rezistans_Alt")
coil(Y0 + 0.03, Z0 + T, Z1 - 0.06, (HW * 2) * 0.82, 5, 0.006)

group("Lamba")
lx, ly, lz = CX + HW - 0.06, Y1 - 0.055, Z0 + T + 0.02
box("CelikKoyu", lx - 0.035, lx + 0.035, ly - 0.025, ly + 0.025, Z0 + T, lz + 0.006)
group("Lamba_Cam")
box("LambaCam", lx - 0.026, lx + 0.026, ly - 0.017, ly + 0.017, lz + 0.006, lz + 0.012)

PIVOTS["Izgara"] = ((CX, IZGARA_UST, (zA + zB) / 2), (0, 1, 0), "ızgaranın üstü (ürün buraya oturur)")
write_obj("LowPolyFirinIci", MATERIALS, "Tools/generate_oven_interior.py")
