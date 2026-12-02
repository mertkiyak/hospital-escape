using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tıklanınca açılıp kapanan perde/stor. Perde kapandıkça bağlı ışıklar (ör. pencereden giren ay ışığı) söner,
/// açıldıkça geri gelir. Perde düz bir panel olduğu için açık/kapalı hâli yerel konum + ölçek ile tarif edilir
/// (genelde kapalıyken pencereyi örter, açıkken tepede toplanır). Nesnede bir Collider olmalıdır.
/// Aynı ışığı birden fazla perde kullanıyorsa (iki kanatlı perde) ışık, perdelerin ortalama açıklığıyla kısılır.
/// </summary>
[DisallowMultipleComponent]
public class CurtainLight : Interactable
{
    [Header("Işıklar")]
    [Tooltip("Perde kapanınca sönecek, açılınca geri gelecek ışıklar (ör. MoonLight_Window).")]
    public Light[] lights;

    [Tooltip("Perde kapanınca kararacak renderer'lar (ör. pencere camındaki MoonGlass); malzemenin _BaseColor'ı kısılır.")]
    public Renderer[] glows;

    [Header("Kapalı Poz (pencereyi örter)")]
    public Vector3 closedPosition;
    public Vector3 closedScale = Vector3.one;

    [Header("Açık Poz (toplanmış)")]
    public Vector3 openPosition;
    public Vector3 openScale = Vector3.one;

    [Header("Animasyon")]
    [Range(0.05f, 3f)]
    public float duration = 0.8f;
    public AnimationCurve curve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Durum")]
    [Tooltip("Başlangıçta perde açık mı? Açıksa ışık içeri girer.")]
    public bool startOpen = true;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onOpen;
    public UnityEvent onClose;

    public bool IsOpen { get; private set; }

    private float[] baseIntensity;
    private Color[] baseGlow;
    private MaterialPropertyBlock block;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private const float ClosedGlow = 0.12f; // perde kapalıyken camda kalan parlaklık (gece karanlığı)
    private float closedAmount; // 0 = açık, 1 = kapalı
    private CurtainLight[] peers;
    private Coroutine anim;

    private void Awake()
    {
        // Aynı ışığı/camı paylaşan perdeler (ör. pencerenin iki yanındaki perde kanatları)
        peers = FindObjectsByType<CurtainLight>(FindObjectsInactive.Exclude);

        baseIntensity = new float[lights != null ? lights.Length : 0];
        for (int i = 0; i < baseIntensity.Length; i++)
            if (lights[i] != null) baseIntensity[i] = SharedBaseIntensity(lights[i]);

        block = new MaterialPropertyBlock();
        baseGlow = new Color[glows != null ? glows.Length : 0];
        for (int i = 0; i < baseGlow.Length; i++)
            if (glows[i] != null && glows[i].sharedMaterial != null && glows[i].sharedMaterial.HasProperty(BaseColor))
                baseGlow[i] = glows[i].sharedMaterial.GetColor(BaseColor);

        IsOpen = startOpen;
        closedAmount = IsOpen ? 0f : 1f;
        Apply();
    }

    // Başka bir perde bu ışığın asıl şiddetini zaten kaydettiyse onu kullan (o perde ışığı kısmış olabilir)
    private float SharedBaseIntensity(Light light)
    {
        foreach (CurtainLight peer in peers)
        {
            if (peer == this || peer == null || peer.baseIntensity == null) continue;
            int j = System.Array.IndexOf(peer.lights, light);
            if (j >= 0) return peer.baseIntensity[j];
        }
        return light.intensity;
    }

    // Işığı/camı paylaşan perdelerin ortalama açıklığı (0 = hepsi kapalı, 1 = hepsi açık)
    private float Openness(Object target)
    {
        float sum = 0f;
        int count = 0;
        foreach (CurtainLight peer in peers)
        {
            if (peer == null || peer.baseIntensity == null) continue; // henüz Awake olmamış
            bool shares = peer.lights != null && System.Array.IndexOf(peer.lights, target) >= 0
                       || peer.glows != null && System.Array.IndexOf(peer.glows, target) >= 0;
            if (!shares) continue;
            sum += 1f - peer.curve.Evaluate(peer.closedAmount);
            count++;
        }
        return count > 0 ? sum / count : 1f;
    }

    public override void Interact() => Toggle();

    public void Toggle() => SetOpen(!IsOpen);
    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    public void SetOpen(bool open)
    {
        if (open == IsOpen) return;
        IsOpen = open;
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(open ? 0f : 1f));
        Sfx.Play(open ? SoundIds.CurtainOpen : SoundIds.CurtainClose, transform.position); // halkalar metal rayda kayar

        if (open) onOpen?.Invoke();
        else onClose?.Invoke();
    }

    private IEnumerator Animate(float target)
    {
        while (!Mathf.Approximately(closedAmount, target))
        {
            closedAmount = Mathf.MoveTowards(closedAmount, target, Time.deltaTime / duration);
            Apply();
            yield return null;
        }
        anim = null;
    }

    private void Apply()
    {
        float t = curve.Evaluate(closedAmount);
        transform.localPosition = Vector3.Lerp(openPosition, closedPosition, t);
        transform.localScale = Vector3.Lerp(openScale, closedScale, t);

        if (lights != null)
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                float k = Openness(lights[i]);
                lights[i].intensity = baseIntensity[i] * k;
                lights[i].enabled = k > 0.001f;
            }

        if (glows != null)
            for (int i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null) continue;
                glows[i].GetPropertyBlock(block);
                Color c = baseGlow[i] * Mathf.Lerp(ClosedGlow, 1f, Openness(glows[i]));
                c.a = baseGlow[i].a;
                block.SetColor(BaseColor, c);
                glows[i].SetPropertyBlock(block);
            }
    }

    [ContextMenu("Kapalı Pozu Şu Anki Pozdan Al")]
    private void CaptureClosed()
    {
        closedPosition = transform.localPosition;
        closedScale = transform.localScale;
    }

    [ContextMenu("Açık Pozu Şu Anki Pozdan Al")]
    private void CaptureOpen()
    {
        openPosition = transform.localPosition;
        openScale = transform.localScale;
    }
}
