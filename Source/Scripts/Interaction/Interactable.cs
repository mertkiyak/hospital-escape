using UnityEngine;

/// <summary>
/// Tıklanabilen her şeyin ortak tabanı (inceleme, odak bölgesi, sahne geçişi, ileride kapı/eşya...).
/// Tıklamayı tek bir yer (InteractionController) yakalar, ışının çarptığı en yakın Interactable'ın
/// Interact()'ini çağırır. Nesnede (veya child'larında) bir Collider olmalıdır.
/// </summary>
public abstract class Interactable : MonoBehaviour
{
    [Header("Etkileşim")]
    [Tooltip("Doluysa sadece bu kamera görünüşündeyken tıklanabilir (ör. masanın üstündeki eşyalar sadece masa görünüşünde). " +
             "Tıklanamadığı anlarda tıklama arkasındaki nesneye geçer; böylece odadan masaya tıklamak masaya odaklanır.")]
    public CameraView onlyInView;

    /// <summary>Şu an tıklanabilir mi? False ise tıklama bu nesnenin içinden geçip arkasındakine gider.</summary>
    public virtual bool CanInteract
    {
        get
        {
            if (!isActiveAndEnabled) return false;
            if (onlyInView == null) return true;
            return CameraRig.Instance != null && CameraRig.Instance.Current == onlyInView;
        }
    }

    /// <summary>Oyuncu bu nesneye tıkladığında çağrılır.</summary>
    public abstract void Interact();
}
