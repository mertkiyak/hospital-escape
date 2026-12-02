using UnityEngine;

/// <summary>
/// Dekor için sürekli küçük hareket: süzülme (ileri-geri kayma), sallanma (açısal salınım) ve sabit hızla dönme.
/// Tüpteki deneklerin yüzmesi, döner uyarı lambasının ışığı gibi. Hareket başlangıç pozuna göre uygulanır.
/// OBJ'den gelen parçaların pivotu modelin pivotu olduğundan dönme/sallanma varsayılan olarak renderer
/// sınırlarının merkezi etrafında yapılır. Eksenler üst nesnenin uzayındadır. Sadece Play'de çalışır.
/// </summary>
public class IdleMotion : MonoBehaviour
{
    [Header("Süzülme")]
    [Tooltip("Sinüsle gidip gelme genliği (metre, üst nesnenin uzayında).")]
    public Vector3 bobAmplitude = new Vector3(0f, 0.03f, 0f);

    [Tooltip("Bir gidip gelmenin süresi (saniye).")]
    public float bobPeriod = 4f;

    [Header("Sallanma")]
    [Tooltip("Salınım ekseni.")]
    public Vector3 swayAxis = Vector3.forward;

    [Tooltip("Salınım genliği (derece); 0 ise sallanmaz.")]
    public float swayAngle = 0f;

    [Tooltip("Bir salınımın süresi (saniye).")]
    public float swayPeriod = 6f;

    [Header("Dönme")]
    [Tooltip("Dönme ekseni.")]
    public Vector3 spinAxis = Vector3.up;

    [Tooltip("Dönme hızı (derece/saniye); 0 ise dönmez.")]
    public float spinSpeed = 0f;

    [Tooltip("Dönme ve sallanma renderer sınırlarının merkezi etrafında olsun (yoksa kendi pivotu etrafında).")]
    public bool aroundBoundsCenter = true;

    [Tooltip("Rastgele başlangıç fazı; yan yana nesneler aynı anda hareket etmesin.")]
    public bool randomPhase = true;

    private Vector3 startPos;
    private Quaternion startRot;
    private Vector3 pivot;
    private float phase;
    private float spinAngle;

    private void Awake()
    {
        startPos = transform.localPosition;
        startRot = transform.localRotation;
        pivot = startPos;
        if (aroundBoundsCenter)
        {
            var r = GetComponentInChildren<Renderer>();
            if (r != null)
                pivot = transform.parent != null ? transform.parent.InverseTransformPoint(r.bounds.center) : r.bounds.center;
        }
        phase = randomPhase ? Random.value : 0f;
    }

    private void OnDisable()
    {
        transform.localPosition = startPos;
        transform.localRotation = startRot;
    }

    private void Update()
    {
        float t = Time.time;
        spinAngle = Mathf.Repeat(spinAngle + spinSpeed * Time.deltaTime, 360f);

        Quaternion q = Quaternion.AngleAxis(spinAngle, spinAxis);
        if (swayAngle != 0f && swayPeriod > 0f)
            q *= Quaternion.AngleAxis(swayAngle * Mathf.Sin((t / swayPeriod + phase) * Mathf.PI * 2f), swayAxis);

        Vector3 bob = bobPeriod > 0f ? bobAmplitude * Mathf.Sin((t / bobPeriod + phase) * Mathf.PI * 2f) : Vector3.zero;

        transform.localPosition = pivot + q * (startPos - pivot) + bob;
        transform.localRotation = q * startRot;
    }
}
