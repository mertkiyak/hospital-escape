"""Güvenlik kamerası (SENTINEL) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolySecurityCamera.obj + .mtl
Yere konan ayaklı CCTV kamerası; lens +Z, pivot zeminde ortada. Ölçüler metre (yükseklik ~1.65).
Muhafazanın üstünde güneşlik ve SENTINEL yazısı, ön yüzde lens + kızılötesi LED halkası + durum LED'i var.

Etkileşimli parçalar ayrı `g` grubu olarak yazılır; Unity her grubu ayrı alt nesne yapar:
  Ayak    - ağır taban, iki kademeli direk, tepe diski (sabit)
  Mafsal  - boyun ve çatal (Y ekseninde sağa/sola döner)
  Kamera  - muhafaza, lens, güneşlik (çatalın içinde X ekseninde eğilir; TILT kadar eğik üretilir)
  Led     - durum LED'i (Unity'de ışıyan malzeme takılabilsin diye ayrı)
  Kablo   - kameranın arkasından direk boyunca tabana inen kablo
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Döndürülecek parçaların
menteşe noktaları script sonunda yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir).
Kullanım: python Tools/generate_security_camera.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models")
NAME = "LowPolySecurityCamera"

# Malzemeler: sRGB renk, Ks, Ns. Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye
# çevirdiğinden dosyaya renk^2.2 yazılır (bkz. generate_valve_handle.py).
MATERIALS = {
    "Kam_Beyaz": ((0.74, 0.74, 0.70), 0.30, 40),   # muhafaza ve güneşlik (eskimiş kırık beyaz)
    "Kam_Koyu":  ((0.15, 0.16, 0.17), 0.25, 30),   # taban, çatal, ön çerçeve, arka kapak
    "Kam_Metal": ((0.52, 0.53, 0.55), 0.60, 80),   # direk, cıvatalar
    "Kam_Lens":  ((0.07, 0.07, 0.08), 0.40, 60),   # lens gövdesi
    "Kam_Cam":   ((0.03, 0.06, 0.12), 0.95, 200),  # lens camı
    "Kam_IR":    ((0.24, 0.05, 0.08), 0.70, 90),   # kızılötesi LED'ler
    "Kam_Led":   ((0.90, 0.08, 0.05), 0.20, 20),   # durum LED'i
    "Kam_Kablo": ((0.05, 0.05, 0.05), 0.10, 10),
}

verts, norms, faces = [], [], []  # faces: (grup, mtl, [(vi, ni), ...])
GROUP = ["Ayak"]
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


def box(mtl, x0, x1, y0, y1, z0, z1, skip=()):
    """Eksen hizalı kutu. skip: atlanacak yüzler ('+x', '-z' ...)."""
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    u, v, w = ((x1 - x0) / 2, 0, 0), (0, (y1 - y0) / 2, 0), (0, 0, (z1 - z0) / 2)
    for name, a, b, d in (("+x", v, w, u), ("-x", v, w, mul(u, -1)),
                          ("+y", u, w, v), ("-y", u, w, mul(v, -1)),
                          ("+z", u, v, w), ("-z", u, v, mul(w, -1))):
        if name in skip:
            continue
        fc = add(c, d)
        poly(mtl, [add(fc, add(mul(a, sa), mul(b, sb))) for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1))], d)


def basis(axis):
    a = norm(axis)
    ref = (0, 1, 0) if abs(a[1]) < 0.9 else (1, 0, 0)
    t1 = norm(cross(a, ref))
    return a, t1, cross(a, t1)


def cone(mtl, a, b, ra, rb, seg=10, caps=(True, True), cap_mtl=None):
    """a'dan b'ye kesik koni (ra = rb ise silindir)."""
    ax, t1, t2 = basis(sub(b, a))
    length = math.sqrt(dot(sub(b, a), sub(b, a)))
    ring_a, ring_b, dirs = [], [], []
    for i in range(seg):
        ang = 2 * math.pi * i / seg
        d = add(mul(t1, math.cos(ang)), mul(t2, math.sin(ang)))
        dirs.append(add(mul(d, length), mul(ax, ra - rb)))  # normal, koninin eğimini izler
        ring_a.append(add(a, mul(d, ra)))
        ring_b.append(add(b, mul(d, rb)))
    for i in range(seg):
        j = (i + 1) % seg
        smooth_poly(mtl, [ring_a[i], ring_a[j], ring_b[j], ring_b[i]], [dirs[k] for k in (i, j, j, i)], add(dirs[i], dirs[j]))
    if caps[0]:
        poly(cap_mtl or mtl, ring_a, mul(ax, -1))
    if caps[1]:
        poly(cap_mtl or mtl, ring_b, ax)


def cyl(mtl, a, b, r, seg=10, caps=(True, True), cap_mtl=None):
    cone(mtl, a, b, r, r, seg, caps, cap_mtl)


def chamfer_rect(hw, y0, y1, c):
    """Köşeleri pahlı dikdörtgen kesit: (x, y) noktaları."""
    return [(-hw + c, y0), (hw - c, y0), (hw, y0 + c), (hw, y1 - c),
            (hw - c, y1), (-hw + c, y1), (-hw, y1 - c), (-hw, y0 + c)]


def prism(mtl, profile, z0, z1, caps=(True, True), cap_mtl=None):
    """(x, y) kesitini z0..z1 boyunca uzatır."""
    cx = sum(p[0] for p in profile) / len(profile)
    cy = sum(p[1] for p in profile) / len(profile)
    n = len(profile)
    for i in range(n):
        p, q = profile[i], profile[(i + 1) % n]
        poly(mtl, [(p[0], p[1], z0), (q[0], q[1], z0), (q[0], q[1], z1), (p[0], p[1], z1)],
             ((p[0] + q[0]) / 2 - cx, (p[1] + q[1]) / 2 - cy, 0))
    if caps[0]:
        poly(cap_mtl or mtl, [(x, y, z0) for x, y in profile], (0, 0, -1))
    if caps[1]:
        poly(cap_mtl or mtl, [(x, y, z1) for x, y in profile], (0, 0, 1))


def tube(mtl, points, r, seg=6):
    """Noktalardan geçen kablo (Catmull-Rom ile yumuşatılmış, her segment bir silindir)."""
    pts = [points[0]] + list(points) + [points[-1]]
    path = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for k in range(6):
            t = k / 6
            path.append(tuple(0.5 * (2 * p1[c] + (p2[c] - p0[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t * t
                                     + (3 * p1[c] - p0[c] - 3 * p2[c] + p3[c]) * t * t * t) for c in range(3)))
    path.append(points[-1])
    for a, b in zip(path, path[1:]):
        cyl(mtl, a, b, r, seg=seg, caps=(False, False))


# --- 3x5 piksel yazı (DigitalClock / alet dolabı ile aynı stil) ---
FONT = {
    "S": [".XX", "X..", ".X.", "..X", "XX."],
    "E": ["XXX", "X..", "XX.", "X..", "XXX"],
    "N": ["XX.", "X.X", "X.X", "X.X", "X.X"],
    "T": ["XXX", ".X.", ".X.", ".X.", ".X."],
    "I": ["XXX", ".X.", ".X.", ".X.", "XXX"],
    "L": ["X..", "X..", "X..", "X..", "XXX"],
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
POLE_TOP = 1.35        # direğin tepesi
HINGE_Y = POLE_TOP + 0.095  # eğilme ekseni (X)
TILT = 16.0            # kameranın aşağı eğikliği (derece)
BODY_Y0 = HINGE_Y + 0.05
BODY_Y1 = BODY_Y0 + 0.12
BODY_CY = (BODY_Y0 + BODY_Y1) / 2
Z_BACK, Z_BODY, Z_BEZEL = -0.20, 0.16, 0.185


def tilted(p):
    """Muhafaza noktasını eğilme ekseni etrafında TILT kadar çevirir (+Z ucu aşağı iner)."""
    a = math.radians(TILT)
    y, z = p[1] - HINGE_Y, p[2]
    return (p[0], HINGE_Y + y * math.cos(a) - z * math.sin(a), y * math.sin(a) + z * math.cos(a))


# --- Ayak: ağır taban + iki kademeli direk + tepe diski ---
group("Ayak")
cone("Kam_Koyu", (0, 0, 0), (0, 0.03, 0), 0.20, 0.19, seg=20, caps=(False, False))
cone("Kam_Koyu", (0, 0.03, 0), (0, 0.06, 0), 0.19, 0.05, seg=20, caps=(False, True))
cyl("Kam_Metal", (0, 0.05, 0), (0, 0.86, 0), 0.022, seg=10, caps=(False, False))
cone("Kam_Koyu", (0, 0.86, 0), (0, 0.91, 0), 0.031, 0.025, seg=10)  # kademe bileziği
cyl("Kam_Metal", (0, 0.91, 0), (0, POLE_TOP, 0), 0.017, seg=10, caps=(False, False))
cyl("Kam_Koyu", (0, POLE_TOP, 0), (0, POLE_TOP + 0.025, 0), 0.05, seg=14)
PIVOTS["Mafsal"] = ((0.0, POLE_TOP, 0.0), (0, 1, 0))

# --- Mafsal: boyun + çatal + cıvatalar ---
group("Mafsal")
cyl("Kam_Koyu", (0, POLE_TOP + 0.025, 0), (0, HINGE_Y - 0.04, 0), 0.026, seg=10, caps=(False, False))
box("Kam_Koyu", -0.04, 0.04, HINGE_Y - 0.045, HINGE_Y - 0.037, -0.026, 0.026)
for s in (-1, 1):
    x0, x1 = sorted((s * 0.032, s * 0.04))
    box("Kam_Koyu", x0, x1, HINGE_Y - 0.04, HINGE_Y + 0.018, -0.024, 0.024)
    cyl("Kam_Metal", (s * 0.04, HINGE_Y, 0), (s * 0.046, HINGE_Y, 0), 0.012, seg=8, caps=(False, True))

# --- Kamera: düz üretilir, sonunda TILT kadar çevrilir (Led dahil) ---
v0, n0 = len(verts), len(norms)
group("Kamera")
cyl("Kam_Koyu", (-0.03, HINGE_Y, 0), (0.03, HINGE_Y, 0), 0.028, seg=10)  # mafsal topuzu
box("Kam_Koyu", -0.03, 0.03, HINGE_Y + 0.02, BODY_Y0, -0.04, 0.04, skip=("+y",))
prism("Kam_Beyaz", chamfer_rect(0.075, BODY_Y0, BODY_Y1, 0.016), Z_BACK, Z_BODY, caps=(False, False))
prism("Kam_Koyu", chamfer_rect(0.08, BODY_Y0 - 0.005, BODY_Y1 + 0.005, 0.018), Z_BODY, Z_BEZEL)  # ön çerçeve
prism("Kam_Koyu", chamfer_rect(0.068, BODY_Y0 + 0.007, BODY_Y1 - 0.007, 0.014), Z_BACK - 0.015, Z_BACK)  # arka kapak
GLAND = (0, BODY_Y0 + 0.03, Z_BACK - 0.035)
cyl("Kam_Koyu", (0, BODY_Y0 + 0.03, Z_BACK - 0.015), GLAND, 0.012, seg=8)  # kablo rakoru
# lens: gövde, cam ve etrafında kızılötesi LED halkası
cone("Kam_Lens", (0, BODY_CY, Z_BEZEL), (0, BODY_CY, Z_BEZEL + 0.03), 0.042, 0.036, seg=18, caps=(False, True))
cyl("Kam_Cam", (0, BODY_CY, Z_BEZEL + 0.03), (0, BODY_CY, Z_BEZEL + 0.0315), 0.027, seg=18, caps=(False, True))
for k in range(8):
    a = math.radians(22.5 + 45 * k)
    x, y = 0.053 * math.cos(a), BODY_CY + 0.053 * math.sin(a)
    cyl("Kam_IR", (x, y, Z_BEZEL), (x, y, Z_BEZEL + 0.002), 0.005, seg=6, caps=(False, True))
# güneşlik: lensin önüne taşan ince sac; iki takozla gövdeye oturur
SH = BODY_Y1 + 0.014   # güneşliğin alt yüzü
box("Kam_Beyaz", -0.09, 0.09, SH, SH + 0.006, -0.175, 0.26)
for s in (-1, 1):
    x0, x1 = sorted((s * 0.084, s * 0.09))
    box("Kam_Beyaz", x0, x1, BODY_Y1 - 0.012, SH, -0.175, 0.26, skip=("+y",))
for z0, z1 in ((-0.10, -0.06), (0.06, 0.10)):
    box("Kam_Koyu", -0.05, 0.05, BODY_Y1, SH, z0, z1, skip=("-y", "+y"))
# Yazı güneşliğin üstünde, boyuna: X ters olduğundan Unity'de de doğru okunur
pixel_text("Kam_Koyu", "SENTINEL", (0, SH + 0.0072, 0.0425), (0, 0, 1), (1, 0, 0), 0.0085)

group("Led")  # çerçevenin alt köşesinde: üstte olsa izometrik görünüşte güneşliğin altında kalır
cyl("Kam_Led", (0.06, BODY_Y0 + 0.006, Z_BEZEL), (0.06, BODY_Y0 + 0.006, Z_BEZEL + 0.004), 0.006, seg=8, caps=(False, True))

verts[v0:] = [tilted(p) for p in verts[v0:]]
a = math.radians(TILT)
norms[n0:] = [(d[0], d[1] * math.cos(a) - d[2] * math.sin(a), d[1] * math.sin(a) + d[2] * math.cos(a)) for d in norms[n0:]]
PIVOTS["Kamera"] = ((0.0, HINGE_Y, 0.0), (1, 0, 0))

# --- Kablo: rakordan direğe sarkar, direğin arkasından tabana iner ---
group("Kablo")
g = tilted(GLAND)
tube("Kam_Kablo", [g, add(g, (0, -0.04, -0.035)), (0.012, POLE_TOP - 0.05, -0.085),
                   (0.0, POLE_TOP - 0.17, -0.024), (0.0, 0.95, -0.024)], 0.0055)
cyl("Kam_Kablo", (0, 0.95, -0.024), (0, 0.91, -0.034), 0.0055, seg=6, caps=(False, False))
cyl("Kam_Kablo", (0, 0.91, -0.034), (0, 0.08, -0.034), 0.0055, seg=6, caps=(False, False))
tube("Kam_Kablo", [(0, 0.08, -0.034), (0, 0.05, -0.05), (0, 0.045, -0.09)], 0.0055)
for y in (0.32, 0.62):  # kablo kelepçeleri
    cyl("Kam_Koyu", (0, y - 0.008, -0.006), (0, y + 0.008, -0.006), 0.036, seg=10)
group("Ayak")

# --- Yaz ---
os.makedirs(OUT_DIR, exist_ok=True)
order = []
for g, _, _ in faces:
    if g not in order:
        order.append(g)
with open(os.path.join(OUT_DIR, NAME + ".obj"), "w", newline="\n") as f:
    f.write(f"# {NAME} - procedurally generated (Tools/generate_security_camera.py)\n")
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
