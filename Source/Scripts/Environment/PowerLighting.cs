using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Odanın genel aydınlığını tesisin elektriğine (<see cref="FacilityPower"/>) bağlar. Lamba ya da floresan değildir:
/// güç gelince bütün oda aydınlanır. Sahnede bir tane olur, kökteki <c>GucAydinlatmasi</c> nesnesinde
/// (menü: Hospital Escape > Işık > Güç Aydınlatmasını Kur).
///
/// Güç yokken sahnenin kendi ışığına (Lighting penceresindeki ortam ışığı, sahnedeki ışıklar) hiç dokunulmaz.
/// Güç varken ortam ışığı bu bileşendeki Gradient renklerinin (gök / ufuk / zemin; klinik beyaz) verdiği ışığa geçer,
/// <see cref="poweredRoot"/> altındaki ışıklar yanar (varsayılan: tepeden vuran, yumuşak gölgeli <c>Genel_Isik</c>),
/// <see cref="unpoweredLights"/> (ör. acil ışıklar) söner.
///
/// Güç bu sahnedeyken gelirse <see cref="powerOnCurve"/> oynar (titreme, karartı, sonra yükselme); sahneye güç varken
/// girilirse oda baştan aydınlıktır. Ara değerler ortam probunun (SH) karışımıyla çizilir, yani seviye 0 sahnenin
/// kendi ortam ışığının tam kendisidir; 0'ın altı ondan da karanlık (karartı), 1'in üstü kısa parlamadır.
///
/// Editörde Inspector'daki önizleme düğmesi güç var görünüşünü gösterir (PowerLightingEditor). Sahne kaydedilirken
/// ve Play'e girerken güç yok ayarları geri yazılır, yani sahnenin kendi ışığı bozulmaz.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class PowerLighting : MonoBehaviour
{
    [Header("Güç var: ortam ışığı (Gradient)")]
    [Tooltip("Yukarı bakan yüzeylere gelen ortam ışığı (zemin, masa üstleri).")]
    [ColorUsage(false, true)] public Color skyColor = new Color(0.62f, 0.635f, 0.65f);

    [Tooltip("Yana bakan yüzeylere gelen ortam ışığı (duvarlar, dolap önleri).")]
    [ColorUsage(false, true)] public Color equatorColor = new Color(0.66f, 0.675f, 0.69f);

    [Tooltip("Aşağı bakan yüzeylere gelen ortam ışığı (masa altları).")]
    [ColorUsage(false, true)] public Color groundColor = new Color(0.5f, 0.505f, 0.515f);

    [Header("Güç var: ışıklar")]
    [Tooltip("Güç gelince yanan ışıklar bunun altında; Inspector'daki şiddetleri tam açık değeridir. Güç yokken pasif.")]
    public GameObject poweredRoot;

    [Tooltip("Güç gelince sönen ışıklar (ör. akülü acil ışıklar). Güç yokken Inspector şiddetleriyle yanarlar.")]
    public List<Light> unpoweredLights = new List<Light>();

    [Header("Geçiş")]
    [Tooltip("Güç bu sahnedeyken gelince oynar. Yatay: süre (sn); dikey: 0 güç yok, 1 güç var, 0'ın altı karartı, " +
             "1'in üstü parlama. Eğri bitince seviye 1'de kalır.")]
    public AnimationCurve powerOnCurve = DefaultPowerOnCurve();

    [Tooltip("Güç kesilince sönme süresi (sn).")]
    [Min(0.01f)] public float powerOffTime = 0.3f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip powerOnSound;
    public AudioClip powerOffSound;
    [Range(0f, 1f)] public float volume = 1f;

    /// <summary>Tesiste güç var mı (bu sahnenin gördüğü).</summary>
    public bool IsPowered { get; private set; }

    /// <summary>Görünen seviye: 0 güç yok, 1 güç var (geçiş sırasında arada; karartıda negatif).</summary>
    public float Level { get; private set; }

    /// <summary>Güç gelme eğrisi ya da sönme sürüyor mu.</summary>
    public bool IsTransitioning => curveTime >= 0f || fadingOff;

#if UNITY_EDITOR
    /// <summary>Editörde Inspector'da bir değer değişince (önizleme yenilensin diye; PowerLightingEditor dinler).</summary>
    public static event Action<PowerLighting> EditorValidated;
#endif

    private bool started;
    private SphericalHarmonicsL2 originalProbe;
    private SphericalHarmonicsL2 poweredProbe;
    private Light[] poweredLights = new Light[0];
    private float[] poweredFull = new float[0];
    private float[] unpoweredFull = new float[0];
    private float curveTime = -1f; // >= 0: güç gelme eğrisi oynuyor
    private bool fadingOff;

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        FacilityPower.Changed += OnPowerChanged;
        if (!started) return;
        IsPowered = FacilityPower.IsOn;
        curveTime = -1f;
        fadingOff = false;
        SetLevel(IsPowered ? 1f : 0f, force: true);
    }

    private void OnDisable()
    {
        FacilityPower.Changed -= OnPowerChanged;
    }

    // RenderSettings ve ortam probu yeni yüklenen sahnenin; Start'ta sahne aktif olmuş olur
    private void Start()
    {
        if (!Application.isPlaying) return;
        originalProbe = RenderSettings.ambientProbe;
        poweredProbe = TrilightProbe(skyColor, equatorColor, groundColor);
        CollectLights();
        started = true;
        IsPowered = FacilityPower.IsOn;
        curveTime = -1f;
        fadingOff = false;
        SetLevel(IsPowered ? 1f : 0f, force: true);
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            // OnValidate içinde SetActive / RenderSettings yazmak sorun çıkarır
            UnityEditor.EditorApplication.delayCall += () => { if (this != null) EditorValidated?.Invoke(this); };
            return;
        }
#endif
        if (!started) return;
        poweredProbe = TrilightProbe(skyColor, equatorColor, groundColor);
        SetLevel(Level, force: true);
    }

    private void Update()
    {
        if (!started) return;

        if (curveTime >= 0f)
        {
            curveTime += Time.deltaTime;
            if (curveTime >= CurveEnd)
            {
                curveTime = -1f;
                SetLevel(1f);
            }
            else SetLevel(powerOnCurve.Evaluate(curveTime));
        }
        else if (fadingOff)
        {
            float v = Mathf.MoveTowards(Level, 0f, Time.deltaTime / powerOffTime);
            if (Mathf.Approximately(v, 0f)) { v = 0f; fadingOff = false; }
            SetLevel(v);
        }
    }

    private float CurveEnd => powerOnCurve != null && powerOnCurve.length > 0 ? powerOnCurve[powerOnCurve.length - 1].time : 0f;

    private void OnPowerChanged(bool on, bool animate)
    {
        IsPowered = on;
        if (!started) return; // Start durumu kendisi okur

        if (!animate || !isActiveAndEnabled)
        {
            curveTime = -1f;
            fadingOff = false;
            SetLevel(on ? 1f : 0f);
            return;
        }

        if (on)
        {
            fadingOff = false;
            curveTime = 0f;
            Play(powerOnSound, SoundIds.PowerOn);
            if (CurveEnd <= 0f) { curveTime = -1f; SetLevel(1f); }
            else SetLevel(powerOnCurve.Evaluate(0f));
        }
        else
        {
            curveTime = -1f;
            fadingOff = true;
            Play(powerOffSound);
        }
    }

    /// <summary>Görünen seviyeyi uygular (0 güç yok, 1 güç var). Geçişleri Update yapar; bu, anında uygular.</summary>
    public void SetLevel(float v, bool force = false)
    {
        if (!started) return;
        if (!force && v == Level) return;
        Level = v;

        // Ortam: 0'da sahnenin kendi probu birebir, 1'de Gradient renklerinin probu
        RenderSettings.ambientProbe = v >= 0f
            ? originalProbe * (1f - v) + poweredProbe * v
            : originalProbe * (1f + Mathf.Max(v, -1f));

        float on = Mathf.Max(0f, v);
        if (poweredRoot != null)
        {
            bool active = on > 0.001f;
            if (poweredRoot.activeSelf != active) poweredRoot.SetActive(active);
        }
        for (int i = 0; i < poweredLights.Length; i++)
            if (poweredLights[i] != null) poweredLights[i].intensity = poweredFull[i] * on;

        // Güç gelirken sönerler, karartıda onlar da kısılır
        float off = v >= 0f ? Mathf.Clamp01(1f - v) : Mathf.Clamp01(1f + v);
        for (int i = 0; i < unpoweredLights.Count && i < unpoweredFull.Length; i++)
        {
            Light l = unpoweredLights[i];
            if (l == null) continue;
            l.intensity = unpoweredFull[i] * off;
            bool lit = off > 0.001f;
            if (l.enabled != lit) l.enabled = lit;
        }
    }

    private void CollectLights()
    {
        poweredLights = poweredRoot != null ? poweredRoot.GetComponentsInChildren<Light>(true) : new Light[0];
        poweredFull = new float[poweredLights.Length];
        for (int i = 0; i < poweredLights.Length; i++) poweredFull[i] = poweredLights[i].intensity;

        unpoweredFull = new float[unpoweredLights.Count];
        for (int i = 0; i < unpoweredLights.Count; i++)
            unpoweredFull[i] = unpoweredLights[i] != null ? unpoweredLights[i].intensity : 0f;
    }

    /// <summary>
    /// Gradient (Trilight) ortam ışığının ortam probunu döndürür: Unity probu renklerden hemen hesaplar; sahnenin
    /// ayarları ve probu sonra olduğu gibi geri yazılır.
    /// </summary>
    public static SphericalHarmonicsL2 TrilightProbe(Color sky, Color equator, Color ground)
    {
        AmbientMode mode = RenderSettings.ambientMode;
        Color s0 = RenderSettings.ambientSkyColor;
        Color e0 = RenderSettings.ambientEquatorColor;
        Color g0 = RenderSettings.ambientGroundColor;
        SphericalHarmonicsL2 probe0 = RenderSettings.ambientProbe;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = equator;
        RenderSettings.ambientGroundColor = ground;
        SphericalHarmonicsL2 result = RenderSettings.ambientProbe;

        RenderSettings.ambientSkyColor = s0;
        RenderSettings.ambientEquatorColor = e0;
        RenderSettings.ambientGroundColor = g0;
        RenderSettings.ambientMode = mode;
        RenderSettings.ambientProbe = probe0;
        return result;
    }

    // Alan boşsa bankadaki ortak ses çalar
    private void Play(AudioClip clip, string fallback = null)
    {
        if (clip != null) Sfx.Play2D(clip, SoundCategory.Efekt, volume);
        else Sfx.Play(fallback, null, volume);
    }

    /// <summary>
    /// Varsayılan "titreyip yanar": iki kısa parlama, aralarında ve sonunda güç yokken olduğundan da karanlık bir
    /// karartı, ardından 2 sn'de yumuşakça tam ışığa yükselme.
    /// </summary>
    public static AnimationCurve DefaultPowerOnCurve()
    {
        var points = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(0.06f, 0.9f),
            new Vector2(0.12f, -0.6f),
            new Vector2(0.34f, -0.6f),
            new Vector2(0.40f, 0.7f),
            new Vector2(0.47f, -0.5f),
            new Vector2(0.85f, -0.5f),
            new Vector2(2.85f, 1f),
        };
        var keys = new Keyframe[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float inSlope = i > 0 ? Slope(points[i - 1], points[i]) : 0f;
            float outSlope = i < points.Length - 1 ? Slope(points[i], points[i + 1]) : 0f;
            keys[i] = new Keyframe(points[i].x, points[i].y, inSlope, outSlope);
        }
        // son yükselme doğrusal değil, yumuşak (iki ucu düz)
        keys[points.Length - 2].outTangent = 0f;
        keys[points.Length - 1].inTangent = 0f;
        return new AnimationCurve(keys);
    }

    private static float Slope(Vector2 a, Vector2 b) => (b.y - a.y) / Mathf.Max(0.0001f, b.x - a.x);
}
