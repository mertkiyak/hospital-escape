"""Duvar lambaları - low poly OBJ üretir (oda ışıklandırması, RoomLighting / PracticalLight).

Çıktı (Assets/Models/):
  LowPolyEmergencyLight.obj + .mtl  - akülü acil aydınlatma: yeşil "ACİL" etiketli kutu, üstünde öne-aşağı
                                       bakan iki projektör başlığı, şarj LED'i. 0.34 x 0.21 x 0.13 m.
  LowPolyFluorescentLight.obj + .mtl - duvara monte floresan armatür: beyaz sac gövde, önde opal difüzör,
                                       gri uç kapakları. 1.20 x 0.12 x 0.11 m.
İkisinde de arka yüz z = 0 (duvara yapışır), ön +Z, pivot arka yüzün ortasında (gövdenin dikey ortası).

Gruplar (Unity her grubu ayrı alt nesne yapar):
  Acil:    Govde (kutu, etiket, kollar, başlık gövdeleri), Lens (iki başlığın camı), Led (şarj LED'i)
  Floresan: Govde (sac gövde + uç kapakları), Difuzor (ışıyan opal difüzör)
Lens / Difuzor / Led ayrı tutulur ki Unity'de yalnız onlar ışıyan malzemeye bağlansın (model içe
aktarıcısında Isik_AcilLens / Isik_FloresanDifuzor / Isik_AcilLed -> Assets/Materials/Isik/) ve
PracticalLight onların emisyonunu ışıkla birlikte söndürsün.
Kullanım: python Tools/generate_wall_lights.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import obj_builder as ob  # noqa: E402
from obj_builder import *  # noqa: E402,F403

SCRIPT = "Tools/generate_wall_lights.py"


def reset():
    ob.verts.clear()
    ob.norms.clear()
    ob.faces.clear()
    ob.PIVOTS.clear()


# --- Acil aydınlatma ---------------------------------------------------------------------------
EMERGENCY = {
    "Isik_AcilGovde":  ((0.84, 0.82, 0.76), 0.25, 30),   # kirli beyaz plastik
    "Isik_AcilKoyu":   ((0.20, 0.21, 0.22), 0.30, 30),   # kollar, başlık arkası
    "Isik_AcilYesil":  ((0.10, 0.52, 0.24), 0.20, 20),   # etiket şeridi
    "Isik_AcilYazi":   ((0.95, 0.95, 0.92), 0.10, 10),   # ACİL yazısı
    "Isik_AcilLens":   ((1.00, 0.88, 0.66), 0.80, 120),  # projektör camı (ışır)
    "Isik_AcilLed":    ((0.20, 0.95, 0.30), 0.20, 20),   # şarj LED'i (ışır)
}

BW, BH, BD = 0.17, 0.06, 0.085      # kutunun yarı genişliği, yarı yüksekliği, derinliği
HEAD_X = 0.105                       # başlıkların merkezden uzaklığı
HEAD_Y = BH + 0.055                  # başlık merkezinin yüksekliği
HEAD_Z = 0.055
HEAD_R, HEAD_L = 0.040, 0.075        # başlık yarıçapı / boyu
TILT = 35.0                          # başlıkların aşağı eğimi (derece)


def emergency():
    reset()
    group("Govde")
    box("Isik_AcilGovde", -BW, BW, -BH, BH, 0.0, BD, skip=("-z",))
    # ön yüzde hafif çıkıntılı kapak çerçevesi
    box("Isik_AcilGovde", -BW + 0.008, BW - 0.008, -BH + 0.008, BH - 0.008, BD, BD + 0.006, skip=("-z",))
    # yeşil etiket şeridi + ACİL yazısı
    zf = BD + 0.006
    box("Isik_AcilYesil", -0.115, 0.115, -0.047, -0.010, zf, zf + 0.002, skip=("-z",))
    pixel_text("Isik_AcilYazi", "ACİL", (-0.010, -0.0285, zf + 0.0023), (1, 0, 0), (0, 1, 0), 0.0055)

    d = (0.0, -math.sin(math.radians(TILT)), math.cos(math.radians(TILT)))  # başlığın bakış yönü
    for sx in (-1, 1):
        x = sx * HEAD_X
        c = (x, HEAD_Y, HEAD_Z)
        # kol: kutunun üstünden başlığa çatal
        box("Isik_AcilKoyu", x - 0.010, x + 0.010, BH, HEAD_Y - 0.012, HEAD_Z - 0.012, HEAD_Z + 0.012, skip=("-y",))
        group("Govde")
        back = add(c, mul(d, -HEAD_L * 0.55))
        front = add(c, mul(d, HEAD_L * 0.45))
        cone("Isik_AcilKoyu", back, add(c, mul(d, -HEAD_L * 0.15)), HEAD_R * 0.70, HEAD_R, seg=12, caps=(True, False))
        cyl("Isik_AcilGovde", add(c, mul(d, -HEAD_L * 0.15)), front, HEAD_R, seg=12, caps=(False, False))
        # ön halka: camın etrafında ince çerçeve
        cyl("Isik_AcilGovde", front, add(front, mul(d, 0.006)), HEAD_R, seg=12, caps=(False, True))
        group("Lens")
        cyl("Isik_AcilLens", add(front, mul(d, 0.004)), add(front, mul(d, 0.0085)), HEAD_R * 0.80, seg=12,
            caps=(False, True))
        group("Govde")

    group("Led")
    box("Isik_AcilLed", 0.128, 0.146, 0.022, 0.036, zf, zf + 0.004, skip=("-z",))

    PIVOTS["Lens"] = ((HEAD_X, HEAD_Y, HEAD_Z), d, "başlıkların merkezi ve bakış yönü (ışık buradan çıkar)")
    write_obj("LowPolyEmergencyLight", EMERGENCY, SCRIPT)


# --- Floresan armatür --------------------------------------------------------------------------
FLUORESCENT = {
    "Isik_FloresanGovde":   ((0.88, 0.89, 0.88), 0.45, 50),  # beyaz boyalı sac
    "Isik_FloresanUc":      ((0.55, 0.57, 0.58), 0.40, 40),  # uç kapakları
    "Isik_FloresanDifuzor": ((0.94, 0.98, 1.00), 0.60, 80),  # opal difüzör (ışır)
}

FL_W, FL_H, FL_D = 0.60, 0.06, 0.085   # yarı uzunluk, yarı yükseklik, gövde derinliği


def fluorescent():
    reset()
    group("Govde")
    box("Isik_FloresanGovde", -FL_W, FL_W, -FL_H, FL_H, 0.0, FL_D, skip=("-z",))
    for sx in (-1, 1):  # uç kapakları difüzörün iki yanında
        x0, x1 = (FL_W - 0.035, FL_W) if sx > 0 else (-FL_W, -FL_W + 0.035)
        box("Isik_FloresanUc", x0, x1, -FL_H + 0.004, FL_H - 0.004, FL_D, FL_D + 0.024, skip=("-z",))

    group("Difuzor")
    # yamuk kesitli opal prizma, X boyunca
    xi = FL_W - 0.035
    prof = [(-0.048, FL_D), (-0.034, FL_D + 0.022), (0.034, FL_D + 0.022), (0.048, FL_D)]
    pts = [(-xi, y, z) for y, z in prof]
    extrude("Isik_FloresanDifuzor", pts, (2 * xi, 0, 0), caps=(False, False))
    write_obj("LowPolyFluorescentLight", FLUORESCENT, SCRIPT)


if __name__ == "__main__":
    emergency()
    fluorescent()
