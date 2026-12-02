using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tıklanınca menteşesi etrafında açılıp kapanan kapak (dolap kapağı, çekmece kapağı, kapı...).
/// Bu nesnenin pivotu menteşe noktasında olmalıdır; kendi transform'unu döndürür.
/// Kapak kapalıyken içerideki eşyaların önünde durduğu için tıklama önce kapağa gelir ve onu açar;
/// açılınca kenara döndüğü için tıklama içerideki eşyalara ulaşır.
/// </summary>
[DisallowMultipleComponent]
public class OpenableDoor : Interactable
{
    [Header("Açılma")]
    [Tooltip("Menteşe ekseni etrafında açılma açısı (derece). İşaret yönü belirler; kapak içeri doğru açılıyorsa işaretini ters çevirin.")]
    public float openAngle = 100f;

    [Tooltip("Menteşe ekseni (yerel). Dolap kapakları için Y, kapağı yukarı kalkan kutular için X.")]
    public Vector3 hingeAxis = Vector3.up;

    [Range(0.05f, 2f)]
    public float duration = 0.45f;

    public AnimationCurve curve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Durum")]
    public bool startOpen = false;

    [Tooltip("Kilitliyken açılmaz; tıklanınca 'Kilitliyken Tıklandı' olayı çalışır (ör. 'Kilitli' mesajı, ses).")]
    public bool locked = false;

    [Tooltip("Açıldıktan sonra tekrar tıklanınca kapansın mı? Kapalıysa açık kapak tıklamaları içinden geçirir.")]
    public bool canClose = true;

    public enum SoundKind
    {
        [Tooltip("Boyuna ve menteşesine göre seçilir: 1.4 m'den uzunsa kapı, yatay menteşeliyse kapak, yoksa dolap.")]
        Otomatik,
        Kapi,
        Dolap,
        Kapak,
        Yok,
    }

    [Header("Ses")]
    [Tooltip("Ses bankasındaki hangi ortak sesler çalsın. Aşağıdaki klipler doluysa onlar çalar.")]
    public SoundKind soundKind = SoundKind.Otomatik;
    [Tooltip("Açılmaya başlarken. Boşsa bankadaki ses.")]
    public AudioClip openSound;
    [Tooltip("Kapanma bitince (temas anı). Boşsa bankadaki ses.")]
    public AudioClip closeSound;
    [Tooltip("Kilitliyken tıklanınca. Boşsa bankadaki ses.")]
    public AudioClip lockedSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onOpen;
    public UnityEvent onClose;
    public UnityEvent onLockedClick;

    public bool IsOpen { get; private set; }

    /// <summary>Açık ve açılma animasyonu bitmiş (örn. kapıdan geçişi geciktirmek için).</summary>
    public bool IsFullyOpen => IsOpen && Mathf.Approximately(progress, 1f);

    private Quaternion closedRotation;
    private float progress; // 0 = kapalı, 1 = açık
    private Coroutine anim;

    private void Awake()
    {
        closedRotation = transform.localRotation;
        IsOpen = startOpen;
        progress = IsOpen ? 1f : 0f;
        Apply();
    }

    public override bool CanInteract => base.CanInteract && (!IsOpen || canClose);

    public override void Interact()
    {
        if (locked && !IsOpen)
        {
            PlaySound(lockedSound, SoundIds.DoorLocked, SoundIds.CabinetLocked, SoundIds.CabinetLocked);
            onLockedClick?.Invoke();
            return;
        }
        Toggle();
    }

    public void Toggle() => SetOpen(!IsOpen);
    public void Open() => SetOpen(true);
    public void Close() => SetOpen(false);

    /// <summary>Kilidi açar/kapatır (ör. anahtar kullanılınca, SENTINEL kilitleyince).</summary>
    public void SetLocked(bool value) => locked = value;

    public void SetOpen(bool open)
    {
        if (open == IsOpen) return;
        if (open && locked) return;

        IsOpen = open;
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate(open ? 1f : 0f));
        if (open) PlaySound(openSound, SoundIds.DoorOpen, SoundIds.CabinetOpen, SoundIds.LidOpen);
        // Dolap / kapak kapanma sesi tıklayınca başlar; oda kapısınınki kapı kasaya oturunca (çarpma sesi)
        else if (ResolveSoundKind() != SoundKind.Kapi)
            PlaySound(closeSound, SoundIds.DoorClose, SoundIds.CabinetClose, SoundIds.LidClose);

        if (open) onOpen?.Invoke();
        else onClose?.Invoke();
    }

    /// <summary>
    /// Animasyonsuz durum ayarı (olay tetiklemez). Ör. sahneye dönüşte kapı "açık" başlasın,
    /// ardından <see cref="Close"/> ile kapanma animasyonu oynasın.
    /// </summary>
    public void SetOpenImmediate(bool open)
    {
        if (anim != null)
        {
            StopCoroutine(anim);
            anim = null;
        }
        IsOpen = open;
        progress = open ? 1f : 0f;
        Apply();
    }

    private IEnumerator Animate(float target)
    {
        while (!Mathf.Approximately(progress, target))
        {
            // Kare takılmasında (sahne yükleme vb.) animasyon tek adımda bitmesin
            progress = Mathf.MoveTowards(progress, target, Mathf.Min(Time.deltaTime, 0.05f) / duration);
            Apply();
            yield return null;
        }
        anim = null;
        if (target <= 0f && ResolveSoundKind() == SoundKind.Kapi)
            PlaySound(closeSound, SoundIds.DoorClose, SoundIds.CabinetClose, SoundIds.LidClose);
    }

    private void PlaySound(AudioClip clip, string doorId, string cabinetId, string lidId)
    {
        SoundKind kind = ResolveSoundKind();
        if (kind == SoundKind.Yok) return;
        string id = kind == SoundKind.Kapi ? doorId : kind == SoundKind.Kapak ? lidId : cabinetId;
        Sfx.Play(clip, id, SoundCenter());
    }

    private SoundKind resolvedKind = SoundKind.Otomatik;

    private SoundKind ResolveSoundKind()
    {
        if (soundKind != SoundKind.Otomatik) return soundKind;
        if (resolvedKind != SoundKind.Otomatik) return resolvedKind;

        Vector3 axis = transform.TransformDirection(hingeAxis).normalized;
        if (Mathf.Abs(axis.y) < 0.5f) resolvedKind = SoundKind.Kapak; // yatay menteşe: kalkan kapak
        else
        {
            Renderer r = GetComponentInChildren<Renderer>();
            resolvedKind = r != null && r.bounds.size.y > 1.4f ? SoundKind.Kapi : SoundKind.Dolap;
        }
        return resolvedKind;
    }

    private Vector3 SoundCenter()
    {
        Renderer r = GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : transform.position;
    }

    private void Apply()
    {
        transform.localRotation = closedRotation * Quaternion.AngleAxis(openAngle * curve.Evaluate(progress), hingeAxis);
    }

    private void OnDrawGizmosSelected()
    {
        // Menteşe ekseni
        Gizmos.color = Color.magenta;
        Vector3 axis = transform.TransformDirection(hingeAxis.normalized);
        Gizmos.DrawLine(transform.position - axis * 0.1f, transform.position + axis * 1f);
    }
}
