"""Arşiv rafının (shelf_054) çekmece dokusunu, vesikalıklarını ve hasta kartlarını üretir:
Assets/Textures/ArsivDosyalari.png   çekmece etiketleri, harf sekmeleri, renk paleti
Assets/Textures/ArsivPortreler.png   kartlardaki soluk vesikalıklar (gerçek kişi değil, çizim)
Assets/Textures/ArsivDosyalari.json  harfler ve kartlar; ArchiveShelfBuilder ve ArchiveCardViewer okur

8 çekmece, Türk alfabesiyle A'dan Z'ye sıralı harf aralıkları (Q, W, X alfabede yok; Ğ ile soyadı başlamadığı için onun
sekmesi yok). Her harfin bir sekmesi ve soyadı o harfle başlayan birkaç hasta kartı vardır. Sekmede isim yazmaz; isimler
sekmeye tıklanınca açılan kartlardadır. Hikâyedeki denek soyadları (Sol, Brenner, Kurz, Aydın) yanlış ipucu olmasın diye
listede yoktur. Rastgelelik sabit tohumla üretilir. Elle düzenleme; script'i değiştirip çalıştır, sonra
Hospital Escape > Bulmaca > Seçili Rafı Arşiv Çekmeceli Yap ile yeniden kur.

Atlas (2048 x 512, üstten aşağı): 64 px renk paleti, 128 px çekmece etiketleri, 64 px'lik harf sekmeleri.

Pillow ve numpy gerekir. Çalıştırma: python Tools/generate_archive_files.py
"""
import json
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(__file__), "..")
TEXTURES = os.path.join(ROOT, "Assets", "Textures")
ATLAS_PATH = os.path.join(TEXTURES, "ArsivDosyalari.png")
PORTRAITS_PATH = os.path.join(TEXTURES, "ArsivPortreler.png")
JSON_PATH = os.path.join(TEXTURES, "ArsivDosyalari.json")
FONT_PATH = os.path.join(ROOT, "Assets", "Packages", "TextMesh Pro", "Fonts", "LiberationSans.ttf")

SEED = 1987
MIN_CARDS, MAX_CARDS = 3, 4

ATLAS_W, ATLAS_H = 2048, 512
PALETTE_CELL = 64
LABEL_W, LABEL_H = 256, 128
LABEL_TOP = PALETTE_CELL
TAB_W, TAB_H = 128, 64
TAB_TOP = LABEL_TOP + LABEL_H
TABS_PER_ROW = ATLAS_W // TAB_W

PORTRAIT_W, PORTRAIT_H = 128, 170
PORTRAIT_COLS, PORTRAIT_ROWS = 8, 6
PORTRAIT_SS = 3  # kenar yumuşatma için bu kadar büyük çizilir

ALPHABET = "ABCÇDEFGĞHIİJKLMNOÖPRSŞTUÜVYZ"

# Çekmeceler sırayla; ilk harf-son harf (ikisi de dahil)
RANGES = [("A", "B"), ("C", "D"), ("E", "G"), ("H", "K"), ("L", "N"), ("O", "R"), ("S", "T"), ("U", "Z")]

# Palet sırası builder'daki sabitlerle aynı olmalı
BODY = (128, 138, 132)
INNER = (58, 62, 60)
HANDLE = (40, 42, 42)
FRAME = (150, 152, 145)
CARD = (232, 224, 200)
SHEETS = [(214, 196, 150), (222, 210, 180), (198, 186, 156)]
PALETTE = [BODY, INNER, HANDLE, FRAME, CARD] + SHEETS

LABEL_PAPER = (226, 220, 200)
INK = (30, 30, 34)
STAMP = (170, 28, 28)

SURNAMES = {
    "A": "ACAR AKAR AKBULUT AKIN AKSOY AKSU AKTAŞ ALKAN ALTUN ARSLAN ASLAN ATEŞ AVCI AYDOĞAN AYHAN",
    "B": "BAKIR BALCI BAŞARAN BAYRAKTAR BAYRAM BEKTAŞ BİLGİN BİLİR BOZKURT BUDAK BULUT",
    "C": "CAN CANPOLAT CENGİZ CEYLAN CİHAN COŞKUN CÖMERT",
    "Ç": "ÇAKIR ÇAKMAK ÇALIŞKAN ÇELİK ÇETİN ÇİFTÇİ ÇOBAN ÇOLAK",
    "D": "DEMİR DEMİRCİ DENİZ DİKMEN DİNÇ DOĞAN DUMAN DURMAZ DURSUN",
    "E": "EKİNCİ ELMAS ERDEM ERDOĞAN EREN ERGÜN EROL ERSOY ERTÜRK ESEN",
    "F": "FAYDALI FIRAT FİDAN FİLİZ",
    "G": "GEDİK GENÇ GÖKSU GÖRGÜLÜ GÜL GÜLER GÜNDÜZ GÜNEŞ GÜNGÖR GÜRSOY GÜVEN",
    "H": "HACIOĞLU HALİLOĞLU HARMAN HEKİMOĞLU HOŞGÖR",
    "I": "ILGAZ ILICA IRMAK IŞIK",
    "İ": "İLHAN İMREN İNAN İNCE İPEK İŞLER",
    "J": "JAN JİYAN",
    "K": "KAHRAMAN KALKAN KAPLAN KARA KARACA KARAHAN KAYA KESKİN KILIÇ KOÇ KORKMAZ KURT KURTULUŞ",
    "L": "LAÇİN LALE LEVENT LOKMAN",
    "M": "MANAV MEMİŞ MERCAN MERT METİN MISIRLI MUMCU MUTLU",
    "N": "NACAR NALBANT NARİN NAZLI NERGİS NUHOĞLU",
    "O": "OCAK OĞUZ OKUMUŞ OLGUN ONUR ORAL ORHAN ORUÇ OZAN",
    "Ö": "ÖLMEZ ÖNAL ÖRNEK ÖZ ÖZBEK ÖZCAN ÖZDEMİR ÖZER ÖZKAN ÖZTÜRK",
    "P": "PALA PARLAK PEHLİVAN PEKER PEKTAŞ POLAT POYRAZ",
    "R": "RAMAZANOĞLU REİS RENÇBER RÜZGAR",
    "S": "SAĞLAM SARI SARIKAYA SAVAŞ SAYIN SEVİM SEVİNÇ SEZER SOLMAZ SOYLU SÖNMEZ",
    "Ş": "ŞAHİN ŞEN ŞENER ŞENGÜL ŞENTÜRK ŞİMŞEK",
    "T": "TAN TAŞ TAŞKIN TEKİN TEMEL TOKGÖZ TOPRAK TUNÇ TURAN TURGUT TÜFEKÇİ",
    "U": "URAL USTA UÇAR UĞUR ULUSOY UYSAL UZUN",
    "Ü": "ÜLKER ÜNAL ÜNLÜ ÜSTÜN",
    "V": "VARDAR VARLIK VAROL VATAN VURAL",
    "Y": "YAĞIZ YALÇIN YAMAN YAVUZ YAZICI YILDIRIM YILDIZ YILMAZ YURT YÜKSEL",
    "Z": "ZENGİN ZEYBEK ZİYA ZOR ZORLU",
}

WOMEN = "Ayşe Fatma Zeynep Elif Emine Hatice Meryem Merve Esra Derya Selin Sevgi Nur Leyla Aylin Ebru Sibel Gülay Nermin Türkan".split()
MEN = "Mehmet Mustafa Ahmet Ali Hüseyin Hasan İbrahim Osman Murat Emre Burak Serkan Kemal Cem Tolga Recep Kadir Erkan Şükrü Vedat".split()

CITIES = (
    "Adana Ankara Antalya Artvin Aydın Balıkesir Bursa Çanakkale Çorum Denizli Diyarbakır Edirne Elazığ Erzurum Eskişehir "
    "Gaziantep Giresun Hatay İstanbul İzmir Kars Kayseri Kocaeli Konya Malatya Manisa Mardin Mersin Muğla Ordu Rize Samsun "
    "Sinop Sivas Tekirdağ Trabzon Tunceli Van Yozgat Zonguldak"
).split()

PROFESSIONS = [
    "Öğretmen", "Hemşire", "Terzi", "Çiftçi", "Madenci", "Muhasebeci", "Şoför", "Aşçı", "Eczacı", "Teknisyen", "Memur",
    "Balıkçı", "Marangoz", "Elektrikçi", "Postacı", "Kütüphaneci", "Fırıncı", "Berber", "Tornacı", "Gazeteci", "Mimar",
    "Avukat", "Dokuma işçisi", "Emekli", "Laborant", "Veznedar", "Tamirci", "Santral memuru", "Kaynakçı", "Çevirmen",
]

MONTHS = "Oca Şub Mar Nis May Haz Tem Ağu Eyl Eki Kas Ara".split()
MONTH_DAYS = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31]


def sort_key(text):
    return [ALPHABET.index(c) if c in ALPHABET else -1 for c in text]


def letters_in(first, last):
    """Aralıktaki, soyadı olan harfler; Ğ gibi soyadı olmayan harflerin sekmesi yoktur."""
    return [c for c in ALPHABET[ALPHABET.index(first):ALPHABET.index(last) + 1] if c in SURNAMES]


def random_date(rng):
    month = rng.randrange(12)
    return f"{rng.randint(1, MONTH_DAYS[month])} {MONTHS[month]} {rng.randint(1931, 1974)}"


def make_cards(rng, letter):
    names = SURNAMES[letter].split()
    count = min(len(names), rng.randint(MIN_CARDS, MAX_CARDS))
    cards = []
    for surname in sorted(rng.sample(names, count), key=sort_key):
        woman = rng.random() < 0.5
        half = PORTRAIT_COLS * PORTRAIT_ROWS // 2
        cards.append({
            "surname": surname,
            "firstName": rng.choice(WOMEN if woman else MEN),
            "birthDate": random_date(rng),
            "city": rng.choice(CITIES),
            "profession": rng.choice(PROFESSIONS),
            # Atlasın ilk yarısı kadın, ikinci yarısı erkek vesikalıkları
            "portrait": rng.randrange(half) + (0 if woman else half),
        })
    return cards


# ---------------------------------------------------------------- Doku atlası

def rect_json(x, y, w, h):
    return {"x": x, "y": y, "w": w, "h": h}


def draw_centered(draw, box, text, font, fill, stroke=0):
    left, top, right, bottom = draw.textbbox((0, 0), text, font=font, stroke_width=stroke)
    x = box[0] + (box[2] - box[0] - (right - left)) / 2 - left
    y = box[1] + (box[3] - box[1] - (bottom - top)) / 2 - top
    draw.text((x, y), text, font=font, fill=fill, stroke_width=stroke, stroke_fill=fill)


def draw_label(draw, index, first, last):
    x, y = index * LABEL_W, LABEL_TOP
    draw.rectangle((x, y, x + LABEL_W - 1, y + LABEL_H - 1), fill=LABEL_PAPER)
    draw.rectangle((x + 8, y + 8, x + LABEL_W - 9, y + LABEL_H - 9), outline=INK, width=3)
    draw_centered(draw, (x, y, x + LABEL_W, y + LABEL_H), f"{first} - {last}", ImageFont.truetype(FONT_PATH, 76), INK, stroke=2)
    return rect_json(x, y, LABEL_W, LABEL_H)


def draw_tab(draw, index, letter):
    x = (index % TABS_PER_ROW) * TAB_W
    y = TAB_TOP + (index // TABS_PER_ROW) * TAB_H
    draw.rectangle((x, y, x + TAB_W - 1, y + TAB_H - 1), fill=CARD)
    draw_centered(draw, (x, y + 2, x + TAB_W, y + TAB_H), letter, ImageFont.truetype(FONT_PATH, 46), STAMP, stroke=1)
    return rect_json(x, y, TAB_W, TAB_H)


# ---------------------------------------------------------------- Vesikalıklar

def draw_portrait(rng, woman):
    w, h = PORTRAIT_W * PORTRAIT_SS, PORTRAIT_H * PORTRAIT_SS
    s = PORTRAIT_SS
    image = Image.new("L", (w, h), rng.randint(95, 150))
    draw = ImageDraw.Draw(image)

    cx = w // 2 + rng.randint(-5, 5) * s
    cy = int(h * 0.42) + rng.randint(-4, 4) * s
    rx = rng.randint(27, 32) * s
    ry = rng.randint(35, 40) * s
    skin = rng.randint(150, 200)
    hair = rng.randint(20, 90)
    coat = rng.randint(30, 80)
    style = rng.randrange(3)

    # Arkadaki uzun saç, omuzlar, boyun
    if woman and style != 2:
        draw.ellipse((cx - rx - 8 * s, cy - ry - 5 * s, cx + rx + 8 * s, cy + ry + (28 if style == 0 else 8) * s), fill=hair)
    draw.ellipse((cx - 56 * s, cy + ry + 2 * s, cx + 56 * s, h + 70 * s), fill=coat)
    draw.rectangle((cx - 11 * s, cy + ry - 8 * s, cx + 11 * s, cy + ry + 14 * s), fill=skin - 30)

    # Yüz ve yan gölge
    draw.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=skin)
    shade = Image.new("L", (w, h), 0)
    shade_draw = ImageDraw.Draw(shade)
    shade_draw.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=70)
    shade_draw.ellipse((cx - rx - 10 * s, cy - ry - 4 * s, cx + rx - 12 * s, cy + ry + 4 * s), fill=0)
    image.paste(Image.new("L", (w, h), 40), (0, 0), shade.filter(ImageFilter.GaussianBlur(5 * s)))
    draw = ImageDraw.Draw(image)

    # Üst saç
    if woman or style != 2:
        top = cy - ry - 4 * s
        draw.pieslice((cx - rx - 2 * s, top, cx + rx + 2 * s, cy + ry // 3), 180, 360, fill=hair)
        draw.ellipse((cx - rx + 8 * s, cy - ry // 2 - 6 * s, cx + rx - 8 * s, cy - 2 * s), fill=skin)

    # Kaş, göz, burun, ağız
    eye_y = cy - 3 * s
    eye_dx = rng.randint(11, 13) * s
    for side in (-1, 1):
        ex = cx + side * eye_dx
        draw.line((ex - 7 * s, eye_y - 7 * s, ex + 7 * s, eye_y - 8 * s), fill=max(hair - 10, 15), width=2 * s)
        draw.ellipse((ex - 5 * s, eye_y - 2 * s, ex + 5 * s, eye_y + 3 * s), fill=225)
        draw.ellipse((ex - 2 * s, eye_y - 2 * s, ex + 2 * s, eye_y + 3 * s), fill=25)
    draw.line((cx, eye_y + 3 * s, cx - 3 * s, cy + 12 * s, cx + 3 * s, cy + 13 * s), fill=skin - 55, width=s + 1)
    mouth_y = cy + 22 * s
    draw.line((cx - 9 * s, mouth_y, cx + 9 * s, mouth_y + rng.randint(-1, 1) * s), fill=skin - 85, width=2 * s)

    # Bıyık veya gözlük
    if not woman and rng.random() < 0.45:
        draw.rectangle((cx - 11 * s, mouth_y - 7 * s, cx + 11 * s, mouth_y - 3 * s), fill=hair)
    if rng.random() < 0.25:
        for side in (-1, 1):
            ex = cx + side * eye_dx
            draw.ellipse((ex - 9 * s, eye_y - 7 * s, ex + 9 * s, eye_y + 8 * s), outline=25, width=s + 1)
        draw.line((cx - eye_dx + 9 * s, eye_y, cx + eye_dx - 9 * s, eye_y), fill=25, width=s)

    # Eski fotoğraf: bulanıklık, gren, kenar kararması
    image = image.filter(ImageFilter.GaussianBlur(1.2 * s)).resize((PORTRAIT_W, PORTRAIT_H), Image.LANCZOS)
    pixels = np.asarray(image, dtype=np.float32)
    pixels += np.random.default_rng(rng.randrange(1 << 30)).normal(0.0, 7.0, pixels.shape)
    ys, xs = np.mgrid[0:PORTRAIT_H, 0:PORTRAIT_W]
    distance = np.hypot((xs - PORTRAIT_W / 2) / (PORTRAIT_W / 2), (ys - PORTRAIT_H / 2) / (PORTRAIT_H / 2))
    pixels *= np.clip(1.25 - 0.45 * distance, 0.0, 1.0)

    # Solmuş sepya ton
    tint = np.array([1.0, 0.93, 0.76], dtype=np.float32) * rng.uniform(0.85, 1.0)
    rgb = np.clip(pixels[..., None] * tint, 0, 255).astype(np.uint8)
    return Image.fromarray(rgb, "RGB")


def draw_portraits(rng):
    sheet = Image.new("RGB", (1024, 1024), (20, 18, 16))
    total = PORTRAIT_COLS * PORTRAIT_ROWS
    for i in range(total):
        portrait = draw_portrait(rng, woman=i < total // 2)
        sheet.paste(portrait, ((i % PORTRAIT_COLS) * PORTRAIT_W, (i // PORTRAIT_COLS) * PORTRAIT_H))
    sheet.save(PORTRAITS_PATH)


def main():
    rng = random.Random(SEED)
    image = Image.new("RGB", (ATLAS_W, ATLAS_H), BODY)
    draw = ImageDraw.Draw(image)

    palette = []
    for i, color in enumerate(PALETTE):
        draw.rectangle((i * PALETTE_CELL, 0, (i + 1) * PALETTE_CELL - 1, PALETTE_CELL - 1), fill=color)
        palette.append(rect_json(i * PALETTE_CELL, 0, PALETTE_CELL, PALETTE_CELL))

    drawers = []
    tab_index = 0
    for column, (first, last) in enumerate(RANGES):
        letters = []
        for slot, letter in enumerate(letters_in(first, last)):
            letters.append({
                "letter": letter,
                "tabRect": draw_tab(draw, tab_index, letter),
                "tabSlot": slot % 3,  # sekmeler sırayla sol/orta/sağ
                "cards": make_cards(rng, letter),
            })
            tab_index += 1
        drawers.append({"label": f"{first}-{last}", "labelRect": draw_label(draw, column, first, last), "letters": letters})

    image.save(ATLAS_PATH)
    draw_portraits(rng)

    manifest = {
        "atlasWidth": ATLAS_W,
        "atlasHeight": ATLAS_H,
        "portraitWidth": PORTRAIT_W,
        "portraitHeight": PORTRAIT_H,
        "portraitColumns": PORTRAIT_COLS,
        "portraitSheetSize": 1024,
        "palette": palette,
        "drawers": drawers,
    }
    with open(JSON_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, ensure_ascii=False, indent=1)

    total_cards = 0
    for drawer in drawers:
        print(drawer["label"], ":", ", ".join(f"{l['letter']}({len(l['cards'])})" for l in drawer["letters"]))
        total_cards += sum(len(l["cards"]) for l in drawer["letters"])
    print("harf:", tab_index, "kart:", total_cards)
    sample = drawers[0]["letters"][0]["cards"][0]
    print("örnek:", sample)


if __name__ == "__main__":
    main()
