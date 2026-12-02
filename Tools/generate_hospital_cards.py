# -*- coding: utf-8 -*-
"""
Hastane kartlarını üretir: low poly, köşeleri kırpık (pah kırılmış) kart geometrisi
+ ön/arka yüz dokuları.

  python Tools/generate_hospital_cards.py              # hepsi
  python Tools/generate_hospital_cards.py Card_Terminal # yalnız verilen kart(lar)

Çıktı: Assets/Models/Cards/
  Card_Patient_D07.obj/.mtl   - Hasta kartı (yatay)
  Card_Staff_Reed.obj/.mtl    - Seviye-1 personel kartı, Dr. Jonas Reed (dikey)
  Card_Staff_Lind.obj/.mtl    - Seviye-2 personel kartı, Hana Lind (dikey)
  Card_Staff_Kessler.obj/.mtl - Seviye-3 güvenlik kartı, Mara Kessler (dikey; Scene04 -> Scene08 kapısı)
  Card_Staff_Ashford.obj/.mtl - Sağlık Denetim Kurulu müfettiş kimliği, Dr. Daniel Ashford (Personel No 2704; fotoğrafı kazınmış; Scene08 kilitli çekmece)
  Card_Terminal.obj/.mtl      - SENTINEL iş istasyonu erişim kartı (yatay, çipli; Scene08 bilgisayar kasası)
  *_Front.png / *_Back.png    - dokular

Kart düz yatar: ön yüz +Y, kartın üstü +Z, pivot merkezde. Ölçü metre.
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Models", "Cards")

# ISO ID-1 (85.6 x 54 mm); kalınlık oyunda okunsun diye abartılı.
CARD_LONG = 0.0856
CARD_SHORT = 0.0540
THICK = 0.0016
CHAMFER = 0.0065          # köşe kırpma
PX_PER_MM = 12            # doku çözünürlüğü (çizim 2x yapılıp küçültülür)
SS = 2

FONT_DIR = "C:/Windows/Fonts"


def font(name, size_mm):
    return ImageFont.truetype(os.path.join(FONT_DIR, name), int(size_mm * PX_PER_MM * SS))


F_BOLD = "bahnschrift.ttf"
F_REG = "segoeui.ttf"
F_SEMI = "segoeuib.ttf"
F_MONO = "consolab.ttf"

LEVEL_COLORS = {
    1: (46, 160, 110),    # yeşil
    2: (232, 168, 36),    # amber
    3: (200, 52, 52),     # kırmızı
}
NAVY = (24, 42, 64)
PAPER = (236, 233, 222)
INK = (30, 34, 40)
MUTED = (96, 102, 110)
RED = (186, 40, 44)


# --------------------------------------------------------------------------- geometri

def outline(w, h, c):
    """Köşeleri kırpılmış dikdörtgen; (a, b) kart düzleminde, önden bakınca CCW."""
    x, y = w / 2, h / 2
    return [(x - c, -y), (x, -y + c), (x, y - c), (x - c, y),
            (-x + c, y), (-x, y - c), (-x, -y + c), (-x + c, -y)]


def write_card_obj(name, w, h, edge_rgb):
    pts = outline(w, h, CHAMFER)
    t = THICK / 2
    verts, uvs, norms, faces = [], [], [], []

    def to_obj(a, b, y):
        # Önden (+Y) bakan, üstü +Z olan izleyicinin sağı -X'tir.
        return (-a, y, b)

    def face(mat, corners, normal):
        """corners: [(pos, uv)], normal: OBJ uzayında. Sarım normale göre düzeltilir."""
        p = [c[0] for c in corners]
        e1 = [p[1][i] - p[0][i] for i in range(3)]
        e2 = [p[2][i] - p[0][i] for i in range(3)]
        cr = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
        if sum(cr[i] * normal[i] for i in range(3)) < 0:
            corners = corners[::-1]
        norms.append(normal)
        ni = len(norms)
        idx = []
        for pos, uv in corners:
            verts.append(pos)
            uvs.append(uv)
            idx.append((len(verts), len(uvs), ni))
        faces.append((mat, idx))

    # Ön ve arka yüz: sekizgeni üçgen yelpazesine böl (low poly görünüm).
    for i in range(1, len(pts) - 1):
        tri = [pts[0], pts[i], pts[i + 1]]
        face("Front", [(to_obj(a, b, t), (a / w + 0.5, b / h + 0.5)) for a, b in tri], (0, 1, 0))
        face("Back", [(to_obj(a, b, -t), (0.5 - a / w, b / h + 0.5)) for a, b in tri], (0, -1, 0))

    # Yan yüzler: her kenar ayrı düz yüz.
    for i in range(len(pts)):
        a0, b0 = pts[i]
        a1, b1 = pts[(i + 1) % len(pts)]
        da, db = a1 - a0, b1 - b0
        ln = math.hypot(da, db)
        na, nb = db / ln, -da / ln
        n = to_obj(na, nb, 0)
        face("Edge", [(to_obj(a0, b0, t), (0, 1)), (to_obj(a0, b0, -t), (0, 0)),
                      (to_obj(a1, b1, -t), (1, 0)), (to_obj(a1, b1, t), (1, 1))], n)

    with open(os.path.join(OUT, name + ".obj"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {name} - procedurally generated (Tools/generate_hospital_cards.py)\n")
        f.write(f"mtllib {name}.mtl\n")
        f.write(f"o {name}\n")
        for v in verts:
            f.write("v %.5f %.5f %.5f\n" % v)
        for uv in uvs:
            f.write("vt %.5f %.5f\n" % uv)
        for n in norms:
            f.write("vn %.5f %.5f %.5f\n" % n)
        for part in ("Front", "Back", "Edge"):
            f.write(f"g {part}\nusemtl {name}_{part}\n")
            for mat, idx in faces:
                if mat == part:
                    f.write("f " + " ".join("%d/%d/%d" % i for i in idx) + "\n")

    with open(os.path.join(OUT, name + ".mtl"), "w", encoding="utf-8", newline="\n") as f:
        for part in ("Front", "Back"):
            f.write(f"newmtl {name}_{part}\nKd 1.00 1.00 1.00\nKa 0.10 0.10 0.10\n"
                    f"Ks 0.15 0.15 0.15\nNs 30\nmap_Kd {name}_{part}.png\n\n")
        r, g, b = (c / 255 for c in edge_rgb)
        f.write(f"newmtl {name}_Edge\nKd {r:.2f} {g:.2f} {b:.2f}\nKa 0.10 0.10 0.10\n"
                f"Ks 0.15 0.15 0.15\nNs 30\n")


# --------------------------------------------------------------------------- çizim yardımcıları

class Canvas:
    def __init__(self, w_mm, h_mm, bg):
        self.w_mm, self.h_mm = w_mm, h_mm
        self.img = Image.new("RGB", (int(w_mm * PX_PER_MM * SS), int(h_mm * PX_PER_MM * SS)), bg)
        self.d = ImageDraw.Draw(self.img)

    def p(self, x_mm, y_mm):
        return (x_mm * PX_PER_MM * SS, y_mm * PX_PER_MM * SS)

    def poly(self, pts, fill, outline=None, width=0):
        self.d.polygon([self.p(*q) for q in pts], fill=fill, outline=outline,
                       width=int(width * PX_PER_MM * SS) if width else 0)

    def rect(self, x0, y0, x1, y1, fill=None, outline=None, width=0):
        self.d.rectangle([self.p(x0, y0), self.p(x1, y1)], fill=fill, outline=outline,
                         width=max(1, int(width * PX_PER_MM * SS)) if outline else 0)

    def chamfer_rect(self, x0, y0, x1, y1, c, fill, outline=None, width=0):
        self.poly([(x0 + c, y0), (x1 - c, y0), (x1, y0 + c), (x1, y1 - c),
                   (x1 - c, y1), (x0 + c, y1), (x0, y1 - c), (x0, y0 + c)], fill, outline, width)

    def line(self, pts, fill, width):
        self.d.line([self.p(*q) for q in pts], fill=fill, width=max(1, int(width * PX_PER_MM * SS)))

    def text(self, x, y, s, fnt, fill, anchor="la"):
        self.d.text(self.p(x, y), s, font=fnt, fill=fill, anchor=anchor)

    def text_fit(self, x, y, s, fname, size_mm, max_w_mm, fill, anchor="la"):
        while size_mm > 1.0:
            f = font(fname, size_mm)
            if self.d.textlength(s, font=f) <= max_w_mm * PX_PER_MM * SS:
                break
            size_mm -= 0.1
        self.text(x, y, s, f, fill, anchor)

    def save(self, path, seed):
        img = weather(self.img, seed)
        img = img.resize((int(self.w_mm * PX_PER_MM), int(self.h_mm * PX_PER_MM)), Image.LANCZOS)
        img.save(path, optimize=True)


def weather(img, seed):
    """Terk edilmiş hastane: hafif sararma, kir lekeleri, çizikler."""
    rnd = random.Random(seed)
    w, h = img.size
    grime = Image.new("L", (w // 16, h // 16), 0)
    gd = ImageDraw.Draw(grime)
    for _ in range(8):
        cx, cy = rnd.uniform(0, grime.width), rnd.uniform(0, grime.height)
        r = rnd.uniform(2, 9)
        gd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=rnd.randint(14, 38))
    grime = grime.filter(ImageFilter.GaussianBlur(3)).resize((w, h), Image.BILINEAR)
    dirt = Image.new("RGB", (w, h), (92, 78, 52))
    img = Image.composite(dirt, img, grime)

    d = ImageDraw.Draw(img)
    for _ in range(9):
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        ang = rnd.uniform(0, math.pi)
        ln = rnd.uniform(w * 0.05, w * 0.25)
        c = rnd.choice([(255, 255, 255), (60, 60, 60)])
        d.line([(x, y), (x + math.cos(ang) * ln, y + math.sin(ang) * ln)], fill=c, width=1)

    tint = Image.new("RGB", (w, h), (226, 210, 160))
    return Image.blend(img, tint, 0.07)


def barcode(cv, x, y, w, h, seed, color=INK):
    rnd = random.Random(seed)
    cx = x
    while cx < x + w:
        bw = rnd.choice([0.25, 0.25, 0.5, 0.75])
        if rnd.random() < 0.6:
            cv.rect(cx, y, min(cx + bw, x + w), y + h, fill=color)
        cx += bw + rnd.choice([0.25, 0.5])


def logo(cv, x, y, s, fg, bg):
    """Altıgen içinde artı: Meridian logosu."""
    hexa = [(x + s * math.cos(math.radians(30 + 60 * i)), y + s * math.sin(math.radians(30 + 60 * i)))
            for i in range(6)]
    cv.poly(hexa, fill=fg)
    a, b = s * 0.22, s * 0.62
    cv.poly([(x - a, y - b), (x + a, y - b), (x + a, y - a), (x + b, y - a), (x + b, y + a), (x + a, y + a),
             (x + a, y + b), (x - a, y + b), (x - a, y + a), (x - b, y + a), (x - b, y - a), (x - a, y - a)],
            fill=bg)


def portrait(cv, x0, y0, x1, y1, style):
    """Fotoğraf kutusuna düz renkli üçgenlerden low poly büst."""
    w, h = x1 - x0, y1 - y0
    P = lambda u, v: (x0 + u * w, y0 + v * h)
    cv.poly([P(0, 0), P(1, 0), P(1, 1), P(0, 1)], fill=style["bg"])
    cv.poly([P(0, 0), P(1, 0), P(0, 0.75)], fill=style["bg2"])

    if style.get("silhouette"):
        sk = sk2 = style["sil"]
    else:
        sk, sk2 = style["skin"], style["skin2"]

    hair, hair2 = style.get("hair"), style.get("hair2")
    if hair and style.get("long_hair"):
        cv.poly([P(0.22, 0.30), P(0.50, 0.08), P(0.80, 0.32), P(0.84, 0.86), P(0.16, 0.86)], fill=hair2)

    # omuzlar / önlük
    coat, coat2 = style["coat"], style["coat2"]
    cv.poly([P(0.02, 1.0), P(0.10, 0.80), P(0.38, 0.70), P(0.50, 0.92), P(0.50, 1.0)], fill=coat)
    cv.poly([P(0.98, 1.0), P(0.90, 0.80), P(0.62, 0.70), P(0.50, 0.92), P(0.50, 1.0)], fill=coat2)
    if not style.get("silhouette"):
        cv.poly([P(0.38, 0.70), P(0.50, 0.92), P(0.62, 0.70), P(0.50, 0.76)], fill=style["shirt"])
        cv.poly([P(0.38, 0.70), P(0.44, 0.71), P(0.50, 0.92), P(0.42, 0.86)], fill=coat2)
        cv.poly([P(0.62, 0.70), P(0.56, 0.71), P(0.50, 0.92), P(0.58, 0.86)], fill=coat)
    # boyun
    cv.poly([P(0.42, 0.58), P(0.58, 0.58), P(0.60, 0.72), P(0.50, 0.77), P(0.40, 0.72)], fill=sk2)
    # baş: iki tonlu altıgen
    cv.poly([P(0.50, 0.14), P(0.31, 0.24), P(0.30, 0.46), P(0.38, 0.60), P(0.50, 0.66)], fill=sk)
    cv.poly([P(0.50, 0.14), P(0.69, 0.24), P(0.70, 0.46), P(0.62, 0.60), P(0.50, 0.66)], fill=sk2)
    cv.poly([P(0.30, 0.46), P(0.38, 0.60), P(0.50, 0.66), P(0.44, 0.50)], fill=sk2)

    if style.get("silhouette"):
        cv.text(x0 + w / 2, y0 + h * 0.42, "?", font(F_BOLD, h * 0.32), style["bg"], anchor="mm")
        return

    # saç
    if style.get("long_hair"):
        cv.poly([P(0.28, 0.30), P(0.50, 0.10), P(0.72, 0.30), P(0.62, 0.20), P(0.40, 0.24)], fill=hair)
        cv.poly([P(0.28, 0.28), P(0.31, 0.24), P(0.30, 0.62), P(0.22, 0.70)], fill=hair)
        cv.poly([P(0.72, 0.28), P(0.69, 0.24), P(0.70, 0.62), P(0.78, 0.70)], fill=hair)
    elif hair:
        cv.poly([P(0.29, 0.30), P(0.36, 0.14), P(0.50, 0.09), P(0.66, 0.13), P(0.72, 0.30),
                 P(0.66, 0.22), P(0.50, 0.20), P(0.36, 0.23)], fill=hair)
        cv.poly([P(0.50, 0.09), P(0.66, 0.13), P(0.72, 0.30), P(0.62, 0.19)], fill=hair2)

    # gözler, kaş, ağız (düz çizgiler)
    eye = (40, 36, 34)
    cv.poly([P(0.37, 0.37), P(0.45, 0.36), P(0.45, 0.39), P(0.37, 0.39)], fill=eye)
    cv.poly([P(0.55, 0.36), P(0.63, 0.37), P(0.63, 0.39), P(0.55, 0.39)], fill=eye)
    cv.poly([P(0.47, 0.40), P(0.53, 0.40), P(0.50, 0.50)], fill=sk2)
    cv.line([P(0.44, 0.55), P(0.56, 0.55)], (130, 70, 66), 0.25)
    if style.get("glasses"):
        g = (30, 30, 34)
        cv.chamfer_rect(*P(0.33, 0.34), *P(0.47, 0.42), 0.3, None, g, 0.22)
        cv.chamfer_rect(*P(0.53, 0.34), *P(0.67, 0.42), 0.3, None, g, 0.22)
        cv.line([P(0.47, 0.37), P(0.53, 0.37)], g, 0.22)


# --------------------------------------------------------------------------- kartlar

def staff_card(name, person):
    W, H = CARD_SHORT * 1000, CARD_LONG * 1000
    lvl = LEVEL_COLORS[person["level"]]

    # --- ön
    cv = Canvas(W, H, PAPER)
    cv.poly([(0, 0), (W, 0), (W, 17), (0, 21)], fill=NAVY)                    # başlık bandı
    cv.chamfer_rect(W / 2 - 7, 3.0, W / 2 + 7, 5.6, 1.0, (12, 20, 30))         # askı yuvası
    logo(cv, 9.5, 12.5, 4.0, PAPER, NAVY)
    cv.text(15.5, 9.3, "MERIDIAN", font(F_BOLD, 4.2), PAPER)
    cv.text(15.6, 14.4, "ARAŞTIRMA HASTANESİ", font(F_SEMI, 2.15), (170, 190, 210))

    # fotoğraf
    px0, py0, px1, py1 = 10.5, 24.5, 43.5, 58.5
    cv.chamfer_rect(px0 - 1, py0 - 1, px1 + 1, py1 + 1, 2.5, lvl)
    cv.chamfer_rect(px0, py0, px1, py1, 2.0, (0, 0, 0))
    sub = Canvas(px1 - px0, py1 - py0, (0, 0, 0))
    portrait(sub, 0, 0, px1 - px0, py1 - py0, person["portrait"])
    mask = Image.new("L", sub.img.size, 0)
    mw, mh = sub.img.size
    c = 2.0 * PX_PER_MM * SS
    ImageDraw.Draw(mask).polygon([(c, 0), (mw - c, 0), (mw, c), (mw, mh - c), (mw - c, mh), (c, mh),
                                  (0, mh - c), (0, c)], fill=255)
    cv.img.paste(sub.img, (int(px0 * PX_PER_MM * SS), int(py0 * PX_PER_MM * SS)), mask)

    cv.text_fit(W / 2, 63.0, person["name"], F_BOLD, 4.6, W - 8, INK, anchor="mm")
    cv.text(W / 2, 67.6, person["role"].replace("i", "İ").upper(), font(F_SEMI, 2.5), MUTED, anchor="mm")

    # seviye bandı
    cv.poly([(0, 71.5), (W, 70.0), (W, 78.5), (0, 80.0)], fill=lvl)
    cv.text(4.5, 75.0, f"SEVİYE {person['level']}", font(F_BOLD, 4.0), (255, 255, 255), anchor="lm")
    cv.text(W - 4.5, 75.0, f"DAHİLİ {person['ext']}", font(F_SEMI, 2.6), (255, 255, 255), anchor="rm")
    barcode(cv, 7, 81.2, W - 14, 2.6, seed=person["ext"])
    cv.save(os.path.join(OUT, name + "_Front.png"), seed=person["ext"] * 3)

    # --- arka
    cv = Canvas(W, H, PAPER)
    cv.rect(0, 9, W, 19, fill=(28, 26, 26))                                  # manyetik şerit
    cv.chamfer_rect(W / 2 - 7, 3.0, W / 2 + 7, 5.6, 1.0, (12, 20, 30))
    y = 25
    for line in ["Bu kart Meridian Araştırma", "Hastanesi'nin malıdır.", "",
                 "Kartınızı başkasına vermeyiniz.", "Kaybı halinde derhal Güvenlik",
                 "Birimine bildiriniz (dahili 101)."]:
        cv.text(5, y, line, font(F_REG, 2.4), INK)
        y += 3.6
    cv.rect(5, 50, W - 5, 57, fill=(250, 248, 240), outline=MUTED, width=0.2)
    cv.text(6, 50.6, "İMZA", font(F_SEMI, 1.6), MUTED)
    cv.line([(9, 55.5), (16, 53), (21, 55.8), (27, 52.5), (33, 55.0)], (40, 50, 120), 0.35)
    cv.text(5, 61, "SİCİL", font(F_SEMI, 1.8), MUTED)
    cv.text(5, 63.4, person["sicil"], font(F_MONO, 3.0), INK)
    cv.text(W - 5, 61, "ERİŞİM", font(F_SEMI, 1.8), MUTED, anchor="ra")
    cv.text(W - 5, 63.4, person["access"], font(F_MONO, 3.0), INK, anchor="ra")
    cv.poly([(0, H - 6), (W, H - 8), (W, H), (0, H)], fill=lvl)
    logo(cv, W / 2, 75, 3.2, NAVY, PAPER)
    cv.save(os.path.join(OUT, name + "_Back.png"), seed=person["ext"] * 3 + 1)

    write_card_obj(name, W / 1000, H / 1000, lvl)


def patient_card(name):
    W, H = CARD_LONG * 1000, CARD_SHORT * 1000
    band = (214, 222, 224)

    # --- ön
    cv = Canvas(W, H, (244, 244, 240))
    cv.poly([(0, 0), (W, 0), (W, 11), (0, 13)], fill=RED)
    logo(cv, 7.0, 6.2, 3.4, (255, 255, 255), RED)
    cv.text(12.5, 6.4, "MERIDIAN ARAŞTIRMA HASTANESİ", font(F_BOLD, 2.5), (255, 255, 255), anchor="lm")
    cv.text(W - 4, 6.4, "HASTA KİMLİK KARTI", font(F_SEMI, 1.9), (255, 220, 220), anchor="rm")

    # fotoğraf (yüz yok)
    px0, py0, px1, py1 = 5, 17, 27, 44
    cv.chamfer_rect(px0 - 0.8, py0 - 0.8, px1 + 0.8, py1 + 0.8, 2.0, INK)
    sub = Canvas(px1 - px0, py1 - py0, (0, 0, 0))
    portrait(sub, 0, 0, px1 - px0, py1 - py0, {
        "bg": (190, 196, 198), "bg2": (176, 182, 186), "silhouette": True, "sil": (120, 126, 132),
        "coat": (150, 170, 176), "coat2": (132, 152, 160)})
    cv.img.paste(sub.img, (int(px0 * PX_PER_MM * SS), int(py0 * PX_PER_MM * SS)))
    cv.rect(px0, py1 - 4.2, px1, py1, fill=(30, 30, 30))
    cv.text((px0 + px1) / 2, py1 - 2.1, "VERİ BOZUK", font(F_MONO, 2.0), (230, 70, 70), anchor="mm")

    x = 31
    cv.text(x, 16.0, "DENEK", font(F_SEMI, 2.0), MUTED)
    cv.text(x, 18.2, "D-07", font(F_BOLD, 9.0), INK)
    rows = [("AD SOYAD", "— KAYITSIZ —"), ("BLOK / ODA", "Q-BLOK · 01"),
            ("KABUL", "02.11"), ("PROTOKOL", "LZR-Q3")]
    y = 30
    for i, (k, v) in enumerate(rows):
        cx = x + (i % 2) * 26
        cy = y + (i // 2) * 7.2
        cv.text(cx, cy, k, font(F_SEMI, 1.7), MUTED)
        cv.text(cx, cy + 2.1, v, font(F_MONO, 2.6), INK)

    # karantina damgası
    st = Image.new("RGBA", (int(36 * PX_PER_MM * SS), int(10 * PX_PER_MM * SS)), (0, 0, 0, 0))
    sd = ImageDraw.Draw(st)
    sw, sh = st.size
    sd.rectangle([4, 4, sw - 5, sh - 5], outline=(190, 30, 36, 200), width=int(0.6 * PX_PER_MM * SS))
    sd.text((sw / 2, sh / 2), "KARANTİNA", font=font(F_BOLD, 5.2), fill=(190, 30, 36, 200), anchor="mm")
    st = st.rotate(-14, expand=True, resample=Image.BICUBIC)
    cv.img.paste(st, (int(52 * PX_PER_MM * SS), int(14.5 * PX_PER_MM * SS)), st)

    cv.poly([(0, H - 7.5), (W, H - 9), (W, H), (0, H)], fill=band)
    barcode(cv, 5, H - 6.5, 40, 4.2, seed=7)
    cv.text(W - 5, H - 3.6, "LAZARUS · Q", font(F_MONO, 2.4), MUTED, anchor="rm")
    cv.save(os.path.join(OUT, name + "_Front.png"), seed=707)

    # --- arka
    cv = Canvas(W, H, (244, 244, 240))
    cv.rect(0, 5, W, 14, fill=(28, 26, 26))
    y = 19
    for line in ["Hasta bu kartı her zaman bileğinde veya üzerinde taşımalıdır.",
                 "Q-Blok dışına çıkış yalnızca Seviye-2 personel refakatiyle yapılır.",
                 "Hasta beyanları dosyaya işlenir, yanıtlanmaz.  — Dr. A. Voss"]:
        cv.text(5, y, line, font(F_REG, 2.15), INK)
        y += 3.6
    cv.rect(5, 33, 45, 42, fill=(255, 255, 255), outline=MUTED, width=0.2)
    cv.text(6, 33.6, "SORUMLU HEKİM", font(F_SEMI, 1.6), MUTED)
    cv.text(7, 38.6, "Dr. J. Reed", font(F_REG, 3.0), (40, 50, 120))
    cv.text(W - 5, 33.6, "KAN GRUBU", font(F_SEMI, 1.6), MUTED, anchor="ra")
    cv.text(W - 5, 35.8, "0 Rh-", font(F_BOLD, 5.0), RED, anchor="ra")
    cv.poly([(0, H - 6), (W, H - 7.5), (W, H), (0, H)], fill=RED)
    cv.save(os.path.join(OUT, name + "_Back.png"), seed=708)

    write_card_obj(name, W / 1000, H / 1000, RED)


def chip(cv, x, y, w, h):
    """Altın renkli akıllı kart çipi (kontak alanları)."""
    gold, gold2, line = (214, 176, 92), (190, 150, 70), (120, 92, 40)
    cv.chamfer_rect(x, y, x + w, y + h, 1.2, gold, outline=line, width=0.25)
    cv.rect(x + w * 0.38, y + h * 0.22, x + w * 0.62, y + h * 0.78, fill=gold2, outline=line, width=0.2)
    for f in (0.36, 0.64):
        cv.line([(x, y + h * f), (x + w * 0.38, y + h * f)], line, 0.25)
        cv.line([(x + w * 0.62, y + h * f), (x + w, y + h * f)], line, 0.25)
    cv.line([(x + w / 2, y), (x + w / 2, y + h * 0.22)], line, 0.25)
    cv.line([(x + w / 2, y + h * 0.78), (x + w / 2, y + h)], line, 0.25)


def terminal_card(name):
    """SENTINEL güvenlik iş istasyonunun (GS-08) erişim kartı: kasadaki okuyucuya takılınca bilgisayar açılır."""
    W, H = CARD_LONG * 1000, CARD_SHORT * 1000
    dark, teal, teal2 = (22, 30, 36), (38, 150, 150), (120, 210, 200)

    # --- ön
    cv = Canvas(W, H, dark)
    cv.poly([(0, 0), (W, 0), (W, 10), (0, 12)], fill=teal)
    logo(cv, 6.6, 5.8, 3.2, dark, teal)
    cv.text(11.8, 6.0, "MERIDIAN · GÜVENLİK BİRİMİ", font(F_BOLD, 2.4), dark, anchor="lm")
    cv.text(W - 4, 6.0, "GS-08", font(F_MONO, 2.4), dark, anchor="rm")
    chip(cv, 6, 17, 11, 8.5)
    cv.text(22, 16.2, "SENTINEL", font(F_BOLD, 7.4), (232, 240, 240))
    cv.text(22.4, 25.6, "İŞ İSTASYONU ERİŞİM KARTI", font(F_SEMI, 2.5), teal2)
    # göz motifi: SENTINEL'in "bakan" simgesi
    ex, ey = W - 12, 21
    cv.d.ellipse([cv.p(ex - 6.5, ey - 3.6), cv.p(ex + 6.5, ey + 3.6)], outline=teal2, width=int(0.5 * PX_PER_MM * SS))
    cv.d.ellipse([cv.p(ex - 2.2, ey - 2.2), cv.p(ex + 2.2, ey + 2.2)], fill=teal2)
    rows = [("TERMİNAL", "GS-08 · OPERATÖR"), ("YETKİ", "İZLEME / KAYIT")]
    for i, (k, v) in enumerate(rows):
        cx = 6 + i * 38
        cv.text(cx, 33.5, k, font(F_SEMI, 1.7), (120, 140, 146))
        cv.text(cx, 35.7, v, font(F_MONO, 2.6), (220, 228, 228))
    cv.poly([(0, H - 8), (W, H - 9.5), (W, H), (0, H)], fill=(14, 20, 24))
    cv.poly([(5, H - 4.2), (7.6, H - 5.7), (7.6, H - 2.7)], fill=teal2)       # çip ucu önde takılır
    cv.text(9, H - 4.2, "OKUYUCUYA BU UÇTAN TAKINIZ", font(F_SEMI, 2.0), teal2, anchor="lm")
    barcode(cv, W - 32, H - 6.5, 27, 4.0, seed=808, color=(170, 186, 190))
    cv.save(os.path.join(OUT, name + "_Front.png"), seed=808)

    # --- arka
    cv = Canvas(W, H, (232, 234, 230))
    cv.rect(0, 5, W, 14, fill=(28, 26, 26))
    y = 19
    for line in ["Bu kart yalnızca Güvenlik Odası iş istasyonunda (GS-08) geçerlidir.",
                 "Kart takılı değilken iş istasyonu açılmaz.",
                 "Vardiya sonunda kartı okuyucudan çıkarıp kilitli çekmeceye koyunuz."]:
        cv.text(5, y, line, font(F_REG, 2.15), INK)
        y += 3.6
    cv.rect(5, 33, 45, 42, fill=(255, 255, 255), outline=MUTED, width=0.2)
    cv.text(6, 33.6, "VARDİYA SORUMLUSU", font(F_SEMI, 1.6), MUTED)
    cv.text(7, 38.6, "M. Kessler", font(F_REG, 3.0), (40, 50, 120))
    cv.text(W - 5, 33.6, "SERİ NO", font(F_SEMI, 1.6), MUTED, anchor="ra")
    cv.text(W - 5, 35.8, "SN-0808-317", font(F_MONO, 2.8), INK, anchor="ra")
    cv.poly([(0, H - 6), (W, H - 7.5), (W, H), (0, H)], fill=teal)
    cv.save(os.path.join(OUT, name + "_Back.png"), seed=809)

    write_card_obj(name, W / 1000, H / 1000, teal)


def scratched_portrait(cv, x0, y0, x1, y1, seed):
    """Fotoğraf kazınmış: gövde/arka plan kalır, baş yeri kâğıt lifine kadar kazınmış ve çizik içindedir."""
    rnd = random.Random(seed)
    w, h = x1 - x0, y1 - y0
    P = lambda u, v: (x0 + u * w, y0 + v * h)
    portrait(cv, x0, y0, x1, y1, {"bg": (150, 170, 182), "bg2": (136, 158, 172), "skin": (226, 186, 156),
                                  "skin2": (204, 162, 132), "hair": (70, 52, 40), "hair2": (54, 40, 30),
                                  "coat": (52, 60, 70), "coat2": (40, 46, 56), "shirt": (214, 218, 222)})
    # kazınan alan: düzensiz çokgen, kâğıt lifi rengi
    cx, cy = 0.50, 0.40
    pts = []
    for i in range(18):
        a = 2 * math.pi * i / 18
        r = rnd.uniform(0.30, 0.40)
        pts.append(P(cx + r * 0.95 * math.cos(a), cy + r * 1.15 * math.sin(a)))
    cv.poly(pts, fill=(214, 208, 192))
    # içeride çapraz kazıma çizgileri (aletin izi) ve kalan renk parçacıkları
    for _ in range(70):
        ux, uy = cx + rnd.uniform(-0.34, 0.34), cy + rnd.uniform(-0.42, 0.42)
        ln = rnd.uniform(0.08, 0.30)
        ang = math.radians(rnd.choice([28, 32, 36, 148, 152]) + rnd.uniform(-6, 6))
        col = rnd.choice([(250, 248, 240), (176, 168, 150), (232, 226, 210), (124, 118, 108)])
        cv.line([P(ux, uy), P(ux + ln * math.cos(ang), uy + ln * math.sin(ang))], col, rnd.uniform(0.12, 0.35))
    for _ in range(14):      # kalan ten lekeleri
        ux, uy = cx + rnd.uniform(-0.3, 0.3), cy + rnd.uniform(-0.38, 0.38)
        q = rnd.uniform(0.02, 0.05)
        cv.poly([P(ux, uy), P(ux + q, uy + q * 0.3), P(ux + q * 0.4, uy + q)], fill=(214, 176, 150))
    # kenara taşan birkaç derin çizik
    for _ in range(6):
        ux, uy = rnd.uniform(0.15, 0.85), rnd.uniform(0.05, 0.8)
        ang = math.radians(rnd.uniform(20, 160))
        cv.line([P(ux, uy), P(ux + 0.25 * math.cos(ang), uy + 0.25 * math.sin(ang))], (232, 232, 226), 0.3)


GREEN = (36, 84, 72)


def inspector_card(name, person):
    """Sağlık Denetim Kurulu müfettiş kimliği (Meridian'ın değil): dikey, fotoğrafı kazınmış."""
    W, H = CARD_SHORT * 1000, CARD_LONG * 1000
    cv = Canvas(W, H, (232, 230, 220))
    cv.poly([(0, 0), (W, 0), (W, 17), (0, 17)], fill=GREEN)
    cv.chamfer_rect(W / 2 - 7, 3.0, W / 2 + 7, 5.6, 1.0, (12, 24, 20))
    # amblem: kalkan içinde artı
    sx, sy, ss = 9.8, 11.3, 3.6
    cv.poly([(sx - ss, sy - ss), (sx + ss, sy - ss), (sx + ss, sy + ss * 0.2), (sx, sy + ss * 1.2),
             (sx - ss, sy + ss * 0.2)], fill=(232, 230, 220))
    a, b = ss * 0.2, ss * 0.62
    cv.poly([(sx - a, sy - b), (sx + a, sy - b), (sx + a, sy - a), (sx + b, sy - a), (sx + b, sy + a),
             (sx + a, sy + a), (sx + a, sy + b * 0.9), (sx - a, sy + b * 0.9), (sx - a, sy + a),
             (sx - b, sy + a), (sx - b, sy - a), (sx - a, sy - a)], fill=GREEN)
    cv.text(15.8, 8.8, "SAĞLIK DENETİM", font(F_BOLD, 3.4), (232, 230, 220))
    cv.text(15.8, 13.0, "KURULU", font(F_BOLD, 3.4), (232, 230, 220))

    px0, py0, px1, py1 = 10.5, 21.0, 43.5, 55.0
    cv.chamfer_rect(px0 - 1, py0 - 1, px1 + 1, py1 + 1, 2.5, GREEN)
    sub = Canvas(px1 - px0, py1 - py0, (0, 0, 0))
    scratched_portrait(sub, 0, 0, px1 - px0, py1 - py0, person["ext"])
    mask = Image.new("L", sub.img.size, 0)
    mw, mh = sub.img.size
    c = 2.0 * PX_PER_MM * SS
    ImageDraw.Draw(mask).polygon([(c, 0), (mw - c, 0), (mw, c), (mw, mh - c), (mw - c, mh), (c, mh),
                                  (0, mh - c), (0, c)], fill=255)
    cv.img.paste(sub.img, (int(px0 * PX_PER_MM * SS), int(py0 * PX_PER_MM * SS)), mask)

    cv.text_fit(W / 2, 60.0, person["name"], F_BOLD, 4.6, W - 8, INK, anchor="mm")
    cv.text(W / 2, 64.6, person["role"].replace("i", "İ").upper(), font(F_SEMI, 2.4), MUTED, anchor="mm")
    cv.poly([(0, 68.5), (W, 67.0), (W, 76.5), (0, 78.0)], fill=GREEN)
    cv.text(4.5, 72.6, "PERSONEL NO", font(F_SEMI, 2.4), (214, 226, 220), anchor="lm")
    cv.text(W - 4.5, 72.6, person["no"], font(F_BOLD, 4.4), (255, 255, 255), anchor="rm")
    barcode(cv, 7, 80.4, W - 14, 3.0, seed=person["ext"])
    cv.save(os.path.join(OUT, name + "_Front.png"), seed=person["ext"] * 3)

    cv = Canvas(W, H, (232, 230, 220))
    cv.rect(0, 9, W, 19, fill=(28, 26, 26))
    cv.chamfer_rect(W / 2 - 7, 3.0, W / 2 + 7, 5.6, 1.0, (12, 24, 20))
    y = 25
    for line in ["Bu kimlik Sağlık Denetim", "Kurulu müfettişine aittir.", "",
                 "Sahibine, görev alanındaki", "kurumlara denetim amacıyla", "girme yetkisi verir.", "",
                 "Bulunması halinde Kurul'a", "teslim ediniz."]:
        cv.text(5, y, line, font(F_REG, 2.4), INK)
        y += 3.6
    cv.rect(5, 59, W - 5, 66, fill=(246, 244, 236), outline=MUTED, width=0.2)
    cv.text(6, 59.6, "İMZA", font(F_SEMI, 1.6), MUTED)
    cv.line([(9, 64.5), (14, 61.5), (19, 64.8), (24, 61.0), (31, 64.0), (38, 62.2)], (40, 50, 120), 0.35)
    cv.text(5, 70, "SİCİL", font(F_SEMI, 1.8), MUTED)
    cv.text(5, 72.4, "SDK-" + person["no"], font(F_MONO, 3.0), INK)
    cv.poly([(0, H - 6), (W, H - 8), (W, H), (0, H)], fill=GREEN)
    cv.save(os.path.join(OUT, name + "_Back.png"), seed=person["ext"] * 3 + 1)

    write_card_obj(name, W / 1000, H / 1000, GREEN)


def main():
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])
    want = lambda n: not only or n in only
    if want("Card_Patient_D07"):
        patient_card("Card_Patient_D07")
    if want("Card_Terminal"):
        terminal_card("Card_Terminal")
    if want("Card_Staff_Reed"):
        staff_card("Card_Staff_Reed", {
            "name": "Dr. Jonas Reed", "role": "Muayene Doktoru", "level": 1, "ext": 205,
            "sicil": "MRH-0205", "access": "Q · MUAYENE",
            "portrait": {"bg": (168, 196, 206), "bg2": (154, 184, 196),
                         "skin": (226, 186, 156), "skin2": (204, 162, 132),
                         "hair": (86, 62, 44), "hair2": (66, 46, 32), "glasses": True,
                         "coat": (246, 246, 244), "coat2": (214, 218, 222), "shirt": (90, 120, 160)}})
    if want("Card_Staff_Lind"):
        staff_card("Card_Staff_Lind", {
            "name": "Hana Lind", "role": "Eczacı", "level": 2, "ext": 214,
            "sicil": "MRH-0214", "access": "ECZANE · DEPO",
            "portrait": {"bg": (206, 196, 168), "bg2": (194, 182, 152),
                         "skin": (238, 204, 182), "skin2": (216, 180, 158),
                         "hair": (222, 190, 120), "hair2": (196, 160, 94), "long_hair": True,
                         "coat": (246, 246, 244), "coat2": (214, 218, 222), "shirt": (120, 160, 150)}})
    if want("Card_Staff_Kessler"):
        staff_card("Card_Staff_Kessler", {
            "name": "Mara Kessler", "role": "Güvenlik Vardiya Şefi", "level": 3, "ext": 101,
            "sicil": "MRH-0101", "access": "GÜVENLİK · TÜM KAT",
            "portrait": {"bg": (176, 184, 200), "bg2": (160, 170, 188),
                         "skin": (214, 170, 140), "skin2": (190, 146, 118),
                         "hair": (44, 36, 34), "hair2": (30, 24, 22),
                         "coat": (46, 56, 72), "coat2": (34, 42, 56), "shirt": (196, 200, 206)}})
    if want("Card_Staff_Ashford"):
        inspector_card("Card_Staff_Ashford", {"name": "Dr. Daniel Ashford", "role": "Denetim Müfettişi",
                                              "no": "2704", "ext": 2704})
    print("OK ->", OUT)


if __name__ == "__main__":
    main()
