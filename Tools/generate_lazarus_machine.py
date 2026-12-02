"""Lazarus Nöral Rezonans Cihazı (deney odası) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyLazarusMachine.obj + .mtl
Sekizgen bir kürsü üstünde yatar (50° geriye yatık) kayışlı deney koltuğu; koltuğun baş ucu dik duran
büyük rezonans halkasının içinden geçer. Halkanın içinde dönen ikinci bir halka, tepesinden teleskopik
kolla sarkan elektrotlu kask, iki yanda bakır sargılı rezonans bobinleri, sağ önde 4 sembol kadranlı
kontrol konsolu, sol önde beyin dalgası gösteren monitör. Ön yüz +Z (koltuğun ayak ucu), pivot zeminde
ortada. Ölçüler metre (yaklaşık 3.5 x 2.45 x 3.5).

Etkileşimli parçalar ayrı `g` grubu olarak yazılır; Unity her grubu ayrı alt nesne yapar:
  Platform        - iki kademeli sekizgen kürsü, basamak yüzlerinde sarı-siyah şerit, ızgara karolar
  Koltuk          - ayak, oturak, sırtlık, baş yastığı, bacak desteği, kolçaklar
  Kol_Kapak       - oturanın sağ kolçağındaki gizli bölmenin kapağı (arka kenarında X ekseninde açılır;
                    altında boş bölme var: Karantina Yetki Anahtarı B buraya konur)
  Kemer           - göğüs kayışı + tokası ("Kemer Bağı"; alınınca gizlenir)
  Kayislar        - bilek ve ayak bileği kayışları (sabit)
  Halka           - dış rezonans halkası, beşik ayağı, yayıcı yuvaları + izolatörler, LAZARUS plakası, kask kılıfı
  Halka_Ic        - dış halkanın içinde dönen halka (merkezde Z ekseni)
  Halka_Isik      - halkanın ön/arka yüzündeki ışık şeridi + LAZARUS yazısı (ışıyan malzeme takılabilir)
  Kask            - elektrotlu kask + teleskopik çubuk + kablolar (Y ekseninde aşağı kayıp başa iner)
  Konsol          - eğik üstlü kontrol masası, kadran tabanları (sembolsüz)
  Kadran_1..4     - sembol kadranlarının topuzları (panel normali etrafında 90°'lik adımlarla döner;
                    ibre 0°'de yukarıyı = Göz'ü gösterir, saat yönünde Spiral, Üçgen, Dalga)
  Konsol_Ekran    - konsolun durum ekranı (Unity'de sembol karoları ve "SENKRON HATASI" üstüne konur)
  Konsol_Dugme    - kırmızı onay düğmesi (panel normali boyunca basılır)
  Lambalar        - konsol lambaları (kırmızı/sarı/yeşil) + halka yayıcılarının kırmızı uçları
  Serum_Yuvasi    - konsolun dış yanındaki serum (L-7) tüp yuvası
  Monitor         - ayaklı monitör gövdesi
  Ekran_Dalga     - monitör ekranı ve iki kanallı beyin dalgası çizgisi
  Bobin_1, Bobin_2 - bakır sargılı rezonans bobinleri;  Bobin_Isik - tepelerindeki ışıyan çekirdekler
  Kablolar        - kürsü üstündeki kalın kablolar
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Döndürülecek/kaydırılacak parçaların
noktaları script sonunda Unity koordinatıyla yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir).
Kullanım: python Tools/generate_lazarus_machine.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

NAME = "LowPolyLazarusMachine"

# Malzemeler: sRGB renk, Ks, Ns (obj_builder.write_obj renk^2.2 yazar).
MATERIALS = {
    "Laz_Beyaz":    ((0.84, 0.85, 0.84), 0.35, 40),   # klinik beyaz paneller
    "Laz_Gri":      ((0.48, 0.50, 0.53), 0.55, 70),   # çelik
    "Laz_Koyu":     ((0.13, 0.14, 0.17), 0.25, 30),   # koyu gövde, iç yüzler
    "Laz_Lacivert": ((0.17, 0.24, 0.40), 0.30, 40),   # konsol, monitör çerçevesi
    "Laz_Deri":     ((0.24, 0.33, 0.40), 0.10, 15),   # koltuk döşemesi (soluk mavi-gri)
    "Laz_Kayis":    ((0.36, 0.24, 0.14), 0.15, 20),   # deri kayışlar
    "Laz_Toka":     ((0.75, 0.74, 0.68), 0.70, 90),   # tokalar
    "Laz_Sari":     ((0.93, 0.74, 0.12), 0.30, 30),   # tehlike şeridi
    "Laz_Bakir":    ((0.74, 0.43, 0.22), 0.70, 90),   # bobin sargıları, elektrot uçları
    "Laz_Izolator": ((0.86, 0.84, 0.78), 0.40, 50),   # seramik izolatörler
    "Laz_Isik":     ((0.40, 0.88, 1.00), 0.20, 20),   # camgöbeği ışık (Unity'de ışıyan yapılabilir)
    "Laz_Ekran":    ((0.03, 0.07, 0.06), 0.80, 120),  # ekran zemini
    "Laz_Dalga":    ((0.30, 1.00, 0.45), 0.20, 20),   # yeşil dalga çizgisi, yeşil lamba
    "Laz_Kirmizi":  ((0.90, 0.12, 0.08), 0.30, 30),   # lambalar, düğme
    "Laz_Cam":      ((0.10, 0.16, 0.20), 0.90, 150),  # kask vizörü
    "Laz_Kablo":    ((0.06, 0.06, 0.07), 0.10, 10),
}

# =====================================================================
# Ölçüler
YD = 0.18                      # kürsünün üst yüzü
REC = math.radians(50)         # sırtlığın yataydan açısı
D = (0.0, math.sin(REC), -math.cos(REC))   # sırtlık boyunca (başa doğru)
N = (0.0, math.cos(REC), math.sin(REC))    # sırtlığın ön yüz normali
X = (1.0, 0.0, 0.0)
HINGE_BACK = (0.0, 0.60, -0.22)            # sırtlığın oturakla birleştiği yer
HEAD = add(HINGE_BACK, add(mul(D, 0.84), mul(N, 0.16)))  # oturanın baş merkezi
RC = HEAD                                   # halka merkezi (baş halkanın tam ortasında)
RO, RI, RD = 1.0, 0.8, 0.24                 # halka dış / iç yarıçap, yarı derinlik
ZF, ZB = RC[2] + RD, RC[2] - RD             # halkanın ön / arka yüzü
TOWER_X, TOWER_Z = 1.15, -0.20              # bobinler (±X)

# =====================================================================
# --- Platform: iki kademeli sekizgen kürsü ---
group("Platform")


def octagon(r, y):
    return [(r * math.cos(math.radians(22.5 + 45 * k)), y, r * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]


R_STEP, R_TOP = 1.75, 1.55
extrude("Laz_Beyaz", octagon(R_STEP, 0.0), (0, 0.09, 0), caps=(False, True))
top = octagon(R_TOP, 0.09)
poly("Laz_Gri", [(p[0], YD, p[2]) for p in top], (0, 1, 0))
for k in range(8):  # üst kademenin yan yüzleri: sarı-siyah şerit
    p, q = top[k], top[(k + 1) % 8]
    u = norm(sub(q, p))
    L = math.sqrt(dot(sub(q, p), sub(q, p)))
    out = norm((p[0] + q[0], 0, p[2] + q[2]))
    stripes("Laz_Sari", "Laz_Koyu", p, u, (0, 1, 0), L, YD - 0.09, 0.09, out)
# ızgara karolar (resimdeki gibi koyu kare delikler)
APO = R_TOP * math.cos(math.radians(22.5)) - 0.14
for i in range(-7, 8):
    for j in range(-7, 8):
        x, z = i * 0.2, j * 0.2
        if any(x * math.cos(math.radians(45 * k)) + z * math.sin(math.radians(45 * k)) > APO for k in range(8)):
            continue
        poly("Laz_Koyu", [(x - 0.04, YD + 0.002, z - 0.04), (x + 0.04, YD + 0.002, z - 0.04),
                          (x + 0.04, YD + 0.002, z + 0.04), (x - 0.04, YD + 0.002, z + 0.04)], (0, 1, 0))

# --- Koltuk ---
group("Koltuk")
cyl("Laz_Gri", (0, YD, 0.05), (0, YD + 0.025, 0.05), 0.24, seg=16)
cone("Laz_Gri", (0, YD + 0.025, 0.05), (0, 0.45, 0.05), 0.11, 0.08, seg=12, caps=(False, False))
box("Laz_Gri", -0.28, 0.28, 0.44, 0.50, -0.26, 0.32)        # oturak çerçevesi
box("Laz_Deri", -0.27, 0.27, 0.50, 0.60, -0.24, 0.31)       # oturak minderi

# sırtlık + baş yastığı: yerel (x, y = N kalınlık, z = D boy), HINGE_BACK'te
m = mark()
box("Laz_Beyaz", -0.27, 0.27, -0.07, 0.0, 0.0, 0.74)        # kabuk
box("Laz_Deri", -0.25, 0.25, 0.0, 0.06, 0.03, 0.72)         # minder
box("Laz_Gri", -0.06, 0.06, -0.06, -0.01, 0.72, 0.78)       # bağlantı
box("Laz_Beyaz", -0.15, 0.15, -0.07, 0.0, 0.76, 0.92)       # baş yastığı kabuğu
box("Laz_Deri", -0.13, 0.13, 0.0, 0.07, 0.78, 0.91)         # baş yastığı
for s in (-1, 1):                                            # baş yastığının yan tutucuları
    x0, x1 = sorted((s * 0.13, s * 0.16))
    box("Laz_Beyaz", x0, x1, 0.0, 0.11, 0.79, 0.90)
group("Kemer")                                               # göğüs kayışı + toka
box("Laz_Kayis", -0.285, 0.285, -0.08, 0.075, 0.42, 0.48)
box("Laz_Toka", -0.045, 0.045, 0.075, 0.087, 0.405, 0.495)
box("Laz_Kayis", -0.025, 0.025, 0.087, 0.09, 0.43, 0.47)
group("Kayislar")                                            # bel kayışı
box("Laz_Kayis", -0.285, 0.285, -0.08, 0.075, 0.08, 0.13)
box("Laz_Toka", -0.04, 0.04, 0.075, 0.085, 0.07, 0.14)
transform(m, cols(X, N, D), HINGE_BACK)

# bacak desteği: yerel (x, y = M, z = E boy), oturağın ön kenarında
group("Koltuk")
LEG = math.radians(32)
E = (0.0, -math.sin(LEG), math.cos(LEG))
M = (0.0, math.cos(LEG), math.sin(LEG))
m = mark()
box("Laz_Gri", -0.22, 0.22, -0.05, 0.0, 0.0, 0.56)
box("Laz_Deri", -0.21, 0.21, 0.0, 0.06, 0.02, 0.52)
box("Laz_Gri", -0.21, 0.21, -0.05, 0.17, 0.56, 0.59)        # ayak plakası
group("Kayislar")                                            # ayak bileği kayışı
box("Laz_Kayis", -0.225, 0.225, -0.06, 0.075, 0.38, 0.43)
box("Laz_Toka", -0.04, 0.04, 0.075, 0.085, 0.37, 0.44)
transform(m, cols(X, M, E), (0.0, 0.55, 0.31))

# kolçaklar. OBJ -X = oturanın sağı (Unity'de +X): gizli bölmeli kolçak orada.
group("Koltuk")
for s in (-1, 1):
    for z0 in (-0.12, 0.15):                                 # direkler
        x0, x1 = sorted((s * 0.31, s * 0.37))
        box("Laz_Gri", x0, x1, 0.50, 0.66, z0, z0 + 0.06)
# sol kolçak (OBJ +X): dolu
box("Laz_Beyaz", 0.29, 0.39, 0.66, 0.76, -0.18, 0.28)
box("Laz_Deri", 0.295, 0.385, 0.76, 0.79, -0.17, 0.27)
# sağ kolçak (OBJ -X): ön kısmı dolu, arka kısmı üstü açık bölme
box("Laz_Beyaz", -0.39, -0.29, 0.66, 0.76, 0.08, 0.28)
box("Laz_Deri", -0.385, -0.295, 0.76, 0.79, 0.085, 0.27)
box("Laz_Beyaz", -0.39, -0.375, 0.66, 0.76, -0.18, 0.08, skip=("+z",))   # dış duvar
box("Laz_Beyaz", -0.305, -0.29, 0.66, 0.76, -0.18, 0.08, skip=("+z",))   # iç duvar
box("Laz_Beyaz", -0.375, -0.305, 0.66, 0.76, -0.18, -0.165)              # arka duvar
box("Laz_Beyaz", -0.375, -0.305, 0.66, 0.675, -0.165, 0.08, skip=("-y",))  # taban
poly("Laz_Koyu", [(-0.375, 0.676, -0.165), (-0.305, 0.676, -0.165), (-0.305, 0.676, 0.08), (-0.375, 0.676, 0.08)], (0, 1, 0))
poly("Laz_Koyu", [(-0.3745, 0.676, -0.165), (-0.3745, 0.76, -0.165), (-0.3745, 0.76, 0.08), (-0.3745, 0.676, 0.08)], (1, 0, 0))
poly("Laz_Koyu", [(-0.3055, 0.676, -0.165), (-0.3055, 0.76, -0.165), (-0.3055, 0.76, 0.08), (-0.3055, 0.676, 0.08)], (-1, 0, 0))
poly("Laz_Koyu", [(-0.375, 0.676, -0.1645), (-0.305, 0.676, -0.1645), (-0.305, 0.76, -0.1645), (-0.375, 0.76, -0.1645)], (0, 0, 1))
poly("Laz_Koyu", [(-0.375, 0.676, 0.0795), (-0.305, 0.676, 0.0795), (-0.305, 0.76, 0.0795), (-0.375, 0.76, 0.0795)], (0, 0, -1))
group("Kol_Kapak")
box("Laz_Deri", -0.392, -0.288, 0.76, 0.79, -0.182, 0.078)
box("Laz_Gri", -0.35, -0.33, 0.775, 0.792, 0.06, 0.08)       # tırnak
PIVOTS["Kol_Kapak"] = ((-0.34, 0.775, -0.182), (1, 0, 0), "menteşe arka kenarda, X ekseni (~100° yukarı açılır)")
group("Kayislar")                                             # bilek kayışları (kapağın önünde)
for s in (-1, 1):
    x0, x1 = sorted((s * 0.283, s * 0.397))
    box("Laz_Kayis", x0, x1, 0.655, 0.797, 0.14, 0.19)
    x0, x1 = sorted((s * 0.397, s * 0.405))
    box("Laz_Toka", x0, x1, 0.70, 0.75, 0.145, 0.185)

# --- Halka: beşik ayak + dış halka + yayıcılar + plaka ---
group("Halka")
cz0 = RC[2] - (RD + 0.02)
extrude("Laz_Beyaz", [(-0.72, YD, cz0), (0.72, YD, cz0), (0.48, 0.58, cz0), (-0.48, 0.58, cz0)],
        (0, 0, 2 * (RD + 0.02)), caps=(True, True))
stripes("Laz_Sari", "Laz_Koyu", (-0.6, YD + 0.04, cz0 + 2 * (RD + 0.02) + 0.002), (1, 0, 0), (0, 1, 0),
        1.2, 0.08, 0.07, (0, 0, 1))
annulus(RC, RO, RI, ZB, ZF, 32, "Laz_Beyaz", "Laz_Koyu", "Laz_Beyaz")
for k in range(8):                                            # dış yüzdeki koyu bantlar
    a = 22.5 + 45 * k
    annulus(RC, RO + 0.012, RO - 0.004, ZB - 0.006, ZF + 0.006, 2, "Laz_Koyu", "Laz_Koyu", "Laz_Koyu", a - 4, a + 4)

for a in (0, 50, 130, 180):                                   # yayıcılar: yuva + 3 izolatör + kırmızı uç
    m = mark()
    group("Halka")
    box("Laz_Koyu", -0.075, 0.075, RO - 0.02, RO + 0.07, -(RD + 0.02), RD + 0.02)
    y = RO + 0.07
    for k in range(3):
        cone("Laz_Izolator", (0, y, 0), (0, y + 0.035, 0), 0.055, 0.035, seg=10)
        cyl("Laz_Gri", (0, y + 0.035, 0), (0, y + 0.05, 0), 0.02, seg=8, caps=(False, False))
        y += 0.05
    group("Lambalar")
    cone("Laz_Kirmizi", (0, y, 0), (0, y + 0.04, 0), 0.03, 0.01, seg=8)
    transform(m, rot_z(a - 90), RC)

group("Halka")
box("Laz_Koyu", -0.24, 0.24, RC[1] + 0.875, RC[1] + 0.965, ZF, ZF + 0.012)   # LAZARUS plakası
KASK_Z = RC[2] - 0.20                                         # kask çubuğunun Z'si (iç halkanın arkasında)
cyl("Laz_Gri", (0, RC[1] + RI + 0.02, KASK_Z), (0, RC[1] + RI - 0.2, KASK_Z), 0.035, seg=10)  # kılıf

group("Halka_Isik")
annulus(RC, 0.865, 0.835, ZF, ZF + 0.006, 32, "Laz_Isik", "Laz_Isik", "Laz_Isik")
annulus(RC, 0.865, 0.835, ZB - 0.006, ZB, 32, "Laz_Isik", "Laz_Isik", "Laz_Isik")
pixel_text("Laz_Isik", "LAZARUS", (0, RC[1] + 0.92, ZF + 0.0125), (1, 0, 0), (0, 1, 0), 0.016)

# --- Halka_Ic: dönen iç halka + mıknatıs blokları ---
group("Halka_Ic")
annulus(RC, 0.785, 0.72, RC[2] - 0.08, RC[2] + 0.08, 32, "Laz_Gri", "Laz_Koyu", "Laz_Gri")
for k in range(8):
    m = mark()
    box("Laz_Bakir", -0.05, 0.05, 0.69, 0.725, -0.06, 0.06)
    box("Laz_Koyu", -0.06, 0.06, 0.70, 0.79, -0.085, -0.08)
    transform(m, rot_z(45 * k - 90 + 22.5), RC)
PIVOTS["Halka_Ic"] = (RC, (0, 0, 1), "Z ekseninde döner")

# --- Kask: yerel (x, y = D yukarı, z = N yüz), HELMET merkezinde ---
group("Kask")
HELMET = add(HINGE_BACK, add(mul(D, 0.97), mul(N, 0.16)))
MK = cols(X, D, N)
m = mark()
dome("Laz_Beyaz", (0, 0, 0), 0.165, nlat=4, nlon=14)
dome("Laz_Koyu", (0, 0, 0), 0.158, nlat=4, nlon=14, inside=True)
cyl("Laz_Koyu", (0, -0.03, 0), (0, 0.015, 0), 0.172, seg=14, caps=(False, False))
m2 = mark()                                                    # kenarın alt yüzü
annulus((0, 0), 0.172, 0.158, 0.0, 0.004, 14, "Laz_Koyu", "Laz_Koyu", "Laz_Koyu")
transform(m2, rot_x(90), (0, -0.03, 0))
box("Laz_Cam", -0.11, 0.11, -0.07, 0.03, 0.15, 0.18)          # vizör
for s in (-1, 1):                                             # kulaklıklar
    cyl("Laz_Koyu", (s * 0.16, -0.01, 0), (s * 0.2, -0.01, 0), 0.06, seg=12)
for phi, ths in ((30, range(0, 360, 45)), (62, range(22, 360, 90))):  # elektrotlar
    for th in ths:
        if phi == 30 and 60 < th < 120:                       # vizörün üstünü boş bırak
            continue
        d = (math.cos(math.radians(phi)) * math.cos(math.radians(th)), math.sin(math.radians(phi)),
             math.cos(math.radians(phi)) * math.sin(math.radians(th)))
        cyl("Laz_Gri", mul(d, 0.16), mul(d, 0.19), 0.013, seg=6)
        cyl("Laz_Bakir", mul(d, 0.19), mul(d, 0.198), 0.008, seg=6)
cyl("Laz_Koyu", (0, 0.155, 0), (0, 0.2, 0), 0.03, seg=10)     # üst bağlantı
transform(m, MK, HELMET)
HTOP = add(HELMET, mul(D, 0.2))
JOINT = (0.0, HTOP[1] + 0.06, KASK_Z)
cyl("Laz_Gri", (0, RC[1] + RI - 0.15, KASK_Z), JOINT, 0.022, seg=8)   # teleskopik çubuk
cyl("Laz_Koyu", (-0.035, JOINT[1], JOINT[2]), (0.035, JOINT[1], JOINT[2]), 0.03, seg=10)
cyl("Laz_Gri", JOINT, HTOP, 0.018, seg=8, caps=(False, False))
for s in (-1, 1):                                             # kasktan çubuğa kablolar
    a = add(HELMET, mat_apply(MK, (s * 0.09, 0.11, -0.1)))
    tube("Laz_Kablo", [a, add(a, mul(D, 0.08)), (s * 0.03, JOINT[1] + 0.08, KASK_Z - 0.03),
                       (s * 0.03, RC[1] + RI - 0.18, KASK_Z - 0.035)], 0.009, seg=6)
PIVOTS["Kask"] = ((0, RC[1] + RI, KASK_Z), (0, -1, 0), "aşağı kayar (~0.12 m başa oturur)")

# --- Konsol: eğik üstlü masa, sağ önde ---
group("Konsol")
CX0, CX1, CZ0, CZ1, CY_F, CY_B = 0.62, 1.22, 0.22, 0.70, 0.86, 1.06
extrude("Laz_Lacivert", [(CX0, YD, CZ1), (CX0, CY_F, CZ1), (CX0, CY_B, CZ0), (CX0, YD, CZ0)],
        (CX1 - CX0, 0, 0), caps=(True, True), cap_mtl="Laz_Beyaz")
box("Laz_Beyaz", CX0, CX1, CY_F - 0.06, CY_F, CZ1, CZ1 + 0.012)       # ön dudak
box("Laz_Koyu", CX0 + 0.02, CX1 - 0.02, YD, YD + 0.05, CZ1, CZ1 + 0.01)  # süpürgelik
for k in range(4):                                                     # havalandırma
    y = 0.36 + k * 0.07
    box("Laz_Koyu", CX0 + 0.1, CX1 - 0.1, y, y + 0.03, CZ1, CZ1 + 0.005)
TILT = math.atan2(CY_B - CY_F, CZ1 - CZ0)
V = (0.0, math.sin(TILT), -math.cos(TILT))
NN = (0.0, math.cos(TILT), math.sin(TILT))
P0 = ((CX0 + CX1) / 2, (CY_F + CY_B) / 2, (CZ0 + CZ1) / 2)
MP = cols(X, V, NN)
m = mark()
box("Laz_Koyu", -0.29, 0.29, -0.24, 0.24, 0.0, 0.012)               # panel plakası
DIAL_U, DIAL_V = (-0.225, -0.075, 0.075, 0.225), -0.04
# kadranların çevresinde sembol yok: hangi sembolün seçildiği yalnız konsol ekranında görünür
for u in DIAL_U:
    cyl("Laz_Gri", (u, DIAL_V, 0.012), (u, DIAL_V, 0.018), 0.036, seg=14)
box("Laz_Gri", -0.24, 0.24, 0.10, 0.22, 0.012, 0.026)                 # ekran çerçevesi
for u in (-0.22, -0.16, -0.10):                                       # lamba tabanları
    cyl("Laz_Gri", (u, -0.175, 0.012), (u, -0.175, 0.02), 0.02, seg=10)
cyl("Laz_Sari", (0.18, -0.175, 0.012), (0.18, -0.175, 0.022), 0.042, seg=14)  # düğme yakası
for k, u in enumerate(DIAL_U):                                        # kadran topuzları + ibre
    group(f"Kadran_{k + 1}")
    cyl("Laz_Koyu", (u, DIAL_V, 0.018), (u, DIAL_V, 0.045), 0.026, seg=12, cap_mtl="Laz_Gri")
    box("Laz_Beyaz", u - 0.004, u + 0.004, DIAL_V, DIAL_V + 0.024, 0.045, 0.047)
    box("Laz_Beyaz", u - 0.004, u + 0.004, DIAL_V + 0.024, DIAL_V + 0.04, 0.018, 0.024)
    PIVOTS[f"Kadran_{k + 1}"] = (add(P0, mat_apply(MP, (u, DIAL_V, 0))), NN, "panel normali etrafında 90° adım")
group("Konsol_Ekran")
poly("Laz_Ekran", [(-0.22, 0.115, 0.027), (0.22, 0.115, 0.027), (0.22, 0.205, 0.027), (-0.22, 0.205, 0.027)], (0, 0, 1))
group("Lambalar")
for u, mtl in ((-0.22, "Laz_Kirmizi"), (-0.16, "Laz_Sari"), (-0.10, "Laz_Dalga")):
    cone(mtl, (u, -0.175, 0.02), (u, -0.175, 0.035), 0.016, 0.009, seg=8)
group("Konsol_Dugme")
cyl("Laz_Kirmizi", (0.18, -0.175, 0.022), (0.18, -0.175, 0.04), 0.033, seg=14)
cone("Laz_Kirmizi", (0.18, -0.175, 0.04), (0.18, -0.175, 0.05), 0.033, 0.024, seg=14)
PIVOTS["Konsol_Dugme"] = (add(P0, mat_apply(MP, (0.18, -0.175, 0))), mul(NN, -1), "~0.012 m basılır")
transform(m, MP, P0)

# serum yuvası: konsolun dış yanında tutucu
group("Serum_Yuvasi")
SX, SY, SZ = CX1 + 0.09, 0.62, 0.46
box("Laz_Gri", CX1, SX - 0.03, SY + 0.0, SY + 0.10, SZ - 0.06, SZ + 0.06)
cyl("Laz_Gri", (SX, SY, SZ), (SX, SY + 0.03, SZ), 0.05, seg=14)
cyl("Laz_Koyu", (SX, SY + 0.03, SZ), (SX, SY + 0.031, SZ), 0.03, seg=12, caps=(False, True))
for k in range(3):
    a = math.radians(90 + 120 * k)
    px, pz = SX + 0.045 * math.cos(a), SZ + 0.045 * math.sin(a)
    cyl("Laz_Gri", (px, SY + 0.03, pz), (px, SY + 0.13, pz), 0.006, seg=6, caps=(False, False))
m = mark()
annulus((0, 0), 0.052, 0.042, 0.0, 0.012, 16, "Laz_Gri", "Laz_Gri", "Laz_Gri")
transform(m, rot_x(-90), (SX, SY + 0.13, SZ))
PIVOTS["Serum_Yuvasi"] = ((SX, SY + 0.031, SZ), (0, 1, 0), "tüpün oturacağı nokta (tüp yukarıdan iner)")

# --- Monitör: ayaklı, sol önde, odaya doğru 28° dönük ---
group("Monitor")
SCR = (-0.95, 1.50, 0.38)
MM = rot_y(28)
MOUNT = add(SCR, mat_apply(MM, (0, 0, -0.27)))
cyl("Laz_Koyu", (MOUNT[0], YD, MOUNT[2]), (MOUNT[0], YD + 0.02, MOUNT[2]), 0.10, seg=12)
cyl("Laz_Gri", (MOUNT[0], YD + 0.02, MOUNT[2]), (MOUNT[0], SCR[1], MOUNT[2]), 0.025, seg=8, caps=(False, True))
m = mark()
box("Laz_Lacivert", -0.30, 0.30, -0.21, 0.21, -0.07, 0.0)
box("Laz_Koyu", -0.20, 0.20, -0.14, 0.14, -0.22, -0.07)
cyl("Laz_Gri", (0, 0, -0.22), (0, 0, -0.27), 0.03, seg=8)
group("Ekran_Dalga")
poly("Laz_Ekran", [(-0.26, -0.17, 0.001), (0.26, -0.17, 0.001), (0.26, 0.17, 0.001), (-0.26, 0.17, 0.001)], (0, 0, 1))


def eeg(base, amp, seed):
    pts = []
    for i in range(61):
        x = -0.24 + 0.48 * i / 60
        y = base + amp * (0.5 * math.sin(i * 0.9 + seed) + 0.3 * math.sin(i * 2.3 + 2 * seed))
        if i % 15 == 7:  # Mira dalgası: keskin tepe
            y = base + amp * 2.2
        elif i % 15 == 8:
            y = base - amp * 1.6
        pts.append((x, y))
    return pts


strip2d("Laz_Dalga", eeg(0.07, 0.03, 0.0), 0.004, (0, 0, 0.002), (1, 0, 0), (0, 1, 0))
strip2d("Laz_Dalga", eeg(-0.07, 0.025, 1.7), 0.004, (0, 0, 0.002), (1, 0, 0), (0, 1, 0))
strip2d("Laz_Ekran", [(-0.24, 0.0), (0.24, 0.0)], 0.0015, (0, 0, 0.0015), (1, 0, 0), (0, 1, 0))
transform(m, MM, SCR)

# --- Bobinler ---
for idx, s in ((1, -1), (2, 1)):
    group(f"Bobin_{idx}")
    x, z = s * TOWER_X, TOWER_Z
    cyl("Laz_Koyu", (x, YD, z), (x, YD + 0.12, z), 0.20, seg=14)
    cyl("Laz_Gri", (x, YD + 0.12, z), (x, 1.36, z), 0.07, seg=10, caps=(False, False))
    for y in (0.41, 1.30):
        cyl("Laz_Koyu", (x, y, z), (x, y + 0.02, z), 0.15, seg=14)
    for k in range(10):
        y = 0.45 + k * 0.085
        cyl("Laz_Bakir", (x, y, z), (x, y + 0.055, z), 0.13, seg=14)
    for y in (1.36, 1.405):
        cone("Laz_Izolator", (x, y, z), (x, y + 0.035, z), 0.06, 0.04, seg=10)
        cyl("Laz_Gri", (x, y + 0.035, z), (x, y + 0.045, z), 0.025, seg=8, caps=(False, False))
    cone("Laz_Beyaz", (x, 1.45, z), (x, 1.53, z), 0.10, 0.22, seg=16, caps=(True, False))
    cone("Laz_Beyaz", (x, 1.53, z), (x, 1.61, z), 0.22, 0.10, seg=16, caps=(False, True))
    group("Bobin_Isik")
    cyl("Laz_Isik", (x, 1.61, z), (x, 1.70, z), 0.06, seg=10)
    cone("Laz_Isik", (x, 1.70, z), (x, 1.74, z), 0.06, 0.02, seg=10)

# --- Kablolar: kürsünün üstünde, beşik ayağa toplanır ---
group("Kablolar")
CY = YD + 0.028
CRADLE_F = RC[2] + RD + 0.02
for s in (-1, 1):
    tube("Laz_Kablo", [(s * (TOWER_X - 0.17), CY, TOWER_Z - 0.05), (s * 0.85, CY, -0.30),
                       (s * 0.62, CY, CRADLE_F - 0.03)], 0.028, seg=8)
tube("Laz_Kablo", [(CX0 + 0.12, CY, CZ0 + 0.02), (0.62, CY, 0.05), (0.42, CY, -0.25), (0.36, CY, CRADLE_F - 0.03)], 0.024, seg=8)
tube("Laz_Kablo", [(MOUNT[0] + 0.06, CY, MOUNT[2] - 0.06), (-0.72, CY, -0.05), (-0.44, CY, -0.28),
                   (-0.36, CY, CRADLE_F - 0.03)], 0.02, seg=8)

write_obj(NAME, MATERIALS, "Tools/generate_lazarus_machine.py")
