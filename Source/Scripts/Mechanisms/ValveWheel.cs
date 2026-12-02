using UnityEngine;

/// <summary>
/// Toplanabilen vana çarkı. Envantere alınır, oradan sürüklenip aynı malzemeli (aynı renkli) bir tapaya
/// (<see cref="ValveSocket"/>) bırakılınca tapaya oturur ve biraz çevrilerek sıkılır. Başka renkli tapa kabul etmez.
/// Eşleşme çarkın ilk renderer'ının ilk malzemesine bakar; farklı bir malzemeyle eşleşsin istersen
/// <see cref="matchMaterial"/>'ı doldur.
/// </summary>
public class ValveWheel : Pickup
{
    [Header("Vana Çarkı")]
    [Tooltip("Tapayla eşleşmede kullanılacak malzeme. Boşsa çarkın kendi malzemesi kullanılır.")]
    public Material matchMaterial;

    /// <summary>Tapayla karşılaştırılan malzeme.</summary>
    public Material MatchMaterial
    {
        get
        {
            if (matchMaterial != null) return matchMaterial;
            Renderer r = VisualRoot.GetComponentInChildren<Renderer>(true);
            return r != null ? r.sharedMaterial : null;
        }
    }
}
