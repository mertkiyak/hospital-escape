using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Oyunun tek gerçek kamerasını yönetir: hangi CameraView'un aktif olduğunu seçer, oklar / geri butonu /
/// klavye ile görünüşler arasında geçiş yapar. Kamerayı hareket ettiren Cinemachine Brain'dir; bu script sadece
/// "şimdi hangi görünüş" sorusunu cevaplar. Ana kamera üzerinde, CinemachineBrain ile birlikte durur.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineBrain))]
public class CameraRig : MonoBehaviour
{
    public static CameraRig Instance { get; private set; }

    /// <summary>Kamera bir görünüşten diğerine geçerken true.</summary>
    public static bool IsBusy => Instance != null && Instance.IsBlending;

    [Header("Görünüşler")]
    [Tooltip("Sahne başladığında aktif olan görünüş. Boşsa sahnede bulunan ilk CameraView.")]
    public CameraView startView;

    [System.Serializable]
    public class EntryView
    {
        [Tooltip("Gelinen sahnenin adı (Build Settings'teki ad, ör. Scene02).")]
        public string fromScene;

        [Tooltip("Bu sahneden gelindiğinde başlanacak görünüş.")]
        public CameraView view;
    }

    [Tooltip("Gelinen sahneye göre başlangıç görünüşü (ör. Scene02'den gelince kapıya bakan görünüş). " +
             "Eşleşme yoksa veya sahne doğrudan açıldıysa Start View kullanılır.")]
    public EntryView[] entryViews;

    [Header("Arayüz")]
    [Tooltip("Aktif görünüşün sol komşusu yoksa gizlenir.")]
    public GameObject leftButton;

    [Tooltip("Aktif görünüşün sağ komşusu yoksa gizlenir.")]
    public GameObject rightButton;

    [Tooltip("Sadece odak görünüşlerinde (Geri alanı dolu) görünür.")]
    public GameObject backButton;

    [Header("Kontroller")]
    [Tooltip("A/D veya Sol/Sağ yön tuşlarıyla döndür; ESC, S, Aşağı ok veya sağ tık ile odaktan geri çık. " +
             "Oda görünüşünde (Geri yok) ESC duraklatma menüsünü açar.")]
    public bool enableKeyboardShortcuts = true;

    [Tooltip("Geçiş sürerken yeni komutları yok say.")]
    public bool blockInputWhileBlending = true;

    [Header("Oyun Alanı")]
    [Tooltip("Görüntüyü sağdaki envanter şeridinin solunda kalan alana ortala, dar ekranda sığacak kadar uzaklaştır; " +
             "kapalıysa sağ kenardaki nesneler şeridin altında kalır. Yalnız ortografik kamerada.")]
    public bool centerBesideInventory = true;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Aktif görünüş değiştiğinde (geçiş başlarken).")]
    public UnityEvent onViewChanged;

    public CameraView Current { get; private set; }

    public bool IsBlending => brain != null && brain.IsBlending;

    /// <summary>Kamera bu görünüşe vardı mı (aktif, Brain ona geçti ve geçiş bitti)?</summary>
    public bool HasArrived(CameraView view)
    {
        return view != null && Current == view && brain != null && !brain.IsBlending
               && brain.ActiveVirtualCamera == (ICinemachineCamera)view.Vcam;
    }

    private CinemachineBrain brain;

    private void OnEnable() => CinemachineCore.CameraUpdatedEvent.AddListener(OnCameraUpdated);
    private void OnDisable() => CinemachineCore.CameraUpdatedEvent.RemoveListener(OnCameraUpdated);

    // Görünüşler 16:9'a göre çerçevelendi; şeridin yanındaki alanda bu çerçevenin tamamı görünmeli
    private const float DesignAspect = 16f / 9f;

    // Brain her güncellemede konumu ve lensi baştan yazar, yani birikmez; aktif sanal kamera yokken yazmadığı için atlanır.
    // Açı değişmediğinden WallHider ve gökyüzü bantları etkilenmez.
    private void OnCameraUpdated(CinemachineBrain updated)
    {
        if (!centerBesideInventory || updated != brain || brain.ActiveVirtualCamera == null) return;

        Camera cam = brain.OutputCamera;
        if (cam == null || !cam.orthographic) return;

        float strip = InventoryUI.ScreenFraction;

        // Geniş telefonda (20:9) 1 kalır; 16:9 ve daha darda, şeritsiz görünen genişlik kalan alana sığsın
        float needed = Mathf.Min(cam.aspect, DesignAspect) / (cam.aspect * (1f - strip));
        cam.orthographicSize *= Mathf.Max(1f, needed);

        // Kamerayı şeridin yarısı kadar sağa almak, görüntüyü o kadar sola kaydırır
        float visibleWidth = 2f * cam.orthographicSize * cam.aspect;
        cam.transform.position += cam.transform.right * (visibleWidth * strip * 0.5f);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[CameraRig] Sahnede birden fazla CameraRig var, bu devre dışı.", this);
            enabled = false;
            return;
        }
        Instance = this;
        brain = GetComponent<CinemachineBrain>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        CameraView[] views = FindObjectsByType<CameraView>();
        foreach (CameraView v in views) v.SetLive(false);

        CameraView first = EntryViewFor(SceneDoorMemory.PreviousScene);
        if (first == null) first = startView != null ? startView : DefaultStartView(views);
        if (first == null)
        {
            Debug.LogWarning("[CameraRig] Sahnede CameraView yok.", this);
            UpdateUi();
            return;
        }
        Activate(first);
    }

    private CameraView EntryViewFor(string previousScene)
    {
        if (string.IsNullOrEmpty(previousScene) || entryViews == null) return null;
        foreach (EntryView e in entryViews)
            if (e != null && e.view != null && e.fromScene == previousScene)
                return e.view;
        return null;
    }

    // FindObjectsByType sırası garanti değil; odak görünüşüyle (ör. jeneratör yakın planı) başlamasın diye
    // oda görünüşlerini (Geri alanı boş) tercih et, aralarından adı alfabetik ilk olanı seç.
    private static CameraView DefaultStartView(CameraView[] views)
    {
        CameraView best = null;
        foreach (CameraView v in views)
        {
            if (best == null) { best = v; continue; }
            bool vRoom = v.back == null, bestRoom = best.back == null;
            if (vRoom != bestRoom ? vRoom : string.CompareOrdinal(v.name, best.name) < 0)
                best = v;
        }
        return best;
    }

    private void Update()
    {
        if (!enableKeyboardShortcuts || InspectionManager.IsInspecting || ArchiveCardViewer.IsOpen || PhotoAlbum.IsOpen || GameUI.BlocksInput) return;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                RotateLeft();
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                RotateRight();
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                // ESC (Android'de geri tuşu): odak görünüşünden geri çıkar, oda görünüşünde menüyü açar
                if (Current != null && Current.back != null) Back();
                else GameUI.RequestPause();
            }
            else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                Back();
        }

        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            Back();
    }

    /// <summary>Sol ok (UI butonu için).</summary>
    public void RotateLeft() => GoTo(Current != null ? Current.left : null);

    /// <summary>Sağ ok (UI butonu için).</summary>
    public void RotateRight() => GoTo(Current != null ? Current.right : null);

    /// <summary>Odak görünüşünden bir üst görünüşe döner (UI butonu için).</summary>
    public void Back() => GoTo(Current != null ? Current.back : null);

    /// <summary>Verilen görünüşe geçer. İnceleme açıkken veya (ayara göre) geçiş sürerken yok sayılır.</summary>
    public void GoTo(CameraView view)
    {
        if (view == null || view == Current) return;
        if (InspectionManager.IsInspecting || GameFlow.IsLoading) return;
        if (blockInputWhileBlending && IsBlending) return;
        if (Current != null) Sfx.Play(SoundIds.CameraMove);
        Activate(view);
    }

    /// <summary>
    /// Kamerayı <paramref name="view"/>'e (boşsa şu anki görünüşün <c>back</c>'ine, o da yoksa yerinde kalır) götürür,
    /// varınca <paramref name="then"/>'i çalıştırır (ör. odak görünüşünden genel görünüşe dönüp kapıyı açmak).
    /// Geçiş <paramref name="timeout"/> saniyede bitmezse yine de çalıştırır.
    /// </summary>
    public void GoToThen(CameraView view, System.Action then, float timeout = 3f)
    {
        if (view == null && Current != null) view = Current.back;
        StartCoroutine(GoToThenRoutine(view, then, timeout));
    }

    private System.Collections.IEnumerator GoToThenRoutine(CameraView view, System.Action then, float timeout)
    {
        if (view != null)
        {
            // Geçiş sürerken GoTo yok sayılır; o bitene kadar bekle
            for (float t = 0f; t < timeout && Current != view; t += Time.deltaTime)
            {
                GoTo(view);
                if (Current != view) yield return null;
            }
            for (float t = 0f; t < timeout && !HasArrived(view); t += Time.deltaTime) yield return null;
        }
        then?.Invoke();
    }

    private void Activate(CameraView view)
    {
        if (Current != null) Current.SetLive(false);
        Current = view;
        view.SetLive(true);
        UpdateUi();
        onViewChanged?.Invoke();
    }

    private void UpdateUi()
    {
        if (leftButton != null) leftButton.SetActive(Current != null && Current.left != null);
        if (rightButton != null) rightButton.SetActive(Current != null && Current.right != null);
        if (backButton != null) backButton.SetActive(Current != null && Current.back != null);
    }
}
