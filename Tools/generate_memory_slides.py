# -*- coding: utf-8 -*-
"""
Lazarus cihazının monitöründe (Scene09, Ekran_Dalga) dönen hafıza sahnesinin kareleri.
Sıra Docs/Hikaye.md Scene09 #5: Kurul'un görevlendirmesi, Kessler'le gece koridorları, fener, 9 Mart'taki
fotoğraf, yakalanma, "D-07" yazılan bileklik, 14 Mart gecesi koltuk, Mira'nın gülümsemesi, 03:17'deki beyaz
parlama; son kare Kessler'in sesi: "Daniel. Adın Daniel. Unutma."

Her karenin resmi Tools/Kaynak/Anilar/Ani_NN.(png|jpg|jpeg|webp) varsa oradan alınır (yazısız, yatay; ortadan
1024x670 oranına kırpılır; promptlar Docs/AniKareleri_Promptlar.md'de), yoksa aşağıdaki slide_N ile düz renkli
low poly yer tutucu çizilir. Üstüne hafıza görünümü (gren, vinyet, hale) ve altta birinci ağızdan alt yazı eklenir
(üst köşelerde yazı yok; SLIDES'taki date yalnız bilgi amaçlı).
Tarama çizgileri, titreme ve parazit kare dokusunda değil, ekran shader'ında (HospitalEscape/AniEkrani).

  python Tools/generate_memory_slides.py           # hepsi
  python Tools/generate_memory_slides.py 4 9       # yalnız verilen numaralar

Çıktı: Assets/Textures/Anilar/Ani_01..10.png (1024 x 670, ekranın 0.52 x 0.34 oranı). Elle düzenleme;
metinler aşağıdaki SLIDES'ta. Kare sayısı değişirse sahnedeki MemorySlideshow.slides listesini de güncelle.
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Textures", "Anilar")
SRC = os.path.join(ROOT, "Tools", "Kaynak", "Anilar")
SRC_EXT = (".png", ".jpg", ".jpeg", ".webp")
FONT_DIR = "C:/Windows/Fonts"

W, H = 2048, 1340          # çizim boyutu (2x), çıktı yarısı
OUT_SIZE = (1024, 670)
CAPTION_H = 230            # alt yazı şeridi

# Hafıza paleti: soğuk lacivert gölgeler, camgöbeği ışıklar; sıcak tek vurgu (fener, lamba), kırmızı (damga)
INK = (6, 14, 22)
NAVY = (14, 30, 44)
DEEP = (22, 46, 62)
TEAL = (40, 86, 98)
SEA = (70, 128, 134)
MIST = (150, 196, 196)
PALE = (214, 238, 232)
WARM = (255, 214, 140)
AMBER = (232, 160, 70)
RED = (214, 58, 52)
SKIN = (176, 160, 146)
SKIN_D = (120, 108, 100)
WHITE = (246, 250, 248)

HUD = (150, 230, 214)

SLIDES = [
    dict(date="EKİM 2020",
         caption="Kurul beni Meridian'a gönderdi. “Rutin bir denetim,” dediler."),
    dict(date="ŞUBAT 2021 · GECE",
         caption="Kessler kameraları kör ediyordu. Her gece biraz daha aşağı indik."),
    dict(date="OPERASYON FENER",
         caption="Karanlıkta tek ışık bizimkiydi. Feneri hiç söndürmedim."),
    dict(date="09.03.2021",
         caption="9 Mart. İlk kanıt: koltuğun fotoğrafı. Arkasına yazdım: kanıt #1."),
    dict(date="GECE",
         caption="Voss biliyordu. Kartım iptal edildi, fenerim yere düştü."),
    dict(date="Q-BLOK",
         caption="Bileğime bir isim yazdılar: D-07. Dosyasız yeni bir hasta."),
    dict(date="14.03.2021 · 02:58",
         caption="14 Mart gecesi. Kayışlar sıkıldı, halka uğuldamaya başladı."),
    dict(date="14.03.2021 · 03:05",
         caption="Camın ardında Mira gülümsedi. İlk kez."),
    dict(date="14.03.2021 · 03:17",
         caption="03:17. Bütün saatler durdu. Bembeyaz bir parlama…"),
    dict(date="SES KAYDI · M. KESSLER", caption=""),
]


def font(name, size):
    return ImageFont.truetype(os.path.join(FONT_DIR, name), int(size))


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def vgrad(img, box, top, bottom):
    """Dikey renk geçişi (kutu içinde)."""
    x0, y0, x1, y1 = box
    d = ImageDraw.Draw(img)
    for y in range(int(y0), int(y1)):
        d.line([(x0, y), (x1, y)], fill=mix(top, bottom, (y - y0) / max(1, y1 - y0 - 1)))


def glow(img, draw_fn, radius, strength=1.0, color=None):
    """draw_fn(ImageDraw) ile çizilen şekli bulanıklaştırıp ışık gibi ekler (additive)."""
    layer = Image.new("RGB", img.size, (0, 0, 0))
    draw_fn(ImageDraw.Draw(layer))
    layer = layer.filter(ImageFilter.GaussianBlur(radius))
    a = np.asarray(img).astype(np.float32)
    b = np.asarray(layer).astype(np.float32) * strength
    img.paste(Image.fromarray(np.clip(a + b, 0, 255).astype(np.uint8)))


def blend_layer(img, draw_fn, alpha, blur=0):
    """draw_fn ile çizilen RGBA katmanı alfa ile üstüne bindirir."""
    layer = Image.new("RGBA", img.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(layer))
    if blur:
        layer = layer.filter(ImageFilter.GaussianBlur(blur))
    if alpha < 1:
        r, g, b, a = layer.split()
        a = a.point(lambda v: int(v * alpha))
        layer = Image.merge("RGBA", (r, g, b, a))
    base = img.convert("RGBA")
    base.alpha_composite(layer)
    img.paste(base.convert("RGB"))


def person(d, x, y, h, color, cap=False, coat=False, arm=None):
    """Arkadan/önden siluet: (x, y) ayak ortası, h boy (piksel)."""
    head = h * 0.13
    sh = h * 0.24     # omuz yarı genişliği
    hip = h * 0.17
    neck_y = y - h + head * 2.0
    d.ellipse([x - head * 0.8, y - h, x + head * 0.8, y - h + head * 2.0], fill=color)
    if cap:
        d.polygon([(x - head * 0.95, y - h + head * 0.75), (x + head * 0.95, y - h + head * 0.75),
                   (x + head * 0.8, y - h - head * 0.15), (x - head * 0.8, y - h - head * 0.15)], fill=color)
        d.polygon([(x - head * 0.4, y - h + head * 0.75), (x + head * 1.4, y - h + head * 0.75),
                   (x + head * 1.3, y - h + head * 0.95), (x - head * 0.4, y - h + head * 0.95)], fill=color)
    waist = y - h * 0.47
    if coat:
        d.polygon([(x - sh, neck_y + head * 0.4), (x + sh, neck_y + head * 0.4), (x + sh * 1.25, y - h * 0.08),
                   (x - sh * 1.25, y - h * 0.08)], fill=color)
    else:
        d.polygon([(x - sh, neck_y + head * 0.4), (x + sh, neck_y + head * 0.4), (x + hip, waist),
                   (x - hip, waist)], fill=color)
    # bacaklar
    d.polygon([(x - hip, waist), (x - 4, waist), (x - h * 0.03, y), (x - hip * 0.95, y)], fill=color)
    d.polygon([(x + 4, waist), (x + hip, waist), (x + hip * 0.95, y), (x + h * 0.03, y)], fill=color)
    # kollar
    if arm == "forward":
        d.polygon([(x + sh * 0.7, neck_y + head * 0.5), (x + sh * 1.05, neck_y + head * 0.6),
                   (x + sh * 1.6, neck_y + h * 0.27), (x + sh * 1.3, neck_y + h * 0.3)], fill=color)
    else:
        for s in (-1, 1):
            d.polygon([(x + s * sh * 0.75, neck_y + head * 0.5), (x + s * sh * 1.05, neck_y + head * 0.6),
                       (x + s * sh * 1.05, waist + h * 0.06), (x + s * sh * 0.8, waist + h * 0.05)], fill=color)
    return neck_y


def lazarus_chair(d, cx, cy, s, body, dark, ring=None):
    """Yandan Lazarus koltuğu + dik rezonans halkası. (cx, cy) kürsü üst ortası, s ölçek."""
    # kürsü
    d.polygon([(cx - 380 * s, cy), (cx + 380 * s, cy), (cx + 420 * s, cy + 60 * s), (cx - 420 * s, cy + 60 * s)],
              fill=dark)
    # ayak + koltuk (50° yatık)
    d.polygon([(cx - 40 * s, cy), (cx + 40 * s, cy), (cx + 30 * s, cy - 150 * s), (cx - 30 * s, cy - 150 * s)],
              fill=dark)
    d.polygon([(cx - 330 * s, cy - 120 * s), (cx + 120 * s, cy - 150 * s), (cx + 130 * s, cy - 205 * s),
               (cx - 320 * s, cy - 180 * s)], fill=body)                       # oturak + bacaklık
    d.polygon([(cx + 120 * s, cy - 150 * s), (cx + 330 * s, cy - 410 * s), (cx + 380 * s, cy - 370 * s),
               (cx + 175 * s, cy - 120 * s)], fill=body)                       # sırtlık
    d.polygon([(cx - 330 * s, cy - 120 * s), (cx - 360 * s, cy - 40 * s), (cx - 320 * s, cy - 40 * s),
               (cx - 290 * s, cy - 118 * s)], fill=body)                       # ayak dayama
    for t in (0.25, 0.55):                                                     # kayışlar
        x = cx - 330 * s + t * 450 * s
        d.rectangle([x - 12 * s, cy - 210 * s, x + 12 * s, cy - 118 * s], fill=dark)
    # halka (yandan bakınca dar elips) baş ucunda
    hx, hy = cx + 380 * s, cy - 430 * s
    if ring:
        d.ellipse([hx - 90 * s, hy - 320 * s, hx + 90 * s, hy + 320 * s], outline=ring, width=int(34 * s))
        d.rectangle([hx - 22 * s, hy + 300 * s, hx + 22 * s, cy], fill=dark)
    # kask
    d.chord([hx - 70 * s, hy - 120 * s, hx + 70 * s, hy + 20 * s], 180, 360, fill=dark)
    d.line([(hx, hy - 120 * s), (hx, hy - 330 * s)], fill=dark, width=int(10 * s))


def symbols(d, x, y, size, color, width, mirrored=True):
    """Mira'nın dört şekli (Göz · Spiral · Üçgen · Dalga), duvarda ayna gibi sağdan sola."""
    order = ["goz", "spiral", "ucgen", "dalga"]
    if mirrored:
        order = order[::-1]
    for i, k in enumerate(order):
        cx = x + i * size * 1.5
        r = size / 2
        if k == "goz":
            d.arc([cx - r, y - r * 0.9, cx + r, y + r * 0.9], 200, 340, fill=color, width=width)
            d.arc([cx - r, y - r * 0.9, cx + r, y + r * 0.9], 20, 160, fill=color, width=width)
            d.ellipse([cx - r * 0.25, y - r * 0.25, cx + r * 0.25, y + r * 0.25], fill=color)
        elif k == "spiral":
            pts = []
            for j in range(80):
                a = j * 0.22 * (-1 if mirrored else 1)
                rr = r * j / 80
                pts.append((cx + rr * math.cos(a), y + rr * math.sin(a)))
            d.line(pts, fill=color, width=width)
        elif k == "ucgen":
            d.polygon([(cx, y - r), (cx + r, y + r * 0.8), (cx - r, y + r * 0.8)], outline=color, width=width)
        else:
            pts = [(cx - r + 2 * r * j / 40, y + r * 0.4 * math.sin(j / 40 * math.tau * 1.5)) for j in range(41)]
            d.line(pts, fill=color, width=width)


# =========================================================================== kareler

def slide_1(img):
    """Kurul'un görevlendirmesi: masada resmi yazı, lamba ışığı."""
    vgrad(img, (0, 0, W, 560), (12, 26, 38), (26, 50, 62))
    d = ImageDraw.Draw(img)
    d.polygon([(0, 560), (W, 560), (W, H), (0, H)], fill=(34, 44, 48))           # masa
    d.polygon([(0, 540), (W, 540), (W, 572), (0, 572)], fill=(48, 60, 64))
    # lamba (sol üst) ve ışık havuzu
    d.polygon([(250, 0), (300, 0), (330, 300), (220, 300)], fill=INK)
    d.polygon([(130, 300), (430, 300), (380, 210), (180, 210)], fill=DEEP)
    glow(img, lambda g: g.ellipse([300, 640, 1700, 1300], fill=(120, 96, 52)), 160)
    glow(img, lambda g: g.polygon([(150, 300), (410, 300), (1500, 1340), (-300, 1340)], fill=(60, 50, 30)), 60)
    d = ImageDraw.Draw(img)
    # dosya (alttaki) ve yazı
    d.polygon([(600, 520), (1460, 470), (1510, 1080), (640, 1120)], fill=(58, 86, 92))
    paper = Image.new("RGB", (820, 1060), (226, 232, 224))
    p = ImageDraw.Draw(paper)
    p.text((60, 60), "SAĞLIK DENETİM KURULU", font=font("georgiab.ttf", 46), fill=(28, 40, 48))
    p.line([(60, 130), (760, 130)], fill=(28, 40, 48), width=4)
    p.text((60, 160), "GÖREVLENDİRME YAZISI", font=font("consolab.ttf", 34), fill=(28, 40, 48))
    small = font("consola.ttf", 28)
    p.text((60, 240), "Kurum   : Meridian Araştırma Hastanesi", font=small, fill=(40, 52, 58))
    p.text((60, 284), "Görevli : Dr. D. Ashford  (No 2704)", font=small, fill=(40, 52, 58))
    p.text((60, 328), "Konu    : Rutin denetim", font=small, fill=(40, 52, 58))
    rnd = random.Random(4)
    for i in range(9):
        y = 420 + i * 50
        p.rectangle([60, y, 60 + rnd.randint(480, 700), y + 14], fill=(150, 160, 160))
    p.ellipse([480, 840, 720, 1000], outline=RED, width=10)
    p.text((524, 896), "KURUL", font=font("consolab.ttf", 44), fill=RED)
    p.line([(80, 950), (160, 900), (220, 960), (300, 890), (380, 940)], fill=(30, 40, 60), width=6)
    paper = paper.resize((656, 848), Image.LANCZOS)
    paper = paper.rotate(-4, expand=True, fillcolor=(0, 0, 0))
    mask = Image.new("L", (656, 848), 255).rotate(-4, expand=True, fillcolor=0)
    img.paste(paper, (700, 150), mask)
    d = ImageDraw.Draw(img)
    # kalem
    d.polygon([(1460, 960), (1800, 700), (1825, 725), (1485, 985)], fill=INK)
    d.polygon([(1460, 960), (1485, 985), (1440, 995)], fill=AMBER)


def corridor(img, vp, near, far, wall, floor, ceil, lit=(1, 3)):
    """Tek kaçış noktalı koridor. near/far: (x0, y0, x1, y1) yakın ve uzak kesitler."""
    d = ImageDraw.Draw(img)
    nx0, ny0, nx1, ny1 = near
    fx0, fy0, fx1, fy1 = far
    d.polygon([(nx0, ny1), (nx1, ny1), (fx1, fy1), (fx0, fy1)], fill=floor)
    d.polygon([(nx0, ny0), (nx1, ny0), (fx1, fy0), (fx0, fy0)], fill=ceil)
    d.polygon([(nx0, ny0), (fx0, fy0), (fx0, fy1), (nx0, ny1)], fill=wall)
    d.polygon([(nx1, ny0), (fx1, fy0), (fx1, fy1), (nx1, ny1)], fill=mix(wall, INK, 0.25))
    d.rectangle([fx0, fy0, fx1, fy1], fill=INK)

    def at(t, a, b):
        return a + (b - a) * t

    # tavan lambaları ve kapılar
    for i in range(6):
        t0 = 1 - (0.62 ** (i + 0.3))
        t1 = 1 - (0.62 ** (i + 0.55))
        y0 = at(t0, ny0, fy0)
        y1 = at(t1, ny0, fy0)
        xa0, xb0 = at(t0, nx0, fx0) + (at(t0, nx1, fx1) - at(t0, nx0, fx0)) * 0.42, \
            at(t0, nx0, fx0) + (at(t0, nx1, fx1) - at(t0, nx0, fx0)) * 0.58
        xa1, xb1 = at(t1, nx0, fx0) + (at(t1, nx1, fx1) - at(t1, nx0, fx0)) * 0.44, \
            at(t1, nx0, fx0) + (at(t1, nx1, fx1) - at(t1, nx0, fx0)) * 0.56
        on = i in lit
        d.polygon([(xa0, y0), (xb0, y0), (xb1, y1), (xa1, y1)], fill=MIST if on else DEEP)
        if on:
            glow(img, lambda g, a=(xa0, y0, xb0, y1): g.ellipse([a[0] - 120, a[1] - 20, a[2] + 120, a[3] + 140],
                                                                 fill=(40, 70, 72)), 70)
            d = ImageDraw.Draw(img)
        # kapı: sol ve sağ duvarda
        for side in (0, 1):
            dt0 = 1 - (0.62 ** (i + 0.15))
            dt1 = 1 - (0.62 ** (i + 0.45))
            xs0 = at(dt0, nx0, fx0) if side == 0 else at(dt0, nx1, fx1)
            xs1 = at(dt1, nx0, fx0) if side == 0 else at(dt1, nx1, fx1)
            top0, bot0 = at(dt0, ny0, fy0), at(dt0, ny1, fy1)
            top1, bot1 = at(dt1, ny0, fy0), at(dt1, ny1, fy1)
            h0, h1 = bot0 - top0, bot1 - top1
            d.polygon([(xs0, bot0), (xs0, bot0 - h0 * 0.78), (xs1, bot1 - h1 * 0.78), (xs1, bot1)],
                      fill=mix(wall, INK, 0.45))
    return d


def slide_2(img):
    """Kessler'le gece koridorları: iki siluet, yarısı sönük tavan lambaları, kör kamera."""
    img.paste(INK, (0, 0, W, H))
    d = corridor(img, (1024, 560), (-200, -200, 2248, 1560), (900, 470, 1150, 690), TEAL, DEEP, NAVY, lit=(1, 4))
    # fener ışığı ileriye
    glow(img, lambda g: g.polygon([(1080, 760), (980, 690), (1140, 640)], fill=(150, 120, 60)), 30)
    glow(img, lambda g: g.ellipse([940, 600, 1160, 700], fill=(110, 90, 50)), 40)
    d = ImageDraw.Draw(img)
    person(d, 1150, 1090, 470, INK, arm="forward")          # Ashford, fener önde
    person(d, 860, 1110, 500, INK, cap=True)                # Kessler, kasketli
    d.ellipse([1240, 880, 1270, 900], fill=WARM)            # fenerin ucu
    # tavanda kör kamera (LED söndürülmüş)
    d.polygon([(1460, 220), (1600, 250), (1590, 310), (1460, 290)], fill=INK)
    d.line([(1520, 220), (1520, 140)], fill=INK, width=14)
    d.ellipse([1472, 250, 1496, 274], fill=(40, 40, 40))
    d.line([(1430, 200), (1630, 340)], fill=RED, width=8)
    d.line([(1630, 200), (1430, 340)], fill=RED, width=8)


def slide_3(img):
    """Fener: karanlık bodrum, ışık konisinde Q-BLOK tabelası ve borular; önde 'D.A.' kazınmış fener."""
    img.paste(INK, (0, 0, W, H))
    d = ImageDraw.Draw(img)
    # karanlıkta belli belirsiz duvar ve borular
    d.rectangle([0, 0, W, H], fill=(8, 18, 26))
    cone = Image.new("L", (W, H), 0)
    c = ImageDraw.Draw(cone)
    c.polygon([(1500, 1080), (240, 120), (980, -60)], fill=255)
    c.ellipse([180, -40, 1060, 760], fill=255)
    cone = cone.filter(ImageFilter.GaussianBlur(70))
    lit = Image.new("RGB", (W, H), (0, 0, 0))
    l = ImageDraw.Draw(lit)
    vgrad(lit, (0, 0, W, H), (92, 104, 92), (60, 70, 66))
    for y in (140, 210):                                     # borular
        l.rectangle([0, y, W, y + 44], fill=(70, 86, 84))
        for x in range(90, W, 420):
            l.rectangle([x, y - 10, x + 30, y + 54], fill=(50, 62, 62))
    l.rectangle([420, 330, 1000, 560], fill=(196, 186, 150))  # tabela
    l.rectangle([420, 330, 1000, 360], fill=RED)
    l.text((460, 390), "Q-BLOK", font=font("bahnschrift.ttf", 110), fill=(30, 34, 36))
    l.polygon([(920, 410), (960, 410), (960, 470), (985, 470), (940, 530), (895, 470), (920, 470)], fill=(30, 34, 36))
    for i in range(70):                                      # ışıkta toz
        rnd = random.Random(i)
        x, y = rnd.randint(200, 1300), rnd.randint(0, 900)
        r = rnd.uniform(2, 6)
        l.ellipse([x - r, y - r, x + r, y + r], fill=(220, 210, 170))
    warm = Image.new("RGB", (W, H), WARM)
    lit = Image.fromarray((np.asarray(lit).astype(np.float32) * np.asarray(warm).astype(np.float32) / 255).astype(np.uint8))
    img.paste(Image.composite(lit, img, cone))
    d = ImageDraw.Draw(img)
    # fener (sağ altta, ele tutulmuş)
    d.polygon([(1420, 1000), (1560, 900), (2000, 1300), (1880, 1400)], fill=(40, 46, 50))
    d.polygon([(1380, 1040), (1500, 860), (1620, 960), (1500, 1100)], fill=(70, 78, 82))
    d.polygon([(1400, 1030), (1505, 880), (1530, 900), (1425, 1050)], fill=WARM)
    for k in range(5):                                       # tırtıklı tutma yeri
        x = 1650 + k * 48
        d.line([(x, 1010 + k * 44), (x - 70, 1085 + k * 44)], fill=(28, 32, 36), width=8)
    d.text((1700, 1180), "D.A.", font=font("consolab.ttf", 54), fill=(120, 130, 134))
    glow(img, lambda g: g.ellipse([1360, 850, 1560, 1090], fill=(180, 150, 80)), 50)
    person(ImageDraw.Draw(img), 2000, 1340, 900, INK)       # elin sahibi kadraj dışında, omuz gölgesi


def slide_4(img):
    """9 Mart'taki fotoğraf: flaşla aydınlanmış Lazarus koltuğu, vizör çerçevesi ve LED tarih damgası."""
    vgrad(img, (0, 0, W, H), (10, 20, 28), (26, 40, 48))
    glow(img, lambda g: g.ellipse([500, 150, 1700, 1250], fill=(70, 90, 92)), 200)
    d = ImageDraw.Draw(img)
    d.polygon([(0, 1010), (W, 1010), (W, H), (0, H)], fill=(30, 46, 52))
    lazarus_chair(d, 1000, 1010, 1.05, MIST, (40, 60, 66), ring=(110, 170, 176))
    glow(img, lambda g: g.ellipse([1340, 310, 1520, 960], outline=(60, 120, 120), width=40), 30)
    d = ImageDraw.Draw(img)
    # vizör köşeleri
    m, L, t = 140, 140, 10
    for (x, y, sx, sy) in ((m, m, 1, 1), (W - m, m, -1, 1), (m, H - CAPTION_H - 40, 1, -1),
                           (W - m, H - CAPTION_H - 40, -1, -1)):
        d.line([(x, y), (x + sx * L, y)], fill=PALE, width=t)
        d.line([(x, y), (x, y + sy * L)], fill=PALE, width=t)
    d.line([(1004, 560), (1044, 560)], fill=PALE, width=4)
    d.line([(1024, 540), (1024, 580)], fill=PALE, width=4)
    d.text((W - m - 330, H - CAPTION_H - 150), "'21 3 9", font=font("consolab.ttf", 76), fill=(255, 128, 30))
    glow(img, lambda g: g.text((W - m - 330, H - CAPTION_H - 150), "'21 3 9", font=font("consolab.ttf", 76),
                               fill=(160, 70, 10)), 12)


def slide_5(img):
    """Yakalanma: kapı aralığında arkadan aydınlanmış Voss, iki yanda hademeler, yerde fener."""
    img.paste((8, 16, 24), (0, 0, W, H))
    d = ImageDraw.Draw(img)
    d.polygon([(0, 900), (W, 900), (W, H), (0, H)], fill=(18, 30, 38))
    d.rectangle([780, 120, 1270, 905], fill=PALE)                 # açık kapı
    glow(img, lambda g: g.rectangle([780, 120, 1270, 905], fill=(110, 150, 150)), 90)
    glow(img, lambda g: g.polygon([(780, 905), (1270, 905), (1700, H), (350, H)], fill=(60, 84, 86)), 40)
    d = ImageDraw.Draw(img)
    person(d, 1025, 905, 660, INK, coat=True)                     # Voss
    person(d, 430, 1250, 1050, (4, 10, 16), arm="forward")         # hademe sol
    d = ImageDraw.Draw(img)
    # sağdaki hademe sola uzanır (aynalı)
    tmp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    person(ImageDraw.Draw(tmp), W - 1620, 1300, 1100, (4, 10, 16, 255), arm="forward")
    tmp = tmp.transpose(Image.FLIP_LEFT_RIGHT)
    base = img.convert("RGBA")
    base.alpha_composite(tmp)
    img.paste(base.convert("RGB"))
    d = ImageDraw.Draw(img)
    # yerde yuvarlanan fener, ışığı yana
    d.polygon([(1180, 1170), (1420, 1110), (1440, 1160), (1200, 1220)], fill=(44, 50, 54))
    d.polygon([(1420, 1100), (1480, 1086), (1500, 1176), (1440, 1170)], fill=WARM)
    glow(img, lambda g: g.polygon([(1480, 1100), (W, 900), (W, 1340), (1490, 1170)], fill=(90, 72, 36)), 40)


def slide_6(img):
    """'D-07' yazılan bileklik: yatan kol, eldivenli el keçeli kalemle yazıyor."""
    vgrad(img, (0, 0, W, H), (30, 52, 62), (16, 30, 40))
    d = ImageDraw.Draw(img)
    for x in range(-200, W, 180):                                # çarşaf kıvrımları
        d.line([(x, 0), (x + 400, H)], fill=(36, 60, 70), width=30)
    # kol (sağdan sola, el sağda)
    d.polygon([(-50, 560), (1500, 600), (1520, 900), (-50, 980)], fill=SKIN_D)
    d.polygon([(-50, 560), (1500, 600), (1500, 700), (-50, 680)], fill=SKIN)
    d.ellipse([1380, 560, 1820, 940], fill=SKIN)
    for k in range(4):                                           # parmaklar (gevşek)
        y = 600 + k * 80
        d.rounded_rectangle([1700, y, 1960, y + 64], 30, fill=SKIN if k < 2 else SKIN_D)
    # bileklik
    d.polygon([(980, 580), (1240, 588), (1250, 925), (990, 935)], fill=(236, 240, 236))
    d.polygon([(980, 580), (1240, 588), (1242, 640), (982, 632)], fill=WHITE)
    d.rectangle([1020, 650, 1210, 860], fill=(250, 252, 250))
    d.text((1032, 690), "D-07", font=font("segoepr.ttf", 92), fill=(16, 18, 24))
    d.line([(1040, 830), (1190, 830)], fill=(180, 190, 190), width=6)
    # eldivenli el + kalem (yukarıdan)
    d.polygon([(1180, 640), (1260, 700), (1640, 280), (1560, 220)], fill=INK)     # kalem
    d.polygon([(1180, 640), (1215, 666), (1170, 690)], fill=(16, 18, 24))
    d.ellipse([1460, 40, 1900, 420], fill=(120, 168, 172))                       # eldiven
    d.polygon([(1700, 0), (2048, 0), (2048, 300), (1820, 330)], fill=(104, 150, 156))
    d.rounded_rectangle([1430, 230, 1640, 320], 40, fill=(132, 180, 182))
    d.rounded_rectangle([1380, 300, 1560, 370], 34, fill=(132, 180, 182))


def slide_7(img):
    """14 Mart gecesi koltuk: oturanın gözünden; tavanda lamba, çevrede rezonans halkası, kayışlar."""
    vgrad(img, (0, 0, W, H), (24, 44, 56), (12, 22, 32))
    d = ImageDraw.Draw(img)
    # tavan karoları
    for x in range(-400, W + 400, 260):
        d.line([(x, 0), (1024 + (x - 1024) * 0.5, 700)], fill=(30, 52, 64), width=6)
    # ameliyat lambası
    d.ellipse([720, 260, 1330, 600], fill=(40, 60, 70))
    for k in range(7):
        a = k / 7 * math.tau
        x, y = 1025 + 190 * math.cos(a), 430 + 100 * math.sin(a)
        d.ellipse([x - 52, y - 32, x + 52, y + 32], fill=PALE)
    d.ellipse([970, 400, 1080, 460], fill=WHITE)
    glow(img, lambda g: g.ellipse([760, 290, 1290, 570], fill=(150, 190, 190)), 70)
    d = ImageDraw.Draw(img)
    # inen kask (üstten)
    d.chord([780, -380, 1270, 180], 0, 180, fill=(30, 40, 48))
    d.line([(1025, -10), (1025, -200)], fill=(30, 40, 48), width=30)
    # rezonans halkası: görüşü saran büyük çember, iç kenarı ışıyor
    d.ellipse([-380, -680, 2430, 1760], outline=(16, 26, 32), width=240)
    glow(img, lambda g: g.ellipse([-150, -450, 2200, 1530], outline=(50, 160, 170), width=50), 30, 1.4)
    d = ImageDraw.Draw(img)
    d.ellipse([-140, -440, 2190, 1520], outline=(120, 220, 220), width=10)
    # kayışlı kollar
    for s in (-1, 1):
        x = 1024 + s * 760
        d.polygon([(x - 260, H), (x + 260, H), (x + 160 * s + 120, 900), (x + 160 * s - 120, 900)], fill=(36, 50, 58))
        d.polygon([(x - 280, 1080), (x + 280, 1080), (x + 270, 1150), (x - 270, 1150)], fill=INK)
        d.rectangle([x - 50, 1070, x + 50, 1160], fill=(110, 120, 120))


def slide_8(img):
    """Mira'nın gülümsemesi: hücre kapısı penceresinin telli camı ardında yüz, duvarda ayna şekilleri."""
    img.paste((20, 34, 44), (0, 0, W, H))
    d = ImageDraw.Draw(img)
    # pencere içi
    win = (520, 90, 1530, 1060)
    vgrad(img, win, (52, 86, 92), (30, 54, 62))
    d = ImageDraw.Draw(img)
    symbols(d, 640, 230, 120, (178, 70, 60), 12, mirrored=False)  # duvardaki şekiller, Scene02'deki sırayla
    # Mira: omuzlar, saç, yüz
    d.polygon([(620, 1060), (1430, 1060), (1340, 820), (720, 820)], fill=(150, 168, 170))     # hasta önlüğü
    d.ellipse([780, 330, 1270, 900], fill=(28, 26, 30))                                       # saç
    d.polygon([(780, 620), (1270, 620), (1320, 980), (730, 980)], fill=(28, 26, 30))
    d.ellipse([845, 400, 1205, 860], fill=(132, 126, 118))                                    # yüz
    d.polygon([(845, 560), (1205, 560), (1180, 420), (870, 420)], fill=(28, 26, 30))          # perçem
    d.ellipse([845, 380, 1205, 520], fill=(28, 26, 30))
    for ex in (948, 1102):                                                                     # kapalı, gülen gözler
        d.arc([ex - 46, 575, ex + 46, 640], 200, 340, fill=(40, 30, 30), width=9)
    d.arc([940, 690, 1110, 790], 20, 160, fill=(120, 50, 50), width=11)                       # gülümseme
    d.ellipse([890, 670, 950, 700], fill=(150, 116, 110))
    d.ellipse([1100, 670, 1160, 700], fill=(150, 116, 110))
    glow(img, lambda g: g.ellipse([820, 380, 1230, 880], fill=(22, 30, 28)), 70)
    d = ImageDraw.Draw(img)
    # camdaki tel ızgara + yansıma
    def wire(g):
        for x in range(win[0], win[2], 70):
            g.line([(x, win[1]), (x, win[3])], fill=(200, 230, 230, 70), width=3)
        for y in range(win[1], win[3], 70):
            g.line([(win[0], y), (win[2], y)], fill=(200, 230, 230, 70), width=3)
        g.polygon([(win[0] + 80, win[1]), (win[0] + 260, win[1]), (win[0] + 40, win[3]), (win[0] - 140, win[3])],
                  fill=(210, 240, 240, 26))
    blend_layer(img, wire, 1.0)
    d = ImageDraw.Draw(img)
    # kapı (pencerenin çevresi)
    d.rectangle([0, 0, W, win[1]], fill=(40, 62, 70))
    d.rectangle([0, win[3], W, H], fill=(40, 62, 70))
    d.rectangle([0, 0, win[0], H], fill=(40, 62, 70))
    d.rectangle([win[2], 0, W, H], fill=(40, 62, 70))
    d.rectangle(win, outline=(70, 96, 102), width=24)
    d.rectangle([1640, 120, 1900, 220], fill=(214, 220, 210))
    d.text((1666, 140), "D-03", font=font("consolab.ttf", 64), fill=(30, 34, 36))


def slide_9(img):
    """03:17 beyaz parlama: aşırı pozlanmış oda, duran saat, halkanın soluk silueti."""
    vgrad(img, (0, 0, W, H), (232, 244, 242), (206, 226, 224))
    d = ImageDraw.Draw(img)
    lazarus_chair(d, 900, 1080, 1.0, (150, 176, 176), (136, 162, 164), ring=(140, 168, 170))
    # duran duvar saati
    cx, cy, r = 1620, 360, 190
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(236, 244, 242), outline=(150, 168, 168), width=14)
    for k in range(12):
        a = k / 12 * math.tau
        d.line([(cx + 0.82 * r * math.sin(a), cy - 0.82 * r * math.cos(a)),
                (cx + 0.93 * r * math.sin(a), cy - 0.93 * r * math.cos(a))], fill=(140, 160, 160), width=8)
    ha = (3 + 17 / 60) / 12 * math.tau
    ma = 17 / 60 * math.tau
    d.line([(cx, cy), (cx + 0.5 * r * math.sin(ha), cy - 0.5 * r * math.cos(ha))], fill=(90, 110, 112), width=16)
    d.line([(cx, cy), (cx + 0.78 * r * math.sin(ma), cy - 0.78 * r * math.cos(ma))], fill=(90, 110, 112), width=10)
    d.ellipse([cx - 14, cy - 14, cx + 14, cy + 14], fill=(90, 110, 112))
    # parlama: ortadan beyaz patlama ve yatay ışık çizgisi
    glow(img, lambda g: g.ellipse([700, 120, 1500, 900], fill=(255, 255, 255)), 160, 1.6)
    glow(img, lambda g: g.rectangle([0, 470, W, 520], fill=(255, 255, 255)), 30, 1.2)


def slide_10(img):
    """Kessler'in sesi: siyah ekran, ses dalgası, üç cümle."""
    img.paste((4, 10, 14), (0, 0, W, H))
    d = ImageDraw.Draw(img)
    rnd = random.Random(7)
    pts = []
    for i in range(400):
        x = 160 + (W - 320) * i / 399
        env = (math.sin(i / 399 * math.pi * 3) ** 2) * (0.4 + 0.6 * rnd.random())
        pts.append((x, 1000 + 70 * env * math.sin(i * 1.7)))
    glow(img, lambda g: g.line(pts, fill=(60, 160, 150), width=10), 12)
    d = ImageDraw.Draw(img)
    d.line(pts, fill=(110, 220, 200), width=4)
    kessler_quote(img)


def kessler_quote(img, darken=False):
    """Son karenin sözü; kaynak resmin üstüne de basılır (darken: arkayı ortada karart)."""
    if darken:
        blend_layer(img, lambda g: g.rectangle([0, 0, W, H], fill=(0, 0, 0, 255)), 0.2)
        blend_layer(img, lambda g: g.ellipse([450, 200, W - 450, 1000], fill=(0, 0, 0, 255)), 0.45, blur=140)
    d = ImageDraw.Draw(img)
    big = font("bahnschrift.ttf", 150)
    lines = ["Daniel.", "Adın Daniel.", "Unutma."]
    y = 250
    for ln in lines:
        w = d.textlength(ln, font=big)
        glow(img, lambda g, ln=ln, y=y, w=w: g.text(((W - w) / 2, y), ln, font=big, fill=(60, 120, 110)), 18)
        d = ImageDraw.Draw(img)
        d.text(((W - w) / 2, y), ln, font=big, fill=PALE)
        y += 190
    sig = "— Mara Kessler"
    f = font("bahnschrift.ttf", 60)
    d.text(((W - d.textlength(sig, font=f)) / 2, 1130), sig, font=f, fill=(120, 170, 164))


DRAW = [slide_1, slide_2, slide_3, slide_4, slide_5, slide_6, slide_7, slide_8, slide_9, slide_10]


# =========================================================================== çerçeve + film

def load_source(n):
    """Tools/Kaynak/Anilar/Ani_NN.* varsa W x H'ye ortadan kırpıp ölçekler, yoksa None."""
    for ext in SRC_EXT:
        path = os.path.join(SRC, f"Ani_{n:02d}{ext}")
        if os.path.exists(path):
            im = Image.open(path).convert("RGB")
            sw, sh = im.size
            if sw / sh > W / H:          # fazla geniş: yanlardan kırp
                cw = int(sh * W / H)
                im = im.crop(((sw - cw) // 2, 0, (sw - cw) // 2 + cw, sh))
            else:                         # fazla yüksek: alttan/üstten kırp
                ch = int(sw * H / W)
                im = im.crop((0, (sh - ch) // 2, sw, (sh - ch) // 2 + ch))
            return im.resize((W, H), Image.LANCZOS), path
    return None, None


def finish(img, idx, spec, sourced=False):
    """Hafıza görünümü (yumuşaklık, hale, grenli, vinyet) + alt yazı.
    Kaynak resimler zaten boyalı olduğundan onlarda yumuşatma ve hale hafiftir."""
    rnd = np.random.default_rng(100 + idx)
    a = np.asarray(img).astype(np.float32) / 255.0
    soft = np.asarray(img.filter(ImageFilter.GaussianBlur(3))).astype(np.float32) / 255.0
    a = a * (0.85 if sourced else 0.55) + soft * (0.15 if sourced else 0.45)
    bright = np.clip((a - 0.6) / 0.4, 0, 1)
    bloom = np.asarray(Image.fromarray((bright * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(40)))
    a = a + bloom.astype(np.float32) / 255.0 * (0.2 if sourced else 0.45)
    # renk kayması: kırmızıyı sağa, maviyi sola birkaç piksel
    a[:, :, 0] = np.roll(a[:, :, 0], 4, axis=1)
    a[:, :, 2] = np.roll(a[:, :, 2], -4, axis=1)
    # vinyet
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    r = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2)
    a *= (1 - 0.45 * np.clip(r - 0.45, 0, 1) ** 1.4)[:, :, None]
    # gren
    a += rnd.normal(0, 0.035, (H, W, 1)).astype(np.float32)
    # bir iki yatay bozulma şeridi
    for _ in range(2):
        y0 = int(rnd.integers(80, H - CAPTION_H - 80))
        hgt = int(rnd.integers(6, 22))
        a[y0:y0 + hgt] = np.roll(a[y0:y0 + hgt], int(rnd.integers(-40, 40)), axis=1) * 1.15
    img = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))

    d = ImageDraw.Draw(img)
    light = idx == 8   # beyaz kare: koyu alt yazı

    if spec["caption"]:
        def strip(g):
            for y in range(H - CAPTION_H - 60, H):
                t = min(1.0, (y - (H - CAPTION_H - 60)) / 120)
                g.line([(0, y), (W, y)], fill=(230, 244, 240, int(150 * t)) if light else (2, 8, 12, int(200 * t)))
        blend_layer(img, strip, 1.0)
        d = ImageDraw.Draw(img)
        cap = font("bahnschrift.ttf", 64)
        txt = spec["caption"]
        # sığmazsa iki satır
        words, lines, cur = txt.split(" "), [], ""
        for wd in words:
            test = (cur + " " + wd).strip()
            if d.textlength(test, font=cap) > W - 220 and cur:
                lines.append(cur)
                cur = wd
            else:
                cur = test
        lines.append(cur)
        y = H - CAPTION_H + (CAPTION_H - len(lines) * 82) / 2 - 10
        for ln in lines:
            w = d.textlength(ln, font=cap)
            d.text(((W - w) / 2, y), ln, font=cap, fill=(30, 50, 52) if light else (226, 244, 238))
            y += 82
    return img.resize(OUT_SIZE, Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    picks = [int(a) for a in sys.argv[1:]] or list(range(1, len(SLIDES) + 1))
    for n in picks:
        img, src = load_source(n)
        if img is None:
            img = Image.new("RGB", (W, H), INK)
            DRAW[n - 1](img)
        elif n == 10:
            kessler_quote(img, darken=True)
        img = finish(img, n - 1, SLIDES[n - 1], sourced=src is not None)
        path = os.path.join(OUT, f"Ani_{n:02d}.png")
        img.save(path)
        print("yazildi:", os.path.relpath(path, ROOT), "(kaynak: " + os.path.basename(src) + ")" if src else "(yer tutucu cizim)")


if __name__ == "__main__":
    main()
