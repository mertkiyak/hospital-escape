"""Kapı yanı kart okuyucu (kaydırmalı / swipe) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyCardReader.obj + .mtl
Kullanım: python Tools/generate_card_reader.py

Duvara vidalanan dik okuyucu: üstte öne eğik başlık ve kırmızı durum LED'i, altında öne çıkan gri kılavuz bloğu;
bloğun ortasında yukarıdan aşağıya boydan boya açık dikey kart yarığı vardır. Kart, düzlemi duvara dik, bir kenarı
yarığa girmiş halde yukarıdan aşağı kaydırılır. Kılavuz başlıktan daha öne çıkar, yani yarıktaki kart başlığın önünden
geçer, hiçbir yere çarpmaz. Arka yüz z=0, ön +Z, pivot arka yüzün ortası (y=0). Yazı yok. Gruplar:
  Govde   - koyu mor gövde + eğik başlık + vidalar
  Kilavuz - gri kılavuz bloğu (iki yanak + arka), yarık içi koyu
  Led     - başlığın önündeki durum LED'i (Unity'de ışıyan malzeme takılır)
Yarığın ölçüleri (Unity yerel; X simetrik): üst ağız y=SLOT_TOP, alt ağız y=SLOT_BOTTOM, yarığın ön ağzı z=GUIDE_FRONT,
derinliği SLOT_DEPTH (kartın yarığa giren kısmı). Builder (CardReaderBuilder.cs) bu değerleri kullanır.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import obj_builder as ob
from obj_builder import box, extrude, group

SCRIPT = "Tools/generate_card_reader.py"

W = 0.040            # gövde yarı genişliği
BODY_Y0, BODY_Y1, BODY_D = -0.120, 0.030, 0.030
HEAD_Y1, HEAD_D = 0.115, 0.055
GUIDE_HALF = 0.016   # kılavuz yarı genişliği
GUIDE_FRONT = 0.075
SLOT_TOP, SLOT_BOTTOM = 0.020, -0.090
SLOT_HALF = 0.0022   # yarık yarı genişliği (kart 1.6 mm)
SLOT_DEPTH = 0.016


def main():
    mats = {
        "Kart_Govde":  ((0.29, 0.22, 0.31), 0.25, 30),
        "Kart_Basl":   ((0.35, 0.27, 0.38), 0.25, 30),
        "Kart_Kilavuz": ((0.62, 0.63, 0.66), 0.40, 60),
        "Kart_Yarik":  ((0.07, 0.07, 0.08), 0.10, 10),
        "Kart_Vida":   ((0.55, 0.56, 0.58), 0.70, 90),
        "Kart_Led":    ((0.85, 0.10, 0.06), 0.20, 20),
    }

    group("Govde")
    box("Kart_Govde", -W, W, BODY_Y0, BODY_Y1, 0.0, BODY_D)
    # başlık: yan profil (y, z) X boyunca uzatılır; üstü öne-aşağı eğik
    prof = [(BODY_Y1, 0.0), (BODY_Y1, HEAD_D), (HEAD_Y1 - 0.030, HEAD_D), (HEAD_Y1, HEAD_D - 0.030), (HEAD_Y1, 0.0)]
    extrude("Kart_Basl", [(-W, y, z) for y, z in prof], (2 * W, 0, 0))
    for y in (BODY_Y0 + 0.012,):
        for x in (-W + 0.010, W - 0.010):
            ob.cyl("Kart_Vida", (x, y, BODY_D), (x, y, BODY_D + 0.0012), 0.0025, seg=8)

    group("Kilavuz")
    z_back = GUIDE_FRONT - SLOT_DEPTH
    box("Kart_Kilavuz", -GUIDE_HALF, GUIDE_HALF, SLOT_BOTTOM, SLOT_TOP, BODY_D, z_back, skip=("-z",))
    box("Kart_Kilavuz", -GUIDE_HALF, -SLOT_HALF, SLOT_BOTTOM, SLOT_TOP, z_back, GUIDE_FRONT, skip=("-z",))
    box("Kart_Kilavuz", SLOT_HALF, GUIDE_HALF, SLOT_BOTTOM, SLOT_TOP, z_back, GUIDE_FRONT, skip=("-z",))
    # yarığın dibi koyu (ön kutunun +z yüzü kılavuzun üstünde kalır, ayrı ince şerit)
    box("Kart_Yarik", -SLOT_HALF, SLOT_HALF, SLOT_BOTTOM, SLOT_TOP, z_back, z_back + 0.0004, skip=("-z",))
    # yanaklarda yarığa bakan iç yüzler koyu
    box("Kart_Yarik", -SLOT_HALF - 0.0003, -SLOT_HALF, SLOT_BOTTOM, SLOT_TOP, z_back, GUIDE_FRONT - 0.002, skip=("-z",))
    box("Kart_Yarik", SLOT_HALF, SLOT_HALF + 0.0003, SLOT_BOTTOM, SLOT_TOP, z_back, GUIDE_FRONT - 0.002, skip=("-z",))
    ob.PIVOTS["Kilavuz"] = ((0, SLOT_TOP, GUIDE_FRONT), (0, -1, 0),
                            f"yarığın üst-ön ağzı; yarık aşağı {SLOT_TOP - SLOT_BOTTOM:.3f} m, derinlik {SLOT_DEPTH}")

    group("Led")
    box("Kart_Led", -0.011, 0.011, 0.050, 0.066, HEAD_D, HEAD_D + 0.0025, skip=("-z",))

    ob.write_obj("LowPolyCardReader", mats, SCRIPT)


if __name__ == "__main__":
    main()
