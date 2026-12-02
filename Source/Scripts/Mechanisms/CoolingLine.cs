using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Jeneratörün soğutma hattı (Oda 5). <see cref="sockets"/>'teki bütün tapalara vana çarkı takılınca hat dolar:
/// su sırayla tapalardan geçer (takılı çarklar tıkırdayıp sarsılır), kamera <see cref="showView"/>'e gider,
/// jeneratörün fanı kısa bir süre hızlanır ve <see cref="DieselGenerator.SetCoolingReady"/> açılır. O zamana kadar
/// SOĞUTMA anahtarı tutmaz, yani motor çalıştırılamaz. Durum <see cref="PuzzleMemory"/>'de; dönüşte animasyonsuz.
/// Kurulum: herhangi bir nesneye (Scene05: MainRoom/SogutmaHatti); sockets = soğutma hattının tapaları (sıra = suyun
/// geçiş sırası), generator = jeneratör. Bileşen varken jeneratörün coolingReady'si Awake'te kapanır.
/// </summary>
[DisallowMultipleComponent]
public class CoolingLine : MonoBehaviour
{
    [Tooltip("Soğutma hattının tapaları; suyun geçiş sırasıyla. Hepsine çark takılınca hat dolar.")]
    public ValveSocket[] sockets = new ValveSocket[0];

    public DieselGenerator generator;

    [Tooltip("Hat dolunca kameranın gideceği görünüş (boşsa kamera kıpırdamaz). Jeneratörün paneli önerilir: " +
             "oyuncu fanın döndüğünü görür.")]
    public CameraView showView;

    [Header("Animasyon")]
    [Tooltip("Son çark oturduktan sonra suyun yürümeye başlaması (sn).")]
    public float startDelay = 0.4f;

    [Tooltip("Su bir tapadan ötekine geçerken (sn).")]
    public float stepDelay = 0.35f;

    [Tooltip("Takılı çarkın sarsılma açısı (derece).")]
    public float knockAngle = 9f;

    [Header("Ses (Opsiyonel)")]
    [Tooltip("Her tapada (su geçerken tıkırtı).")]
    public AudioClip knockSound;
    [Tooltip("Hat dolmaya başlayınca (borularda akış).")]
    public AudioClip flowSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Hat doldu, soğutma hazır (animasyon bitince).")]
    public UnityEvent onReady;
    [Tooltip("Odaya dönüldüğünde hat zaten doluysa.")]
    public UnityEvent onRestored;

    public bool IsReady { get; private set; }

    private string memoryKey;
    private bool running;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (generator != null) generator.SetCoolingReady(false);
    }

    private void Start()
    {
        foreach (ValveSocket s in sockets)
            if (s != null) s.onPlaced.AddListener(OnSocketFilled);

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0 && state[0] == 1)
        {
            IsReady = true;
            if (generator != null) generator.SetCoolingReady(true);
            onRestored?.Invoke();
        }
    }

    private void OnDestroy()
    {
        foreach (ValveSocket s in sockets)
            if (s != null) s.onPlaced.RemoveListener(OnSocketFilled);
    }

    private bool AllFilled()
    {
        if (sockets == null || sockets.Length == 0) return false;
        foreach (ValveSocket s in sockets)
            if (s == null || !s.IsFilled) return false;
        return true;
    }

    private void OnSocketFilled()
    {
        if (IsReady || running || !AllFilled()) return;
        running = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        StartCoroutine(FillSequence());
    }

    private IEnumerator FillSequence()
    {
        yield return new WaitForSeconds(startDelay);
        Play(flowSound, transform.position, SoundIds.WaterFlow);

        // Su sırayla tapalardan geçer: takılı çark tıkırdar
        foreach (ValveSocket s in sockets)
        {
            Transform wheel = s.transform.Find("TakiliCark");
            if (wheel != null) StartCoroutine(Knock(wheel));
            Play(knockSound, s.transform.position);
            yield return new WaitForSeconds(stepDelay);
        }

        CameraRig rig = CameraRig.Instance;
        if (showView != null && rig != null && rig.Current != showView)
        {
            rig.GoTo(showView);
            for (float t = 0f; t < 3f && !rig.HasArrived(showView); t += Time.deltaTime) yield return null;
        }

        IsReady = true;
        running = false;
        if (generator != null) generator.SetCoolingReady(true, animate: true);
        Sfx.Solved();
        onReady?.Invoke();
    }

    // Kendi ekseninde (yerel Z) kısa, sönümlü bir sarsıntı
    private IEnumerator Knock(Transform wheel)
    {
        Quaternion rest = wheel.localRotation;
        const float duration = 0.4f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            if (wheel == null) yield break;
            float a = Mathf.Sin(t * Mathf.PI * 5f) * knockAngle * (1f - t);
            wheel.localRotation = rest * Quaternion.AngleAxis(a, Vector3.forward);
            yield return null;
        }
        if (wheel != null) wheel.localRotation = rest;
    }

    private static void Play(AudioClip clip, Vector3 at, string fallback = null) => Sfx.Play(clip, fallback, at);
}
