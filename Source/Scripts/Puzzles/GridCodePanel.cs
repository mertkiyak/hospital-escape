using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 5x5 ızgaralı şifre konsolu (Scene09). Sütunlar A-E (soldan sağa), satırlar 1-5 (yukarıdan aşağı).
/// Şifre <see cref="sequence"/>: basılacak hücreler (ör. "D1"), sırası önemsiz; kodlar Scene08'deki güvenlik
/// monitörlerinde yazar. Basılan tuş beyaz yanar (yanan tuşa yeniden basmak sayılmaz); <see cref="sequence"/> kadar (5)
/// farklı tuşa basılınca kontrol edilir. Yanlışsa girilen tuşlar kırmızı yanıp söner ve giriş sıfırlanır
/// (<see cref="onWrong"/>); doğruysa girilen tuşlar yeşil yanıp yeşil kalır, tuşlar kilitlenir (<see cref="onSolved"/>).
/// Işık MaterialPropertyBlock ile (<c>_BaseColor</c> + <c>_EmissionColor</c>). Çözüldü durumu
/// <see cref="PuzzleMemory"/>'de (dönüşte <see cref="onRestored"/>); yarım giriş sahneden çıkınca sıfırlanır.
/// Kurulum: Hospital Escape > Bulmaca > Izgara Şifre Konsolu Kur (GridConsoleBuilder).
/// </summary>
[DisallowMultipleComponent]
public class GridCodePanel : MonoBehaviour
{
    public const int Columns = 5;
    public const int Rows = 5;
    private const string Letters = "ABCDE";

    [Header("Izgara")]
    [Tooltip("25 tuş; dizideki yeri = satır * 5 + sütun (A1, B1 ... E1, A2 ... E5).")]
    public GridKey[] keys = new GridKey[Columns * Rows];

    [Header("Şifre")]
    [Tooltip("Basılacak hücreler: harf (A-E) + rakam (1-5), sırası önemsiz. Bu kadar farklı tuşa basılınca kontrol edilir.")]
    public string[] sequence = { "D1", "A4", "E2", "B5", "C3" };

    [Header("Işık")]
    public Color keyColor = new Color(0.78f, 0.79f, 0.78f);
    [Tooltip("Basılan tuşun ışık rengi.")]
    public Color litColor = new Color(1f, 0.97f, 0.88f);
    [Tooltip("Yanlış girişte tuşların yanıp söndüğü renk.")]
    public Color wrongColor = new Color(1f, 0.16f, 0.12f);
    [Tooltip("Doğru girişte girilen tuşların kaldığı renk.")]
    public Color solvedColor = new Color(0.2f, 1f, 0.35f);
    [Min(0f)] public float litEmission = 0.9f;

    [Header("Tuş basma")]
    [Tooltip("Panel normali (ebeveyn uzayında); tuş bunun tersine basılır.")]
    public Vector3 panelNormal = new Vector3(0f, 0.8423f, 0.5391f);
    [Min(0f)] public float pressDepth = 0.008f;
    [Min(0.01f)] public float pressDuration = 0.14f;

    [Header("Ses (opsiyonel)")]
    public AudioSource audioSource;
    public AudioClip pressSound;
    public AudioClip wrongSound;
    public AudioClip solvedSound;

    public UnityEvent onSolved;
    public UnityEvent onWrong;
    public UnityEvent onRestored;

    public bool Solved { get; private set; }
    /// <summary>Şu ana kadar girilen tuş sayısı.</summary>
    public int Entered => entered.Count;

    /// <summary>Tuşlar şu an basılabilir mi (çözülmemiş ve animasyon yok).</summary>
    public bool AcceptsInput => isActiveAndEnabled && !Solved && !busy;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock block;
    private string memoryKey;
    private bool busy;
    private Vector3[] rest;
    private Coroutine[] pressRoutines;
    private int[] cells;
    private readonly List<int> entered = new List<int>();

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        memoryKey = PuzzleMemory.KeyOf(this);
        rest = new Vector3[keys.Length];
        pressRoutines = new Coroutine[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            if (keys[i] == null) continue;
            rest[i] = keys[i].transform.localPosition;
            keys[i].panel = this;
            keys[i].index = i;
        }
        EnableEmission();
        cells = new int[sequence.Length];
        for (int s = 0; s < sequence.Length; s++)
        {
            cells[s] = ParseCell(sequence[s]);
            if (cells[s] < 0) Debug.LogWarning($"[Izgara] '{sequence[s]}' geçerli bir hücre değil (A1-E5).", this);
        }
    }

    private void Start()
    {
        if (PuzzleMemory.TryLoad(memoryKey, out int[] s) && s.Length == 1 && s[0] == 1)
        {
            Solved = true;
            entered.AddRange(cells);
        }
        Refresh();
        if (Solved) onRestored.Invoke();
    }

    // URP'nin malzeme doğrulaması emisyonu siyah olan malzemede _EMISSION'ı kapatabiliyor; o zaman
    // MaterialPropertyBlock'la verilen emisyon çizilmez. Tuşlar emisyonu açık ortak bir kopyayı kullanır.
    private void EnableEmission()
    {
        var copies = new Dictionary<Material, Material>();
        foreach (GridKey k in keys)
        {
            Renderer r = k != null ? k.GetComponent<Renderer>() : null;
            if (r == null || r.sharedMaterial == null || r.sharedMaterial.IsKeywordEnabled("_EMISSION")) continue;
            if (!copies.TryGetValue(r.sharedMaterial, out Material copy))
            {
                copy = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " (Emisyon)" };
                copy.EnableKeyword("_EMISSION");
                copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                copies[r.sharedMaterial] = copy;
            }
            r.sharedMaterial = copy;
        }
    }

    /// <summary>"C3" → 12 (satır * 5 + sütun); geçersizse -1.</summary>
    public static int ParseCell(string cell)
    {
        if (string.IsNullOrEmpty(cell) || cell.Length != 2) return -1;
        int col = Letters.IndexOf(char.ToUpperInvariant(cell[0]));
        int row = cell[1] - '1';
        if (col < 0 || row < 0 || row >= Rows) return -1;
        return row * Columns + col;
    }

    public static string CellName(int index) => $"{Letters[index % Columns]}{index / Columns + 1}";

    /// <summary>Tuşa basıldı (<see cref="GridKey"/>).</summary>
    public void Press(GridKey key)
    {
        if (!AcceptsInput || key == null) return;
        int i = key.index;
        if (i < 0 || i >= keys.Length) return;
        AnimatePress(i);
        Play(pressSound, SoundIds.Beep);
        if (entered.Contains(i)) return; // yanan tuşa yeniden basmak sayılmaz
        entered.Add(i);
        Refresh();
        if (entered.Count < cells.Length) return;

        // Sıra önemsiz: girilenler şifredeki hücrelerin aynısı mı
        bool correct = true;
        foreach (int c in cells)
            if (!entered.Contains(c)) { correct = false; break; }
        StartCoroutine(correct ? SolveSequence() : WrongSequence());
    }

    private void AnimatePress(int i)
    {
        if (keys[i] == null) return;
        if (pressRoutines[i] != null) StopCoroutine(pressRoutines[i]);
        pressRoutines[i] = StartCoroutine(PressAnim(i));
    }

    private IEnumerator PressAnim(int i)
    {
        Transform t = keys[i].transform;
        Vector3 down = rest[i] - panelNormal.normalized * pressDepth;
        float half = pressDuration * 0.5f;
        for (float k = 0f; k < 1f; k += Time.deltaTime / half)
        {
            t.localPosition = Vector3.Lerp(rest[i], down, k);
            yield return null;
        }
        t.localPosition = down;
        for (float k = 0f; k < 1f; k += Time.deltaTime / half)
        {
            t.localPosition = Vector3.Lerp(down, rest[i], k);
            yield return null;
        }
        t.localPosition = rest[i];
        pressRoutines[i] = null;
    }

    // Yanlış: girilen tuşlar kırmızı yanıp söner, sonra hepsi söner
    private IEnumerator WrongSequence()
    {
        busy = true;
        yield return new WaitForSeconds(0.25f);
        Play(wrongSound, SoundIds.Denied);
        onWrong.Invoke();
        for (int k = 0; k < 4; k++)
        {
            SetEntered(wrongColor);
            yield return new WaitForSeconds(0.14f);
            SetAll(false);
            yield return new WaitForSeconds(0.1f);
        }
        entered.Clear();
        Refresh();
        busy = false;
    }

    // Doğru: girilen tuşlar yeşil yanıp söner, sonra yeşil kalır
    private IEnumerator SolveSequence()
    {
        busy = true;
        Solved = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        yield return new WaitForSeconds(0.25f);
        Play(solvedSound, SoundIds.Accept);
        for (int k = 0; k < 2; k++)
        {
            SetEntered(solvedColor);
            yield return new WaitForSeconds(0.16f);
            SetAll(false);
            yield return new WaitForSeconds(0.1f);
        }
        Refresh();
        busy = false;
        Sfx.Solved();
        onSolved.Invoke();
    }

    // Girilen tuşlar: çözüldüyse yeşil, değilse beyaz
    private void Refresh()
    {
        Color on = Solved ? solvedColor : litColor;
        for (int i = 0; i < keys.Length; i++) SetKey(i, entered.Contains(i), on);
    }

    private void SetEntered(Color color)
    {
        for (int i = 0; i < keys.Length; i++) SetKey(i, entered.Contains(i), color);
    }

    private void SetAll(bool lit)
    {
        for (int i = 0; i < keys.Length; i++) SetKey(i, lit, litColor);
    }

    private void SetKey(int i, bool lit, Color color)
    {
        if (i < 0 || i >= keys.Length || keys[i] == null) return;
        Renderer r = keys[i].GetComponent<Renderer>();
        if (r == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetColor(BaseColorId, lit ? color * 0.6f : keyColor);
        block.SetColor(EmissionColorId, lit ? color * litEmission : Color.black);
        r.SetPropertyBlock(block);
    }

    // Klip boşsa bankadaki ortak ses (fallback) çalar
    private void Play(AudioClip clip, string fallback = null)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, Sfx.CategoryVolume(SoundCategory.Efekt));
        else Sfx.Play(clip, fallback, transform.position);
    }
}
