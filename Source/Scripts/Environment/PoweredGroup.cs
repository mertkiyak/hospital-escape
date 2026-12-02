using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bir nesne grubunu tesis elektriğine (<see cref="FacilityPower"/>) bağlar: güç yokken altındaki ışıklar kapalı,
/// efekt bileşenleri (<see cref="EmissionPulse"/>, <see cref="LedBlinker"/>, <see cref="IdleMotion"/>,
/// <see cref="BubbleColumn"/>...) durmuş, ışıyan malzemelerin emisyonu MaterialPropertyBlock ile sönük.
/// Güç o sahnedeyken gelirse grup birkaç kez titreyip yanar; güç varken girilen sahnede baştan açıktır.
/// Sahnede hiçbir şey değiştirilmez (editörde grup hep açık görünür). Scene09: <c>MainRoom/DeneyOdasi</c>.
/// </summary>
public class PoweredGroup : MonoBehaviour
{
    [Tooltip("Güç yokken kapanacak ışıklar; boşsa bu nesnenin altındaki bütün ışıklar.")]
    public Light[] lights;

    [Tooltip("Güç yokken duracak bileşenler; boşsa altındaki EmissionPulse, LedBlinker, IdleMotion ve BubbleColumn'lar.")]
    public Behaviour[] effects;

    [Tooltip("Emisyonu söndürülecek renderer'lar; boşsa altındaki, emisyonu açık malzeme taşıyan bütün renderer'lar.")]
    public Renderer[] glowRenderers;

    [Header("Güç gelişi")]
    [Tooltip("Güç geldikten sonra grubun yanmaya başlamasına kadar bekleme (sn); oda ışıkları önce gelsin.")]
    public float onDelay = 0.6f;

    [Tooltip("Yanmadan önceki titreme sayısı.")]
    public int flickers = 3;

    [Tooltip("Tek titremenin yanık / sönük süre aralığı (sn).")]
    public Vector2 flickerTime = new Vector2(0.05f, 0.18f);

    [Header("Güç kesilişi")]
    [Tooltip("Güç kesilince sönmeden önceki kısa titreme sayısı.")]
    public int offFlickers = 1;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock offBlock;
    private readonly List<(Renderer r, int index)> glowSlots = new List<(Renderer, int)>();
    private bool collected;
    private Coroutine routine;

    private void Awake()
    {
        Collect();
        Apply(FacilityPower.IsOn);
    }

    private void OnEnable() => FacilityPower.Changed += OnPowerChanged;

    private void OnDisable()
    {
        FacilityPower.Changed -= OnPowerChanged;
        if (routine != null) { StopCoroutine(routine); routine = null; }
    }

    private void Collect()
    {
        if (collected) return;
        collected = true;

        if (lights == null || lights.Length == 0) lights = GetComponentsInChildren<Light>(true);

        if (effects == null || effects.Length == 0)
        {
            var list = new List<Behaviour>();
            list.AddRange(GetComponentsInChildren<EmissionPulse>(true));
            list.AddRange(GetComponentsInChildren<LedBlinker>(true));
            list.AddRange(GetComponentsInChildren<IdleMotion>(true));
            list.AddRange(GetComponentsInChildren<BubbleColumn>(true));
            effects = list.ToArray();
        }

        if (glowRenderers == null || glowRenderers.Length == 0) glowRenderers = GetComponentsInChildren<Renderer>(true);
        foreach (var r in glowRenderers)
        {
            if (r == null) continue;
            var mats = r.sharedMaterials;
            for (int j = 0; j < mats.Length; j++)
            {
                var m = mats[j];
                if (m == null || !m.HasProperty(EmissionId)) continue;
                if (m.GetColor(EmissionId).maxColorComponent < 0.01f) continue;
                glowSlots.Add((r, j));
            }
        }

        offBlock = new MaterialPropertyBlock();
        offBlock.SetColor(EmissionId, Color.black);
    }

    private void OnPowerChanged(bool on, bool animate)
    {
        if (routine != null) { StopCoroutine(routine); routine = null; }
        if (animate && isActiveAndEnabled) routine = StartCoroutine(on ? PowerOnRoutine() : PowerOffRoutine());
        else Apply(on);
    }

    private IEnumerator PowerOnRoutine()
    {
        if (onDelay > 0f) yield return new WaitForSeconds(onDelay);
        for (int i = 0; i < flickers; i++)
        {
            SetGlow(true);
            yield return new WaitForSeconds(Random.Range(flickerTime.x, flickerTime.y));
            SetGlow(false);
            yield return new WaitForSeconds(Random.Range(flickerTime.x, flickerTime.y) * 1.5f);
        }
        Apply(true);
        routine = null;
    }

    private IEnumerator PowerOffRoutine()
    {
        for (int i = 0; i < offFlickers; i++)
        {
            SetGlow(false);
            yield return new WaitForSeconds(Random.Range(flickerTime.x, flickerTime.y));
            SetGlow(true);
            yield return new WaitForSeconds(Random.Range(flickerTime.x, flickerTime.y));
        }
        Apply(false);
        routine = null;
    }

    /// <summary>Grubu anında açar ya da kapatır (efektler dahil).</summary>
    private void Apply(bool on)
    {
        // Efektler kapanırken kendi bloklarını temizler; sönük blok ondan sonra yazılmalı,
        // açılırken de önce blok kalkmalı ki efektler kendi değerlerini yazsın.
        if (!on) SetEffects(false);
        SetGlow(on);
        if (on) SetEffects(true);
    }

    private void SetEffects(bool on)
    {
        foreach (var e in effects)
            if (e != null && e.enabled != on) e.enabled = on;
    }

    /// <summary>Yalnız ışıklar ve emisyon (titreme için; efekt bileşenlerine dokunmaz).</summary>
    private void SetGlow(bool on)
    {
        foreach (var l in lights)
            if (l != null) l.enabled = on;
        foreach (var (r, index) in glowSlots)
            if (r != null) r.SetPropertyBlock(on ? null : offBlock, index);
    }
}
