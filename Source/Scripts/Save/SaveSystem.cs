using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyunun ilerlemesini diske yazar ve oyun yeniden açılınca geri getirir (Ana Menü > Devam Et).
/// Kaydedilen: bulunulan oda, gelinen oda (SceneDoorMemory), bütün bulmaca durumları (PuzzleMemory),
/// envanterdeki eşyalar (sırasıyla, inceleme açılarıyla), toplanmış eşyalar ve dünyaya takılı eşyalar.
/// Koleksiyon, başarımlar, görülen sonlar ve ayarlar zaten PlayerPrefs'te, burada değil.
///
/// Ne zaman: durum değiştikçe birkaç saniyede bir, oda değişince, uygulama arka plana atılınca
/// (telefon oyunu orada sessizce kapatabilir) ve çıkarken. Yalnız Yeni Oyun / Devam Et ile başlamış bir
/// oturum kaydedilir: editörde doğrudan bir sahneden Play'e basmak kaydı ezmez. Son ara sahnesi ve son ekranı
/// sırasında yazılmaz; asıl sondan ana menüye dönmek (ResetSession) kaydı siler.
///
/// Envanterdeki eşyalar sahne nesneleri olduğu için diskten kendileri dönemez; her eşyanın bir kopyası
/// <see cref="ItemCatalog"/>'da durur (Hospital Escape > Kayıt > Eşya Kataloğunu Kur). Katalogda olmayan
/// eşya geri yüklenemezse "toplanmadı" sayılır, yani kendi odasında yeniden belirir.
/// </summary>
public static class SaveSystem
{
    public const int FormatVersion = 1;
    private const string FileName = "kayit.json";
    private const float AutoSaveInterval = 2f;

    private static SaveData loaded;   // diskte bulunan, henüz uygulanmamış kayıt
    private static bool sessionActive;
    private static string lastSignature;

    public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>Diskte devam edilebilecek bir kayıt var (henüz uygulanmadı).</summary>
    public static bool HasSave => loaded != null && !string.IsNullOrEmpty(loaded.scene) &&
                                  Application.CanStreamedLevelBeLoaded(loaded.scene);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = null;
        sessionActive = false;
        lastSignature = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        loaded = ReadFromDisk();
        var runner = new GameObject("SaveSystem") { hideFlags = HideFlags.HideInHierarchy };
        UnityEngine.Object.DontDestroyOnLoad(runner);
        runner.AddComponent<SaveRunner>();
    }

    // ---------------------------------------------------------------- Oturum

    /// <summary>Yeni Oyun / Devam Et çağırır: bundan sonraki durum kaydedilir.</summary>
    internal static void BeginSession()
    {
        sessionActive = true;
        lastSignature = null;
    }

    /// <summary>Kaydı siler ve oturumu kapatır (Yeni Oyun öncesi, asıl sonun bitişi).</summary>
    public static void Delete()
    {
        loaded = null;
        sessionActive = false;
        lastSignature = null;
        TryDelete(FilePath);
        TryDelete(FilePath + ".tmp");
    }

    /// <summary>
    /// Diskteki kaydı belleğe uygular (bulmacalar, envanter) ve hangi odaya dönüleceğini verir.
    /// Ana menüdeyken, sahne yüklenmeden önce çağrılır ki odadaki eşyalar "toplanmış mı?" sorusunu doğru cevaplasın.
    /// </summary>
    internal static bool ApplyLoaded(out string scene, out string previousScene)
    {
        scene = previousScene = null;
        if (!HasSave) return false;
        SaveData data = loaded;
        loaded = null;

        PuzzleMemory.Clear();
        if (data.puzzles != null)
        {
            foreach (SaveData.Puzzle p in data.puzzles)
                if (!string.IsNullOrEmpty(p.key) && p.state != null) PuzzleMemory.Save(p.key, p.state);
        }

        Inventory.GetOrCreate().RestoreState(data);

        scene = data.scene;
        previousScene = string.IsNullOrEmpty(data.previousScene) ? null : data.previousScene;
        return true;
    }

    // ---------------------------------------------------------------- Yazma

    private static bool CanSave => sessionActive && !EndingScreen.BlocksInput;

    // Kaydedilecek oda: oyundaysa etkin sahne, ana menüdeyse bırakılan oda (yoksa kaydedecek bir şey yok)
    private static string CurrentScene(out string previousScene)
    {
        if (GameFlow.InMainMenu)
        {
            previousScene = GameFlow.SessionPreviousScene;
            return GameFlow.SessionScene;
        }
        previousScene = SceneDoorMemory.PreviousScene;
        return SceneManager.GetActiveScene().name;
    }

    /// <summary>Durum değiştiyse (ya da force) hemen yazar.</summary>
    public static void SaveNow(bool force = false)
    {
        if (!CanSave) return;
        string scene = CurrentScene(out string previous);
        if (string.IsNullOrEmpty(scene) || scene == GameFlow.MainMenuScene) return;

        string signature = $"{scene}|{previous}|{PuzzleMemory.Version}|{Inventory.StateVersion}";
        if (!force && signature == lastSignature) return;

        var data = new SaveData
        {
            version = FormatVersion,
            scene = scene,
            previousScene = previous ?? "",
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
        };
        foreach (KeyValuePair<string, int[]> kv in PuzzleMemory.All)
            data.puzzles.Add(new SaveData.Puzzle { key = kv.Key, state = kv.Value });
        if (Inventory.Instance != null) Inventory.Instance.ExportState(data);

        if (WriteToDisk(data)) lastSignature = signature;
    }

    internal static void Tick()
    {
        if (GameFlow.IsLoading) return;
        SaveNow();
    }

    private static bool WriteToDisk(SaveData data)
    {
        string path = FilePath;
        string tmp = path + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonUtility.ToJson(data));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Kayıt yazılamadı: " + e.Message);
            return false;
        }
    }

    private static SaveData ReadFromDisk()
    {
        string path = FilePath;
        // Yazarken kesilmişse geçici dosya kalmış olabilir
        if (!File.Exists(path) && File.Exists(path + ".tmp")) path += ".tmp";
        if (!File.Exists(path)) return null;
        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            if (data == null || data.version < 1 || data.version > FormatVersion) return null;
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] Kayıt okunamadı, yok sayılıyor: " + e.Message);
            return null;
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] Kayıt silinemedi: " + e.Message); }
    }

    // ---------------------------------------------------------------- Zamanlayıcı

    private class SaveRunner : MonoBehaviour
    {
        private float next;

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + AutoSaveInterval;
            Tick();
        }

        // Telefon arka plana atılan oyunu haber vermeden kapatabilir: tam o anda yaz
        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow(true);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Application.isMobilePlatform) SaveNow();
        }

        private void OnApplicationQuit() => SaveNow(true);
    }
}

/// <summary>Kayıt dosyasının içeriği (JsonUtility).</summary>
[Serializable]
public class SaveData
{
    public int version;
    public string scene;
    public string previousScene;
    public string savedAt;
    public List<Puzzle> puzzles = new List<Puzzle>();
    public List<Item> items = new List<Item>();
    public List<string> collected = new List<string>();
    public List<Placed> placed = new List<Placed>();

    [Serializable]
    public class Puzzle
    {
        public string key;
        public int[] state;
    }

    [Serializable]
    public class Item
    {
        public string id;
        public Quaternion view; // simgenin ve incelemenin açısı (toplandığı andaki gibi)
    }

    [Serializable]
    public class Placed
    {
        public string slot;
        public string id;
        public Quaternion view;
    }
}
