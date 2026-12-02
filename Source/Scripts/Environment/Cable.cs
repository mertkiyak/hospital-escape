using System;
using UnityEngine;

/// <summary>
/// Ayarlanabilir kablo: iki nokta arasında, gerçek bir kablo gibi zincir eğrisiyle (katener) sarkan boru mesh'i üretir.
/// Uçlar birer Transform'dur: varsayılan olarak "Baslangic" ve "Bitis" alt nesneleri kullanılır, Scene görünümünde tutamaçlarla
/// sürüklenir; başka bir nesne de atanabilir (o zaman kablo onu izler). Uçlar farklı yükseklikteyse en alçak nokta alçak uca kayar.
/// Sarkma hep dünyada aşağı doğrudur; ölçüler ölçekten etkilenmez (metre).
/// Collider'ı yoktur, tıklamaları engellemez. Renk MaterialPropertyBlock ile verilir, malzeme paylaşılır.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class Cable : MonoBehaviour
{
    public const string MaterialPath = "Assets/Materials/Kablo.mat";

    private const string StartName = "Baslangic";
    private const string EndName = "Bitis";

    [Header("Uçlar")]
    [Tooltip("Boşsa \"Baslangic\" alt nesnesi oluşturulur. Başka bir nesne atanırsa kablo onu izler.")]
    public Transform startPoint;
    [Tooltip("Boşsa \"Bitis\" alt nesnesi oluşturulur. Başka bir nesne atanırsa kablo onu izler.")]
    public Transform endPoint;

    [Header("Şekil")]
    [Tooltip("Uçları birleştiren düz çizginin ortasından kablonun ne kadar aşağı sarktığı (metre). 0 = gergin.")]
    [Min(0f)] public float sag = 0.25f;

    [Header("Görünüm")]
    public Color color = new Color(0.08f, 0.08f, 0.09f);
    [Tooltip("Kablonun çapı (metre).")]
    [Min(0.001f)] public float thickness = 0.02f;

    [Header("Kesinlik")]
    [Tooltip("Kablo boyunca parça sayısı. Arttıkça kavis yumuşar.")]
    [Range(1, 128)] public int lengthSegments = 24;
    [Tooltip("Kesitin kenar sayısı. 3 = üçgen, 6 = low-poly, 16+ = yuvarlak.")]
    [Range(3, 24)] public int radialSides = 6;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Mesh mesh;
    private Material fallbackMaterial;
    private MaterialPropertyBlock block;
    private Matrix4x4 builtMatrix;
    private Vector3 builtStart;
    private Vector3 builtEnd;

    /// <summary>Uçlar arası düz mesafe. Atanınca bitiş noktası aynı doğrultuda taşınır.</summary>
    public float Length
    {
        get => startPoint != null && endPoint != null ? Vector3.Distance(startPoint.position, endPoint.position) : 0f;
        set
        {
            Vector3 direction = endPoint.position - startPoint.position;
            if (direction.sqrMagnitude < 1e-8f) direction = transform.right;
            endPoint.position = startPoint.position + direction.normalized * Mathf.Max(value, 0.01f);
            Rebuild();
        }
    }

    /// <summary>Sarkan kablonun eğri boyunca gerçek uzunluğu.</summary>
    public float ArcLength { get; private set; }

    private void OnEnable() => Rebuild();

    private void Update()
    {
        // Uçlar ya da nesne taşındıysa; silinen uç da yeniden oluşturulur
        if (startPoint == null || endPoint == null
            || transform.localToWorldMatrix != builtMatrix
            || startPoint.position != builtStart || endPoint.position != builtEnd) Rebuild();
    }

    private void OnDestroy()
    {
        DestroyOwned(mesh);
        DestroyOwned(fallbackMaterial);
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        // OnValidate içinde nesne oluşturulamaz; bir sonraki editör karesinde kur
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && isActiveAndEnabled) Rebuild(); };
#endif
    }

#if UNITY_EDITOR
    private void Reset()
    {
        var material = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null) GetComponent<MeshRenderer>().sharedMaterial = material;
    }
#endif

    /// <summary>Mesh'i ve rengi güncel ayarlara göre yeniden kurar. Alanlar koddan değiştirildiğinde çağrılmalıdır.</summary>
    public void Rebuild()
    {
        EnsurePoints();
        if (mesh == null) mesh = new Mesh { name = "Cable", hideFlags = HideFlags.DontSave };
        BuildMesh();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        ApplyColor();
    }

    private void EnsurePoints()
    {
        // Bitişi önceden atanmış kabloda başlangıç eskiden olduğu gibi pivotta kalır; yeni kablo pivotun iki yanına açılır
        if (startPoint == null) startPoint = GetOrCreatePoint(StartName, endPoint != null ? 0f : -1f);
        if (endPoint == null) endPoint = GetOrCreatePoint(EndName, 1f);
    }

    private Transform GetOrCreatePoint(string pointName, float offset)
    {
        Transform point = transform.Find(pointName);
        if (point != null) return point;

        var go = new GameObject(pointName);
        go.layer = gameObject.layer;
        point = go.transform;
        point.SetParent(transform, false);
        point.position = transform.position + transform.right * offset;
        return point;
    }

    private void BuildMesh()
    {
        int rings = lengthSegments + 1;
        int sides = radialSides;
        var vertices = new Vector3[rings * sides + 2 * (sides + 1)];
        var normals = new Vector3[vertices.Length];
        var triangles = new int[(lengthSegments * sides * 2 + 2 * sides) * 3];

        Vector3 start = startPoint.position;
        Vector3 end = endPoint.position;
        Vector3 flat = end - start;
        float rise = flat.y;
        flat.y = 0f;
        float span = flat.magnitude;
        float radius = thickness * 0.5f;

        // Eğri tek bir düşey düzlemde kaldığı için yan vektör sabittir; kablo boyunca burulma olmaz
        Vector3 across = span > 1e-4f ? flat / span : Vector3.right;
        Vector3 side = Vector3.Cross(across, Vector3.down).normalized;

        // Tam düşey uçlarda yatay mesafe sıfıra düşüp denklemi bozmasın
        double solveSpan = Math.Max(span, 0.001f);
        double spanScale = span / solveSpan;
        SolveCatenary(solveSpan, rise, sag, out double scale, out double thetaStart, out double thetaEnd);
        double slopeStart = Math.Sinh(thetaStart);
        double slopeEnd = Math.Sinh(thetaEnd);
        double heightStart = Math.Cosh(thetaStart);
        ArcLength = (float)(scale * (slopeEnd - slopeStart));

        Vector3 firstTangent = Vector3.zero, lastTangent = Vector3.zero;
        for (int i = 0; i < rings; i++)
        {
            // Eğim, eğri boyunca doğrusal değişir: halkalar kablo boyunca eşit aralıklı olur
            double slope = slopeStart + (slopeEnd - slopeStart) * i / lengthSegments;
            double theta = Math.Asinh(slope);
            float x = (float)(scale * (theta - thetaStart) * spanScale);
            float y = (float)(scale * (Math.Sqrt(1.0 + slope * slope) - heightStart));

            Vector3 center = start + across * x + Vector3.up * y;
            Vector3 tangent = (across + Vector3.up * (float)slope).normalized;
            Vector3 normal = Vector3.Cross(tangent, side).normalized;
            if (i == 0) firstTangent = tangent;
            lastTangent = tangent;

            for (int j = 0; j < sides; j++)
            {
                float angle = j * Mathf.PI * 2f / sides;
                Vector3 direction = normal * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                vertices[i * sides + j] = center + direction * radius;
                normals[i * sides + j] = direction;
            }
        }

        int index = 0;
        for (int i = 0; i < lengthSegments; i++)
        {
            for (int j = 0; j < sides; j++)
            {
                int a = i * sides + j;
                int b = (i + 1) * sides + j;
                int c = i * sides + (j + 1) % sides;
                int d = (i + 1) * sides + (j + 1) % sides;
                triangles[index++] = a; triangles[index++] = b; triangles[index++] = c;
                triangles[index++] = c; triangles[index++] = b; triangles[index++] = d;
            }
        }

        // Uç kapakları: sert kenar için halkanın köşeleri ayrı vertex
        AddCap(vertices, normals, triangles, ref index, rings * sides, 0, start, -firstTangent, true);
        AddCap(vertices, normals, triangles, ref index, rings * sides + sides + 1, lengthSegments * sides, end, lastTangent, false);

        // Dünya uzayında kuruldu; yerel uzaya çevir ki ölçek kalınlığı ve uzunluğu bozmasın
        Matrix4x4 worldToLocal = transform.worldToLocalMatrix;
        Matrix4x4 normalToLocal = transform.localToWorldMatrix.transpose;
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = worldToLocal.MultiplyPoint3x4(vertices[i]);
            normals[i] = normalToLocal.MultiplyVector(normals[i]).normalized;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        builtMatrix = transform.localToWorldMatrix;
        builtStart = start;
        builtEnd = end;
    }

    /// <summary>
    /// y = scale * cosh(theta), x = scale * theta eğrisini iki uçtan ve istenen sarkmadan geçirir.
    /// halfAngle büyüdükçe kablo gevşer; uçlar arası orta noktadaki sarkma buna göre ikiye bölerek aranır.
    /// </summary>
    private static void SolveCatenary(double span, double rise, double sag,
        out double scale, out double thetaStart, out double thetaEnd)
    {
        double low = 1e-5, high = 30.0;
        for (int i = 0; i < 60; i++)
        {
            double middle = Math.Sqrt(low * high);
            if (MidpointSag(span, rise, middle) < sag) low = middle;
            else high = middle;
        }

        double halfAngle = Math.Sqrt(low * high);
        double midTheta = MidTheta(span, rise, halfAngle);
        scale = span / (2.0 * halfAngle);
        thetaStart = midTheta - halfAngle;
        thetaEnd = midTheta + halfAngle;
    }

    private static double MidpointSag(double span, double rise, double halfAngle)
    {
        double midTheta = MidTheta(span, rise, halfAngle);
        double scale = span / (2.0 * halfAngle);
        return rise * 0.5 - scale * (Math.Cosh(midTheta) - Math.Cosh(midTheta - halfAngle));
    }

    // Eğrinin uçlar arasındaki orta noktası; yükseklik farkı en alçak noktayı alçak uca kaydırır
    private static double MidTheta(double span, double rise, double halfAngle) =>
        Math.Asinh(rise * halfAngle / (span * Math.Sinh(halfAngle)));

    private void AddCap(Vector3[] vertices, Vector3[] normals, int[] triangles, ref int index,
        int first, int ring, Vector3 center, Vector3 normal, bool isStart)
    {
        int sides = radialSides;
        int centerIndex = first + sides;
        vertices[centerIndex] = center;
        normals[centerIndex] = normal;
        for (int j = 0; j < sides; j++)
        {
            vertices[first + j] = vertices[ring + j];
            normals[first + j] = normal;

            int next = first + (j + 1) % sides;
            triangles[index++] = centerIndex;
            triangles[index++] = isStart ? first + j : next;
            triangles[index++] = isStart ? next : first + j;
        }
    }

    private void ApplyColor()
    {
        MeshRenderer target = GetComponent<MeshRenderer>();
        if (target.sharedMaterial == null) target.sharedMaterial = GetFallbackMaterial();

        if (block == null) block = new MaterialPropertyBlock();
        block.Clear();
        block.SetColor(BaseColorId, color);
        target.SetPropertyBlock(block);
    }

    private Material GetFallbackMaterial()
    {
        if (fallbackMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            fallbackMaterial = new Material(shader) { name = "Cable", hideFlags = HideFlags.DontSave };
        }
        return fallbackMaterial;
    }

    private static void DestroyOwned(UnityEngine.Object owned)
    {
        if (owned == null) return;
        if (Application.isPlaying) Destroy(owned);
        else DestroyImmediate(owned);
    }
}
