using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tıklanınca dışarı kayıp geri giren çekmece. Kapalı konumu, sahnedeki yerel konumudur;
/// açılınca kendi yerel <see cref="slideAxis"/> yönünde <see cref="openDistance"/> kadar kayar.
/// Collider'ı çekmecenin kendi şekli (MeshCollider) olmalıdır: ön panele de açık çekmecenin içine de tıklamak
/// açar/kapatır, içindeki eşyalar ise tabandan önce çarptığı için tıklanabilir kalır
/// (çekmecenin child'ı yapılırlarsa onunla birlikte kayarlar). Eşyaları içine alan bir BoxCollider onları örterdi.
/// </summary>
[DisallowMultipleComponent]
public class OpenableDrawer : Interactable
{
    [Header("Açılma")]
    [Tooltip("Çekmecenin açılırken kayacağı yön (yerel). Ön yüzü +Z'ye bakan modellerde Z.")]
    public Vector3 slideAxis = Vector3.forward;

    [Tooltip("Açıkken kapalı konumdan ne kadar dışarıda duracağı (birim).")]
    public float openDistance = 0.3f;

    [Range(0.05f, 2f)]
    public float duration = 0.35f;

    public AnimationCurve curve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Durum")]
    public bool startOpen = false;

    [Tooltip("Kilitliyken açılmaz; tıklanınca 'Kilitliyken Tıklandı' olayı çalışır (ör. 'Kilitli' mesajı, ses).")]
    public bool locked = false;

    [Tooltip("Açıldıktan sonra tekrar tıklanınca kapansın mı? Kapalıysa açık çekmece tıklamaları içinden geçirir.")]
    public bool canClose = true;

    [Header("Ses")]
    [Tooltip("Kapalıysa çekmece sessizdir.")]
    public bool playSounds = true;
    [Tooltip("Açılmaya başlarken. Boşsa bankadaki ses.")]
    public AudioClip openSound;
    [Tooltip("Kapanma bitince. Boşsa bankadaki ses.")]
    public AudioClip closeSound;
    [Tooltip("Kilitliyken tıklanınca. Boşsa bankadaki ses.")]
    public AudioClip lockedSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onOpen;
    public UnityEvent onClose;
    public UnityEvent onLockedClick;

    public bool IsOpen { get; private set; }

    private Vector3 closedPosition;
    private float progress; // 0 = kapalı, 1 = açık
    private Coroutine anim;

    private void Awake()
    {
        closedPosition = transform.localPosition;
        IsOpen = startOpen;
        progress = IsOpen ? 1f : 0f;
        Apply();
    }

    public override bool CanInteract => base.CanInteract && (!IsOpen || canClose);

    public override void Interact()
    {
        if (locked && !IsOpen)
        {
            PlaySound(lockedSound, SoundIds.DrawerLocked);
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
        // Ses tıklayınca başlar, kayma bitince kısılıp kesilir (Animate)
        sound.Stop(0.05f);
        sound = open ? PlaySound(openSound, SoundIds.DrawerOpen) : PlaySound(closeSound, SoundIds.DrawerClose);

        if (open) onOpen?.Invoke();
        else onClose?.Invoke();
    }

    private IEnumerator Animate(float target)
    {
        while (!Mathf.Approximately(progress, target))
        {
            progress = Mathf.MoveTowards(progress, target, Time.deltaTime / duration);
            Apply();
            yield return null;
        }
        anim = null;
        sound.Stop(0.12f);
    }

    private SfxHandle sound;

    private SfxHandle PlaySound(AudioClip clip, string id)
    {
        if (!playSounds) return default;
        Renderer r = GetComponentInChildren<Renderer>();
        return Sfx.Play(clip, id, r != null ? r.bounds.center : transform.position);
    }

    private void Apply()
    {
        Vector3 axis = transform.localRotation * slideAxis.normalized;
        transform.localPosition = closedPosition + axis * (openDistance * curve.Evaluate(progress));
    }

    private void OnDrawGizmosSelected()
    {
        // Kayma yönü ve mesafesi
        Gizmos.color = Color.magenta;
        Vector3 axis = transform.TransformDirection(slideAxis.normalized);
        Gizmos.DrawLine(transform.position, transform.position + axis * openDistance);
    }
}
