using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Kart okuyuculu bilgisayar kasası: sadece erişim kartı takılınca açılır. Envanterden <see cref="cardItemId"/>
/// eşyası kasaya bırakılınca (kamera <see cref="focusView"/>'de değilse önce oraya gider) kart ağzın önünde belirir,
/// ağza girer, okuyucu LED'i sarı yanıp söner (okuma), yeşile döner, kart içeri çekilip kaybolur (envanterden silinir);
/// ardından güç ışıkları yanar ve <see cref="monitors"/> sırayla açılır. Kartsızken kasaya tıklamak güç düğmesine basar,
/// okuyucu LED'i kırmızı yanıp söner (kasa açılmaz). Açık durumu <see cref="PuzzleMemory"/>'de; odaya dönünce kasa ve
/// ekranlar açık başlar.
/// Kurulum: <c>Hospital Escape &gt; Bulmaca &gt; Bilgisayar Kasası Prefab'ını Kur</c> (ComputerCaseBuilder).
/// <see cref="slot"/>'un yerel +Z'si kasanın dışına bakar, orijini kart ağzının ön yüzünün ortasıdır.
/// </summary>
[DisallowMultipleComponent]
public class ComputerCase : Interactable, IItemDropTarget, IBusyMechanism
{
    [Header("Kart")]
    [Tooltip("Kasayı açan kartın kimliği (Pickup.itemId).")]
    public string cardItemId = "kart_terminal";

    [Tooltip("Kartın ağza önce giren ucu, kartın kendi yerel ekseninde (Card_Terminal: çipli uç, -X).")]
    public Vector3 cardInsertAxis = Vector3.left;

    [Tooltip("Kartın ön yüzünün yönü, kendi yerel ekseninde (kartlar düz yatar: +Y). Takılırken yukarı bakar.")]
    public Vector3 cardUpAxis = Vector3.up;

    [Tooltip("Kart ağzı: orijin ağzın ön yüzünün ortası, yerel +Z kasanın dışına bakar.")]
    public Transform slot;

    [Header("Parçalar")]
    [Tooltip("Kart okuyucunun LED'i (bekleme: kırmızı, okuma: sarı, kabul: yeşil).")]
    public Renderer readerLed;

    [Tooltip("Kasa açılınca yanan ışıklar (güç düğmesi halkası, ön şeritler).")]
    public Renderer[] powerLights;

    [Tooltip("Açıkken rastgele yanıp sönen disk LED'i.")]
    public Renderer diskLed;

    [Tooltip("Güç düğmesi; kartsız tıklanınca içeri basılır (yerel -Z).")]
    public Transform powerButton;

    [Tooltip("Kasa açılınca sırayla açılan ekranlar.")]
    public MonitorScreen[] monitors;

    [Tooltip("Kart takıldığında kamera bu görünüşte değilse önce buraya gider (kasanın yakın planı).")]
    public CameraView focusView;

    [Header("Renkler")]
    [ColorUsage(false, true)] public Color readerIdleColor = new Color(1.6f, 0.05f, 0.03f);
    [ColorUsage(false, true)] public Color readerBusyColor = new Color(2.0f, 1.1f, 0.05f);
    [ColorUsage(false, true)] public Color readerOkColor = new Color(0.1f, 2.2f, 0.25f);
    [ColorUsage(false, true)] public Color powerColor = new Color(0.2f, 1.2f, 2.4f);
    [ColorUsage(false, true)] public Color diskColor = new Color(2.2f, 0.9f, 0.1f);

    [Header("Animasyon")]
    [Tooltip("Kartın ağzın önünde belirdiği uzaklık (metre).")]
    public float approachDistance = 0.08f;
    public float appearDuration = 0.25f;
    [Tooltip("Kartın ağza yarıya kadar girme süresi (sn).")]
    public float insertDuration = 0.6f;
    [Tooltip("Okuyucunun kartı okuma süresi (sn).")]
    public float readDuration = 0.8f;
    [Tooltip("Kartın içeri çekilip kaybolma süresi (sn).")]
    public float swallowDuration = 0.35f;
    [Tooltip("Kart yutulduktan sonra güç ışıklarına kadar bekleme (sn).")]
    public float powerDelay = 0.35f;
    [Tooltip("İlk ekranın açılmasından önceki bekleme ve ekranlar arası gecikme (sn).")]
    public float firstMonitorDelay = 0.5f;
    public float monitorStagger = 0.3f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip insertSound;
    public AudioClip acceptSound;
    public AudioClip deniedSound;
    public AudioClip bootSound;
    [Tooltip("Açılırken döngüde çalan fan uğultusu; ekranlar açıldıktan sonra açılış sesiyle birlikte söner.")]
    public AudioClip humLoop;
    [Tooltip("Son ekran açıldıktan sonra bilgisayar sesinin yavaşça kısılıp susma süresi (sn).")]
    public float soundFadeTime = 3.5f;
    private SfxHandle humSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Kart kabul edilip kasa açıldığında.")]
    public UnityEvent onPoweredOn;
    [Tooltip("Odaya dönüldüğünde kasa zaten açıksa.")]
    public UnityEvent onRestored;

    [Header("Elektrik")]
    [Tooltip("Açıksa tesis elektriği (sigorta + jeneratör, FacilityPower) gelmeden kasa çalışmaz: tıklamak ve kart takmak yalnız üstte 'Elektrik yok' bildirimi gösterir, kart envanterde kalır.")]
    public bool requireFacilityPower = true;

    public bool IsOn { get; private set; }
    public bool IsBusy { get; private set; }

    public override bool CanInteract => !IsOn && !IsBusy && base.CanInteract;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private string memoryKey;
    private MaterialPropertyBlock block;
    private Transform mountedCard;
    private Coroutine denied;
    private Vector3 buttonRest;
    private float nextDiskSwitch;
    private bool diskOn;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (powerButton != null) buttonRest = powerButton.localPosition;
        SetLed(readerLed, readerIdleColor * 0.6f);
        SetPowerLights(0f);
        SetLed(diskLed, Color.black);
    }

    private void Start()
    {
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length == 0 || state[0] != 1) return;

        IsOn = true;
        SetLed(readerLed, readerOkColor);
        SetPowerLights(1f);
        foreach (MonitorScreen m in monitors)
            if (m != null) m.SetOnInstant(true);
        onRestored?.Invoke(); // açık bilgisayar sessizdir (ses yalnız açılışta)
    }

    private void Update()
    {
        if (!IsOn || diskLed == null || Time.time < nextDiskSwitch) return;
        diskOn = !diskOn;
        SetLed(diskLed, diskOn ? diskColor : Color.black);
        nextDiskSwitch = Time.time + (diskOn ? Random.Range(0.03f, 0.15f) : Random.Range(0.05f, 1.2f));
    }

    // ---------------------------------------------------------------- Kartsız tıklama

    public override void Interact()
    {
        if (IsOn || IsBusy) return;
        if (requireFacilityPower && !PowerNotice.Require()) return;
        Play(deniedSound, SoundIds.Denied);
        if (denied != null) StopCoroutine(denied);
        denied = StartCoroutine(Denied());
    }

    // Güç düğmesi basılır ama bir şey olmaz; okuyucu LED'i kart ister gibi yanıp söner
    private IEnumerator Denied()
    {
        if (powerButton != null)
        {
            Vector3 pressed = buttonRest + Vector3.back * 0.003f / Mathf.Max(powerButton.lossyScale.z, 0.0001f);
            yield return Tween(0.08f, t => powerButton.localPosition = Vector3.Lerp(buttonRest, pressed, t));
            yield return Tween(0.12f, t => powerButton.localPosition = Vector3.Lerp(pressed, buttonRest, t));
        }
        for (int i = 0; i < 3; i++)
        {
            SetLed(readerLed, readerIdleColor * 1.8f);
            yield return new WaitForSeconds(0.12f);
            SetLed(readerLed, Color.black);
            yield return new WaitForSeconds(0.1f);
        }
        SetLed(readerLed, readerIdleColor * 0.6f);
        denied = null;
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsOn && !IsBusy && slot != null && item != null && item.Source != null && item.Id == cardItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        if (requireFacilityPower && !PowerNotice.Require()) return; // kart envanterde kalır

        // Görsel kopya alınır, asıl kart envanterden silinir (Remove kaynağı yok eder)
        MountCard(item.Source.VisualRoot);
        Inventory.Instance.Remove(item);

        IsBusy = true;
        IsOn = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        if (denied != null) { StopCoroutine(denied); denied = null; }
        if (powerButton != null) powerButton.localPosition = buttonRest;
        mountedCard.gameObject.SetActive(false);
        StartCoroutine(InsertSequence());
    }

    // ---------------------------------------------------------------- Ana akış

    private IEnumerator InsertSequence()
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        // Kartın ağza giren ucundan merkezine uzaklık (slot uzayında)
        float half = HalfLength(mountedCard);
        float k = 1f / Mathf.Max(slot.lossyScale.z, 0.0001f);
        Vector3 touch = Vector3.forward * (half * k);                              // uç ağza değiyor
        Vector3 start = touch + Vector3.forward * (approachDistance * k);
        Vector3 half_in = touch + Vector3.back * (half * 1.1f * k);                // yarısından biraz fazlası içeride
        Vector3 gone = Vector3.back * ((half + 0.01f) * k);                        // tamamen içeride
        Vector3 scale = mountedCard.localScale;

        // Ağzın önünde belirir
        mountedCard.localPosition = start;
        mountedCard.localScale = Vector3.zero;
        mountedCard.gameObject.SetActive(true);
        yield return Tween(appearDuration, t => mountedCard.localScale = scale * Smooth(t));

        // Ağza girer: hızlı başlar, ağızda yavaşlar
        Play(insertSound, SoundIds.CardSwipe);
        yield return Tween(insertDuration, t =>
        {
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            mountedCard.localPosition = Vector3.LerpUnclamped(start, half_in, e);
        });

        // Okuma: LED sarı yanıp söner, kart hafifçe titrer
        for (float t = 0f; t < readDuration; t += Time.deltaTime)
        {
            SetLed(readerLed, Mathf.Repeat(t, 0.2f) < 0.1f ? readerBusyColor : Color.black);
            mountedCard.localPosition = half_in + Vector3.right * (Mathf.Sin(t * 90f) * 0.0006f * k);
            yield return null;
        }
        mountedCard.localPosition = half_in;

        // Kabul: LED yeşil, kart içeri çekilir
        SetLed(readerLed, readerOkColor);
        Play(acceptSound, SoundIds.Accept);
        yield return Tween(swallowDuration, t =>
            mountedCard.localPosition = Vector3.Lerp(half_in, gone, t * t));
        Destroy(mountedCard.gameObject);
        mountedCard = null;

        // Açılış
        yield return new WaitForSeconds(powerDelay);
        SfxHandle boot = Sfx.Play(bootSound, SoundIds.PcBoot, transform.position);
        yield return Tween(0.4f, t => SetPowerLights(t));
        StartHum();
        for (int i = 0; i < monitors.Length; i++)
            if (monitors[i] != null) monitors[i].PowerOn(firstMonitorDelay + i * monitorStagger);

        IsBusy = false;
        onPoweredOn?.Invoke();

        // Ekranlar geldikten sonra bilgisayarın sesi yavaş yavaş kesilir
        yield return new WaitForSeconds(firstMonitorDelay + Mathf.Max(0, monitors.Length - 1) * monitorStagger + 0.6f);
        boot.Stop(soundFadeTime);
        humSound.Stop(soundFadeTime);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private void MountCard(Transform source)
    {
        if (mountedCard != null) Destroy(mountedCard.gameObject);

        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject, slot, false);
        copy.name = "TakiliKart";
        StripToVisual(copy);

        mountedCard = copy.transform;
        Vector3 parentScale = slot.lossyScale;
        mountedCard.localScale = new Vector3(
            worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
        mountedCard.localRotation = AlignRotation(cardInsertAxis, cardUpAxis, Vector3.back, Vector3.up);
        mountedCard.localPosition = Vector3.zero;
        copy.SetActive(true);
    }

    // Kartın giriş ekseni boyunca yarı uzunluğu (dünya metresi)
    private float HalfLength(Transform card)
    {
        float half = 0.043f;
        MeshFilter mf = card.GetComponentInChildren<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Vector3 axis = cardInsertAxis.normalized;
            Vector3 ext = mf.sharedMesh.bounds.extents;
            float local = Mathf.Abs(axis.x) * ext.x + Mathf.Abs(axis.y) * ext.y + Mathf.Abs(axis.z) * ext.z;
            half = local * mf.transform.lossyScale.x;
        }
        return half;
    }

    private static void StripToVisual(GameObject go)
    {
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in go.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
    }

    private void SetPowerLights(float t)
    {
        if (powerLights == null) return;
        foreach (Renderer r in powerLights) SetLed(r, powerColor * t);
    }

    private void SetLed(Renderer r, Color emission)
    {
        if (r == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        r.GetPropertyBlock(block);
        block.SetColor(EmissionId, emission);
        float m = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
        Color baseColor = m > 0.001f ? new Color(emission.r / m, emission.g / m, emission.b / m) * 0.8f
                                     : new Color(0.05f, 0.05f, 0.05f);
        block.SetColor(BaseColorId, baseColor);
        r.SetPropertyBlock(block);
    }

    private void StartHum()
    {
        if (humSound.IsValid) return;
        humSound = humLoop != null
            ? Sfx.Loop(humLoop, transform.position, this, SoundCategory.Efekt, 0.4f, 1f)
            : Sfx.Loop(SoundIds.PcHum, transform.position, this, 1f, 1f);
    }

    // Klip boşsa bankadaki ortak ses (fallback) çalar
    private void Play(AudioClip clip, string fallback = null) => Sfx.Play(clip, fallback, transform.position);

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

    // a -> A ve b -> B olacak şekilde döndürme
    private static Quaternion AlignRotation(Vector3 a, Vector3 b, Vector3 A, Vector3 B)
    {
        Quaternion local = Quaternion.LookRotation(Vector3.Cross(b, a), a);
        Quaternion world = Quaternion.LookRotation(Vector3.Cross(B, A), A);
        return world * Quaternion.Inverse(local);
    }

    private void OnDrawGizmosSelected()
    {
        if (slot == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(slot.position, slot.position + slot.forward * approachDistance);
        Gizmos.DrawWireCube(slot.position, new Vector3(0.06f, 0.006f, 0.002f));
    }
}
