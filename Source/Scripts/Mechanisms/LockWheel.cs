using System.Collections;
using UnityEngine;

/// <summary>
/// Şifreli kilidin tek çarkı. Tıklanınca bir sonraki rakama döner (9'dan sonra 0) ve
/// bağlı olduğu <see cref="CombinationLock"/>'a haber verir.
/// Bu nesnenin pivotu çark ekseninde olmalı ve sahnedeki dönüşü "0 önde" pozu olmalıdır;
/// k rakamı, <see cref="axis"/> etrafında k * <see cref="step"/> derece dönünce öne gelir.
/// Tıklanabilmesi için nesnede (veya child'larında) bir Collider olmalıdır.
/// </summary>
[DisallowMultipleComponent]
public class LockWheel : Interactable
{
    [Header("Çark")]
    [Tooltip("Başlangıçta önde duran rakam.")]
    [Range(0, 9)]
    public int digit;

    [Tooltip("Dönme ekseni (yerel). LowPolyToolCabinet çarkları için X.")]
    public Vector3 axis = Vector3.right;

    [Tooltip("Bir rakamlık dönüş (derece). On rakamlı çarkta 36.")]
    public float step = 36f;

    [Range(0.05f, 1f)]
    public float duration = 0.15f;

    /// <summary>Çarkın bağlı olduğu kilit (kilit Awake'te atar).</summary>
    public CombinationLock Owner { get; set; }

    private Quaternion zeroRotation;
    private float angle;     // şu anki dönüş (derece)
    private Coroutine anim;

    public int Digit => digit;

    private void Awake()
    {
        zeroRotation = transform.localRotation;
        angle = digit * step;
        Apply();
    }

    /// <summary>Animasyonsuz rakam ayarı (kayıttan geri yüklerken); kilide haber vermez.</summary>
    public void SetDigitImmediate(int value)
    {
        if (anim != null)
        {
            StopCoroutine(anim);
            anim = null;
        }
        digit = ((value % 10) + 10) % 10;
        angle = digit * step;
        Apply();
    }

    public override bool CanInteract => base.CanInteract && (Owner == null || !Owner.IsUnlocked);

    public override void Interact()
    {
        digit = (digit + 1) % 10;
        Sfx.Play(SoundIds.WheelTick, transform.position);
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Turn());
    }

    private IEnumerator Turn()
    {
        // Hep aynı yönde döner; hedef her zaman şimdiki açının önünde
        float target = digit * step;
        while (target < angle - 0.01f) target += 360f;
        while (!Mathf.Approximately(angle, target))
        {
            angle = Mathf.MoveTowards(angle, target, step * Mathf.Min(Time.deltaTime, 0.05f) / duration);
            Apply();
            yield return null;
        }
        angle = digit * step;
        Apply();
        anim = null;
        if (Owner != null) Owner.OnWheelChanged();
    }

    private void Apply()
    {
        transform.localRotation = zeroRotation * Quaternion.AngleAxis(angle, axis);
    }
}
