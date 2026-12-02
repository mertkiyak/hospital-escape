using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kamera görünüş sistemini sahneye kuran editör araçları (menü: Hospital Escape > Kamera).
/// - CamMov kullanan bir sahneyi CameraRig + 4 oda görünüşüne dönüştürür.
/// - Seçili nesneler (ör. masa) için odak bölgesi + odak görünüşü oluşturur.
/// </summary>
public static class CameraViewTools
{
    private const string Menu = "Hospital Escape/Kamera/";

    // ---------------------------------------------------------------- CamMov -> CameraRig

    [MenuItem(Menu + "CamMov'u Görünüş Sistemine Dönüştür")]
    public static void ConvertCamMov()
    {
        var mov = Object.FindAnyObjectByType<CamMov>();
        if (mov == null)
        {
            EditorUtility.DisplayDialog("Kamera", "Açık sahnede CamMov bulunamadı.", "Tamam");
            return;
        }

        Camera cam = mov.GetComponent<Camera>();
        if (cam == null) cam = mov.GetComponentInChildren<Camera>();
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Kamera", "CamMov'un üzerinde veya altında Camera yok.", "Tamam");
            return;
        }

        Undo.SetCurrentGroupName("CamMov'u Görünüş Sistemine Dönüştür");
        int group = Undo.GetCurrentGroup();

        // Dönüş merkezi: CamMov'un merkezi, yoksa kameranın baktığı zemin noktası
        Transform center = mov.rotationCenter;
        if (center == null)
        {
            var c = new GameObject("ViewCenter");
            Undo.RegisterCreatedObjectUndo(c, "ViewCenter");
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            var floor = new Plane(Vector3.up, new Vector3(0f, mov.floorHeight, 0f));
            c.transform.position = floor.Raycast(ray, out float d) ? ray.GetPoint(d) : cam.transform.position + cam.transform.forward * 5f;
            center = c.transform;
        }

        var root = new GameObject("CameraViews");
        Undo.RegisterCreatedObjectUndo(root, "CameraViews");

        // CamMov'un RotateLeft'i ile aynı yönde 90'ar derece: views[i+1], views[i]'nin solundadır
        float leftStep = mov.invertDirection ? -90f : 90f;
        var views = new CameraView[4];
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.AngleAxis(leftStep * i, Vector3.up);
            Vector3 pos = center.position + q * (cam.transform.position - center.position);
            views[i] = CreateView($"View_Oda_{i + 1}", root.transform, pos, q * cam.transform.rotation, cam, cam.orthographicSize, center,
                CinemachineCore.BlendHints.CylindricalPosition);
        }
        for (int i = 0; i < 4; i++)
        {
            views[i].left = views[(i + 1) % 4];
            views[i].right = views[(i + 3) % 4];
        }

        GameObject camGo = cam.gameObject;
        var brain = camGo.GetComponent<CinemachineBrain>();
        if (brain == null) brain = Undo.AddComponent<CinemachineBrain>(camGo);
        Undo.RecordObject(brain, "Brain");
        brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, Mathf.Max(0.3f, mov.rotationDuration + 0.1f));

        var rig = camGo.GetComponent<CameraRig>();
        if (rig == null) rig = Undo.AddComponent<CameraRig>(camGo);
        if (camGo.GetComponent<InteractionController>() == null) Undo.AddComponent<InteractionController>(camGo);

        Undo.RecordObject(rig, "Rig");
        rig.startView = views[0];

        // Okları CamMov yerine CameraRig'e bağla
        foreach (Button button in Object.FindObjectsByType<Button>(FindObjectsInactive.Include))
        {
            for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            {
                if (button.onClick.GetPersistentTarget(i) != mov) continue;
                string method = button.onClick.GetPersistentMethodName(i);
                Undo.RecordObject(button, "Button");
                UnityEventTools.RemovePersistentListener(button.onClick, i);
                if (method == nameof(CamMov.RotateLeft))
                {
                    UnityEventTools.AddPersistentListener(button.onClick, rig.RotateLeft);
                    rig.leftButton = button.gameObject;
                }
                else if (method == nameof(CamMov.RotateRight))
                {
                    UnityEventTools.AddPersistentListener(button.onClick, rig.RotateRight);
                    rig.rightButton = button.gameObject;
                }
            }
        }

        // Geri butonu: okların durduğu canvas'a, alt ortaya
        Transform canvas = rig.leftButton != null ? rig.leftButton.transform.parent
            : (Object.FindAnyObjectByType<Canvas>() != null ? Object.FindAnyObjectByType<Canvas>().transform : null);
        if (canvas != null && rig.backButton == null) rig.backButton = CreateBackButton(canvas, rig);

        Undo.DestroyObjectImmediate(mov);

        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(camGo.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = root;
        Debug.Log("[Kamera] CamMov kaldırıldı; 4 oda görünüşü, CameraRig ve InteractionController kuruldu.", rig);
    }

    // ---------------------------------------------------------------- Odak görünüşü

    [MenuItem(Menu + "Seçili Nesnelere Odak Görünüşü Ekle")]
    public static void AddFocusForSelection()
    {
        GameObject[] selected = Selection.gameObjects;
        var renderers = new List<Renderer>();
        foreach (GameObject go in selected) renderers.AddRange(go.GetComponentsInChildren<Renderer>());
        if (renderers.Count == 0)
        {
            EditorUtility.DisplayDialog("Odak", "Odaklanılacak nesneleri (ör. masa parçaları) sahnede seçin.", "Tamam");
            return;
        }

        var rig = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
        if (rig == null || cam == null)
        {
            EditorUtility.DisplayDialog("Odak", "Önce sahneyi görünüş sistemine dönüştürün (CameraRig yok).", "Tamam");
            return;
        }

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

        // Geri dönülecek oda görünüşü: hedefe en çok "önden" bakan
        CameraView backView = null;
        float best = float.MinValue;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
        {
            if (v.IsFocusView) continue;
            Vector3 fwd = Flat(v.transform.forward);
            Vector3 toTarget = Flat(bounds.center - v.transform.position);
            float score = Vector3.Dot(fwd, toTarget);
            if (score > best) { best = score; backView = v; }
        }
        if (backView == null)
        {
            EditorUtility.DisplayDialog("Odak", "Sahnede oda görünüşü (CameraView) yok.", "Tamam");
            return;
        }

        Undo.SetCurrentGroupName("Odak Görünüşü Ekle");
        int group = Undo.GetCurrentGroup();
        string baseName = selected[0].name;

        Transform viewsRoot = backView.transform.parent;

        // Tıklama bölgesi: nesneleri saran trigger kutu. Üstteki eşyaları da kapsasın diye yukarı uzatılır,
        // böylece odadan masadaki bir eşyaya tıklamak önce masaya odaklanır.
        const float pad = 0.05f, extraHeight = 0.4f;
        var zoneGo = new GameObject("Focus_" + baseName);
        Undo.RegisterCreatedObjectUndo(zoneGo, "Focus Zone");
        zoneGo.transform.SetParent(viewsRoot, false);
        zoneGo.transform.position = bounds.center;
        var box = zoneGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = bounds.size + new Vector3(pad, pad + extraHeight, pad) * 2f;
        box.center = new Vector3(0f, extraHeight, 0f);
        var zone = zoneGo.AddComponent<FocusZone>();

        // Kamera: oda görünüşüyle aynı yönden, daha dik ve yakından bakar
        Vector3 flatForward = Flat(backView.transform.forward);
        if (flatForward == Vector3.zero) flatForward = Vector3.forward;
        Quaternion rot = Quaternion.LookRotation(flatForward) * Quaternion.Euler(50f, 0f, 0f);

        float orthoSize = FitOrthoSize(bounds, rot, cam.aspect) * 1.3f;
        float distance = Mathf.Max(bounds.extents.magnitude * 3f, 3f);
        Vector3 pos = bounds.center - rot * Vector3.forward * distance;

        CameraView focus = CreateView("View_Odak_" + baseName, viewsRoot, pos, rot, cam, orthoSize, zoneGo.transform,
            0);
        focus.back = backView;
        zone.view = focus;

        // Bölgenin içindeki/üstündeki incelenebilir eşyalar sadece odaktayken tıklansın
        var upper = new Bounds(bounds.center + Vector3.up * extraHeight, bounds.size + Vector3.up * extraHeight * 2f);
        var assigned = new List<string>();
        foreach (Inspectable insp in Object.FindObjectsByType<Inspectable>())
        {
            if (insp.onlyInView != null) continue;
            if (!upper.Contains(insp.transform.position)) continue;
            Undo.RecordObject(insp, "onlyInView");
            insp.onlyInView = focus;
            EditorUtility.SetDirty(insp);
            assigned.Add(insp.name);
        }

        EditorSceneManager.MarkSceneDirty(zoneGo.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = focus.gameObject;
        Debug.Log($"[Kamera] '{focus.name}' odak görünüşü eklendi (geri: {backView.name}). " +
                  (assigned.Count > 0 ? "Sadece odakta tıklanacak eşyalar: " + string.Join(", ", assigned) : ""), focus);
    }

    [MenuItem(Menu + "Seçili Nesnelere Odak Görünüşü Ekle", true)]
    private static bool AddFocusForSelectionValidate() => Selection.gameObjects.Length > 0;

    // ---------------------------------------------------------------- Yardımcılar

    internal static CameraView CreateView(string viewName, Transform parent, Vector3 pos, Quaternion rot, Camera cam,
        float orthoSize, Transform lookAt, CinemachineCore.BlendHints blendHint)
    {
        var go = new GameObject(viewName);
        Undo.RegisterCreatedObjectUndo(go, viewName);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(pos, rot);

        var vcam = go.AddComponent<CinemachineCamera>();
        LensSettings lens = LensSettings.FromCamera(cam);
        lens.OrthographicSize = orthoSize;
        vcam.Lens = lens;
        vcam.LookAt = lookAt; // Aim bileşeni yok; sadece geçişte kompozisyonu korumak için referans nokta
        vcam.BlendHint = blendHint;
        vcam.Priority = 0;

        return go.AddComponent<CameraView>();
    }

    // Bounds'un köşeleri verilen kamera yönünden bakınca ortografik ekrana sığsın
    internal static float FitOrthoSize(Bounds b, Quaternion rot, float aspect)
    {
        Quaternion inv = Quaternion.Inverse(rot);
        float maxX = 0f, maxY = 0f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 local = inv * (corner - b.center);
            maxX = Mathf.Max(maxX, Mathf.Abs(local.x));
            maxY = Mathf.Max(maxY, Mathf.Abs(local.y));
        }
        return Mathf.Max(maxY, maxX / Mathf.Max(aspect, 0.1f));
    }

    internal static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-6f ? Vector3.zero : v.normalized;
    }

    private static GameObject CreateBackButton(Transform canvas, CameraRig rig)
    {
        var go = new GameObject("BackButton", typeof(RectTransform), typeof(Image), typeof(Button));
        Undo.RegisterCreatedObjectUndo(go, "BackButton");
        go.layer = canvas.gameObject.layer;
        go.transform.SetParent(canvas, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = new Vector2(220f, 80f);
        go.GetComponent<Image>().color = new Color(0.1f, 0.1f, 0.12f, 0.75f);

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.layer = go.layer;
        textGo.transform.SetParent(go.transform, false);
        var textRt = (RectTransform)textGo.transform;
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = textRt.offsetMax = Vector2.zero;
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = "Geri";
        text.fontSize = 40f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        UnityEventTools.AddPersistentListener(go.GetComponent<Button>().onClick, rig.Back);
        go.SetActive(false); // CameraRig sadece odak görünüşlerinde açar
        return go;
    }
}
