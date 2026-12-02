using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vana çarkı takılabilen tapa (Baglanti_Tapa). Envanterden sürüklenen <see cref="ValveWheel"/> buraya bırakılınca
/// tapanın ön yüzüne oturur, dışarıdan içeri gelirken çevrilerek sıkılır. Sadece malzemesi tapanınkiyle aynı olan çark
/// kabul edilir (her renk kendi tapasına); uymayan çark envanterdeki yuvasına geri döner.
/// Takılan çark Inventory'de takılı eşya olarak durur, odaya dönünce yerinde görünür. Kalıcıdır, geri alınmaz.
/// Kurulum: bileşeni tapanın renderer'ı olan nesneye (Govde) ekle. Tapanın yerel +Z'si dışarı bakmalıdır
/// (Baglanti_Tapa modelinde öyle). Collider yoksa Awake'te BoxCollider eklenir.
/// </summary>
[DisallowMultipleComponent]
public class ValveSocket : MonoBehaviour, IItemDropTarget
{
    [Header("Eşleşme")]
    [Tooltip("Kabul edilen çark malzemesi. Boşsa tapanın kendi gövde malzemesi (ilk renderer'ın ilk malzemesi).")]
    public Material matchMaterial;

    [Header("Oturma")]
    [Tooltip("Çarkın arka yüzünün oturduğu nokta, tapanın yerel +Z ekseninde (tapa ölçeğinde). " +
             "Baglanti_Tapa'nın ön yüzü 0.022'dedir.")]
    public float seatDepth = 0.022f;

    [Tooltip("Çarkın kendi ekseni etrafındaki başlangıç açısı (derece).")]
    public float seatRoll = 0f;

    [Header("Animasyon")]
    [Tooltip("Çarkın tapaya yaklaşmaya başladığı uzaklık (metre, dünya).")]
    public float approachDistance = 0.06f;

    [Tooltip("Takılırken toplam çevrilme açısı (derece); ters yöne çevirmek için eksi değer ver.")]
    public float turnAngle = 200f;

    [Tooltip("Takılma süresi (sn).")]
    public float duration = 0.9f;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Doğru çark takıldığında (animasyon bitince).")]
    public UnityEvent onPlaced;

    [Tooltip("Odaya dönüldüğünde çark zaten takılıysa.")]
    public UnityEvent onRestored;

    /// <summary>Takılı çark; yoksa null.</summary>
    public ValveWheel Current { get; private set; }

    public bool IsFilled => Current != null;

    private string memoryKey;
    private Transform mounted;
    private Vector3 seatLocal;
    private Quaternion seatRotation;
    private Vector3 outwardLocal;

    /// <summary>Kabul edilen malzeme.</summary>
    public Material MatchMaterial
    {
        get
        {
            if (matchMaterial != null) return matchMaterial;
            Renderer r = GetComponentInChildren<Renderer>(true);
            return r != null ? r.sharedMaterial : null;
        }
    }

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (GetComponentInChildren<Collider>(true) == null) gameObject.AddComponent<BoxCollider>();
    }

    private void Start()
    {
        InventoryItem placed = Inventory.Instance != null ? Inventory.Instance.PlacedAt(memoryKey) : null;
        if (placed == null || !(placed.Source is ValveWheel wheel)) return;

        // Odaya dönüldü: çark yerinde, animasyonsuz
        Current = wheel;
        Mount(wheel);
        ApplyPose(1f);
        onRestored?.Invoke();
    }

    public bool CanAcceptItem(InventoryItem item)
    {
        if (Current != null || item == null || !(item.Source is ValveWheel wheel)) return false;
        Material want = MatchMaterial;
        return want != null && wheel.MatchMaterial == want;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        if (!Inventory.Instance.Place(item, memoryKey)) return;

        Current = (ValveWheel)item.Source;
        Mount(Current);
        StartCoroutine(PlaceSequence());
    }

    // Dışarıdan gelir, son kısımda tapaya değip sıkılır
    private IEnumerator PlaceSequence()
    {
        Sfx.Play(SoundIds.ValveTurn, transform.position);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(duration, 0.01f))
        {
            ApplyPose(t);
            yield return null;
        }
        ApplyPose(1f);
        onPlaced?.Invoke();
    }

    // t = 0: tapanın önünde, t = 1: oturdu. Yaklaşma ilk %55'te biter, çevrilme baştan sona sürer (sona doğru yavaşlar)
    private void ApplyPose(float t)
    {
        if (mounted == null) return;

        float move = Mathf.Clamp01(t / 0.55f);
        move = 1f - (1f - move) * (1f - move);
        float turn = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        mounted.localPosition = seatLocal + outwardLocal * (1f - move);
        mounted.localRotation = seatRotation * Quaternion.AngleAxis(-turnAngle * (1f - turn), Vector3.forward);
    }

    // Çarkın görseli tapanın child'ında çizilir; asıl nesne envanterde pasif saklanmaya devam eder
    private void Mount(ValveWheel wheel)
    {
        if (mounted != null) Destroy(mounted.gameObject);

        Transform source = wheel.VisualRoot;
        Vector3 worldScale = source.lossyScale;

        // Kaynak envanterde pasif; kopya da pasif doğar, bileşenleri ayıklanmadan Awake çalışmaz
        GameObject copy = Instantiate(source.gameObject, transform, false);
        copy.name = "TakiliCark";
        StripToVisual(copy);

        mounted = copy.transform;
        Vector3 parentScale = transform.lossyScale;
        mounted.localScale = new Vector3(
            worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);

        // Çarkın arka yüzü (mesh'in en küçük z'si) tapanın ön yüzüne değsin
        MeshFilter mf = copy.GetComponent<MeshFilter>();
        float back = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.min.z : 0f;
        seatLocal = new Vector3(0f, 0f, seatDepth - back * mounted.localScale.z);
        seatRotation = Quaternion.AngleAxis(seatRoll, Vector3.forward);
        outwardLocal = new Vector3(0f, 0f, approachDistance / Mathf.Max(parentScale.z, 0.0001f));

        copy.SetActive(true);
    }

    private static void StripToVisual(GameObject go)
    {
        // Önce script'ler (RequireComponent bağımlılıkları), sonra collider vb.
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in go.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
    }
}
