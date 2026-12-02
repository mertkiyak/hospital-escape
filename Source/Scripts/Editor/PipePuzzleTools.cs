using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Boru bulmacası editör araçları (menü: Hospital Escape > Bulmaca).
/// Seçili bir dolap kapağının (OpenableDoor) yanındaki boş duvara bir boru bulmacası paneli kurar: kapağı kilitler,
/// çözülünce kilidi açıp kapağı açacak şekilde bağlar, panele önden bakan bir odak görünüşü ekler ve kilitli kapağa
/// tıklamayı o görünüşe yönlendirir.
/// Kapak seçili değilse panel Scene görünümünün ortasına, kameraya bakacak şekilde konur.
/// </summary>
public static class PipePuzzleTools
{
    private const string Menu = "Hospital Escape/Bulmaca/";
    public const string MaterialPath = "Assets/Materials/BoruBulmacasi.mat";

    [MenuItem(Menu + "Boru Bulmacası Ekle")]
    public static void AddPipePuzzle()
    {
        OpenableDoor door = SelectedDoor();

        Undo.SetCurrentGroupName("Boru Bulmacası Ekle");
        int group = Undo.GetCurrentGroup();

        var go = new GameObject("BoruBulmacasi");
        Undo.RegisterCreatedObjectUndo(go, "Boru Bulmacası");
        var puzzle = go.AddComponent<PipePuzzle>();
        puzzle.material = GetOrCreateMaterial();
        if (!puzzle.Generate(System.Environment.TickCount))
        {
            Undo.RevertAllDownToGroup(group);
            return;
        }

        if (door != null) PlaceBesideDoor(puzzle, door);
        else PlaceInSceneView(puzzle);
        puzzle.Refresh();

        if (door != null) WireDoor(puzzle, door);
        CameraView view = AddFocusView(puzzle);
        if (view != null)
        {
            puzzle.onlyInView = view;
            if (door != null) WireLockedClick(door, view);
        }
        puzzle.Refresh();

        EditorSceneManager.MarkSceneDirty(go.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = go;

        Debug.Log($"[Bulmaca] '{go.name}' eklendi" +
                  (door != null ? $"; çözülünce '{door.name}' açılır (kapak kilitlendi)" : "; kapak bağlanmadı (Inspector > Olaylar)") +
                  (view != null ? $"; odak görünüşü '{view.name}'." : "; CameraRig yok, odak görünüşü eklenmedi."), go);
    }

    private static OpenableDoor SelectedDoor()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null) return null;
        OpenableDoor door = selected.GetComponentInParent<OpenableDoor>();
        return door != null ? door : selected.GetComponentInChildren<OpenableDoor>();
    }

    // ---------------------------------------------------------------- Yerleşim

    // Panel, dolabın arka yüzüyle aynı duvar düzleminde, dolabın yanında durur. Sırayla kilit tarafı (kapak
    // menteşe tarafına savrulduğu için önünü kapatmaz), altı, menteşe tarafı ve üstü denenir; önünde başka
    // nesne (boru, vana, yan duvar...) olmayan ilk yer seçilir.
    private static void PlaceBesideDoor(PipePuzzle puzzle, OpenableDoor door)
    {
        Transform closet = door.transform.parent != null ? door.transform.parent : door.transform;
        Bounds body = RendererBounds(closet, door.transform);
        Bounds leaf = RendererBounds(door.transform, null);
        Bounds all = body;
        all.Encapsulate(leaf);

        // Ön yön: gövdeden kapağa; dolabın kendi yatay eksenlerinden en yakınına oturtulur
        Vector3 front = SnapToAxes(CameraViewTools.Flat(leaf.center - body.center), closet);
        Vector3 along = Vector3.Cross(Vector3.up, front).normalized;
        float side = Vector3.Dot(leaf.center - door.transform.position, along) >= 0f ? 1f : -1f;
        Vector3 lockDir = along * side;

        const float gap = 0.08f;
        Vector2 size = puzzle.PanelSize;
        Quaternion rot = Quaternion.LookRotation(-front, Vector3.up);
        float wallDepth = Vector3.Dot(body.center - front * Extent(body, front), front);
        Vector3[] candidates =
        {
            all.center + lockDir * (Extent(all, lockDir) + gap + size.x * 0.5f),
            all.center - Vector3.up * (all.extents.y + gap + size.y * 0.5f),
            all.center - lockDir * (Extent(all, lockDir) + gap + size.x * 0.5f),
            all.center + Vector3.up * (all.extents.y + gap + size.y * 0.5f),
        };

        // Adaylar duvar düzlemine oturtulur; hiçbiri boş değilse kilit tarafı kalır
        for (int i = 0; i < candidates.Length; i++)
            candidates[i] += front * (wallDepth - Vector3.Dot(candidates[i], front));
        Vector3 center = candidates[0];
        bool found = false;
        foreach (Vector3 c in candidates)
        {
            if (!IsFree(c, rot, size, front, closet, puzzle.transform)) continue;
            center = c;
            found = true;
            break;
        }
        if (!found)
            Debug.LogWarning($"[Bulmaca] '{closet.name}' çevresinde boş duvar bulunamadı; panel kilit tarafına kondu, elle taşıyın.", closet);

        // Pivot ızgaranın merkezidir; panelin merkezi ondan PanelCenterY kadar yukarıda
        Transform t = puzzle.transform;
        t.SetPositionAndRotation(center + front * 0.002f - Vector3.up * puzzle.PanelCenterY, rot);

        // Ölçeği düzgün olmayan bir ebeveyn altında karolar dönerken eğilir
        Vector3 s = closet.lossyScale;
        Transform parent = Mathf.Approximately(s.x, s.y) && Mathf.Approximately(s.y, s.z) ? closet : closet.parent;
        if (parent != null) Undo.SetTransformParent(t, parent, "Boru Bulmacası");
    }

    private static void PlaceInSceneView(PipePuzzle puzzle)
    {
        SceneView sv = SceneView.lastActiveSceneView;
        Vector3 pos = sv != null ? sv.pivot : Vector3.zero;
        Vector3 front = sv != null ? CameraViewTools.Flat(-sv.camera.transform.forward) : Vector3.back;
        if (front == Vector3.zero) front = Vector3.back;
        puzzle.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-front, Vector3.up));
    }

    // Panelin önündeki 10 cm'lik hacimde (duvara değmesin diye 2 cm önden başlar) dolap dışında bir nesne var mı
    private static bool IsFree(Vector3 center, Quaternion rot, Vector2 size, Vector3 front, Transform closet, Transform self)
    {
        var box = new Bounds(center + front * 0.07f, Vector3.zero);
        for (int i = 0; i < 8; i++)
            box.Encapsulate(center + front * 0.07f + rot * new Vector3(
                (i & 1) == 0 ? -size.x * 0.5f : size.x * 0.5f,
                (i & 2) == 0 ? -size.y * 0.5f : size.y * 0.5f,
                (i & 4) == 0 ? -0.05f : 0.05f));

        foreach (Renderer r in Object.FindObjectsByType<Renderer>())
        {
            if (!r.enabled || r.transform.IsChildOf(closet) || r.transform.IsChildOf(self)) continue;
            if (r.bounds.Intersects(box)) return false;
        }
        return true;
    }

    private static Bounds RendererBounds(Transform root, Transform exclude)
    {
        bool any = false;
        var bounds = new Bounds(root.position, Vector3.zero);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (exclude != null && r.transform.IsChildOf(exclude)) continue;
            if (!any) bounds = r.bounds;
            else bounds.Encapsulate(r.bounds);
            any = true;
        }
        return bounds;
    }

    private static Vector3 SnapToAxes(Vector3 dir, Transform reference)
    {
        if (dir == Vector3.zero) dir = CameraViewTools.Flat(reference.forward);
        var axes = new List<Vector3>();
        foreach (Vector3 a in new[] { reference.forward, reference.right })
        {
            Vector3 flat = CameraViewTools.Flat(a);
            if (flat == Vector3.zero) continue;
            axes.Add(flat);
            axes.Add(-flat);
        }

        Vector3 best = dir;
        float bestDot = float.MinValue;
        foreach (Vector3 a in axes)
        {
            float d = Vector3.Dot(a, dir);
            if (d > bestDot) { bestDot = d; best = a; }
        }
        return best;
    }

    // Eksen hizalı kutunun verilen yöndeki yarı kalınlığı
    private static float Extent(Bounds b, Vector3 dir) =>
        Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.y) * b.extents.y + Mathf.Abs(dir.z) * b.extents.z;

    // ---------------------------------------------------------------- Bağlantılar

    private static void WireDoor(PipePuzzle puzzle, OpenableDoor door)
    {
        Undo.RecordObject(door, "Kapağı Kilitle");
        door.locked = true;
        EditorUtility.SetDirty(door);

        Undo.RecordObject(puzzle, "Boru Bulmacası Olayları");
        UnityEventTools.AddBoolPersistentListener(puzzle.onSolved, door.SetLocked, false);
        UnityEventTools.AddVoidPersistentListener(puzzle.onSolved, door.Open);
        UnityEventTools.AddBoolPersistentListener(puzzle.onRestored, door.SetLocked, false);
        EditorUtility.SetDirty(puzzle);
    }

    // Kilitli kapağa tıklayan oyuncu bulmacanın görünüşüne götürülür (kapak, panelin bir kısmını odadan örtebilir)
    private static void WireLockedClick(OpenableDoor door, CameraView view)
    {
        var rig = Object.FindAnyObjectByType<CameraRig>();
        if (rig == null) return;
        Undo.RecordObject(door, "Kilitli Kapak Tıklaması");
        UnityEventTools.AddObjectPersistentListener<CameraView>(door.onLockedClick, rig.GoTo, view);
        EditorUtility.SetDirty(door);
    }

    // Panele önden (hafif yukarıdan) bakan odak görünüşü + odadan tıklanınca oraya götüren bölge
    private static CameraView AddFocusView(PipePuzzle puzzle)
    {
        var rig = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        if (rig == null || cam == null) return null;

        Transform t = puzzle.transform;
        Vector3 front = -t.forward;
        Vector2 size = puzzle.PanelSize;
        Vector3 center = t.TransformPoint(0f, puzzle.PanelCenterY, 0f);

        // Geri dönülecek oda görünüşü: panelin yüzüne en çok karşıdan bakan
        CameraView backView = null;
        float best = float.MinValue;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
        {
            if (v.IsFocusView) continue;
            Vector3 fwd = CameraViewTools.Flat(v.transform.forward);
            float score = Vector3.Dot(fwd, -CameraViewTools.Flat(front)) + Vector3.Dot(fwd, CameraViewTools.Flat(center - v.transform.position));
            if (score > best) { best = score; backView = v; }
        }
        if (backView == null) return null;
        Transform viewsRoot = backView.transform.parent;

        var zoneGo = new GameObject("Focus_" + puzzle.name);
        Undo.RegisterCreatedObjectUndo(zoneGo, "Focus Zone");
        zoneGo.transform.SetParent(viewsRoot, false);
        zoneGo.transform.SetPositionAndRotation(center, t.rotation);
        var box = zoneGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0f, -0.08f);
        box.size = new Vector3(size.x + 0.1f, size.y + 0.1f, 0.2f);
        var zone = zoneGo.AddComponent<FocusZone>();

        Quaternion rot = Quaternion.LookRotation(-front, Vector3.up) * Quaternion.Euler(8f, 0f, 0f);
        var bounds = new Bounds(center, Vector3.zero);
        for (int i = 0; i < 4; i++)
            bounds.Encapsulate(t.TransformPoint((i & 1) == 0 ? -size.x * 0.5f : size.x * 0.5f,
                puzzle.PanelCenterY + ((i & 2) == 0 ? -size.y * 0.5f : size.y * 0.5f), 0f));
        float orthoSize = CameraViewTools.FitOrthoSize(bounds, rot, cam.aspect) * 1.25f;
        Vector3 pos = center - rot * Vector3.forward * 1.6f;

        CameraView focus = CameraViewTools.CreateView("View_Odak_" + puzzle.name, viewsRoot, pos, rot, cam, orthoSize, zoneGo.transform, 0);
        focus.back = backView;
        zone.view = focus;
        return focus;
    }

    internal static Material GetOrCreateMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;
        mat = PipePuzzle.CreateMaterial();
        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }
}

[CustomEditor(typeof(PipePuzzle))]
public class PipePuzzleEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var puzzle = (PipePuzzle)target;

        EditorGUILayout.Space();
        if (Application.isPlaying)
        {
            EditorGUILayout.HelpBox(puzzle.IsSolved ? "Çözüldü." : "Çözülmedi.", MessageType.None);
            if (GUILayout.Button("Çözümü Uygula (test)")) puzzle.ApplySolution();
            return;
        }

        EditorGUILayout.HelpBox(puzzle.CheckSolved()
            ? "Karolar şu an ÇÖZÜLMÜŞ durumda; oyunda kapak hemen açık sayılır. 'Karıştır'a bas."
            : "Karolar karışık. Çözümü görmek için 'Çözümü Önizle' (kaydedilmez).", puzzle.CheckSolved() ? MessageType.Warning : MessageType.None);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Yeni Bulmaca Üret"))
            {
                Undo.RecordObject(puzzle, "Yeni Boru Bulmacası");
                if (puzzle.Generate(System.Environment.TickCount)) puzzle.Refresh();
                MarkDirty(puzzle);
            }
            if (GUILayout.Button("Karıştır"))
            {
                Undo.RecordObject(puzzle, "Boru Bulmacasını Karıştır");
                puzzle.Scramble();
                puzzle.Refresh();
                MarkDirty(puzzle);
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Çözümü Önizle")) puzzle.PreviewSolution();
            if (GUILayout.Button("Görseli Yeniden Kur"))
            {
                puzzle.Build();
                MarkDirty(puzzle);
            }
        }
    }

    private static void MarkDirty(PipePuzzle puzzle)
    {
        EditorUtility.SetDirty(puzzle);
        if (puzzle.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(puzzle.gameObject.scene);
    }
}
