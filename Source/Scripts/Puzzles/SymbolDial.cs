using System.Collections;
using UnityEngine;

/// <summary>
/// Lazarus konsolundaki sembol kadranı (<see cref="SymbolDialPuzzle"/>). Tıklanınca kendi yerel Z ekseni
/// (panel normali, dışarı) etrafında bir adım saat yönünde döner; konum 0 ibre yukarıda.
/// Kadran topuzunun pivotu modelin pivotu olduğu için bu bileşen topuzun üstündeki <c>Kadran_n_Eksen</c>
/// pivot nesnesindedir; collider da onda.
/// </summary>
public class SymbolDial : Interactable
{
    public SymbolDialPuzzle puzzle;

    [Tooltip("Konum sayısı (sembol sayısı).")]
    [Min(2)] public int positions = 4;

    [Tooltip("Bir adımın dönme süresi (sn).")]
    [Min(0.01f)] public float turnDuration = 0.18f;

    [Tooltip("Saat yönü için işaret: izleyiciden bakınca ters dönüyorsa -1 yapın.")]
    public float direction = 1f;

    public int Position { get; private set; }
    public bool Turned { get; private set; }

    private Quaternion restRotation;
    private bool turning;

    private void Awake()
    {
        restRotation = transform.localRotation;
        if (puzzle == null) puzzle = GetComponentInParent<SymbolDialPuzzle>();
    }

    public override bool CanInteract => base.CanInteract && puzzle != null && !puzzle.Solved && !turning;

    public override void Interact()
    {
        if (!puzzle.CheckFacilityPower()) return;
        if (!puzzle.Powered) { puzzle.NotifyUnpowered(); return; }
        Sfx.Play(SoundIds.WheelTick, transform.position);
        StartCoroutine(TurnStep());
    }

    /// <summary>Animasyonsuz konuma getir (kayıttan geri yüklerken).</summary>
    public void SetPosition(int position, bool turned)
    {
        Position = ((position % positions) + positions) % positions;
        Turned = turned;
        transform.localRotation = RotationFor(Position);
    }

    private Quaternion RotationFor(int position) =>
        restRotation * Quaternion.AngleAxis(direction * 360f / positions * position, Vector3.forward);

    private IEnumerator TurnStep()
    {
        turning = true;
        Quaternion from = transform.localRotation;
        int next = (Position + 1) % positions;
        Quaternion to = RotationFor(next);
        for (float t = 0f; t < 1f; t += Time.deltaTime / turnDuration)
        {
            float e = 1f - (1f - t) * (1f - t);
            transform.localRotation = Quaternion.Slerp(from, to, e);
            yield return null;
        }
        transform.localRotation = to;
        Position = next;
        Turned = true;
        turning = false;
        puzzle.OnDialTurned(this);
    }
}
