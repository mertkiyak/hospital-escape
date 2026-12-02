using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Her odaya kendi gökyüzünü (<c>HospitalEscape/OdaGokyuzu</c>) kurar: soluk düz zemin + odanın açısında geniş
/// bantlar (+ vurgu bandı). Arka plan oda görünüşünde sabittir; yalnız geçişlerde (görünüş değişimi, sahneye giriş)
/// kayar. Gökyüzü sahnenin tek gerçek kamerasına (CameraRig) bir <see cref="Skybox"/> bileşeniyle verilir, girişteki
/// kayma için kameraya <see cref="RoomSkyboxIntro"/> eklenir. Lighting penceresindeki gökyüzü (ortam ışığının
/// kaynağı) değişmez: odaların ışığı neredeyse tamamen o ortam ışığından geldiği için, orada değişen gökyüzü bütün
/// odayı boyardı. Malzemeler <c>Assets/Materials/Gokyuzu/&lt;Sahne&gt;_Gokyuzu.mat</c>; var olan malzemenin
/// ayarlarına dokunulmaz (Inspector ayarı korunur), "Renkleri Sıfırla" menüsü aşağıdaki paletle yeniden yazar.
/// </summary>
public static class RoomSkyboxBuilder
{
    private const string MenuRoot = "Hospital Escape/Işık/";
    private const string MaterialFolder = "Assets/Materials/Gokyuzu";
    private const string ShaderName = "HospitalEscape/OdaGokyuzu";

    private class Palette
    {
        public string theme;
        public string baseColor, band, accent;   // sRGB, soluk / kapalı tonlar
        public float angle;                      // dikeyden derece
        public float period = 0.45f;
        public float bandWidth = 0.45f;
        public int accentEvery;                  // 0 = vurgu yok
        public float accentWidth = 0.4f;
        public float lineWidth = 0.06f;
    }

    private static readonly Dictionary<string, Palette> Palettes = new Dictionary<string, Palette>
    {
        ["Scene01"] = new Palette
        {
            theme = "Karantina hücresi: adaçayı grisi, dik bantlar",
            baseColor = "#4B5753", band = "#434D4A", accent = "#5E6E67",
            angle = 0f, accentEvery = 4, accentWidth = 0.35f,
        },
        ["Scene02"] = new Palette
        {
            theme = "Q-Blok koridoru: soluk tuğla, eğik bantlar",
            baseColor = "#534647", band = "#4A3F40", accent = "#6B5452",
            angle = 25f, accentEvery = 3, accentWidth = 0.5f,
        },
        ["Scene03"] = new Palette
        {
            theme = "Gözlem odası: gece arduvazı, hafif eğik ince bantlar",
            baseColor = "#3E4456", band = "#373C4C", accent = "#555D76",
            angle = -15f, bandWidth = 0.3f, accentEvery = 5, accentWidth = 0.2f,
        },
        ["Scene04"] = new Palette
        {
            theme = "Ana hol: sıcak boz, geniş hardal vurgulu çapraz bantlar",
            baseColor = "#545049", band = "#4B4741", accent = "#706750",
            angle = 35f, period = 0.55f, accentEvery = 3, accentWidth = 0.55f,
        },
        ["Scene05"] = new Palette
        {
            theme = "Jeneratör: pas kahvesi, ters eğik bantlar",
            baseColor = "#4D4540", band = "#443D38", accent = "#68574A",
            angle = -30f, accentEvery = 4, accentWidth = 0.45f,
        },
        ["Scene06"] = new Palette
        {
            theme = "Eczane: lavanta grisi, dik bantlar",
            baseColor = "#4F4A57", band = "#46424E", accent = "#625A70",
            angle = 0f, period = 0.38f, accentEvery = 4, accentWidth = 0.3f,
        },
        ["Scene07"] = new Palette
        {
            theme = "Voss'un ofisi: zeytin yeşili, soluk altın ince vurgu",
            baseColor = "#3F4843", band = "#373F3A", accent = "#66644F",
            angle = 20f, accentEvery = 3, accentWidth = 0.22f,
        },
        ["Scene08"] = new Palette
        {
            theme = "Güvenlik: çelik grisi, kırmızımsı ince vurgu",
            baseColor = "#444A51", band = "#3D4249", accent = "#5E4A4C",
            angle = -20f, accentEvery = 4, accentWidth = 0.28f,
        },
        ["Scene09"] = new Palette
        {
            theme = "Lazarus: camgöbeği grisi, dik açılı geniş bantlar",
            baseColor = "#3B484B", band = "#344043", accent = "#4E6669",
            angle = 40f, period = 0.55f, accentEvery = 3, accentWidth = 0.5f,
        },
    };

    [MenuItem(MenuRoot + "Oda Gökyüzülerini Kur (Tüm Sahneler)")]
    private static void SetupAllMenu() => RunOnAllScenes(false);

    [MenuItem(MenuRoot + "Oda Gökyüzü Renklerini Sıfırla (Tüm Sahneler)")]
    private static void ResetAllMenu()
    {
        if (EditorUtility.DisplayDialog("Oda gökyüzleri",
                "Bütün odaların gökyüzü malzemeleri koddaki paletle yeniden yazılacak; elle yapılan ayarlar kaybolur.",
                "Sıfırla", "Vazgeç"))
            RunOnAllScenes(true);
    }

    [MenuItem(MenuRoot + "Bu Sahnenin Gökyüzünü Kur")]
    private static void SetupActiveMenu()
    {
        var scene = SceneManager.GetActiveScene();
        if (!Setup(scene, false, out string error))
            EditorUtility.DisplayDialog("Oda gökyüzü", error, "Tamam");
        else
            EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void RunOnAllScenes(bool overwrite)
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Oda gökyüzü", "Play modunda çalışmaz.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string original = SceneManager.GetActiveScene().path;
        var log = new List<string>();
        foreach (var entry in EditorBuildSettings.scenes)
        {
            string name = Path.GetFileNameWithoutExtension(entry.path);
            if (!Palettes.ContainsKey(name))
                continue;
            var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            if (Setup(scene, overwrite, out string error))
            {
                EditorSceneManager.SaveScene(scene);
                log.Add(name + ": " + Palettes[name].theme);
            }
            else
                log.Add(name + ": HATA - " + error);
        }
        if (!string.IsNullOrEmpty(original))
            EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
        Debug.Log("[RoomSkyboxBuilder]\n" + string.Join("\n", log));
    }

    /// <summary>Sahnenin malzemesini oluşturur (yoksa ya da <paramref name="overwrite"/>) ve kameraya verir.</summary>
    public static bool Setup(Scene scene, bool overwrite, out string error)
    {
        error = null;
        if (!Palettes.TryGetValue(scene.name, out var palette))
        {
            error = "'" + scene.name + "' için palet yok (RoomSkyboxBuilder.Palettes).";
            return false;
        }

        var cam = FindRoomCamera(scene);
        if (cam == null)
        {
            error = "Sahnede CameraRig kamerası bulunamadı.";
            return false;
        }

        var mat = GetOrCreateMaterial(scene.name, palette, overwrite);
        if (mat == null)
        {
            error = ShaderName + " shader'ı bulunamadı.";
            return false;
        }

        var sky = cam.GetComponent<Skybox>();
        if (sky == null)
            sky = Undo.AddComponent<Skybox>(cam.gameObject);
        else
            Undo.RecordObject(sky, "Oda gökyüzü");
        sky.material = mat;

        if (cam.GetComponent<RoomSkyboxIntro>() == null)
            Undo.AddComponent<RoomSkyboxIntro>(cam.gameObject);

        if (cam.clearFlags != CameraClearFlags.Skybox)
        {
            Undo.RecordObject(cam, "Oda gökyüzü");
            cam.clearFlags = CameraClearFlags.Skybox;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        return true;
    }

    private static Camera FindRoomCamera(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var rig = root.GetComponentInChildren<CameraRig>(true);
            if (rig != null && rig.TryGetComponent(out Camera c))
                return c;
        }
        foreach (var root in scene.GetRootGameObjects())
            if (root.CompareTag("MainCamera") && root.TryGetComponent(out Camera c))
                return c;
        return null;
    }

    private static Material GetOrCreateMaterial(string sceneName, Palette p, bool overwrite)
    {
        var shader = Shader.Find(ShaderName);
        if (shader == null)
            return null;

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "Gokyuzu");

        string path = MaterialFolder + "/" + sceneName + "_Gokyuzu.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = sceneName + "_Gokyuzu" };
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (!overwrite)
            return mat;

        // Eski sürümlerden kalan özellikleri temizle: shader varsayılanlarına dön, sonra paleti yaz
        mat.shader = shader;
        var fresh = new Material(shader);
        mat.CopyPropertiesFromMaterial(fresh);
        Object.DestroyImmediate(fresh);

        mat.SetColor("_BaseColor", Hex(p.baseColor));
        mat.SetColor("_BandColor", Hex(p.band));
        mat.SetColor("_AccentColor", Hex(p.accent));
        mat.SetFloat("_Angle", p.angle);
        mat.SetFloat("_Period", p.period);
        mat.SetFloat("_BandWidth", p.bandWidth);
        mat.SetFloat("_AccentEvery", p.accentEvery);
        mat.SetFloat("_AccentWidth", p.accentWidth);
        mat.SetFloat("_LineWidth", p.lineWidth);

        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssetIfDirty(mat);
        return mat;
    }

    private static Color Hex(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
