using UnityEngine;

/// <summary>
/// Izgara şifre konsolunun bir tuşu (<see cref="GridCodePanel"/>). Tıklanınca panele bildirir; basılma animasyonu
/// ve ışık panelde. Nesnede collider olmalı (kurulumda BoxCollider eklenir).
/// </summary>
public class GridKey : Interactable
{
    public GridCodePanel panel;

    [Tooltip("Tuşun ızgaradaki yeri: satır * 5 + sütun (A1 = 0, E1 = 4, A2 = 5 ... E5 = 24).")]
    public int index;

    public override bool CanInteract => base.CanInteract && panel != null && panel.AcceptsInput;

    public override void Interact() => panel.Press(this);
}
