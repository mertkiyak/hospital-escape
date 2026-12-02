using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Scene09 Lazarus cihazının serum yuvası ve karanlık son. Envanterden <see cref="serumItemId"/> (Scene06 ısıtma dolabının
/// serumu) yuvaya bırakılınca: cihaz kalibre değilse (<see cref="puzzle"/> çözülmemiş) kamera konsola gider ve konsol
/// uyarır (güç yoksa kart ister, varsa <see cref="notReadyText"/>), serum envanterde kalır. Kalibreyse serumun
/// kopyası yuvanın üstünde belirip iner ve oturur, oyuncuya son bir kez sorulur (<see cref="confirmMessage"/>; vazgeçerse
/// tüp çıkar, serum envanterde kalır). Onaylarsa serum envanterden silinir, kamera <see cref="machineView"/>'e geçer: iç halka
/// (<see cref="innerRing"/>) hızlanarak döner, halka/bobin ışıkları (<see cref="glowRenderers"/>) titreyerek parlar, kask
/// (<see cref="helmet"/>) iner, ekran beyaza kesilir ve son ekranı (<see cref="endingId"/>) açılır.
/// Yuvaya serumsuz tıklamak yuvanın yakın planına (<see cref="slotView"/>) götürür.
/// <see cref="seatPoint"/>: tüpün oturduğu nokta, yerel +Y yukarı. Kökte tıklamayı engellemeyen trigger BoxCollider.
/// </summary>
[DisallowMultipleComponent]
public class LazarusSerumSlot : Interactable, IItemDropTarget, IBusyMechanism
{
    [Header("Serum")]
    public string serumItemId = "serum";
    [Tooltip("Takılan serumun görsel kopyasının boyu (metre); yuvaya sığsın diye ölçeklenir.")]
    public float serumHeight = 0.13f;
    [Tooltip("Serumun kendi yerel 'yukarı'sı (şişe: +Y).")]
    public Vector3 serumUpAxis = Vector3.up;

    [Header("Cihaz")]
    [Tooltip("Kadran bulmacası: çözülmeden cihaz çalışmaz.")]
    public SymbolDialPuzzle puzzle;
    [Tooltip("Cihaz kalibre değilken konsol ekranında yanan yazı.")]
    public string notReadyText = "KALİBRASYON YOK";
    public Transform seatPoint;
    [Tooltip("Dönen iç halka (pivotu halkanın ortasında, yerel Z dönme ekseni).")]
    public Transform innerRing;
    [Tooltip("Aşağı inen kask.")]
    public Transform helmet;
    public float helmetDrop = 0.12f;
    [Tooltip("Parlayan halka/bobin/ekran parçaları (malzemelerinin emisyonu çarpılır).")]
    public Renderer[] glowRenderers = new Renderer[0];
    [ColorUsage(false, true)] public Color surgeColor = new Color(1.6f, 1.2f, 2.6f);

    [Header("Görünüşler")]
    public CameraView slotView;
    public CameraView machineView;
    [Tooltip("Cihaz hazır değilken gidilen konsol görünüşü.")]
    public CameraView consoleView;

    [Header("Son")]
    public string endingId = Endings.Lazarus;
    [Tooltip("Serum takılınca, cihaz çalışmadan önce sorulan onay.")]
    public string confirmTitle = "LAZARUS";
    [TextArea] public string confirmMessage = "Lazarus'u son bir kez kullanmak istiyor musun?\nGeri dönüşü yok.";
    public string confirmLabel = "Bağlan";
    [Tooltip("Halkanın dönüp kaskın indiği süre (sn).")]
    public float surgeDuration = 4.5f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip insertSound;
    public AudioClip surgeSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onInserted;

    public bool IsBusy { get; private set; }

    public override bool CanInteract => !IsBusy && base.CanInteract;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private Color[] baseEmission;
    private MaterialPropertyBlock block;

    private bool Ready => puzzle == null || puzzle.Solved;

    private void Awake()
    {
        if (seatPoint == null) seatPoint = transform;
        block = new MaterialPropertyBlock();
        baseEmission = new Color[glowRenderers.Length];
        for (int i = 0; i < glowRenderers.Length; i++)
        {
            Material m = glowRenderers[i] != null ? glowRenderers[i].sharedMaterial : null;
            baseEmission[i] = m != null && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black;
        }
    }

    public override void Interact()
    {
        CameraRig rig = CameraRig.Instance;
        if (rig == null || slotView == null || rig.Current == slotView) return;
        if (rig.Current != null && !rig.Current.IsFocusView) slotView.back = rig.Current;
        rig.GoTo(slotView);
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item) =>
        !IsBusy && item != null && item.Source != null && item.Id == serumItemId;

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        // Tesis elektriği yoksa cihaz çalışmaz; serum envanterde kalır
        if (puzzle != null ? !puzzle.CheckFacilityPower() : !PowerNotice.Require()) return;
        if (!Ready)
        {
            StartCoroutine(NotReady());
            return;
        }
        // Serum ancak oyuncu onaylayınca envanterden silinir
        Transform serum = MakeVisualCopy(item.Source.VisualRoot);
        IsBusy = true;
        EndingScreen.CutsceneActive = true;
        StartCoroutine(Sequence(serum, item));
    }

    private IEnumerator NotReady()
    {
        IsBusy = true;
        yield return GoAndWait(consoleView);
        if (puzzle != null)
        {
            if (!puzzle.Powered) puzzle.NotifyUnpowered();
            else puzzle.FlashMessage(notReadyText);
        }
        IsBusy = false;
    }

    // ---------------------------------------------------------------- Ara sahne

    private IEnumerator Sequence(Transform serum, InventoryItem item)
    {
        yield return GoAndWait(slotView);

        // Tüp yuvanın üstünde belirir, iner, oturur
        Bounds b = WorldBoundsAtOrigin(serum);
        Vector3 bottomOffset = new Vector3(b.center.x, b.min.y, b.center.z); // pivot -> taban ortası
        Vector3 scale = serum.localScale;
        Vector3 seat = seatPoint.position - bottomOffset;
        Vector3 above = seat + Vector3.up * 0.22f;
        serum.position = above;
        serum.localScale = Vector3.zero;
        serum.gameObject.SetActive(true);
        yield return Tween(0.3f, t => serum.localScale = scale * Smooth(t));
        yield return Tween(0.9f, t => serum.position = Vector3.Lerp(above, seat, Smooth(t)));
        Play(insertSound, SoundIds.BatteryClick);
        yield return new WaitForSeconds(0.5f);

        // Son bir kez sorulur; vazgeçilirse tüp yuvadan çıkar, serum envanterde kalır
        bool accepted = false;
        GameUI ui = GameUI.Ensure();
        ui.Confirm(confirmTitle, confirmMessage, confirmLabel, () => accepted = true);
        yield return null;
        while (GameUI.IsMenuOpen) yield return null;
        if (!accepted)
        {
            yield return Tween(0.6f, t =>
            {
                serum.position = Vector3.Lerp(seat, above, Smooth(t));
                serum.localScale = scale * (1f - Smooth(Mathf.Clamp01(t * 1.4f - 0.4f)));
            });
            Destroy(serum.gameObject);
            EndingScreen.CutsceneActive = false;
            IsBusy = false;
            yield break;
        }
        if (Inventory.Instance != null) Inventory.Instance.Remove(item);
        onInserted?.Invoke();
        yield return new WaitForSeconds(0.3f);

        // Cihaz uyanır
        yield return GoAndWait(machineView);
        Play(surgeSound, SoundIds.PowerOn);
        Vector3 helmetFrom = helmet != null ? helmet.localPosition : Vector3.zero;
        Vector3 helmetTo = helmet != null && helmet.parent != null
            ? helmetFrom + helmet.parent.InverseTransformVector(Vector3.down * helmetDrop)
            : helmetFrom + Vector3.down * helmetDrop;
        float spin = 0f;
        for (float t = 0f; t < surgeDuration; t += Time.deltaTime)
        {
            float k = t / surgeDuration;
            spin += Mathf.Lerp(30f, 900f, k * k) * Time.deltaTime;
            if (innerRing != null) innerRing.localRotation = Quaternion.AngleAxis(spin, Vector3.forward);
            if (helmet != null) helmet.localPosition = Vector3.Lerp(helmetFrom, helmetTo, Smooth(Mathf.Clamp01(k * 1.6f)));
            float flicker = Random.value < 0.15f + k * 0.3f ? Random.Range(0.2f, 0.6f) : 1f;
            SetGlow(Mathf.Lerp(1f, 4f, k) * flicker, k);
            yield return null;
        }

        IsBusy = false;
        EndingScreen.Show(endingId);
    }

    private void SetGlow(float mul, float surge)
    {
        for (int i = 0; i < glowRenderers.Length; i++)
        {
            Renderer r = glowRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionId, Color.Lerp(baseEmission[i], surgeColor, surge) * mul);
            r.SetPropertyBlock(block);
        }
    }

    // ---------------------------------------------------------------- Yardımcılar

    private Transform MakeVisualCopy(Transform source)
    {
        GameObject copy = Instantiate(source.gameObject);
        copy.name = "TakilanSerum";
        // Sıvının sallanması kalsın (SloshingLiquid), diğer davranışlar ve collider'lar gitsin
        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (!(mb is SloshingLiquid)) DestroyImmediate(mb);
        foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        foreach (Rigidbody rb in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
        Transform t = copy.transform;
        t.SetParent(null);
        t.rotation = Quaternion.FromToRotation(t.rotation * serumUpAxis.normalized, Vector3.up) * t.rotation;
        t.localScale = source.lossyScale;
        t.position = Vector3.zero;
        copy.SetActive(true);
        Bounds b = WorldBoundsAtOrigin(t);
        if (b.size.y > 0.0001f) t.localScale *= serumHeight / b.size.y;
        copy.SetActive(false);
        return t;
    }

    // Kök orijindeyken (konum sıfır) renderer sınırları: pivot -> sınır farkı
    private static Bounds WorldBoundsAtOrigin(Transform root)
    {
        Vector3 pos = root.position;
        root.position = Vector3.zero;
        bool any = false;
        var b = new Bounds();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Bounds rb = r.bounds;
            if (rb.size == Vector3.zero && r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                rb = TransformBounds(mf.sharedMesh.bounds, r.transform);
            if (!any) { b = rb; any = true; }
            else b.Encapsulate(rb);
        }
        root.position = pos;
        return b;
    }

    private static Bounds TransformBounds(Bounds local, Transform t)
    {
        var b = new Bounds(t.TransformPoint(local.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = local.center + Vector3.Scale(local.extents,
                new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            b.Encapsulate(t.TransformPoint(c));
        }
        return b;
    }

    private static IEnumerator GoAndWait(CameraView view, float timeout = 3f)
    {
        CameraRig rig = CameraRig.Instance;
        if (view == null || rig == null) yield break;
        for (float t = 0f; t < timeout && rig.Current != view; t += Time.deltaTime)
        {
            rig.GoTo(view);
            if (rig.Current != view) yield return null;
        }
        for (float t = 0f; t < timeout && !rig.HasArrived(view); t += Time.deltaTime) yield return null;
    }

    private void Play(AudioClip clip, string fallback) => Sfx.Play(clip, fallback, transform.position);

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

    private void OnDrawGizmosSelected()
    {
        Transform p = seatPoint != null ? seatPoint : transform;
        Gizmos.color = new Color(0.7f, 0.4f, 1f);
        Gizmos.DrawWireSphere(p.position, 0.02f);
        Gizmos.DrawLine(p.position, p.position + Vector3.up * serumHeight);
    }
}
