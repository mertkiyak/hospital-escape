using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MeshBuilder = OpenableClosetBuilder.MeshBuilder;
using Tri = OpenableClosetBuilder.Tri;

/// <summary>
/// Hospital Escape > Model > Seçili Sandığı Kapaklı Yap: kapağı ayrı parça olarak modellenmiş tek mesh'li kutu/sandığı
/// (ithappy prop_053 gibi) kapağı kalkan hale getirir.
/// - Mesh, köşe konumlarını paylaşan üçgenlere göre parçalara ayrılır; en üstteki parça (ve onun hizasından başlayan
///   küçük parçalar) kapaktır, gerisi gövdedir.
/// - Gövdenin üstü açılır, içine duvar kalınlığı, iç duvarlar ve taban eklenir. İçine konan eşyaları gövdeye bağlayın.
/// - Kapağın açık altı kapatılır, pivotu arka alt kenarına (menteşe) konur, OpenableDoor eklenir (yerel X ekseninde kalkar).
///   Sandık bir FocusZone'un içindeyse kapak sadece o odak görünüşünde tıklanır (masadaki diğer eşyalar gibi).
/// Nesne yerinde değiştirilir (adı, konumu, ölçeği korunur). Mesh'ler Assets/Models/Acilir/ altına yazılır (varsa üzerine);
/// aynı modelden olan diğer kopyalar da aynı mesh'leri kullanır. Model yerel +Z'ye (önüne) bakmalıdır.
/// </summary>
public static class OpenableChestBuilder
{
    private const string Menu = "Hospital Escape/Model/";
    private const float WallRatio = 0.08f;  // duvar kalınlığı / gövdenin kısa kenarı
    private const float OpenAngle = -105f;  // X ekseninde eksi = kapağın önü yukarı kalkar
    private const float WeldPrecision = 10000f; // köşe konumu eşleme hassasiyeti (0.1 mm)

    private struct Parts
    {
        public Mesh body;
        public Mesh lid;
        public Vector3 hinge; // menteşe, nesnenin yerel uzayında
    }

    [MenuItem(Menu + "Seçili Sandığı Kapaklı Yap")]
    private static void BuildSelected()
    {
        Undo.SetCurrentGroupName("Sandığı Kapaklı Yap");
        int undoGroup = Undo.GetCurrentGroup();

        var built = new Dictionary<Mesh, Parts>();
        int done = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            var mf = go.GetComponent<MeshFilter>();
            var mr = go.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) continue;
            if (go.GetComponentInChildren<OpenableDoor>(true) != null) continue; // zaten yapılmış

            Mesh src = mf.sharedMesh;
            if (!built.TryGetValue(src, out Parts parts))
            {
                if (!TryBuild(src, out parts, out string error))
                {
                    Fail($"{go.name}: {error}");
                    continue;
                }
                built[src] = parts;
            }
            Apply(go, mf, mr, parts);
            done++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (done == 0 && built.Count == 0)
            Fail("Seçili nesneler arasında dönüştürülecek sandık yok (MeshFilter'lı, henüz kapağı olmayan bir nesne seçin).");
    }

    [MenuItem(Menu + "Seçili Sandığı Kapaklı Yap", true)]
    private static bool Validate() => Selection.gameObjects.Length > 0;

    private static bool TryBuild(Mesh src, out Parts parts, out string error)
    {
        parts = default;
        error = null;
        if (src.subMeshCount > 1)
        {
            error = "Birden fazla alt mesh'i (materyali) olan modeller desteklenmiyor.";
            return false;
        }
        if (!OpenableClosetBuilder.TryReadMesh(src, out Vector3[] v, out Vector2[] uv, out int[] t)
            || !OpenableClosetBuilder.TryReadNormals(src, out Vector3[] normals))
        {
            error = OpenableClosetBuilder.MeshNotReadableMessage;
            return false;
        }
        if (uv.Length != v.Length)
        {
            error = "Modelin UV'si yok.";
            return false;
        }
        if (normals.Length != v.Length) normals = null;

        var tris = new List<Tri>();
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            var bounds = new Bounds(a, Vector3.zero);
            bounds.Encapsulate(b);
            bounds.Encapsulate(c);
            tris.Add(new Tri { a = t[i], b = t[i + 1], c = t[i + 2], normal = Vector3.Cross(b - a, c - a).normalized, bounds = bounds });
        }

        // ---- Parçalar: aynı konumda köşesi olan üçgenler aynı parça (union-find)
        var root = new int[tris.Count];
        for (int i = 0; i < root.Length; i++) root[i] = i;
        var firstAt = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < tris.Count; i++)
        {
            foreach (int vi in new[] { tris[i].a, tris[i].b, tris[i].c })
            {
                Vector3Int key = Vector3Int.RoundToInt(v[vi] * WeldPrecision);
                if (firstAt.TryGetValue(key, out int other)) Union(root, i, other);
                else firstAt[key] = i;
            }
        }
        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            int r = Find(root, i);
            if (!groups.TryGetValue(r, out var list)) groups[r] = list = new List<int>();
            list.Add(i);
        }
        if (groups.Count < 2)
        {
            error = "Model tek parça; gövdeden ayrı modellenmiş bir kapak bulunamadı.";
            return false;
        }

        // ---- Kapak: en üste uzanan parça + onun alt hizasından yukarıda başlayan parçalar (kilit, süs...)
        var groupBounds = new Dictionary<int, Bounds>();
        int top = -1;
        foreach (var kv in groups)
        {
            groupBounds[kv.Key] = TrisBounds(tris, kv.Value);
            if (top < 0 || groupBounds[kv.Key].max.y > groupBounds[top].max.y) top = kv.Key;
        }
        float lidBottom = groupBounds[top].min.y;
        var lidTris = new List<int>();
        var bodyTris = new List<int>();
        foreach (var kv in groups)
        {
            if (groupBounds[kv.Key].min.y >= lidBottom - 1e-4f) lidTris.AddRange(kv.Value);
            else bodyTris.AddRange(kv.Value);
        }
        if (bodyTris.Count == 0)
        {
            error = "Kapağın altında gövde parçası bulunamadı.";
            return false;
        }
        Bounds lid = TrisBounds(tris, lidTris);
        Bounds body = TrisBounds(tris, bodyTris);
        Vector2 bodyUv = AverageUv(tris, bodyTris, uv);
        Vector2 lidUv = AverageUv(tris, lidTris, uv);

        // ---- Gövde: varsa dolu üst yüzü atılır, içi oyulur
        float wall = Mathf.Min(body.size.x, body.size.z) * WallRatio;
        float x0 = body.min.x, x1 = body.max.x, z0 = body.min.z, z1 = body.max.z;
        float ix0 = x0 + wall, ix1 = x1 - wall, iz0 = z0 + wall, iz1 = z1 - wall, yFloor = body.min.y + wall;

        // Gövde kapağın eteğine giriyorsa (prop_053: 5 mm) kapağın alt hizasında bitsin; yoksa ağzın ön kenarı
        // kapağın eğimli ön yüzüyle çakışıp kapalı kapağın önünde ince bir çizgi olarak görünür
        float yTop = Mathf.Min(body.max.y, lidBottom);
        var bodyV = (Vector3[])v.Clone();
        foreach (int i in bodyTris)
            foreach (int vi in new[] { tris[i].a, tris[i].b, tris[i].c })
                bodyV[vi].y = Mathf.Min(bodyV[vi].y, yTop);

        var bodyMb = new MeshBuilder(Vector3.one);
        foreach (int i in bodyTris)
        {
            if (tris[i].normal.y > 0.9f && tris[i].bounds.min.y > body.max.y - 1e-3f) continue;
            bodyMb.CopyTri(tris[i], bodyV, normals, uv, Vector3.zero);
        }
        // Üst kenar (ağız)
        bodyMb.Quad(new Vector3(x0, yTop, z0), new Vector3(x1, yTop, z0), new Vector3(x1, yTop, iz0), new Vector3(x0, yTop, iz0), Vector3.up, bodyUv);
        bodyMb.Quad(new Vector3(x0, yTop, iz1), new Vector3(x1, yTop, iz1), new Vector3(x1, yTop, z1), new Vector3(x0, yTop, z1), Vector3.up, bodyUv);
        bodyMb.Quad(new Vector3(x0, yTop, iz0), new Vector3(ix0, yTop, iz0), new Vector3(ix0, yTop, iz1), new Vector3(x0, yTop, iz1), Vector3.up, bodyUv);
        bodyMb.Quad(new Vector3(ix1, yTop, iz0), new Vector3(x1, yTop, iz0), new Vector3(x1, yTop, iz1), new Vector3(ix1, yTop, iz1), Vector3.up, bodyUv);
        // İçe bakan duvarlar + taban
        bodyMb.Quad(new Vector3(ix0, yFloor, iz0), new Vector3(ix1, yFloor, iz0), new Vector3(ix1, yTop, iz0), new Vector3(ix0, yTop, iz0), Vector3.forward, bodyUv); // arka
        bodyMb.Quad(new Vector3(ix0, yFloor, iz1), new Vector3(ix1, yFloor, iz1), new Vector3(ix1, yTop, iz1), new Vector3(ix0, yTop, iz1), Vector3.back, bodyUv);    // ön
        bodyMb.Quad(new Vector3(ix0, yFloor, iz0), new Vector3(ix0, yFloor, iz1), new Vector3(ix0, yTop, iz1), new Vector3(ix0, yTop, iz0), Vector3.right, bodyUv);   // sol
        bodyMb.Quad(new Vector3(ix1, yFloor, iz0), new Vector3(ix1, yFloor, iz1), new Vector3(ix1, yTop, iz1), new Vector3(ix1, yTop, iz0), Vector3.left, bodyUv);    // sağ
        bodyMb.Quad(new Vector3(ix0, yFloor, iz0), new Vector3(ix1, yFloor, iz0), new Vector3(ix1, yFloor, iz1), new Vector3(ix0, yFloor, iz1), Vector3.up, bodyUv);  // taban

        // ---- Kapak: pivot arka alt kenarda; açık altı kapatılır
        var hinge = new Vector3(lid.center.x, lid.min.y, lid.min.z);
        var lidMb = new MeshBuilder(Vector3.one);
        foreach (int i in lidTris) lidMb.CopyTri(tris[i], v, normals, uv, hinge);
        float lx0 = lid.min.x - hinge.x, lx1 = lid.max.x - hinge.x, lz1 = lid.size.z;
        lidMb.Quad(new Vector3(lx0, 0f, 0f), new Vector3(lx1, 0f, 0f), new Vector3(lx1, 0f, lz1), new Vector3(lx0, 0f, lz1), Vector3.down, lidUv);

        parts = new Parts
        {
            body = SaveOrReplace(bodyMb.ToMesh(src.name + "_Govde")),
            lid = SaveOrReplace(lidMb.ToMesh(src.name + "_Kapak")),
            hinge = hinge,
        };
        return true;
    }

    private static void Apply(GameObject go, MeshFilter mf, MeshRenderer mr, Parts parts)
    {
        Undo.RecordObject(mf, "Sandık gövdesi");
        mf.sharedMesh = parts.body;

        // Gövde collider'ı oyuk mesh olmalı ki açıkken içerideki eşyalara tıklanabilsin
        var mc = go.GetComponent<MeshCollider>();
        if (mc == null) mc = Undo.AddComponent<MeshCollider>(go);
        else Undo.RecordObject(mc, "Sandık gövdesi");
        mc.sharedMesh = parts.body;
        mc.convex = false;
        foreach (var box in go.GetComponents<BoxCollider>())
        {
            Undo.RecordObject(box, "Sandık gövdesi");
            box.enabled = false;
        }

        var lidGo = new GameObject("Kapak") { layer = go.layer };
        Undo.RegisterCreatedObjectUndo(lidGo, "Sandık kapağı");
        lidGo.transform.SetParent(go.transform, false);
        lidGo.transform.localPosition = parts.hinge;
        lidGo.AddComponent<MeshFilter>().sharedMesh = parts.lid;
        OpenableClosetBuilder.CopyRenderer(mr, lidGo.AddComponent<MeshRenderer>());
        lidGo.AddComponent<BoxCollider>(); // mesh'e otomatik oturur

        var door = lidGo.AddComponent<OpenableDoor>();
        door.hingeAxis = Vector3.right;
        door.openAngle = OpenAngle;
        door.onlyInView = EnclosingFocusView(mr.bounds.center);

        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[Model] '{go.name}' kapaklı yapıldı" +
                  (door.onlyInView != null ? $"; kapak sadece '{door.onlyInView.name}' görünüşünde tıklanır." : "."), lidGo);
    }

    // Noktayı içine alan en küçük FocusZone'un görünüşü
    private static CameraView EnclosingFocusView(Vector3 point)
    {
        CameraView best = null;
        float bestVolume = float.MaxValue;
        foreach (var zone in Object.FindObjectsByType<FocusZone>(FindObjectsInactive.Exclude))
        {
            if (zone.view == null) continue;
            foreach (var col in zone.GetComponents<Collider>())
            {
                Bounds b = col.bounds;
                float volume = b.size.x * b.size.y * b.size.z;
                if (!b.Contains(point) || volume >= bestVolume) continue;
                best = zone.view;
                bestVolume = volume;
            }
        }
        return best;
    }

    // Aynı modelden önceden üretilmişse üzerine yazılır (GUID ve diğer sahnelerdeki bağlantılar korunur)
    private static Mesh SaveOrReplace(Mesh mesh)
    {
        OpenableClosetBuilder.EnsureFolder();
        return OpenableClosetBuilder.SaveOrReplaceMesh(mesh, $"{OpenableClosetBuilder.OutputFolder}/{mesh.name}.asset");
    }

    private static Bounds TrisBounds(List<Tri> tris, List<int> ids)
    {
        Bounds b = tris[ids[0]].bounds;
        foreach (int i in ids) b.Encapsulate(tris[i].bounds);
        return b;
    }

    private static Vector2 AverageUv(List<Tri> tris, List<int> ids, Vector2[] uv)
    {
        Vector2 sum = Vector2.zero;
        foreach (int i in ids) sum += uv[tris[i].a] + uv[tris[i].b] + uv[tris[i].c];
        return sum / (ids.Count * 3);
    }

    private static int Find(int[] root, int i)
    {
        while (root[i] != i) i = root[i] = root[root[i]];
        return i;
    }

    private static void Union(int[] root, int a, int b) => root[Find(root, a)] = Find(root, b);

    private static void Fail(string message)
    {
        EditorUtility.DisplayDialog("Sandığı Kapaklı Yap", message, "Tamam");
    }
}
