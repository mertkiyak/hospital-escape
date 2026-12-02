using System.Collections;
using UnityEngine;

/// <summary>
/// Jeneratörün çalıştırma panelindeki bir anahtar (POMPA / ISITMA / SOĞUTMA) ya da MARŞ düğmesi. Tıklama
/// <see cref="DieselGenerator"/>'a iletilir; açma/kapama ve basma animasyonunu bu bileşen yapar.
/// LowPolyGenerator'ın parçalarının pivotu modelin pivotu olduğundan dönüş/basma, ebeveynin yerel uzayındaki
/// <see cref="pivot"/> noktası etrafında hesaplanır. Nesnede bir Collider olmalıdır.
/// Kurulum: Hospital Escape > Bulmaca > Jeneratörü Kur.
/// </summary>
[DisallowMultipleComponent]
public class GeneratorControl : Interactable
{
    [Header("Bağlantı")]
    public DieselGenerator generator;
    public DieselGenerator.Control control;

    [Header("Hareket (ebeveynin yerel uzayında)")]
    [Tooltip("Anahtarın menteşe noktası / düğmenin merkezi.")]
    public Vector3 pivot;

    [Tooltip("Anahtar: dönme ekseni. Düğme: basma yönü.")]
    public Vector3 axis = Vector3.right;

    [Tooltip("Anahtar AÇIK iken dönme açısı (derece).")]
    public float onAngle = -70f;

    [Tooltip("Düğmenin basılınca içeri girdiği mesafe.")]
    public float pressDepth = 0.008f;

    [Tooltip("Anahtarın açılıp kapanma süresi (sn).")]
    public float switchDuration = 0.15f;

    public bool IsOn { get; private set; }
    public bool IsButton => control == DieselGenerator.Control.Mars;

    private Vector3 restPos;
    private Quaternion restRot;
    private float angle;
    private Coroutine anim;

    public override bool CanInteract => generator != null && base.CanInteract;

    private void Awake()
    {
        restPos = transform.localPosition;
        restRot = transform.localRotation;
    }

    public override void Interact() => generator.OnControl(this);

    /// <summary>Anahtarı açar/kapar (düğmede etkisiz).</summary>
    public void SetOn(bool on, bool instant = false)
    {
        if (IsButton) return;
        IsOn = on;
        float target = on ? onAngle : 0f;
        if (anim != null) StopCoroutine(anim);
        if (instant || !isActiveAndEnabled)
        {
            ApplyAngle(target);
            return;
        }
        float from = angle;
        anim = StartCoroutine(Tween(switchDuration, t => ApplyAngle(Mathf.Lerp(from, target, EaseOutBack(t)))));
    }

    /// <summary>Düğmeye basıp bırakır.</summary>
    public void Press()
    {
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(PressRoutine());
    }

    /// <summary>Kilitliyken tıklanınca hafifçe oynar.</summary>
    public void Jiggle()
    {
        if (anim != null) StopCoroutine(anim);
        float baseAngle = IsOn ? onAngle : 0f;
        anim = StartCoroutine(Tween(0.25f, t =>
        {
            float w = Mathf.Sin(t * Mathf.PI * 3f) * (1f - t);
            if (IsButton) ApplyOffset(w * 0.25f);
            else ApplyAngle(baseAngle + w * 8f);
        }));
    }

    private IEnumerator PressRoutine()
    {
        yield return Tween(0.08f, t => ApplyOffset(t));
        yield return new WaitForSeconds(0.25f);
        yield return Tween(0.12f, t => ApplyOffset(1f - t));
    }

    private void ApplyAngle(float a)
    {
        angle = a;
        RotateAbout(transform, restPos, restRot, pivot, axis, a);
    }

    private void ApplyOffset(float k)
    {
        transform.localPosition = restPos + axis.normalized * (pressDepth * k);
    }

    /// <summary>Yerel uzayda pivot noktası etrafında döndürür (dinlenme pozuna göre).</summary>
    public static void RotateAbout(Transform t, Vector3 restPos, Quaternion restRot, Vector3 pivot, Vector3 axis, float angle)
    {
        Quaternion q = Quaternion.AngleAxis(angle, axis);
        t.localRotation = q * restRot;
        t.localPosition = pivot + q * (restPos - pivot);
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

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.7f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private void OnDrawGizmosSelected()
    {
        if (transform.parent == null) return;
        Gizmos.color = Color.yellow;
        Vector3 p = transform.parent.TransformPoint(pivot);
        Gizmos.DrawWireSphere(p, 0.006f);
        Gizmos.DrawLine(p, p + transform.parent.TransformDirection(axis.normalized) * 0.05f);
    }
}
