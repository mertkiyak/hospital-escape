using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Kilitli gizli bölme (Scene09: Lazarus koltuğunun kol kapağı). <see cref="door"/> Awake'te kilitlenir. <see cref="Reveal"/>
/// (ör. hafıza ekranının onAllSeen'i) bölmeyi açılmaya hazırlar; kamera <see cref="waitWhileIn"/> görünüşünden çıkınca
/// (oyuncu anıları bitirip Geri'ye basınca) <see cref="view"/>'e gider, varınca kapağın kilidi açılır ve kapak açılır.
/// Durum <see cref="PuzzleMemory"/>'de: dönüşte kapak kilitsiz ve açık (<see cref="onRestored"/>).
/// </summary>
[DisallowMultipleComponent]
public class HiddenCompartment : MonoBehaviour
{
    [Tooltip("Bölmenin kapağı.")]
    public OpenableDoor door;
    [Tooltip("Kapak açılırken kameranın gittiği yakın plan.")]
    public CameraView view;
    [Tooltip("Kamera bu görünüşteyken beklenir (ör. hafıza ekranı); çıkınca bölme gösterilir.")]
    public CameraView waitWhileIn;
    [Tooltip("Reveal çağrıldıktan sonra kamera yola çıkmadan önce beklenen süre (sn; ör. konsol düğmesi içeri girerken).")]
    public float revealDelay = 0.8f;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onRevealed;
    public UnityEvent onRestored;

    public bool Revealed { get; private set; }

    private string memoryKey;
    private bool pending;
    private float pendingSince;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        Revealed = PuzzleMemory.TryLoad(memoryKey, out int[] s) && s.Length > 0 && s[0] == 1;
        if (door == null) return;
        door.SetLocked(!Revealed);
    }

    private void Start()
    {
        if (!Revealed) return;
        if (door != null) door.SetOpenImmediate(true);
        onRestored?.Invoke();
    }

    /// <summary>Bölmeyi açar (kalıcı). Kamera bekleme görünüşündeyse oradan çıkınca.</summary>
    public void Reveal()
    {
        if (Revealed) return;
        Revealed = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        pending = true;
        pendingSince = Time.time;
    }

    private void Update()
    {
        if (!pending) return;
        CameraRig rig = CameraRig.Instance;
        if (rig == null) return;
        if (Time.time - pendingSince < revealDelay) return;
        if (GameUI.BlocksInput || InspectionManager.IsInspecting) return;
        if (waitWhileIn != null && (rig.Current == waitWhileIn || rig.IsBlending)) return;

        pending = false;
        // Geri tuşu, oyuncunun bulunduğu (odak görünüşündeyse onun geldiği) oda görünüşüne gelsin
        CameraView cur = rig.Current;
        if (view != null && cur != null)
        {
            if (!cur.IsFocusView) view.back = cur;
            else if (cur.back != null && !cur.back.IsFocusView) view.back = cur.back;
        }
        if (view != null) rig.GoToThen(view, Open);
        else Open();
    }

    private void Open()
    {
        if (door != null)
        {
            door.SetLocked(false);
            door.Open();
        }
        onRevealed?.Invoke();
    }
}
