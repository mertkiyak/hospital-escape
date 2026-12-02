using System.Collections;
using UnityEngine;

/// <summary>
/// Kitap bulmacasındaki tek kitap (<see cref="BookShelfPuzzle"/>). Pivotu sırt yüzünün alt ortasındadır, yerel -Z
/// odaya bakar. Tıklamayı bulmacaya iletir; yerini de bulmaca belirler.
/// </summary>
[DisallowMultipleComponent]
public class ShelfBook : Interactable
{
    [Tooltip("Kitabın ait olduğu bulmaca.")]
    public BookShelfPuzzle puzzle;

    [Tooltip("Sırt genişliği (metre); kitaplar bu genişliğe göre yan yana dizilir.")]
    public float width = 0.07f;

    [Tooltip("Sırttaki resim parçası; seçilince ve bulmaca çözülünce parlar.")]
    public MeshRenderer spineArt;

    [Tooltip("Kitabın görseli; rafa konmamış kitapta (MedBook) kapalı kalır.")]
    public GameObject visual;

    [Header("Tepki")]
    [Tooltip("Oyun başlamadan tıklanınca kitabın sallanma açısı.")]
    public float wiggleAngle = 2.5f;

    public float wiggleDuration = 0.3f;

    /// <summary>Raftan öne çekilme miktarı (metre); bulmaca dizilimi hesaplarken kullanır.</summary>
    public float Pull { get; set; }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock block;

    public override bool CanInteract => base.CanInteract && puzzle != null && puzzle.AcceptsClick(this);

    public override void Interact() => puzzle.OnBookClicked(this);

    /// <summary>Sırt resminin parlaklığı; 0 materyalin kendi rengi.</summary>
    public void SetGlow(float brightness)
    {
        if (spineArt == null) return;

        block ??= new MaterialPropertyBlock();
        if (brightness <= 0f)
        {
            spineArt.SetPropertyBlock(null);
            return;
        }
        block.SetColor(BaseColorId, new Color(brightness, brightness, brightness, 1f));
        spineArt.SetPropertyBlock(block);
    }

    /// <summary>Kitap yerinden çıkmıyor: kısa bir sallanma.</summary>
    public void Wiggle()
    {
        StopAllCoroutines();
        StartCoroutine(WiggleRoutine());
    }

    private IEnumerator WiggleRoutine()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(wiggleDuration, 0.01f))
        {
            float angle = wiggleAngle * (1f - t) * Mathf.Sin(t * Mathf.PI * 4f);
            transform.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
            yield return null;
        }
        transform.localRotation = Quaternion.identity;
    }
}
