using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Toplanabilir eşya. Tıklanınca odadan kalkar ve ekran köşesindeki envantere uçar. Envanterde yuvaya bir kez
/// tıklamak eşyayı seçer, seçili yuvaya tekrar tıklamak eşyayı yuvadan büyüterek incelemeye açar.
/// Inspectable'dan türer: isim, açı, döndürme gibi inceleme ayarları envanterden incelerken de kullanılır.
/// Eşya Static (batching) işaretlenmemeli; tıklama için nesnede (veya child'larında) bir Collider olmalıdır.
/// </summary>
public class Pickup : Inspectable
{
    [Header("Envanter")]
    [Tooltip("Eşyanın kimliği; kapı/bulmaca gibi nesneler envanteri bununla sorgular (ör. \"anahtar_karti_mavi\"). " +
             "Boşsa sahne adı + hiyerarşi yolu kullanılır.")]
    public string itemId = "";

    [Tooltip("Envanterdeki simge. Boşsa toplanırken nesnenin kendisinden otomatik çekilir.")]
    public Sprite icon;

    [Header("Toplama Olayı (Opsiyonel)")]
    [Tooltip("Eşya envantere alındığında (ör. toplama sesi).")]
    public UnityEvent onPickedUp;

    public string ItemId => string.IsNullOrEmpty(itemId) ? autoId : itemId;

    /// <summary>Envantere alındıysa true; nesne artık envanterde pasif olarak saklanıyordur.</summary>
    public bool IsCollected { get; internal set; }

    private string autoId;

    public override bool CanInteract => !IsCollected && base.CanInteract;

    public override void Interact() => Collect();

    /// <summary>Eşyayı envantere alır (kodla da çağrılabilir, ör. bir bulmaca eşyayı oyuncuya verince).</summary>
    public void Collect() => CollectFrom(null);

    /// <summary>Envantere alır; uçuş verilen ekran alanından (piksel) başlar. Boşsa eşyanın odadaki yerinden.</summary>
    public void CollectFrom(Rect? fromScreenRect)
    {
        if (IsCollected) return;
        Inventory.GetOrCreate().Add(this, fromScreenRect);
    }

    private void Awake()
    {
        autoId = BuildAutoId();
    }

    private void Start()
    {
        // Sahne yeniden yüklendiğinde daha önce toplanmış eşya odada tekrar belirmesin
        if (!IsCollected && Inventory.Instance != null && Inventory.Instance.WasCollected(ItemId))
            Destroy(gameObject);
    }

    // Kardeş sırası da eklenir ki aynı isimli iki eşya aynı kimliği almasın.
    // Public: eşya kataloğu (editör) itemId'si boş eşyaların kimliğini de bununla bulur.
    public string BuildAutoId()
    {
        Transform t = transform;
        string path = $"{t.name}#{t.GetSiblingIndex()}";
        while (t.parent != null)
        {
            t = t.parent;
            path = $"{t.name}#{t.GetSiblingIndex()}/{path}";
        }
        return $"{gameObject.scene.name}:{path}";
    }
}
