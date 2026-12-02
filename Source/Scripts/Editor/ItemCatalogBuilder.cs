using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kayıt sisteminin eşya kataloğu: Build Settings'teki bütün oda sahnelerini açar, her Pickup'ın bir kopyasını
/// (dünya ölçeği ve dönüşüyle, kökü pasif) prefab olarak <see cref="PrefabFolder"/>'a yazar ve
/// Resources/<see cref="ItemCatalog.ResourcePath"/>'teki kataloğa kaydeder. Oyun kayıttan dönerken envanterdeki
/// eşyaları bu kopyalardan kurar. Yeni eşya eklenince ya da bir eşya değişince yeniden çalıştırın.
/// Açık sahnelere dokunmaz: kapalı oda sahneleri ek (additive) açılıp kaydedilmeden kapatılır.
/// </summary>
public static class ItemCatalogBuilder
{
    public const string PrefabFolder = "Assets/Kayit/Esyalar";
    private const string MeshFolder = PrefabFolder + "/Mesh";
    private const string CatalogPath = "Assets/Resources/" + ItemCatalog.ResourcePath + ".asset";

    [MenuItem("Hospital Escape/Kayıt/Eşya Kataloğunu Kur")]
    private static void BuildMenu()
    {
        if (Build(out string report, out string error))
            EditorUtility.DisplayDialog("Eşya Kataloğu", report, "Tamam");
        else
            EditorUtility.DisplayDialog("Eşya Kataloğu", error, "Tamam");
    }

    [MenuItem("Hospital Escape/Kayıt/Kaydı Sil")]
    private static void DeleteSave()
    {
        SaveSystem.Delete();
        Debug.Log("[SaveSystem] Kayıt silindi: " + SaveSystem.FilePath);
    }

    [MenuItem("Hospital Escape/Kayıt/Kayıt Klasörünü Aç")]
    private static void RevealSave() => EditorUtility.RevealInFinder(Application.persistentDataPath);

    /// <summary>Kataloğu baştan kurar. Play modunda çalışmaz.</summary>
    public static bool Build(out string report, out string error)
    {
        report = error = null;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            error = "Play modundan çıkıp tekrar deneyin.";
            return false;
        }
        EnsureFolder(PrefabFolder);
        EnsureFolder(MeshFolder);
        EnsureFolder(Path.GetDirectoryName(CatalogPath).Replace('\\', '/'));

        var entries = new List<ItemCatalog.Entry>();
        var written = new HashSet<string>();
        var log = new List<string>();
        int duplicates = 0;

        try
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (!scenes[i].enabled) continue;
                string path = scenes[i].path;
                if (Path.GetFileNameWithoutExtension(path) == GameFlow.MainMenuScene) continue;

                EditorUtility.DisplayProgressBar("Eşya Kataloğu", path, (float)i / scenes.Length);
                Scene scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

                try
                {
                    foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Pickup pickup in root.GetComponentsInChildren<Pickup>(true))
                    {
                        string id = string.IsNullOrEmpty(pickup.itemId) ? pickup.BuildAutoId() : pickup.itemId;
                        if (entries.Exists(e => e.id == id))
                        {
                            duplicates++;
                            continue;
                        }

                        GameObject prefab = SaveCopy(pickup, id, written);
                        if (prefab == null)
                        {
                            log.Add($"! {scene.name}: {pickup.name} ({id}) kaydedilemedi");
                            continue;
                        }
                        entries.Add(new ItemCatalog.Entry { id = id, prefab = prefab });
                    }
                }
                finally
                {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        // Artık sahnelerde olmayan eşyaların eski kopyaları
        int removed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Object", new[] { PrefabFolder }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (AssetDatabase.IsValidFolder(p) || written.Contains(p)) continue;
            if (AssetDatabase.DeleteAsset(p)) removed++;
        }

        var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ItemCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        catalog.entries = entries;
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        report = $"{entries.Count} eşya kataloğa yazıldı" +
                 (duplicates > 0 ? $", {duplicates} aynı kimlikli kopya atlandı" : "") +
                 (removed > 0 ? $", {removed} eski dosya silindi" : "") + "." +
                 (log.Count > 0 ? "\n\n" + string.Join("\n", log) : "");
        Debug.Log("[ItemCatalog] " + report);
        return true;
    }

    private static GameObject SaveCopy(Pickup source, string id, HashSet<string> written)
    {
        Transform src = source.transform;
        GameObject copy = Object.Instantiate(source.gameObject);
        try
        {
            copy.name = source.name;
            Transform t = copy.transform;
            t.SetPositionAndRotation(src.position, src.rotation);
            t.localScale = src.lossyScale;

            var pickup = copy.GetComponent<Pickup>();
            pickup.itemId = id;

            // Görseli eşyanın hiyerarşisinin dışındaysa o da kopyalanıp içine alınır
            Transform visual = source.visualRoot;
            if (visual != null && !visual.IsChildOf(src))
            {
                GameObject v = Object.Instantiate(visual.gameObject);
                v.name = visual.name;
                v.transform.SetPositionAndRotation(visual.position, visual.rotation);
                v.transform.localScale = visual.lossyScale;
                v.transform.SetParent(t, true);
                v.SetActive(true);
                pickup.visualRoot = v.transform;
            }

            // İçindeki başka eşyalar (ör. çekmecedeki) bu eşyanın parçası değil
            foreach (Pickup inner in copy.GetComponentsInChildren<Pickup>(true))
                if (inner != null && inner != pickup) Object.DestroyImmediate(inner.gameObject);

            foreach (Transform child in copy.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);

            string safe = Sanitize(id);
            StoreSceneOnlyAssets(copy, safe);

            t.position = Vector3.zero;
            copy.SetActive(false);

            string path = $"{PrefabFolder}/{safe}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(copy, path, out bool ok);
            if (!ok || prefab == null) return null;
            written.Add(path);
            foreach (string dep in AssetDatabase.GetDependencies(path, false))
                if (dep.StartsWith(MeshFolder)) written.Add(dep);
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
    }

    // Yalnız sahnede yaşayan (asset'i olmayan) mesh ve malzemeler prefab'a giremez: asset olarak yazılır
    private static void StoreSceneOnlyAssets(GameObject copy, string prefix)
    {
        var done = new Dictionary<Object, Object>();
        int n = 0;

        T Store<T>(T obj, string ext) where T : Object
        {
            if (obj == null || AssetDatabase.Contains(obj)) return obj;
            if (done.TryGetValue(obj, out Object stored)) return (T)stored;
            T clone = Object.Instantiate(obj);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{MeshFolder}/{prefix}_{n++}.{ext}");
            AssetDatabase.CreateAsset(clone, path);
            done[obj] = clone;
            return clone;
        }

        foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>(true))
            mf.sharedMesh = Store(mf.sharedMesh, "asset");
        foreach (MeshCollider mc in copy.GetComponentsInChildren<MeshCollider>(true))
            mc.sharedMesh = Store(mc.sharedMesh, "asset");
        foreach (SkinnedMeshRenderer smr in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.sharedMesh = Store(smr.sharedMesh, "asset");
        foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = Store(mats[i], "mat");
                if (m != mats[i]) { mats[i] = m; changed = true; }
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    private static string Sanitize(string id)
    {
        var chars = id.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-')) chars[i] = '_';
        }
        string s = new string(chars);
        return s.Length > 80 ? s.Substring(0, 60) + "_" + (uint)id.GetHashCode() : s;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
