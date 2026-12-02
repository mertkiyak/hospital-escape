"""Valf Kolu (kare yuvalı kırmızı volan) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyValveHandle.obj + .mtl
Volanın ekseni Y; pivot göbeğin merkezinde. Ölçüler metre.
Kullanım: python Tools/generate_valve_handle.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models")
NAME = "LowPolyValveHandle"

# Ölçüler
RIM_R = 0.090          # çember merkez yarıçapı
RIM_TUBE = 0.0095      # çember kalınlığı (yarıçap)
RIM_SEG = 24           # çember çevresi
RIM_TUBE_SEG = 6       # çember kesiti
RIM_Y = 0.012          # çember göbekten biraz yukarıda (çanak volan)
GRIP_COUNT = 6         # çemberdeki tutma çıkıntıları
GRIP_AMOUNT = 0.0022   # çıkıntı yüksekliği

HUB_R = 0.022          # göbek dış yarıçapı (sekizgen)
HUB_H = 0.034          # göbek yüksekliği
HOLE = 0.0065          # kare yuva yarı genişliği

SPOKES = 4
SPOKE_R = 0.0055
SPOKE_SEG = 6
SPOKE_IN = 0.016       # göbeğin içine gömülen uç

verts, norms, faces = [], [], []  # faces: (mtl, [(vi, ni), ...])


def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def norm(a):
    l = math.sqrt(dot(a, a)) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


def v(p):
    verts.append(p)
    return len(verts)


def n(d):
    norms.append(norm(d))
    return len(norms)


def face(mtl, pts, normals, outward):
    """pts: köşe indeksleri; normals: köşe başına normal indeksleri.
    Sarım yönü 'outward' ile uyuşmuyorsa çevrilir."""
    p = [verts[i - 1] for i in pts]
    c = cross(sub(p[1], p[0]), sub(p[2], p[0]))
    if dot(c, outward) < 0:
        pts, normals = pts[::-1], normals[::-1]
    faces.append((mtl, list(zip(pts, normals))))


def flat(mtl, pts, outward):
    ni = n(outward)
    face(mtl, pts, [ni] * len(pts), outward)


# --- Çember (torus, tutma çıkıntılı) ---
rim = []
rim_n = []
for i in range(RIM_SEG):
    a = 2 * math.pi * i / RIM_SEG
    grip = GRIP_AMOUNT * max(0.0, math.cos(a * GRIP_COUNT)) ** 2
    ring, ring_n = [], []
    radial = (math.cos(a), 0.0, math.sin(a))
    centre = (RIM_R * math.cos(a), RIM_Y, RIM_R * math.sin(a))
    for j in range(RIM_TUBE_SEG):
        b = 2 * math.pi * j / RIM_TUBE_SEG + math.pi / RIM_TUBE_SEG
        d = add(mul(radial, math.cos(b)), (0.0, math.sin(b), 0.0))
        r = RIM_TUBE + grip * max(0.0, math.cos(b))  # çıkıntı yalnız dış tarafta
        ring.append(v(add(centre, mul(d, r))))
        ring_n.append(n(d))
    rim.append(ring)
    rim_n.append(ring_n)

for i in range(RIM_SEG):
    i2 = (i + 1) % RIM_SEG
    for j in range(RIM_TUBE_SEG):
        j2 = (j + 1) % RIM_TUBE_SEG
        q = [rim[i][j], rim[i2][j], rim[i2][j2], rim[i][j2]]
        qn = [rim_n[i][j], rim_n[i2][j], rim_n[i2][j2], rim_n[i][j2]]
        out = norm(add(add(norms[qn[0] - 1], norms[qn[1] - 1]), add(norms[qn[2] - 1], norms[qn[3] - 1])))
        face("Valve_Red", q, qn, out)

# --- Göbek: sekizgen dış, kare iç yuva ---
outer, inner = [], []
for k in range(8):
    a = 2 * math.pi * k / 8
    ca, sa = math.cos(a), math.sin(a)
    # kare yuvanın aynı açıdaki noktası (köşe ya da kenar ortası)
    sq = (HOLE * round(ca * 1.4142) if abs(ca) > 0.1 else 0.0,
          HOLE * round(sa * 1.4142) if abs(sa) > 0.1 else 0.0)
    sq = (max(-HOLE, min(HOLE, sq[0])), max(-HOLE, min(HOLE, sq[1])))
    outer.append([v((HUB_R * ca, y, HUB_R * sa)) for y in (-HUB_H / 2, HUB_H / 2)])
    inner.append([v((sq[0], y, sq[1])) for y in (-HUB_H / 2, HUB_H / 2)])

for k in range(8):
    k2 = (k + 1) % 8
    am = 2 * math.pi * (k + 0.5) / 8
    side = (math.cos(am), 0.0, math.sin(am))
    flat("Valve_Red", [outer[k][0], outer[k2][0], outer[k2][1], outer[k][1]], side)
    flat("Valve_Red", [outer[k][1], outer[k2][1], inner[k2][1], inner[k][1]], (0, 1, 0))
    flat("Valve_Red", [outer[k][0], inner[k][0], inner[k2][0], outer[k2][0]], (0, -1, 0))
    # yuvanın iç duvarı: merkeze bakar
    p = verts[inner[k][0] - 1]
    p2 = verts[inner[k2][0] - 1]
    mid = mul(add(p, p2), 0.5)
    if abs(mid[0]) >= abs(mid[2]):
        inward = (-math.copysign(1, mid[0]), 0.0, 0.0)
    else:
        inward = (0.0, 0.0, -math.copysign(1, mid[2]))
    flat("Valve_Metal", [inner[k][0], inner[k2][0], inner[k2][1], inner[k][1]], inward)

# --- Kollar: göbekten çembere hafif yükselen altıgen çubuklar ---
for s in range(SPOKES):
    a = 2 * math.pi * s / SPOKES + math.pi / SPOKES
    radial = (math.cos(a), 0.0, math.sin(a))
    start = (SPOKE_IN * math.cos(a), 0.0, SPOKE_IN * math.sin(a))
    end = ((RIM_R - RIM_TUBE * 0.3) * math.cos(a), RIM_Y, (RIM_R - RIM_TUBE * 0.3) * math.sin(a))
    axis = norm(sub(end, start))
    tangent = (-math.sin(a), 0.0, math.cos(a))
    up = norm(cross(axis, tangent))
    rings, rings_n = [], []
    for c in (start, end):
        ring, ring_n = [], []
        for j in range(SPOKE_SEG):
            b = 2 * math.pi * j / SPOKE_SEG
            d = add(mul(tangent, math.cos(b)), mul(up, math.sin(b)))
            ring.append(v(add(c, mul(d, SPOKE_R))))
            ring_n.append(n(d))
        rings.append(ring)
        rings_n.append(ring_n)
    for j in range(SPOKE_SEG):
        j2 = (j + 1) % SPOKE_SEG
        q = [rings[0][j], rings[1][j], rings[1][j2], rings[0][j2]]
        qn = [rings_n[0][j], rings_n[1][j], rings_n[1][j2], rings_n[0][j2]]
        out = norm(add(norms[qn[0] - 1], norms[qn[2] - 1]))
        face("Valve_Red", q, qn, out)

# --- Yaz ---
os.makedirs(OUT_DIR, exist_ok=True)
with open(os.path.join(OUT_DIR, NAME + ".obj"), "w", newline="\n") as f:
    f.write(f"# {NAME} - procedurally generated (Tools/generate_valve_handle.py)\n")
    f.write(f"mtllib {NAME}.mtl\n")
    f.write(f"o {NAME}\n")
    for p in verts:
        f.write("v %.5f %.5f %.5f\n" % p)
    for d in norms:
        f.write("vn %.4f %.4f %.4f\n" % d)
    current = None
    for mtl, fv in faces:
        if mtl != current:
            f.write(f"usemtl {mtl}\n")
            current = mtl
        f.write("f " + " ".join(f"{a}//{b}" for a, b in fv) + "\n")

with open(os.path.join(OUT_DIR, NAME + ".mtl"), "w", newline="\n") as f:
    # Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye çevirir; değerler bu yüzden ^2.2.
    # Kırmızı, yangın dolabıyla aynı ton: _BaseColor (0.72, 0.05, 0.04)
    f.write("newmtl Valve_Red\nKd 0.486 0.0014 0.0008\nKa 0.10 0.10 0.10\nKs 0.30 0.30 0.30\nNs 60\n\n")
    f.write("newmtl Valve_Metal\nKd 0.071 0.074 0.080\nKa 0.10 0.10 0.10\nKs 0.60 0.60 0.60\nNs 100\n")

print(f"{NAME}: {len(verts)} vertices, {len(faces)} faces")
