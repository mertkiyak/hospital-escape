"""Fotoğraf albümü (Scene01 masası): kapalı duran low poly deri albüm + sayfalarındaki fotoğraflar.

Çıktılar:
  Assets/Models/Album/LowPolyPhotoAlbum.obj (+ .mtl)
      Masaya yatık kapalı albüm, pivot zeminde ortada, kapak üstte (+Y), sırt -X'te (Unity'de +X; içe aktarıcı X'i çevirir).
      Gruplar: Kapak (ön/arka kapak + sırt, bordo deri), Sayfalar (krem/koyu krem katmanlı sayfa bloğu),
      Sus (kapaktaki altın çerçeve), Kurdele (alt kenardan sarkan kırmızı ayraç).
      Kapaktaki fotoğraf penceresi KAPAK_PENCERE'dedir; içine Unity'de bir Quad konur (PhotoAlbum kurulumu).
  Assets/Textures/Album/Album_01..NN.png
      Tools/Kaynak/Album/NN.png kaynaklarından, en çok 1024 piksel kare.

Elle düzenleme: script'i değiştirip yeniden çalıştır.
    python Tools/generate_photo_album.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from obj_builder import *  # noqa: E402,F403

from PIL import Image  # noqa: E402

SRC_DIR = os.path.join(ROOT, "Tools", "Kaynak", "Album")
TEX_DIR = os.path.join(ROOT, "Assets", "Textures", "Album")
OUT_DIR = os.path.join(MODELS_DIR, "Album")
MAX_SIZE = 1024

# Ölçüler (metre)
W, D = 0.32, 0.26          # X (sırt -X'te), Z
H = 0.046                  # toplam kalınlık
COVER = 0.0035             # kapak kalınlığı
SPINE = 0.009              # sırt kalınlığı
OVER = 0.006               # kapağın sayfalardan taşması
PAGE_LAYER = 0.0026        # sayfa bloğundaki şerit kalınlığı
# Kapaktaki fotoğraf penceresi (OBJ çerçevesinde, x sırttan uzaklaşır): merkez x, z, yarı genişlik, yarı derinlik
KAPAK_PENCERE = (0.012, 0.0, 0.070, 0.070)

MATERIALS = {
    "Deri": ((0.33, 0.10, 0.10), 0.15, 40),
    "DeriKoyu": ((0.22, 0.06, 0.06), 0.10, 30),
    "Sayfa": ((0.92, 0.88, 0.78), 0.0, 5),
    "SayfaKoyu": ((0.80, 0.75, 0.64), 0.0, 5),
    "Altin": ((0.83, 0.66, 0.30), 0.6, 80),
    "Kurdele": ((0.62, 0.08, 0.10), 0.1, 20),
}


def build():
    x0, x1 = -W / 2, W / 2
    z0, z1 = -D / 2, D / 2

    group("Kapak")
    box("Deri", x0, x1, 0, COVER, z0, z1)                 # arka kapak
    box("Deri", x0, x1, H - COVER, H, z0, z1)             # ön kapak
    box("DeriKoyu", x0, x0 + SPINE, COVER, H - COVER, z0, z1, skip=("+x",))  # sırt
    # sırttaki iki kabartma şerit
    for zc in (z0 + 0.03, z1 - 0.03):
        box("DeriKoyu", x0 - 0.0015, x0 + SPINE, 0.002, H - 0.002, zc - 0.004, zc + 0.004)

    group("Sayfalar")
    px0, px1 = x0 + SPINE, x1 - OVER
    pz0, pz1 = z0 + OVER, z1 - OVER
    y = COVER
    i = 0
    while y < H - COVER - 1e-6:
        y1 = min(y + PAGE_LAYER, H - COVER)
        box("Sayfa" if i % 2 == 0 else "SayfaKoyu", px0, px1, y, y1, pz0, pz1, skip=("-x",))
        y, i = y1, i + 1

    group("Sus")
    top = H + 0.0006
    cx, cz, hx, hz = KAPAK_PENCERE
    m = 0.008   # pencere çerçevesi genişliği
    t = 0.003   # dış çerçeve çizgisi
    # fotoğraf penceresinin altın çerçevesi
    box("Altin", cx - hx - m, cx + hx + m, H, top, cz + hz, cz + hz + m)
    box("Altin", cx - hx - m, cx + hx + m, H, top, cz - hz - m, cz - hz)
    box("Altin", cx - hx - m, cx - hx, H, top, cz - hz, cz + hz)
    box("Altin", cx + hx, cx + hx + m, H, top, cz - hz, cz + hz)
    # kapağın kenarına yakın ince çerçeve
    e = 0.014
    fx0, fx1, fz0, fz1 = x0 + SPINE + e, x1 - e, z0 + e, z1 - e
    box("Altin", fx0, fx1, H, top, fz1 - t, fz1)
    box("Altin", fx0, fx1, H, top, fz0, fz0 + t)
    box("Altin", fx0, fx0 + t, H, top, fz0, fz1)
    box("Altin", fx1 - t, fx1, H, top, fz0, fz1)
    # köşe süsleri
    for sx, sz in ((fx0, fz0), (fx0, fz1), (fx1, fz0), (fx1, fz1)):
        box("Altin", sx - 0.004, sx + 0.004, H, top + 0.0002, sz - 0.004, sz + 0.004)

    group("Kurdele")
    # sayfaların arasından ön (-Z) kenardan çıkıp masaya sarkan ayraç
    kx = x0 + SPINE + 0.09
    ky = H * 0.55
    box("Kurdele", kx - 0.006, kx + 0.006, ky, ky + 0.0008, z0 - 0.004, pz0 + 0.02)
    a = 50.0                                   # sarkma açısı
    L = (ky - 0.0005) / math.sin(math.radians(a))
    m0 = mark()
    box("Kurdele", -0.006, 0.006, -0.0004, 0.0004, -L, 0)
    transform(m0, rot_x(-a), (kx, ky, z0 - 0.004))
    zf = z0 - 0.004 - L * math.cos(math.radians(a))
    box("Kurdele", kx - 0.006, kx + 0.006, 0.0001, 0.0009, zf - 0.03, zf + 0.002)

    PIVOTS["Kapak_Foto"] = ((cx, H + 0.0004, cz), (0, 1, 0),
                            f"kapaktaki fotoğraf penceresi merkezi, {2 * hx:.3f} x {2 * hz:.3f}")


def textures():
    os.makedirs(TEX_DIR, exist_ok=True)
    names = sorted((f for f in os.listdir(SRC_DIR) if os.path.splitext(f)[1].lower() in (".png", ".jpg", ".jpeg", ".webp")),
                   key=lambda f: int(os.path.splitext(f)[0]))
    for n, f in enumerate(names, 1):
        im = Image.open(os.path.join(SRC_DIR, f)).convert("RGB")
        if max(im.size) > MAX_SIZE:
            k = MAX_SIZE / max(im.size)
            im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
        out = os.path.join(TEX_DIR, f"Album_{n:02d}.png")
        im.save(out, optimize=True)
        print(f"  {f} -> {os.path.relpath(out, ROOT)} {im.size}")


if __name__ == "__main__":
    build()
    write_obj("LowPolyPhotoAlbum", MATERIALS, "Tools/generate_photo_album.py", OUT_DIR)
    textures()
