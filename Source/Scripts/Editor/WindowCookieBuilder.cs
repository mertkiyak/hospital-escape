using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Pencereden giren spot ışığa (ör. ay ışığı) pencerenin gerçek şeklinde bir cookie üretir
/// (menü: Hospital Escape > Işık > Pencere Şeklinde Cookie Üret). Spot ışığı ve pencere nesnesini birlikte seçin.
///
/// Paketteki pencerelerde cam, çerçeveyle aynı mesh'te dolu bir panel olarak modellenmiş. Araç:
/// - Pencerenin bakış eksenine (en ince eksen) dik yüzlerden en içtekileri cam, kalanları çerçeve/kayıt sayar,
/// - Bunları ışığın bakış açısından cookie dokusuna izdüşürür (cam = beyaz, çerçeve = siyah, geri kalan = siyah),
/// - Işığı camın ortasına çevirir, spot açısını pencereyi dolduracak şekilde daraltır, cookie'yi atar,
/// - Pencerenin gölge düşürmesini kapatır (dolu cam paneli ışığı tamamen keserdi),
/// - Camın iç yüzüne ay ışığıyla parlayan bir panel (MoonGlass) koyar ve ışığı kullanan perdenin glows listesine ekler.
/// Doku Assets/Textures/Cookies altına, cam malzemesi Assets/Materials/MoonGlass.mat olarak kaydedilir.
/// </summary>
public static class WindowCookieBuilder
{
    private const string Menu = "Hospital Escape/Işık/Pencere Şeklinde Cookie Üret";
    private const string OutputFolder = "Assets/Textures/Cookies";
    private const int Size = 512;
    private const int Supersample = 3;
    private const int MaxGapPx = 10;          // bundan dar ışık şeritleri kayıt çizgisine katılır (cookie pikseli)
    private const float Fill = 0.9f;         // camın cookie içinde kaplayacağı oran
    private const float LayerEpsilon = 0.005f; // cam katmanı en az bu kadar derinlik toleransı (model birimi)

    [MenuItem(Menu)]
    private static void BuildSelected()
    {
        Light light = null;
        MeshFilter window = null;
        foreach (GameObject go in Selection.gameObjects)
        {
            if (light == null && go.TryGetComponent(out Light l) && l.type == LightType.Spot) light = l;
            else if (window == null && go.TryGetComponent(out MeshFilter mf)) window = mf;
        }
        if (light == null || window == null)
        {
            Fail("Bir Spot Light ile bir pencere nesnesini (MeshFilter) birlikte seçin.");
            return;
        }
        Build(light, window);
    }

    [MenuItem(Menu, true)]
    private static bool Validate() => Selection.gameObjects.Length == 2;

    internal static Texture2D Build(Light light, MeshFilter window)
    {
        Mesh mesh = window.sharedMesh;
        if (mesh == null || !OpenableClosetBuilder.TryReadMesh(mesh, out Vector3[] verts, out _, out int[] tris))
        {
            Fail("Pencere mesh'i okunamadı. Birkaç saniye sonra tekrar deneyin; olmazsa modelin Read/Write'ını açın.");
            return null;
        }

        // Bakış ekseni: mesh'in en ince ekseni
        Vector3 ext = mesh.bounds.extents;
        int axis = ext.x <= ext.y && ext.x <= ext.z ? 0 : (ext.y <= ext.z ? 1 : 2);
        float center = mesh.bounds.center[axis];

        var facing = new List<int>();
        float minDepth = float.MaxValue, maxDepth = 0f;
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f || Mathf.Abs(n.normalized[axis]) < 0.9f) continue;
            facing.Add(i);
            float d = Depth(a, b, c, axis, center);
            minDepth = Mathf.Min(minDepth, d);
            maxDepth = Mathf.Max(maxDepth, d);
        }

        // Cam katmanı en içtekilerdir (camın iki yüzü birbirinden biraz farklı derinlikte olabilir)
        float glassDepth = Mathf.Max(minDepth + LayerEpsilon, (minDepth + maxDepth) * 0.5f);

        var glass = new List<int>();
        var frame = new List<int>();
        foreach (int i in facing)
        {
            float d = Depth(verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], axis, center);
            (d <= glassDepth ? glass : frame).Add(i);
        }
        if (glass.Count == 0)
        {
            Fail("Pencerede cam yüzeyi bulunamadı.");
            return null;
        }

        Transform wt = window.transform;
        Transform lt = light.transform;

        // Işığı camın ortasına çevir
        var glassBounds = new Bounds(wt.TransformPoint(verts[tris[glass[0]]]), Vector3.zero);
        foreach (int i in glass)
            for (int k = 0; k < 3; k++) glassBounds.Encapsulate(wt.TransformPoint(verts[tris[i + k]]));
        Undo.RecordObject(lt, "Pencere Cookie");
        Undo.RecordObject(light, "Pencere Cookie");
        lt.rotation = Quaternion.LookRotation(glassBounds.center - lt.position, Vector3.up);

        // Spot açısını camı Fill oranında dolduracak şekilde ayarla
        float maxTan = 0f;
        foreach (int i in glass)
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = ToLight(lt, wt.TransformPoint(verts[tris[i + k]]));
                maxTan = Mathf.Max(maxTan, Mathf.Abs(p.x / p.z), Mathf.Abs(p.y / p.z));
            }
        float tanHalf = maxTan / Fill;
        light.spotAngle = 2f * Mathf.Atan(tanHalf) * Mathf.Rad2Deg;
        light.innerSpotAngle = light.spotAngle * 0.97f;

        // Cam beyaz, önündeki çerçeve siyah olarak rasterize et
        int n2 = Size * Supersample;
        var mask = new bool[n2 * n2];
        Rasterize(glass, true);
        Rasterize(frame, false);
        CloseThinGaps(mask, n2, MaxGapPx * Supersample);

        void Rasterize(List<int> list, bool value)
        {
            foreach (int i in list)
            {
                Vector2 a = ToPixel(i), b = ToPixel(i + 1), c = ToPixel(i + 2);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)));
                int x1 = Mathf.Min(n2 - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y)));
                int y1 = Mathf.Min(n2 - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                        if (Inside(new Vector2(x + 0.5f, y + 0.5f), a, b, c)) mask[y * n2 + x] = value;
            }
        }

        Vector2 ToPixel(int index)
        {
            Vector3 p = ToLight(lt, wt.TransformPoint(verts[tris[index]]));
            float u = 0.5f + 0.5f * p.x / (p.z * tanHalf);
            float v = 0.5f + 0.5f * p.y / (p.z * tanHalf);
            return new Vector2(u * n2, v * n2);
        }

        // Aşağı örnekle (kenarlar yumuşasın) ve kaydet
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int on = 0;
                for (int sy = 0; sy < Supersample; sy++)
                    for (int sx = 0; sx < Supersample; sx++)
                        if (mask[(y * Supersample + sy) * n2 + x * Supersample + sx]) on++;
                byte g = (byte)(255 * on / (Supersample * Supersample));
                pixels[y * Size + x] = new Color32(g, g, g, g);
            }
        tex.SetPixels32(pixels);
        tex.Apply();

        if (!AssetDatabase.IsValidFolder("Assets/Textures")) AssetDatabase.CreateFolder("Assets", "Textures");
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Textures", "Cookies");
        string path = $"{OutputFolder}/{window.gameObject.scene.name}_{window.transform.parent?.name}_{window.name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Cookie;
        importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        var cookie = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        light.cookie = cookie;

        if (window.TryGetComponent(out MeshRenderer mr) && mr.shadowCastingMode != ShadowCastingMode.Off)
        {
            Undo.RecordObject(mr, "Pencere Cookie");
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        Renderer glow = BuildMoonGlass(light, window, verts, tris, glass, axis, center);
        LinkToCurtain(light, glow);

        EditorSceneManager.MarkSceneDirty(light.gameObject.scene);
        Debug.Log($"Pencere cookie'si üretildi: {path} (spot açısı {light.spotAngle:0.##}°)", light);
        return cookie;
    }

    // Paketteki cam dolu ve opak; odanın içinden ay ışığı görünsün diye camın iç yüzüne parlayan bir panel koyar
    private static Renderer BuildMoonGlass(Light light, MeshFilter window, Vector3[] verts, int[] tris,
                                           List<int> glass, int axis, float center)
    {
        Transform wt = window.transform;

        // Camın yerel sınırları ve en dış yüzünün derinliği
        var local = new Bounds(verts[tris[glass[0]]], Vector3.zero);
        float depth = 0f;
        foreach (int i in glass)
            for (int k = 0; k < 3; k++)
            {
                Vector3 v = verts[tris[i + k]];
                local.Encapsulate(v);
                depth = Mathf.Max(depth, Mathf.Abs(v[axis] - center));
            }

        // İç taraf: ışığın olmadığı taraf
        float side = -Mathf.Sign(wt.InverseTransformPoint(light.transform.position)[axis] - center);
        Vector3 inward = Vector3.zero;
        inward[axis] = side;

        Transform existing = wt.Find(MoonGlassName);
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
            Undo.RecordObject(go.transform, "Pencere Cookie");
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = MoonGlassName;
            Object.DestroyImmediate(go.GetComponent<Collider>()); // tıklamaları engellemesin
            Undo.RegisterCreatedObjectUndo(go, "Pencere Cookie");
            go.transform.SetParent(wt, false);
        }

        // Quad'ın görünen yüzü yerel -Z'dir; iç tarafa baksın
        Vector3 up = axis == 1 ? Vector3.forward : Vector3.up;
        Quaternion rot = Quaternion.LookRotation(-inward, up);
        Vector3 pos = local.center;
        pos[axis] = center + side * (depth + 0.003f);
        Vector3 size = local.size;
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = new Vector3(Mathf.Abs(Vector3.Dot(rot * Vector3.right, size)),
                                              Mathf.Abs(Vector3.Dot(rot * Vector3.up, size)), 1f);

        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = MoonGlassMaterial();
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mr;
    }

    private const string MoonGlassName = "MoonGlass";
    private const string MoonGlassMaterialPath = "Assets/Materials/MoonGlass.mat";

    private static Material MoonGlassMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MoonGlassMaterialPath);
        if (mat != null) return mat;

        // Unlit: ışıktan bağımsız, sabit parlak ay ışığı rengi (Lit'in _EMISSION anahtarı editörde geri kapanıyor)
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.55f, 0.68f, 0.95f));
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        AssetDatabase.CreateAsset(mat, MoonGlassMaterialPath);
        return mat;
    }

    // Işığı kullanan perdeye camı da bağla: perde kapanınca cam da söner
    private static void LinkToCurtain(Light light, Renderer glow)
    {
        foreach (var curtain in Object.FindObjectsByType<CurtainLight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (curtain.lights == null || System.Array.IndexOf(curtain.lights, light) < 0) continue;
            if (curtain.glows != null && System.Array.IndexOf(curtain.glows, glow) >= 0) continue;
            Undo.RecordObject(curtain, "Pencere Cookie");
            var list = new List<Renderer>(curtain.glows ?? new Renderer[0]) { glow };
            curtain.glows = list.ToArray();
        }
    }

    private static float Depth(Vector3 a, Vector3 b, Vector3 c, int axis, float center)
    {
        return Mathf.Max(Mathf.Abs(a[axis] - center), Mathf.Abs(b[axis] - center), Mathf.Abs(c[axis] - center));
    }

    // Kayıtların ortasında camla aynı derinlikte kalan ince ışık şeritleri çift çizgi gibi görünür;
    // iki karanlık arasında kalan, maxGap'ten dar aydınlık şeritleri (yatay ve dikey) kapatır.
    private static void CloseThinGaps(bool[] mask, int n, int maxGap)
    {
        var fill = new bool[mask.Length];
        for (int pass = 0; pass < 2; pass++)
            for (int line = 0; line < n; line++)
            {
                int i = 0;
                while (i < n)
                {
                    if (Get(line, i)) { i++; continue; }
                    int j = i;
                    while (j < n && !Get(line, j)) j++;
                    if (i > 0 && j < n && j - i <= maxGap)
                        for (int k = i; k < j; k++) fill[pass == 0 ? line * n + k : k * n + line] = true;
                    i = j;
                }

                bool Get(int l, int k) => mask[pass == 0 ? l * n + k : k * n + l];
            }
        for (int i = 0; i < mask.Length; i++) if (fill[i]) mask[i] = false;
    }

    // Işığın ölçeksiz yerel uzayı (+Z ileri)
    private static Vector3 ToLight(Transform light, Vector3 world)
    {
        return Quaternion.Inverse(light.rotation) * (world - light.position);
    }

    private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0;
        bool pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private static void Fail(string message)
    {
        EditorUtility.DisplayDialog("Pencere Şeklinde Cookie", message, "Tamam");
    }
}
