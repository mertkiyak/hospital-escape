using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Scene07'deki raf kitaplarını <see cref="BookShelfPuzzle"/>'a çevirir: her kitabı sırt yüzünde pivotlu bir nesneye alır,
/// sırtına panoramanın kendi dilimini koyar, masadaki MedBook'u toplanabilir yapar, rafa yakın plan görünüş ve ipucu notu
/// ekler. Sırt resmi Tools/generate_book_spines.py ile üretilir; CorrectOrder ikisinde de aynı olmalı.
/// </summary>
public static class BookShelfPuzzleBuilder
{
    private const string OutDir = "Assets/Models/KitapBulmacasi";
    private const string ArtPath = "Assets/Textures/KitapSirtlari.png";
    private const string ArtMaterialPath = "Assets/Materials/KitapSirtlari.mat";
    private const string PaperMaterialPath = "Assets/Materials/IpucuNotu.mat";

    private const string MedBookName = "MedBook";
    private const float ArtHeight = 0.33f;

    // Rafın iç tabanının ortası (x: -2.378..-1.320, zemin 1.284) ve kitap sırtlarının düzlemi
    private static readonly Vector3 RowCenter = new Vector3(-1.849f, 1.284f, -1.90f);

    // Doğru sıra, odadan bakınca soldan sağa
    private static readonly string[] CorrectOrder =
        { "Book_4", "Book_8", "Book_1", "Book_5", MedBookName, "Book_2", "Book_10", "Book_9", "Book_3", "Book_7" };

    // Başlangıç: sahnedeki eski dizilime yakın; hiçbir kitap yerinde, hiçbir komşu doğru değil
    private static readonly int[] StartOrder = { 6, 0, 8, 5, 2, 4, 3, 9, 1, 7 };

    // Masanın altındaki güvenlik kasasının kodu (SafeBuilder, 4826).
    private const string NoteText = "<b>4826</b>";

    [MenuItem("Hospital Escape/Bulmaca/Kitap Bulmacası Kur")]
    public static void Build()
    {
        if (Object.FindAnyObjectByType<BookShelfPuzzle>(FindObjectsInactive.Include) != null)
        {
            EditorUtility.DisplayDialog("Kitap Bulmacası", "Bu sahnede zaten kurulu.", "Tamam");
            return;
        }

        Transform room = GameObject.Find("MainRoom")?.transform;
        Transform deskBook = room != null ? room.Find(MedBookName) : null;
        CameraView shelfView = GameObject.Find("CameraViews/View_Odak_Kitaplik")?.GetComponent<CameraView>();
        CameraView deskView = GameObject.Find("CameraViews/View_Odak_Masa")?.GetComponent<CameraView>();
        HideableWall wall = room != null ? room.Find("Walls_094")?.GetComponent<HideableWall>() : null;
        Camera cam = GameObject.Find("Camera")?.GetComponent<Camera>();
        if (deskBook == null || shelfView == null || deskView == null || wall == null || cam == null)
        {
            EditorUtility.DisplayDialog("Kitap Bulmacası",
                "Scene07 nesneleri bulunamadı (MainRoom/MedBook, View_Odak_Kitaplik, View_Odak_Masa, Walls_094, Camera).", "Tamam");
            return;
        }

        foreach (string bookName in CorrectOrder)
        {
            if (room.Find(bookName) != null) continue;
            EditorUtility.DisplayDialog("Kitap Bulmacası", $"MainRoom/{bookName} bulunamadı.", "Tamam");
            return;
        }

        Undo.SetCurrentGroupName("Kitap Bulmacası Kur");
        int group = Undo.GetCurrentGroup();

        if (!AssetDatabase.IsValidFolder(OutDir)) AssetDatabase.CreateFolder("Assets/Models", "KitapBulmacasi");
        Material artMaterial = CreateArtMaterial();

        // Kök: yerel +X odadan bakınca sağ, yerel -Z odaya doğru
        var rootGo = new GameObject("KitapBulmacasi");
        Undo.RegisterCreatedObjectUndo(rootGo, rootGo.name);
        rootGo.transform.SetParent(room, false);
        rootGo.transform.SetPositionAndRotation(RowCenter, Quaternion.Euler(0f, 180f, 0f));
        var puzzle = rootGo.AddComponent<BookShelfPuzzle>();

        // Yakın plan görünüş: kitaplar ekrana sığar, hafif üstten ve soldan bakar
        Quaternion viewRotation = Quaternion.Euler(5f, 184f, 0f);
        Vector3 viewTarget = RowCenter + Vector3.up * 0.16f;
        CameraView closeView = CameraViewTools.CreateView("View_Odak_KitapBulmacasi", shelfView.transform.parent,
            viewTarget - viewRotation * Vector3.forward * 3.2f, viewRotation, cam, 0.27f, rootGo.transform, 0);
        closeView.back = shelfView;

        // Kitaplar
        float totalWidth = 0f;
        var sizes = new Dictionary<string, Vector3>();
        foreach (string bookName in CorrectOrder)
        {
            Vector3 size = SpineSize(room.Find(bookName));
            sizes[bookName] = size;
            totalWidth += size.x;
        }

        var books = new ShelfBook[CorrectOrder.Length];
        float uStart = 0f;
        for (int i = 0; i < CorrectOrder.Length; i++)
        {
            string bookName = CorrectOrder[i];
            Vector3 size = sizes[bookName];
            float uEnd = uStart + size.x / totalWidth;
            Mesh artMesh = SaveArtMesh(bookName, size.x, size.y, uStart, uEnd);
            uStart = uEnd;

            ShelfBook book = bookName == MedBookName
                ? BuildShelfMedBook(rootGo.transform, room.Find(bookName), size, artMesh, artMaterial)
                : BuildBook(rootGo.transform, room.Find(bookName), size, artMesh, artMaterial);
            book.puzzle = puzzle;
            book.width = size.x;
            book.onlyInView = closeView;
            books[i] = book;

            // Masadaki MedBook'un sırtında da aynı dilim görünsün
            if (bookName == MedBookName) AddDeskSpineArt(deskBook, artMesh, artMaterial);
        }

        // Masadaki kitap: toplanır, rafa götürülür
        Pickup deskPickup = Undo.AddComponent<Pickup>(deskBook.gameObject);
        deskPickup.itemId = "medbook";
        deskPickup.displayName = "Tıbbi Kitap";
        deskPickup.onlyInView = deskView;
        if (deskBook.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(deskBook.gameObject);

        puzzle.books = books;
        puzzle.medBook = books[System.Array.IndexOf(CorrectOrder, MedBookName)];
        puzzle.medBookItemId = deskPickup.itemId;
        puzzle.startOrder = (int[])StartOrder.Clone();
        puzzle.hintNote = BuildNote(rootGo.transform, closeView);
        puzzle.ApplyStartLayout();

        // Genel raf görünüşünden kitaplara tıklamak yakın plana götürür
        var zoneGo = new GameObject("Focus_KitapBulmacasi");
        Undo.RegisterCreatedObjectUndo(zoneGo, zoneGo.name);
        zoneGo.transform.SetParent(shelfView.transform.parent, false);
        zoneGo.transform.position = RowCenter + new Vector3(0f, 0.17f, 0.05f);
        var zoneBox = zoneGo.AddComponent<BoxCollider>();
        zoneBox.isTrigger = true;
        zoneBox.size = new Vector3(totalWidth + 0.08f, 0.36f, 0.08f);
        var zone = zoneGo.AddComponent<FocusZone>();
        zone.view = closeView;
        zone.onlyInView = shelfView;

        // Duvar gizlenince bulmaca da gizlensin
        Undo.RecordObject(wall, "Duvar");
        wall.attachedObjects.Add(rootGo);
        wall.attachedObjects.Add(zoneGo);
        EditorUtility.SetDirty(wall);

        EditorUtility.SetDirty(puzzle);
        EditorSceneManager.MarkSceneDirty(rootGo.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = rootGo;
        Debug.Log($"[Kitap Bulmacası] Kuruldu, {books.Length} kitap, görünüş: {closeView.name}.", rootGo);
    }

    // Sırt yüzünün genişliği (x), yüksekliği (y) ve kitabın derinliği (z); ölçek dahil
    private static Vector3 SpineSize(Transform book)
    {
        Bounds b = book.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 s = book.lossyScale;
        // MedBook'un mesh'inde sırt yerel +X yüzüdür; kalınlık Z'dedir
        return book.name == MedBookName
            ? new Vector3(b.size.z * s.z, b.size.y * s.y, b.size.x * s.x)
            : new Vector3(b.size.x * s.x, b.size.y * s.y, b.size.z * s.z);
    }

    private static ShelfBook BuildBook(Transform root, Transform model, Vector3 size, Mesh artMesh, Material artMaterial)
    {
        Bounds b = model.GetComponent<MeshFilter>().sharedMesh.bounds;
        Vector3 s = model.lossyScale;

        var pivot = CreatePivot(root, "Kitap_" + model.name, size);
        Undo.SetTransformParent(model, pivot.transform, "Kitap");
        Undo.RecordObject(model, "Kitap");
        model.localRotation = Quaternion.identity;
        // Sırt (mesh'in -Z yüzü) pivotun Z=0 düzlemine, alt kenar Y=0'a, sırt ortası X=0'a oturur
        model.localPosition = new Vector3(-b.center.x * s.x, -b.min.y * s.y, -b.min.z * s.z);

        var book = pivot.AddComponent<ShelfBook>();
        book.spineArt = AddSpineArt(pivot.transform, artMesh, artMaterial);
        book.visual = model.gameObject;
        return book;
    }

    // Rafa konan MedBook masadakinin bir kopyasıdır; asıl nesne envanterden kullanılıp silinir
    private static ShelfBook BuildShelfMedBook(Transform root, Transform deskModel, Vector3 size, Mesh artMesh, Material artMaterial)
    {
        Bounds b = deskModel.GetComponent<MeshFilter>().sharedMesh.bounds;
        var pivot = CreatePivot(root, "Kitap_" + MedBookName, size);

        var visual = new GameObject("Gorsel");
        visual.transform.SetParent(pivot.transform, false);

        var model = new GameObject("Model");
        model.transform.SetParent(visual.transform, false);
        // Mesh'in +X yüzü (sırt) odaya, yani yerel -Z'ye bakar
        model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        model.transform.localPosition = new Vector3(0f, -b.min.y, b.max.x);
        model.AddComponent<MeshFilter>().sharedMesh = deskModel.GetComponent<MeshFilter>().sharedMesh;
        model.AddComponent<MeshRenderer>().sharedMaterials = deskModel.GetComponent<MeshRenderer>().sharedMaterials;

        var book = pivot.AddComponent<ShelfBook>();
        book.spineArt = AddSpineArt(visual.transform, artMesh, artMaterial);
        book.visual = visual;
        visual.SetActive(false);
        return book;
    }

    private static GameObject CreatePivot(Transform root, string pivotName, Vector3 size)
    {
        var pivot = new GameObject(pivotName);
        Undo.RegisterCreatedObjectUndo(pivot, pivotName);
        pivot.transform.SetParent(root, false);
        var box = pivot.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, size.y * 0.5f, size.z * 0.5f);
        box.size = size;
        return pivot;
    }

    private static MeshRenderer AddSpineArt(Transform parent, Mesh mesh, Material material)
    {
        var go = new GameObject("Sirt");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.0008f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    private static void AddDeskSpineArt(Transform deskBook, Mesh mesh, Material material)
    {
        Bounds b = deskBook.GetComponent<MeshFilter>().sharedMesh.bounds;
        MeshRenderer art = AddSpineArt(deskBook, mesh, material);
        Undo.RegisterCreatedObjectUndo(art.gameObject, art.name);
        // Dilim yerel -Z'ye bakar; mesh'te sırt +X yüzüdür
        art.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        art.transform.localPosition = new Vector3(b.max.x + 0.0008f, b.min.y, b.center.z);
    }

    // Alt ortası pivotta, -Z'ye bakan dörtgen; UV panoramanın bu kitaba düşen dilimi
    private static Mesh SaveArtMesh(string bookName, float width, float height, float uStart, float uEnd)
    {
        float vTop = height / ArtHeight;
        var mesh = new Mesh { name = "Sirt_" + bookName };
        mesh.SetVertices(new[]
        {
            new Vector3(-width * 0.5f, 0f, 0f), new Vector3(width * 0.5f, 0f, 0f),
            new Vector3(width * 0.5f, height, 0f), new Vector3(-width * 0.5f, height, 0f)
        });
        mesh.SetNormals(new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
        mesh.SetTangents(new[]
        {
            new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f),
            new Vector4(1f, 0f, 0f, -1f), new Vector4(1f, 0f, 0f, -1f)
        });
        mesh.SetUVs(0, new[]
        {
            new Vector2(uStart, 0f), new Vector2(uEnd, 0f), new Vector2(uEnd, vTop), new Vector2(uStart, vTop)
        });
        mesh.SetTriangles(new[] { 0, 3, 2, 0, 2, 1 }, 0);
        mesh.RecalculateBounds();
        return OpenableClosetBuilder.SaveOrReplaceMesh(mesh, $"{OutDir}/Sirt_{bookName}.asset");
    }

    private static Material CreateArtMaterial()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(ArtPath);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();

        var material = AssetDatabase.LoadAssetAtPath<Material>(ArtMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(material, ArtMaterialPath);
        }
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtPath));
        material.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f, 1f));
        material.SetFloat("_Surface", 1f); // Transparent
        material.SetFloat("_Blend", 0f);   // Alpha
        material.SetOverrideTag("RenderType", "Transparent");
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Inspectable BuildNote(Transform root, CameraView closeView)
    {
        const float width = 0.15f;
        const float height = 0.21f;

        var material = AssetDatabase.LoadAssetAtPath<Material>(PaperMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.68f));
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, PaperMaterialPath);
        }

        var note = new GameObject("Not_Lazarus");
        Undo.RegisterCreatedObjectUndo(note, note.name);
        note.transform.SetParent(root, false);
        var box = note.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, height * 0.5f, 0f);
        box.size = new Vector3(width, height, 0.01f);

        var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(paper.GetComponent<Collider>());
        paper.name = "Kagit";
        paper.transform.SetParent(note.transform, false);
        paper.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
        paper.transform.localScale = new Vector3(width, height, 0.0015f);
        paper.GetComponent<MeshRenderer>().sharedMaterial = material;

        var textGo = new GameObject("Yazi", typeof(RectTransform));
        textGo.transform.SetParent(note.transform, false);
        var text = textGo.AddComponent<TextMeshPro>();
        text.rectTransform.sizeDelta = new Vector2(width - 0.02f, height - 0.02f);
        text.rectTransform.localPosition = new Vector3(0f, height * 0.5f, -0.0012f);
        text.enableAutoSizing = true;
        text.fontSizeMin = 0.1f;
        text.fontSizeMax = 0.6f;
        text.color = new Color(0.1f, 0.09f, 0.08f);
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.text = NoteText;

        var inspectable = note.AddComponent<Inspectable>();
        inspectable.displayName = "Voss'un Notu";
        inspectable.onlyInView = closeView;
        inspectable.startView = Inspectable.StartView.Ozel;
        inspectable.inspectRotation = Vector3.zero;
        inspectable.sizeMultiplier = 1.25f;

        note.SetActive(false);
        return inspectable;
    }
}
