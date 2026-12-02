# -*- coding: utf-8 -*-
"""
Hikâyeyi alttan alta anlatan okunabilir belgeleri üretir: gazete kupürleri, nöbet defteri sayfası,
üç parçaya yırtılmış mektup ve sansürlü iç yazışma. Her belge low poly bir kâğıt mesh'i (OBJ) +
ön/arka yüz dokusudur; metin dokuya basılıdır, incelemede (Inspectable) çevrilerek okunur.

  python Tools/generate_story_documents.py                      # hepsi
  python Tools/generate_story_documents.py Jenerator_Talimat    # yalnız verilen(ler)

Çıktı: Assets/Models/Belgeler/   (elle düzenleme; metni burada değiştirip yeniden çalıştır)
  Gazete_MeridianOvgu      - 3 Ekim kupürü: "Unutmak da Bir Tedavi mi?" + gönüllü ilanı
  NobetDefteri_Sayfa       - Başhemşire I. Brandt'ın Q-Blok gece defteri, 11-14 Mart
  Gazete_DenetciKayip      - 17 Şubat kupürü: müfettiş Dr. Daniel Ashford kayıp (arkada Hana'nın kurşun kalem notu)
  Mektup_Parca1/2/3        - Kessler'in D.'ye mektubu, üç parça; yırtık kenarlar birbirine oturur
  Voss_AraRapor            - Voss'un kurula 13.03 tarihli gizli Faz 2 raporu (A4, üçe katlı, sansürlü)
  Gazete_HastaneKapatildi  - 21 Mart kupürü: hastane "süresiz kapatıldı"
  Hana_Notu                - Hana Lind'in havalandırmadaki kartının arkasına sıkıştırdığı küçük not (Scene03)
  Jenerator_Talimat        - jeneratör çalıştırma talimatı (Scene05, yağ birikintisinin altında; bulmaca ipucu)
Docs/Belgeler.md          - hikâye omurgası, belgelerin yeri, metinleri ve neyi sezdirdikleri

Kâğıt düz yatar: ön yüz +Y, belgenin üstü +Z, pivot belgenin (parçanın) ortasında. Ölçü metre.
Katlı kâğıtlar kat yerlerinden hafifçe kırılır (low poly). Malzemeler: <ad>_Front, <ad>_Back, <ad>_Edge;
mektup parçaları aynı Mektup_Front/Back dokusunu paylaşır.
"""
import math
import os
import random
import re

from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Models", "Belgeler")
DOC_MD = os.path.join(ROOT, "Docs", "Belgeler.md")

MAX_TEX = 2048            # Unity'nin varsayılan Max Size'ı; daha büyüğü zaten küçültülür
PX_PER_MM = 8
SS = 2                    # çizim 2x yapılıp küçültülür
BACK_SCALE = 0.5          # arka yüz dokusu yarım çözünürlük
THICK_MM = 0.3

FONT_DIR = "C:/Windows/Fonts"
F_NEWS = "times.ttf"
F_NEWS_B = "timesbd.ttf"
F_NEWS_I = "timesi.ttf"
F_HEAD = "georgiab.ttf"
F_TYPE = "cour.ttf"
F_TYPE_B = "courbd.ttf"
F_SANS_B = "bahnschrift.ttf"
F_HAND_KESSLER = "Inkfree.ttf"
F_HAND_ILSE = "segoepr.ttf"
F_HAND_HANA = "segoepr.ttf"
F_SIGN = "segoesc.ttf"

NEWS_PAPER = (226, 220, 200)
NEWS_INK = (36, 34, 32)
INK_BLUE = (28, 38, 92)
INK_ILSE = (38, 40, 58)
PENCIL = (96, 96, 102)
STAMP_RED = (176, 34, 38)

NEWSPAPER = "DERİNKENT HABER"


# =========================================================================== metinler
# Hikâyeyi değiştirmek için yalnızca bu bölümü düzenlemek yeterli.

MERIDIAN_OVGU = {
    "header": (NEWSPAPER, "SAĞLIK", "3 EKİM · 7"),
    "headline": "Unutmak da Bir Tedavi mi?",
    "deck": "Meridian Araştırma Hastanesi, ağır travma ve uykusuzluk hastaları için geliştirdiği "
            "deneysel tedavinin ilk sonuçlarını paylaştı.",
    "caption": "Meridian Araştırma Hastanesi'nin ana girişi. Tedavi birimlerinin büyük bölümü "
               "yer altı katlarında bulunuyor.",
    "body": [
        "Derinkent'in kuzeyindeki Meridian Araştırma Hastanesi, uzun süredir sessizce yürüttüğü "
        "tedavi programının ilk sonuçlarını dün düzenlediği basın toplantısında açıkladı. Programın "
        "amacı, hastaların hayatını felç eden ağır anıların etkisini hafifletmek.",
        "Baş araştırmacı Dr. Adrian Voss yöntemin ayrıntılarını paylaşmadı, ancak umutlu konuştu: "
        "\"Bazı anılar insanı hasta eder. Biz o yükü hafifletiyoruz. Unutmak bir kayıp değil, "
        "bir arınmadır.\"",
        "Programa katılan gönüllülerin kimlikleri hasta mahremiyeti gerekçesiyle açıklanmadı. "
        "Gazetemizin tedavi katlarını görme talebi ise \"sessiz ortam gerektiren hastalar\" "
        "olduğu söylenerek geri çevrildi.",
        "Sağlık Denetim Kurulu'ndan yapılan açıklamada, hastanenin yenilikçi çalışmalarının "
        "yakından izlendiği belirtildi. Kurul, önümüzdeki aylarda tesiste rutin bir denetim "
        "yapılacağını da ekledi.",
    ],
    "ad": ["GÖNÜLLÜ ARANIYOR", "Ücretli uyku araştırması", "• 25–45 yaş arası",
           "• Bakmakla yükümlü olduğu", "  kimse bulunmayan", "• Konaklama ve yemek ücretsiz",
           "Başvuru: Meridian Araştırma", "Hastanesi · Dahili 300"],
}

NOBET_DEFTERI = {
    "header": "Q-BLOK · GECE NÖBET DEFTERİ",
    "page": "41",
    "entries": [
        ("11.03  23:40", "D-03 yine duvara çiziyor. Hep aynı dört şekil. Ne olduklarını sordum, "
                         "\"tersinden bak\" dedi. Sildim. Sabah yine oradaydı."),
        ("12.03  01:15", "D-07 bütün gece kapıyı yumrukladı. \"Ben hasta değilim, beni buraya "
                         "getirdiler\" diyor. Dr. Voss dozu ikiye katladı. Dosyasına işledim. "
                         "Kimse okumuyor ama işledim."),
        ("13.03  22:05", "D-04'ün yatağı boş, eşyaları toplanmış. Sabah listesinde adının üstü "
                         "çizili. \"Taşındı\" diyorlar. Nereye?"),
        ("14.03  02:50", "Bütün denekler aynı anda uyandı. Kimse konuşmuyor. Hepsi aynı ritimle "
                         "nefes alıyor."),
        ("03:05", "Mira gülümsüyor. İlk kez."),
        ("03:1", None),     # yarım kalan son satır: kalem kayıp gider
    ],
    "sign": "I. Brandt",
}

DENETCI_KAYIP = {
    "header": (NEWSPAPER, "17 ŞUBAT · 3"),
    "headline": "Sağlık Müfettişinden Haber Yok",
    "body": [
        "Sağlık Denetim Kurulu'nda görevli Dr. Daniel Ashford'dan (34) 10 Şubat'tan bu yana haber "
        "alınamıyor.",
        "Ashford'un aracı Derinkent Otogarı'nın otoparkında, kapıları kilitli hâlde bulundu. Araçta "
        "yalnızca boş bir not defteri vardı; defterin ilk sayfalarının koparıldığı belirlendi.",
        "Kurul, Ashford'un şehirde \"rutin bir denetim görevi\" için bulunduğunu doğruladı, ancak "
        "denetimin hangi kurumda yapılacağını açıklamadı.",
        "Ashford'un kardeşi, son telefon görüşmelerinde Ashford'un \"Bu iş bitince her şeyi "
        "anlatacağım\" dediğini söyledi. Emniyet, Ashford'u görenlerin ihbarda bulunmasını istedi.",
    ],
    # Kupürün arkasına kurşun kalemle (Hana Lind)
    "pencil": ["11.02 gecesi Q'ya yeni hasta", "geldi. Dosyasız. Aynı hafta.", "— H."],
}

MEKTUP = {
    "date": "13.03",
    # Her grup ayrı bir parça; parçalar gruplar arasındaki boşluktan yırtılır.
    "pieces": [
        ["D.,",
         "Bu notu okuyorsan ya plan işledi",
         "ya da hiçbir şeyi hatırlamıyorsun…"],
        ["…03:00 ile 03:30 arası",
         "kameralar bakımda.",
         "Bir şey ters gider de seni o",
         "koltuğa bağlarlarsa, unutma:",
         "sen buraya hasta olarak gelmedin.",
         "Gerçek kimliğin burada, sana",
         "bıraktığım anahtarın açtığı",
         "çekmecede…"],
        ["…Laboratuvar jeneratörün",
         "arkasında, Reed'in kartı açar.",
         "Gücü verdiğinde onun sesini",
         "duyacaksın. Dinleme.",
         "Önce hatırla. Çıkış koltukta.",
         "— M."],
    ],
}

VOSS_RAPOR = {
    "head": ["MERIDIAN ARAŞTIRMA HASTANESİ", "İÇ YAZIŞMA"],
    "fields": [("Kime", "Yönetim Kurulu"), ("Kimden", "Dr. A. Voss, Baş Araştırmacı"),
               ("Tarih", "13.03"), ("Konu", "LAZARUS — Faz 2 ara raporu")],
    # [[...]] sansürlüdür: kâğıtta siyah bant olarak görünür.
    "paras": [
        "1. Faz 2 kapsamında beş denekle (D-03 – D-07) çalışılmaktadır. Silme işlemi dört denekte "
        "kalıcı sonuç vermiştir.",
        "2. D-04'ün kaybı [[üçüncü seansta]] öngörülen sınırlar içindedir. Ailesi bulunmadığından "
        "kayıtlar ek işlem gerektirmemektedir. Kendisi morga taşınmıştır.",
        "3. D-03'ün nöral örüntüsü diğer deneklerde yankı yapmaktadır. Denekler aynı saatte uyanıp "
        "aynı ritimle nefes almaya başlamıştır. Bunu bir arıza değil, bir ilerleme olarak görüyorum.",
        "4. Kurul'un bildirdiği dış denetim meselesi [[kapatılmıştır]]. Denetçi [[11.02 gecesi]] "
        "programa alınmış ve kendisine yeni bir kimlik verilmiştir (bkz. D-07). İlk iki seansa "
        "direnç göstermiştir; üçüncü seans [[ertesi hafta]] yapılacaktır.",
        "5. Güvenlik Şefi M. Kessler'in gece vardiyalarındaki hareketleri kaygı vericidir. SENTINEL "
        "erişim kayıtlarının bundan sonra yalnızca bana iletilmesini talep ediyorum.",
        "Unutmak bir kayıp değil, bir arınmadır.",
    ],
    "sign": "A. Voss",
    "name": "Dr. Adrian Voss",
    "dist": "Dağıtım: yalnızca kurul üyeleri. Kopyalanamaz.",
}

HASTANE_KAPATILDI = {
    "header": (NEWSPAPER, "21 MART · 2"),
    "headline": "Meridian Hastanesi Süresiz Kapatıldı",
    "body": [
        "Derinkent'in kuzeyindeki Meridian Araştırma Hastanesi, \"teknik altyapı yenilemesi\" "
        "gerekçesiyle süresiz olarak kapatıldı.",
        "Yönetimden yapılan kısa açıklamada tüm personelin başka kurumlara aktarıldığı, tesiste "
        "tedavi gören hasta bulunmadığı bildirildi.",
        "Bölge sakinleri 14 Mart gecesi hastane çevresinde siren sesleri duyduklarını, yolun sabaha "
        "kadar kapalı tutulduğunu söyledi. Yönetim bu iddiaları yanıtlamadı.",
        "Hastanenin baş araştırmacısı Dr. Adrian Voss'a ulaşılamadı.",
    ],
}

HANA_NOTU = {
    "lines": ["Kanaldan çıkabildim.", "Kartı arkamdan", "bulmasınlar.", "— H.L."],
}

# Jenerator_Talimat yazısızdır (yalnız resim); çizimi jenerator_talimat() içinde.

# Gazete kupürlerinin arka yüzündeki alakasız sayfa (kesilmiş, kenarlardan taşar)
NEWS_FILLER = [
    ("HAVA DURUMU", "Derinkent ve çevresinde hafta boyunca sis ve çisenti bekleniyor. Kuzey "
     "yamaçlarında gece sıcaklığın sıfırın altına düşeceği, sabah saatlerinde buzlanma olacağı "
     "bildirildi. Sürücülerin dikkatli olması istendi."),
    ("Kuzey Yolu'nda heyelan", "Kuzey Yolu'nun maden galerileri bölümünde dün akşam meydana gelen "
     "toprak kayması nedeniyle yol iki saat trafiğe kapalı kaldı. Belediye, eski galerilerin "
     "doldurulması çalışmalarının ilkbaharda başlayacağını açıkladı."),
    ("Çarşıda yeni düzenleme", "Eski çarşı meydanında esnafın tezgâh açabileceği saatler yeniden "
     "belirlendi. Esnaf odası, kararın kış aylarında satışları olumsuz etkileyeceğini savundu."),
    ("KİRALIK", "Merkeze yakın, sobalı, iki odalı daire. Eşyalı. Öğrenciye uygundur. "
     "Görüşmek için akşam saatlerinde arayınız."),
    ("Kütüphane saatleri", "Şehir kütüphanesi bakım nedeniyle iki hafta boyunca yalnızca öğleden "
     "sonra açık olacak. Ödünç alınan kitapların iade süresi uzatıldı."),
]


# =========================================================================== yardımcılar

_font_cache = {}


def font(name, size_px):
    key = (name, int(size_px))
    if key not in _font_cache:
        _font_cache[key] = ImageFont.truetype(os.path.join(FONT_DIR, name), max(1, int(size_px)))
    return _font_cache[key]


def ppm_for(w_mm, h_mm):
    return min(PX_PER_MM, MAX_TEX / max(w_mm, h_mm))


class Canvas:
    """mm koordinatlı çizim yüzeyi (sol üst köşe başlangıç, y aşağı)."""

    def __init__(self, w_mm, h_mm, bg, ppm):
        self.w, self.h, self.ppm = w_mm, h_mm, ppm
        self.k = ppm * SS
        self.img = Image.new("RGB", (round(w_mm * self.k), round(h_mm * self.k)), bg)
        self.d = ImageDraw.Draw(self.img, "RGBA")

    def p(self, x, y):
        return (x * self.k, y * self.k)

    def f(self, name, size_mm):
        return font(name, size_mm * self.k)

    def px(self, mm):
        return mm * self.k

    def mm(self, px):
        return px / self.k

    def rect(self, x0, y0, x1, y1, fill=None, outline=None, width=0.2):
        self.d.rectangle([self.p(x0, y0), self.p(x1, y1)], fill=fill, outline=outline,
                         width=max(1, round(self.px(width))) if outline else 0)

    def line(self, pts, fill, width):
        self.d.line([self.p(*q) for q in pts], fill=fill, width=max(1, round(self.px(width))))

    def poly(self, pts, fill):
        self.d.polygon([self.p(*q) for q in pts], fill=fill)

    def text(self, x, y, s, fnt, fill, anchor="ls"):
        self.d.text(self.p(x, y), s, font=fnt, fill=fill, anchor=anchor)

    def tw(self, s, fnt):
        return self.mm(self.d.textlength(s, font=fnt))

    def stamp(self, x, y, s, fname, size_mm, color, angle, alpha=190, box=True):
        """Dönük, hafif yıpranmış mürekkep damgası; (x, y) merkez."""
        f = self.f(fname, size_mm)
        tw = self.d.textlength(s, font=f)
        pad = self.px(size_mm * 0.45)
        w, h = int(tw + pad * 2), int(self.px(size_mm) * 1.5 + pad)
        layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        ld = ImageDraw.Draw(layer)
        if box:
            ld.rectangle([2, 2, w - 3, h - 3], outline=color + (alpha,), width=max(2, int(self.px(0.6))))
        ld.text((w / 2, h / 2), s, font=f, fill=color + (alpha,), anchor="mm")
        rnd = random.Random(hash(s) & 0xffff)
        speck = Image.new("L", layer.size, 255)
        sd = ImageDraw.Draw(speck)
        for _ in range(int(w * h / 900)):
            cx, cy, r = rnd.uniform(0, w), rnd.uniform(0, h), rnd.uniform(1, self.px(0.35))
            sd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=rnd.randint(0, 120))
        a = Image.composite(layer.getchannel("A"), Image.new("L", layer.size, 0), speck)
        layer.putalpha(Image.eval(a, lambda v: v))
        layer = layer.rotate(angle, expand=True, resample=Image.BICUBIC)
        cx, cy = self.p(x, y)
        self.img.paste(layer, (int(cx - layer.width / 2), int(cy - layer.height / 2)), layer)

    def finish(self, scale=1.0):
        return self.img.resize((max(1, round(self.w * self.ppm * scale)),
                                max(1, round(self.h * self.ppm * scale))), Image.LANCZOS)


def wrap_words(cv, text, fnt, width_mm, first_indent=0.0):
    """Kelime kaydırma; her satır (kelimeler, son_satır_mı)."""
    words = text.split()
    lines, cur, limit = [], [], width_mm - first_indent
    for w in words:
        trial = " ".join(cur + [w])
        if cur and cv.tw(trial, fnt) > limit:
            lines.append(cur)
            cur, limit = [w], width_mm
        else:
            cur.append(w)
    if cur:
        lines.append(cur)
    return [(ln, i == len(lines) - 1) for i, ln in enumerate(lines)]


def draw_line_justified(cv, x, y, words, fnt, width_mm, justify, fill):
    widths = [cv.tw(w, fnt) for w in words]
    space = cv.tw(" ", fnt)
    gap = space
    if justify and len(words) > 1:
        gap = min((width_mm - sum(widths)) / (len(words) - 1), space * 2.6)
    cx = x
    for w, ww in zip(words, widths):
        cv.text(cx, y, w, fnt, fill)
        cx += ww + gap


def hand_lines(cv, x, y, lines, fname, size_mm, leading, color, seed, wobble=0.7):
    """El yazısı: her satır hafif eğik, kayık ve farklı mürekkep yoğunluğunda. y ilk satırın tabanı."""
    rnd = random.Random(seed)
    f = cv.f(fname, size_mm)
    for i, s in enumerate(lines):
        if not s:
            continue
        tw = cv.d.textlength(s, font=f)
        pad = int(cv.px(size_mm))
        layer = Image.new("RGBA", (int(tw + pad * 2), int(pad * 3)), (0, 0, 0, 0))
        ImageDraw.Draw(layer).text((pad, pad * 2), s, font=f,
                                   fill=color + (rnd.randint(200, 245),), anchor="ls")
        ang = rnd.uniform(-wobble, wobble)
        layer = layer.rotate(ang, resample=Image.BICUBIC, center=(pad, pad * 2))
        bx, by = cv.p(x + rnd.uniform(-0.6, 0.6), y + i * leading + rnd.uniform(-0.3, 0.3))
        cv.img.paste(layer, (int(bx - pad), int(by - pad * 2)), layer)


def halftone(cv, x0, y0, w, h, painter, pitch=0.85, ink=NEWS_INK):
    """Gazete baskısı: painter(draw, s) mm*s ölçeğinde gri tonlu resim çizer; noktalarla basılır."""
    s = 4
    if isinstance(painter, Image.Image):      # hazır gri resim: kutuya sığdırılır
        src = painter.convert("L").resize((int(w * s), int(h * s)), Image.LANCZOS)
    else:
        src = Image.new("L", (int(w * s), int(h * s)), 255)
        painter(ImageDraw.Draw(src), s)
    src = src.filter(ImageFilter.GaussianBlur(1.2))
    nx, ny = int(w / pitch), int(h / pitch)
    small = src.resize((nx, ny), Image.BOX)
    for j in range(ny):
        for i in range(nx):
            dark = 1 - small.getpixel((i, j)) / 255
            if dark < 0.04:
                continue
            r = pitch * 0.62 * math.sqrt(dark)
            cx = x0 + (i + 0.5) * pitch + (pitch / 2 if j % 2 else 0) * 0.0
            cy = y0 + (j + 0.5) * pitch
            cv.d.ellipse([cv.p(cx - r, cy - r), cv.p(cx + r, cy + r)], fill=ink)


def fold_shade(cv, folds):
    """Kat izleri: kat çizgisi boyunca açık bir sırt ve yanında yumuşak gölge."""
    layer = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    for axis, pos in folds:
        for k in range(10):
            a = int(34 * (1 - k / 10))
            off = cv.px(0.25 * k)
            if axis == "h":
                y = cv.px(pos)
                ld.line([(0, y + off), (cv.img.width, y + off)], fill=(70, 60, 40, a), width=1)
            else:
                x = cv.px(pos)
                ld.line([(x + off, 0), (x + off, cv.img.height)], fill=(70, 60, 40, a), width=1)
        if axis == "h":
            ld.line([(0, cv.px(pos) - 1), (cv.img.width, cv.px(pos) - 1)], fill=(255, 255, 250, 70), width=2)
        else:
            ld.line([(cv.px(pos) - 1, 0), (cv.px(pos) - 1, cv.img.height)], fill=(255, 255, 250, 70), width=2)
    cv.img.paste(layer, (0, 0), layer)


def coffee_ring(cv, x, y, r, seed):
    rnd = random.Random(seed)
    layer = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    cx, cy = cv.p(x, y)
    R = cv.px(r)
    for k in range(3):
        rr = R * (1 - k * 0.012)
        ld.arc([cx - rr, cy - rr * 0.97, cx + rr, cy + rr * 0.97], rnd.uniform(0, 40),
               rnd.uniform(280, 350), fill=(120, 78, 40, 60), width=int(cv.px(0.5)))
    ld.ellipse([cx - R, cy - R * 0.97, cx + R, cy + R * 0.97], fill=(150, 100, 50, 14))
    layer = layer.filter(ImageFilter.GaussianBlur(cv.px(0.25)))
    cv.img.paste(layer, (0, 0), layer)


def age(img, seed, amount=1.0, tint=(228, 208, 158)):
    """Terk edilmiş hastane: sararma, kir lekeleri, kenar kararması, benekler."""
    rnd = random.Random(seed)
    w, h = img.size
    grime = Image.new("L", (max(1, w // 16), max(1, h // 16)), 0)
    gd = ImageDraw.Draw(grime)
    for _ in range(int(12 * amount)):
        cx, cy = rnd.uniform(0, grime.width), rnd.uniform(0, grime.height)
        r = rnd.uniform(2, 12)
        gd.ellipse([cx - r, cy - r, cx + r, cy + r], fill=rnd.randint(10, int(34 * amount) + 10))
    grime = grime.filter(ImageFilter.GaussianBlur(3)).resize((w, h), Image.BILINEAR)
    img = Image.composite(Image.new("RGB", (w, h), (110, 92, 58)), img, grime)

    edge = Image.new("L", (max(4, w // 10), max(4, h // 10)), 0)
    ImageDraw.Draw(edge).rectangle([2, 2, edge.width - 3, edge.height - 3], fill=255)
    edge = ImageOps.invert(edge.filter(ImageFilter.GaussianBlur(2.5))).resize((w, h), Image.BILINEAR)
    edge = edge.point(lambda v: int(v * 0.45 * amount))
    img = Image.composite(Image.new("RGB", (w, h), (140, 112, 66)), img, edge)

    # Seyrek, soluk benekler (koyu nokta noktalama işaretiyle karışmasın diye açık ve yumuşak)
    specks = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(specks)
    for _ in range(int(w * h / 60000 * amount)):
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        r = rnd.uniform(1.5, 4.0)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(120, 100, 64, rnd.randint(25, 60)))
    specks = specks.filter(ImageFilter.GaussianBlur(1.2))
    img.paste(specks, (0, 0), specks)
    return Image.blend(img, Image.new("RGB", (w, h), tint), 0.09 * amount)


def save_pair(front_cv, back_cv, name, seed, ghost=0.07):
    """Ön ve arka dokuyu kaydeder. Arkaya önün aynalanmış hafif izi (kâğıttan sızma) eklenir."""
    front = age(front_cv.finish(), seed)
    back = back_cv.finish(BACK_SCALE)
    mirror = ImageOps.mirror(front_cv.finish(BACK_SCALE)).resize(back.size)
    back = Image.blend(back, Image.composite(mirror, back, ImageOps.invert(mirror.convert("L"))
                                             .point(lambda v: 255 if v > 40 else 0)), ghost)
    back = age(back, seed + 1)
    front.save(os.path.join(OUT, name + "_Front.png"), optimize=True)
    back.save(os.path.join(OUT, name + "_Back.png"), optimize=True)


# =========================================================================== kenar şekilleri

def jagged(p0, p1, rnd, step=2.5, amp=1.0):
    """p0 -> p1 arası yırtık kenar (uçlar hariç ara noktalar)."""
    (x0, y0), (x1, y1) = p0, p1
    ln = math.hypot(x1 - x0, y1 - y0)
    n = max(1, int(ln / step))
    nx, ny = -(y1 - y0) / ln, (x1 - x0) / ln
    pts, drift = [], 0.0
    for i in range(1, n):
        t = i / n
        drift = drift * 0.6 + rnd.uniform(-amp, amp)
        o = drift + rnd.uniform(-amp, amp) * 0.5
        pts.append((x0 + (x1 - x0) * t + nx * o, y0 + (y1 - y0) * t + ny * o))
    return pts


def scissor(p0, p1, rnd, amp=0.5):
    """Makasla kesilmiş kenar: birkaç hafif kırılma."""
    (x0, y0), (x1, y1) = p0, p1
    ln = math.hypot(x1 - x0, y1 - y0)
    nx, ny = -(y1 - y0) / ln, (x1 - x0) / ln
    k = rnd.randint(1, 2)
    return [(x0 + (x1 - x0) * t + nx * o, y0 + (y1 - y0) * t + ny * o)
            for t, o in sorted((rnd.uniform(0.2, 0.8), rnd.uniform(-amp, amp)) for _ in range(k))]


def cut_rect(w, h, rnd, amp=0.6):
    c = [(rnd.uniform(0, amp), rnd.uniform(0, amp)), (w - rnd.uniform(0, amp), rnd.uniform(0, amp)),
         (w - rnd.uniform(0, amp), h - rnd.uniform(0, amp)), (rnd.uniform(0, amp), h - rnd.uniform(0, amp))]
    out = []
    for i in range(4):
        out.append(c[i])
        out += scissor(c[i], c[(i + 1) % 4], rnd)
    return out


# =========================================================================== geometri

def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
               for i in range(len(poly)))


def clean(poly, eps=1e-7):
    out = []
    for p in poly:
        if not out or abs(p[0] - out[-1][0]) > eps or abs(p[1] - out[-1][1]) > eps:
            out.append(p)
    if len(out) > 1 and abs(out[0][0] - out[-1][0]) <= eps and abs(out[0][1] - out[-1][1]) <= eps:
        out.pop()
    return out


def clip_half(poly, inside, inter):
    out = []
    for i in range(len(poly)):
        a, b = poly[i - 1], poly[i]
        ia, ib = inside(a), inside(b)
        if ib:
            if not ia:
                out.append(inter(a, b))
            out.append(b)
        elif ia:
            out.append(inter(a, b))
    return out


def clip_rect(poly, x0, y0, x1, y1):
    def ix(xc):
        return lambda a, b: (xc, a[1] + (b[1] - a[1]) * (xc - a[0]) / (b[0] - a[0]))

    def iy(yc):
        return lambda a, b: (a[0] + (b[0] - a[0]) * (yc - a[1]) / (b[1] - a[1]), yc)

    for inside, inter in ((lambda p: p[0] >= x0, ix(x0)), (lambda p: p[0] <= x1, ix(x1)),
                          (lambda p: p[1] >= y0, iy(y0)), (lambda p: p[1] <= y1, iy(y1))):
        poly = clip_half(poly, inside, inter)
        if not poly:
            return []
    return clean(poly)


def triangulate(poly):
    """Kulak kırpma; poly pozitif alanlı (area2 > 0) olmalı."""
    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

    def inside(p, a, b, c):
        return cross(a, b, p) > 1e-9 and cross(b, c, p) > 1e-9 and cross(c, a, p) > 1e-9

    idx = list(range(len(poly)))
    tris = []
    guard = 0
    while len(idx) > 3 and guard < 10000:
        guard += 1
        n = len(idx)
        found = False
        for i in range(n):
            a, b, c = poly[idx[i - 1]], poly[idx[i]], poly[idx[(i + 1) % n]]
            if cross(a, b, c) <= 1e-9:
                continue
            if any(inside(poly[j], a, b, c) for j in idx if j not in (idx[i - 1], idx[i], idx[(i + 1) % n])):
                continue
            tris.append((idx[i - 1], idx[i], idx[(i + 1) % n]))
            idx.pop(i)
            found = True
            break
        if not found:   # yalnızca dejenere (doğrusal) noktalar kaldı
            k = min(range(n), key=lambda i: abs(cross(poly[idx[i - 1]], poly[idx[i]], poly[idx[(i + 1) % n]])))
            idx.pop(k)
    if len(idx) == 3:
        tris.append(tuple(idx))
    return tris


def interp(breaks, v):
    if not breaks:
        return 0.0
    if v <= breaks[0][0]:
        return breaks[0][1]
    for (p0, h0), (p1, h1) in zip(breaks, breaks[1:]):
        if v <= p1:
            return h0 + (h1 - h0) * (v - p0) / (p1 - p0)
    return breaks[-1][1]


def write_paper_obj(name, outline, sheet_w, sheet_h, mat, edge_rgb, hbreaks=(), vbreaks=(), mtl=None):
    """outline: belge düzleminde (mm, sol üst başlangıç, y aşağı) kâğıt çevresi.
    hbreaks/vbreaks: [(konum, yükseklik mm)] - kat çizgileri; aralarda yüzey düzlemseldir.
    UV tam kâğıda göredir (sheet_w x sheet_h), pivot parçanın sınır kutusunun ortasıdır."""
    outline = clean(outline)
    if area2(outline) < 0:
        outline = outline[::-1]
    xs_all = [p[0] for p in outline]
    ys_all = [p[1] for p in outline]
    cx, cy = (min(xs_all) + max(xs_all)) / 2, (min(ys_all) + max(ys_all)) / 2
    hb, vb = list(hbreaks), list(vbreaks)
    t = THICK_MM / 2

    xs = sorted({min(xs_all) - 1, max(xs_all) + 1} | {p for p, _ in vb[1:-1]})
    ys = sorted({min(ys_all) - 1, max(ys_all) + 1} | {p for p, _ in hb[1:-1]})
    inner_x = {p for p, _ in vb[1:-1]}
    inner_y = {p for p, _ in hb[1:-1]}

    def height(x, y):
        return interp(hb, y) + interp(vb, x)

    def P(x, y, z):
        # Önden (+Y) bakan, üstü +Z olan izleyicinin sağı -X'tir.
        return (-(x - cx) / 1000, z / 1000, (cy - y) / 1000)

    verts, uvs, norms, faces = [], [], [], []

    def face(part, corners, want):
        p = [c[0] for c in corners]
        e1 = [p[1][i] - p[0][i] for i in range(3)]
        e2 = [p[2][i] - p[0][i] for i in range(3)]
        n = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]
        if sum(n[i] * want[i] for i in range(3)) < 0:
            corners = corners[::-1]
            n = [-v for v in n]
        ln = math.sqrt(sum(v * v for v in n)) or 1
        norms.append(tuple(v / ln for v in n))
        idx = []
        for pos, uv in corners:
            verts.append(pos)
            uvs.append(uv)
            idx.append((len(verts), len(uvs), len(norms)))
        faces.append((part, idx))

    def on_inner(a, b):
        return any(abs(a[0] - v) < 1e-6 and abs(b[0] - v) < 1e-6 for v in inner_x) or \
               any(abs(a[1] - v) < 1e-6 and abs(b[1] - v) < 1e-6 for v in inner_y)

    for i in range(len(xs) - 1):
        for j in range(len(ys) - 1):
            cell = clip_rect(outline, xs[i], ys[j], xs[i + 1], ys[j + 1])
            if len(cell) < 3 or abs(area2(cell)) < 1e-6:
                continue
            if area2(cell) < 0:
                cell = cell[::-1]
            for tri in triangulate(cell):
                pts = [cell[k] for k in tri]
                face("Front", [(P(x, y, height(x, y) + t), (x / sheet_w, 1 - y / sheet_h)) for x, y in pts],
                     (0, 1, 0))
                face("Back", [(P(x, y, height(x, y) - t), (1 - x / sheet_w, 1 - y / sheet_h)) for x, y in pts],
                     (0, -1, 0))
            for k in range(len(cell)):
                a, b = cell[k], cell[(k + 1) % len(cell)]
                if on_inner(a, b):
                    continue
                dx, dy = b[0] - a[0], b[1] - a[1]
                out_doc = (dy, -dx)                      # pozitif alanlı çokgende dışarısı
                want = (-out_doc[0], 0, -out_doc[1])     # belge düzleminden OBJ'ye
                ha, hb_ = height(*a), height(*b)
                face("Edge", [(P(a[0], a[1], ha + t), (0, 1)), (P(a[0], a[1], ha - t), (0, 0)),
                              (P(b[0], b[1], hb_ - t), (1, 0)), (P(b[0], b[1], hb_ + t), (1, 1))], want)

    mtl = mtl or name
    with open(os.path.join(OUT, name + ".obj"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {name} - procedurally generated (Tools/generate_story_documents.py)\n")
        f.write(f"mtllib {mtl}.mtl\n")
        f.write(f"g {name}\n")
        for v in verts:
            f.write("v %.6f %.6f %.6f\n" % v)
        for uv in uvs:
            f.write("vt %.5f %.5f\n" % uv)
        for n in norms:
            f.write("vn %.5f %.5f %.5f\n" % n)
        for part in ("Front", "Back", "Edge"):
            f.write(f"usemtl {mat}_{part}\n")
            for p, idx in faces:
                if p == part:
                    f.write("f " + " ".join("%d/%d/%d" % i for i in idx) + "\n")
    return len([1 for p, _ in faces if p == "Front"])


def write_mtl(name, mat, edge_rgb):
    with open(os.path.join(OUT, name + ".mtl"), "w", encoding="utf-8", newline="\n") as f:
        for part in ("Front", "Back"):
            f.write(f"newmtl {mat}_{part}\nKd 1.00 1.00 1.00\nKa 0.10 0.10 0.10\n"
                    f"Ks 0.04 0.04 0.04\nNs 8\nmap_Kd {mat}_{part}.png\n\n")
        r, g, b = (c / 255 for c in edge_rgb)
        f.write(f"newmtl {mat}_Edge\nKd {r:.2f} {g:.2f} {b:.2f}\nKa 0.10 0.10 0.10\n"
                f"Ks 0.04 0.04 0.04\nNs 8\n")


# =========================================================================== gazete arka yüzü

def news_back(w, h, seed, ink=NEWS_INK):
    """Kupürün arkası: başka bir sayfadan kesilmiş, kenarlardan taşan alakasız haberler."""
    NEWS_INK = ink  # noqa: N806 - bu fonksiyonda yerel mürekkep
    cv = Canvas(w, h, NEWS_PAPER, ppm_for(w, h))
    rnd = random.Random(seed)
    col_w, gut = 44.0, 4.0
    fb, fh = cv.f(F_NEWS, 2.7), cv.f(F_NEWS_B, 3.6)
    x = -rnd.uniform(8, 30)
    while x < w:
        y = -rnd.uniform(2, 14)
        items = NEWS_FILLER[:]
        rnd.shuffle(items)
        for title, body in items * 2:
            if y > h:
                break
            if title.isupper():
                cv.rect(x, y, x + col_w, y + 0.4, fill=NEWS_INK)
                y += 1.2
            y += 4.0
            cv.text(x, y, title, fh, NEWS_INK)
            y += 4.2
            for words, last in wrap_words(cv, body, fb, col_w):
                draw_line_justified(cv, x, y, words, fb, col_w, not last, NEWS_INK)
                y += 3.4
            y += 2.0
        cv.line([(x + col_w + gut / 2, 0), (x + col_w + gut / 2, h)], (90, 86, 80), 0.15)
        x += col_w + gut
    return cv


def news_header(cv, x0, x1, y, parts, size=2.4):
    f = cv.f(F_NEWS_B, size)
    cv.text(x0, y, parts[0], f, NEWS_INK)
    if len(parts) == 3:
        cv.text((x0 + x1) / 2, y, parts[1], cv.f(F_NEWS, size), NEWS_INK, anchor="ms")
    cv.text(x1, y, parts[-1], cv.f(F_NEWS, size), NEWS_INK, anchor="rs")
    cv.rect(x0, y + 1.2, x1, y + 1.5, fill=NEWS_INK)
    cv.rect(x0, y + 1.9, x1, y + 2.0, fill=NEWS_INK)


def headline(cv, x, y, text, width, size, fill=NEWS_INK, leading=1.12, max_lines=None):
    """max_lines verilirse başlık o kadar satıra sığana dek küçültülür."""
    if max_lines:
        while size > 4 and len(wrap_words(cv, text, cv.f(F_HEAD, size), width)) > max_lines:
            size -= 0.2
    f = cv.f(F_HEAD, size)
    for words, _ in wrap_words(cv, text, f, width):
        y += size * leading
        cv.text(x, y, " ".join(words), f, fill)
    return y


def body_lines(cv, paras, fnt, width, indent=2.5):
    out = []
    for p in paras:
        for k, (words, last) in enumerate(wrap_words(cv, p, fnt, width, indent)):
            out.append((words, last, k == 0))
        out.append(None)    # paragraf arası
    return out[:-1]


# =========================================================================== belgeler

def gazete_meridian_ovgu():
    name, doc = "Gazete_MeridianOvgu", MERIDIAN_OVGU
    W, H = 132.0, 196.0
    M = 6.0
    cv = Canvas(W, H, NEWS_PAPER, ppm_for(W, H))
    news_header(cv, M, W - M, M + 2.5, doc["header"])
    y = headline(cv, M, M + 6, doc["headline"], W - 2 * M, 8.6, max_lines=1)
    y += 2.0
    fi = cv.f(F_NEWS_I, 3.6)
    for words, _ in wrap_words(cv, doc["deck"], fi, W - 2 * M):
        y += 4.4
        cv.text(M, y, " ".join(words), fi, NEWS_INK)
    y += 3.0

    ph = 50.0

    def building(d, s):
        S = lambda *v: [c * s for c in v]
        d.rectangle(S(0, 0, W, ph), fill=228)
        d.polygon(S(0, 30, 20, 22, 46, 27, 75, 19, 120, 26, W, 22, W, ph, 0, ph), fill=196)
        d.rectangle(S(14, 14, 106, 41), fill=150)
        d.rectangle(S(14, 12, 106, 15), fill=95)
        for row in range(3):
            for col in range(11):
                d.rectangle(S(18 + col * 8, 18 + row * 7, 22 + col * 8, 22 + row * 7), fill=70)
        d.rectangle(S(50, 31, 70, 41), fill=40)
        d.polygon(S(44, 31, 76, 31, 72, 28, 48, 28), fill=110)
        for tx in (4, 9, 108, 114):
            d.polygon(S(tx, 42, tx + 3, 26, tx + 6, 42), fill=60)
        d.rectangle(S(0, 41, W, ph), fill=175)
        d.polygon(S(54, 41, 66, 41, 74, ph, 46, ph), fill=205)

    cv.rect(M - 0.3, y - 0.3, W - M + 0.3, y + ph + 0.3, outline=NEWS_INK, width=0.2)
    halftone(cv, M, y, W - 2 * M, ph, building)
    y += ph + 1.5
    fc = cv.f(F_NEWS_I, 2.6)
    for words, _ in wrap_words(cv, doc["caption"], fc, W - 2 * M):
        y += 3.0
        cv.text(M, y, " ".join(words), fc, NEWS_INK)
    y += 2.5
    cv.rect(M, y, W - M, y + 0.2, fill=NEWS_INK)

    col_w = (W - 2 * M - 5) / 2
    fb = cv.f(F_NEWS, 3.05)
    lead = 3.85
    lines = body_lines(cv, doc["body"], fb, col_w)
    ad_h = 8 + 4.0 * (len(doc["ad"]) - 1)
    top = y + 1.0
    # sütunları dengele: metin + ilan iki sütuna yaklaşık eşit bölünsün
    total = sum(lead if ln else 1.4 for ln in lines) + ad_h + 3
    split = min(H - M, top + total / 2 + lead)
    col, yy, col1_end = 0, top, top
    for ln in lines:
        limit = split if col == 0 else H - M - ad_h - 3
        if ln is not None and yy + lead > limit:
            if col == 1:
                print("  UYARI: Gazete_MeridianOvgu metni sığmadı")
                break
            col, yy, col1_end = 1, top, yy
        x = M + col * (col_w + 5)
        if ln is None:
            if yy > top:
                yy += 1.4
            continue
        words, last, first = ln
        yy += lead
        ind = 2.5 if first else 0
        draw_line_justified(cv, x + ind, yy, words, fb, col_w - ind, not last, NEWS_INK)
    if col == 0:
        col1_end, yy = yy, top
    # gönüllü ilanı ikinci sütunun metninin hemen altında; kupür içeriğe göre kısaltılır
    ax0, ay0, ax1 = M + col_w + 5, yy + 4.0, W - M
    ay1 = ay0 + ad_h
    H = max(col1_end, ay1) + M
    cv.img = cv.img.crop((0, 0, cv.img.width, round(H * cv.k)))
    cv.d = ImageDraw.Draw(cv.img, "RGBA")
    cv.h = H
    cv.line([(M + col_w + 2.5, top + 1), (M + col_w + 2.5, H - M)], (80, 76, 70), 0.15)
    cv.rect(ax0, ay0, ax1, ay1, outline=NEWS_INK, width=0.5)
    cv.rect(ax0 + 1, ay0 + 1, ax1 - 1, ay1 - 1, outline=NEWS_INK, width=0.15)
    cv.text((ax0 + ax1) / 2, ay0 + 6.4, doc["ad"][0], cv.f(F_SANS_B, 4.2), NEWS_INK, anchor="ms")
    ya = ay0 + 6.4
    for s in doc["ad"][1:]:
        ya += 4.0
        fnt = cv.f(F_NEWS_B, 3.0) if s.startswith("Başvuru") or s.startswith("Hastanesi") else cv.f(F_NEWS, 3.0)
        cv.text(ax0 + 3, ya, s, fnt, NEWS_INK)

    back = news_back(W, H, 11)
    save_pair(cv, back, name, 101)
    rnd = random.Random(1)
    tris = write_paper_obj(name, cut_rect(W, H, rnd), W, H, name, NEWS_PAPER)
    write_mtl(name, name, NEWS_PAPER)
    return name, tris


def nobet_defteri():
    name, doc = "NobetDefteri_Sayfa", NOBET_DEFTERI
    W, H = 148.0, 204.0
    paper = (240, 237, 224)
    cv = Canvas(W, H, paper, ppm_for(W, H))
    margin, top, gap = 20.0, 26.0, 8.0
    cv.text(margin, 12.5, doc["header"], cv.f(F_SANS_B, 3.2), (70, 90, 120))
    cv.text(W - 8, 12.5, "Sayfa " + doc["page"], cv.f(F_SANS_B, 2.6), (90, 110, 140), anchor="rs")
    cv.text(margin, 19.5, "Nöbetçi:", cv.f(F_SANS_B, 2.6), (90, 110, 140))
    hand_lines(cv, margin + 13, 19.8, [doc["sign"]], F_HAND_ILSE, 3.8, 8, INK_ILSE, 5)
    y = top
    while y < H - 6:
        cv.line([(4, y), (W, y)], (150, 175, 205), 0.2)
        y += gap
    cv.line([(margin - 3, 0), (margin - 3, H)], (205, 110, 110), 0.3)

    f = cv.f(F_HAND_ILSE, 4.1)
    rnd = random.Random(7)
    row = 1
    for when, text in doc["entries"]:
        base = top + row * gap - 1.6
        if text is None:
            hand_lines(cv, margin, base, [when], F_HAND_ILSE, 4.1, gap, INK_ILSE, 70 + row)
            x = margin + cv.tw(when, f) + 0.6
            pts = [(x, base - 1.0)]
            for k in range(1, 9):
                pts.append((x + k * 2.6 + rnd.uniform(-0.3, 0.3), base - 1.0 + k * k * 0.32 + rnd.uniform(-0.2, 0.2)))
            cv.line(pts, INK_ILSE + (220,), 0.35)
            break
        lines = [ " ".join(w) for w, _ in wrap_words(cv, text, f, W - margin - 8, cv.tw(when + "  ", f))]
        lines[0] = when + "  " + lines[0]
        hand_lines(cv, margin, base, lines, F_HAND_ILSE, 4.1, gap, INK_ILSE, 70 + row)
        row += len(lines)
        if when[:2].isdigit() and "." in when[:5] and not when.startswith("14.03"):
            row += 1    # tarihli kayıtlar arasında bir satır boşluk
    coffee_ring(cv, 112, 168, 15, 3)
    fold_shade(cv, [("v", W * 0.52)])

    back = Canvas(W, H, paper, ppm_for(W, H))
    y = top
    while y < H - 6:
        back.line([(0, y), (W - 4, y)], (150, 175, 205), 0.2)
        y += gap
    back.line([(W - margin + 3, 0), (W - margin + 3, H)], (205, 110, 110), 0.3)
    save_pair(cv, back, name, 202, ghost=0.12)

    rnd = random.Random(2)
    left = [(0.0, H)] + [(x, y) for y, x in [(p[1], p[0]) for p in jagged((0, H), (0, 0), rnd, 2.0, 0.7)]] + [(0.0, 0.0)]
    left = [(abs(x) + 0.8, y) for x, y in left]
    outline = [(W, 0), (W, H)] + left
    tris = write_paper_obj(name, outline, W, H, name, paper,
                           vbreaks=[(0, 0.0), (W * 0.52, 1.6), (W, 0.0)])
    write_mtl(name, name, paper)
    return name, tris


def gazete_denetci_kayip():
    name, doc = "Gazete_DenetciKayip", DENETCI_KAYIP
    W = 80.0
    M = 5.0
    fb = None
    # önce yüksekliği bul
    tmp = Canvas(W, 10, NEWS_PAPER, PX_PER_MM)
    fb_t = tmp.f(F_NEWS, 3.1)
    lead = 3.9
    n_lines = sum(len(wrap_words(tmp, p, fb_t, W - 2 * M, 2.5)) for p in doc["body"])
    hl_lines = len(wrap_words(tmp, doc["headline"], tmp.f(F_HEAD, 6.2), W - 2 * M))
    photo_y = M + 6 + hl_lines * 6.2 * 1.12 + 3 + n_lines * lead + (len(doc["body"]) - 1) * 1.4 + 4
    photo_h = 36.0
    H = photo_y + photo_h + 4

    cv = Canvas(W, H, NEWS_PAPER, ppm_for(W, H))
    fb = cv.f(F_NEWS, 3.1)
    news_header(cv, M, W - M, M + 2.5, doc["header"])
    y = headline(cv, M, M + 5, doc["headline"], W - 2 * M, 6.2) + 2.5
    for ln in body_lines(cv, doc["body"], fb, W - 2 * M):
        if ln is None:
            y += 1.4
            continue
        words, last, first = ln
        y += lead
        ind = 2.5 if first else 0
        draw_line_justified(cv, M + ind, y, words, fb, W - 2 * M - ind, not last, NEWS_INK)

    # Fotoğraf: Scene01 tablo bulmacasındaki Foto_Tatil'in erkeği (kaynak resim Tools/Kaynak/Fotograflar/Tatil.webp).
    # Kırpma saçın tepesini fotoğrafın üst şeridine koyar; alt yarı yırtık olduğu için yüz hiç görünmez.
    src_img = Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "Kaynak", "Fotograflar", "Tatil.webp"))
    crop = src_img.convert("L").crop((215, 170, 705, 422))
    crop = ImageOps.autocontrast(crop, cutoff=1).point(lambda v: int(255 * (v / 255) ** 0.6))   # gökyüzü baskıda çok koyu kalmasın
    portrait = crop

    cv.rect(M - 0.3, photo_y - 0.3, W - M + 0.3, photo_y + photo_h + 0.3, outline=NEWS_INK, width=0.2)
    halftone(cv, M, photo_y, W - 2 * M, photo_h, portrait)
    cv.text(M, photo_y + photo_h + 3.0, "Dr. Daniel Ashford (Fotoğraf: aile arşivi)", cv.f(F_NEWS_I, 2.5), NEWS_INK)

    # Arka sayfanın baskısı soluk; kurşun kalem notu üstünde okunur kalsın diye altı silik
    back = news_back(W, H, 23, ink=(128, 122, 112))
    wash = Image.new("RGBA", back.img.size, (0, 0, 0, 0))
    ImageDraw.Draw(wash).rounded_rectangle([back.p(4, 12), back.p(W - 3, 44)], radius=back.px(4),
                                           fill=NEWS_PAPER + (170,))
    wash = wash.filter(ImageFilter.GaussianBlur(back.px(2)))
    back.img.paste(wash, (0, 0), wash)
    hand_lines(back, 8, 22, doc["pencil"], F_HAND_HANA, 4.2, 7.5, (62, 62, 70), 9, wobble=1.4)
    save_pair(cv, back, name, 303)

    # Alt kenar yırtık: fotoğrafın yalnızca üst şeridi (saçın tepesi) kalır.
    rnd = random.Random(3)
    ty0, ty1 = photo_y + 7.5, photo_y + 11.5
    top = cut_rect(W, 10, rnd)[:2]
    outline = [top[0]] + scissor(top[0], (W - 0.3, 0.4), rnd) + [(W - 0.3, 0.4), (W - 0.5, ty1)]
    outline += jagged((W - 0.5, ty1), (0.4, ty0), rnd, 2.2, 1.3)
    outline += [(0.4, ty0)] + scissor((0.4, ty0), top[0], rnd)
    tris = write_paper_obj(name, outline, W, H, name, NEWS_PAPER)
    write_mtl(name, name, NEWS_PAPER)
    return name, tris


def mektup():
    doc = MEKTUP
    W, H = 140.0, 182.0
    paper = (238, 235, 222)
    cv = Canvas(W, H, paper, ppm_for(W, H))
    # Güvenlik Birimi not kâğıdı başlığı
    cv.rect(10, 9, 14, 16, fill=(40, 60, 90))
    cv.text(17, 13.2, "MERIDIAN", cv.f(F_SANS_B, 3.6), (40, 60, 90))
    cv.text(17, 17.0, "GÜVENLİK BİRİMİ · DAHİLİ 101", cv.f(F_SANS_B, 2.2), (90, 105, 125))
    cv.rect(10, 20, W - 10, 20.25, fill=(120, 135, 155))
    hand_lines(cv, W - 30, 32, [doc["date"]], F_HAND_KESSLER, 5.0, 8, INK_BLUE, 1)

    lead, y = 8.4, 42.0
    tears = []
    for gi, group in enumerate(doc["pieces"]):
        hand_lines(cv, 14, y, group, F_HAND_KESSLER, 5.2, lead, INK_BLUE, 10 + gi, wobble=1.1)
        y += len(group) * lead
        if gi < len(doc["pieces"]) - 1:
            tears.append(y - lead + 4.3)
            y += 5.0
    fold_shade(cv, [("h", H * 0.5), ("v", W * 0.5)])

    back = Canvas(W, H, paper, ppm_for(W, H))
    save_pair(cv, back, "Mektup", 404, ghost=0.1)

    rnd = random.Random(4)
    tear_lines = []
    for ty in tears:
        a = (-0.2, ty + rnd.uniform(-1.5, 1.5))
        b = (W + 0.2, ty + rnd.uniform(-1.5, 1.5))
        tear_lines.append([a] + jagged(a, b, rnd, 2.0, 1.1) + [b])
    corners = cut_rect(W, H, rnd, 0.3)
    tl, tr, br, bl = corners[0], (W - 0.2, 0.2), (W - 0.2, H - 0.2), (0.2, H - 0.2)
    bounds = [[tl, tr]] + [ln for ln in tear_lines] + [[bl, br]]
    hb = [(0, 0.0), (H * 0.5, 1.4), (H, 0.0)]
    vb = [(0, 0.0), (W * 0.5, -1.0), (W, 0.0)]
    out = []
    for i in range(3):
        upper, lower = bounds[i], bounds[i + 1]
        # üst sınır soldan sağa, alt sınır sağdan sola
        poly = upper + lower[::-1]
        if i > 0:      # yırtık çizginin uçları kenara taşar: kâğıt sınırına kırp
            pass
        poly = clip_rect(poly, 0.0, 0.0, W, H)
        name = f"Mektup_Parca{i + 1}"
        out.append((name, write_paper_obj(name, poly, W, H, "Mektup", paper, hb, vb, mtl="Mektup")))
    write_mtl("Mektup", "Mektup", paper)
    return out


def typewriter(cv, x, y, tokens, size, rnd, max_chars, lead, redact_color=(16, 16, 18)):
    """Daktilo: harf harf, hafif kaymalı ve mürekkep yoğunluğu değişen; [[...]] siyah bant."""
    f = cv.f(F_TYPE_B, size)
    adv = cv.tw("M", f)
    lines, cur, n = [], [], 0
    for tok in tokens:
        ln = len(tok[1])
        if cur and n + 1 + ln > max_chars:
            lines.append(cur)
            cur, n = [], 0
        cur.append(tok)
        n += ln + (1 if n else 0)
    if cur:
        lines.append(cur)
    for li, line in enumerate(lines):
        cx = x
        yy = y + li * lead
        for ti, (red, s) in enumerate(line):
            if ti and not (not red and s[0] in ".,;:)" and line[ti - 1][0]):
                cx += adv       # sansür bandından sonraki noktalama bitişik yazılır
            if red:
                w = len(s) * adv
                pts = [(cx - 0.4, yy - size * 0.82)]
                for k in range(1, 6):
                    pts.append((cx + w * k / 5, yy - size * 0.82 + rnd.uniform(-0.25, 0.25)))
                pts += [(cx + w + 0.4, yy + size * 0.25)]
                for k in range(4, 0, -1):
                    pts.append((cx + w * k / 5, yy + size * 0.25 + rnd.uniform(-0.25, 0.25)))
                pts.append((cx - 0.4, yy + size * 0.25))
                cv.poly(pts, redact_color)
                cx += w
                continue
            for ch in s:
                g = rnd.randint(18, 62)
                cv.text(cx + rnd.uniform(-0.05, 0.05), yy + rnd.uniform(-0.12, 0.12), ch, f,
                        (g, g, g + 6, rnd.randint(205, 255)))
                cx += adv
    return y + len(lines) * lead


def tokenize(text):
    toks = []
    for part in re.split(r"(\[\[.*?\]\])", text):
        if part.startswith("[["):
            toks.append((True, part[2:-2]))
        else:
            toks += [(False, w) for w in part.split()]
    return toks


def voss_rapor():
    name, doc = "Voss_AraRapor", VOSS_RAPOR
    W, H = 210.0, 297.0
    paper = (236, 233, 224)
    cv = Canvas(W, H, paper, ppm_for(W, H))
    rnd = random.Random(55)
    M = 22.0
    size, lead = 3.9, 5.6
    adv = cv.tw("M", cv.f(F_TYPE_B, size))
    max_chars = int((W - 2 * M) / adv)

    cv.text(W / 2, 24, doc["head"][0], cv.f(F_TYPE_B, 5.0), (30, 30, 34), anchor="ms")
    cv.text(W / 2, 31, doc["head"][1], cv.f(F_TYPE_B, 4.2), (30, 30, 34), anchor="ms")
    cv.rect(M, 35, W - M, 35.35, fill=(40, 40, 44))
    y = 45
    for k, v in doc["fields"]:
        y = typewriter(cv, M, y, [(False, f"{k:<7}:")] + tokenize(v), size, rnd, max_chars, lead)
    cv.rect(M, y - 1.5, W - M, y - 1.2, fill=(40, 40, 44))
    y += 6
    for p in doc["paras"]:
        if p == doc["paras"][-1]:
            y += 4
        y = typewriter(cv, M, y, tokenize(p), size, rnd, max_chars, lead) + 3.2
    y += 10
    hand_lines(cv, M + 4, y, [doc["sign"]], F_SIGN, 8.0, 8, (24, 30, 70), 8, wobble=3)
    cv.line([(M, y + 4), (M + 52, y + 4)], (60, 60, 64), 0.2)
    typewriter(cv, M, y + 10, tokenize(doc["name"]), size, rnd, max_chars, lead)
    typewriter(cv, M, H - 20, tokenize(doc["dist"]), 3.0, rnd, 99, lead)
    cv.stamp(W - 30, 14, "GİZLİ", F_SANS_B, 8, STAMP_RED, 10)
    cv.stamp(W - 58, y + 6, "LAZARUS", F_SANS_B, 6.5, STAMP_RED, -6, alpha=150)
    fold_shade(cv, [("h", H / 3), ("h", H * 2 / 3)])

    back = Canvas(W, H, paper, ppm_for(W, H))
    back.text(W / 2, H / 6 + 6, "BAŞ ARAŞTIRMACI — ŞAHSEN", back.f(F_TYPE_B, 4.0), (60, 60, 66), anchor="ms")
    save_pair(cv, back, name, 505, ghost=0.1)

    rnd = random.Random(5)
    outline = cut_rect(W, H, rnd, 0.3)
    tris = write_paper_obj(name, outline, W, H, name, paper,
                           hbreaks=[(0, 0.0), (H / 3, 2.6), (H * 2 / 3, 0.0), (H, 2.6)])
    write_mtl(name, name, paper)
    return name, tris


def gazete_hastane_kapatildi():
    name, doc = "Gazete_HastaneKapatildi", HASTANE_KAPATILDI
    W, M = 84.0, 5.0
    tmp = Canvas(W, 10, NEWS_PAPER, PX_PER_MM)
    lead = 3.9
    n_lines = sum(len(wrap_words(tmp, p, tmp.f(F_NEWS, 3.1), W - 2 * M, 2.5)) for p in doc["body"])
    hl_lines = len(wrap_words(tmp, doc["headline"], tmp.f(F_HEAD, 6.4), W - 2 * M))
    H = M + 6 + hl_lines * 6.4 * 1.12 + 3 + n_lines * lead + (len(doc["body"]) - 1) * 1.4 + 6

    cv = Canvas(W, H, NEWS_PAPER, ppm_for(W, H))
    fb = cv.f(F_NEWS, 3.1)
    news_header(cv, M, W - M, M + 2.5, doc["header"])
    y = headline(cv, M, M + 5, doc["headline"], W - 2 * M, 6.4) + 2.5
    for ln in body_lines(cv, doc["body"], fb, W - 2 * M):
        if ln is None:
            y += 1.4
            continue
        words, last, first = ln
        y += lead
        ind = 2.5 if first else 0
        draw_line_justified(cv, M + ind, y, words, fb, W - 2 * M - ind, not last, NEWS_INK)

    back = news_back(W, H, 37)
    save_pair(cv, back, name, 606)
    rnd = random.Random(6)
    tris = write_paper_obj(name, cut_rect(W, H, rnd), W, H, name, NEWS_PAPER)
    write_mtl(name, name, NEWS_PAPER)
    return name, tris



OIL = (22, 18, 14)
T_INK = (32, 34, 38)
T_PAPER = (238, 236, 226)
T_HI = (250, 196, 40)          # vurgu (sarı)
T_RED = (190, 38, 40)
T_GREEN = (70, 112, 82)
T_FUEL = (196, 140, 40)

# Paneldeki kontrollerin soldan sağa yeri (oyundaki panelin önden görünüşünden ölçüldü):
# üst sıra devir ve sıcaklık göstergesi + ön ısıtma lambası, alt sıra POMPA, ISITMA, SOĞUTMA, MARŞ.
PANEL_SWITCH_X = (0.10, 0.34, 0.59)
PANEL_BUTTON_X = 0.87
PANEL_GAUGE_X = (0.12, 0.41)
PANEL_LAMP_X = 0.74


def oil_smudges(cv, seed, blots):
    """Yağ izleri: kâğıda emilmiş koyu, kenarı yumuşak lekeler."""
    rnd = random.Random(seed)
    layer = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    for x, y, r, a in blots:
        for _ in range(7):
            cx, cy = cv.p(x + rnd.uniform(-r, r) * 0.5, y + rnd.uniform(-r, r) * 0.5)
            rr = cv.px(r * rnd.uniform(0.35, 0.8))
            ld.ellipse([cx - rr, cy - rr * rnd.uniform(0.6, 1.0), cx + rr, cy + rr], fill=OIL + (a,))
    layer = layer.filter(ImageFilter.GaussianBlur(cv.px(1.4)))
    cv.img.paste(layer, (0, 0), layer)


def fingerprint(cv, x, y, r, angle, seed, alpha=70):
    """Yağlı parmak izi: iç içe kırık yaylar."""
    rnd = random.Random(seed)
    s = int(cv.px(r * 2.6))
    layer = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    c = s / 2
    w = max(1, int(cv.px(0.32)))
    for k in range(1, 14):
        rr = cv.px(r) * k / 13
        a0 = rnd.uniform(0, 60)
        ld.arc([c - rr * 0.78, c - rr, c + rr * 0.78, c + rr], a0, a0 + rnd.uniform(220, 330),
               fill=OIL + (alpha,), width=w)
    layer = layer.rotate(angle, resample=Image.BICUBIC).filter(ImageFilter.GaussianBlur(cv.px(0.12)))
    cx, cy = cv.p(x, y)
    cv.img.paste(layer, (int(cx - s / 2), int(cy - s / 2)), layer)


# --------------------------------------------------------------------------- piktogram yardımcıları

def circ(cv, x, y, r, fill=None, outline=None, w=0.3):
    cv.d.ellipse([cv.p(x - r, y - r), cv.p(x + r, y + r)], fill=fill, outline=outline,
                 width=max(1, round(cv.px(w))) if outline else 0)


def glow(cv, x, y, r, color, alpha=170):
    layer = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(layer)
    cx, cy = cv.p(x, y)
    R = cv.px(r)
    ld.ellipse([cx - R, cy - R, cx + R, cy + R], fill=color + (alpha,))
    layer = layer.filter(ImageFilter.GaussianBlur(R * 0.35))
    cv.img.paste(layer, (0, 0), layer)


def quad(p0, p1, p2, n=18):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1]) for t in (i / n for i in range(n + 1))]


def arrow(cv, pts, color, w=0.8, head=2.4):
    """Çizgi + son uçta dolu üçgen ok başı."""
    (x0, y0), (x1, y1) = pts[-2], pts[-1]
    ln = math.hypot(x1 - x0, y1 - y0) or 1
    dx, dy = (x1 - x0) / ln, (y1 - y0) / ln
    base = (x1 - dx * head, y1 - dy * head)
    cv.line(pts[:-1] + [base], color, w)
    cv.poly([(x1, y1), (base[0] - dy * head * 0.55, base[1] + dx * head * 0.55),
             (base[0] + dy * head * 0.55, base[1] - dx * head * 0.55)], color)


def pip_badge(cv, x, y, n, r=6.2, bg=T_INK, fg=T_PAPER):
    """Adım rozeti: zar gibi n nokta (rakam yok)."""
    circ(cv, x, y, r, fill=bg)
    k = r * 0.46
    spots = {1: [(0, 0)], 2: [(-1, -1), (1, 1)], 3: [(-1, -1), (0, 0), (1, 1)],
             4: [(-1, -1), (1, -1), (-1, 1), (1, 1)], 5: [(-1, -1), (1, -1), (0, 0), (-1, 1), (1, 1)]}[n]
    for sx, sy in spots:
        circ(cv, x + sx * k, y + sy * k, r * 0.17, fill=fg)


def small_pips(cv, x, y, n, color, r=0.55):
    """Yan yana küçük noktalar (sıra işareti)."""
    for i in range(n):
        circ(cv, x + (i - (n - 1) / 2) * r * 2.6, y, r, fill=color)


def draw_panel(cv, x, y, w, h, up=(False, False, False), active=None, lamp=False, rpm=0.0, temp=0.0,
               marks=None, mark_color=T_INK):
    """Jeneratörün kontrol paneli, önden. up: anahtarlar açık mı; active: vurgulanan kontrol (0-2 anahtar, 3 marş);
    marks: [(kontrol, nokta sayısı)] panelin altına sıra noktaları."""
    cv.rect(x, y, x + w, y + h, fill=(70, 74, 80), outline=T_INK, width=0.45)
    cv.rect(x + 1.2, y + 1.2, x + w - 1.2, y + h - 1.2, fill=(196, 198, 190))

    def X(f):
        return x + w * (0.07 + 0.86 * f)

    gy, gr = y + h * 0.25, h * 0.14
    for gx, val in zip(PANEL_GAUGE_X, (rpm, temp)):
        cx = X(gx)
        circ(cv, cx, gy, gr, fill=(246, 244, 236), outline=T_INK, w=0.45)
        for k in range(7):
            a = math.radians(225 - k * 45)
            p0 = (cx + math.cos(a) * gr * 0.72, gy - math.sin(a) * gr * 0.72)
            p1 = (cx + math.cos(a) * gr * 0.92, gy - math.sin(a) * gr * 0.92)
            cv.line([p0, p1], T_RED if k == 6 else T_INK, 0.25)
        a = math.radians(225 - 270 * val)
        cv.line([(cx, gy), (cx + math.cos(a) * gr * 0.78, gy - math.sin(a) * gr * 0.78)], T_RED, 0.45)
        circ(cv, cx, gy, gr * 0.13, fill=T_INK)

    lx, lr = X(PANEL_LAMP_X), h * 0.1
    if lamp:
        glow(cv, lx, gy, lr * 3.2, (255, 150, 30), 200)
        circ(cv, lx, gy, lr, fill=(255, 196, 70), outline=T_INK, w=0.3)
        for k in range(8):
            a = math.radians(k * 45)
            cv.line([(lx + math.cos(a) * lr * 1.5, gy + math.sin(a) * lr * 1.5),
                     (lx + math.cos(a) * lr * 2.2, gy + math.sin(a) * lr * 2.2)], (220, 120, 20), 0.35)
    else:
        circ(cv, lx, gy, lr, fill=(110, 74, 34), outline=T_INK, w=0.3)

    sy = y + h * 0.74
    pw, ph = h * 0.17, h * 0.26
    for i, sx in enumerate(PANEL_SWITCH_X):
        cx = X(sx)
        if active == i:
            glow(cv, cx, sy - ph * 0.3, ph * 1.25, T_HI, 210)
        cv.rect(cx - pw / 2, sy - ph / 2, cx + pw / 2, sy + ph / 2, fill=(54, 56, 62), outline=T_INK, width=0.3)
        tip = (cx, sy - ph * 0.8) if up[i] else (cx, sy + ph * 0.62)
        cv.line([(cx, sy), tip], (176, 178, 182), 0.75)
        circ(cv, tip[0], tip[1], h * 0.055, fill=T_INK)
        if active == i:   # yukarı kaldır oku
            ax = cx + pw * 1.25
            arrow(cv, quad((ax, sy + ph * 0.45), (ax + pw * 0.9, sy - ph * 0.1), (ax + pw * 0.1, sy - ph * 0.95)),
                  T_INK, 0.6, 1.8)

    bx, br = X(PANEL_BUTTON_X), h * 0.13
    if active == 3:
        glow(cv, bx, sy, br * 2.4, T_HI, 210)
    circ(cv, bx, sy, br * 1.3, fill=(214, 170, 30), outline=T_INK, w=0.3)
    circ(cv, bx, sy, br, fill=T_RED, outline=T_INK, w=0.25)
    if active == 3:   # bas oku
        arrow(cv, [(bx + br * 2.6, sy - br * 3.2), (bx + br * 0.95, sy - br * 1.05)], T_INK, 0.7, 1.9)

    for idx, n in (marks or []):
        mx = X(PANEL_SWITCH_X[idx] if idx < 3 else PANEL_BUTTON_X)
        small_pips(cv, mx, y + h + 1.9, n, mark_color, r=0.7)


def draw_genset(cv, x, y, w, h, running=False, cough=False, cap_mark=False):
    """Jeneratörün yandan görünüşü: solda fan, ortada motor, egzoz, sağda panel; altta tank ve kızak."""
    base = y + h
    skid_t = base - h * 0.14
    cv.rect(x, skid_t, x + w, base, fill=(40, 42, 46))
    for k in range(int(w / 3.2) + 1):           # kızakta sarı-siyah şerit
        x0 = x + k * 3.2
        cv.poly([(x0, skid_t + 0.5), (min(x0 + 1.4, x + w), skid_t + 0.5),
                 (min(x0 + 0.6, x + w), base - 0.5), (max(x0 - 0.8, x), base - 0.5)], (214, 170, 30))
    tank_t = skid_t - h * 0.24
    cv.rect(x + w * 0.02, tank_t, x + w * 0.98, skid_t, fill=(52, 56, 60), outline=T_INK, width=0.3)

    # fan / radyatör
    rx0, rx1, rt = x + w * 0.03, x + w * 0.22, y + h * 0.18
    cv.rect(rx0, rt, rx1, tank_t, fill=(58, 92, 68), outline=T_INK, width=0.3)
    fcx, fcy, fr = (rx0 + rx1) / 2, (rt + tank_t) / 2, (rx1 - rx0) * 0.36
    circ(cv, fcx, fcy, fr, fill=(40, 44, 48), outline=T_INK, w=0.25)
    for k in range(3):
        a = math.radians(k * 120 + (25 if running else 0))
        cv.line([(fcx, fcy), (fcx + math.cos(a) * fr * 0.9, fcy + math.sin(a) * fr * 0.9)], (150, 154, 158), 0.5)
    if running:
        for k in range(2):
            rr = cv.px(fr * (1.25 + k * 0.28))
            c = cv.p(fcx, fcy)
            cv.d.arc([c[0] - rr, c[1] - rr, c[0] + rr, c[1] + rr], 200 + k * 20, 300 + k * 20,
                     fill=T_INK, width=max(1, round(cv.px(0.35))))

    # motor bloğu + egzoz
    ex0, ex1, et = x + w * 0.24, x + w * 0.66, y + h * 0.3
    cv.rect(ex0, et, ex1, tank_t, fill=T_GREEN, outline=T_INK, width=0.3)
    cv.rect(ex0 + w * 0.03, et - h * 0.07, ex1 - w * 0.03, et, fill=(150, 154, 158), outline=T_INK, width=0.3)
    px_ = x + w * 0.5
    cv.rect(px_ - w * 0.018, y + h * 0.02, px_ + w * 0.018, et - h * 0.07, fill=(60, 62, 66), outline=T_INK, width=0.25)

    # panel kutusu
    cv.rect(x + w * 0.7, y + h * 0.16, x + w * 0.95, tank_t, fill=(150, 154, 152), outline=T_INK, width=0.3)
    cv.rect(x + w * 0.73, y + h * 0.22, x + w * 0.92, y + h * 0.42, fill=(196, 198, 190))
    circ(cv, x + w * 0.88, y + h * 0.53, h * 0.045, fill=T_RED)

    # yakıt dolum kapağı: tankın üstünde, fan tarafında
    capx = x + w * 0.27
    if cap_mark:
        glow(cv, capx, tank_t - h * 0.03, h * 0.16, T_HI, 220)
    cv.rect(capx - w * 0.035, tank_t - h * 0.07, capx + w * 0.035, tank_t, fill=(176, 178, 182), outline=T_INK, width=0.3)

    top = (px_, y + h * 0.02)
    if running:
        for k, (dx, dy, r) in enumerate([(0.6, -2.0, 1.5), (2.4, -4.6, 2.1), (5.2, -7.4, 2.7)]):
            circ(cv, top[0] + dx, top[1] + dy, r, fill=(120, 122, 126), outline=(70, 72, 76), w=0.2)
        for side in (-1, 1):    # titreşim çizgileri
            sx = x - 1.6 if side < 0 else x + w + 1.6
            for k in range(3):
                yy = y + h * (0.45 + k * 0.14)
                cv.line([(sx, yy), (sx + side * 1.4, yy - 0.7)], T_INK, 0.35)
    if cough:
        for dx, dy, r in [(0.4, -2.2, 1.8), (-2.2, -4.6, 2.2), (2.0, -5.4, 1.7), (-0.4, -7.6, 2.4)]:
            circ(cv, top[0] + dx, top[1] + dy, r, fill=(28, 28, 30))
    return capx, tank_t - h * 0.07


def draw_jerrycan(cv, x, y, s, angle):
    """Kırmızı bidon; (x, y) ağzın ucu, s yükseklik (mm), angle derece (saat yönü eğim)."""
    a = math.radians(angle)

    def P(u, v):   # bidonun yerel uzayı: ağız (0,0), gövde +v aşağı, +u sağa
        return (x + u * math.cos(a) - v * math.sin(a), y + u * math.sin(a) + v * math.cos(a))

    W_, H_ = s * 0.72, s
    body = [(0.05 * W_, 0.18 * H_), (1.0 * W_, 0.18 * H_), (1.0 * W_, 1.18 * H_), (0.05 * W_, 1.18 * H_)]
    cv.poly([P(u, v) for u, v in body], (176, 32, 34))
    cv.line([P(u, v) for u, v in body + [body[0]]], T_INK, 0.35)
    for k in range(3):                    # tutamak delikleri
        u0 = (0.32 + k * 0.22) * W_
        hole = [(u0, 0.24 * H_), (u0 + 0.13 * W_, 0.24 * H_), (u0 + 0.13 * W_, 0.36 * H_), (u0, 0.36 * H_)]
        cv.poly([P(u, v) for u, v in hole], T_PAPER)
    # gövdedeki X kabartması
    cv.line([P(0.2 * W_, 0.5 * H_), P(0.85 * W_, 1.05 * H_)], (130, 20, 22), 0.6)
    cv.line([P(0.85 * W_, 0.5 * H_), P(0.2 * W_, 1.05 * H_)], (130, 20, 22), 0.6)
    spout = [(-0.02 * W_, -0.02 * H_), (0.12 * W_, -0.02 * H_), (0.2 * W_, 0.2 * H_), (0.05 * W_, 0.2 * H_)]
    cv.poly([P(u, v) for u, v in spout], (60, 62, 66))


def strip_frame(cv, x0, y0, x1, y1, warn=False):
    if warn:
        cv.rect(x0, y0, x1, y1, fill=(248, 232, 228), outline=T_RED, width=0.6)
        for k in range(int((y1 - y0) / 3) + 1):     # sol kenarda kırmızı-beyaz şerit
            yy = y0 + k * 3
            cv.poly([(x0, yy), (x0 + 2.4, yy + 1.6), (x0 + 2.4, min(yy + 3.1, y1)), (x0, min(yy + 1.5, y1))], T_RED)
    else:
        cv.rect(x0, y0, x1, y1, fill=(244, 242, 234), outline=(120, 122, 126), width=0.3)


def big_x(cv, x, y, r, color=T_RED, w=1.4):
    cv.line([(x - r, y - r), (x + r, y + r)], color, w)
    cv.line([(x + r, y - r), (x - r, y + r)], color, w)


# Soğutma hattının vana çarkları (Scene05 CoolingLine): her renk kendi tapasına. Renkler oyundaki malzemelerden
# (Red 1, color_blue, Purple, SignGreen, Orange); tapa/çark rengi değişirse burayı da güncelle.
VALVE_COLORS = ((236, 86, 86), (68, 178, 236), (111, 109, 184), (63, 176, 120), (240, 168, 20))
WATER = (60, 140, 214)


def shade(c, k):
    return tuple(max(0, min(255, int(v * k))) for v in c)


def draw_plug_wheel(cv, cx, cy, r, color):
    """Boru ucundaki tapa ve üstüne takılı vana çarkı, önden: tapa ile çark aynı renk."""
    cv.rect(cx - r * 0.42, cy, cx + r * 0.42, cy + r * 1.7, fill=(150, 154, 158), outline=T_INK, width=r * 0.07)
    circ(cv, cx, cy, r, fill=shade(color, 0.72), outline=T_INK, w=r * 0.08)
    rr = r * 0.74
    for k in range(4):                       # kollar
        a = math.radians(45 + k * 90)
        cv.line([(cx, cy), (cx + math.cos(a) * rr, cy + math.sin(a) * rr)], T_INK, r * 0.24)
        cv.line([(cx, cy), (cx + math.cos(a) * rr, cy + math.sin(a) * rr)], color, r * 0.13)
    circ(cv, cx, cy, rr, outline=T_INK, w=r * 0.3)          # çember
    circ(cv, cx, cy, rr - r * 0.04, outline=color, w=r * 0.2)
    circ(cv, cx, cy, r * 0.2, fill=color, outline=T_INK, w=r * 0.05)   # göbek


def water_drop(cv, cx, cy, s, color=WATER):
    """Su damlası; s yükseklik, (cx, cy) merkez."""
    r = s * 0.32
    by = cy + s * 0.18
    pts = [(cx, cy - s * 0.5)] + [(cx + math.cos(a) * r, by + math.sin(a) * r)
                                  for a in (math.radians(d) for d in range(-20, 201, 10))]
    cv.poly(pts, color)
    cv.line(pts + [pts[0]], T_INK, s * 0.04)
    circ(cv, cx - r * 0.38, by - r * 0.1, r * 0.2, fill=(200, 230, 250))


def draw_cooling_fan(cv, cx, cy, s, spinning=True):
    """Jeneratörün soğutma radyatörü + fanı (draw_genset'teki fanın büyüğü); s kare kenarı."""
    h = s / 2
    cv.rect(cx - h, cy - h, cx + h, cy + h, fill=(58, 92, 68), outline=T_INK, width=s * 0.03)
    for k in range(1, 6):                    # radyatör petekleri
        yy = cy - h + s * k / 6
        cv.line([(cx - h + s * 0.06, yy), (cx + h - s * 0.06, yy)], (44, 72, 54), s * 0.02)
    fr = s * 0.36
    circ(cv, cx, cy, fr, fill=(40, 44, 48), outline=T_INK, w=s * 0.025)
    for k in range(3):
        a = math.radians(k * 120 + (25 if spinning else 0))
        cv.line([(cx, cy), (cx + math.cos(a) * fr * 0.9, cy + math.sin(a) * fr * 0.9)], (170, 174, 178), s * 0.06)
    circ(cv, cx, cy, fr * 0.16, fill=(170, 174, 178))
    if spinning:
        c = cv.p(cx, cy)
        for k in range(2):
            rr = cv.px(fr * (1.18 + k * 0.2))
            cv.d.arc([c[0] - rr, c[1] - rr, c[0] + rr, c[1] + rr], 200 + k * 25, 290 + k * 25,
                     fill=T_PAPER, width=max(1, round(cv.px(s * 0.025))))


def hana_notu():
    """Hana Lind'in kaçarken yırtıp aceleyle yazdığı küçük çizgili not (kartın arkasına sıkıştırılmış)."""
    name, doc = "Hana_Notu", HANA_NOTU
    W, H = 78.0, 54.0
    paper = (236, 232, 214)
    cv = Canvas(W, H, paper, ppm_for(W, H))
    gap = 7.0
    y = 9.0
    while y < H - 2:
        cv.line([(0, y), (W, y)], (160, 180, 205), 0.18)
        y += gap
    cv.line([(9, 0), (9, H)], (205, 120, 120), 0.25)
    # Spiral defterden koparılmış kenar: sol kenarda delik izleri
    for k in range(4):
        cv.d.ellipse([cv.p(2.2 - 0.9, 7 + k * 13 - 0.9), cv.p(2.2 + 0.9, 7 + k * 13 + 0.9)],
                     fill=(200, 194, 176))
    hand_lines(cv, 12.5, 15.8, doc["lines"], F_HAND_HANA, 4.6, gap, (52, 52, 62), 31, wobble=1.8)
    fold_shade(cv, [("h", H * 0.5), ("v", W * 0.5)])

    back = Canvas(W, H, paper, ppm_for(W, H))
    y = 9.0
    while y < H - 2:
        back.line([(0, y), (W, y)], (160, 180, 205), 0.18)
        y += gap
    save_pair(cv, back, name, 505, ghost=0.1)

    rnd = random.Random(11)
    top = [(0.3, 0.3)] + jagged((0.3, 0.3), (W - 0.3, 0.5), rnd, 2.2, 0.5) + [(W - 0.3, 0.5)]
    right = [(W - 0.2, H * 0.5)]
    bottom = [(W - 0.4, H - 0.4)] + jagged((W - 0.4, H - 0.4), (0.4, H - 0.3), rnd, 2.2, 0.5) + [(0.4, H - 0.3)]
    outline = top + right + bottom
    tris = write_paper_obj(name, outline, W, H, name, paper,
                           hbreaks=[(0, 0.0), (H * 0.5, 0.8), (H, 0.0)],
                           vbreaks=[(0, 0.0), (W * 0.5, -0.8), (W, 0.0)])
    write_mtl(name, name, paper)
    return name, tris


def jenerator_talimat():
    """Yazısız çalıştırma talimatı: yalnızca resimler. Adımlar DieselGenerator'ın kurallarıyla aynı olmalı:
    yakıt, POMPA -> ISITMA -> SOĞUTMA (soldan sağa üç anahtar), MARŞ; sıra yanlışsa motor öksürür.
    SOĞUTMA adımının yanında ön koşulu: beş renkli vana çarkı tapalarında -> su (CoolingLine)."""
    name = "Jenerator_Talimat"
    W, H = 148.0, 210.0
    cv = Canvas(W, H, T_PAPER, ppm_for(W, H))
    M = 8.0

    # başlık: çalışan jeneratör -> şimşek (elektrik)
    cv.rect(M, 6, W - M, 7.0, fill=T_INK)
    draw_genset(cv, 30, 11, 52, 20, running=True)
    arrow(cv, [(90, 21.5), (101, 21.5)], T_INK, 0.9, 2.6)
    circ(cv, 113, 21, 8, fill=T_HI, outline=T_INK, w=0.5)
    cv.poly([(114.5, 14.4), (108.6, 22.2), (112.6, 22.2), (110.8, 27.8), (117.2, 19.6), (113.2, 19.6)], T_INK)
    cv.rect(M, 34.6, W - M, 35.4, fill=T_INK)

    top, sh, gap = 39.0, 25.0, 3.5
    bx = M + 9.0                    # rozet sütunu
    ax0 = M + 19.0                  # çizim alanı
    ax1 = W - M - 2

    def strip(i, warn=False):
        y0 = top + i * (sh + gap)
        strip_frame(cv, M, y0, W - M, y0 + sh, warn)
        if i < 5 and not warn:
            pip_badge(cv, bx + (1.2 if warn else 0), y0 + sh / 2, i + 1)
        if i > 0 and not warn:       # önceki adımdan aşağı ok (uyarı bir adım değil)
            arrow(cv, [(bx, y0 - gap - 0.2), (bx, y0 + 0.4)], T_INK, 0.7, 1.8)
        return y0

    # 1) yakıt: bidon tankın dolum kapağına boşaltılır
    y0 = strip(0)
    cx, cy = draw_genset(cv, ax0 + 30, y0 + 7.0, 64, 16.5, cap_mark=True)
    draw_jerrycan(cv, cx - 0.6, cy - 5.2, 10.5, 140)
    for k in range(3):
        circ(cv, cx - 0.3, cy - 3.9 + k * 1.25, 0.5, fill=T_FUEL)

    # 2-4) anahtarlar soldan sağa sırayla yukarı
    pw, ph = 74.0, 21.0
    px0 = ax0 + (ax1 - ax0 - pw) / 2 - 6
    for step in range(3):
        y0 = strip(step + 1)
        up = tuple(k <= step for k in range(3))
        draw_panel(cv, px0, y0 + 2, pw, ph, up=up, active=step, lamp=step >= 1)
    # SOĞUTMA adımının yanında ön koşul: beş renkli vana çarkı tapalarında -> su (anahtar ancak o zaman tutar)
    y3 = top + 3 * (sh + gap)
    wx = px0 + pw + 4.5
    for k, col in enumerate(VALVE_COLORS):
        draw_plug_wheel(cv, wx + 1.6 + (k % 3) * 6.2 + (3.1 if k >= 3 else 0), y3 + 5.0 + (k // 3) * 7.4, 2.5, col)
    arrow(cv, [(wx + 8.0, y3 + 16.4), (wx + 8.0, y3 + 19.0)], T_INK, 0.45, 1.2)
    water_drop(cv, wx + 8.0, y3 + 22.0, 4.6)
    # kurşun kalem: ilk anahtarın etrafına daire ve ünlem
    y1 = top + 1 * (sh + gap)
    sx = px0 + pw * (0.07 + 0.86 * PANEL_SWITCH_X[0])
    rnd = random.Random(21)
    ring = [(sx + math.cos(t) * 7.0 + rnd.uniform(-0.4, 0.4), y1 + 2 + ph * 0.66 + math.sin(t) * 6.0 + rnd.uniform(-0.4, 0.4))
            for t in (k / 24 * 2 * math.pi * 1.08 for k in range(25))]
    cv.line(ring, PENCIL + (200,), 0.4)
    cv.line([(px0 + pw + 8, y1 + 4.5), (px0 + pw + 7.2, y1 + 15.5)], PENCIL + (210,), 0.9)
    circ(cv, px0 + pw + 7.0, y1 + 18.8, 0.7, fill=PENCIL)
    cv.line([(px0 + pw + 11, y1 + 4.5), (px0 + pw + 10.2, y1 + 15.5)], PENCIL + (210,), 0.9)
    circ(cv, px0 + pw + 10.0, y1 + 18.8, 0.7, fill=PENCIL)

    # 5) marşa bas -> motor çalışır
    y0 = strip(4)
    pw5 = 58.0
    draw_panel(cv, ax0 + 1, y0 + 2, pw5, ph, up=(True, True, True), active=3, lamp=True)
    arrow(cv, [(ax0 + pw5 + 4, y0 + sh / 2), (ax0 + pw5 + 12, y0 + sh / 2)], T_INK, 0.9, 2.4)
    draw_genset(cv, ax0 + pw5 + 18, y0 + 6.5, 30, 15.5, running=True)

    # 6) uyarı: sıra yanlışsa motor öksürür
    y0 = strip(5, warn=True)
    rnd_tri = (bx + 1.2, y0 + sh / 2)
    tx, ty = rnd_tri
    cv.poly([(tx - 6, ty + 5), (tx + 6, ty + 5), (tx, ty - 5.6)], T_RED)
    cv.rect(tx - 0.7, ty - 2.2, tx + 0.7, ty + 1.6, fill=T_PAPER)
    circ(cv, tx, ty + 3.1, 0.8, fill=T_PAPER)
    draw_panel(cv, ax0 + 1, y0 + 1.5, pw5, ph - 3, up=(True, False, True), lamp=False,
               marks=[(0, 2), (2, 1)], mark_color=T_RED)
    big_x(cv, ax0 + 1 + pw5 / 2, y0 + 1.5 + (ph - 3) / 2, 7.5)
    arrow(cv, [(ax0 + pw5 + 4, y0 + sh / 2), (ax0 + pw5 + 12, y0 + sh / 2)], T_INK, 0.9, 2.4)
    draw_genset(cv, ax0 + pw5 + 18, y0 + 6.5, 30, 15.5, cough=True)

    # yağ birikintisinin altında kalmış: koyu emilmiş lekeler ve parmak izleri
    oil_smudges(cv, 31, [(W - 6, H - 8, 16, 120), (6, H * 0.62, 9, 70), (W * 0.55, 4, 7, 60)])
    fingerprint(cv, W - 22, 44, 6.5, 25, 3)
    fingerprint(cv, W - 16, 122, 6.0, -40, 4, alpha=50)
    fold_shade(cv, [("h", H / 2)])

    back = Canvas(W, H, T_PAPER, ppm_for(W, H))
    oil_smudges(back, 32, [(6, H - 8, 18, 140), (W - 6, H * 0.62, 10, 80), (W * 0.45, 4, 8, 70)])
    save_pair(cv, back, name, 909, ghost=0.08)

    rnd = random.Random(9)
    outline = cut_rect(W, H, rnd, 0.3)
    tris = write_paper_obj(name, outline, W, H, name, T_PAPER,
                           hbreaks=[(0, 0.0), (H / 2, 1.8), (H, 0.0)])
    write_mtl(name, name, T_PAPER)
    return name, tris


# =========================================================================== elektrik tablosu

F_RED = (196, 40, 40)
F_BLUE = (44, 92, 176)
F_YELLOW = (226, 180, 30)
F_GREEN = (52, 140, 70)
METAL = (176, 178, 182)


def bolt(cv, cx, cy, s, color=T_INK):
    """Şimşek; s yükseklik (mm), (cx, cy) merkez."""
    pts = [(0.14, -0.5), (-0.30, 0.06), (-0.02, 0.06), (-0.16, 0.5), (0.30, -0.10), (0.02, -0.10)]
    cv.poly([(cx + u * s, cy + v * s) for u, v in pts], color)


def power_badge(cv, cx, cy, r):
    """Sarı daire içinde şimşek: elektrik."""
    glow(cv, cx, cy, r * 1.5, T_HI, 150)
    circ(cv, cx, cy, r, fill=T_HI, outline=T_INK, w=r * 0.07)
    bolt(cv, cx, cy, r * 1.35)


def plus_sign(cv, cx, cy, s, w):
    cv.rect(cx - s, cy - w / 2, cx + s, cy + w / 2, fill=T_INK)
    cv.rect(cx - w / 2, cy - s, cx + w / 2, cy + s, fill=T_INK)


def equals_sign(cv, cx, cy, s, w):
    for dy in (-w * 1.1, w * 1.1):
        cv.rect(cx - s, cy + dy - w / 2, cx + s, cy + dy + w / 2, fill=T_INK)


def hazard_band(cv, x0, y0, x1, y1, pitch=8.0):
    cv.rect(x0, y0, x1, y1, fill=(214, 170, 30))
    h = y1 - y0
    k = x0 - h
    while k < x1:
        poly = [(k, y1), (k + h, y0), (k + h + pitch / 2, y0), (k + pitch / 2, y1)]
        cv.poly([(min(max(px, x0), x1), py) for px, py in poly], T_INK)
        k += pitch


def draw_fuse(cv, cx, cy, length, color, horizontal=False, thick=None):
    """Kartuş sigorta: renkli gövde, iki ucunda metal başlık. length uzunluk, thick kalınlık (mm)."""
    t = thick or length * 0.34
    cap = min(length * 0.17, t * 0.55)

    def R(a0, b0, a1, b1, fill):
        if horizontal:
            cv.rect(cx + a0, cy + b0, cx + a1, cy + b1, fill=fill, outline=T_INK, width=t * 0.06)
        else:
            cv.rect(cx + b0, cy + a0, cx + b1, cy + a1, fill=fill, outline=T_INK, width=t * 0.06)

    L = length / 2
    R(-L, -t * 0.42, -L + cap, t * 0.42, METAL)
    R(L - cap, -t * 0.42, L, t * 0.42, METAL)
    R(-L + cap, -t / 2, L - cap, t / 2, color)
    R(-L * 0.25, -t * 0.18, L * 0.25, t * 0.18, tuple(min(255, c + 60) for c in color))   # gösterge penceresi


def icon_bulb(cv, cx, cy, s, lit=False):
    """Ampul (aydınlatma); s ikonun yüksekliği."""
    r = s * 0.3
    by = cy - s * 0.12
    if lit:
        glow(cv, cx, by, r * 2.6, T_HI, 190)
        for k in range(8):
            a = math.radians(k * 45 + 22.5)
            cv.line([(cx + math.cos(a) * r * 1.35, by + math.sin(a) * r * 1.35),
                     (cx + math.cos(a) * r * 1.85, by + math.sin(a) * r * 1.85)], (200, 130, 20), s * 0.045)
    circ(cv, cx, by, r, fill=(255, 214, 90) if lit else (236, 236, 228), outline=T_INK, w=s * 0.04)
    cv.rect(cx - r * 0.5, by + r * 0.8, cx + r * 0.5, by + r * 1.55, fill=METAL, outline=T_INK, width=s * 0.03)
    cv.line([(cx - r * 0.5, by + r * 1.18), (cx + r * 0.5, by + r * 1.18)], T_INK, s * 0.025)


def icon_monitor(cv, cx, cy, s, lit=False):
    """Ekran (terminaller)."""
    w, h = s * 0.82, s * 0.56
    x0, y0 = cx - w / 2, cy - s * 0.42
    if lit:
        glow(cv, cx, y0 + h / 2, w * 0.75, (120, 200, 255), 150)
    cv.rect(x0, y0, x0 + w, y0 + h, fill=(54, 56, 62), outline=T_INK, width=s * 0.04)
    cv.rect(x0 + w * 0.08, y0 + h * 0.1, x0 + w * 0.92, y0 + h * 0.82,
            fill=(150, 220, 255) if lit else (30, 34, 40))
    if lit:
        pts = [(x0 + w * (0.12 + 0.76 * i / 16), y0 + h * (0.46 + 0.2 * math.sin(i * 1.3))) for i in range(17)]
        cv.line(pts, (20, 80, 120), s * 0.035)
    cv.rect(cx - s * 0.05, y0 + h, cx + s * 0.05, y0 + h + s * 0.16, fill=(54, 56, 62))
    cv.rect(cx - s * 0.22, y0 + h + s * 0.16, cx + s * 0.22, y0 + h + s * 0.22, fill=(54, 56, 62))


def icon_door(cv, cx, cy, s, lit=False):
    """Kapı (kapılar / asansör); lit ise aralık ve içinden ışık sızar."""
    w, h = s * 0.5, s * 0.84
    x0, y0 = cx - w / 2, cy - h / 2
    cv.rect(x0 - s * 0.05, y0 - s * 0.05, x0 + w + s * 0.05, y0 + h, fill=(90, 94, 100))
    if lit:
        cv.rect(x0, y0, x0 + w, y0 + h, fill=(255, 226, 130))
        glow(cv, cx, cy, w * 0.9, T_HI, 120)
        cv.poly([(x0, y0), (x0 + w * 0.38, y0 + h * 0.08), (x0 + w * 0.38, y0 + h * 0.94), (x0, y0 + h)], (150, 120, 84))
        cv.line([(x0, y0), (x0 + w * 0.38, y0 + h * 0.08), (x0 + w * 0.38, y0 + h * 0.94), (x0, y0 + h), (x0, y0)],
                T_INK, s * 0.03)
    else:
        cv.rect(x0, y0, x0 + w, y0 + h, fill=(150, 120, 84), outline=T_INK, width=s * 0.035)
        circ(cv, x0 + w * 0.8, cy + h * 0.04, s * 0.04, fill=T_INK)


SLOT_FUSES = (F_RED, F_BLUE, F_YELLOW, F_GREEN)    # tablodaki pano: dört yuva, soldan sağa


def draw_fusebox(cv, x, y, w, h, open_=True, fuses=SLOT_FUSES):
    """Sigorta panosu, önden. open_: kapak sola açık, içinde yan yana yuvalar ve takılı sigortalar;
    kapalıyken kapakta yüksek gerilim üçgeni."""
    lw = w * 0.018
    cv.rect(x, y, x + w, y + h, fill=(150, 154, 152), outline=T_INK, width=lw)
    if not open_:
        cv.rect(x + w * 0.06, y + h * 0.05, x + w * 0.94, y + h * 0.95, fill=(170, 174, 170), outline=T_INK, width=lw * 0.7)
        tx, ty, ts = x + w / 2, y + h * 0.42, w * 0.3
        cv.poly([(tx - ts, ty + ts * 0.86), (tx + ts, ty + ts * 0.86), (tx, ty - ts * 0.86)], T_INK)
        cv.poly([(tx - ts * 0.78, ty + ts * 0.72), (tx + ts * 0.78, ty + ts * 0.72), (tx, ty - ts * 0.62)], T_HI)
        bolt(cv, tx, ty + ts * 0.1, ts * 0.95)
        cv.rect(x + w * 0.82, y + h * 0.5, x + w * 0.88, y + h * 0.64, fill=(60, 62, 66))    # kol
        return

    # açık kapak (perspektifte, sol menteşede)
    dw = w * 0.32
    door = [(x, y), (x - dw, y + h * 0.07), (x - dw, y + h * 0.93), (x, y + h)]
    cv.poly(door, (128, 132, 130))
    cv.line(door + [door[0]], T_INK, lw)
    cv.line([(x - dw * 0.15, y + h * 0.48), (x - dw * 0.15, y + h * 0.56)], (60, 62, 66), lw * 1.6)

    ix0, iy0, ix1, iy1 = x + w * 0.06, y + h * 0.04, x + w * 0.94, y + h * 0.96
    cv.rect(ix0, iy0, ix1, iy1, fill=(64, 68, 72), outline=T_INK, width=lw * 0.7)
    n = len(fuses)
    cw = (ix1 - ix0) / n
    smid, sh = (iy0 + iy1) / 2, min(cw * 2.6, (iy1 - iy0) * 0.8)
    sy0, sy1 = smid - sh / 2, smid + sh / 2
    for i in range(n):
        cx = ix0 + cw * (i + 0.5)
        cv.rect(cx - cw * 0.3, sy0, cx + cw * 0.3, sy1, fill=(30, 32, 36), outline=(110, 112, 116), width=lw * 0.5)
        for yy in (sy0 + (sy1 - sy0) * 0.1, sy1 - (sy1 - sy0) * 0.1):      # tırnaklar
            cv.rect(cx - cw * 0.2, yy - h * 0.008, cx + cw * 0.2, yy + h * 0.008, fill=METAL)
        if fuses[i] is not None:
            draw_fuse(cv, cx, (sy0 + sy1) / 2, (sy1 - sy0) * 0.86, fuses[i], thick=cw * 0.44)


def check_badge(cv, cx, cy, r):
    circ(cv, cx, cy, r, fill=T_GREEN, outline=T_INK, w=r * 0.08)
    cv.line([(cx - r * 0.5, cy + r * 0.02), (cx - r * 0.12, cy + r * 0.42), (cx + r * 0.55, cy - r * 0.4)],
            T_PAPER, r * 0.24)


def elektrik_tablosu():
    """Duvar tablosu, yazısız: sigorta panosu + jeneratör = elektrik. Altında solda açık pano (dört yuvada
    kırmızı, mavi, sarı, yeşil sigorta), sağda jeneratör (anahtar sırası + marş), sağ altta soğutma hattı
    (beş renkli vana çarkı tapalarında -> su -> fan -> SOĞUTMA anahtarı tutar).
    Model duvara asılır: arka yüz z=0, resim +Z, çerçeve."""
    name = "Elektrik_Tablosu"
    W, H = 400.0, 560.0
    cv = Canvas(W, H, T_PAPER, ppm_for(W, H))

    hazard_band(cv, 0, 0, W, 12, 14)
    hazard_band(cv, 0, H - 12, W, H, 14)

    # --- üst satır: pano + jeneratör = elektrik
    cy = 76
    draw_fusebox(cv, 26, cy - 40, 58, 80, open_=False)
    plus_sign(cv, 108, cy, 11, 5)
    draw_genset(cv, 130, cy - 26, 118, 54, running=True)
    equals_sign(cv, 274, cy, 12, 4.5)
    power_badge(cv, 336, cy, 32)
    cv.rect(16, 134, W - 16, 136, fill=T_INK)

    # --- sol: açık pano, dört yuvada dört sigorta
    draw_fusebox(cv, 64, 236, 140, 200, open_=True)

    # --- sağ: jeneratör + panel sırası
    cv.rect(W / 2 + 14, 196, W / 2 + 15, 476, fill=(150, 152, 156))
    draw_genset(cv, 226, 214, 156, 84, running=True)
    px, py, pw, ph = 224, 340, 160, 54
    draw_panel(cv, px, py, pw, ph, up=(True, True, True), lamp=True, rpm=0.62, temp=0.45)
    xs = PANEL_SWITCH_X + (PANEL_BUTTON_X,)
    for i, f in enumerate(xs):
        mx = px + pw * (0.07 + 0.86 * f)
        pip_badge(cv, mx, py + ph + 14, i + 1, r=7.5)
        if i < 3:
            arrow(cv, [(mx + 9, py + ph + 14), (px + pw * (0.07 + 0.86 * xs[i + 1]) - 9, py + ph + 14)],
                  (120, 122, 126), 0.9, 3)

    # --- sağ alt: soğutma hattı. Beş renkli vana çarkı tapalarında -> su -> fan döner -> 3. anahtar (SOĞUTMA) tutar
    ccx = px + pw / 2
    for k, col in enumerate(VALVE_COLORS):
        draw_plug_wheel(cv, ccx + (k - 2) * 30, 446, 9.5, col)
    arrow(cv, [(ccx, 470), (ccx, 484)], T_INK, 0.9, 3)
    ry = 508
    water_drop(cv, ccx - 62, ry, 24)
    arrow(cv, [(ccx - 45, ry), (ccx - 33, ry)], (120, 122, 126), 0.9, 3)
    draw_cooling_fan(cv, ccx - 10, ry, 34)
    arrow(cv, [(ccx + 13, ry), (ccx + 25, ry)], (120, 122, 126), 0.9, 3)
    sx, swy = ccx + 46, ry - 6
    glow(cv, sx, swy - 4, 14, T_HI, 210)
    cv.rect(sx - 5, swy - 8, sx + 5, swy + 8, fill=(54, 56, 62), outline=T_INK, width=0.4)
    cv.line([(sx, swy), (sx, swy - 13)], (176, 178, 182), 1.6)
    circ(cv, sx, swy - 13, 2.2, fill=T_INK)
    pip_badge(cv, sx + 22, swy + 2, 3, r=7.5)

    # laminasyon parlaması + eskime
    sheen = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(sheen)
    sd.polygon([cv.p(W * 0.55, 0), cv.p(W * 0.78, 0), cv.p(W * 0.32, H), cv.p(W * 0.09, H)], fill=(255, 255, 255, 18))
    sheen = sheen.filter(ImageFilter.GaussianBlur(cv.px(6)))
    cv.img.paste(sheen, (0, 0), sheen)

    front = age(cv.finish(), 1201, amount=0.55)
    front.save(os.path.join(OUT, name + "_Front.png"), optimize=True)
    back = Canvas(W, H, (150, 128, 96), ppm_for(W, H))     # sunta arkası
    rnd = random.Random(5)
    for _ in range(900):
        x, y = rnd.uniform(0, W), rnd.uniform(0, H)
        r = rnd.uniform(0.3, 1.2)
        c = rnd.randint(100, 190)
        circ(back, x, y, r, fill=(c, int(c * 0.85), int(c * 0.62)))
    age(back.finish(BACK_SCALE * 0.5), 1202).save(os.path.join(OUT, name + "_Back.png"), optimize=True)

    tris = write_board_obj(name, W, H, frame=24.0, depth=26.0, inset=6.0)
    write_mtl(name, name, (52, 46, 40))
    return name, tris


def write_board_obj(name, W, H, frame, depth, inset):
    """Çerçeveli duvar tablosu. Ölçüler mm (resim alanı W x H). Arka yüz z=0, resim +Z'ye bakar,
    pivot arka yüzün ortası. Önden bakan izleyicinin solu OBJ'de -X (Unity içe aktarıcısı X'i çevirir).
    Malzemeler: _Front (resim), _Back (arka), _Edge (çerçeve)."""
    verts, uvs, norms, faces = [], [], [], []
    s = 1 / 1000

    def quad_face(part, pts, uv, n):
        norms.append(n)
        idx = []
        for p, t in zip(pts, uv):
            verts.append(tuple(c * s for c in p))
            uvs.append(t)
            idx.append((len(verts), len(uvs), len(norms)))
        # sarım normal yönünde saat yönü tersi olsun
        a, b, c = [verts[i[0] - 1] for i in idx[:3]]
        e1 = [b[k] - a[k] for k in range(3)]
        e2 = [c[k] - a[k] for k in range(3)]
        cr = (e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0])
        if sum(cr[k] * n[k] for k in range(3)) < 0:
            idx = idx[::-1]
        faces.append((part, idx))

    def box(x0, y0, z0, x1, y1, z1, part="Edge"):
        X0, X1, Y0, Y1, Z0, Z1 = x0, x1, y0, y1, z0, z1
        uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
        quad_face(part, [(X0, Y0, Z1), (X1, Y0, Z1), (X1, Y1, Z1), (X0, Y1, Z1)], uv, (0, 0, 1))
        quad_face(part, [(X0, Y0, Z0), (X1, Y0, Z0), (X1, Y1, Z0), (X0, Y1, Z0)], uv, (0, 0, -1))
        quad_face(part, [(X0, Y0, Z0), (X1, Y0, Z0), (X1, Y0, Z1), (X0, Y0, Z1)], uv, (0, -1, 0))
        quad_face(part, [(X0, Y1, Z0), (X1, Y1, Z0), (X1, Y1, Z1), (X0, Y1, Z1)], uv, (0, 1, 0))
        quad_face(part, [(X0, Y0, Z0), (X0, Y1, Z0), (X0, Y1, Z1), (X0, Y0, Z1)], uv, (-1, 0, 0))
        quad_face(part, [(X1, Y0, Z0), (X1, Y1, Z0), (X1, Y1, Z1), (X1, Y0, Z1)], uv, (1, 0, 0))

    hw, hh = W / 2, H / 2
    ow, oh = hw + frame, hh + frame
    # çerçeve: dört çıta (üst/alt tam genişlik)
    box(-ow, hh, 0, ow, oh, depth)
    box(-ow, -oh, 0, ow, -hh, depth)
    box(-ow, -hh, 0, -hw, hh, depth)
    box(hw, -hh, 0, ow, hh, depth)
    # resim (çerçevenin içinde, ön yüzden inset kadar geride); sol kenar (u=0) OBJ -X
    zf = depth - inset
    quad_face("Front", [(-hw, -hh, zf), (hw, -hh, zf), (hw, hh, zf), (-hw, hh, zf)],
              [(0, 0), (1, 0), (1, 1), (0, 1)], (0, 0, 1))
    # arka levha
    quad_face("Back", [(-ow, -oh, 0), (ow, -oh, 0), (ow, oh, 0), (-ow, oh, 0)],
              [(1, 0), (0, 0), (0, 1), (1, 1)], (0, 0, -1))

    with open(os.path.join(OUT, name + ".obj"), "w", encoding="utf-8", newline="\n") as f:
        f.write(f"# {name} - procedurally generated (Tools/generate_story_documents.py)\n")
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
    return len(faces)


# =========================================================================== hikâye dokümanı

def plain(text):
    return re.sub(r"\[\[(.*?)\]\]", r"█\1█", text)


def write_doc_md():
    L = []
    L.append("# HOSPITAL ESCAPE — Hikâye Belgeleri")
    L.append("")
    L.append("> `Tools/generate_story_documents.py` üretir (bu dosya dahil). Metni script'in başındaki "
             "sözlüklerde değiştirip yeniden çalıştır; modeller `Assets/Models/Belgeler/`'e yazılır.")
    L.append("")
    L.append("Belgeler hikâyeyi söylemez, sezdirir: her biri tek başına küçük bir tuhaflıktır, birlikte "
             "okununca resim tamamlanır. Hiçbiri bulmaca şifresi vermez, yani okunmasa da oyun biter "
             "(GDD 6.2.1: belge sayısı finalin ne kadar net anlatılacağını belirler).")
    L.append("")
    L.append("## Hikâye omurgası (oyuncunun sonunda kurabileceği zaman çizelgesi)")
    L.append("")
    L.append("| Tarih | Olay | Hangi belgeden çıkar |")
    L.append("|---|---|---|")
    L.append("| 3 Ekim | Meridian basın toplantısı; Voss: \"Unutmak bir arınmadır.\" Kurul denetim duyurur. Gönüllü ilanı: *bakmakla yükümlü olduğu kimse olmayan*, Dahili 300. | Gazete_MeridianOvgu |")
    L.append("| Kış | Kurul müfettişi Dr. Daniel Ashford (Personel No 2704) tesise girer; Güvenlik Şefi Marta Kessler ile birlikte çalışır (Operasyon FENER). | Mektup, Voss raporu (md. 4–5) |")
    L.append("| 10 Şubat | Ashford'dan haber alınamaz; aracı otogarda, not defterinin ilk sayfaları koparılmış. | Gazete_DenetciKayip |")
    L.append("| 11 Şubat gecesi | Q-Blok'a dosyasız yeni hasta gelir: Ashford, artık **D-07**. | Kupürün arkasındaki Hana notu, Voss raporu (sansürlü) |")
    L.append("| 12 Mart | D-07 \"Ben hasta değilim\" diye kapıyı yumruklar; doz ikiye katlanır. | NobetDefteri_Sayfa |")
    L.append("| 13 Mart | D-04 Brenner \"taşınır\" (ölür). Voss kurula raporunu yazar. Kessler D.'ye kaçış planını yazar: kameralar 03:00–03:30 bakımda, gerçek kart morgda, 7 numarada. | Nöbet defteri, Voss raporu, Mektup |")
    L.append("| 14 Mart 02:50–03:17 | Denekler aynı anda uyanır, aynı ritimle nefes alır; Mira gülümser. 03:17'de dalga; defter yarım kalır. | NobetDefteri_Sayfa |")
    L.append("| 21 Mart | Hastane \"süresiz kapatıldı\", \"tesiste hasta yok\". Voss'a ulaşılamıyor. Bu gazete tesisin **içinde** bulunur: biri kapandıktan sonra buraya inmiş. | Gazete_HastaneKapatildi |")
    L.append("")
    L.append("## Belgeler")
    L.append("")

    entries = [
        ("Gazete_MeridianOvgu", "Gazete kupürü (3 Ekim)", "Oda 4 Resepsiyon — duvarda çerçeveli (hastane iyi haberi asmış)",
         "Perde 1. Meridian'ın vitrin yüzü. Tohumlar: tedavi katları yer altında; gönüllülerin kimliği gizli; ilan *kimsesi olmayanları* arıyor; başvuru hattı 300 (Voss'un hattı, SENTINEL 3. sorusunun cevabına ikinci kaynak); Kurul'un \"rutin denetim\" duyurusu oyuncunun kendisidir.",
         [MERIDIAN_OVGU["headline"], MERIDIAN_OVGU["deck"], ""] + MERIDIAN_OVGU["body"] + ["", "İlan: " + " / ".join(MERIDIAN_OVGU["ad"])]),
        ("NobetDefteri_Sayfa", "Defter sayfası, el yazısı (I. Brandt)", "Oda 2 Koridor — hemşire bankosu",
         "Perde 1. Son 3 gece. D-07'nin hasta olmadığını iddia etmesi (Oda 3'teki Reed notuyla aynı), Brenner'ın \"taşınması\", 03:17'den hemen önce olan tuhaflık. Mira'nın şekillerine \"tersinden bak\" (Oda 10 ayna ipucunu destekler, sırayı vermez).",
         [f"{w} — {t}" if t else f"{w}… (kalem kayıp gidiyor)" for w, t in NOBET_DEFTERI["entries"]]),
        ("Hana_Notu", "Küçük çizgili not, spiral defterden koparılmış", "Oda 3 Gözlem — havalandırma kanalı, Hana Lind'in Seviye-2 kartının arkasına sıkıştırılmış",
         "Perde 1. Personelin de kaçtığını gösterir: Hana adını bırakır, kartı arkasından bulunmasın diye kanala saklar. Eczane kapısını açacak kartın nereden geldiğini açıklar; oyuncu Hana'nın adını ilk burada öğrenir.",
         [" ".join(HANA_NOTU["lines"])]),
        ("Gazete_DenetciKayip", "Gazete kupürü (17 Şubat), alt yarısı yırtık", "Oda 6 Eczane — Hana Lind'in masası",
         "Perde 2. Adı ilk kez duyurur: Dr. Daniel Ashford, müfettiş, kayıp. Fotoğraf (Scene01 tablo bulmacasındaki fotoğrafın erkeği) yırtılmış, yalnızca saçın tepesi kalmış (yüz hiç görünmez kuralı). **Arkasını çevirince** Hana'nın kurşun kalem notu: 11.02 gecesi dosyasız yeni hasta. Oyuncu henüz kendisi olduğunu bilmez; Oda 8'de \"ARAS\" araması ve Oda 9'daki kartla birleşir.",
         DENETCI_KAYIP["body"] + ["", "Arkada, kurşun kalem: " + " ".join(DENETCI_KAYIP["pencil"])]),
        ("Mektup_Parca1/2/3", "El yazısı mektup, üç parçaya yırtılmış (M. Kessler → D.)",
         "Parça 1: Oda 1 Q-07 (şiltenin altı) · Parça 2: Oda 5 Jeneratör (alet dolabının içi) · Parça 3: Oda 8 Güvenlik (Kessler'in masası)",
         "Perde 1→3. Parçalar ayrı ayrı yarım cümledir; yırtık kenarlar birbirine oturur. 1: biri oyuncuya önceden yazmış (\"hiçbir şeyi hatırlamıyorsun\"). 2: olay gecesi bir plan vardı, kamera boşluğu 03:00–03:30, Voss'un kasası; \"sen buraya hasta olarak gelmedin\". 3: gerçek kart morgda 7 numarada (Oda 9 kayıt defterindeki *7 — REZERVE: D-07*), \"Önce hatırla. Çıkış koltukta.\" (Lazarus koltuğunun kol bölmesindeki D-07 kartı = tahliye).",
         [" ".join(g) for g in MEKTUP["pieces"]]),
        ("Voss_AraRapor", "Daktilo iç yazışma, A4, üçe katlı, sansürlü", "Oda 7 Yönetim Ofisi — duvar kasası (Lazarus Dosyası)",
         "Perde 2→3. Voss'un kendi ağzından: silme işlemi, D-04'ün kaybı, Mira'nın örüntüsünün yayılması, ve denetçinin yeni kimliği: **bkz. D-07**. Kessler'den şüpheleniyor. Kapanış cümlesi gazetedeki sözünün aynısı. Siyah bantların altındaki kelimeler metinde var ama görünmez.",
         [f"{k}: {v}" for k, v in VOSS_RAPOR["fields"]] + [""] + [plain(p) for p in VOSS_RAPOR["paras"]] + ["— " + VOSS_RAPOR["name"]]),
        ("Gazete_HastaneKapatildi", "Gazete kupürü (21 Mart)", "Oda 10 Tahliye — asansör kapısının önünde, yerde",
         "Final öncesi tedirginlik: olaydan bir hafta sonrası. Dışarıda \"hasta yok\" denmiş; oyuncu hâlâ içeride. Voss'a ulaşılamıyor. Mühürlü tesisin içinde olaydan sonraki bir gazetenin bulunması, Voss'un (ya da birinin) sonradan geri geldiğini sezdirir; açıklanmaz.",
         HASTANE_KAPATILDI["body"]),
    ]
    for fname, kind, where, reveals, text in entries:
        L.append(f"### {fname}")
        L.append("")
        L.append(f"- **Tür:** {kind}")
        L.append(f"- **Önerilen yer:** {where}")
        L.append(f"- **Ne sezdirir:** {reveals}")
        L.append("")
        for t in text:
            L.append(f"> {t}" if t else ">")
        L.append("")
    L.append("## Kurulum notu")
    L.append("")
    L.append("- Modeller düz yatar (ön yüz +Y). Okunabilir olsun diye `Inspectable` ya da `Pickup` ekle; "
             "inceleme `rotation`'ı ön yüzü kameraya çevirecek şekilde ayarlanmalı. Kupürlerin ve defterin "
             "arka yüzü de dokulu, yani incelemede çevrilince arkası okunur (Hana'nın notu orada).")
    L.append("- Mektup parçaları aynı `Mektup_Front/Back` dokusunu paylaşır; üçü envanterde birleştirilebilir "
             "(henüz böyle bir sistem yok, öneri).")
    L.append("- Mesh'ler çarpışıcısız gelir; tıklanacaksa ince bir BoxCollider ekle.")
    with open(DOC_MD, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(L) + "\n")


# Ad -> üretici; komut satırında ad verilirse yalnız o belgeler üretilir (diğer dokular değişmesin diye).
GENERATORS = {
    "Gazete_MeridianOvgu": lambda: [gazete_meridian_ovgu()],
    "NobetDefteri_Sayfa": lambda: [nobet_defteri()],
    "Gazete_DenetciKayip": lambda: [gazete_denetci_kayip()],
    "Mektup": mektup,
    "Voss_AraRapor": lambda: [voss_rapor()],
    "Gazete_HastaneKapatildi": lambda: [gazete_hastane_kapatildi()],
    "Hana_Notu": lambda: [hana_notu()],
    "Jenerator_Talimat": lambda: [jenerator_talimat()],
    "Elektrik_Tablosu": lambda: [elektrik_tablosu()],
}


def main():
    import sys
    os.makedirs(OUT, exist_ok=True)
    only = sys.argv[1:]
    unknown = [n for n in only if n not in GENERATORS]
    if unknown:
        raise SystemExit(f"Bilinmeyen belge: {unknown}; seçenekler: {list(GENERATORS)}")
    results = []
    for key, gen in GENERATORS.items():
        if not only or key in only:
            results += gen()
    for name, tris in results:
        print(f"  {name}: {tris} üçgen (ön yüz)")
    if not only:
        write_doc_md()
    print("OK ->", OUT)


if __name__ == "__main__":
    main()
