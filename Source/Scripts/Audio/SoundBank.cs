using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sesin ait olduğu grup; her grubun Ayarlar'da kendi seviyesi var (Arayüz, Efekt kaydırıcısını izler).</summary>
public enum SoundCategory
{
    Efekt,
    Arayuz,
    Ortam,
    Muzik,
}

/// <summary>
/// Oyunun ortak sesleri: ad → klipler (her çalışta biri rastgele seçilir), seviye, perde aralığı, kategori.
/// Ayrıca oda müziği / ortam sesi verilmemiş sahnelerin ve ana menünün varsayılanları.
/// Tek bir tane olur: <c>Assets/Resources/Ses/SesBankasi.asset</c> (<see cref="ResourcePath"/>), oyun açılınca yüklenir.
/// Menü: Hospital Escape > Ses > Ses Bankasını Kur.
/// </summary>
[CreateAssetMenu(fileName = "SesBankasi", menuName = "Hospital Escape/Ses Bankası")]
public class SoundBank : ScriptableObject
{
    public const string ResourcePath = "Ses/SesBankasi";

    [Serializable]
    public class Entry
    {
        [Tooltip("Koddaki ad (SoundIds). Değiştirme.")]
        public string id;

        [Tooltip("Varyasyonlar: her çalışta biri rastgele seçilir (aynısı arka arkaya gelmez). Boşsa ses çalmaz.")]
        public AudioClip[] clips = Array.Empty<AudioClip>();

        [Range(0f, 1.5f)] public float volume = 1f;

        [Tooltip("Her çalışta perde bu aralıktan rastgele seçilir; tekrar eden ses mekanik duyulmasın.")]
        public Vector2 pitch = new Vector2(0.96f, 1.04f);

        public SoundCategory category = SoundCategory.Efekt;

        [NonSerialized] public int lastIndex = -1;
    }

    [Serializable]
    public class RoomSet
    {
        [Tooltip("Gücün olmadığı haldeki müzik (döngü).")]
        public AudioClip music;

        [Tooltip("Tesiste güç varken çalan müzik; boşsa yukarıdaki çalar.")]
        public AudioClip musicPowered;

        [Range(0f, 1f)] public float musicVolume = 0.55f;

        [Tooltip("Oda tonu (havalandırma, uğultu...), döngü.")]
        public AudioClip ambience;

        [Tooltip("Güç varken oda tonu (floresan cızırtısı, havalandırma); boşsa yukarıdaki çalar.")]
        public AudioClip ambiencePowered;

        [Range(0f, 1f)] public float ambienceVolume = 0.5f;

        [Tooltip("Ara ara rastgele çalan uzak sesler (damla, gıcırtı...).")]
        public AudioClip[] randomSounds = Array.Empty<AudioClip>();

        [Tooltip("Rastgele seslerin aralığı (sn).")]
        public Vector2 randomInterval = new Vector2(18f, 45f);

        [Range(0f, 1f)] public float randomVolume = 0.35f;
    }

    [Header("Ortak sesler")]
    public List<Entry> entries = new List<Entry>();

    [Header("Odalar")]
    [Tooltip("Sahnede RoomAudio yoksa (ya da RoomAudio boş alanlarını buradan alıyorsa) çalan oda sesleri.")]
    public RoomSet defaultRoom = new RoomSet();

    [Tooltip("Ana menü.")]
    public RoomSet mainMenu = new RoomSet();

    [Header("Genel")]
    [Tooltip("Sahne değişince müzik / ortam sesinin geçiş süresi (sn).")]
    [Range(0f, 5f)] public float roomFade = 1.6f;

    [Tooltip("Güç gelip gidince müziğin / ortamın geçiş süresi (sn).")]
    [Range(0f, 8f)] public float powerFade = 3f;

    [Tooltip("Dünyadaki seslerin ekrandaki yerine göre sola / sağa kayma miktarı (0 = hep ortada).")]
    [Range(0f, 1f)] public float stereoWidth = 0.45f;

    [Tooltip("Duraklatma menüsü açıkken müziğin seviyesi.")]
    [Range(0f, 1f)] public float menuMusicDuck = 0.5f;

    [Tooltip("Bir nesne incelenirken müziğin / ortam sesinin seviyesi.")]
    [Range(0f, 1f)] public float inspectDuck = 0.75f;

    private Dictionary<string, Entry> lookup;

    public Entry Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (lookup == null || lookup.Count != entries.Count)
        {
            lookup = new Dictionary<string, Entry>();
            foreach (Entry e in entries)
                if (e != null && !string.IsNullOrEmpty(e.id)) lookup[e.id] = e;
        }
        return lookup.TryGetValue(id, out Entry entry) ? entry : null;
    }

    /// <summary>Kayıttan bir klip seçer (arka arkaya aynısı gelmez).</summary>
    public static AudioClip PickClip(Entry e)
    {
        if (e == null || e.clips == null || e.clips.Length == 0) return null;
        int count = 0;
        foreach (AudioClip c in e.clips) if (c != null) count++;
        if (count == 0) return null;

        int index;
        int guard = 0;
        do
        {
            index = UnityEngine.Random.Range(0, e.clips.Length);
        } while ((e.clips[index] == null || (count > 1 && index == e.lastIndex)) && ++guard < 32);
        if (e.clips[index] == null) return null;
        e.lastIndex = index;
        return e.clips[index];
    }

    private void OnValidate() => lookup = null;
}
