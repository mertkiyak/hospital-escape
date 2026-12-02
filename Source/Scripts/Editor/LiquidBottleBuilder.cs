using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hospital Escape > Model > Seçili Şişeyi Sıvılı Yap
/// Palet dokulu tek mesh'li şişeyi (ör. ithappy medical_equipment_063) cama çevirir:
///  - cam rengindeki (palet açık mavisi, GlassColor) parçalar ve sıvı parçası şeffaf SiseCam.mat alır,
///    kalan parçalar (tıpa vb.) eski malzemesiyle opak kalır (opak parça yoksa tek submesh)
///  - sıvı = en alttaki üçgenin renk grubu; bu cam rengiyse şişe boştur, sadece cam yapılır
///  - sıvılıysa "Sivi" child'ı: parçanın içe küçültülmüş, açık ağızları kapatılmış kopyası, HospitalEscape/Sivi
///    shader'lı malzeme (rengi paletten) + SloshingLiquid
/// Zaten yapılmış şişede yeniden çalıştırılabilir: şişe mesh'i yeniden kurulur, var olan Sivi child'ı
/// (ve elle ayarlanmış doluluğu) korunur. Mesh'ler Assets/Models/Sivi/'ye yazılır (aynı modelin kopyaları paylaşır).
/// </summary>
public static class LiquidBottleBuilder
{
    const string OutputFolder = "Assets/Models/Sivi";
    const string GlassMaterialPath = "Assets/Materials/SiseCam.mat";
    const string BottleSuffix = "_Sise";
    const float Shrink = 0.9f;          // sıvının cama göre ölçeği (cam kalınlığı)
    const float DefaultFill = 0.65f;    // parçanın yüksekliğine göre doluluk
    static readonly Color32 GlassColor = new Color32(0xBB, 0xDF, 0xFD, 0xFF);

    [MenuItem("Hospital Escape/Model/Seçili Şişeyi Sıvılı Yap")]
    static void BuildSelected()
    {
        foreach (GameObject go in Selection.gameObjects)
        {
            if (!Build(go, out string error))
                EditorUtility.DisplayDialog("Şişeyi Sıvılı Yap", go.name + ": " + error, "Tamam");
        }
    }

    [MenuItem("Hospital Escape/Model/Seçili Şişeyi Sıvılı Yap", true)]
    static bool Validate() => Selection.gameObjects.Any(g => g.GetComponent<MeshFilter>() != null);

    public static bool Build(GameObject go, out string error)
    {
        error = null;
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        if (mf == null || mr == null || mf.sharedMesh == null) { error = "MeshFilter/MeshRenderer yok."; return false; }

        Mesh src = mf.sharedMesh;
        if (!OpenableClosetBuilder.TryReadMesh(src, out Vector3[] v, out Vector2[] uv, out int[] tri) || uv.Length == 0)
        {
            error = "Mesh verisi okunamadı, birkaç saniye sonra tekrar deneyin (ya da modelin Read/Write'ını açın).";
            return false;
        }

        Material glass = GetGlassMaterial();
        // Opak malzeme: önceki kurulumdan kalan SiseCam'i değil, asıl palet malzemesini bul
        Material opaque = mr.sharedMaterials.FirstOrDefault(m => m != null && m != glass);
        var tex = opaque != null ? opaque.mainTexture : null;
        if (tex == null) { error = "Malzemenin dokusu yok (palet rengi okunamıyor)."; return false; }
        Texture2D palette = ReadTexture(tex);

        // Üçgenleri palet rengine göre sınıfla; sıvı = en alçak üçgenin rengi
        int triCount = tri.Length / 3;
        var colors = new Color32[triCount];
        int lowest = 0; float lowestY = float.MaxValue;
        for (int t = 0; t < triCount; t++)
        {
            Vector2 u = (uv[tri[t * 3]] + uv[tri[t * 3 + 1]] + uv[tri[t * 3 + 2]]) / 3f;
            colors[t] = palette.GetPixelBilinear(u.x, u.y);
            float y = Mathf.Min(v[tri[t * 3]].y, v[tri[t * 3 + 1]].y, v[tri[t * 3 + 2]].y);
            if (y < lowestY) { lowestY = y; lowest = t; }
        }
        Object.DestroyImmediate(palette);
        Color32 liquidColor = colors[lowest];
        bool hasLiquid = !Same(liquidColor, GlassColor);

        var isLiquid = new bool[triCount];
        var isGlass = new bool[triCount];
        int glassCount = 0;
        for (int t = 0; t < triCount; t++)
        {
            isLiquid[t] = hasLiquid && Same(colors[t], liquidColor);
            isGlass[t] = isLiquid[t] || Same(colors[t], GlassColor);
            if (isGlass[t]) glassCount++;
        }
        if (glassCount == 0) { error = "Cam renginde (açık mavi) ya da sıvı parçası bulunamadı."; return false; }
        bool hasOpaque = glassCount < triCount;

        // Şişe: opak parça varsa 0 = opak, 1 = cam; yoksa tek submesh cam. Düz gölgeli (köşeler ayrık)
        string baseName = src.name.EndsWith(BottleSuffix) ? src.name.Substring(0, src.name.Length - BottleSuffix.Length) : src.name;
        var bottle = new FlatMesh();
        for (int t = 0; t < triCount; t++)
            bottle.Add(isGlass[t] && hasOpaque ? 1 : 0, v[tri[t * 3]], v[tri[t * 3 + 1]], v[tri[t * 3 + 2]], uv[tri[t * 3]]);
        Mesh bottleMesh = bottle.ToMesh(baseName + BottleSuffix, hasOpaque ? 2 : 1);

        EnsureFolder();
        bottleMesh = OpenableClosetBuilder.SaveOrReplaceMesh(bottleMesh, $"{OutputFolder}/{bottleMesh.name}.asset");

        Undo.RegisterCompleteObjectUndo(new Object[] { mf, mr }, "Şişeyi Sıvılı Yap");
        mf.sharedMesh = bottleMesh;
        mr.sharedMaterials = hasOpaque ? new[] { opaque, glass } : new[] { glass };
        mr.shadowCastingMode = ShadowCastingMode.Off;   // cam katı gölge düşürmesin
        var mc = go.GetComponent<MeshCollider>();
        if (mc != null) { Undo.RecordObject(mc, "Şişeyi Sıvılı Yap"); mc.sharedMesh = bottleMesh; }
        EditorUtility.SetDirty(go);

        // Sıvı zaten kuruluysa (yeniden çalıştırma) dokunma: doluluk ve ayarlar elle değiştirilmiş olabilir
        if (!hasLiquid || go.GetComponentInChildren<SloshingLiquid>(true) != null) return true;

        Bounds lb = default; bool hasB = false;
        for (int t = 0; t < triCount; t++)
        {
            if (!isLiquid[t]) continue;
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = v[tri[t * 3 + k]];
                if (!hasB) { lb = new Bounds(p, Vector3.zero); hasB = true; } else lb.Encapsulate(p);
            }
        }
        Vector3 center = lb.center;

        // Sıvı: parçanın içe küçültülmüş kopyası + açık kenarların kapağı
        var liquid = new FlatMesh();
        var edges = new Dictionary<(Vector3Int, Vector3Int), (Vector3, Vector3)>();
        System.Func<Vector3, Vector3> inner = p => center + (p - center) * Shrink;
        for (int t = 0; t < triCount; t++)
        {
            if (!isLiquid[t]) continue;
            Vector3 a = v[tri[t * 3]], b = v[tri[t * 3 + 1]], c = v[tri[t * 3 + 2]];
            liquid.Add(0, inner(a), inner(b), inner(c), Vector2.zero);
            AddEdge(edges, a, b); AddEdge(edges, b, c); AddEdge(edges, c, a);
        }
        var open = edges.Values.ToList();
        if (open.Count > 0)
        {
            Vector3 hub = Vector3.zero;
            foreach (var e in open) hub += e.Item1 + e.Item2;
            hub /= open.Count * 2;
            foreach (var e in open)
            {
                Vector3 a = inner(e.Item1), b = inner(e.Item2), h = inner(hub);
                Vector3 n = Vector3.Cross(b - a, h - a);
                if (Vector3.Dot(n, hub - center) < 0) (a, b) = (b, a);
                liquid.Add(0, a, b, h, Vector2.zero);
            }
        }
        Mesh liquidMesh = liquid.ToMesh(baseName + "_Sivi", 1);
        liquidMesh = OpenableClosetBuilder.SaveOrReplaceMesh(liquidMesh, $"{OutputFolder}/{liquidMesh.name}.asset");

        var child = new GameObject("Sivi") { layer = go.layer };
        Undo.RegisterCreatedObjectUndo(child, "Şişeyi Sıvılı Yap");
        child.transform.SetParent(go.transform, false);
        child.AddComponent<MeshFilter>().sharedMesh = liquidMesh;
        var cr = child.AddComponent<MeshRenderer>();
        cr.sharedMaterial = GetLiquidMaterial(liquidColor);
        cr.shadowCastingMode = ShadowCastingMode.Off;
        cr.receiveShadows = false;
        var slosh = child.AddComponent<SloshingLiquid>();
        float bottom = center.y + (lb.min.y - center.y) * Shrink;
        float top = center.y + (lb.max.y - center.y) * Shrink;
        slosh.surfaceCenter = new Vector3(center.x, Mathf.Lerp(bottom, top, DefaultFill), center.z);

        Selection.activeGameObject = child;
        return true;
    }

    static bool Same(Color32 a, Color32 b) =>
        Mathf.Abs(a.r - b.r) <= 6 && Mathf.Abs(a.g - b.g) <= 6 && Mathf.Abs(a.b - b.b) <= 6;

    static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 10000f);

    // Kenar iki kez görülürse (iki üçgen paylaşıyorsa) içtedir ve silinir; kalanlar açık kenar
    static void AddEdge(Dictionary<(Vector3Int, Vector3Int), (Vector3, Vector3)> edges, Vector3 a, Vector3 b)
    {
        var ka = Key(a); var kb = Key(b);
        if (edges.Remove((kb, ka)) || edges.Remove((ka, kb))) return;
        edges[(ka, kb)] = (a, b);
    }

    static Texture2D ReadTexture(Texture tex)
    {
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var r = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
        r.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        r.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return r;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Models", "Sivi");
    }

    static Material GetGlassMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath);
        bool create = m == null;
        if (create) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "SiseCam" };
        m.SetFloat("_Surface", 1f);   // Transparent
        m.SetFloat("_Blend", 0f);     // Alpha
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", (float)CullMode.Off);   // boş şişenin içi (arka duvarı) da görünsün
        m.SetFloat("_CastShadows", 0f);
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        if (create)
        {
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 0.22f));
            AssetDatabase.CreateAsset(m, GlassMaterialPath);
        }
        else EditorUtility.SetDirty(m);
        return m;
    }

    static Material GetLiquidMaterial(Color32 c)
    {
        string path = $"Assets/Materials/Sivi_{ColorUtility.ToHtmlStringRGB(c)}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var shader = Shader.Find("HospitalEscape/Sivi");
        m = new Material(shader) { name = "Sivi_" + ColorUtility.ToHtmlStringRGB(c) };
        Color col = c;
        m.SetColor("_Color", col);
        Color.RGBToHSV(col, out float h, out float s, out float val);
        m.SetColor("_SurfaceColor", Color.HSVToRGB(h, s * 0.75f, Mathf.Min(1f, val * 1.15f)));
        m.SetColor("_RimColor", Color.HSVToRGB(h, s * 0.4f, 1f));
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    class FlatMesh
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int>[] subs = { new List<int>(), new List<int>() };

        public void Add(int sub, Vector3 a, Vector3 b, Vector3 c, Vector2 uv)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(uv); uvs.Add(uv); uvs.Add(uv);
            subs[sub].Add(i); subs[sub].Add(i + 1); subs[sub].Add(i + 2);
        }

        public Mesh ToMesh(string name, int subCount)
        {
            var m = new Mesh { name = name };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }
    }
}
