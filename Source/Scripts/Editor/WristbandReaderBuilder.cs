using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hasta bilekliği ve kapı yanı bileklik okuyucusu.
///   Hospital Escape > Model > Bileklik Prefab'larını Kur       -> Assets/Models/Bileklik/Bileklik.prefab (Pickup)
///                                                                + Assets/Models/Bileklik/BileklikOkuyucu.prefab (WristbandReader)
///   Hospital Escape > Bulmaca > Seçili Kapıya Bileklik Okuyucu Ekle -> kapının kol tarafına, duvara okuyucu + yakın plan
/// Modeller Python'la üretilir (Tools/generate_wristband.py); script'i yeniden çalıştırınca prefab'ları da yeniden kur.
/// </summary>
public static class WristbandReaderBuilder
{
    private const string BandModelPath = "Assets/Models/LowPolyWristband.obj";
    private const string ReaderModelPath = "Assets/Models/LowPolyWristReader.obj";
    private const string OutDir = "Assets/Models/Bileklik";
    private const string LedMaterialPath = "Assets/Materials/Bilgisayar/Pc_Led.mat";
    public const string BandPrefabPath = OutDir + "/Bileklik.prefab";
    public const string ReaderPrefabPath = OutDir + "/BileklikOkuyucu.prefab";
    public const string BandItemId = "bileklik";

    // generate_wristband.py çıktısı (Unity yerel koordinatı)
    private static readonly Vector3 TagPoint = new Vector3(0f, 0.01f, 0.0355f);
    private static readonly Vector3 ScanPoint = new Vector3(0f, -0.004f, 0.0232f);

    [MenuItem("Hospital Escape/Model/Bileklik Prefab'larını Kur")]
    public static void BuildPrefabsMenu()
    {
        string error = BuildPrefabs();
        if (error != null) EditorUtility.DisplayDialog("Bileklik", error, "Tamam");
        else Debug.Log($"Bileklik: {BandPrefabPath} ve {ReaderPrefabPath} kuruldu.");
    }

    /// <summary>Hata yoksa null döner.</summary>
    public static string BuildPrefabs()
    {
        var bandModel = AssetDatabase.LoadAssetAtPath<GameObject>(BandModelPath);
        var readerModel = AssetDatabase.LoadAssetAtPath<GameObject>(ReaderModelPath);
        if (bandModel == null || readerModel == null) return "Modeller yok. Önce: python Tools/generate_wristband.py";
        var led = AssetDatabase.LoadAssetAtPath<Material>(LedMaterialPath);
        if (led == null) return LedMaterialPath + " yok. Önce Bilgisayar Kasası Prefab'ını Kur'u çalıştırın.";

        EnsureFolder(OutDir);

        // ---- bileklik
        GameObject band = Unpacked(bandModel);
        band.name = "Bileklik";
        Bounds bb = LocalBounds(band.transform);
        var bcol = band.AddComponent<BoxCollider>();
        bcol.center = bb.center;
        bcol.size = bb.size + Vector3.one * 0.004f;
        var pickup = band.AddComponent<Pickup>();
        pickup.itemId = BandItemId;
        pickup.displayName = "Hasta Bilekliği";
        pickup.startView = Inspectable.StartView.OdadakiGibi;
        pickup.sizeMultiplier = 1f;
        PrefabUtility.SaveAsPrefabAsset(band, BandPrefabPath);
        Object.DestroyImmediate(band);

        // ---- okuyucu
        GameObject reader = Unpacked(readerModel);
        reader.name = "BileklikOkuyucu";
        Renderer ledRenderer = null;
        foreach (Renderer r in reader.GetComponentsInChildren<Renderer>())
            if (r.name == "Led")
            {
                ledRenderer = r;
                r.sharedMaterial = led;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        Bounds rb = LocalBounds(reader.transform);
        var rcol = reader.AddComponent<BoxCollider>();
        rcol.center = rb.center;
        rcol.size = rb.size;

        var scan = new GameObject("Okuma_Noktasi").transform;
        scan.SetParent(reader.transform, false);
        scan.localPosition = ScanPoint;

        var wr = reader.AddComponent<WristbandReader>();
        wr.wristbandItemId = BandItemId;
        wr.tagOffset = TagPoint;
        wr.scanPoint = scan;
        wr.statusLed = ledRenderer;
        PrefabUtility.SaveAsPrefabAsset(reader, ReaderPrefabPath);
        Object.DestroyImmediate(reader);

        AssetDatabase.SaveAssets();
        return null;
    }

    // ---------------------------------------------------------------- Kapıya kurulum

    [MenuItem("Hospital Escape/Bulmaca/Seçili Kapıya Bileklik Okuyucu Ekle")]
    public static void AddToSelectedDoor()
    {
        OpenableDoor door = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<OpenableDoor>() : null;
        if (door == null)
        {
            EditorUtility.DisplayDialog("Bileklik Okuyucu", "Bir kapı kanadı (OpenableDoor) seçin.", "Tamam");
            return;
        }
        WristbandReader reader = AddToDoor(door, out string error);
        if (reader == null) EditorUtility.DisplayDialog("Bileklik Okuyucu", error, "Tamam");
        else Selection.activeGameObject = reader.gameObject;
    }

    /// <summary>
    /// Okuyucuyu kapının kol tarafına (menteşenin karşısı), kapı kenarından 0.18 m öteye, 1.3 m yüksekliğe, duvarın oda
    /// yüzüne koyar; duvarın HideableWall'ının attachedObjects'ine ekler, önden bakan yakın plan görünüşü kurar.
    /// </summary>
    public static WristbandReader AddToDoor(OpenableDoor door, out string error)
    {
        error = null;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReaderPrefabPath);
        if (prefab == null)
        {
            error = BuildPrefabs();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReaderPrefabPath);
            if (prefab == null) { error = error ?? ReaderPrefabPath + " kurulamadı."; return null; }
        }

        var rig = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        if (cam == null) { error = "Sahnede CameraRig kamerası yok."; return null; }

        // Oda merkezi: oda görünüşlerinin ortalaması
        Vector3 roomCenter = Vector3.zero;
        int n = 0;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
            if (!v.IsFocusView) { roomCenter += v.transform.position; n++; }
        if (n == 0) { error = "Sahnede oda görünüşü yok."; return null; }
        roomCenter /= n;

        Bounds db = WorldBounds(door.transform);
        bool thinX = db.size.x < db.size.z;
        Vector3 normal = thinX ? Vector3.right : Vector3.forward;
        if (Vector3.Dot(roomCenter - db.center, normal) < 0f) normal = -normal;
        Vector3 lateral = thinX ? Vector3.forward : Vector3.right;

        // Menteşe kapının pivotunda; okuyucu karşı kenarın (kol tarafı) ötesine
        float hingeSide = Mathf.Sign(Vector3.Dot(door.transform.position - db.center, lateral));
        if (hingeSide == 0f) hingeSide = 1f;
        Vector3 side = -hingeSide * lateral;
        float halfWidth = Mathf.Abs(Vector3.Dot(db.extents, lateral));
        float floorY = db.min.y;
        Vector3 along = db.center + side * (halfWidth + 0.18f);
        along.y = floorY + 1.3f;

        // Duvarın oda yüzü
        Vector3 origin = along + normal * 1.0f;
        HideableWall wall = null;
        Vector3 hitPoint = along + normal * 0.1f;
        foreach (RaycastHit hit in SortedHits(origin, -normal, 2f))
        {
            if (hit.collider.isTrigger || hit.collider.transform.IsChildOf(door.transform)) continue;
            hitPoint = hit.point;
            wall = hit.collider.GetComponentInParent<HideableWall>();
            break;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, door.transform.parent);
        Undo.RegisterCreatedObjectUndo(go, "Bileklik Okuyucu");
        go.name = "BileklikOkuyucu";
        go.transform.SetPositionAndRotation(hitPoint + normal * 0.001f, Quaternion.LookRotation(normal, Vector3.up));

        var reader = go.GetComponent<WristbandReader>();
        Undo.RecordObject(reader, "Bileklik Okuyucu");
        reader.door = door;
        reader.extraDropTargets = new[] { door.gameObject };

        if (wall != null)
        {
            Undo.RecordObject(wall, "Bileklik Okuyucu");
            if (!wall.attachedObjects.Contains(go)) wall.attachedObjects.Add(go);
            EditorUtility.SetDirty(wall);
        }

        // Yakın plan: okuyucuya önden, biraz yukarıdan; kapının bir kısmı da görünsün
        CameraView backView = null;
        float best = float.MinValue;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
        {
            if (v.IsFocusView) continue;
            float score = Vector3.Dot(CameraViewTools.Flat(v.transform.forward), -normal);
            if (score > best) { best = score; backView = v; }
        }
        Transform viewsRoot = backView != null ? backView.transform.parent : null;
        Quaternion rot = Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);
        Vector3 viewTarget = go.transform.position - side * 0.12f;
        Vector3 pos = viewTarget - rot * Vector3.forward * 1.6f;
        CameraView focus = CameraViewTools.CreateView("View_Odak_" + go.name, viewsRoot, pos, rot, cam, 0.32f, go.transform, 0);
        focus.back = backView;
        reader.focusView = focus;

        EditorUtility.SetDirty(reader);
        return reader;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static RaycastHit[] SortedHits(Vector3 origin, Vector3 dir, float dist)
    {
        Physics.SyncTransforms();
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, dist, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        return hits;
    }

    private static Bounds WorldBounds(Transform t)
    {
        Renderer[] rs = t.GetComponentsInChildren<Renderer>();
        Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static GameObject Unpacked(GameObject model)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return go;
    }

    private static Bounds LocalBounds(Transform root)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) bounds = new Bounds(p, Vector3.zero);
                else bounds.Encapsulate(p);
                any = true;
            }
        }
        return bounds;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
