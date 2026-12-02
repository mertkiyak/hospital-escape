using UnityEngine;

/// <summary>
/// Odadaki tek bir lamba: bir ya da birkaç Light + lambanın ışıyan parçaları (cam, difüzör). Işığın şiddeti ve
/// camın emisyonu birlikte 0..1 seviyesinde değişir. Kendi başına çalışmaz; seviyesini ait olduğu
/// <see cref="RoomLighting"/> durumu sürer (durum açılınca yanar, kapanınca söner). Açılış biçimi lambaya göre:
/// yumuşak (akkor / akülü), floresan (titreşerek yanma) ya da anında.
/// Işıkların Inspector'daki şiddeti "tam açık" değeridir; Play dışında hiç değiştirilmez.
/// Emisyon malzemeye dokunmadan MaterialPropertyBlock ile yazılır; tam açıkken blok kaldırılır (SRP Batcher).
/// </summary>
[DisallowMultipleComponent]
public class PracticalLight : MonoBehaviour
{
    public enum StartMode { Yumusak, Floresan, Aninda }

    [Tooltip("Bu lambanın ışıkları; boşsa bu nesnedeki ve altındaki tüm Light'lar.")]
    public Light[] lights;

    [Tooltip("Işıkla birlikte sönen ışıyan parçalar (lambanın camı, difüzörü). Malzemelerinde emisyon açık olmalı; " +
             "Inspector'daki emisyon rengi tam açık halidir.")]
    public Renderer[] glowRenderers;

    [Header("Açılış / Kapanış")]
    [Tooltip("Yumuşak: fadeIn boyunca yavaşça yanar. Floresan: birkaç kez titreyip yanar. Anında: hemen yanar.")]
    public StartMode startMode = StartMode.Yumusak;

    [Tooltip("Durum açıldıktan kaç saniye sonra yanmaya başlasın (lambalar sırayla yansın diye).")]
    [Min(0f)] public float onDelay = 0f;

    [Tooltip("Tam parlaklığa çıkma süresi (sn). Floresanda titremeden sonraki son yükseliş.")]
    [Min(0f)] public float fadeIn = 0.6f;

    [Tooltip("Sönme süresi (sn). 0: anında söner (elektrik kesilmesi).")]
    [Min(0f)] public float fadeOut = 0.15f;

    /// <summary>Şu anki seviye (0 sönük, 1 tam açık).</summary>
    public float Level { get; private set; } = 1f;

    /// <summary>Açılıyor/açık mı (gecikme ve titreme dahil).</summary>
    public bool IsOn => target;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private float[] baseIntensity;
    private Color[][] baseEmission;
    private MaterialPropertyBlock block;
    private bool initialized;

    private bool target = true;
    private float timer;
    private float[] flickerTimes;   // floresan: her adımın bitiş zamanı
    private float[] flickerLevels;  // o adımdaki seviye

    /// <summary>Işıkların ve camların "tam açık" değerlerini okur. RoomLighting çağırır (nesne pasifken de).</summary>
    public void Init()
    {
        if (lights == null || lights.Length == 0) lights = GetComponentsInChildren<Light>(true);
        if (glowRenderers == null) glowRenderers = new Renderer[0];
        block ??= new MaterialPropertyBlock();

        // Edit modunda Init çağrılmış olabilir (RoomLighting [ExecuteAlways]); Fast Play sahneyi yeniden yüklemediği
        // için o zaman initialized true kalır ama baseIntensity boştur. Play'de ilk kez burada doldurulur.
        if (Application.isPlaying && (baseIntensity == null || baseIntensity.Length != lights.Length))
        {
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i] != null ? lights[i].intensity : 0f;
        }

        baseEmission = new Color[glowRenderers.Length][];
        for (int i = 0; i < glowRenderers.Length; i++)
        {
            var mats = glowRenderers[i] != null ? glowRenderers[i].sharedMaterials : new Material[0];
            baseEmission[i] = new Color[mats.Length];
            for (int j = 0; j < mats.Length; j++)
                baseEmission[i][j] = mats[j] != null && mats[j].HasProperty(EmissionId) ? mats[j].GetColor(EmissionId) : Color.black;
        }
        initialized = true;
    }

    /// <summary>Seviyeyi hemen uygular. Play dışında yalnız camları boyar; ışıkları durumun kökü açar/kapatır.</summary>
    public void SetLevel(float level)
    {
        if (!initialized || (Application.isPlaying && baseIntensity == null)) Init();
        Level = Mathf.Clamp01(level);

        if (Application.isPlaying)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                lights[i].intensity = baseIntensity[i] * Level;
                lights[i].enabled = Level > 0.001f;
            }
        }

        for (int i = 0; i < glowRenderers.Length; i++)
        {
            var r = glowRenderers[i];
            if (r == null) continue;
            for (int j = 0; j < baseEmission[i].Length; j++)
            {
                if (Level >= 0.999f) { r.SetPropertyBlock(null, j); continue; }
                r.GetPropertyBlock(block, j);
                block.SetColor(EmissionId, baseEmission[i][j] * Level);
                r.SetPropertyBlock(block, j);
            }
        }
    }

    /// <summary>Animasyonsuz aç/kapat.</summary>
    public void SetImmediate(bool on)
    {
        target = on;
        timer = 0f;
        flickerTimes = null;
        SetLevel(on ? 1f : 0f);
    }

    /// <summary>Gecikme + açılış biçimiyle yanmaya başlar (Play'de).</summary>
    public void TurnOn()
    {
        if (target && Level >= 0.999f) return;
        target = true;
        timer = -onDelay;
        flickerTimes = null;
        if (startMode == StartMode.Floresan) BuildFlicker();
    }

    /// <summary>fadeOut boyunca söner (Play'de).</summary>
    public void TurnOff()
    {
        target = false;
        flickerTimes = null;
    }

    /// <summary>RoomLighting her karede çağırır.</summary>
    public void Tick(float dt)
    {
        if (!target)
        {
            if (Level <= 0f) return;
            SetLevel(fadeOut <= 0f ? 0f : Level - dt / fadeOut);
            return;
        }

        if (Level >= 1f && flickerTimes == null) return;
        timer += dt;
        if (timer < 0f) return; // sırasını bekliyor

        switch (startMode)
        {
            case StartMode.Aninda:
                SetLevel(1f);
                break;
            case StartMode.Yumusak:
                // yarıda kalmış bir sönmeden açılıyorsa geri düşmesin
                SetLevel(fadeIn <= 0f ? 1f : Mathf.Max(Level, Mathf.SmoothStep(0f, 1f, timer / fadeIn)));
                break;
            case StartMode.Floresan:
                if (flickerTimes == null) { SetLevel(Mathf.Min(1f, Level + dt / Mathf.Max(0.01f, fadeIn))); break; }
                int k = 0;
                while (k < flickerTimes.Length && timer >= flickerTimes[k]) k++;
                if (k < flickerTimes.Length) { SetLevel(flickerLevels[k]); break; }
                // titreme bitti: son yükseliş
                float t = timer - flickerTimes[flickerTimes.Length - 1];
                SetLevel(fadeIn <= 0f ? 1f : Mathf.Clamp01(t / fadeIn));
                if (Level >= 1f) flickerTimes = null;
                break;
        }
    }

    // Floresan marşı: 2-4 kısa çakma, aralarda karanlık
    private void BuildFlicker()
    {
        int n = Random.Range(2, 5);
        flickerTimes = new float[n * 2];
        flickerLevels = new float[n * 2];
        float t = 0f;
        for (int i = 0; i < n; i++)
        {
            t += Random.Range(0.03f, 0.08f);
            flickerTimes[i * 2] = t;
            flickerLevels[i * 2] = Random.Range(0.55f, 1f);
            t += Random.Range(0.05f, i == n - 1 ? 0.12f : 0.3f);
            flickerTimes[i * 2 + 1] = t;
            flickerLevels[i * 2 + 1] = Random.Range(0f, 0.08f);
        }
    }
}
