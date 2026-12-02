"""Low poly OBJ üretimi için ortak yardımcılar (generate_lazarus_machine.py, generate_escape_elevator.py).

Eski generate_*.py script'leri bu fonksiyonların kendi kopyalarını taşır; yeni script'ler buradan alır:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from obj_builder import *

Durum modül düzeyindedir (tek script = tek model). Parçalar group(...) ile seçilen `g` grubuna yazılır;
Unity'nin OBJ içe aktarıcısı her grubu ayrı alt nesne yapar ve X'i ters çevirir.
Yerel çerçevede kurup sonra döndürmek için: m = mark(); ...kur...; transform(m, M, t).
"""
import math
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS_DIR = os.path.join(ROOT, "Assets", "Models")

verts, norms, faces = [], [], []  # faces: (grup, mtl, [(vi, ni), ...])
_GROUP = ["Govde"]
PIVOTS = {}  # ad -> (nokta, eksen/yön, açıklama)


# --- vektör ---
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])
def lerp(a, b, t): return add(a, mul(sub(b, a), t))


def norm(a):
    l = math.sqrt(dot(a, a)) or 1.0
    return (a[0] / l, a[1] / l, a[2] / l)


# --- dönüşüm: matris = üç sütun (yerel x, y, z'nin dünyadaki karşılığı) ---
def cols(a, b, c): return (a, b, c)
def mat_apply(M, p): return add(add(mul(M[0], p[0]), mul(M[1], p[1])), mul(M[2], p[2]))


def rot_x(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return ((1, 0, 0), (0, c, s), (0, -s, c))


def rot_y(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return ((c, 0, -s), (0, 1, 0), (s, 0, c))


def rot_z(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return ((c, s, 0), (-s, c, 0), (0, 0, 1))


def mark():
    return (len(verts), len(norms))


def transform(m, M, t=(0, 0, 0)):
    """mark()'tan beri eklenen köşe ve normalleri M ile döndürür, t kadar taşır (M ortonormal olmalı)."""
    for i in range(m[0], len(verts)):
        verts[i] = add(mat_apply(M, verts[i]), t)
    for i in range(m[1], len(norms)):
        norms[i] = mat_apply(M, norms[i])


# --- temel ---
def vert(p):
    verts.append(p)
    return len(verts)


def nrm(d):
    norms.append(norm(d))
    return len(norms)


def group(name):
    _GROUP[0] = name


def poly(mtl, ps, hint):
    """Düz gölgeli çokgen; sarım yönü 'hint' ile uyuşmuyorsa çevrilir."""
    nr = norm(cross(sub(ps[1], ps[0]), sub(ps[2], ps[0])))
    if dot(nr, hint) < 0:
        ps, nr = ps[::-1], mul(nr, -1)
    ni = nrm(nr)
    faces.append((_GROUP[0], mtl, [(vert(p), ni) for p in ps]))


def smooth_poly(mtl, ps, ns, hint):
    """Köşe başına normallı çokgen (silindir yanları)."""
    c = cross(sub(ps[1], ps[0]), sub(ps[2], ps[0]))
    if dot(c, hint) < 0:
        ps, ns = ps[::-1], ns[::-1]
    faces.append((_GROUP[0], mtl, [(vert(p), nrm(d)) for p, d in zip(ps, ns)]))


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


def extrude(mtl, pts, vec, caps=(True, True), cap_mtl=None):
    """Düzlemsel dışbükey çokgeni vec boyunca uzatır (yanlar mtl, kapaklar cap_mtl)."""
    n = len(pts)
    c = mul(pts[0], 0)
    for p in pts:
        c = add(c, mul(p, 1.0 / n))
    vn = norm(vec)
    for i in range(n):
        p, q = pts[i], pts[(i + 1) % n]
        out = sub(mul(add(p, q), 0.5), c)
        out = sub(out, mul(vn, dot(out, vn)))
        poly(mtl, [p, q, add(q, vec), add(p, vec)], out)
    if caps[0]:
        poly(cap_mtl or mtl, list(pts), mul(vec, -1))
    if caps[1]:
        poly(cap_mtl or mtl, [add(p, vec) for p in pts], vec)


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
        dirs.append(add(mul(d, length), mul(ax, ra - rb)))
        ring_a.append(add(a, mul(d, ra)))
        ring_b.append(add(b, mul(d, rb)))
    for i in range(seg):
        j = (i + 1) % seg
        smooth_poly(mtl, [ring_a[i], ring_a[j], ring_b[j], ring_b[i]], [dirs[k] for k in (i, j, j, i)], add(dirs[i], dirs[j]))
    if caps[0] and ra > 0:
        poly(cap_mtl or mtl, ring_a, mul(ax, -1))
    if caps[1] and rb > 0:
        poly(cap_mtl or mtl, ring_b, ax)


def cyl(mtl, a, b, r, seg=10, caps=(True, True), cap_mtl=None):
    cone(mtl, a, b, r, r, seg, caps, cap_mtl)


def annulus(c, ro, ri, z0, z1, seg, mtl_out, mtl_in, mtl_face, a0=0.0, a1=360.0):
    """Z ekseni boyunca halka (c = (x, y) merkez). a0..a1 derece; tam değilse uçları kapatılır."""
    full = abs(a1 - a0) >= 360 - 1e-6

    def P(r, a, z):
        return (c[0] + r * math.cos(a), c[1] + r * math.sin(a), z)

    angs = [math.radians(a0 + (a1 - a0) * i / seg) for i in range(seg + 1)]
    for i in range(seg):
        a, b = angs[i], angs[i + 1]
        da, db = (math.cos(a), math.sin(a), 0), (math.cos(b), math.sin(b), 0)
        dm = add(da, db)
        smooth_poly(mtl_out, [P(ro, a, z0), P(ro, b, z0), P(ro, b, z1), P(ro, a, z1)], [da, db, db, da], dm)
        smooth_poly(mtl_in, [P(ri, a, z0), P(ri, b, z0), P(ri, b, z1), P(ri, a, z1)],
                    [mul(da, -1), mul(db, -1), mul(db, -1), mul(da, -1)], mul(dm, -1))
        poly(mtl_face, [P(ro, a, z1), P(ro, b, z1), P(ri, b, z1), P(ri, a, z1)], (0, 0, 1))
        poly(mtl_face, [P(ro, a, z0), P(ro, b, z0), P(ri, b, z0), P(ri, a, z0)], (0, 0, -1))
    if not full:
        for a, s in ((angs[0], -1), (angs[-1], 1)):
            t = (-math.sin(a) * s, math.cos(a) * s, 0)
            poly(mtl_face, [P(ro, a, z0), P(ri, a, z0), P(ri, a, z1), P(ro, a, z1)], t)


def dome(mtl, c, r, nlat=4, nlon=12, inside=False):
    """+Y'ye bakan yarım küre (alt ağzı açık). inside: normaller içe (iç astar)."""
    rings = []
    for i in range(nlat + 1):
        phi = (math.pi / 2) * i / nlat
        rings.append([(math.cos(phi) * math.cos(2 * math.pi * j / nlon), math.sin(phi),
                       math.cos(phi) * math.sin(2 * math.pi * j / nlon)) for j in range(nlon)])
    s = -1 if inside else 1
    for i in range(nlat):
        for j in range(nlon):
            k = (j + 1) % nlon
            ds = [rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]]
            ps = [add(c, mul(d, r)) for d in ds]
            if i == nlat - 1:
                ps, ds = ps[:3], ds[:3]
            ns = [mul(d, s) for d in ds]
            hint = mul(add(add(ds[0], ds[1]), ds[2]), s)
            smooth_poly(mtl, ps, ns, hint)


def tube(mtl, points, r, seg=6, steps=6):
    """Noktalardan geçen kablo (Catmull-Rom ile yumuşatılmış, her segment bir silindir)."""
    pts = [points[0]] + list(points) + [points[-1]]
    path = []
    for i in range(1, len(pts) - 2):
        p0, p1, p2, p3 = pts[i - 1], pts[i], pts[i + 1], pts[i + 2]
        for k in range(steps):
            t = k / steps
            path.append(tuple(0.5 * (2 * p1[c] + (p2[c] - p0[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t * t
                                     + (3 * p1[c] - p0[c] - 3 * p2[c] + p3[c]) * t * t * t) for c in range(3)))
    path.append(points[-1])
    for a, b in zip(path, path[1:]):
        cyl(mtl, a, b, r, seg=seg, caps=(False, False))


def strip2d(mtl, pts, half, origin, right, up):
    """2B çoklu çizgiyi (yerel x, y) right/up düzleminde 'half' yarı kalınlıkta düz şerit olarak çizer."""
    normal = cross(right, up)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        dx, dy = x1 - x0, y1 - y0
        l = math.hypot(dx, dy) or 1.0
        ox, oy = -dy / l * half, dx / l * half
        q = [(x0 - ox, y0 - oy), (x1 - ox, y1 - oy), (x1 + ox, y1 + oy), (x0 + ox, y0 + oy)]
        poly(mtl, [add(origin, add(mul(right, a), mul(up, b))) for a, b in q], normal)


def stripes(mtl_a, mtl_b, origin, u, v, length, height, width, normal):
    """origin'den u boyunca length, v boyunca height dikdörtgenine 45° eğik sarı-siyah şerit."""
    def clip(pg, keep_ge, x):
        out = []
        for i in range(len(pg)):
            p, q = pg[i], pg[(i + 1) % len(pg)]
            pin = (p[0] >= x) if keep_ge else (p[0] <= x)
            qin = (q[0] >= x) if keep_ge else (q[0] <= x)
            if pin:
                out.append(p)
            if pin != qin:
                t = (x - p[0]) / (q[0] - p[0])
                out.append((x, p[1] + (q[1] - p[1]) * t))
        return out

    k = 0
    while True:
        s0 = -height + k * width
        if s0 > length:
            break
        pg = [(s0, 0), (s0 + width, 0), (s0 + width + height, height), (s0 + height, height)]
        pg = clip(clip(pg, True, 0.0), False, length)
        # sınırın tam üstündeki köşe kırpmada iki kez eklenir; Unity tekrarlı köşeli çokgeni atar
        pg = [p for i, p in enumerate(pg) if abs(p[0] - pg[i - 1][0]) + abs(p[1] - pg[i - 1][1]) > 1e-7]
        if len(pg) >= 3:
            area = sum(pg[i][0] * pg[(i + 1) % len(pg)][1] - pg[(i + 1) % len(pg)][0] * pg[i][1] for i in range(len(pg)))
            if abs(area) > 1e-7:
                poly(mtl_a if k % 2 == 0 else mtl_b, [add(origin, add(mul(u, a), mul(v, b))) for a, b in pg], normal)
        k += 1


# --- piksel yazı ve simgeler (DigitalClock / alet dolabı ile aynı 3x5 stil) ---
FONT = {
    "A": [".X.", "X.X", "XXX", "X.X", "X.X"],
    "B": ["XX.", "X.X", "XX.", "X.X", "XX."],
    "C": [".XX", "X..", "X..", "X..", ".XX"],
    "D": ["XX.", "X.X", "X.X", "X.X", "XX."],
    "E": ["XXX", "X..", "XX.", "X..", "XXX"],
    "H": ["X.X", "X.X", "XXX", "X.X", "X.X"],
    "I": ["XXX", ".X.", ".X.", ".X.", "XXX"],
    "İ": [".X.", "...", "XXX", ".X.", ".X.", ".X.", "XXX"],  # ilk iki satır harfin üstünde
    "K": ["X.X", "X.X", "XX.", "X.X", "X.X"],
    "L": ["X..", "X..", "X..", "X..", "XXX"],
    "N": ["XX.", "X.X", "X.X", "X.X", "X.X"],
    "O": ["XXX", "X.X", "X.X", "X.X", "XXX"],
    "Q": ["XXX", "X.X", "X.X", "XXX", "..X"],
    "R": ["XX.", "X.X", "XX.", "X.X", "X.X"],
    "S": [".XX", "X..", ".X.", "..X", "XX."],
    "T": ["XXX", ".X.", ".X.", ".X.", ".X."],
    "U": ["X.X", "X.X", "X.X", "X.X", "XXX"],
    "Y": ["X.X", "X.X", ".X.", ".X.", ".X."],
    "Z": ["XXX", "..X", ".X.", "X..", "XXX"],
    "0": ["XXX", "X.X", "X.X", "X.X", "XXX"],
    "1": [".X.", "XX.", ".X.", ".X.", "XXX"],
    "2": ["XX.", "..X", ".X.", "X..", "XXX"],
    "3": ["XXX", "..X", ".XX", "..X", "XXX"],
    "4": ["X.X", "X.X", "XXX", "..X", "..X"],
    "5": ["XXX", "X..", "XX.", "..X", "XX."],
    "6": [".XX", "X..", "XXX", "X.X", "XXX"],
    "7": ["XXX", "..X", ".X.", ".X.", ".X."],
    "8": ["XXX", "X.X", "XXX", "X.X", "XXX"],
    "9": ["XXX", "X.X", "XXX", "..X", "XX."],
    "-": ["...", "...", "XXX", "...", "..."],
    " ": ["...", "...", "...", "...", "..."],
}

ICONS = {  # 5x5; Lazarus kadranlarındaki Mira sembolleri + ok
    "Goz":    [".....", ".XXX.", "X.X.X", ".XXX.", "....."],
    "Spiral": ["XXXXX", "....X", "XXX.X", "X...X", "XXXXX"],
    "Ucgen":  ["..X..", "..X..", ".X.X.", ".X.X.", "XXXXX"],
    "Dalga":  [".....", ".X...", "X.X.X", "...X.", "....."],
    "Ok":     ["..X..", ".XXX.", "X.X.X", "..X..", "..X.."],
}


def raster(mtl, rows, top_left, right, up, px):
    """rows[0] en üst satır; 'X' pikselleri, yatay diziler tek dörtgende birleşerek çizilir."""
    normal = cross(right, up)
    for r, line in enumerate(rows):
        c = 0
        while c < len(line):
            if line[c] != "X":
                c += 1
                continue
            c2 = c
            while c2 + 1 < len(line) and line[c2 + 1] == "X":
                c2 += 1
            p = add(top_left, add(mul(right, c * px), mul(up, -r * px)))
            dx, dy = mul(right, (c2 - c + 1) * px), mul(up, -px)
            poly(mtl, [p, add(p, dx), add(add(p, dx), dy), add(p, dy)], normal)
            c = c2 + 1


def pixel_text(mtl, text, center, right, up, px):
    """center'da, right/up düzlemine (normal = right x up) 3x5 piksel yazı."""
    w = (4 * len(text) - 1) * px
    left_top = add(center, add(mul(right, -w / 2), mul(up, 2.5 * px)))
    for k, ch in enumerate(text):
        rows = FONT[ch]
        extra = len(rows) - 5
        raster(mtl, rows, add(left_top, add(mul(right, 4 * k * px), mul(up, extra * px))), right, up, px)


def pixel_icon(mtl, name, center, right, up, px):
    rows = ICONS[name]
    h, w = len(rows), len(rows[0])
    raster(mtl, rows, add(center, add(mul(right, -w * px / 2), mul(up, h * px / 2))), right, up, px)


# --- yaz ---
def write_obj(name, materials, script, out_dir=MODELS_DIR):
    os.makedirs(out_dir, exist_ok=True)
    order = []
    for g, _, _ in faces:
        if g not in order:
            order.append(g)
    with open(os.path.join(out_dir, name + ".obj"), "w", newline="\n", encoding="utf-8") as f:
        f.write(f"# {name} - procedurally generated ({script})\n")
        f.write(f"mtllib {name}.mtl\n")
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

    # Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye çevirdiğinden dosyaya renk^2.2 yazılır.
    with open(os.path.join(out_dir, name + ".mtl"), "w", newline="\n", encoding="utf-8") as f:
        for mname, (rgb, ks, ns) in materials.items():
            kd = " ".join("%.4f" % (c ** 2.2) for c in rgb)
            f.write(f"newmtl {mname}\nKd {kd}\nKa 0.10 0.10 0.10\nKs {ks:.2f} {ks:.2f} {ks:.2f}\nNs {ns}\n\n")

    try:
        sys.stdout.reconfigure(encoding="utf-8")  # Windows konsolunda Türkçe karakterler
    except (AttributeError, ValueError):
        pass
    xs = [p[0] for p in verts]; ys = [p[1] for p in verts]; zs = [p[2] for p in verts]
    print(f"{name}: {len(verts)} vertices, {len(faces)} faces")
    print(f"  boyut: X {min(xs):.2f}..{max(xs):.2f}  Y {min(ys):.2f}..{max(ys):.2f}  Z {min(zs):.2f}..{max(zs):.2f}")
    print(f"  gruplar: {', '.join(order)}")
    if PIVOTS:
        print("Pivotlar / hareketler (Unity yerel koordinatı, X ters çevrilmiş):")
        for g, (p, d, note) in PIVOTS.items():
            print(f"  {g:16s} nokta ({-p[0] + 0.0:.4f}, {p[1]:.4f}, {p[2]:.4f})  yön ({-d[0] + 0.0:.3f}, {d[1]:.3f}, {d[2]:.3f})  {note}")
