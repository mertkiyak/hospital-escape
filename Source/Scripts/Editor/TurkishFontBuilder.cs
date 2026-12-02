using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Arayüz için Türkçe harflerin hepsini (ç ğ ı İ ö ş ü) kendi atlasında taşıyan sabit (static) TMP fontları kurar.
/// Vendored LiberationSans SDF'in atlasında ğ, ı, ş, İ yok; onlar çalışma anında üretilen ayrı bir yedek atlastan
/// (ayrı malzeme, cihazda yeniden üretilir) geldiği için öbür harflerden farklı görünüyordu. Oswald'ın atlasında hiç
/// Türkçe harf yoktu.
///
///  - Assets/Resources/Fonts/Arayuz SDF  : LiberationSans, TMP varsayılan fontu yapılır (koddan kurulan bütün yazılar).
///  - Assets/Resources/Fonts/Baslik SDF  : Oswald Bold, <see cref="UiKit.TitleFont"/>; yedeği Arayuz SDF.
/// Atlas ayarları (örnekleme boyu, dolgu, shader) vendored asset'lerle aynıdır, yani yazılar eskisi gibi görünür.
/// Yeniden çalıştırmak asset'leri yerinde günceller (GUID'ler korunur).
/// </summary>
public static class TurkishFontBuilder
{
    private const string Folder = "Assets/Resources/Fonts";
    public const string BodyPath = Folder + "/Arayuz SDF.asset";
    public const string TitlePath = Folder + "/Baslik SDF.asset";

    private const string LiberationTtf = "Assets/Packages/TextMesh Pro/Fonts/LiberationSans.ttf";
    private const string OswaldTtf = "Assets/Packages/TextMesh Pro/Examples & Extras/Fonts/Oswald-Bold.ttf";
    private const string LiberationDynamicFallback =
        "Assets/Packages/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset";

    /// <summary>Atlasa konan karakterler: ASCII, Latin-1, Türkçe harfler ve arayüzde geçen noktalama.</summary>
    public static string CharacterSet()
    {
        var sb = new System.Text.StringBuilder();
        for (int c = 32; c <= 126; c++) sb.Append((char)c);
        for (int c = 160; c <= 255; c++) sb.Append((char)c);
        sb.Append("ĞğİıŞş");
        sb.Append("–—‘’‚“”„•…‰‹›€™←↑→↓");
        return sb.ToString();
    }

    [MenuItem("Hospital Escape/Arayüz/Türkçe Fontları Kur")]
    private static void BuildMenu()
    {
        if (Build(out string report, out string error))
            EditorUtility.DisplayDialog("Türkçe Fontlar", report, "Tamam");
        else
            EditorUtility.DisplayDialog("Türkçe Fontlar", error, "Tamam");
    }

    public static bool Build(out string report, out string error)
    {
        report = error = null;
        var liberation = AssetDatabase.LoadAssetAtPath<Font>(LiberationTtf);
        var oswald = AssetDatabase.LoadAssetAtPath<Font>(OswaldTtf);
        if (liberation == null || oswald == null)
        {
            error = "Kaynak fontlar bulunamadı:\n" + LiberationTtf + "\n" + OswaldTtf;
            return false;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "Fonts");

        string chars = CharacterSet();
        var dynamicFallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationDynamicFallback);

        // LiberationSans SDF ile aynı: 86 pt, dolgu 9, hinted, mobil shader.
        TMP_FontAsset body = BuildAsset(BodyPath, liberation, 86, GlyphRenderMode.SDFAA_HINTED,
            "TextMeshPro/Mobile/Distance Field", chars, out string bodyMissing);
        // Oswald Bold SDF ile aynı: 90 pt, dolgu 9.
        TMP_FontAsset title = BuildAsset(TitlePath, oswald, 90, GlyphRenderMode.SDFAA,
            "TextMeshPro/Mobile/Distance Field", chars, out string titleMissing);
        if (body == null || title == null)
        {
            error = "Font asset'i kurulamadı (Console'a bakın).";
            return false;
        }

        // Atlasta olmayan nadir semboller dinamik LiberationSans'tan gelsin.
        body.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
        if (dynamicFallback != null) body.fallbackFontAssetTable.Add(dynamicFallback);
        title.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { body };
        EditorUtility.SetDirty(body);
        EditorUtility.SetDirty(title);

        // TMP varsayılan fontu: koddan kurulan bütün arayüz yazıları bunu kullanır.
        var settings = TMP_Settings.instance;
        if (settings != null)
        {
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        AssetDatabase.SaveAssets();
        // TMP atlası serileştirilmeyen bir alanda önbelleğe alır; diskten yeniden yüklensin ki eski atlas kalmasın.
        Resources.UnloadAsset(body);
        Resources.UnloadAsset(title);
        AssetDatabase.Refresh();

        report = "Kuruldu:\n" + BodyPath + "\n" + TitlePath + "\n\nTMP varsayılan fontu: Arayuz SDF.";
        if (!string.IsNullOrEmpty(bodyMissing)) report += "\n\nArayuz SDF'te olmayanlar: " + bodyMissing;
        if (!string.IsNullOrEmpty(titleMissing)) report += "\nBaslik SDF'te olmayanlar: " + titleMissing;
        return true;
    }

    private static TMP_FontAsset BuildAsset(string path, Font source, int pointSize, GlyphRenderMode mode,
        string shaderName, string chars, out string missing)
    {
        missing = null;
        TMP_FontAsset fresh = null;
        // Vendored atlaslarla aynı örnekleme boyu; sığmazsa atlas büyür.
        foreach (Vector2Int size in new[] { new Vector2Int(1024, 1024), new Vector2Int(2048, 1024), new Vector2Int(2048, 2048) })
        {
            if (fresh != null)
            {
                Object.DestroyImmediate(fresh.atlasTexture);
                Object.DestroyImmediate(fresh.material);
                Object.DestroyImmediate(fresh);
            }
            fresh = TMP_FontAsset.CreateFontAsset(source, pointSize, 9, mode, size.x, size.y,
                AtlasPopulationMode.Dynamic, false);
            if (fresh == null) return null;
            fresh.TryAddCharacters(chars, out missing);
            // Fontta hiç olmayan karakterler eksik sayılmaz; atlas yetmediyse büyüt.
            missing = FilterNotInFont(source, missing);
            if (string.IsNullOrEmpty(missing)) break;
        }
        fresh.atlasPopulationMode = AtlasPopulationMode.Static;
        fresh.name = Path.GetFileNameWithoutExtension(path);

        Shader shader = Shader.Find(shaderName);
        Material mat = fresh.material;
        if (shader != null) mat.shader = shader;
        mat.name = fresh.name + " Material";
        Texture2D atlas = fresh.atlasTexture;
        atlas.name = fresh.name + " Atlas";
        mat.SetTexture(ShaderUtilities.ID_MainTex, atlas);

        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            AssetDatabase.AddObjectToAsset(atlas, fresh);
            AssetDatabase.AddObjectToAsset(mat, fresh);
            return fresh;
        }

        // Yerinde güncelle: font asset'i, atlası ve malzemesi aynı nesneler kalır (GUID / fileID korunur).
        Texture2D oldAtlas = null;
        Material oldMat = null;
        foreach (Object sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
        {
            if (sub is Texture2D tex && oldAtlas == null) oldAtlas = tex;
            else if (sub is Material m && oldMat == null) oldMat = m;
        }
        if (oldAtlas == null) { oldAtlas = new Texture2D(1, 1, TextureFormat.Alpha8, false); AssetDatabase.AddObjectToAsset(oldAtlas, existing); }
        if (oldMat == null) { oldMat = new Material(mat); AssetDatabase.AddObjectToAsset(oldMat, existing); }

        EditorUtility.CopySerialized(atlas, oldAtlas);
        EditorUtility.CopySerialized(mat, oldMat);
        EditorUtility.CopySerialized(fresh, existing);
        oldAtlas.name = atlas.name;
        oldMat.name = mat.name;
        oldMat.SetTexture(ShaderUtilities.ID_MainTex, oldAtlas);
        existing.name = fresh.name;
        existing.atlasTextures = new[] { oldAtlas };
        existing.material = oldMat;
        existing.ReadFontAssetDefinition();
        EditorUtility.SetDirty(oldAtlas);
        EditorUtility.SetDirty(oldMat);
        EditorUtility.SetDirty(existing);

        Object.DestroyImmediate(atlas);
        Object.DestroyImmediate(mat);
        Object.DestroyImmediate(fresh);
        return existing;
    }

    private static string FilterNotInFont(Font source, string missing)
    {
        if (string.IsNullOrEmpty(missing)) return missing;
        if (FontEngine.LoadFontFace(source, 90) != FontEngineError.Success) return missing;
        var sb = new System.Text.StringBuilder();
        foreach (char c in missing)
            if (FontEngine.TryGetGlyphIndex(c, out uint index) && index != 0) sb.Append(c);
        return sb.ToString();
    }
}
