"""Sigorta kutusunun kapağı (Scene05 emergency_panel_door) -> Assets/Models/emergency_panel_door.obj

Elektrik_Tablosu'ndaki kapalı panoyla aynı düzen (generate_story_documents.py, draw_fusebox(open_=False)):
gri çerçeve, içinde bir ton açık yükseltilmiş panel, ortanın biraz üstünde yüksek gerilim üçgeni
(siyah kenar, sarı iç, siyah şimşek), sağ kenarda koyu dikey kol. Menteşe önden bakınca solda
(Unity yerel +X), kol sağda (Unity yerel -X).

Ölçüler eski kapakla aynı (0.40 x 0.50, arka yüz z=0.100, ön yüz z=0.112), gövdeye aynen kapanır.
Tek 'default' grubu: Unity'nin içe aktardığı mesh adı (ve sahnedeki referans) değişmesin.
OBJ'de X ters yazılır (Unity içe aktarıcısı çevirir), yani burada +X = önden bakınca sağ.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

W, H = 0.40, 0.50           # kapak
Z0, Z1 = 0.100, 0.112       # arka / ön yüz
HX, HY = W / 2, H / 2

# Tablodaki çizim (mm, sol üst köşe orijin, y aşağı) -> kapak düzlemi (x sağa, y yukarı)
def P(u, v):
    """u, v: tablodaki pano içinde 0..1 (soldan, üstten)."""
    return (-HX + u * W, HY - v * H)


group("default")

# --- gövde plakası (çerçeve rengi)
box("Door", -HX, HX, -HY, HY, Z0, Z1)

# --- yükseltilmiş iç panel (tablo: x 0.06..0.94, y 0.05..0.95)
ZP = Z1 + 0.004
(px0, py1), (px1, py0) = P(0.06, 0.05), P(0.94, 0.95)
box("Panel", px0, px1, py0, py1, Z1, ZP, skip=("-z",))

# --- yüksek gerilim üçgeni (tablo: merkez (0.5, 0.42), ts = 0.3 w)
tx, ty = P(0.5, 0.42)
ts = 0.3 * W


def tri(scale_b, scale_t, half):
    """Tablodaki üçgen: alt köşeler (±half, ty + scale_b*ts), tepe (0, ty - scale_t*ts) (y aşağı)."""
    return [(tx - half, ty - scale_b * ts), (tx + half, ty - scale_b * ts), (tx, ty + scale_t * ts)]


ZT0, ZT1 = ZP, ZP + 0.002
outer = tri(0.86, 0.86, ts)
extrude("Ink", [(x, y, ZT0) for x, y in outer], (0, 0, ZT1 - ZT0), caps=(False, True))
ZY = ZT1 + 0.001
inner = tri(0.72, 0.62, ts * 0.78)
poly("WarnYellow", [(x, y, ZY) for x, y in inner], (0, 0, 1))

# şimşek (tablo: bolt(cv, tx, ty + ts*0.1, ts*0.95)); içbükey, kulak kesmeyle üçgenlere bölünür
bs = ts * 0.95
bcx, bcy = tx, ty - 0.1 * ts
BOLT = [(0.14, -0.5), (-0.30, 0.06), (-0.02, 0.06), (-0.16, 0.5), (0.30, -0.10), (0.02, -0.10)]
bolt = [(bcx + u * bs, bcy - v * bs) for u, v in BOLT]


def ear_clip(pts):
    def area2(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])

    s = sum(area2((0, 0), pts[i], pts[(i + 1) % len(pts)]) for i in range(len(pts)))
    idx = list(range(len(pts)))
    if s < 0:
        idx.reverse()
    tris = []
    while len(idx) > 3:
        for k in range(len(idx)):
            a, b, c = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            if area2(pts[a], pts[b], pts[c]) <= 0:
                continue
            if any(area2(pts[a], pts[b], pts[q]) > 0 and area2(pts[b], pts[c], pts[q]) > 0
                   and area2(pts[c], pts[a], pts[q]) > 0 for q in idx if q not in (a, b, c)):
                continue
            tris.append((a, b, c))
            idx.pop(k)
            break
    tris.append(tuple(idx))
    return tris


ZB = ZY + 0.001
for a, b, c in ear_clip(bolt):
    poly("Ink", [(bolt[i][0], bolt[i][1], ZB) for i in (a, b, c)], (0, 0, 1))

# --- kol (tablo: x 0.82..0.88, y 0.50..0.64), metal ayna + öne çıkan koyu tutamak
(kx0, ky1), (kx1, ky0) = P(0.82, 0.50), P(0.88, 0.64)
box("Metal", kx0 - 0.006, kx1 + 0.006, ky0 - 0.008, ky1 + 0.008, ZP, ZP + 0.003, skip=("-z",))
box("Handle", kx0, kx1, ky0, ky1, ZP + 0.003, ZP + 0.020, skip=("-z",))

write_obj("emergency_panel_door", {
    "Door": ((150 / 255, 154 / 255, 152 / 255), 0.35, 30),
    "Panel": ((170 / 255, 174 / 255, 170 / 255), 0.35, 30),
    "Ink": ((32 / 255, 34 / 255, 38 / 255), 0.20, 20),
    "WarnYellow": ((250 / 255, 196 / 255, 40 / 255), 0.25, 20),
    "Metal": ((176 / 255, 178 / 255, 182 / 255), 0.70, 40),
    "Handle": ((60 / 255, 62 / 255, 66 / 255), 0.40, 30),
}, os.path.basename(__file__))
