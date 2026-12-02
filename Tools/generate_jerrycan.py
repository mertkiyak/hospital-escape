"""20 litrelik benzin bidonu (jerrycan) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyJerrycan.obj + .mtl
Klasik çelik bidon: 0.345 x 0.47 x 0.165 m (uzunluk X, yükseklik Y, kalınlık Z), kırmızı boya.
Geniş yüzlerde (±Z) kabartma X, üstünde "20L", altında "BENZİN" yazısı; ortadan geçen kaynak dikişi,
üstte üç paralel tutamak, +X uçtaki pahlı köşede 45° eğik ağız, menteşeli kapak ve tutamağa uzanan kilit kolu.
Pivot zeminde, gövdenin ortasında.

Gruplar (Unity her grubu ayrı alt nesne yapar):
  Govde  - gövde, X kabartmaları, dikiş, tutamaklar, ağız boynu, conta, menteşe
  Kapak  - kapak + kilit kolu (menteşe ekseni Z; noktayı script yazdırır)
  Yazi   - "20L" / "BENZİN" yazıları (ayrı malzeme)
Kullanım: python Tools/generate_jerrycan.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

NAME = "LowPolyJerrycan"

MATERIALS = {
    "Bid_Boya":  ((0.66, 0.11, 0.08), 0.35, 40),   # kırmızı boya
    "Bid_Metal": ((0.55, 0.56, 0.58), 0.60, 80),   # menteşe pimi
    "Bid_Conta": ((0.06, 0.06, 0.06), 0.10, 10),   # ağız contası
    "Bid_Yazi":  ((0.93, 0.89, 0.78), 0.10, 10),   # şablon yazı
}

FONT["2"] = ["XXX", "..X", "XXX", "X..", "XXX"]
FONT["0"] = ["XXX", "X.X", "X.X", "X.X", "XXX"]

# =====================================================================
X0, X1 = -0.1725, 0.1725
Y0, Y1 = 0.005, 0.41        # alt: dikiş zemine değsin diye 5 mm yukarıda
ZS, ZF = 0.068, 0.0825      # yan bant yarı derinliği, geniş yüz
BEV = 0.0125                # geniş yüzün bant içine çekilmesi (pah)
CH = (0.018, 0.018, 0.075, 0.022)  # köşe pahları: sol alt, sağ alt, sağ üst (ağız), sol üst
K = 2 - math.sqrt(2)


def profile(d):
    """d kadar dışa (d < 0: içe) ötelenmiş pahlı dikdörtgen kesit (x, y), saat yönü tersine."""
    x0, x1, y0, y1 = X0 - d, X1 + d, Y0 - d, Y1 + d
    bl, br, tr, tl = [c + d * K for c in CH]
    return [(x0 + bl, y0), (x1 - br, y0), (x1, y0 + br), (x1, y1 - tr),
            (x1 - tr, y1), (x0 + tl, y1), (x0, y1 - tl), (x0, y0 + bl)]


CX, CY = 0.0, (Y0 + Y1) / 2


def band(mtl, pa, za, pb, zb):
    """İki kesit arası şerit (pa @ za -> pb @ zb)."""
    n = len(pa)
    for i in range(n):
        j = (i + 1) % n
        out = ((pa[i][0] + pa[j][0]) / 2 - CX, (pa[i][1] + pa[j][1]) / 2 - CY, 0)
        poly(mtl, [(pa[i][0], pa[i][1], za), (pa[j][0], pa[j][1], za),
                   (pb[j][0], pb[j][1], zb), (pb[i][0], pb[i][1], zb)], out)


def ridge(mtl, a, b, s, wb=0.016, wt=0.010, h=0.005):
    """Geniş yüzde (z = s*ZF) a'dan b'ye trapez kesitli kabartma çubuk."""
    d = norm((b[0] - a[0], b[1] - a[1], 0))
    p = (-d[1], d[0], 0)
    z0, z1 = s * ZF, s * (ZF + h)
    ta, tb = add((a[0], a[1], 0), mul(d, wb - wt)), add((b[0], b[1], 0), mul(d, wt - wb))

    def P(c, side, w, z):
        q = add(c, mul(p, side * w))
        return (q[0], q[1], z)
    A, B = (a[0], a[1], 0), (b[0], b[1], 0)
    poly(mtl, [P(ta, -1, wt, z1), P(tb, -1, wt, z1), P(tb, 1, wt, z1), P(ta, 1, wt, z1)], (0, 0, s))
    for side in (-1, 1):
        poly(mtl, [P(A, side, wb, z0), P(B, side, wb, z0), P(tb, side, wt, z1), P(ta, side, wt, z1)],
             add(mul(p, side), (0, 0, s * 0.5)))
    poly(mtl, [P(A, -1, wb, z0), P(A, 1, wb, z0), P(ta, 1, wt, z1), P(ta, -1, wt, z1)], add(mul(d, -1), (0, 0, s * 0.5)))
    poly(mtl, [P(B, -1, wb, z0), P(B, 1, wb, z0), P(tb, 1, wt, z1), P(tb, -1, wt, z1)], add(d, (0, 0, s * 0.5)))


# --- Govde ---
group("Govde")
P0, P1, PD = profile(0), profile(-BEV), profile(0.004)
band("Bid_Boya", P0, -ZS, P0, ZS)
for s in (-1, 1):
    band("Bid_Boya", P0, s * ZS, P1, s * ZF)
    poly("Bid_Boya", [(x, y, s * ZF) for x, y in P1], (0, 0, s))
    band("Bid_Boya", P0, s * 0.006, PD, 0.0)   # kaynak dikişi (üçgen kesitli boncuk)
    # X kabartması
    XA, YA, YB = 0.115, 0.06, 0.35
    ridge("Bid_Boya", (-XA, YA), (XA, YB), s)
    ridge("Bid_Boya", (XA, YA), (-XA, YB), s)

# tutamaklar: uç blokları + üç paralel çubuk
HY, HR, HXA, HXB = 0.455, 0.011, -0.115, 0.035
for xa, xb in ((HXA - 0.022, HXA), (HXB, HXB + 0.022)):
    c = 0.008
    pts = [(xa, Y1 - 0.005, -0.062), (xb, Y1 - 0.005, -0.062), (xb, HY + 0.013 - c, -0.062),
           (xb - c, HY + 0.013, -0.062), (xa + c, HY + 0.013, -0.062), (xa, HY + 0.013 - c, -0.062)]
    extrude("Bid_Boya", pts, (0, 0, 0.124))
for z in (-0.048, 0.0, 0.048):
    cyl("Bid_Boya", (HXA, HY, z), (HXB, HY, z), HR, seg=8, caps=(False, False))

# ağız: sağ üst pahın ortasında, pah yüzüne dik
N = (1 / math.sqrt(2), 1 / math.sqrt(2), 0)
T = (-1 / math.sqrt(2), 1 / math.sqrt(2), 0)
S = (X1 - CH[2] / 2, Y1 - CH[2] / 2, 0)
cone("Bid_Boya", add(S, mul(N, -0.002)), add(S, mul(N, 0.006)), 0.034, 0.026, seg=12, caps=(False, False))
cyl("Bid_Boya", add(S, mul(N, -0.004)), add(S, mul(N, 0.02)), 0.025, seg=12, caps=(False, False))
cyl("Bid_Conta", add(S, mul(N, 0.02)), add(S, mul(N, 0.024)), 0.028, seg=12, caps=(True, False))
HINGE = add(add(S, mul(N, 0.016)), mul(T, 0.032))
cyl("Bid_Metal", add(HINGE, (0, 0, -0.014)), add(HINGE, (0, 0, 0.014)), 0.007, seg=8)
box("Bid_Boya", HINGE[0] - 0.006, HINGE[0] + 0.006, HINGE[1] - 0.016, HINGE[1], -0.010, 0.010)  # menteşe kulağı

# --- Kapak + kilit kolu ---
group("Kapak")
cone("Bid_Boya", add(S, mul(N, 0.024)), add(S, mul(N, 0.05)), 0.031, 0.029, seg=12)
cyl("Bid_Boya", add(HINGE, (0, 0, -0.009)), add(HINGE, (0, 0, 0.009)), 0.0085, seg=8)  # kapak menteşe kolu
A, B = (0.158, 0.424), (0.062, 0.419)
d = norm((B[0] - A[0], B[1] - A[1], 0))
up = (-d[1], d[0], 0)
if up[1] < 0:
    up = mul(up, -1)
q = [add((A[0], A[1], 0), mul(up, -0.004)), add((B[0], B[1], 0), mul(up, -0.004)),
     add((B[0], B[1], 0), mul(up, 0.004)), add((A[0], A[1], 0), mul(up, 0.004))]
extrude("Bid_Boya", [add(p, (0, 0, -0.012)) for p in q], (0, 0, 0.024))
box("Bid_Boya", B[0] - 0.006, B[0] + 0.002, Y1 + 0.002, B[1] + 0.004, -0.012, 0.012)  # kolun ucundaki tırnak
PIVOTS["Kapak"] = (HINGE, (0, 0, 1), "kapak menteşesi (Z ekseni; açılınca +X'e doğru kalkar)")

# --- Yazılar ---
group("Yazi")
for s in (-1, 1):
    right = (s, 0, 0)  # Unity'de X ters: iki yüzde de soldan sağa okunur
    z = s * (ZF + 0.0008)
    pixel_text("Bid_Yazi", "20L", (0, 0.33, z), right, (0, 1, 0), 0.007)
    pixel_text("Bid_Yazi", "BENZİN", (0, 0.075, z), right, (0, 1, 0), 0.005)

write_obj(NAME, MATERIALS, "Tools/generate_jerrycan.py")
