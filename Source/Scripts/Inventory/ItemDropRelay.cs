using UnityEngine;

/// <summary>
/// Bırakma hedefinin hiyerarşisi dışında kalan bir nesneyi (ör. kapağın vidaları) de o hedefin parçası yapar:
/// envanterden bu nesneye bırakılan eşya <see cref="target"/>'a iletilir. Nesnede (veya child'larında) bir Collider olmalıdır.
/// </summary>
[DisallowMultipleComponent]
public class ItemDropRelay : MonoBehaviour, IItemDropTarget
{
    [Tooltip("Bırakılan eşyanın iletileceği bileşen (IItemDropTarget uygulamalı).")]
    public MonoBehaviour target;

    private IItemDropTarget Target => target as IItemDropTarget;

    public bool CanAcceptItem(InventoryItem item) => Target != null && Target.CanAcceptItem(item);

    public void AcceptItem(InventoryItem item) => Target?.AcceptItem(item);
}
