using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tek parça (içi dolu) dolap modelini kapakları açılabilen hale getirir (menü: Hospital Escape > Model).
///
/// Paketteki dolaplarda kapaklar, gövdenin ön yüzünün birkaç mm önüne yapıştırılmış düz paneller olarak modellenmiş.
/// Araç modeli okuyup:
/// - Bu panelleri (ve üstlerindeki kulpları) ayrı kapak mesh'lerine ayırır, kalınlık verir, pivotu menteşeye koyar,
/// - Gövdenin dolu ön yüzünü kaldırıp yerine çerçeve + iç duvarlar (+ istenirse raf) ekler,
/// - Nesnenin ölçeğini mesh'lere işler ve dolabı ölçeksiz bir ebeveynin altına koyar (eşit olmayan ölçekli bir
///   duvarın altında dönen kapaklar çarpılırdı); duvarda HideableWall varsa dolabı onun Bağlı Nesneler'ine ekler.
/// Orijinal nesne silinmez, sadece kapatılır. Üretilen mesh'ler Assets/Models/Acilir altına kaydedilir.
/// Model yerel +Z yönüne (önüne) bakmalıdır; dokular palet (düz renk) UV'li olmalıdır.
/// </summary>
public static class OpenableClosetBuilder
{
    private const string Menu = "Hospital Escape/Model/";
    internal const string OutputFolder = "Assets/Models/Acilir";

    private const float WallThickness = 0.02f;  // iç duvar kalınlığı (model birimi)
    private const float DoorThickness = 0.02f;
    private const float ShelfThickness = 0.02f;
    private const float PanelMaxGap = 0.02f;    // kapak paneli, ön yüzün en fazla bu kadar önünde olabilir

    [MenuItem(Menu + "Seçili Dolabı Kapaklı Yap (1 Raflı)")]
    private static void BuildWithShelf() => BuildSelected(1);

    [MenuItem(Menu + "Seçili Dolabı Kapaklı Yap (Rafsız)")]
    private static void BuildWithoutShelf() => BuildSelected(0);

    [MenuItem(Menu + "Seçili Dolabı Kapaklı Yap (1 Raflı)", true)]
    [MenuItem(Menu + "Seçili Dolabı Kapaklı Yap (Rafsız)", true)]
    private static bool Validate()
    {
        GameObject go = Selection.activeGameObject;
        return go != null && go.GetComponent<MeshFilter>() != null && go.scene.IsValid();
    }

    internal struct Tri
    {
        public int a, b, c;
        public Vector3 normal;
        public float depth;
        public Bounds bounds;
    }

    private class Panel
    {
        public readonly List<int> tris = new List<int>();
        public Bounds rect;
        public float depth;
        public Vector2 uv;
        public readonly List<int> extraTris = new List<int>(); // kulp vb.
    }

    private static void BuildSelected(int shelves)
    {
        GameObject go = Selection.activeGameObject;
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        Mesh src = mf.sharedMesh;
        if (src == null || mr == null)
        {
            Fail("Seçili nesnede mesh veya MeshRenderer yok.");
            return;
        }
        if (src.subMeshCount > 1)
        {
            Fail("Birden fazla alt mesh'i (materyali) olan modeller desteklenmiyor.");
            return;
        }

        if (!TryReadMesh(src, out Vector3[] v, out Vector2[] uv, out int[] t))
        {
            Fail(MeshNotReadableMessage);
            return;
        }
        if (uv.Length != v.Length)
        {
            Fail("Modelin UV'si yok.");
            return;
        }

        // ---- Üçgenleri analiz et
        var tris = new List<Tri>();
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            var bounds = new Bounds(a, Vector3.zero);
            bounds.Encapsulate(b);
            bounds.Encapsulate(c);
            tris.Add(new Tri { a = t[i], b = t[i + 1], c = t[i + 2], normal = n, depth = Vector3.Dot(a, n), bounds = bounds });
        }

        Vector3 size = src.bounds.size;

        // Öne (+Z) bakan yüzleri derinliğe göre grupla; büyük olanlar gövde ön yüzü ve kapak panelleridir
        var frontGroups = new Dictionary<int, List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            if (tris[i].normal.z < 0.9f) continue;
            int key = Mathf.RoundToInt(tris[i].depth * 1000f);
            if (!frontGroups.TryGetValue(key, out var list)) frontGroups[key] = list = new List<int>();
            list.Add(i);
        }

        var large = new List<int>();
        foreach (var kv in frontGroups)
        {
            Bounds gb = GroupBounds(tris, kv.Value);
            if (gb.size.y > size.y * 0.5f && gb.size.x > size.x * 0.3f) large.Add(kv.Key);
        }
        large.Sort();
        if (large.Count < 2)
        {
            Fail("Kapak paneli bulunamadı. Araç, gövdenin ön yüzünün hemen önünde duran büyük panelleri arar; " +
                 "model yerel +Z yönüne bakmalı.");
            return;
        }

        int bodyKey = large[0];
        float bodyDepth = bodyKey / 1000f;
        var bodyFront = new HashSet<int>(frontGroups[bodyKey]);
        Bounds frontRect = GroupBounds(tris, frontGroups[bodyKey]);
        Vector2 frontUv = AverageUv(tris, frontGroups[bodyKey], uv);

        var panelTris = new HashSet<int>();
        foreach (int key in large)
        {
            if (key == bodyKey || key / 1000f > bodyDepth + PanelMaxGap) continue;
            foreach (int i in frontGroups[key]) panelTris.Add(i);
        }
        if (panelTris.Count == 0)
        {
            Fail("Ön yüzün önünde kapak paneli bulunamadı.");
            return;
        }

        // ---- Panelleri ortak köşe noktalarına göre ayrı kapaklara böl (sol / sağ ...)
        List<Panel> panels = ClusterPanels(tris, panelTris, uv);

        // Kulp gibi küçük parçalar: ön yüzün hemen önünde, bir panelin alanı içinde kalan üçgenler
        var used = new HashSet<int>(panelTris);
        used.UnionWith(bodyFront);
        for (int i = 0; i < tris.Count; i++)
        {
            if (used.Contains(i)) continue;
            Bounds b = tris[i].bounds;
            if (b.min.z < bodyDepth - 0.005f || b.max.z > bodyDepth + 0.06f) continue;
            foreach (Panel p in panels)
            {
                if (b.center.x < p.rect.min.x || b.center.x > p.rect.max.x || b.center.y < p.rect.min.y || b.center.y > p.rect.max.y) continue;
                p.extraTris.Add(i);
                used.Add(i);
                break;
            }
        }

        // Kapak açıklığı: tüm panellerin kapladığı alan
        Bounds opening = panels[0].rect;
        foreach (Panel p in panels) opening.Encapsulate(p.rect);
        float innerBack = src.bounds.min.z + WallThickness;

        // ---- Ölçek: mesh'lere işlenecek (kapaklar ölçeksiz bir ebeveynin altında dönecek)
        Vector3 scale = go.transform.lossyScale;
        if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f)
        {
            Fail("Negatif ölçekli nesneler desteklenmiyor.");
            return;
        }

        // ---- Gövde
        var body = new MeshBuilder(scale);
        for (int i = 0; i < tris.Count; i++)
        {
            if (used.Contains(i)) continue;
            body.CopyTri(tris[i], v, uv, Vector3.zero);
        }

        // Ön çerçeve (dolu ön yüzün açıklık dışında kalan kısmı)
        float fz = bodyDepth;
        AddRect(body, frontRect.min.x, opening.min.x, frontRect.min.y, frontRect.max.y, fz, frontUv);  // sol
        AddRect(body, opening.max.x, frontRect.max.x, frontRect.min.y, frontRect.max.y, fz, frontUv);  // sağ
        AddRect(body, opening.min.x, opening.max.x, frontRect.min.y, opening.min.y, fz, frontUv);      // alt
        AddRect(body, opening.min.x, opening.max.x, opening.max.y, frontRect.max.y, fz, frontUv);      // üst

        // İç boşluk: içe bakan 5 yüz
        float x0 = opening.min.x, x1 = opening.max.x, y0 = opening.min.y, y1 = opening.max.y, z0 = innerBack, z1 = fz;
        body.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.forward, frontUv); // arka
        body.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.right, frontUv);   // sol duvar
        body.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.left, frontUv);    // sağ duvar
        body.Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.up, frontUv);      // taban
        body.Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.down, frontUv);    // tavan

        // Raflar (kapağın arkasında kalsın diye öne doğru biraz geride)
        float shelfFront = fz - DoorThickness - 0.01f;
        for (int s = 1; s <= shelves; s++)
        {
            float ym = Mathf.Lerp(y0, y1, s / (float)(shelves + 1));
            float ya = ym - ShelfThickness * 0.5f, yb = ym + ShelfThickness * 0.5f;
            body.Quad(new Vector3(x0, yb, z0), new Vector3(x0, yb, shelfFront), new Vector3(x1, yb, shelfFront), new Vector3(x1, yb, z0), Vector3.up, frontUv);
            body.Quad(new Vector3(x0, ya, z0), new Vector3(x1, ya, z0), new Vector3(x1, ya, shelfFront), new Vector3(x0, ya, shelfFront), Vector3.down, frontUv);
            body.Quad(new Vector3(x0, ya, shelfFront), new Vector3(x1, ya, shelfFront), new Vector3(x1, yb, shelfFront), new Vector3(x0, yb, shelfFront), Vector3.forward, frontUv);
        }

        // ---- Sahneye kur
        Undo.SetCurrentGroupName("Dolabı Kapaklı Yap");
        int undoGroup = Undo.GetCurrentGroup();
        EnsureFolder();

        // Ebeveyn: eşit ölçekli ilk ata (eşit olmayan ölçek altında dönen çocuklar çarpılır)
        Transform parent = go.transform.parent;
        while (parent != null && !IsUniform(parent.lossyScale)) parent = parent.parent;

        var root = new GameObject(go.name + "_Acilir") { layer = go.layer };
        Undo.RegisterCreatedObjectUndo(root, "Açılır dolap");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(go.transform.position, go.transform.rotation);
        float parentScale = parent != null ? parent.lossyScale.x : 1f;
        root.transform.localScale = Vector3.one / parentScale;

        Mesh bodyMesh = SaveMesh(body.ToMesh(go.name + "_Govde"));
        root.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
        CopyRenderer(mr, root.AddComponent<MeshRenderer>());
        root.AddComponent<MeshCollider>().sharedMesh = bodyMesh;

        int doorIndex = 0;
        foreach (Panel p in panels.ToArray())
        {
            // Menteşe: kulbun karşı kenarı; kulp yoksa dolabın dış kenarına yakın olan kenar
            bool hingeAtMin;
            if (p.extraTris.Count > 0)
            {
                Bounds hb = tris[p.extraTris[0]].bounds;
                foreach (int i in p.extraTris) hb.Encapsulate(tris[i].bounds);
                hingeAtMin = hb.center.x > p.rect.center.x;
            }
            else
            {
                hingeAtMin = Mathf.Abs(p.rect.min.x - src.bounds.center.x) > Mathf.Abs(p.rect.max.x - src.bounds.center.x);
            }

            var pivot = new Vector3(hingeAtMin ? p.rect.min.x : p.rect.max.x, p.rect.center.y, p.depth);
            var door = new MeshBuilder(scale);
            foreach (int i in p.tris) door.CopyTri(tris[i], v, uv, pivot);
            foreach (int i in p.extraTris) door.CopyTri(tris[i], v, uv, pivot);

            // Kalınlık: arka yüz + 4 kenar
            float dx0 = p.rect.min.x - pivot.x, dx1 = p.rect.max.x - pivot.x;
            float dy0 = p.rect.min.y - pivot.y, dy1 = p.rect.max.y - pivot.y;
            float dz1 = 0f, dz0 = -DoorThickness;
            door.Quad(new Vector3(dx0, dy0, dz0), new Vector3(dx1, dy0, dz0), new Vector3(dx1, dy1, dz0), new Vector3(dx0, dy1, dz0), Vector3.back, p.uv);
            door.Quad(new Vector3(dx0, dy0, dz0), new Vector3(dx0, dy1, dz0), new Vector3(dx0, dy1, dz1), new Vector3(dx0, dy0, dz1), Vector3.left, p.uv);
            door.Quad(new Vector3(dx1, dy0, dz0), new Vector3(dx1, dy0, dz1), new Vector3(dx1, dy1, dz1), new Vector3(dx1, dy1, dz0), Vector3.right, p.uv);
            door.Quad(new Vector3(dx0, dy1, dz0), new Vector3(dx1, dy1, dz0), new Vector3(dx1, dy1, dz1), new Vector3(dx0, dy1, dz1), Vector3.up, p.uv);
            door.Quad(new Vector3(dx0, dy0, dz0), new Vector3(dx0, dy0, dz1), new Vector3(dx1, dy0, dz1), new Vector3(dx1, dy0, dz0), Vector3.down, p.uv);

            string side = panels.Count == 1 ? "Kapak" : (hingeAtMin ? "Kapak_Sol" : "Kapak_Sag");
            if (panels.Count > 2) side = "Kapak_" + (++doorIndex);

            var doorGo = new GameObject(side) { layer = go.layer };
            Undo.RegisterCreatedObjectUndo(doorGo, side);
            doorGo.transform.SetParent(root.transform, false);
            doorGo.transform.localPosition = Vector3.Scale(pivot, scale);

            Mesh doorMesh = SaveMesh(door.ToMesh(go.name + "_" + side));
            doorGo.AddComponent<MeshFilter>().sharedMesh = doorMesh;
            CopyRenderer(mr, doorGo.AddComponent<MeshRenderer>());
            doorGo.AddComponent<BoxCollider>(); // mesh'e otomatik oturur

            var openable = doorGo.AddComponent<OpenableDoor>();
            // Menteşe sol kenardaysa kapak +X yönünde uzanır; dışarı (+Z) açılması için eksi yönde döner
            openable.openAngle = hingeAtMin ? -100f : 100f;
        }

        // Duvarla birlikte gizlensin
        var wall = go.GetComponentInParent<HideableWall>();
        if (wall != null)
        {
            Undo.RecordObject(wall, "HideableWall");
            wall.attachedObjects.Add(root);
            EditorUtility.SetDirty(wall);
        }

        Undo.RecordObject(go, "Orijinali kapat");
        go.SetActive(false);

        // Başka yerlere de sürüklenebilsin diye prefab olarak kaydet (mesh dosyaları tek başına materyalsiz/pembe görünür)
        string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{OutputFolder}/{root.name}.prefab");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.UserAction);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[Model] '{root.name}' oluşturuldu: {panels.Count} kapak, {shelves} raf, prefab: {prefabPath}. Orijinal '{go.name}' kapatıldı (silmek size kalmış). " +
                  (wall != null ? $"'{wall.name}' duvarının Bağlı Nesneler listesine eklendi." : ""), root);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static List<Panel> ClusterPanels(List<Tri> tris, HashSet<int> panelTris, Vector2[] uv)
    {
        // Ortak köşe indeksi olan üçgenler aynı panel (union-find)
        var parent = new Dictionary<int, int>();
        int Find(int x)
        {
            while (parent[x] != x) x = parent[x] = parent[parent[x]];
            return x;
        }
        void Union(int x, int y) => parent[Find(x)] = Find(y);

        foreach (int i in panelTris)
        {
            foreach (int vi in new[] { tris[i].a, tris[i].b, tris[i].c })
                if (!parent.ContainsKey(vi)) parent[vi] = vi;
            Union(tris[i].a, tris[i].b);
            Union(tris[i].a, tris[i].c);
        }

        var byRoot = new Dictionary<int, Panel>();
        foreach (int i in panelTris)
        {
            int r = Find(tris[i].a);
            if (!byRoot.TryGetValue(r, out Panel p))
            {
                byRoot[r] = p = new Panel { rect = tris[i].bounds, depth = tris[i].depth, uv = uv[tris[i].a] };
            }
            p.tris.Add(i);
            p.rect.Encapsulate(tris[i].bounds);
        }

        var panels = new List<Panel>(byRoot.Values);
        panels.Sort((a, b) => a.rect.center.x.CompareTo(b.rect.center.x));
        return panels;
    }

    private static Bounds GroupBounds(List<Tri> tris, List<int> group)
    {
        Bounds b = tris[group[0]].bounds;
        foreach (int i in group) b.Encapsulate(tris[i].bounds);
        return b;
    }

    private static Vector2 AverageUv(List<Tri> tris, List<int> group, Vector2[] uv)
    {
        Vector2 sum = Vector2.zero;
        foreach (int i in group) sum += uv[tris[i].a] + uv[tris[i].b] + uv[tris[i].c];
        return sum / (group.Count * 3);
    }

    // Öne bakan (+Z) düz dikdörtgen; boş alanlar atlanır
    private static void AddRect(MeshBuilder mb, float xa, float xb, float ya, float yb, float z, Vector2 uv)
    {
        if (xb - xa < 1e-4f || yb - ya < 1e-4f) return;
        mb.Quad(new Vector3(xa, ya, z), new Vector3(xa, yb, z), new Vector3(xb, yb, z), new Vector3(xb, ya, z), Vector3.forward, uv);
    }

    internal const string MeshNotReadableMessage =
        "Mesh verisi şu an okunamadı (modelin Import ayarlarında Read/Write kapalı ve editör veriyi henüz yüklemedi; " +
        "genelde script derlendikten hemen sonra olur). Birkaç saniye sonra tekrar deneyin; olmazsa modelin Read/Write'ını açın.";

    // Editör, Read/Write kapalı mesh'lerin verisini çoğu zaman okumaya izin verir ama her zaman değil
    internal static bool TryReadMesh(Mesh mesh, out Vector3[] vertices, out Vector2[] uvs, out int[] triangles)
    {
        try
        {
            ReadMesh(mesh, out vertices, out uvs, out triangles);
            return true;
        }
        catch (System.InvalidOperationException)
        {
            vertices = null;
            uvs = null;
            triangles = null;
            return false;
        }
    }

    private static void ReadMesh(Mesh mesh, out Vector3[] vertices, out Vector2[] uvs, out int[] triangles)
    {
        using (Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh))
        {
            Mesh.MeshData data = dataArray[0];
            using (var v = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp))
            {
                data.GetVertices(v);
                vertices = v.ToArray();
            }

            uvs = new Vector2[0];
            if (data.HasVertexAttribute(VertexAttribute.TexCoord0))
            {
                using (var uv = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp))
                {
                    data.GetUVs(0, uv);
                    uvs = uv.ToArray();
                }
            }

            var all = new List<int>();
            for (int s = 0; s < data.subMeshCount; s++)
            {
                using (var idx = new NativeArray<int>(data.GetSubMesh(s).indexCount, Allocator.Temp))
                {
                    data.GetIndices(idx, s);
                    all.AddRange(idx);
                }
            }
            triangles = all.ToArray();
        }
    }

    // Orijinal (yumuşatılmış) köşe normalleri; mesh'te normal yoksa boş dizi döner
    internal static bool TryReadNormals(Mesh mesh, out Vector3[] normals)
    {
        try
        {
            using (Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh))
            {
                Mesh.MeshData data = dataArray[0];
                normals = new Vector3[0];
                if (!data.HasVertexAttribute(VertexAttribute.Normal)) return true;
                using (var n = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp))
                {
                    data.GetNormals(n);
                    normals = n.ToArray();
                }
                return true;
            }
        }
        catch (System.InvalidOperationException)
        {
            normals = null;
            return false;
        }
    }

    internal static bool IsUniform(Vector3 s)
    {
        return Mathf.Abs(s.x - s.y) < 1e-4f && Mathf.Abs(s.y - s.z) < 1e-4f;
    }

    internal static void CopyRenderer(MeshRenderer from, MeshRenderer to)
    {
        to.sharedMaterials = from.sharedMaterials;
        to.shadowCastingMode = from.shadowCastingMode;
        to.receiveShadows = from.receiveShadows;
        to.lightProbeUsage = from.lightProbeUsage;
    }

    internal static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Models", "Acilir");
    }

    internal static Mesh SaveMesh(Mesh mesh)
    {
        string path = AssetDatabase.GenerateUniqueAssetPath($"{OutputFolder}/{mesh.name}.asset");
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    /// <summary>
    /// Mesh'i verilen yola kaydeder; orada zaten bir mesh varsa verisini onun üzerine yazar (GUID ve sahnelerdeki
    /// bağlantılar korunur) ve onu döndürür. EditorUtility.CopySerialized kullanılmaz: CPU verisini günceller ama
    /// sahnede çizilen GPU kopyası eski kalır.
    /// </summary>
    internal static Mesh SaveOrReplaceMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        existing.Clear();
        existing.indexFormat = mesh.indexFormat;
        existing.SetVertices(mesh.vertices);
        existing.SetNormals(mesh.normals);
        existing.SetTangents(mesh.tangents);
        existing.SetUVs(0, mesh.uv);
        existing.subMeshCount = mesh.subMeshCount;
        for (int i = 0; i < mesh.subMeshCount; i++) existing.SetTriangles(mesh.GetTriangles(i), i);
        existing.RecalculateBounds();
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssetIfDirty(existing);
        return existing;
    }

    private static void Fail(string message)
    {
        EditorUtility.DisplayDialog("Dolabı Kapaklı Yap", message, "Tamam");
    }

    // Düz gölgeli (köşe paylaşmayan) mesh kurar; konumlar ve normaller verilen ölçekle mesh'e işlenir
    internal class MeshBuilder
    {
        private readonly Vector3 scale;
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> indices = new List<int>();

        public MeshBuilder(Vector3 scale)
        {
            this.scale = scale;
        }

        public void CopyTri(Tri tri, Vector3[] v, Vector2[] uv, Vector3 offset)
        {
            AddVertex(v[tri.a] - offset, tri.normal, uv[tri.a]);
            AddVertex(v[tri.b] - offset, tri.normal, uv[tri.b]);
            AddVertex(v[tri.c] - offset, tri.normal, uv[tri.c]);
            int n = positions.Count;
            indices.Add(n - 3);
            indices.Add(n - 2);
            indices.Add(n - 1);
        }

        // Orijinal köşe normalleriyle kopyalar (eğri yüzeyler düz gölgeli/köşeli görünmesin); normals null ise düz gölgeli
        public void CopyTri(Tri tri, Vector3[] v, Vector3[] normals, Vector2[] uv, Vector3 offset)
        {
            if (normals == null)
            {
                CopyTri(tri, v, uv, offset);
                return;
            }
            AddVertex(v[tri.a] - offset, normals[tri.a], uv[tri.a]);
            AddVertex(v[tri.b] - offset, normals[tri.b], uv[tri.b]);
            AddVertex(v[tri.c] - offset, normals[tri.c], uv[tri.c]);
            int n = positions.Count;
            indices.Add(n - 3);
            indices.Add(n - 2);
            indices.Add(n - 1);
        }

        // a-b-c-d dörtgeni; sarım yönü, verilen normale göre otomatik düzeltilir
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uv)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
            {
                (b, d) = (d, b);
            }
            int start = positions.Count;
            AddVertex(a, normal, uv);
            AddVertex(b, normal, uv);
            AddVertex(c, normal, uv);
            AddVertex(d, normal, uv);
            indices.Add(start);
            indices.Add(start + 1);
            indices.Add(start + 2);
            indices.Add(start);
            indices.Add(start + 2);
            indices.Add(start + 3);
        }

        // Köşe başına UV'li dörtgen (dokulu yüzler için); sarım yönü, verilen normale göre otomatik düzeltilir
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
            {
                (b, d) = (d, b);
                (uvB, uvD) = (uvD, uvB);
            }
            int start = positions.Count;
            AddVertex(a, normal, uvA);
            AddVertex(b, normal, uvB);
            AddVertex(c, normal, uvC);
            AddVertex(d, normal, uvD);
            indices.Add(start);
            indices.Add(start + 1);
            indices.Add(start + 2);
            indices.Add(start);
            indices.Add(start + 2);
            indices.Add(start + 3);
        }

        private void AddVertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            positions.Add(Vector3.Scale(p, scale));
            normals.Add(new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z).normalized);
            uvs.Add(uv);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (positions.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
