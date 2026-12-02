/// <summary>
/// Envanterden sürüklenen eşyanın bırakılabildiği dünya nesnesi (ör. pikap). Nesnede veya child'larında bir Collider
/// olmalıdır; bırakma noktasını InteractionController.PickDropTarget bulur. Eşya envanterde seçiliyken hedefe
/// dokunmak da (InteractionController) AcceptItem'ı çağırır.
/// </summary>
public interface IItemDropTarget
{
    /// <summary>Bu eşya şu an buraya bırakılabilir mi?</summary>
    bool CanAcceptItem(InventoryItem item);

    /// <summary>Eşya bırakıldı. Eşyayı envanterden çıkarmak hedefin işidir.</summary>
    void AcceptItem(InventoryItem item);
}
