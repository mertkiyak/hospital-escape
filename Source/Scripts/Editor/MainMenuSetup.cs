using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ana menü sahnesi ve "oyun her açılışta ana menüden başlasın" kuralı.
/// <list type="bullet">
/// <item><b>Hospital Escape > Oyun > Ana Menü Sahnesini Kur</b>: <c>Assets/Scenes/MainMenu.unity</c>'yi (kamera + gökyüzü
/// malzemesi + MainMenuScreen) kurar ya da yeniden kurar, Build Settings'te ilk sıraya koyar. Açık sahneye dokunmaz.</item>
/// <item><b>Hospital Escape > Oyun > Play'i Ana Menüden Başlat</b> (varsayılan açık): editörde Play hangi sahne açıkken
/// basılırsa basılsın oyun ana menüden başlar; ana menüde açık sahneye kısayol çıkar. Kapatınca Play açık sahneden başlar.</item>
/// </list>
/// Play'de ayarlardan değiştirilen grafik kalitesi Play bitince editörün eski seviyesine döner.
/// </summary>
[InitializeOnLoad]
public static class MainMenuSetup
{
    public const string ScenePath = "Assets/Scenes/MainMenu.unity";
    public const string MaterialPath = "Assets/Materials/Gokyuzu/MainMenu_Gokyuzu.mat";

    private const string PlayFromMenuPref = "HospitalEscape.PlayFromMainMenu";
    private const string TogglePath = "Hospital Escape/Oyun/Play'i Ana Menüden Başlat";
    private const string EditorSceneKey = "HospitalEscape.EditorStartScene";
    private const string QualityKey = "HospitalEscape.EditorQuality";

    static MainMenuSetup()
    {
        EditorApplication.delayCall += ApplyPlayModeStartScene;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static bool PlayFromMenu
    {
        get => EditorPrefs.GetBool(PlayFromMenuPref, true);
        set => EditorPrefs.SetBool(PlayFromMenuPref, value);
    }

    [MenuItem(TogglePath, priority = 1)]
    private static void TogglePlayFromMenu()
    {
        PlayFromMenu = !PlayFromMenu;
        ApplyPlayModeStartScene();
        Debug.Log(PlayFromMenu
            ? "[Ana Menü] Play artık ana menüden başlıyor."
            : "[Ana Menü] Play artık açık sahneden başlıyor.");
    }

    [MenuItem(TogglePath, true)]
    private static bool ValidateTogglePlayFromMenu()
    {
        Menu.SetChecked(TogglePath, PlayFromMenu);
        return true;
    }

    private static void ApplyPlayModeStartScene()
    {
        SceneAsset menu = PlayFromMenu ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) : null;
        if (EditorSceneManager.playModeStartScene != menu) EditorSceneManager.playModeStartScene = menu;
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            ApplyPlayModeStartScene();
            // Ana menüdeki "Editör: ... sahnesinden başla" kısayolu için
            string active = SceneManager.GetActiveScene().name;
            SessionState.SetString(EditorSceneKey, EditorSceneManager.playModeStartScene != null ? active : "");
            SessionState.SetInt(QualityKey, QualitySettings.GetQualityLevel());
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            int q = SessionState.GetInt(QualityKey, -1);
            if (q >= 0 && q < QualitySettings.names.Length && q != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(q, false);
        }
    }

    // Öğretici bir kez bitince PlayerPrefs'e yazılır; test için yeniden göster
    [MenuItem("Hospital Escape/Oyun/Öğreticiyi Sıfırla", priority = 2)]
    private static void ResetTutorial()
    {
        TutorialHints.ResetProgress();
        Debug.Log("[Öğretici] Sıfırlandı: Scene01'e bir sonraki girişte baştan gösterilir.");
    }

    // Koleksiyon ve başarımlar PlayerPrefs'te kalıcıdır (Yeni Oyun silmez); test için sıfırla
    [MenuItem("Hospital Escape/Oyun/Koleksiyonu ve Başarımları Sıfırla", priority = 3)]
    private static void ResetCollection()
    {
        Collectibles.ResetAll();
        Debug.Log("[Koleksiyon] Sıfırlandı: oyuncaklar sahneye bir sonraki girişte yeniden görünür.");
    }

    [MenuItem("Hospital Escape/Oyun/Ana Menü Sahnesini Kur", priority = 0)]
    private static void BuildMenuItem()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Ana Menü", "Play modundan çıkıp tekrar deneyin.", "Tamam");
            return;
        }
        if (Build(out string error))
            EditorUtility.DisplayDialog("Ana Menü", "MainMenu sahnesi kuruldu ve Build Settings'te ilk sıraya alındı.", "Tamam");
        else
            EditorUtility.DisplayDialog("Ana Menü", error, "Tamam");
    }

    /// <summary>Ana menü sahnesini kurar (varsa içini yeniden kurar) ve Build Settings'te ilk sıraya koyar.</summary>
    public static bool Build(out string error)
    {
        error = null;
        Material sky = EnsureMaterial(out error);
        if (sky == null) return false;

        Scene previousActive = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasLoaded = scene.IsValid() && scene.isLoaded;

        if (!wasLoaded)
        {
            scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        }

        foreach (GameObject root in scene.GetRootGameObjects())
            Object.DestroyImmediate(root);

        SceneManager.SetActiveScene(scene);
        try
        {
            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(-4f, 35f, 0f));
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            camGo.AddComponent<Skybox>().material = sky;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<RoomSkyboxIntro>();

            var menuGo = new GameObject("AnaMenu");
            menuGo.AddComponent<MainMenuScreen>().cameraTransform = camGo.transform;

            // Sahnede başka ışık kaynağı yok; gökyüzü yalnız kameradan
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.1f, 0.11f, 0.12f);
            RenderSettings.fog = false;
        }
        finally
        {
            if (previousActive.IsValid() && previousActive != scene) SceneManager.SetActiveScene(previousActive);
        }

        if (!EditorSceneManager.SaveScene(scene, ScenePath))
        {
            error = "MainMenu sahnesi kaydedilemedi.";
            return false;
        }
        if (!wasLoaded && previousActive.IsValid() && previousActive != scene) EditorSceneManager.CloseScene(scene, true);

        AddToBuildSettingsFirst();
        AssetDatabase.SaveAssets(); // Build Settings diske yazılsın
        ApplyPlayModeStartScene();
        return true;
    }

    private static void AddToBuildSettingsFirst()
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == ScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // Koyu arduvaz zemin, camgöbeği vurgu; oda gökyüzüleriyle aynı shader
    private static Material EnsureMaterial(out string error)
    {
        error = null;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("HospitalEscape/OdaGokyuzu");
        if (shader == null)
        {
            error = "HospitalEscape/OdaGokyuzu shader'ı bulunamadı (Assets/Shaders/OdaGokyuzu.shader).";
            return null;
        }

        mat = new Material(shader) { name = "MainMenu_Gokyuzu" };
        mat.SetColor("_BaseColor", new Color(0.115f, 0.135f, 0.145f, 1f));
        mat.SetColor("_BandColor", new Color(0.092f, 0.108f, 0.118f, 1f));
        mat.SetColor("_AccentColor", new Color(0.14f, 0.25f, 0.24f, 1f));
        mat.SetFloat("_Angle", 28f);
        mat.SetFloat("_Period", 0.55f);
        mat.SetFloat("_BandWidth", 0.45f);
        mat.SetFloat("_AccentEvery", 5f);
        mat.SetFloat("_AccentWidth", 0.5f);
        mat.SetFloat("_LineWidth", 0.05f);
        mat.SetFloat("_LineGap", 0.05f);
        mat.SetFloat("_YawPeriods", 8f);
        mat.SetFloat("_PitchPeriods", 4f);
        mat.SetFloat("_PositionShift", 0f);
        mat.SetFloat("_IntroPeriods", 2f);

        string dir = Path.GetDirectoryName(MaterialPath);
        if (!AssetDatabase.IsValidFolder(dir)) Directory.CreateDirectory(dir);
        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        return mat;
    }
}
