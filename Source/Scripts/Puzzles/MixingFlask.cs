using UnityEngine;

/// <summary>
/// Karışım kabı (<see cref="MixingStation.flask"/>). Tıklanınca: karışım varsa bir tur karıştırır, karışım bozulduysa
/// kabı boşaltır. Tezgah görünüşünde tıklanır (<see cref="Interactable.onlyInView"/>).
/// </summary>
[DisallowMultipleComponent]
public class MixingFlask : Interactable
{
    public MixingStation station;

    public override bool CanInteract => base.CanInteract && station != null && !station.IsBusy && !station.IsComplete;

    public override void Interact()
    {
        if (station != null) station.ClickFlask();
    }
}
