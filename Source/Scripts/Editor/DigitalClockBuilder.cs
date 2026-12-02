using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hospital Escape > Model > Seçili Dijital Saati Ayarlanabilir Yap: ithappy prop_028 gibi rakamları gövdeye gömülü
/// dijital saatleri ayarlanabilir yapar. Mesh'in en öndeki katmanı (ekranın hemen önündeki rakam üçgenleri) atılır,
/// kalan gövde Assets/Models/Saat/ altına kaydedilir ve nesneye DigitalClock eklenir; rakamların yeri ve piksel
/// yüksekliği atılan rakamlardan okunur, gösterilen saat orijinaldeki gibi 11:45 kalır.
/// </summary>
public static class DigitalClockBuilder
{
    private const string Menu = "Hospital Escape/Model/";
    private const string OutputFolder = "Assets/Models/Saat";
    // prop_028'de gövde, ekran ve rakam katmanları arasında 0.2-0.3 mm var
    private const float LayerTolerance = 0.0001f;

    [MenuItem(Menu + "Seçili Dijital Saati Ayarlanabilir Yap")]
    private static void BuildSelected()
    {
        var bodies = new Dictionary<Mesh, (Mesh body, Bounds digits)>();
        int done = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            if (go.GetComponent<DigitalClock>() != null) continue;
            var filter = go.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Mesh source = filter.sharedMesh;
            if (!bodies.TryGetValue(source, out var built))
            {
                if (!OpenableClosetBuilder.TryReadMesh(source, out Vector3[] vertices, out Vector2[] uvs, out int[] triangles)
                    || !OpenableClosetBuilder.TryReadNormals(source, out Vector3[] normals))
                {
                    Fail(OpenableClosetBuilder.MeshNotReadableMessage);
                    return;
                }
                if (!TryStripDigits(source, vertices, normals, uvs, triangles, out built))
                {
                    Fail($"{go.name}: mesh'in önünde ayrı bir rakam katmanı bulunamadı.");
                    continue;
                }
                bodies[source] = built;
            }

            Undo.RecordObject(filter, "Dijital Saat");
            filter.sharedMesh = built.body;
            var collider = go.GetComponent<MeshCollider>();
            if (collider != null && collider.sharedMesh == source)
            {
                Undo.RecordObject(collider, "Dijital Saat");
                collider.sharedMesh = built.body;
            }

            var clock = Undo.AddComponent<DigitalClock>(go);
            clock.faceZ = built.digits.max.z;
            clock.displayCenter = new Vector2(clock.displayCenter.x, built.digits.center.y);
            clock.pixelSize = new Vector2(clock.pixelSize.x, built.digits.size.y / 5f);
            clock.Rebuild();
            var digits = go.transform.Find("Digits");
            if (digits != null) Undo.RegisterCreatedObjectUndo(digits.gameObject, "Dijital Saat");
            done++;
        }

        if (done == 0) Fail("Seçili nesneler arasında dönüştürülecek dijital saat yok (MeshFilter'lı, DigitalClock'suz nesne seçin).");
    }

    [MenuItem(Menu + "Seçili Dijital Saati Ayarlanabilir Yap", true)]
    private static bool Validate() => Selection.gameObjects.Length > 0;

    // En öndeki (en büyük Z) katmanın üçgenlerini atar; o katman ekranın önündeki rakamlardır
    private static bool TryStripDigits(Mesh source, Vector3[] vertices, Vector3[] normals, Vector2[] uvs, int[] triangles,
        out (Mesh body, Bounds digits) result)
    {
        result = default;
        float maxZ = float.MinValue;
        foreach (Vector3 v in vertices) maxZ = Mathf.Max(maxZ, v.z);

        var kept = new List<int>();
        var digitBounds = new Bounds();
        bool anyDigit = false, anyBody = false;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            bool front = true;
            for (int k = 0; k < 3; k++) front &= vertices[triangles[t + k]].z > maxZ - LayerTolerance;
            if (!front)
            {
                kept.Add(triangles[t]); kept.Add(triangles[t + 1]); kept.Add(triangles[t + 2]);
                anyBody = true;
                continue;
            }
            for (int k = 0; k < 3; k++)
            {
                Vector3 v = vertices[triangles[t + k]];
                if (!anyDigit) digitBounds = new Bounds(v, Vector3.zero);
                else digitBounds.Encapsulate(v);
                anyDigit = true;
            }
        }
        if (!anyDigit || !anyBody) return false;

        // Kullanılan köşeleri sıkıştır; orijinal normaller korunur (kenar yumuşatması değişmesin)
        var remap = new Dictionary<int, int>();
        var newVertices = new List<Vector3>();
        var newNormals = new List<Vector3>();
        var newUvs = new List<Vector2>();
        var newTriangles = new List<int>();
        foreach (int i in kept)
        {
            if (!remap.TryGetValue(i, out int j))
            {
                j = newVertices.Count;
                remap[i] = j;
                newVertices.Add(vertices[i]);
                if (normals.Length == vertices.Length) newNormals.Add(normals[i]);
                if (uvs.Length == vertices.Length) newUvs.Add(uvs[i]);
            }
            newTriangles.Add(j);
        }

        var body = new Mesh { name = source.name + "_Govde" };
        body.SetVertices(newVertices);
        if (newUvs.Count == newVertices.Count) body.SetUVs(0, newUvs);
        body.SetTriangles(newTriangles, 0);
        if (newNormals.Count == newVertices.Count) body.SetNormals(newNormals);
        else body.RecalculateNormals();
        body.RecalculateBounds();

        if (!AssetDatabase.IsValidFolder("Assets/Models")) AssetDatabase.CreateFolder("Assets", "Models");
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Models", "Saat");
        // Aynı modelden önceden üretilmişse üzerine yaz (GUID ve diğer sahnelerdeki bağlantılar korunur)
        body = OpenableClosetBuilder.SaveOrReplaceMesh(body, $"{OutputFolder}/{body.name}.asset");

        result = (body, digitBounds);
        return true;
    }

    private static void Fail(string message)
    {
        EditorUtility.DisplayDialog("Dijital Saati Ayarlanabilir Yap", message, "Tamam");
    }
}
