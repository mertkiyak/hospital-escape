"""App Store ekran görüntüleri (elle düzenleme; bu script'i değiştirip yeniden çalıştır).

App Store yalnız belirli piksel ölçülerini kabul eder. Oyunun 16:9 (1920x1080) görüntüleri
(Docs/Magaza/Ekran, StoreScreenshots ile Play'de alındı) hedef ölçünün içine sığdırılır, kalan
kenarlar aynı görüntünün bulanık ve karartılmış kopyasıyla doldurulur.

Çıktılar (Docs/Magaza/AppStore/):
  iPhone63/   2622 x 1206  (6.3" iPhone, yatay; App Store Connect'in zorunlu iPhone alanı)
  iPhone69/   2868 x 1320  (6.9" iPhone, yatay)
  iPad13/     2752 x 2064  (13" iPad, yatay)

  python Tools/generate_appstore_screenshots.py
"""
import glob
import os

from PIL import Image, ImageEnhance, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Docs", "Magaza", "Ekran")
OUT = os.path.join(ROOT, "Docs", "Magaza", "AppStore")
# App Store Connect'in zorunlu alanı "iPhone with Dynamic Island (medium display)" = 6.1"/6.3"
SIZES = {"iPhone63": (2622, 1206), "iPhone69": (2868, 1320), "iPad13": (2752, 2064)}
# Google Play'e konan altı görüntüyle aynı sıra
ORDER = ["03_Oda.png", "04_Oda2.png", "05_Oda.png", "07_Oda.png", "08_Oda.png", "09_Oda.png"]


def compose(src, size):
    w, h = size
    cover = max(w / src.width, h / src.height)
    bg = src.resize((round(src.width * cover), round(src.height * cover)), Image.LANCZOS)
    bg = bg.crop(((bg.width - w) // 2, (bg.height - h) // 2, (bg.width - w) // 2 + w, (bg.height - h) // 2 + h))
    bg = ImageEnhance.Brightness(bg.filter(ImageFilter.GaussianBlur(40))).enhance(0.45)
    fit = min(w / src.width, h / src.height)
    fg = src.resize((round(src.width * fit), round(src.height * fit)), Image.LANCZOS)
    bg.paste(fg, ((w - fg.width) // 2, (h - fg.height) // 2))
    return bg


def main():
    names = [n for n in ORDER if os.path.exists(os.path.join(SRC, n))]
    names += sorted(os.path.basename(p) for p in glob.glob(os.path.join(SRC, "*.png")) if os.path.basename(p) not in names)
    for folder, size in SIZES.items():
        d = os.path.join(OUT, folder)
        os.makedirs(d, exist_ok=True)
        for i, n in enumerate(names[:10], 1):
            img = compose(Image.open(os.path.join(SRC, n)).convert("RGB"), size)
            path = os.path.join(d, "Ekran_%d.jpg" % i)
            img.save(path, quality=90)
            print(path, img.size)


if __name__ == "__main__":
    main()
