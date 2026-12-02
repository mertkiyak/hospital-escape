using UnityEngine;

/// <summary>
/// Arşiv çekmecesindeki bir harf grubu: sekmeye veya arkasındaki kâğıtlara tıklanınca o harfin hasta kartları açılır.
/// Collider'ları ArchiveShelfBuilder kurar; onlyInView = çekmecenin yakın plan görünüşü.
/// </summary>
[DisallowMultipleComponent]
public class ArchiveTab : Interactable
{
    [Header("Arşiv")]
    public ArchiveCardViewer viewer;

    [Tooltip("Açılacak kartların harfi (ör. Ç).")]
    public string letter;

    public override void Interact()
    {
        if (viewer != null) viewer.Open(letter);
    }
}
