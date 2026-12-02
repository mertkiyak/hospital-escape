"""Hasta bilekliği + kapı yanı bileklik okuyucusu - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyWristband.obj + .mtl, Assets/Models/LowPolyWristReader.obj + .mtl
Kullanım: python Tools/generate_wristband.py

Bileklik (LowPolyWristband): plakasında yalnız oda numarası (ROOM_NO) yazılı, sade plastik hasta bilekliği. Masaya yatık durur: bant dikey eksenli
(Y) basık bir halka, pivot zeminde halkanın ortasında. Okutulan yüz +Z'deki düz kimlik plakasıdır (içinde
RFID çipi var sayılır; yüzü boş, sadece hafif kabarık çerçeve). Gruplar:
  Bant   - yumuşak plastik kayış (halka)
  Plaka  - kimlik/RFID plakası (+Z'de, okuyucuya bu yüz değer; üstünde oda numarası)
  Klips  - plakanın iki yanındaki çıtçıt kilitleri

Okuyucu (LowPolyWristReader): kapı yanına duvara vidalanan temassız okuyucu. Arka yüz z=0, ön +Z,
pivot arka yüzün ortası. Yazı yok; okuma alanında temassız dalga simgesi çizgilerden. Gruplar:
  Govde        - koyu gövde, yan pahlar, vidalar
  Okuma_Alani  - açık gri dokunma alanı + dalga çizgileri
  Led          - üstte yatay durum LED şeridi (Unity'de ışıyan malzeme takılır)
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import obj_builder as ob
from obj_builder import add, mul, box, poly, smooth_poly, group, strip2d, pixel_text

SCRIPT = "Tools/generate_wristband.py"
ROOM_NO = "Q-07"   # hastanın odası; Scene02'de Scene03 kapısındaki tabela da aynısı


def reset():
    ob.verts.clear(); ob.norms.clear(); ob.faces.clear(); ob.PIVOTS.clear()


# ------------------------------------------------------------------ bileklik
BAND_W = 0.020        # bant genişliği (masada yükseklik)
BAND_T = 0.0022       # bant kalınlığı
RX, RZ = 0.036, 0.031  # halkanın dış yarıçapları (bilek elipsi)
SEG = 28


def ellipse_ring(mtl, rx, rz, t, y0, y1, seg, skip_angle=None):
    """XZ düzleminde elips bant (Y ekseni boyunca y0..y1). skip_angle: (orta, yarı genişlik) radyan - boş bırakılır."""
    def P(a, s, y):
        return ((rx - s) * math.cos(a), y, (rz - s) * math.sin(a))

    def N(a):
        return (math.cos(a) / rx, 0, math.sin(a) / rz)

    angs = [2 * math.pi * i / seg for i in range(seg + 1)]
    for i in range(seg):
        a, b = angs[i], angs[i + 1]
        m = (a + b) / 2
        if skip_angle is not None:
            d = (m - skip_angle[0] + math.pi) % (2 * math.pi) - math.pi
            if abs(d) < skip_angle[1]:
                continue
        na, nb = N(a), N(b)
        smooth_poly(mtl, [P(a, 0, y0), P(b, 0, y0), P(b, 0, y1), P(a, 0, y1)], [na, nb, nb, na], add(na, nb))
        smooth_poly(mtl, [P(a, t, y0), P(b, t, y0), P(b, t, y1), P(a, t, y1)],
                    [mul(na, -1), mul(nb, -1), mul(nb, -1), mul(na, -1)], mul(add(na, nb), -1))
        poly(mtl, [P(a, 0, y1), P(b, 0, y1), P(b, t, y1), P(a, t, y1)], (0, 1, 0))
        poly(mtl, [P(a, 0, y0), P(b, 0, y0), P(b, t, y0), P(a, t, y0)], (0, -1, 0))


def wristband():
    reset()
    mats = {
        "Bil_Bant":  ((0.86, 0.90, 0.93), 0.25, 30),   # soluk beyaz-mavi plastik
        "Bil_Plaka": ((0.95, 0.96, 0.96), 0.35, 50),   # boş beyaz plaka
        "Bil_Cerceve": ((0.62, 0.74, 0.84), 0.30, 40),  # plakanın kabarık kenarı
        "Bil_Klips": ((0.55, 0.66, 0.76), 0.40, 60),
        "Bil_Yazi": ((0.10, 0.14, 0.22), 0.20, 20),    # plakadaki oda numarası
    }
    y0, y1 = 0.0, BAND_W
    group("Bant")
    # plakanın arkası (+Z, açı pi/2) bant boşluğu değil, bant plakanın altından geçer
    ellipse_ring("Bil_Bant", RX, RZ, BAND_T, y0, y1, SEG)

    # Plaka: +Z'de bandın dışına yapışık düz kimlik plakası (okutulan yüz +Z)
    group("Plaka")
    pw, ph, pt = 0.036, 0.018, 0.0035
    z0 = RZ + 0.0010          # ön yüzün arkası
    zb = RZ - 0.0040          # arkası bandın kavisine girsin, uçlarda boşluk kalmasın
    yc = BAND_W / 2
    box("Bil_Plaka", -pw / 2, pw / 2, yc - ph / 2, yc + ph / 2, zb, z0 + pt)
    # kabarık çerçeve (yazı yok; sadece kenar)
    f, ft = 0.0016, 0.0006
    zf = z0 + pt
    box("Bil_Cerceve", -pw / 2, pw / 2, yc + ph / 2 - f, yc + ph / 2, zf, zf + ft)
    box("Bil_Cerceve", -pw / 2, pw / 2, yc - ph / 2, yc - ph / 2 + f, zf, zf + ft)
    box("Bil_Cerceve", -pw / 2, -pw / 2 + f, yc - ph / 2 + f, yc + ph / 2 - f, zf, zf + ft)
    box("Bil_Cerceve", pw / 2 - f, pw / 2, yc - ph / 2 + f, yc + ph / 2 - f, zf, zf + ft)
    # oda numarası (Scene02 kapısındaki tabelayla aynı): plakanın ortasına kabartma piksel yazı
    pixel_text("Bil_Yazi", ROOM_NO, (0, yc, zf + 0.0004), (1, 0, 0), (0, 1, 0), 0.0017)
    ob.PIVOTS["Plaka"] = ((0, yc, zf), (0, 0, 1), "okutulan yüzün ortası, normal +Z")

    # Klipsler: plakanın iki yanında bandın üstüne oturan çıtçıtlar
    group("Klips")
    for sx in (-1, 1):
        a = math.pi / 2 - sx * 0.62
        cx, cz = RX * math.cos(a), RZ * math.sin(a)
        ob.cyl("Bil_Klips", (cx * 1.0, yc, cz), (cx * 1.07, yc, cz * 1.07), 0.0045, seg=10)

    ob.write_obj("LowPolyWristband", mats, SCRIPT)


# ------------------------------------------------------------------ okuyucu
def reader():
    reset()
    mats = {
        "Oku_Govde": ((0.17, 0.18, 0.20), 0.30, 40),
        "Oku_Pah":   ((0.28, 0.29, 0.31), 0.35, 50),
        "Oku_Alan":  ((0.58, 0.61, 0.64), 0.40, 60),
        "Oku_Dalga": ((0.30, 0.33, 0.36), 0.30, 40),
        "Oku_Vida":  ((0.55, 0.56, 0.58), 0.70, 90),
        "Oku_Led":   ((0.85, 0.10, 0.06), 0.20, 20),
    }
    W, H, D = 0.085, 0.135, 0.022
    group("Govde")
    box("Oku_Govde", -W / 2, W / 2, -H / 2, H / 2, 0.0, D - 0.004)
    # ön pah: biraz küçük ön plaka
    box("Oku_Pah", -W / 2 + 0.004, W / 2 - 0.004, -H / 2 + 0.004, H / 2 - 0.004, D - 0.004, D, skip=("-z",))
    for y in (-H / 2 + 0.010, H / 2 - 0.010):
        ob.cyl("Oku_Vida", (0, y, D), (0, y, D + 0.0012), 0.0022, seg=8)

    # Okuma alanı: ön yüzün ortasında hafif kabarık açık panel
    group("Okuma_Alani")
    aw, ah = 0.058, 0.064
    ac = -0.004
    za = D + 0.0012
    box("Oku_Alan", -aw / 2, aw / 2, ac - ah / 2, ac + ah / 2, D, za, skip=("-z",))
    # temassız dalga simgesi: ortada nokta + üç yay (çizgi, yazı değil)
    zs = za + 0.0004
    o, r, u = (0, ac, zs), (1, 0, 0), (0, 1, 0)
    box("Oku_Dalga", -0.0025, 0.0025, ac - 0.008 - 0.0025, ac - 0.008 + 0.0025, za, zs, skip=("-z",))
    for rad in (0.010, 0.016, 0.022):
        pts = []
        for i in range(9):
            a = math.radians(-50 + 100 * i / 8)
            pts.append((rad * math.sin(a), rad * math.cos(a) - 0.008))
        strip2d("Oku_Dalga", pts, 0.0011, o, r, u)
    ob.PIVOTS["Okuma_Alani"] = ((0, ac, za), (0, 0, 1), "okuma noktası (ön yüz ortası), normal +Z")

    # LED şeridi
    group("Led")
    box("Oku_Led", -0.022, 0.022, H / 2 - 0.024, H / 2 - 0.018, D, D + 0.0016, skip=("-z",))

    ob.write_obj("LowPolyWristReader", mats, SCRIPT)


if __name__ == "__main__":
    wristband()
    reader()
