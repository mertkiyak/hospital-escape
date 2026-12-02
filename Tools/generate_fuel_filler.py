"""Jeneratörün yakıt doldurma ağzı (Oda 5): Assets/Models/LowPolyFuelFiller.obj

Jeneratör modelindeki (generate_generator.py) doldurma kapağı tankın üstünde 4 cm'lik koyu bir disk; yakıt
görünüşünde seçilemeyecek kadar küçük. Bu model onun üstüne oturur ve oyuncuya "benzin buraya" der: yükseltilmiş
çelik boyun, kırmızı tırtıllı kapak, boyunda sarı halka, solunda (önden bakınca) direkli sarı tabela (benzin pompası simgesi + YAKIT).

Çerçeve: pivot boynun tabanının ortası (tank üstü), yukarı +Y, ön +Z (jeneratörün önü, yakıt görünüşüne bakar).
Jeneratör kökünün altına yerel (0.62, 0.30, 0.42)'ye, dönüşsüz konur (DieselGenerator.filler).

Gruplar:
  Boyun   çelik flanş + boyun
  Kapak   kırmızı kapak + tutamak; menteşe arka kenarda, X ekseni (açılırken eksi açı ön kenarı kaldırır)
  Isaret  sarı halka + tabela (bidon seçiliyken DieselGenerator ışıtır; ışıyan malzeme Isaret_Sari)

Elle düzenleme; bu script'i değiştirip yeniden çalıştır:  python Tools/generate_fuel_filler.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: F401,F403

MATERIALS = {
    "Boyun_Celik": ((0.62, 0.64, 0.66), 0.60, 90),
    "Kapak_Kirmizi": ((0.78, 0.07, 0.05), 0.35, 60),
    "Isaret_Sari": ((0.98, 0.78, 0.10), 0.20, 30),
    "Murekkep": ((0.06, 0.06, 0.06), 0.05, 10),
}

NECK_R = 0.042
NECK_TOP = 0.085
CAP_R = 0.056
CAP_TOP = 0.112

# --- Boyun ---
group("Boyun")
cyl("Boyun_Celik", (0, 0, 0), (0, 0.012, 0), 0.068, seg=16)
cyl("Boyun_Celik", (0, 0.012, 0), (0, NECK_TOP, 0), NECK_R, seg=16, caps=(False, True))
# tabela direği (tabelanın arkasında, izleyicinin solunda; sağda yakıt hattının bakır vanası var)
SIGN_X = -0.140
box("Boyun_Celik", SIGN_X - 0.006, SIGN_X + 0.006, 0.0, 0.12, -0.010, 0.002)
box("Boyun_Celik", SIGN_X - 0.022, SIGN_X + 0.022, 0.0, 0.006, -0.022, 0.014)

# --- Kapak ---
group("Kapak")
cone("Kapak_Kirmizi", (0, NECK_TOP, 0), (0, CAP_TOP - 0.006, 0), CAP_R, CAP_R - 0.002, seg=20)
cone("Kapak_Kirmizi", (0, CAP_TOP - 0.006, 0), (0, CAP_TOP, 0), CAP_R - 0.002, CAP_R - 0.010, seg=20)
for k in range(12):  # tırtıllar
    a = 2 * math.pi * k / 12
    c, s = math.cos(a), math.sin(a)
    m = mark()
    box("Kapak_Kirmizi", -0.006, 0.006, NECK_TOP + 0.003, CAP_TOP - 0.008, CAP_R - 0.004, CAP_R + 0.005)
    transform(m, cols((c, 0, -s), (0, 1, 0), (s, 0, c)))
# üstte T tutamak
box("Kapak_Kirmizi", -0.040, 0.040, CAP_TOP, CAP_TOP + 0.016, -0.009, 0.009)
PIVOTS["Kapak"] = ((0, NECK_TOP, -CAP_R), (1, 0, 0), "menteşe arka kenarda; açılış -110° (ön kenar kalkar)")

# --- İşaret: boyunda sarı halka + tabela ---
group("Isaret")
cyl("Isaret_Sari", (0, 0.050, 0), (0, 0.072, 0), NECK_R + 0.004, seg=16, caps=(False, False))
PLATE_Y0, PLATE_Y1, PLATE_W = 0.105, 0.225, 0.150
box("Isaret_Sari", SIGN_X - PLATE_W / 2, SIGN_X + PLATE_W / 2, PLATE_Y0, PLATE_Y1, 0.002, 0.010)
box("Murekkep", SIGN_X - PLATE_W / 2 - 0.004, SIGN_X + PLATE_W / 2 + 0.004, PLATE_Y0 - 0.004, PLATE_Y1 + 0.004,
    -0.001, 0.002)  # koyu kenar (arkadan çerçeve)

# Benzin pompası simgesi (7x7) + YAKIT; ön yüz z = 0.010, izleyicinin sağı OBJ +X
PUMP = [
    "XXXX...",
    "X..X.X.",
    "X..XX.X",
    "XXXX..X",
    "XXXX..X",
    "XXXX.XX",
    "XXXXX..",
]
FRONT = 0.0105
ICON_PX = 0.0085
raster("Murekkep", PUMP, (SIGN_X - 3.5 * ICON_PX, 0.212, FRONT), (1, 0, 0), (0, 1, 0), ICON_PX)
pixel_text("Murekkep", "YAKIT", (SIGN_X, 0.128, FRONT), (1, 0, 0), (0, 1, 0), 0.0065)

write_obj("LowPolyFuelFiller", MATERIALS, "Tools/generate_fuel_filler.py")
