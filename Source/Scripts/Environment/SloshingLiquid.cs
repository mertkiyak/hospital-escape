using UnityEngine;

/// <summary>
/// Kaptaki sıvının yüzeyini (HospitalEscape/Sivi shader'ı) dünya yatayında tutar ve kap hareket ettikçe
/// yaylı-sönümlü bir salınımla sallar. Kabın ivmesi sıvıyı ters yöne yığar, dönüşü de çalkalar.
/// Yüzey merkezi ve eğim MaterialPropertyBlock ile her karede renderer'a yazılır.
/// İnceleme kopyasına InspectionManager tarafından CloneOnto ile taşınır, yani elde çevirirken de sallanır.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Renderer))]
public class SloshingLiquid : MonoBehaviour
{
    [Header("Doluluk")]
    [Tooltip("Sıvı yüzeyinin, kap dikken geçtiği nokta (bu nesnenin yerel uzayında)")]
    public Vector3 surfaceCenter = new Vector3(0f, 0.045f, 0f);

    [Header("Sallanma")]
    [Tooltip("Salınım frekansı (Hz)")]
    [Range(0.5f, 6f)] public float frequency = 2.2f;
    [Tooltip("Sönüm oranı: 0 hiç durmaz, 1 hiç salınmadan durulur")]
    [Range(0.02f, 1f)] public float damping = 0.12f;
    [Tooltip("Kabın ivmesinin sıvıyı ne kadar yığdığı (1 = fiziksel: sabit ivmede eğim a/g)")]
    [Range(0f, 3f)] public float accelerationInfluence = 0.6f;
    [Tooltip("Kabın dönüşünün sıvıyı ne kadar çalkaladığı (kabın yarıçapı, metre: dönüş ivmesi × bu = duvarın ivmesi)")]
    [Range(0f, 0.5f)] public float rotationInfluence = 0.06f;
    [Tooltip("Yüzeyin en fazla eğimi (tan)")]
    [Range(0.05f, 2f)] public float maxTilt = 0.8f;

    /// <summary>Koddan eklenen ek eğim (tan, X/Z), ör. karıştırırken sıvının dönmesi. Kalıcı değildir, sıfırlanmalıdır.</summary>
    [System.NonSerialized] public Vector2 extraTilt;

    static readonly int CenterId = Shader.PropertyToID("_Center");
    static readonly int WobbleXId = Shader.PropertyToID("_WobbleX");
    static readonly int WobbleZId = Shader.PropertyToID("_WobbleZ");

    Renderer rend;
    MaterialPropertyBlock block;
    Vector2 tilt, tiltVelocity;
    Vector3 lastPosition, lastVelocity, lastAngular;
    Quaternion lastRotation;
    bool hasHistory;

    void OnEnable()
    {
        rend = GetComponent<Renderer>();
        block ??= new MaterialPropertyBlock();
        ResetMotion();
        Apply();
    }

    /// <summary>Salınımı sıfırlar; ışınlanma (sahne yükleme, envanterden çıkma) sıvıyı çalkalamasın.</summary>
    public void ResetMotion()
    {
        tilt = tiltVelocity = Vector2.zero;
        hasHistory = false;
    }

    void LateUpdate()
    {
        if (Application.isPlaying) Simulate(Time.deltaTime);
        Apply();
    }

    void Simulate(float dt)
    {
        Vector3 pos = transform.TransformPoint(surfaceCenter);
        Quaternion rot = transform.rotation;
        if (!hasHistory || dt <= 0f || dt > 0.1f)
        {
            lastPosition = pos;
            lastVelocity = Vector3.zero;
            lastAngular = Vector3.zero;
            lastRotation = rot;
            hasHistory = dt > 0f;
            return;
        }

        Vector3 velocity = (pos - lastPosition) / dt;
        Vector3 accel = (velocity - lastVelocity) / dt;
        (Quaternion.Inverse(lastRotation) * rot).ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        Vector3 angular = float.IsNaN(axis.x) ? Vector3.zero : lastRotation * axis * (angle * Mathf.Deg2Rad / dt);
        Vector3 angularAccel = (angular - lastAngular) / dt;
        lastPosition = pos;
        lastVelocity = velocity;
        lastAngular = angular;
        lastRotation = rot;

        // Sarkaç modeli: sabit ivme a altında yüzey eğimi a/g'ye oturur (yay katsayısı w², itiş w²/g).
        // İvme +X ise sıvı -X'e yığılır (WobbleX > 0 orada yüzeyi yükseltir). Dönüş ivmesi, kabın duvarının
        // yarıçap kadar uzaktaki ivmesi gibi itilir.
        float w = 2f * Mathf.PI * frequency;
        Vector2 a = new Vector2(accel.x, accel.z) * accelerationInfluence
                  + new Vector2(angularAccel.z, -angularAccel.x) * rotationInfluence;
        tiltVelocity += a * (w * w / 9.81f) * dt;

        tiltVelocity += (-w * w * tilt - 2f * damping * w * tiltVelocity) * dt;
        tilt += tiltVelocity * dt;
        if (tilt.sqrMagnitude > maxTilt * maxTilt)
        {
            tilt = tilt.normalized * maxTilt;
            tiltVelocity *= 0.5f;
        }
    }

    void Apply()
    {
        if (rend == null) return;
        rend.GetPropertyBlock(block);
        block.SetVector(CenterId, transform.TransformPoint(surfaceCenter));
        block.SetFloat(WobbleXId, tilt.x + extraTilt.x);
        block.SetFloat(WobbleZId, tilt.y + extraTilt.y);
        rend.SetPropertyBlock(block);
    }

    /// <summary>Aynı ayarlarla bir kopyaya (inceleme kopyası) ekler; kopya kendi hareketine göre sallanır.</summary>
    public void CloneOnto(GameObject target)
    {
        var copy = target.AddComponent<SloshingLiquid>();
        copy.surfaceCenter = surfaceCenter;
        copy.frequency = frequency;
        copy.damping = damping;
        copy.accelerationInfluence = accelerationInfluence;
        copy.rotationInfluence = rotationInfluence;
        copy.maxTilt = maxTilt;
        copy.tilt = tilt;
        copy.tiltVelocity = tiltVelocity;
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.4f, 0.8f);
        Vector3 c = transform.TransformPoint(surfaceCenter);
        Gizmos.DrawLine(c - Vector3.right * 0.05f, c + Vector3.right * 0.05f);
        Gizmos.DrawLine(c - Vector3.forward * 0.05f, c + Vector3.forward * 0.05f);
    }
#endif
}
