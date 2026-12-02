using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Oyundaki tüm dünya tıklamalarını tek yerden yakalar. Dokunma/tıklama (sürükleme değil) bırakıldığında
/// kameradan ışın atar ve çarptığı nesneleri yakından uzağa doğru dolaşır:
/// - Tıklanabilir bir Interactable bulursa onun Interact()'ini çağırır.
/// - Şu an tıklanamayan bir Interactable'ın (ör. başka görünüşe ait eşya) içinden geçer.
/// - Interactable olmayan katı bir nesneye (duvar, mobilya) çarparsa durur.
/// İnceleme açıkken, kamera geçiş yaparken veya UI'a tıklanırken hiçbir şey yapmaz.
/// </summary>
[DisallowMultipleComponent]
public class InteractionController : MonoBehaviour
{
    [Header("Kamera")]
    [Tooltip("Boşsa bu nesnedeki Camera kullanılır.")]
    public Camera targetCamera;

    [Header("Tıklama")]
    [Tooltip("Tıklama ışınının çarpabileceği layer'lar.")]
    public LayerMask clickMask = Physics.DefaultRaycastLayers;

    public float maxClickDistance = 100f;

    [Tooltip("Basma ile bırakma arasında imleç bu kadar pikselden fazla kayarsa tıklama değil sürükleme sayılır. Yüksek DPI'lı ekranlarda TapSlop ile büyütülür.")]
    public float tapThreshold = 12f;

    private readonly RaycastHit[] hits = new RaycastHit[32];
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private static readonly HitDistanceComparer DistanceComparer = new HitDistanceComparer();

    private bool pointerDown;
    private bool pressValid;
    private Vector2 pressPos;
    private Vector2 lastPos;

    private void Awake()
    {
        if (targetCamera == null) targetCamera = GetComponent<Camera>();
        if (targetCamera == null) targetCamera = Camera.main;

        // İnceleme kopyaları tıklanmasın
        int inspectLayer = LayerMask.NameToLayer("Inspect");
        if (inspectLayer >= 0) clickMask &= ~(1 << inspectLayer);

        // Kapının arkası katmanı (PortalRenderFeature) sadece çizimi kırpar; o nesneler normal tıklanır
        int portalLayer = LayerMask.NameToLayer("KapiArkasi");
        if (portalLayer >= 0) clickMask |= 1 << portalLayer;
    }

    private void Update()
    {
        Pointer p = Pointer.current;
        if (p == null || targetCamera == null) return;

        if (p.press.isPressed) lastPos = p.position.ReadValue();

        if (p.press.wasPressedThisFrame)
        {
            pointerDown = true;
            pressPos = lastPos = p.position.ReadValue();
            pressValid = !IsBlocked() && !IsOverUi(pressPos);
        }

        // else değil: hızlı dokunuşta (ya da düşük kare hızında) basma ve bırakma aynı karede gelir
        if (pointerDown && p.press.wasReleasedThisFrame)
        {
            pointerDown = false;
            if (!pressValid || IsBlocked() || (lastPos - pressPos).magnitude > TapSlop(tapThreshold)) return;

            // Envanterde seçili eşya varsa, onu kabul eden hedefe dokunmak sürükleyip bırakmakla aynıdır
            InventoryItem selected = Inventory.Instance != null ? Inventory.Instance.Selected : null;
            if (selected != null)
            {
                IItemDropTarget dropTarget = PickDropTarget(lastPos, selected);
                if (dropTarget != null)
                {
                    dropTarget.AcceptItem(selected);
                    return;
                }
            }

            Interactable target = Pick(lastPos);
            if (target != null) target.Interact();
        }
    }

    /// <summary>Ekran noktasının altındaki, şu an tıklanabilir ilk Interactable. Yoksa null.</summary>
    public Interactable Pick(Vector2 screenPos)
    {
        Ray ray = targetCamera.ScreenPointToRay(screenPos);
        int count = Physics.RaycastNonAlloc(ray, hits, maxClickDistance, clickMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, 0, count, DistanceComparer);

        for (int i = 0; i < count; i++)
        {
            Collider col = hits[i].collider;
            Interactable interactable = col.GetComponentInParent<Interactable>();

            if (interactable == null)
            {
                // Sıradan trigger'lar (ses alanı vb.) tıklamayı engellemesin; katı nesneler engellesin
                if (col.isTrigger) continue;
                return null;
            }

            if (interactable.CanInteract) return interactable;
        }
        return null;
    }

    /// <summary>
    /// Ekran noktasının altında bu eşyayı kabul eden bırakma hedefi. Yoksa null. Tıklamayla aynı kural: trigger'lar ve
    /// şu an tıklanamayan Interactable'lar geçilir, katı nesneler engeller.
    /// </summary>
    public IItemDropTarget PickDropTarget(Vector2 screenPos, InventoryItem item)
    {
        if (IsBlocked()) return null;

        Ray ray = targetCamera.ScreenPointToRay(screenPos);
        int count = Physics.RaycastNonAlloc(ray, hits, maxClickDistance, clickMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, 0, count, DistanceComparer);

        for (int i = 0; i < count; i++)
        {
            Collider col = hits[i].collider;
            IItemDropTarget target = col.GetComponentInParent<IItemDropTarget>();
            if (target != null && target.CanAcceptItem(item)) return target;

            Interactable interactable = col.GetComponentInParent<Interactable>();
            if (col.isTrigger || (interactable != null && !interactable.CanInteract)) continue;
            return null;
        }
        return null;
    }

    private static bool IsBlocked()
    {
        return InspectionManager.IsInspecting || CameraRig.IsBusy || ArchiveCardViewer.IsOpen || PhotoAlbum.IsOpen || GameUI.BlocksInput;
    }

    /// <summary>
    /// Tıklama sayılacak en büyük kayma (piksel). Telefonda aynı parmak titremesi çok daha fazla piksele denk gelir;
    /// masaüstünde (düşük DPI) verilen değer aynen kalır.
    /// </summary>
    public static float TapSlop(float minPixels)
    {
        return Mathf.Max(minPixels, Screen.dpi * 0.08f);
    }

    // IsPointerOverGameObject dokunmanın ilk karesinde henüz güncel değil (EventSystem o parmağı işlemeden önce
    // false dönebilir, tık UI'ın içinden dünyaya geçer); bu yüzden UI'a doğrudan ışın atılır.
    private bool IsOverUi(Vector2 screenPos)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;

        es.RaycastAll(new PointerEventData(es) { position = screenPos }, uiHits);
        return uiHits.Count > 0;
    }

    private class HitDistanceComparer : IComparer<RaycastHit>
    {
        public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
