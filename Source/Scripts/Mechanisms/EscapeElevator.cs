using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Scene09 tahliye asansörü (LowPolyEscapeElevator) ve asıl son. Başta güçsüzdür: gösterge, tabela, uyarı lambaları ve
/// okuyucu LED'i sönük. <see cref="PowerOn"/> (ızgara şifre konsolunun onSolved'u; dönüşte <see cref="PowerOnInstant"/>)
/// asansörü uyandırır: lambalar titreyerek yanar, LED kırmızı bekler, kamera (<see cref="showOnPower"/>) asansöre bakar.
/// Odadan asansöre tıklamak <see cref="doorView"/>'e götürür; oradan okuyucuya/düğmeye tıklamak kart ister (okuyucuya
/// gider, LED kırmızı yanıp söner). Envanterden bir kart okuyucuya (ya da asansörün önüne) bırakılınca: kamera okuyucuya
/// gider, kartın kopyası okuyucuya değer, LED sarı yanıp söner. <see cref="acceptedItemId"/> (D-07 hasta kartı) ise yeşil
/// yanar, kart kaybolur (envanterden silinir), gösterge yanıp söner, kapılar açılır, kamera kabine yaklaşır, kapılar
/// kapanır ve son ekranı (<see cref="endingId"/>) açılır. Başka bir kart kırmızıyla reddedilir ve envanterde kalır.
/// Kapı kanatları kendi yerel X'leri boyunca, asansörün ortasından dışarı doğru <see cref="doorSlide"/> kayar.
/// Ara sahne boyunca girdi kapalıdır (<see cref="EndingScreen.CutsceneActive"/>). Güç durumu kendisi saklanmaz:
/// konsol dönüşte <see cref="PowerOnInstant"/> çağırır.
/// </summary>
[DisallowMultipleComponent]
public class EscapeElevator : Interactable, IItemDropTarget, IBusyMechanism
{
    [Header("Kimlik")]
    [Tooltip("Asansörü çalıştıran eşya (Pickup.itemId): D-07 hasta kartı.")]
    public string acceptedItemId = "kart_d07";

    [Tooltip("Okutulmaya çalışılınca reddedilen (envanterde kalan) eşyaların id önekleri.")]
    public string[] rejectedPrefixes = { "kart_", "kimlik_", "bileklik" };

    [Tooltip("Kartın ön yüzünün normali (kartlar: +Y). Okutulurken dışarı, oyuncuya bakar.")]
    public Vector3 cardFaceAxis = Vector3.up;

    [Tooltip("Kartın üst kenarının yönü (yatay hasta kartı: +Z). Okutulurken dünyada yukarı bakar.")]
    public Vector3 cardUpAxis = Vector3.forward;

    [Tooltip("Asansör kalkınca açılan son (Endings).")]
    public string endingId = Endings.Escape;

    [Header("Parçalar")]
    [Tooltip("Okuyucunun camının ortası: yerel +Z dışarı, +Y yukarı.")]
    public Transform scanPoint;
    public Renderer readerLed;
    [Tooltip("Kat göstergesi (amber yazı yuvası ışır).")]
    public Renderer indicator;
    [Tooltip("İki uyarı lambası (amber yuva ışır).")]
    public Renderer warningLamps;
    [Tooltip("TAHLİYE tabelası.")]
    public Renderer sign;
    public Renderer callButton;
    [Tooltip("Kabin tavan ışığı (renderer) ve kabine düşen ışık.")]
    public Renderer cabinLightRenderer;
    public Light cabinLight;
    public Transform doorLeft;
    public Transform doorRight;
    [Tooltip("Kanatların açılınca kaydığı mesafe (metre).")]
    public float doorSlide = 0.54f;

    [Header("Görünüşler")]
    [Tooltip("Asansörün önden genel görünüşü (odadan tıklayınca gidilir).")]
    public CameraView doorView;
    [Tooltip("Okuyucunun yakın planı.")]
    public CameraView readerView;
    [Tooltip("Kapılar açıldıktan sonra kameranın kabine yaklaştığı görünüş (boşsa doorView'de kalır).")]
    public CameraView cabinView;
    [Tooltip("Güç gelince kamera asansöre baksın (doorView).")]
    public bool showOnPower = true;

    [Header("Elektrik")]
    [Tooltip("Açıksa tesis elektriği (sigorta + jeneratör, FacilityPower) gelmeden asansör çalışmaz: tıklamak ve kart " +
             "bırakmak yalnız üstte 'Elektrik yok' bildirimi gösterir, kart envanterde kalır.")]
    public bool requireFacilityPower = true;

    [Header("Güçsüzken")]
    [Tooltip("Izgara şifresi girilmeden asansöre tıklanınca (ya da kart bırakılınca) uyarıdan sonra kameranın gittiği " +
             "görünüş (ızgara şifre konsolu). Boşsa sahnedeki GridCodePanel'in tuşlarının görünüşü kullanılır.")]
    public CameraView lockedRedirectView;
    public string lockedTitle = "ASANSÖRDE GÜÇ YOK";
    public string lockedHint = "Önce konsoldaki ızgara şifresini gir";
    [Tooltip("Uyarıdan sonra konsola gitmeden önceki bekleme (sn).")]
    [Min(0f)] public float redirectDelay = 0.9f;

    [Header("Renkler")]
    [ColorUsage(false, true)] public Color idleColor = new Color(1.6f, 0.05f, 0.03f);
    [ColorUsage(false, true)] public Color busyColor = new Color(2.0f, 1.1f, 0.05f);
    [ColorUsage(false, true)] public Color okColor = new Color(0.1f, 2.2f, 0.25f);
    [ColorUsage(false, true)] public Color amberColor = new Color(2.2f, 1.0f, 0.15f);
    [ColorUsage(false, true)] public Color signColor = new Color(0.25f, 1.6f, 0.6f);
    [ColorUsage(false, true)] public Color cabinColor = new Color(1.8f, 1.7f, 1.5f);

    [Header("Animasyon")]
    public float doorOpenTime = 1.6f;
    public float doorCloseTime = 1.3f;
    [Tooltip("Kabine yaklaşınca kapılar kapanmadan önce bekleme (sn).")]
    public float holdInCabin = 0.8f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip doorSound;
    public AudioClip readSound;
    public AudioClip acceptSound;
    public AudioClip deniedSound;
    public AudioClip arriveSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onPowered;
    [Tooltip("D-07 kartı kabul edildi (ara sahne başlıyor).")]
    public UnityEvent onAccepted;

    public bool Powered { get; private set; }
    public bool IsBusy { get; private set; }

    public override bool CanInteract => !IsBusy && base.CanInteract;

    private int[] ledSlots, indicatorSlots, lampSlots, signSlots, buttonSlots, cabinSlots;
    private Vector3 leftClosed, rightClosed, leftDir, rightDir;
    private float cabinLightIntensity;
    private Coroutine blink, redirect;

    private void Awake()
    {
        if (scanPoint == null) scanPoint = transform;
        ledSlots = Prep(readerLed, "Ase_Led");
        indicatorSlots = Prep(indicator, "Ase_Amber");
        lampSlots = Prep(warningLamps, "Ase_Amber");
        signSlots = Prep(sign, "");
        buttonSlots = Prep(callButton, "Ase_Amber");
        cabinSlots = Prep(cabinLightRenderer, "");

        if (doorLeft != null) { leftClosed = doorLeft.localPosition; leftDir = OutwardDir(doorLeft); }
        if (doorRight != null) { rightClosed = doorRight.localPosition; rightDir = OutwardDir(doorRight); }

        if (cabinLight != null)
        {
            cabinLightIntensity = cabinLight.intensity;
            cabinLight.enabled = false;
        }
        ApplyPower(0f);
        SetCabin(0f);
    }

    private static int[] Prep(Renderer r, string mat)
    {
        int[] s = GlowUtil.Slots(r, mat);
        GlowUtil.Prepare(r, s);
        return s;
    }

    // Kanat asansörün ortasından hangi yana duruyorsa o yana kayar (kanadın kendi yerel X'i boyunca)
    private Vector3 OutwardDir(Transform door)
    {
        Vector3 center = door.TryGetComponent(out Renderer r) ? r.bounds.center : door.position;
        Vector3 side = Vector3.ProjectOnPlane(center - transform.position, Vector3.up);
        Vector3 axis = door.parent != null ? door.parent.InverseTransformDirection(transform.right) : transform.right;
        float sign = Vector3.Dot(side, transform.right) >= 0f ? 1f : -1f;
        return axis.normalized * sign;
    }

    // ---------------------------------------------------------------- Güç

    public void PowerOn() => PowerOn(false);
    public void PowerOnInstant() => PowerOn(true);

    public void PowerOn(bool instant)
    {
        if (Powered) return;
        Powered = true;
        if (instant)
        {
            ApplyPower(1f);
            onPowered?.Invoke();
            return;
        }
        StartCoroutine(PowerSequence());
    }

    private IEnumerator PowerSequence()
    {
        CameraRig rig = CameraRig.Instance;
        yield return new WaitForSeconds(0.6f);
        if (showOnPower && doorView != null && rig != null && rig.Current != doorView)
        {
            // Konsolun yakın planından gelindi: geri tuşu konsolun oda görünüşüne dönsün
            if (rig.Current != null && rig.Current.IsFocusView && rig.Current.back != null && !rig.Current.back.IsFocusView)
                doorView.back = rig.Current.back;
            yield return GoAndWait(doorView);
        }
        Play(null, SoundIds.PowerOn);
        // Floresan gibi titreyerek yanar
        float[] steps = { 0.6f, 0f, 0.9f, 0.1f, 0f, 1f };
        foreach (float s in steps)
        {
            ApplyPower(s);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.14f));
        }
        ApplyPower(1f);
        Play(arriveSound, SoundIds.Beep);
        onPowered?.Invoke();
    }

    private void ApplyPower(float k)
    {
        GlowUtil.Set(indicator, indicatorSlots, amberColor * k);
        GlowUtil.Set(warningLamps, lampSlots, amberColor * 0.8f * k);
        GlowUtil.Set(sign, signSlots, signColor * k);
        GlowUtil.Set(callButton, buttonSlots, amberColor * 0.5f * k);
        GlowUtil.SetLed(readerLed, ledSlots, k > 0.5f ? idleColor * 0.6f : Color.black);
    }

    private void SetCabin(float k)
    {
        GlowUtil.Set(cabinLightRenderer, cabinSlots, cabinColor * k);
        if (cabinLight != null)
        {
            cabinLight.enabled = k > 0.001f;
            cabinLight.intensity = cabinLightIntensity * k;
        }
    }

    // ---------------------------------------------------------------- Tıklama

    public override void Interact()
    {
        CameraRig rig = CameraRig.Instance;
        if (rig == null) return;
        if (requireFacilityPower && !PowerNotice.Require()) return;
        if (!Powered)
        {
            NotifyUnpowered();
            return;
        }
        // Odadan: asansörün önüne git; geri tuşu tıklanan oda görünüşüne dönsün
        if (doorView != null && rig.Current != doorView && rig.Current != readerView)
        {
            if (rig.Current != null && !rig.Current.IsFocusView) doorView.back = rig.Current;
            rig.GoTo(doorView);
            return;
        }
        Deny();
    }

    /// <summary>Kart ister: kamera okuyucuya gider; güç varsa LED kırmızı yanıp söner.</summary>
    public void Deny()
    {
        if (IsBusy) return;
        if (blink != null) StopCoroutine(blink);
        blink = StartCoroutine(DeniedBlink());
    }

    private IEnumerator DeniedBlink()
    {
        yield return GoAndWait(readerView);
        if (!Powered)
        {
            Play(null, SoundIds.Switch);
            blink = null;
            yield break;
        }
        yield return RedBlink();
        blink = null;
    }

    /// <summary>
    /// Izgara şifresi girilmemiş (asansör güçsüz): üstte uyarı gösterir, kısa bir süre sonra kamerayı ızgara
    /// konsoluna götürür. Konsolun geri tuşu tıklanan oda görünüşüne döner.
    /// </summary>
    public void NotifyUnpowered()
    {
        if (IsBusy || Powered) return;
        PowerNotice.ShowMessage(lockedTitle, lockedHint);
        if (redirect != null) return;
        CameraView target = ResolveRedirectView();
        CameraRig rig = CameraRig.Instance;
        if (target == null || rig == null || rig.Current == target) return;
        redirect = StartCoroutine(RedirectToConsole(target));
    }

    private IEnumerator RedirectToConsole(CameraView target)
    {
        yield return new WaitForSeconds(redirectDelay);
        CameraRig rig = CameraRig.Instance;
        if (rig != null && !Powered && rig.Current != target)
        {
            CameraView from = rig.Current;
            CameraView room = from == null ? null : !from.IsFocusView ? from : from.back;
            if (room != null && !room.IsFocusView) target.back = room;
            yield return GoAndWait(target);
        }
        redirect = null;
    }

    private CameraView ResolveRedirectView()
    {
        if (lockedRedirectView != null) return lockedRedirectView;
        GridCodePanel panel = FindFirstObjectByType<GridCodePanel>();
        if (panel == null || panel.keys == null) return null;
        foreach (GridKey key in panel.keys)
            if (key != null && key.onlyInView != null)
                return lockedRedirectView = key.onlyInView;
        return null;
    }

    private IEnumerator RedBlink()
    {
        Play(deniedSound, SoundIds.Denied);
        for (int i = 0; i < 3; i++)
        {
            GlowUtil.SetLed(readerLed, ledSlots, idleColor * 1.8f);
            yield return new WaitForSeconds(0.12f);
            GlowUtil.SetLed(readerLed, ledSlots, Color.black);
            yield return new WaitForSeconds(0.1f);
        }
        GlowUtil.SetLed(readerLed, ledSlots, idleColor * 0.6f);
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        // Güçsüzken de kart kabul edilir ki uyarı gösterilsin; kart envanterde kalır
        if (IsBusy || item == null || item.Source == null) return false;
        if (item.Id == acceptedItemId) return true;
        foreach (string p in rejectedPrefixes)
            if (!string.IsNullOrEmpty(p) && item.Id.StartsWith(p)) return true;
        return false;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        if (requireFacilityPower && !PowerNotice.Require()) return; // kart envanterde kalır
        if (!Powered)
        {
            NotifyUnpowered();
            return;
        }
        bool ok = item.Id == acceptedItemId;
        Transform card = MakeVisualCopy(item.Source.VisualRoot, out Bounds lb);
        if (ok)
        {
            Inventory.Instance.Remove(item);
            EndingScreen.CutsceneActive = true;
        }
        if (blink != null) { StopCoroutine(blink); blink = null; }
        IsBusy = true;
        StartCoroutine(ok ? AcceptSequence(card, lb) : RejectSequence(card, lb));
    }

    private IEnumerator RejectSequence(Transform card, Bounds lb)
    {
        yield return GoAndWait(readerView);
        yield return Tap(card, lb, false);
        IsBusy = false;
    }

    private IEnumerator AcceptSequence(Transform card, Bounds lb)
    {
        yield return GoAndWait(readerView);
        yield return Tap(card, lb, true);
        onAccepted?.Invoke();

        // Asansör geliyor: gösterge yanıp söner
        yield return GoAndWait(doorView);
        for (int i = 0; i < 4; i++)
        {
            GlowUtil.Set(indicator, indicatorSlots, Color.black);
            yield return new WaitForSeconds(0.25f);
            GlowUtil.Set(indicator, indicatorSlots, amberColor * 1.4f);
            yield return new WaitForSeconds(0.3f);
        }
        Play(arriveSound, SoundIds.Beep);
        yield return new WaitForSeconds(0.3f);

        // Kapılar açılır, kabin aydınlanır
        Play(doorSound, SoundIds.ElevatorDoor);
        yield return Tween(doorOpenTime, t =>
        {
            float e = Smooth(t);
            SetDoors(e);
            SetCabin(Mathf.Clamp01(t * 2f));
        });

        // Kabine yaklaşır, kapılar kapanır
        yield return new WaitForSeconds(0.4f);
        if (cabinView != null) yield return GoAndWait(cabinView, 4f);
        yield return new WaitForSeconds(holdInCabin);
        Play(doorSound, SoundIds.ElevatorDoor);
        yield return Tween(doorCloseTime, t => SetDoors(1f - Smooth(t)));
        yield return new WaitForSeconds(0.25f);

        IsBusy = false;
        EndingScreen.Show(endingId);
    }

    // Kart okuyucuya değer; ok ise LED yeşil + kart kaybolur, değilse kırmızı + kart geri çekilip kaybolur
    private IEnumerator Tap(Transform card, Bounds lb, bool ok)
    {
        Vector3 fwd = scanPoint.forward;
        Quaternion rot = AlignRotation(cardFaceAxis.normalized, cardUpAxis.normalized, fwd, Vector3.up);
        Vector3 scale = card.localScale;
        Vector3 ctr = rot * Vector3.Scale(lb.center, scale);
        float halfThick = Mathf.Abs(Vector3.Dot(Vector3.Scale(lb.extents, scale), Abs(cardFaceAxis.normalized)));
        Vector3 touch = scanPoint.position + fwd * (halfThick + 0.004f) - ctr;
        Vector3 start = touch + fwd * 0.12f + Vector3.down * 0.03f;
        Vector3 back = touch + fwd * 0.04f;
        Quaternion startRot = rot * Quaternion.Euler(14f, -18f, 0f);

        card.SetPositionAndRotation(start, startRot);
        card.localScale = Vector3.zero;
        card.gameObject.SetActive(true);
        yield return Tween(0.25f, t => card.localScale = scale * Smooth(t));
        yield return Tween(0.5f, t =>
        {
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            card.SetPositionAndRotation(Vector3.LerpUnclamped(start, touch, e), Quaternion.Slerp(startRot, rot, e));
        });

        Play(readSound, SoundIds.Beep);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            GlowUtil.SetLed(readerLed, ledSlots, Mathf.Repeat(t, 0.2f) < 0.1f ? busyColor : Color.black);
            yield return null;
        }

        if (ok)
        {
            GlowUtil.SetLed(readerLed, ledSlots, okColor);
            Play(acceptSound, SoundIds.Accept);
        }
        else
        {
            StartCoroutine(RedBlink());
        }
        yield return new WaitForSeconds(0.25f);
        yield return Tween(0.35f, t =>
        {
            card.position = Vector3.Lerp(touch, back, Smooth(t));
            card.localScale = scale * (1f - Smooth(t));
        });
        Destroy(card.gameObject);
    }

    private void SetDoors(float open)
    {
        if (doorLeft != null) doorLeft.localPosition = leftClosed + leftDir * (doorSlide * open);
        if (doorRight != null) doorRight.localPosition = rightClosed + rightDir * (doorSlide * open);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static IEnumerator GoAndWait(CameraView view, float timeout = 3f)
    {
        CameraRig rig = CameraRig.Instance;
        if (view == null || rig == null) yield break;
        // Geçiş sürerken GoTo yok sayılır; kabul edilene kadar dene, sonra varmasını bekle
        for (float t = 0f; t < timeout && rig.Current != view; t += Time.deltaTime)
        {
            rig.GoTo(view);
            if (rig.Current != view) yield return null;
        }
        for (float t = 0f; t < timeout && !rig.HasArrived(view); t += Time.deltaTime) yield return null;
    }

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

    // a -> A ve b -> B olacak şekilde döndürme
    private static Quaternion AlignRotation(Vector3 a, Vector3 b, Vector3 A, Vector3 B)
    {
        Quaternion local = Quaternion.LookRotation(Vector3.Cross(b, a), a);
        Quaternion world = Quaternion.LookRotation(Vector3.Cross(B, A), A);
        return world * Quaternion.Inverse(local);
    }

    private void OnDrawGizmosSelected()
    {
        Transform p = scanPoint != null ? scanPoint : transform;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(p.position, p.position + p.forward * 0.12f);
        Gizmos.DrawWireSphere(p.position, 0.01f);
    }
}
