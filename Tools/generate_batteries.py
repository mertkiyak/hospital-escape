"""Pil - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyBattery.obj + .mtl
Yazısız, düz renkli silindir pil (0.10 boy, 0.033 çap). Ekseni +Y, artı ucu (çıkıntı) +Y'de, pivot ortada.
Tek grup: Govde. Takıldığı keypad: Tools/generate_battery_keypad.py.
Kullanım: python Tools/generate_batteries.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import obj_builder as ob
from obj_builder import box, cyl, group

# ---------------------------------------------------------------- Pil

BAT_L, BAT_R = 0.100, 0.0165
SEG = 12

BATTERY_MATERIALS = {
    "Pil_Govde": ((0.12, 0.36, 0.30), 0.35, 40),   # düz koyu yeşil gövde, yazısız
    "Pil_Metal": ((0.74, 0.75, 0.77), 0.70, 90),   # uç kapakları
    "Pil_Halka": ((0.08, 0.09, 0.10), 0.20, 20),   # uçlardaki ince yalıtım halkası
}


def build_battery():
    h = BAT_L / 2
    group("Govde")
    nub_h, cap = 0.004, 0.0025
    body0, body1 = -h + cap, h - nub_h - cap
    # eksi uç: düz metal kapak
    cyl("Pil_Metal", (0, -h, 0), (0, -h + cap * 0.6, 0), BAT_R * 0.93, SEG)
    cyl("Pil_Halka", (0, -h + cap * 0.6, 0), (0, body0, 0), BAT_R * 0.98, SEG, caps=(False, False))
    # gövde
    cyl("Pil_Govde", (0, body0, 0), (0, body1, 0), BAT_R, SEG)
    # artı uç: kapak + çıkıntı
    cyl("Pil_Halka", (0, body1, 0), (0, body1 + cap * 0.4, 0), BAT_R * 0.98, SEG, caps=(False, False))
    cyl("Pil_Metal", (0, body1 + cap * 0.4, 0), (0, h - nub_h, 0), BAT_R * 0.93, SEG)
    cyl("Pil_Metal", (0, h - nub_h, 0), (0, h, 0), BAT_R * 0.38, 8)


def reset():
    ob.verts.clear(); ob.norms.clear(); ob.faces.clear(); ob.PIVOTS.clear()


if __name__ == "__main__":
    script = "Tools/generate_batteries.py"
    reset()
    build_battery()
    ob.write_obj("LowPolyBattery", BATTERY_MATERIALS, script)
