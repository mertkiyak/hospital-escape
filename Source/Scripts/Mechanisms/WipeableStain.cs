using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Yerdeki silinebilir leke (ör. jeneratörün altındaki yağ birikintisi). Envanterden <see cref="toolItemId"/>
/// (paspas) lekeye bırakılınca paspasın görsel kopyası lekenin üstünde belirir, yerde zikzak çizerek ileri geri
/// sürtülür; leke her geçişte küçülür ve kaybolur. Leke yarıya inince altından <see cref="revealObject"/> (ör. bir
/// talimat kâğıdı) çıkar. Paspas <see cref="consumeTool"/> açıksa sonunda envanterden silinir.
/// Durum <see cref="PuzzleMemory"/>'de; odaya dönünce leke yoktur, açığa çıkan nesne yerindedir (Pickup ise ve
/// toplandıysa kendi Start'ında yok olur).
/// Kurulum: bileşeni lekenin kendisine (renderer'lı düz mesh) ekle; açığa çıkacak nesneyi sahnede pasif bırakıp
/// <see cref="revealObject"/>'e ata. Lekede collider yoksa Awake'te ince bir trigger BoxCollider eklenir (trigger,
/// tıklamaları engellemez; bırakma hedefini InteractionController.PickDropTarget yine bulur).
/// </summary>
[DisallowMultipleComponent]
public class WipeableStain : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [Header("Alet")]
    [Tooltip("Lekeyi silen eşyanın kimliği (Pickup.itemId).")]
    public string toolItemId = "paspas";

    [Tooltip("Paspas sapının yere göre eğildiği yatay yön, paspasın kendi yerel ekseninde (warehouse_008: -X). " +
             "Silerken sap kameradan uzağa yatırılır: ekranda yukarı uzanır, başlığı ve lekeyi örtmez.")]
    public Vector3 toolLeanAxis = Vector3.left;

    [Tooltip("Silme bitince paspas envanterden silinsin mi?")]
    public bool consumeTool = true;

    [Header("Kamera (Opsiyonel)")]
    [Tooltip("Paspas bırakıldığında kamera bu görünüşte değilse önce buraya gider. Boşsa kamera yerinde kalır. " +
             "Paspasın sapı uzun: alçaktaki yakın plan kameralar sapı keser, oda görünüşü seçilmeli.")]
    public CameraView focusView;

    [Tooltip("Silme bitince kameranın gideceği görünüş (ör. açığa çıkan kâğıdı yakından göstermek için). Boşsa kalır.")]
    public CameraView afterView;

    [Header("Silme Hareketi")]
    [Tooltip("Paspasın sürtüldüğü alanın merkezi, lekenin sınır kutusu merkezine göre (dünya, metre). " +
             "Leke bir eşyanın altına uzanıyorsa paspas o eşyanın içine girmesin diye merkezi dışarı kaydır.")]
    public Vector3 sweepCenterOffset = Vector3.zero;

    [Tooltip("Ekranda yatay sürtme boyu (metre).")]
    public float sweepLength = 0.55f;

    [Tooltip("İlk ve son geçiş arasındaki mesafe, kameraya doğru (metre).")]
    public float sweepWidth = 0.35f;

    [Tooltip("Geçiş (sağa-sola sürtme) sayısı.")]
    [Min(1)] public int passes = 4;

    [Tooltip("Paspasın yerdeki hızı (metre/sn).")]
    public float sweepSpeed = 1.1f;

    [Tooltip("Sürterken sapın sağa sola sallanma açısı (derece).")]
    public float wobbleAngle = 7f;

    [Header("Açığa Çıkan Nesne")]
    [Tooltip("Leke silinince görünen nesne (sahnede pasif durmalı), ör. talimat kâğıdı.")]
    public GameObject revealObject;

    [Tooltip("Silmenin hangi noktasında (0-1) nesne belirsin.")]
    [Range(0f, 1f)] public float revealAt = 0.55f;

    [Header("Ses (Opsiyonel)")]
    [Tooltip("Her geçişin başında çalar.")]
    public AudioClip wipeSound;
    public AudioClip revealSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Leke tamamen silindiğinde.")]
    public UnityEvent onWiped;

    [Tooltip("Odaya dönüldüğünde leke zaten silinmişse.")]
    public UnityEvent onRestored;

    public bool IsWiped { get; private set; }
    public bool IsBusy { get; private set; }

    private string memoryKey;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (GetComponentInChildren<Collider>(true) == null) AddFlatTrigger();
    }

    private void Start()
    {
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length == 0 || state[0] != 1) return;

        IsWiped = true;
        if (revealObject != null) revealObject.SetActive(true);
        gameObject.SetActive(false);
        onRestored?.Invoke();
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsWiped && !IsBusy && item != null && item.Source != null && item.Id == toolItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        Transform tool = MakeVisualCopy(item.Source.VisualRoot);
        if (consumeTool) Inventory.Instance.Remove(item);

        IsBusy = true;
        IsWiped = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });

        StartCoroutine(WipeSequence(tool));
    }

    // ---------------------------------------------------------------- Ana akış

    private IEnumerator WipeSequence(Transform tool)
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        Camera cam = rig != null ? rig.GetComponent<Camera>() : Camera.main;
        Bounds stainBounds = WorldBounds(transform);
        float floorY = stainBounds.max.y + 0.002f;
        Vector3 center = stainBounds.center + sweepCenterOffset;
        center.y = floorY;

        // Ekranın sağı (u) ve kameraya doğru (v) yatay eksenler
        Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
        fwd = Vector3.ProjectOnPlane(fwd, Vector3.up);
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 u = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 toCam = -fwd;

        // Sap kameradan uzağa yatsın
        Vector3 lean = Vector3.ProjectOnPlane(toolLeanAxis, Vector3.up);
        if (lean.sqrMagnitude < 1e-4f) lean = Vector3.left;
        Quaternion baseRot = Quaternion.AngleAxis(Vector3.SignedAngle(lean, fwd, Vector3.up), Vector3.up);

        // Zikzak: her geçiş ekranda yatay, geçişler uzaktan yakına
        var points = new List<Vector3>();
        for (int i = 0; i < passes; i++)
        {
            float v = passes == 1 ? 0f : Mathf.Lerp(-sweepWidth * 0.5f, sweepWidth * 0.5f, i / (float)(passes - 1));
            float s = (i % 2 == 0) ? 1f : -1f;
            points.Add(center + toCam * v - u * (s * sweepLength * 0.5f));
            points.Add(center + toCam * v + u * (s * sweepLength * 0.5f));
        }
        float total = 0f;
        for (int i = 1; i < points.Count; i++) total += Vector3.Distance(points[i - 1], points[i]);
        total = Mathf.Max(total, 0.01f);

        // Paspas lekenin üstünde belirip yere iner
        Vector3 toolScale = tool.localScale;
        tool.SetPositionAndRotation(points[0] + Vector3.up * 0.12f, baseRot);
        tool.localScale = Vector3.zero;
        tool.gameObject.SetActive(true);
        yield return Tween(0.3f, t =>
        {
            float e = Smooth(t);
            tool.localScale = toolScale * e;
            tool.position = points[0] + Vector3.up * (0.12f * (1f - e));
        });

        Vector3 stainScale = transform.localScale;
        Vector3 stainPos = transform.position;
        Vector3 shrinkTo = new Vector3(center.x, stainPos.y, center.z);
        bool revealed = false;
        float travelled = 0f;

        for (int i = 1; i < points.Count; i++)
        {
            Vector3 a = points[i - 1], b = points[i];
            float dist = Vector3.Distance(a, b);
            if (dist < 1e-4f) continue;
            bool isPass = (i % 2) == 1;
            if (isPass) Sfx.Play(wipeSound, SoundIds.Mop, a);

            float start = travelled;
            float side = Vector3.Dot(b - a, u) >= 0f ? 1f : -1f;
            yield return Tween(dist / Mathf.Max(sweepSpeed, 0.05f), t =>
            {
                float e = isPass ? Mathf.SmoothStep(0f, 1f, t) : t;
                Quaternion wobble = Quaternion.AngleAxis(Mathf.Sin(t * Mathf.PI) * wobbleAngle * side, Vector3.up);
                tool.SetPositionAndRotation(Vector3.Lerp(a, b, e), wobble * baseRot);

                float k = Mathf.Clamp01((start + dist * e) / total);
                ApplyStain(stainPos, stainScale, shrinkTo, k);

                if (!revealed && k >= revealAt)
                {
                    revealed = true;
                    StartCoroutine(Reveal());
                }
            });
            travelled += dist;
        }

        // Leke tamamen gider, paspas kalkar
        ApplyStain(stainPos, stainScale, shrinkTo, 1f);
        if (!revealed) StartCoroutine(Reveal());
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;

        Vector3 lifted = tool.position;
        yield return Tween(0.25f, t => tool.position = lifted + Vector3.up * (0.1f * Smooth(t)));
        // Kopya küçülerek kaybolur (consumeTool kapalıysa asıl paspas envanterde durmaya devam eder)
        yield return Shrink(tool, WorldBounds(tool).center, 0.35f);
        Destroy(tool.gameObject);

        IsBusy = false;
        if (afterView != null && rig != null && rig.Current != afterView) rig.GoTo(afterView);
        onWiped?.Invoke();
        gameObject.SetActive(false);
    }

    // k = 0: leke tam, k = 1: yok. Leke sürtme alanının merkezine doğru küçülür (eşyanın altından çıkar)
    private void ApplyStain(Vector3 startPos, Vector3 startScale, Vector3 toward, float k)
    {
        float s = 1f - Mathf.SmoothStep(0f, 1f, k);
        transform.localScale = new Vector3(startScale.x * s, startScale.y, startScale.z * s);
        transform.position = Vector3.Lerp(toward, startPos, s);
    }

    private IEnumerator Reveal()
    {
        if (revealObject == null) yield break;
        if (revealSound != null) Sfx.Play(revealSound, revealObject.transform.position);

        Transform t = revealObject.transform;
        Vector3 scale = t.localScale;
        t.localScale = scale * 0.6f;
        revealObject.SetActive(true);
        yield return Tween(0.35f, k => t.localScale = scale * Mathf.Lerp(0.6f, 1f, Smooth(k)));
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static IEnumerator Shrink(Transform t, Vector3 around, float duration)
    {
        Vector3 startPos = t.position;
        Vector3 startScale = t.localScale;
        yield return Tween(duration, k =>
        {
            float s = 1f - k * k;
            t.position = around + (startPos - around) * s;
            t.localScale = startScale * s;
        });
    }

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

    private static Bounds WorldBounds(Transform root)
    {
        bool has = false;
        Bounds b = new Bounds(root.position, Vector3.zero);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // Envanterdeki (pasif) eşyanın sadece görselini taşıyan kopyası; sahnede pasif doğar
    private static Transform MakeVisualCopy(Transform source)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject);
        copy.name = "Paspas_Animasyon";
        copy.SetActive(false);

        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in copy.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }

        copy.transform.localScale = worldScale;
        return copy.transform;
    }

    // Düz lekenin üstünde birkaç cm yüksekliğinde trigger kutu
    private void AddFlatTrigger()
    {
        Bounds world = WorldBounds(transform);
        world.Expand(new Vector3(0f, 0.05f, 0f));
        world.center += Vector3.up * 0.02f;

        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = world.center + Vector3.Scale(world.extents, new Vector3(
                (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 l = transform.InverseTransformPoint(corner);
            min = Vector3.Min(min, l);
            max = Vector3.Max(max, l);
        }
        var box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = (min + max) * 0.5f;
        box.size = max - min;
    }
}
