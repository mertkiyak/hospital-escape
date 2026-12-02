using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahnelerdeki hareket etmeyen mesh'leri "Batching Static" işaretler: build sırasında aynı malzemeli
/// sabit mesh'ler birleştirilir, draw call sayısı düşer. Static işaretli nesne oyunda hareket ettirilirse
/// görüntüsü yerinde kalır; bu yüzden yalnız güvenli olanlar işaretlenir:
/// - Nesnenin kendisinde ve atalarında yalnız güvenli bileşenler var (Transform, mesh, collider, ışık,
///   HideableWall, DoorPortal, EmissionPulse...). Kapı, çekmece, eşya, bulmaca, Animator, Rigidbody,
///   TMP, eksik script vb. taşıyan nesneler ve altları işaretlenmez.
/// - Güvenli olmayan bir script'in Inspector'da başvurduğu nesneler (ve altları) de işaretlenmez;
///   o script onları hareket ettiriyor olabilir (ör. LazarusSerumSlot → Kask).
/// Uygun olmayan nesnelerden BatchingStatic bayrağı kaldırılır; öteki static bayraklarına dokunulmaz.
/// Yeni hareketli nesne eklenince ya da bir mekanizma kurulunca yeniden çalıştırın.
/// </summary>
public static class StaticBatchingMarker
{
    // Kendisinde/atalarında bulunması nesneyi hareketli yapmayan bileşenler
    private static readonly HashSet<Type> SafeTypes = new HashSet<Type>
    {
        typeof(Transform), typeof(MeshFilter), typeof(MeshRenderer),
        typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider),
        typeof(Light), typeof(UniversalAdditionalLightData), typeof(LODGroup), typeof(ReflectionProbe),
        typeof(LightProbeGroup), typeof(AudioSource),
        typeof(HideableWall), typeof(DoorPortal), typeof(EmissionPulse), typeof(LedBlinker),
        typeof(PoweredGroup), typeof(PracticalLight), typeof(PowerLighting), typeof(RoomLighting),
        typeof(FocusZone),
    };

    // Başvurdukları nesneleri hareket ettirmeyen (yalnız okuyan, açıp kapatan, ışığını değiştiren) bileşenler
    private static readonly HashSet<Type> ReferenceSafeTypes = new HashSet<Type>
    {
        typeof(WallHider), typeof(CameraRig), typeof(CameraView), typeof(CinemachineCamera),
        typeof(CinemachineBrain), typeof(InteractionController), typeof(RoomSkyboxIntro), typeof(CurtainLight),
    };

    // Başvurulan nesnenin altında bundan çok renderer varsa yalnız kendisi dışarıda bırakılır (ör. oda kökü)
    private const int MaxReferencedSubtreeRenderers = 60;

    [MenuItem("Hospital Escape/Optimizasyon/Sabit Nesneleri Static İşaretle (Tüm Sahneler)")]
    private static void MenuAll()
    {
        string report = ApplyToBuildScenes();
        Debug.Log(report);
        EditorUtility.DisplayDialog("Static işaretleme", report.Length > 1500 ? report.Substring(0, 1500) + "\n…(Console'da tamamı)" : report, "Tamam");
    }

    [MenuItem("Hospital Escape/Optimizasyon/Sabit Nesneleri Static İşaretle (Bu Sahne)")]
    private static void MenuActive()
    {
        string report = Apply(SceneManager.GetActiveScene(), out _, out _);
        Debug.Log(report);
        EditorUtility.DisplayDialog("Static işaretleme", report, "Tamam");
    }

    /// <summary>
    /// Build Settings'teki bütün sahnelere uygular. Kapalı sahneler açılıp kaydedilip kapatılır; açık
    /// sahneler daha önce kaydedilmemiş değişiklik taşımıyorsa kaydedilir, taşıyorsa yalnız kirli bırakılır.
    /// </summary>
    public static string ApplyToBuildScenes()
    {
        var sb = new StringBuilder();
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (!s.enabled) continue;
            Scene scene = SceneManager.GetSceneByPath(s.path);
            bool opened = false, wasDirty = false;
            if (!scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Additive);
                opened = true;
            }
            else wasDirty = scene.isDirty;

            sb.AppendLine(Apply(scene, out int marked, out int cleared));
            if (marked + cleared > 0)
            {
                if (!wasDirty) EditorSceneManager.SaveScene(scene);
                else sb.AppendLine("   (sahnede kaydedilmemiş başka değişiklikler vardı; kaydedilmedi, elle kaydedin)");
            }
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
        return sb.ToString();
    }

    public static string Apply(Scene scene, out int marked, out int cleared)
    {
        marked = cleared = 0;
        var blockedSubtree = new HashSet<Transform>();
        var blockedSelf = new HashSet<Transform>();
        var blockerCounts = new Dictionary<string, int>();
        var warnings = new List<string>();

        GameObject[] roots = scene.GetRootGameObjects();
        foreach (GameObject root in roots)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null) { blockedSubtree.Add(t); Count(blockerCounts, "(eksik script)"); continue; }
                    Type type = c.GetType();
                    if (SafeTypes.Contains(type)) continue;

                    blockedSubtree.Add(t);
                    Count(blockerCounts, type.Name);

                    if (c is MonoBehaviour && !ReferenceSafeTypes.Contains(type))
                        CollectReferences(c, scene, blockedSubtree, blockedSelf, warnings);
                }
            }
        }

        int total = 0;
        foreach (GameObject root in roots)
        {
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                total++;
                GameObject go = r.gameObject;
                bool eligible = IsEligible(r, blockedSubtree, blockedSelf);
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                bool isStatic = (flags & StaticEditorFlags.BatchingStatic) != 0;
                if (eligible == isStatic) continue;

                Undo.RecordObject(go, "Static işaretleme");
                GameObjectUtility.SetStaticEditorFlags(go, eligible
                    ? flags | StaticEditorFlags.BatchingStatic
                    : flags & ~StaticEditorFlags.BatchingStatic);
                if (eligible) marked++; else cleared++;
            }
        }
        if (marked + cleared > 0) EditorSceneManager.MarkSceneDirty(scene);

        int nowStatic = roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
            .Count(r => (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.BatchingStatic) != 0);
        var sb = new StringBuilder();
        sb.Append($"{scene.name}: {nowStatic}/{total} renderer static (+{marked}, -{cleared}). Engelleyenler: ");
        sb.Append(string.Join(", ", blockerCounts.OrderByDescending(kv => kv.Value).Take(8).Select(kv => $"{kv.Key} {kv.Value}")));
        foreach (string w in warnings.Distinct()) sb.Append("\n   uyarı: ").Append(w);
        return sb.ToString();
    }

    private static bool IsEligible(MeshRenderer r, HashSet<Transform> blockedSubtree, HashSet<Transform> blockedSelf)
    {
        if (!r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return false;
        if ((mf.sharedMesh.hideFlags & HideFlags.DontSave) != 0) return false; // çalışma anında üretilen mesh
        if (r.CompareTag("EditorOnly")) return false;
        if (blockedSelf.Contains(r.transform)) return false;
        for (Transform t = r.transform; t != null; t = t.parent)
        {
            if (blockedSubtree.Contains(t)) return false;
        }
        return true;
    }

    private static void CollectReferences(Component c, Scene scene, HashSet<Transform> blockedSubtree,
        HashSet<Transform> blockedSelf, List<string> warnings)
    {
        var so = new SerializedObject(c);
        SerializedProperty p = so.GetIterator();
        while (p.Next(true))
        {
            if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_Script") continue;
            Transform target = p.objectReferenceValue switch
            {
                GameObject g => g.transform,
                Component comp => comp.transform,
                _ => null
            };
            if (target == null || target.gameObject.scene != scene || target == c.transform) continue;

            int renderers = target.GetComponentsInChildren<MeshRenderer>(true).Length;
            if (renderers > MaxReferencedSubtreeRenderers)
            {
                blockedSelf.Add(target);
                warnings.Add($"{c.GetType().Name} ({c.name}) büyük bir gruba başvuruyor: {target.name} ({renderers} renderer) — yalnız kendisi dışarıda bırakıldı");
            }
            else blockedSubtree.Add(target);
        }
    }

    private static void Count(Dictionary<string, int> counts, string key)
    {
        counts.TryGetValue(key, out int n);
        counts[key] = n + 1;
    }
}
