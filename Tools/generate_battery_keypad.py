"""Pil gözlü duvar keypad'i - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyKeypadPilli.obj + .mtl
Eski Keypad_LowPoly'nin yerine geçen, pil yuvası gövdeye gömülü keypad. Ekran + LED üstte, 4x3 tuş ortada, altta
gövdenin içine oyulmuş iki pillik göz (piller yatay, üst üste). Ölçüler metre, dünya ölçeğinde (ölçek 1).
Arka yüz z = 0 (duvara yapışır), ön +Z, pivot arka yüzün alt kenarının ortasında.

Model Unity koordinatında kurulur, yazmadan önce OBJ için X aynalanır (içe aktarıcı geri çevirir); yani aşağıdaki
bütün x değerleri Unity'deki değerlerdir. Keypad önden bakılınca izleyicinin sağı yerel -X'tir
(1 2 3 sırası +X'ten -X'e; yaylar izleyicinin sağında).

Gruplar (hepsinin pivotu modelin pivotu):
  Keypad_Body                gövde, pil gözü, kontak plakaları
  Keypad_Screen              ekran camı (yazı ayrı bir 3D TMP)
  Keypad_Led                 durum LED'i (KeypadController MaterialPropertyBlock ile boyar)
  Button_0..9, Button_Star, Button_Hash   tuşlar (Star kırmızı = sil, Hash yeşil = onay); yerel -Z'ye basılır
  Yay_1, Yay_2               üst (1) ve alt (2) gözün yayı; BatteryHolder X'te tabanına doğru sıkıştırır
Pil gözü (BatteryHolder ayarları): göz merkezleri y = 0.120 / 0.070, pil ekseni z = 0.0235,
yay tabanı x = -0.056 (serbest boy 0.012), kontak plakası x = 0.054, takılı pilin eksi ucu x = -0.046.
Kullanım: python Tools/generate_battery_keypad.py
"""
import os
import sys
import math

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import obj_builder as ob
from obj_builder import box, cyl, group, pixel_text

NAME = "LowPolyKeypadPilli"

MATERIALS = {
    "Kp_Govde":   ((0.30, 0.32, 0.35), 0.25, 30),
    "Kp_Cerceve": ((0.22, 0.23, 0.26), 0.25, 30),
    "Kp_Ic":      ((0.12, 0.12, 0.13), 0.10, 10),
    "Kp_Tus":     ((0.80, 0.81, 0.82), 0.30, 40),
    "Kp_Yazi":    ((0.12, 0.12, 0.14), 0.10, 10),
    "Kp_Kirmizi": ((0.62, 0.12, 0.10), 0.30, 40),
    "Kp_Yesil":   ((0.12, 0.50, 0.20), 0.30, 40),
    "Kp_Ekran":   ((0.10, 0.22, 0.18), 0.60, 90),
    "Kp_Led":     ((0.25, 0.85, 0.40), 0.50, 60),
    "Kp_Metal":   ((0.76, 0.76, 0.74), 0.75, 90),
}

W, H, D = 0.16, 0.70, 0.045          # yarı genişlik, yükseklik, kalınlık
# pil gözü (gövdeye oyulmuş cep)
PX0, PX1 = -0.056, 0.056
PY0, PY1 = 0.042, 0.148
FLOOR = 0.006
SLOTS = (0.120, 0.070)
AXIS_Z = 0.0235
SPRING_BASE, SPRING_LEN = -0.056, 0.012
PLATE_X = 0.054


def build_body():
    group("Keypad_Body")
    # gövdenin üst kısmı (dolu)
    box("Kp_Govde", -W, W, PY1, H, 0, D)
    # cebin çevresi
    box("Kp_Govde", -W, PX0, 0, PY1, 0, D, skip=("+y",))
    box("Kp_Govde", PX1, W, 0, PY1, 0, D, skip=("+y",))
    box("Kp_Govde", PX0, PX1, 0, PY0, 0, D, skip=("+x", "-x"))
    # cebin tabanı ve içi
    box("Kp_Govde", PX0, PX1, PY0, PY1, 0, FLOOR, skip=("+x", "-x", "+y", "-y"))
    box("Kp_Ic", PX0, PX1, PY0, PY1, FLOOR, FLOOR + 0.0006, skip=("-z",))
    # gözleri ayıran alçak kaburga ve beşik rayları
    mid = (SLOTS[0] + SLOTS[1]) / 2
    box("Kp_Ic", PX0, PX1, mid - 0.002, mid + 0.002, FLOOR, 0.016, skip=("-z", "+x", "-x"))
    for cy in SLOTS:
        for s in (-1, 1):
            y = cy + s * 0.0115
            box("Kp_Ic", PX0, PX1, y - 0.0018, y + 0.0018, FLOOR, 0.0105, skip=("-z", "+x", "-x"))
        # artı ucun kontak plakası
        box("Kp_Metal", PLATE_X, PLATE_X + 0.002, cy - 0.009, cy + 0.009, FLOOR, 0.026, skip=("-z",))
        box("Kp_Metal", PLATE_X - 0.0015, PLATE_X, cy - 0.004, cy + 0.004, AXIS_Z - 0.004, AXIS_Z + 0.004)
    # cebin ağzında ince çerçeve (gövdeye gömülü görünsün)
    t = 0.004
    box("Kp_Cerceve", PX0 - t, PX1 + t, PY1, PY1 + t, D, D + 0.002, skip=("-z",))
    box("Kp_Cerceve", PX0 - t, PX1 + t, PY0 - t, PY0, D, D + 0.002, skip=("-z",))
    box("Kp_Cerceve", PX0 - t, PX0, PY0, PY1, D, D + 0.002, skip=("-z", "+y", "-y"))
    box("Kp_Cerceve", PX1, PX1 + t, PY0, PY1, D, D + 0.002, skip=("-z", "+y", "-y"))
    # ekran çerçevesi
    box("Kp_Cerceve", -0.13, 0.13, 0.535, 0.645, D, D + 0.003, skip=("-z",))


def build_screen_led():
    group("Keypad_Screen")
    box("Kp_Ekran", -0.12, 0.12, 0.545, 0.635, D + 0.003, D + 0.0035, skip=("-z",))
    group("Keypad_Led")
    box("Kp_Led", -0.012, 0.012, 0.663, 0.675, D, D + 0.004, skip=("-z",))


ob.FONT.update({  # obj_builder'da olmayan rakamlar (alet dolabıyla aynı çizim)
    "0": ["XXX", "X.X", "X.X", "X.X", "XXX"],
    "1": [".X.", "XX.", ".X.", ".X.", "XXX"],
    "2": ["XX.", "..X", ".X.", "X..", "XXX"],
    "4": ["X.X", "X.X", "XXX", "..X", "..X"],
    "5": ["XXX", "X..", "XX.", "..X", "XX."],
    "6": [".XX", "X..", "XXX", "X.X", "XXX"],
    "8": ["XXX", "X.X", "XXX", "X.X", "XXX"],
    "9": ["XXX", "X.X", "XXX", "..X", "XX."],
})

KEYS = [["1", "2", "3"], ["4", "5", "6"], ["7", "8", "9"], ["Star", "0", "Hash"]]


def build_keys():
    cols = (0.085, 0.0, -0.085)  # önden bakınca izleyicinin sağı yerel -X
    rows = (0.465, 0.39, 0.315, 0.24)
    kw, kh, kz0, kz1 = 0.033, 0.026, D, D + 0.012
    for r, row in enumerate(KEYS):
        for c, key in enumerate(row):
            x, y = cols[c], rows[r]
            group("Button_" + key)
            mtl = "Kp_Kirmizi" if key == "Star" else "Kp_Yesil" if key == "Hash" else "Kp_Tus"
            box(mtl, x - kw, x + kw, y - kh, y + kh, kz0, kz1, skip=("-z",))
            if len(key) == 1:
                # +X'e doğru yazılır, sonra tuşun ortasında X'te aynalanır: önden bakınca düz okunur
                m, f0 = ob.mark(), len(ob.faces)
                pixel_text("Kp_Yazi", key, (x, y, kz1 + 0.0004), (1, 0, 0), (0, 1, 0), 0.0058)
                for i in range(m[0], len(ob.verts)):
                    v = ob.verts[i]
                    ob.verts[i] = (2 * x - v[0], v[1], v[2])
                ob.faces[f0:] = [(g, mt, fv[::-1]) for g, mt, fv in ob.faces[f0:]]


def build_springs():
    for i, cy in enumerate(SLOTS):
        group(f"Yay_{i + 1}")
        box("Kp_Metal", SPRING_BASE, SPRING_BASE + 0.0015, cy - 0.009, cy + 0.009, FLOOR, 0.026)
        turns, steps, rad, wire = 3, 8, 0.0075, 0.0012
        pts = []
        for k in range(turns * steps + 1):
            a = 2 * math.pi * k / steps
            x = SPRING_BASE + 0.0015 + (k / (turns * steps)) * (SPRING_LEN - 0.0015)
            pts.append((x, cy + rad * math.cos(a), AXIS_Z + rad * math.sin(a)))
        for a, b in zip(pts, pts[1:]):
            cyl("Kp_Metal", a, b, wire, seg=5, caps=(False, False))


build_body()
build_screen_led()
build_keys()
build_springs()

# Unity koordinatında kuruldu: OBJ için X'i aynala, sarımı ters çevir
ob.verts[:] = [(-v[0], v[1], v[2]) for v in ob.verts]
ob.norms[:] = [(-n[0], n[1], n[2]) for n in ob.norms]
ob.faces[:] = [(g, m, fv[::-1]) for g, m, fv in ob.faces]

ob.write_obj(NAME, MATERIALS, "Tools/generate_battery_keypad.py")
print("Not: X OBJ için aynalandı; Unity'deki değerler script'tekilerle aynıdır.")
