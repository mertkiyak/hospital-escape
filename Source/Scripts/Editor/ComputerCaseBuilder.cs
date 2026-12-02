using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kart okuyuculu bilgisayar kasası ve erişim kartı prefab'larını kurar, monitörlere <see cref="MonitorScreen"/> ekler.
///   Hospital Escape > Bulmaca > Bilgisayar Kasası Prefab'ını Kur  -> Assets/Models/Bilgisayar/BilgisayarKasasi.prefab
///                                                                    + Assets/Models/Cards/Card_Terminal.prefab
///   Hospital Escape > Bulmaca > Seçili Monitörlere Ekran Ekle     -> her seçili monitöre "Ekran" (Quad + TMP)
/// Modeller Python'la üretilir (Tools/generate_pc_case.py, Tools/generate_hospital_cards.py); script'i yeniden
/// çalıştırınca prefab'ları da yeniden kur.
/// </summary>
public static class ComputerCaseBuilder
{
    private const string CaseModelPath = "Assets/Models/LowPolyPcCase.obj";
    private const string CardModelPath = "Assets/Models/Cards/Card_Terminal.obj";
    private const string OutDir = "Assets/Models/Bilgisayar";
    private const string MatDir = "Assets/Materials/Bilgisayar";
    public const string CasePrefabPath = OutDir + "/BilgisayarKasasi.prefab";
    public const string CardPrefabPath = "Assets/Models/Cards/Card_Terminal.prefab";
    public const string CardItemId = "kart_terminal";

    // generate_pc_case.py çıktısı (Unity yerel koordinatı)
    private static readonly Vector3 SlotPoint = new Vector3(0f, 0.316f, 0.2215f);
    private static readonly Vector3[] PortPoints =
    {
        new Vector3(0.06f, 0.1125f, -0.2204f), new Vector3(0.03f, 0.1125f, -0.2204f),
        new Vector3(0f, 0.1125f, -0.2204f), new Vector3(-0.03f, 0.1125f, -0.2204f),
        new Vector3(-0.06f, 0.1125f, -0.2204f),
    };

    [MenuItem("Hospital Escape/Bulmaca/Bilgisayar Kasası Prefab'ını Kur")]
    public static void BuildPrefabsMenu()
    {
        string error = BuildPrefabs();
        if (error != null) EditorUtility.DisplayDialog("Bilgisayar Kasası", error, "Tamam");
        else Debug.Log($"Bilgisayar kasası: {CasePrefabPath} ve {CardPrefabPath} kuruldu.");
    }

    /// <summary>Hata yoksa null döner.</summary>
    public static string BuildPrefabs()
    {
        var caseModel = AssetDatabase.LoadAssetAtPath<GameObject>(CaseModelPath);
        if (caseModel == null) return CaseModelPath + " yok. Önce: python Tools/generate_pc_case.py";
        var cardModel = AssetDatabase.LoadAssetAtPath<GameObject>(CardModelPath);
        if (cardModel == null) return CardModelPath + " yok. Önce: python Tools/generate_hospital_cards.py Card_Terminal";

        EnsureFolder(OutDir);
        EnsureFolder(MatDir);
        Material led = LedMaterial();
        ScreenMaterial();

        // ---- kasa
        GameObject root = Unpacked(caseModel);
        root.name = "BilgisayarKasasi";
        foreach (string n in new[] { "Led_Guc", "Led_Disk", "Led_Okuyucu", "Isik_Seridi" })
        {
            Transform p = Part(root, n);
            if (p == null) continue;
            var r = p.GetComponent<Renderer>();
            if (r == null) continue;
            r.sharedMaterials = Fill(led, r.sharedMaterials.Length);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        Bounds b = LocalBounds(root.transform);
        var col = root.AddComponent<BoxCollider>();
        col.center = b.center;
        col.size = b.size;

        Transform slot = NewChild("Kart_Agzi", root.transform, SlotPoint);
        for (int i = 0; i < PortPoints.Length; i++)
        {
            Transform port = NewChild($"Cikis_{i + 1}", root.transform, PortPoints[i]);
            port.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
        }

        var pc = root.AddComponent<ComputerCase>();
        pc.cardItemId = CardItemId;
        pc.slot = slot;
        pc.readerLed = Rend(root, "Led_Okuyucu");
        pc.diskLed = Rend(root, "Led_Disk");
        pc.powerLights = new[] { Rend(root, "Led_Guc"), Rend(root, "Isik_Seridi") };
        pc.powerButton = Part(root, "Guc_Dugmesi");
        pc.monitors = new MonitorScreen[0];

        PrefabUtility.SaveAsPrefabAsset(root, CasePrefabPath);
        Object.DestroyImmediate(root);

        // ---- kart
        GameObject card = Unpacked(cardModel);
        card.name = "Card_Terminal";
        foreach (Renderer r in card.GetComponentsInChildren<Renderer>())
        {
            string part = r.name; // Front / Back / Edge
            r.sharedMaterial = CardMaterial(part);
        }
        Bounds cb = LocalBounds(card.transform);
        var ccol = card.AddComponent<BoxCollider>();
        ccol.center = cb.center;
        ccol.size = new Vector3(cb.size.x, Mathf.Max(cb.size.y, 0.004f), cb.size.z);
        var pickup = card.AddComponent<Pickup>();
        pickup.itemId = CardItemId;
        pickup.displayName = "Güvenlik İş İstasyonu Kartı";
        pickup.startView = Inspectable.StartView.OdadakiGibi;
        PrefabUtility.SaveAsPrefabAsset(card, CardPrefabPath);
        Object.DestroyImmediate(card);

        AssetDatabase.SaveAssets();
        return null;
    }

    // ---------------------------------------------------------------- Monitör ekranı

    [MenuItem("Hospital Escape/Bulmaca/Seçili Monitörlere Ekran Ekle")]
    public static void AddScreensMenu()
    {
        int n = 0;
        foreach (GameObject go in Selection.gameObjects)
            if (AddScreen(go.transform, $"{n + 1}") != null) n++;
        Debug.Log($"{n} monitöre ekran eklendi.");
    }

    /// <summary>
    /// Monitörün ekran yüzeyine (mesh'in en büyük +Z'ye bakan düz yüzü) "Ekran" ekler: ışıyan Quad + TextMeshPro +
    /// MonitorScreen. Zaten varsa olanı döndürür.
    /// </summary>
    public static MonitorScreen AddScreen(Transform monitor, string content)
    {
        MonitorScreen existing = monitor.GetComponentInChildren<MonitorScreen>(true);
        if (existing != null) return existing;

        MeshFilter mf = monitor.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null || !FindScreenRect(mf.sharedMesh, out Rect rect, out float z))
        {
            Debug.LogWarning($"{monitor.name}: ekran yüzeyi bulunamadı.", monitor);
            return null;
        }

        var screenRoot = new GameObject("Ekran");
        Undo.RegisterCreatedObjectUndo(screenRoot, "Monitör Ekranı");
        Transform t = screenRoot.transform;
        t.SetParent(mf.transform, false);
        // Quad ve TMP yerel -Z'ye (izleyiciye) bakar; ekran +Z'ye baktığından 180° çevrilir
        t.localPosition = new Vector3(rect.center.x, rect.center.y, z + 0.002f);
        t.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Yuzey";
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(t, false);
        quad.transform.localScale = new Vector3(rect.width, rect.height, 1f);
        var qr = quad.GetComponent<MeshRenderer>();
        qr.sharedMaterial = ScreenMaterial();
        qr.shadowCastingMode = ShadowCastingMode.Off;
        qr.receiveShadows = false;

        var textGo = new GameObject("Yazi");
        textGo.transform.SetParent(t, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, -0.003f);
        var tmp = textGo.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = new Vector2(rect.width * 0.9f, rect.height * 0.86f);
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 4f;

        var screen = screenRoot.AddComponent<MonitorScreen>();
        screen.screen = qr;
        screen.text = tmp;
        screen.content = content;
        screen.maxFontSize = rect.height * 4f;
        tmp.text = content;
        tmp.color = screen.textColor;
        tmp.alignment = screen.alignment;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.2f;
        tmp.fontSizeMax = screen.maxFontSize;
        return screen;
    }

    // ---------------------------------------------------------------- Sahneye kurulum

    /// <summary>
    /// Sahnedeki kasayı monitörlere bağlar: her monitöre ekran (contents[i]), kasanın Cikis_i'sinden monitörün
    /// arkasına kablo (parent altında "Kablo_i"), kasaya önden bakan odak görünüşü + FocusZone (geri: backView;
    /// bölge sadece backView'de tıklanır). Hata yoksa null.
    /// </summary>
    public static string SetupOnDesk(ComputerCase pc, Transform[] monitors, string[] contents, CameraView backView,
        Transform cableParent)
    {
        if (pc == null || backView == null) return "Kasa ya da geri görünüşü yok.";
        var screens = new List<MonitorScreen>();
        for (int i = 0; i < monitors.Length; i++)
        {
            MonitorScreen s = AddScreen(monitors[i], i < contents.Length ? contents[i] : $"{i + 1}");
            if (s == null) return monitors[i].name + ": ekran eklenemedi.";
            screens.Add(s);

            // Kablo: kasanın ekran çıkışından monitörün arka yüzüne
            Transform port = pc.transform.Find($"Cikis_{Mathf.Min(i, PortPoints.Length - 1) + 1}");
            MeshFilter mf = monitors[i].GetComponentInChildren<MeshFilter>();
            Bounds mb = mf.sharedMesh.bounds;
            Transform end = NewChild("KabloGirisi", mf.transform, new Vector3(mb.center.x, mb.center.y - mb.extents.y * 0.25f, mb.min.z - 0.01f));
            Undo.RegisterCreatedObjectUndo(end.gameObject, "Kablo");

            var cableGo = new GameObject($"Kablo_{i + 1}");
            Undo.RegisterCreatedObjectUndo(cableGo, "Kablo");
            cableGo.transform.SetParent(cableParent, false);
            cableGo.transform.position = port.position;
            var cable = cableGo.AddComponent<Cable>();
            cable.startPoint = port;
            cable.endPoint = end;
            cable.thickness = 0.011f;
            cable.sag = 0.12f;
            cable.color = new Color(0.07f, 0.07f, 0.08f);
            cable.Rebuild();
        }
        pc.monitors = screens.ToArray();

        // Odak görünüşü: kasanın ön yüzüne biraz yukarıdan
        var rig = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        if (cam == null) return "Sahnede CameraRig'li kamera yok.";
        Transform t = pc.transform;
        Bounds bounds = WorldBounds(t);
        Transform viewsRoot = backView.transform.parent;

        var zoneGo = new GameObject("Focus_Kasa");
        Undo.RegisterCreatedObjectUndo(zoneGo, "Focus Zone");
        zoneGo.transform.SetParent(viewsRoot, false);
        zoneGo.transform.SetPositionAndRotation(bounds.center, t.rotation);
        var box = zoneGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        Bounds lb = LocalBounds(t);
        box.size = lb.size + Vector3.one * 0.06f;
        box.center = Vector3.zero;
        var zone = zoneGo.AddComponent<FocusZone>();
        zone.onlyInView = backView;

        Quaternion rot = Quaternion.LookRotation(-t.forward, Vector3.up) * Quaternion.Euler(22f, 0f, 0f);
        float orthoSize = CameraViewTools.FitOrthoSize(bounds, rot, cam.aspect) * 1.25f;
        Vector3 pos = bounds.center - rot * Vector3.forward * 1.6f;
        CameraView focus = CameraViewTools.CreateView("View_Odak_Kasa", viewsRoot, pos, rot, cam, orthoSize, zoneGo.transform, 0);
        focus.back = backView;
        zone.view = focus;

        Undo.RecordObject(pc, "Kasa");
        pc.focusView = focus;
        pc.onlyInView = focus;
        EditorUtility.SetDirty(pc);
        return null;
    }

    private static Bounds WorldBounds(Transform root)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(root.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // En büyük +Z yüzlü üçgenin düzlemindeki tüm +Z üçgenlerinin XY sınırı
    private static bool FindScreenRect(Mesh mesh, out Rect rect, out float z)
    {
        rect = default;
        z = 0f;
        Vector3[] v = mesh.vertices;
        int[] tris = mesh.triangles;
        if (v.Length == 0) return false;

        float best = 0f;
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
            Vector3 cr = Vector3.Cross(b - a, c - a);
            if (cr.normalized.z < 0.95f) continue;
            float area = cr.magnitude;
            if (area > best) { best = area; z = Mathf.Max(a.z, Mathf.Max(b.z, c.z)); }
        }
        if (best <= 0f) return false;

        bool any = false;
        float x0 = 0, x1 = 0, y0 = 0, y1 = 0;
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
            if (Vector3.Cross(b - a, c - a).normalized.z < 0.95f) continue;
            if (Mathf.Abs(a.z - z) > 0.006f || Mathf.Abs(b.z - z) > 0.006f || Mathf.Abs(c.z - z) > 0.006f) continue;
            foreach (Vector3 p in new[] { a, b, c })
            {
                if (!any) { x0 = x1 = p.x; y0 = y1 = p.y; any = true; }
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
            }
        }
        // kenarlardan biraz içeride kalsın (çerçeveyle z-fight olmasın)
        const float m = 0.01f;
        rect = Rect.MinMaxRect(x0 + m, y0 + m, x1 - m, y1 - m);
        return any;
    }

    // ---------------------------------------------------------------- Malzemeler

    private static Material LedMaterial()
    {
        string path = MatDir + "/Pc_Led.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
        mat.SetFloat("_Smoothness", 0.7f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Material ScreenMaterial()
    {
        string path = MatDir + "/MonitorEkran.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.012f, 0.014f, 0.016f));
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Material CardMaterial(string part)
    {
        string path = $"Assets/Models/Cards/Card_Terminal_{part}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Models/Cards/Card_Terminal_{part}.png");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", tex != null ? Color.white : new Color(0.15f, 0.59f, 0.59f));
        mat.SetFloat("_Smoothness", 0.35f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static Material[] Fill(Material m, int count)
    {
        var arr = new Material[Mathf.Max(1, count)];
        for (int i = 0; i < arr.Length; i++) arr[i] = m;
        return arr;
    }

    private static GameObject Unpacked(GameObject model)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static Transform Part(GameObject root, string name)
    {
        foreach (Transform c in root.GetComponentsInChildren<Transform>(true))
            if (c.name == name) return c;
        return null;
    }

    private static Renderer Rend(GameObject root, string name)
    {
        Transform t = Part(root, name);
        return t != null ? t.GetComponent<Renderer>() : null;
    }

    private static Transform NewChild(string name, Transform parent, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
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
                Vector3 p = root.InverseTransformPoint(mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                else bounds.Encapsulate(p);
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
