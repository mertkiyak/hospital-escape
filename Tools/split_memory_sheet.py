# -*- coding: utf-8 -*-
"""
Tek sayfada üretilmiş 10 anı karesini (Tools/Kaynak/Anilar/AniKareleri_Sayfa.webp; 2 sütun x 5 satır, sırayla
soldan sağa, yukarıdan aşağıya Ani_01..10) ayırıp generate_memory_slides.py'nin kaynağı olan
Tools/Kaynak/Anilar/Ani_NN.png dosyalarına yazar.

Sayfadaki kareler çok geniş şeritler (~3.9:1), ekran 1.53:1. Bu yüzden her karenin önemli kısmı (CENTERS)
BAND_ASPECT oranında keskin bir bant olarak alınır, ekranın üstüne yakın konur; üst/alt boşluk aynı karenin
bulanık, kararmış haliyle doldurulur. Alt yazı bantın altındaki boşluğa düşer.

  python Tools/split_memory_sheet.py
  python Tools/generate_memory_slides.py

Ayrı ayrı, tam boy üretilmiş kareler varsa bu script'e gerek yok: Ani_NN.png olarak doğrudan koyun.
"""
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIR = os.path.join(ROOT, "Tools", "Kaynak", "Anilar")
SHEET = os.path.join(DIR, "AniKareleri_Sayfa.webp")

W, H = 2048, 1340                      # generate_memory_slides.py ile aynı
BAND_ASPECT = 2.4                      # keskin bantın oranı
BAND_TOP = 130                         # bantın üst kenarı (2x piksel); altında alt yazıya yer kalır
FEATHER = 60                           # bant kenarlarının yumuşak geçişi

# Sayfadaki karelerin sınırları (koyu ayırıcı çizgiler ölçüldü): sütun x, satır y
COLS = [(0, 768), (771, 1536)]
ROWS = [(0, 218), (220, 413), (415, 608), (611, 811), (814, 1024)]

# Her karede bantın ortası (karenin genişliğine oranla, 0..1): önemli kısım ortada kalsın
CENTERS = {1: 0.50, 2: 0.55, 3: 0.60, 4: 0.55, 5: 0.52, 6: 0.62, 7: 0.50, 8: 0.52, 9: 0.62, 10: 0.50}


def panel(sheet, n):
    r, c = divmod(n - 1, 2)
    x0, x1 = COLS[c]
    y0, y1 = ROWS[r]
    return sheet.crop((x0 + 2, y0 + 2, x1 - 2, y1 - 2))


def compose(p, center):
    pw, ph = p.size
    bw = min(pw, int(round(ph * BAND_ASPECT)))
    cx = int(round(center * pw))
    bx = max(0, min(pw - bw, cx - bw // 2))
    band_src = p.crop((bx, 0, bx + bw, ph))

    # arka plan: kareyi ekranı kaplayacak kadar büyüt, bulanıklaştır, karart
    s = max(W / pw, H / ph)
    bg = p.resize((int(pw * s) + 1, int(ph * s) + 1), Image.BILINEAR)
    left = (bg.width - W) // 2 + int((center - 0.5) * bg.width * 0.5)
    left = max(0, min(bg.width - W, left))
    bg = bg.crop((left, (bg.height - H) // 2, left + W, (bg.height - H) // 2 + H))
    bg = bg.filter(ImageFilter.GaussianBlur(45))
    # parlak karede (03:17) dolgu kararmasın, beyaz yayılsın
    dim = 0.95 if np.asarray(p).mean() > 150 else 0.42
    bg = Image.fromarray((np.asarray(bg).astype(np.float32) * dim).astype(np.uint8))

    bh = int(round(W / BAND_ASPECT))
    band = band_src.resize((W, bh), Image.LANCZOS).filter(ImageFilter.UnsharpMask(3, 60, 2))
    mask = np.ones((bh, W), np.float32)
    ramp = np.linspace(0, 1, FEATHER, dtype=np.float32)
    mask[:FEATHER] *= ramp[:, None]
    mask[-FEATHER:] *= ramp[::-1, None]
    bg.paste(band, (0, BAND_TOP), Image.fromarray((mask * 255).astype(np.uint8)))
    return bg


def main():
    sheet = Image.open(SHEET).convert("RGB")
    for n in range(1, 11):
        out = os.path.join(DIR, f"Ani_{n:02d}.png")
        compose(panel(sheet, n), CENTERS[n]).save(out)
        print("yazildi:", os.path.relpath(out, ROOT))


if __name__ == "__main__":
    main()
