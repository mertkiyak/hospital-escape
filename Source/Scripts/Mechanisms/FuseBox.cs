using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Sigorta kutusu (emergency_panel_body). Sahnelere dağılmış renkli sigortalar envanterden kutuya (ya da
/// <see cref="extraDropTargets"/>'a, ör. kapağa) bırakılınca kendi renginin yuvasına kendiliğinden takılır; sırayla
/// getirmek gerekmez, her biri ayrı ayrı takılabilir. Kamera <see cref="focusView"/>'e gider, kapak kapalıysa açılır,
/// sigorta yuvanın önünde belirir ve içeri oturur. Sigorta envanterden silinir; yuvada görünen sigorta kutunun kendi
/// child'ıdır (<see cref="slots"/>'taki <c>visual</c>, başta pasif).
/// Hepsi takılınca kapak kapanır, kapağın aralığından kısa bir elektrik efekti (kıvılcım, ark, parlama) çıkar,
/// kapak kilitlenir (<see cref="lockWhenDone"/>) ve <see cref="onCompleted"/> çalışır.
/// Durum (takılı yuvalar) <see cref="PuzzleMemory"/>'de; odaya dönünce sigortalar yerinde, tamamsa kapak kapalı.
/// Kurulum: kutunun kökünde (yerel +Z dışarı). Kökte tıklamayı engellemeyen trigger BoxCollider olmalı (bırakma
/// hedefi); ekstra hedeflere Awake'te ItemDropRelay eklenir.
/// </summary>
[DisallowMultipleComponent]
public class FuseBox : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [System.Serializable]
    public class Slot
    {
        [Tooltip("Bu yuvaya takılan sigortanın Pickup.itemId'si.")]
        public string itemId;

        [Tooltip("Yuvada görünen sigorta (kutunun child'ı, takılı konumunda durur, başta pasif).")]
        public Transform visual;
    }

    [Header("Yuvalar (önden bakınca soldan sağa)")]
    public Slot[] slots = new Slot[4];

    [Header("Bağlantılar")]
    [Tooltip("Kutunun kapağı. Sigorta takılırken kapalıysa açılır; hepsi takılınca kapanır.")]
    public OpenableDoor door;

    [Tooltip("Sigorta buraya bırakılınca da kutuya takılır (ör. kapağın collider'ı).")]
    public GameObject[] extraDropTargets;

    [Tooltip("Sigorta bırakıldığında kamera bu görünüşte değilse önce buraya gider.")]
    public CameraView focusView;

    [Header("Animasyon")]
    [Tooltip("Sigortanın belirdiği yer, yuvanın önünde (yerel +Z, metre).")]
    public float approachDistance = 0.05f;

    [Tooltip("Sigortanın başta öne eğik durduğu açı (derece).")]
    public float approachTilt = 18f;

    public float appearDuration = 0.25f;
    public float insertDuration = 0.35f;

    [Tooltip("Son sigorta takıldıktan sonra kapak kapanmadan önceki bekleme (sn).")]
    public float closeDelay = 0.5f;

    [Tooltip("Hepsi takılıp kapak kapanınca kilitlensin (bir daha açılmasın).")]
    public bool lockWhenDone = true;

    [Tooltip("Tesisin ana elektriğini besler: tamamlanınca güç için gereken iki koşuldan biri sağlanır " +
             "(FacilityPower; öbürü çalışan jeneratör, sırası fark etmez).")]
    public bool mainPower = true;

    [Header("Elektrik Efekti")]
    [Tooltip("Kıvılcımların çıktığı nokta (kapağın aralığı). Boşsa kutunun ön yüzünün ortası.")]
    public Transform sparkPoint;

    [Tooltip("Toplamalı (additive) parçacık malzemesi (Assets/Materials/SigortaKivilcim.mat).")]
    public Material sparkMaterial;

    public Color sparkColor = new Color(0.75f, 0.9f, 1f);

    [Tooltip("Efektin süresi (sn).")]
    public float sparkDuration = 0.7f;

    [Tooltip("Kıvılcımların ve arkın boyutu (metre, kutunun ölçeğinden bağımsız).")]
    public float sparkSize = 0.012f;

    [Tooltip("Parlama ışığının en yüksek şiddeti (0: ışık yok).")]
    public float flashIntensity = 0.6f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip insertSound;
    public AudioClip sparkSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Her sigorta takıldığında (animasyon bitince).")]
    public UnityEvent onFuseInserted;

    [Tooltip("Hepsi takılıp kapak kapandığında.")]
    public UnityEvent onCompleted;

    [Tooltip("Odaya dönüldüğünde sigortalar zaten tamamsa.")]
    public UnityEvent onRestored;

    public bool IsComplete => filledMask == FullMask;
    public bool IsBusy => busy > 0;

    private int FullMask => (1 << slots.Length) - 1;

    private string memoryKey;
    private int filledMask;   // animasyonu bitmiş yuvalar
    private int reservedMask; // animasyonu süren yuvalarla birlikte
    private int busy;
    private bool finishing;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);

        foreach (Slot s in slots)
            if (s != null && s.visual != null) s.visual.gameObject.SetActive(false);

        if (extraDropTargets != null)
        {
            foreach (GameObject go in extraDropTargets)
            {
                if (go == null) continue;
                ItemDropRelay relay = go.GetComponent<ItemDropRelay>();
                if (relay == null) relay = go.AddComponent<ItemDropRelay>();
                relay.target = this;
            }
        }

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0)
            filledMask = reservedMask = state[0] & FullMask;
        for (int i = 0; i < slots.Length; i++)
            if ((filledMask & (1 << i)) != 0) SetSeated(i, true);
    }

    private void Start()
    {
        // Kapak kendi Awake'inde durumunu kurar; tamamlanmış kutuyu ondan sonra kapat
        if (!IsComplete) return;
        if (door != null)
        {
            door.SetOpenImmediate(false);
            if (lockWhenDone) door.SetLocked(true);
        }
        if (mainPower) FacilityPower.SetFusesReady(true, animate: false);
        onRestored?.Invoke();
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item) => item != null && !finishing && FreeSlotFor(item.Id) >= 0;

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        int index = FreeSlotFor(item.Id);
        reservedMask |= 1 << index;
        PuzzleMemory.Save(memoryKey, new[] { reservedMask });
        Inventory.Instance.Remove(item);
        StartCoroutine(InsertSequence(index));
    }

    private int FreeSlotFor(string id)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null || (reservedMask & (1 << i)) != 0) continue;
            if (slots[i].itemId == id) return i;
        }
        return -1;
    }

    // ---------------------------------------------------------------- Animasyon

    private IEnumerator InsertSequence(int index)
    {
        busy++;

        CameraRig rig = CameraRig.Instance;
        for (float t = 0f; t < 3f && CameraRig.IsBusy; t += Time.deltaTime) yield return null; // GoTo blend sırasında reddeder
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        if (door != null && !door.IsOpen)
        {
            door.SetLocked(false);
            door.Open();
            for (float t = 0f; t < 2f && !door.IsFullyOpen; t += Time.deltaTime) yield return null;
        }

        Transform v = slots[index].visual;
        if (v != null)
        {
            // Takılı konum = visual'ın sahnedeki konumu; ondan öne çekilmiş ve eğik başlar
            SetSeated(index, true);
            Vector3 seatPos = v.localPosition;
            Quaternion seatRot = v.localRotation;
            Vector3 scale = v.localScale;
            Vector3 outPos = seatPos + Vector3.forward * approachDistance;
            Quaternion outRot = Quaternion.AngleAxis(approachTilt, Vector3.right) * seatRot;

            v.localPosition = outPos;
            v.localRotation = outRot;
            v.localScale = Vector3.zero;
            yield return Tween(appearDuration, t => v.localScale = scale * Smooth(t));

            Play(insertSound, v.position);
            yield return Tween(insertDuration, t =>
            {
                float e = EaseOutBack(t);
                v.localPosition = Vector3.LerpUnclamped(outPos, seatPos, e);
                v.localRotation = Quaternion.SlerpUnclamped(outRot, seatRot, Mathf.Min(t * 1.6f, 1f));
            });
            v.localPosition = seatPos;
            v.localRotation = seatRot;
        }

        filledMask |= 1 << index;
        onFuseInserted?.Invoke();
        busy--;

        if (IsComplete && busy == 0 && !finishing) StartCoroutine(FinishSequence());
    }

    private IEnumerator FinishSequence()
    {
        finishing = true;
        yield return new WaitForSeconds(closeDelay);

        if (door != null)
        {
            door.SetLocked(false);
            door.Close();
            // Kapak kapanırken çarpma anına denk gelsin
            yield return new WaitForSeconds(door.duration * 0.85f);
            if (lockWhenDone) door.SetLocked(true);
        }

        StartCoroutine(SparkEffect());
        // jeneratör zaten çalışıyorsa ışıklar kıvılcımla birlikte titreyip yanar
        if (mainPower) FacilityPower.SetFusesReady(true);
        Sfx.Solved();
        onCompleted?.Invoke();
    }

    private void SetSeated(int index, bool seated)
    {
        Transform v = slots[index]?.visual;
        if (v != null) v.gameObject.SetActive(seated);
    }

    // ---------------------------------------------------------------- Elektrik efekti

    private IEnumerator SparkEffect()
    {
        Vector3 origin;
        Quaternion facing;
        if (sparkPoint != null)
        {
            origin = sparkPoint.position;
            facing = sparkPoint.rotation;
        }
        else
        {
            Renderer r = GetComponentInChildren<Renderer>();
            origin = r != null ? r.bounds.center + transform.forward * r.bounds.extents.z : transform.position;
            facing = transform.rotation;
        }

        Material mat = sparkMaterial;
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader != null) mat = new Material(shader);
        }

        var root = new GameObject("Elektrik_Efekti");
        root.transform.SetPositionAndRotation(origin, facing);
        root.transform.SetParent(transform, true); // duvarla birlikte gizlensin

        Play(sparkSound, origin, SoundIds.Spark);
        ParticleSystem sparks = CreateSparks(root.transform, mat);
        LineRenderer arc = CreateArc(root.transform, mat);
        Light flash = CreateFlash(root.transform);

        sparks.Emit(22);
        float nextBurst = 0.18f;
        float nextArc = 0f;
        for (float t = 0f; t < sparkDuration; t += Time.deltaTime)
        {
            if (t >= nextBurst && nextBurst < sparkDuration * 0.6f)
            {
                sparks.Emit(Random.Range(6, 12));
                nextBurst += Random.Range(0.12f, 0.25f);
            }

            // Ark kısa aralıklarla yeniden çizilir, efektin ilk yarısında kesik kesik görünür
            bool arcOn = t < sparkDuration * 0.55f && Random.value > 0.25f;
            arc.enabled = arcOn;
            if (arcOn && t >= nextArc)
            {
                RandomizeArc(arc);
                nextArc = t + 0.035f;
            }

            float fade = 1f - t / sparkDuration;
            flash.intensity = (Random.value > 0.35f ? Random.Range(0.5f, 1f) : 0.05f) * flashIntensity * fade;
            yield return null;
        }

        arc.enabled = false;
        flash.enabled = false;
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Destroy(root, 1.5f);
    }

    private ParticleSystem CreateSparks(Transform parent, Material mat)
    {
        var go = new GameObject("Kivilcimlar");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(sparkSize * 0.4f, sparkSize);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.8f, 0.35f));
        main.gravityModifier = 1.2f;
        main.maxParticles = 100;

        var emission = ps.emission;
        emission.enabled = false; // Emit() ile elle

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 55f;
        shape.radius = 0.02f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.75f, 0.3f), 0.4f), new GradientColorKey(new Color(1f, 0.35f, 0.1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.04f;
        renderer.lengthScale = 2f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (mat != null) renderer.sharedMaterial = mat;
        return ps;
    }

    private LineRenderer CreateArc(Transform parent, Material mat)
    {
        var go = new GameObject("Ark");
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.positionCount = 9;
        lr.widthMultiplier = sparkSize * 0.35f;
        lr.numCapVertices = 0;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.startColor = Color.white;
        lr.endColor = sparkColor;
        if (mat != null) lr.sharedMaterial = mat;
        lr.enabled = false;
        return lr;
    }

    // Kapağın aralığı boyunca (yerel Y) zikzaklı kısa bir ark; ölçek parent'tan bağımsız olsun diye yerel birimler düzeltilir
    private void RandomizeArc(LineRenderer arc)
    {
        Vector3 s = arc.transform.lossyScale;
        float inv = 1f / Mathf.Max(Mathf.Abs(s.x), 0.0001f);
        float length = Random.Range(0.05f, 0.11f) * inv;
        float start = Random.Range(-0.06f, 0.06f) * inv;
        int n = arc.positionCount;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            float jitter = (i == 0 || i == n - 1) ? 0f : Random.Range(-0.012f, 0.012f) * inv;
            arc.SetPosition(i, new Vector3(jitter, start + (k - 0.5f) * length, Mathf.Abs(jitter) * 0.5f));
        }
    }

    private Light CreateFlash(Transform parent)
    {
        var go = new GameObject("Parlama");
        go.transform.SetParent(parent, false);
        go.transform.position = parent.position + parent.forward * 0.15f;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = sparkColor;
        light.range = 0.7f;
        light.enabled = flashIntensity > 0f;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        return light;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static void Play(AudioClip clip, Vector3 at, string fallback = null) => Sfx.Play(clip, fallback, at);

    private static IEnumerator Tween(float duration, System.Action<float> step)
    {
        duration = Mathf.Max(duration, 0.01f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            step(t);
            yield return null;
        }
        step(1f);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.4f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private void OnDrawGizmosSelected()
    {
        if (slots == null) return;
        Gizmos.color = Color.yellow;
        foreach (Slot s in slots)
        {
            if (s?.visual == null) continue;
            Gizmos.DrawWireSphere(s.visual.position, 0.015f);
        }
        if (sparkPoint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(sparkPoint.position, sparkPoint.position + sparkPoint.forward * 0.1f);
        }
    }
}
