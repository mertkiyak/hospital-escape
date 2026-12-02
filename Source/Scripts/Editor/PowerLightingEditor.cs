using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// PowerLighting Inspector'ı (Play'de güç durumu + test düğmeleri, editörde önizleme), kurulum menüsü
/// <b>Hospital Escape > Işık > Güç Aydınlatmasını Kur (Sigorta + Jeneratör)</b> ve Play'de test menüleri
/// (<b>Gücü Aç / Gücü Kes</b>).
/// </summary>
[CustomEditor(typeof(PowerLighting))]
public class PowerLightingEditor : Editor
{
    private const string MenuRoot = "Hospital Escape/Işık/";

    // Klinik beyaz (doğrusal): hafif soğuk
    private static readonly Color ClinicalTint = new Color(0.90f, 0.95f, 1f);

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var pl = (PowerLighting)target;
        EditorGUILayout.Space();

        if (Application.isPlaying)
        {
            EditorGUILayout.LabelField("Tesis gücü", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Sigorta kutusu", FacilityPower.FusesReady ? "tamam" : "eksik");
            EditorGUILayout.LabelField("Jeneratör", FacilityPower.GeneratorRunning ? "çalışıyor" : "duruyor");
            EditorGUILayout.LabelField("Görünen seviye", pl.Level.ToString("0.00"));
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(FacilityPower.IsOn))
                    if (GUILayout.Button("Gücü Aç (titreyerek)", GUILayout.Height(24))) FacilityPower.Force(true);
                using (new EditorGUI.DisabledScope(!FacilityPower.IsOn))
                    if (GUILayout.Button("Gücü Kes", GUILayout.Height(24))) FacilityPower.Force(false);
            }
            EditorGUILayout.HelpBox("Test düğmeleri iki koşulu (sigorta + jeneratör) birden ayarlar; durum bütün sahnelerde " +
                                    "geçerlidir. Play'de değiştirilen renkler Play'den çıkınca geri döner.", MessageType.None);
            if (pl.IsTransitioning) Repaint();
            return;
        }

        EditorGUILayout.LabelField("Önizleme", EditorStyles.boldLabel);
        bool on = PowerLightingPreview.IsOn(pl);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(on ? "● Güç var (önizlemeyi kapat)" : "Güç var önizle", GUILayout.Height(24)))
            {
                if (on) PowerLightingPreview.End(pl);
                else PowerLightingPreview.Begin(pl);
            }
            if (GUILayout.Button("Ortam renklerini öner", GUILayout.Height(24)))
            {
                bool wasOn = PowerLightingPreview.IsOn(pl);
                if (wasOn) PowerLightingPreview.End(pl);
                Undo.RecordObject(pl, "Ortam Renklerini Öner");
                if (!SuggestAmbient(pl, 1.8f))
                    EditorUtility.DisplayDialog("Güç Aydınlatması", "Ortam renkleri yalnız sahne aktif sahneyken önerilebilir.", "Tamam");
                EditorUtility.SetDirty(pl);
                if (wasOn) PowerLightingPreview.Begin(pl);
            }
        }

        if (pl.gameObject.scene != SceneManager.GetActiveScene())
            EditorGUILayout.HelpBox("Bu sahne aktif sahne değil: ortam ışığı (RenderSettings) aktif sahnenin olduğu için " +
                                    "önizlenmiyor. Sahneye sağ tıklayıp Set Active Scene yapın.", MessageType.Info);
        EditorGUILayout.HelpBox("Önizleme sahnenin kendi (güç yok) ışığını değiştirmez: sahne kaydedilirken ve Play'e girerken " +
                                "geri yazılır. \"Ortam renklerini öner\" sahnenin kendi ortam ışığını ölçer ve onun ~1.8 katı " +
                                "klinik beyaz Gradient renkleri yazar.", MessageType.None);
    }

    // ---------------------------------------------------------------- menüler

    [MenuItem(MenuRoot + "Güç Aydınlatmasını Kur (Sigorta + Jeneratör)")]
    private static void BuildMenu()
    {
        if (Application.isPlaying) { EditorUtility.DisplayDialog("Güç Aydınlatması", "Play'den çıkın.", "Tamam"); return; }
        if (!Build(SceneManager.GetActiveScene(), out PowerLighting pl, out string error))
        {
            EditorUtility.DisplayDialog("Güç Aydınlatması", error, "Tamam");
            if (pl != null) Selection.activeGameObject = pl.gameObject;
            return;
        }
        Selection.activeGameObject = pl.gameObject;
        EditorGUIUtility.PingObject(pl.gameObject);
    }

    [MenuItem(MenuRoot + "Gücü Aç (Play, test)")]
    private static void PowerOnMenu() => FacilityPower.Force(true);

    [MenuItem(MenuRoot + "Gücü Kes (Play, test)")]
    private static void PowerOffMenu() => FacilityPower.Force(false);

    [MenuItem(MenuRoot + "Gücü Aç (Play, test)", true)]
    private static bool PowerOnValidate() => Application.isPlaying && !FacilityPower.IsOn;

    [MenuItem(MenuRoot + "Gücü Kes (Play, test)", true)]
    private static bool PowerOffValidate() => Application.isPlaying && FacilityPower.IsOn;

    /// <summary>
    /// Sahneye <c>GucAydinlatmasi</c> kökünü kurar: PowerLighting + <c>GucVar/Genel_Isik</c> (tepeden vuran, yumuşak
    /// gölgeli Directional) ve sahnenin kendi ortam ışığından önerilen güç var renkleri. Sahnede zaten varsa kurmaz.
    /// </summary>
    public static bool Build(Scene scene, out PowerLighting result, out string error)
    {
        result = null;
        error = null;
        if (!scene.IsValid() || !scene.isLoaded) { error = "Sahne yüklü değil."; return false; }

        foreach (GameObject go in scene.GetRootGameObjects())
        {
            var existing = go.GetComponentInChildren<PowerLighting>(true);
            if (existing == null) continue;
            result = existing;
            error = $"Bu sahnede zaten bir güç aydınlatması var: {existing.name}. Yeniden kurmak için önce onu silin.";
            return false;
        }

        var root = new GameObject("GucAydinlatmasi");
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Güç Aydınlatmasını Kur");
        var pl = root.AddComponent<PowerLighting>();

        var powered = new GameObject("GucVar");
        powered.transform.SetParent(root.transform, false);

        var lightGo = new GameObject("Genel_Isik");
        lightGo.transform.SetParent(powered.transform, false);
        // neredeyse tepeden: mobilya altına temas gölgesi düşer, duvar gölgeleri odaya fazla uzanmaz
        lightGo.transform.rotation = Quaternion.Euler(78f, -35f, 0f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.93f, 0.97f, 1f);
        light.intensity = 0.3f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.55f;

        pl.poweredRoot = powered;
        powered.SetActive(false);

        if (scene == SceneManager.GetActiveScene()) SuggestAmbient(pl, 1.8f);

        EditorSceneManager.MarkSceneDirty(scene);
        result = pl;
        return true;
    }

    // Güç varken ortam ışığının dağılımı (doğrusal parlaklık oranı): tavandan aydınlanan oda, aşağı bakan yüzeyler daha koyu
    private const float ShapeSky = 1f, ShapeEquator = 0.9f, ShapeGround = 0.55f;
    // Odanın görünen yüzeylerinde yönlerin ağırlığı (yukarı / yana / aşağı)
    private static readonly Vector3 DirWeights = new Vector3(0.35f, 0.5f, 0.15f);

    /// <summary>
    /// Sahnenin kendi ortam probunu ölçer ve ortalama parlaklığı onun <paramref name="factor"/> katı olan klinik beyaz
    /// Gradient renkleri yazar (dağılım sabit: gök ≥ ufuk > zemin). Sahne aktif sahne değilse false.
    /// </summary>
    public static bool SuggestAmbient(PowerLighting pl, float factor)
    {
        if (pl.gameObject.scene != SceneManager.GetActiveScene()) return false;

        float dark = Vector3.Dot(ProbeLuminance(RenderSettings.ambientProbe), DirWeights);

        // dağılımın kendi probu (beyaz, birim ölçek) → aynı ağırlıklarla parlaklığı; ölçek bununla bulunur
        Color Gray(float v) { float g = Mathf.LinearToGammaSpace(v); return new Color(g, g, g); }
        float unit = Vector3.Dot(ProbeChannel(PowerLighting.TrilightProbe(Gray(ShapeSky), Gray(ShapeEquator), Gray(ShapeGround))),
                                 DirWeights);
        float k = unit > 1e-5f ? dark * factor / unit : 0.3f;
        float tintLum = Luminance(ClinicalTint);

        Color ToColor(float shape)
        {
            float s = shape * k / tintLum;
            return new Color(Mathf.LinearToGammaSpace(ClinicalTint.r * s),
                             Mathf.LinearToGammaSpace(ClinicalTint.g * s),
                             Mathf.LinearToGammaSpace(ClinicalTint.b * s));
        }

        pl.skyColor = ToColor(ShapeSky);
        pl.equatorColor = ToColor(ShapeEquator);
        pl.groundColor = ToColor(ShapeGround);
        return true;
    }

    private static readonly Vector3[] HorizonDirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };

    /// <summary>Probun yukarı, ufuk (dört yön ortalaması) ve aşağı yöndeki doğrusal parlaklığı.</summary>
    private static Vector3 ProbeLuminance(SphericalHarmonicsL2 sh)
    {
        var dirs = new[] { Vector3.up, HorizonDirs[0], HorizonDirs[1], HorizonDirs[2], HorizonDirs[3], Vector3.down };
        var cols = new Color[dirs.Length];
        sh.Evaluate(dirs, cols);
        float hz = 0f;
        for (int i = 1; i <= 4; i++) hz += Luminance(cols[i]);
        return new Vector3(Luminance(cols[0]), hz / 4f, Luminance(cols[5]));
    }

    // Birim renkli Gradient'in probu: kırmızı kanalı (beyaz → üç kanal aynı)
    private static Vector3 ProbeChannel(SphericalHarmonicsL2 sh)
    {
        var dirs = new[] { Vector3.up, HorizonDirs[0], HorizonDirs[1], HorizonDirs[2], HorizonDirs[3], Vector3.down };
        var cols = new Color[dirs.Length];
        sh.Evaluate(dirs, cols);
        float hz = 0f;
        for (int i = 1; i <= 4; i++) hz += cols[i].r;
        return new Vector3(cols[0].r, hz / 4f, cols[5].r);
    }

    private static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
}

/// <summary>
/// Editörde "güç var" önizlemesi. Sahnenin kendi ayarları (ortam ışığı, GucVar kökünün açıklığı, söndürülen ışıklar)
/// SessionState'te saklanır (Undo'dan ve domain reload'dan etkilenmez); sahne kaydedilirken, kapanırken ve Play'e
/// girerken geri yazılır, kayıttan ve Play'den sonra önizleme yeniden uygulanır.
/// </summary>
[InitializeOnLoad]
public static class PowerLightingPreview
{
    [Serializable]
    private class Snapshot
    {
        public AmbientMode mode;
        public Color sky, equator, ground;
        public bool rootActive;
        public List<bool> unpoweredEnabled = new List<bool>();
    }

    static PowerLightingPreview()
    {
        PowerLighting.EditorValidated += pl => { if (IsOn(pl)) Apply(pl); };
        EditorSceneManager.sceneSaving += (scene, path) => { foreach (var pl in InScene(scene)) Restore(pl); };
        EditorSceneManager.sceneSaved += scene => { foreach (var pl in InScene(scene)) if (IsOn(pl)) Apply(pl); };
        EditorSceneManager.sceneClosing += (scene, removing) =>
        {
            foreach (var pl in InScene(scene)) { Restore(pl); SessionState.EraseBool(Key(pl) + ".on"); }
        };
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                foreach (var pl in All()) Restore(pl);
            else if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += () => { foreach (var pl in All()) if (IsOn(pl)) Apply(pl); };
        };
    }

    private static string Key(PowerLighting pl) => "HospitalEscape.PowerLightingPreview." + pl.gameObject.scene.path;

    public static bool IsOn(PowerLighting pl) => pl != null && SessionState.GetBool(Key(pl) + ".on", false);

    public static void Begin(PowerLighting pl)
    {
        if (pl == null || Application.isPlaying) return;
        SessionState.SetBool(Key(pl) + ".on", true);
        Apply(pl);
    }

    public static void End(PowerLighting pl)
    {
        if (pl == null) return;
        Restore(pl);
        SessionState.EraseBool(Key(pl) + ".on");
        SceneView.RepaintAll();
    }

    private static void Apply(PowerLighting pl)
    {
        if (pl == null || Application.isPlaying || !pl.gameObject.scene.isLoaded) return;
        if (pl.gameObject.scene != SceneManager.GetActiveScene()) return; // RenderSettings aktif sahnenin

        string snapKey = Key(pl) + ".snapshot";
        if (string.IsNullOrEmpty(SessionState.GetString(snapKey, "")))
        {
            var snap = new Snapshot
            {
                mode = RenderSettings.ambientMode,
                sky = RenderSettings.ambientSkyColor,
                equator = RenderSettings.ambientEquatorColor,
                ground = RenderSettings.ambientGroundColor,
                rootActive = pl.poweredRoot != null && pl.poweredRoot.activeSelf,
            };
            foreach (Light l in pl.unpoweredLights) snap.unpoweredEnabled.Add(l != null && l.enabled);
            SessionState.SetString(snapKey, JsonUtility.ToJson(snap));
        }

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = pl.skyColor;
        RenderSettings.ambientEquatorColor = pl.equatorColor;
        RenderSettings.ambientGroundColor = pl.groundColor;
        if (pl.poweredRoot != null && !pl.poweredRoot.activeSelf) pl.poweredRoot.SetActive(true);
        foreach (Light l in pl.unpoweredLights) if (l != null && l.enabled) l.enabled = false;
        SceneView.RepaintAll();
    }

    private static void Restore(PowerLighting pl)
    {
        if (pl == null) return;
        string snapKey = Key(pl) + ".snapshot";
        string json = SessionState.GetString(snapKey, "");
        if (string.IsNullOrEmpty(json)) return;
        var snap = JsonUtility.FromJson<Snapshot>(json);
        Scene scene = pl.gameObject.scene;

        if (scene.isLoaded)
        {
            // önizleme aktif sahnedeyken kuruldu; o arada aktif sahne değiştiyse geri yazarken geçici olarak aktif yap
            Scene active = SceneManager.GetActiveScene();
            if (active != scene) SceneManager.SetActiveScene(scene);
            RenderSettings.ambientMode = snap.mode;
            RenderSettings.ambientSkyColor = snap.sky;
            RenderSettings.ambientEquatorColor = snap.equator;
            RenderSettings.ambientGroundColor = snap.ground;
            if (active != scene && active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);

            if (pl.poweredRoot != null && pl.poweredRoot.activeSelf != snap.rootActive) pl.poweredRoot.SetActive(snap.rootActive);
            for (int i = 0; i < pl.unpoweredLights.Count && i < snap.unpoweredEnabled.Count; i++)
                if (pl.unpoweredLights[i] != null) pl.unpoweredLights[i].enabled = snap.unpoweredEnabled[i];
        }
        SessionState.EraseString(snapKey);
    }

    private static IEnumerable<PowerLighting> All() =>
        UnityEngine.Object.FindObjectsByType<PowerLighting>(FindObjectsInactive.Include);

    private static IEnumerable<PowerLighting> InScene(Scene scene)
    {
        foreach (var pl in All())
            if (pl.gameObject.scene == scene) yield return pl;
    }
}
