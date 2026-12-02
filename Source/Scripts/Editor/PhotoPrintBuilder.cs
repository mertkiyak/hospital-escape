using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// <b>Hospital Escape > Model > Fotoğraf Prefab'larını Kur</b>: Tools/generate_photos.py'nin ürettiği basılı
/// fotoğraf kartlarından (Assets/Models/Fotograflar/*.obj) incelenebilir prefab'lar kurar. Her prefab tek bir
/// MeshRenderer (parlak ön / mat arka / kenar malzemesi), tıklanabilsin diye birkaç mm kalınlığında bir BoxCollider
/// ve <see cref="Inspectable"/> taşır; inceleme açısı ön yüzü kameraya çevirir, döndürme serbesttir (arkası da görülür).
/// Malzemeler Assets/Models/Fotograflar/Materials/'a yazılır. Python script'i yeniden çalıştırınca bunu da yeniden
/// çalıştır; prefab'lar aynı yola yazıldığı için sahnelerdeki kopyalar güncellenir.
/// </summary>
public static class PhotoPrintBuilder
{
    public const string Folder = "Assets/Models/Fotograflar";
    private const string MatFolder = Folder + "/Materials";

    private static readonly (string name, string title)[] Photos =
    {
        ("Foto_Tatil", "Fotoğraf — tatil"),
        ("Foto_Ev", "Fotoğraf — evde"),
        ("Foto_Ameliyathane", "Fotoğraf — ameliyathane önünde"),
    };

    // Ön yüz (+Y) kameraya, fotoğrafın üstü (+Z) yukarı bakar.
    private static readonly Vector3 InspectRotation = new Vector3(-90f, 0f, 0f);
    private const float ColliderThickness = 0.006f;
    private static readonly Color32 EdgeColor = new Color32(236, 233, 225, 255);

    public static string PrefabPath(string name) => $"{Folder}/{name}.prefab";

    [MenuItem("Hospital Escape/Model/Fotoğraf Prefab'larını Kur")]
    public static void BuildAllMenu()
    {
        int n = BuildAll();
        Debug.Log($"[Fotoğraflar] {n} prefab yazıldı: {Folder}");
    }

    public static int BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(MatFolder))
            AssetDatabase.CreateFolder(Folder, "Materials");

        int count = 0;
        foreach (var (name, title) in Photos)
        {
            string modelPath = $"{Folder}/{name}.obj";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var mf = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogWarning($"[Fotoğraflar] Model bulunamadı: {modelPath} (önce Tools/generate_photos.py)");
                continue;
            }

            var mats = new[]
            {
                TextureMaterial(name + "_Front", 0.62f),   // parlak fotoğraf kâğıdı
                TextureMaterial(name + "_Back", 0.08f),
                EdgeMaterial(name + "_Edge"),
            };

            var go = new GameObject(name);
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;

                Bounds b = mf.sharedMesh.bounds;
                var box = go.AddComponent<BoxCollider>();
                box.center = b.center;
                box.size = new Vector3(b.size.x, Mathf.Max(b.size.y, ColliderThickness), b.size.z);

                var insp = go.AddComponent<Inspectable>();
                insp.displayName = title;
                insp.startView = Inspectable.StartView.Ozel;
                insp.inspectRotation = InspectRotation;
                insp.rotationAxes = Inspectable.RotationAxes.Serbest;

                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(name));
                count++;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
        AssetDatabase.SaveAssets();
        return count;
    }

    private static Material TextureMaterial(string matName, float smoothness)
    {
        string texPath = $"{Folder}/{matName}.png";
        if (AssetImporter.GetAtPath(texPath) is TextureImporter ti &&
            (ti.anisoLevel != 4 || ti.wrapMode != TextureWrapMode.Clamp))
        {
            ti.anisoLevel = 4;              // eğik bakışta bulanmasın
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        var mat = LoadOrCreate(matName);
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EdgeMaterial(string matName)
    {
        var mat = LoadOrCreate(matName);
        mat.SetTexture("_BaseMap", null);
        mat.SetColor("_BaseColor", EdgeColor);
        mat.SetFloat("_Smoothness", 0.08f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreate(string matName)
    {
        string path = $"{MatFolder}/{matName}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
