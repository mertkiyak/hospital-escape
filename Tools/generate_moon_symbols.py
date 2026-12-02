"""Scene03 pencere ay ışığı çerezine (cookie) Lazarus konsol sembollerini işler.
Kaynak: Tools/Kaynak/Cookies/window_011_orijinal.png (WindowCookieBuilder çıktısı, sembolsüz).
Çıktı: Assets/Textures/Cookies/Scene03_MainRoom_window_011.png (dört cam bölmenin her birinde bir sembol,
soldan sağa şifre sırası: Dalga, Üçgen, Spiral, Göz). Elle düzenleme; WindowCookieBuilder yeniden çalışırsa
orijinali yeniden kaydedip bunu tekrar çalıştır. Parametre: --flip (sol-sağ ayna)."""
import sys
import numpy as np
from PIL import Image

SRC = "Tools/Kaynak/Cookies/window_011_orijinal.png"
OUT = "Assets/Textures/Cookies/Scene03_MainRoom_window_011.png"
ATLAS = "Assets/Textures/KonsolSemboller.png"
PANES = [(30, 138), (148, 248), (260, 362), (376, 471)]   # cam bölmelerin x aralığı
Y0, Y1 = 75, 435
ORDER = [4, 3, 2, 1]        # atlas hücreleri: 1 Göz, 2 Spiral, 3 Üçgen, 4 Dalga
STRENGTH = 0.92             # sembol çizgisinde ışığın ne kadarı kesilir

flip = "--flip" in sys.argv
cookie = np.array(Image.open(SRC).convert("RGBA")).astype(np.float32)
atlas = np.array(Image.open(ATLAS).convert("L")).astype(np.float32)
cell = atlas.shape[1] // 5
order = ORDER[::-1] if flip else ORDER
for (x0, x1), c in zip(PANES, order):
    inner = atlas[26:cell - 40, c * cell + 26:(c + 1) * cell - 40]     # çerçeveyi at
    mask = np.clip((150 - inner) / 90.0, 0, 1)                         # koyu çizgi = 1
    w = int((x1 - x0) * 0.82)
    h = int(w * mask.shape[0] / mask.shape[1])
    m = np.array(Image.fromarray((mask * 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)) / 255.0
    cx, cy = (x0 + x1) // 2, (Y0 + Y1) // 2
    ys, xs = cy - h // 2, cx - w // 2
    reg = cookie[ys:ys + h, xs:xs + w, :3]
    cookie[ys:ys + h, xs:xs + w, :3] = reg * (1 - m[..., None] * STRENGTH)
    cookie[ys:ys + h, xs:xs + w, 3] = cookie[ys:ys + h, xs:xs + w, :3].mean(axis=2)
Image.fromarray(cookie.clip(0, 255).astype(np.uint8)).save(OUT)
print("yazıldı", OUT)
