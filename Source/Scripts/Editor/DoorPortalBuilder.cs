using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Hospital Escape > Model > Seçili Kapının Arkasına Koridor Kur
///
/// Seçili kapının (OpenableDoor) arkasına, sadece kapı boşluğundan görünen bir koridor kurar:
///  - Kapının duvarını, kapı boşluğunu (yan duvarlara ve lentoya ışın atarak) ve zemini kendisi bulur.
///  - Sadece kapı seçiliyse: kapının duvarından iki yan duvar, odanın zemininden bir zemin üretir
///    (dışarı açılan kapının kanadı sığacak genişlikte).
///  - Kapıyla birlikte başka nesneler de seçiliyse: koridor o hazır parçalardır (köke taşınır), yeni parça üretilmez.
///  - Hepsi "Koridor" kökünün altına girer; kökteki DoorPortal altındaki her nesneyi kendiliğinden koridor
///    parçası yapar ("KapiArkasi" katmanı, HideableWall bağlantıları). Kapı dışarı açılıyorsa kanadı da katmana alınır.
///  - Kapı boşluğuna görünmez stencil maskesi (KapiMaskesi) koyar; PortalRenderFeature katmanı sadece orada çizer.
/// Proje ayarları eksikse (katman, renderer özelliği, maske malzemesi) onları da kurar.
/// Yeniden çalıştırmak menünün ürettiklerini (maske, merkez, üretilen duvar/zemin) yeniden kurar; köke elle
/// eklenenler korunur. Menüden önce elle kurulmuş bir portalı (Koridor kökü + maske) devralır. Tek Undo adımıdır.
/// Duvarların dünya X/Z eksenlerine hizalı olduğunu varsayar.
/// </summary>
public static class DoorPortalBuilder
{
    public const string LayerName = "KapiArkasi";
    public const string MaskMaterialPath = "Assets/Materials/PortalMaske.mat";
    const string MaskShaderName = "HospitalEscape/PortalMaske";
    const string Title = "Kapı Arkasına Koridor Kur";

    const float CorridorLength = 1.7f;   // üretilen koridorun derinliği (m)
    const float MinWallHeight = 2.8f;    // üretilen yan duvarların en az yüksekliği
    const float Margin = 0.02f;          // maskenin kapı boşluğundan taşma payı
    const float DoorClearance = 0.08f;   // açık kapı kanadı ile yan duvar arası

    [MenuItem("Hospital Escape/Model/Seçili Kapının Arkasına Koridor Kur")]
    private static void BuildFromSelection()
    {
        var doors = Selection.gameObjects
            .Select(g => g.GetComponentInParent<OpenableDoor>())
            .Where(d => d != null).Distinct().ToList();
        if (doors.Count != 1)
        {
            EditorUtility.DisplayDialog(Title, doors.Count == 0
                ? "Bir kapı (OpenableDoor) seçin. Koridor hazırsa parçalarını da kapıyla birlikte seçin."
                : "Sadece bir kapı seçin.", "Tamam");
            return;
        }
        var pieces = Selection.gameObjects.Where(g => g.GetComponentInParent<OpenableDoor>() == null).ToList();

        string report = Build(doors[0], pieces, out string error);
        EditorUtility.DisplayDialog(Title, error ?? report, "Tamam");
    }

    [MenuItem("Hospital Escape/Model/Seçili Kapının Arkasına Koridor Kur", true)]
    private static bool ValidateBuildFromSelection() =>
        Selection.gameObjects.Any(g => g.GetComponentInParent<OpenableDoor>() != null);

    /// <summary>
    /// Kapının arkasına koridor + portal kurar. pieces boşsa koridor üretilir, doluysa o nesneler koridor olur.
    /// Başarılıysa rapor metnini döner; hata olursa null döner ve error doludur.
    /// </summary>
    public static string Build(OpenableDoor door, IList<GameObject> pieces, out string error)
    {
        error = null;
        if (Application.isPlaying) { error = "Play modunda çalışmaz."; return null; }
        if (door == null) { error = "Kapı yok."; return null; }
        pieces = (pieces ?? new List<GameObject>()).Where(p => p != null && p != door.gameObject).Distinct().ToList();

        var report = new StringBuilder();
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Title);

        if (!EnsureProjectSetup(report, out error)) return null;
        int layer = LayerMask.NameToLayer(LayerName);
        var maskMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaskMaterialPath);

        var doorRenderers = door.GetComponentsInChildren<Renderer>();
        if (doorRenderers.Length == 0) { error = "Kapının görünen bir parçası (Renderer) yok."; return null; }
        Bounds leaf = Union(doorRenderers);

        // --- Eski kurulum: menünün ürettiklerini sil, elle eklenenleri koru (yeni köke taşınır) ---
        var kept = new List<GameObject>();
        void Release(Transform oldRoot, System.Func<GameObject, bool> isGenerated)
        {
            foreach (Transform child in oldRoot.Cast<Transform>().ToList())
            {
                if (isGenerated(child.gameObject)) { Undo.DestroyObjectImmediate(child.gameObject); continue; }
                Undo.SetTransformParent(child, oldRoot.parent, Title);
                if (!pieces.Contains(child.gameObject)) kept.Add(child.gameObject);
            }
            Undo.DestroyObjectImmediate(oldRoot.gameObject);
        }
        foreach (var old in Object.FindObjectsByType<DoorPortal>())
        {
            if (old.door != door) continue;
            Release(old.transform, g => IsGenerated(old, g));
            report.AppendLine("Eski kurulum yenilendi.");
        }
        // Menüden önce elle kurulmuş portal (ör. Scene03): maskesini sil, koridor kökünü devral
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            if (r == null || r.sharedMaterial != maskMaterial || r.GetComponentInParent<DoorPortal>() != null) continue;
            var expanded = leaf; expanded.Expand(0.3f);
            if (!r.bounds.Intersects(expanded)) continue;
            var holder = r.transform.parent;
            if (holder != null && holder.GetComponent<Renderer>() == null && holder.name.StartsWith("Koridor"))
            {
                var maskGo = r.gameObject;
                Release(holder, g => g == maskGo || g.name == DoorPortal.CenterName);
                report.AppendLine("Elle kurulmuş koridor devralındı.");
            }
            else
            {
                Undo.DestroyObjectImmediate(r.gameObject);
                report.AppendLine("Elle kurulmuş portal maskesi silindi.");
            }
        }
        if (kept.Count > 0)
            report.AppendLine("Korunan koridor parçaları: " + string.Join(", ", kept.Select(k => k.name)) + ".");
        Physics.SyncTransforms();

        // --- Eksenler: a = duvar normali (kapının ince ekseni), b = duvar boyunca ---
        int a = leaf.size.x < leaf.size.z ? 0 : 2;
        int b = 2 - a;
        Vector3 roomCenter = RoomCenter();
        float s = leaf.center[a] >= roomCenter[a] ? 1f : -1f; // dışa doğru işaret; N(v) = s * v[a]
        Vector3 nDir = Vector3.zero; nDir[a] = s;
        Vector3 tDir = Vector3.zero; tDir[b] = 1f;

        var pieceSet = new HashSet<GameObject>(pieces.Concat(kept));
        bool Excluded(Collider c) =>
            c.isTrigger || c.transform.IsChildOf(door.transform) ||
            pieceSet.Any(p => c.transform.IsChildOf(p.transform));
        bool IsWall(Collider c) => !Excluded(c) && c.GetComponentInParent<HideableWall>() != null;

        // --- Kapının duvarı ---
        Vector3 half = leaf.extents;
        half[b] += 0.6f; half[a] += 0.4f;
        var wallCols = new List<Collider>();
        foreach (var c in Physics.OverlapBox(leaf.center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!IsWall(c)) continue;
            var cb = c.bounds;
            if (cb.size[a] > 0.6f || cb.size[a] >= cb.size[b] && cb.size[a] >= cb.size.y) continue; // duvara paralel ince parçalar
            wallCols.Add(c);
        }
        if (wallCols.Count == 0)
            return Fail("Kapının duvarı bulunamadı: kapı boşluğunun iki yanında HideableWall'lu ve collider'lı duvar parçaları olmalı.",
                        undoGroup, out error);
        float nf = float.MaxValue, nb = float.MinValue; // duvarın oda yüzü / arka yüzü (N)
        foreach (var c in wallCols)
        {
            float n0 = s * c.bounds.min[a], n1 = s * c.bounds.max[a];
            nf = Mathf.Min(nf, Mathf.Min(n0, n1));
            nb = Mathf.Max(nb, Mathf.Max(n0, n1));
        }

        HideableWall wallHW = Object.FindObjectsByType<HideableWall>().FirstOrDefault(h => h.attachedObjects.Contains(door.gameObject));
        if (wallHW == null)
            wallHW = wallCols.OrderBy(c => Mathf.Abs(c.bounds.center[b] - leaf.center[b])).First().GetComponentInParent<HideableWall>();

        // --- Kapı boşluğu: duvar kalınlığının ortasından yanlara ve yukarı ışın ---
        Vector3 origin = leaf.center;
        origin[a] = s * (nf + nb) * 0.5f;
        float o0 = leaf.min[b], o1 = leaf.max[b], top = leaf.max.y;
        if (NearestHit(origin, tDir, 4f, IsWall, out var hit)) o1 = hit.point[b];
        else report.AppendLine("Uyarı: kapı boşluğunun bir yanında duvar bulunamadı, kapı kenarı kullanıldı.");
        if (NearestHit(origin, -tDir, 4f, IsWall, out hit)) o0 = hit.point[b];
        else report.AppendLine("Uyarı: kapı boşluğunun bir yanında duvar bulunamadı, kapı kenarı kullanıldı.");
        if (NearestHit(origin, Vector3.up, 5f, IsWall, out hit)) top = hit.point.y;

        // --- Zemin: odanın içinden, kapının önünden aşağı ışın ---
        Vector3 floorProbe = leaf.center;
        floorProbe[a] = s * (nf - 0.3f);
        float y0 = leaf.min.y;
        Renderer floorSrc = null;
        if (NearestHit(floorProbe, Vector3.down, 6f, c => !Excluded(c), out hit))
        {
            y0 = hit.point.y;
            floorSrc = RendererOf(hit.collider);
        }

        // --- Kapı nereye açılıyor? Kanadın açık hâlinin sınırları ---
        Vector3 pivot = door.transform.position;
        Quaternion openRot = Quaternion.AngleAxis(door.openAngle, door.transform.TransformDirection(door.hingeAxis));
        Bounds open = new Bounds(pivot, Vector3.zero);
        foreach (var r in doorRenderers)
            foreach (var corner in Corners(r.bounds))
                open.Encapsulate(pivot + openRot * (corner - pivot));
        bool opensOut = s * open.center[a] > s * leaf.center[a] + 0.05f;

        // --- Kök ---
        Transform parent = door.transform.parent;
        if (parent != null && (!Approximately(parent.lossyScale, Vector3.one) || !IsAxisAligned(parent.rotation)))
            parent = null;
        var rootGo = new GameObject(UniqueName(parent, "Koridor"));
        Undo.RegisterCreatedObjectUndo(rootGo, Title);
        rootGo.transform.SetParent(parent, false);
        rootGo.transform.SetPositionAndRotation(origin, Quaternion.identity);
        var generatedList = new List<GameObject>();
        var centerGo = new GameObject(DoorPortal.CenterName);
        Undo.RegisterCreatedObjectUndo(centerGo, Title);
        centerGo.transform.SetParent(rootGo.transform, false);
        generatedList.Add(centerGo);

        // Hazır parça (seçili ya da eski kökten korunan): köke taşınır; bağlamayı DoorPortal.Sync yapar
        void UsePiece(GameObject p)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(p) && !PrefabUtility.IsOutermostPrefabInstanceRoot(p))
            {
                report.AppendLine($"Uyarı: {p.name} bir prefab'ın parçası, köke taşınamadı; prefab'ı açıp (Unpack) yeniden deneyin.");
                return;
            }
            Undo.SetTransformParent(p.transform, rootGo.transform, Title);
            var rb = Union(p.GetComponentsInChildren<Renderer>());
            if (rb.size != Vector3.zero && Mathf.Min(s * rb.min[a], s * rb.max[a]) < nf - 0.05f)
                report.AppendLine($"Uyarı: {p.name} odanın içine uzanıyor; odadaki kısmı görünmez olur (maske sadece kapı boşluğunu açar).");
        }

        if (pieces.Count == 0)
        {
            // --- Koridor üret ---
            float inner0 = o0, inner1 = o1;
            float length = CorridorLength;
            if (opensOut)
            {
                inner0 = Mathf.Min(o0, open.min[b] - DoorClearance);
                inner1 = Mathf.Max(o1, open.max[b] + DoorClearance);
                length = Mathf.Max(length, Mathf.Max(s * open.min[a], s * open.max[a]) - nb + 0.3f);
            }
            float thick = nb - nf;
            float height = Mathf.Max(MinWallHeight, top - y0 + 0.3f);

            var wallRenderer = wallCols.Select(RendererOf)
                .Where(r => r != null && r.GetComponent<MeshFilter>() != null)
                .OrderByDescending(r => r.bounds.size[b] * r.bounds.size.y).FirstOrDefault();
            if (wallRenderer == null) return Fail("Duvarın kopyalanacak mesh'i bulunamadı.", undoGroup, out error);

            var side0 = CopyMesh(wallRenderer, "Koridor_Duvar_1", rootGo.transform, Quaternion.Euler(0f, 90f, 0f));
            FitWorld(side0, Box(a, b, s, inner0 - thick, inner0, y0, y0 + height, nb, nb + length));
            var side1 = CopyMesh(wallRenderer, "Koridor_Duvar_2", rootGo.transform, Quaternion.Euler(0f, 90f, 0f));
            FitWorld(side1, Box(a, b, s, inner1, inner1 + thick, y0, y0 + height, nb, nb + length));
            foreach (var w in new[] { side0, side1 })
            {
                generatedList.Add(w);
                Undo.AddComponent<BoxCollider>(w);
            }

            if (floorSrc != null && floorSrc.GetComponent<MeshFilter>() != null)
            {
                var floor = CopyMesh(floorSrc, "Koridor_Zemin", rootGo.transform, Quaternion.identity);
                float ft = floorSrc.bounds.size.y;
                FitWorld(floor, Box(a, b, s, inner0, inner1, y0 - ft, y0, nf, nb + length));
                generatedList.Add(floor);
                Undo.AddComponent<BoxCollider>(floor);
            }
            else report.AppendLine("Uyarı: kapının önünde zemin bulunamadı, koridor zemini üretilmedi.");

            centerGo.transform.position = Center(Box(a, b, s, inner0, inner1, y0, y0, nb, nb + length));
            report.AppendLine($"Koridor üretildi: {inner1 - inner0:0.00} m geniş, {length:0.00} m derin, duvarlar {height:0.00} m.");
        }
        else
        {
            // --- Hazır parçalar ---
            Bounds pb = Union(pieces.Concat(kept).SelectMany(p => p.GetComponentsInChildren<Renderer>()).ToArray());
            Vector3 c = pb.center; c.y = y0;
            centerGo.transform.position = c;
            foreach (var p in pieces) UsePiece(p);
            report.AppendLine("Koridor olarak seçili parçalar kullanıldı: " + string.Join(", ", pieces.Select(p => p.name)) + ".");
        }

        // Eski kökten korunanlar yeni köke döner
        foreach (var k in kept) UsePiece(k);

        // --- Kapı kanadı ---
        if (opensOut)
        {
            SetLayerRecursive(door.transform, layer);
            report.AppendLine("Kapı koridora açılıyor: kanadı da KapiArkasi katmanına alındı.");
        }
        else report.AppendLine("Kapı odaya açılıyor: kanadı normal katmanda bırakıldı.");

        // --- Portal maskesi: kapının oda yüzünden duvarın arka yüzüne, kapı boşluğunu saran kutu ---
        float leafN0 = Mathf.Min(s * leaf.min[a], s * leaf.max[a]);
        var maskBox = Box(a, b, s, o0 - Margin, o1 + Margin, y0 - Margin, top + Margin,
                          Mathf.Min(nf, leafN0) - Margin, nb + Margin);
        var mask = new GameObject("KapiMaskesi", typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(mask, Title);
        mask.transform.SetParent(rootGo.transform, false);
        generatedList.Add(mask);
        mask.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var mr = mask.GetComponent<MeshRenderer>();
        mr.sharedMaterial = maskMaterial;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mask.transform.SetPositionAndRotation(maskBox.center, Quaternion.identity);
        mask.transform.localScale = maskBox.size;

        // --- Kök bileşeni: altındaki her şeyi koridor parçası yapar (katman, HideableWall, merkez) ---
        var portal = Undo.AddComponent<DoorPortal>(rootGo);
        portal.door = door;
        portal.wall = wallHW;
        portal.center = centerGo.transform;
        portal.generated = pieces.Count == 0;
        portal.generatedObjects = generatedList;
        portal.Sync();
        report.AppendLine("Koridora sonradan eklediğiniz her nesneyi Koridor'un altına koyun; kendiliğinden bağlanır.");

        report.Insert(0, $"Kapı: {door.name}\nDuvar: {wallHW.name} (koridor bu duvarla birlikte gizlenir)\n" +
                         $"Kapı boşluğu: {o1 - o0:0.00} m geniş, {top - y0:0.00} m yüksek\n\n");
        report.AppendLine($"\nKök: {PathOf(rootGo.transform)}. Kapıyı taşırsanız menüyü yeniden çalıştırın.");

        EditorUtility.SetDirty(rootGo);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(rootGo.scene);
        Selection.activeGameObject = rootGo;
        Undo.CollapseUndoOperations(undoGroup);
        return report.ToString();
    }

    // ---------------------------------------------------------------- proje ayarları

    /// <summary>KapiArkasi katmanı, renderer'lardaki PortalRenderFeature ve maske malzemesi yoksa kurar.</summary>
    public static bool EnsureProjectSetup(StringBuilder report, out string error)
    {
        error = null;
        int layer = LayerMask.NameToLayer(LayerName);
        if (layer < 0)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 8; i < 32 && layer < 0; i++)
            {
                var p = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(p.stringValue)) continue;
                p.stringValue = LayerName;
                layer = i;
            }
            if (layer < 0) { error = "Boş katman kalmamış; KapiArkasi katmanı eklenemedi."; return false; }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            report.AppendLine($"Proje: {LayerName} katmanı eklendi (layer {layer}).");
        }
        int bit = 1 << layer;

        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null) continue;
            bool changed = false;
            if ((data.opaqueLayerMask & bit) != 0)
            {
                data.opaqueLayerMask &= ~bit;
                changed = true;
            }
            // Saydamlar da (tüp sıvısı vb.) sadece PortalRenderFeature'ın maskeli geçişinde çizilmeli
            if ((data.transparentLayerMask & bit) != 0)
            {
                data.transparentLayerMask &= ~bit;
                changed = true;
            }
            var feature = data.rendererFeatures.OfType<PortalRenderFeature>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<PortalRenderFeature>();
                feature.name = "KapiArkasiPortal";
                AssetDatabase.AddObjectToAsset(feature, data);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }
            if (feature.layer.value != bit)
            {
                feature.layer = bit;
                feature.Create();
                EditorUtility.SetDirty(feature);
                changed = true;
            }
            if (changed)
            {
                data.SetDirty();
                EditorUtility.SetDirty(data);
                report.AppendLine($"Proje: {System.IO.Path.GetFileNameWithoutExtension(path)} portal için ayarlandı.");
            }
        }

        if (AssetDatabase.LoadAssetAtPath<Material>(MaskMaterialPath) == null)
        {
            var shader = Shader.Find(MaskShaderName);
            if (shader == null) { error = $"{MaskShaderName} shader'ı bulunamadı (Assets/Shaders/PortalMaske.shader)."; return false; }
            var mat = new Material(shader);
            mat.SetFloat("_StencilRef", 1);
            AssetDatabase.CreateAsset(mat, MaskMaterialPath);
            report.AppendLine("Proje: PortalMaske malzemesi oluşturuldu.");
        }
        AssetDatabase.SaveAssets();
        return true;
    }

    // ---------------------------------------------------------------- yardımcılar

    // Menünün ürettiği nesne mi? Listeden önceki kurulumlarda (liste boş) isme bakılır
    private static readonly HashSet<string> GeneratedNames = new HashSet<string>
        { "KoridorMerkezi", "KapiMaskesi", "Koridor_Duvar_1", "Koridor_Duvar_2", "Koridor_Zemin" };

    private static bool IsGenerated(DoorPortal portal, GameObject go) =>
        portal.generatedObjects != null && portal.generatedObjects.Count > 0
            ? portal.generatedObjects.Contains(go)
            : GeneratedNames.Contains(go.name);

    // Sahnede yapılanları geri alır (eski kurulumun silinmesi dahil) ve hatayı döner
    private static string Fail(string message, int undoGroup, out string error)
    {
        Undo.RevertAllDownToGroup(undoGroup);
        error = message;
        return null;
    }

    // Editörde eksik bileşen "sahte null" döner; ?? onu null saymaz, bu yüzden açık kontrol
    private static Renderer RendererOf(Collider c)
    {
        var r = c.GetComponent<Renderer>();
        if (r == null) r = c.GetComponentInParent<Renderer>();
        return r != null ? r : null;
    }

    /// <summary>Dünya kutusu: b ekseni [t0,t1], y [y0,y1], a ekseni dışa doğru derinlik [n0,n1] (s işaretiyle).</summary>
    private static Bounds Box(int a, int b, float s, float t0, float t1, float y0, float y1, float n0, float n1)
    {
        Vector3 min = Vector3.zero, max = Vector3.zero;
        min[b] = Mathf.Min(t0, t1); max[b] = Mathf.Max(t0, t1);
        min.y = Mathf.Min(y0, y1); max.y = Mathf.Max(y0, y1);
        min[a] = Mathf.Min(s * n0, s * n1); max[a] = Mathf.Max(s * n0, s * n1);
        var box = new Bounds();
        box.SetMinMax(min, max);
        return box;
    }

    private static Vector3 Center(Bounds b) => b.center;

    /// <summary>Kaynağın mesh'iyle tek parçalı yeni nesne (alt nesneler, bileşenler kopyalanmaz).</summary>
    private static GameObject CopyMesh(Renderer src, string name, Transform parent, Quaternion extraRotation)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go, Title);
        go.transform.SetParent(parent, false);
        go.transform.rotation = extraRotation * src.transform.rotation;
        go.transform.localScale = src.transform.lossyScale;
        go.GetComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterials = src.sharedMaterials;
        mr.shadowCastingMode = src.shadowCastingMode;
        mr.receiveShadows = src.receiveShadows;
        return go;
    }

    /// <summary>Nesneyi ölçek ve konumla dünya kutusuna oturtur (dönüşü 90°'nin katı olmalı). Sıfır kalınlıklı eksenler sadece ortalanır.</summary>
    private static void FitWorld(GameObject g, Bounds target)
    {
        var t = g.transform;
        var renderers = g.GetComponentsInChildren<Renderer>();
        Bounds current = Union(renderers);
        Vector3 scale = t.localScale;
        for (int w = 0; w < 3; w++)
        {
            if (current.size[w] < 1e-4f || target.size[w] < 1e-4f) continue;
            Vector3 worldAxis = Vector3.zero; worldAxis[w] = 1f;
            Vector3 local = t.InverseTransformDirection(worldAxis);
            int li = 0;
            for (int i = 1; i < 3; i++) if (Mathf.Abs(local[i]) > Mathf.Abs(local[li])) li = i;
            scale[li] *= target.size[w] / current.size[w];
        }
        t.localScale = scale;
        current = Union(renderers);
        t.position += target.center - current.center;
    }

    private static bool NearestHit(Vector3 origin, Vector3 dir, float distance, System.Func<Collider, bool> accept, out RaycastHit best)
    {
        best = default;
        float bestDist = float.MaxValue;
        foreach (var h in Physics.RaycastAll(origin, dir, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.distance >= bestDist || !accept(h.collider)) continue;
            best = h;
            bestDist = h.distance;
        }
        return bestDist < float.MaxValue;
    }

    private static Vector3 RoomCenter()
    {
        var hider = Object.FindAnyObjectByType<WallHider>();
        if (hider != null && hider.roomCenter != null) return hider.roomCenter.position;
        var walls = Object.FindObjectsByType<HideableWall>();
        if (walls.Length == 0) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        foreach (var w in walls) sum += w.WorldCenter;
        return sum / walls.Length;
    }

    private static Bounds Union(Renderer[] renderers)
    {
        Bounds b = default;
        bool has = false;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static IEnumerable<Vector3> Corners(Bounds b)
    {
        for (int i = 0; i < 8; i++)
            yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                                     (i & 2) == 0 ? b.min.y : b.max.y,
                                     (i & 4) == 0 ? b.min.z : b.max.z);
    }

    private static void SetLayerRecursive(Transform t, int layer)
    {
        Undo.RecordObject(t.gameObject, Title);
        t.gameObject.layer = layer;
        foreach (Transform c in t) SetLayerRecursive(c, layer);
    }

    private static bool Approximately(Vector3 x, Vector3 y) => (x - y).sqrMagnitude < 1e-4f;

    private static bool IsAxisAligned(Quaternion q)
    {
        Vector3 e = q.eulerAngles;
        bool Right(float v) => Mathf.Abs(Mathf.DeltaAngle(v, Mathf.Round(v / 90f) * 90f)) < 0.5f;
        return Right(e.x) && Right(e.y) && Right(e.z);
    }

    private static string UniqueName(Transform parent, string name)
    {
        bool Exists(string n) => parent != null
            ? parent.Cast<Transform>().Any(c => c.name == n)
            : UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Any(g => g.name == n);
        if (!Exists(name)) return name;
        for (int i = 1; ; i++) if (!Exists($"{name} ({i})")) return $"{name} ({i})";
    }

    private static string PathOf(Transform t)
    {
        string s = t.name;
        for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}
