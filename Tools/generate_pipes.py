"""Modüler boru seti - low poly OBJ'ler üretir.

Çıktı: Assets/Models/Boru/*.obj + Borular.mtl (tüm parçalar aynı malzeme dosyasını kullanır).
Ölçüler metre. Boru dış yarıçapı R_PIPE; bağlantı parçalarının yuvalarına borular
SOCKET_DEPTH kadar girer, yani bağlantı parçası iki borunun birleştiği noktaya konur.
Tüm parçalar YZ düzleminde ve X'e göre simetrik; Unity'nin OBJ içe aktarıcısının X'i ters
çevirmesi bu yüzden hiçbir şeyi değiştirmez.

  Boru_Duz         düz boru, pivot bir ucun merkezinde, +Z yönünde PIPE_LEN uzunluğunda
                   (Z ölçeğiyle uzatılıp kısaltılabilir)
  Boru_L           L boru: +Z boyunca gider, dirsekle +Y'ye döner; uçlar (0,0,0) ve (0,L_LEG,L_LEG)
  Boru_Delikli     düz boru + üstünde (+Y) vana yuvaları; yuva konumları script sonunda yazdırılır
  Vana             yuvaya oturan vana. Pivot oturma noktasında (yuvanın üst yüzü), eksen Y.
                   Gruplar: Govde, Mil. Mil'in kare ucu Valf Kolu'nun (LowPolyValveHandle) yuvasına uyar;
                   Mil'in pivotu eksen üzerinde olduğundan doğrudan Y'de döndürülebilir.
  Baglanti_Manson  düz bağlantı (iki boruyu uç uca), pivot birleşim noktasında, eksen Z
  Baglanti_Flans   cıvatalı flanş bağlantısı, pivot birleşim noktasında, eksen Z
  Baglanti_T       T parça: ağızlar +Z, -Z, +Y; pivot eksenlerin kesiştiği nokta
  Baglanti_Dirsek  90° dirsek: ağızlar +Z ve +Y; pivot eksenlerin kesiştiği köşe
  Baglanti_Tapa    kör tapa: boru ucu (0,0,0)'da, boru -Z'den gelir
  Baglanti_Kelepce duvar kelepçesi: boru ekseni Z, taban -Y yönünde (yüzeye bu yönle yasla)
Kullanım: python Tools/generate_pipes.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models", "Boru")
MTL_NAME = "Borular"

# Malzemeler: sRGB renk, Ks, Ns. Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye
# çevirdiğinden dosyaya renk^2.2 yazılır (bkz. generate_valve_handle.py).
MATERIALS = {
    "Boru_Boya":   ((0.40, 0.46, 0.49), 0.30, 50),   # boru gövdesi (bulmacada renk kodu için değiştirilebilir)
    "Boru_Ic":     ((0.05, 0.05, 0.05), 0.05, 10),   # boru içi, yuva dibi
    "Boru_Galvaniz": ((0.52, 0.54, 0.55), 0.55, 80),  # bağlantı parçaları
    "Boru_Celik":  ((0.62, 0.64, 0.66), 0.70, 110),  # cıvata, mil
    "Boru_Pirinc": ((0.72, 0.56, 0.26), 0.70, 100),  # vana gövdesi
    "Boru_Conta":  ((0.07, 0.07, 0.07), 0.10, 10),   # flanş contası
}

# Ölçüler
SEG = 16               # boru çevresi
R_PIPE = 0.040         # boru dış yarıçapı
R_INNER = 0.034        # boru iç yarıçapı (açık uçlarda görünür)
PIPE_LEN = 1.0
L_LEG = 0.5            # L borunun her bacağının köşeye kadar uzunluğu
L_BEND = 0.10          # L borunun dirsek yarıçapı (eksen üzerinde)

R_FIT = 0.048          # bağlantı parçası dış yarıçapı
R_FIT_END = 0.045      # yuva ağzındaki pah
CHAMFER = 0.008
SOCKET_DEPTH = 0.05    # borunun bağlantı parçasına girdiği derinlik

PORTS = (0.30, 0.70)   # Boru_Delikli üzerindeki vana yuvalarının Z konumları
BOSS_R = 0.026         # yuva gövdesi
COLLAR_R = 0.030       # yuvanın üst bileziği
HOLE_R = 0.016         # vana deliği
SEAT_Y = R_PIPE + 0.035  # yuvanın üst yüzü (vananın oturduğu yükseklik)

verts, norms, faces = [], [], []  # faces: (grup, mtl, [(vi, ni), ...])
GROUP = ["Govde"]
INFO = []                         # script sonunda yazdırılacak notlar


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


def basis(axis):
    a = norm(axis)
    ref = (0, 1, 0) if abs(a[1]) < 0.9 else (1, 0, 0)
    t1 = norm(cross(a, ref))
    return a, t1, cross(a, t1)


def circle(c, axis, r, seg=SEG, phase=0.0):
    ax, t1, t2 = basis(axis)
    out = []
    for i in range(seg):
        ang = 2 * math.pi * i / seg + phase
        d = add(mul(t1, math.cos(ang)), mul(t2, math.sin(ang)))
        out.append((add(c, mul(d, r)), d))
    return out


def cyl(mtl, a, b, r0, r1=None, seg=SEG, caps=(True, True), smooth=True, inward=False, phase=0.0):
    """a'dan b'ye silindir / kesik koni. inward: yüzler eksene bakar (delik, boru içi)."""
    r1 = r0 if r1 is None else r1
    ax = norm(sub(b, a))
    length = math.sqrt(dot(sub(b, a), sub(b, a)))
    slope = (r0 - r1) / length
    ra, rb = circle(a, ax, r0, seg, phase), circle(b, ax, r1, seg, phase)
    s = -1 if inward else 1
    for i in range(seg):
        j = (i + 1) % seg
        q = [ra[i][0], ra[j][0], rb[j][0], rb[i][0]]
        out = mul(add(ra[i][1], ra[j][1]), s)
        if smooth:
            smooth_poly(mtl, q, [mul(add(ra[k][1], mul(ax, slope)), s) for k in (i, j, j, i)], out)
        else:
            poly(mtl, q, out)
    if caps[0]:
        poly(mtl, [p for p, _ in ra], mul(ax, -1))
    if caps[1]:
        poly(mtl, [p for p, _ in rb], ax)


def annulus(mtl, c, facing, r_in, r_out, seg=SEG, phase=0.0):
    """c merkezli, 'facing' yönüne bakan düz halka."""
    ri, ro = circle(c, facing, r_in, seg, phase), circle(c, facing, r_out, seg, phase)
    for i in range(seg):
        j = (i + 1) % seg
        poly(mtl, [ri[i][0], ri[j][0], ro[j][0], ro[i][0]], facing)


def open_end(c, out_dir, r_out, r_in, depth, bottom=True):
    """Açık uç: ağız halkası, içe doğru 'depth' kadar iç duvar ve (bottom ise) koyu dip."""
    out_dir = norm(out_dir)
    annulus("Boru_Galvaniz" if r_out > R_PIPE else "Boru_Boya", c, out_dir, r_in, r_out)
    deep = sub(c, mul(out_dir, depth))
    cyl("Boru_Ic", c, deep, r_in, caps=(False, False), inward=True)
    if bottom:
        poly("Boru_Ic", [p for p, _ in circle(deep, out_dir, r_in)], out_dir)


def socket_arm(base, out_dir, length, bottom=True):
    """Bağlantı parçasının bir kolu: base'den out_dir yönünde, ucu pahlı, borunun girdiği yuvalı."""
    out_dir = norm(out_dir)
    end = add(base, mul(out_dir, length))
    cyl("Boru_Galvaniz", base, sub(end, mul(out_dir, CHAMFER)), R_FIT, caps=(False, False))
    cyl("Boru_Galvaniz", sub(end, mul(out_dir, CHAMFER)), end, R_FIT, R_FIT_END, caps=(False, False))
    open_end(end, out_dir, R_FIT_END, R_PIPE, SOCKET_DEPTH, bottom)


def sweep(mtl, path, r, seg=SEG):
    """YZ düzlemindeki yol boyunca boru. path: [(nokta, teğet), ...]; halkalar X ekseniyle hizalı."""
    rings = []
    for p, t in path:
        t = norm(t)
        b = (1.0, 0.0, 0.0)
        n2 = cross(t, b)
        ring = []
        for i in range(seg):
            ang = 2 * math.pi * i / seg
            d = add(mul(b, math.cos(ang)), mul(n2, math.sin(ang)))
            ring.append((add(p, mul(d, r)), d))
        rings.append(ring)
    for k in range(len(rings) - 1):
        ra, rb = rings[k], rings[k + 1]
        for i in range(seg):
            j = (i + 1) % seg
            q = [ra[i][0], ra[j][0], rb[j][0], rb[i][0]]
            smooth_poly(mtl, q, [ra[i][1], ra[j][1], rb[j][1], rb[i][1]], add(ra[i][1], rb[j][1]))


def bend_path(start, leg_a, leg_b, radius, steps=8):
    """start noktasından +Z yönünde gidip 'radius' yarıçaplı dirsekle +Y'ye dönen yol.
    leg_a / leg_b: start'tan köşeye ve köşeden uca (eksenlerin kesişimine göre) uzunluklar."""
    x, y0, z0 = start
    corner_z = z0 + leg_a
    path = [((x, y0, z0), (0, 0, 1))]
    cy, cz = y0 + radius, corner_z - radius  # dirsek merkezi
    for s in range(steps + 1):
        a = (math.pi / 2) * s / steps
        path.append(((x, cy - radius * math.cos(a), cz + radius * math.sin(a)), (0, math.sin(a), math.cos(a))))
    path.append(((x, y0 + leg_b, corner_z), (0, 1, 0)))
    return path


def hexagon_prism(mtl, a, b, r):
    """a'dan b'ye altıgen prizma (somun, cıvata başı)."""
    cyl(mtl, a, b, r, seg=6, smooth=False, phase=math.pi / 6)


# ---------------------------------------------------------------- parçalar

def boru_duz():
    cyl("Boru_Boya", (0, 0, 0), (0, 0, PIPE_LEN), R_PIPE, caps=(False, False))
    open_end((0, 0, 0), (0, 0, -1), R_PIPE, R_INNER, 0.06)
    open_end((0, 0, PIPE_LEN), (0, 0, 1), R_PIPE, R_INNER, 0.06)


def boru_l():
    sweep("Boru_Boya", bend_path((0, 0, 0), L_LEG, L_LEG, L_BEND), R_PIPE)
    open_end((0, 0, 0), (0, 0, -1), R_PIPE, R_INNER, 0.06)
    open_end((0, L_LEG, L_LEG), (0, 1, 0), R_PIPE, R_INNER, 0.06)
    INFO.append(f"Boru_L uçları: (0, 0, 0) [-Z] ve (0, {L_LEG:.3f}, {L_LEG:.3f}) [+Y]")


def boru_delikli():
    boru_duz()
    for z in PORTS:
        # gövde boruya gömülür; alt kenarı boru yüzeyinin altında kalır
        cyl("Boru_Boya", (0, 0.022, z), (0, SEAT_Y - 0.015, z), BOSS_R, caps=(False, False))
        cyl("Boru_Galvaniz", (0, SEAT_Y - 0.015, z), (0, SEAT_Y, z), COLLAR_R, caps=(False, False), smooth=False)
        annulus("Boru_Galvaniz", (0, SEAT_Y - 0.015, z), (0, -1, 0), BOSS_R, COLLAR_R)
        annulus("Boru_Galvaniz", (0, SEAT_Y, z), (0, 1, 0), HOLE_R, COLLAR_R)
        # delik: dibi boru yüzeyinin hemen üstünde, böylece boru yüzeyi deliği kapatmaz
        bottom = R_PIPE + 0.003
        cyl("Boru_Ic", (0, SEAT_Y, z), (0, bottom, z), HOLE_R, caps=(False, False), inward=True)
        poly("Boru_Ic", [p for p, _ in circle((0, bottom, z), (0, 1, 0), HOLE_R)], (0, 1, 0))
        INFO.append(f"Boru_Delikli vana yuvası: oturma noktası (0, {SEAT_Y:.3f}, {z:.3f}), "
                    f"delik r={HOLE_R:.3f} derinlik {SEAT_Y - bottom:.3f}")


def vana():
    # Govde: deliğe giren pirinç gövde, altıgen kapak, boyun, salmastra somunu
    cyl("Boru_Pirinc", (0, -0.028, 0), (0, 0, 0), HOLE_R - 0.001, caps=(True, False))
    hexagon_prism("Boru_Pirinc", (0, 0, 0), (0, 0.016, 0), 0.028)
    cyl("Boru_Pirinc", (0, 0.016, 0), (0, 0.034, 0), 0.018, 0.012, caps=(False, False))
    hexagon_prism("Boru_Pirinc", (0, 0.034, 0), (0, 0.044, 0), 0.014)
    # Mil: yuvarlak mil + Valf Kolu'na uyan kare uç (generate_generator.py'deki Valve_Stem ile aynı)
    group("Mil")
    cyl("Boru_Celik", (0, 0.044, 0), (0, 0.060, 0), 0.006, seg=8, caps=(False, False))
    h = 0.0062
    for sx, sz, d in ((1, 0, (1, 0, 0)), (-1, 0, (-1, 0, 0)), (0, 1, (0, 0, 1)), (0, -1, (0, 0, -1))):
        ux, uz = (0, 1) if sx else (1, 0)
        c = (sx * h, 0, sz * h)
        poly("Boru_Celik", [(c[0] + ux * h * a, y, c[2] + uz * h * a) for a, y in
                            ((-1, 0.060), (1, 0.060), (1, 0.086), (-1, 0.086))], d)
    for y, d in ((0.086, (0, 1, 0)), (0.060, (0, -1, 0))):
        poly("Boru_Celik", [(-h, y, -h), (h, y, -h), (h, y, h), (-h, y, h)], d)
    group("Govde")
    INFO.append("Vana: Boru_Delikli'nin yuva oturma noktasına aynı dönüşle koy. Valf Kolu'nu Mil'in "
                "altına (0, 0.073, 0) konumuna yerleştir; Mil Y ekseninde döner.")


def baglanti_manson():
    socket_arm((0, 0, 0), (0, 0, 1), SOCKET_DEPTH, bottom=False)
    socket_arm((0, 0, 0), (0, 0, -1), SOCKET_DEPTH, bottom=False)
    # ortada ince bilezik
    cyl("Boru_Galvaniz", (0, 0, -0.006), (0, 0, 0.006), R_FIT + 0.003, caps=(False, False), smooth=False)
    annulus("Boru_Galvaniz", (0, 0, -0.006), (0, 0, -1), R_FIT, R_FIT + 0.003)
    annulus("Boru_Galvaniz", (0, 0, 0.006), (0, 0, 1), R_FIT, R_FIT + 0.003)


def baglanti_flans():
    R_FL, T, GAP, NECK = 0.085, 0.019, 0.003, 0.060
    for s in (-1, 1):
        z0, z1 = s * GAP, s * (GAP + T)
        cyl("Boru_Galvaniz", (0, 0, z0), (0, 0, z1), R_FL, caps=(False, False), smooth=False)
        annulus("Boru_Galvaniz", (0, 0, z0), (0, 0, -s), R_PIPE, R_FL)
        annulus("Boru_Galvaniz", (0, 0, z1), (0, 0, s), 0.055, R_FL)
        cyl("Boru_Galvaniz", (0, 0, z1), (0, 0, s * NECK), 0.055, R_FIT_END, caps=(False, False))
        open_end((0, 0, s * NECK), (0, 0, s), R_FIT_END, R_PIPE, NECK, bottom=False)
    cyl("Boru_Conta", (0, 0, -GAP), (0, 0, GAP), 0.058, caps=(False, False), smooth=False)
    for k in range(6):
        a = 2 * math.pi * k / 6
        x, y = 0.067 * math.cos(a), 0.067 * math.sin(a)
        cyl("Boru_Celik", (x, y, -(GAP + T + 0.008)), (x, y, GAP + T + 0.014), 0.0055, seg=6, smooth=False)
        hexagon_prism("Boru_Celik", (x, y, -(GAP + T + 0.008)), (x, y, -(GAP + T)), 0.0095)
        hexagon_prism("Boru_Celik", (x, y, GAP + T), (x, y, GAP + T + 0.008), 0.0095)


def baglanti_t():
    arm = 0.12
    socket_arm((0, 0, 0), (0, 0, 1), arm)
    socket_arm((0, 0, 0), (0, 0, -1), arm)
    socket_arm((0, 0, 0), (0, 1, 0), arm)
    INFO.append(f"Baglanti_T ağızları: (0, 0, ±{arm:.3f}) ve (0, {arm:.3f}, 0); "
                f"birleşim noktaları {arm - SOCKET_DEPTH:.3f} içeride")


def baglanti_dirsek():
    bend, leg = 0.06, 0.11  # leg: köşeden ağza
    straight = leg - bend
    # yol ağızdan ağıza: +Z ağzından köşeye, dirsek, +Y ağzına
    path = [((0, 0, leg - CHAMFER), (0, 0, -1))]
    for s in range(9):
        a = (math.pi / 2) * s / 8
        path.append(((0, bend - bend * math.cos(a), bend - bend * math.sin(a)), (0, math.sin(a), -math.cos(a))))
    path.append(((0, leg - CHAMFER, 0), (0, 1, 0)))
    sweep("Boru_Galvaniz", path, R_FIT)
    for d in ((0, 0, 1), (0, 1, 0)):
        a = mul(d, leg - CHAMFER)
        cyl("Boru_Galvaniz", a, mul(d, leg), R_FIT, R_FIT_END, caps=(False, False))
        open_end(mul(d, leg), d, R_FIT_END, R_PIPE, min(SOCKET_DEPTH, straight + 0.01))
    INFO.append(f"Baglanti_Dirsek ağızları: (0, 0, {leg:.3f}) ve (0, {leg:.3f}, 0); "
                f"boru ucu ağızdan {SOCKET_DEPTH:.3f} içeride")


def baglanti_tapa():
    socket_arm((0, 0, 0.012), (0, 0, -1), SOCKET_DEPTH + 0.012)
    cyl("Boru_Galvaniz", (0, 0, 0.012), (0, 0, 0.022), R_FIT, 0.036, caps=(False, True))
    hexagon_prism("Boru_Galvaniz", (0, 0, 0.022), (0, 0, 0.034), 0.018)


def baglanti_kelepce():
    W, R_IN, R_OUT, ROD, BASE = 0.025, R_PIPE + 0.001, R_PIPE + 0.007, 0.09, 0.07
    cyl("Boru_Celik", (0, 0, -W / 2), (0, 0, W / 2), R_OUT, caps=(False, False))
    cyl("Boru_Celik", (0, 0, -W / 2), (0, 0, W / 2), R_IN, caps=(False, False), inward=True)
    annulus("Boru_Celik", (0, 0, -W / 2), (0, 0, -1), R_IN, R_OUT)
    annulus("Boru_Celik", (0, 0, W / 2), (0, 0, 1), R_IN, R_OUT)
    # sıkma kulakları (±X) ve cıvataları
    for s in (-1, 1):
        x0, x1 = s * (R_OUT - 0.003), s * (R_OUT + 0.016)
        lo, hi = min(x0, x1), max(x0, x1)
        for y0, y1 in ((0.002, 0.007), (-0.007, -0.002)):
            poly_box("Boru_Celik", lo, hi, y0, y1, -W / 2, W / 2)
        xb = s * (R_OUT + 0.009)
        cyl("Boru_Celik", (xb, -0.014, 0), (xb, 0.014, 0), 0.0035, seg=6, smooth=False)
        hexagon_prism("Boru_Celik", (xb, 0.007, 0), (xb, 0.013, 0), 0.0065)
    # askı çubuğu ve taban plakası (-Y)
    y_base = -(R_OUT + ROD)
    cyl("Boru_Celik", (0, -R_OUT + 0.002, 0), (0, y_base + 0.006, 0), 0.007, seg=8, caps=(False, False))
    cyl("Boru_Celik", (0, y_base + 0.006, 0), (0, y_base + 0.016, 0), 0.016, 0.007, seg=8, caps=(False, False))
    poly_box("Boru_Celik", -BASE / 2, BASE / 2, y_base, y_base + 0.006, -BASE / 2, BASE / 2)
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = (sx * BASE * 0.32, y_base + 0.006, sz * BASE * 0.32)
            cyl("Boru_Celik", c, add(c, (0, 0.004, 0)), 0.005, seg=6, smooth=False, caps=(False, True))
    INFO.append(f"Baglanti_Kelepce tabanı y = {y_base:.3f} (borunun ekseni yüzeyden {-y_base:.3f} uzakta)")


def poly_box(mtl, x0, x1, y0, y1, z0, z1):
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    h = ((x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2)
    for axis in range(3):
        for s in (-1, 1):
            u, w = [k for k in range(3) if k != axis]
            pts = []
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = list(c)
                p[axis] += s * h[axis]
                p[u] += a * h[u]
                p[w] += b * h[w]
                pts.append(tuple(p))
            d = [0, 0, 0]
            d[axis] = s
            poly(mtl, pts, tuple(d))


PARTS = {
    "Boru_Duz": boru_duz,
    "Boru_L": boru_l,
    "Boru_Delikli": boru_delikli,
    "Vana": vana,
    "Baglanti_Manson": baglanti_manson,
    "Baglanti_Flans": baglanti_flans,
    "Baglanti_T": baglanti_t,
    "Baglanti_Dirsek": baglanti_dirsek,
    "Baglanti_Tapa": baglanti_tapa,
    "Baglanti_Kelepce": baglanti_kelepce,
}

# ---------------------------------------------------------------- yaz

os.makedirs(OUT_DIR, exist_ok=True)
for name, build in PARTS.items():
    verts.clear(); norms.clear(); faces.clear()
    group("Govde")
    build()
    order = []
    for g, _, _ in faces:
        if g not in order:
            order.append(g)
    with open(os.path.join(OUT_DIR, name + ".obj"), "w", newline="\n") as f:
        f.write(f"# {name} - procedurally generated (Tools/generate_pipes.py)\n")
        f.write(f"mtllib {MTL_NAME}.mtl\n")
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
    print(f"{name}: {len(verts)} vertices, {len(faces)} faces, groups: {', '.join(order)}")

with open(os.path.join(OUT_DIR, MTL_NAME + ".mtl"), "w", newline="\n") as f:
    for name, (rgb, ks, ns) in MATERIALS.items():
        kd = " ".join("%.4f" % (c ** 2.2) for c in rgb)
        f.write(f"newmtl {name}\nKd {kd}\nKa 0.10 0.10 0.10\nKs {ks:.2f} {ks:.2f} {ks:.2f}\nNs {ns}\n\n")

print()
for line in INFO:
    print(line)
