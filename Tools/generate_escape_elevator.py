"""Tahliye (kaçış) asansörü - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyEscapeElevator.obj + .mtl
Duvara gömülü servis asansörü: 2.8 x 3.0 m'lik duvar parçası (0.22 kalın, ortasında kapı boşluğu),
çıkıntılı çelik kasa, kat göstergesi, üstte yeşil "TAHLİYE" tabelası ve iki döner uyarı lambası, sağda
kimlik okuyuculu çağrı paneli, önde sarı-siyah eşik, iki kanatlı sürgülü kapı ve arkasında kabin.
Ön yüz +Z; pivot duvarın ön yüzünde, kapı boşluğunun altında ortada (zemin). Duvar parçası odanın
duvarının yerine konur; kabin duvarın arkasında kalır (portal/KapiArkasi katmanına alınabilir).

Etkileşimli parçalar ayrı `g` grubu olarak yazılır; Unity her grubu ayrı alt nesne yapar:
  Duvar           - kapı boşluklu duvar parçası
  Kasa            - çelik kasa, boşluk kaplamaları, gösterge çerçevesi, çağrı paneli plakası
  Esik            - içerideki çelik eşik + önündeki sarı-siyah zemin şeridi
  Kapi_Sol/Sag    - sürgülü kanatlar (duvarın arkasında; açılınca X boyunca duvarın içine kayar)
  Gosterge        - kat göstergesi ekranı: ok + "B3" (ışıyan malzeme takılabilir)
  Tabela          - yeşil TAHLİYE ışıklı tabelası
  Isaret_Lambasi  - kasanın iki üst köşesindeki turuncu uyarı lambaları
  Kimlik_Okuyucu  - kimlik (bileklik / Seviye-3 kart) okuyucusu; kart buraya bırakılır
  Okuyucu_Led     - okuyucunun durum LED'i (kırmızı; doğru kimlikte yeşil malzemeye çevrilir)
  Cagri_Dugmesi   - çağrı düğmesi (Z boyunca basılır)
  Kabin           - kabin: içe bakan duvarlar, tırabzan, dışı koyu kabuk
  Kabin_Isik      - kabin tavan ışığı
  Kabin_Panel     - kabin içi kat düğmeleri paneli
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Hareket noktaları/yönleri script sonunda
Unity koordinatıyla yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir).
Kullanım: python Tools/generate_escape_elevator.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

NAME = "LowPolyEscapeElevator"

MATERIALS = {
    "Ase_Duvar":   ((0.70, 0.72, 0.70), 0.10, 10),   # beton duvar
    "Ase_Celik":   ((0.60, 0.62, 0.64), 0.70, 90),   # fırçalanmış çelik
    "Ase_Koyu":    ((0.12, 0.13, 0.15), 0.25, 30),   # koyu metal, kabin dışı
    "Ase_Sari":    ((0.93, 0.74, 0.12), 0.30, 30),   # tehlike şeridi
    "Ase_Ekran":   ((0.04, 0.03, 0.03), 0.80, 120),  # gösterge zemini
    "Ase_Amber":   ((1.00, 0.55, 0.10), 0.20, 20),   # gösterge yazısı, uyarı lambaları
    "Ase_Yesil":   ((0.12, 0.62, 0.30), 0.20, 20),   # TAHLİYE tabelası
    "Ase_Beyaz":   ((0.95, 0.96, 0.94), 0.20, 20),   # tabela yazısı
    "Ase_Okuyucu": ((0.16, 0.22, 0.30), 0.60, 80),   # okuyucu camı
    "Ase_Led":     ((0.95, 0.10, 0.08), 0.20, 20),   # durum LED'i
    "Ase_Panel":   ((0.80, 0.80, 0.77), 0.30, 40),   # kabin iç panelleri
    "Ase_Zemin":   ((0.25, 0.26, 0.27), 0.20, 20),   # kabin zemini (lastik)
    "Ase_Isik":    ((1.00, 0.97, 0.88), 0.10, 10),   # tavan ışığı
}

# Ölçüler
WW, WH, WT = 1.40, 3.00, 0.22        # duvar yarı genişlik, yükseklik, kalınlık (z -WT..0)
OW, OH = 0.55, 2.20                  # boşluk yarı genişlik, yükseklik
LN = 0.02                            # boşluk kaplaması kalınlığı
DZ0, DZ1 = -0.29, -0.25              # kapı kanatlarının z aralığı (duvarın hemen arkası)
DH = 2.18                            # kapı yüksekliği
KX, KZ0, KZ1, KH = 0.80, -1.90, -0.34, 2.45   # kabin iç yarı genişlik, z aralığı, iç yükseklik

# --- Duvar ---
group("Duvar")
box("Ase_Duvar", -WW, -OW, 0, WH, -WT, 0)
box("Ase_Duvar", OW, WW, 0, WH, -WT, 0)
box("Ase_Duvar", -OW, OW, OH, WH, -WT, 0, skip=("+x", "-x"))

# --- Kasa: pervazlar, başlık, boşluk kaplaması ---
group("Kasa")
JW = 0.72
box("Ase_Celik", -JW, -OW, 0, OH, 0, 0.06)
box("Ase_Celik", OW, JW, 0, OH, 0, 0.06)
box("Ase_Celik", -JW, JW, OH, 2.62, 0, 0.06)
box("Ase_Celik", -OW, -OW + LN, 0, OH, -WT, 0)
box("Ase_Celik", OW - LN, OW, 0, OH, -WT, 0)
box("Ase_Celik", -OW, OW, OH - LN, OH, -WT, 0)
box("Ase_Koyu", -0.22, 0.22, 2.30, 2.52, 0.06, 0.07)          # gösterge çerçevesi
for s in (-1, 1):                                              # pervazlarda koyu çizgi
    x0, x1 = sorted((s * 0.60, s * 0.615))
    box("Ase_Koyu", x0, x1, 0.05, OH - 0.05, 0.06, 0.063)
box("Ase_Celik", 0.82, 1.12, 0.95, 1.65, 0, 0.015)            # çağrı paneli plakası
box("Ase_Koyu", 0.87, 1.07, 1.28, 1.56, 0.015, 0.06)          # okuyucu gövdesi

# --- Gösterge: ok + B3 ---
group("Gosterge")
poly("Ase_Ekran", [(-0.20, 2.32, 0.0705), (0.20, 2.32, 0.0705), (0.20, 2.50, 0.0705), (-0.20, 2.50, 0.0705)], (0, 0, 1))
pixel_icon("Ase_Amber", "Ok", (-0.11, 2.41, 0.071), (1, 0, 0), (0, 1, 0), 0.024)
pixel_text("Ase_Amber", "B3", (0.07, 2.41, 0.071), (1, 0, 0), (0, 1, 0), 0.024)

# --- Tabela ---
group("Tabela")
box("Ase_Yesil", -0.50, 0.50, 2.66, 2.94, 0.0, 0.07)
pixel_text("Ase_Beyaz", "TAHLİYE", (0.0, 2.785, 0.0705), (1, 0, 0), (0, 1, 0), 0.026)

# --- Uyarı lambaları ---
group("Isaret_Lambasi")
for s in (-1, 1):
    x = s * 0.64
    cyl("Ase_Koyu", (x, 2.62, 0.03), (x, 2.65, 0.03), 0.055, seg=12)
    cone("Ase_Amber", (x, 2.65, 0.03), (x, 2.73, 0.03), 0.045, 0.035, seg=12)
    cone("Ase_Amber", (x, 2.73, 0.03), (x, 2.76, 0.03), 0.035, 0.012, seg=12)

# --- Kimlik okuyucu + LED + çağrı düğmesi ---
group("Kimlik_Okuyucu")
poly("Ase_Okuyucu", [(0.89, 1.31, 0.0605), (1.05, 1.31, 0.0605), (1.05, 1.47, 0.0605), (0.89, 1.47, 0.0605)], (0, 0, 1))
box("Ase_Celik", 0.92, 1.02, 1.355, 1.425, 0.0605, 0.062)    # kart simgesi
box("Ase_Koyu", 0.93, 0.96, 1.37, 1.41, 0.062, 0.0625)
pixel_text("Ase_Beyaz", "ID", (0.97, 1.505, 0.0605), (1, 0, 0), (0, 1, 0), 0.008)
PIVOTS["Kimlik_Okuyucu"] = ((0.97, 1.39, 0.06), (0, 0, 1), "okuyucunun önü (kart buraya bırakılır)")
group("Okuyucu_Led")
cyl("Ase_Led", (1.035, 1.53, 0.06), (1.035, 1.53, 0.068), 0.01, seg=8)
group("Kasa")
cyl("Ase_Koyu", (0.97, 1.12, 0.015), (0.97, 1.12, 0.025), 0.05, seg=16)
group("Cagri_Dugmesi")
cyl("Ase_Amber", (0.97, 1.12, 0.025), (0.97, 1.12, 0.042), 0.038, seg=16)
pixel_icon("Ase_Koyu", "Ok", (0.97, 1.12, 0.0425), (1, 0, 0), (0, 1, 0), 0.008)
PIVOTS["Cagri_Dugmesi"] = ((0.97, 1.12, 0.025), (0, 0, -1), "~0.01 m basılır")

# --- Eşik: içeride çelik, önde sarı-siyah ---
group("Esik")
box("Ase_Celik", -OW + LN, OW - LN, 0, 0.012, KZ1 - 0.0, 0, skip=("-y",))
poly("Ase_Koyu", [(-OW + LN, 0.0125, -0.275), (OW - LN, 0.0125, -0.275), (OW - LN, 0.0125, -0.265), (-OW + LN, 0.0125, -0.265)], (0, 1, 0))
stripes("Ase_Sari", "Ase_Koyu", (-JW, 0.004, 0.35), (1, 0, 0), (0, 0, -1), 2 * JW, 0.35, 0.10, (0, 1, 0))
box("Ase_Koyu", -JW, JW, 0, 0.004, 0.35, 0.37, skip=("-y",))

# --- Kapı kanatları ---
for name, s in (("Kapi_Sol", -1), ("Kapi_Sag", 1)):
    group(name)
    x0, x1 = sorted((0.0, s * (OW - LN + 0.01)))
    box("Ase_Celik", x0, x1, 0.012, DH, DZ0, DZ1)
    ex0, ex1 = sorted((0.0, s * 0.012))
    box("Ase_Koyu", ex0, ex1, 0.012, DH, DZ0 - 0.002, DZ1 + 0.002)        # orta conta
    a0, a1 = sorted((s * 0.02, s * (OW - 0.05)))
    stripes("Ase_Sari", "Ase_Koyu", (a0, 1.0, DZ1 + 0.001), (1, 0, 0), (0, 1, 0), a1 - a0, 0.09, 0.07, (0, 0, 1))
    for y in (0.3, 1.75):                                                 # yatay oluklar
        box("Ase_Koyu", a0, a1, y, y + 0.012, DZ1, DZ1 + 0.002)
    PIVOTS[name] = ((s * (OW - LN) / 2, DH / 2, (DZ0 + DZ1) / 2), (s, 0, 0), f"açılınca bu yönde {OW - LN + 0.01:.2f} m kayar")

# --- Kabin ---
group("Kabin")
box("Ase_Koyu", -KX - 0.04, KX + 0.04, -0.04, KH + 0.04, KZ0 - 0.04, KZ1 + 0.04, skip=("+z",))  # dış kabuk
for x0, x1 in ((-KX - 0.04, -OW + LN), (OW - LN, KX + 0.04)):            # kabuğun ön yüzü
    poly("Ase_Koyu", [(x0, -0.04, KZ1 + 0.04), (x1, -0.04, KZ1 + 0.04), (x1, KH + 0.04, KZ1 + 0.04), (x0, KH + 0.04, KZ1 + 0.04)], (0, 0, 1))
poly("Ase_Koyu", [(-OW + LN, DH, KZ1 + 0.04), (OW - LN, DH, KZ1 + 0.04), (OW - LN, KH + 0.04, KZ1 + 0.04), (-OW + LN, KH + 0.04, KZ1 + 0.04)], (0, 0, 1))
# iç yüzler (içe bakar)
poly("Ase_Zemin", [(-KX, 0, KZ0), (KX, 0, KZ0), (KX, 0, KZ1), (-KX, 0, KZ1)], (0, 1, 0))
poly("Ase_Panel", [(-KX, KH, KZ0), (KX, KH, KZ0), (KX, KH, KZ1), (-KX, KH, KZ1)], (0, -1, 0))
poly("Ase_Panel", [(-KX, 0, KZ0), (KX, 0, KZ0), (KX, KH, KZ0), (-KX, KH, KZ0)], (0, 0, 1))
for s in (-1, 1):
    poly("Ase_Panel", [(s * KX, 0, KZ0), (s * KX, 0, KZ1), (s * KX, KH, KZ1), (s * KX, KH, KZ0)], (-s, 0, 0))
for x0, x1 in ((-KX, -OW + LN), (OW - LN, KX)):                          # ön duvarın iç yüzü
    poly("Ase_Panel", [(x0, 0, KZ1), (x1, 0, KZ1), (x1, KH, KZ1), (x0, KH, KZ1)], (0, 0, -1))
poly("Ase_Panel", [(-OW + LN, DH, KZ1), (OW - LN, DH, KZ1), (OW - LN, KH, KZ1), (-OW + LN, KH, KZ1)], (0, 0, -1))
for s in (-1, 1):                                                        # ön duvarın boşluk kenarları
    x = s * (OW - LN)
    poly("Ase_Celik", [(x, 0, KZ1), (x, DH, KZ1), (x, DH, KZ1 + 0.04), (x, 0, KZ1 + 0.04)], (-s, 0, 0))
poly("Ase_Celik", [(-OW + LN, DH, KZ1), (OW - LN, DH, KZ1), (OW - LN, DH, KZ1 + 0.04), (-OW + LN, DH, KZ1 + 0.04)], (0, -1, 0))
# duvar panel derzleri
for z in (-1.40, -0.88):
    for s in (-1, 1):
        x = s * (KX - 0.002)
        poly("Ase_Celik", [(x, 0.1, z - 0.01), (x, 0.1, z + 0.01), (x, KH - 0.05, z + 0.01), (x, KH - 0.05, z - 0.01)], (-s, 0, 0))
for x in (-0.4, 0.0, 0.4):
    poly("Ase_Celik", [(x - 0.01, 0.1, KZ0 + 0.002), (x + 0.01, 0.1, KZ0 + 0.002), (x + 0.01, KH - 0.05, KZ0 + 0.002), (x - 0.01, KH - 0.05, KZ0 + 0.002)], (0, 0, 1))
# zeminde kaymaz çizgiler + girişte sarı şerit
for k in range(7):
    z = KZ0 + 0.15 + k * 0.17
    poly("Ase_Koyu", [(-KX + 0.08, 0.002, z), (KX - 0.08, 0.002, z), (KX - 0.08, 0.002, z + 0.03), (-KX + 0.08, 0.002, z + 0.03)], (0, 1, 0))
stripes("Ase_Sari", "Ase_Koyu", (-KX, 0.003, KZ1), (1, 0, 0), (0, 0, -1), 2 * KX, 0.10, 0.07, (0, 1, 0))
# tırabzan
RY = 0.92
cyl("Ase_Celik", (-KX + 0.12, RY, KZ0 + 0.06), (KX - 0.12, RY, KZ0 + 0.06), 0.02, seg=8)
for s in (-1, 1):
    cyl("Ase_Celik", (s * (KX - 0.06), RY, KZ0 + 0.20), (s * (KX - 0.06), RY, KZ1 - 0.35), 0.02, seg=8)
    for z in (KZ0 + 0.20, KZ1 - 0.35):
        cyl("Ase_Celik", (s * KX, RY, z), (s * (KX - 0.06), RY, z), 0.012, seg=6)
    for x in (s * (KX - 0.12),):
        cyl("Ase_Celik", (x, RY, KZ0), (x, RY, KZ0 + 0.06), 0.012, seg=6)
box("Ase_Koyu", -0.48, 0.48, KH - 0.02, KH, -1.58, -0.67, skip=("+y",))  # tavan ışığı çerçevesi

group("Kabin_Isik")
poly("Ase_Isik", [(-0.45, KH - 0.0205, -1.55), (0.45, KH - 0.0205, -1.55), (0.45, KH - 0.0205, -0.70), (-0.45, KH - 0.0205, -0.70)], (0, -1, 0))

group("Kabin_Panel")  # kabinin OBJ +X duvarında (içeriden kapıya bakınca solda)
box("Ase_Celik", KX - 0.015, KX, 0.90, 1.50, -0.64, -0.46)
for k in range(4):
    y = 1.38 - k * 0.1
    cyl("Ase_Koyu", (KX - 0.015, y, -0.55), (KX - 0.022, y, -0.55), 0.026, seg=10)
    cyl("Ase_Amber" if k == 0 else "Ase_Beyaz", (KX - 0.022, y, -0.55), (KX - 0.03, y, -0.55), 0.018, seg=10)
cyl("Ase_Led", (KX - 0.015, 0.98, -0.55), (KX - 0.04, 0.98, -0.55), 0.03, seg=12)   # acil stop

write_obj(NAME, MATERIALS, "Tools/generate_escape_elevator.py")
