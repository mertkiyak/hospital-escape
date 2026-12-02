using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Dijital duvar saati (ithappy prop_028). Ekrandaki rakamlar modelin kendi 3x5 piksel fontuyla, Inspector'daki
/// saat/dakikaya göre "Digits" alt nesnesinde üretilir; editörde değer değiştikçe anında güncellenir.
/// Gövde mesh'inin içine gömülü orijinal rakamlar (1145) Hospital Escape > Model > Seçili Dijital Saati Ayarlanabilir Yap
/// ile temizlenmiş olmalıdır, yoksa yeni rakamlar eskilerin üstüne biner.
/// Ekran yüzü yerel +Z'ye bakar; karşıdan bakana göre sağ taraf yerel -X'tir.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class DigitalClock : MonoBehaviour
{
    [Header("Saat")]
    [Range(0, 23)] public int hour = 11;
    [Range(0, 59)] public int minute = 45;

    [Header("Gösterim")]
    [Tooltip("Saat ile dakika arasına iki nokta koy (11:45). Kapalıysa orijinal model gibi 1145 yazar.")]
    public bool showColon = true;
    [Tooltip("Tek haneli saatin başına 0 koy (09:05). Kapalıysa ilk hane boş kalır ( 9:05).")]
    public bool leadingZero = true;
    [Tooltip("12 saat biçiminde göster (13:00 → 01:00, 00:00 → 12:00).")]
    public bool twelveHour = false;

    [Header("Ekran (yerel koordinat)")]
    [Tooltip("Rakam bloğunun merkezi (yerel X, Y).")]
    public Vector2 displayCenter = new Vector2(0f, 0.0795f);
    [Tooltip("Rakamların sığması gereken en geniş genişlik; sığmazsa pikseller daralır.")]
    public float displayWidth = 0.40f;
    [Tooltip("Rakamların durduğu yüzey (yerel Z); ekranın biraz önünde olmalı.")]
    public float faceZ = 0.04166f;
    [Tooltip("Bir piksel hücresinin boyu (genişlik, yükseklik).")]
    public Vector2 pixelSize = new Vector2(0.0267f, 0.021f);
    [Tooltip("Rakam rengi: gövde malzemesinin palet dokusunda okunacak UV.")]
    public Vector2 digitUV = new Vector2(0.885f, 0.043f);

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onTimeChanged;

    private const string DigitsName = "Digits";
    private const int Rows = 5;

    // 3x5 piksel font, satırlar yukarıdan aşağı (orijinal modeldeki 1, 4, 5 ile birebir)
    private static readonly string[] Font =
    {
        "111101101101111", // 0
        "011001001001001", // 1
        "111001111100111", // 2
        "111001111001111", // 3
        "101101111001001", // 4
        "111100111001111", // 5
        "111100111101111", // 6
        "111001001001001", // 7
        "111101111101111", // 8
        "111101111001111", // 9
    };

    private Mesh mesh;

    public int TotalMinutes => hour * 60 + minute;

    /// <summary>Saati ayarlar; taşan değerler gün içinde sarar (25:70 → 02:10).</summary>
    public void SetTime(int newHour, int newMinute)
    {
        int total = ((newHour * 60 + newMinute) % 1440 + 1440) % 1440;
        if (total == TotalMinutes) return;
        hour = total / 60;
        minute = total % 60;
        Rebuild();
        onTimeChanged?.Invoke();
    }

    public void AddMinutes(int minutes) => SetTime(hour, minute + minutes);
    public void AddHours(int hours) => SetTime(hour + hours, minute);

    private void OnEnable() => Rebuild();

    private void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
    }

    private void OnValidate()
    {
        hour = Mathf.Clamp(hour, 0, 23);
        minute = Mathf.Clamp(minute, 0, 59);
#if UNITY_EDITOR
        // OnValidate içinde nesne oluşturulamaz; bir sonraki editör karesinde kur
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && isActiveAndEnabled) Rebuild(); };
#endif
    }

    /// <summary>Rakam mesh'ini güncel saate göre yeniden kurar.</summary>
    public void Rebuild()
    {
        MeshFilter filter = GetDigitsFilter();
        if (mesh == null) mesh = new Mesh { name = "DigitalClock_Digits", hideFlags = HideFlags.DontSave };

        string text = FormatTime();
        int columns = 0;
        for (int i = 0; i < text.Length; i++) columns += GlyphWidth(text[i]) + (i > 0 ? 1 : 0);

        float cellW = Mathf.Min(pixelSize.x, displayWidth / columns);
        float cellH = pixelSize.y;
        float top = displayCenter.y + Rows * cellH * 0.5f;
        float cursor = -columns * cellW * 0.5f; // karşıdan bakana göre soldan sağa

        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (char c in text)
        {
            int width = GlyphWidth(c);
            for (int row = 0; row < Rows; row++)
            {
                // Satırdaki ardışık yanık pikseller tek dörtgen olur
                for (int col = 0; col < width; col++)
                {
                    if (!IsLit(c, row, col)) continue;
                    int end = col;
                    while (end + 1 < width && IsLit(c, row, end + 1)) end++;
                    AddQuad(vertices, triangles, cursor + col * cellW, cursor + (end + 1) * cellW,
                        top - (row + 1) * cellH, top - row * cellH);
                    col = end;
                }
            }
            cursor += (width + 1) * cellW;
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetNormals(Fill(vertices.Count, Vector3.forward));
        mesh.SetUVs(0, Fill(vertices.Count, digitUV));
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        filter.sharedMesh = mesh;
    }

    private string FormatTime()
    {
        int h = hour;
        if (twelveHour)
        {
            h %= 12;
            if (h == 0) h = 12;
        }
        string hours = h < 10 ? (leadingZero ? "0" : " ") + h : h.ToString();
        return hours + (showColon ? ":" : "") + minute.ToString("00");
    }

    private static int GlyphWidth(char c) => c == ':' ? 1 : 3;

    private static bool IsLit(char c, int row, int col)
    {
        if (c == ':') return row == 1 || row == 3;
        if (c < '0' || c > '9') return false;
        return Font[c - '0'][row * 3 + col] == '1';
    }

    // x0/x1 karşıdan bakana göre (sağ = yerel -X); yüz +Z'ye bakar
    private void AddQuad(List<Vector3> vertices, List<int> triangles, float x0, float x1, float y0, float y1)
    {
        float cx = displayCenter.x;
        int i = vertices.Count;
        vertices.Add(new Vector3(cx - x0, y0, faceZ)); // sol alt
        vertices.Add(new Vector3(cx - x0, y1, faceZ)); // sol üst
        vertices.Add(new Vector3(cx - x1, y1, faceZ)); // sağ üst
        vertices.Add(new Vector3(cx - x1, y0, faceZ)); // sağ alt
        triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
    }

    private static List<T> Fill<T>(int count, T value)
    {
        var list = new List<T>(count);
        for (int i = 0; i < count; i++) list.Add(value);
        return list;
    }

    private MeshFilter GetDigitsFilter()
    {
        Transform digits = transform.Find(DigitsName);
        if (digits == null)
        {
            var go = new GameObject(DigitsName);
            go.layer = gameObject.layer;
            digits = go.transform;
            digits.SetParent(transform, false);
        }

        MeshFilter filter = digits.GetComponent<MeshFilter>();
        if (filter == null) filter = digits.gameObject.AddComponent<MeshFilter>();
        MeshRenderer renderer = digits.GetComponent<MeshRenderer>();
        if (renderer == null)
        {
            renderer = digits.gameObject.AddComponent<MeshRenderer>();
            MeshRenderer body = GetComponent<MeshRenderer>();
            if (body != null) renderer.sharedMaterial = body.sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // ekrana yapışık
        }
        return filter;
    }
}
