using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using MeshBuilder = OpenableClosetBuilder.MeshBuilder;
using Tri = OpenableClosetBuilder.Tri;

/// <summary>
/// Hospital Escape > Bulmaca > Pikabı Plaklı Yap: tek mesh'li pikap modelini (ithappy prop_027) çalışır pikaba çevirir.
/// - Mesh, köşe konumlarını paylaşan üçgenlere göre parçalara ayrılır. Düz, yuvarlak ve yatay iki parça (plak + etiket)
///   modelden atılır; plağın üstünde başlayan parçalar koldur, kalanı gövde.
/// - Pikabın altına Tabla (dönen plaka + mil), onun altına boş Plak yuvası, dönme noktasına Kol kurulur; Turntable eklenir.
/// - Üç renkli plak üretilir: ortak mesh (Plak.asset), renk başına doku + materyal + prefab (VinylRecord). Sesler
///   Assets/Audio/Plak/ altında varsa prefab'lara bağlanır (Tools/generate_record_music.py).
/// Nesne yerinde değiştirilir. Çıktı Assets/Models/Pikap/ altına yazılır (varsa üzerine). Plak prefab'larını sahneye sen koy.
/// </summary>
public static class TurntableBuilder
{
    private const string Menu = "Hospital Escape/Bulmaca/Pikabı Plaklı Yap";
    private const string OutputFolder = "Assets/Models/Pikap";
    private const string AudioFolder = "Assets/Audio/Plak";
    private const float WeldPrecision = 10000f; // köşe konumu eşleme hassasiyeti (0.1 mm)
    private const float RecordThickness = 0.003f;
    private const float PlatterHeight = 0.003f;
    private const float SpindleHeight = 0.009f;
    private const float SpindleRadius = 0.004f;
    private const float ArmRestAngle = -28f; // kol bu açıda plağın dışında kalır
    private const int RecordSegments = 48;
    private const int TextureSize = 512;

    private struct RecordColor
    {
        public string file;
        public string title;
        public string id;
        public Color vinyl;
        public Color label;
    }

    private static readonly RecordColor[] Colors =
    {
        new RecordColor { file = "Kirmizi", title = "Kırmızı Plak", id = "plak_kirmizi", vinyl = new Color(0.62f, 0.07f, 0.08f), label = new Color(0.93f, 0.86f, 0.70f) },
        new RecordColor { file = "Mavi", title = "Mavi Plak", id = "plak_mavi", vinyl = new Color(0.06f, 0.20f, 0.62f), label = new Color(0.90f, 0.90f, 0.86f) },
        new RecordColor { file = "Sari", title = "Sarı Plak", id = "plak_sari", vinyl = new Color(0.86f, 0.58f, 0.06f), label = new Color(0.16f, 0.13f, 0.12f) },
    };

    [MenuItem(Menu)]
    private static void BuildSelected()
    {
        if (!Build(Selection.activeGameObject, out string error))
            EditorUtility.DisplayDialog("Pikabı Plaklı Yap", error, "Tamam");
    }

    [MenuItem(Menu, true)]
    private static bool Validate() => Selection.activeGameObject != null;

    /// <summary>Seçili modeli pikaba çevirir ve plak prefab'larını üretir.</summary>
    public static bool Build(GameObject go, out string error)
    {
        error = null;
        var mf = go.GetComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>();
        if (mf == null || mr == null || mf.sharedMesh == null)
        {
            error = "MeshFilter'lı bir pikap modeli seçin.";
            return false;
        }
        if (go.GetComponent<Turntable>() != null)
        {
            error = "Bu nesne zaten pikap yapılmış.";
            return false;
        }

        Mesh src = mf.sharedMesh;
        if (src.subMeshCount > 1)
        {
            error = "Birden fazla alt mesh'i (materyali) olan modeller desteklenmiyor.";
            return false;
        }
        if (!OpenableClosetBuilder.TryReadMesh(src, out Vector3[] v, out Vector2[] uv, out int[] t)
            || !OpenableClosetBuilder.TryReadNormals(src, out Vector3[] normals))
        {
            error = OpenableClosetBuilder.MeshNotReadableMessage;
            return false;
        }
        if (uv.Length != v.Length)
        {
            error = "Modelin UV'si yok.";
            return false;
        }
        if (normals.Length != v.Length) normals = null;

        List<Tri> tris = ReadTris(v, t);
        List<List<int>> parts = SplitParts(tris, v);
        var bounds = new List<Bounds>();
        foreach (List<int> part in parts) bounds.Add(TrisBounds(tris, part));

        // ---- Plak ve etiket: yatay, kareye oturan, kalınlığı olmayan en büyük iki parça
        var flat = new List<int>();
        for (int i = 0; i < parts.Count; i++)
        {
            Vector3 s = bounds[i].size;
            if (s.y < 0.001f && s.x > 0.01f && Mathf.Abs(s.x - s.z) < s.x * 0.05f) flat.Add(i);
        }
        flat.Sort((a, b) => bounds[b].size.x.CompareTo(bounds[a].size.x));
        if (flat.Count < 1)
        {
            error = "Modelde düz, yuvarlak bir plak parçası bulunamadı.";
            return false;
        }
        Bounds record = bounds[flat[0]];
        bool hasLabel = flat.Count > 1;
        float radius = record.size.x * 0.5f;
        float plateY = record.min.y - 0.002f; // plağın altındaki gövde yüzeyi
        Vector2 platterUv = AverageUv(tris, parts[flat[0]], uv);

        // ---- Kol: plağın üstünde başlayan parçalar. Dönme noktası: kolun altına uzanan en küçük gövde parçasının ortası
        var armParts = new List<int>();
        var bodyParts = new List<int>();
        Bounds arm = default;
        for (int i = 0; i < parts.Count; i++)
        {
            if (i == flat[0] || (hasLabel && i == flat[1])) continue;
            if (bounds[i].min.y <= record.max.y + 0.005f)
            {
                bodyParts.Add(i);
                continue;
            }
            if (armParts.Count == 0) arm = bounds[i];
            else arm.Encapsulate(bounds[i]);
            armParts.Add(i);
        }
        if (armParts.Count == 0)
        {
            error = "Plağın üstünde bir pikap kolu parçası bulunamadı.";
            return false;
        }
        int pin = -1;
        foreach (int i in bodyParts)
        {
            if (bounds[i].max.y < arm.min.y) continue;
            if (pin < 0 || bounds[i].size.x * bounds[i].size.z < bounds[pin].size.x * bounds[pin].size.z) pin = i;
        }
        if (pin < 0)
        {
            error = "Kolun dönme noktası bulunamadı.";
            return false;
        }
        var armPivot = new Vector3(bounds[pin].center.x, arm.min.y, bounds[pin].center.z);
        Vector2 spindleUv = AverageUv(tris, parts[armParts[0]], uv);

        // ---- Mesh'ler
        EnsureFolder(OutputFolder);
        var bodyMb = new MeshBuilder(Vector3.one);
        foreach (int p in bodyParts)
            foreach (int i in parts[p]) bodyMb.CopyTri(tris[i], v, normals, uv, Vector3.zero);
        var armMb = new MeshBuilder(Vector3.one);
        foreach (int p in armParts)
            foreach (int i in parts[p]) armMb.CopyTri(tris[i], v, normals, uv, armPivot);

        Mesh bodyMesh = SaveMesh(bodyMb.ToMesh(src.name + "_Govde"));
        Mesh armMesh = SaveMesh(armMb.ToMesh(src.name + "_Kol"));
        Mesh platterMesh = SaveMesh(BuildPlatter(src.name + "_Tabla", radius * 0.96f, platterUv, spindleUv));
        Mesh recordMesh = SaveMesh(BuildDisc("Plak", radius, RecordThickness, RecordSegments));

        // ---- Sahne
        Undo.SetCurrentGroupName("Pikabı Plaklı Yap");
        int undoGroup = Undo.GetCurrentGroup();
        ApplyToScene(go, mf, mr, bodyMesh, armMesh, platterMesh, armPivot, new Vector3(record.center.x, plateY, record.center.z), radius);
        Undo.CollapseUndoOperations(undoGroup);

        // ---- Plaklar
        foreach (RecordColor color in Colors) CreateRecordPrefab(color, recordMesh, radius);
        AssetDatabase.SaveAssets();

        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log($"[Pikap] '{go.name}' pikap yapıldı; plak prefab'ları: {OutputFolder}/", go);
        return true;
    }

    private static void ApplyToScene(GameObject go, MeshFilter mf, MeshRenderer mr, Mesh body, Mesh arm, Mesh platter,
        Vector3 armPivot, Vector3 platterPos, float radius)
    {
        Undo.RecordObject(mf, "Pikap gövdesi");
        mf.sharedMesh = body;

        var mc = go.GetComponent<MeshCollider>();
        if (mc == null) mc = Undo.AddComponent<MeshCollider>(go);
        else Undo.RecordObject(mc, "Pikap gövdesi");
        mc.sharedMesh = body;
        mc.convex = false;

        GameObject platterGo = CreatePart("Tabla", go.transform, platterPos, platter, mr);
        GameObject armGo = CreatePart("Kol", go.transform, armPivot, arm, mr);
        armGo.transform.localRotation = Quaternion.AngleAxis(ArmRestAngle, Vector3.up);

        // Plak görseli çalışma anında takılan plaktan kopyalanır; yuva boş ve kapalı başlar
        var recordGo = new GameObject("Plak") { layer = go.layer };
        Undo.RegisterCreatedObjectUndo(recordGo, "Pikap plağı");
        recordGo.transform.SetParent(platterGo.transform, false);
        recordGo.transform.localPosition = Vector3.up * PlatterHeight;
        var recordFilter = recordGo.AddComponent<MeshFilter>();
        var recordRenderer = recordGo.AddComponent<MeshRenderer>();
        recordRenderer.enabled = false;
        var recordCollider = recordGo.AddComponent<BoxCollider>();
        recordCollider.center = Vector3.up * 0.005f;
        recordCollider.size = new Vector3(radius * 2f, 0.01f, radius * 2f);
        recordCollider.enabled = false;

        var audio = Undo.AddComponent<AudioSource>(go);
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;

        var turntable = Undo.AddComponent<Turntable>(go);
        turntable.platter = platterGo.transform;
        turntable.recordFilter = recordFilter;
        turntable.recordRenderer = recordRenderer;
        turntable.recordCollider = recordCollider;
        turntable.arm = armGo.transform;
        turntable.audioSource = audio;
        turntable.armRestAngle = ArmRestAngle;
        turntable.onlyInView = EnclosingFocusView(mr.bounds.center);
    }

    private static GameObject CreatePart(string partName, Transform parent, Vector3 localPosition, Mesh mesh, MeshRenderer source)
    {
        var part = new GameObject(partName) { layer = parent.gameObject.layer };
        Undo.RegisterCreatedObjectUndo(part, "Pikap parçası");
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        OpenableClosetBuilder.CopyRenderer(source, part.AddComponent<MeshRenderer>());
        return part;
    }

    // Noktayı içine alan en küçük FocusZone'un görünüşü
    private static CameraView EnclosingFocusView(Vector3 point)
    {
        CameraView best = null;
        float bestVolume = float.MaxValue;
        foreach (var zone in Object.FindObjectsByType<FocusZone>(FindObjectsInactive.Exclude))
        {
            if (zone.view == null) continue;
            foreach (var col in zone.GetComponents<Collider>())
            {
                Bounds b = col.bounds;
                float volume = b.size.x * b.size.y * b.size.z;
                if (!b.Contains(point) || volume >= bestVolume) continue;
                best = zone.view;
                bestVolume = volume;
            }
        }
        return best;
    }

    // ---------------------------------------------------------------- Plak prefab'ları

    private static void CreateRecordPrefab(RecordColor color, Mesh mesh, float radius)
    {
        Material material = CreateMaterial(color);

        var root = new GameObject("Plak_" + color.file);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.AddComponent<MeshRenderer>().sharedMaterial = material;

        // İnce plağa da tıklanabilsin diye collider mesh'ten kalın
        var box = root.AddComponent<BoxCollider>();
        box.center = Vector3.up * RecordThickness * 0.5f;
        box.size = new Vector3(radius * 2f, 0.02f, radius * 2f);

        var record = root.AddComponent<VinylRecord>();
        record.itemId = color.id;
        record.displayName = color.title;
        record.startView = Inspectable.StartView.Ozel;
        record.inspectRotation = new Vector3(-70f, 0f, 0f);
        record.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/Plak_{color.file}.wav");

        PrefabUtility.SaveAsPrefabAsset(root, $"{OutputFolder}/Plak_{color.file}.prefab");
        Object.DestroyImmediate(root);
    }

    private static Material CreateMaterial(RecordColor color)
    {
        string name = "Plak_" + color.file;
        string texturePath = $"{OutputFolder}/{name}.png";
        File.WriteAllBytes(texturePath, RenderRecordTexture(color).EncodeToPNG());
        AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceUpdate);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);

        string materialPath = $"{OutputFolder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Smoothness", 0.5f);
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // Yivler + açılı parlaklık + ortası dışında simetrik olmayan etiket: tek renk bir disk dönerken dönüyor gibi görünmez
    private static Texture2D RenderRecordTexture(RecordColor color)
    {
        const float labelRadius = 0.345f;
        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGB24, false);
        var pixels = new Color[TextureSize * TextureSize];

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float px = (x + 0.5f) / TextureSize * 2f - 1f;
                float py = (y + 0.5f) / TextureSize * 2f - 1f;
                float r = Mathf.Sqrt(px * px + py * py);
                float angle = Mathf.Atan2(py, px);

                Color c;
                if (r < 0.03f)
                {
                    c = Color.Lerp(color.label, Color.black, 0.75f); // mil deliği
                }
                else if (r < labelRadius)
                {
                    c = color.label;
                    if (r > 0.28f && r < 0.305f) c = Color.Lerp(color.label, color.vinyl, 0.85f);

                    // Etiket yazısını andıran çizgiler ve damga: dönüşü gösterir
                    bool textLine = py > 0.1f && py < 0.2f && Mathf.Abs(px) < 0.17f && Mathf.Sin(px * 90f) > -0.5f;
                    bool subLine = py > -0.2f && py < -0.145f && Mathf.Abs(px) < 0.12f;
                    bool stamp = new Vector2(px - 0.16f, py).sqrMagnitude < 0.0022f;
                    if (textLine || subLine || stamp) c = Color.Lerp(color.label, color.vinyl, 0.9f);
                }
                else
                {
                    float grooves = 1f + 0.09f * Mathf.Sin(r * 330f);
                    float gaps = Mathf.Abs(r - 0.58f) < 0.012f || Mathf.Abs(r - 0.78f) < 0.012f ? 0.7f : 1f;
                    float rim = r > 0.97f ? 1.25f : 1f;
                    float sheen = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle)), 24f) * 0.55f;
                    c = color.vinyl * (grooves * gaps * rim);
                    c = Color.Lerp(c, Color.white, sheen * 0.45f);
                }
                c.a = 1f;
                pixels[y * TextureSize + x] = c;
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    // ---------------------------------------------------------------- Mesh üretimi

    // Pivot alt yüzün ortasında, yüzey yerel +Y'ye bakar; UV: yukarıdan düzlemsel (kenar yüzü dokunun dış çemberinden okur)
    private static Mesh BuildDisc(string meshName, float radius, float height, int segments)
    {
        var mb = new CylinderBuffer();
        mb.Add(radius, 0f, height, segments, p => new Vector2(p.x * 0.5f + 0.5f, p.y * 0.5f + 0.5f), new Vector2(0.99f, 0.5f), true);
        return mb.ToMesh(meshName);
    }

    // Yüzeye oturan alçak plaka + ortasında mil (tek mesh; pivot gövde yüzeyinde, altı kapalı değil)
    private static Mesh BuildPlatter(string meshName, float radius, Vector2 plateUv, Vector2 spindleUv)
    {
        var mb = new CylinderBuffer();
        mb.Add(radius, 0f, PlatterHeight, RecordSegments, p => plateUv, plateUv, false);
        mb.Add(SpindleRadius, PlatterHeight, SpindleHeight, 8, p => spindleUv, spindleUv, false);
        return mb.ToMesh(meshName);
    }

    private class CylinderBuffer
    {
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> indices = new List<int>();

        private int AddVertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            positions.Add(p);
            normals.Add(n);
            uvs.Add(uv);
            return positions.Count - 1;
        }

        // capUv: birim daire noktasını (x, z) UV'ye çevirir
        public void Add(float radius, float y0, float y1, int segments, System.Func<Vector2, Vector2> capUv, Vector2 sideUv, bool closeBottom)
        {
            int topCenter = AddVertex(new Vector3(0f, y1, 0f), Vector3.up, capUv(Vector2.zero));
            int bottomCenter = closeBottom ? AddVertex(new Vector3(0f, y0, 0f), Vector3.down, capUv(Vector2.zero)) : -1;

            for (int i = 0; i < segments; i++)
            {
                float a0 = 2f * Mathf.PI * i / segments;
                float a1 = 2f * Mathf.PI * (i + 1) / segments;
                var u0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var u1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                var n0 = new Vector3(u0.x, 0f, u0.y);
                var n1 = new Vector3(u1.x, 0f, u1.y);

                int t0 = AddVertex(n0 * radius + Vector3.up * y1, Vector3.up, capUv(u0));
                int t1 = AddVertex(n1 * radius + Vector3.up * y1, Vector3.up, capUv(u1));
                indices.AddRange(new[] { topCenter, t1, t0 });

                if (closeBottom)
                {
                    int b0 = AddVertex(n0 * radius + Vector3.up * y0, Vector3.down, capUv(u0));
                    int b1 = AddVertex(n1 * radius + Vector3.up * y0, Vector3.down, capUv(u1));
                    indices.AddRange(new[] { bottomCenter, b0, b1 });
                }

                int s0 = AddVertex(n0 * radius + Vector3.up * y0, n0, sideUv);
                int s1 = AddVertex(n0 * radius + Vector3.up * y1, n0, sideUv);
                int s2 = AddVertex(n1 * radius + Vector3.up * y1, n1, sideUv);
                int s3 = AddVertex(n1 * radius + Vector3.up * y0, n1, sideUv);
                indices.AddRange(new[] { s0, s1, s2, s0, s2, s3 });
            }
        }

        public Mesh ToMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // ---------------------------------------------------------------- Mesh okuma

    private static List<Tri> ReadTris(Vector3[] v, int[] t)
    {
        var tris = new List<Tri>();
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            var bounds = new Bounds(a, Vector3.zero);
            bounds.Encapsulate(b);
            bounds.Encapsulate(c);
            tris.Add(new Tri { a = t[i], b = t[i + 1], c = t[i + 2], normal = Vector3.Cross(b - a, c - a).normalized, bounds = bounds });
        }
        return tris;
    }

    // Aynı konumda köşesi olan üçgenler aynı parça (union-find)
    private static List<List<int>> SplitParts(List<Tri> tris, Vector3[] v)
    {
        var root = new int[tris.Count];
        for (int i = 0; i < root.Length; i++) root[i] = i;

        var firstAt = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < tris.Count; i++)
        {
            foreach (int vi in new[] { tris[i].a, tris[i].b, tris[i].c })
            {
                Vector3Int key = Vector3Int.RoundToInt(v[vi] * WeldPrecision);
                if (firstAt.TryGetValue(key, out int other)) root[Find(root, i)] = Find(root, other);
                else firstAt[key] = i;
            }
        }

        var groups = new Dictionary<int, List<int>>();
        for (int i = 0; i < tris.Count; i++)
        {
            int r = Find(root, i);
            if (!groups.TryGetValue(r, out List<int> list)) groups[r] = list = new List<int>();
            list.Add(i);
        }
        return new List<List<int>>(groups.Values);
    }

    private static int Find(int[] root, int i)
    {
        while (root[i] != i) i = root[i] = root[root[i]];
        return i;
    }

    private static Bounds TrisBounds(List<Tri> tris, List<int> ids)
    {
        Bounds b = tris[ids[0]].bounds;
        foreach (int i in ids) b.Encapsulate(tris[i].bounds);
        return b;
    }

    private static Vector2 AverageUv(List<Tri> tris, List<int> ids, Vector2[] uv)
    {
        Vector2 sum = Vector2.zero;
        foreach (int i in ids) sum += uv[tris[i].a] + uv[tris[i].b] + uv[tris[i].c];
        return sum / (ids.Count * 3);
    }

    private static Mesh SaveMesh(Mesh mesh) => OpenableClosetBuilder.SaveOrReplaceMesh(mesh, $"{OutputFolder}/{mesh.name}.asset");

    private static void EnsureFolder(string path)
    {
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
    }
}
