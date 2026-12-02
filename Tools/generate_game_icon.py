"""Oyun simgesi (uygulama ikonu) + açılış amblemi üretir.

Konsept: koyu duvarda aralık duran hastane kapısı; aradan camgöbeği ışık sızıp yere yayılıyor.

Çıktılar (elle düzenleme; bu script'i değiştirip yeniden çalıştır):
  Assets/Textures/Simge/OyunSimgesi.png        1024, opak (varsayılan / iOS / eski Android)
  Assets/Textures/Simge/OyunSimgesi_Arka.png   1024, Android uyarlanabilir simge arka katmanı
  Assets/Textures/Simge/OyunSimgesi_On.png     1024, Android uyarlanabilir simge ön katmanı
                                               (saydam, içerik ortadaki güvenli %62'de)
  Assets/Resources/Simge/GirisAmblemi.png      1024, saydam amblem (açılış animasyonu, StartupLogo)

Unity'de: Hospital Escape > Oyun > Oyun Simgesini Ata (GameIconSetup.cs).

  python Tools/generate_game_icon.py [--preview <klasör>]
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SIZE = 1024
SS = 2                      # süper örnekleme (kenar yumuşatma)
W = SIZE * SS
ADAPTIVE_SCALE = 0.62       # Android uyarlanabilir simgenin güvenli alanı

# Renkler
BG_TOP = (20, 30, 34)
BG_BOTTOM = (8, 12, 14)
FLOOR = (6, 9, 11)
LIGHT = (110, 235, 215)     # UiKit.Accent'e yakın
LIGHT_HOT = (205, 255, 245)
FRAME = (92, 104, 110)
FRAME_DARK = (52, 60, 64)
LEAF = (36, 48, 54)
LEAF_EDGE = (66, 80, 86)

# Yerleşim (1024 birimde)
OPEN_L, OPEN_R = 296, 728   # kapı boşluğu
OPEN_T, OPEN_B = 150, 872
FRAME_T = 40                # kasa kalınlığı
FLOOR_Y = OPEN_B


def s(v):
    return int(round(v * SS))


def pts(seq):
    return [(s(x), s(y)) for x, y in seq]


def lerp(a, b, t):
    return a + (b - a) * t


def lerp_pt(p, q, t):
    return (lerp(p[0], q[0], t), lerp(p[1], q[1], t))


def vertical_gradient(size, top, bottom):
    w, h = size
    col = Image.new("RGB", (1, h))
    for y in range(h):
        t = y / max(1, h - 1)
        col.putpixel((0, y), tuple(int(lerp(top[i], bottom[i], t)) for i in range(3)))
    return col.resize((w, h))


def leaf_quad():
    """İçeri (izleyiciden uzağa) dönmüş kanat; menteşe solda."""
    h = OPEN_B - OPEN_T
    free_x = OPEN_L + (OPEN_R - OPEN_L) * 0.74
    dy = h * 0.045
    return [(OPEN_L, OPEN_T), (free_x, OPEN_T + dy), (free_x, OPEN_B - dy * 0.6), (OPEN_L, OPEN_B)]


def quad_point(q, u, v):
    """Dörtgende (u: menteşe→serbest kenar, v: üst→alt) çift doğrusal nokta."""
    top = lerp_pt(q[0], q[1], u)
    bot = lerp_pt(q[3], q[2], u)
    return lerp_pt(top, bot, v)


def quad_rect(q, u0, u1, v0, v1):
    return [quad_point(q, u0, v0), quad_point(q, u1, v0), quad_point(q, u1, v1), quad_point(q, u0, v1)]


def light_layer():
    """Işık: kapı aralığı + yere yayılan ışık. Parıltı için ayrı katman."""
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    gap_l = leaf_quad()[1][0]

    # Kapı boşluğu (arkası aydınlık)
    d.rectangle([s(OPEN_L), s(OPEN_T), s(OPEN_R), s(OPEN_B)], fill=LIGHT + (255,))
    d.rectangle([s(gap_l + 10), s(OPEN_T + 24), s(OPEN_R - 6), s(OPEN_B)], fill=LIGHT_HOT + (255,))

    # Yere yayılan ışık: aralığın altından izleyiciye doğru genişleyen kama
    spill = Image.new("L", (W, W), 0)
    ImageDraw.Draw(spill).polygon(
        pts([(gap_l, FLOOR_Y), (OPEN_R, FLOOR_Y), (OPEN_R + 230, SIZE + 40), (gap_l - 110, SIZE + 40)]), fill=255)
    fpx = Image.new("L", (1, W))
    for y in range(W):
        yy = y / SS
        a = 0 if yy < FLOOR_Y else max(0.0, 1.0 - (yy - FLOOR_Y) / (SIZE - FLOOR_Y + 60))
        fpx.putpixel((0, y), int(170 * a))
    fade = fpx.resize((W, W))
    spill = Image.composite(fade, Image.new("L", (W, W), 0), spill)
    spill_rgba = Image.new("RGBA", (W, W), LIGHT + (0,))
    spill_rgba.putalpha(spill)
    return Image.alpha_composite(img, spill_rgba)


def draw_door(img):
    d = ImageDraw.Draw(img)
    q = leaf_quad()

    # Kanat
    d.polygon(pts(q), fill=LEAF + (255,))
    d.line(pts([q[1], q[2]]), fill=LEAF_EDGE + (255,), width=s(8))
    # Kanattaki pencere (loş ışık)
    d.polygon(pts(quad_rect(q, 0.22, 0.78, 0.12, 0.34)), fill=(48, 120, 116, 255))
    d.polygon(pts(quad_rect(q, 0.27, 0.73, 0.145, 0.315)), fill=(70, 170, 160, 255))
    # Kol
    d.polygon(pts(quad_rect(q, 0.80, 0.92, 0.50, 0.53)), fill=(150, 160, 164, 255))
    # Tekmelik
    d.polygon(pts(quad_rect(q, 0.0, 1.0, 0.87, 0.97)), fill=(30, 40, 45, 255))

    # Kasa (boşluğu üç yandan saran çerçeve)
    t = FRAME_T
    d.rectangle(pts([(OPEN_L - t, OPEN_T - t), (OPEN_R + t, OPEN_T)]), fill=FRAME + (255,))
    d.rectangle(pts([(OPEN_L - t, OPEN_T), (OPEN_L, OPEN_B)]), fill=FRAME + (255,))
    d.rectangle(pts([(OPEN_R, OPEN_T), (OPEN_R + t, OPEN_B)]), fill=FRAME + (255,))
    # Kasanın iç kenarında gölge
    d.rectangle(pts([(OPEN_L - 6, OPEN_T), (OPEN_L, OPEN_B)]), fill=FRAME_DARK + (255,))
    d.rectangle(pts([(OPEN_L, OPEN_T), (OPEN_R, OPEN_T + 6)]), fill=FRAME_DARK + (255,))
    # Sağ kasanın iç yüzü ışığı yakalar
    d.rectangle(pts([(OPEN_R - 2, OPEN_T), (OPEN_R + 6, OPEN_B)]), fill=(150, 220, 210, 255))


def foreground():
    """Kapı + parıltı, saydam zeminde."""
    light = light_layer()
    glow = light.filter(ImageFilter.GaussianBlur(s(42)))
    glow2 = light.filter(ImageFilter.GaussianBlur(s(12)))
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    img = Image.alpha_composite(img, glow)
    img = Image.alpha_composite(img, glow2)
    img = Image.alpha_composite(img, light)
    draw_door(img)
    return img


def background(floor_y=FLOOR_Y):
    img = vertical_gradient((W, W), BG_TOP, BG_BOTTOM).convert("RGBA")
    d = ImageDraw.Draw(img)
    d.rectangle([0, s(floor_y), W, W], fill=FLOOR + (255,))
    d.line([(0, s(floor_y)), (W, s(floor_y))], fill=(28, 38, 42, 255), width=s(4))
    # Hafif vinyet
    vig = Image.new("L", (W, W), 0)
    ImageDraw.Draw(vig).ellipse([-s(200), -s(150), W + s(200), W + s(250)], fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(s(140)))
    dark = Image.new("RGBA", (W, W), (0, 0, 0, 255))
    return Image.composite(img, dark, vig)


def down(img):
    return img.resize((SIZE, SIZE), Image.LANCZOS)


def fit_center(img, scale):
    """İçeriği ortada `scale` oranına küçültür (uyarlanabilir simgenin güvenli alanı).
    Alt kenara dayanan ışık küçülünce sert kesilmesin diye zeminin altı aşağı doğru saydamlaşır."""
    img = img.copy()
    alpha = img.getchannel("A")
    fade = Image.new("L", (1, SIZE))
    start = FLOOR_Y + 12
    for y in range(SIZE):
        fade.putpixel((0, y), 255 if y < start else int(255 * max(0.0, 1 - (y - start) / (SIZE - start)) ** 1.5))
    img.putalpha(Image.composite(alpha, Image.new("L", (SIZE, SIZE), 0), fade.resize((SIZE, SIZE))))
    small = img.resize((int(SIZE * scale), int(SIZE * scale)), Image.LANCZOS)
    out = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    off = (SIZE - small.width) // 2
    out.alpha_composite(small, (off, off))
    return out


def main():
    preview = None
    if "--preview" in sys.argv:
        preview = sys.argv[sys.argv.index("--preview") + 1]

    fg = down(foreground())
    bg = down(background())
    full = Image.alpha_composite(bg, fg).convert("RGB")
    # Uyarlanabilir simgede ön katman küçülür; zemin çizgisi kapının altına gelsin
    adaptive_bg = down(background(SIZE / 2 + (FLOOR_Y - SIZE / 2) * ADAPTIVE_SCALE))

    outputs = {
        "Assets/Textures/Simge/OyunSimgesi.png": full,
        "Assets/Textures/Simge/OyunSimgesi_Arka.png": adaptive_bg.convert("RGB"),
        "Assets/Textures/Simge/OyunSimgesi_On.png": fit_center(fg, ADAPTIVE_SCALE),
        "Assets/Resources/Simge/GirisAmblemi.png": fit_center(fg, 1.0),
    }
    for rel, im in outputs.items():
        path = os.path.join(preview, os.path.basename(rel)) if preview else os.path.join(ROOT, rel)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        im.save(path)
        print("yazildi:", path)


if __name__ == "__main__":
    main()
