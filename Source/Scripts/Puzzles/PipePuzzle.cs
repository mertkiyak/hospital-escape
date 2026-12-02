using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Karonun üzerindeki boru deseni (dönüş 0'daki hali). Dönüşler saat yönünde 90°'lik adımlardır.</summary>
public enum PipeTileType
{
    Empty,        // boş plaka
    Straight,     // düz: üst-alt
    Corner,       // köşe: üst-sağ
    DoubleCorner, // çift köşe: üst-sağ + alt-sol (iki ayrı hat)
    Bridge        // köprü: üst-alt + sağ-sol, sağ-sol üstten geçer; hatlar karışmaz
}

[System.Serializable]
public class PipeTileData
{
    public PipeTileType type;

    [Tooltip("Başlangıç dönüşü (saat yönünde 90°'lik adım sayısı).")]
    [Range(0, 3)] public int rotation;

    [Tooltip("Üreticinin bulduğu çözümdeki dönüş. Bilgi/test içindir; çözüm kontrolü akışa bakar, bu değere değil.")]
    [Range(0, 3)] public int solutionRotation;

    [Tooltip("Sabit karo tıklanınca dönmez. Köprüler simetrik olduğu için üretimde sabit yapılır.")]
    public bool fixedTile;
}

[System.Serializable]
public class PipeChannel
{
    public string name = "Hat";
    public Color color = Color.white;

    [Tooltip("Rengin panele girdiği sütun (üst kenar, soldan 0).")]
    [Min(0)] public int sourceColumn;

    [Tooltip("Rengin ulaşması gereken çıkış sütunu (alt kenar, soldan 0).")]
    [Min(0)] public int sinkColumn;

    public PipeChannel() { }

    public PipeChannel(string name, Color color, int sourceColumn, int sinkColumn)
    {
        this.name = name;
        this.color = color;
        this.sourceColumn = sourceColumn;
        this.sinkColumn = sinkColumn;
    }
}

/// <summary>
/// Döner karolu boru bulmacası. Üst kenardaki her renkli giriş, karolardaki borular üzerinden akar; geçtiği borular
/// o rengin ışığıyla yanar. Her renk alt kenarda kendi çıkışına (ve sadece o renk) ulaşınca bulmaca çözülür,
/// karolar kilitlenir ve <see cref="onSolved"/> çalışır (ör. dolap kapağının kilidini aç + aç).
/// Karoya tıklamak onu saat yönünde 90° döndürür. Durum <see cref="PuzzleMemory"/> ile sahne geçişlerinde korunur.
///
/// Panel yüzü yerel -Z'ye bakar (karşıdan bakana göre sağ = +X, yukarı = +Y); arka yüzü (z = 0) duvara yaslanır.
/// Görsel hiyerarşi (Panel, Karolar, Uclar) kalıcı alt nesnelerdir; mesh'ler her OnEnable'da yeniden üretilir.
/// Sahneye eklemek için: Hospital Escape > Bulmaca > Boru Bulmacası Ekle.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class PipePuzzle : MonoBehaviour
{
    [Header("Izgara")]
    [Range(2, 8)] public int width = 5;
    [Range(2, 8)] public int height = 5;

    [Tooltip("Bir karonun kenar uzunluğu (metre).")]
    [Min(0.01f)] public float tileSize = 0.08f;

    [Header("Renkli Hatlar")]
    [Tooltip("Her hat üstte kendi sütunundan girer, altta kendi sütunundan çıkmalıdır. Sütunlar birbirinden farklı olmalı.")]
    public PipeChannel[] channels =
    {
        new PipeChannel("Kırmızı", new Color(0.95f, 0.25f, 0.22f), 0, 3),
        new PipeChannel("Mavi", new Color(0.25f, 0.62f, 0.98f), 1, 0),
        new PipeChannel("Sarı", new Color(1.00f, 0.84f, 0.22f), 3, 4),
        new PipeChannel("Yeşil", new Color(0.40f, 0.86f, 0.32f), 4, 1),
    };

    [Header("Karolar (satır satır, üstten; Inspector'daki butonlarla üretilir)")]
    public PipeTileData[] tiles;

    [Header("Üretim")]
    [Tooltip("Son üretimin tohumu (aynı tohum aynı bulmacayı verir).")]
    public int seed;

    [Tooltip("Yolun geçtiği karolara, işe yaramayan ikinci bir boru (köprü / çift köşe) ekleme olasılığı. Arttıkça zorlaşır.")]
    [Range(0f, 1f)] public float decoyChance = 0.25f;

    [Tooltip("Bir hattın en kısa yoldan en fazla kaç karo uzun dolaşabileceği.")]
    [Range(0, 8)] public int extraLength = 4;

    [Header("Etkileşim")]
    [Tooltip("Doluysa karolar sadece bu görünüşte tıklanır. Boşsa oyun başında paneli saran FocusZone'un görünüşü kullanılır.")]
    public CameraView onlyInView;

    [Range(0.05f, 1f)] public float rotateDuration = 0.15f;

    [Tooltip("Son karo yerine oturduktan sonra 'Çözüldü' olayına kadar beklenecek süre (sn); yanan hatlar görünsün diye.")]
    [Min(0f)] public float solveDelay = 0.6f;

    [Header("Görünüm")]
    [Tooltip("Emisyonu açık URP/Lit malzeme. Boşsa çalışma anında oluşturulur. Renkler MaterialPropertyBlock ile verilir.")]
    public Material material;

    public Color panelColor = new Color(0.16f, 0.16f, 0.18f);
    public Color tileColor = new Color(0.32f, 0.32f, 0.34f);
    public Color fixedTileColor = new Color(0.22f, 0.22f, 0.24f);

    [Tooltip("Akış geçmeyen boruların rengi.")]
    public Color pipeColor = new Color(0.10f, 0.10f, 0.11f);

    [Tooltip("Akış geçen boruların ışıma gücü.")]
    [Min(0f)] public float glow = 1.5f;

    [Header("Olaylar")]
    [Tooltip("Oyuncu bulmacayı çözdüğünde (ör. kapak: SetLocked(false) + Open()).")]
    public UnityEvent onSolved;

    [Tooltip("Sahneye dönüldüğünde bulmaca zaten çözülmüşse (ör. kapak: SetLocked(false)).")]
    public UnityEvent onRestored;

    [Tooltip("Her karo dönüşünde (ses vb.).")]
    public UnityEvent onTileRotated;

    // Kurulan görsel hiyerarşi
    [SerializeField, HideInInspector] private MeshFilter panelFilter;
    [SerializeField, HideInInspector] private PipeTile[] tileObjects;
    [SerializeField, HideInInspector] private MeshRenderer[] sourceStubs;
    [SerializeField, HideInInspector] private MeshRenderer[] sinkStubs;
    [SerializeField, HideInInspector] private MeshRenderer[] lamps;

    private const string PanelName = "Panel", TilesName = "Karolar", PortsName = "Uclar";

    // Kenarlar saat yönünde: 0 üst, 1 sağ, 2 alt, 3 sol. Segment = bağladığı kenarların bit maskesi.
    private const int Up = 0, Right = 1, Down = 2, Left = 3;
    private static readonly int[] DRow = { -1, 0, 1, 0 };
    private static readonly int[] DCol = { 0, 1, 0, -1 };
    private static readonly int[][] BaseSegments =
    {
        new int[0],                                              // Empty
        new[] { 1 << Up | 1 << Down },                           // Straight
        new[] { 1 << Up | 1 << Right },                          // Corner
        new[] { 1 << Up | 1 << Right, 1 << Down | 1 << Left },   // DoubleCorner
        new[] { 1 << Up | 1 << Down, 1 << Right | 1 << Left },   // Bridge (ikincisi üstten geçer)
    };

    private static readonly Color LampOff = new Color(0.12f, 0.06f, 0.06f);
    private static readonly Color LampWrong = new Color(1f, 0.18f, 0.12f);
    private static readonly Color LampRight = new Color(0.3f, 1f, 0.35f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Çalışma durumu
    private int[] rot;          // karoların şu anki dönüşü
    private bool[] spinning;    // dönüş animasyonundaki karolar akışı keser
    private bool solved;
    private int[] segFlow;      // [karo * 2 + segment] -> içinden geçen hatların bit maskesi
    private int[] sinkFlow;     // [hat] -> o hattın çıkışına ulaşan hatların bit maskesi

    // Üretim (yol arama) durumu
    private int budget;
    private int[] routeOrder, routeUsed, routeOwner;
    private List<int> routeSteps;
    private System.Random routeRng;

    private readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
    private Material fallbackMaterial;
    private MaterialPropertyBlock block;

    private float PanelDepth => tileSize * 0.3f;
    private float PlateThickness => tileSize * 0.12f;
    private float PipeHeight => tileSize * 0.1f;
    private float PipeWidth => tileSize * 0.17f;
    private float SideMargin => tileSize * 0.35f;
    private float TopBand => tileSize * 0.75f;
    private float BottomBand => tileSize * 1.3f;
    private float GridTop => height * tileSize * 0.5f;

    /// <summary>Panelin yerel boyutu (genişlik, yükseklik).</summary>
    public Vector2 PanelSize => new Vector2(width * tileSize + 2f * SideMargin, height * tileSize + TopBand + BottomBand);

    /// <summary>Panel merkezinin, ızgara merkezine (nesnenin pivotu) göre yerel Y kayması.</summary>
    public float PanelCenterY => (TopBand - BottomBand) * 0.5f;

    public bool IsSolved => solved;

    private string MemoryKey => PuzzleMemory.KeyOf(this);

    // ---------------------------------------------------------------- Unity

    private void OnEnable()
    {
        rot = null;
        Refresh();
    }

    private void Start()
    {
        if (!Application.isPlaying) return;

        if (onlyInView == null) onlyInView = FindEnclosingView();
        if (tileObjects != null)
            foreach (PipeTile tile in tileObjects)
                if (tile != null) tile.onlyInView = onlyInView;

        if (solved) onRestored?.Invoke();
    }

    private void OnDestroy()
    {
        DestroyMeshes();
        if (fallbackMaterial != null) DestroyAsset(fallbackMaterial);
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        // OnValidate içinde nesne oluşturulamaz; bir sonraki editör karesinde kur. Oyun sırasında durumu bozma.
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || !isActiveAndEnabled || Application.isPlaying) return;
            rot = null;
            Refresh();
        };
#endif
    }

    // ---------------------------------------------------------------- Oynanış

    public bool CanRotate(int i) =>
        Application.isPlaying && !solved && rot != null && i >= 0 && i < rot.Length &&
        !tiles[i].fixedTile && tiles[i].type != PipeTileType.Empty;

    /// <summary>Karoyu saat yönünde 90° döndürür (PipeTile tıklanınca çağırır).</summary>
    public void RotateTile(int i)
    {
        if (!CanRotate(i)) return;

        rot[i] = (rot[i] + 1) & 3;
        spinning[i] = true;
        tileObjects[i].Spin(rotateDuration);
        UpdateFlow();
        PuzzleMemory.Save(MemoryKey, rot);
        onTileRotated?.Invoke();
    }

    internal void OnTileSettled(int i)
    {
        if (spinning == null || i < 0 || i >= spinning.Length) return;
        spinning[i] = false;
        if (UpdateFlow() && !solved && !AnySpinning()) Solve();
    }

    /// <summary>Test için: karoları çözüm dönüşlerine getirir. Oyundaysa bulmacayı çözer (olaylar çalışır).</summary>
    public void ApplySolution()
    {
        if (!Application.isPlaying || rot == null || solved) return;
        for (int i = 0; i < rot.Length; i++)
        {
            rot[i] = tiles[i].solutionRotation & 3;
            spinning[i] = false;
            tileObjects[i].SetSteps(rot[i]);
        }
        PuzzleMemory.Save(MemoryKey, rot);
        if (UpdateFlow()) Solve();
    }

    /// <summary>Editörde: çözümü kaydetmeden gösterir; bir sonraki Refresh başlangıç dönüşlerine geri getirir.</summary>
    public void PreviewSolution()
    {
        if (Application.isPlaying || rot == null || !HasStructure()) return;
        for (int i = 0; i < rot.Length; i++)
        {
            rot[i] = tiles[i].solutionRotation & 3;
            tileObjects[i].SetSteps(rot[i]);
        }
        UpdateFlow();
    }

    /// <summary>Şu anki dönüşlerle her hat kendi çıkışına ulaşıyor mu (olay tetiklemez).</summary>
    public bool CheckSolved() => rot != null && Simulate(rot, null);

    private bool AnySpinning()
    {
        foreach (bool s in spinning)
            if (s) return true;
        return false;
    }

    private void Solve()
    {
        solved = true;
        StartCoroutine(SolvedRoutine());
    }

    private IEnumerator SolvedRoutine()
    {
        if (solveDelay > 0f) yield return new WaitForSeconds(solveDelay);
        Sfx.Solved();
        onSolved?.Invoke();
    }

    // Paneli içine alan en küçük FocusZone'un görünüşü
    private CameraView FindEnclosingView()
    {
        Vector3 point = transform.TransformPoint(0f, 0f, -PanelDepth);
        CameraView best = null;
        float bestVolume = float.MaxValue;
        foreach (FocusZone zone in FindObjectsByType<FocusZone>())
        {
            if (zone.view == null) continue;
            foreach (Collider col in zone.GetComponents<Collider>())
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

    // ---------------------------------------------------------------- Akış

    // Her hattı girişinden takip eder; çıkışlara ulaşanları ve geçtiği segmentleri işaretler.
    // Segmentlerin hepsi iki kenarlı olduğu için akış dallanmaz, döngü kuramaz.
    private bool Simulate(int[] rotations, bool[] blocked)
    {
        int count = width * height;
        if (segFlow == null || segFlow.Length != count * 2) segFlow = new int[count * 2];
        if (sinkFlow == null || sinkFlow.Length != channels.Length) sinkFlow = new int[channels.Length];
        System.Array.Clear(segFlow, 0, segFlow.Length);
        System.Array.Clear(sinkFlow, 0, sinkFlow.Length);

        for (int k = 0; k < channels.Length; k++)
        {
            int bit = 1 << k;
            int r = 0, c = channels[k].sourceColumn, entry = Up;
            if (c < 0 || c >= width) continue;

            for (int guard = 0; guard <= count * 2; guard++)
            {
                int i = r * width + c;
                if (blocked != null && blocked[i]) break;

                int seg = SegmentAt(i, rotations[i], entry, out int mask);
                if (seg < 0) break; // boru yok: akış burada kalır
                segFlow[i * 2 + seg] |= bit;

                int exit = EdgeOf(mask & ~(1 << entry));
                int nr = r + DRow[exit], nc = c + DCol[exit];
                if (nr >= height)
                {
                    int sink = SinkAtColumn(c);
                    if (sink >= 0) sinkFlow[sink] |= bit;
                    break;
                }
                if (nr < 0 || nc < 0 || nc >= width) break; // kenardan taşan akış boşa gider

                r = nr;
                c = nc;
                entry = (exit + 2) & 3;
            }
        }

        if (channels.Length == 0) return false;
        for (int k = 0; k < channels.Length; k++)
            if (sinkFlow[k] != 1 << k) return false;
        return true;
    }

    private int SegmentAt(int i, int rotation, int edge, out int mask)
    {
        int[] segs = BaseSegments[(int)tiles[i].type];
        for (int s = 0; s < segs.Length; s++)
        {
            mask = RotateMask(segs[s], rotation);
            if ((mask & 1 << edge) != 0) return s;
        }
        mask = 0;
        return -1;
    }

    private int SinkAtColumn(int column)
    {
        for (int k = 0; k < channels.Length; k++)
            if (channels[k].sinkColumn == column) return k;
        return -1;
    }

    private static int RotateMask(int mask, int steps)
    {
        steps &= 3;
        return ((mask << steps) | (mask >> (4 - steps))) & 15;
    }

    private static int EdgeOf(int bit) => bit == 1 ? Up : bit == 2 ? Right : bit == 4 ? Down : Left;

    private static bool IsStraight(int mask) => mask == (1 << Up | 1 << Down) || mask == (1 << Right | 1 << Left);

    // ---------------------------------------------------------------- Üretim

    /// <summary>
    /// Verilen tohumla yeni, çözülebilir bir bulmaca üretir: her hat için girişten çıkışa rastgele bir yol çizer
    /// (yollar karo kenarlarını paylaşmaz, kesişmeler köprü/çift köşe olur), boş karoları yem borularla doldurur
    /// ve karıştırır. Görseli güncellemek için ardından <see cref="Refresh"/> çağrılmalı.
    /// </summary>
    public bool Generate(int newSeed)
    {
        EnsureData();
        if (!ValidateChannels(out string error))
        {
            Debug.LogError($"[{name}] Bulmaca üretilemedi: {error}", this);
            return false;
        }

        var rng = new System.Random(newSeed);
        for (int attempt = 0; attempt < 50; attempt++)
        {
            PipeTileData[] result = TryGenerate(rng);
            if (result == null) continue;

            seed = newSeed;
            tiles = result;
            Scramble(rng);
            rot = null;
            return true;
        }

        Debug.LogError($"[{name}] Bulmaca üretilemedi: hatlar ızgaraya sığmıyor. Izgarayı büyüt veya 'Extra Length'i artır.", this);
        return false;
    }

    /// <summary>Karoları yeniden karıştırır (yollar aynı kalır).</summary>
    public void Scramble() => Scramble(new System.Random(System.Environment.TickCount));

    private void Scramble(System.Random rng)
    {
        EnsureData();
        var rotations = new int[tiles.Length];
        for (int attempt = 0; attempt < 200; attempt++)
        {
            for (int i = 0; i < tiles.Length; i++)
                rotations[i] = tiles[i].fixedTile ? tiles[i].solutionRotation : rng.Next(4);

            // Başlangıçta hiçbir renk kendi çıkışına ulaşmasın
            Simulate(rotations, null);
            bool anyConnected = false;
            for (int k = 0; k < channels.Length; k++)
                if ((sinkFlow[k] & 1 << k) != 0) anyConnected = true;
            if (!anyConnected) break;
        }

        for (int i = 0; i < tiles.Length; i++) tiles[i].rotation = rotations[i];
        rot = null;
    }

    private bool ValidateChannels(out string error)
    {
        error = null;
        if (channels == null || channels.Length == 0) error = "en az bir renkli hat gerekli.";
        else if (channels.Length > width) error = "hat sayısı sütun sayısından fazla.";
        else
        {
            for (int a = 0; a < channels.Length && error == null; a++)
            for (int b = a + 1; b < channels.Length; b++)
            {
                if (channels[a].sourceColumn == channels[b].sourceColumn) error = $"'{channels[a].name}' ile '{channels[b].name}' aynı giriş sütununda.";
                else if (channels[a].sinkColumn == channels[b].sinkColumn) error = $"'{channels[a].name}' ile '{channels[b].name}' aynı çıkış sütununda.";
                if (error != null) break;
            }
        }
        return error == null;
    }

    private PipeTileData[] TryGenerate(System.Random rng)
    {
        int count = width * height;
        routeRng = rng;
        routeUsed = new int[count];
        routeSteps = new List<int>();
        routeOrder = new int[channels.Length];
        for (int k = 0; k < routeOrder.Length; k++) routeOrder[k] = k;
        Shuffle(routeOrder, rng);

        // Köşedeki giriş/çıkış karosunun sadece iki boş kenarı vardır; başka hat oradan geçerse sahibi giremez
        routeOwner = new int[count];
        for (int i = 0; i < count; i++) routeOwner[i] = -1;
        for (int k = 0; k < channels.Length; k++)
        {
            if (channels[k].sourceColumn == 0 || channels[k].sourceColumn == width - 1) routeOwner[channels[k].sourceColumn] = k;
            if (channels[k].sinkColumn == 0 || channels[k].sinkColumn == width - 1) routeOwner[(height - 1) * width + channels[k].sinkColumn] = k;
        }

        budget = 100000;
        if (!RouteChannel(0)) return null;

        var segments = new List<int>[count];
        for (int i = 0; i < count; i++) segments[i] = new List<int>(2);
        foreach (int step in routeSteps) segments[step >> 4].Add(step & 15);

        var result = new PipeTileData[count];
        for (int i = 0; i < count; i++) result[i] = MakeTile(segments[i], rng);

        // Güvence: çözüm dönüşleri gerçekten çözüyor mu
        PipeTileData[] previous = tiles;
        tiles = result;
        var solution = new int[count];
        for (int i = 0; i < count; i++) solution[i] = result[i].solutionRotation;
        bool ok = Simulate(solution, null);
        tiles = previous;
        return ok ? result : null;
    }

    // Hatlar sırayla, tek bir rastgele derinlik öncelikli aramayla döşenir: sonraki hat yol bulamazsa
    // önceki hattın yolu geri alınıp başka yoldan denenir.
    private bool RouteChannel(int oi)
    {
        if (oi >= routeOrder.Length) return true;
        int k = routeOrder[oi];
        int maxLen = height + Mathf.Abs(channels[k].sinkColumn - channels[k].sourceColumn) + extraLength;
        return Route(oi, k, 0, channels[k].sourceColumn, Up, 1, maxLen);
    }

    // (r, c) karosuna 'entry' kenarından girildi; k hattı alt kenarda kendi sütunundan çıkana kadar yol arar.
    // Her adım routeSteps'e (karo << 4 | kenar maskesi) olarak eklenir; yollar karo kenarlarını paylaşmaz.
    private bool Route(int oi, int k, int r, int c, int entry, int len, int maxLen)
    {
        if (--budget < 0) return false;

        int i = r * width + c;
        int[] exits = { Up, Right, Down, Left };
        Shuffle(exits, routeRng);

        foreach (int exit in exits)
        {
            if (exit == entry) continue;
            int mask = 1 << entry | 1 << exit;
            if ((routeUsed[i] & mask) != 0) continue;

            int nr = r + DRow[exit], nc = c + DCol[exit];
            bool done = nr >= height;
            if (done)
            {
                if (c != channels[k].sinkColumn) continue;
            }
            else
            {
                if (nr < 0 || nc < 0 || nc >= width) continue;
                int ni = nr * width + nc;
                if ((routeUsed[ni] & 1 << ((exit + 2) & 3)) != 0) continue;
                if (routeOwner[ni] >= 0 && routeOwner[ni] != k) continue;
                if (len + 1 + (height - 1 - nr) + Mathf.Abs(nc - channels[k].sinkColumn) > maxLen) continue;
            }

            routeUsed[i] |= mask;
            routeSteps.Add(i << 4 | mask);
            if (done ? RouteChannel(oi + 1) : Route(oi, k, nr, nc, (exit + 2) & 3, len + 1, maxLen)) return true;
            routeUsed[i] &= ~mask;
            routeSteps.RemoveAt(routeSteps.Count - 1);
            if (budget < 0) return false;
        }
        return false;
    }

    private PipeTileData MakeTile(List<int> segs, System.Random rng)
    {
        var tile = new PipeTileData();
        if (segs.Count == 0)
        {
            // Yol geçmeyen karo: yem boru
            double d = rng.NextDouble();
            tile.type = d < 0.45 ? PipeTileType.Corner : d < 0.8 ? PipeTileType.Straight : PipeTileType.DoubleCorner;
            tile.solutionRotation = rng.Next(4);
        }
        else
        {
            bool straight = IsStraight(segs[0]);
            if (segs.Count == 2) tile.type = straight ? PipeTileType.Bridge : PipeTileType.DoubleCorner;
            else if (straight) tile.type = rng.NextDouble() < decoyChance ? PipeTileType.Bridge : PipeTileType.Straight;
            else tile.type = rng.NextDouble() < decoyChance ? PipeTileType.DoubleCorner : PipeTileType.Corner;
            tile.solutionRotation = MatchRotation(tile.type, segs);
        }
        tile.fixedTile = tile.type == PipeTileType.Bridge || tile.type == PipeTileType.Empty;
        tile.rotation = tile.solutionRotation;
        return tile;
    }

    // Tipin hangi dönüşünde istenen segmentlerin hepsi bulunur
    private static int MatchRotation(PipeTileType type, List<int> segs)
    {
        int[] baseSegs = BaseSegments[(int)type];
        for (int r = 0; r < 4; r++)
        {
            bool all = true;
            foreach (int s in segs)
            {
                bool found = false;
                foreach (int b in baseSegs)
                    if (RotateMask(b, r) == s) found = true;
                if (!found) all = false;
            }
            if (all) return r;
        }
        return 0;
    }

    private static void Shuffle(int[] array, System.Random rng)
    {
        for (int i = array.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (array[i], array[j]) = (array[j], array[i]);
        }
    }

    // ---------------------------------------------------------------- Görsel

    /// <summary>Görsel hiyerarşiyi silip baştan kurar.</summary>
    public void Build()
    {
        EnsureData();
        BuildStructure();
        Refresh();
    }

    /// <summary>Mesh'leri, yerleşimi ve renkleri verilere göre günceller; hiyerarşi eksikse kurar.</summary>
    public void Refresh()
    {
        EnsureData();
        if (!HasStructure()) BuildStructure();
        BuildMeshes();
        InitState();
        Layout();
        bool ok = UpdateFlow();
        if (Application.isPlaying && ok && !solved) solved = true; // ör. çözülmüş halde sahneye dönüldü
    }

    private void EnsureData()
    {
        if (channels == null) channels = new PipeChannel[0];
        foreach (PipeChannel ch in channels)
        {
            if (ch == null) continue;
            ch.sourceColumn = Mathf.Clamp(ch.sourceColumn, 0, width - 1);
            ch.sinkColumn = Mathf.Clamp(ch.sinkColumn, 0, width - 1);
        }

        int count = width * height;
        if (tiles == null || tiles.Length != count) System.Array.Resize(ref tiles, count);
        for (int i = 0; i < count; i++)
            if (tiles[i] == null) tiles[i] = new PipeTileData();
    }

    private void InitState()
    {
        int count = width * height;
        if (rot != null && rot.Length == count) return;

        rot = new int[count];
        spinning = new bool[count];
        for (int i = 0; i < count; i++) rot[i] = tiles[i].rotation & 3;

        if (Application.isPlaying && PuzzleMemory.TryLoad(MemoryKey, out int[] saved) && saved.Length == count)
            rot = saved;
    }

    private bool HasStructure()
    {
        if (panelFilter == null || tileObjects == null || tileObjects.Length != width * height) return false;
        foreach (PipeTile tile in tileObjects)
            if (tile == null) return false;
        int n = channels.Length;
        return sourceStubs != null && sourceStubs.Length == n && sinkStubs != null && sinkStubs.Length == n &&
               lamps != null && lamps.Length == n;
    }

    private void BuildStructure()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.name == PanelName || child.name == TilesName || child.name == PortsName) DestroyAsset(child);
        }

        panelFilter = CreatePart(PanelName, transform).GetComponent<MeshFilter>();
        panelFilter.gameObject.AddComponent<BoxCollider>();

        Transform tilesRoot = CreateGroup(TilesName);
        tileObjects = new PipeTile[width * height];
        for (int r = 0; r < height; r++)
        for (int c = 0; c < width; c++)
        {
            int i = r * width + c;
            var go = new GameObject($"Karo_{r}_{c}");
            go.layer = gameObject.layer;
            go.transform.SetParent(tilesRoot, false);
            go.AddComponent<BoxCollider>();

            PipeTile tile = go.AddComponent<PipeTile>();
            tile.puzzle = this;
            tile.index = i;
            tile.filters = new MeshFilter[3];
            tile.renderers = new MeshRenderer[3];
            string[] parts = { "Taban", "Boru_A", "Boru_B" };
            for (int p = 0; p < parts.Length; p++)
            {
                GameObject part = CreatePart(parts[p], go.transform);
                tile.filters[p] = part.GetComponent<MeshFilter>();
                tile.renderers[p] = part.GetComponent<MeshRenderer>();
            }
            tileObjects[i] = tile;
        }

        Transform portsRoot = CreateGroup(PortsName);
        int n = channels.Length;
        sourceStubs = new MeshRenderer[n];
        sinkStubs = new MeshRenderer[n];
        lamps = new MeshRenderer[n];
        for (int k = 0; k < n; k++)
        {
            sourceStubs[k] = CreatePart($"Giris_{k}", portsRoot).GetComponent<MeshRenderer>();
            sinkStubs[k] = CreatePart($"Cikis_{k}", portsRoot).GetComponent<MeshRenderer>();
            lamps[k] = CreatePart($"Lamba_{k}", portsRoot).GetComponent<MeshRenderer>();
        }

#if UNITY_EDITOR
        if (!Application.isPlaying && gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private Transform CreateGroup(string groupName)
    {
        var go = new GameObject(groupName);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    private GameObject CreatePart(string partName, Transform parent)
    {
        var go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        return go;
    }

    private void Layout()
    {
        Material mat = GetMaterial();
        float ts = tileSize;

        // Panel
        Vector2 size = PanelSize;
        panelFilter.sharedMesh = meshes[PanelKey];
        panelFilter.GetComponent<MeshRenderer>().sharedMaterial = mat;
        var panelCollider = panelFilter.GetComponent<BoxCollider>();
        panelCollider.center = new Vector3(0f, PanelCenterY, -PanelDepth * 0.5f);
        panelCollider.size = new Vector3(size.x, size.y, PanelDepth);

        // Karolar
        float tileDepth = PlateThickness + PipeHeight * 2f;
        for (int i = 0; i < tileObjects.Length; i++)
        {
            PipeTile tile = tileObjects[i];
            int r = i / width, c = i % width;
            tile.transform.localPosition = new Vector3(ColumnX(c), ((height - 1) * 0.5f - r) * ts, -PanelDepth);
            tile.SetSteps(rot[i]);
            tile.onlyInView = onlyInView;

            var box = tile.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, -tileDepth * 0.5f);
            box.size = new Vector3(ts * 0.98f, ts * 0.98f, tileDepth);

            tile.filters[0].sharedMesh = meshes[PlateKey];
            for (int s = 0; s < 2; s++)
            {
                meshes.TryGetValue(SegKey(tiles[i].type, s), out Mesh m);
                tile.filters[s + 1].sharedMesh = m;
                tile.renderers[s + 1].enabled = m != null;
            }
            foreach (MeshRenderer mr in tile.renderers) mr.sharedMaterial = mat;
        }

        // Giriş/çıkış uçları ve lambalar
        for (int k = 0; k < channels.Length; k++)
        {
            Transform src = sourceStubs[k].transform, dst = sinkStubs[k].transform, lamp = lamps[k].transform;
            src.localPosition = new Vector3(ColumnX(channels[k].sourceColumn), GridTop, -PanelDepth);
            src.localRotation = Quaternion.identity;
            dst.localPosition = new Vector3(ColumnX(channels[k].sinkColumn), -GridTop, -PanelDepth);
            dst.localRotation = Quaternion.Euler(0f, 0f, 180f);
            lamp.localPosition = new Vector3(ColumnX(channels[k].sinkColumn), -GridTop - ts * 0.98f, -PanelDepth);

            sourceStubs[k].GetComponent<MeshFilter>().sharedMesh = meshes[StubKey];
            sinkStubs[k].GetComponent<MeshFilter>().sharedMesh = meshes[StubKey];
            lamps[k].GetComponent<MeshFilter>().sharedMesh = meshes[LampKey];
            sourceStubs[k].sharedMaterial = sinkStubs[k].sharedMaterial = lamps[k].sharedMaterial = mat;
        }
    }

    private float ColumnX(int c) => (c - (width - 1) * 0.5f) * tileSize;

    /// <summary>Akışı hesaplar ve tüm parçaları boyar. Bulmaca çözülmüş durumdaysa true.</summary>
    private bool UpdateFlow()
    {
        if (rot == null || !HasStructure()) return false;
        bool ok = Simulate(rot, spinning);

        Paint(panelFilter.GetComponent<MeshRenderer>(), panelColor, false);
        for (int i = 0; i < tileObjects.Length; i++)
        {
            PipeTile tile = tileObjects[i];
            Paint(tile.renderers[0], tiles[i].fixedTile ? fixedTileColor : tileColor, false);
            for (int s = 0; s < 2; s++)
            {
                if (!tile.renderers[s + 1].enabled) continue;
                int flow = segFlow[i * 2 + s];
                Paint(tile.renderers[s + 1], flow == 0 ? pipeColor : FlowColor(flow), flow != 0);
            }
        }

        for (int k = 0; k < channels.Length; k++)
        {
            Color color = channels[k].color;
            bool right = sinkFlow[k] == 1 << k;
            Paint(sourceStubs[k], color, true);
            Paint(sinkStubs[k], right ? color : Color.Lerp(pipeColor, color, 0.45f), right);
            Paint(lamps[k], right ? LampRight : sinkFlow[k] != 0 ? LampWrong : LampOff, sinkFlow[k] != 0);
        }
        return ok;
    }

    // Aynı boruya birden fazla renk girerse renkler karışır
    private Color FlowColor(int flow)
    {
        Color sum = Color.black;
        int n = 0;
        for (int k = 0; k < channels.Length; k++)
        {
            if ((flow & 1 << k) == 0) continue;
            sum += channels[k].color;
            n++;
        }
        return n == 0 ? pipeColor : sum / n;
    }

    private void Paint(Renderer target, Color color, bool lit)
    {
        if (block == null) block = new MaterialPropertyBlock();
        block.Clear();
        color.a = 1f;
        block.SetColor(BaseColorId, color);
        block.SetColor(EmissionColorId, lit ? color * glow : Color.black);
        target.SetPropertyBlock(block);
    }

    private Material GetMaterial()
    {
        if (material != null) return material;
        if (fallbackMaterial == null)
        {
            fallbackMaterial = CreateMaterial();
            fallbackMaterial.hideFlags = HideFlags.DontSave;
        }
        return fallbackMaterial;
    }

    /// <summary>Bulmacanın kullandığı türden, emisyonu açık bir URP/Lit malzeme.</summary>
    public static Material CreateMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var mat = new Material(shader) { name = "BoruBulmacasi" };
        mat.EnableKeyword("_EMISSION");
        // Tamamen siyah olursa URP malzeme arayüzü emisyonu kapatır; renk zaten her parçaya ayrı verilir
        mat.SetColor(EmissionColorId, new Color(0.01f, 0.01f, 0.01f));
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.3f);
        return mat;
    }

    // ---------------------------------------------------------------- Mesh üretimi

    private const int PlateKey = 100, PanelKey = 101, StubKey = 102, LampKey = 103;
    private const float PlateFill = 0.92f; // taban plakası karonun bu kadarını kaplar (aralarda ince boşluk)
    private const float Chamfer = 0.22f;   // köşe borularının pahı (karo biriminde)

    private static int SegKey(PipeTileType type, int seg) => (int)type * 2 + seg;

    private void BuildMeshes()
    {
        DestroyMeshes();

        float ts = tileSize, w = PipeWidth;
        float zBack = -PlateThickness, zFront = -PlateThickness - PipeHeight;
        Vector2[] Pts(params float[] xy)
        {
            var p = new Vector2[xy.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]) * ts;
            return p;
        }

        Vector2[] vertical = Pts(0f, 0.5f, 0f, -0.5f);
        Vector2[] corner = Pts(0f, 0.5f, 0f, Chamfer, Chamfer, 0f, 0.5f, 0f);
        Vector2[] cornerOpposite = Pts(0f, -0.5f, 0f, -Chamfer, -Chamfer, 0f, -0.5f, 0f);

        var b = new MeshBuilder();
        b.Box(new Vector3(0f, 0f, -PlateThickness * 0.5f), new Vector3(ts * PlateFill, ts * PlateFill, PlateThickness));
        meshes[PlateKey] = b.ToMesh("Boru_Taban");

        b = new MeshBuilder();
        b.Bar(vertical, w, zBack, zFront);
        meshes[SegKey(PipeTileType.Straight, 0)] = b.ToMesh("Boru_Duz");

        b = new MeshBuilder();
        b.Bar(corner, w, zBack, zFront);
        meshes[SegKey(PipeTileType.Corner, 0)] = b.ToMesh("Boru_Kose");
        meshes[SegKey(PipeTileType.DoubleCorner, 0)] = meshes[SegKey(PipeTileType.Corner, 0)];

        b = new MeshBuilder();
        b.Bar(cornerOpposite, w, zBack, zFront);
        meshes[SegKey(PipeTileType.DoubleCorner, 1)] = b.ToMesh("Boru_Kose_Karsi");

        // Köprü: alttaki hat ortada kesik (öbürünün altından geçer, + kavşağı gibi okunmasın), üstteki hat ortada kabarık
        b = new MeshBuilder();
        b.Bar(Pts(0f, 0.5f, 0f, 0.2f), w, zBack, zFront);
        b.Bar(Pts(0f, -0.2f, 0f, -0.5f), w, zBack, zFront);
        meshes[SegKey(PipeTileType.Bridge, 0)] = b.ToMesh("Boru_Kopru_Alt");

        b = new MeshBuilder();
        b.Bar(Pts(-0.5f, 0f, 0.5f, 0f), w, zBack, zFront);
        b.Bar(Pts(-0.26f, 0f, 0.26f, 0f), w * 1.15f, zBack, zBack - PipeHeight * 2f);
        meshes[SegKey(PipeTileType.Bridge, 1)] = b.ToMesh("Boru_Kopru_Ust");

        // Panel + köşe cıvataları
        Vector2 size = PanelSize;
        b = new MeshBuilder();
        b.Box(new Vector3(0f, PanelCenterY, -PanelDepth * 0.5f), new Vector3(size.x, size.y, PanelDepth));
        float bolt = ts * 0.12f, inset = ts * 0.18f;
        for (int corner2 = 0; corner2 < 4; corner2++)
        {
            float x = (corner2 & 1) == 0 ? -size.x * 0.5f + inset : size.x * 0.5f - inset;
            float y = PanelCenterY + ((corner2 & 2) == 0 ? -size.y * 0.5f + inset : size.y * 0.5f - inset);
            b.Box(new Vector3(x, y, -PanelDepth - ts * 0.03f), new Vector3(bolt, bolt, ts * 0.06f));
        }
        meshes[PanelKey] = b.ToMesh("Boru_Panel");

        // Uç: ızgara kenarından (y = 0) dışarı (+Y) uzanan boru + ağız
        float stubDepth = PlateThickness + PipeHeight;
        b = new MeshBuilder();
        b.Bar(Pts(0f, 0f, 0f, 0.6f), w, 0f, -stubDepth);
        b.Box(new Vector3(0f, ts * 0.62f, -(stubDepth + ts * 0.04f) * 0.5f), new Vector3(ts * 0.42f, ts * 0.2f, stubDepth + ts * 0.04f));
        meshes[StubKey] = b.ToMesh("Boru_Uc");

        b = new MeshBuilder();
        b.Box(new Vector3(0f, 0f, -ts * 0.05f), new Vector3(ts * 0.34f, ts * 0.22f, ts * 0.1f));
        meshes[LampKey] = b.ToMesh("Boru_Lamba");
    }

    private void DestroyMeshes()
    {
        var unique = new HashSet<Mesh>(meshes.Values);
        foreach (Mesh m in unique)
            if (m != null) DestroyAsset(m);
        meshes.Clear();
    }

    private static void DestroyAsset(Object obj)
    {
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    /// <summary>Düz gölgeli (her yüz kendi normaliyle) basit low-poly mesh kurucu.</summary>
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        // Sargı yönü normale göre düzeltilir; köşeleri yüzün çevresi boyunca sırayla vermek yeter
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, d) = (d, b);
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int k = 0; k < 4; k++) normals.Add(normal);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        public void Box(Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + new Vector3(h.x * x, h.y * y, h.z * z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), Vector3.back);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.forward);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), Vector3.left);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), Vector3.right);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.up);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), Vector3.down);
        }

        // XY düzlemindeki çizgiyi (köşelerde gönyeli) dikdörtgen kesitli boru olarak yükseltir.
        // zFront ön yüzdür (-Z'ye bakar); arka yüz plakaya yaslandığı için üretilmez.
        public void Bar(Vector2[] pts, float width, float zBack, float zFront)
        {
            int n = pts.Length;
            var left = new Vector2[n];
            var right = new Vector2[n];
            float half = width * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector2 dirIn = (i > 0 ? pts[i] - pts[i - 1] : pts[1] - pts[0]).normalized;
                Vector2 dirOut = (i < n - 1 ? pts[i + 1] - pts[i] : dirIn).normalized;
                Vector2 nIn = new Vector2(-dirIn.y, dirIn.x), nOut = new Vector2(-dirOut.y, dirOut.x);
                Vector2 miter = (nIn + nOut).normalized;
                float k = half / Mathf.Max(0.2f, Vector2.Dot(miter, nIn));
                left[i] = pts[i] + miter * k;
                right[i] = pts[i] - miter * k;
            }

            Vector3 V(Vector2 p, float z) => new Vector3(p.x, p.y, z);
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 dir = (pts[i + 1] - pts[i]).normalized;
                var side = new Vector3(-dir.y, dir.x, 0f);
                Quad(V(left[i], zFront), V(left[i + 1], zFront), V(right[i + 1], zFront), V(right[i], zFront), Vector3.back);
                Quad(V(left[i], zBack), V(left[i + 1], zBack), V(left[i + 1], zFront), V(left[i], zFront), side);
                Quad(V(right[i], zBack), V(right[i + 1], zBack), V(right[i + 1], zFront), V(right[i], zFront), -side);
            }

            Vector2 d0 = (pts[1] - pts[0]).normalized, d1 = (pts[n - 1] - pts[n - 2]).normalized;
            Quad(V(left[0], zBack), V(right[0], zBack), V(right[0], zFront), V(left[0], zFront), new Vector3(-d0.x, -d0.y, 0f));
            Quad(V(left[n - 1], zBack), V(right[n - 1], zBack), V(right[n - 1], zFront), V(left[n - 1], zFront), new Vector3(d1.x, d1.y, 0f));
        }

        public Mesh ToMesh(string meshName)
        {
            var mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
