using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kaydırmalı kart okuyucu + Seviye-3 güvenlik kartı.
///   Hospital Escape > Model > Kart Okuyucu Prefab'larını Kur     -> Assets/Models/KartOkuyucu/KartOkuyucu.prefab (CardSwipeReader)
///                                                                 + Assets/Models/Cards/Card_Staff_Kessler.prefab (Pickup, kart_guvenlik)
///   Hospital Escape > Bulmaca > Seçili Kapıya Kart Okuyucu Ekle   -> kapının kol tarafına, duvara okuyucu + çapraz yakın plan
/// Modeller Python'la üretilir (Tools/generate_card_reader.py, Tools/generate_hospital_cards.py Card_Staff_Kessler);
/// script'leri yeniden çalıştırınca prefab'ları da yeniden kur.
/// </summary>
public static class CardReaderBuilder
{
    private const string ReaderModelPath = "Assets/Models/LowPolyCardReader.obj";
    private const string CardModelPath = "Assets/Models/Cards/Card_Staff_Kessler.obj";
    private const string OutDir = "Assets/Models/KartOkuyucu";
    private const string LedMaterialPath = "Assets/Materials/Bilgisayar/Pc_Led.mat";
    public const string ReaderPrefabPath = OutDir + "/KartOkuyucu.prefab";
    public const string CardPrefabPath = "Assets/Models/Cards/Card_Staff_Kessler.prefab";
    public const string CardItemId = "kart_guvenlik";

    // generate_card_reader.py çıktısı (Unity yerel koordinatı)
    private static readonly Vector3 SlotMouth = new Vector3(0f, 0.020f, 0.075f);
    private const float SlotLength = 0.110f;
    private const float SlotDepth = 0.016f;

    [MenuItem("Hospital Escape/Model/Kart Okuyucu Prefab'larını Kur")]
    public static void BuildPrefabsMenu()
    {
        string error = BuildPrefabs();
        if (error != null) EditorUtility.DisplayDialog("Kart Okuyucu", error, "Tamam");
        else Debug.Log($"Kart okuyucu: {ReaderPrefabPath} ve {CardPrefabPath} kuruldu.");
    }

    /// <summary>Hata yoksa null döner.</summary>
    public static string BuildPrefabs()
    {
        var readerModel = AssetDatabase.LoadAssetAtPath<GameObject>(ReaderModelPath);
        if (readerModel == null) return "Model yok. Önce: python Tools/generate_card_reader.py";
        var cardModel = AssetDatabase.LoadAssetAtPath<GameObject>(CardModelPath);
        if (cardModel == null) return "Kart yok. Önce: python Tools/generate_hospital_cards.py Card_Staff_Kessler";
        var led = AssetDatabase.LoadAssetAtPath<Material>(LedMaterialPath);
        if (led == null) return LedMaterialPath + " yok. Önce Bilgisayar Kasası Prefab'ını Kur'u çalıştırın.";

        EnsureFolder(OutDir);

        // ---- okuyucu
        GameObject reader = Unpacked(readerModel);
        reader.name = "KartOkuyucu";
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

        var slot = new GameObject("Yarik_Agzi").transform;
        slot.SetParent(reader.transform, false);
        slot.localPosition = SlotMouth;

        var cr = reader.AddComponent<CardSwipeReader>();
        cr.cardItemId = CardItemId;
        cr.slotPoint = slot;
        cr.slotLength = SlotLength;
        cr.insertDepth = SlotDepth - 0.002f;
        cr.statusLed = ledRenderer;
        PrefabUtility.SaveAsPrefabAsset(reader, ReaderPrefabPath);
        Object.DestroyImmediate(reader);

        // ---- kart
        GameObject card = Unpacked(cardModel);
        card.name = "Card_Staff_Kessler";
        foreach (Renderer r in card.GetComponentsInChildren<Renderer>())
            r.sharedMaterial = CardMaterial("Card_Staff_Kessler", r.name); // Front / Back / Edge
        Bounds cb = LocalBounds(card.transform);
        var ccol = card.AddComponent<BoxCollider>();
        ccol.center = cb.center;
        ccol.size = new Vector3(cb.size.x, Mathf.Max(cb.size.y, 0.004f), cb.size.z);
        var pickup = card.AddComponent<Pickup>();
        pickup.itemId = CardItemId;
        pickup.displayName = "Güvenlik Şefi Kartı (Mara Kessler)";
        pickup.startView = Inspectable.StartView.OdadakiGibi;
        PrefabUtility.SaveAsPrefabAsset(card, CardPrefabPath);
        Object.DestroyImmediate(card);

        AssetDatabase.SaveAssets();
        return null;
    }

    // ---------------------------------------------------------------- Kapıya kurulum

    [MenuItem("Hospital Escape/Bulmaca/Seçili Kapıya Kart Okuyucu Ekle")]
    public static void AddToSelectedDoor()
    {
        OpenableDoor door = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<OpenableDoor>() : null;
        if (door == null)
        {
            EditorUtility.DisplayDialog("Kart Okuyucu", "Bir kapı kanadı (OpenableDoor) seçin.", "Tamam");
            return;
        }
        CardSwipeReader reader = AddToDoor(door, CardItemId, out string error);
        if (reader == null) EditorUtility.DisplayDialog("Kart Okuyucu", error, "Tamam");
        else Selection.activeGameObject = reader.gameObject;
    }

    /// <summary>
    /// Okuyucuyu kapının kol tarafına (menteşenin karşısı), kapı kenarından 0.2 m öteye, 1.25 m yüksekliğe, duvarın oda
    /// yüzüne koyar; duvarın HideableWall'ının attachedObjects'ine ekler; okuyucuya çapraz (kart yüzü görünsün diye)
    /// bakan yakın plan görünüşü kurar. <paramref name="cardItemId"/> kapıyı açan kartın Pickup.itemId'si.
    /// </summary>
    public static CardSwipeReader AddToDoor(OpenableDoor door, string cardItemId, out string error)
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
        float halfWidth = Mathf.Abs(Vector3.Dot(db.extents, lateral));

        // Önce kol tarafı, orada duvar yoksa ya da önü doluysa (saksı, dolap) menteşe tarafı
        Vector3 side = -hingeSide * lateral;
        HideableWall wall = null;
        Vector3 hitPoint = Vector3.zero;
        bool found = false;
        foreach (float s in new[] { 1f, -1f })
        {
            Vector3 sd = side * s;
            Vector3 along = db.center + sd * (halfWidth + 0.20f);
            along.y = db.min.y + 1.25f;
            if (!WallSpot(along, normal, door.transform, out Vector3 p, out HideableWall w)) continue;
            side = sd; hitPoint = p; wall = w; found = true;
            break;
        }
        if (!found) { error = $"{door.name}: kapının iki yanında da okuyucu için boş duvar bulunamadı."; return null; }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, door.transform.parent);
        Undo.RegisterCreatedObjectUndo(go, "Kart Okuyucu");
        go.name = "KartOkuyucu_" + door.name;
        go.transform.SetPositionAndRotation(hitPoint + normal * 0.001f, Quaternion.LookRotation(normal, Vector3.up));

        var reader = go.GetComponent<CardSwipeReader>();
        Undo.RecordObject(reader, "Kart Okuyucu");
        reader.cardItemId = cardItemId;
        reader.door = door;
        reader.extraDropTargets = new[] { door.gameObject };

        if (wall != null)
        {
            Undo.RecordObject(wall, "Kart Okuyucu");
            if (!wall.attachedObjects.Contains(go)) wall.attachedObjects.Add(go);
            EditorUtility.SetDirty(wall);
        }

        // Geri: duvara en çok karşıdan bakan oda görünüşü
        CameraView backView = null;
        float best = float.MinValue;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
        {
            if (v.IsFocusView) continue;
            float score = Vector3.Dot(CameraViewTools.Flat(v.transform.forward), -normal);
            if (score > best) { best = score; backView = v; }
        }

        Transform viewsRoot = backView != null ? backView.transform.parent : null;
        FocusPose(go.transform, side, out Vector3 pos, out Quaternion rot);
        CameraView focus = CameraViewTools.CreateView("View_Odak_" + go.name, viewsRoot, pos, rot, cam, 0.2f, go.transform, 0);
        focus.back = backView;
        reader.focusView = focus;

        EditorUtility.SetDirty(reader);
        return reader;
    }

    /// <summary>
    /// Okuyucuya çapraz (kart yüzü görünsün diye) ve biraz yukarıdan bakan yakın plan pozu. Önce kapıdan uzak yan
    /// (kapı arkada görünür) denenir; arada duvar/eşya varsa öbür yan; ikisi de kapalıysa en az engelli olan.
    /// <paramref name="side"/>: okuyucunun kapıdan uzağa doğru yanal yönü.
    /// </summary>
    public static void FocusPose(Transform reader, Vector3 side, out Vector3 pos, out Quaternion rot)
    {
        Vector3 normal = reader.forward;
        Vector3 target = reader.position + normal * 0.06f;
        const float distance = 0.9f;
        int bestHits = int.MaxValue;
        pos = target; rot = Quaternion.identity;
        Physics.SyncTransforms();
        foreach (float s in new[] { -1f, 1f })
        {
            Vector3 dir = (-normal + s * side * 0.75f).normalized;
            Quaternion r = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(12f, 0f, 0f);
            Vector3 p = target - r * Vector3.forward * distance;
            int hits = 0;
            foreach (RaycastHit h in Physics.RaycastAll(p, (target - p).normalized, Vector3.Distance(p, target) - 0.05f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(reader)) hits++;
            if (hits < bestHits) { bestHits = hits; pos = p; rot = r; }
            if (hits == 0) break;
        }
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static Material CardMaterial(string card, string part)
    {
        string path = $"Assets/Models/Cards/{card}_{part}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Models/Cards/{card}_{part}.png");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", tex != null ? Color.white : new Color(0.78f, 0.20f, 0.20f)); // kenar: seviye 3 kırmızı
        mat.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // Noktanın önünden duvara ışın: ilk katı engel duvar (HideableWall) olmalı ve duvar yüzünün önündeki
    // okuyucu hacminde (0.12 x 0.3 x 0.35 m) başka renderer olmamalı.
    private static bool WallSpot(Vector3 along, Vector3 normal, Transform door, out Vector3 point, out HideableWall wall)
    {
        point = Vector3.zero; wall = null;
        foreach (RaycastHit hit in SortedHits(along + normal * 1.0f, -normal, 2f))
        {
            if (hit.collider.isTrigger || hit.collider.transform.IsChildOf(door)) continue;
            wall = hit.collider.GetComponentInParent<HideableWall>();
            if (wall == null) return false;
            point = hit.point;
            break;
        }
        if (wall == null) return false;

        Vector3 lat = Vector3.Cross(Vector3.up, normal);
        Vector3 size = new Vector3(Mathf.Abs(lat.x), 0f, Mathf.Abs(lat.z)) * 0.12f + Vector3.up * 0.3f
                     + new Vector3(Mathf.Abs(normal.x), 0f, Mathf.Abs(normal.z)) * 0.3f;
        var space = new Bounds(point + normal * 0.16f, size);
        foreach (Renderer r in Object.FindObjectsByType<Renderer>())
        {
            if (!r.enabled || r.transform.IsChildOf(wall.transform) || r.transform.IsChildOf(door)) continue;
            if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.Contains("PortalMaske")) continue;
            if (r.bounds.size.magnitude > 8f) continue; // zemin/tavan gibi büyük parçalar
            if (r.bounds.Intersects(space)) return false;
        }
        return true;
    }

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
