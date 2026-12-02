using UnityEngine;

/// <summary>
/// Boru bulmacasının tek karosu. Tıklanınca PipePuzzle'a haber verir; bulmaca mantıksal dönüşü yapar,
/// karo da kendini saat yönünde 90° döndürerek canlandırır. PipePuzzle tarafından kurulur, elle eklenmez.
/// </summary>
[DisallowMultipleComponent]
public class PipeTile : Interactable
{
    [HideInInspector] public PipePuzzle puzzle;
    [HideInInspector] public int index;

    // 0 = taban plakası, 1-2 = boru segmentleri
    [HideInInspector] public MeshFilter[] filters;
    [HideInInspector] public MeshRenderer[] renderers;

    private float angle;
    private float targetAngle;
    private float speed = 600f;

    public bool IsSpinning => angle != targetAngle;

    public override bool CanInteract => base.CanInteract && puzzle != null && puzzle.CanRotate(index);

    public override void Interact() => puzzle.RotateTile(index);

    /// <summary>Animasyonsuz: karoyu verilen adım sayısı kadar (saat yönünde 90°) çevrilmiş gösterir.</summary>
    public void SetSteps(int steps)
    {
        angle = targetAngle = -90f * (steps & 3);
        Apply();
    }

    /// <summary>Saat yönünde bir adım (90°) daha döner; dönüş bitince bulmacaya haber verir.</summary>
    public void Spin(float duration)
    {
        targetAngle -= 90f;
        speed = 90f / Mathf.Max(0.01f, duration);
    }

    private void Update()
    {
        if (!IsSpinning) return;

        // Kare takılmasında (sahne yükleme vb.) dönüş tek adımda bitmesin
        angle = Mathf.MoveTowards(angle, targetAngle, speed * Mathf.Min(Time.deltaTime, 0.05f));
        Apply();
        if (IsSpinning) return;

        angle = targetAngle = Mathf.Repeat(targetAngle, 360f);
        if (puzzle != null) puzzle.OnTileSettled(index);
    }

    private void Apply() => transform.localRotation = Quaternion.Euler(0f, 0f, angle);
}
