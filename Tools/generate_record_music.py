"""Pikaptaki üç plak için yer tutucu müzikleri üretir: Assets/Audio/Plak/Plak_{Kirmizi,Mavi,Sari}.wav

Besteler bu script'e aittir (telif yok). Kuyruklar parçanın başına sarılır, yani döngü dikişsizdir; üstüne eski plak
hışırtısı eklenir. Sadece standart kütüphane kullanır. Çalıştırma: python Tools/generate_record_music.py

Kendi müziğini kullanacaksan bu script'e gerek yok: Unity'de plağın VinylRecord > Ses alanına klibi sürükle.
"""
import array
import math
import os
import random
import wave

SAMPLE_RATE = 22050
OUT_DIR = os.path.join(os.path.dirname(__file__), "..", "Assets", "Audio", "Plak")

NOTE_INDEX = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def freq(note):
    """'A4', 'F#3', 'Bb2' -> Hz"""
    name, octave = note[:-1], int(note[-1])
    semitone = NOTE_INDEX[name[0]] + name.count("#") - name.count("b")
    return 440.0 * 2 ** ((semitone + 12 * (octave + 1) - 69) / 12)


def add_note(buf, start, duration, hz, volume, harmonics, decay):
    """Sönümlü, birkaç harmonikli nota; taşan kısım başa sarılır."""
    length = len(buf)
    first = int(start * SAMPLE_RATE)
    count = int((duration + 1.0 / decay) * SAMPLE_RATE)
    step = 2 * math.pi * hz / SAMPLE_RATE
    for i in range(count):
        t = i / SAMPLE_RATE
        env = min(1.0, t / 0.006) * math.exp(-decay * t) * min(1.0, (count - i) / 800)
        sample = sum(amp * math.sin(step * i * (n + 1)) for n, amp in enumerate(harmonics))
        buf[(first + i) % length] += volume * env * sample


def add_part(buf, notes, beat, volume, harmonics, decay):
    """notes: (başlangıç vuruşu, süre vuruşu, nota veya nota listesi)"""
    for start, duration, pitch in notes:
        for p in pitch if isinstance(pitch, (list, tuple)) else [pitch]:
            add_note(buf, start * beat, duration * beat, freq(p), volume, harmonics, decay)


def finish(buf, path, seed, crackle=0.035):
    """Yumuşak alçak geçiren + hışırtı + tepe normalizasyonu, sonra 16 bit mono WAV."""
    rng = random.Random(seed)
    length = len(buf)

    smoothed = [0.0] * length
    state = buf[-1]
    for i in range(length):
        state += 0.55 * (buf[i] - state)
        smoothed[i] = state

    peak = max(abs(s) for s in smoothed) or 1.0
    out = array.array("h")
    pop = 0.0
    for s in smoothed:
        if rng.random() < 0.0012:
            pop = rng.uniform(0.3, 1.0) * rng.choice((-1, 1))
        pop *= 0.6
        value = 0.82 * s / peak + crackle * (pop + 0.12 * rng.uniform(-1, 1))
        out.append(max(-32767, min(32767, int(value * 32767))))

    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(out.tobytes())
    print(f"{os.path.normpath(path)}: {length / SAMPLE_RATE:.1f} sn")


def bars(chords, beats_per_bar, pattern):
    """Akor listesini tekrar eden eşlik kalıbına çevirir. pattern: (vuruş, süre, akordaki nota sırası)"""
    notes = []
    for bar, chord in enumerate(chords):
        for beat, duration, index in pattern:
            pitch = chord[index] if isinstance(index, int) else [chord[i] for i in index]
            notes.append((bar * beats_per_bar + beat, duration, pitch))
    return notes


def red_waltz():
    """Kırmızı: la minörde yorgun bir vals."""
    beat = 0.62
    chords = [
        ("A2", "C4", "E4", "A4"), ("A2", "C4", "E4", "A4"), ("D3", "D4", "F4", "A4"), ("A2", "C4", "E4", "A4"),
        ("E3", "D4", "E4", "G#4"), ("E3", "D4", "E4", "G#4"), ("A2", "C4", "E4", "A4"), ("E3", "B3", "E4", "G#4"),
        ("F3", "C4", "F4", "A4"), ("F3", "C4", "F4", "A4"), ("D3", "D4", "F4", "A4"), ("D3", "D4", "F4", "A4"),
        ("A2", "C4", "E4", "A4"), ("E3", "D4", "E4", "G#4"), ("A2", "C4", "E4", "A4"), ("A2", "C4", "E4", "A4"),
    ]
    melody = [
        (0, 2, "E5"), (2, 1, "C5"), (3, 2, "A4"), (5, 1, "C5"), (6, 2, "F5"), (8, 1, "E5"), (9, 3, "C5"),
        (12, 2, "D5"), (14, 1, "E5"), (15, 2, "B4"), (17, 1, "D5"), (18, 2, "C5"), (20, 1, "A4"), (21, 3, "B4"),
        (24, 2, "A5"), (26, 1, "G5"), (27, 2, "F5"), (29, 1, "E5"), (30, 2, "D5"), (32, 1, "E5"), (33, 3, "F5"),
        (36, 2, "E5"), (38, 1, "C5"), (39, 2, "B4"), (41, 1, "G#4"), (42, 6, "A4"),
    ]
    buf = [0.0] * int(16 * 3 * beat * SAMPLE_RATE)
    add_part(buf, bars(chords, 3, [(0, 1.5, 0), (1, 0.8, (1, 2)), (2, 0.8, (2, 3))]), beat, 0.16, (1, 0.35, 0.1), 3.2)
    add_part(buf, melody, beat, 0.3, (1, 0.45, 0.2, 0.08), 1.9)
    return buf


def blue_lullaby():
    """Mavi: mi minörde, müzik kutusu gibi yavaş bir ninni."""
    beat = 0.5
    chords = [
        ("E3", "G4", "B4", "E5"), ("C3", "G4", "C5", "E5"), ("G3", "G4", "B4", "D5"), ("D3", "F#4", "A4", "D5"),
        ("E3", "G4", "B4", "E5"), ("A2", "A4", "C5", "E5"), ("B2", "F#4", "B4", "D#5"), ("E3", "G4", "B4", "E5"),
        ("C3", "G4", "C5", "E5"), ("G3", "G4", "B4", "D5"), ("A2", "A4", "C5", "E5"), ("B2", "F#4", "A4", "D#5"),
    ]
    melody = [
        (0, 3, "B5"), (3, 1, "A5"), (4, 2, "G5"), (6, 2, "E5"), (8, 2, "D5"), (10, 2, "G5"), (12, 4, "F#5"),
        (16, 3, "G5"), (19, 1, "F#5"), (20, 2, "E5"), (22, 2, "C6"), (24, 2, "B5"), (26, 2, "F#5"), (28, 4, "E5"),
        (32, 2, "G5"), (34, 2, "C6"), (36, 2, "B5"), (38, 2, "D5"), (40, 2, "E5"), (42, 2, "A5"), (44, 4, "F#5"),
    ]
    buf = [0.0] * int(12 * 4 * beat * SAMPLE_RATE)
    pattern = [(0, 2, 0), (1, 1, 1), (2, 1, 2), (3, 1, 3)]
    add_part(buf, bars(chords, 4, pattern), beat, 0.17, (1, 0.15, 0.3), 2.6)
    add_part(buf, melody, beat, 0.3, (1, 0.1, 0.5, 0.05, 0.18), 1.6)
    return buf


def yellow_swing():
    """Sarı: re minörde, yürüyen baslı ağır bir salon cazı."""
    beat = 0.5
    swing = 0.16
    walking = [
        "D3", "F3", "A3", "C4", "G2", "Bb2", "D3", "F3", "C3", "E3", "G3", "Bb3", "F2", "A2", "C3", "E3",
        "Bb2", "D3", "F3", "A3", "E2", "G2", "Bb2", "D3", "A2", "C#3", "E3", "G3", "D3", "A2", "D3", "C#3",
        "D3", "F3", "A3", "C4", "G2", "Bb2", "D3", "F3", "E2", "G2", "Bb2", "D3", "A2", "C#3", "E3", "G3",
    ]
    comp = [
        ("F4", "A4", "C5"), ("F4", "Bb4", "D5"), ("E4", "G4", "Bb4"), ("E4", "A4", "C5"),
        ("F4", "A4", "D5"), ("D4", "G4", "Bb4"), ("E4", "G4", "C#5"), ("F4", "A4", "D5"),
        ("F4", "A4", "C5"), ("F4", "Bb4", "D5"), ("D4", "G4", "Bb4"), ("E4", "G4", "C#5"),
    ]
    melody = [
        (0, 1.5, "A5"), (1.5 + swing, 0.5, "G5"), (2, 1, "F5"), (3, 1, "D5"), (4, 2, "Bb5"), (6.5 + swing, 1.5, "A5"),
        (8, 1, "G5"), (9, 0.5, "E5"), (9.5 + swing, 0.5, "F5"), (10, 2, "G5"), (12.5 + swing, 3, "A5"),
        (16, 1, "D6"), (17, 1, "C6"), (18, 1, "Bb5"), (19, 1, "A5"), (20, 1.5, "G5"), (21.5 + swing, 0.5, "F5"),
        (22, 2, "E5"), (24, 1, "F5"), (25, 1, "A5"), (26, 2, "C#6"), (28, 4, "D6"),
        (32.5 + swing, 1, "C6"), (33.5 + swing, 1, "A5"), (35, 1, "F5"), (36, 2, "Bb5"), (38.5 + swing, 1, "G5"),
        (40, 1, "E5"), (41, 1, "G5"), (42, 1, "Bb5"), (43, 1, "C#6"), (44, 4, "A5"),
    ]
    buf = [0.0] * int(48 * beat * SAMPLE_RATE)
    add_part(buf, [(i, 0.95, n) for i, n in enumerate(walking)], beat, 0.3, (1, 0.5, 0.12), 3.0)
    add_part(buf, [(bar * 4 + b, 0.6, c) for bar, c in enumerate(comp) for b in (1 + swing, 2.5 + swing)], beat, 0.08, (1, 0.3, 0.1), 4.5)
    add_part(buf, melody, beat, 0.27, (1, 0.6, 0.3, 0.15), 1.5)
    return buf


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    finish(red_waltz(), os.path.join(OUT_DIR, "Plak_Kirmizi.wav"), seed=1)
    finish(blue_lullaby(), os.path.join(OUT_DIR, "Plak_Mavi.wav"), seed=2)
    finish(yellow_swing(), os.path.join(OUT_DIR, "Plak_Sari.wav"), seed=3)


if __name__ == "__main__":
    main()
