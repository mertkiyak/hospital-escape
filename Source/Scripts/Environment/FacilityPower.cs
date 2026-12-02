using System;
using UnityEngine;

/// <summary>
/// Tesisin ana elektriği (Oda 5). Güç iki koşulla gelir, sırası fark etmez: sigorta kutusu tamamlanmış
/// (<see cref="FuseBox"/>) ve jeneratör çalışıyor (<see cref="DieselGenerator"/>). İkisi de kendi tamamlandıklarında
/// (ve odaya dönüldüğünde kendi durumlarını kurarken) buraya bildirir.
/// Durum oyun oturumu boyunca <see cref="PuzzleMemory"/>'de, yani bütün sahneler aynı durumu görür;
/// her sahnedeki <see cref="PowerLighting"/> buna bakar ve <see cref="Changed"/>'i dinler.
/// </summary>
public static class FacilityPower
{
    private const string MemoryKey = "Tesis:Guc";
    private const int FusesBit = 1;
    private const int GeneratorBit = 2;
    private const int AllBits = FusesBit | GeneratorBit;

    /// <summary>
    /// Güç gelince ya da kesilince çalışır (yalnız <see cref="IsOn"/> değişince).
    /// Argümanlar: yeni durum, animasyonlu mu (false: odaya dönülürken durum kuruluyor, geçiş anında olsun).
    /// </summary>
    public static event Action<bool, bool> Changed;

    // Fast Play (domain reload kapalı) static alanları sıfırlamaz; eski sahnelerin dinleyicileri kalmasın.
    // Durumun kendisi PuzzleMemory'de, o da kendini sıfırlar.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetListeners() => Changed = null;

    private static int Flags => PuzzleMemory.TryLoad(MemoryKey, out int[] s) && s.Length > 0 ? s[0] : 0;

    public static bool FusesReady => (Flags & FusesBit) != 0;
    public static bool GeneratorRunning => (Flags & GeneratorBit) != 0;
    public static bool IsOn => (Flags & AllBits) == AllBits;

    public static void SetFusesReady(bool ready, bool animate = true) => SetFlag(FusesBit, ready, animate);
    public static void SetGeneratorRunning(bool running, bool animate = true) => SetFlag(GeneratorBit, running, animate);

    /// <summary>Test için iki koşulu birden ayarlar (menü: Hospital Escape > Işık > Gücü Aç / Gücü Kes).</summary>
    public static void Force(bool on, bool animate = true) => SetFlags(on ? AllBits : 0, animate);

    private static void SetFlag(int bit, bool value, bool animate)
    {
        int flags = Flags;
        SetFlags(value ? flags | bit : flags & ~bit, animate);
    }

    private static void SetFlags(int flags, bool animate)
    {
        bool was = IsOn;
        PuzzleMemory.Save(MemoryKey, new[] { flags });
        bool now = IsOn;
        if (now != was) Changed?.Invoke(now, animate);
    }
}
