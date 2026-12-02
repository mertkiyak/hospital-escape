using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Pil yuvası (LowPolyBatteryHolder). Envanterden <see cref="batteryItemIds"/>'deki bir pil yuvaya (ya da
/// <see cref="extraDropTargets"/>'a, ör. keypad'e) bırakılınca sıradaki boş göze takılır: pil gözün önünde eğik belirir,
/// eksi ucuyla yaya bastırır, yatıp beşiğe oturur, yay onu kontak plakasına iter. Pil envanterden silinir; gözde
/// görünen pil yuvanın kendi child'ıdır (<see cref="slots"/>'taki <c>visual</c>, başta pasif).
/// Bütün gözler dolunca yuvanın LED'i yeşil yanar, <see cref="keypadPower"/> açılır ve <see cref="onPowered"/> çalışır.
/// Durum (takılı pil sayısı) <see cref="PuzzleMemory"/>'de; odaya dönünce piller yerinde, keypad açık.
/// Kurulum: yuvanın kök nesnesine ekle (yerel +Z dışarı, pil ekseni yerel X, artı uç +X). Kökte tıklamayı
/// engellemeyen trigger BoxCollider olmalı (bırakma hedefi); ekstra hedeflere Awake'te ItemDropRelay eklenir.
/// </summary>
[DisallowMultipleComponent]
public class BatteryHolder : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [System.Serializable]
    public class Slot
    {
        [Tooltip("Gözde görünen pil (yuvanın child'ı, pivot pilin ortasında, ekseni yerel +Y, başta pasif).")]
        public Transform visual;

        [Tooltip("Gözün yayı (LowPolyBatteryHolder: Yay_1 / Yay_2). X'te tabanına doğru sıkıştırılır.")]
        public Transform spring;

        [Tooltip("Pil ekseninin geçtiği nokta (y, z), yuvanın yerel uzayında. x yok sayılır.")]
        public Vector2 axisYZ;
    }

    [Header("Piller")]
    [Tooltip("Kabul edilen eşyalar (Pickup.itemId).")]
    public string[] batteryItemIds = { "pil_1", "pil_2" };

    public Slot[] slots = new Slot[2];

    [Header("Yuva Ölçüleri (yerel, metre)")]
    [Tooltip("Pilin boyu (LowPolyBattery: 0.10).")]
    public float batteryLength = 0.10f;

    [Tooltip("Yayın tabanının x'i (LowPolyBatteryHolder: -0.056).")]
    public float springBaseX = -0.056f;

    [Tooltip("Yayın serbest boyu (LowPolyBatteryHolder: 0.012).")]
    public float springLength = 0.012f;

    [Tooltip("Takılı pilin eksi ucunun x'i (yay biraz sıkışık).")]
    public float restNegativeX = -0.046f;

    [Tooltip("Takarken yayın ne kadar bastırılacağı (metre).")]
    public float pressDepth = 0.0055f;

    [Header("Bağlantılar")]
    [Tooltip("Piller tamamlanınca açılan keypad.")]
    public KeypadPower keypadPower;

    [Tooltip("Durum ışığı (LowPolyBatteryHolder: Led). Boş: kapalı, eksik: sarı, tamam: yeşil.")]
    public Renderer statusLed;

    [Tooltip("Pil buraya bırakılınca da yuvaya takılır (ör. keypad'in kökü). Collider'ı child'larında olmalı.")]
    public GameObject[] extraDropTargets;

    [Tooltip("Pil bırakıldığında kamera bu görünüşte değilse önce buraya gider (ör. keypad'in yakın planı).")]
    public CameraView focusView;

    [Header("Animasyon")]
    [Tooltip("Pilin belirdiği yükseklik, gözün önünde (metre).")]
    public float approachLift = 0.06f;

    [Tooltip("Pilin başta eğik durduğu açı (derece); artı ucu dışarıda.")]
    public float approachTilt = 32f;

    public float appearDuration = 0.25f;
    public float pressDuration = 0.45f;
    public float seatDuration = 0.3f;
    public float releaseDuration = 0.2f;

    [Tooltip("Son pil takıldıktan sonra keypad açılmadan önceki bekleme (sn).")]
    public float powerDelay = 0.35f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip insertSound;
    public AudioClip clickSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Her pil takıldığında (animasyon bitince).")]
    public UnityEvent onBatteryInserted;

    [Tooltip("Bütün gözler dolunca.")]
    public UnityEvent onPowered;

    [Tooltip("Odaya dönüldüğünde gözler zaten doluysa.")]
    public UnityEvent onRestored;

    public int Filled { get; private set; }
    public bool IsFull => Filled >= slots.Length;
    public bool IsBusy => busy > 0;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    private string memoryKey;
    private int busy;
    private int reserved; // animasyonu süren pillerle birlikte dolu göz sayısı
    private MaterialPropertyBlock block;
    private Quaternion lieRotation; // pilin +Y'si yuvanın +X'ine

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        block = new MaterialPropertyBlock();
        lieRotation = Quaternion.AngleAxis(-90f, Vector3.forward);

        foreach (Slot s in slots)
        {
            if (s == null) continue;
            if (s.visual != null) s.visual.gameObject.SetActive(false);
            SetSpring(s, springBaseX + springLength);
        }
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

        // Kalıcı durum Awake'te uygulanır ki KeypadPower Start'ta keypad'i kapatmasın
        int count = 0;
        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0) count = Mathf.Clamp(state[0], 0, slots.Length);
        for (int i = 0; i < count; i++) SeatInstant(slots[i]);
        Filled = reserved = count;
        UpdateLed();
        if (IsFull)
        {
            if (keypadPower != null) keypadPower.PowerOn(true);
            onRestored?.Invoke();
        }
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        if (item == null || reserved >= slots.Length) return false;
        foreach (string id in batteryItemIds)
            if (item.Id == id) return true;
        return false;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        Slot slot = slots[reserved];
        reserved++;
        PuzzleMemory.Save(memoryKey, new[] { reserved });
        Inventory.Instance.Remove(item);
        StartCoroutine(InsertSequence(slot));
    }

    // ---------------------------------------------------------------- Animasyon

    private IEnumerator InsertSequence(Slot slot)
    {
        busy++;

        CameraRig rig = CameraRig.Instance;
        for (float t = 0f; t < 3f && CameraRig.IsBusy; t += Time.deltaTime) yield return null; // GoTo blend sırasında reddeder
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        Transform v = slot.visual;
        if (v == null) { busy--; yield break; }
        Vector3 scale = v.localScale;
        float touchX = springBaseX + springLength;      // yayın serbest ucu
        float startX = touchX - 0.003f;                 // eksi uç yayın biraz gerisinde başlar (eğik)
        float pressedX = restNegativeX - pressDepth;

        // Gözün önünde, eğik belirir
        Pose(slot, startX, approachLift, approachTilt);
        v.localScale = Vector3.zero;
        v.gameObject.SetActive(true);
        yield return Tween(appearDuration, t => v.localScale = scale * Smooth(t));

        // Eksi ucuyla gözün içine iner ve yayı bastırır
        Play(insertSound, SoundIds.BatteryInsert);
        yield return Tween(pressDuration, t =>
        {
            float e = Smooth(t);
            Pose(slot, Mathf.Lerp(startX, pressedX, e), Mathf.Lerp(approachLift, 0.004f, e), approachTilt);
        });

        // Yatıp beşiğe oturur (yay bastırılmış)
        yield return Tween(seatDuration, t =>
        {
            float e = t * t;
            Pose(slot, pressedX, Mathf.Lerp(0.004f, 0f, e), Mathf.Lerp(approachTilt, 0f, e));
        });

        // Yay pili kontak plakasına iter
        Play(clickSound, SoundIds.BatteryClick);
        yield return Tween(releaseDuration, t => Pose(slot, Mathf.LerpUnclamped(pressedX, restNegativeX, EaseOutBack(t)), 0f, 0f));
        Pose(slot, restNegativeX, 0f, 0f);

        Filled++;
        UpdateLed();
        onBatteryInserted?.Invoke();
        busy--;

        if (IsFull)
        {
            yield return new WaitForSeconds(powerDelay);
            if (keypadPower != null) keypadPower.PowerOn();
            onPowered?.Invoke();
        }
    }

    /// <summary>Pili eksi ucu negX'te, eksenden lift kadar dışarıda, artı ucu tilt derece dışarı kalkık konumlar.</summary>
    private void Pose(Slot slot, float negX, float lift, float tilt)
    {
        Quaternion tiltRot = Quaternion.AngleAxis(-tilt, Vector3.up); // +X ucu +Z'ye kalkar
        Vector3 axis = tiltRot * Vector3.right;
        Vector3 negEnd = new Vector3(negX, slot.axisYZ.x, slot.axisYZ.y + lift);
        slot.visual.localPosition = negEnd + axis * (batteryLength * 0.5f);
        slot.visual.localRotation = tiltRot * lieRotation;
        SetSpring(slot, Mathf.Min(negX, springBaseX + springLength));
    }

    private void SeatInstant(Slot slot)
    {
        if (slot == null || slot.visual == null) return;
        slot.visual.gameObject.SetActive(true);
        Pose(slot, restNegativeX, 0f, 0f);
    }

    // Yay tabanı sabit kalarak ucu tipX'e gelecek şekilde X'te ölçeklenir (yayın pivotu yuvanın pivotu)
    private void SetSpring(Slot slot, float tipX)
    {
        if (slot.spring == null) return;
        float s = Mathf.Clamp((tipX - springBaseX) / springLength, 0.2f, 1f);
        Vector3 ls = slot.spring.localScale;
        slot.spring.localScale = new Vector3(s, ls.y, ls.z);
        Vector3 lp = slot.spring.localPosition;
        slot.spring.localPosition = new Vector3(springBaseX * (1f - s), lp.y, lp.z);
    }

    private void UpdateLed()
    {
        if (statusLed == null) return;
        Color c = Filled <= 0 ? new Color(0.15f, 0.03f, 0.02f)
                : IsFull ? new Color(0.2f, 1f, 0.35f) : new Color(1f, 0.65f, 0.1f);
        float glow = Filled <= 0 ? 0f : 2f;
        statusLed.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(EmissionId, c * glow);
        statusLed.SetPropertyBlock(block);
    }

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

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.6f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private void OnDrawGizmosSelected()
    {
        if (slots == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;
        foreach (Slot s in slots)
        {
            if (s == null) continue;
            Vector3 a = new Vector3(restNegativeX, s.axisYZ.x, s.axisYZ.y);
            Gizmos.DrawLine(a, a + Vector3.right * batteryLength);
        }
    }
}
