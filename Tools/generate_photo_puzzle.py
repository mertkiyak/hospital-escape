# -*- coding: utf-8 -*-
"""
Tablo bulmacası (Scene01): Foto_Tatil fotoğrafının büyük baskısı beş eşit olmayan, kırık çizgili parçaya
bölünür; parçalar odadaki masalara dağılır, duvardaki boş çerçeveye takılır. Resim tamamlanınca çerçeve
duvarda döner ve arkasındaki kodu (4826) gösterir. Davranış: Assets/Scripts/Puzzles/PhotoFramePuzzle.cs,
kurulum: Hospital Escape > Bulmaca > Tablo Bulmacası Kur (PhotoFrameBuilder.cs).

  python Tools/generate_photo_puzzle.py

Çıktı: Assets/Models/FotoBulmacasi/   (elle düzenleme; ayarı burada değiştirip yeniden çalıştır)
  Tablo_Parca_1..5.obj  parçalar; fotoğraflarla aynı düzende düz yatar (ön +Y, resmin üstü +Z). Pivot hepsinde
                        BASKININ ORTASI (parçanın kendi ortası değil): çerçevede beşi de aynı yerel konuma oturur.
                        Tek grup, malzemeler (submesh sırası): Front (Foto_Tatil_Front.png, kart koordinatıyla), Back, Edge.
  Tablo_Cerceve.obj     çerçeve; arka yüz z=0, ön +Z, pivot arka yüzün ortası. Gruplar: Cerceve (ahşap),
                        Ic (parçaların oturduğu pano, Tablo_Ic.png: parçaların soluk izleri), Arka (Tablo_Arka.png:
                        kraft kâğıt + elle yazılmış kod), Askı (tel).
  Tablo_Ic.png, Tablo_Arka.png

Parçaların çerçevedeki yerel konumu: (0, IC_Z + PIECE_THICK/2) mm, dönüş (-90, 180, 0). Değerleri script yazdırır.
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Models", "FotoBulmacasi")
FONT_DIR = "C:/Windows/Fonts"

CODE = "4826"

PHOTO_MM = 300.0        # büyük baskı (Foto_Tatil_Front.png'nin tamamı, beyaz kenarıyla)
PIECE_THICK = 1.2       # kartona yapıştırılmış baskı
MOULD = 42.0            # çerçeve pervazı genişliği
GAP = 2.0               # baskı ile pervaz arası boşluk (her yanda)
DEPTH = 30.0            # çerçevenin toplam derinliği
IC_Z = 9.0              # panonun ön yüzü (arka yüzden)
TEX = 1024

# Kırık çizgilerin birleşim noktaları (birim kare, x sağa, y aşağı)
J = {
    "T": (0.47, 0.0), "L": (0.0, 0.55), "R": (1.0, 0.36), "B1": (0.29, 1.0), "B2": (0.71, 1.0),
    "J1": (0.40, 0.47), "J2": (0.64, 0.53),
    "TL": (0.0, 0.0), "TR": (1.0, 0.0), "BL": (0.0, 1.0), "BR": (1.0, 1.0),
}
# Kırıklar (iki parça arasında ortak, zikzaklı); dış kenarlar düz
CRACKS = [("T", "J1"), ("L", "J1"), ("J1", "J2"), ("J2", "R"), ("J1", "B1"), ("J2", "B2")]
# Parçalar: birleşim noktalarının sırası (saat yönü, görüntü koordinatında)
PIECES = [
    ["TL", "T", "J1", "L"],            # 1 sol üst (adamın yüzünün solu, ağaç)
    ["T", "TR", "R", "J2", "J1"],      # 2 sağ üst (yüzler, gök, dağlar)
    ["L", "J1", "B1", "BL"],           # 3 sol alt
    ["J1", "J2", "B2", "B1"],          # 4 orta alt (kıyafetler)
    ["J2", "R", "BR", "B2"],           # 5 sağ alt (kasaba, tarih damgası)
]


# =========================================================================== geometri

def crack_points(a, b, rnd):
    """a'dan b'ye zikzaklı kırık (uçlar dahil)."""
    (ax, ay), (bx, by) = J[a], J[b]
    ln = math.hypot(bx - ax, by - ay)
    n = max(3, round(ln / 0.075))
    nx, ny = -(by - ay) / ln, (bx - ax) / ln
    pts = [(ax, ay)]
    for i in range(1, n):
        t = i / n + rnd.uniform(-0.25, 0.25) / n
        off = rnd.uniform(-0.022, 0.022)
        pts.append((ax + (bx - ax) * t + nx * off, ay + (by - ay) * t + ny * off))
    pts.append((bx, by))
    return pts


def build_outlines():
    rnd = random.Random(4826)
    cracks = {}
    for a, b in CRACKS:
        p = crack_points(a, b, rnd)
        cracks[(a, b)] = p
        cracks[(b, a)] = p[::-1]
    outlines = []
    for seq in PIECES:
        pts = []
        for i, a in enumerate(seq):
            b = seq[(i + 1) % len(seq)]
            seg = cracks.get((a, b), [J[a], J[b]])
            pts.extend(seg[:-1])
        outlines.append(pts)
    return outlines


def area(pts):
    return sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1]
               for i in range(len(pts))) / 2


def triangulate(pts):
    """Kulak kırpma; pts saat yönünün tersi (pozitif alan) olmalı."""
    idx = list(range(len(pts)))
    tris = []

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    def inside(p, a, b, c):
        return cross(a, b, p) >= 0 and cross(b, c, p) >= 0 and cross(c, a, p) >= 0

    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        for k in range(len(idx)):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = pts[i0], pts[i1], pts[i2]
            if cross(a, b, c) <= 1e-12:
                continue
            if any(inside(pts[j], a, b, c) for j in idx if j not in (i0, i1, i2)):
                continue
            tris.append((i0, i1, i2))
            idx.pop(k)
            break
        else:
            raise RuntimeError("triangulation failed")
    tris.append(tuple(idx))
    return tris


# =========================================================================== OBJ

class Obj:
    def __init__(self):
        self.v, self.vt, self.vn, self.faces = [], [], [], []   # faces: (group, mtl, [(vi, ti, ni)])

    def face(self, group, mtl, corners, n):
        """corners: [(pos, uv)]; sarım n'ye göre düzeltilir."""
        p = [c[0] for c in corners]
        e1 = [p[1][i] - p[0][i] for i in range(3)]
        e2 = [p[2][i] - p[0][i] for i in range(3)]
        fn = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
        if sum(fn[i] * n[i] for i in range(3)) < 0:
            corners = corners[::-1]
        self.vn.append(n)
        idx = []
        for pos, uv in corners:
            self.v.append(pos)
            self.vt.append(uv)
            idx.append((len(self.v), len(self.vt), len(self.vn)))
        self.faces.append((group, mtl, idx))

    def write(self, name, mtl_file, header):
        with open(os.path.join(OUT, name + ".obj"), "w", encoding="utf-8", newline="\n") as f:
            f.write(f"# {name} - {header} (Tools/generate_photo_puzzle.py)\nmtllib {mtl_file}\n")
            for v in self.v:
                f.write("v %.6f %.6f %.6f\n" % v)
            for t in self.vt:
                f.write("vt %.5f %.5f\n" % t)
            for n in self.vn:
                f.write("vn %.5f %.5f %.5f\n" % n)
            groups = []
            for g, _, _ in self.faces:
                if g not in groups:
                    groups.append(g)
            for g in groups:
                f.write(f"g {g}\n")
                mtls = []
                for gg, m, _ in self.faces:
                    if gg == g and m not in mtls:
                        mtls.append(m)
                for m in mtls:
                    f.write(f"usemtl {m}\n")
                    for gg, mm, idx in self.faces:
                        if gg == g and mm == m:
                            f.write("f " + " ".join("%d/%d/%d" % i for i in idx) + "\n")


def write_piece(i, outline):
    """Parça: baskı düzleminde (u, v birim) çokgen, kalınlıkta uzatılmış. Pivot baskının ortası."""
    W = PHOTO_MM
    t = PIECE_THICK / 2

    # Fotoğraf kartıyla aynı eşleme: Unity'de ön yüz +Y, üst +Z, izleyicinin sağı +X (OBJ'de x ters yazılır)
    def P(u, v, z):
        return (-(u - 0.5) * W / 1000, z / 1000, (0.5 - v) * W / 1000)

    pts = outline if area(outline) > 0 else outline[::-1]
    o = Obj()
    group = f"Tablo_Parca_{i + 1}"   # tek grup: Unity tek mesh, üç submesh (Front, Back, Edge) kurar
    for a, b, c in triangulate(pts):
        tri = [pts[a], pts[b], pts[c]]
        o.face(group, "Parca_Front", [(P(u, v, t), (u, 1 - v)) for u, v in tri], (0, 1, 0))
        o.face(group, "Parca_Back", [(P(u, v, -t), (1 - u, 1 - v)) for u, v in tri], (0, -1, 0))
    n = len(pts)
    cu = sum(p[0] for p in pts) / n
    cv = sum(p[1] for p in pts) / n
    for k in range(n):
        (au, av), (bu, bv) = pts[k], pts[(k + 1) % n]
        eu, ev = bu - au, bv - av
        # dışa bakan normal: kenara dik, merkezden uzağa
        nu, nv = ev, -eu
        if nu * ((au + bu) / 2 - cu) + nv * ((av + bv) / 2 - cv) < 0:
            nu, nv = -nu, -nv
        ln = math.hypot(nu, nv) or 1
        nrm = (nu / ln, 0, -nv / ln)
        nrm = (-nrm[0], 0, nrm[2])   # P ile aynı eksen dönüşümü (OBJ x)
        o.face(group, "Parca_Edge", [(P(au, av, t), (0, 1)), (P(au, av, -t), (0, 0)),
                                      (P(bu, bv, -t), (1, 0)), (P(bu, bv, t), (1, 1))], nrm)
    name = f"Tablo_Parca_{i + 1}"
    o.write(name, "Tablo_Parcalar.mtl", "photo puzzle piece")
    return name, abs(area(outline))


# --------------------------------------------------------------------------- çerçeve

def write_frame():
    """Çerçeve, görüntü koordinatında kurulur: x sağa, y yukarı, z öne (mm). OBJ'ye x ters yazılır."""
    inner = PHOTO_MM / 2 + GAP
    outer = inner + MOULD
    o = Obj()

    def P(x, y, z):
        return (x / 1000, y / 1000, z / 1000)   # OBJ x = görüntü x -> Unity'de -X = izleyicinin sağı (önden)

    def quad(group, mtl, a, b, c, d, n, uvs=((0, 0), (1, 0), (1, 1), (0, 1))):
        # Her şey OBJ uzayında (= görüntü koordinatı); Unity içe aktarırken x'i ve sarımı birlikte çevirir
        pa = [P(*a), P(*b), P(*c), P(*d)]
        o.face(group, mtl, list(zip(pa, uvs)), n)

    # Ön pervaz: hafif eğimli iç kenar (ön yüz z=DEPTH, içe doğru 4 mm alçalır)
    bev = 6.0
    fz = DEPTH
    for sx, sy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        if sx:
            a = (sx * outer, -outer, fz); b = (sx * outer, outer, fz)
            c = (sx * (inner + bev), inner + bev, fz); d = (sx * (inner + bev), -(inner + bev), fz)
        else:
            a = (-outer, sy * outer, fz); b = (outer, sy * outer, fz)
            c = (inner + bev, sy * (inner + bev), fz); d = (-(inner + bev), sy * (inner + bev), fz)
        quad("Cerceve", "Tablo_Ahsap", a, b, c, d, (0, 0, 1))
        # eğim
        z2 = fz - 4
        if sx:
            e = (sx * inner, inner, z2); f_ = (sx * inner, -inner, z2)
            nrm = (-sx * 0.55, 0, 0.83)
        else:
            e = (inner, sy * inner, z2); f_ = (-inner, sy * inner, z2)
            nrm = (0, -sy * 0.55, 0.83)
        quad("Cerceve", "Tablo_Ahsap", d, c, e, f_, nrm)
        # iç duvar (eğimden panoya)
        if sx:
            g = (sx * inner, inner, IC_Z); h = (sx * inner, -inner, IC_Z)
            nrm = (-sx, 0, 0)
        else:
            g = (inner, sy * inner, IC_Z); h = (-inner, sy * inner, IC_Z)
            nrm = (0, -sy, 0)
        quad("Cerceve", "Tablo_AhsapIc", f_, e, g, h, nrm)
        # dış yan
        if sx:
            a2 = (sx * outer, -outer, 0); b2 = (sx * outer, outer, 0)
            nrm = (sx, 0, 0)
            quad("Cerceve", "Tablo_Ahsap", (sx * outer, -outer, fz), (sx * outer, outer, fz), b2, a2, nrm)
        else:
            a2 = (-outer, sy * outer, 0); b2 = (outer, sy * outer, 0)
            nrm = (0, sy, 0)
            quad("Cerceve", "Tablo_Ahsap", (-outer, sy * outer, fz), (outer, sy * outer, fz), b2, a2, nrm)

    # Pano (parçaların oturduğu yüz)
    quad("Ic", "Tablo_Ic", (-inner, -inner, IC_Z), (inner, -inner, IC_Z), (inner, inner, IC_Z), (-inner, inner, IC_Z),
         (0, 0, 1), uvs=((0, 0), (1, 0), (1, 1), (0, 1)))
    # Arka (kraft kâğıt): arkadan bakan izleyicinin sağı görüntü -x
    quad("Arka", "Tablo_Arka", (outer, -outer, 0), (-outer, -outer, 0), (-outer, outer, 0), (outer, outer, 0),
         (0, 0, -1), uvs=((0, 0), (1, 0), (1, 1), (0, 1)))

    # Askı teli: arkada iki halka arasında hafif sarkık tel (kutu parçalar), arka yüzün 3 mm dışında
    wy, wz, r = outer * 0.55, -1.5, 1.2
    pts = []
    for k in range(9):
        s = k / 8
        x = -outer * 0.62 + s * outer * 1.24
        y = wy + 22 * (1 - (2 * s - 1) ** 2)
        pts.append((x, y))
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        quad("Aski", "Tablo_Tel", (x0, y0 - r, wz), (x1, y1 - r, wz), (x1, y1 + r, wz), (x0, y0 + r, wz), (0, 0, -1))
        quad("Aski", "Tablo_Tel", (x0, y0 + r, wz), (x1, y1 + r, wz), (x1, y1 + r, 0), (x0, y0 + r, 0), (0, 1, 0))
        quad("Aski", "Tablo_Tel", (x0, y0 - r, 0), (x1, y1 - r, 0), (x1, y1 - r, wz), (x0, y0 - r, wz), (0, -1, 0))
    o.write("Tablo_Cerceve", "Tablo_Cerceve.mtl", "photo puzzle frame")

    with open(os.path.join(OUT, "Tablo_Cerceve.mtl"), "w", encoding="utf-8", newline="\n") as f:
        for name, kd in (("Tablo_Ahsap", (0.20, 0.12, 0.07)), ("Tablo_AhsapIc", (0.13, 0.08, 0.05)),
                         ("Tablo_Tel", (0.55, 0.55, 0.52))):
            f.write(f"newmtl {name}\nKd {kd[0]:.2f} {kd[1]:.2f} {kd[2]:.2f}\nKs 0.10 0.10 0.10\nNs 20\n\n")
        for name in ("Tablo_Ic", "Tablo_Arka"):
            f.write(f"newmtl {name}\nKd 1.00 1.00 1.00\nKs 0.02 0.02 0.02\nNs 8\nmap_Kd {name}.png\n\n")
    with open(os.path.join(OUT, "Tablo_Parcalar.mtl"), "w", encoding="utf-8", newline="\n") as f:
        f.write("newmtl Parca_Front\nKd 1 1 1\n\nnewmtl Parca_Back\nKd 0.93 0.91 0.88\n\n"
                "newmtl Parca_Edge\nKd 0.80 0.76 0.68\n")
    return inner, outer


# =========================================================================== dokular

def ic_texture(outlines):
    """Pano: koyu, tozlu karton; parçaların yerinde soluk yapıştırıcı izleri ve kurşun kalem çizgileri."""
    rnd = random.Random(7)
    s = TEX
    inner = PHOTO_MM / 2 + GAP
    img = Image.new("RGB", (s, s), (58, 50, 42))
    px = img.load()
    for y in range(s):
        for x in range(0, s, 1):
            if rnd.random() < 0.08:
                v = rnd.randint(-10, 10)
                r, g, b = px[x, y]
                px[x, y] = (r + v, g + v, b + v)
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    d = ImageDraw.Draw(img, "RGBA")

    def to_px(u, v):
        # baskı birimi -> pano dokusu (pano baskıdan 2*GAP büyük)
        k = PHOTO_MM / (2 * inner)
        return ((0.5 + (u - 0.5) * k) * s, (0.5 + (v - 0.5) * k) * s)

    # sararmış yapıştırıcı lekeleri
    for ol in outlines:
        cu = sum(p[0] for p in ol) / len(ol)
        cv = sum(p[1] for p in ol) / len(ol)
        for _ in range(5):
            x, y = to_px(cu + rnd.uniform(-0.1, 0.1), cv + rnd.uniform(-0.1, 0.1))
            r = rnd.uniform(20, 55)
            d.ellipse([x - r, y - r * 0.7, x + r, y + r * 0.7], fill=(120, 100, 60, 40))
    # parçaların kurşun kalem izleri
    for ol in outlines:
        pts = [to_px(u, v) for u, v in ol]
        d.line(pts + [pts[0]], fill=(150, 140, 125, 120), width=3, joint="curve")
    # baskının kenarı
    a, b = to_px(0, 0), to_px(1, 1)
    d.rectangle([a, b], outline=(165, 155, 138, 140), width=3)
    return img.filter(ImageFilter.GaussianBlur(0.6))


def arka_texture():
    """Çerçevenin arkası: kraft kâğıt, kenarlarda bant, ortada keçeli kalemle yazılmış kod."""
    rnd = random.Random(48)
    s = TEX
    img = Image.new("RGB", (s, s), (168, 132, 92))
    d = ImageDraw.Draw(img, "RGBA")
    for _ in range(2500):                       # kâğıt lifleri
        x, y = rnd.uniform(0, s), rnd.uniform(0, s)
        ang = rnd.uniform(0, math.pi)
        ln = rnd.uniform(3, 14)
        c = rnd.choice([(120, 92, 60, 60), (200, 168, 124, 60)])
        d.line([(x, y), (x + math.cos(ang) * ln, y + math.sin(ang) * ln)], fill=c, width=1)
    m = s * MOULD / (PHOTO_MM + 2 * GAP + 2 * MOULD)
    d.rectangle([0, 0, s, s], outline=(70, 44, 26, 255), width=int(m * 0.35))   # pervazın arkası
    tape = (214, 196, 150, 210)
    for side in range(4):                       # kâğıt bant
        w = m * 0.55
        o = m * 0.3
        if side == 0:
            d.rectangle([o, o, s - o, o + w], fill=tape)
        elif side == 1:
            d.rectangle([o, s - o - w, s - o, s - o], fill=tape)
        elif side == 2:
            d.rectangle([o, o, o + w, s - o], fill=tape)
        else:
            d.rectangle([s - o - w, o, s - o, s - o], fill=tape)
    img = img.filter(ImageFilter.GaussianBlur(0.7))
    d = ImageDraw.Draw(img, "RGBA")

    font = None
    for f in ("Inkfree.ttf", "segoepr.ttf", "segoesc.ttf", "comic.ttf"):
        try:
            font = ImageFont.truetype(os.path.join(FONT_DIR, f), int(s * 0.21))
            break
        except OSError:
            continue
    if font is None:
        font = ImageFont.load_default()
    layer = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    bbox = ld.textbbox((0, 0), CODE, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    x, y = (s - tw) / 2 - bbox[0], s * 0.47 - th / 2 - bbox[1]
    for k in range(3):                          # keçeli kalem: hafif kayık birkaç geçiş
        ld.text((x + k * 1.5, y + k * 0.8), CODE, font=font, fill=(24, 20, 22, 235))
    # altını çiz
    ux0, ux1 = s / 2 - tw * 0.55, s / 2 + tw * 0.55
    uy = s * 0.47 + th * 0.75
    ld.line([(ux0, uy), (s / 2, uy + 6), (ux1, uy - 4)], fill=(24, 20, 22, 220), width=9, joint="curve")
    layer = layer.rotate(-4, resample=Image.BICUBIC, center=(s / 2, s / 2))
    layer = layer.filter(ImageFilter.GaussianBlur(0.9))
    img.paste(layer, (0, 0), layer)
    return img


# =========================================================================== main

def main():
    os.makedirs(OUT, exist_ok=True)
    outlines = build_outlines()
    total = 0
    for i, ol in enumerate(outlines):
        name, a = write_piece(i, ol)
        total += a
        print(f"  {name}: {len(ol)} köşe, alan %{a * 100:.1f}")
    print(f"  toplam alan %{total * 100:.2f}")
    inner, outer = write_frame()
    ic_texture(outlines).save(os.path.join(OUT, "Tablo_Ic.png"), optimize=True)
    arka_texture().save(os.path.join(OUT, "Tablo_Arka.png"), optimize=True)
    print(f"  çerçeve: dış {outer * 2:.0f} mm, iç {inner * 2:.0f} mm, derinlik {DEPTH:.0f} mm")
    print(f"  parça yuvası (Unity, çerçeve yerel): (0, 0, {(IC_Z + PIECE_THICK / 2) / 1000:.4f}), dönüş (-90, 180, 0)")
    print("OK ->", OUT)


if __name__ == "__main__":
    main()
