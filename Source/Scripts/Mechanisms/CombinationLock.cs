using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Çarklı şifreli kilit (ör. alet dolabının asma kilidi). Çarklar (<see cref="LockWheel"/>) doğru
/// koda gelince halka yukarı kalkar, kilit kaybolur ve 'Açılınca' olayı çalışır
/// (ör. dolap kapaklarında <c>OpenableDoor.SetLocked(false)</c>).
/// Bir kez açılınca açık kalır; çarklar artık tıklanmaz. Çarkların konumu ve açık olup olmadığı
/// <see cref="PuzzleMemory"/>'de tutulur (odaya dönünce aynı kalır).
/// </summary>
[DisallowMultipleComponent]
public class CombinationLock : MonoBehaviour
{
    [Header("Şifre")]
    [Tooltip("Soldan sağa çarklar.")]
    public LockWheel[] wheels;

    [Tooltip("Doğru kod; her hane bir çark (soldan sağa).")]
    public string code = "1368";

    [Header("Açılma")]
    [Tooltip("Açılınca yukarı kalkan U halkası (opsiyonel).")]
    public Transform shackle;

    [Tooltip("Halkanın yerel Y'de kalkma miktarı.")]
    public float shackleLift = 0.012f;

    [Range(0.05f, 1f)]
    public float shackleDuration = 0.2f;

    [Tooltip("Halka kalktıktan sonra kilidin sahneden kalkmasına kadar geçen süre.")]
    public float hideDelay = 0.5f;

    [Tooltip("Açılınca gizlenecek nesne (genelde kilidin kendisi). Boşsa kilit yerinde açık kalır.")]
    public GameObject hideOnUnlock;

    [Tooltip("Oyuncu kilidi açınca kamera bir üst görünüşe döner (ör. kilit yakın planından dolabın genel görünüşüne). " +
             "Sadece kamera hâlâ açıldığı görünüşteyse.")]
    public bool backOnUnlock = true;

    [Header("Olaylar")]
    public UnityEvent onUnlocked;

    public bool IsUnlocked { get; private set; }

    private string memoryKey;

    private void Awake()
    {
        foreach (var w in wheels)
            if (w != null) w.Owner = this;
    }

    private void Start()
    {
        // Odaya geri dönülünce çarklar bırakıldığı gibi, açıldıysa kilit açık kalsın.
        // Durum: [açık mı, çark1, çark2, ...]
        memoryKey = PuzzleMemory.KeyOf(this);
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length != wheels.Length + 1) return;
        for (int i = 0; i < wheels.Length; i++)
            if (wheels[i] != null) wheels[i].SetDigitImmediate(state[i + 1]);
        if (state[0] == 1)
        {
            IsUnlocked = true;
            onUnlocked?.Invoke();
            if (hideOnUnlock != null) hideOnUnlock.SetActive(false);
        }
    }

    /// <summary>Bir çark yeni rakamına oturunca çağrılır.</summary>
    public void OnWheelChanged()
    {
        if (!IsUnlocked && Matches())
        {
            IsUnlocked = true;
            StartCoroutine(Unlock());
        }
        Remember();
    }

    private void Remember()
    {
        var state = new int[wheels.Length + 1];
        state[0] = IsUnlocked ? 1 : 0;
        for (int i = 0; i < wheels.Length; i++)
            state[i + 1] = wheels[i] != null ? wheels[i].Digit : 0;
        PuzzleMemory.Save(memoryKey ?? PuzzleMemory.KeyOf(this), state);
    }

    public bool Matches()
    {
        if (wheels == null || wheels.Length != code.Length) return false;
        for (int i = 0; i < wheels.Length; i++)
            if (wheels[i] == null || wheels[i].Digit != code[i] - '0') return false;
        return true;
    }

    private IEnumerator Unlock()
    {
        CameraView unlockedIn = CameraRig.Instance != null ? CameraRig.Instance.Current : null;

        Sfx.Play(SoundIds.PadlockOpen, shackle != null ? shackle.position : transform.position);
        if (shackle != null)
        {
            Vector3 from = shackle.localPosition;
            Vector3 to = from + Vector3.up * shackleLift;
            for (float t = 0f; t < 1f; t += Mathf.Min(Time.deltaTime, 0.05f) / shackleDuration)
            {
                shackle.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            shackle.localPosition = to;
        }
        yield return new WaitForSeconds(hideDelay);

        // Gizlenen nesne bu script'i taşıyor olabilir; olay ve kamera dönüşü ondan önce çalışsın
        Sfx.Solved();
        onUnlocked?.Invoke();
        if (backOnUnlock && unlockedIn != null && CameraRig.Instance != null && CameraRig.Instance.Current == unlockedIn)
            CameraRig.Instance.Back();
        if (hideOnUnlock != null) hideOnUnlock.SetActive(false);
    }
}
