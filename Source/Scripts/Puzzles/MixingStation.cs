using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Eczane tezgahındaki karıştırma düzeneği (Scene06). Tezgah görünüşünde bir şişeye (<see cref="MixingBottle"/>)
/// tıklamak karışım kabına bir doz döker; kaba (<see cref="MixingFlask"/>) tıklamak bir tur karıştırır. Tarif
/// (<see cref="steps"/>) sıralı adımlardır: her adımda belli sıvılardan belli sayıda doz (adım içinde sıra serbest),
/// ardından istenen kadar karıştırma. Fazla ya da yanlış sıvı, ya da karıştırılması gereken adım bitmeden sonraki
/// sıvıyı dökmek karışımı bozar: renk bulanıklaşır, kaba tıklamak kabı boşaltır ve baştan başlanır (kayıp yok).
/// Fazladan karıştırmak zararsızdır. Tarif tamamlanınca karışım tepkimeyle <see cref="finishedColor"/>'a döner, kap
/// gizlenir, yerinde alınabilir <see cref="finishedPickup"/> belirir (ısıtıcıya götürülür, bkz. HeatingCabinet).
/// Envanterden gelen şişeler (<see cref="placeables"/>, ör. dolaptaki mavi şişe) tezgaha bırakılınca kendi
/// yerlerinde belirip dökülebilir olur. Durum (tamamlandı, yerleşen şişeler) <see cref="PuzzleMemory"/>'de; yarım
/// karışım sahneden çıkınca sıfırlanır.
/// Kurulum: tezgahın üstünü saran trigger BoxCollider'lı bir köke eklenir (bırakma hedefi).
/// </summary>
[DisallowMultipleComponent]
public class MixingStation : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [System.Serializable]
    public struct Dose
    {
        [Tooltip("Sıvı (MixingBottle.liquidId).")]
        public string liquid;
        [Min(1)] public int count;
    }

    [System.Serializable]
    public class MixStep
    {
        [Tooltip("Bu adımda dökülecek sıvılar (adım içinde sıra serbest).")]
        public Dose[] pours;

        [Tooltip("Dökme bitince kaç tur karıştırılacak (0: karıştırma yok).")]
        [Min(0)] public int stirs;
    }

    [System.Serializable]
    public class Placeable
    {
        [Tooltip("Envanterden tezgaha bırakılabilen şişe (Pickup.itemId).")]
        public string itemId;

        [Tooltip("Tezgahta onun yerine beliren şişe (MixingBottle, başta pasif).")]
        public GameObject counterBottle;
    }

    [Header("Tarif")]
    [Tooltip("Generate_uv_symbols.py'deki RECIPE ile aynı olmalı.")]
    public MixStep[] steps =
    {
        new MixStep { pours = new[] { new Dose { liquid = "kirmizi", count = 2 }, new Dose { liquid = "sari", count = 1 } } },
        new MixStep { pours = new[] { new Dose { liquid = "yesil", count = 1 } }, stirs = 3 },
        new MixStep { pours = new[] { new Dose { liquid = "mavi", count = 2 } } },
    };

    [Header("Görünüş")]
    [Tooltip("Tezgahın yakın planı; şişeler ve kap yalnız burada tıklanır, şişe bırakılınca kamera buraya gelir.")]
    public CameraView counterView;

    [Header("Karışım Kabı")]
    public Transform flask;

    [Tooltip("Kabın içindeki sıvı (HospitalEscape/Sivi + SloshingLiquid).")]
    public Renderer flaskLiquid;

    [Tooltip("Sıvı yüzeyinin boş ve dolu kaptaki yüksekliği (sıvı nesnesinin yerel Y'si).")]
    public float liquidEmptyY = 0.01f;
    public float liquidFullY = 0.09f;

    [Tooltip("Karıştırırken kapta dönen cam çubuk (başta pasif).")]
    public Transform stirRod;

    [Tooltip("Şişeden kaba akan sıvının malzemesi (URP Unlit; renk _BaseColor ile).")]
    public Material streamMaterial;

    [Header("Renkler")]
    public Color ruinedColor = new Color(0.32f, 0.27f, 0.2f);
    public Color finishedColor = new Color(0.2f, 0.95f, 0.8f);

    [Header("Sonuç")]
    [Tooltip("Tarif bitince kabın yerinde beliren, alınabilir karışım (Pickup, başta pasif).")]
    public GameObject finishedPickup;

    [Header("Envanterden Şişeler")]
    public Placeable[] placeables;

    [Header("Süreler")]
    public float liftDuration = 0.3f;
    public float moveDuration = 0.45f;
    public float pourDuration = 0.65f;
    public float stirDuration = 1.2f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip pourSound;
    public AudioClip stirSound;
    public AudioClip ruinSound;
    public AudioClip drainSound;
    public AudioClip successSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onStepCompleted;
    public UnityEvent onRuined;
    public UnityEvent onCompleted;
    public UnityEvent onRestored;

    public bool IsBusy => busy > 0;
    public bool IsComplete { get; private set; }
    public bool IsRuined { get; private set; }

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_SurfaceColor");
    private static readonly int RimId = Shader.PropertyToID("_RimColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private string memoryKey;
    private int busy;
    private int stepIndex;
    private int stirs;
    private int doses;
    private int totalDoses;
    private int placedMask;
    private readonly Dictionary<string, int> poured = new Dictionary<string, int>();
    private Color mixColor;
    private float level; // 0..1
    private SloshingLiquid slosh;
    private MaterialPropertyBlock block;
    private Transform stream;
    private Renderer streamRenderer;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        block = new MaterialPropertyBlock();
        if (flaskLiquid != null) slosh = flaskLiquid.GetComponent<SloshingLiquid>();
        foreach (MixStep s in steps)
            foreach (Dose d in s.pours) totalDoses += d.count;
        if (stirRod != null) stirRod.gameObject.SetActive(false);
        BuildStream();

        int complete = 0;
        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length >= 2)
        {
            complete = state[0];
            placedMask = state[1];
        }
        for (int i = 0; placeables != null && i < placeables.Length; i++)
            if (placeables[i].counterBottle != null) placeables[i].counterBottle.SetActive((placedMask & (1 << i)) != 0);

        ResetMixture();
        if (finishedPickup != null) finishedPickup.SetActive(false);
        if (complete == 1)
        {
            IsComplete = true;
            if (flask != null) flask.gameObject.SetActive(false);
            if (finishedPickup != null) finishedPickup.SetActive(true); // alındıysa Pickup.Start kendini yok eder
        }
    }

    private void Start()
    {
        if (IsComplete) onRestored?.Invoke();
    }

    private void Save() => PuzzleMemory.Save(memoryKey, new[] { IsComplete ? 1 : 0, placedMask });

    // ---------------------------------------------------------------- Dökme

    public void Pour(MixingBottle bottle)
    {
        if (IsBusy || IsComplete || bottle == null || flask == null) return;
        StartCoroutine(PourRoutine(bottle));
    }

    private IEnumerator PourRoutine(MixingBottle bottle)
    {
        busy++;
        Transform b = bottle.transform;
        Vector3 restPos = b.position;
        Quaternion restRot = b.rotation;
        float h = bottle.Height;
        Vector3 mouthLocal = Quaternion.Inverse(restRot) * Vector3.up * h;

        Vector3 flaskMouth = FlaskMouth();
        Vector3 side = restPos - flaskMouth;
        side.y = 0f;
        side = side.sqrMagnitude < 1e-4f ? -transform.right : side.normalized;
        Quaternion tilted = Quaternion.AngleAxis(118f, Vector3.Cross(Vector3.up, -side).normalized) * restRot;
        Vector3 pourMouth = flaskMouth + Vector3.up * 0.05f + side * 0.015f;
        Vector3 pourPos = pourMouth - tilted * mouthLocal;
        Vector3 liftPos = restPos + Vector3.up * 0.12f;

        // Kalkar, kabın üstüne gelip eğilir
        yield return Tween(liftDuration, t => b.position = Vector3.Lerp(restPos, liftPos, Smooth(t)));
        yield return Tween(moveDuration, t =>
        {
            float e = Smooth(t);
            b.position = Vector3.Lerp(liftPos, pourPos, e) + Vector3.up * (0.06f * Mathf.Sin(e * Mathf.PI));
            b.rotation = Quaternion.Slerp(restRot, tilted, e);
        });

        // Akar; kaptaki sıvı yükselir, renk karışır
        Play(pourSound, flaskMouth, SoundIds.BottlePour);
        doses++;
        bool wasEmpty = doses == 1;
        Color from = mixColor;
        Color to = wasEmpty ? bottle.liquidColor : Color.Lerp(mixColor, bottle.liquidColor, 1f / doses);
        if (IsRuined) to = Color.Lerp(to, ruinedColor, 0.85f);
        float fromLevel = level;
        float toLevel = Mathf.Clamp01((float)doses / Mathf.Max(totalDoses, 1));
        SetStream(true, bottle.liquidColor);
        yield return Tween(pourDuration, t =>
        {
            Vector3 tip = b.position + b.rotation * mouthLocal;
            Vector3 surface = flask.position + Vector3.up * SurfaceHeight(Mathf.Lerp(fromLevel, toLevel, t));
            PlaceStream(tip, surface, Mathf.Sin(Mathf.Clamp01(t * 1.2f) * Mathf.PI) * 0.6f + 0.4f);
            level = Mathf.Lerp(fromLevel, toLevel, t);
            mixColor = wasEmpty ? to : Color.Lerp(from, to, t);
            ApplyLiquid();
        });
        SetStream(false, Color.clear);

        // Geri döner
        yield return Tween(moveDuration, t =>
        {
            float e = Smooth(t);
            b.position = Vector3.Lerp(pourPos, liftPos, e) + Vector3.up * (0.06f * Mathf.Sin(e * Mathf.PI));
            b.rotation = Quaternion.Slerp(tilted, restRot, e);
        });
        yield return Tween(liftDuration, t => b.position = Vector3.Lerp(liftPos, restPos, Smooth(t)));
        b.SetPositionAndRotation(restPos, restRot);

        busy--;
        if (!IsRuined) yield return Evaluate(bottle.liquidId);
    }

    // Tarife göre dökülen dozu say; uymuyorsa karışım bozulur
    private IEnumerator Evaluate(string liquid)
    {
        if (stepIndex >= steps.Length) { yield return Ruin(); yield break; }
        MixStep s = steps[stepIndex];
        int need = Need(s, liquid);
        poured.TryGetValue(liquid, out int have);
        if (have >= need) { yield return Ruin(); yield break; }
        poured[liquid] = have + 1;
        yield return TryAdvance();
    }

    private IEnumerator TryAdvance()
    {
        MixStep s = steps[stepIndex];
        if (!PoursComplete(s) || stirs < s.stirs) yield break;

        stepIndex++;
        poured.Clear();
        stirs = 0;
        if (stepIndex >= steps.Length)
        {
            yield return CompleteRoutine();
            yield break;
        }
        onStepCompleted?.Invoke();
        yield return Pulse(new Color(0.8f, 1f, 0.9f), 0.35f);
    }

    private static int Need(MixStep s, string liquid)
    {
        int n = 0;
        foreach (Dose d in s.pours) if (d.liquid == liquid) n += d.count;
        return n;
    }

    private bool PoursComplete(MixStep s)
    {
        foreach (Dose d in s.pours)
        {
            poured.TryGetValue(d.liquid, out int have);
            if (have < d.count) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- Kap

    public void ClickFlask()
    {
        if (IsBusy || IsComplete) return;
        if (doses == 0) { StartCoroutine(Nudge()); return; }
        if (IsRuined) { StartCoroutine(Drain()); return; }
        StartCoroutine(StirRoutine());
    }

    private IEnumerator StirRoutine()
    {
        busy++;
        Play(stirSound, flask.position, SoundIds.Stir);

        // Cam çubuk kabın ağzının üstünde belirir, boyundan içeri iner, boyun noktası etrafında koni çizerek
        // döner (ucu dipte daire çizer), sıvı da aynı yönde döner; sonra çıkıp kaybolur.
        Vector3 neck = FlaskMouth() - Vector3.up * 0.035f;
        const float above = 0.13f, below = 0.21f, len = above + below, tiltMax = 13f;
        Vector3 ps = flask.lossyScale;
        Vector3 rodScale = new Vector3(0.012f / ps.x, len * 0.5f / ps.y, 0.012f / ps.z);
        float lift = 0.2f;

        void PoseRod(Vector3 axis, float raise, float scale)
        {
            if (stirRod == null) return;
            stirRod.SetPositionAndRotation(neck + axis * ((above - below) * 0.5f) + Vector3.up * raise,
                Quaternion.FromToRotation(Vector3.up, axis));
            stirRod.localScale = rodScale * scale;
        }

        if (stirRod != null) stirRod.gameObject.SetActive(true);
        yield return Tween(0.18f, t => PoseRod(Vector3.up, lift, Smooth(t)));
        yield return Tween(0.3f, t => PoseRod(Vector3.up, lift * (1f - Smooth(t)), 1f));

        Color baseColor = mixColor;
        yield return Tween(stirDuration, t =>
        {
            float a = t * Mathf.PI * 2f;
            float env = Mathf.Clamp01(t * 5f) * Mathf.Clamp01((1f - t) * 5f);
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            // Çubuğun alt ucu dir yönüne gider: eksen üstte -dir'e yatar
            Vector3 axis = Quaternion.AngleAxis(-tiltMax * env, Vector3.Cross(Vector3.up, dir)) * Vector3.up;
            PoseRod(axis, 0f, 1f);
            if (slosh != null) slosh.extraTilt = new Vector2(dir.x, dir.z) * (0.45f * env);
            ApplyLiquid(Color.Lerp(baseColor, Color.white, 0.6f) * (0.35f * env * (0.5f + 0.5f * Mathf.Sin(a * 3f))));
        });
        if (slosh != null) slosh.extraTilt = Vector2.zero;
        ApplyLiquid();

        yield return Tween(0.3f, t => PoseRod(Vector3.up, lift * Smooth(t), 1f));
        yield return Tween(0.15f, t => PoseRod(Vector3.up, lift, 1f - t));
        if (stirRod != null) stirRod.gameObject.SetActive(false);
        busy--;

        // Yalnız dökme bitmiş ve karıştırma bekleyen adımda sayılır; başka zaman zararsız
        if (stepIndex < steps.Length && PoursComplete(steps[stepIndex]) && stirs < steps[stepIndex].stirs)
        {
            stirs++;
            busy++;
            yield return TryAdvance();
            busy--;
        }
    }

    private IEnumerator Ruin()
    {
        busy++;
        IsRuined = true;
        Sfx.Play(ruinSound, SoundIds.Denied, flask.position);
        onRuined?.Invoke();
        Color from = mixColor;
        Vector3 rest = flask.localPosition;
        yield return Tween(0.7f, t =>
        {
            mixColor = Color.Lerp(from, ruinedColor, t);
            ApplyLiquid();
            flask.localPosition = rest + Vector3.right * (Mathf.Sin(t * 40f) * 0.003f * (1f - t));
        });
        flask.localPosition = rest;
        busy--;
    }

    private IEnumerator Drain()
    {
        busy++;
        Play(drainSound, flask.position);
        float from = level;
        yield return Tween(0.8f, t =>
        {
            level = Mathf.Lerp(from, 0f, t * t);
            ApplyLiquid();
        });
        ResetMixture();
        busy--;
    }

    private IEnumerator Nudge()
    {
        busy++;
        Vector3 rest = flask.localPosition;
        yield return Tween(0.25f, t => flask.localPosition = rest + Vector3.up * (0.006f * Mathf.Sin(t * Mathf.PI)));
        flask.localPosition = rest;
        busy--;
    }

    private IEnumerator CompleteRoutine()
    {
        busy++;
        IsComplete = true;
        Save();
        Play(successSound, flask.position);

        // Tepkime: renk sonuç rengine döner, parlar, kap biraz titrer
        Color from = mixColor;
        Vector3 rest = flask.localPosition;
        yield return Tween(1.2f, t =>
        {
            mixColor = Color.Lerp(from, finishedColor, Smooth(t));
            ApplyLiquid(Color.Lerp(Color.black, finishedColor * 1.5f, Mathf.Sin(t * Mathf.PI)));
            flask.localPosition = rest + new Vector3(Mathf.Sin(t * 50f), 0f, Mathf.Cos(t * 43f)) * (0.002f * Mathf.Sin(t * Mathf.PI));
        });
        flask.localPosition = rest;

        if (finishedPickup != null)
        {
            finishedPickup.transform.SetPositionAndRotation(flask.position, flask.rotation);
            finishedPickup.SetActive(true);
            flask.gameObject.SetActive(false);
        }
        busy--;
        Sfx.Solved();
        onCompleted?.Invoke();
    }

    private IEnumerator Pulse(Color rim, float duration)
    {
        yield return Tween(duration, t => ApplyLiquid(rim * Mathf.Sin(t * Mathf.PI)));
        ApplyLiquid();
    }

    private void ResetMixture()
    {
        stepIndex = 0;
        stirs = 0;
        doses = 0;
        poured.Clear();
        IsRuined = false;
        level = 0f;
        mixColor = Color.white;
        ApplyLiquid();
    }

    // ---------------------------------------------------------------- Sıvı görseli

    private float SurfaceHeight(float k)
    {
        if (flaskLiquid == null) return 0.05f;
        float y = Mathf.Lerp(liquidEmptyY, liquidFullY, k);
        return flaskLiquid.transform.TransformVector(Vector3.up * y).y;
    }

    private void ApplyLiquid() => ApplyLiquid(Color.black);

    private void ApplyLiquid(Color rim)
    {
        if (flaskLiquid == null) return;
        flaskLiquid.enabled = level > 0.001f;
        if (slosh != null)
            slosh.surfaceCenter = new Vector3(slosh.surfaceCenter.x, Mathf.Lerp(liquidEmptyY, liquidFullY, level), slosh.surfaceCenter.z);
        flaskLiquid.GetPropertyBlock(block);
        block.SetColor(ColorId, mixColor);
        block.SetColor(SurfaceId, Color.Lerp(mixColor, Color.white, 0.3f));
        block.SetColor(RimId, Color.Lerp(mixColor, Color.white, 0.5f) + rim);
        flaskLiquid.SetPropertyBlock(block);
    }

    private Vector3 FlaskMouth()
    {
        Bounds b = new Bounds(flask.position, Vector3.zero);
        bool has = false;
        foreach (Renderer r in flask.GetComponentsInChildren<Renderer>())
        {
            if (r == flaskLiquid) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return new Vector3(flask.position.x, b.max.y, flask.position.z);
    }

    // ---------------------------------------------------------------- Akış

    private void BuildStream()
    {
        if (streamMaterial == null) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Akis";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, false);
        streamRenderer = go.GetComponent<Renderer>();
        streamRenderer.sharedMaterial = streamMaterial;
        streamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        stream = go.transform;
        go.SetActive(false);
    }

    private void SetStream(bool on, Color c)
    {
        if (stream == null) return;
        stream.gameObject.SetActive(on);
        if (!on) return;
        streamRenderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        streamRenderer.SetPropertyBlock(block);
    }

    private void PlaceStream(Vector3 from, Vector3 to, float thickness)
    {
        if (stream == null) return;
        Vector3 d = to - from;
        float len = d.magnitude;
        if (len < 0.001f) return;
        stream.position = from + d * 0.5f;
        stream.rotation = Quaternion.FromToRotation(Vector3.up, d / len);
        float w = 0.013f * thickness;
        Vector3 ps = transform.lossyScale;
        stream.localScale = new Vector3(w / ps.x, len * 0.5f / ps.y, w / ps.z);
    }

    // ---------------------------------------------------------------- Envanterden şişe

    public bool CanAcceptItem(InventoryItem item)
    {
        if (item == null || IsBusy) return false;
        return PlaceableIndex(item.Id) >= 0;
    }

    public void AcceptItem(InventoryItem item)
    {
        int i = PlaceableIndex(item?.Id);
        if (i < 0 || IsBusy) return;
        placedMask |= 1 << i;
        Save();
        Inventory.Instance.Remove(item);
        StartCoroutine(PlaceRoutine(placeables[i].counterBottle));
    }

    private int PlaceableIndex(string id)
    {
        if (placeables == null || string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < placeables.Length; i++)
            if (placeables[i].itemId == id && (placedMask & (1 << i)) == 0 && placeables[i].counterBottle != null) return i;
        return -1;
    }

    private IEnumerator PlaceRoutine(GameObject bottle)
    {
        busy++;
        CameraRig rig = CameraRig.Instance;
        if (counterView != null && rig != null && rig.Current != counterView)
        {
            for (float t = 0f; t < 5f && rig.Current != counterView; t += Time.deltaTime)
            {
                rig.GoTo(counterView);
                if (rig.Current != counterView) yield return null;
            }
            for (float t = 0f; t < 3f && !rig.HasArrived(counterView); t += Time.deltaTime) yield return null;
        }

        Transform b = bottle.transform;
        Vector3 rest = b.position;
        Vector3 scale = b.localScale;
        Vector3 high = rest + Vector3.up * 0.25f;
        b.position = high;
        b.localScale = Vector3.zero;
        bottle.SetActive(true);
        yield return Tween(0.3f, t => b.localScale = scale * Smooth(t));
        yield return Tween(0.45f, t => b.position = Vector3.Lerp(high, rest, t * t));
        Vector3 squash = new Vector3(1.06f, 0.92f, 1.06f);
        yield return Tween(0.18f, t => b.localScale = Vector3.Scale(scale, Vector3.Lerp(squash, Vector3.one, t)));
        b.position = rest;
        b.localScale = scale;
        busy--;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private void Play(AudioClip clip, Vector3 at, string fallback = null) => Sfx.Play(clip, fallback, at);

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
}
