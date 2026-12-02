"""Ses sistemi için yer tutucu sesler üretir: Assets/Audio/YerTutucu/{Efekt,Arayuz,Ortam,Muzik}/*.wav

Hepsi bu script'te sentezlenir (telif yok). Amaç, gerçek sesler bulunana kadar oyunun sessiz kalmaması ve ses
sisteminin denenebilmesi; gerçek kayıtlar gelince ses bankasında (Assets/Resources/Ses/SesBankasi.asset)
ilgili kaydın kliplerini değiştir, bu dosyaları silebilirsin.

Dosya adları ses bankasındaki adlarla aynıdır (SoundIds). "_1", "_2" ile biten dosyalar aynı sesin
varyasyonlarıdır; "Hospital Escape > Ses > Ses Bankasını Kur" menüsü bunları aynı kayda toplar.
Ortam ve müzik döngüleri dikişsizdir (frekans uzayında periyodik üretilir).

Gerekenler: numpy. Çalıştırma: python Tools/generate_placeholder_sounds.py
Elle düzenleme; değiştirmek için script'i değiştirip yeniden çalıştır.
"""
import os
import wave

import numpy as np

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio", "YerTutucu")
rng = np.random.default_rng(1317)


# ---------------------------------------------------------------- Yardımcılar

def t_axis(dur):
    return np.arange(int(dur * SR)) / SR


def silence(dur):
    return np.zeros(int(dur * SR))


def env_ad(n, attack, decay):
    """Hızlı yükselen, üstel sönen zarf (saniye)."""
    t = np.arange(n) / SR
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    return a * np.exp(-np.maximum(t - attack, 0) / max(decay, 1e-4))


def env_hann(n):
    return np.sin(np.linspace(0, np.pi, n)) ** 2


def spectral_filter(x, lo=None, hi=None, periodic=False):
    """Yumuşak kenarlı yüksek / alçak geçiren (FFT). periodic=False ise kuyruk başa sarılmasın diye dolgu eklenir."""
    pad = 0 if periodic else int(0.3 * SR)
    y = np.concatenate([x, np.zeros(pad)])
    spec = np.fft.rfft(y)
    f = np.fft.rfftfreq(len(y), 1 / SR)
    m = np.ones_like(f)
    if lo:
        m *= 1 / (1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi:
        m *= 1 / (1 + (f / hi) ** 4)
    y = np.fft.irfft(spec * m, len(y))
    return y[: len(x)]


def noise(dur):
    return rng.standard_normal(int(dur * SR))


def periodic_noise(dur, lo=None, hi=None, tilt=0.0):
    """Döngüde dikişsiz gürültü: rastgele fazlı spektrumdan üretilir. tilt > 0 alçak frekansları güçlendirir."""
    n = int(dur * SR)
    f = np.fft.rfftfreq(n, 1 / SR)
    mag = np.ones_like(f)
    mag[1:] = 1 / np.maximum(f[1:], 20) ** tilt
    mag[0] = 0
    if lo:
        mag *= 1 / (1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi:
        mag *= 1 / (1 + (f / hi) ** 4)
    phase = rng.uniform(0, 2 * np.pi, len(f))
    y = np.fft.irfft(mag * np.exp(1j * phase), n)
    return y / (np.abs(y).max() + 1e-9)


def convolve(x, ir):
    n = len(x) + len(ir) - 1
    size = 1 << (n - 1).bit_length()
    y = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(ir, size), size)
    return y[:n]


def reverb(x, time=1.2, mix=0.35, hi=4000, periodic=False):
    """Basit oda yankısı: üstel sönen gürültü darbesiyle evrişim."""
    ir_len = int(time * SR)
    ir = rng.standard_normal(ir_len) * np.exp(-np.arange(ir_len) / SR / (time / 6.9))
    ir = spectral_filter(ir, hi=hi)
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    if periodic:
        # Döngü: dairesel evrişim, kuyruk başa sarılır
        spec = np.fft.rfft(x) * np.fft.rfft(ir, len(x))
        wet = np.fft.irfft(spec, len(x))
        return x * (1 - mix) + wet * mix * 3
    wet = convolve(x, ir)
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    return dry * (1 - mix) + wet * mix * 3


def tone(freq, dur, partials=((1, 1.0),), phase=0.0):
    t = t_axis(dur)
    return sum(a * np.sin(2 * np.pi * freq * k * t + phase) for k, a in partials)


def sweep(f0, f1, dur, curve=1.0):
    t = t_axis(dur)
    p = (t / dur) ** curve
    f = f0 + (f1 - f0) * p
    return np.sin(2 * np.pi * np.cumsum(f) / SR)


def place(buf, x, at):
    i = int(at * SR)
    end = min(len(buf), i + len(x))
    buf[i:end] += x[: end - i]
    return buf


def fit(*parts):
    n = max(len(p) for p in parts)
    return sum(np.concatenate([p, np.zeros(n - len(p))]) for p in parts)


def fade_tail(x, dur=0.02):
    n = min(len(x), int(dur * SR))
    x = x.copy()
    x[-n:] *= np.linspace(1, 0, n)
    return x


def trim_silence(x, threshold=1e-4):
    idx = np.nonzero(np.abs(x) > threshold * np.abs(x).max())[0]
    return x if len(idx) == 0 else x[: idx[-1] + 1]


def write(folder, name, x, peak_db=-3.0, loop=False):
    if not loop:
        x = fade_tail(trim_silence(x))
    x = x / (np.abs(x).max() + 1e-9) * 10 ** (peak_db / 20)
    path = os.path.join(ROOT, folder)
    os.makedirs(path, exist_ok=True)
    data = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(path, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print(f"{folder}/{name}.wav  {len(x) / SR:.2f} sn")


# ---------------------------------------------------------------- Ses parçaları

def click(freq=2500, dur=0.012, decay=0.003):
    n = int(dur * SR)
    return (np.sin(2 * np.pi * freq * np.arange(n) / SR) * 0.6 + rng.standard_normal(n) * 0.4) * env_ad(n, 0.0005, decay)


def whoosh(dur, lo, hi, rising=True, peak=0.6):
    n = int(dur * SR)
    x = noise(dur)
    p = np.linspace(0, 1, n)
    shape = np.sin(np.pi * np.clip(p / peak if rising else (1 - p) / (1 - peak), 0, 1) / 2) ** 2
    shape *= np.where(p < peak, 1, np.exp(-(p - peak) * 8)) if rising else np.where(p > 1 - peak, 1, np.exp(-((1 - peak) - p) * 8))
    # Bant zamanla kayar: iki banttan karıştırılır
    low = spectral_filter(x, lo=lo, hi=(lo + hi) / 2)
    high = spectral_filter(x, lo=(lo + hi) / 2, hi=hi)
    mix = p if rising else 1 - p
    return (low * (1 - mix) + high * mix) * shape


def creak(dur, rate0, rate1, resonances, seed_shift=0.0, amp_curve=0.6):
    """Menteşe gıcırtısı: düzensiz sürtünme darbeleri + rezonans (stick-slip)."""
    buf = np.zeros(int(dur * SR) + SR // 3)
    t = 0.0
    while t < dur:
        p = t / dur
        rate = rate0 + (rate1 - rate0) * p + 18 * np.sin(2 * np.pi * (p * 2.3 + seed_shift))
        rate *= 1 + 0.18 * rng.standard_normal()
        amp = np.sin(np.pi * min(p * 1.2, 1)) ** amp_curve * (0.55 + 0.45 * rng.random())
        buf[int(t * SR)] += amp
        t += 1 / max(rate, 12)
    ir_t = np.arange(int(0.02 * SR)) / SR
    ir = sum(np.sin(2 * np.pi * f * ir_t) * np.exp(-ir_t * d) / (i + 1)
             for i, (f, d) in enumerate(resonances))
    return spectral_filter(convolve(buf, ir), lo=250, hi=5000)


def thump(freq=65, dur=0.4, noise_amt=0.5, hi=900):
    n = int(dur * SR)
    t = np.arange(n) / SR
    f = freq * (1 + 1.5 * np.exp(-t * 40))
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * env_ad(n, 0.002, dur / 5)
    hit = spectral_filter(noise(dur), hi=hi) * env_ad(n, 0.001, 0.03) * noise_amt
    return body + hit


def wood_tok(freq=420, dur=0.12):
    n = int(dur * SR)
    return (tone(freq, dur, ((1, 1), (2.7, 0.4), (4.1, 0.15))) * env_ad(n, 0.001, 0.025)
            + spectral_filter(noise(dur), lo=800, hi=4000) * env_ad(n, 0.0005, 0.004) * 0.6)


def metal_rattle(count=4, span=0.3, base=2600):
    buf = silence(span + 0.25)
    for i in range(count):
        at = span * i / count + rng.uniform(-0.015, 0.015)
        n = int(0.07 * SR)
        f = base * rng.uniform(0.85, 1.15)
        hit = (tone(f, 0.07, ((1, 1), (1.47, 0.6), (2.31, 0.3))) * env_ad(n, 0.0005, 0.012)
               + rng.standard_normal(n) * env_ad(n, 0.0003, 0.004) * 0.8)
        place(buf, hit * rng.uniform(0.6, 1.0), max(at, 0))
        place(buf, thump(120, 0.08, 0.8, 1500) * 0.5, max(at, 0))
    return buf


def slide(dur, lo=250, hi=1800, rumble=38):
    n = int(dur * SR)
    t = np.arange(n) / SR
    x = spectral_filter(noise(dur), lo=lo, hi=hi)
    am = 0.6 + 0.4 * np.abs(np.sin(2 * np.pi * rumble * t + rng.uniform(0, 6)))
    return x * am * env_hann(n) ** 0.5


def bell(freq, dur=1.6, bright=1.0):
    n = int(dur * SR)
    partials = ((1, 1.0), (2.0, 0.35 * bright), (2.76, 0.25 * bright), (5.4, 0.08 * bright))
    t = np.arange(n) / SR
    return sum(a * np.sin(2 * np.pi * freq * k * t) * np.exp(-t * (1.6 + k * 0.9)) for k, a in partials) * env_ad(n, 0.003, 10)


def beep(freq, dur, square=0.15):
    n = int(dur * SR)
    x = tone(freq, dur, ((1, 1), (3, square), (5, square * 0.4)))
    e = np.ones(n)
    k = int(0.004 * SR)
    e[:k] = np.linspace(0, 1, k)
    e[-k:] = np.linspace(1, 0, k)
    return x * e


# ---------------------------------------------------------------- Arayüz / envanter

def build_ui():
    write("Arayuz", "ui_tik", click(2200, 0.03, 0.004), -6)
    write("Arayuz", "ui_uzerine", tone(1500, 0.04) * env_ad(int(0.04 * SR), 0.004, 0.01), -12)
    write("Arayuz", "menu_ac", reverb(whoosh(0.35, 300, 3000, True) + sweep(260, 520, 0.35) * env_hann(int(0.35 * SR)) * 0.15, 0.5, 0.2), -6)
    write("Arayuz", "menu_kapa", reverb(whoosh(0.3, 300, 3000, False) + sweep(520, 260, 0.3) * env_hann(int(0.3 * SR)) * 0.15, 0.5, 0.2), -6)

    for i, pitch in enumerate((1.0, 1.12, 0.9), 1):
        swish = whoosh(0.16, 1500, 7000, True, 0.7) * 0.7
        pluck = tone(880 * pitch, 0.25, ((1, 1), (2, 0.3))) * env_ad(int(0.25 * SR), 0.002, 0.05) * 0.5
        write("Arayuz", f"esya_al_{i}", fit(swish, np.concatenate([silence(0.09), pluck])), -5)
    for i, f in enumerate((380, 430), 1):
        write("Arayuz", f"esya_yuvaya_{i}", reverb(wood_tok(f, 0.15), 0.3, 0.15), -6)
    write("Arayuz", "yuva_sec", click(1800, 0.025, 0.003) * 0.8 + tone(1200, 0.025) * env_ad(int(0.025 * SR), 0.001, 0.006) * 0.4, -8)
    write("Arayuz", "birak_iptal", thump(150, 0.18, 0.3, 600), -8)

    write("Arayuz", "incele_ac", reverb(whoosh(0.32, 200, 2500, True, 0.75), 0.6, 0.25), -7)
    write("Arayuz", "incele_kapa", reverb(whoosh(0.28, 200, 2500, False, 0.75), 0.6, 0.25), -7)
    write("Arayuz", "kamera_don", whoosh(0.55, 120, 900, True, 0.5), -14)
    write("Arayuz", "gecis", reverb(whoosh(0.9, 150, 2500, True, 0.55), 1.0, 0.3), -6)

    # Ödül: koleksiyon pırıltısı ve başarım
    buf = silence(1.6)
    for i, f in enumerate((1046.5, 1318.5, 1568.0, 2093.0)):
        place(buf, bell(f, 1.0, 0.6) * 0.5, i * 0.06)
    write("Arayuz", "koleksiyon", reverb(buf, 1.2, 0.3), -4)
    buf = silence(3.0)
    for i, f in enumerate((523.25, 659.25, 783.99, 1046.5)):
        place(buf, bell(f, 2.2, 0.8) * 0.5, i * 0.11)
    pad = sum(tone(f, 2.4) for f in (261.63, 392.0, 523.25)) * env_ad(int(2.4 * SR), 0.4, 0.9) * 0.15
    write("Arayuz", "basarim", reverb(fit(buf, np.concatenate([silence(0.3), pad])), 1.6, 0.35), -3)


# ---------------------------------------------------------------- Kapı / dolap / çekmece

def build_doors():
    for i in (1, 2):
        latch = click(3200, 0.04, 0.006) * 0.8
        c = creak(0.9 + 0.15 * i, 45, 95, ((780, 220), (1450, 300), (2600, 420)), i * 0.37)
        write("Efekt", f"kapi_ac_{i}", reverb(fit(latch, np.concatenate([silence(0.05), c * 0.9])), 0.9, 0.25), -4)
    for i in (1, 2):
        th = thump(62 + 8 * i, 0.5, 0.6, 700)
        latch = np.concatenate([silence(0.04), click(2800, 0.04, 0.006) * 0.5])
        write("Efekt", f"kapi_kapa_{i}", reverb(fit(th, latch), 1.0, 0.3), -3)
    for i in (1, 2):
        write("Efekt", f"kapi_kilitli_{i}", reverb(metal_rattle(3 + i, 0.28, 2300), 0.6, 0.2), -4)

    for i in (1, 2):
        c = creak(0.42, 70, 120, ((1200, 300), (2300, 380), (3600, 500)), i * 0.21)
        write("Efekt", f"dolap_ac_{i}", reverb(fit(click(2600, 0.03, 0.004) * 0.6, c * 0.7), 0.5, 0.2), -6)
    for i, f in enumerate((300, 340), 1):
        write("Efekt", f"dolap_kapa_{i}", reverb(fit(wood_tok(f, 0.2), thump(110, 0.2, 0.4, 900) * 0.6), 0.5, 0.2), -5)
    write("Efekt", "dolap_kilitli", reverb(metal_rattle(3, 0.2, 3000), 0.5, 0.2), -6)

    write("Efekt", "kapak_ac", reverb(creak(0.35, 90, 140, ((1600, 380), (2900, 450)), 0.5) * 0.7, 0.4, 0.2), -7)
    write("Efekt", "kapak_kapa", reverb(fit(thump(140, 0.18, 0.4, 1200), wood_tok(520, 0.1) * 0.5), 0.4, 0.2), -6)

    for i in (1, 2):
        s = slide(0.38 + 0.05 * i, 300, 2000)
        stop = np.concatenate([silence(0.36 + 0.05 * i), wood_tok(260, 0.1) * 0.6])
        write("Efekt", f"cekmece_ac_{i}", reverb(fit(s, stop), 0.4, 0.15), -6)
    for i in (1, 2):
        s = slide(0.28, 300, 2000)
        stop = np.concatenate([silence(0.26), thump(120, 0.2, 0.5, 900) * 0.9])
        write("Efekt", f"cekmece_kapa_{i}", reverb(fit(s, stop), 0.4, 0.15), -5)
    write("Efekt", "cekmece_kilitli", reverb(fit(metal_rattle(2, 0.12, 2000), thump(140, 0.15, 0.5, 800)), 0.4, 0.15), -6)


# ---------------------------------------------------------------- Elektronik / ödül

def build_electronics():
    for i, f in enumerate((1050, 1180), 1):
        write("Efekt", f"bip_{i}", beep(f, 0.07), -10)
    buf = silence(0.3)
    place(buf, beep(880, 0.09), 0)
    place(buf, beep(1320, 0.12), 0.1)
    write("Efekt", "kabul", buf, -8)
    buf = silence(0.5)
    for k in range(2):
        place(buf, beep(155, 0.16, 0.8), k * 0.2)
    write("Efekt", "red", spectral_filter(buf, hi=3000), -8)

    # Bulmaca çözüldü: yumuşak, biraz hüzünlü çan arpeji + derin taban
    buf = silence(3.0)
    for i, f in enumerate((440.0, 659.25, 987.77, 1318.5)):
        place(buf, bell(f, 2.0, 0.7) * (0.7 - i * 0.08), i * 0.12)
    base = tone(110, 2.6, ((1, 1), (2, 0.3))) * env_ad(int(2.6 * SR), 0.05, 0.8) * 0.35
    write("Efekt", "bulmaca_cozuldu", reverb(fit(buf, base), 1.8, 0.4), -3)


# ---------------------------------------------------------------- Ortam

def build_ambience():
    L = 12.0  # sn; titreşim frekansları L'de tam tur atacak şekilde seçilir
    t = t_axis(L)
    rumble = periodic_noise(L, hi=220, tilt=1.0)
    air = periodic_noise(L, lo=500, hi=3500)
    hum = np.sin(2 * np.pi * 50 * t) * 0.05 + np.sin(2 * np.pi * 100 * t) * 0.02
    swell = 0.8 + 0.2 * np.sin(2 * np.pi * t / L * 2)
    room = rumble * 0.9 * swell + air * 0.05 + hum
    write("Ortam", "oda_tonu", reverb(room, 1.5, 0.3, 2500, periodic=True), -9, loop=True)

    # Güç var: floresan cızırtısı (100 Hz ve harmonikleri) + daha güçlü havalandırma
    buzz = sum(np.sin(2 * np.pi * 100 * k * t + k) / k ** 1.3 for k in range(1, 14))
    buzz *= 0.06 * (0.85 + 0.15 * np.sin(2 * np.pi * t / L * 3))
    vent = periodic_noise(L, lo=150, hi=1800, tilt=0.4)
    powered = rumble * 0.8 + vent * 0.35 + air * 0.08 + hum * 1.5 + spectral_filter(buzz, lo=90, hi=4000, periodic=True)
    write("Ortam", "oda_tonu_guclu", reverb(powered, 1.5, 0.25, 3000, periodic=True), -9, loop=True)

    # Uzak, ara ara çalan sesler
    for i, (f0, f1) in enumerate(((1100, 2100), (900, 1700)), 1):
        n = int(0.05 * SR)
        drip = sweep(f0, f1, 0.05, 0.5) * env_ad(n, 0.001, 0.012)
        write("Ortam", f"uzak_damla_{i}", reverb(drip, 1.6, 0.55, 5000), -8)
    c = creak(1.6, 25, 40, ((420, 120), (880, 160), (1300, 200)), 0.9)
    write("Ortam", "uzak_gicirti", reverb(spectral_filter(c, hi=1500), 2.5, 0.6, 2000), -10)
    n = int(2.5 * SR)
    tt = np.arange(n) / SR
    clang = sum(a * np.sin(2 * np.pi * 180 * k * tt) * np.exp(-tt * (1.2 + k)) for k, a in ((1, 1), (2.3, 0.6), (3.9, 0.4), (5.1, 0.2)))
    write("Ortam", "uzak_metal", reverb(spectral_filter(clang * env_ad(n, 0.002, 10), hi=1200), 3.0, 0.65, 1800), -10)


# ---------------------------------------------------------------- Müzik (drone)

def drone(L, notes, bright, wind, lfo_cycles):
    """L sn'lik dikişsiz drone: her nota L'de tam tur atar, hafif akortsuz ikiziyle yavaş dalgalanır."""
    t = t_axis(L)
    out = np.zeros(len(t))
    for i, (cycles, amp) in enumerate(notes):
        f = cycles / L
        lfo = 0.6 + 0.4 * np.sin(2 * np.pi * t * lfo_cycles[i % len(lfo_cycles)] / L + i)
        voice = (np.sin(2 * np.pi * f * t) + 0.6 * np.sin(2 * np.pi * (cycles + 1) / L * t)
                 + bright * 0.3 * np.sin(2 * np.pi * 2 * f * t) + bright * 0.12 * np.sin(2 * np.pi * 3 * f * t))
        out += voice * amp * lfo
    out += periodic_noise(L, lo=200, hi=1400) * wind * (0.7 + 0.3 * np.sin(2 * np.pi * t * 2 / L))
    return reverb(out, 3.0, 0.45, 2000, periodic=True)


def build_music():
    L = 32.0
    # Nota = L sn'deki tur sayısı (f = tur / L): 55 Hz → 1760
    write("Muzik", "drone_oda", drone(L, ((1760, 0.9), (3520, 0.5), (4186, 0.35), (5274, 0.3)), 0.3, 0.25, (1, 2, 3)), -8, loop=True)
    # Güç var: biraz daha aydınlık (majör üçlü, parlak harmonikler)
    write("Muzik", "drone_oda_guclu", drone(L, ((1760, 0.8), (3520, 0.5), (4434, 0.3), (5274, 0.35), (7040, 0.15)), 0.6, 0.15, (1, 2, 3)), -8, loop=True)
    # Ana menü: D kökü, daha yavaş
    write("Muzik", "drone_menu", drone(L, ((2349, 0.9), (3520, 0.4), (4698, 0.4), (5587, 0.2)), 0.4, 0.2, (1, 1, 2)), -8, loop=True)


if __name__ == "__main__":
    build_ui()
    build_doors()
    build_electronics()
    build_ambience()
    build_music()
