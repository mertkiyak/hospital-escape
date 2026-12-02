using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oyunun sahneler arası kalıcı arayüzü (DontDestroyOnLoad, oyun açılınca kendini kurar): sahne geçiş karartması,
/// oyun içi HUD (<see cref="GameHud"/>), duraklatma menüsü, ayarlar (<see cref="SettingsPanel"/>) ve onay penceresi.
/// ESC / Android geri tuşu: odak görünüşündeyken CameraRig geri çıkar; oda görünüşünde duraklatma menüsünü
/// (<see cref="RequestPause"/>) açar; menü açıkken en üstteki pencereyi kapatır.
/// Sıralama: HUD 90, envanter 100, arşiv kartları 200, inceleme 500, menüler 800, karartma 1000.
/// </summary>
[DisallowMultipleComponent]
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    /// <summary>Duraklatma / ayarlar / onay penceresi açık mı? Kapandığı karede de true kalır ki aynı ESC kamerayı da geri götürmesin.</summary>
    public static bool IsMenuOpen => (Instance != null && Instance.AnyOpen) || Time.frameCount == menuClosedFrame;

    /// <summary>Oyun duraklatıldı mı (Time.timeScale = 0)?</summary>
    public static bool IsPaused => Instance != null && Instance.paused;

    /// <summary>Dünya tıklamaları ve kamera kısayolları şu an yok sayılmalı mı (menü açık ya da sahne yükleniyor)?</summary>
    public static bool BlocksInput => IsMenuOpen || GameFlow.IsLoading || EndingScreen.BlocksInput || StartupLogo.Active;

    /// <summary>Sahne geçişi görüntüsü (kaydırma, yaklaşma, karartma) ekranda mı? RenderPacer bu sırada tam kare hızında çizer.</summary>
    public static bool IsTransitioning => Instance != null &&
        (Instance.sliding || (Instance.fader != null && Instance.fader.alpha > 0f) ||
         (Instance.snapshotCanvas != null && Instance.snapshotCanvas.gameObject.activeSelf));

    private static int menuClosedFrame = -1;

    [Header("Geçiş")]
    [Range(0.05f, 1.5f)] public float fadeOutTime = 0.25f;
    [Range(0.05f, 2f)] public float fadeInTime = 0.35f;

    public SettingsPanel Settings { get; private set; }

    private Canvas menuCanvas;
    private UiFade scrim;
    private UiFade pausePanel;
    private PauseMenu pauseMenu;
    private AchievementsPanel achievements;
    private bool achievementsFromSettings;
    private UiFade confirmPanel;
    private TMP_Text confirmTitle, confirmMessage, confirmOkLabel;
    private Action confirmAction;
    private Image confirmOkBg;

    private CanvasGroup fader;
    private CanvasGroup loadingGroup;
    private RectTransform spinner;

    private bool paused;
    private int menuOpenedFrame = -1;

    private bool AnyOpen => (pausePanel != null && pausePanel.Shown) || (Settings != null && Settings.IsOpen) ||
                            (achievements != null && achievements.IsOpen) || (confirmPanel != null && confirmPanel.Shown);

    // Fast Play static'leri sıfırlamaz
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        menuClosedFrame = -1;
        skyAlphaWorks = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot() => Ensure();

    public static GameUI Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("GameUI").AddComponent<GameUI>();
    }

    /// <summary>Oda görünüşünde ESC / menü butonu: oyunu duraklatıp menüyü açar.</summary>
    public static void RequestPause()
    {
        if (Instance != null) Instance.OpenPause();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        BuildMenus();
        BuildFader();
        gameObject.AddComponent<GameHud>();
        gameObject.AddComponent<TutorialHints>();
        gameObject.AddComponent<CollectibleToast>();
        gameObject.AddComponent<RoomNameToast>();
        gameObject.AddComponent<PowerNotice>();

        // Oyun her açılışta karanlıktan açılsın; ana menüden önce logo (StartupLogo)
        fader.alpha = 1f;
        StartCoroutine(FadeInAfterLoad());
        StartupLogo.ShowOnLaunch(transform);
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        if (snapshotRT != null)
        {
            snapshotRT.Release();
            Destroy(snapshotRT);
        }
        foreach (RenderTexture rt in new[] { incomingRT, oldSkyRT, newSkyRT })
        {
            if (rt == null) continue;
            rt.Release();
            Destroy(rt);
        }
        if (paused)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => UiKit.EnsureEventSystem();

    // Mobilde uygulama arka plana atılıp dönünce oyun duraklatılmış olsun
    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && Application.isMobilePlatform) OpenPause();
    }

    private void Update()
    {
        if (spinner != null && loadingGroup.alpha > 0f)
            spinner.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 360f);

        // Varsayılan eşik 10 piksel: yüksek DPI'lı telefonda titrek bir dokunuş tıklama yerine sürükleme sayılıyordu
        EventSystem events = EventSystem.current;
        if (events != null) events.pixelDragThreshold = Mathf.RoundToInt(InteractionController.TapSlop(10f));

        Keyboard kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame || GameFlow.IsLoading) return;
        if (Time.frameCount == menuOpenedFrame) return; // menüyü bu karede açan ESC kapatmasın

        if (confirmPanel.Shown) CloseConfirm();
        else if (achievements.IsOpen) CloseAchievements();
        else if (Settings.IsOpen) CloseSettings();
        else if (pausePanel.Shown) Resume();
    }

    // ---------------------------------------------------------------- Duraklatma

    public void OpenPause()
    {
        if (AnyOpen || GameFlow.IsLoading || GameFlow.InMainMenu || CameraRig.Instance == null) return;
        if (InspectionManager.IsInspecting || ArchiveCardViewer.IsOpen || PhotoAlbum.IsOpen || EndingScreen.BlocksInput) return;

        SetPaused(true);
        menuOpenedFrame = Time.frameCount;
        Sfx.Play(SoundIds.MenuOpen);
        scrim.Show();
        pauseMenu.Show();
    }

    public void Resume()
    {
        if (!pausePanel.Shown) return;
        Sfx.Play(SoundIds.MenuClose);
        pausePanel.Hide();
        scrim.Hide();
        SetPaused(false);
        MarkClosed();
    }

    private void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        Time.timeScale = value ? 0f : 1f;
        AudioListener.pause = value;
    }

    private void MarkClosed()
    {
        if (!AnyOpen) menuClosedFrame = Time.frameCount;
    }

    // ---------------------------------------------------------------- Ayarlar

    /// <summary>Ayarları açar (duraklatma menüsünden ya da ana menüden).</summary>
    public void OpenSettings()
    {
        if (Settings.IsOpen) return;
        menuOpenedFrame = Time.frameCount;
        if (pausePanel.Shown) pausePanel.Hide();
        scrim.Show();
        Settings.Open();
    }

    public void CloseSettings()
    {
        if (!Settings.IsOpen) return;
        Settings.Close();
        if (paused) pauseMenu.Show();
        else scrim.Hide();
        MarkClosed();
    }

    // ---------------------------------------------------------------- Başarımlar

    /// <summary>Başarımlar sayfasını açar (duraklatma menüsünden ya da ayarlar penceresinden); geri dönünce oraya döner.</summary>
    public void OpenAchievements()
    {
        if (achievements.IsOpen) return;
        menuOpenedFrame = Time.frameCount;
        achievementsFromSettings = Settings.IsOpen;
        if (Settings.IsOpen) Settings.Close();
        if (pausePanel.Shown) pausePanel.Hide();
        scrim.Show();
        achievements.Show();
    }

    public void CloseAchievements()
    {
        if (!achievements.IsOpen) return;
        achievements.Hide();
        if (achievementsFromSettings) Settings.Open();
        else if (paused) pauseMenu.Show();
        else scrim.Hide();
        MarkClosed();
    }

    // ---------------------------------------------------------------- Onay

    /// <summary>Evet/Hayır penceresi; onaylanınca <paramref name="onConfirm"/> çalışır.</summary>
    public void Confirm(string title, string message, string confirmLabel, Action onConfirm, bool danger = true)
    {
        menuOpenedFrame = Time.frameCount;
        confirmTitle.text = title;
        confirmMessage.text = message;
        confirmOkLabel.text = confirmLabel;
        confirmAction = onConfirm;
        var fx = confirmOkBg.GetComponent<UiButtonFx>();
        fx.normal = danger ? new Color(0.45f, 0.12f, 0.11f, 0.98f) : UiKit.AccentDark;
        fx.hover = Color.Lerp(fx.normal, Color.white, 0.12f);
        confirmOkBg.color = fx.normal;
        scrim.Show();
        confirmPanel.Show();
    }

    public void CloseConfirm()
    {
        if (!confirmPanel.Shown) return;
        confirmPanel.Hide();
        if (!paused && !Settings.IsOpen && !achievements.IsOpen) scrim.Hide();
        MarkClosed();
    }

    // ---------------------------------------------------------------- Sahne geçişi

    // Önden yüklenen (henüz etkinleştirilmemiş) sahne. Unity aynı anda yalnız bir bekleyen sahne tutar ve
    // bekleyen sahne etkinleşmeden sonraki LoadSceneAsync'ler başlamaz; bu yüzden tek kayıt.
    private AsyncOperation pendingOp;
    private string pendingScene;

    /// <summary>
    /// Sahneyi arka planda yüklemeye başlar ama etkinleştirmez (ör. kapı açılırken). Sonra aynı sahneye
    /// <see cref="LoadScene"/> çağrılırsa dosya okuma büyük ölçüde bitmiş olur. Geçişten vazgeçilirse
    /// bekleyen sahne bir sonraki geçişte karanlıkta etkinleştirilip atılır.
    /// </summary>
    internal void Preload(string sceneName)
    {
        if (pendingOp != null || GameFlow.IsLoading) return;
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null) return;
        op.allowSceneActivation = false;
        pendingOp = op;
        pendingScene = sceneName;
        // Kapı animasyonu takılmasın: arka plan yüklemesi ana iş parçacığına az zaman ayırsın
        Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;
    }

    /// <param name="focus">Geçişte görüntünün yaklaşacağı ekran noktası (0-1; ör. kapı). Boşsa ekran ortası.</param>
    internal void LoadScene(string sceneName, Vector2? focus = null)
    {
        StartCoroutine(LoadRoutine(sceneName, focus)); // odalar arası geçişte ses yok
    }

    private IEnumerator LoadRoutine(string sceneName, Vector2? focus)
    {
        GameFlow.IsLoading = true;
        fader.blocksRaycasts = true;

        // Yükleme geçiş animasyonuyla aynı anda başlasın (etkinleştirme görüntünün arkasında)
        AsyncOperation op = null;
        if (pendingOp != null && pendingScene == sceneName)
        {
            op = pendingOp;
            pendingOp = null;
        }
        else if (pendingOp == null)
        {
            op = SceneManager.LoadSceneAsync(sceneName);
            if (op != null) op.allowSceneActivation = false;
        }
        Application.backgroundLoadingPriority = ThreadPriority.Normal;

        // Karartma yerine son karenin görüntüsü alınır, yeni oda hazır olunca:
        // Kaydır: eski oda kapının ters yönüne çıkar, yeni oda kapının olduğu yandan gelip ortaya oturur.
        // Yaklaş: görüntü yaklaşarak yeni odanın içinde erir. Ekran hiç kararmaz.
        bool snap = false;
        sliding = false;
        if (transitionStyle != TransitionStyle.Karart)
        {
            bool menuInvolved = GameFlow.InMainMenu || sceneName == GameFlow.MainMenuScene;
            bool wantSlide = transitionStyle == TransitionStyle.Kaydir && focus.HasValue;
            if (!menuInvolved && CaptureWorld(wantSlide))
            {
                snap = true;
                sliding = wantSlide;
            }
            else
            {
                yield return new WaitForEndOfFrame();
                snap = CaptureScreen();
            }
        }
        if (snap) ShowSnapshot(focus ?? new Vector2(0.5f, 0.5f));
        else yield return Fade(1f, fadeOutTime);

        // Menüler görüntünün arkasında kapansın, oyun devam etsin
        if (Settings.IsOpen) Settings.Close(true);
        achievements.Hide(true);
        pausePanel.Hide(true);
        confirmPanel.Hide(true);
        scrim.Hide(true);
        SetPaused(false);

        Application.backgroundLoadingPriority = ThreadPriority.High;
        float elapsed = 0f;

        // Vazgeçilmiş başka bir önden yükleme yolu tıkıyorsa önce onu bitir (görünmeden), sonra asıl sahne
        if (pendingOp != null)
        {
            AsyncOperation stale = pendingOp;
            pendingOp = null;
            stale.allowSceneActivation = true;
            while (!stale.isDone)
            {
                elapsed += Time.unscaledDeltaTime;
                TickLoading(elapsed);
                yield return null;
            }
            op = SceneManager.LoadSceneAsync(sceneName);
        }

        if (op != null) op.allowSceneActivation = true;
        while (op != null && !op.isDone)
        {
            elapsed += Time.unscaledDeltaTime;
            TickLoading(elapsed);
            yield return null;
        }
        Application.backgroundLoadingPriority = ThreadPriority.Normal;

        yield return FadeInAfterLoad(snap);
    }

    private void TickLoading(float elapsed)
    {
        TickSnapshotHold();
        if (elapsed > 0.25f) loadingGroup.alpha = Mathf.MoveTowards(loadingGroup.alpha, 1f, Time.unscaledDeltaTime * 4f);
    }

    // Büyük sahnelerde yüklemeden sonraki ilk kareler takılır; kareler oturunca aç
    private IEnumerator FadeInAfterLoad(bool snap = false)
    {
        GameFlow.IsLoading = true;
        fader.blocksRaycasts = true;
        float waited = 0f;
        do
        {
            yield return null;
            waited += Time.unscaledDeltaTime;
            if (snap) TickSnapshotHold();
            loadingGroup.alpha = Mathf.MoveTowards(loadingGroup.alpha, 0f, Time.unscaledDeltaTime * 4f);
        } while (Time.unscaledDeltaTime > 0.05f && waited < 1.2f);

        loadingGroup.alpha = 0f;
        GameFlow.IsLoading = false;
        fader.blocksRaycasts = false;
        if (snap && sliding) yield return SlideRooms();
        else if (snap) yield return RevealSnapshot();
        else yield return Fade(0f, fadeInTime);
    }

    // ---------------------------------------------------------------- Geçiş görüntüsü

    public enum TransitionStyle
    {
        [Tooltip("Eski oda kapının ters yönüne kayıp gider, yeni oda kapının yanından gelir.")] Kaydir,
        [Tooltip("Görüntü kapıya doğru yaklaşarak yeni odanın içinde erir.")] Yaklas,
        [Tooltip("Eski usul: ekran kararır, yeni oda karanlıktan açılır.")] Karart
    }

    [Header("Görüntülü Geçiş")]
    [Tooltip("Oda geçişinin biçimi. Odak noktası verilmeyen geçişler ve ana menü geçişleri Kaydır yerine Yaklaş kullanır.")]
    public TransitionStyle transitionStyle = TransitionStyle.Kaydir;

    [Tooltip("Kaydırma süresi, sn.")]
    [Range(0.2f, 2f)] public float slideTime = 0.8f;

    [Tooltip("Kayarken eski odanın kararacağı / yeni odanın açılacağı parlaklık (1 = hiç).")]
    [Range(0.3f, 1f)] public float slideShade = 0.7f;

    [Tooltip("Görüntünün geçiş boyunca toplam yaklaşma oranı (0.08 = %8).")]
    [Range(0f, 0.3f)] public float transitionZoom = 0.08f;

    [Tooltip("Yeni odanın belirme (erime) süresi, sn.")]
    [Range(0.1f, 2f)] public float revealTime = 0.6f;

    private Canvas snapshotCanvas;
    private RawImage snapshot;
    private RenderTexture snapshotRT;
    private float snapshotHold;

    // Kaydırma: gelen odanın canlı görüntüsü + iki görüntü çapraz kayarken açılan köşeleri örten zemin
    private RawImage incoming;
    private Image slideBackdrop;
    private RenderTexture incomingRT;
    private bool sliding;
    private Vector2 slideFocus;

    // Gökyüzü katmanları (kaydırmada odalardan ayrı): eskisi tıklama anında bir kez, yenisi her kare çizilir
    private RawImage oldSky, newSky;
    private RenderTexture oldSkyRT, newSkyRT;
    private bool skySplit;

    [Tooltip("Gökyüzünün odalara göre kayma oranı (0 = sabit, 1 = odalarla aynı). Küçük değer derinlik verir.")]
    [Range(0f, 1f)] public float skyParallax = 0.18f;

    // Yaklaşmanın yükleme sırasında ulaşılan payı (kalanı belirirken)
    private const float HoldZoomShare = 0.35f;

    private bool EnsureSnapshotTexture() => EnsureScreenTexture(ref snapshotRT, "GecisGoruntusu");

    private static bool EnsureScreenTexture(ref RenderTexture rt, string name)
    {
        int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        if (rt != null && (rt.width != w || rt.height != h))
        {
            rt.Release();
            Destroy(rt);
            rt = null;
        }
        if (rt == null)
        {
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = name,
                hideFlags = HideFlags.DontSave
            };
            if (!rt.Create()) return false;
        }
        return true;
    }

    private static Camera RoomCamera()
    {
        CameraRig rig = CameraRig.Instance;
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        return cam != null && cam.isActiveAndEnabled ? cam : null;
    }

    // Kamerayı bir kez de hedef dokuya çizer (ekrana çizmeye devam eder)
    private static bool RenderInto(Camera cam, RenderTexture target)
    {
        RenderTexture previous = cam.targetTexture;
        cam.targetTexture = target;
        try { cam.Render(); }
        catch (Exception e)
        {
            Debug.LogWarning($"[GameUI] Geçiş görüntüsü alınamadı: {e.Message}");
            cam.targetTexture = previous;
            return false;
        }
        cam.targetTexture = previous;
        return true;
    }

    // Odayı gökyüzüsüz (saydam zeminle) ya da yalnız gökyüzünü çizer. Kaydırmada oda ile gökyüzü ayrı katmanlardır:
    // odalar kayar, gökyüzleri kendi aralarında (yavaş kayarak, erirken, bantlar yerine oturarak) geçer.
    private static bool RenderLayer(Camera cam, RenderTexture target, bool skyOnly)
    {
        CameraClearFlags flags = cam.clearFlags;
        Color background = cam.backgroundColor;
        int mask = cam.cullingMask;
        if (skyOnly) { cam.clearFlags = CameraClearFlags.Skybox; cam.cullingMask = 0; }
        else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; }
        bool ok = RenderInto(cam, target);
        cam.clearFlags = flags;
        cam.backgroundColor = background;
        cam.cullingMask = mask;
        return ok;
    }

    // Saydam zemin korunuyor mu (post-processing alfayı silebilir)? Oturumda bir kez, köşedeki pikselden bakılır.
    private static int skyAlphaWorks = -1;

    private static bool RoomAlphaWorks(RenderTexture roomOnly)
    {
        if (skyAlphaWorks >= 0) return skyAlphaWorks == 1;
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = roomOnly;
        var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        probe.ReadPixels(new Rect(1, 1, 1, 1), 0, 0, false);
        RenderTexture.active = prev;
        float a = probe.GetPixel(0, 0).a;
        Destroy(probe);
        skyAlphaWorks = a < 0.5f ? 1 : 0;
        if (skyAlphaWorks == 0) Debug.Log("[GameUI] Oda görüntüsünde saydam zemin yok; gökyüzü odayla birlikte kayacak.");
        return skyAlphaWorks == 1;
    }

    // Oda kamerası arayüzsüz çizilir; görüntü HUD ve envanterin altında durur, onlar canlı kalır
    private bool CaptureWorld(bool separateSky)
    {
        Camera cam = RoomCamera();
        if (cam == null || !EnsureSnapshotTexture()) return false;

        skySplit = false;
        if (separateSky && EnsureScreenTexture(ref oldSkyRT, "GecisEskiGokyuzu") &&
            RenderLayer(cam, snapshotRT, false) && RoomAlphaWorks(snapshotRT) && RenderLayer(cam, oldSkyRT, true))
            skySplit = true;
        else if (!RenderInto(cam, snapshotRT)) return false;

        snapshot.uvRect = new Rect(0f, 0f, 1f, 1f);
        snapshotCanvas.sortingOrder = 80; // HUD (90) ve envanterin (100) altında
        return true;
    }

    // Ana menüden / ana menüye: ekranın tamamı (arayüz dahil) alınır, görüntü her şeyin üstünde durur
    private bool CaptureScreen()
    {
        if (!EnsureSnapshotTexture()) return false;
        ScreenCapture.CaptureScreenshotIntoRenderTexture(snapshotRT);
        // D3D / Metal / Vulkan'da ekran görüntüsü ters gelir
        snapshot.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
        snapshotCanvas.sortingOrder = 999; // karartmanın (1000) ve "Yükleniyor"un altında
        return true;
    }

    private void ShowSnapshot(Vector2 focus)
    {
        snapshot.texture = snapshotRT;
        RectTransform rt = snapshot.rectTransform;
        rt.pivot = sliding ? new Vector2(0.5f, 0.5f) : new Vector2(Mathf.Clamp01(focus.x), Mathf.Clamp01(focus.y));
        rt.anchoredPosition = Vector2.zero;
        rt.localScale = Vector3.one;
        snapshot.color = Color.white;
        snapshotHold = 0f;
        slideFocus = focus;
        incoming.gameObject.SetActive(false);
        slideBackdrop.gameObject.SetActive(false);
        newSky.gameObject.SetActive(false);
        oldSky.gameObject.SetActive(skySplit);
        if (skySplit) PlaceSky(oldSky, oldSkyRT, Vector2.zero, 1f);
        snapshotCanvas.gameObject.SetActive(true);
    }

    // Gökyüzü görüntüsü kaydırılınca kenarı açılmasın diye kayma kadar büyütülür (merkezden)
    private void PlaceSky(RawImage sky, Texture tex, Vector2 offset, float alpha)
    {
        Rect r = ((RectTransform)snapshotCanvas.transform).rect;
        float cover = 1f + 2f * Mathf.Max(Mathf.Abs(offset.x) / Mathf.Max(1f, r.width), Mathf.Abs(offset.y) / Mathf.Max(1f, r.height));
        sky.texture = tex;
        sky.rectTransform.anchoredPosition = offset;
        sky.rectTransform.localScale = new Vector3(cover, cover, 1f);
        sky.color = new Color(1f, 1f, 1f, alpha);
    }

    // Takılan karelerde (sahne etkinleşirken) görüntü sıçramasın: kare süresi sınırlanır
    private void TickSnapshotHold()
    {
        if (!snapshotCanvas.gameObject.activeSelf || sliding) return;
        snapshotHold += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        float k = 1f - Mathf.Exp(-snapshotHold * 1.6f);
        snapshot.rectTransform.localScale = Vector3.one * (1f + transitionZoom * HoldZoomShare * k);
    }

    private IEnumerator RevealSnapshot()
    {
        float startScale = snapshot.rectTransform.localScale.x;
        float endScale = 1f + transitionZoom;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / revealTime);
            float fade = t * t * (3f - 2f * t);
            float grow = 1f - (1f - t) * (1f - t);
            snapshot.rectTransform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, grow);
            snapshot.color = new Color(1f, 1f, 1f, 1f - fade);
            if (skySplit) oldSky.color = snapshot.color;
            yield return null;
        }
        snapshotCanvas.gameObject.SetActive(false);
        snapshot.texture = null;
        oldSky.gameObject.SetActive(false);
        skySplit = false;
    }

    // Eski oda kapının ters yönüne kayıp çıkar; yeni oda (canlı, her kare yeniden çizilir) kapının
    // olduğu yandan onunla bitişik gelip ortaya oturur. Kapı köşedeyse kayma çaprazdır (izometrik duvar yönü).
    private IEnumerator SlideRooms()
    {
        Camera cam = RoomCamera();
        bool sky = skySplit && EnsureScreenTexture(ref newSkyRT, "GecisYeniGokyuzu");
        if (cam == null || !EnsureScreenTexture(ref incomingRT, "GecisYeniOda") || !RenderIncoming(cam, sky))
        {
            yield return RevealSnapshot();
            yield break;
        }

        Rect canvasRect = ((RectTransform)snapshotCanvas.transform).rect;
        float w = Mathf.Max(1f, canvasRect.width), h = Mathf.Max(1f, canvasRect.height);

        // Yön: oyun alanının ortasından (envanter şeridinin solu) kapıya, arayüz birimiyle
        float centerX = 0.5f * (1f - Mathf.Clamp01(InventoryUI.ScreenFraction));
        Vector2 fromCenter = slideFocus - new Vector2(centerX, 0.5f);
        Vector2 dir = fromCenter.sqrMagnitude < 0.04f * 0.04f ? Vector2.up : new Vector2(fromCenter.x * w, fromCenter.y * h).normalized;

        // Görüntünün ekrandan tamamen çıkması için gereken yol; iki görüntü bu kadar arayla bitişik durur
        float dist = Mathf.Min(Mathf.Abs(dir.x) > 1e-4f ? w / Mathf.Abs(dir.x) : float.MaxValue,
                               Mathf.Abs(dir.y) > 1e-4f ? h / Mathf.Abs(dir.y) : float.MaxValue);
        Vector2 span = dir * dist;

        incoming.texture = incomingRT;
        incoming.uvRect = new Rect(0f, 0f, 1f, 1f);
        incoming.rectTransform.anchoredPosition = span;
        incoming.color = new Color(slideShade, slideShade, slideShade, 1f);
        incoming.gameObject.SetActive(true);
        slideBackdrop.gameObject.SetActive(!sky);

        // Gökyüzü: yeni odanınki kapı yanından yavaşça kayıp eskisinin üstünde belirir; bantları da
        // odaya girişteki gibi kayarak yerine oturur (RoomSkyboxIntro yeniden başlatılır)
        Vector2 skySpan = span * skyParallax;
        if (sky)
        {
            newSky.gameObject.SetActive(true);
            PlaceSky(newSky, newSkyRT, skySpan, 0f);
            RoomSkyboxIntro intro = cam.GetComponent<RoomSkyboxIntro>();
            if (intro != null && intro.isActiveAndEnabled)
            {
                intro.enabled = false;
                intro.enabled = true;
            }
        }

        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / slideTime);
            // Yavaş kalkış, yavaş varış (kübik)
            float e = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;

            Vector2 old = -span * e;
            snapshot.rectTransform.anchoredPosition = old;
            incoming.rectTransform.anchoredPosition = old + span;

            float oldShade = Mathf.Lerp(1f, slideShade, e), newShade = Mathf.Lerp(slideShade, 1f, e);
            snapshot.color = new Color(oldShade, oldShade, oldShade, 1f);
            incoming.color = new Color(newShade, newShade, newShade, 1f);

            if (sky)
            {
                PlaceSky(oldSky, oldSkyRT, -skySpan * e, 1f);
                PlaceSky(newSky, newSkyRT, skySpan * (1f - e), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e * 1.25f)));
            }

            if (t < 1f)
            {
                yield return null;
                if (cam == null) break;
                RenderIncoming(cam, sky); // yeni oda ve gökyüzü kayarken de canlı (kapı kapanıyor, bantlar oturuyor)
            }
        }

        snapshotCanvas.gameObject.SetActive(false);
        incoming.gameObject.SetActive(false);
        slideBackdrop.gameObject.SetActive(false);
        oldSky.gameObject.SetActive(false);
        newSky.gameObject.SetActive(false);
        oldSky.texture = null;
        newSky.texture = null;
        skySplit = false;
        snapshot.texture = null;
        incoming.texture = null;
        snapshot.rectTransform.anchoredPosition = Vector2.zero;
        sliding = false;
    }

    private bool RenderIncoming(Camera cam, bool sky) =>
        sky ? RenderLayer(cam, incomingRT, false) && RenderLayer(cam, newSkyRT, true) : RenderInto(cam, incomingRT);

    private IEnumerator Fade(float target, float duration)
    {
        float start = fader.alpha;
        for (float t = 0f; t < 1f;)
        {
            t = duration > 0f ? Mathf.Min(1f, t + Time.unscaledDeltaTime / duration) : 1f;
            fader.alpha = Mathf.Lerp(start, target, t * t * (3f - 2f * t));
            yield return null;
        }
    }

    // ---------------------------------------------------------------- Kurulum

    private void BuildMenus()
    {
        menuCanvas = UiKit.CreateCanvas("MenuCanvas", transform, 800);

        Image scrimImg = UiKit.CreateImage("Scrim", menuCanvas.transform, UiKit.Scrim, null, true);
        UiKit.Stretch(scrimImg.rectTransform);
        scrim = AddFade(scrimImg.gameObject, null);

        BuildPausePanel();

        Settings = SettingsPanel.Build(menuCanvas.transform, this);
        achievements = AchievementsPanel.Build(menuCanvas.transform, this);

        BuildConfirmPanel();
    }

    private void BuildPausePanel()
    {
        pauseMenu = PauseMenu.Build(menuCanvas.transform, this);
        pausePanel = pauseMenu.Fade;
    }

    private void BuildConfirmPanel()
    {
        RectTransform root = UiKit.CreateRect("Onay", menuCanvas.transform);
        UiKit.Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();

        Image panel = UiKit.CreatePanel("Panel", root, UiKit.PanelSolid, 28f, true);
        UiKit.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 340f));
        confirmPanel = AddFade(root.gameObject, panel.rectTransform);

        confirmTitle = UiKit.CreateText("Baslik", panel.transform, "", 40f, UiKit.Text,
            TextAlignmentOptions.Center, FontStyles.Bold);
        UiKit.Place(confirmTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(620f, 56f));
        confirmTitle.characterSpacing = 4f;

        confirmMessage = UiKit.CreateText("Mesaj", panel.transform, "", 27f, UiKit.TextDim);
        confirmMessage.textWrappingMode = TextWrappingModes.Normal;
        confirmMessage.lineSpacing = 8f;
        UiKit.Place(confirmMessage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(600f, 110f));

        Button cancel = UiKit.CreateButton("Vazgec", panel.transform, new Vector2(280f, 72f), 16f, CloseConfirm,
            label: "Vazgeç", labelSize: 29f);
        UiKit.Place((RectTransform)cancel.transform, new Vector2(0.5f, 0f), new Vector2(-150f, 40f), new Vector2(280f, 72f));
        ((RectTransform)cancel.transform).pivot = new Vector2(0.5f, 0f);

        Button ok = UiKit.CreateButton("Onayla", panel.transform, new Vector2(280f, 72f), 16f, () =>
        {
            Action action = confirmAction;
            CloseConfirm();
            action?.Invoke();
        }, label: "Tamam", labelSize: 29f);
        UiKit.Place((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(150f, 40f), new Vector2(280f, 72f));
        ((RectTransform)ok.transform).pivot = new Vector2(0.5f, 0f);
        confirmOkBg = ok.GetComponent<Image>();
        confirmOkLabel = ok.GetComponentInChildren<TMP_Text>();

        confirmPanel.Hide(true);
    }

    private void BuildFader()
    {
        Canvas canvas = UiKit.CreateCanvas("FadeCanvas", transform, 1000);
        Image black = UiKit.CreateImage("Karartma", canvas.transform, new Color(0.005f, 0.007f, 0.01f, 1f), null, true);
        UiKit.Stretch(black.rectTransform);
        fader = black.gameObject.AddComponent<CanvasGroup>();
        fader.alpha = 0f;
        fader.blocksRaycasts = false;
        fader.interactable = false;

        // Geçiş görüntüsü (kendi kanvası; sırası çekim türüne göre 80 ya da 999)
        snapshotCanvas = UiKit.CreateCanvas("GecisCanvas", transform, 999);
        slideBackdrop = UiKit.CreateImage("KaydirmaZemini", snapshotCanvas.transform, new Color(0.11f, 0.11f, 0.12f, 1f), null, false);
        UiKit.Stretch(slideBackdrop.rectTransform);
        slideBackdrop.gameObject.SetActive(false);
        oldSky = CreateRawImage("GecisEskiGokyuzu");
        newSky = CreateRawImage("GecisYeniGokyuzu");
        oldSky.gameObject.SetActive(false);
        newSky.gameObject.SetActive(false);
        snapshot = CreateRawImage("GecisGoruntusu");
        incoming = CreateRawImage("GecisYeniOda");
        incoming.gameObject.SetActive(false);
        snapshotCanvas.gameObject.SetActive(false);

        // "Yükleniyor" karartmanın değil kanvasın çocuğu: görüntülü geçişte de görünsün
        RectTransform loading = UiKit.CreateRect("Yukleniyor", canvas.transform);
        UiKit.Place(loading, new Vector2(1f, 0f), new Vector2(-56f, 48f), new Vector2(320f, 56f));
        loadingGroup = loading.gameObject.AddComponent<CanvasGroup>();
        loadingGroup.alpha = 0f;

        Image spin = UiKit.CreateImage("Spinner", loading, UiKit.Accent, UiKit.Spinner);
        UiKit.Place(spin.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(48f, 48f));
        spin.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        spinner = spin.rectTransform;

        TMP_Text text = UiKit.CreateText("Yazi", loading, "Yükleniyor", 26f, UiKit.TextDim, TextAlignmentOptions.Right);
        text.characterSpacing = 3f;
        UiKit.Place(text.rectTransform, new Vector2(1f, 0.5f), new Vector2(-72f, 0f), new Vector2(240f, 56f));
    }

    // ---------------------------------------------------------------- Yardımcılar

    private RawImage CreateRawImage(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(snapshotCanvas.transform, false);
        var img = go.GetComponent<RawImage>();
        img.raycastTarget = false;
        UiKit.Stretch(img.rectTransform);
        return img;
    }

    private static UiFade AddFade(GameObject go, RectTransform scaleTarget)
    {
        if (!go.TryGetComponent(out CanvasGroup _)) go.AddComponent<CanvasGroup>();
        var fade = go.AddComponent<UiFade>();
        fade.scaleTarget = scaleTarget;
        return fade;
    }
}
