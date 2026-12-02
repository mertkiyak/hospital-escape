using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hospital Escape > Model > Seçili Zemini Kareleri Koruyarak Kırp: ithappy floor_* gibi karoları ayrı dörtgenlerden
/// oluşan zeminleri küçültmek yerine kırpar. Zemini Scale ile X/Z'de istenen boyuta getirin (Y'ye dokunmayın; düz
/// zeminde görünmez, kare ölçeği olarak okunur) ve menüyü çalıştırın: kaplanan alan aynı kalır, ölçek (Y, Y, Y) olur,
/// mesh o alana kırpılır ve kenardaki karolar kesilir. Alan modelden büyükse desen tekrarlanır. Mesh
/// Assets/Models/Zemin/ altına yazılır; kaynak mesh asset'in userData'sında saklanır, yani kırpılmış zemin yeniden
/// ölçeklenip tekrar kırpılabilir (büyütmek de olur).
/// </summary>
public static class FloorCropBuilder
{
    private const string Menu = "Hospital Escape/Model/";
    private const string OutputFolder = "Assets/Models/Zemin";
    private const float MinArea = 1e-7f;

    [MenuItem(Menu + "Seçili Zemini Kareleri Koruyarak Kırp")]
    private static void CropSelected()
    {
        var errors = new List<string>();
        foreach (GameObject go in Selection.gameObjects)
        {
            if (Crop(go, out string error)) continue;
            errors.Add($"{go.name}: {error}");
            if (error == OpenableClosetBuilder.MeshNotReadableMessage) break;
        }
        if (errors.Count > 0) EditorUtility.DisplayDialog("Zemini Kırp", string.Join("\n\n", errors), "Tamam");
    }

    [MenuItem(Menu + "Seçili Zemini Kareleri Koruyarak Kırp", true)]
    private static bool Validate() => Selection.gameObjects.Length > 0;

    /// <summary>
    /// Nesnenin şu an kapladığı X/Z alanını, ölçeği localScale.y'ye eşitleyip kırpılmış mesh'le kaplar.
    /// Kırpma alanı kaynak mesh'in merkezine göre simetriktir.
    /// </summary>
    public static bool Crop(GameObject go, out string error)
    {
        error = null;
        var filter = go.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            error = "MeshFilter'ı yok.";
            return false;
        }

        Transform t = go.transform;
        float tile = t.localScale.y;
        if (tile <= 0f)
        {
            error = "Ölçeğin Y değeri kare ölçeği olarak kullanılır, pozitif olmalı.";
            return false;
        }

        Mesh current = filter.sharedMesh;
        Mesh source = FindSource(current);
        Bounds sourceBounds = source.bounds;
        Vector2 period = new Vector2(sourceBounds.size.x, sourceBounds.size.z);
        if (period.x < 1e-4f || period.y < 1e-4f)
        {
            error = "Mesh X/Z'de düz değil.";
            return false;
        }

        // Kaplanan alanın yarısı, kare ölçeğindeki mesh biriminde
        Bounds currentBounds = current.bounds;
        Vector2 half = new Vector2(
            Round(currentBounds.extents.x * Mathf.Abs(t.localScale.x) / tile),
            Round(currentBounds.extents.z * Mathf.Abs(t.localScale.z) / tile));
        if (half.x <= 0f || half.y <= 0f)
        {
            error = "Kırpılacak alan sıfır.";
            return false;
        }

        if (!OpenableClosetBuilder.TryReadMesh(source, out Vector3[] vertices, out Vector2[] uvs, out int[] triangles)
            || !OpenableClosetBuilder.TryReadNormals(source, out Vector3[] normals))
        {
            error = OpenableClosetBuilder.MeshNotReadableMessage;
            return false;
        }

        Mesh cropped = BuildCropped(source, vertices, normals, uvs, triangles, half);
        if (cropped == null)
        {
            error = "Kırpılan alanda hiç üçgen kalmadı.";
            return false;
        }

        Undo.RecordObject(filter, "Zemini Kırp");
        filter.sharedMesh = cropped;
        var collider = go.GetComponent<MeshCollider>();
        if (collider != null && collider.sharedMesh == current)
        {
            Undo.RecordObject(collider, "Zemini Kırp");
            collider.sharedMesh = cropped;
        }
        Undo.RecordObject(t, "Zemini Kırp");
        t.localScale = new Vector3(Mathf.Sign(t.localScale.x) * tile, tile, Mathf.Sign(t.localScale.z) * tile);
        return true;
    }

    // Kaynak mesh'i desen periyoduyla tekrarlayıp köşeleri kırpma dikdörtgenine sıkıştırır. Karolar eksene hizalı
    // dörtgen olduğundan köşelerini sıkıştırmak tam olarak kesilmiş karoyu verir; tamamen dışarıda kalan üçgenler
    // sıfır alana iner ve atılır. UV'ler karo başına sabit (palet rengi), kesilince kaymaz.
    private static Mesh BuildCropped(Mesh source, Vector3[] vertices, Vector3[] normals, Vector2[] uvs, int[] triangles,
        Vector2 half)
    {
        Bounds b = source.bounds;
        float minX = b.center.x - half.x, maxX = b.center.x + half.x;
        float minZ = b.center.z - half.y, maxZ = b.center.z + half.y;
        int nx = Mathf.CeilToInt(half.x / b.size.x), nz = Mathf.CeilToInt(half.y / b.size.z);

        var newVertices = new List<Vector3>();
        var newNormals = new List<Vector3>();
        var newUvs = new List<Vector2>();
        var newTriangles = new List<int>();
        bool hasNormals = normals.Length == vertices.Length, hasUvs = uvs.Length == vertices.Length;
        var remap = new Dictionary<int, int>();

        for (int ix = -nx; ix <= nx; ix++)
        for (int iz = -nz; iz <= nz; iz++)
        {
            var offset = new Vector3(ix * b.size.x, 0f, iz * b.size.z);
            if (b.min.x + offset.x >= maxX || b.max.x + offset.x <= minX
                || b.min.z + offset.z >= maxZ || b.max.z + offset.z <= minZ) continue;

            remap.Clear();
            for (int tri = 0; tri < triangles.Length; tri += 3)
            {
                Vector3 p0 = Clip(vertices[triangles[tri]] + offset, minX, maxX, minZ, maxZ);
                Vector3 p1 = Clip(vertices[triangles[tri + 1]] + offset, minX, maxX, minZ, maxZ);
                Vector3 p2 = Clip(vertices[triangles[tri + 2]] + offset, minX, maxX, minZ, maxZ);
                if (Vector3.Cross(p1 - p0, p2 - p0).magnitude < MinArea) continue;

                for (int k = 0; k < 3; k++)
                {
                    int i = triangles[tri + k];
                    if (!remap.TryGetValue(i, out int j))
                    {
                        j = newVertices.Count;
                        remap[i] = j;
                        newVertices.Add(Clip(vertices[i] + offset, minX, maxX, minZ, maxZ));
                        if (hasNormals) newNormals.Add(normals[i]);
                        if (hasUvs) newUvs.Add(uvs[i]);
                    }
                    newTriangles.Add(j);
                }
            }
        }
        if (newTriangles.Count == 0) return null;

        string name = $"{source.name}_{Format(half.x * 2f)}x{Format(half.y * 2f)}";
        var mesh = new Mesh { name = name };
        if (newVertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(newVertices);
        if (hasUvs) mesh.SetUVs(0, newUvs);
        mesh.SetTriangles(newTriangles, 0);
        if (hasNormals) mesh.SetNormals(newNormals);
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Models", "Zemin");
        // Aynı kaynak ve boyut aynı mesh'i verir; varsa üzerine yazılır (GUID ve diğer sahnelerdeki bağlantılar korunur)
        string path = $"{OutputFolder}/{name}.asset";
        mesh = OpenableClosetBuilder.SaveOrReplaceMesh(mesh, path);

        var importer = AssetImporter.GetAtPath(path);
        string sourceId = GlobalObjectId.GetGlobalObjectIdSlow(source).ToString();
        if (importer != null && importer.userData != sourceId)
        {
            importer.userData = sourceId;
            EditorUtility.SetDirty(importer);
            AssetDatabase.WriteImportSettingsIfDirty(path);
        }
        return mesh;
    }

    // Daha önce kırpılmış bir mesh'se asıl kaynak mesh'i döndürür (yeniden kırpma ve büyütme kaynaktan yapılır)
    private static Mesh FindSource(Mesh mesh)
    {
        string path = AssetDatabase.GetAssetPath(mesh);
        if (!path.StartsWith(OutputFolder + "/")) return mesh;
        var importer = AssetImporter.GetAtPath(path);
        if (importer != null && GlobalObjectId.TryParse(importer.userData, out GlobalObjectId id)
            && GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) is Mesh source) return source;
        return mesh;
    }

    private static Vector3 Clip(Vector3 v, float minX, float maxX, float minZ, float maxZ)
    {
        return new Vector3(Mathf.Clamp(v.x, minX, maxX), v.y, Mathf.Clamp(v.z, minZ, maxZ));
    }

    private static float Round(float v) => Mathf.Round(v * 1000f) / 1000f;

    private static string Format(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
