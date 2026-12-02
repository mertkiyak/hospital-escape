# -*- coding: utf-8 -*-
"""
Resepsiyon duvarındaki "Kat planı" (Hastane Haritası) için low poly çerçeveli harita üretir.

  python Tools/generate_hospital_map.py

Çıktı: Assets/Models/Map/
  HospitalMap.obj/.mtl   - çerçeve (Frame), harita yüzü (Map), arka karton (Back)
  HospitalMap_Map.png    - kat planı dokusu

Harita düz yatar (kartlarla aynı kural): ön yüz +Y, haritanın üstü +Z, pivot merkezde. Ölçü metre.
Oda id = sahne numarası (Scene01..09, haritada yazmaz); bağlantılar sahnelerdeki geçişlerden.
Lazarus laboratuvarı (Scene09) haritada yırtık; TORN_ROOMS boşsa o da çizilir.
  python Tools/generate_hospital_map.py --preview <klasör>   # yalnız dokuyu oraya yazar
"""
import math
import os
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Models", "Map")

# --- ölçüler (metre) ---
MAP_W = 0.420
MAP_H = MAP_W * 790 / 680          # plan 680x790 birim
BORDER = 0.040                     # çerçeve genişliği
CHAMFER = 0.014                    # çerçeve dış köşe kırpması
Y_BACK = -0.006                    # arka karton yüzü
Y_MAP = 0.008                      # harita yüzü (çerçeve içinde çökük)
Y_LOW = 0.016                      # çerçevenin dış kenarı
Y_HIGH = 0.026                     # çerçevenin en yüksek çıtası
LIP = 0.012                        # çıtanın dış kenardan içe doğru düz kısmı

PX_PER_UNIT = 3.0                  # plan biriminin doku pikseli (680 birim -> 2040 px)
SS = 2

FONT_DIR = "C:/Windows/Fonts"
F_BOLD = "bahnschrift.ttf"
F_REG = "segoeui.ttf"
F_SEMI = "segoeuib.ttf"

# --------------------------------------------------------------------------- plan verisi
# Mimari "mavi kopya" kat planı: duvarlar ortak, kapılar duvar boşluğu + kanat yayı.
# Odalar sahnelerle eşleşir (Scene01..09); bağlantılar sahnelerdeki geçişlerden.
# Birim: plan birimi (680 x 790). Her oda: (ad, x0, y0, x1, y1)
ROOMS = {
    # üst kat
    "voss": ("VOSS'UN OFİSİ", 340, 92, 520, 212),
    "st_up": ("", 290, 132, 340, 212),
    # zemin kat
    "q07": ("Q-07 HÜCRESİ", 46, 276, 166, 392),
    "muayene": ("MUAYENE", 166, 276, 290, 392),
    "koridor": ("KORİDOR", 46, 392, 290, 448),
    "resepsiyon": ("RESEPSİYON", 290, 276, 500, 528),
    "guvenlik": ("GÜVENLİK", 500, 276, 634, 402),
    "eczane": ("ECZANE", 500, 402, 634, 528),
    # bodrum
    "st_down": ("", 290, 584, 340, 664),
    "jenerator": ("JENERATÖR", 340, 584, 500, 736),
    "lab": ("LAZARUS LAB", 500, 584, 634, 736),
}
# Kullanılmayan (taralı) alanlar
HATCH = [(46, 448, 290, 528)]
# Kapılar: (duvar ekseni 'h' | 'v', sabit koordinat, başlangıç, bitiş, kanadın açıldığı yön +1/-1)
DOORS = [
    ("h", 392, 92, 118, 1),      # Q-07 -> Koridor
    ("h", 392, 214, 240, 1),     # Muayene -> Koridor
    ("v", 290, 406, 434, 1),     # Koridor -> Resepsiyon
    ("v", 500, 326, 352, 1),     # Resepsiyon -> Güvenlik
    ("v", 500, 452, 478, 1),     # Resepsiyon -> Eczane
    ("v", 340, 158, 186, 1),     # merdiven -> Voss
    ("v", 340, 610, 638, 1),     # merdiven -> Jeneratör
    ("v", 500, 646, 674, 1),     # Jeneratör -> Lazarus (yırtığın altında kalır)
]
# Resepsiyon içindeki merdivenler: (x0, y0, x1, y1, yukarı mı)
STAIRS = [(298, 284, 340, 336, True), (298, 470, 340, 520, False)]
# Kat etiketleri: (ad, y0, y1)
FLOORS = [("ÜST KAT", 70, 230), ("ZEMİN KAT", 254, 548), ("BODRUM", 562, 754)]
TORN = {"lab"}
HERE = (395, 400)   # BURADASINIZ noktası (Resepsiyon, Scene04)

BG = (30, 62, 104)
BG_DARK = (24, 50, 86)
GRID = (44, 80, 126)
ROOM = (38, 74, 120)
WALL = (232, 240, 248)
TEXT = (232, 240, 248)
SOFT = (150, 180, 212)
RED = (226, 76, 64)


def font(name, size):
    return ImageFont.truetype(os.path.join(FONT_DIR, name), int(size * PX_PER_UNIT * SS))


# --------------------------------------------------------------------------- doku

class Canvas:
    def __init__(self, w, h, bg):
        self.w, self.h = w, h
        self.img = Image.new("RGB", (int(w * PX_PER_UNIT * SS), int(h * PX_PER_UNIT * SS)), bg)
        self.d = ImageDraw.Draw(self.img)

    def p(self, x, y):
        return (x * PX_PER_UNIT * SS, y * PX_PER_UNIT * SS)

    def s(self, v):
        return max(1, int(v * PX_PER_UNIT * SS))

    def rect(self, x0, y0, x1, y1, fill=None, outline=None, width=0):
        self.d.rectangle([self.p(x0, y0), self.p(x1, y1)], fill=fill,
                         outline=outline, width=self.s(width) if outline else 0)

    def poly(self, pts, fill, outline=None, width=0):
        self.d.polygon([self.p(*q) for q in pts], fill=fill)
        if outline and width:
            pp = [self.p(*q) for q in pts] + [self.p(*pts[0])]
            self.d.line(pp, fill=outline, width=self.s(width), joint="curve")

    def line(self, pts, fill, width):
        self.d.line([self.p(*q) for q in pts], fill=fill, width=self.s(width))

    def arc(self, cx, cy, r, a0, a1, fill, width):
        self.d.arc([self.p(cx - r, cy - r), self.p(cx + r, cy + r)], a0, a1, fill=fill, width=self.s(width))

    def ellipse(self, cx, cy, r, fill):
        self.d.ellipse([self.p(cx - r, cy - r), self.p(cx + r, cy + r)], fill=fill)

    def text(self, x, y, s, fnt, fill, anchor="la"):
        self.d.text(self.p(x, y), s, font=fnt, fill=fill, anchor=anchor)


def torn_edge(rnd, x0, y0, x1, y1, step=8, amp=4):
    """(x0,y0)->(x1,y1) boyunca tırtıklı kenar noktaları."""
    n = max(2, int(math.hypot(x1 - x0, y1 - y0) / step))
    nx, ny = -(y1 - y0), (x1 - x0)
    ln = math.hypot(nx, ny) or 1
    nx, ny = nx / ln, ny / ln
    pts = []
    for i in range(n + 1):
        t = i / n
        o = rnd.uniform(-amp, amp)
        pts.append((x0 + (x1 - x0) * t + nx * o, y0 + (y1 - y0) * t + ny * o))
    return pts


def draw_map():
    rnd = random.Random(1958)
    W, H = 680, 790
    cv = Canvas(W, H, BG)
    WW = 3.2   # duvar kalınlığı

    # ızgara
    for x in range(0, W + 1, 20):
        cv.line([(x, 0), (x, H)], GRID, 0.5)
    for y in range(0, H + 1, 20):
        cv.line([(0, y), (W, y)], GRID, 0.5)

    # çizim çerçevesi
    cv.rect(12, 12, W - 12, H - 12, outline=WALL, width=1.2)
    cv.rect(16, 16, W - 16, H - 16, outline=SOFT, width=0.6)

    # kat etiketleri (sağda, dikey çizgiyle)
    for label, y0, y1 in FLOORS:
        cv.line([(652, y0), (652, y1)], SOFT, 0.8)
        cv.line([(648, y0), (656, y0)], SOFT, 0.8)
        cv.line([(648, y1), (656, y1)], SOFT, 0.8)
        lab = Image.new("RGBA", (int((y1 - y0) * PX_PER_UNIT * SS), int(16 * PX_PER_UNIT * SS)), (0, 0, 0, 0))
        ImageDraw.Draw(lab).text((lab.width / 2, lab.height / 2), label, font=font(F_BOLD, 9),
                                 fill=SOFT + (255,), anchor="mm")
        lab = lab.rotate(-90, expand=True)
        cv.img.paste(lab, (int(657 * PX_PER_UNIT * SS), int(y0 * PX_PER_UNIT * SS)), lab)

    # oda zeminleri
    for key, (name, x0, y0, x1, y1) in ROOMS.items():
        cv.rect(x0, y0, x1, y1, fill=ROOM)

    # taralı (kullanılmayan) alanlar
    for x0, y0, x1, y1 in HATCH:
        cv.rect(x0, y0, x1, y1, fill=BG_DARK)
        for k in range(-int(y1 - y0), int(x1 - x0), 10):
            a = (x0 + max(k, 0), y0 + max(-k, 0))
            b = (x0 + min(k + (y1 - y0), x1 - x0), y0 + min(x1 - x0 - k, y1 - y0))
            cv.line([a, b], GRID, 0.8)

    # merdiven boşlukları (katlar arası) + Resepsiyon içindeki merdivenler
    def stair(x0, y0, x1, y1, up):
        n = 7
        for i in range(1, n):
            y = y0 + (y1 - y0) * i / n
            cv.line([(x0 + 3, y), (x1 - 3, y)], SOFT, 0.8)
        mx = (x0 + x1) / 2
        ya, yb = (y1 - 5, y0 + 9) if up else (y0 + 5, y1 - 9)
        cv.line([(mx, ya), (mx, yb)], TEXT, 1.0)
        d = -1 if up else 1
        cv.poly([(mx - 3.5, yb), (mx + 3.5, yb), (mx, yb + d * 6)], TEXT)

    for x0, y0, x1, y1, up in STAIRS:
        cv.rect(x0, y0, x1, y1, outline=SOFT, width=0.8)
        stair(x0, y0, x1, y1, up)
    for key, up in (("st_up", False), ("st_down", True)):
        _, x0, y0, x1, y1 = ROOMS[key]
        stair(x0, y0, x1, y1, up)

    # katlar arası merdiven hattı (kesikli)
    def dashed(x, ya, yb):
        y = ya
        while y < yb:
            cv.line([(x, y), (x, min(y + 6, yb))], SOFT, 0.8)
            y += 11
    dashed(319, ROOMS["st_up"][4] + 4, STAIRS[0][1] - 4)
    dashed(319, STAIRS[1][3] + 4, ROOMS["st_down"][2] - 4)

    # duvarlar
    for key, (name, x0, y0, x1, y1) in ROOMS.items():
        cv.rect(x0, y0, x1, y1, outline=WALL, width=WW)

    # kapılar: duvarda boşluk + kanat + açılma yayı
    for axis, c, a, b, sgn in DOORS:
        L = b - a
        if axis == "h":
            cv.rect(a, c - WW, b, c + WW, fill=ROOM)
            cv.line([(a, c - WW / 2), (a, c + WW / 2)], WALL, 1.2)
            cv.line([(b, c - WW / 2), (b, c + WW / 2)], WALL, 1.2)
            cv.line([(a, c), (a, c + sgn * L)], WALL, 1.2)
            cv.arc(a, c, L, 0, 90, SOFT, 0.7) if sgn > 0 else cv.arc(a, c, L, 270, 360, SOFT, 0.7)
        else:
            cv.rect(c - WW, a, c + WW, b, fill=ROOM)
            cv.line([(c - WW / 2, a), (c + WW / 2, a)], WALL, 1.2)
            cv.line([(c - WW / 2, b), (c + WW / 2, b)], WALL, 1.2)
            cv.line([(c, a), (c + sgn * L, a)], WALL, 1.2)
            cv.arc(c, a, L, 0, 90, SOFT, 0.7) if sgn > 0 else cv.arc(c, a, L, 90, 180, SOFT, 0.7)

    # oda adları
    for key, (name, x0, y0, x1, y1) in ROOMS.items():
        if not name or key in TORN:
            continue
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        if key == "resepsiyon":
            cx += 18
        if key == "voss":
            cx += 8
        cv.text(cx, cy, name, font(F_SEMI, 10.5 if len(name) < 12 else 9.5), TEXT, "mm")

    # BURADASINIZ
    hx, hy = HERE
    cv.ellipse(hx, hy + 22, 7.5, RED)
    cv.ellipse(hx, hy + 22, 3, WALL)
    cv.text(hx + 13, hy + 22, "BURADASINIZ", font(F_BOLD, 8.5), RED, "lm")

    # başlık bloğu
    cv.text(30, 34, "MERIDIAN ARAŞTIRMA HASTANESİ", font(F_BOLD, 15), TEXT, "lm")
    cv.text(30, 52, "KAT PLANI", font(F_REG, 9), SOFT, "lm")
    cv.rect(46, 746, 228, 770, outline=SOFT, width=0.8)
    cv.text(54, 758, "PAFTA 1/1  ·  Rev. 1958", font(F_REG, 8.5), SOFT, "lm")

    # yırtık parça: Lazarus laboratuvarı (kâğıt kopmuş, arkadaki duvar görünüyor)
    for key in sorted(TORN):
        _, x0, y0, x1, y1 = ROOMS[key]
        pad = 7
        tx0, ty0, tx1, ty1 = x0 - pad, y0 - pad, x1 + pad, y1 + pad
        pts = torn_edge(rnd, tx0, ty0, tx1, ty0)
        pts += torn_edge(rnd, tx1, ty0, tx1, ty1)[1:]
        pts += torn_edge(rnd, tx1, ty1, tx0, ty1)[1:]
        pts += torn_edge(rnd, tx0, ty1, tx0, ty0)[1:]
        cv.poly(pts, (58, 50, 42), (214, 222, 230), 2.4)

    out = cv.img.resize((int(W * PX_PER_UNIT), int(H * PX_PER_UNIT)), Image.LANCZOS)
    out.save(os.path.join(OUT, "HospitalMap_Map.png"), optimize=True)


# --------------------------------------------------------------------------- geometri

def write_obj(name):
    verts, uvs, norms, faces = [], [], [], []

    def to_obj(a, b, y):
        # kartlardaki kural: ön +Y, üst +Z, izleyicinin sağı -X
        return (-a, y, b)

    def face(mat, corners, normal_hint=None):
        """corners: [(a, b, y, uv)] ön yüzden bakınca CCW verilir; normal hesaplanır."""
        p = [to_obj(a, b, y) for a, b, y, _ in corners]
        e1 = [p[1][i] - p[0][i] for i in range(3)]
        e2 = [p[2][i] - p[0][i] for i in range(3)]
        cr = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
        n = normal_hint
        if n is not None and sum(cr[i] * n[i] for i in range(3)) < 0:
            corners = corners[::-1]
            p = p[::-1]
            cr = tuple(-c for c in cr)
        ln = math.sqrt(sum(c * c for c in cr)) or 1
        nrm = tuple(c / ln for c in cr)
        norms.append(nrm)
        ni = len(norms)
        idx = []
        for (a, b, y, uv), pos in zip(corners, p):
            verts.append(pos)
            uvs.append(uv)
            idx.append((len(verts), len(uvs), ni))
        faces.append((mat, idx))

    ow, oh = MAP_W / 2 + BORDER, MAP_H / 2 + BORDER          # dış yarı ölçüler
    mw, mh = MAP_W / 2 + BORDER - LIP, MAP_H / 2 + BORDER - LIP   # çıta iç kenarı (en yüksek)
    iw, ih = MAP_W / 2, MAP_H / 2                            # harita yüzü
    c = CHAMFER
    octa = [(ow - c, -oh), (ow, -oh + c), (ow, oh - c), (ow - c, oh),
            (-ow + c, oh), (-ow, oh - c), (-ow, -oh + c), (-ow + c, -oh)]
    mid = [(mw, -mh), (mw, mh), (-mw, mh), (-mw, -mh)]
    inn = [(iw, -ih), (iw, ih), (-iw, ih), (-iw, -ih)]
    up = (0, 1, 0)

    # 1) çerçeve dış halka: sekizgen (Y_LOW) -> orta dikdörtgen (Y_HIGH)
    o = octa
    ring = [
        ("tri", [o[0], o[1], mid[0]]),
        ("quad", [o[1], o[2], mid[1], mid[0]]),
        ("tri", [o[2], o[3], mid[1]]),
        ("quad", [o[3], o[4], mid[2], mid[1]]),
        ("tri", [o[4], o[5], mid[2]]),
        ("quad", [o[5], o[6], mid[3], mid[2]]),
        ("tri", [o[6], o[7], mid[3]]),
        ("quad", [o[7], o[0], mid[0], mid[3]]),
    ]
    for kind, pts in ring:
        cs = []
        for a, b in pts:
            y = Y_LOW if (a, b) in octa else Y_HIGH
            cs.append((a, b, y, (0.5, 0.5)))
        face("Frame", cs, up)

    # 2) iç eğim: orta dikdörtgen (Y_HIGH) -> harita yüzü (Y_MAP)
    for i in range(4):
        j = (i + 1) % 4
        cs = [(mid[i][0], mid[i][1], Y_HIGH, (0.5, 0.5)), (mid[j][0], mid[j][1], Y_HIGH, (0.5, 0.5)),
              (inn[j][0], inn[j][1], Y_MAP, (0.5, 0.5)), (inn[i][0], inn[i][1], Y_MAP, (0.5, 0.5))]
        # yüzün normali içeri-yukarı bakmalı
        mx = (inn[i][0] + inn[j][0]) / 2
        my = (inn[i][1] + inn[j][1]) / 2
        n = (mx, 0.7, -my)   # OBJ uzayı: x = -a; normal içeri ve yukarı
        face("Frame", cs, n)

    # 3) dış yan yüzler (Y_BACK .. Y_LOW)
    for i in range(8):
        a0, b0 = octa[i]
        a1, b1 = octa[(i + 1) % 8]
        da, db = a1 - a0, b1 - b0
        ln = math.hypot(da, db)
        n = (-(db / ln), 0, -(da / ln))  # (a,b) dışa bakan normal (db,-da) -> OBJ (x=-a)
        cs = [(a0, b0, Y_LOW, (0, 1)), (a0, b0, Y_BACK, (0, 0)),
              (a1, b1, Y_BACK, (1, 0)), (a1, b1, Y_LOW, (1, 1))]
        face("Frame", cs, n)

    # 4) harita yüzü
    cs = [(iw, -ih, Y_MAP, (1.0, 0.0)), (iw, ih, Y_MAP, (1.0, 1.0)),
          (-iw, ih, Y_MAP, (0.0, 1.0)), (-iw, -ih, Y_MAP, (0.0, 0.0))]
    face("Map", cs, up)

    # 5) arka karton (Y_BACK, -Y'ye bakar) - sekizgen yelpaze
    for i in range(1, 7):
        tri = [octa[0], octa[i], octa[i + 1]]
        face("Back", [(a, b, Y_BACK, (0.5 - a / (2 * ow), b / (2 * oh) + 0.5)) for a, b in tri], (0, -1, 0))

    with open(os.path.join(OUT, name + ".obj"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {name} - procedurally generated (Tools/generate_hospital_map.py)\n")
        f.write(f"mtllib {name}.mtl\no {name}\n")
        for v in verts:
            f.write("v %.5f %.5f %.5f\n" % v)
        for uv in uvs:
            f.write("vt %.5f %.5f\n" % uv)
        for n in norms:
            f.write("vn %.5f %.5f %.5f\n" % n)
        for part in ("Frame", "Map", "Back"):
            f.write(f"g {part}\nusemtl {name}_{part}\n")
            for mat, idx in faces:
                if mat == part:
                    f.write("f " + " ".join("%d/%d/%d" % i for i in idx) + "\n")

    with open(os.path.join(OUT, name + ".mtl"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"newmtl {name}_Map\nKd 1.00 1.00 1.00\nKa 0.10 0.10 0.10\nKs 0.05 0.05 0.05\nNs 20\n"
                f"map_Kd {name}_Map.png\n\n")
        f.write(f"newmtl {name}_Frame\nKd 0.23 0.17 0.12\nKa 0.10 0.10 0.10\nKs 0.10 0.10 0.10\nNs 25\n\n")
        f.write(f"newmtl {name}_Back\nKd 0.36 0.30 0.22\nKa 0.10 0.10 0.10\nKs 0.00 0.00 0.00\nNs 10\n")

    return len(verts), len(faces)


def main():
    global OUT
    import sys
    if "--preview" in sys.argv:
        OUT = sys.argv[sys.argv.index("--preview") + 1]
        os.makedirs(OUT, exist_ok=True)
        draw_map()
        print("Önizleme ->", os.path.join(OUT, "HospitalMap_Map.png"))
        return
    os.makedirs(OUT, exist_ok=True)
    draw_map()
    nv, nf = write_obj("HospitalMap")
    print("OK ->", OUT, f"({nf} yüz)")


if __name__ == "__main__":
    main()
