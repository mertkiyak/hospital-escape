using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Animasyonlu bir sıra (kart okutma, sigorta takma...) oynatan mekanizmalar. IsBusy true iken
/// RenderPacer tam kare hızında çizer.
/// </summary>
public interface IBusyMechanism
{
    bool IsBusy { get; }
}

/// <summary>
/// Ekran dururken her kareyi çizmez: oyuncu bir şey yapmıyorsa ve hiçbir şey hareket etmiyorsa
/// OnDemandRendering ile yalnız her <see cref="IdleInterval"/>. kare çizilir (60 FPS'te 20 FPS).
/// Update, girdi ve fizik tam hızda sürer; yalnız çizim (GPU) seyrekleşir, telefon daha az ısınır.
/// Tam hıza geçiren durumlar: dokunma / sürükleme / tuş, kamera geçişi, sahne geçişi, son ara sahnesi,
/// açılış logosu, IsBusy olan mekanizmalar; ardından <see cref="IdleDelay"/> sn daha tam hızda kalır.
/// Kendi animasyonunu oynatan yeni bir sistem <see cref="Wake"/> çağırabilir ya da IBusyMechanism uygular.
/// Mobilde ve editörde açıktır (editörde de görülsün diye).
/// </summary>
[DefaultExecutionOrder(-1000)]
public class RenderPacer : MonoBehaviour
{
    /// <summary>Kapatılırsa her kare çizilir (test / karşılaştırma için).</summary>
    public static bool Enabled = true;

    /// <summary>Boştayken kaç karede bir çizilsin (60 FPS'te 3 = 20 FPS).</summary>
    public static int IdleInterval = 3;

    /// <summary>Son hareketten sonra tam hızda kalınacak süre, sn.</summary>
    public static float IdleDelay = 2.5f;

    /// <summary>Şu an seyrek mi çiziliyor?</summary>
    public static bool IsIdle { get; private set; }

    private static float activeUntil;
    private static RenderPacer instance;
    private readonly List<IBusyMechanism> mechanisms = new List<IBusyMechanism>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        activeUntil = 0f;
        IsIdle = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null || !(Application.isMobilePlatform || Application.isEditor)) return;
        var go = new GameObject("RenderPacer");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RenderPacer>();
    }

    /// <summary>En az <paramref name="seconds"/> sn (ve en az IdleDelay) tam hızda çiz.</summary>
    public static void Wake(float seconds = 0f)
    {
        activeUntil = Mathf.Max(activeUntil, Time.unscaledTime + Mathf.Max(seconds, IdleDelay));
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
        Rescan();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SetInterval(1);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Rescan();
    private void OnSceneUnloaded(Scene scene) => Rescan();

    private void Rescan()
    {
        mechanisms.Clear();
        foreach (MonoBehaviour mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb is IBusyMechanism m) mechanisms.Add(m);
        }
        Wake();
    }

    private void Update()
    {
        if (!Enabled) { SetInterval(1); return; }
        if (SomethingHappening()) Wake();
        SetInterval(Time.unscaledTime < activeUntil ? 1 : Mathf.Max(1, IdleInterval));
    }

    private static void SetInterval(int interval)
    {
        if (OnDemandRendering.renderFrameInterval != interval) OnDemandRendering.renderFrameInterval = interval;
        IsIdle = interval > 1;
    }

    private bool SomethingHappening()
    {
        // Girdi: basılı ya da bu kare bırakılmış dokunuş/tık, imleç hareketi (üstüne gelme efektleri), tekerlek, tuş
        Pointer pointer = Pointer.current;
        if (pointer != null && (pointer.press.isPressed || pointer.press.wasReleasedThisFrame ||
                                pointer.delta.ReadValue().sqrMagnitude > 0.01f))
            return true;
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.scroll.ReadValue().sqrMagnitude > 0f) return true;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.anyKey.isPressed || keyboard.anyKey.wasReleasedThisFrame)) return true;

        if (CameraRig.IsBusy || GameFlow.IsLoading || GameUI.IsTransitioning ||
            EndingScreen.BlocksInput || StartupLogo.Active)
            return true;

        for (int i = mechanisms.Count - 1; i >= 0; i--)
        {
            IBusyMechanism m = mechanisms[i];
            if (m is Object o && o == null) { mechanisms.RemoveAt(i); continue; }
            if (m.IsBusy) return true;
        }
        return false;
    }
}
