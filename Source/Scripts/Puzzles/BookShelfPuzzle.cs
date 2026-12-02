using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Kitap dizme bulmacası. Sıradaki eksik kitap (masadaki MedBook) envanterden rafa bırakılınca oyun başlar; o zamana kadar
/// kitaplar yerinden çıkmaz. Bir kitaba, sonra başka bir kitaba tıklamak ikisinin yerini değiştirir. Kitapların sırtında
/// tek bir resmin dilimleri vardır: doğru sırada çizgiler birleşir, resim parlar ve rafın tavanından ipucu notu düşer.
/// Sıra <see cref="PuzzleMemory"/>'de tutulur. Kurulum: Hospital Escape > Bulmaca > Kitap Bulmacası Kur.
/// </summary>
[DisallowMultipleComponent]
public class BookShelfPuzzle : MonoBehaviour, IItemDropTarget
{
    [Header("Kitaplar")]
    [Tooltip("Tüm kitaplar, DOĞRU sırada (soldan sağa).")]
    public ShelfBook[] books;

    [Tooltip("Rafa konunca oyunu başlatan kitap; listede de bulunur, o zamana kadar yeri boş görünür.")]
    public ShelfBook medBook;

    [Tooltip("Rafa konulacak eşyanın kimliği (Pickup > itemId).")]
    public string medBookItemId = "medbook";

    [Tooltip("Başlangıç dizilimi: soldan sağa her yerde 'Kitaplar' listesinin kaçıncı kitabı duruyor.")]
    public int[] startOrder;

    [Header("Dizilim")]
    [Tooltip("Kitaplar arasındaki boşluk (metre).")]
    public float spacing = 0.003f;

    [Tooltip("Seçilen kitabın öne çekilme miktarı (metre).")]
    public float selectedPull = 0.03f;

    [Tooltip("Yer değiştirirken öndeki kitabın çekilme miktarı (metre); kitaplar birbirinin içinden geçmesin diye.")]
    public float passPull = 0.07f;

    [Tooltip("Rafa konan kitabın geldiği mesafe (metre).")]
    public float placePull = 0.12f;

    [Range(0.05f, 1f)]
    public float pullDuration = 0.14f;

    [Range(0.05f, 1.5f)]
    public float moveDuration = 0.35f;

    [Header("Parlama")]
    [Tooltip("Seçili kitabın sırt resmi parlaklığı.")]
    public float selectedGlow = 1.3f;

    [Tooltip("Çözülünce sırt resminin kalıcı parlaklığı.")]
    public float solvedGlow = 1.1f;

    [Tooltip("Çözülünce parlamanın kitaptan kitaba geçme süresi (sn).")]
    public float flashStep = 0.07f;

    public float flashGlow = 2.2f;

    [Header("Ödül")]
    [Tooltip("Çözülünce beliren ipucu notu (pasif başlar; envantere alınmaz, sadece incelenir).")]
    public Inspectable hintNote;

    [Tooltip("Notun düşmeye başladığı yerel konum (rafın tavanının içinde).")]
    public Vector3 noteStart = new Vector3(0f, 0.48f, -0.04f);

    [Tooltip("Notun durduğu yerel konum.")]
    public Vector3 noteRest = new Vector3(0f, 0f, -0.05f);

    [Tooltip("Notun durduğu yerel açı (kitaplara yaslanır).")]
    public Vector3 noteRestAngles = new Vector3(-12f, 0f, 3f);

    [Range(0.1f, 2f)]
    public float noteDuration = 0.55f;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Tıbbi kitap rafa konduğunda.")]
    public UnityEvent onStarted;

    public UnityEvent onSolved;

    [Tooltip("Çözülmüş bulmacanın odasına dönülünce çalışır (onSolved yerine).")]
    public UnityEvent onRestored;

    public bool IsStarted { get; private set; }

    public bool IsSolved { get; private set; }

    private string memoryKey;
    private int[] order;
    private ShelfBook selected;
    private bool busy;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        order = (int[])startOrder.Clone();
    }

    private void Start()
    {
        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length == books.Length + 2)
        {
            IsStarted = state[0] == 1;
            IsSolved = state[1] == 1;
            System.Array.Copy(state, 2, order, 0, order.Length);
        }

        if (medBook.visual != null) medBook.visual.SetActive(IsStarted);
        for (int i = 0; i < books.Length; i++) books[i].transform.localPosition = TargetOf(i);

        if (hintNote != null) hintNote.gameObject.SetActive(false);
        if (!IsSolved) return;

        foreach (ShelfBook book in books) book.SetGlow(solvedGlow);
        if (hintNote != null)
        {
            // Not yerinde durur, sadece incelenir
            hintNote.transform.localPosition = noteRest;
            hintNote.transform.localRotation = Quaternion.Euler(noteRestAngles);
            hintNote.gameObject.SetActive(true);
        }
        onRestored?.Invoke();
    }

    private void Update()
    {
        // Oyuncu görünüşten çıktıysa seçim kalkar
        if (selected == null || busy || CameraRig.Instance == null) return;
        if (selected.onlyInView != null && CameraRig.Instance.Current != selected.onlyInView) Deselect();
    }

    // ---------------------------------------------------------------- Tıbbi kitap

    public bool CanAcceptItem(InventoryItem item) => !IsStarted && item != null && item.Id == medBookItemId;

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        Inventory.Instance.Remove(item);
        IsStarted = true;
        Save();

        if (medBook.visual != null) medBook.visual.SetActive(true);
        medBook.Pull = placePull;
        medBook.transform.localPosition = TargetOf(System.Array.IndexOf(books, medBook));
        medBook.Pull = 0f;
        StartCoroutine(Run(MoveBooks(moveDuration)));
        onStarted?.Invoke();
    }

    // ---------------------------------------------------------------- Kitaplar

    public bool AcceptsClick(ShelfBook book)
    {
        if (IsSolved || busy) return false;
        return IsStarted || book != medBook;
    }

    public void OnBookClicked(ShelfBook book)
    {
        if (!AcceptsClick(book)) return;

        if (!IsStarted)
        {
            book.Wiggle();
            return;
        }

        if (selected == null)
        {
            selected = book;
            book.Pull = selectedPull;
            book.SetGlow(selectedGlow);
            StartCoroutine(Run(MoveBooks(pullDuration)));
        }
        else if (selected == book)
        {
            Deselect();
        }
        else
        {
            StartCoroutine(Swap(selected, book));
        }
    }

    private void Deselect()
    {
        ShelfBook book = selected;
        selected = null;
        book.Pull = 0f;
        book.SetGlow(0f);
        StartCoroutine(Run(MoveBooks(pullDuration)));
    }

    // Seçili kitap önden, diğeri arkadan geçer; aradakiler genişlik farkı kadar kayar
    private IEnumerator Swap(ShelfBook a, ShelfBook b)
    {
        busy = true;
        selected = null;

        a.Pull = passPull;
        b.Pull = selectedPull;
        yield return MoveBooks(pullDuration);

        int ia = System.Array.IndexOf(order, System.Array.IndexOf(books, a));
        int ib = System.Array.IndexOf(order, System.Array.IndexOf(books, b));
        (order[ia], order[ib]) = (order[ib], order[ia]);
        yield return MoveBooks(moveDuration);

        a.Pull = 0f;
        b.Pull = 0f;
        a.SetGlow(0f);
        yield return MoveBooks(pullDuration);

        IsSolved = CheckSolved();
        Save();

        if (IsSolved) yield return Solve();
        busy = false;
    }

    private bool CheckSolved()
    {
        for (int i = 0; i < order.Length; i++)
        {
            if (order[i] != i) return false;
        }
        return true;
    }

    private IEnumerator Solve()
    {
        // Parlama soldan sağa resmin üstünden geçer
        for (int i = 0; i < books.Length; i++)
        {
            books[i].SetGlow(flashGlow);
            if (i > 0) books[i - 1].SetGlow(solvedGlow);
            yield return new WaitForSeconds(flashStep);
        }
        books[books.Length - 1].SetGlow(solvedGlow);

        Sfx.Solved();
        onSolved?.Invoke();
        if (hintNote == null) yield break;

        // Not rafın tavanından süzülür ve kitaplara yaslanır
        Transform note = hintNote.transform;
        Quaternion restRotation = Quaternion.Euler(noteRestAngles);
        note.localPosition = noteStart;
        note.localRotation = Quaternion.identity;
        hintNote.gameObject.SetActive(true);

        for (float t = 0f; t < 1f; t += Time.deltaTime / noteDuration)
        {
            note.localPosition = Vector3.Lerp(noteStart, noteRest, t * t);
            note.localRotation = Quaternion.Slerp(Quaternion.identity, restRotation, Mathf.Clamp01(t * t * 2f - 1f));
            yield return null;
        }
        note.localPosition = noteRest;
        note.localRotation = restRotation;
    }

    // ---------------------------------------------------------------- Dizilim

    private IEnumerator Run(IEnumerator routine)
    {
        busy = true;
        yield return routine;
        busy = false;
    }

    private IEnumerator MoveBooks(float duration)
    {
        var from = new Vector3[books.Length];
        var to = new Vector3[books.Length];
        for (int i = 0; i < books.Length; i++)
        {
            from[i] = books[i].transform.localPosition;
            to[i] = TargetOf(i);
        }

        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            for (int i = 0; i < books.Length; i++) books[i].transform.localPosition = Vector3.LerpUnclamped(from[i], to[i], e);
            yield return null;
        }
        for (int i = 0; i < books.Length; i++) books[i].transform.localPosition = to[i];
    }

    // Kitabın yerel konumu: sıraya göre soldan sağa dizilir, satır köke ortalanır; -Z odaya doğru
    private Vector3 TargetOf(int bookIndex)
    {
        float total = spacing * (order.Length - 1);
        foreach (ShelfBook book in books) total += book.width;

        float x = -total * 0.5f;
        foreach (int index in order)
        {
            ShelfBook book = books[index];
            if (index == bookIndex) return new Vector3(x + book.width * 0.5f, 0f, -book.Pull);
            x += book.width + spacing;
        }
        return Vector3.zero;
    }

#if UNITY_EDITOR
    /// <summary>Kitapları başlangıç dizilimine koyar; sahnede de oyundaki gibi görünsünler (builder çağırır).</summary>
    public void ApplyStartLayout()
    {
        order = (int[])startOrder.Clone();
        for (int i = 0; i < books.Length; i++) books[i].transform.localPosition = TargetOf(i);
    }
#endif

    private void Save()
    {
        var state = new int[order.Length + 2];
        state[0] = IsStarted ? 1 : 0;
        state[1] = IsSolved ? 1 : 0;
        System.Array.Copy(order, 0, state, 2, order.Length);
        PuzzleMemory.Save(memoryKey, state);
    }
}
