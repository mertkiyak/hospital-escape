using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Şifreli güvenlik kasası: kapağa monte edilmiş keypad (<see cref="KeypadController"/>) doğru kodu alınca
/// çevirme kolu döner, sürgüler kapağın içine çekilir, kapak kilidi açılır ve kapak açılır.
/// Bir kez açılınca açık kalır; tuşlar artık tıklanmaz (tıklama kapağa geçer, kapak açılıp kapanabilir).
/// Kilidin açık olup olmadığı <see cref="PuzzleMemory"/>'de tutulur (odaya dönünce kilit açık kalır).
/// Kurulum: Hospital Escape > Bulmaca > Güvenlik Kasası Ekle.
/// </summary>
[DisallowMultipleComponent]
public class KeypadSafe : MonoBehaviour
{
    [Header("Parçalar")]
    public KeypadController keypad;

    [Tooltip("Kasanın kapağı (kilitli başlamalı).")]
    public OpenableDoor door;

    [Tooltip("Açılırken dönen çevirme kolu (opsiyonel). Pivotu kolun merkezinde olmalı.")]
    public Transform handle;

    [Tooltip("Kolun yerel dönme ekseni ve açısı.")]
    public Vector3 handleAxis = Vector3.forward;

    public float handleAngle = -90f;

    [Tooltip("Kapağın kilit kenarındaki sürgüler (opsiyonel); açılınca yerel 'Sürgü Çekilme' kadar kayar.")]
    public Transform bolts;

    public Vector3 boltRetract = new Vector3(0.029f, 0f, 0f);

    [Header("Açılma")]
    [Tooltip("Doğru koddan sonra (keypad 'OK' gösterirken) kolun dönmeye başlamasına kadar geçen süre.")]
    public float delay = 0.35f;

    [Range(0.05f, 2f)]
    public float handleDuration = 0.5f;

    [Tooltip("Kilit açılınca kapak kendiliğinden açılsın mı? Kapalıysa oyuncu kapağa tıklayarak açar.")]
    public bool openOnUnlock = true;

    [Tooltip("Doluysa keypad tuşları sadece bu görünüşte tıklanır ve kilitli kapağa tıklamak kamerayı buraya götürür.")]
    public CameraView focusView;

    [Header("Olaylar")]
    public UnityEvent onUnlocked;

    [Tooltip("Kilidi daha önce açılmış kasanın odasına dönülünce çalışır (onUnlocked yerine).")]
    public UnityEvent onRestored;

    public bool IsUnlocked { get; private set; }

    private string memoryKey;
    private Quaternion handleClosed;
    private Vector3 boltsClosed;
    private KeypadKey[] keys;

    private void Awake()
    {
        if (handle != null) handleClosed = handle.localRotation;
        if (bolts != null) boltsClosed = bolts.localPosition;
        keys = keypad != null ? keypad.GetComponentsInChildren<KeypadKey>(true) : new KeypadKey[0];

        if (focusView != null)
        {
            foreach (KeypadKey k in keys) k.onlyInView = focusView;
            if (door != null) door.onLockedClick.AddListener(GoToFocus);
        }
        if (keypad != null) keypad.onCorrect.AddListener(OnCorrectCode);
    }

    private void Start()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length != 1 || state[0] != 1) return;

        IsUnlocked = true;
        SetKeysEnabled(false);
        ApplyPose(1f);
        if (door != null) door.SetLocked(false);
        onRestored?.Invoke();
    }

    private void GoToFocus()
    {
        if (CameraRig.Instance != null) CameraRig.Instance.GoTo(focusView);
    }

    private void OnCorrectCode()
    {
        if (IsUnlocked) return;
        IsUnlocked = true;
        PuzzleMemory.Save(memoryKey ?? PuzzleMemory.KeyOf(this), new[] { 1 });
        SetKeysEnabled(false);
        StartCoroutine(Unlock());
    }

    private IEnumerator Unlock()
    {
        yield return new WaitForSeconds(delay);
        Sfx.Play(SoundIds.SafeOpen, transform.position); // kol döner, sürgüler çekilir
        for (float t = 0f; t < 1f; t += Mathf.Min(Time.deltaTime, 0.05f) / handleDuration)
        {
            ApplyPose(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        ApplyPose(1f);

        if (door != null)
        {
            door.SetLocked(false);
            if (openOnUnlock) door.Open();
        }
        onUnlocked?.Invoke();
    }

    // 0 = kilitli (kol düz, sürgüler dışarıda), 1 = açık
    private void ApplyPose(float t)
    {
        if (handle != null) handle.localRotation = handleClosed * Quaternion.AngleAxis(handleAngle * t, handleAxis);
        if (bolts != null) bolts.localPosition = boltsClosed + boltRetract * t;
    }

    private void SetKeysEnabled(bool value)
    {
        foreach (KeypadKey k in keys) k.enabled = value;
    }
}
