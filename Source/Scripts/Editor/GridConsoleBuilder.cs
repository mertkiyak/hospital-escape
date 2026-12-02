using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Izgara şifre konsolunu (Tools/generate_grid_console.py → Assets/Models/LowPolyGridConsole.obj) aktif sahneye kurar:
/// tuş malzemesi (ışıyan URP Lit) model içe aktarıcısında bağlanır, model MainRoom altına prefab örneği olarak
/// konur (yeniden üretilen OBJ'yi alır), kökte <see cref="GridCodePanel"/>, tuşlarda BoxCollider + <see cref="GridKey"/>,
/// gövdede MeshCollider; panele dik bakan odak görünüşü + FocusZone (Geri tıklanan oda görünüşüne döner).
/// Yeniden çalıştırmak var olan konsolun yerini, görünüşü ve Inspector ayarlarını korur, eksikleri tamamlar.
/// </summary>
public static class GridConsoleBuilder
{
    public const string ModelPath = "Assets/Models/LowPolyGridConsole.obj";
    public const string MatDir = "Assets/Materials/IzgaraKonsolu";
    public const string RootName = "IzgaraKonsolu";
    public const string ViewName = "View_Odak_IzgaraKonsolu";
    public const string ZoneName = "Focus_IzgaraKonsolu";

    // Modelin yerel çerçevesi (generate_grid_console.py çıktısı)
    private static readonly Vector3 PanelNormal = new Vector3(0f, 0.8423f, 0.5391f);
    private static readonly Vector3 PanelCenter = new Vector3(0f, 1.02f, 0f);

    // Scene09: kuzey duvarının doğu yarısı, odaya (güneye) bakar
    private static readonly Vector3 DefaultPosition = new Vector3(1.2f, 0.12f, 2.12f);
    private const float DefaultYaw = 180f;

    [MenuItem("Hospital Escape/Bulmaca/Izgara Şifre Konsolu Kur")]
    private static void BuildMenu()
    {
        if (!Build(DefaultPosition, DefaultYaw, out GridCodePanel panel, out string error))
        {
            EditorUtility.DisplayDialog("Izgara Konsolu", error, "Tamam");
            return;
        }
        Selection.activeGameObject = panel.gameObject;
        Debug.Log($"[Izgara] Konsol kuruldu: {panel.name}", panel);
    }

    public static bool Build(Vector3 position, float yaw, out GridCodePanel panel, out string error)
    {
        panel = null;
        error = null;
        if (!SetupModel(out GameObject model, out error)) return false;

        // Birden çok sahne açıkken yalnız aktif sahnedekiler
        GameObject mainRoom = null;
        foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == "MainRoom") mainRoom = go;
        CameraRig rig = null;
        foreach (CameraRig r in Object.FindObjectsByType<CameraRig>())
            if (InActiveScene(r)) rig = r;
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        if (mainRoom == null || cam == null)
        {
            error = "Sahnede MainRoom ya da CameraRig kamerası yok.";
            return false;
        }

        Undo.SetCurrentGroupName("Izgara Konsolu Kur");
        int group = Undo.GetCurrentGroup();

        Transform existing = mainRoom.transform.Find(RootName);
        GameObject root;
        if (existing != null) root = existing.gameObject;
        else
        {
            root = (GameObject)PrefabUtility.InstantiatePrefab(model, mainRoom.transform);
            root.name = RootName;
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Undo.RegisterCreatedObjectUndo(root, RootName);
        }

        panel = root.GetComponent<GridCodePanel>();
        if (panel == null) panel = Undo.AddComponent<GridCodePanel>(root);
        Undo.RecordObject(panel, "Izgara");
        panel.panelNormal = PanelNormal;

        // Gövde katı: odadan bakınca arkasındaki nesnelere tıklanmasın
        Transform body = root.transform.Find("Govde");
        if (body != null && body.GetComponent<Collider>() == null) Undo.AddComponent<MeshCollider>(body.gameObject);

        // Görünüş + bölge
        Transform viewsRoot = FindViewsRoot();
        CameraView view = FindView(ViewName);
        if (view == null)
        {
            Vector3 n = root.transform.TransformDirection(PanelNormal).normalized;
            Vector3 c = root.transform.TransformPoint(PanelCenter);
            Quaternion rot = Quaternion.LookRotation(-n, Vector3.up);
            CameraView back = BestRoomView(n); // yeni görünüş henüz Geri'siz (oda görünüşü sayılır), önce seç
            view = CameraViewTools.CreateView(ViewName, viewsRoot, c + n * 3f, rot, cam, 0.37f, root.transform, 0);
            view.back = back;
        }

        Transform zoneT = viewsRoot.Find(ZoneName);
        GameObject zoneGo;
        if (zoneT != null) zoneGo = zoneT.gameObject;
        else
        {
            zoneGo = new GameObject(ZoneName);
            Undo.RegisterCreatedObjectUndo(zoneGo, ZoneName);
            zoneGo.transform.SetParent(viewsRoot, false);
            zoneGo.transform.SetPositionAndRotation(root.transform.TransformPoint(new Vector3(0f, 0.65f, 0f)), root.transform.rotation);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.75f, 1.4f, 0.6f);
        }
        var zone = zoneGo.GetComponent<FocusZone>();
        if (zone == null) zone = Undo.AddComponent<FocusZone>(zoneGo);
        Undo.RecordObject(zone, "Focus");
        zone.view = view;
        zone.backToOrigin = true;
        EditorUtility.SetDirty(zone);

        // Tuşlar (collider'lar her seferinde mesh'e göre yeniden boyutlanır: model yeniden üretilince tuşlar kayabilir)
        var keys = new GridKey[GridCodePanel.Columns * GridCodePanel.Rows];
        for (int i = 0; i < keys.Length; i++)
        {
            Transform t = root.transform.Find("Tus_" + GridCodePanel.CellName(i));
            if (t == null)
            {
                error = $"Modelde Tus_{GridCodePanel.CellName(i)} yok; OBJ'yi yeniden üretin.";
                return false;
            }
            var col = t.GetComponent<BoxCollider>();
            if (col == null) col = Undo.AddComponent<BoxCollider>(t.gameObject);
            Mesh mesh = t.GetComponent<MeshFilter>() != null ? t.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh != null)
            {
                Undo.RecordObject(col, "Collider");
                col.center = mesh.bounds.center;
                col.size = mesh.bounds.size;
            }
            var key = t.GetComponent<GridKey>();
            if (key == null) key = Undo.AddComponent<GridKey>(t.gameObject);
            Undo.RecordObject(key, "Tus");
            key.panel = panel;
            key.index = i;
            key.onlyInView = view;
            EditorUtility.SetDirty(key);
            keys[i] = key;
        }
        panel.keys = keys;
        EditorUtility.SetDirty(panel);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Undo.CollapseUndoOperations(group);
        return true;
    }

    // ---------------------------------------------------------------- Model + malzemeler

    private static bool SetupModel(out GameObject model, out string error)
    {
        error = null;
        model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (model == null || importer == null)
        {
            error = $"{ModelPath} yok. Önce: python Tools/generate_grid_console.py";
            return false;
        }

        if (!AssetDatabase.IsValidFolder(MatDir))
            AssetDatabase.CreateFolder("Assets/Materials", "IzgaraKonsolu");
        Material key = GlowMaterial("IzgaraTus", new Color(0.78f, 0.79f, 0.78f), 0.35f);

        bool changed = false;
        changed |= Remap(importer, "Izg_Tus", key);
        if (changed)
        {
            importer.SaveAndReimport();
            model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        }
        return true;
    }

    private static bool Remap(ModelImporter importer, string name, Material mat)
    {
        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
        if (importer.GetExternalObjectMap().TryGetValue(id, out Object current) && current == mat) return false;
        importer.AddRemap(id, mat);
        return true;
    }

    private static Material GlowMaterial(string name, Color baseColor, float smoothness)
    {
        string path = $"{MatDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool create = mat == null;
        if (create)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
        }
        // URP'nin malzeme doğrulaması siyah emisyonda _EMISSION'ı kapatır; MaterialPropertyBlock'la yakılabilmesi için
        // emisyon görünmeyecek kadar küçük ama sıfır değil
        mat.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f));
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        if (create) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- Görünüşler

    private static bool InActiveScene(Component c) => c.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene();

    private static System.Collections.Generic.IEnumerable<CameraView> Views()
    {
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
            if (InActiveScene(v)) yield return v;
    }

    private static Transform FindViewsRoot()
    {
        foreach (CameraView v in Views())
            if (!v.IsFocusView && v.transform.parent != null) return v.transform.parent;
        return new GameObject("CameraViews").transform;
    }

    private static CameraView FindView(string name)
    {
        foreach (CameraView v in Views())
            if (v.name == name) return v;
        return null;
    }

    // Panele en çok önden bakan oda görünüşü (bakış yönü panel normalinin tersine en yakın)
    private static CameraView BestRoomView(Vector3 panelNormal)
    {
        CameraView best = null;
        float bestScore = float.MinValue;
        foreach (CameraView v in Views())
        {
            if (v.IsFocusView) continue;
            Vector3 fwd = CameraViewTools.Flat(v.transform.forward);
            float score = Vector3.Dot(fwd, -CameraViewTools.Flat(panelNormal));
            if (score > bestScore) { bestScore = score; best = v; }
        }
        return best;
    }
}
