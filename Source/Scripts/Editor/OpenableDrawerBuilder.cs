using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Tri = OpenableClosetBuilder.Tri;
using MeshBuilder = OpenableClosetBuilder.MeshBuilder;

/// <summary>
/// Tek parça masa/dolap modelindeki çekmeceleri ayırıp kayan çekmecelere dönüştürür (menü: Hospital Escape > Model).
///
/// Paketteki masalarda (ör. office_table_037) çekmeceler, gövdenin içi boş ayağının önüne konmuş ince ön paneller
/// (+ kulplar) olarak modellenmiş; arkalarında kutu yok. Araç modeli okuyup:
/// - Modelin önüne (+Z) yakın, ince, dikdörtgen parçaları çekmece ön paneli sayar; panelin önünde kalan küçük parçaları kulp sayar,
/// - Her paneli (+ kulbunu) ayrı bir nesneye ayırır, eksik kenar/arka yüzlerini tamamlar ve arkasına gövdenin arka
///   duvarına kadar uzanan bir kutu ekler,
/// - Panele OpenableDrawer ve çekmecenin kendi mesh'inden bir MeshCollider ekler (ön panele de açık çekmecenin içine de
///   tıklamak açar/kapatır; içindeki eşyalar tabandan önce çarptığı için tıklanabilir kalır),
/// - Ölçeği mesh'lere işler, orijinali kapatır ve sonucu prefab olarak Assets/Models/Acilir altına kaydeder.
/// Birden fazla nesne seçilebilir; aynı model + ölçekteki kopyalar için mesh'ler bir kez üretilir, diğerlerine prefab konur.
/// Model yerel +Z yönüne (önüne) bakmalıdır.
/// </summary>
public static class OpenableDrawerBuilder
{
    private const string MenuPath = "Hospital Escape/Model/Seçili Nesnelerin Çekmecelerini Ayır";

    private const float FrontMaxThickness = 0.05f; // ön panel en fazla bu kadar kalın olabilir (model birimi)
    private const float FrontMaxGap = 0.06f;       // ön panel, modelin en ön noktasından en fazla bu kadar geride olabilir
    private const float BoxWall = 0.012f;          // çekmece kutusu duvar kalınlığı
    private const float BoxInset = 0.01f;          // kutu, ön panelin yan kenarlarından bu kadar içeride
    private const float BoxTopGap = 0.02f;         // kutu duvarları, ön panelin üst kenarından bu kadar alçak
    private const float BackClearance = 0.01f;     // kutu ile gövdenin arka duvarı arasındaki boşluk
    private const float OpenFraction = 0.65f;      // açılınca kutu derinliğinin ne kadarı dışarı çıksın
    private const float SolidFrontThickness = 0.015f; // dolu bloktan üretilen ön panelin kalınlığı

    [MenuItem(MenuPath)]
    private static void BuildSelected()
    {
        Undo.SetCurrentGroupName("Çekmeceleri Ayır");
        int undoGroup = Undo.GetCurrentGroup();
        OpenableClosetBuilder.EnsureFolder();

        // Aynı mesh + ölçek için üretilen prefab tekrar kullanılır
        var built = new Dictionary<(Mesh, Vector3Int), GameObject>();
        var created = new List<GameObject>();

        foreach (GameObject go in Selection.gameObjects)
        {
            Mesh src = go.GetComponent<MeshFilter>().sharedMesh;
            Vector3 scale = go.transform.lossyScale;
            var key = (src, Vector3Int.RoundToInt(scale * 1000f));

            GameObject root;
            if (built.TryGetValue(key, out GameObject prefab))
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.scene);
                Undo.RegisterCreatedObjectUndo(root, "Çekmeceli nesne");
                Place(root, go);
            }
            else
            {
                root = Build(go, out string error);
                if (root == null)
                {
                    Fail($"'{go.name}': {error}");
                    continue;
                }
                Place(root, go);

                // Başka yerlere de sürüklenebilsin diye prefab olarak kaydet (mesh dosyaları tek başına materyalsiz/pembe görünür)
                string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{OpenableClosetBuilder.OutputFolder}/{root.name}.prefab");
                built[key] = PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.UserAction);
            }

            created.Add(root);
            int drawers = root.GetComponentsInChildren<OpenableDrawer>().Length;
            Debug.Log($"[Model] '{root.name}' oluşturuldu: {drawers} çekmece. Orijinal '{go.name}' kapatıldı (silmek size kalmış). " +
                      "Çekmeceye eşya koyacaksanız eşyayı çekmece nesnesinin child'ı yapın ki onunla birlikte kaysın.", root);
        }

        Undo.CollapseUndoOperations(undoGroup);
        if (created.Count == 0) return;
        EditorSceneManager.MarkSceneDirty(created[0].scene);
        Selection.objects = created.ToArray();
    }

    [MenuItem(MenuPath, true)]
    private static bool Validate()
    {
        if (Selection.gameObjects.Length == 0) return false;
        foreach (GameObject go in Selection.gameObjects)
            if (go.GetComponent<MeshFilter>() == null || go.GetComponent<MeshRenderer>() == null || !go.scene.IsValid())
                return false;
        return true;
    }

    private class Drawer
    {
        public readonly List<int> tris = new List<int>();
        public readonly List<int> extraTris = new List<int>(); // kulp vb.
        public Bounds rect;  // ön panel
        public bool solidBlock; // panel, dolu bir bloğun ön yüzünden üretildi
    }

    /// <summary>Çekmeceli nesneyi orijinalin model uzayında (orijinde) kurar; yerleştirmeyi Place yapar.</summary>
    private static GameObject Build(GameObject go, out string error)
    {
        error = null;
        Mesh src = go.GetComponent<MeshFilter>().sharedMesh;
        var mr = go.GetComponent<MeshRenderer>();
        if (src == null)
        {
            error = "Mesh yok.";
            return null;
        }
        if (src.subMeshCount > 1)
        {
            error = "Birden fazla alt mesh'i (materyali) olan modeller desteklenmiyor.";
            return null;
        }

        Vector3 scale = go.transform.lossyScale;
        if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f)
        {
            error = "Negatif ölçekli nesneler desteklenmiyor.";
            return null;
        }

        if (!OpenableClosetBuilder.TryReadMesh(src, out Vector3[] v, out Vector2[] uv, out int[] t))
        {
            error = OpenableClosetBuilder.MeshNotReadableMessage;
            return null;
        }
        if (uv.Length != v.Length)
        {
            error = "Modelin UV'si yok.";
            return null;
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

        // ---- Köşe konumu paylaşan üçgenleri parçalara grupla (düz gölgeli modellerde köşe indeksleri paylaşılmaz)
        var parent = new int[tris.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int x)
        {
            while (parent[x] != x) x = parent[x] = parent[parent[x]];
            return x;
        }

        var firstAt = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < tris.Count; i++)
        {
            foreach (int vi in new[] { tris[i].a, tris[i].b, tris[i].c })
            {
                Vector3Int k = Vector3Int.RoundToInt(v[vi] * 10000f);
                if (firstAt.TryGetValue(k, out int j)) parent[Find(i)] = Find(j);
                else firstAt[k] = i;
            }
        }

        var byRoot = new Dictionary<int, List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            int r = Find(i);
            if (!byRoot.TryGetValue(r, out var list)) byRoot[r] = list = new List<int>();
            list.Add(i);
        }
        var parts = new List<List<int>>(byRoot.Values);

        // ---- Çekmece ön panelleri: modelin önünde, ince, ön yüzü dolu dikdörtgen parçalar
        Bounds mb = src.bounds;
        var drawers = new List<Drawer>();
        var others = new List<List<int>>();
        foreach (List<int> part in parts)
        {
            Bounds b = GroupBounds(tris, part);
            bool candidate = b.size.z <= FrontMaxThickness && b.max.z >= mb.max.z - FrontMaxGap &&
                             b.size.x >= 0.1f && b.size.y >= 0.05f &&
                             FrontArea(tris, part, v) >= 0.6f * b.size.x * b.size.y;
            if (!candidate)
            {
                // Dolu blok olarak modellenmiş çekmece (ör. shelf_030'un en alttaki gözü): sadece ön yüzü panele dönüşür,
                // bloğun kalanı gövdede kalıp bölmeyi oluşturur. Kulbu yoksa aşağıda elenir.
                List<int> front = part.FindAll(i => tris[i].normal.z > 0.9f && tris[i].bounds.max.z >= b.max.z - 0.001f);
                bool solidFront = b.size.z > FrontMaxThickness && b.max.z >= mb.max.z - FrontMaxGap &&
                                  b.size.x >= 0.1f && b.size.y >= 0.05f && b.size.y <= mb.size.y * 0.6f &&
                                  front.Count > 0 && FrontArea(tris, part, v) >= 0.6f * b.size.x * b.size.y;
                if (!solidFront)
                {
                    others.Add(part);
                    continue;
                }

                Bounds fb = GroupBounds(tris, front);
                fb.SetMinMax(new Vector3(fb.min.x, fb.min.y, fb.max.z - SolidFrontThickness), fb.max);
                var solid = new Drawer { rect = fb, solidBlock = true };
                solid.tris.AddRange(front);
                drawers.Add(solid);
                continue;
            }
            var d = new Drawer { rect = b };
            d.tris.AddRange(part);
            drawers.Add(d);
        }

        // Kulplar: ön panelin alanı içinde, onun hemen önünde duran küçük parçalar
        foreach (List<int> part in others)
        {
            Bounds b = GroupBounds(tris, part);
            foreach (Drawer d in drawers)
            {
                Bounds r = d.rect;
                if (b.center.x < r.min.x || b.center.x > r.max.x || b.center.y < r.min.y || b.center.y > r.max.y) continue;
                if (b.size.x >= r.size.x || b.size.y >= r.size.y) continue;
                if (b.min.z < r.min.z - 0.01f || b.max.z > r.max.z + FrontMaxGap) continue;
                d.extraTris.AddRange(part);
                break;
            }
        }

        // Kulpsuz dolu blok çekmece değil, gövde parçasıdır
        foreach (Drawer d in drawers)
        {
            if (!d.solidBlock || d.extraTris.Count > 0) continue;
            others.Add(d.tris);
        }
        drawers.RemoveAll(d => d.solidBlock && d.extraTris.Count == 0);

        // Kulbu olan paneller varsa kulpsuzlar büyük ihtimalle süpürgelik vb. gövde parçasıdır
        if (drawers.Exists(d => d.extraTris.Count > 0))
            drawers.RemoveAll(d => d.extraTris.Count == 0);

        if (drawers.Count == 0)
        {
            error = "Çekmece ön paneli bulunamadı. Araç, modelin önünde (+Z) duran ince dikdörtgen panelleri arar; model yerel +Z yönüne bakmalı.";
            return null;
        }
        drawers.Sort((a, b) => b.rect.center.y.CompareTo(a.rect.center.y)); // yukarıdan aşağıya

        var used = new HashSet<int>();
        foreach (Drawer d in drawers)
        {
            used.UnionWith(d.tris);
            used.UnionWith(d.extraTris);
        }

        // Kutu rengi: gövdenin en büyük yüzünün UV'si (palet dokusu)
        Vector2 bodyUv = uv[tris[0].a];
        float bestArea = -1f;
        for (int i = 0; i < tris.Count; i++)
        {
            if (used.Contains(i)) continue;
            float area = TriArea(tris[i], v);
            if (area > bestArea)
            {
                bestArea = area;
                bodyUv = uv[tris[i].a];
            }
        }

        // ---- Gövde
        var body = new MeshBuilder(scale);
        for (int i = 0; i < tris.Count; i++)
        {
            if (!used.Contains(i)) body.CopyTri(tris[i], v, uv, Vector3.zero);
        }

        var root = new GameObject(go.name + "_Cekmeceli") { layer = go.layer };
        Undo.RegisterCreatedObjectUndo(root, "Çekmeceli nesne");

        Mesh bodyMesh = OpenableClosetBuilder.SaveMesh(body.ToMesh(go.name + "_Govde"));
        root.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
        OpenableClosetBuilder.CopyRenderer(mr, root.AddComponent<MeshRenderer>());
        root.AddComponent<MeshCollider>().sharedMesh = bodyMesh;

        // ---- Çekmeceler
        for (int di = 0; di < drawers.Count; di++)
        {
            Drawer d = drawers[di];
            Bounds r = d.rect;
            var pivot = new Vector3(r.center.x, r.center.y, r.max.z);
            var mesh = new MeshBuilder(scale);
            foreach (int i in d.tris) mesh.CopyTri(tris[i], v, uv, pivot);
            foreach (int i in d.extraTris) mesh.CopyTri(tris[i], v, uv, pivot);

            // Ön panelin eksik yüzleri (paket modellerinde genelde sadece ön ve üst yüz var; çekmece kayınca kenarlar görünür)
            Vector2 frontUv = uv[tris[d.tris[0]].a];
            foreach (Vector3 dir in new[] { Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
            {
                if (!d.tris.Exists(i => Vector3.Dot(tris[i].normal, dir) > 0.9f))
                    Face(mesh, r.min - pivot, r.max - pivot, dir, frontUv);
            }

            // Kutu: ön panelin arkasından gövdenin arka duvarına kadar
            float back = mb.min.z;
            for (int i = 0; i < tris.Count; i++)
            {
                if (used.Contains(i) || tris[i].normal.z < 0.9f) continue;
                Bounds tb = tris[i].bounds;
                if (tb.max.z >= r.min.z - 0.001f) continue;
                if (r.center.x < tb.min.x || r.center.x > tb.max.x || r.center.y < tb.min.y || r.center.y > tb.max.y) continue;
                back = Mathf.Max(back, tb.max.z);
            }
            float z0 = back + BackClearance, z1 = r.min.z;
            float x0 = r.min.x + BoxInset, x1 = r.max.x - BoxInset;
            float y0 = r.min.y + BoxInset * 0.5f, y1 = r.max.y - BoxTopGap;
            if (z1 - z0 > BoxWall * 3f && x1 - x0 > BoxWall * 3f && y1 - y0 > BoxWall * 2f)
            {
                Box(mesh, new Vector3(x0, y0, z0), new Vector3(x1, y0 + BoxWall, z1), pivot, bodyUv);                     // taban
                Box(mesh, new Vector3(x0, y0 + BoxWall, z0), new Vector3(x0 + BoxWall, y1, z1), pivot, bodyUv);           // sol
                Box(mesh, new Vector3(x1 - BoxWall, y0 + BoxWall, z0), new Vector3(x1, y1, z1), pivot, bodyUv);           // sağ
                Box(mesh, new Vector3(x0 + BoxWall, y0 + BoxWall, z0), new Vector3(x1 - BoxWall, y1, z0 + BoxWall), pivot, bodyUv); // arka
            }
            else
            {
                z0 = z1;
            }

            string name = "Cekmece_" + (di + 1);
            var drawerGo = new GameObject(name) { layer = go.layer };
            Undo.RegisterCreatedObjectUndo(drawerGo, name);
            drawerGo.transform.SetParent(root.transform, false);
            drawerGo.transform.localPosition = Vector3.Scale(pivot, scale);

            Mesh drawerMesh = OpenableClosetBuilder.SaveMesh(mesh.ToMesh(go.name + "_" + name));
            drawerGo.AddComponent<MeshFilter>().sharedMesh = drawerMesh;
            OpenableClosetBuilder.CopyRenderer(mr, drawerGo.AddComponent<MeshRenderer>());

            // Çekmecenin kendi şekli: içine (tabana/duvarlara) tıklamak da kapatır; içindeki eşyalar tabandan önce
            // çarptığı için onlara tıklama ulaşır (kutu şeklinde bir collider eşyaları da içine alıp örterdi)
            drawerGo.AddComponent<MeshCollider>().sharedMesh = drawerMesh;

            var drawer = drawerGo.AddComponent<OpenableDrawer>();
            drawer.slideAxis = Vector3.forward;
            drawer.openDistance = Mathf.Max((z1 - z0) * OpenFraction, r.size.y) * scale.z;
        }

        return root;
    }

    /// <summary>Kökü orijinalin yerine koyar, duvara bağlar ve orijinali kapatır.</summary>
    private static void Place(GameObject root, GameObject original)
    {
        // Ebeveyn: eşit ölçekli ilk ata (eşit olmayan ölçek altında kayan/dönen çocuklar çarpılır)
        Transform parent = original.transform.parent;
        while (parent != null && !OpenableClosetBuilder.IsUniform(parent.lossyScale)) parent = parent.parent;

        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
        float parentScale = parent != null ? parent.lossyScale.x : 1f;
        root.transform.localScale = Vector3.one / parentScale;
        if (parent == original.transform.parent) root.transform.SetSiblingIndex(original.transform.GetSiblingIndex() + 1);

        // Duvarla birlikte gizlensin
        var wall = original.GetComponentInParent<HideableWall>();
        if (wall != null && !wall.attachedObjects.Contains(root))
        {
            Undo.RecordObject(wall, "HideableWall");
            wall.attachedObjects.Add(root);
            EditorUtility.SetDirty(wall);
        }

        Undo.RecordObject(original, "Orijinali kapat");
        original.SetActive(false);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static Bounds GroupBounds(List<Tri> tris, List<int> group)
    {
        Bounds b = tris[group[0]].bounds;
        foreach (int i in group) b.Encapsulate(tris[i].bounds);
        return b;
    }

    private static float TriArea(Tri tri, Vector3[] v)
    {
        return Vector3.Cross(v[tri.b] - v[tri.a], v[tri.c] - v[tri.a]).magnitude * 0.5f;
    }

    private static float FrontArea(List<Tri> tris, List<int> group, Vector3[] v)
    {
        float sum = 0f;
        foreach (int i in group)
            if (tris[i].normal.z > 0.9f) sum += TriArea(tris[i], v);
        return sum;
    }

    // Kutunun 6 yüzü (offset çıkarılmış, dışa bakan)
    internal static void Box(MeshBuilder mb, Vector3 min, Vector3 max, Vector3 offset, Vector2 uv)
    {
        min -= offset;
        max -= offset;
        foreach (Vector3 dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
            Face(mb, min, max, dir, uv);
    }

    // Kutunun dir yönüne bakan tek yüzü
    private static void Face(MeshBuilder mb, Vector3 min, Vector3 max, Vector3 dir, Vector2 uv)
    {
        if (dir.x != 0f)
        {
            float x = dir.x > 0f ? max.x : min.x;
            mb.Quad(new Vector3(x, min.y, min.z), new Vector3(x, max.y, min.z), new Vector3(x, max.y, max.z), new Vector3(x, min.y, max.z), dir, uv);
        }
        else if (dir.y != 0f)
        {
            float y = dir.y > 0f ? max.y : min.y;
            mb.Quad(new Vector3(min.x, y, min.z), new Vector3(max.x, y, min.z), new Vector3(max.x, y, max.z), new Vector3(min.x, y, max.z), dir, uv);
        }
        else
        {
            float z = dir.z > 0f ? max.z : min.z;
            mb.Quad(new Vector3(min.x, min.y, z), new Vector3(max.x, min.y, z), new Vector3(max.x, max.y, z), new Vector3(min.x, max.y, z), dir, uv);
        }
    }

    private static void Fail(string message)
    {
        EditorUtility.DisplayDialog("Çekmeceleri Ayır", message, "Tamam");
    }
}
