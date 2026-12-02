using System;
using UnityEngine;

/// <summary>
/// Oyundan bağımsız gizli oyuncak koleksiyonu. Toplananlar envantere girmez; PlayerPrefs'te (<c>HE.Koleksiyon.*</c>)
/// kalıcı tutulur, yani Yeni Oyun da sıfırlamaz ve bir kez alınan oyuncak sahnede bir daha görünmez.
/// Hepsi toplanınca <see cref="Achievements.AllToys"/> başarımı açılır. Sahnedeki nesne: <see cref="Collectible"/>.
/// Yeni oyuncak eklemek: <see cref="All"/>'a kayıt + sahnedeki nesneye aynı id'yle Collectible.
/// </summary>
public static class Collectibles
{
    private const string Prefix = "HE.Koleksiyon.";

    public readonly struct Entry
    {
        public readonly string id, name, scene;
        public Entry(string id, string name, string scene)
        {
            this.id = id;
            this.name = name;
            this.scene = scene;
        }
    }

    public static readonly Entry[] All =
    {
        new Entry("ordek", "Lastik Ördek", "Scene01"),
        new Entry("top", "Top", "Scene04"),
        new Entry("tren", "Oyuncak Tren", "Scene06"),
        new Entry("domuz", "Oyuncak Domuz", "Scene07"),
        new Entry("kup", "Oyuncak Küp", "Scene08"),
    };

    /// <summary>Bir oyuncak toplanınca (id).</summary>
    public static event Action<string> Collected;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Collected = null;

    public static int Total => All.Length;

    public static int Count
    {
        get
        {
            int n = 0;
            foreach (Entry e in All)
            {
                if (IsCollected(e.id)) n++;
            }
            return n;
        }
    }

    public static int IndexOf(string id) => Array.FindIndex(All, e => e.id == id);

    public static bool IsCollected(string id) => !string.IsNullOrEmpty(id) && PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    /// <summary>Oyuncağı toplanmış işaretler; ilk kez toplandıysa true. Sonuncusuysa başarımı açar.</summary>
    public static bool Collect(string id)
    {
        if (string.IsNullOrEmpty(id) || IsCollected(id)) return false;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        Collected?.Invoke(id);
        if (Count >= Total) Achievements.Unlock(Achievements.AllToys);
        return true;
    }

    /// <summary>Koleksiyonu ve başarımlarını siler (test için).</summary>
    public static void ResetAll()
    {
        foreach (Entry e in All) PlayerPrefs.DeleteKey(Prefix + e.id);
        Achievements.ResetAll();
        Endings.ResetAll();
        PlayerPrefs.Save();
    }
}

/// <summary>
/// Kalıcı başarımlar (PlayerPrefs <c>HE.Basarim.*</c>). Duraklatma menüsünün Başarımlar bölümü <see cref="All"/>'ı listeler.
/// </summary>
public static class Achievements
{
    private const string Prefix = "HE.Basarim.";

    public const string AllToys = "kayip_oyuncaklar";

    public readonly struct Def
    {
        public readonly string id, title, description;
        /// <summary>İlerleme (şu an, hedef); yoksa null.</summary>
        public readonly Func<(int current, int target)> progress;

        public Def(string id, string title, string description, Func<(int, int)> progress = null)
        {
            this.id = id;
            this.title = title;
            this.description = description;
            this.progress = progress;
        }
    }

    public static readonly Def[] All =
    {
        new Def(AllToys, "Kayıp Oyuncaklar", "Hastanede saklı beş oyuncağın hepsini bul.",
            () => (Collectibles.Count, Collectibles.Total)),
        // Sonlar (Endings): id'ler Endings.Def.AchievementId ile aynı olmalı
        new Def("son_" + Endings.Escape, "Taburcu", "Tahliye asansörüyle hastaneden çık."),
        new Def("son_" + Endings.Lazarus, "Döngü", "Lazarus cihazına yeniden bağlan."),
    };

    /// <summary>Bir başarım açılınca (id).</summary>
    public static event Action<string> Unlocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Unlocked = null;

    public static bool IsUnlocked(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static int UnlockedCount
    {
        get
        {
            int n = 0;
            foreach (Def d in All)
            {
                if (IsUnlocked(d.id)) n++;
            }
            return n;
        }
    }

    public static Def? Find(string id)
    {
        foreach (Def d in All)
        {
            if (d.id == id) return d;
        }
        return null;
    }

    public static void Unlock(string id)
    {
        if (IsUnlocked(id)) return;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        Unlocked?.Invoke(id);
    }

    public static void ResetAll()
    {
        foreach (Def d in All) PlayerPrefs.DeleteKey(Prefix + d.id);
    }
}
