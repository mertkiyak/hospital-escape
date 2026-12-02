"""Son ekranı slaytlarını üretir (EndingScreen).

Kaynak: Tools/Kaynak/Sonlar/H1..H7, D1..D6, L1..L6 (.png/.jpg/.webp; kare ya da herhangi bir oran)
Çıktı:  Assets/Resources/Sonlar/<ad>.png  (1920x1080)

Her slayt: arkada kaynağın ekranı dolduracak kadar büyütülmüş, bulanık ve karartılmış kopyası; önde kaynağın
kendisi ekran yüksekliğinde, ortada, kenarları arka plana yumuşakça karışır. Görüntü üreticilerinin alt kenara
yazdığı anlamsız yazılar altyazının altında kalmasın diye kaynağın alt kısmı `CROP_BOTTOM` kadar kırpılır
(slayt başına ayarlanır). Altyazı ve alttaki koyu geçiş Unity'de çizilir, resme basılmaz.

Kullanım: python Tools/generate_ending_slides.py            (hepsi)
          python Tools/generate_ending_slides.py D1 L6      (yalnız bunlar)
Elle düzenleme: kaynağı değiştir ya da CROP_BOTTOM'u ayarla, script'i yeniden çalıştır.
"""
import os
import sys

from PIL import Image, ImageFilter, ImageEnhance

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "Kaynak", "Sonlar")
OUT = os.path.join(ROOT, "Assets", "Resources", "Sonlar")
W, H = 1920, 1080

NAMES = [f"H{i}" for i in range(1, 8)] + [f"D{i}" for i in range(1, 7)] + [f"L{i}" for i in range(1, 7)]

# Kaynağın altından kırpılan oran (0-1). Üreticinin bastığı yazılar ve altyazının üstüne gelecek sahne buna göre.
CROP_BOTTOM = {
    "H1": 0.12, "H2": 0.10, "H3": 0.10, "H4": 0.22, "H5": 0.08, "H6": 0.10, "H7": 0.10,
    "D1": 0.20, "D2": 0.08, "D3": 0.08, "D4": 0.00, "D5": 0.08, "D6": 0.08,
    "L1": 0.00, "L2": 0.00, "L3": 0.23, "L4": 0.08, "L5": 0.08, "L6": 0.00,
}
FEATHER = 90          # önplanın sol/sağ kenarındaki yumuşak geçiş (px)
BG_BLUR = 40
BG_DARK = 0.38


def find_source(name):
    for ext in (".png", ".jpg", ".jpeg", ".webp"):
        p = os.path.join(SRC, name + ext)
        if os.path.exists(p):
            return p
    return None


def build(name):
    path = find_source(name)
    if path is None:
        print(f"  {name}: kaynak yok, atlandı")
        return False
    img = Image.open(path).convert("RGB")
    crop = CROP_BOTTOM.get(name, 0.08)
    img = img.crop((0, 0, img.width, int(round(img.height * (1.0 - crop)))))

    # Arka plan: ekranı dolduran bulanık, karanlık kopya
    scale = max(W / img.width, H / img.height)
    bg = img.resize((int(img.width * scale + 0.5), int(img.height * scale + 0.5)), Image.LANCZOS)
    left, top = (bg.width - W) // 2, (bg.height - H) // 2
    bg = bg.crop((left, top, left + W, top + H)).filter(ImageFilter.GaussianBlur(BG_BLUR))
    bg = ImageEnhance.Brightness(bg).enhance(BG_DARK)

    # Ön plan: ekran yüksekliğinde, ortada; genişlik ekranı aşarsa genişliğe sığar
    fs = min(H / img.height, W / img.width)
    size = (int(img.width * fs + 0.5), int(img.height * fs + 0.5))
    if abs(size[0] - W) <= 8 and abs(size[1] - H) <= 8:
        size = (W, H)  # zaten 16:9: ekranı tam doldurur, kenar geçişi gerekmez
    fg = img.resize(size, Image.LANCZOS)
    mask = Image.new("L", fg.size, 255)
    if fg.width < W - 8:
        px = mask.load()
        f = min(FEATHER, fg.width // 4)
        for x in range(f):
            a = int(255 * (x + 1) / (f + 1))
            for y in range(fg.height):
                px[x, y] = a
                px[fg.width - 1 - x, y] = a
    bg.paste(fg, ((W - fg.width) // 2, (H - fg.height) // 2), mask)

    os.makedirs(OUT, exist_ok=True)
    bg.save(os.path.join(OUT, name + ".png"), optimize=True)
    print(f"  {name}: {os.path.basename(path)} -> {fg.width}x{fg.height} (alttan %{int(crop * 100)} kırpıldı)")
    return True


def main():
    only = [a.upper() for a in sys.argv[1:]]
    unknown = [n for n in only if n not in NAMES]
    if unknown:
        raise SystemExit(f"Bilinmeyen slayt: {unknown}; seçenekler: {NAMES}")
    n = sum(build(name) for name in NAMES if not only or name in only)
    print(f"OK: {n} slayt -> {OUT}")


if __name__ == "__main__":
    main()
