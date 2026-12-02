using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Güvenlik kasası araçları.
/// <list type="bullet">
/// <item><b>Hospital Escape > Model > Güvenlik Kasası Prefab'ını Kur</b>: LowPolySafe.obj (Tools/generate_safe.py) ile
/// Keypad_LowPoly.obj'yi birleştirip <see cref="PrefabPath"/>'e yazar: kapak menteşe pivotunda kilitli bir
/// <see cref="OpenableDoor"/>, kapağa monte keypad (<see cref="KeypadController"/> + her tuşta KeypadButton/KeypadKey,
/// ekran yazısı), kökte <see cref="KeypadSafe"/>. Python script'i yeniden çalıştırınca bunu da yeniden çalıştır.</item>
/// <item><b>Hospital Escape > Bulmaca > Güvenlik Kasası Ekle</b>: prefab'ı sahneye koyar (seçili nesnenin üstüne,
/// yoksa Scene görünümünün ortasına; ön yüzü Scene kamerasına bakar), kasaya önden bakan odak görünüşü + FocusZone ekler
/// ve <see cref="KeypadSafe.focusView"/>'e bağlar.</item>
/// </list>
/// </summary>
public static class SafeBuilder
{
    public const string ModelPath = "Assets/Models/LowPolySafe.obj";
    public const string KeypadModelPath = "Assets/Packages/keypad_asset/Keypad_LowPoly.obj";
    public const string PrefabPath = "Assets/Models/Kasa/GuvenlikKasasi.prefab";

    // generate_safe.py çıktısıyla aynı (Unity yerel koordinatı, X ters)
    private static readonly Vector3 HingePivot = new Vector3(0.225f, 0f, 0.21f);
    private static readonly Vector3 HandlePivot = new Vector3(0.085f, 0.215f, 0.206f);
    private static readonly Vector2 KeypadCenter = new Vector2(-0.098f, 0.228f);
    private const float KeypadBackZ = 0.21f;
    private const float KeypadScale = 0.75f;
    private const string DefaultCode = "4826";

    [MenuItem("Hospital Escape/Model/Güvenlik Kasası Prefab'ını Kur")]
    public static void BuildPrefabMenu()
    {
        GameObject prefab = BuildPrefab();
        if (prefab != null)
        {
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[Kasa] Prefab yazıldı: {PrefabPath}", prefab);
        }
    }

    [MenuItem("Hospital Escape/Bulmaca/Güvenlik Kasası Ekle")]
    public static void AddSafe()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = BuildPrefab();
        if (prefab == null) return;

        Undo.SetCurrentGroupName("Güvenlik Kasası Ekle");
        int group = Undo.GetCurrentGroup();

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(go, "Güvenlik Kasası");
        Place(go.transform, Selection.activeGameObject);

        var safe = go.GetComponent<KeypadSafe>();
        CameraView view = AddFocusView(safe);
        if (view != null)
        {
            Undo.RecordObject(safe, "Kasa Odak Görünüşü");
            safe.focusView = view;
            EditorUtility.SetDirty(safe);
        }

        EditorSceneManager.MarkSceneDirty(go.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = go;
        Debug.Log($"[Kasa] '{go.name}' eklendi (kod {DefaultCode}; Keypad > KeypadController'dan değişir)" +
                  (view != null ? $"; odak görünüşü '{view.name}'. Kasayı taşırsan görünüşü ve Focus_ bölgesini de taşı." : "; CameraRig yok, odak görünüşü eklenmedi."), go);
    }

    // ---------------------------------------------------------------- Prefab

    public static GameObject BuildPrefab()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var keypadModel = AssetDatabase.LoadAssetAtPath<GameObject>(KeypadModelPath);
        if (model == null || keypadModel == null)
        {
            EditorUtility.DisplayDialog("Kasa", $"Model bulunamadı:\n{(model == null ? ModelPath : KeypadModelPath)}\n" +
                                                "Kasa modeli için: python Tools/generate_safe.py", "Tamam");
            return null;
        }

        var root = new GameObject("GuvenlikKasasi");
        try
        {
            // Model parçaları (Govde, Kapak, Kol, Surguler) köke taşınır
            GameObject parts = Unpacked(model);
            while (parts.transform.childCount > 0) parts.transform.GetChild(0).SetParent(root.transform, true);
            Object.DestroyImmediate(parts);
            Transform body = Part(root, "Govde"), leaf = Part(root, "Kapak"), handle = Part(root, "Kol"), bolts = Part(root, "Surguler");
            if (body == null || leaf == null || handle == null || bolts == null)
                throw new System.Exception("LowPolySafe.obj'de Govde/Kapak/Kol/Surguler grupları yok; generate_safe.py'yi yeniden çalıştır.");

            body.gameObject.AddComponent<MeshCollider>().sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;

            // Kapak menteşe pivotunda döner; kol, sürgüler ve keypad kapakla birlikte
            Transform hinge = NewChild("Mentese", root.transform, HingePivot);
            leaf.SetParent(hinge, true);
            bolts.SetParent(hinge, true);
            Transform handleAxis = NewChild("Kol_Eksen", hinge, HandlePivot - HingePivot);
            handle.SetParent(handleAxis, true);

            // Sadece kapak levhası: kolu da kapsarsa kutunun ön yüzü keypad tuşlarının önüne geçer ve
            // tıklamalar tuşlar yerine kilitli kapağa gider (kola tıklama zaten arkadaki kapağa düşer)
            var col = hinge.gameObject.AddComponent<BoxCollider>();
            FitDoorCollider(col, leaf);

            var door = hinge.gameObject.AddComponent<OpenableDoor>();
            door.openAngle = 100f;
            door.hingeAxis = Vector3.up;
            door.locked = true;

            KeypadController keypad = AddKeypad(keypadModel, hinge);

            var safe = root.AddComponent<KeypadSafe>();
            safe.keypad = keypad;
            safe.door = door;
            safe.handle = handleAxis;
            safe.bolts = bolts;

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        catch (System.Exception e)
        {
            EditorUtility.DisplayDialog("Kasa", "Prefab kurulamadı:\n" + e.Message, "Tamam");
            Debug.LogException(e);
            return null;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static KeypadController AddKeypad(GameObject keypadModel, Transform hinge)
    {
        GameObject kp = Unpacked(keypadModel);
        kp.name = "Keypad";
        Transform t = kp.transform;
        t.SetParent(hinge, false);
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one * KeypadScale;

        // Gövdesinin arka yüzü kapaktaki plakaya otursun, ortası plakanın ortasına gelsin (kök = dünya orijini)
        Renderer bodyR = Part(kp, "Keypad_Body")?.GetComponent<Renderer>();
        Bounds b = bodyR != null ? bodyR.bounds : new Bounds(t.position, Vector3.zero);
        Vector3 target = new Vector3(KeypadCenter.x, KeypadCenter.y, KeypadBackZ);
        t.position += target - new Vector3(b.center.x, b.center.y, b.min.z);

        var controller = kp.AddComponent<KeypadController>();
        foreach (Transform c in kp.GetComponentsInChildren<Transform>(true))
        {
            if (!c.name.StartsWith("Button_")) continue;
            string suffix = c.name.Substring("Button_".Length);
            string key = suffix == "Star" ? "*" : suffix == "Hash" ? "#" : suffix;
            c.gameObject.AddComponent<BoxCollider>();
            c.gameObject.AddComponent<KeypadButton>().Init(controller, key);
            c.gameObject.AddComponent<KeypadKey>();
        }

        var so = new SerializedObject(controller);
        so.FindProperty("correctCode").stringValue = DefaultCode;
        so.FindProperty("maxLength").intValue = DefaultCode.Length;
        so.FindProperty("autoSubmit").boolValue = true;
        so.FindProperty("led").objectReferenceValue = Part(kp, "Keypad_Led")?.GetComponent<Renderer>();
        so.FindProperty("display").objectReferenceValue = AddDisplay(kp.transform);
        so.ApplyModifiedPropertiesWithoutUndo();
        return controller;
    }

    // Ekranın hemen önünde 3D TextMeshPro (Scene01'deki keypad ile aynı ayarlar)
    private static TMP_Text AddDisplay(Transform keypad)
    {
        Renderer screen = Part(keypad.gameObject, "Keypad_Screen")?.GetComponent<Renderer>();
        Bounds sb = screen != null ? screen.bounds : new Bounds(keypad.position, Vector3.one * 0.03f);
        Vector3 local = keypad.InverseTransformPoint(new Vector3(sb.center.x, sb.center.y, sb.max.z));
        Vector3 localSize = keypad.InverseTransformVector(sb.size);

        var go = new GameObject("Keypad_Display", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(keypad, false);
        rt.localPosition = local + new Vector3(0f, 0f, 0.0015f);
        rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // TMP -Z'ye bakar; keypad'in önü +Z
        rt.sizeDelta = new Vector2(Mathf.Abs(localSize.x) * 0.9f, Mathf.Abs(localSize.y) * 0.85f);

        var text = go.AddComponent<TextMeshPro>();
        text.text = "";
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.01f;
        text.fontSizeMax = 0.3f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.55f, 1f, 0.7f);
        return text;
    }

    // ---------------------------------------------------------------- Yerleşim

    private static void Place(Transform safe, GameObject onto)
    {
        SceneView sv = SceneView.lastActiveSceneView;
        Vector3 front = sv != null ? SnapToWorldAxis(CameraViewTools.Flat(-sv.camera.transform.forward)) : Vector3.back;
        Vector3 pos = sv != null ? sv.pivot : Vector3.zero;

        if (onto != null && onto.transform != safe)
        {
            Renderer[] rs = onto.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                pos = new Vector3(b.center.x, b.max.y, b.center.z);
            }
        }
        safe.SetPositionAndRotation(pos, Quaternion.LookRotation(front, Vector3.up));
    }

    private static Vector3 SnapToWorldAxis(Vector3 dir)
    {
        if (dir == Vector3.zero) return Vector3.back;
        return Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(dir.z));
    }

    // Kasaya önden (hafif yukarıdan) bakan odak görünüşü + odadan tıklanınca oraya götüren bölge.
    // Public: kasa script'le yerleştirilince de çağrılabilsin (sonucu safe.focusView'e atanmalı).
    public static CameraView AddFocusView(KeypadSafe safe)
    {
        var rig = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        if (rig == null || cam == null) return null;

        Transform t = safe.transform;
        Bounds bounds = WorldBounds(t);
        Vector3 front = t.forward;

        // Geri dönülecek oda görünüşü: kasanın ön yüzüne en çok karşıdan bakan
        CameraView backView = null;
        float best = float.MinValue;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
        {
            if (v.IsFocusView) continue;
            Vector3 fwd = CameraViewTools.Flat(v.transform.forward);
            float score = Vector3.Dot(fwd, -CameraViewTools.Flat(front)) + Vector3.Dot(fwd, CameraViewTools.Flat(bounds.center - v.transform.position));
            if (score > best) { best = score; backView = v; }
        }
        if (backView == null) return null;
        Transform viewsRoot = backView.transform.parent;

        var zoneGo = new GameObject("Focus_" + safe.name);
        Undo.RegisterCreatedObjectUndo(zoneGo, "Focus Zone");
        zoneGo.transform.SetParent(viewsRoot, false);
        zoneGo.transform.SetPositionAndRotation(bounds.center, t.rotation);
        var box = zoneGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        Vector3 localSize = Quaternion.Inverse(t.rotation) * bounds.size;
        box.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z)) + Vector3.one * 0.08f;
        box.center = new Vector3(0f, 0f, 0.04f);
        var zone = zoneGo.AddComponent<FocusZone>();

        Quaternion rot = Quaternion.LookRotation(-front, Vector3.up) * Quaternion.Euler(12f, 0f, 0f);
        float orthoSize = CameraViewTools.FitOrthoSize(bounds, rot, cam.aspect) * 1.2f;
        Vector3 pos = bounds.center - rot * Vector3.forward * 1.6f;

        CameraView focus = CameraViewTools.CreateView("View_Odak_" + safe.name, viewsRoot, pos, rot, cam, orthoSize, zoneGo.transform, 0);
        focus.back = backView;
        zone.view = focus;
        return focus;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static GameObject Unpacked(GameObject model)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return go;
    }

    private static Transform Part(GameObject root, string name)
    {
        foreach (Transform c in root.GetComponentsInChildren<Transform>(true))
            if (c.name == name) return c;
        return null;
    }

    private static Transform NewChild(string name, Transform parent, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    private static Bounds LocalBounds(Transform space, params Transform[] parts)
    {
        bool any = false;
        var bounds = new Bounds();
        foreach (Transform p in parts)
        foreach (Renderer r in p.GetComponentsInChildren<Renderer>())
        {
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = space.InverseTransformPoint(wb.center + Vector3.Scale(wb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (!any) bounds = new Bounds(corner, Vector3.zero);
                else bounds.Encapsulate(corner);
                any = true;
            }
        }
        return bounds;
    }

    public static void FitDoorCollider(BoxCollider col, Transform leaf)
    {
        Bounds b = LocalBounds(col.transform, leaf);
        col.center = b.center;
        col.size = b.size;
    }

    private static Bounds WorldBounds(Transform root)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(root.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
