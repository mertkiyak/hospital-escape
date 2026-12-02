using UnityEngine;

/// <summary>
/// Lazarus konsolunun kırmızı düğmesi: tıklanınca <see cref="SymbolDialPuzzle.PressButton"/>.
/// Çözülmeden basılırsa girip çıkar, çözüldükten sonra basılı kalır. Düğme nesnesinde (Konsol_Dugme) collider olmalı.
/// </summary>
public class ConsoleButton : Interactable
{
    public SymbolDialPuzzle puzzle;

    public override bool CanInteract => base.CanInteract && puzzle != null && !puzzle.ButtonPressed;

    public override void Interact() => puzzle.PressButton();
}
