using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// <b>Hospital Escape > Bulmaca > Tablo Bulmacası Kur</b>: Tools/generate_photo_puzzle.py'nin ürettiği çerçeve ve
/// beş fotoğraf parçasından (Assets/Models/FotoBulmacasi/) Scene01'in tablo bulmacasını kurar:
/// <list type="bullet">
/// <item>malzemeler (<c>Materials/</c>; parçaların ön/arka yüzü Foto_Tatil'in dokuları) ve
/// <c>Tablo_Parca_1..5.prefab</c> (<see cref="Pickup"/>, itemId <c>foto_parca_n</c>; pivot parçanın ortası,
/// mesh <c>Gorsel</c> child'ında kaydırılmış),</item>
/// <item>duvarda <c>MainRoom/Tablo_Bulmacasi</c> (<see cref="PhotoFramePuzzle"/>, pasif <c>Parcalar/Parca_n</c>
/// yuvaları, inceleme için <c>Inceleme</c> child'ında <see cref="Inspectable"/>), duvarın <c>attachedObjects</c>'ine
/// eklenir,</item>
/// <item>önden bakan <c>View_Odak_Tablo</c>,</item>
/// <item>parçalar <c>MainRoom/Table/Tablo_Parca_n</c> olarak masalara dağıtılır.</item>
/// </list>
/// Yeniden çalıştırmak prefab'ları ve çerçeveyi yeniden kurar; var olan görünüşe ve masadaki parçaların konumlarına
/// dokunmaz (elle ayarlanan açı ve yerler korunur). Python script'i yeniden çalıştırınca bunu da çalıştır.
/// </summary>
public static class PhotoFrameBuilder
{
    public const string Folder = "Assets/Models/FotoBulmacasi";
    private const string MatFolder = Folder + "/Materials";
    private const string PhotoFront = "Assets/Models/Fotograflar/Foto_Tatil_Front.png";
    private const string PhotoBack = "Assets/Models/Fotograflar/Foto_Tatil_Back.png";

    public const int PieceCount = 5;
    public const string FrameName = "Tablo_Bulmacasi";
    public const string ViewName = "View_Odak_Tablo";

    // Duvarda: doğu duvarının (walls_20) iç yüzü x = 2.40, saatin altında, yatağın üstünde
    private static readonly Vector3 FramePosition = new Vector3(2.40f, 1.85f, -0.30f);
    private static readonly Quaternion FrameRotation = Quaternion.Euler(0f, -90f, 0f); // ön (+Z) -> -X (odaya)

    // Parça yuvası (generate_photo_puzzle.py: IC_Z + PIECE_THICK/2)
    private static readonly Vector3 SeatPosition = new Vector3(0f, 0f, 0.0096f);
    private static readonly Quaternion SeatRotation = Quaternion.Euler(-90f, 180f, 0f);

    // Masalardaki yerler (dünya; y masanın üstü) ve Y açısı
    private static readonly (Vector3 pos, float yaw)[] PiecePlaces =
    {
        (new Vector3(-1.05f, 0.8406f, -0.02f), 25f),     // 1 sol üst — orta masa
        (new Vector3(-1.58f, 0.8406f, 0.00f), -40f),     // 2 sağ üst — orta masa, sol uç
        (new Vector3(-0.62f, 0.8406f, -0.95f), 110f),    // 3 sol alt — sağ masa
        (new Vector3(-1.40f, 0.8406f, -1.62f), 200f),    // 4 orta alt — sol masa (klavye ile yazıcı arası)
        (new Vector3(-0.30f, 0.8406f, -1.72f), 70f),     // 5 sağ alt — sağ masa
    };

    public static string ItemId(int i) => $"foto_parca_{i + 1}";
    public static string PiecePrefabPath(int i) => $"{Folder}/Tablo_Parca_{i + 1}.prefab";

    [MenuItem("Hospital Escape/Bulmaca/Tablo Bulmacası Kur")]
    private static void BuildMenu()
    {
        if (!Build(out string error))
            EditorUtility.DisplayDialog("Tablo Bulmacası", error, "Tamam");
    }

    public static bool Build(out string error)
    {
        error = null;
        var mats = BuildMaterials();
        if (mats == null)
        {
            error = $"Modeller bulunamadı ({Folder}). Önce: python Tools/generate_photo_puzzle.py";
            return false;
        }

        var pieceMeshes = new Mesh[PieceCount];
        var pieceMats = new Material[PieceCount][];
        for (int i = 0; i < PieceCount; i++)
        {
            pieceMeshes[i] = LoadMesh($"{Folder}/Tablo_Parca_{i + 1}.obj", out Material[] imported);
            if (imported != null) pieceMats[i] = MapMaterials(imported, mats);
            if (pieceMeshes[i] == null)
            {
                error = $"Parça modeli yok: Tablo_Parca_{i + 1}.obj";
                return false;
            }
        }
        for (int i = 0; i < PieceCount; i++) BuildPiecePrefab(i, pieceMeshes[i], pieceMats[i]);
        AssetDatabase.SaveAssets();

        GameObject room = GameObject.Find("MainRoom");
        var rig = Object.FindAnyObjectByType<CameraRig>();
        if (room == null || rig == null)
        {
            error = "Prefab'lar yazıldı, ama açık sahnede MainRoom ya da CameraRig yok; sahne kurulmadı.";
            return false;
        }

        Undo.SetCurrentGroupName("Tablo Bulmacası Kur");
        int group = Undo.GetCurrentGroup();

        // --- Çerçeve
        Transform old = room.transform.Find(FrameName);
        Vector3 pos = FramePosition;
        Quaternion rot = FrameRotation;
        if (old != null)
        {
            pos = old.position;
            rot = old.rotation;
            RemoveFromWalls(old.gameObject);
            Undo.DestroyObjectImmediate(old.gameObject);
        }

        var frame = new GameObject(FrameName);
        Undo.RegisterCreatedObjectUndo(frame, FrameName);
        frame.transform.SetParent(room.transform, false);
        frame.transform.SetPositionAndRotation(pos, rot);

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/Tablo_Cerceve.obj");
        if (model == null)
        {
            error = "Tablo_Cerceve.obj yok.";
            return false;
        }
        var bounds = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
        {
            var part = new GameObject(mf.name);
            part.transform.SetParent(frame.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterials = MapMaterials(mf.GetComponent<MeshRenderer>().sharedMaterials, mats);
            if (mf.name == "Aski") mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (first) { bounds = mf.sharedMesh.bounds; first = false; }
            else bounds.Encapsulate(mf.sharedMesh.bounds);
        }
        var box = frame.AddComponent<BoxCollider>();
        box.center = new Vector3(bounds.center.x, bounds.center.y, bounds.size.z / 2f);
        box.size = new Vector3(bounds.size.x, bounds.size.y, Mathf.Max(bounds.max.z, 0.02f));

        var slotsRoot = new GameObject("Parcalar").transform;
        slotsRoot.SetParent(frame.transform, false);
        var puzzle = frame.AddComponent<PhotoFramePuzzle>();
        puzzle.slots = new PhotoFramePuzzle.Slot[PieceCount];
        for (int i = 0; i < PieceCount; i++)
        {
            var v = new GameObject($"Parca_{i + 1}");
            v.transform.SetParent(slotsRoot, false);
            v.transform.localPosition = SeatPosition;
            v.transform.localRotation = SeatRotation;
            v.AddComponent<MeshFilter>().sharedMesh = pieceMeshes[i];
            v.AddComponent<MeshRenderer>().sharedMaterials = pieceMats[i];
            v.SetActive(false);
            puzzle.slots[i] = new PhotoFramePuzzle.Slot { itemId = ItemId(i), visual = v.transform };
        }
        puzzle.frameDepth = bounds.max.z;

        var inspGo = new GameObject("Inceleme");
        inspGo.transform.SetParent(frame.transform, false);
        var insp = inspGo.AddComponent<Inspectable>();
        foreach (Collider c in inspGo.GetComponents<Collider>()) Object.DestroyImmediate(c);
        insp.displayName = "Tablo";
        insp.visualRoot = frame.transform;
        insp.startView = Inspectable.StartView.Ozel;
        insp.inspectRotation = Vector3.zero;   // arka yüz (kod) kameraya; çevirince resim
        insp.rotationAxes = Inspectable.RotationAxes.Serbest;
        puzzle.inspectable = insp;

        // --- Duvar
        HideableWall wall = NearestWall(frame.transform.position);
        if (wall != null)
        {
            Undo.RecordObject(wall, "attachedObjects");
            wall.attachedObjects.RemoveAll(o => o == null);
            if (!wall.attachedObjects.Contains(frame)) wall.attachedObjects.Add(frame);
            EditorUtility.SetDirty(wall);
        }

        // --- Odak görünüşü
        Camera cam = rig.GetComponent<Camera>();
        CameraView view = null;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (v.name == ViewName) view = v;
        if (view == null)
        {
            Vector3 face = frame.transform.forward;
            Vector3 target = frame.transform.position + face * 0.1f;
            Quaternion look = Quaternion.LookRotation(-face) * Quaternion.Euler(6f, 0f, 0f);
            Transform viewsRoot = rig.startView != null ? rig.startView.transform.parent : null;
            CameraView back = BestRoomView(frame.transform.position);
            view = CameraViewTools.CreateView(ViewName, viewsRoot, target - look * Vector3.forward * 1.3f, look, cam,
                0.3f, frame.transform, 0);
            view.back = back;
        }
        puzzle.focusView = view;

        // --- Masalardaki parçalar
        Transform table = room.transform.Find("Table");
        Transform piecesParent = table != null ? table : room.transform;
        for (int i = 0; i < PieceCount; i++)
        {
            string n = $"Tablo_Parca_{i + 1}";
            Transform existing = piecesParent.Find(n);
            Vector3 p = PiecePlaces[i].pos;
            Quaternion r = Quaternion.Euler(0f, PiecePlaces[i].yaw, 0f);
            if (existing != null)
            {
                p = existing.position;
                r = existing.rotation;
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PiecePrefabPath(i));
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, piecesParent);
            Undo.RegisterCreatedObjectUndo(inst, n);
            inst.name = n;
            inst.transform.SetPositionAndRotation(p, r);
        }

        EditorSceneManager.MarkSceneDirty(frame.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = frame;
        Debug.Log($"[Tablo] Kuruldu: {frame.name} (duvar: {(wall != null ? wall.name : "yok")}), görünüş {view.name}, " +
                  $"{PieceCount} parça masalarda.", frame);
        return true;
    }

    // ---------------------------------------------------------------- Parça prefab'ı

    private static void BuildPiecePrefab(int i, Mesh mesh, Material[] materials)
    {
        var go = new GameObject($"Tablo_Parca_{i + 1}");
        try
        {
            Bounds b = mesh.bounds;
            var vis = new GameObject("Gorsel");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localPosition = new Vector3(-b.center.x, 0f, -b.center.z);
            vis.AddComponent<MeshFilter>().sharedMesh = mesh;
            vis.AddComponent<MeshRenderer>().sharedMaterials = materials;

            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(b.size.x, 0.006f, b.size.z);

            var pickup = go.AddComponent<Pickup>();
            pickup.itemId = ItemId(i);
            pickup.displayName = "Fotoğraf Parçası";
            pickup.startView = Inspectable.StartView.Ozel;
            pickup.inspectRotation = new Vector3(-90f, 0f, 0f);
            pickup.rotationAxes = Inspectable.RotationAxes.Serbest;

            PrefabUtility.SaveAsPrefabAsset(go, PiecePrefabPath(i));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    // ---------------------------------------------------------------- Malzemeler

    private static Dictionary<string, Material> BuildMaterials()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/Tablo_Cerceve.obj") == null) return null;
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder(Folder, "Materials");

        return new Dictionary<string, Material>
        {
            ["Parca_Front"] = TextureMaterial("Tablo_Parca_On", PhotoFront, 0.55f),
            ["Parca_Back"] = TextureMaterial("Tablo_Parca_Arka", PhotoBack, 0.08f),
            ["Parca_Edge"] = ColorMaterial("Tablo_Parca_Kenar", new Color32(204, 194, 174, 255), 0.05f),
            ["Tablo_Ic"] = TextureMaterial("Tablo_Ic", $"{Folder}/Tablo_Ic.png", 0.05f),
            ["Tablo_Arka"] = TextureMaterial("Tablo_Arka", $"{Folder}/Tablo_Arka.png", 0.05f),
            ["Tablo_Ahsap"] = ColorMaterial("Tablo_Ahsap", new Color32(74, 44, 26, 255), 0.45f),
            ["Tablo_AhsapIc"] = ColorMaterial("Tablo_AhsapIc", new Color32(46, 29, 18, 255), 0.2f),
            ["Tablo_Tel"] = ColorMaterial("Tablo_Tel", new Color32(150, 150, 142, 255), 0.6f, 0.8f),
        };
    }

    private static Material[] MapMaterials(Material[] imported, Dictionary<string, Material> mats)
    {
        var result = new Material[imported.Length];
        for (int k = 0; k < imported.Length; k++)
        {
            string n = imported[k] != null ? imported[k].name : "";
            result[k] = mats.TryGetValue(n, out Material m) ? m : imported[k];
        }
        return result;
    }

    private static Material TextureMaterial(string matName, string texPath, float smoothness)
    {
        if (AssetImporter.GetAtPath(texPath) is TextureImporter ti &&
            (ti.anisoLevel != 4 || ti.wrapMode != TextureWrapMode.Clamp))
        {
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        Material mat = LoadOrCreate(matName);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material ColorMaterial(string matName, Color color, float smoothness, float metallic = 0f)
    {
        Material mat = LoadOrCreate(matName);
        mat.SetTexture("_BaseMap", null);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreate(string matName)
    {
        string path = $"{MatFolder}/{matName}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = matName };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static Mesh LoadMesh(string path, out Material[] materials)
    {
        materials = null;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var mf = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
        if (mf == null) return null;
        materials = mf.GetComponent<MeshRenderer>().sharedMaterials;
        return mf.sharedMesh;
    }

    private static HideableWall NearestWall(Vector3 p)
    {
        HideableWall best = null;
        float bestD = float.MaxValue;
        foreach (HideableWall w in Object.FindObjectsByType<HideableWall>())
        {
            var col = w.GetComponent<Collider>();
            if (col == null) continue;
            float d = Vector3.Distance(col.bounds.ClosestPoint(p), p); // duvarların MeshCollider'ı konveks değil
            if (d < bestD) { bestD = d; best = w; }
        }
        return bestD < 0.3f ? best : null;
    }

    private static void RemoveFromWalls(GameObject go)
    {
        foreach (HideableWall w in Object.FindObjectsByType<HideableWall>())
        {
            if (w.attachedObjects == null || !w.attachedObjects.Contains(go)) continue;
            Undo.RecordObject(w, "attachedObjects");
            w.attachedObjects.RemoveAll(o => o == go);
            EditorUtility.SetDirty(w);
        }
    }

    // Tabloya en çok önden bakan oda görünüşü
    private static CameraView BestRoomView(Vector3 target)
    {
        CameraView best = null;
        float bestScore = float.MinValue;
        foreach (CameraView v in Object.FindObjectsByType<CameraView>())
        {
            if (v.IsFocusView) continue;
            float score = Vector3.Dot(CameraViewTools.Flat(v.transform.forward),
                CameraViewTools.Flat(target - v.transform.position));
            if (score > bestScore) { bestScore = score; best = v; }
        }
        return best;
    }
}
