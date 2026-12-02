using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Tıklanınca yakından incelenebilen nesne. Tıklamayı InteractionController yakalar; InspectionManager nesnenin
/// görsel bir kopyasını ekranın ortasında büyütür, arka planı karartır ve oyuncunun döndürmesine izin verir.
/// Tıklama için nesnede (veya child'larında) bir Collider olmalıdır.
/// </summary>
[DisallowMultipleComponent]
public class Inspectable : Interactable
{
    public enum StartView
    {
        OdadakiGibi, // Odadan nasıl görünüyorsa öyle büyür
        Ozel         // Aşağıdaki "İnceleme Açısı" ile kameraya döner
    }

    public enum RotationAxes
    {
        Serbest,      // Yatay + dikey
        SadeceYatay,  // Sadece kendi etrafında (sağ-sol sürükleme)
        SadeceDikey,  // Sadece öne-arkaya (yukarı-aşağı sürükleme)
        Kapali
    }

    [Header("Bilgi")]
    [Tooltip("İnceleme ekranının altında görünen isim. Boşsa başlık gösterilmez.")]
    public string displayName = "";

    [Header("Görsel")]
    [Tooltip("Kopyalanacak görsel kök. Boşsa bu nesne ve tüm child'ları kullanılır.")]
    public Transform visualRoot;

    [Tooltip("Ekrandaki boyut çarpanı. 1 = yöneticideki varsayılan doluluk oranı.")]
    [Range(0.2f, 3f)]
    public float sizeMultiplier = 1f;

    [Header("Açı")]
    public StartView startView = StartView.OdadakiGibi;

    [Tooltip("Başlangıç Açısı 'Ozel' iken kameraya göre rotasyon (Euler). (0,0,0): nesnenin +Z ekseni kameradan uzağa bakar.")]
    public Vector3 inspectRotation = new Vector3(0f, 180f, 0f);

    [Header("Döndürme")]
    public RotationAxes rotationAxes = RotationAxes.Serbest;

    [Tooltip("Dikey dönüşü bu açıyla sınırla (0 = sınırsız). Tablo, pano gibi nesnelerde tersyüz olmasını engeller.")]
    [Range(0f, 180f)]
    public float maxPitch = 0f;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("İnceleme açıldığında (ör. bir ipucunu 'görüldü' işaretlemek için).")]
    public UnityEvent onInspectStart;

    [Tooltip("İnceleme kapandığında.")]
    public UnityEvent onInspectEnd;

    public Transform VisualRoot => visualRoot != null ? visualRoot : transform;

    public string Title => displayName;

    public override void Interact() => Inspect();

    /// <summary>Kodla incelemeyi açar (ör. envanterdeki bir eşyaya tıklanınca).</summary>
    public void Inspect()
    {
        if (InspectionManager.Instance != null)
            InspectionManager.Instance.Inspect(this);
        else
            Debug.LogWarning($"[{name}] Sahnede InspectionManager yok.", this);
    }

#if UNITY_EDITOR
    // Component eklenince collider yoksa görsele oturan bir BoxCollider ekle
    private void Reset()
    {
        if (GetComponentInChildren<Collider>() != null) return;

        var box = UnityEditor.Undo.AddComponent<BoxCollider>(gameObject);
        if (GetComponent<Renderer>() != null) return; // kendi mesh'i varsa BoxCollider zaten oturur

        bool hasBounds = false;
        Bounds b = default;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!hasBounds) { b = r.bounds; hasBounds = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!hasBounds) return;

        box.center = transform.InverseTransformPoint(b.center);
        Vector3 size = transform.InverseTransformVector(b.size);
        box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
    }
#endif
}
