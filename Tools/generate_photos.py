# -*- coding: utf-8 -*-
"""
Kaynak resimlerden (Tools/Kaynak/Fotograflar/) film makinesiyle çekilip banyo edilmiş gibi görünen
basılı fotoğraflar üretir: hafif lens yumuşaklığı ve renk kayması, parlak yerlerde hale, soluk siyahlar,
sıcak ışık / camgöbeği gölge, vinyet, film greni, turuncu LED tarih damgası; ardından beyaz kenarlı,
köşeleri yuvarlatılmış kare baskı + arkası fotoğraf kâğıdı. Her fotoğraf low poly bir kart mesh'i (OBJ)
+ ön/arka dokudur, belgelerle (generate_story_documents.py) aynı düzende.

  python Tools/generate_photos.py              # hepsi
  python Tools/generate_photos.py Foto_Tatil   # yalnız verilen(ler)

Çıktı: Assets/Models/Fotograflar/   (elle düzenleme; ayarı burada değiştirip yeniden çalıştır)
Prefab'lar: Unity'de Hospital Escape > Model > Fotoğraf Prefab'larını Kur (PhotoPrintBuilder.cs).

Kart düz yatar: ön yüz +Y, fotoğrafın üstü +Z, pivot kartın ortasında. Ölçü metre.
Malzemeler: <ad>_Front (parlak), <ad>_Back, <ad>_Edge.
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "Kaynak", "Fotograflar")
OUT = os.path.join(ROOT, "Assets", "Models", "Fotograflar")

# Kare baskı (mm): 90 x 90 kart, her yanda 4 mm beyaz kenar
CARD_MM = 90.0
BORDER_MM = 4.0
CORNER_MM = 2.0          # köşe yuvarlaklığı
THICK_MM = 0.3
TEX = 1024               # ön doku (kartın tamamı)
BACK_TEX = 512

PAPER = (244, 241, 233)  # baskı kenarı
BACK_PAPER = (236, 233, 225)
STAMP = (255, 128, 30)   # tarih damgası (film üstüne pozlanmış turuncu LED)

FONT_DIR = "C:/Windows/Fonts"

# ad: kaynak dosya, tarih damgası ("'yy m d"), ışık sızması (None / "sol" / "sag"), vinyet, sıcaklık, rastgele tohum
PHOTOS = {
    "Foto_Tatil": dict(src="Tatil.webp", date="'19 8 14", leak="sag", vignette=0.38, warm=1.0, seed=11),
    "Foto_Ev": dict(src="Ev.webp", date="'20 1 3", leak=None, vignette=0.45, warm=0.6, seed=23),
    "Foto_Ameliyathane": dict(src="Ameliyathane.webp", date="'21 3 9", leak="sol", vignette=0.40, warm=0.3,
                              seed=37),
}


# =========================================================================== film görünümü

def smoothstep(a):
    return a * a * (3 - 2 * a)


def chroma_shift(img, amount):
    """Lens renk kayması: kırmızı kanal hafif büyük, mavi hafif küçük (kenarlara doğru artar)."""
    w, h = img.size
    r, g, b = img.split()

    def scale(ch, s):
        nw, nh = round(w * s), round(h * s)
        ch = ch.resize((nw, nh), Image.BICUBIC)
        out = Image.new("L", (w, h))
        out.paste(ch, ((w - nw) // 2, (h - nh) // 2))
        if s < 1:   # küçülen kanalın kenar boşluğunu orijinalle doldur
            mask = Image.new("L", (w, h), 255)
            ImageDraw.Draw(mask).rectangle([(w - nw) // 2 + 1, (h - nh) // 2 + 1,
                                            (w + nw) // 2 - 2, (h + nh) // 2 - 2], fill=0)
            out = Image.composite(img.split()[2], out, mask)
        return out

    return Image.merge("RGB", (scale(r, 1 + amount), g, scale(b, 1 - amount)))


def seven_seg(draw, x, y, h, ch, fill):
    """Tarih damgası için 7 parçalı LED rakamı. (x, y) sol üst; döndürür: genişlik."""
    w = h * 0.52
    t = h * 0.13
    if ch == " ":
        return w * 1.15
    if ch == "'":
        draw.polygon([(x + t * 0.4, y), (x + t * 1.3, y), (x + t * 0.7, y + h * 0.3), (x, y + h * 0.3)], fill=fill)
        return t * 2.2
    segs = {
        "0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd",
        "6": "afgedc", "7": "abc", "8": "abcdefg", "9": "abcfgd",
    }[ch]
    sk = h * 0.08   # LED rakamlarındaki hafif italik eğim

    def P(px, py):
        return (x + px + sk * (1 - py / h), y + py)

    def hseg(py):
        return [P(t * 0.6, py), P(t * 1.1, py - t / 2), P(w - t * 1.1, py - t / 2), P(w - t * 0.6, py),
                P(w - t * 1.1, py + t / 2), P(t * 1.1, py + t / 2)]

    def vseg(px, y0, y1):
        return [P(px, y0 + t * 0.6), P(px + t / 2, y0 + t * 1.1), P(px + t / 2, y1 - t * 1.1), P(px, y1 - t * 0.6),
                P(px - t / 2, y1 - t * 1.1), P(px - t / 2, y0 + t * 1.1)]

    m = h / 2
    shapes = {
        "a": hseg(t / 2), "g": hseg(m), "d": hseg(h - t / 2),
        "f": vseg(t / 2, 0, m), "b": vseg(w - t / 2, 0, m),
        "e": vseg(t / 2, m, h), "c": vseg(w - t / 2, m, h),
    }
    for s in segs:
        draw.polygon(shapes[s], fill=fill)
    return w + h * 0.16


def date_stamp(size, text, rnd):
    """Sağ alt köşeye pozlanmış turuncu tarih: keskin rakam + kızıl hale. Toplamalı katman döndürür."""
    w, h = size
    layer = Image.new("L", size, 0)
    d = ImageDraw.Draw(layer)
    ch_h = h * 0.034
    probe = ImageDraw.Draw(Image.new("L", (1, 1)))
    total = sum(seven_seg(probe, 0, 0, ch_h, c, 0) for c in text)
    x = w * 0.93 - total + rnd.uniform(-3, 3)
    y = h * 0.905 + rnd.uniform(-2, 2)
    for c in text:
        x += seven_seg(d, x, y, ch_h, c, 255)
    core = layer.filter(ImageFilter.GaussianBlur(0.8))
    halo = layer.filter(ImageFilter.GaussianBlur(ch_h * 0.25))
    a = np.asarray(core, np.float32) / 255 * 0.95 + np.asarray(halo, np.float32) / 255 * 0.55
    col = np.array(STAMP, np.float32) / 255
    return a[..., None] * col[None, None, :]


def film(img, cfg, rnd):
    w, h = img.size
    img = chroma_shift(img, 0.0025)
    img = img.filter(ImageFilter.GaussianBlur(0.65))
    a = np.asarray(img, np.float32) / 255

    # Parlak yerlerde hale (filmin arka katmanından yansıyan kızıl parıltı)
    lum = a @ np.array([0.299, 0.587, 0.114], np.float32)
    hl = np.clip((lum - 0.72) / 0.28, 0, 1)
    hl_img = Image.fromarray((hl * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(w * 0.012))
    hl = np.asarray(hl_img, np.float32)[..., None] / 255
    a = a + hl * np.array([0.22, 0.09, 0.03], np.float32)

    # Ton: hafif S eğrisi, soluk siyahlar, kırpılmış beyazlar
    a = np.clip(a, 0, 1)
    a = a * 0.62 + smoothstep(a) * 0.38
    a = 0.055 + a * 0.905

    # Renk: gölgeler camgöbeği-yeşile, ışıklar sıcağa
    lum = a @ np.array([0.299, 0.587, 0.114], np.float32)
    sh = ((1 - lum) ** 2)[..., None]
    li = (lum ** 2)[..., None]
    a = a + sh * np.array([-0.015, 0.025, 0.035], np.float32)
    a = a + li * np.array([0.045, 0.018, -0.035], np.float32) * cfg["warm"]

    # Doygunluk biraz düşük
    lum = (a @ np.array([0.299, 0.587, 0.114], np.float32))[..., None]
    a = lum + (a - lum) * 0.86

    # Işık sızması (filmin bir kenarına sızan turuncu-kızıl ışık)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    if cfg["leak"]:
        u = xx / w if cfg["leak"] == "sol" else 1 - xx / w
        cy = rnd.uniform(0.25, 0.6) * h
        g = np.exp(-(u / 0.16) ** 1.6) * (0.55 + 0.45 * np.exp(-((yy - cy) / (h * 0.35)) ** 2))
        leak = g[..., None] * np.array([0.42, 0.16, 0.02], np.float32)
        a = 1 - (1 - a) * (1 - leak)          # ekran karışımı

    # Vinyet
    r = np.sqrt(((xx - w / 2) / (w / 2)) ** 2 + ((yy - h / 2) / (h / 2)) ** 2) / math.sqrt(2)
    a = a * (1 - cfg["vignette"] * r[..., None] ** 2.3)

    # Tarih damgası (film üstüne pozlanır: toplamalı)
    a = a + date_stamp((w, h), cfg["date"], rnd)

    # Film greni: koyu ve orta tonlarda daha belirgin, hafif topaklı
    nrng = np.random.default_rng(cfg["seed"])
    n = nrng.normal(0, 1, (h, w)).astype(np.float32)
    n = np.asarray(Image.fromarray(np.clip(n * 40 + 128, 0, 255).astype(np.uint8))
                   .filter(ImageFilter.GaussianBlur(0.55)), np.float32) / 40 - 3.2
    lum = a @ np.array([0.299, 0.587, 0.114], np.float32)
    amp = 0.030 + 0.030 * (1 - np.clip(lum, 0, 1))
    a = a + (n * amp)[..., None]
    a = a + nrng.normal(0, 0.006, (h, w, 3)).astype(np.float32)   # hafif renk greni

    return Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))


# =========================================================================== baskı

def rounded_mask(size, radius):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, size[0] - 1, size[1] - 1], radius=radius, fill=255)
    return m


def wear(img, rnd, amount=1.0):
    """Terk edilmiş hastanede kalmış baskı: hafif sararma, toz, ince çizikler."""
    w, h = img.size
    img = Image.blend(img, Image.new("RGB", (w, h), (226, 210, 168)), 0.06 * amount)
    over = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(over)
    for _ in range(int(60 * amount)):                      # toz
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        r = rnd.uniform(0.6, 1.8)
        c = rnd.choice([(250, 248, 240), (60, 54, 46)])
        d.ellipse([x - r, y - r, x + r, y + r], fill=c + (rnd.randint(40, 110),))
    for _ in range(int(7 * amount)):                       # parlak yüzeyde ince çizikler
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        ang = rnd.uniform(0, math.pi)
        ln = rnd.uniform(w * 0.05, w * 0.22)
        pts = [(x + math.cos(ang) * ln * t + rnd.uniform(-1, 1), y + math.sin(ang) * ln * t + rnd.uniform(-1, 1))
               for t in np.linspace(0, 1, 6)]
        d.line(pts, fill=(255, 255, 250, rnd.randint(25, 55)), width=1)
    over = over.filter(ImageFilter.GaussianBlur(0.4))
    img.paste(over, (0, 0), over)
    # Kenara yakın hafif kararma (ellenmiş baskı)
    edge = Image.new("L", (64, 64), 0)
    ImageDraw.Draw(edge).rectangle([3, 3, 60, 60], fill=255)
    edge = ImageChops.invert(edge.filter(ImageFilter.GaussianBlur(3))).resize((w, h), Image.BILINEAR)
    edge = edge.point(lambda v: int(v * 0.30 * amount))
    return Image.composite(Image.new("RGB", (w, h), (176, 160, 124)), img, edge)


def front_texture(name, cfg):
    rnd = random.Random(cfg["seed"])
    px = TEX / CARD_MM
    inner = round((CARD_MM - 2 * BORDER_MM) * px)
    off = round(BORDER_MM * px)

    src = Image.open(os.path.join(SRC, cfg["src"])).convert("RGB")
    s = min(src.size)
    src = src.crop(((src.width - s) // 2, (src.height - s) // 2, (src.width + s) // 2, (src.height + s) // 2))
    photo = film(src.resize((inner, inner), Image.LANCZOS), cfg, rnd)

    card = Image.new("RGB", (TEX, TEX), PAPER)
    card.paste(photo, (off, off))
    # Resmin kenarında baskının ince koyu çizgisi (pozlama sınırı)
    ImageDraw.Draw(card).rectangle([off - 1, off - 1, off + inner, off + inner], outline=(214, 208, 196))
    card.paste(photo, (off, off))
    return wear(card, rnd)


def back_texture(name, cfg):
    """Fotoğraf kâğıdının arkası: kırık beyaz, çapraz sıralı soluk baskı yazısı, laboratuvar numarası."""
    rnd = random.Random(cfg["seed"] + 1)
    s = BACK_TEX * 2
    img = Image.new("RGB", (s, s), BACK_PAPER)
    try:
        fnt = ImageFont.truetype(os.path.join(FONT_DIR, "bahnschrift.ttf"), int(s * 0.024))
        small = ImageFont.truetype(os.path.join(FONT_DIR, "cour.ttf"), int(s * 0.026))
    except OSError:
        fnt = small = ImageFont.load_default()
    pattern = Image.new("L", (s * 2, s * 2), 0)
    d = ImageDraw.Draw(pattern)
    line = "  FOTOĞRAF KAĞIDI · PARLAK ·" * 12
    step = s * 0.075
    for i in range(int(2 * s / step) + 1):
        d.text((-(i % 2) * s * 0.12, i * step), line, font=fnt, fill=255)
    pattern = pattern.rotate(30, resample=Image.BICUBIC).crop((s // 2, s // 2, s // 2 + s, s // 2 + s))
    img = Image.composite(Image.new("RGB", (s, s), (196, 192, 184)), img, pattern.point(lambda v: v * 0.55))
    # Laboratuvarın arkaya bastığı negatif / kare numarası
    num = f"N{rnd.randint(1000, 9999)}  {rnd.randint(1, 36):02d}  >>{rnd.randint(1, 9)}"
    ImageDraw.Draw(img).text((s * 0.07, s * 0.89), num, font=small, fill=(150, 104, 96))
    img = img.resize((BACK_TEX, BACK_TEX), Image.LANCZOS)
    return wear(img, rnd, 0.7)


# =========================================================================== mesh

def outline_mm():
    """Köşeleri yuvarlatılmış kare (belge düzlemi, mm, y aşağı), saat yönünün tersi."""
    r, W = CORNER_MM, CARD_MM
    pts = []
    for cx, cy, a0 in ((W - r, W - r, 0), (W - r, r, 270), (r, r, 180), (r, W - r, 90)):
        for k in range(4):
            a = math.radians(a0 - k * 30)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def write_obj(name):
    W = CARD_MM
    c = W / 2
    t = THICK_MM / 2
    pts = outline_mm()

    def P(x, y, z):
        # Önden (+Y) bakan, üstü +Z olan izleyicinin sağı -X'tir (Unity'nin OBJ içe aktarıcısı X'i çevirir).
        return (-(x - c) / 1000, z / 1000, (c - y) / 1000)

    verts, uvs, norms, faces = [], [], [], []

    def face(part, corners, n):
        norms.append(n)
        idx = []
        for pos, uv in corners:
            verts.append(pos)
            uvs.append(uv)
            idx.append((len(verts), len(uvs), len(norms)))
        faces.append((part, idx))

    def winding(corners, want):
        p = [q[0] for q in corners]
        e1 = [p[1][i] - p[0][i] for i in range(3)]
        e2 = [p[2][i] - p[0][i] for i in range(3)]
        n = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
        return corners if sum(n[i] * want[i] for i in range(3)) > 0 else corners[::-1]

    n_pts = len(pts)
    for i in range(1, n_pts - 1):
        tri = [pts[0], pts[i], pts[i + 1]]
        face("Front", winding([(P(x, y, t), (x / W, 1 - y / W)) for x, y in tri], (0, 1, 0)), (0, 1, 0))
        face("Back", winding([(P(x, y, -t), (1 - x / W, 1 - y / W)) for x, y in tri], (0, -1, 0)), (0, -1, 0))
    for i in range(n_pts):
        (ax, ay), (bx, by) = pts[i], pts[(i + 1) % n_pts]
        mx, my = (ax + bx) / 2 - c, (ay + by) / 2 - c
        ln = math.hypot(mx, my) or 1
        want = (-mx / ln, 0, -my / ln)
        quad = [(P(ax, ay, t), (0, 1)), (P(ax, ay, -t), (0, 0)), (P(bx, by, -t), (1, 0)), (P(bx, by, t), (1, 1))]
        face("Edge", winding(quad, want), want)

    with open(os.path.join(OUT, name + ".obj"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {name} - procedurally generated (Tools/generate_photos.py)\n")
        f.write(f"mtllib {name}.mtl\n")
        f.write(f"g {name}\n")
        for v in verts:
            f.write("v %.6f %.6f %.6f\n" % v)
        for uv in uvs:
            f.write("vt %.5f %.5f\n" % uv)
        for n in norms:
            f.write("vn %.5f %.5f %.5f\n" % n)
        for part in ("Front", "Back", "Edge"):
            f.write(f"usemtl {name}_{part}\n")
            for p, idx in faces:
                if p == part:
                    f.write("f " + " ".join("%d/%d/%d" % i for i in idx) + "\n")

    with open(os.path.join(OUT, name + ".mtl"), "w", encoding="utf-8", newline="\n") as f:
        for part, ks in (("Front", 0.35), ("Back", 0.04)):
            f.write(f"newmtl {name}_{part}\nKd 1.00 1.00 1.00\nKa 0.10 0.10 0.10\n"
                    f"Ks {ks:.2f} {ks:.2f} {ks:.2f}\nNs 40\nmap_Kd {name}_{part}.png\n\n")
        r, g, b = (v / 255 for v in BACK_PAPER)
        f.write(f"newmtl {name}_Edge\nKd {r:.2f} {g:.2f} {b:.2f}\nKa 0.10 0.10 0.10\nKs 0.04 0.04 0.04\nNs 8\n")
    return sum(1 for p, _ in faces if p == "Front")


def main():
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[1:]
    unknown = [n for n in only if n not in PHOTOS]
    if unknown:
        raise SystemExit(f"Bilinmeyen fotoğraf: {unknown}; seçenekler: {list(PHOTOS)}")
    for name, cfg in PHOTOS.items():
        if only and name not in only:
            continue
        front_texture(name, cfg).save(os.path.join(OUT, name + "_Front.png"), optimize=True)
        back_texture(name, cfg).save(os.path.join(OUT, name + "_Back.png"), optimize=True)
        tris = write_obj(name)
        print(f"  {name}: {tris} üçgen (ön yüz)")
    print("OK ->", OUT)


if __name__ == "__main__":
    main()
