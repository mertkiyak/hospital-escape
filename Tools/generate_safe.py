"""Güvenlik kasası - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolySafe.obj + .mtl
Kalın kapaklı çelik kasa; ön yüz +Z, pivot zeminde ortada. Ölçüler metre (0.52 x 0.44 x 0.42).
Duvara gömülebilir (ön yüz düz, flanş yok) ya da yere/rafa konabilir. Şifre girişi, kapağa monte edilen
Keypad_LowPoly modeliyle yapılır (Assets/Packages/keypad_asset); kapakta onun için çelik bir taban plakası var.

Etkileşimli parçalar ayrı `g` grubu olarak yazılır; Unity her grubu ayrı alt nesne yapar:
  Kapak      - kapak (menteşe ön sol kenarda, Y ekseni; kapak dışa, sola açılır)
  Kol        - üç kollu çevirme kolu (kendi merkezinde, Z ekseni etrafında döner)
  Surguler   - kapağın kilit kenarından gövdeye giren 3 sürgü (açılınca kapağın içine çekilir)
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Döndürülecek parçaların
menteşe noktaları script sonunda yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir).
Kullanım: python Tools/generate_safe.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models")
NAME = "LowPolySafe"

# Malzemeler: sRGB renk, Ks, Ns. Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye
# çevirdiğinden dosyaya renk^2.2 yazılır (bkz. generate_valve_handle.py).
MATERIALS = {
    "Kasa_Paint": ((0.23, 0.28, 0.30), 0.35, 50),   # dış boya (arduvaz)
    "Kasa_Inner": ((0.20, 0.20, 0.21), 0.10, 10),   # iç yüzler, kapak arası boşluk
    "Kasa_Felt":  ((0.40, 0.09, 0.09), 0.02, 5),    # taban ve raf keçesi
    "Kasa_Steel": ((0.64, 0.65, 0.67), 0.65, 90),   # menteşe, kol, sürgüler, keypad plakası
    "Kasa_Dark":  ((0.07, 0.07, 0.08), 0.10, 10),   # kol göbeği, plaka çerçevesi
    "Kasa_Label": ((0.86, 0.84, 0.76), 0.10, 10),   # etiket
    "Kasa_Ink":   ((0.08, 0.08, 0.08), 0.05, 10),   # etiket yazısı
}

verts, norms, faces = [], [], []  # faces: (grup, mtl, [(vi, ni), ...])
GROUP = ["Govde"]
PIVOTS = {}  # grup -> (menteşe noktası, dönme ekseni)


def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def norm(a):
    l = math.sqrt(dot(a, a)) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


def vert(p):
    verts.append(p)
    return len(verts)


def nrm(d):
    norms.append(norm(d))
    return len(norms)


def group(name):
    GROUP[0] = name


def poly(mtl, ps, hint):
    """Düz gölgeli çokgen; sarım yönü 'hint' ile uyuşmuyorsa çevrilir."""
    nr = norm(cross(sub(ps[1], ps[0]), sub(ps[2], ps[0])))
    if dot(nr, hint) < 0:
        ps, nr = ps[::-1], mul(nr, -1)
    ni = nrm(nr)
    faces.append((GROUP[0], mtl, [(vert(p), ni) for p in ps]))


def smooth_poly(mtl, ps, ns, hint):
    """Köşe başına normallı çokgen (silindir yanları)."""
    c = cross(sub(ps[1], ps[0]), sub(ps[2], ps[0]))
    if dot(c, hint) < 0:
        ps, ns = ps[::-1], ns[::-1]
    faces.append((GROUP[0], mtl, [(vert(p), nrm(d)) for p, d in zip(ps, ns)]))


def box(mtl, x0, x1, y0, y1, z0, z1, skip=(), face_mtl=None):
    """Eksen hizalı kutu. skip: atlanacak yüzler ('+x', '-z' ...); face_mtl: yüz -> malzeme."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    u, v, w = ((x1 - x0) / 2, 0, 0), (0, (y1 - y0) / 2, 0), (0, 0, (z1 - z0) / 2)
    for name, a, b, d in (("+x", v, w, u), ("-x", v, w, mul(u, -1)),
                          ("+y", u, w, v), ("-y", u, w, mul(v, -1)),
                          ("+z", u, v, w), ("-z", u, v, mul(w, -1))):
        if name in skip:
            continue
        fc = add(c, d)
        poly((face_mtl or {}).get(name, mtl),
             [add(fc, add(mul(a, sa), mul(b, sb))) for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1))], d)


def basis(axis):
    a = norm(axis)
    ref = (0, 1, 0) if abs(a[1]) < 0.9 else (1, 0, 0)
    t1 = norm(cross(a, ref))
    return a, t1, cross(a, t1)


def cyl(mtl, a, b, r, seg=10, caps=(True, True), cap_mtl=None):
    """a'dan b'ye silindir."""
    ax, t1, t2 = basis(sub(b, a))
    ring_a, ring_b, dirs = [], [], []
    for i in range(seg):
        ang = 2 * math.pi * i / seg
        d = add(mul(t1, math.cos(ang)), mul(t2, math.sin(ang)))
        dirs.append(d)
        ring_a.append(add(a, mul(d, r)))
        ring_b.append(add(b, mul(d, r)))
    for i in range(seg):
        j = (i + 1) % seg
        smooth_poly(mtl, [ring_a[i], ring_a[j], ring_b[j], ring_b[i]], [dirs[k] for k in (i, j, j, i)], add(dirs[i], dirs[j]))
    if caps[0]:
        poly(cap_mtl or mtl, ring_a, mul(ax, -1))
    if caps[1]:
        poly(cap_mtl or mtl, ring_b, ax)


# --- 3x5 piksel yazı (DigitalClock / alet dolabı ile aynı stil) ---
FONT = {
    "A": [".X.", "X.X", "XXX", "X.X", "X.X"],
    "K": ["X.X", "X.X", "XX.", "X.X", "X.X"],
    "S": [".XX", "X..", ".X.", "..X", "XX."],
}


def pixel_text(mtl, text, center, right, up, px):
    """center'da, right/up düzlemine (normal = right x up) piksel yazı."""
    normal = cross(right, up)
    w = (4 * len(text) - 1) * px
    left_top = add(center, add(mul(right, -w / 2), mul(up, 2.5 * px)))
    for k, ch in enumerate(text):
        for r, line in enumerate(FONT[ch]):
            c = 0
            while c < 3:  # yatay piksel dizilerini tek dörtgende birleştir
                if line[c] != "X":
                    c += 1
                    continue
                c2 = c
                while c2 + 1 < 3 and line[c2 + 1] == "X":
                    c2 += 1
                p = add(left_top, add(mul(right, (4 * k + c) * px), mul(up, -r * px)))
                dx, dy = mul(right, (c2 - c + 1) * px), mul(up, -px)
                poly(mtl, [p, add(p, dx), add(add(p, dx), dy), add(p, dy)], normal)
                c = c2 + 1


# =====================================================================
# Ölçüler
W, H, D = 0.52, 0.44, 0.42
T = 0.035              # duvar kalınlığı
DT = 0.065             # kapak kalınlığı
GAP = 0.003            # kapak ile kasa ağzı arasındaki boşluk
ZB = -D / 2            # arka yüz
ZF = D / 2             # gövdenin ön yüzü
ZD = ZF - 0.004        # kapağın ön yüzü (ağza hafif gömük)
ZI = ZD - DT           # kapağın arka yüzü
SHELF_Y = 0.235        # raf üst yüzü
INNER = "Kasa_Inner"

# Kapağa yerleşim (OBJ koordinatı; Unity'de X ters, yani OBJ -X = önden bakınca sol)
X0, X1 = -W / 2 + T, W / 2 - T          # kasa ağzı
DX0, DX1 = X0 + GAP, X1 - GAP           # kapak
DY0, DY1 = T + GAP, H - T - GAP
HINGE_X = X0                            # menteşe: ağzın sol ön kenarı
KOL = (-0.085, 0.215)                   # çevirme kolu merkezi (sol yarı)
KEYPAD = (0.098, 0.228)                 # keypad merkezi (sağ yarı)
KEYPAD_SCALE = 0.75                     # Keypad_LowPoly 15 x 26 cm -> ~11 x 19.5 cm
PLATE = (0.15 * KEYPAD_SCALE + 0.016, 0.26 * KEYPAD_SCALE + 0.016)
PLATE_T = 0.004

# --- Gövde: yan duvarlar, üst, taban, arka (içe bakan yüzler koyu, taban keçe) ---
box("Kasa_Paint", -W / 2, X0, 0.0, H, ZB, ZF, face_mtl={"+x": INNER})
box("Kasa_Paint", X1, W / 2, 0.0, H, ZB, ZF, face_mtl={"-x": INNER})
box("Kasa_Paint", X0, X1, H - T, H, ZB, ZF, skip=("-x", "+x"), face_mtl={"-y": INNER})
box("Kasa_Paint", X0, X1, 0.0, T, ZB, ZF, skip=("-x", "+x"), face_mtl={"+y": "Kasa_Felt"})
box("Kasa_Paint", X0, X1, T, H - T, ZB, ZB + T, skip=("-x", "+x", "-y", "+y"), face_mtl={"+z": INNER})

# raf: önü aşağı kıvrık sac, üstü keçe
box(INNER, X0, X1, SHELF_Y - 0.012, SHELF_Y, ZB + T, ZI - 0.035, skip=("-x", "+x", "-z"), face_mtl={"+y": "Kasa_Felt"})
box(INNER, X0, X1, SHELF_Y - 0.03, SHELF_Y, ZI - 0.035, ZI - 0.025, skip=("-x", "+x"))

# sağ iç duvarda sürgü yuvaları (kapak kapalıyken sürgüler buraya girer)
BOLT_Y = (DY0 + 0.07, (DY0 + DY1) / 2, DY1 - 0.07)
BOLT_Z = (ZD + ZI) / 2
BOLT_R = 0.011
for y in BOLT_Y:
    poly("Kasa_Dark", [(X1 - 0.0004, y - 0.015, BOLT_Z - 0.015), (X1 - 0.0004, y + 0.015, BOLT_Z - 0.015),
                       (X1 - 0.0004, y + 0.015, BOLT_Z + 0.015), (X1 - 0.0004, y - 0.015, BOLT_Z + 0.015)], (-1, 0, 0))

# menteşe kovanları: yuvarlak oldukları için gövdede kalabilirler; eksenleri kapak pivotunda
for y in (DY0 + 0.05, DY1 - 0.05):
    cyl("Kasa_Steel", (HINGE_X - 0.004, y - 0.03, ZF + 0.004), (HINGE_X - 0.004, y + 0.03, ZF + 0.004), 0.009, seg=10)

# --- Kapak ---
group("Kapak")
box("Kasa_Paint", DX0, DX1, DY0, DY1, ZI, ZD, face_mtl={"-z": INNER})
# ön yüzde içe basılmış çerçeve hissi: kenarlardan 2.5 cm içeride ince bir pervaz
IN = 0.025
for x0, x1, y0, y1 in ((DX0 + IN, DX1 - IN, DY1 - IN - 0.006, DY1 - IN),
                       (DX0 + IN, DX1 - IN, DY0 + IN, DY0 + IN + 0.006),
                       (DX0 + IN, DX0 + IN + 0.006, DY0 + IN + 0.006, DY1 - IN - 0.006),
                       (DX1 - IN - 0.006, DX1 - IN, DY0 + IN + 0.006, DY1 - IN - 0.006)):
    box("Kasa_Paint", x0, x1, y0, y1, ZD, ZD + 0.004, skip=("-z",))
# keypad taban plakası (koyu çerçeve + çelik plaka)
kx, ky = KEYPAD
pw, ph = PLATE
box("Kasa_Dark", kx - pw / 2 - 0.004, kx + pw / 2 + 0.004, ky - ph / 2 - 0.004, ky + ph / 2 + 0.004, ZD, ZD + 0.002, skip=("-z",))
box("Kasa_Steel", kx - pw / 2, kx + pw / 2, ky - ph / 2, ky + ph / 2, ZD + 0.002, ZD + PLATE_T, skip=("-z",))
# kolun arkasındaki yuvarlak taban (rozet)
cyl("Kasa_Steel", (KOL[0], KOL[1], ZD), (KOL[0], KOL[1], ZD + 0.004), 0.034, seg=16, caps=(False, True))
# etiket (kapağın altında, ortada)
box("Kasa_Label", -0.035, 0.035, DY0 + 0.040, DY0 + 0.062, ZD, ZD + 0.002, skip=("-z",))
pixel_text("Kasa_Ink", "KASA", (0.0, DY0 + 0.051, ZD + 0.0026), (1, 0, 0), (0, 1, 0), 0.0028)
# kapağın iç yüzünde kilit mekanizması kapağı (açılınca görünür)
box("Kasa_Steel", DX0 + 0.05, DX1 - 0.05, DY0 + 0.05, DY1 - 0.05, ZI - 0.006, ZI, skip=("+z",))
PIVOTS["Kapak"] = ((HINGE_X, 0.0, ZF), (0, 1, 0))

# --- Çevirme kolu: göbek + üç kol + uç topları ---
group("Kol")
hx, hy = KOL
cyl("Kasa_Dark", (hx, hy, ZD + 0.004), (hx, hy, ZD + 0.030), 0.019, seg=12, cap_mtl="Kasa_Steel")
for k in range(3):
    a = math.radians(90 + 120 * k)
    d = (math.cos(a), math.sin(a), 0.0)
    a0 = add((hx, hy, ZD + 0.020), mul(d, 0.015))
    a1 = add((hx, hy, ZD + 0.020), mul(d, 0.068))
    cyl("Kasa_Steel", a0, a1, 0.0055, seg=8, caps=(False, False))
    cyl("Kasa_Steel", a1, add(a1, mul(d, 0.018)), 0.0095, seg=10)  # uç topuzu
PIVOTS["Kol"] = ((hx, hy, ZD), (0, 0, 1))

# --- Sürgüler: kapağın kilit (sağ) kenarından gövdeye 2 cm girer ---
group("Surguler")
for y in BOLT_Y:
    cyl("Kasa_Steel", (DX1 - 0.03, y, BOLT_Z), (DX1 + 0.022, y, BOLT_Z), BOLT_R, seg=10)
PIVOTS["Surguler"] = ((0.0, 0.0, 0.0), (1, 0, 0))
group("Govde")

# --- Yaz ---
os.makedirs(OUT_DIR, exist_ok=True)
order = []
for g, _, _ in faces:
    if g not in order:
        order.append(g)
with open(os.path.join(OUT_DIR, NAME + ".obj"), "w", newline="\n") as f:
    f.write(f"# {NAME} - procedurally generated (Tools/generate_safe.py)\n")
    f.write(f"mtllib {NAME}.mtl\n")
    for p in verts:
        f.write("v %.5f %.5f %.5f\n" % p)
    for d in norms:
        f.write("vn %.4f %.4f %.4f\n" % d)
    for g in order:  # Unity'nin OBJ içe aktarıcısı yalnız 'g' satırlarıyla parçalara ayırır
        f.write(f"g {g}\n")
        current = None
        for fg, mtl, fv in faces:
            if fg != g:
                continue
            if mtl != current:
                f.write(f"usemtl {mtl}\n")
                current = mtl
            f.write("f " + " ".join(f"{a}//{b}" for a, b in fv) + "\n")

with open(os.path.join(OUT_DIR, NAME + ".mtl"), "w", newline="\n") as f:
    for name, (rgb, ks, ns) in MATERIALS.items():
        kd = " ".join("%.4f" % (c ** 2.2) for c in rgb)
        f.write(f"newmtl {name}\nKd {kd}\nKa 0.10 0.10 0.10\nKs {ks:.2f} {ks:.2f} {ks:.2f}\nNs {ns}\n\n")

print(f"{NAME}: {len(verts)} vertices, {len(faces)} faces, groups: {', '.join(order)}")
print("Pivotlar (OBJ koordinatı -> Unity yerel koordinatı, X ters):")
for g, (p, ax) in PIVOTS.items():
    print(f"  {g:12s} nokta ({p[0]:.4f}, {p[1]:.4f}, {p[2]:.4f}) -> ({-p[0] + 0.0:.4f}, {p[1]:.4f}, {p[2]:.4f})  eksen {ax}")
print(f"Keypad (Unity yerel): merkez ({-KEYPAD[0]:.4f}, {KEYPAD[1]:.4f}), arka yüzü z = {ZD + PLATE_T:.4f}, ölçek {KEYPAD_SCALE}")
print(f"Sürgüler: açılınca Unity yerel +X yönünde {0.022 + GAP + 0.004:.3f} çekilir.")
