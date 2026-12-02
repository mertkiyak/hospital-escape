"""Eczane (Scene06) duvar lambasının iç parçaları: Assets/Models/LowPolyUvLampParts.obj

Vendored ithappy lambası (medical_equipment_036) iki uç başlık + ortada dolu bir difüzörden oluşur. UvLampBuilder
difüzörü menteşeli kapağa çevirir; kapak açılınca görünen iç parçalar buradan gelir. Çerçeve lambanın yerel
çerçevesidir: arka yüz z=0 (duvar), ön +Z (oda), merkez x=y=0.

Gruplar:
  Yansitici  difüzörün arkasındaki beyaz yansıtıcı plaka
  Duy        ortadaki seramik duy (+Z'ye bakar)
  Ampul      ampul; pivot vida dibinin ucu, ekseni +Z (Dip = metal vida, Cam = cam balon). İki kopyası kullanılır
             (eski sarı ampul ve fenerden gelen UV ampul), malzemeleri builder'da değişir.

Elle düzenleme; bu script'i değiştirip yeniden çalıştır:  python Tools/generate_uv_lamp.py
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: F401,F403

MATERIALS = {
    "Yansitici": ((0.86, 0.87, 0.88), 0.35, 40),
    "Duy": ((0.92, 0.90, 0.84), 0.10, 10),
    "Dip": ((0.72, 0.70, 0.64), 0.60, 60),
    "Cam": ((0.98, 0.96, 0.88), 0.50, 80),
}

# Duyun önü; ampulün vida dibi buraya kadar girer (UvLamp.seatedBulbPosition ile aynı)
SOCKET_FRONT = 0.036
BULB_SEAT_Z = 0.022

group("Yansitici")
box("Yansitici", -0.222, 0.222, -0.104, 0.104, 0.0, 0.010)

group("Duy")
cyl("Duy", (0, 0, 0.010), (0, 0, 0.015), 0.026, seg=14)
cyl("Duy", (0, 0, 0.015), (0, 0, SOCKET_FRONT), 0.017, seg=14)

group("Ampul")
# Vida dibi (metal) + kontak ucu
cyl("Dip", (0, 0, -0.003), (0, 0, 0.0), 0.005, seg=10)
cone("Dip", (0, 0, 0.0), (0, 0, 0.018), 0.011, 0.0115, seg=12)
# Cam balon: profil (z, r)
profile = [(0.018, 0.0115), (0.026, 0.0155), (0.033, 0.0200), (0.041, 0.0225), (0.050, 0.0230),
           (0.059, 0.0205), (0.065, 0.0150), (0.069, 0.0070), (0.0705, 0.0)]
for (za, ra), (zb, rb) in zip(profile, profile[1:]):
    cone("Cam", (0, 0, za), (0, 0, zb), ra, rb, seg=12, caps=(False, False))

PIVOTS["Ampul"] = ((0, 0, 0), (0, 0, 1), f"vida dibi; takılıyken z = {BULB_SEAT_Z} (duyun önü {SOCKET_FRONT})")

write_obj("LowPolyUvLampParts", MATERIALS, "Tools/generate_uv_lamp.py")
