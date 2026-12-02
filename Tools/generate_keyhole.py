"""Mobilya kilidi (anahtar deliği) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyKeyhole.obj + .mtl
Çekmece/dolap önüne vidalanan pirinç kilit aynası + içinde dönen kilit göbeği. Ön yüz +Z, arka yüz z = 0
(yüzeye yapıştırılır), pivot anahtar deliğinin dönme ekseninde. Ölçüler metre (0.055 x 0.085, 6 mm kalınlık).
Anahtar deliğinin ölçüsü Scene01'deki 0.5 ölçekli LowPolyKey'e göredir (sap 9 mm, kalınlık 12 mm, dişler 21 mm).

Gruplar (Unity her grubu ayrı alt nesne yapar; OBJ'de dönüşüm olmadığından hepsinin pivotu modelin pivotudur):
  Plaka     - pirinç ayna + iki vida (sabit)
  Silindir  - kilit göbeği ve üstündeki siyah anahtar yolu (anahtarla birlikte Z ekseni etrafında döner)
Anahtar yolu simetrik olduğu için Unity'nin OBJ içe aktarıcısının X'i ters çevirmesi bir şey değiştirmez.
Kullanım: python Tools/generate_keyhole.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models")
NAME = "LowPolyKeyhole"

# Malzemeler: sRGB renk, Ks, Ns. Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye
# çevirdiğinden dosyaya renk^2.2 yazılır (bkz. generate_valve_handle.py).
MATERIALS = {
    "Kilit_Pirinc": ((0.72, 0.56, 0.26), 0.55, 70),   # ayna
    "Kilit_Gobek":  ((0.80, 0.66, 0.36), 0.65, 90),   # göbek (biraz daha parlak)
    "Kilit_Koyu":   ((0.30, 0.24, 0.14), 0.30, 30),   # vida başları
    "Kilit_Delik":  ((0.02, 0.02, 0.02), 0.00, 5),    # anahtar yolu
}

PLATE_W, PLATE_H = 0.055, 0.085   # ayna
PLATE_T = 0.003                   # ayna kalınlığı
BEVEL = 0.0025                    # ayna ön kenar pahı
PLUG_R = 0.0175                   # göbek yarıçapı
PLUG_Z = 0.0058                   # göbeğin ön yüzü
HOLE_R = 0.0068                   # anahtar yolunun yuvarlak kısmı (merkez = dönme ekseni)
SLOT_TOP_W, SLOT_BOT_W = 0.0080, 0.0095   # dişlerin girdiği yarığın üst/alt genişliği
SLOT_BOTTOM = -0.0225             # yarığın alt ucu
SCREW_Y = 0.0330                  # vidaların merkezden uzaklığı

verts, norms, faces = [], [], []  # faces: (grup, mtl, [(vi, ni), ...])
GROUP = ["Plaka"]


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


def outline(w, h, seg=32, power=4.0):
    """Süperelips (köşeleri yuvarlatılmış dikdörtgen) dış hattı, XY düzleminde."""
    pts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        c, s = math.cos(a), math.sin(a)
        x = math.copysign(abs(c) ** (2 / power), c) * w / 2
        y = math.copysign(abs(s) ** (2 / power), s) * h / 2
        pts.append((x, y))
    return pts


def prism(mtl, back_pts, front_pts, z0, z1, side_mtl=None):
    """Arka (z0) ve ön (z1) hatları aynı sayıda noktalı, dışa eğimli yan yüzlü prizma. Arka yüz yazılmaz."""
    n = len(back_pts)
    for i in range(n):
        j = (i + 1) % n
        a = (back_pts[i][0], back_pts[i][1], z0)
        b = (back_pts[j][0], back_pts[j][1], z0)
        c = (front_pts[j][0], front_pts[j][1], z1)
        d = (front_pts[i][0], front_pts[i][1], z1)
        mid = ((back_pts[i][0] + back_pts[j][0]) / 2, (back_pts[i][1] + back_pts[j][1]) / 2, 0.3)
        poly(side_mtl or mtl, [a, b, c, d], mid)
    poly(mtl, [(p[0], p[1], z1) for p in front_pts], (0, 0, 1))


def cyl_z(mtl, cx, cy, r, z0, z1, seg=16, cap_mtl=None):
    """Z ekseninde, önü kapalı silindir (arka yüzü yazılmaz)."""
    ring = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        ring.append((math.cos(a), math.sin(a)))
    for i in range(seg):
        j = (i + 1) % seg
        pa = [(cx + ring[k][0] * r, cy + ring[k][1] * r) for k in (i, j)]
        smooth_poly(mtl,
                    [(pa[0][0], pa[0][1], z0), (pa[1][0], pa[1][1], z0), (pa[1][0], pa[1][1], z1), (pa[0][0], pa[0][1], z1)],
                    [(ring[k][0], ring[k][1], 0) for k in (i, j, j, i)],
                    (ring[i][0] + ring[j][0], ring[i][1] + ring[j][1], 0))
    poly(cap_mtl or mtl, [(cx + c * r, cy + s * r, z1) for c, s in ring], (0, 0, 1))


# --- Ayna: pahlı süperelips plaka ---
group("Plaka")
back = outline(PLATE_W, PLATE_H)
front = outline(PLATE_W - 2 * BEVEL, PLATE_H - 2 * BEVEL)
mid = outline(PLATE_W, PLATE_H)
prism("Kilit_Pirinc", back, mid, 0.0, PLATE_T * 0.45)                 # düz kenar
prism("Kilit_Pirinc", mid, front, PLATE_T * 0.45, PLATE_T)            # pah
# Vidalar: alçak kubbe başlı, düz yarıklı
for sy in (SCREW_Y, -SCREW_Y):
    cyl_z("Kilit_Koyu", 0.0, sy, 0.0032, PLATE_T, PLATE_T + 0.0012, seg=10)
    poly("Kilit_Delik", [(-0.0026, sy - 0.00045, PLATE_T + 0.00125), (0.0026, sy - 0.00045, PLATE_T + 0.00125),
                         (0.0026, sy + 0.00045, PLATE_T + 0.00125), (-0.0026, sy + 0.00045, PLATE_T + 0.00125)], (0, 0, 1))

# --- Göbek ve anahtar yolu ---
group("Silindir")
# Göbek: ayna yüzünden çıkan kısa silindir, ön kenarı pahlı
cyl_z("Kilit_Gobek", 0.0, 0.0, PLUG_R, PLATE_T - 0.0005, PLUG_Z - 0.0010, seg=24)
ring_a = [(math.cos(2 * math.pi * i / 24) * PLUG_R, math.sin(2 * math.pi * i / 24) * PLUG_R) for i in range(24)]
ring_b = [(x * (PLUG_R - 0.0012) / PLUG_R, y * (PLUG_R - 0.0012) / PLUG_R) for x, y in ring_a]
prism("Kilit_Gobek", ring_a, ring_b, PLUG_Z - 0.0010, PLUG_Z)
# Anahtar yolu: yuvarlak delik + aşağı uzanan yarık (göbeğin önünde, 0.1 mm)
zh = PLUG_Z + 0.0001
poly("Kilit_Delik", [(math.cos(2 * math.pi * i / 16) * HOLE_R, math.sin(2 * math.pi * i / 16) * HOLE_R, zh)
                     for i in range(16)], (0, 0, 1))
poly("Kilit_Delik", [(-SLOT_TOP_W / 2, -HOLE_R * 0.4, zh), (SLOT_TOP_W / 2, -HOLE_R * 0.4, zh),
                     (SLOT_BOT_W / 2, SLOT_BOTTOM, zh), (-SLOT_BOT_W / 2, SLOT_BOTTOM, zh)], (0, 0, 1))

order = ["Plaka", "Silindir"]

with open(os.path.join(OUT_DIR, NAME + ".obj"), "w", newline="\n") as f:
    f.write(f"# {NAME} - procedurally generated (Tools/generate_keyhole.py)\n")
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
print(f"Dönme ekseni: (0, 0) üzerinden Z; anahtar yolunun ön yüzü z = {zh:.4f} (KeyLock.keyholeCenter)")
