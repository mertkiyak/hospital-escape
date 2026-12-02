using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Keypad'e doğru kod bir kez girilince bunu <see cref="PuzzleMemory"/>'de tutar; odaya dönünce kod tekrar sorulmaz.
/// Dönüşte tuşlar ve keypad'in odak bölgesi kapanır, ekranda "OK" yazar ve 'Geri Yüklenince' olayı çalışır
/// (kapı için sadece <c>SetLocked(false)</c>; <c>Open</c> bağlama, sahneye girer girmez kapı açılmasın).
/// <see cref="openDoor"/> atanmışsa doğru koddan sonra kamera önce genel görünüşe (<see cref="returnView"/>, boşsa
/// odak görünüşünün 'Geri'si) döner, kapı ancak vardıktan sonra açılır (onCorrect'e ayrıca Open bağlama).
/// Keypad'in kendi kök nesnesine eklenir. Keypad paketi vendored olduğundan bu ayrı bir bileşendir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(KeypadController))]
public class KeypadMemory : MonoBehaviour
{
    [Header("Kapı (Opsiyonel)")]
    [Tooltip("Doğru koddan sonra, kamera genel görünüşe döndükten sonra açılacak kapı (kilidi de açılır).")]
    public OpenableDoor openDoor;

    [Tooltip("Kapı açılmadan önce kameranın döneceği görünüş. Boşsa o anki odak görünüşünün 'Geri'si.")]
    public CameraView returnView;

    [Header("Olaylar")]
    [Tooltip("Kodu daha önce girilmiş keypad'in odasına dönülünce çalışır.")]
    public UnityEvent onRestored;

    private void Awake()
    {
        GetComponent<KeypadController>().onCorrect.AddListener(Remember);
    }

    private void Start()
    {
        if (!PuzzleMemory.TryLoad(PuzzleMemory.KeyOf(this), out int[] state) || state.Length != 1 || state[0] != 1) return;

        foreach (KeypadKey key in GetComponentsInChildren<KeypadKey>(true)) key.enabled = false;
        foreach (FocusZone zone in GetComponentsInChildren<FocusZone>(true)) zone.enabled = false;
        TMP_Text display = GetComponentInChildren<TMP_Text>(true);
        if (display != null) display.text = "OK";
        onRestored?.Invoke();
    }

    private void Remember()
    {
        PuzzleMemory.Save(PuzzleMemory.KeyOf(this), new[] { 1 });

        if (openDoor == null) return;
        openDoor.SetLocked(false);
        CameraRig rig = CameraRig.Instance;
        if (rig != null) rig.GoToThen(returnView, openDoor.Open);
        else openDoor.Open();
    }
}
