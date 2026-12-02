"""Kart okuyuculu masaüstü bilgisayar kasası (Scene08 güvenlik odası, SENTINEL iş istasyonu) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyPcCase.obj + .mtl
0.19 x 0.44 x 0.42 m (genişlik X, yükseklik Y, derinlik Z) koyu gri tower kasa, ön yüz +Z, pivot zeminde ortada.
Ön panel (yukarıdan aşağıya): 5.25" sürücü yuvası, kart okuyucu modülü (yatay kart ağzı + "KART" yazısı + LED),
güç düğmesi ve çevresindeki ışık halkası, disk LED'i, ızgaralı hava girişi; iki yanda dikey ışık şeritleri.
Arka: güç kaynağı (fan ızgarası + priz), G/Ç plakası, genişleme yuvaları ve 5 ekran çıkışlı ekran kartı
(kablolar buradan monitörlere gider; noktaları script yazdırır).

Gruplar (Unity her grubu ayrı alt nesne yapar):
  Govde        - gövde, ön panel, sürücü yuvası, kart okuyucu modülü ve kart ağzı, ızgaralar, arka yüz, ayaklar
  Guc_Dugmesi  - güç düğmesi
  Led_Guc      - güç düğmesinin ışık halkası (ışıyan malzeme Pc_Led)
  Led_Disk     - disk LED'i
  Led_Okuyucu  - kart okuyucu LED'i
  Isik_Seridi  - ön paneldeki iki dikey ışık şeridi
LED grupları builder'da (ComputerCaseBuilder) ışıyan malzemeye bağlanır, rengini ComputerCase belirler.
Kullanım: python Tools/generate_pc_case.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

NAME = "LowPolyPcCase"

MATERIALS = {
    "Pc_Kasa":    ((0.22, 0.23, 0.25), 0.30, 40),   # gövde sacı
    "Pc_Panel":   ((0.09, 0.09, 0.10), 0.25, 30),   # ön panel plastiği
    "Pc_Bolme":   ((0.42, 0.43, 0.42), 0.20, 20),   # sürücü yuvası kapağı
    "Pc_Okuyucu": ((0.15, 0.16, 0.18), 0.30, 40),   # kart okuyucu modülü
    "Pc_Delik":   ((0.01, 0.01, 0.01), 0.00, 1),    # kart ağzı, ızgara içi
    "Pc_Metal":   ((0.62, 0.63, 0.64), 0.60, 80),   # arka sac, portlar
    "Pc_Port":    ((0.14, 0.26, 0.55), 0.30, 30),   # ekran çıkışları (mavi)
    "Pc_Yazi":    ((0.78, 0.80, 0.82), 0.10, 10),   # yazılar
    "Pc_Led":     ((0.05, 0.05, 0.05), 0.40, 60),   # LED'ler (builder ışıyan malzemeye bağlar)
    "Pc_Ayak":    ((0.05, 0.05, 0.05), 0.10, 10),
}

FONT.setdefault("G", ["XXX", "X..", "X.X", "X.X", "XXX"])
FONT.setdefault("0", ["XXX", "X.X", "X.X", "X.X", "XXX"])
FONT.setdefault("8", ["XXX", "X.X", "XXX", "X.X", "XXX"])
ICONS["Guc"] = ["..X..", "X.X.X", "X.X.X", "X...X", ".XXX."]

# =====================================================================
W = 0.095            # yarı genişlik
Y0, Y1 = 0.012, 0.44
ZB, ZF = -0.21, 0.195  # gövde arka / ön
PF = 0.212           # ön panel ön yüzü
FRONT = PF           # ön yüz düzlemi

# --- Govde ---
group("Govde")
box("Pc_Kasa", -W, W, Y0, Y1, ZB, ZF)
# ön panel: kenarları pahlı
c = 0.008
prof = [(-W + c, Y0), (W - c, Y0), (W, Y0 + c), (W, Y1 - c), (W - c, Y1), (-W + c, Y1), (-W, Y1 - c), (-W, Y0 + c)]
extrude("Pc_Panel", [(x, y, ZF) for x, y in prof], (0, 0, PF - ZF))

# üst havalandırma yarıkları
for i in range(6):
    z = -0.15 + i * 0.022
    box("Pc_Delik", -0.06, 0.06, Y1, Y1 + 0.0008, z, z + 0.008)

# yan havalandırma (iki yan, arka üst)
for s in (-1, 1):
    x = s * (W + 0.0008)
    for i in range(5):
        y = 0.30 + i * 0.022
        box("Pc_Delik", min(x, s * W), max(x, s * W), y, y + 0.008, -0.17, -0.04)

# 5.25" sürücü yuvası
box("Pc_Bolme", -0.078, 0.078, 0.372, 0.414, FRONT, FRONT + 0.004)
box("Pc_Delik", -0.060, 0.050, 0.391, 0.395, FRONT + 0.004, FRONT + 0.0048)    # tepsi çizgisi
box("Pc_Panel", 0.058, 0.070, 0.380, 0.386, FRONT + 0.004, FRONT + 0.0065)     # çıkarma düğmesi

# kart okuyucu modülü
RY0, RY1 = 0.296, 0.352
RZ = FRONT + 0.008
box("Pc_Okuyucu", -0.078, 0.078, RY0, RY1, FRONT, RZ)
SLOT_Y, SLOT_HW, SLOT_HH = 0.316, 0.031, 0.0032
# ağzın etrafında hafif çökük çerçeve
box("Pc_Panel", -SLOT_HW - 0.006, SLOT_HW + 0.006, SLOT_Y - 0.008, SLOT_Y + 0.008, RZ, RZ + 0.0015)
box("Pc_Delik", -SLOT_HW, SLOT_HW, SLOT_Y - SLOT_HH, SLOT_Y + SLOT_HH, RZ + 0.0015, RZ + 0.0022)
pixel_text("Pc_Yazi", "KART", (0, 0.337, RZ + 0.0004), (1, 0, 0), (0, 1, 0), 0.0021)
SLOT = (0.0, SLOT_Y, RZ + 0.0015)
PIVOTS["Kart_Agzi"] = (SLOT, (0, 0, -1), "kart ağzının ön yüz merkezi; kart -Z yönünde (kasaya doğru) girer")

# güç düğmesi yuvası
BY = 0.245
annulus((0, BY), 0.020, 0.0175, FRONT, FRONT + 0.002, 20, "Pc_Panel", "Pc_Panel", "Pc_Panel")

# hava girişi: çökük siyah alan + yatay çıtalar
box("Pc_Delik", -0.072, 0.072, 0.040, 0.200, FRONT, FRONT + 0.0006)
for i in range(9):
    y = 0.046 + i * 0.0175
    box("Pc_Panel", -0.072, 0.072, y, y + 0.007, FRONT, FRONT + 0.004)
pixel_text("Pc_Yazi", "GS-08", (0, 0.022, FRONT + 0.0004), (1, 0, 0), (0, 1, 0), 0.0016)

# arka yüz
BZ = ZB - 0.0008
box("Pc_Metal", -W + 0.008, W - 0.008, 0.018, Y1 - 0.008, BZ, ZB)
# güç kaynağı
box("Pc_Kasa", -0.080, 0.080, 0.345, 0.425, BZ - 0.004, BZ)
annulus((0.025, 0.385), 0.034, 0.031, BZ - 0.006, BZ - 0.004, 16, "Pc_Metal", "Pc_Metal", "Pc_Metal")
annulus((0.025, 0.385), 0.020, 0.0175, BZ - 0.006, BZ - 0.004, 14, "Pc_Metal", "Pc_Metal", "Pc_Metal")
box("Pc_Delik", 0.025 - 0.031, 0.025 + 0.031, 0.384, 0.386, BZ - 0.0045, BZ - 0.004)
box("Pc_Delik", 0.025 - 0.001, 0.025 + 0.001, 0.354, 0.416, BZ - 0.0045, BZ - 0.004)
box("Pc_Ayak", -0.070, -0.036, 0.362, 0.392, BZ - 0.012, BZ - 0.004)            # priz
# G/Ç plakası
box("Pc_Metal", -0.075, -0.030, 0.225, 0.325, BZ - 0.002, BZ)
for i, y in enumerate((0.235, 0.255, 0.275, 0.295, 0.312)):
    box("Pc_Ayak", -0.068, -0.040, y, y + 0.010, BZ - 0.006, BZ - 0.002)
# genişleme yuvaları
for i in range(5):
    y = 0.040 + i * 0.030
    box("Pc_Metal", -0.075, 0.075, y, y + 0.020, BZ - 0.0015, BZ)
# ekran kartı: alttaki yuvada, 5 ekran çıkışı (mavi)
box("Pc_Metal", -0.078, 0.078, 0.095, 0.130, BZ - 0.003, BZ)
PORTS = []
for i in range(5):
    x = -0.060 + i * 0.030
    box("Pc_Port", x - 0.010, x + 0.010, 0.104, 0.121, BZ - 0.009, BZ - 0.003)
    box("Pc_Delik", x - 0.007, x + 0.007, 0.108, 0.117, BZ - 0.0096, BZ - 0.009)
    PORTS.append((x, 0.1125, BZ - 0.0096))
for i, p in enumerate(PORTS):
    PIVOTS[f"Ekran_Cikisi_{i + 1}"] = (p, (0, 0, -1), "kablo başlangıcı (monitöre)")

# ayaklar
for x in (-0.075, 0.075):
    for z in (-0.18, 0.17):
        box("Pc_Ayak", x - 0.014, x + 0.014, 0.0, Y0, z - 0.02, z + 0.02)

# --- Güç düğmesi ---
group("Guc_Dugmesi")
cyl("Pc_Panel", (0, BY, FRONT), (0, BY, FRONT + 0.006), 0.0145, seg=18)
pixel_icon("Pc_Yazi", "Guc", (0, BY, FRONT + 0.0062), (1, 0, 0), (0, 1, 0), 0.0030)
PIVOTS["Guc_Dugmesi"] = ((0, BY, FRONT), (0, 0, -1), "basılınca -Z yönünde 2-3 mm içeri")

# --- LED'ler ---
group("Led_Guc")
annulus((0, BY), 0.0175, 0.0148, FRONT, FRONT + 0.0035, 20, "Pc_Led", "Pc_Led", "Pc_Led")

group("Led_Disk")
box("Pc_Led", 0.038, 0.048, BY - 0.003, BY + 0.003, FRONT, FRONT + 0.002)

group("Led_Okuyucu")
box("Pc_Led", 0.052, 0.066, SLOT_Y - 0.003, SLOT_Y + 0.003, RZ, RZ + 0.002)

group("Isik_Seridi")
for s in (-1, 1):
    x = s * 0.086
    box("Pc_Led", x - 0.002, x + 0.002, 0.040, 0.414, FRONT, FRONT + 0.0015)

write_obj(NAME, MATERIALS, "Tools/generate_pc_case.py")
