using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncu ayarları: ses, grafik kalitesi (Düşük / Orta / Yüksek) ve ipuçları. Mobil oyun olduğu için çözünürlük,
/// tam ekran, VSync ve kare hızı ayarı yok: kare hızı sabit (mobilde 60). PlayerPrefs'te saklanır, oyun açılırken
/// (ilk sahne yüklenmeden) uygulanır. Ayarlar ekranları (<see cref="SettingsRows"/>) buradaki Set* metodlarını çağırır;
/// değişiklik anında uygulanır, <see cref="Save"/> diske yazar.
/// </summary>
public static class GameSettings
{
    private const string Prefix = "HE.Ayar.";

    /// <summary>Herhangi bir ayar değişince (ör. ses, ipuçları).</summary>
    public static event Action Changed;

    public static float MasterVolume { get; private set; } = 1f;

    /// <summary>Ses açık mı (kapalıyken ana ses seviyesi korunur, yalnız susturulur)?</summary>
    public static bool SoundOn { get; private set; } = true;

    /// <summary>Kategori seviyeleri (ana sesle çarpılır): müzik, oda tonu / uzak sesler, efektler + arayüz.</summary>
    public static float MusicVolume { get; private set; } = 1f;
    public static float AmbienceVolume { get; private set; } = 1f;
    public static float EffectsVolume { get; private set; } = 1f;

    /// <summary>QualitySettings.names içindeki sıra.</summary>
    public static int Quality { get; private set; }

    /// <summary>Ayarlarda gösterilen kalite seviyeleri (Project Settings > Quality'deki adlar) ve oyuncuya görünen adları.</summary>
    public static readonly string[] QualityLevelNames = { "Dusuk", "Orta", "Yuksek" };
    public static readonly string[] QualityLevelLabels = { "Düşük", "Orta", "Yüksek" };

    /// <summary>Mobilde sabit kare hızı.</summary>
    public const int MobileFrameRate = 60;

    /// <summary>Envanter / inceleme ipucu yazıları.</summary>
    public static bool ShowHints { get; private set; } = true;

    private static int defaultQuality = -1;

    // Fast Play (domain reload kapalı) static'leri sıfırlamaz: dinleyiciler eski sahnelerden kalmasın
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Changed = null;
        defaultQuality = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Load();
        ApplyAll();
    }

    // ---------------------------------------------------------------- Okuma / yazma

    public static void Load()
    {
        if (defaultQuality < 0) defaultQuality = QualitySettings.GetQualityLevel();

        MasterVolume = PlayerPrefs.GetFloat(Prefix + "AnaSes", 1f);
        SoundOn = PlayerPrefs.GetInt(Prefix + "SesAcik", 1) == 1;
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "MuzikSes", 1f));
        AmbienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "OrtamSes", 1f));
        EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "EfektSes", 1f));

        string qualityName = PlayerPrefs.GetString(Prefix + "Kalite", "");
        int q = Array.IndexOf(QualitySettings.names, qualityName);
        Quality = q >= 0 ? q : defaultQuality;

        ShowHints = PlayerPrefs.GetInt(Prefix + "Ipuclari", 1) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat(Prefix + "AnaSes", MasterVolume);
        PlayerPrefs.SetInt(Prefix + "SesAcik", SoundOn ? 1 : 0);
        PlayerPrefs.SetFloat(Prefix + "MuzikSes", MusicVolume);
        PlayerPrefs.SetFloat(Prefix + "OrtamSes", AmbienceVolume);
        PlayerPrefs.SetFloat(Prefix + "EfektSes", EffectsVolume);
        if (Quality >= 0 && Quality < QualitySettings.names.Length)
            PlayerPrefs.SetString(Prefix + "Kalite", QualitySettings.names[Quality]);
        foreach (string old in RemovedKeys) PlayerPrefs.DeleteKey(Prefix + old); // kaldırılan ayarların eski kayıtları
        PlayerPrefs.SetInt(Prefix + "Ipuclari", ShowHints ? 1 : 0);
        PlayerPrefs.Save();
    }

    private static readonly string[] RemovedKeys = { "TamEkran", "GenislikPx", "YukseklikPx", "VSync", "KareHizi", "ArayuzBoyutu" };

    /// <summary>Bütün ayarları varsayılana döndürür (kaydedilmiş tercihler silinir).</summary>
    public static void ResetToDefaults()
    {
        foreach (string key in new[] { "AnaSes", "SesAcik", "MuzikSes", "OrtamSes", "EfektSes", "Kalite", "Ipuclari" })
            PlayerPrefs.DeleteKey(Prefix + key);
        foreach (string old in RemovedKeys) PlayerPrefs.DeleteKey(Prefix + old);
        PlayerPrefs.Save();
        Load();
        ApplyAll();
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- Değiştirme

    public static void SetMasterVolume(float v)
    {
        MasterVolume = Mathf.Clamp01(v);
        SoundOn = MasterVolume > 0.001f; // kaydırıcı sıfırda = ses kapalı
        ApplyAudio();
        Changed?.Invoke();
    }

    public static void SetSoundOn(bool on)
    {
        SoundOn = on;
        if (on && MasterVolume < 0.05f) MasterVolume = 1f; // sıfıra çekilmiş sesi açınca bir şey duyulsun
        ApplyAudio();
        Changed?.Invoke();
    }

    public static void SetMusicVolume(float v)
    {
        MusicVolume = Mathf.Clamp01(v);
        Changed?.Invoke();
    }

    public static void SetAmbienceVolume(float v)
    {
        AmbienceVolume = Mathf.Clamp01(v);
        Changed?.Invoke();
    }

    public static void SetEffectsVolume(float v)
    {
        EffectsVolume = Mathf.Clamp01(v);
        Changed?.Invoke();
    }

    public static void SetQuality(int index)
    {
        if (index < 0 || index >= QualitySettings.names.Length) return;
        Quality = index;
        ApplyQuality();
        ApplyFrameRate(); // kalite seviyesi vSyncCount'u da değiştirir
        Changed?.Invoke();
    }

    public static void SetShowHints(bool on)
    {
        ShowHints = on;
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- Uygulama

    public static void ApplyAll()
    {
        ApplyAudio();
        ApplyQuality();
        ApplyFrameRate();
    }

    private static void ApplyAudio() => AudioListener.volume = SoundOn ? MasterVolume : 0f;

    private static void ApplyQuality()
    {
        if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
            QualitySettings.SetQualityLevel(Quality, true);
    }

    // Sabit: mobilde 60 FPS (VSync yok sayılır), masaüstünde (editör, test) ekranın yenilemesiyle
    private static void ApplyFrameRate()
    {
        bool mobile = Application.isMobilePlatform;
        QualitySettings.vSyncCount = mobile ? 0 : 1;
        Application.targetFrameRate = mobile ? MobileFrameRate : -1;
        // Bulmaca düşünülürken ekrana uzun süre dokunulmaz: telefon ekranı karartıp kilitlemesin
        if (mobile) Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }

    // ---------------------------------------------------------------- Seçenek listeleri

    /// <summary>
    /// Ayarlarda gösterilecek kalite seviyeleri: Düşük / Orta / Yüksek (Project Settings > Quality'de olanlar,
    /// bu sırayla). Hiçbiri yoksa (eski proje ayarı) bütün seviyeler adlarıyla.
    /// </summary>
    public static List<(int level, string label)> QualityOptions()
    {
        var list = new List<(int, string)>();
        string[] names = QualitySettings.names;
        for (int i = 0; i < QualityLevelNames.Length; i++)
        {
            int level = Array.IndexOf(names, QualityLevelNames[i]);
            if (level >= 0) list.Add((level, QualityLevelLabels[i]));
        }
        if (list.Count == 0)
            for (int i = 0; i < names.Length; i++) list.Add((i, names[i]));
        return list;
    }
}
