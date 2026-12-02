"""
Seçilen sesleri kaynaklarından keser, böler, döngü yapar ve Assets/Audio altına yazar.

Kaynaklar: Tools/Kaynak/Sesler/ (Docs/SesKaynaklari.md: hangi dosya nereden, hangi lisans).
Çıktı adı = ses bankasındaki kaydın adı (SoundIds): kapi_ac.wav, cark_tik_1.wav... Varyasyonlar _1, _2... diye
numaralanır; "Hospital Escape > Ses > Gerçek Sesleri Bankaya Ata" menüsü onları aynı adlı kayda koyar.

Bir sesin kesimini değiştirmek: aşağıdaki CUTS tablosunda o satırın başlangıç / bitiş saniyesini değiştir,
script'i yeniden çalıştır, Unity'de menüyü yeniden çalıştır:
    python Tools/process_sounds.py            # hepsi
    python Tools/process_sounds.py kapi_ac    # yalnız bu ad(lar)

Gerekenler: ffmpeg (PATH'te) ve numpy (pip install numpy).
"""
import os
import subprocess
import sys

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "Tools", "Kaynak", "Sesler")
OUT = os.path.join(ROOT, "Assets", "Audio")
SR = 44100


# ----------------------------------------------------------------------------------------------- yardımcılar

def load(name, stereo=False):
    path = os.path.join(SRC, name)
    ch = 2 if stereo else 1
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", str(ch), "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    x = np.frombuffer(raw, dtype=np.float32).copy()
    return x.reshape(-1, ch) if stereo else x


def cut(x, a, b=None):
    i = int(a * SR)
    j = len(x) if b is None else min(len(x), int(b * SR))
    return x[i:j].copy()


def fade(x, fin=0.005, fout=0.02):
    """Kesim yerlerinde tık olmasın diye kısa yumuşatma (sn)."""
    x = x.copy()
    n = len(x)
    a = min(n, int(fin * SR))
    b = min(n, int(fout * SR))
    shape = (lambda k: np.linspace(0, 1, k)) if x.ndim == 1 else (lambda k: np.linspace(0, 1, k)[:, None])
    if a > 0:
        x[:a] *= shape(a)
    if b > 0:
        x[n - b:] *= shape(b)[::-1]
    return x


def peak_norm(x, db=-3.0):
    p = np.abs(x).max()
    return x if p < 1e-6 else x * (10 ** (db / 20) / p)


def rms_norm(x, db):
    r = np.sqrt((x.astype(np.float64) ** 2).mean())
    return x if r < 1e-9 else x * (10 ** (db / 20) / r)


def loop(x, xfade=1.0):
    """Sonu başına çapraz geçişle bağlar: dosya tekrar ederken dikiş duyulmaz."""
    n = int(xfade * SR)
    body, tail = x[:-n].copy(), x[-n:]
    k = np.linspace(0, 1, n)
    if x.ndim == 2:
        k = k[:, None]
    body[:n] = body[:n] * np.sqrt(k) + tail * np.sqrt(1 - k)
    return body


def gain(x, db):
    return x * (10 ** (db / 20))


def mix(*parts):
    """(dizi, başlangıç sn) çiftlerini üst üste koyar."""
    n = max(int(t * SR) + len(p) for p, t in parts)
    out = np.zeros(n, dtype=np.float32)
    for p, t in parts:
        i = int(t * SR)
        out[i:i + len(p)] += p
    return out


def write(rel, x, ogg=False):
    path = os.path.join(OUT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    ch = 1 if x.ndim == 1 else x.shape[1]
    x = np.clip(x, -1, 1).astype(np.float32)
    codec = ["-c:a", "libvorbis", "-q:a", "6"] if ogg else ["-c:a", "pcm_s16le"]
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", str(ch), "-i", "-",
                    *codec, path], input=x.tobytes(), check=True)
    print(f"  {rel}  {len(x) / SR:.2f} sn")


def sfx(rel, src, a, b, fin=0.004, fout=0.03, db=-3.0):
    write(rel, peak_norm(fade(cut(load(src), a, b), fin, fout), db))


# ----------------------------------------------------------------------------------------------- kesimler
# Her işlev bir bankadaki ada (ya da ad grubuna) karşılık gelir. Saniyeler kaynak dosyadaki yerdir.

def kapi():
    sfx("Efekt/kapi_ac.wav", "px_1d.mp3", 0.25, 1.70, fout=0.3)            # 1d
    sfx("Efekt/kapi_kapa_1.wav", "px_2d_1.mp3", 0.05, 1.60, fout=0.4)       # 2d Door Close
    sfx("Efekt/kapi_kapa_2.wav", "px_2d_2.mp3", 0.42, 1.03, fout=0.06)      # 2d Door Shut
    sfx("Efekt/kapi_kilitli.wav", "fs_3a.ogg", 0.0, None, fout=0.05)        # 3a


def asansor():
    sfx("Efekt/asansor_kapi.wav", "px_5c.mp3", 0.0, None, fout=0.4)          # 5c (henüz davranışı yok)


def cekmece():
    # 6d: çekmece animasyonu 0.35 sn; ses tıklayınca hemen başlar (kaymanın ortasından), sondaki tok vuruş
    # animasyonun bittiği ~0.32. sn'ye denk gelir. OpenableDrawer animasyon bitince sesi kısıp keser.
    sfx("Efekt/cekmece_ac.wav", "px_6d_ac.mp3", 0.40, 0.85, fin=0.002, fout=0.08)
    sfx("Efekt/cekmece_kapa.wav", "px_6d_kapa.mp3", 0.26, 0.75, fin=0.002, fout=0.1)


def dolap():
    # 7b tek kayıtta açılış (0.28-0.62 menteşe + çarpma) ve kapanış (3.13-3.75); ses ilk olayla başlar, boşluk yok
    sfx("Efekt/dolap_ac.wav", "fs_7b.ogg", 0.26, 1.90, fin=0.002, fout=0.4)
    sfx("Efekt/dolap_kapa.wav", "fs_7b.ogg", 3.11, 4.50, fin=0.002, fout=0.3)


def kasa():
    sfx("Efekt/kasa_ac.wav", "mk_8d.wav", 0.0, 0.45, fout=0.1)              # 8d Safe lock


def anahtar():
    # 9e: "Turning key..." başında anahtar girer (0.06-0.58), 0.86-2.02 çevrilir; "Key Twist" tek çevirme
    sfx("Efekt/anahtar_sok.wav", "px_9e_2.mp3", 0.0, 0.66, fout=0.06)
    sfx("Efekt/anahtar_cevir_1.wav", "px_9e_1.mp3", 0.28, 0.95, fout=0.1)
    sfx("Efekt/anahtar_cevir_2.wav", "px_9e_2.mp3", 0.84, 2.05, fout=0.12)


def asma_kilit():
    sfx("Efekt/asma_kilit_ac.wav", "fs_10a.ogg", 0.0, None, fout=0.05)      # 10a


def cark():
    # 11a: kasa çarkının tıkları tek tek (başlangıç sn). Her tık 75 ms.
    starts = [0.620, 0.710, 0.790, 0.875, 0.975, 1.070, 1.155, 1.245]
    x = load("fs_11a.ogg")
    for i, s in enumerate(starts, 1):
        write(f"Efekt/cark_tik_{i}.wav", peak_norm(fade(cut(x, s - 0.004, s + 0.072), 0.002, 0.02), -3))


def elektronik():
    sfx("Efekt/bip.wav", "px_12a.mp3", 0.17, 0.56, fout=0.05)               # 12a
    sfx("Efekt/kabul.wav", "mk_13b.wav", 0.0, 0.60, fout=0.1)              # 13b Electronic lock success beeps
    sfx("Efekt/red.wav", "mk_14c.wav", 0.0, 0.40, fout=0.05)               # 14c System beep buzzer fail
    # 15c: kart kayarken; kayma 0.8 sn sürdüğü için kayma + sondaki tok okuma sesi (2.01) alındı, ses kamera
    # odaktan dönmeden biter. Sondaki kapı kolu / girme kısmı alınmadı.
    sfx("Efekt/kart_okut.wav", "fs_15c.ogg", 1.28, 2.25, fin=0.03, fout=0.12)


def elektrik():
    sfx("Efekt/salter.wav", "fs_16b.ogg", 0.0, None, fout=0.03)                # 16b
    sfx("Efekt/kivilcim.wav", "fs_17c.ogg", 0.05, 1.10, fin=0.01, fout=0.35)  # 17c (sigorta kıvılcımı 0.7 sn)
    # Güç gelişi: 19a'nın ilk floresan tıkırtıları + 18a'nın yükselen uğultusu
    flick = fade(cut(load("fs_19a.ogg"), 0.0, 1.60), 0.004, 0.2)
    hum = fade(cut(load("mk_18a.wav"), 0.0, 4.5), 0.8, 1.6)
    write("Efekt/guc_gelis.wav", peak_norm(mix((peak_norm(flick, -4), 0.0), (peak_norm(hum, -6), 0.55)), -3))


def pil():
    # 20c: başı değil ortası; 13.7 sn'de pil yuvaya kayar, 14.52'de oturur
    sfx("Efekt/pil_tak.wav", "fs_20c.ogg", 13.55, 14.42, fin=0.02, fout=0.05)
    sfx("Efekt/pil_klik.wav", "fs_20c.ogg", 14.46, 14.85, fin=0.003, fout=0.08)


def jenerator():
    run = load("fs_21c.ogg")                       # 21c: 1.1 sn'den sonra düzgün çalışan motor
    down = load("fs_22a.ogg")                      # 22a: devri düşüp susan motor
    up = down[::-1].copy()                         # tersi: devri yükselen motor (marş)
    write("Efekt/jenerator_dongu.wav", peak_norm(loop(cut(run, 60.0, 82.0), 1.5), -3))
    write("Efekt/jenerator_mars.wav", peak_norm(fade(cut(up, 0.0, 1.35), 0.15, 0.1), -4))
    catch = mix((fade(cut(up, 3.0, 4.5), 0.05, 0.6), 0.0), (fade(cut(run, 30.0, 32.0), 0.5, 0.6), 0.9))
    write("Efekt/jenerator_calis.wav", peak_norm(catch, -3))
    write("Efekt/jenerator_oksur.wav", peak_norm(fade(cut(down, 0.0, 2.4), 0.02, 0.8), -3))
    fan = load("fs_23c.ogg")                       # 23c
    write("Efekt/fan_kisa.wav", peak_norm(fade(cut(fan, 1.0, 2.2), 0.25, 0.6), -6))
    write("Efekt/fan_hizlan.wav", peak_norm(fade(cut(fan, 2.0, 4.6), 0.6, 0.9), -4))
    sfx("Efekt/yakit_dok.wav", "fs_26b.ogg", 4.30, 6.40, fin=0.15, fout=0.5)  # 26b (dolum 1.8 sn)


def sogutma():
    sfx("Efekt/vana_cevir.wav", "fs_24c.ogg", 1.25, 2.15, fin=0.02, fout=0.15)  # 24c yalnız kolun gıcırtısı
    sfx("Efekt/su_akis.wav", "fs_25c.ogg", 1.0, 5.5, fin=0.4, fout=1.2)          # 25c


def eczane():
    x = load("fs_27b.ogg")                          # 27b: dökme 0.65 sn sürüyor, iki parça
    write("Efekt/sise_dok_1.wav", peak_norm(fade(cut(x, 1.20, 2.15), 0.05, 0.3), -3))
    write("Efekt/sise_dok_2.wav", peak_norm(fade(cut(x, 2.75, 3.70), 0.05, 0.3), -3))
    sfx("Efekt/karistir.wav", "fs_28c.ogg", 1.30, 2.65, fin=0.05, fout=0.25)     # 28c (1.2 sn tur)
    o = load("fs_29d.ogg")                          # 29d: fan kalkışı, çalışma, duruş
    write("Efekt/isitma_calis.wav", peak_norm(fade(cut(o, 0.0, 4.6), 0.05, 0.8), -3))
    write("Efekt/isitma_bitti.wav", peak_norm(fade(cut(o, 16.0, 18.8), 0.3, 0.4), -3))


def vida():
    # 30c Quick switch click: tornavida dönerken kod her 0.2 sn'de bir çalar (ScrewedCover)
    sfx("Efekt/vida_sok.wav", "mk_30c.wav", 0.0, 0.22, fout=0.05)


def kapak():
    # Freesound 557587 Metal Dropping (haydenrem): 4.85 sn'de çarpar, 5.2'de seker, 6.6'ya kadar tıkırdar
    sfx("Efekt/kapak_dus.wav", "fs_kapak_dus.ogg", 4.82, 6.90, fin=0.003, fout=0.4)


def perde():
    # Freesound 443477 Shower Curtain on Rod (bwarpus99): metal halkalar rayda; perde animasyonu 0.8 sn
    sfx("Efekt/perde_ac.wav", "fs_perde.ogg", 2.64, 3.52, fin=0.01, fout=0.2)
    sfx("Efekt/perde_kapa.wav", "fs_perde.ogg", 5.30, 6.25, fin=0.01, fout=0.25)


def paspas():
    x = load("fs_32c.ogg")                          # 32c: her silme geçişi ~0.5 sn, 4 varyasyon
    for i, s in enumerate([0.05, 0.95, 1.85, 2.85], 1):
        write(f"Efekt/paspas_{i}.wav", peak_norm(fade(cut(x, s, s + 0.6), 0.06, 0.2), -3))


def plak():
    write("Efekt/plak_cizirti.wav", peak_norm(loop(cut(load("fs_33d.ogg"), 1.0, 21.0), 1.0), -6))  # 33d


def bilgisayar():
    x = load("fs_34b.ogg")                          # 34b: 0.5-12 sn fanlar kalkar, sonra uğultu
    write("Efekt/pc_acilis.wav", peak_norm(fade(cut(x, 0.3, 12.5), 0.05, 2.0), -3))
    write("Efekt/pc_dongu.wav", peak_norm(loop(cut(x, 20.0, 46.0), 2.0), -3))
    sfx("Efekt/crt_acilis.wav", "fs_35a.ogg", 0.15, 3.60, fin=0.01, fout=0.8)    # 35a


def kagit():
    sfx("Efekt/kagit.wav", "mk_36a.wav", 0.0, 0.50, fin=0.01, fout=0.08)         # 36a Paper slide


def oyuncak():
    x = load("fs_37b.ogg")                          # 37b: tek sıkma ve çift sıkma
    write("Efekt/oyuncak_ordek_1.wav", peak_norm(fade(cut(x, 0.69, 0.88), 0.005, 0.05), -3))
    write("Efekt/oyuncak_ordek_2.wav", peak_norm(fade(cut(x, 1.25, 1.62), 0.005, 0.06), -3))


def arayuz():
    k = "kenney_ui/"                                # 38a Kenney UI Audio
    for i, n in enumerate(["click2", "click3", "click4"], 1):
        write(f"Arayuz/ui_tik_{i}.wav", peak_norm(load(k + n + ".ogg"), -3))
    for i, n in enumerate(["rollover2", "rollover3"], 1):
        write(f"Arayuz/ui_uzerine_{i}.wav", peak_norm(load(k + n + ".ogg"), -3))
    write("Arayuz/esya_al.wav", peak_norm(fade(load("fs_39a.ogg"), 0.001, 0.01), -3))   # 39a
    sfx("Arayuz/basarim.wav", "mk_40a.wav", 0.0, 2.0, fout=0.3)                          # 40a Achievement bell


def ortam():
    vent = loop(cut(load("fs_41c.ogg"), 15.0, 71.0), 3.0)             # 41c Ventilation shaft
    write("Ortam/oda_tonu.ogg", rms_norm(vent, -22), ogg=True)
    hum = loop(cut(load("mk_18a.wav"), 2.0, 26.0), 2.0)               # güç varken üstüne elektrik uğultusu
    hum = np.tile(hum, int(np.ceil(len(vent) / len(hum))))[:len(vent)]
    write("Ortam/oda_tonu_guclu.ogg", rms_norm(rms_norm(vent, -22) + rms_norm(hum, -30), -21), ogg=True)


def muzik():
    m = load("px_42d.mp3", stereo=True)                                # 42d SolarFLEX
    write("Muzik/oda_muzik.ogg", peak_norm(fade(cut(m, 0.25, 251.5), 0.5, 4.0), -2), ogg=True)


JOBS = {f.__name__: f for f in [kapi, asansor, cekmece, dolap, kasa, anahtar, asma_kilit, cark, elektronik,
                                elektrik, pil, jenerator, sogutma, eczane, vida, kapak, perde, paspas, plak, bilgisayar, kagit,
                                oyuncak, arayuz, ortam, muzik]}

if __name__ == "__main__":
    names = sys.argv[1:] or list(JOBS)
    for n in names:
        job = JOBS.get(n) or next((f for k, f in JOBS.items() if n.startswith(k)), None)
        if job is None:
            print("Bilinmeyen:", n, "— seçenekler:", ", ".join(JOBS))
            continue
        print(job.__name__)
        job()
