using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tıklanınca seçilen yönde küçük bir hareket yapıp yerine dönen nesne (ör. sedye ileri-geri, sandalye sağa-sola).
/// Dinlenme konumu, sahnedeki yerel konumudur; hareket bitince nesne her zaman tam oraya döner.
/// Nesnede (veya child'larında) bir Collider olmalıdır.
/// </summary>
[DisallowMultipleComponent]
public class Nudgeable : Interactable
{
    public enum Direction { IleriGeri, SagSol, YukariAsagi, Ozel }

    [Header("Hareket")]
    [Tooltip("Hareket yönü (nesnenin kendi eksenlerine göre). İleri-Geri = Z, Sağ-Sol = X, Yukarı-Aşağı = Y. " +
             "Model ters yönlüyse 'Ozel' seçip eksen gir.")]
    public Direction direction = Direction.IleriGeri;

    [Tooltip("Sadece 'Ozel' seçiliyken kullanılır (yerel eksen).")]
    public Vector3 customAxis = Vector3.forward;

    [Tooltip("En uç noktada dinlenme konumundan ne kadar uzaklaşacağı (birim).")]
    public float distance = 0.05f;

    [Range(0.05f, 3f)]
    [Tooltip("Hareketin toplam süresi (saniye).")]
    public float duration = 0.5f;

    [Tooltip("Açıkken iki yöne de gider (ileri-geri sallanır). Kapalıyken sadece eksenin + yönüne gidip geri gelir; " +
             "ters yöne gitmesi için mesafeyi negatif yap.")]
    public bool bothWays = true;

    [Range(1, 6)]
    [Tooltip("Kaç kez gidip geleceği. Her salınım bir öncekinden biraz küçük olur.")]
    public int swings = 2;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Hareket başlarken (ör. tekerlek gıcırtısı sesi).")]
    public UnityEvent onNudge;

    public bool IsMoving => anim != null;

    private Vector3 restPosition;
    private Coroutine anim;

    private void Awake()
    {
        restPosition = transform.localPosition;
    }

    public override void Interact() => Play();

    /// <summary>Hareketi baştan oynatır (UnityEvent'lerden de çağrılabilir).</summary>
    public void Play()
    {
        if (anim != null) StopCoroutine(anim);
        anim = StartCoroutine(Animate());
        onNudge?.Invoke();
    }

    private IEnumerator Animate()
    {
        Vector3 axis = transform.localRotation * LocalAxis();
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / duration);
            transform.localPosition = restPosition + axis * (distance * Offset(t));
            yield return null;
        }
        transform.localPosition = restPosition;
        anim = null;
    }

    /// <summary>t (0..1) anındaki göreli sapma; başta ve sonda 0, salınımlar giderek sönümlenir.</summary>
    private float Offset(float t)
    {
        float damping = 1f - t;
        if (bothWays)
            return Mathf.Sin(t * swings * 2f * Mathf.PI) * damping;
        return Mathf.Abs(Mathf.Sin(t * swings * Mathf.PI)) * damping;
    }

    private Vector3 LocalAxis()
    {
        switch (direction)
        {
            case Direction.SagSol: return Vector3.right;
            case Direction.YukariAsagi: return Vector3.up;
            case Direction.Ozel: return customAxis.sqrMagnitude > 0f ? customAxis.normalized : Vector3.forward;
            default: return Vector3.forward;
        }
    }

    private void OnDisable()
    {
        // Hareket yarıda kesilirse nesne kaymış kalmasın.
        if (anim == null) return;
        StopCoroutine(anim);
        anim = null;
        transform.localPosition = restPosition;
    }

    private void OnDrawGizmosSelected()
    {
        // Hareket yönü ve genliği
        Gizmos.color = Color.cyan;
        Vector3 axis = transform.TransformDirection(LocalAxis());
        Vector3 from = bothWays ? transform.position - axis * distance : transform.position;
        Gizmos.DrawLine(from, transform.position + axis * distance);
    }
}
