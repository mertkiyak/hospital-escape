using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Hospital Escape > Ses menüsü: ses bankasını kurar / tamamlar, sahneye oda sesi ekler.
/// Bankayı kurmak var olan kayıtlara dokunmaz: yalnız eksik adları ekler ve klibi olmayan kayıtlara
/// <c>Assets/Audio/YerTutucu</c>'daki aynı adlı yer tutucuları (<c>ad.wav</c>, <c>ad_1.wav</c>, <c>ad_2.wav</c>...) atar.
/// Yer tutucular <c>Tools/generate_placeholder_sounds.py</c> ile üretilir.
/// </summary>
public static class SoundBankBuilder
{
    public const string BankPath = "Assets/Resources/Ses/SesBankasi.asset";
    public const string PlaceholderFolder = "Assets/Audio/YerTutucu";

    // Bankaya ilk eklenirken kaydın seviyesi (yer tutucular aynı tepe seviyesinde üretildi)
    private static readonly Dictionary<string, float> DefaultVolumes = new Dictionary<string, float>
    {
        { SoundIds.UiHover, 0.25f },
        { SoundIds.UiClick, 0.6f },
        { SoundIds.SlotSelect, 0.6f },
        { SoundIds.CameraMove, 0.3f },
        { SoundIds.ItemArrive, 0.6f },
        { SoundIds.SceneTransition, 0.6f },
        { SoundIds.InspectOpen, 0.6f },
        { SoundIds.InspectClose, 0.6f },
        { SoundIds.Beep, 0.6f },
        { SoundIds.Solved, 0.8f },
    };

    [MenuItem("Hospital Escape/Ses/Ses Bankasını Kur")]
    private static void BuildMenu()
    {
        SoundBank bank = Build(out string report);
        Selection.activeObject = bank;
        EditorGUIUtility.PingObject(bank);
        EditorUtility.DisplayDialog("Ses Bankası", report, "Tamam");
    }

    /// <summary>Gerçek seslerin klasörleri (<c>Tools/process_sounds.py</c> yazar). Adı kayıt adı ya da kayıt adı + _n.</summary>
    public static readonly string[] RealFolders = { "Assets/Audio/Efekt", "Assets/Audio/Arayuz" };
    public const string RealAmbience = "Assets/Audio/Ortam/oda_tonu.ogg";
    public const string RealAmbiencePowered = "Assets/Audio/Ortam/oda_tonu_guclu.ogg";
    public const string RealMusic = "Assets/Audio/Muzik/oda_muzik.ogg";

    // Gerçek ses atanırken kaydın seviyesi (ötekiler 1 ya da bankadaki değer kalır)
    private static readonly Dictionary<string, float> RealVolumes = new Dictionary<string, float>
    {
        { SoundIds.UiHover, 0.25f },
        { SoundIds.UiClick, 0.55f },
        { SoundIds.Pickup, 0.7f },
        { SoundIds.Beep, 0.6f },
        { SoundIds.WheelTick, 0.8f },
        { SoundIds.GeneratorRun, 0.6f },
        { SoundIds.PcHum, 0.3f },
        { SoundIds.HeaterRun, 0.7f },
        { SoundIds.WaterFlow, 0.8f },
        { SoundIds.PowerOn, 0.8f },
        { SoundIds.Unscrew, 0.7f },
        { SoundIds.Mop, 0.8f },
        { SoundIds.ElevatorDoor, 0.9f },
    };

    [MenuItem("Hospital Escape/Ses/Gerçek Sesleri Bankaya Ata")]
    private static void AssignRealMenu()
    {
        SoundBank bank = AssignRealSounds(out string report);
        if (bank != null)
        {
            Selection.activeObject = bank;
            EditorGUIUtility.PingObject(bank);
        }
        EditorUtility.DisplayDialog("Ses Bankası", report, "Tamam");
    }

    /// <summary>
    /// Bankayı kurar / tamamlar, sonra <see cref="RealFolders"/>'daki gerçek sesleri aynı adlı kayıtlara koyar (yer
    /// tutucuların yerine). Oda ortam sesi ve müziği de gerçek dosyalara bağlanır. Yeniden çalıştırılabilir.
    /// </summary>
    public static SoundBank AssignRealSounds(out string report)
    {
        foreach (string f in RealFolders) ApplyImportDefaults(f);
        ApplyImportDefaults("Assets/Audio/Ortam");
        ApplyImportDefaults("Assets/Audio/Muzik");

        SoundBank bank = Build(out _);
        var real = new Dictionary<string, List<AudioClip>>();
        foreach (string folder in RealFolders)
            foreach (KeyValuePair<string, List<AudioClip>> kv in LoadClips(folder))
            {
                if (!real.TryGetValue(kv.Key, out List<AudioClip> list)) real[kv.Key] = list = new List<AudioClip>();
                list.AddRange(kv.Value);
            }

        Undo.RecordObject(bank, "Gerçek Sesleri Bankaya Ata");
        var assigned = new List<string>();
        foreach (SoundBank.Entry entry in bank.entries)
        {
            if (entry == null || !real.TryGetValue(entry.id, out List<AudioClip> clips)) continue;
            entry.clips = clips.ToArray();
            if (RealVolumes.TryGetValue(entry.id, out float v)) entry.volume = v;
            assigned.Add(entry.id);
        }

        var ambience = AssetDatabase.LoadAssetAtPath<AudioClip>(RealAmbience);
        var ambiencePowered = (AudioClip)null; // güç varken de aynı oda tonu: güçlü tondaki elektrik uğultusu her odada jeneratör cızırtısı gibi duyuluyordu
        var music = AssetDatabase.LoadAssetAtPath<AudioClip>(RealMusic);
        if (ambience != null) bank.defaultRoom.ambience = ambience;
        bank.defaultRoom.ambiencePowered = null;
        if (music != null)
        {
            bank.defaultRoom.music = music;
            bank.defaultRoom.musicPowered = null; // güç gelince de aynı müzik sürsün
        }

        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();

        var unused = real.Keys.Where(k => bank.Find(k) == null).ToList();
        var placeholder = bank.entries.Where(e => e != null && !assigned.Contains(e.id) && e.clips.Any(c => c != null))
            .Select(e => e.id).ToList();
        report = $"Gerçek ses atanan kayıt: {assigned.Count}" +
                 $"\nOda ortamı: {(ambience != null ? ambience.name : "-")}, güç varken: {(ambiencePowered != null ? ambiencePowered.name : "-")}" +
                 $"\nMüzik: {(music != null ? music.name : "-")}" +
                 (placeholder.Count > 0 ? "\n\nHâlâ yer tutucu: " + string.Join(", ", placeholder) : "") +
                 (unused.Count > 0 ? "\n\nBankada kaydı olmayan dosya: " + string.Join(", ", unused) : "");
        return bank;
    }

    [MenuItem("Hospital Escape/Ses/Ses Bankasını Seç")]
    private static void SelectBank()
    {
        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        if (bank == null)
        {
            EditorUtility.DisplayDialog("Ses Bankası", "Banka yok. Önce 'Ses Bankasını Kur'u çalıştır.", "Tamam");
            return;
        }
        Selection.activeObject = bank;
        EditorGUIUtility.PingObject(bank);
    }

    [MenuItem("Hospital Escape/Ses/Bu Sahneye Oda Sesi Ekle")]
    private static void AddRoomAudio()
    {
        RoomAudio existing = Object.FindAnyObjectByType<RoomAudio>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Selection.activeObject = existing.gameObject;
            EditorGUIUtility.PingObject(existing.gameObject);
            return;
        }
        var go = new GameObject("OdaSesi");
        Undo.RegisterCreatedObjectUndo(go, "Oda Sesi Ekle");
        Undo.AddComponent<RoomAudio>(go);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeObject = go;
    }

    /// <summary>Bankayı kurar ya da tamamlar; ne yaptığını <paramref name="report"/>'a yazar.</summary>
    public static SoundBank Build(out string report)
    {
        ApplyImportDefaults(PlaceholderFolder);

        Directory.CreateDirectory(Path.GetDirectoryName(BankPath));
        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        bool created = bank == null;
        if (created)
        {
            bank = ScriptableObject.CreateInstance<SoundBank>();
            AssetDatabase.CreateAsset(bank, BankPath);
        }

        Dictionary<string, List<AudioClip>> placeholders = LoadPlaceholders();
        int added = 0, filled = 0;
        var missing = new List<string>();

        Undo.RecordObject(bank, "Ses Bankasını Kur");
        foreach (string id in SoundIds.All)
        {
            SoundBank.Entry entry = bank.entries.FirstOrDefault(e => e != null && e.id == id);
            if (entry == null)
            {
                entry = new SoundBank.Entry
                {
                    id = id,
                    category = SoundIds.DefaultCategory(id),
                    volume = DefaultVolumes.TryGetValue(id, out float v) ? v : 1f,
                };
                if (entry.category == SoundCategory.Arayuz) entry.pitch = new Vector2(0.98f, 1.02f);
                bank.entries.Add(entry);
                added++;
            }

            if (entry.clips != null && entry.clips.Any(c => c != null)) continue;
            if (placeholders.TryGetValue(id, out List<AudioClip> clips))
            {
                entry.clips = clips.ToArray();
                filled++;
            }
            else missing.Add(id);
        }

        FillRoom(bank.defaultRoom, placeholders, "drone_oda", "drone_oda_guclu", "oda_tonu", null, true);
        FillRoom(bank.mainMenu, placeholders, "drone_menu", null, null, null, false);

        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();

        report = (created ? "Ses bankası oluşturuldu: " : "Ses bankası güncellendi: ") + BankPath +
                 $"\n\nYeni kayıt: {added}\nYer tutucu atanan kayıt: {filled}" +
                 (missing.Count > 0 ? "\nKlibi olmayan: " + string.Join(", ", missing) : "") +
                 "\n\nGerçek sesleri bankadaki kayıtların 'Clips' listesine sürükle. Yer tutucuları yeniden üretmek için: " +
                 "python Tools/generate_placeholder_sounds.py";
        return bank;
    }

    private static void FillRoom(SoundBank.RoomSet set, Dictionary<string, List<AudioClip>> clips,
        string music, string musicPowered, string ambience, string ambiencePowered, bool randoms)
    {
        AudioClip First(string name) => name != null && clips.TryGetValue(name, out List<AudioClip> l) ? l[0] : null;

        if (set.music == null) set.music = First(music);
        if (set.musicPowered == null) set.musicPowered = First(musicPowered);
        if (set.ambience == null) set.ambience = First(ambience);
        if (set.ambiencePowered == null) set.ambiencePowered = First(ambiencePowered);
        if (randoms && (set.randomSounds == null || set.randomSounds.Length == 0))
        {
            var list = new List<AudioClip>();
            foreach (string name in new[] { "uzak_damla", "uzak_gicirti", "uzak_metal" })
                if (clips.TryGetValue(name, out List<AudioClip> l)) list.AddRange(l);
            set.randomSounds = list.ToArray();
        }
    }

    // ad.wav, ad_1.wav, ad_2.wav → "ad"
    private static Dictionary<string, List<AudioClip>> LoadPlaceholders() => LoadClips(PlaceholderFolder);

    private static Dictionary<string, List<AudioClip>> LoadClips(string folder)
    {
        var result = new Dictionary<string, List<AudioClip>>();
        if (!AssetDatabase.IsValidFolder(folder)) return result;

        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) continue;
            string key = Regex.Replace(Path.GetFileNameWithoutExtension(path), @"_\d+$", "");
            if (!result.TryGetValue(key, out List<AudioClip> list)) result[key] = list = new List<AudioClip>();
            list.Add(clip);
        }
        foreach (List<AudioClip> list in result.Values) list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return result;
    }

    /// <summary>Klasördeki seslere <see cref="AudioImportDefaults"/> ayarlarını uygular (var olan ayarların üstüne).</summary>
    public static void ApplyImportDefaults(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetImporter.GetAtPath(path) is AudioImporter importer && AudioImportDefaults.Apply(importer, path))
                importer.SaveAndReimport();
        }
    }
}

/// <summary>
/// <c>Assets/Audio/</c> altına ilk kez konan seslere uygun içe aktarma ayarı verir (sonradan elle değiştirilen ayara
/// dokunmaz): <c>Muzik</c> klasörü akış (Streaming, Vorbis), <c>Ortam</c> sıkıştırılmış bellekte, geri kalanı kısa efekt
/// (yüklenirken açılır, mono). Mobilde bellek ve yükleme süresi için önemli.
/// </summary>
public class AudioImportDefaults : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        if (!assetImporter.importSettingsMissing) return;
        if (!assetPath.StartsWith("Assets/Audio/")) return;
        Apply((AudioImporter)assetImporter, assetPath);
    }

    /// <summary>Ayarları yazar; bir şey değiştiyse true.</summary>
    public static bool Apply(AudioImporter importer, string path)
    {
        string p = path.Replace('\\', '/');
        bool music = p.Contains("/Muzik/");
        bool ambience = p.Contains("/Ortam/");

        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        AudioImporterSampleSettings before = s;
        if (music)
        {
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
        }
        else if (ambience)
        {
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.6f;
        }
        else
        {
            // Uzun efektler (döngüler, ~8 sn'den uzun) açılmış halde telefonda megabaytlarca bellek tutar:
            // sıkıştırılmış kalır, çalarken açılır. ADPCM'i açmak ucuzdur.
            s.loadType = IsLongClip(p) ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.ADPCM;
        }

        bool changed = before.loadType != s.loadType || before.compressionFormat != s.compressionFormat ||
                       !Mathf.Approximately(before.quality, s.quality);
        importer.defaultSampleSettings = s;

        bool mono = !music;
        if (importer.forceToMono != mono)
        {
            importer.forceToMono = mono;
            changed = true;
        }
        if (importer.loadInBackground != music)
        {
            importer.loadInBackground = music;
            changed = true;
        }
        return changed;
    }

    // İçe aktarılmadan önce süre bilinmez; kaynak dosyanın boyutu yeterli ölçü (1 MB ≈ 6 sn stereo / 11 sn mono WAV)
    private const long LongClipBytes = 1024 * 1024;

    private static bool IsLongClip(string assetPath)
    {
        try { return new System.IO.FileInfo(assetPath).Length > LongClipBytes; }
        catch (System.Exception) { return false; }
    }
}
