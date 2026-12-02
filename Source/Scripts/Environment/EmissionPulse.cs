using UnityEngine;

/// <summary>
/// Işıyan malzemelerin emisyonunu (ve isteğe bağlı ışıkların şiddetini) zamanla değiştirir: yavaş nabız,
/// titreme (arızalı floresan / ekran) ya da ritmik yanıp sönme. Malzemeye dokunmaz; MaterialPropertyBlock ile
/// renderer başına _EmissionColor yazar. Deney odasındaki tüp sıvısı, ekranlar, lamba ve uyarı ışığı için.
/// Sadece Play'de çalışır.
/// </summary>
public class EmissionPulse : MonoBehaviour
{
    public enum Mode { Nabiz, Titreme, YanipSonme }

    [Tooltip("Emisyonu değişecek renderer'lar; boşsa bu nesnenin renderer'ı.")]
    public Renderer[] renderers;

    [Tooltip("Şiddeti aynı eğriyle değişecek ışıklar.")]
    public Light[] lights;

    [Tooltip("Nabız: yumuşak sinüs. Titreme: düzensiz, ara ara sönen. Yanıp Sönme: açık/kapalı.")]
    public Mode mode = Mode.Nabiz;

    [Tooltip("Saniyedeki döngü sayısı (titremede değişim hızı).")]
    public float speed = 0.5f;

    [Tooltip("En düşük emisyon çarpanı (1 = malzemedeki değer).")]
    public float min = 0.6f;

    [Tooltip("En yüksek emisyon çarpanı.")]
    public float max = 1.2f;

    [Tooltip("Rastgele başlangıç fazı; aynı bileşeni taşıyan nesneler birlikte atmasın.")]
    public bool randomPhase = true;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock block;
    private Color[][] baseColors;
    private float[] baseIntensities;
    private float phase;

    private void OnEnable()
    {
        if (renderers == null || renderers.Length == 0)
        {
            var own = GetComponent<Renderer>();
            renderers = own != null ? new[] { own } : new Renderer[0];
        }
        if (lights == null) lights = new Light[0];
        block ??= new MaterialPropertyBlock();

        baseColors = new Color[renderers.Length][];
        for (int i = 0; i < renderers.Length; i++)
        {
            var mats = renderers[i] != null ? renderers[i].sharedMaterials : new Material[0];
            baseColors[i] = new Color[mats.Length];
            for (int j = 0; j < mats.Length; j++)
                baseColors[i][j] = mats[j] != null && mats[j].HasProperty(EmissionId) ? mats[j].GetColor(EmissionId) : Color.black;
        }

        baseIntensities = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++) baseIntensities[i] = lights[i] != null ? lights[i].intensity : 0f;

        phase = randomPhase ? Random.value * 100f : 0f;
    }

    private void OnDisable()
    {
        if (baseColors == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            for (int j = 0; j < baseColors[i].Length; j++) renderers[i].SetPropertyBlock(null, j);
        }
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) lights[i].intensity = baseIntensities[i];
    }

    private void Update()
    {
        float t = Time.time * speed + phase;
        float k;
        switch (mode)
        {
            case Mode.Titreme:
                float n = Mathf.PerlinNoise(t * 4f, phase);
                if (Mathf.PerlinNoise(t * 1.3f, phase + 7f) > 0.68f) n *= 0.15f; // ara ara söner
                k = Mathf.Lerp(min, max, n);
                break;
            case Mode.YanipSonme:
                k = Mathf.Repeat(t, 1f) < 0.5f ? max : min;
                break;
            default:
                k = Mathf.Lerp(min, max, 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f));
                break;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            var r = renderers[i];
            if (r == null) continue;
            for (int j = 0; j < baseColors[i].Length; j++)
            {
                r.GetPropertyBlock(block, j);
                block.SetColor(EmissionId, baseColors[i][j] * k);
                r.SetPropertyBlock(block, j);
            }
        }
        for (int i = 0; i < lights.Length; i++)
            if (lights[i] != null) lights[i].intensity = baseIntensities[i] * k;
    }
}
