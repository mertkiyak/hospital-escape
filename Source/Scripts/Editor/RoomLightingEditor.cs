using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// RoomLighting Inspector'ı: durum düğmeleri (editörde önizleme, Play'de animasyonlu geçiş) ve
/// <b>Hospital Escape > Işık > Oda Işıklandırması Kur</b> menüsü (iskelet: GucYok / GucVar / Ortak kökleri,
/// her durumda ana Directional + global Volume + sahneye özel Volume profili).
/// </summary>
[CustomEditor(typeof(RoomLighting))]
public class RoomLightingEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var rl = (RoomLighting)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(Application.isPlaying ? "Geçiş (animasyonlu)" : "Önizleme", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            for (int i = 0; i < rl.states.Count; i++)
            {
                bool current = rl.CurrentState == i;
                using (new EditorGUI.DisabledScope(current && !Application.isPlaying))
                {
                    string label = (current ? "● " : "") + rl.states[i].name;
                    if (!GUILayout.Button(label, GUILayout.Height(24))) continue;
                }
                if (Application.isPlaying) rl.SetState(i);
                else Preview(rl, i);
            }
        }

        if (!Application.isPlaying && rl.gameObject.scene != SceneManager.GetActiveScene())
            EditorGUILayout.HelpBox("Bu sahne aktif sahne değil: ortam ışığı (RenderSettings) aktif sahnenin olduğu için " +
                                    "önizlenmiyor. Sahneye sağ tıklayıp Set Active Scene yapın.", MessageType.Info);
        if (Application.isPlaying)
            EditorGUILayout.HelpBox("Play'de düğmeler SetState(...) çağırır: lambalar kendi gecikme ve açılış biçimleriyle yanar.",
                                    MessageType.None);
    }

    private static void Preview(RoomLighting rl, int index)
    {
        Undo.RecordObject(rl, "Işık Durumu Önizle");
        foreach (var s in rl.states)
        {
            if (s.root == null) continue;
            Undo.RecordObject(s.root, "Işık Durumu Önizle");
            foreach (var v in s.root.GetComponentsInChildren<Volume>(true)) Undo.RecordObject(v, "Işık Durumu Önizle");
        }
        rl.startState = index;
        rl.Collect();
        rl.ApplyImmediate(index);
        EditorSceneManager.MarkSceneDirty(rl.gameObject.scene);
        SceneView.RepaintAll();
    }

    // --- iskelet kurucu ---------------------------------------------------------------------------

    public const string ProfileDir = "Assets/Settings/Isik";

    [MenuItem("Hospital Escape/Işık/Oda Işıklandırması Kur (Güç Yok - Güç Var)")]
    private static void BuildMenu()
    {
        var rl = Build(SceneManager.GetActiveScene(), out string error);
        if (rl == null) { EditorUtility.DisplayDialog("Oda Işıklandırması", error, "Tamam"); return; }
        Selection.activeGameObject = rl.gameObject;
    }

    /// <summary>
    /// Sahneye Isiklandirma kökünü kurar (zaten varsa onu döndürür). Sahnedeki başka global Volume'ları kapatır ve
    /// CameraRig taşıyan kameraların post-processing'ini açar (Volume'lar ancak öyle görünür).
    /// </summary>
    public static RoomLighting Build(Scene scene, out string error)
    {
        error = null;
        if (!scene.IsValid() || !scene.isLoaded) { error = "Sahne yüklü değil."; return null; }
        foreach (var go in scene.GetRootGameObjects())
        {
            var existing = go.GetComponentInChildren<RoomLighting>(true);
            if (existing != null) return existing;
        }

        var root = new GameObject("Isiklandirma");
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Oda Işıklandırması Kur");
        var rl = root.AddComponent<RoomLighting>();

        string sceneName = Path.GetFileNameWithoutExtension(scene.path);
        rl.states.Add(CreateState(root.transform, sceneName, "GucYok", false));
        rl.states.Add(CreateState(root.transform, sceneName, "GucVar", true));
        new GameObject("Ortak").transform.SetParent(root.transform, false);

        // eski global Volume'lar yeni profillerin üstüne binmesin
        foreach (var go in scene.GetRootGameObjects())
            foreach (var v in go.GetComponentsInChildren<Volume>(true))
            {
                if (v.transform.IsChildOf(root.transform) || !v.isGlobal || !v.enabled) continue;
                Undo.RecordObject(v, "Oda Işıklandırması Kur");
                v.enabled = false;
            }

        foreach (var go in scene.GetRootGameObjects())
            foreach (var rig in go.GetComponentsInChildren<CameraRig>(true))
            {
                var data = rig.GetComponent<UniversalAdditionalCameraData>();
                if (data == null || data.renderPostProcessing) continue;
                Undo.RecordObject(data, "Oda Işıklandırması Kur");
                data.renderPostProcessing = true;
            }

        rl.startState = 0;
        rl.Collect();
        rl.ApplyImmediate(0);
        EditorSceneManager.MarkSceneDirty(scene);
        return rl;
    }

    private static RoomLighting.State CreateState(Transform parent, string sceneName, string name, bool powered)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var sunGo = new GameObject("Ana_Isik");
        sunGo.transform.SetParent(go.transform, false);
        sunGo.transform.rotation = Quaternion.Euler(powered ? 62f : 55f, powered ? 35f : 215f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = powered ? new Color(0.96f, 0.98f, 1f) : new Color(0.55f, 0.65f, 0.85f);
        sun.intensity = powered ? 1.0f : 0.25f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = powered ? 0.75f : 0.6f;
        var lamp = sunGo.AddComponent<PracticalLight>();
        lamp.startMode = PracticalLight.StartMode.Yumusak;
        lamp.onDelay = powered ? 0.3f : 0.5f;
        lamp.fadeIn = powered ? 1.6f : 0.6f;
        lamp.fadeOut = powered ? 0f : 0.2f;

        var volGo = new GameObject("PostProcess");
        volGo.transform.SetParent(go.transform, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 1;
        vol.sharedProfile = CreateProfile($"{ProfileDir}/{sceneName}_{name}.asset", powered);

        return new RoomLighting.State
        {
            name = name,
            root = go,
            skyColor = powered ? new Color(0.30f, 0.32f, 0.36f) : new Color(0.07f, 0.08f, 0.11f),
            equatorColor = powered ? new Color(0.22f, 0.23f, 0.25f) : new Color(0.05f, 0.05f, 0.07f),
            groundColor = powered ? new Color(0.10f, 0.10f, 0.10f) : new Color(0.03f, 0.03f, 0.03f),
            reflectionIntensity = powered ? 0.35f : 0.12f,
        };
    }

    /// <summary>Varsa olanı döndürür (elle yapılan ayarlar korunur), yoksa varsayılan değerlerle oluşturur.</summary>
    public static VolumeProfile CreateProfile(string path, bool powered)
    {
        var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (existing != null) return existing;

        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        var tm = p.Add<Tonemapping>(true);
        tm.mode.Override(TonemappingMode.Neutral); // palet renklerini ACES kadar karartmaz/doyurmaz

        var bloom = p.Add<Bloom>(true);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(powered ? 0.5f : 0.8f);
        bloom.scatter.Override(0.6f);
        bloom.highQualityFiltering.Override(false); // mobilde ucuz yol

        var ca = p.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0f);
        ca.contrast.Override(powered ? 6f : 12f);
        ca.saturation.Override(powered ? -6f : -22f);
        ca.colorFilter.Override(Color.white);
        ca.hueShift.overrideState = false;

        var wb = p.Add<WhiteBalance>(true);
        wb.temperature.Override(powered ? -6f : -14f);
        wb.tint.Override(powered ? 4f : 0f);

        var vig = p.Add<Vignette>(true);
        vig.color.Override(Color.black);
        vig.intensity.Override(powered ? 0.22f : 0.38f);
        vig.smoothness.Override(0.45f);
        vig.rounded.Override(false);
        vig.center.overrideState = false;

        if (!powered)
        {
            var grain = p.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.12f);
            grain.response.Override(0.8f);
        }

        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        AssetDatabase.CreateAsset(p, path);
        foreach (var c in p.components)
        {
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; // Volume editörünün beklediği gibi
            AssetDatabase.AddObjectToAsset(c, p);
        }
        AssetDatabase.SaveAssets();
        return p;
    }

    public static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
