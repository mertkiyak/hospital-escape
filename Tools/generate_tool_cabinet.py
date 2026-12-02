"""Alet dolabı (Oda 5) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyToolCabinet.obj + .mtl
Çift kapaklı çelik dolap; ön yüz +Z, pivot zeminde ortada. Ölçüler metre (0.90 x 0.45 x 1.85).
Kapaklar, iki kapağın ortasındaki kulakçıklardan geçen 4 çarklı şifreli asma kilitle kilitli
(PuzzleDesign 5.2, kod 1368). İçeride 3 raf ve arka duvarda anahtar askısı var.

Etkileşimli parçalar ayrı `g` grubu olarak yazılır; Unity her grubu ayrı alt nesne yapar:
  Kapak_Sol / Kapak_Sag     - kapaklar (dış dikey kenarlarındaki menteşe etrafında, Y ekseni)
  Kilit                     - asma kilit gövdesi
  Kilit_Halka               - kilidin U halkası (açılınca yukarı kalkar)
  Cark_1 .. Cark_4          - şifre çarkları (soldan sağa); X ekseni etrafında 36° adımlarla döner
Çarklarda 0 önde durur; k rakamı, çark X ekseni etrafında k*36° döndürülünce öne gelir.
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Döndürülecek parçaların
menteşe noktaları script sonunda yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir).
Kullanım: python Tools/generate_tool_cabinet.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models")
NAME = "LowPolyToolCabinet"

# Malzemeler: sRGB renk, Ks, Ns. Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye
# çevirdiğinden dosyaya renk^2.2 yazılır (bkz. generate_valve_handle.py).
MATERIALS = {
    "Dolap_Paint":  ((0.22, 0.32, 0.43), 0.30, 40),   # dış boya (endüstriyel mavi)
    "Dolap_Inner":  ((0.55, 0.57, 0.58), 0.20, 30),   # iç yüzler, raflar
    "Dolap_Dark":   ((0.10, 0.10, 0.11), 0.10, 10),   # kaide, havalandırma aralıkları
    "Dolap_Steel":  ((0.58, 0.60, 0.62), 0.60, 90),   # menteşe, kulp, kulakçık, askı
    "Dolap_Yellow": ((0.86, 0.66, 0.10), 0.30, 40),   # kaide uyarı şeritleri (jeneratörle aynı)
    "Dolap_Label":  ((0.92, 0.91, 0.86), 0.10, 10),   # etiket, çark rakamları
    "Dolap_Ink":    ((0.08, 0.08, 0.08), 0.05, 10),   # etiket yazısı
    "Kilit_Brass":  ((0.74, 0.56, 0.24), 0.60, 90),   # asma kilit gövdesi
    "Kilit_Wheel":  ((0.11, 0.11, 0.12), 0.30, 40),   # çarklar, çark penceresi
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


def cyl(mtl, a, b, r, seg=10, caps=(True, True)):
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
        poly(mtl, ring_a, mul(ax, -1))
    if caps[1]:
        poly(mtl, ring_b, ax)


def pipe(mtl, pts, r, seg=8):
    """Noktalardan geçen boru; dirseklerde parçalar r kadar uzatılıp üst üste bindirilir."""
    for k in range(len(pts) - 1):
        a, b = pts[k], pts[k + 1]
        d = norm(sub(b, a))
        if k > 0:
            a = sub(a, mul(d, r))
        if k < len(pts) - 2:
            b = add(b, mul(d, r))
        cyl(mtl, a, b, r, seg=seg, caps=(k == 0, k == len(pts) - 2))


def tube(mtl, pts, r, binormal, seg=8):
    """Düzlemsel yol boyunca yumuşak boru (kilit halkası); binormal yol düzlemine diktir."""
    rings = []
    for k, p in enumerate(pts):
        d0 = norm(sub(p, pts[k - 1])) if k > 0 else None
        d1 = norm(sub(pts[k + 1], p)) if k < len(pts) - 1 else None
        t = norm(add(d0 or d1, d1 or d0))
        m = norm(cross(binormal, t))
        dirs = [add(mul(m, math.cos(2 * math.pi * i / seg)), mul(binormal, math.sin(2 * math.pi * i / seg))) for i in range(seg)]
        rings.append([(add(p, mul(d, r)), d) for d in dirs])
    for k in range(len(rings) - 1):
        for i in range(seg):
            j = (i + 1) % seg
            q = [rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]]
            smooth_poly(mtl, [a for a, _ in q], [d for _, d in q], add(q[0][1], q[1][1]))
    poly(mtl, [a for a, _ in rings[0]], sub(pts[0], pts[1]))
    poly(mtl, [a for a, _ in rings[-1]], sub(pts[-1], pts[-2]))


def clip_s(poly_pts, lo, hi):
    """(s, t) çokgenini lo <= s <= hi aralığına kırpar (Sutherland-Hodgman)."""
    def clip(pts, inside, cut):
        out = []
        for i, p in enumerate(pts):
            q = pts[i - 1]
            if inside(p):
                if not inside(q):
                    out.append(cut(q, p))
                out.append(p)
            elif inside(q):
                out.append(cut(q, p))
        return out

    def cut_at(s):
        def f(q, p):
            t = (s - q[0]) / (p[0] - q[0])
            return (s, q[1] + (p[1] - q[1]) * t)
        return f

    pts = clip(poly_pts, lambda p: p[0] >= lo, cut_at(lo))
    return clip(pts, lambda p: p[0] <= hi, cut_at(hi)) if pts else pts


def stripes(mtl, origin, u, length, vdir, height, normal, width=0.05, gap=0.05, off=0.0008):
    """origin + s*u + t*vdir yüzeyine 45° eğik şeritler (s: 0..length, t: 0..height)."""
    s = -height
    while s < length:
        quad = [(s, 0.0), (s + width, 0.0), (s + width + height, height), (s + height, height)]
        clipped = clip_s(quad, 0.0, length)
        # kırpma, köşeye denk gelen kesimde aynı noktayı iki kez verebilir (Unity çokgeni atar)
        clipped = [p for i, p in enumerate(clipped) if math.dist(p, clipped[i - 1]) > 1e-6]
        if len(clipped) >= 3:
            poly(mtl, [add(add(origin, mul(u, a)), add(mul(vdir, b), mul(normal, off))) for a, b in clipped], normal)
        s += width + gap


# --- 3x5 piksel yazı (etiket, çark rakamları; DigitalClock ile aynı stil) ---
FONT = {
    "A": [".X.", "X.X", "XXX", "X.X", "X.X"],
    "B": ["XX.", "X.X", "XX.", "X.X", "XX."],
    "D": ["XX.", "X.X", "X.X", "X.X", "XX."],
    "E": ["XXX", "X..", "XX.", "X..", "XXX"],
    "I": ["XXX", ".X.", ".X.", ".X.", "XXX"],
    "L": ["X..", "X..", "X..", "X..", "XXX"],
    "O": [".X.", "X.X", "X.X", "X.X", ".X."],
    "T": ["XXX", ".X.", ".X.", ".X.", ".X."],
    " ": ["...", "...", "...", "...", "..."],
    "0": ["XXX", "X.X", "X.X", "X.X", "XXX"],
    "1": [".X.", "XX.", ".X.", ".X.", "XXX"],
    "2": ["XX.", "..X", ".X.", "X..", "XXX"],
    "3": ["XX.", "..X", ".X.", "..X", "XX."],
    "4": ["X.X", "X.X", "XXX", "..X", "..X"],
    "5": ["XXX", "X..", "XX.", "..X", "XX."],
    "6": [".XX", "X..", "XXX", "X.X", "XXX"],
    "7": ["XXX", "..X", ".X.", ".X.", ".X."],
    "8": ["XXX", "X.X", "XXX", "X.X", "XXX"],
    "9": ["XXX", "X.X", "XXX", "..X", "XX."],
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


def louver(xc, y_top, width, z0, h=0.011, dz=0.006):
    """Kapak yüzüne (+Z) basılmış havalandırma panjuru: eğik siperlik + altta karanlık aralık."""
    x0, x1 = xc - width / 2, xc + width / 2
    a, b = (x0, y_top, z0), (x1, y_top, z0)
    c, d = (x1, y_top - h, z0 + dz), (x0, y_top - h, z0 + dz)
    poly("Dolap_Paint", [a, b, c, d], (0, dz, h))
    poly("Dolap_Paint", [a, d, (x0, y_top - h, z0)], (-1, 0, 0))
    poly("Dolap_Paint", [b, c, (x1, y_top - h, z0)], (1, 0, 0))
    poly("Dolap_Dark", [(x0, y_top - h, z0), (x1, y_top - h, z0), c, d], (0, -1, 0))


# =====================================================================
# Ölçüler
W, D, H = 0.90, 0.45, 1.85
PL = 0.07              # kaide yüksekliği
T = 0.018              # sac kalınlığı
DT = 0.022             # kapak kalınlığı
ZB = -D / 2            # arka yüz
ZF = D / 2 - DT        # gövdenin ön yüzü = kapakların arka yüzü (bindirme kapak)
ZD = D / 2             # kapakların ön yüzü
GAP = 0.0025           # kapakların ortadaki yarım aralığı
SHELVES = (0.52, 0.98, 1.42)   # raf üst yüzleri
TAB_Y = 1.18           # kilit kulakçıklarının (ve halkanın üst kolunun) yüksekliği
INNER = "Dolap_Inner"

# --- Kaide (içeri çekik, önünde uyarı şeritleri) ---
box("Dolap_Dark", -W / 2 + 0.03, W / 2 - 0.03, 0.0, PL, ZB + 0.03, ZF - 0.03, skip=("-y", "+y"))
stripes("Dolap_Yellow", (-W / 2 + 0.03, 0.015, ZF - 0.03), (1, 0, 0), W - 0.06, (0, 1, 0), 0.04, (0, 0, 1))

# --- Gövde: yan duvarlar, üst, taban, arka (içe bakan yüzler açık gri) ---
box("Dolap_Paint", -W / 2, -W / 2 + T, PL, H, ZB, ZF, face_mtl={"+x": INNER})
box("Dolap_Paint", W / 2 - T, W / 2, PL, H, ZB, ZF, face_mtl={"-x": INNER})
box("Dolap_Paint", -W / 2 + T, W / 2 - T, H - T, H, ZB, ZF, skip=("-x", "+x"), face_mtl={"-y": INNER})
box("Dolap_Paint", -W / 2 + T, W / 2 - T, PL, PL + T, ZB, ZF, skip=("-x", "+x"), face_mtl={"+y": INNER})
box("Dolap_Paint", -W / 2 + T, W / 2 - T, PL + T, H - T, ZB, ZB + T, skip=("-x", "+x", "-y", "+y"), face_mtl={"+z": INNER})

# raflar: önü aşağı kıvrık sac
for y in SHELVES:
    box(INNER, -W / 2 + T, W / 2 - T, y - 0.016, y, ZB + T, ZF - 0.045, skip=("-x", "+x", "-z"))
    box(INNER, -W / 2 + T, W / 2 - T, y - 0.04, y, ZF - 0.045, ZF - 0.03, skip=("-x", "+x"))

# arka duvarda anahtar askısı (en üst rafın üstünde; daha yukarısı izometrik açıda üst kasanın arkasında kalır)
AY, AZ = 1.56, ZB + T
box("Dolap_Steel", -0.22, 0.22, AY - 0.015, AY + 0.015, AZ, AZ + 0.006, skip=("-z",))
for x in (-0.15, -0.05, 0.05, 0.15):
    pipe("Dolap_Steel", [(x, AY, AZ + 0.006), (x, AY, AZ + 0.045), (x, AY + 0.018, AZ + 0.052)], 0.0028, seg=6)

# menteşeler: yuvarlak oldukları için gövdede kalabilirler; eksenleri kapak pivotlarında
for sx in (-1, 1):
    for y in (PL + 0.20, (PL + H) / 2, H - 0.20):
        cyl("Dolap_Steel", (sx * W / 2, y - 0.035, ZF), (sx * W / 2, y + 0.035, ZF), 0.0075, seg=8)

# --- Kapaklar ---
for grp, s in (("Kapak_Sol", -1), ("Kapak_Sag", 1)):
    group(grp)
    xa, xb = sorted((s * GAP, s * (W / 2 - 0.002)))
    xc = (xa + xb) / 2
    box("Dolap_Paint", xa, xb, PL + 0.006, H - 0.006, ZF + 0.001, ZD, face_mtl={"-z": INNER})
    for yb in (0.20, 1.56):  # alt ve üst havalandırma panjurları
        for k in range(5):
            louver(xc, yb + k * 0.026, 0.24, ZD)
    # dikey çekme kulbu (ortadaki aralığa yakın)
    hx = s * 0.075
    pipe("Dolap_Steel", [(hx, 0.86, ZD), (hx, 0.86, ZD + 0.035), (hx, 1.06, ZD + 0.035), (hx, 1.06, ZD)], 0.008)
    # asma kilit kulakçığı: kapağa vidalı taban levhası + öne çıkan delikli dil
    box("Dolap_Steel", min(s * 0.004, s * 0.042), max(s * 0.004, s * 0.042), TAB_Y - 0.03, TAB_Y + 0.03, ZD, ZD + 0.003, skip=("-z",))
    box("Dolap_Steel", min(s * 0.004, s * 0.010), max(s * 0.004, s * 0.010), TAB_Y - 0.016, TAB_Y + 0.016, ZD + 0.003, ZD + 0.045, skip=("-z",))
    PIVOTS[grp] = ((s * W / 2, 0.0, ZF), (0, 1, 0))

group("Kapak_Sol")  # etiket sol kapakta
box("Dolap_Label", -W / 4 - 0.11, -W / 4 + 0.11, 1.33, 1.39, ZD, ZD + 0.002, skip=("-z",))
pixel_text("Dolap_Ink", "ALET DOLABI", (-W / 4, 1.36, ZD + 0.0026), (1, 0, 0), (0, 1, 0), 0.0045)

# --- 4 çarklı şifreli asma kilit (kulakçıklardan sarkar) ---
LZ = ZD + 0.030                 # kilidin orta düzlemi = kulakçık deliği
BODY_TOP = TAB_Y - 0.036
BODY_BOT = BODY_TOP - 0.062
LF = LZ + 0.015                 # kilit gövdesinin ön yüzü
WY = (BODY_TOP + BODY_BOT) / 2  # çark ekseni yüksekliği
WR = 0.0145                     # çark köşe yarıçapı (ongen)
WW = 0.0115                     # çark genişliği
WAX = LF - 0.005                # çark ekseni z'si (ön yüz rakamı gövdeden ~8 mm taşar)
WHEEL_X = [(-1.5 + i) * 0.015 for i in range(4)]

group("Kilit")
box("Kilit_Brass", -0.038, 0.038, BODY_BOT, BODY_TOP, LZ - 0.015, LF)
box("Kilit_Brass", -0.034, 0.034, BODY_TOP, BODY_TOP + 0.004, LZ - 0.011, LF - 0.004, skip=("-y",))
poly("Kilit_Wheel", [(-0.032, WY - 0.016, LF + 0.0004), (0.032, WY - 0.016, LF + 0.0004),
                     (0.032, WY + 0.016, LF + 0.0004), (-0.032, WY + 0.016, LF + 0.0004)], (0, 0, 1))
for x in [x - 0.0075 for x in WHEEL_X] + [WHEEL_X[-1] + 0.0075]:  # çarkları ayıran pirinç diller
    box("Kilit_Brass", x - 0.00125, x + 0.00125, WY - 0.016, WY + 0.016, LF, LF + 0.004, skip=("-z",))
PIVOTS["Kilit"] = ((0.0, (BODY_TOP + BODY_BOT) / 2, LZ), (0, 1, 0))

group("Kilit_Halka")  # yarım çember tepesi kulakçıkların deliğinden geçer
HR = 0.024
arc = [(HR * math.cos(math.radians(180 - 15 * k)), TAB_Y - HR + HR * math.sin(math.radians(180 - 15 * k)), LZ) for k in range(13)]
tube("Dolap_Steel", [(-HR, BODY_TOP - 0.008, LZ)] + arc + [(HR, BODY_TOP - 0.008, LZ)], 0.0055, (0, 0, 1), seg=10)
PIVOTS["Kilit_Halka"] = ((0.0, TAB_Y, LZ), (0, 1, 0))

# çarklar: ongen prizma; j. yüzün merkez açısı j*36° (+Z'den +Y'ye), j rakamını taşır
apothem = WR * math.cos(math.pi / 10)
for i, xc in enumerate(WHEEL_X):
    grp = f"Cark_{i + 1}"
    group(grp)
    x0, x1 = xc - WW / 2, xc + WW / 2
    ring = []
    for j in range(10):
        a = math.radians(j * 36 - 18)
        ring.append((math.sin(a), math.cos(a)))
    for j in range(10):
        (s0, c0), (s1, c1) = ring[j], ring[(j + 1) % 10]
        phi = math.radians(j * 36)
        out = (0.0, math.sin(phi), math.cos(phi))
        poly("Kilit_Wheel", [(x0, WY + WR * s0, WAX + WR * c0), (x1, WY + WR * s0, WAX + WR * c0),
                             (x1, WY + WR * s1, WAX + WR * c1), (x0, WY + WR * s1, WAX + WR * c1)], out)
        up = (0.0, math.cos(phi), -math.sin(phi))
        centre = add((xc, WY, WAX), mul(out, apothem + 0.0003))
        pixel_text("Dolap_Label", str(j), centre, (1, 0, 0), up, 0.0013)
    for x, side in ((x0, -1), (x1, 1)):
        poly("Kilit_Wheel", [(x, WY + WR * s, WAX + WR * c) for s, c in ring], (side, 0, 0))
    PIVOTS[grp] = ((xc, WY, WAX), (1, 0, 0))
group("Govde")

# --- Yaz ---
os.makedirs(OUT_DIR, exist_ok=True)
order = []
for g, _, _ in faces:
    if g not in order:
        order.append(g)
with open(os.path.join(OUT_DIR, NAME + ".obj"), "w", newline="\n") as f:
    f.write(f"# {NAME} - procedurally generated (Tools/generate_tool_cabinet.py)\n")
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
print("Unity: Kapak_Sol openAngle +100, Kapak_Sag -100 (hingeAxis Y); "
      "Cark_n'de k rakamı localEulerAngles.x = k*36 iken önde.")
