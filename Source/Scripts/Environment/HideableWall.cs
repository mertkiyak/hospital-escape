using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kamera tarafında kaldığında gizlenebilen duvar. İsimden bağımsızdır: hangi nesnenin duvar olduğunu
/// bu component belirler. Gizlenince kendisiyle birlikte tüm child'ları (tablo, priz, lamba...) ve
/// "Bağlı Nesneler" listesindekiler de gizlenir.
/// </summary>
[DisallowMultipleComponent]
public class HideableWall : MonoBehaviour
{
    public enum NormalMode
    {
        Otomatik,   // Duvarın ince ekseninden hesaplanır (90° döndürülmüş duvarlar için yeterli)
        YerelX,     // Duvarın yüzü yerel X ekseni yönünde
        YerelZ,     // Duvarın yüzü yerel Z ekseni yönünde
        Merkezden,  // Yön, oda merkezinden duvara doğru (sütun, köşe parçası vb.)
        Yok         // Kendi yönüyle hiç gizlenmez; sadece alsoHideWhen ile (koridor zemini vb.)
    }

    [Header("Bağlı Nesneler")]
    [Tooltip("Duvarın child'ı OLMAYAN ama duvarla birlikte gizlenmesi gereken nesneler (duvara asılı tablo vb.). Child'lar zaten otomatik dahildir.")]
    public List<GameObject> attachedObjects = new List<GameObject>();

    [Tooltip("Bu duvarlardan biri gizlenince bu duvar da gizlenir (kendi yönü gizlenmeyi gerektirmese bile). " +
             "Örn. kapının arkasındaki koridorun yan duvarları: odanın duvarı kalkınca dışarıda kalmasınlar. " +
             "Duvarı başka duvarın attachedObjects'ine eklemek yerine bunu kullanın; iki gizleme aynı renderer'da çakışmaz.")]
    public List<HideableWall> alsoHideWhen = new List<HideableWall>();

    [Header("Yön")]
    [Tooltip("Duvarın dışa bakan yönünün nasıl bulunacağı. Açılı (90°'nin katı olmayan) duvarlarda YerelX/YerelZ seçin.")]
    public NormalMode normalMode = NormalMode.Otomatik;

    [Tooltip("Duvar odanın değil başka bir alanın (kapının arkasındaki koridor vb.) duvarıysa o alanın merkezi. " +
             "Dışa bakan yön oda merkezi yerine buna göre bulunur. Boşsa WallHider'ın oda merkezi kullanılır.")]
    public Transform areaCenter;

    private struct RendererState
    {
        public Renderer renderer;
        public ShadowCastingMode shadowMode;
    }

    private readonly List<RendererState> hiddenRenderers = new List<RendererState>();
    private readonly List<Collider> disabledColliders = new List<Collider>();

    private bool localDataReady;
    private NormalMode cachedMode; // hesaplandığı andaki mod; koddan değişirse yeniden hesaplanır
    private Vector3 localCenter;
    private Vector3 localAxis; // sıfırsa yön merkezden hesaplanır

    public bool IsHidden { get; private set; }

    private void Awake()
    {
        CalculateLocalData();
    }

    private void OnDisable()
    {
        SetHidden(false, false, false);
    }

    private void OnValidate()
    {
        localDataReady = false;
    }

    /// <summary>Merkez ve yön önbelleğini sıfırlar (mesh, ölçek veya mod koddan değiştiyse).</summary>
    public void Recalculate() => localDataReady = false;

    private bool NeedsData => !localDataReady || cachedMode != normalMode;

    /// <summary>Duvarın görsel merkezi (dünya koordinatı).</summary>
    public Vector3 WorldCenter
    {
        get
        {
            if (NeedsData) CalculateLocalData();
            return transform.TransformPoint(localCenter);
        }
    }

    /// <summary>
    /// Duvarın oda merkezinden dışarı bakan yatay normali. Hesaplanamazsa Vector3.zero döner.
    /// </summary>
    public Vector3 GetOutwardNormal(Vector3 roomCenter)
    {
        if (NeedsData) CalculateLocalData();
        if (normalMode == NormalMode.Yok) return Vector3.zero;
        if (areaCenter != null) roomCenter = areaCenter.position;

        Vector3 toWall = WorldCenter - roomCenter;
        toWall.y = 0f;

        Vector3 axis = localAxis == Vector3.zero ? toWall : transform.TransformDirection(localAxis);
        axis.y = 0f;
        if (axis.sqrMagnitude < 1e-6f) return Vector3.zero;

        axis.Normalize();
        return Vector3.Dot(axis, toWall) < 0f ? -axis : axis;
    }

    /// <summary>
    /// Duvarı ve ona bağlı her şeyi gizler / geri getirir.
    /// keepShadows: gizliyken gölge düşürmeye devam etsin (oda aydınlatması değişmesin).
    /// disableColliders: gizliyken tıklamaları engellemesin.
    /// </summary>
    public void SetHidden(bool hidden, bool keepShadows, bool disableColliders)
    {
        if (hidden == IsHidden) return;
        IsHidden = hidden;

        if (hidden)
        {
            foreach (var r in CollectComponents<Renderer>())
            {
                if (!r.enabled) continue; // zaten kapalı olanlara dokunma, geri açarken de açma
                hiddenRenderers.Add(new RendererState { renderer = r, shadowMode = r.shadowCastingMode });
                if (keepShadows && r.shadowCastingMode != ShadowCastingMode.Off)
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                else
                    r.enabled = false;
            }

            if (disableColliders)
            {
                foreach (var c in CollectComponents<Collider>())
                {
                    if (!c.enabled) continue;
                    c.enabled = false;
                    disabledColliders.Add(c);
                }
            }
        }
        else
        {
            foreach (var s in hiddenRenderers)
            {
                if (s.renderer == null) continue;
                s.renderer.shadowCastingMode = s.shadowMode;
                s.renderer.enabled = true;
            }
            hiddenRenderers.Clear();

            foreach (var c in disabledColliders)
            {
                if (c != null) c.enabled = true;
            }
            disabledColliders.Clear();
        }
    }

    // Kendi child'ları (iç içe başka bir HideableWall'a ait olanlar hariç) + bağlı nesneler
    private List<T> CollectComponents<T>() where T : Component
    {
        var result = new List<T>();

        foreach (var c in GetComponentsInChildren<T>())
        {
            if (c.GetComponentInParent<HideableWall>() == this)
                result.Add(c);
        }

        foreach (var go in attachedObjects)
        {
            if (go == null) continue;
            foreach (var c in go.GetComponentsInChildren<T>())
            {
                if (!result.Contains(c)) result.Add(c);
            }
        }

        return result;
    }

    // Duvarın merkezini ve yüz eksenini yerel uzayda saklar; böylece oda dönse veya renderer kapalı olsa da doğru kalır
    private void CalculateLocalData()
    {
        localDataReady = true;
        cachedMode = normalMode;
        localCenter = Vector3.zero;
        localAxis = Vector3.zero;

        bool hasBounds = false;
        Bounds b = default;
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.GetComponentInParent<HideableWall>(true) != this) continue;
            if (!hasBounds) { b = r.bounds; hasBounds = true; }
            else b.Encapsulate(r.bounds);
        }

        if (hasBounds)
            localCenter = transform.InverseTransformPoint(b.center);

        switch (normalMode)
        {
            case NormalMode.YerelX:
                localAxis = Vector3.right;
                break;
            case NormalMode.YerelZ:
                localAxis = Vector3.forward;
                break;
            case NormalMode.Merkezden:
            case NormalMode.Yok:
                break;
            default:
                if (!hasBounds) break;
                float ex = b.extents.x;
                float ez = b.extents.z;
                // Tabanı kareye yakınsa (sütun, köşe) ince eksen belirsizdir; merkezden hesaplanır
                if (Mathf.Min(ex, ez) > Mathf.Max(ex, ez) * 0.8f) break;
                Vector3 worldAxis = ex < ez ? Vector3.right : Vector3.forward;
                localAxis = transform.InverseTransformDirection(worldAxis);
                break;
        }
    }

    private void OnDrawGizmosSelected()
    {
        CalculateLocalData();
        Vector3 c = WorldCenter;
        Vector3 axis = localAxis == Vector3.zero ? Vector3.zero : transform.TransformDirection(localAxis);
        axis.y = 0f;
        Gizmos.color = Color.cyan;
        Gizmos.DrawSphere(c, 0.1f);
        if (axis.sqrMagnitude > 1e-6f)
        {
            axis.Normalize();
            Gizmos.DrawLine(c - axis, c + axis);
        }
    }
}
