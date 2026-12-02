using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hospital Escape > Bulmaca > Seçili Lambayı UV Lambası Yap: vendored duvar lambasını (ithappy medical_equipment_036:
/// iki uç başlık + ortada dolu difüzör) <see cref="UvLamp"/>'a çevirir. Difüzör menteşesi arka alt kenarında
/// (duvar dibinde) olan bir kapak olur, içine LowPolyUvLampParts'tan yansıtıcı, duy ve iki ampul (sarı + pasif UV)
/// konur; mor nokta ışık, lambanın yakın planı (View_Odak_UvLamba), duvardaki UV sembolleri
/// (UvSemboller, HospitalEscape/UvMurekkep) ve onlara bakan View_Odak_UvSemboller kurulur. Orijinal pasif kalır,
/// yeni kök ve semboller duvarın attachedObjects'ine eklenir.
/// Yeniden çalıştırılabilir: var olan kök ve semboller yeniden kurulur, görünüşlere dokunulmaz (açıları korunur).
/// Sembollerin yerleşimi Tools/generate_uv_symbols.py'deki duvar ölçüleriyle aynıdır (Scene06 kuzey duvarı).
/// </summary>
public static class UvLampBuilder
{
    private const string Menu = "Hospital Escape/Bulmaca/";
    private const string Folder = "Assets/Models/UvLamba";
    private const string PartsPath = "Assets/Models/LowPolyUvLampParts.obj";
    private const string SymbolsTexture = "Assets/Textures/UvSemboller.png";
    private const string RootSuffix = "_UvLamba";
    private const string SymbolsName = "UvSemboller";
    private const string FocusViewName = "View_Odak_UvLamba";
    private const string WallViewName = "View_Odak_UvSemboller";

    // generate_uv_symbols.py ile aynı: duvardaki dörtgen (metre); merkez y, lambanın x'i
    private static readonly Vector2 SymbolsSize = new Vector2(3.2f, 2.15f);
    private const float SymbolsCenterY = 2.075f;
    private const float BulbScale = 1.3f;

    [MenuItem(Menu + "Seçili Lambayı UV Lambası Yap")]
    private static void BuildSelected()
    {
        GameObject go = Selection.activeGameObject;
        if (!Build(go, out string error)) EditorUtility.DisplayDialog("UV Lambası", error, "Tamam");
    }

    [MenuItem(Menu + "Seçili Lambayı UV Lambası Yap", true)]
    private static bool BuildSelectedValidate() => Selection.activeGameObject != null;

    public static bool Build(GameObject original, out string error)
    {
        error = null;
        var mf = original != null ? original.GetComponent<MeshFilter>() : null;
        var mr = original != null ? original.GetComponent<MeshRenderer>() : null;
        if (mf == null || mf.sharedMesh == null || mr == null)
        {
            error = "Tek mesh'li bir duvar lambası seçin (ör. medical_equipment_036).";
            return false;
        }
        if (!OpenableClosetBuilder.TryReadMesh(mf.sharedMesh, out Vector3[] v, out Vector2[] uv, out int[] tri) ||
            !OpenableClosetBuilder.TryReadNormals(mf.sharedMesh, out Vector3[] n))
        {
            error = "Mesh verisi şu an okunamadı; birkaç saniye sonra tekrar deneyin.";
            return false;
        }
        GameObject partsModel = AssetDatabase.LoadAssetAtPath<GameObject>(PartsPath);
        if (partsModel == null)
        {
            error = PartsPath + " yok. Önce: python Tools/generate_uv_lamp.py";
            return false;
        }

        // ---- Difüzörü (en geniş parça) uç başlıklardan ayır
        List<List<int>> parts = SplitParts(v, tri);
        int diffuserIndex = 0;
        float widest = -1f;
        for (int i = 0; i < parts.Count; i++)
        {
            float w = PartBounds(v, parts[i]).size.x;
            if (w > widest) { widest = w; diffuserIndex = i; }
        }
        var bodyTris = new List<int>();
        for (int i = 0; i < parts.Count; i++)
            if (i != diffuserIndex) bodyTris.AddRange(parts[i]);
        Bounds diffuserBounds = PartBounds(v, parts[diffuserIndex]);

        EnsureFolder(Folder);
        string meshName = mf.sharedMesh.name;
        Mesh bodyMesh = OpenableClosetBuilder.SaveOrReplaceMesh(SubMesh(meshName + "_Govde", v, uv, n, bodyTris), $"{Folder}/{meshName}_Govde.asset");
        Mesh coverMesh = OpenableClosetBuilder.SaveOrReplaceMesh(SubMesh(meshName + "_Kapak", v, uv, n, parts[diffuserIndex]), $"{Folder}/{meshName}_Kapak.asset");

        Material palette = mr.sharedMaterial;
        Material diffuserMat = LitMaterial($"{Folder}/UvLamba_Difuzor.mat", palette != null ? palette.mainTexture : null, Color.white, 0.4f);
        Material glassMat = LitMaterial($"{Folder}/UvLamba_AmpulCam.mat", null, new Color(0.97f, 0.96f, 0.9f), 0.85f);
        Material symbolsMat = SymbolsMaterial($"{Folder}/UvSemboller.mat");

        // ---- Eski kurulumu temizle (görünüşler kalır)
        Transform parent = original.transform.parent;
        Transform oldRoot = parent != null ? parent.Find(original.name + RootSuffix) : null;
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot.gameObject);
        Transform oldSymbols = parent != null ? parent.Find(SymbolsName) : null;
        if (oldSymbols != null) Undo.DestroyObjectImmediate(oldSymbols.gameObject);

        // ---- Kök
        var root = new GameObject(original.name + RootSuffix);
        Undo.RegisterCreatedObjectUndo(root, "UV Lambası");
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
        root.transform.localScale = original.transform.localScale;
        root.transform.SetSiblingIndex(original.transform.GetSiblingIndex() + 1);

        Bounds all = mf.sharedMesh.bounds;
        var box = root.AddComponent<BoxCollider>();
        box.center = all.center;
        box.size = all.size + new Vector3(0.06f, 0.08f, 0.04f);

        AddMesh(root.transform, "Govde", bodyMesh, mr.sharedMaterials, Vector3.zero, ShadowCastingMode.On);

        // Kapak: menteşe difüzörün arka alt kenarında (duvar dibi), yerel X ekseni
        Vector3 hingePoint = new Vector3(diffuserBounds.center.x, diffuserBounds.min.y, diffuserBounds.min.z);
        var hinge = new GameObject("Kapak_Mentese").transform;
        hinge.SetParent(root.transform, false);
        hinge.localPosition = hingePoint;
        MeshRenderer coverRenderer = AddMesh(hinge, "Kapak", coverMesh, new[] { diffuserMat }, -hingePoint, ShadowCastingMode.On);

        // İç parçalar
        Mesh reflector = FindPartMesh(partsModel, "Yansitici", out Material[] reflectorMats);
        Mesh socket = FindPartMesh(partsModel, "Duy", out Material[] socketMats);
        Mesh bulb = FindPartMesh(partsModel, "Ampul", out Material[] bulbMats);
        if (reflector == null || socket == null || bulb == null)
        {
            error = PartsPath + " içinde Yansitici / Duy / Ampul grupları bulunamadı.";
            Undo.DestroyObjectImmediate(root);
            return false;
        }
        AddMesh(root.transform, "Yansitici", reflector, reflectorMats, Vector3.zero, ShadowCastingMode.Off);
        AddMesh(root.transform, "Duy", socket, socketMats, Vector3.zero, ShadowCastingMode.Off);

        int glassIndex = 0;
        var bulbMaterials = new Material[bulbMats.Length];
        for (int i = 0; i < bulbMats.Length; i++)
        {
            bool glass = bulbMats[i] != null && bulbMats[i].name.Contains("Cam");
            if (glass) glassIndex = i;
            bulbMaterials[i] = glass ? glassMat : bulbMats[i];
        }
        var seat = new Vector3(0f, 0f, 0.022f);
        Transform oldBulb = AddMesh(root.transform, "Ampul_Sari", bulb, bulbMaterials, seat, ShadowCastingMode.Off).transform;
        Transform uvBulb = AddMesh(root.transform, "Ampul_Uv", bulb, bulbMaterials, seat, ShadowCastingMode.Off).transform;
        uvBulb.gameObject.SetActive(false);
        oldBulb.localScale = uvBulb.localScale = Vector3.one * BulbScale; // yakın planda seçilsin

        // Mor ışık: lambanın önünde, kısa menzilli, gölgesiz
        var lightGo = new GameObject("UvIsik");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, -0.3f, 0.55f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.55f, 0.25f, 1f);
        light.intensity = 0.7f;
        light.range = 3f;
        light.shadows = LightShadows.None;
        light.enabled = false; // UvLamp yakar; editörde odayı morartmasın

        // ---- Duvardaki semboller
        Vector3 lampForward = root.transform.forward; // lambanın odaya bakan yüzü
        Vector3 wallPoint = root.transform.position;
        if (Physics.Raycast(root.transform.TransformPoint(all.center), -lampForward, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore))
            wallPoint = hit.point;
        var symbols = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Undo.RegisterCreatedObjectUndo(symbols, "UV Sembolleri");
        symbols.name = SymbolsName;
        Object.DestroyImmediate(symbols.GetComponent<Collider>());
        symbols.transform.SetParent(parent, false);
        Vector3 center = new Vector3(wallPoint.x, SymbolsCenterY, wallPoint.z) + lampForward * 0.004f;
        symbols.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-lampForward, Vector3.up));
        symbols.transform.localScale = new Vector3(SymbolsSize.x, SymbolsSize.y, 1f);
        var symbolsRenderer = symbols.GetComponent<MeshRenderer>();
        symbolsRenderer.sharedMaterial = symbolsMat;
        symbolsRenderer.shadowCastingMode = ShadowCastingMode.Off;
        symbolsRenderer.receiveShadows = false;
        symbolsRenderer.lightProbeUsage = LightProbeUsage.Off;

        // ---- Duvarla birlikte gizlensin
        HideableWall wall = FindWall(original, hit.collider);
        if (wall != null)
        {
            Undo.RecordObject(wall, "HideableWall");
            wall.attachedObjects.RemoveAll(o => o == null || o == original);
            if (!wall.attachedObjects.Contains(root)) wall.attachedObjects.Add(root);
            if (!wall.attachedObjects.Contains(symbols)) wall.attachedObjects.Add(symbols);
            EditorUtility.SetDirty(wall);
        }

        // ---- Görünüşler
        CameraRig rigInScene = Object.FindAnyObjectByType<CameraRig>();
        Camera cam = rigInScene != null ? rigInScene.GetComponent<Camera>() : Camera.main;
        Transform viewsRoot = FindViewsRoot();
        CameraView roomView = BestRoomView(lampForward);

        Quaternion facing = Quaternion.LookRotation(-lampForward, Vector3.up);
        CameraView focus = FindView(FocusViewName);
        if (focus == null && cam != null)
        {
            Quaternion rot = facing * Quaternion.Euler(-10f, 15f, 0f);
            Vector3 target = root.transform.TransformPoint(all.center) + Vector3.down * 0.08f;
            focus = CameraViewTools.CreateView(FocusViewName, viewsRoot, target - rot * Vector3.forward * 2.5f, rot, cam, 0.36f, root.transform, 0);
            focus.back = roomView;
        }
        CameraView wallView = FindView(WallViewName);
        if (wallView == null && cam != null)
        {
            Quaternion rot = facing * Quaternion.Euler(3f, 0f, 0f);
            var b = new Bounds(center, new Vector3(SymbolsSize.x, SymbolsSize.y, 0.01f));
            float size = CameraViewTools.FitOrthoSize(b, rot, cam.aspect > 0 ? cam.aspect : 16f / 9f) * 1.06f;
            wallView = CameraViewTools.CreateView(WallViewName, viewsRoot, center - rot * Vector3.forward * 3.4f, rot, cam, size, symbols.transform, 0);
            wallView.back = roomView;
        }

        // ---- Bileşen
        var lamp = root.AddComponent<UvLamp>();
        lamp.focusView = focus;
        lamp.wallView = wallView;
        lamp.coverHinge = hinge;
        lamp.diffuser = coverRenderer;
        lamp.oldBulb = oldBulb;
        lamp.uvBulb = uvBulb;
        lamp.bulbSeat = seat;
        lamp.bulbGlassIndex = glassIndex;
        lamp.uvLight = light;
        lamp.symbols = new Renderer[] { symbolsRenderer };

        Undo.RecordObject(original, "Orijinali kapat");
        original.SetActive(false);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        return true;
    }

    // ---------------------------------------------------------------- Mesh

    // Konumu paylaşan köşeler üzerinden bağlı üçgen grupları (üçgen başlangıç indisleri)
    private static List<List<int>> SplitParts(Vector3[] v, int[] tri)
    {
        int count = v.Length;
        var parent = new int[count];
        for (int i = 0; i < count; i++) parent[i] = i;
        int Find(int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }
        var byPos = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < count; i++)
        {
            Vector3Int key = Vector3Int.RoundToInt(v[i] * 10000f);
            if (byPos.TryGetValue(key, out int j)) parent[Find(i)] = Find(j);
            else byPos[key] = i;
        }
        for (int t = 0; t < tri.Length; t += 3)
        {
            parent[Find(tri[t])] = Find(tri[t + 1]);
            parent[Find(tri[t + 1])] = Find(tri[t + 2]);
        }
        var groups = new Dictionary<int, List<int>>();
        for (int t = 0; t < tri.Length; t += 3)
        {
            int r = Find(tri[t]);
            if (!groups.TryGetValue(r, out List<int> list)) groups[r] = list = new List<int>();
            list.Add(tri[t]); list.Add(tri[t + 1]); list.Add(tri[t + 2]);
        }
        return new List<List<int>>(groups.Values);
    }

    private static Bounds PartBounds(Vector3[] v, List<int> idx)
    {
        var b = new Bounds(v[idx[0]], Vector3.zero);
        foreach (int i in idx) b.Encapsulate(v[i]);
        return b;
    }

    private static Mesh SubMesh(string name, Vector3[] v, Vector2[] uv, Vector3[] n, List<int> idx)
    {
        var remap = new Dictionary<int, int>();
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        foreach (int i in idx)
        {
            if (!remap.TryGetValue(i, out int k))
            {
                k = verts.Count;
                remap[i] = k;
                verts.Add(v[i]);
                uvs.Add(uv.Length > i ? uv[i] : Vector2.zero);
                if (n.Length > i) norms.Add(n[i]);
            }
            tris.Add(k);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        if (norms.Count == verts.Count) mesh.SetNormals(norms);
        else mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static MeshRenderer AddMesh(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 localPos, ShadowCastingMode shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = shadows;
        return r;
    }

    private static Mesh FindPartMesh(GameObject model, string group, out Material[] mats)
    {
        foreach (MeshFilter f in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.name != group) continue;
            mats = f.GetComponent<MeshRenderer>().sharedMaterials;
            return f.sharedMesh;
        }
        mats = null;
        return null;
    }

    // ---------------------------------------------------------------- Malzemeler

    private static Material LitMaterial(string path, Texture baseMap, Color color, float smoothness)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material SymbolsMaterial(string path)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("HospitalEscape/UvMurekkep"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SymbolsTexture));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- Sahne

    private static HideableWall FindWall(GameObject original, Collider hitCollider)
    {
        foreach (HideableWall w in Object.FindObjectsByType<HideableWall>(FindObjectsInactive.Include))
            if (w.attachedObjects.Contains(original)) return w;
        return hitCollider != null ? hitCollider.GetComponentInParent<HideableWall>() : original.GetComponentInParent<HideableWall>();
    }

    private static Transform FindViewsRoot()
    {
        var go = GameObject.Find("CameraViews");
        if (go != null) return go.transform;
        var any = Object.FindAnyObjectByType<CameraView>();
        return any != null ? any.transform.parent : null;
    }

    private static CameraView FindView(string name)
    {
        foreach (CameraView cv in Object.FindObjectsByType<CameraView>(FindObjectsInactive.Include))
            if (cv.name == name) return cv;
        return null;
    }

    // Duvara en dik bakan oda görünüşü (odak görünüşlerinin varsayılan Geri'si; oyunda tıklanan görünüş olur)
    private static CameraView BestRoomView(Vector3 lampForward)
    {
        CameraView best = null;
        float bestDot = 0f;
        foreach (CameraView cv in Object.FindObjectsByType<CameraView>(FindObjectsInactive.Include))
        {
            if (cv.back != null) continue;
            float d = Vector3.Dot(cv.transform.forward, -lampForward);
            if (d > bestDot) { bestDot = d; best = cv; }
        }
        return best;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}

