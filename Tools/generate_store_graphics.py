"""Mağaza görselleri üretir (elle düzenleme; bu script'i değiştirip yeniden çalıştır).

Çıktılar (Docs/Magaza/):
  Simge_512.png            Google Play simgesi (OyunSimgesi.png'den)
  OneCikan_1024x500.png    Google Play öne çıkan grafik: ana menü gibi koyu eğik bantlar,
                           solda amblem, sağda HOSPITAL / ESCAPE başlığı

  python Tools/generate_store_graphics.py
"""
import os

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Docs", "Magaza")
FONT = os.path.join(ROOT, "Assets", "Packages", "TextMesh Pro", "Examples & Extras", "Fonts", "Oswald-Bold.ttf")
EMBLEM = os.path.join(ROOT, "Assets", "Resources", "Simge", "GirisAmblemi.png")
ICON = os.path.join(ROOT, "Assets", "Textures", "Simge", "OyunSimgesi.png")

BG = (14, 22, 25)
BAND = (22, 34, 38)
BAND_ACCENT = (30, 58, 58)
WHITE = (236, 242, 242)
ACCENT = (92, 224, 200)
SUB = (150, 170, 172)
SS = 2


def bands(img, angle_step=150, width=70):
    d = ImageDraw.Draw(img)
    w, h = img.size
    i = 0
    for x in range(-h, w + h, angle_step * SS):
        col = BAND_ACCENT if i % 4 == 0 else BAND
        d.polygon([(x, h), (x + width * SS, h), (x + width * SS + h, 0), (x + h, 0)], fill=col)
        i += 1


def feature_graphic():
    W, H = 1024 * SS, 500 * SS
    img = Image.new("RGB", (W, H), BG)
    bands(img)
    # kenarlara doğru karartma
    shade = Image.new("L", (W, H), 0)
    sd = ImageDraw.Draw(shade)
    for i in range(60):
        a = int(150 * (1 - i / 60))
        sd.rectangle([i * 6, i * 6, W - i * 6, H - i * 6], outline=a, width=6)
    img = Image.composite(Image.new("RGB", (W, H), (4, 8, 10)), img, shade.filter(ImageFilter.GaussianBlur(40)))

    em = Image.open(EMBLEM).convert("RGBA")
    es = int(H * 0.92)
    em = em.resize((es, es), Image.LANCZOS)
    glow = em.split()[3].filter(ImageFilter.GaussianBlur(30))
    glow_img = Image.new("RGB", em.size, ACCENT)
    gx, gy = int(W * 0.04), (H - es) // 2
    img.paste(glow_img, (gx, gy), glow.point(lambda v: v // 3))
    img.paste(em, (gx, gy), em)

    d = ImageDraw.Draw(img)
    tx = int(W * 0.47)
    f_sub = ImageFont.truetype(FONT, 26 * SS)
    f_big = ImageFont.truetype(FONT, 118 * SS)
    d.text((tx, 92 * SS), "MERIDIAN ARAŞTIRMA HASTANESİ", font=f_sub, fill=SUB)
    d.text((tx - 4 * SS, 118 * SS), "HOSPITAL", font=f_big, fill=WHITE)
    d.text((tx - 4 * SS, 252 * SS), "ESCAPE", font=f_big, fill=ACCENT)
    d.rectangle([tx, 412 * SS, tx + 120 * SS, 416 * SS], fill=ACCENT)

    img = img.resize((1024, 500), Image.LANCZOS)
    path = os.path.join(OUT, "OneCikan_1024x500.png")
    img.save(path)
    print(path)


def icon():
    path = os.path.join(OUT, "Simge_512.png")
    Image.open(ICON).convert("RGB").resize((512, 512), Image.LANCZOS).save(path)
    print(path)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    icon()
    feature_graphic()
