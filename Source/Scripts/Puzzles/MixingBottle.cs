using UnityEngine;

/// <summary>
/// Karıştırma tezgahındaki sıvı şişesi. Tıklanınca (<see cref="Interactable.onlyInView"/> = tezgah görünüşü)
/// <see cref="MixingStation"/>'a bir doz döker: şişe kalkar, karışım kabının üstünde eğilir, sıvı akar, yerine döner.
/// Şişe tükenmez. Kimlik (<see cref="liquidId"/>) tarifteki adla aynı olmalı.
/// Pivot şişenin tabanında, ağız yerel +Y'de olmalı (LiquidBottleBuilder şişeleri böyledir).
/// </summary>
[DisallowMultipleComponent]
public class MixingBottle : Interactable
{
    [Tooltip("Tarifteki sıvının adı (ör. kirmizi, sari, yesil, mavi).")]
    public string liquidId = "kirmizi";

    [Tooltip("Akışın ve karışıma kattığı rengin rengi.")]
    public Color liquidColor = Color.red;

    [Tooltip("Şişenin döktüğü tezgah. Boşsa sahnede aranır.")]
    public MixingStation station;

    public override bool CanInteract => base.CanInteract && Station != null && !Station.IsBusy;

    private MixingStation Station
    {
        get
        {
            if (station == null) station = FindAnyObjectByType<MixingStation>();
            return station;
        }
    }

    public override void Interact()
    {
        if (Station != null) Station.Pour(this);
    }

    /// <summary>Şişenin boyu (dünya, metre); ağız pivotun bu kadar üstünde.</summary>
    public float Height
    {
        get
        {
            float h = 0f;
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
                h = Mathf.Max(h, r.bounds.max.y - transform.position.y);
            return h > 0.01f ? h : 0.15f;
        }
    }
}
