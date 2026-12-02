using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Kapı yanındaki kaydırmalı kart okuyucu (LowPolyCardReader). Kapı (<see cref="door"/>) Awake'te kilitlenir; envanterden
/// <see cref="cardItemId"/> kartı okuyucuya ya da kapıya (Awake'te ItemDropRelay eklenir) bırakılınca kamera
/// <see cref="focusView"/>'de değilse önce oraya gider; kartın görsel kopyası yarığın üstünde, düzlemi duvara dik belirir,
/// bir kenarı yarığa girer, yukarıdan aşağı kayar (LED sarı yanıp söner), alttan çıkınca LED yeşile döner, kart küçülüp
/// kaybolur (envanterden silinir). Kapının kilidi açılır, kamera genel görünüşe (<see cref="returnView"/>, boşsa odak
/// görünüşünün 'Geri'si) döner, kapı ancak vardıktan sonra açılır (kapıda DoorSceneSwitch varsa sahne geçişi başlar).
/// Durum <see cref="PuzzleMemory"/>'de: odaya dönünce kapı kilitsiz, LED yeşil (<see cref="onRestored"/>).
/// Kartsız okuyucuya ya da kilitli kapıya tıklamak kamerayı okuyucuya götürür, LED kırmızı yanıp söner.
/// <see cref="slotPoint"/>: orijin yarığın üst-ön ağzı, yerel +Z duvardan dışarı, yerel +Y yukarı.
/// Kurulum: <c>Hospital Escape &gt; Bulmaca &gt; Seçili Kapıya Kart Okuyucu Ekle</c> (CardReaderBuilder).
/// </summary>
[DisallowMultipleComponent]
public class CardSwipeReader : Interactable, IItemDropTarget, IBusyMechanism
{
    [Header("Kart")]
    [Tooltip("Kapıyı açan kartın kimliği (Pickup.itemId).")]
    public string cardItemId = "kart_guvenlik";

    [Tooltip("Kartın kaydırılırken yukarı bakan ekseni, kendi yerel uzayında (dikey personel kartı: +Z, kartın üstü).")]
    public Vector3 cardUpAxis = Vector3.forward;

    [Tooltip("Kartın yarığa giren kenarının yönü, kendi yerel uzayında (personel kartı: +X ya da -X, kartın yanı).")]
    public Vector3 cardInsertAxis = Vector3.right;

    [Tooltip("Kartın ön yüzünün normali, kendi yerel uzayında (kartlar: +Y). Kart, ön yüzü kameraya bakacak tarafa çevrilir.")]
    public Vector3 cardFaceAxis = Vector3.up;

    [Header("Parçalar")]
    [Tooltip("Yarığın üst-ön ağzı: yerel +Z dışarı, +Y yukarı.")]
    public Transform slotPoint;

    [Tooltip("Yarığın boyu (metre, üst ağızdan alt ağza).")]
    public float slotLength = 0.11f;

    [Tooltip("Kartın yarığa giren kısmı (metre).")]
    public float insertDepth = 0.014f;

    [Tooltip("Durum LED'i (bekleme: kırmızı, okuma: sarı, kabul: yeşil).")]
    public Renderer statusLed;

    [Tooltip("Okuyucunun açtığı kapı (kanat). Awake'te kilitlenir.")]
    public OpenableDoor door;

    [Tooltip("Kart bunlara bırakılınca da okutulur (ör. kapı). Collider'ları kendilerinde ya da child'larında olmalı.")]
    public GameObject[] extraDropTargets;

    [Tooltip("Okutulurken kamera bu görünüşte değilse önce buraya gider (okuyucunun yakın planı).")]
    public CameraView focusView;

    [Tooltip("Kapı açılmadan önce kameranın döneceği genel görünüş. Boşsa odak görünüşünün 'Geri'si.")]
    public CameraView returnView;

    [Tooltip("Kabulden sonra kapı da açılsın (kapıda DoorSceneSwitch varsa sahne geçişi başlar).")]
    public bool openDoorOnAccept = true;

    [Header("Renkler")]
    [ColorUsage(false, true)] public Color idleColor = new Color(1.6f, 0.05f, 0.03f);
    [ColorUsage(false, true)] public Color busyColor = new Color(2.0f, 1.1f, 0.05f);
    [ColorUsage(false, true)] public Color okColor = new Color(0.1f, 2.2f, 0.25f);

    [Header("Gövde Rengi")]
    [Tooltip("Gövde, açtığı kartın rengine boyanır (renk cardItemId'den, bkz. CardColor). Kapalıysa ya da kart tanınmıyorsa customBodyColor kullanılır.")]
    public bool matchCardColor = true;

    [Tooltip("Kart rengi kullanılmadığında gövdenin rengi. Alfa 0 ise modelin kendi rengi (mor) kalır.")]
    public Color customBodyColor = new Color(0f, 0f, 0f, 0f);

    [Tooltip("Boyanacak gövde renderer'ı (modelin 'Govde'si). Boşsa child'lardan bulunur.")]
    public Renderer body;

    [Tooltip("Okuyucunun alt gövdesi başlığa göre bu kadar koyu (başlık tam kart rengi).")]
    [Range(0.3f, 1f)] public float lowerBodyShade = 0.78f;

    [Header("Animasyon")]
    [Tooltip("Kart yarığa girmeden önce ağzın ne kadar önünde belirir (metre).")]
    public float approachDistance = 0.05f;
    public float appearDuration = 0.25f;
    [Tooltip("Kartın yarığa girmesi (sn).")]
    public float insertDuration = 0.35f;
    [Tooltip("Kartın yukarıdan aşağı kayması (sn).")]
    public float swipeDuration = 0.8f;
    [Tooltip("Okuma sonrası LED yeşil yandıktan sonra bekleme (sn).")]
    public float acceptPause = 0.25f;
    public float vanishDuration = 0.35f;
    [Tooltip("Kart kaybolduktan sonra kameranın genel görünüşe dönmesine kadar bekleme (sn).")]
    public float openDelay = 0.3f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip swipeSound;
    public AudioClip acceptSound;
    public AudioClip deniedSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Kart kabul edilip kapının kilidi açıldığında.")]
    public UnityEvent onAccepted;
    [Tooltip("Odaya dönüldüğünde kart zaten okutulmuşsa (kapı kilitsiz).")]
    public UnityEvent onRestored;

    [Header("Elektrik")]
    [Tooltip("Açıksa tesis elektriği (sigorta + jeneratör, FacilityPower) gelmeden okuyucu çalışmaz: tıklamak ve kart bırakmak yalnız üstte 'Elektrik yok' bildirimi gösterir, kart envanterde kalır. Scene09 Lazarus konsolunun okuyucusunda açık.")]
    public bool requireFacilityPower = false;

    public bool IsUnlocked { get; private set; }
    public bool IsBusy { get; private set; }

    public override bool CanInteract => !IsUnlocked && !IsBusy && base.CanInteract;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private string memoryKey;
    private MaterialPropertyBlock block;
    private Coroutine denied;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (slotPoint == null) slotPoint = transform;

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0 && state[0] == 1)
            IsUnlocked = true;

        if (door != null)
        {
            door.SetLocked(!IsUnlocked);
            door.onLockedClick.AddListener(OnDoorLockedClick);
        }

        if (extraDropTargets != null)
            foreach (GameObject go in extraDropTargets)
            {
                if (go == null) continue;
                ItemDropRelay relay = go.GetComponent<ItemDropRelay>();
                if (relay == null) relay = go.AddComponent<ItemDropRelay>();
                relay.target = this;
            }

        SetLed(IsUnlocked ? okColor : idleColor * 0.6f);
        ApplyBodyColor();
    }

    private void OnValidate() => ApplyBodyColor();

    // ---------------------------------------------------------------- Gövde rengi

    /// <summary>
    /// Kartların ana renkleri (sRGB; Tools/generate_hospital_cards.py ile aynı: personel kartlarının seviye bandı,
    /// diğerlerinin kenar rengi). Yeni kart eklenirse buraya da eklenmeli.
    /// </summary>
    public static bool CardColor(string itemId, out Color color)
    {
        switch (itemId)
        {
            case "kart_reed":      color = Rgb(46, 160, 110); return true;  // Seviye-1, yeşil
            case "kart_lind":      color = Rgb(232, 168, 36); return true;  // Seviye-2, amber
            case "kart_guvenlik":  color = Rgb(200, 52, 52);  return true;  // Seviye-3 (Kessler), kırmızı
            case "kimlik_ashford": color = Rgb(49, 92, 78);   return true;  // müfettiş kimliği, koyu yeşil
            case "kart_terminal":  color = Rgb(38, 150, 150); return true;  // terminal kartı, camgöbeği
            case "kart_d07":       color = Rgb(186, 40, 44);  return true;  // hasta kartı, kırmızı
        }
        color = default;
        return false;
    }

    private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

    /// <summary>Gövdeyi kart rengine boyar (MaterialPropertyBlock; malzemeler ortak kalır). Kod alan değiştirirse çağrılmalı.</summary>
    public void ApplyBodyColor()
    {
        if (body == null)
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                if (r.name == "Govde") { body = r; break; }
        if (body == null) return;

        Color c = customBodyColor;
        bool paint = (matchCardColor && CardColor(cardItemId, out c)) || (c = customBodyColor).a > 0f;

        Material[] mats = body.sharedMaterials;
        var mpb = new MaterialPropertyBlock();
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            bool head = m != null && m.name.StartsWith("Kart_Basl");
            bool lower = m != null && m.name.StartsWith("Kart_Govde");
            if (!head && !lower) continue; // vidalar olduğu gibi
            if (!paint) { body.SetPropertyBlock(null, i); continue; }
            Color col = head ? c : new Color(c.r * lowerBodyShade, c.g * lowerBodyShade, c.b * lowerBodyShade, 1f);
            mpb.Clear();
            mpb.SetColor(BaseColorId, col);
            body.SetPropertyBlock(mpb, i);
        }
    }

    private void Start()
    {
        if (IsUnlocked) onRestored?.Invoke();
    }

    private void OnDestroy()
    {
        if (door != null) door.onLockedClick.RemoveListener(OnDoorLockedClick);
    }

    // ---------------------------------------------------------------- Kartsız tıklama

    public override void Interact() => Deny();

    private void OnDoorLockedClick() => Deny();

    /// <summary>Okuyucu kart ister: kamera okuyucuya gider, LED kırmızı yanıp söner.</summary>
    public void Deny()
    {
        if (IsUnlocked || IsBusy) return;
        if (requireFacilityPower && !PowerNotice.Require()) return;
        if (denied != null) StopCoroutine(denied);
        denied = StartCoroutine(DeniedBlink());
    }

    // Ses ve kırmızı LED kamera okuyucuya varınca (odaktayken) çalar, yolda değil
    private IEnumerator DeniedBlink()
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }
        Play(deniedSound, SoundIds.Denied);
        for (int i = 0; i < 3; i++)
        {
            SetLed(idleColor * 1.8f);
            yield return new WaitForSeconds(0.12f);
            SetLed(Color.black);
            yield return new WaitForSeconds(0.1f);
        }
        SetLed(idleColor * 0.6f);
        denied = null;
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsUnlocked && !IsBusy && item != null && item.Source != null && item.Id == cardItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        if (requireFacilityPower && !PowerNotice.Require()) return; // kart envanterde kalır

        // Görsel kopya alınır, asıl kart envanterden silinir (Remove kaynağı yok eder)
        Transform card = MakeVisualCopy(item.Source.VisualRoot, out Bounds localBounds);
        Inventory.Instance.Remove(item);

        IsBusy = true;
        IsUnlocked = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        if (denied != null) { StopCoroutine(denied); denied = null; }
        StartCoroutine(SwipeSequence(card, localBounds));
    }

    // ---------------------------------------------------------------- Ana akış

    private IEnumerator SwipeSequence(Transform card, Bounds lb)
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        // Kart: üstü dünyada yukarı, yarığa giren kenarı duvara (yarığın içine) doğru
        Vector3 up = slotPoint.up, fwd = slotPoint.forward;
        Vector3 cu = cardUpAxis.normalized, ci = cardInsertAxis.normalized;
        Quaternion rot = AlignRotation(ci, cu, -fwd, up);
        // Ön yüz kameraya dönük olsun: değilse kart öbür kenarıyla girer
        Vector3 eye = focusView != null ? focusView.transform.position
                    : (Camera.main != null ? Camera.main.transform.position : slotPoint.position + fwd);
        if (Vector3.Dot(rot * cardFaceAxis.normalized, eye - slotPoint.position) < 0f)
        {
            ci = -ci;
            rot = AlignRotation(ci, cu, -fwd, up);
        }
        Vector3 scale = card.localScale;

        // Kartın merkezinden yarığa giren kenarına ve üst kenarına uzaklık (ölçekli)
        Vector3 ext = Vector3.Scale(lb.extents, scale);
        Vector3 ctr = Vector3.Scale(lb.center, scale);
        float halfIn = Mathf.Abs(Vector3.Dot(ext, Abs(ci)));
        float halfUp = Mathf.Abs(Vector3.Dot(ext, Abs(cu)));
        Vector3 centerOffset = rot * ctr; // pivot -> kart merkezi

        // Kart merkezinin yolu: yarığın düzleminde, giren kenarı ağızdan insertDepth içeride
        Vector3 mouth = slotPoint.position;
        Vector3 inPlane = mouth - fwd * insertDepth + fwd * halfIn;
        Vector3 top = inPlane + up * (halfUp + 0.012f);
        Vector3 outside = top + fwd * approachDistance;
        Vector3 bottom = inPlane - up * (slotLength + halfUp + 0.008f);
        Quaternion startRot = rot * Quaternion.AngleAxis(-15f, cu);

        // Yarığın üstünde, önde belirir
        card.SetPositionAndRotation(outside - centerOffset, startRot);
        card.localScale = Vector3.zero;
        card.gameObject.SetActive(true);
        yield return Tween(appearDuration, t => card.localScale = scale * Smooth(t));

        // Yarığa girer (kenarı ağıza oturur)
        yield return Tween(insertDuration, t =>
        {
            float e = Smooth(t);
            Quaternion r = Quaternion.Slerp(startRot, rot, e);
            card.SetPositionAndRotation(Vector3.Lerp(outside, top, e) - r * ctr, r);
        });

        // Yukarıdan aşağı kayar; LED sarı yanıp söner
        Play(swipeSound, SoundIds.CardSwipe);
        float elapsed = 0f;
        yield return Tween(swipeDuration, t =>
        {
            elapsed += Time.deltaTime;
            float e = t * t * (3f - 2f * t);
            card.position = Vector3.Lerp(top, bottom, e) - centerOffset;
            SetLed(Mathf.Repeat(elapsed, 0.16f) < 0.08f ? busyColor : Color.black);
        });

        // Kabul: LED yeşil, kart küçülüp kaybolur
        SetLed(okColor);
        Play(acceptSound, SoundIds.Accept);
        yield return new WaitForSeconds(acceptPause);
        Vector3 vanishFrom = bottom, vanishTo = bottom + fwd * 0.03f;
        yield return Tween(vanishDuration, t =>
        {
            card.localScale = scale * (1f - Smooth(t));
            card.position = Vector3.Lerp(vanishFrom, vanishTo, Smooth(t)) - rot * Vector3.Scale(lb.center, card.localScale);
        });
        Destroy(card.gameObject);

        if (door != null) door.SetLocked(false);
        IsBusy = false;
        onAccepted?.Invoke();

        if (openDoorOnAccept && door != null)
        {
            yield return new WaitForSeconds(openDelay);
            // Kapı yakın planda değil, genel görünüşe dönüldükten sonra açılır
            CameraView ret = returnView != null ? returnView : (focusView != null ? focusView.back : null);
            if (rig != null && ret != null) rig.GoToThen(ret, door.Open);
            else door.Open();
        }
        else if (door == null && returnView != null && rig != null)
        {
            // Kapısız kullanım (ör. makine kartı): sadece görünüşe dön
            yield return new WaitForSeconds(openDelay);
            rig.GoTo(returnView);
        }
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static Transform MakeVisualCopy(Transform source, out Bounds localBounds)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject);
        copy.name = "OkutulanKart";
        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in copy.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
        copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        copy.transform.localScale = Vector3.one;
        localBounds = LocalBounds(copy.transform);
        copy.transform.localScale = worldScale;
        copy.SetActive(false);
        return copy.transform;
    }

    // Kökün yerel uzayında (ölçeksiz) mesh sınırları
    private static Bounds LocalBounds(Transform root)
    {
        bool any = false;
        var b = new Bounds();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private void SetLed(Color emission)
    {
        if (statusLed == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        statusLed.GetPropertyBlock(block);
        block.SetColor(EmissionId, emission);
        float m = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
        Color baseColor = m > 0.001f ? new Color(emission.r / m, emission.g / m, emission.b / m) * 0.8f
                                     : new Color(0.05f, 0.05f, 0.05f);
        block.SetColor(BaseColorId, baseColor);
        statusLed.SetPropertyBlock(block);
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
        Transform p = slotPoint != null ? slotPoint : transform;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(p.position, p.position - p.up * slotLength);
        Gizmos.DrawWireSphere(p.position, 0.006f);
    }
}
