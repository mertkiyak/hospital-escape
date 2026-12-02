using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Fotoğraf albümü prefab'ını kurar: <c>Assets/Models/Album/FotografAlbumu.prefab</c>.
/// Kökte <see cref="PhotoAlbum"/> (fotoğraflar <c>Assets/Textures/Album/Album_NN.png</c> sırasıyla) ve BoxCollider,
/// altında model (Tools/generate_photo_album.py çıktısı) ve kapaktaki fotoğraf penceresine oturan <c>Kapak_Foto</c> Quad'ı.
/// Fotoğrafları değiştirmek için script'i yeniden çalıştırıp bu menüyü tekrar çalıştırın; sahnedeki örnek prefab'ı izler
/// (Inspector'da değiştirilen alanlar korunur).
/// </summary>
public static class PhotoAlbumBuilder
{
    private const string Dir = "Assets/Models/Album";
    private const string ModelPath = Dir + "/LowPolyPhotoAlbum.obj";
    private const string PrefabPath = Dir + "/FotografAlbumu.prefab";
    private const string CoverMaterialPath = Dir + "/Album_KapakFoto.mat";
    private const string TextureDir = "Assets/Textures/Album";

    // generate_photo_album.py'deki KAPAK_PENCERE (Unity'de X ters) ve kalınlık
    private static readonly Vector3 CoverPhotoCenter = new Vector3(-0.012f, 0.0464f, 0f);
    private const float CoverPhotoSize = 0.14f;
    private static readonly Vector3 ColliderSize = new Vector3(0.32f, 0.046f, 0.26f);

    // Kapaktaki pencerede görünen fotoğraf (1'den başlayan sıra)
    private const int CoverPhotoNumber = 3;

    [MenuItem("Hospital Escape/Model/Fotoğraf Albümü Prefab'ını Kur")]
    private static void Menu()
    {
        if (!Build(out string error)) EditorUtility.DisplayDialog("Fotoğraf Albümü", error, "Tamam");
        else Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    public static bool Build(out string error)
    {
        error = null;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
        {
            error = ModelPath + " yok. Önce: python Tools/generate_photo_album.py";
            return false;
        }

        List<Texture2D> photos = LoadPhotos();
        if (photos.Count == 0)
        {
            error = TextureDir + " içinde Album_NN.png yok. Önce: python Tools/generate_photo_album.py";
            return false;
        }

        Material cover = CoverMaterial(photos[Mathf.Clamp(CoverPhotoNumber - 1, 0, photos.Count - 1)]);

        var root = new GameObject("FotografAlbumu");
        try
        {
            var album = root.AddComponent<PhotoAlbum>();
            album.photos = photos.ToArray();
            album.captions = new string[photos.Count];

            var box = root.AddComponent<BoxCollider>();
            box.size = ColliderSize;
            box.center = new Vector3(0f, ColliderSize.y * 0.5f, 0f);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = "Model";
            instance.transform.SetParent(root.transform, false);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = "Kapak_Foto";
            quad.transform.SetParent(root.transform, false);
            quad.transform.localPosition = CoverPhotoCenter;
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // yüz +Y, fotoğrafın üstü +Z
            quad.transform.localScale = new Vector3(CoverPhotoSize, CoverPhotoSize, 1f);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = cover;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Fotoğraf albümü: {PrefabPath} ({photos.Count} fotoğraf)");
        return true;
    }

    private static List<Texture2D> LoadPhotos()
    {
        var list = new List<Texture2D>();
        for (int i = 1; i < 100; i++)
        {
            string path = $"{TextureDir}/Album_{i:00}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) break;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
            if (importer.maxTextureSize != 1024) { importer.maxTextureSize = 1024; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
            if (dirty) importer.SaveAndReimport();

            list.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        return list;
    }

    private static Material CoverMaterial(Texture2D photo)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(CoverMaterialPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = "Album_KapakFoto" };
            mat.SetFloat("_Smoothness", 0.55f);
            AssetDatabase.CreateAsset(mat, CoverMaterialPath);
        }
        mat.SetTexture("_BaseMap", photo);
        mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
