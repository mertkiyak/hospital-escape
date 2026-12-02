"""Dizel jeneratör (Oda 5) - low poly OBJ üretir.

Çıktı: Assets/Models/LowPolyGenerator.obj + .mtl
Uzun eksen X (radyatör -X, alternatör +X), ön yüz +Z (çalıştırma paneli, yakıt vanası),
pivot zeminde ortada. Ölçüler metre (~2.45 x 1.0 x 1.95).

Etkileşimli parçalar ayrı `g` grubu olarak yazılır; Unity her grubu ayrı alt nesne yapar:
  Switch_Pompa / Switch_Isitma / Switch_Sogutma  - mafsallı kollar (KAPALI = aşağı)
  Button_Mars                                    - marş düğmesi (-Z yönüne basılır)
  Lamp_OnIsitma                                  - ön ısıtma lambası camı (malzemesi değiştirilir)
  Needle_Rpm / Needle_Temp                       - gösterge ibreleri
  Fan                                            - radyatör fanı
  Valve_Stem                                     - yakıt vanası mili; kare ucu Valf Kolu'nun yuvasına uyar
  Valve_Seal                                     - kurşun mühürlü tel (pense ile kesilir)
OBJ'de dönüşüm olmadığından her grubun pivotu modelin pivotudur. Döndürülecek parçaların
menteşe noktaları script sonunda yazdırılır (Unity'nin OBJ içe aktarıcısı X'i ters çevirir).
Kullanım: python Tools/generate_generator.py
"""
import math
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Models")
NAME = "LowPolyGenerator"

# Malzemeler: sRGB renk, Ks, Ns. Unity OBJ içe aktarıcısı Kd'yi lineer sayıp sRGB'ye
# çevirdiğinden dosyaya renk^2.2 yazılır (bkz. generate_valve_handle.py).
MATERIALS = {
    "Gen_Green":  ((0.30, 0.38, 0.31), 0.25, 40),   # motor / radyatör boyası
    "Gen_Dark":   ((0.17, 0.17, 0.18), 0.20, 30),   # şasi, yakıt tankı, ayaklar
    "Gen_Steel":  ((0.56, 0.58, 0.60), 0.60, 90),   # alternatör, kapaklar
    "Gen_Rust":   ((0.38, 0.25, 0.18), 0.15, 20),   # egzoz
    "Gen_Rubber": ((0.07, 0.07, 0.07), 0.10, 10),   # hortum, akü, fan yuvası
    "Gen_Yellow": ((0.86, 0.66, 0.10), 0.30, 40),   # uyarı şeritleri
    "Gen_Panel":  ((0.68, 0.70, 0.69), 0.30, 40),   # kontrol kutusu
    "Gen_Label":  ((0.92, 0.91, 0.86), 0.10, 10),   # etiket, gösterge yüzü
    "Gen_Ink":    ((0.08, 0.08, 0.08), 0.05, 10),   # yazı, ibre
    "Gen_Red":    ((0.72, 0.05, 0.04), 0.30, 60),   # marş düğmesi (Valf Kolu'yla aynı ton)
    "Gen_Copper": ((0.70, 0.42, 0.22), 0.60, 80),   # yakıt hattı, vana
    "Gen_Lead":   ((0.45, 0.46, 0.48), 0.20, 20),   # kurşun mühür, tel
    "Gen_Lamp":   ((0.45, 0.06, 0.04), 0.80, 120),  # sönük ön ısıtma lambası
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


def obox(mtl, c, u, v, w, skip=()):
    """Merkez c, yarı kenar vektörleri u, v, w (dik) olan kutu. skip: '+u', '-w' ..."""
    for name, a, b, d in (("+u", v, w, u), ("-u", v, w, mul(u, -1)),
                          ("+v", u, w, v), ("-v", u, w, mul(v, -1)),
                          ("+w", u, v, w), ("-w", u, v, mul(w, -1))):
        if name in skip:
            continue
        fc = add(c, d)
        poly(mtl, [add(fc, add(mul(a, sa), mul(b, sb))) for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1))], d)


def box(mtl, x0, x1, y0, y1, z0, z1, skip=()):
    skip = tuple(s.replace("x", "u").replace("y", "v").replace("z", "w") for s in skip)
    obox(mtl, ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2),
         ((x1 - x0) / 2, 0, 0), (0, (y1 - y0) / 2, 0), (0, 0, (z1 - z0) / 2), skip)


def tbox(mtl, x0, x1, y0, y1, z0, z1, inset, bottom=False):
    """Üstü 'inset' kadar daralan (pahlı) kutu."""
    lo = [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)]
    hi = [(x0 + inset, y1, z0 + inset), (x1 - inset, y1, z0 + inset),
          (x1 - inset, y1, z1 - inset), (x0 + inset, y1, z1 - inset)]
    c = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    for i in range(4):
        j = (i + 1) % 4
        q = [lo[i], lo[j], hi[j], hi[i]]
        poly(mtl, q, sub(mul(add(add(q[0], q[1]), add(q[2], q[3])), 0.25), c))
    poly(mtl, hi, (0, 1, 0))
    if bottom:
        poly(mtl, lo, (0, -1, 0))


def basis(axis):
    a = norm(axis)
    ref = (0, 1, 0) if abs(a[1]) < 0.9 else (1, 0, 0)
    t1 = norm(cross(a, ref))
    return a, t1, cross(a, t1)


def cyl(mtl, a, b, r0, r1=None, seg=12, caps=(True, True), cap_mtl=None, phase=0.0, smooth=True):
    """a'dan b'ye silindir / kesik koni."""
    r1 = r0 if r1 is None else r1
    ax = sub(b, a)
    length = math.sqrt(dot(ax, ax))
    ax, t1, t2 = basis(ax)
    slope = (r0 - r1) / length
    ring_a, ring_b, dirs = [], [], []
    for i in range(seg):
        ang = 2 * math.pi * i / seg + phase
        d = add(mul(t1, math.cos(ang)), mul(t2, math.sin(ang)))
        dirs.append(d)
        ring_a.append(add(a, mul(d, r0)))
        ring_b.append(add(b, mul(d, r1)))
    for i in range(seg):
        j = (i + 1) % seg
        q = [ring_a[i], ring_a[j], ring_b[j], ring_b[i]]
        out = add(dirs[i], dirs[j])
        if smooth:
            smooth_poly(mtl, q, [add(dirs[k], mul(ax, slope)) for k in (i, j, j, i)], out)
        else:
            poly(mtl, q, out)
    if caps[0]:
        poly(cap_mtl or mtl, ring_a, mul(ax, -1))
    if caps[1]:
        poly(cap_mtl or mtl, ring_b, ax)


def ring(mtl, c, axis, r_in, r_out, depth, seg=16):
    """İçi boş kısa boru (gösterge çerçevesi, fan koruması)."""
    ax, t1, t2 = basis(axis)
    a, b = c, add(c, mul(ax, depth))
    pts = []
    for i in range(seg):
        ang = 2 * math.pi * i / seg
        d = add(mul(t1, math.cos(ang)), mul(t2, math.sin(ang)))
        pts.append((d, add(a, mul(d, r_in)), add(a, mul(d, r_out)), add(b, mul(d, r_in)), add(b, mul(d, r_out))))
    for i in range(seg):
        j = (i + 1) % seg
        di, ai, ao, bi, bo = pts[i]
        dj, aj, ajo, bj, bjo = pts[j]
        out = add(di, dj)
        poly(mtl, [ao, ajo, bjo, bo], out)
        poly(mtl, [ai, aj, bj, bi], mul(out, -1))
        poly(mtl, [bi, bj, bjo, bo], ax)
        poly(mtl, [ai, aj, ajo, ao], mul(ax, -1))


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


def stripes(mtl, origin, u, length, vdir, height, normal, width=0.06, gap=0.06, off=0.0008):
    """origin + s*u + t*vdir yüzeyine 45° eğik şeritler (s: 0..length, t: 0..height)."""
    s = -height
    while s < length:
        quad = [(s, 0.0), (s + width, 0.0), (s + width + height, height), (s + height, height)]
        clipped = clip_s(quad, 0.0, length)
        if len(clipped) >= 3:
            poly(mtl, [add(add(origin, mul(u, a)), add(mul(vdir, b), mul(normal, off))) for a, b in clipped], normal)
        s += width + gap


# --- 3x5 piksel yazı (etiketler) ---
FONT = {
    "P": ["XX.", "X.X", "XX.", "X..", "X.."],
    "O": [".X.", "X.X", "X.X", "X.X", ".X."],
    "M": ["X.X", "XXX", "XXX", "X.X", "X.X"],
    "A": [".X.", "X.X", "XXX", "X.X", "X.X"],
    "I": ["XXX", ".X.", ".X.", ".X.", "XXX"],
    "S": [".XX", "X..", ".X.", "..X", "XX."],
    "T": ["XXX", ".X.", ".X.", ".X.", ".X."],
    "U": ["X.X", "X.X", "X.X", "X.X", "XXX"],
    "G": [".XX", "X..", "X.X", "X.X", ".XX"],
    "R": ["XX.", "X.X", "XX.", "X.X", "X.X"],
}
ACCENTS = {"Ğ": ("G", {-3: "X.X", -2: ".X."}), "Ş": ("S", {5: ".X.", 6: "X.."})}


def glyph_rows(ch):
    if ch in ACCENTS:
        base, extra = ACCENTS[ch]
        rows = dict(enumerate(FONT[base]))
        rows.update(extra)
        return rows
    return dict(enumerate(FONT[ch]))


def label(text, cx, cy, z, px=0.0022):
    """Panel yüzüne (+Z) beyaz plaka ve üstüne koyu piksel yazı."""
    chars = [glyph_rows(ch) for ch in text]
    rmin = min(min(r) for r in chars)
    rmax = max(max(r) for r in chars)
    cols = 4 * len(text) - 1
    w, h = cols * px, (rmax - rmin + 1) * px
    margin = 2 * px
    box("Gen_Label", cx - w / 2 - margin, cx + w / 2 + margin, cy - h / 2 - margin, cy + h / 2 + margin, z, z + 0.002, skip=("-z",))
    zt = z + 0.0028
    x_left, y_top = cx - w / 2, cy + h / 2
    for k, rows in enumerate(chars):
        for r, line in rows.items():
            c = 0
            while c < 3:  # yatay piksel dizilerini tek dörtgende birleştir
                if line[c] != "X":
                    c += 1
                    continue
                c2 = c
                while c2 + 1 < 3 and line[c2 + 1] == "X":
                    c2 += 1
                x0 = x_left + (4 * k + c) * px
                x1 = x_left + (4 * k + c2 + 1) * px
                y1 = y_top - (r - rmin) * px
                poly("Gen_Ink", [(x0, y1 - px, zt), (x1, y1 - px, zt), (x1, y1, zt), (x0, y1, zt)], (0, 0, 1))
                c = c2 + 1


# =====================================================================
# Ölçüler
TANK_Y = 0.30          # yakıt tankı (şasi) üstü
PZ = 0.22              # kontrol panelinin ön yüzü
ALT_Y = 0.68           # alternatör ekseni yüksekliği
FAN_C = (-1.185, 0.76, 0.0)

# --- Şasi + yakıt tankı ---
for sx in (-1, 1):
    for sz in (-1, 1):
        box("Gen_Dark", min(sx * 1.05, sx * 1.18), max(sx * 1.05, sx * 1.18), 0.0, 0.05,
            min(sz * 0.36, sz * 0.48), max(sz * 0.36, sz * 0.48), skip=("-y",))
box("Gen_Dark", -1.22, 1.22, 0.05, TANK_Y, -0.50, 0.50)
band_y, band_h = 0.19, 0.08
stripes("Gen_Yellow", (-1.22, band_y, 0.50), (1, 0, 0), 2.44, (0, 1, 0), band_h, (0, 0, 1))
stripes("Gen_Yellow", (1.22, band_y, -0.50), (-1, 0, 0), 2.44, (0, 1, 0), band_h, (0, 0, -1))
stripes("Gen_Yellow", (1.22, band_y, 0.50), (0, 0, -1), 1.00, (0, 1, 0), band_h, (1, 0, 0))
stripes("Gen_Yellow", (-1.22, band_y, -0.50), (0, 0, 1), 1.00, (0, 1, 0), band_h, (-1, 0, 0))
# yakıt doldurma kapağı
cyl("Gen_Steel", (-0.62, TANK_Y, 0.42), (-0.62, TANK_Y + 0.035, 0.42), 0.042, seg=10, caps=(False, True))
box("Gen_Steel", -0.66, -0.58, TANK_Y + 0.035, TANK_Y + 0.05, 0.412, 0.428, skip=("-y",))

# --- Motor ---
for x0 in (-0.70, 0.10):
    for z0, z1 in ((0.24, 0.33), (-0.33, -0.24)):
        box("Gen_Dark", x0, x0 + 0.14, TANK_Y, 0.50, z0, z1, skip=("-y",))
box("Gen_Dark", -0.78, 0.25, TANK_Y, 0.50, -0.24, 0.24, skip=("-y",))       # karter
box("Gen_Green", -0.85, 0.32, 0.50, 0.88, -0.30, 0.30)                      # blok
tbox("Gen_Green", -0.85, 0.32, 0.88, 0.95, -0.30, 0.30, 0.03)
box("Gen_Green", -0.80, 0.26, 0.95, 1.04, -0.25, 0.25, skip=("-y",))        # silindir kapağı
tbox("Gen_Steel", -0.76, 0.22, 1.04, 1.12, -0.19, 0.19, 0.03)               # külbütör kapağı
cyl("Gen_Yellow", (-0.60, 1.12, 0.05), (-0.60, 1.15, 0.05), 0.025, seg=8, caps=(False, True))  # yağ kapağı
# ön taraf: yakıt pompası, yağ filtresi, marş motoru, yağ çubuğu
box("Gen_Steel", -0.30, -0.05, 0.62, 0.80, 0.30, 0.37, skip=("-z",))
for k in range(4):  # enjektör boruları
    x = -0.27 + k * 0.065
    pipe("Gen_Steel", [(x, 0.80, 0.34), (x, 0.97, 0.34), (x, 0.99, 0.22)], 0.006, seg=6)
cyl("Gen_Label", (0.10, 0.62, 0.30), (0.10, 0.62, 0.40), 0.05, seg=12, caps=(False, True), cap_mtl="Gen_Dark")
cyl("Gen_Dark", (0.05, 0.52, 0.36), (0.28, 0.52, 0.36), 0.058, seg=10)
pipe("Gen_Steel", [(-0.62, 0.62, 0.30), (-0.62, 0.62, 0.32), (-0.62, 0.98, 0.34)], 0.006, seg=6)
cyl("Gen_Yellow", (-0.62, 0.98, 0.34), (-0.62, 1.00, 0.343), 0.016, seg=8)
# hava filtresi + emme hortumu
cyl("Gen_Dark", (-0.62, 1.02, 0.39), (-0.20, 1.02, 0.39), 0.10, seg=12, cap_mtl="Gen_Steel")
cyl("Gen_Steel", (-0.64, 1.02, 0.39), (-0.62, 1.02, 0.39), 0.07, seg=12)
pipe("Gen_Rubber", [(-0.22, 1.02, 0.39), (-0.10, 1.02, 0.39), (-0.10, 1.00, 0.24)], 0.035, seg=8)
# arka taraf: egzoz manifoldu, susturucu, baca
for k in range(6):
    x = -0.66 + k * 0.125
    box("Gen_Rust", x - 0.035, x + 0.035, 0.87, 0.93, -0.335, -0.30, skip=("+z",))
cyl("Gen_Rust", (-0.72, 0.90, -0.37), (0.10, 0.90, -0.37), 0.045, seg=8)
cyl("Gen_Rust", (0.06, 0.90, -0.37), (0.06, 1.30, -0.37), 0.045, seg=8, caps=(False, False))
cyl("Gen_Rust", (-0.62, 1.38, -0.37), (0.14, 1.38, -0.37), 0.12, seg=12, cap_mtl="Gen_Dark")
for x in (-0.45, -0.10):  # susturucu kelepçeleri
    box("Gen_Dark", x - 0.02, x + 0.02, 0.94, 1.27, -0.355, -0.335)
    ring("Gen_Dark", (x - 0.015, 1.38, -0.37), (1, 0, 0), 0.12, 0.128, 0.03, seg=12)
cyl("Gen_Rust", (-0.55, 1.40, -0.37), (-0.55, 1.90, -0.37), 0.05, seg=10, caps=(False, False))
cap_axis = norm((0.0, 1.0, 0.35))
cyl("Gen_Dark", (-0.55, 1.905, -0.37), add((-0.55, 1.905, -0.37), mul(cap_axis, 0.006)), 0.06, seg=10)
# soğutma suyu hortumları
pipe("Gen_Rubber", [(-1.03, 1.10, 0.18), (-0.90, 1.10, 0.18), (-0.80, 1.00, 0.18)], 0.03)
pipe("Gen_Rubber", [(-1.03, 0.45, -0.18), (-0.92, 0.45, -0.18), (-0.85, 0.58, -0.18)], 0.03)

# --- Radyatör (dış yüzü -X) ---
box("Gen_Dark", -1.17, -1.04, 0.36, 1.16, -0.38, 0.38, skip=("-y",))       # petek
box("Gen_Green", -1.20, -1.02, 1.16, 1.22, -0.44, 0.44)                     # çerçeve
box("Gen_Green", -1.20, -1.02, TANK_Y, 0.36, -0.44, 0.44, skip=("-y",))
box("Gen_Green", -1.20, -1.02, 0.36, 1.16, 0.38, 0.44)
box("Gen_Green", -1.20, -1.02, 0.36, 1.16, -0.44, -0.38)
cyl("Gen_Steel", (-1.11, 1.22, 0.25), (-1.11, 1.26, 0.25), 0.035, seg=10, caps=(False, True))
ring("Gen_Rubber", (-1.20, FAN_C[1], 0.0), (1, 0, 0), 0.30, 0.335, 0.025, seg=20)   # fan koruması
box("Gen_Rubber", -1.205, -1.195, FAN_C[1] - 0.006, FAN_C[1] + 0.006, -0.31, 0.31)
box("Gen_Rubber", -1.205, -1.195, FAN_C[1] - 0.31, FAN_C[1] + 0.31, -0.006, 0.006)

group("Fan")
cyl("Gen_Steel", (-1.17, FAN_C[1], 0.0), (-1.19, FAN_C[1], 0.0), 0.05, seg=10)
for k in range(5):
    a = 2 * math.pi * k / 5
    radial = (0.0, math.cos(a), math.sin(a))
    tangent = (0.0, -math.sin(a), math.cos(a))
    pitch = math.radians(25)
    chord = add(mul(tangent, math.cos(pitch)), mul((1.0, 0.0, 0.0), math.sin(pitch)))
    thick = cross(radial, chord)
    obox("Gen_Steel", add(FAN_C, mul(radial, 0.165)), mul(radial, 0.115), mul(chord, 0.045), mul(thick, 0.003))
PIVOTS["Fan"] = (FAN_C, (1, 0, 0))
group("Govde")

# --- Alternatör ---
box("Gen_Dark", 0.46, 0.94, TANK_Y, 0.42, -0.24, 0.24, skip=("-y",))
cyl("Gen_Green", (0.32, ALT_Y, 0.0), (0.42, ALT_Y, 0.0), 0.30, 0.28, seg=16, caps=(False, False))
cyl("Gen_Steel", (0.42, ALT_Y, 0.0), (0.98, ALT_Y, 0.0), 0.285, seg=16, caps=(False, False))
for x in (0.50, 0.86):
    cyl("Gen_Dark", (x, ALT_Y, 0.0), (x + 0.03, ALT_Y, 0.0), 0.295, seg=16, caps=(False, False))
cyl("Gen_Dark", (0.98, ALT_Y, 0.0), (1.04, ALT_Y, 0.0), 0.285, 0.25, seg=16, caps=(False, True))
cyl("Gen_Steel", (1.04, ALT_Y, 0.0), (1.06, ALT_Y, 0.0), 0.07, seg=10, caps=(False, True))
for k in range(4):  # havalandırma yarıkları
    y = ALT_Y - 0.12 + k * 0.08
    box("Gen_Rubber", 1.04, 1.045, y - 0.012, y + 0.012, -0.16, 0.16, skip=("-x",))

# --- Akü ---
box("Gen_Rubber", 0.42, 0.70, TANK_Y, 0.47, 0.31, 0.49, skip=("-y",))
cyl("Gen_Red", (0.47, 0.47, 0.40), (0.47, 0.49, 0.40), 0.012, seg=8, caps=(False, True))
cyl("Gen_Dark", (0.65, 0.47, 0.40), (0.65, 0.49, 0.40), 0.012, seg=8, caps=(False, True))
pipe("Gen_Rubber", [(0.47, 0.485, 0.40), (0.47, 0.52, 0.40), (0.28, 0.52, 0.40)], 0.008, seg=6)

# --- Kontrol paneli (alternatörün üstünde, yüzü +Z) ---
box("Gen_Dark", 0.68, 0.86, 0.95, 1.01, -0.12, 0.12, skip=("-y",))
box("Gen_Panel", 0.50, 1.04, 1.01, 1.44, -0.16, PZ)
box("Gen_Dark", 0.49, 1.05, 1.44, 1.46, -0.17, PZ + 0.015)
cyl("Gen_Rubber", (0.56, 1.01, 0.10), (0.56, 0.93, 0.10), 0.02, seg=8, caps=(False, False))

gauges = (("Needle_Rpm", 0.62), ("Needle_Temp", 0.75))
for needle, gx in gauges:
    c = (gx, 1.33, PZ)
    ring("Gen_Dark", c, (0, 0, 1), 0.037, 0.045, 0.010, seg=16)
    cyl("Gen_Dark", c, (gx, 1.33, PZ + 0.004), 0.037, seg=16, caps=(False, True), cap_mtl="Gen_Label")
    for k in range(7):  # ölçek çizgileri: 225°'den -45°'ye
        a = math.radians(225 - k * 45)
        d = (math.cos(a), math.sin(a), 0.0)
        tick = add(c, add(mul(d, 0.029), (0, 0, 0.0048)))
        mtl = "Gen_Red" if k == 6 else "Gen_Ink"
        poly(mtl, [add(tick, add(mul(d, sa * 0.004), mul((-d[1], d[0], 0), sb * 0.0012)))
                   for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1))], (0, 0, 1))
    group(needle)
    rest = math.radians(225)
    d = (math.cos(rest), math.sin(rest), 0.0)
    obox("Gen_Ink", add(c, add(mul(d, 0.012), (0, 0, 0.0065))), mul(d, 0.016), (-d[1] * 0.0012, d[0] * 0.0012, 0), (0, 0, 0.0008))
    cyl("Gen_Ink", (gx, 1.33, PZ + 0.004), (gx, 1.33, PZ + 0.0085), 0.004, seg=8, caps=(False, True))
    PIVOTS[needle] = (c, (0, 0, 1))
    group("Govde")

# ön ısıtma lambası
cyl("Gen_Steel", (0.89, 1.33, PZ), (0.89, 1.33, PZ + 0.008), 0.021, seg=12, caps=(False, True))
group("Lamp_OnIsitma")
cyl("Gen_Lamp", (0.89, 1.33, PZ + 0.008), (0.89, 1.33, PZ + 0.017), 0.014, 0.012, seg=12, caps=(False, True))
group("Govde")

# anahtarlar: KAPALI konumda kol aşağı-öne bakar; AÇIK = X ekseni etrafında 70° yukarı
SW_Y = 1.18
LEVER_DOWN = math.radians(35)
for grp, text, sx in (("Switch_Pompa", "POMPA", 0.60), ("Switch_Isitma", "ISITMA", 0.71), ("Switch_Sogutma", "SOĞUTMA", 0.82)):
    box("Gen_Dark", sx - 0.018, sx + 0.018, SW_Y - 0.025, SW_Y + 0.025, PZ, PZ + 0.006, skip=("-z",))
    cyl("Gen_Steel", (sx, SW_Y, PZ + 0.006), (sx, SW_Y, PZ + 0.013), 0.008, seg=6, caps=(False, True), smooth=False)
    label(text, sx, SW_Y - 0.058, PZ)
    group(grp)
    pivot = (sx, SW_Y, PZ + 0.012)
    d = (0.0, -math.sin(LEVER_DOWN), math.cos(LEVER_DOWN))
    tip = add(pivot, mul(d, 0.032))
    cyl("Gen_Steel", pivot, tip, 0.0035, 0.003, seg=8, caps=(False, False))
    cyl("Gen_Ink", tip, add(tip, mul(d, 0.010)), 0.0055, seg=8)
    PIVOTS[grp] = (pivot, (1, 0, 0))
    group("Govde")

# marş düğmesi + koruma halkası
MX = 0.95
ring("Gen_Yellow", (MX, SW_Y, PZ), (0, 0, 1), 0.024, 0.031, 0.014, seg=16)
label("MARŞ", MX, SW_Y - 0.058, PZ)
group("Button_Mars")
cyl("Gen_Red", (MX, SW_Y, PZ), (MX, SW_Y, PZ + 0.016), 0.016, seg=12, caps=(False, False))
cyl("Gen_Red", (MX, SW_Y, PZ + 0.016), (MX, SW_Y, PZ + 0.025), 0.021, seg=12)
PIVOTS["Button_Mars"] = ((MX, SW_Y, PZ), (0, 0, -1))
group("Govde")

# --- Yakıt hattı + vana (ön, tankın üstünden pompaya) ---
FX, FZ, VY = -0.42, 0.44, 0.46
pipe("Gen_Copper", [(FX, TANK_Y, FZ), (FX, 0.71, FZ), (FX, 0.71, 0.34), (-0.30, 0.71, 0.34)], 0.012)
box("Gen_Copper", FX - 0.035, FX + 0.035, VY - 0.03, VY + 0.03, FZ - 0.025, FZ + 0.025)
cyl("Gen_Copper", (FX, VY, FZ + 0.025), (FX, VY, FZ + 0.05), 0.018, seg=6, caps=(False, True), smooth=False)

group("Valve_Stem")
cyl("Gen_Steel", (FX, VY, FZ + 0.05), (FX, VY, FZ + 0.075), 0.006, seg=8, caps=(False, False))
obox("Gen_Steel", (FX, VY, FZ + 0.088), (0.0062, 0, 0), (0, 0.0062, 0), (0, 0, 0.013))
PIVOTS["Valve_Stem"] = ((FX, VY, FZ), (0, 0, 1))

group("Valve_Seal")
wire = 0.0012
pipe("Gen_Lead", [(FX + 0.004, VY, FZ + 0.09), (FX + 0.013, VY - 0.06, FZ + 0.016),
                  (FX - 0.013, VY - 0.06, FZ + 0.016), (FX - 0.004, VY, FZ + 0.09)], wire, seg=4)
pipe("Gen_Lead", [(FX + 0.006, VY - 0.06, FZ + 0.018), (FX + 0.002, VY - 0.075, FZ + 0.02)], wire, seg=4)
pipe("Gen_Lead", [(FX - 0.006, VY - 0.06, FZ + 0.018), (FX - 0.002, VY - 0.075, FZ + 0.02)], wire, seg=4)
cyl("Gen_Lead", (FX, VY - 0.086, FZ + 0.017), (FX, VY - 0.086, FZ + 0.024), 0.011, seg=10)
group("Govde")

# --- Yaz ---
os.makedirs(OUT_DIR, exist_ok=True)
order = []
for g, _, _ in faces:
    if g not in order:
        order.append(g)
with open(os.path.join(OUT_DIR, NAME + ".obj"), "w", newline="\n") as f:
    f.write(f"# {NAME} - procedurally generated (Tools/generate_generator.py)\n")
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
    print(f"  {g:15s} nokta ({p[0]:.3f}, {p[1]:.3f}, {p[2]:.3f}) -> ({-p[0]:.3f}, {p[1]:.3f}, {p[2]:.3f})  eksen {ax}")
