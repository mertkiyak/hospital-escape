using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Tri = OpenableClosetBuilder.Tri;
using MeshBuilder = OpenableClosetBuilder.MeshBuilder;

/// <summary>
/// Kapakları gövdenin ön yüzünden çıkıntı yapan (ön yüze yapışık değil, önüne konmuş kalın panel/çerçeve olan) tek parça
/// dolap modellerini açılır kapaklı hale getirir (menü: Hospital Escape > Model).
///
/// "Seçili Dolabı Kapaklı Yap" kapakları ön yüzün en fazla 2 cm önündeki, model boyunun yarısından uzun panellerde arar;
/// bu araç ise üst üste duran kapakları (ör. medical_equipment_013) ve pencereli kalın çerçeveli kapakları
/// (ör. medical_equipment_003) da bulur:
/// - Gövde ön yüzü: öne (+Z) bakan en büyük düz yüz,
/// - Kapak: ön yüzün hemen önündeki büyük paneller; iç içe/üst üste binen paneller (çerçeve + cam, kenarlık + iç panel)
///   tek kapak sayılır, ön yüzün önünde kapak alanına düşen her şey (kenarlar, cam, kulp) kapağa geçer,
/// - Menteşe: kulbun karşı kenarı; kulp yoksa ya da ortadaysa duvara yakın kenar (kapak odaya doğru açılır),
/// - Gövdenin ön yüzü kapak açıklıkları dışında kalan çerçeveye dönüşür, her kapağın arkasına içi boş bir bölme
///   (+ yeterince yüksekse ortasına bir raf) eklenir.
/// Ölçek mesh'lere işlenir, orijinal kapatılır, sonuç Assets/Models/Acilir altına prefab olarak kaydedilir.
/// Model yerel +Z yönüne (önüne) bakmalıdır; dokular palet (düz renk) UV'li olmalıdır.
/// </summary>
public static class OpenableFrontDoorBuilder
{
    private const string MenuPath = "Hospital Escape/Model/Seçili Dolabın Çıkıntılı Kapaklarını Ayır";

    private const float MaxProtrusion = 0.06f;    // kapak paneli ön yüzün en fazla bu kadar önünde olabilir (model birimi)
    private const float MinDoorAreaRatio = 0.1f;  // kapak paneli ön yüz alanının en az bu oranı kadar olmalı
    private const float WallThickness = 0.02f;    // bölmenin arka duvarı kalınlığı
    private const float ShelfThickness = 0.02f;
    private const float ShelfMinHeight = 0.7f;    // bundan yüksek bölmelere ortadan bir raf konur
    private const float OpenAngle = 100f;

    [MenuItem(MenuPath)]
    private static void BuildSelected()
    {
        Undo.SetCurrentGroupName("Çıkıntılı Kapakları Ayır");
        int undoGroup = Undo.GetCurrentGroup();
        var created = new List<GameObject>();

        foreach (GameObject go in Selection.gameObjects)
        {
            GameObject root = Build(go, out string error);
            if (root == null)
            {
                EditorUtility.DisplayDialog("Çıkıntılı Kapakları Ayır", $"'{go.name}': {error}", "Tamam");
                continue;
            }
            created.Add(root);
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

    private class Door
    {
        public Bounds rect;
        public float panelDepth;                     // kapak panellerinin en öndeki derinliği
        public readonly List<int> tris = new List<int>();
        public bool hingeAtMin;
        public string name;
    }

    /// <summary>
    /// Nesneyi açılır kapaklı hale getirir, prefab olarak kaydeder ve yeni kök nesneyi döndürür.
    /// Başarısızsa null döner ve sahneye dokunmaz.
    /// </summary>
    public static GameObject Build(GameObject go, out string error)
    {
        error = null;
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        Mesh src = mf != null ? mf.sharedMesh : null;
        if (src == null || mr == null) { error = "Seçili nesnede mesh veya MeshRenderer yok."; return null; }
        if (src.subMeshCount > 1) { error = "Birden fazla alt mesh'i (materyali) olan modeller desteklenmiyor."; return null; }
        if (!OpenableClosetBuilder.TryReadMesh(src, out Vector3[] v, out Vector2[] uv, out int[] t))
        {
            error = OpenableClosetBuilder.MeshNotReadableMessage;
            return null;
        }
        if (uv.Length != v.Length) { error = "Modelin UV'si yok."; return null; }

        Vector3 scale = go.transform.lossyScale;
        if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f) { error = "Negatif ölçekli nesneler desteklenmiyor."; return null; }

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

        // ---- Gövde ön yüzü: öne bakan, aynı derinlikteki yüzlerden kapladığı alan en büyük olan
        var frontGroups = new Dictionary<int, List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            if (tris[i].normal.z < 0.9f) continue;
            int key = Mathf.RoundToInt(tris[i].depth * 1000f);
            if (!frontGroups.TryGetValue(key, out var list)) frontGroups[key] = list = new List<int>();
            list.Add(i);
        }
        int bodyKey = 0;
        float bestArea = 0f;
        foreach (var kv in frontGroups)
        {
            Bounds gb = GroupBounds(tris, kv.Value);
            float area = gb.size.x * gb.size.y;
            if (area > bestArea) { bestArea = area; bodyKey = kv.Key; }
        }
        if (bestArea <= 0f) { error = "Öne (+Z) bakan ön yüz bulunamadı; model yerel +Z yönüne bakmalı."; return null; }

        float bodyDepth = bodyKey / 1000f;
        var bodyFront = new HashSet<int>(frontGroups[bodyKey]);
        Bounds frontRect = GroupBounds(tris, frontGroups[bodyKey]);
        Vector2 frontUv = AverageUv(tris, frontGroups[bodyKey], uv);

        // ---- Kapak panelleri: ön yüzün hemen önündeki öne bakan parçalar, köşe konumu paylaşanlar tek parça
        var candidates = new List<int>();
        for (int i = 0; i < tris.Count; i++)
        {
            Tri tri = tris[i];
            if (tri.normal.z < 0.9f || tri.depth <= bodyDepth + 0.001f || tri.depth > bodyDepth + MaxProtrusion) continue;
            Vector3 c = tri.bounds.center;
            if (c.x < frontRect.min.x || c.x > frontRect.max.x || c.y < frontRect.min.y || c.y > frontRect.max.y) continue;
            candidates.Add(i);
        }

        float minArea = frontRect.size.x * frontRect.size.y * MinDoorAreaRatio;
        var doors = new List<Door>();
        foreach (List<int> part in ClusterByPosition(tris, candidates, v))
        {
            Bounds r = GroupBounds(tris, part);
            if (r.size.x * r.size.y < minArea) continue;
            if (r.size.x > frontRect.size.x + 0.001f) continue; // ön yüzden geniş: korniş, süpürgelik vb.
            var door = new Door { rect = r, panelDepth = float.MinValue };
            foreach (int i in part) door.panelDepth = Mathf.Max(door.panelDepth, tris[i].depth);
            doors.Add(door);
        }

        // Üst üste binen paneller (çerçeve + cam, kenarlık + iç panel) tek kapaktır; sadece kenarı değenler ayrı kalır
        for (bool merged = true; merged;)
        {
            merged = false;
            for (int i = 0; i < doors.Count && !merged; i++)
            for (int j = i + 1; j < doors.Count && !merged; j++)
            {
                if (OverlapArea(doors[i].rect, doors[j].rect) <= 0.01f * Mathf.Min(Area(doors[i].rect), Area(doors[j].rect))) continue;
                doors[i].rect.Encapsulate(doors[j].rect);
                doors[i].panelDepth = Mathf.Max(doors[i].panelDepth, doors[j].panelDepth);
                doors.RemoveAt(j);
                merged = true;
            }
        }
        if (doors.Count == 0)
        {
            error = "Ön yüzün önünde kapak paneli bulunamadı. Araç, gövdenin ön yüzünden en fazla " +
                    $"{MaxProtrusion * 100f:0} cm önde duran, ön yüzün en az %{MinDoorAreaRatio * 100f:0}'u büyüklüğünde panelleri arar.";
            return null;
        }

        // ---- Ön yüzün önünde, kapak alanına düşen her şey (kenarlar, cam, kulp) kapağa geçer
        const float eps = 0.003f;
        var used = new HashSet<int>(bodyFront);
        for (int i = 0; i < tris.Count; i++)
        {
            if (used.Contains(i)) continue;
            Bounds b = tris[i].bounds;
            if (b.min.z < bodyDepth - 0.001f) continue;
            foreach (Door d in doors)
            {
                if (b.min.x < d.rect.min.x - eps || b.max.x > d.rect.max.x + eps || b.min.y < d.rect.min.y - eps || b.max.y > d.rect.max.y + eps) continue;
                d.tris.Add(i);
                used.Add(i);
                break;
            }
        }

        // ---- Menteşe: kulbun (panellerden öne taşan parçaların) karşı kenarı; kulp yoksa/ortadaysa duvara yakın kenar
        foreach (Door d in doors)
        {
            bool hasHandle = false;
            Bounds hb = default;
            foreach (int i in d.tris)
            {
                if (tris[i].bounds.min.z < d.panelDepth + 0.005f) continue;
                if (!hasHandle) { hb = tris[i].bounds; hasHandle = true; }
                else hb.Encapsulate(tris[i].bounds);
            }
            float nx = hasHandle ? (hb.center.x - d.rect.center.x) / Mathf.Max(d.rect.extents.x, 1e-4f) : 0f;
            if (Mathf.Abs(nx) >= 0.4f) d.hingeAtMin = nx > 0f;
            else d.hingeAtMin = NearerToWall(go.transform, new Vector3(d.rect.min.x, d.rect.center.y, bodyDepth),
                new Vector3(d.rect.max.x, d.rect.center.y, bodyDepth), scale);
        }

        // Adlar: yukarıdan aşağı, soldan sağa
        doors.Sort((a, b) => Mathf.Abs(a.rect.center.y - b.rect.center.y) > 0.01f
            ? b.rect.center.y.CompareTo(a.rect.center.y)
            : a.rect.center.x.CompareTo(b.rect.center.x));
        bool stacked = doors.Count == 2 && Mathf.Abs(doors[0].rect.center.y - doors[1].rect.center.y) > 0.01f;
        for (int i = 0; i < doors.Count; i++)
        {
            if (doors.Count == 1) doors[i].name = "Kapak";
            else if (doors.Count == 2) doors[i].name = stacked ? (i == 0 ? "Kapak_Ust" : "Kapak_Alt") : (i == 0 ? "Kapak_Sol" : "Kapak_Sag");
            else doors[i].name = "Kapak_" + (i + 1);
        }

        // ---- Gövde: kalan üçgenler + kapak açıklıkları dışında kalan ön çerçeve + her kapağın arkasında bölme
        var body = new MeshBuilder(scale);
        for (int i = 0; i < tris.Count; i++)
            if (!used.Contains(i)) body.CopyTri(tris[i], v, uv, Vector3.zero);

        AddFrame(body, frontRect, doors, bodyDepth, frontUv);

        float innerBack = src.bounds.min.z + WallThickness;
        foreach (Door d in doors)
        {
            float x0 = d.rect.min.x, x1 = d.rect.max.x, y0 = d.rect.min.y, y1 = d.rect.max.y, z0 = innerBack, z1 = bodyDepth;
            body.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.forward, frontUv); // arka
            body.Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.right, frontUv);   // sol duvar
            body.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.left, frontUv);    // sağ duvar
            body.Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.up, frontUv);      // taban
            body.Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.down, frontUv);    // tavan

            if (y1 - y0 < ShelfMinHeight) continue;
            float ym = (y0 + y1) * 0.5f, ya = ym - ShelfThickness * 0.5f, yb = ym + ShelfThickness * 0.5f;
            float sf = z1 - 0.01f;
            body.Quad(new Vector3(x0, yb, z0), new Vector3(x0, yb, sf), new Vector3(x1, yb, sf), new Vector3(x1, yb, z0), Vector3.up, frontUv);
            body.Quad(new Vector3(x0, ya, z0), new Vector3(x1, ya, z0), new Vector3(x1, ya, sf), new Vector3(x0, ya, sf), Vector3.down, frontUv);
            body.Quad(new Vector3(x0, ya, sf), new Vector3(x1, ya, sf), new Vector3(x1, yb, sf), new Vector3(x0, yb, sf), Vector3.forward, frontUv);
        }

        // ---- Sahneye kur
        OpenableClosetBuilder.EnsureFolder();
        var root = new GameObject(go.name + "_Acilir") { layer = go.layer };
        Undo.RegisterCreatedObjectUndo(root, "Açılır dolap");
        Place(root, go);

        Mesh bodyMesh = OpenableClosetBuilder.SaveMesh(body.ToMesh(go.name + "_Govde"));
        root.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
        OpenableClosetBuilder.CopyRenderer(mr, root.AddComponent<MeshRenderer>());
        root.AddComponent<MeshCollider>().sharedMesh = bodyMesh; // içbükey: bölmedeki eşyalar tıklanabilir kalır

        foreach (Door d in doors)
        {
            var pivot = new Vector3(d.hingeAtMin ? d.rect.min.x : d.rect.max.x, d.rect.center.y, bodyDepth);
            var door = new MeshBuilder(scale);
            foreach (int i in d.tris) door.CopyTri(tris[i], v, uv, pivot);

            // Kapağın arka yüzü (açılınca görünür), gövde renginde
            float dx0 = d.rect.min.x - pivot.x, dx1 = d.rect.max.x - pivot.x;
            float dy0 = d.rect.min.y - pivot.y, dy1 = d.rect.max.y - pivot.y;
            door.Quad(new Vector3(dx0, dy0, 0f), new Vector3(dx1, dy0, 0f), new Vector3(dx1, dy1, 0f), new Vector3(dx0, dy1, 0f), Vector3.back, frontUv);

            var doorGo = new GameObject(d.name) { layer = go.layer };
            Undo.RegisterCreatedObjectUndo(doorGo, d.name);
            doorGo.transform.SetParent(root.transform, false);
            doorGo.transform.localPosition = Vector3.Scale(pivot, scale);

            Mesh doorMesh = OpenableClosetBuilder.SaveMesh(door.ToMesh(go.name + "_" + d.name));
            doorGo.AddComponent<MeshFilter>().sharedMesh = doorMesh;
            OpenableClosetBuilder.CopyRenderer(mr, doorGo.AddComponent<MeshRenderer>());
            doorGo.AddComponent<BoxCollider>(); // mesh'e otomatik oturur

            // Menteşe sol kenardaysa kapak +X yönünde uzanır; dışarı (+Z) açılması için eksi yönde döner
            doorGo.AddComponent<OpenableDoor>().openAngle = d.hingeAtMin ? -OpenAngle : OpenAngle;
        }

        // Başka yerlere de sürüklenebilsin diye prefab olarak kaydet (mesh dosyaları tek başına materyalsiz/pembe görünür)
        string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{OpenableClosetBuilder.OutputFolder}/{root.name}.prefab");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, prefabPath, InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(root.scene);

        var names = new List<string>();
        foreach (Door d in doors) names.Add($"{d.name} (menteşe {(d.hingeAtMin ? "sol" : "sağ")})");
        Debug.Log($"[Model] '{root.name}' oluşturuldu: {string.Join(", ", names)}, prefab: {prefabPath}. " +
                  $"Orijinal '{go.name}' kapatıldı (silmek size kalmış). Bölmeye eşya koyacaksanız gövdenin child'ı yapın.", root);
        return root;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static void Place(GameObject root, GameObject original)
    {
        // Ebeveyn: eşit ölçekli ilk ata (eşit olmayan ölçek altında dönen çocuklar çarpılır)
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

    // Ön yüzün kapak açıklıkları dışında kalan kısmı: kapak kenarlarından geçen ızgaranın açıklık dışındaki hücreleri
    private static void AddFrame(MeshBuilder mb, Bounds front, List<Door> doors, float z, Vector2 uv)
    {
        var xs = new List<float> { front.min.x, front.max.x };
        var ys = new List<float> { front.min.y, front.max.y };
        foreach (Door d in doors)
        {
            xs.Add(d.rect.min.x); xs.Add(d.rect.max.x);
            ys.Add(d.rect.min.y); ys.Add(d.rect.max.y);
        }
        xs.Sort();
        ys.Sort();

        for (int i = 0; i + 1 < xs.Count; i++)
        for (int j = 0; j + 1 < ys.Count; j++)
        {
            float xa = xs[i], xb = xs[i + 1], ya = ys[j], yb = ys[j + 1];
            if (xb - xa < 1e-4f || yb - ya < 1e-4f) continue;
            var c = new Vector2((xa + xb) * 0.5f, (ya + yb) * 0.5f);
            bool inDoor = false;
            foreach (Door d in doors)
                if (c.x > d.rect.min.x && c.x < d.rect.max.x && c.y > d.rect.min.y && c.y < d.rect.max.y) { inDoor = true; break; }
            if (inDoor) continue;
            mb.Quad(new Vector3(xa, ya, z), new Vector3(xa, yb, z), new Vector3(xb, yb, z), new Vector3(xb, ya, z), Vector3.forward, uv);
        }
    }

    // Kapağın iki dikey kenarından hangisi bir duvara daha yakın (true: min kenarı)
    private static bool NearerToWall(Transform t, Vector3 localMin, Vector3 localMax, Vector3 scale)
    {
        Matrix4x4 m = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
        Vector3 wMin = m.MultiplyPoint3x4(Vector3.Scale(localMin, scale));
        Vector3 wMax = m.MultiplyPoint3x4(Vector3.Scale(localMax, scale));
        float dMin = float.MaxValue, dMax = float.MaxValue;
        foreach (HideableWall wall in Object.FindObjectsByType<HideableWall>())
        {
            if (wall.gameObject.scene != t.gameObject.scene) continue;
            foreach (Renderer r in wall.GetComponentsInChildren<Renderer>())
            {
                dMin = Mathf.Min(dMin, Vector3.Distance(r.bounds.ClosestPoint(wMin), wMin));
                dMax = Mathf.Min(dMax, Vector3.Distance(r.bounds.ClosestPoint(wMax), wMax));
            }
        }
        return dMin <= dMax;
    }

    // Köşe konumu paylaşan üçgenler aynı parça (union-find; modeller düz gölgeli olduğundan indeks değil konum kullanılır)
    private static List<List<int>> ClusterByPosition(List<Tri> tris, List<int> indices, Vector3[] v)
    {
        var parent = new Dictionary<Vector3Int, Vector3Int>();
        Vector3Int Key(int vi) => Vector3Int.RoundToInt(v[vi] * 10000f);
        Vector3Int Find(Vector3Int x)
        {
            while (parent[x] != x) x = parent[x] = parent[parent[x]];
            return x;
        }
        void Union(Vector3Int x, Vector3Int y) => parent[Find(x)] = Find(y);

        foreach (int i in indices)
        {
            Vector3Int a = Key(tris[i].a), b = Key(tris[i].b), c = Key(tris[i].c);
            foreach (Vector3Int k in new[] { a, b, c })
                if (!parent.ContainsKey(k)) parent[k] = k;
            Union(a, b);
            Union(a, c);
        }

        var byRoot = new Dictionary<Vector3Int, List<int>>();
        foreach (int i in indices)
        {
            Vector3Int r = Find(Key(tris[i].a));
            if (!byRoot.TryGetValue(r, out var list)) byRoot[r] = list = new List<int>();
            list.Add(i);
        }
        return new List<List<int>>(byRoot.Values);
    }

    private static float Area(Bounds b) => b.size.x * b.size.y;

    private static float OverlapArea(Bounds a, Bounds b)
    {
        float w = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
        float h = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
        return w > 0f && h > 0f ? w * h : 0f;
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
}
