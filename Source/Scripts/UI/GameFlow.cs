using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyunun akışı: ana menü, yeni oyun, devam, sahne geçişleri (karartmalı) ve çıkış.
/// Oyun her açılışta ana menüden (<see cref="MainMenuScene"/>, Build Settings'te ilk sahne) başlar;
/// Yeni Oyun her zaman <see cref="FirstScene"/>'dan, temiz bir oturumla başlar. İlerleme bellekte (PuzzleMemory,
/// Inventory) yaşar ve <see cref="SaveSystem"/> onu diske yazar; Devam Et bellekteki oturuma, oyun yeni açıldıysa
/// diskteki kayda döner.
/// </summary>
public static class GameFlow
{
    public const string MainMenuScene = "MainMenu";
    public const string FirstScene = "Scene01";

    /// <summary>Karartma + sahne yükleme sürüyor; bu sırada dünya girdisi yok sayılır.</summary>
    public static bool IsLoading { get; internal set; }

    /// <summary>Ana menüye çıkılırken bırakılan oyun sahnesi (Devam Et buraya döner).</summary>
    public static string SessionScene { get; private set; }

    private static string sessionPreviousScene;

    /// <summary>Ana menüye çıkılırken bırakılan odaya hangi odadan girilmişti.</summary>
    public static string SessionPreviousScene => sessionPreviousScene;

    /// <summary>Devam edilebilecek bir oyun var: bu açılışta ana menüye çıkılmış ya da diskte kayıt var.</summary>
    public static bool HasSession =>
        (!string.IsNullOrEmpty(SessionScene) && Application.CanStreamedLevelBeLoaded(SessionScene)) || SaveSystem.HasSave;

    /// <summary>Etkin sahne ana menü mü? (Her karede okunur; sahne adı yalnız sahne değişince karşılaştırılır.)</summary>
    public static bool InMainMenu
    {
        get
        {
            Scene active = SceneManager.GetActiveScene();
            if (active != cachedScene)
            {
                cachedScene = active;
                cachedInMainMenu = active.name == MainMenuScene;
            }
            return cachedInMainMenu;
        }
    }

    private static Scene cachedScene;
    private static bool cachedInMainMenu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsLoading = false;
        SessionScene = null;
        sessionPreviousScene = null;
        cachedScene = default;
    }

    /// <summary>Ekranı karartıp sahneyi yükler, sonra açar. Kapılar ve geçiş tetikleyicileri bunu kullanır.</summary>
    public static void LoadScene(string sceneName) => LoadScene(sceneName, null);

    /// <summary>
    /// Bir geçiş noktasının (kapı, tetikleyici) oda kamerasındaki viewport noktası; geçiş animasyonu yönünü
    /// buradan alır (eski oda bunun tersine kayar, yeni oda bu yandan gelir). Collider/Renderer merkezi kullanılır.
    /// </summary>
    public static Vector2? ScreenFocus(Component source)
    {
        if (source == null) return null;
        CameraRig rig = CameraRig.Instance;
        Camera cam = rig != null ? rig.GetComponent<Camera>() : null;
        if (cam == null) return null;

        Vector3 world = source.transform.position;
        if (source.TryGetComponent(out Collider col)) world = col.bounds.center;
        else if (source.TryGetComponent(out Renderer r)) world = r.bounds.center;

        Vector3 v = cam.WorldToViewportPoint(world);
        if (v.z <= 0f) return null;
        return new Vector2(Mathf.Clamp(v.x, 0.05f, 0.95f), Mathf.Clamp(v.y, 0.05f, 0.95f));
    }

    /// <param name="focus">Geçişte görüntünün yaklaşacağı ekran noktası (0-1 viewport; ör. kapının ortası).</param>
    public static void LoadScene(string sceneName, Vector2? focus)
    {
        if (IsLoading || string.IsNullOrEmpty(sceneName)) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[GameFlow] '{sceneName}' sahnesi Build Settings'te yok.");
            return;
        }
        GameUI.Ensure().LoadScene(sceneName, focus);
    }

    /// <summary>
    /// Sahneyi arka planda yüklemeye başlar ama açmaz (ör. kapı açılmaya başladığında); ardından gelen
    /// <see cref="LoadScene"/> çok daha kısa sürer. Aynı anda tek önden yükleme olur, fazlası yok sayılır.
    /// </summary>
    public static void Preload(string sceneName)
    {
        if (IsLoading || string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName)) return;
        GameUI.Ensure().Preload(sceneName);
    }

    /// <summary>Oturumu sıfırlayıp oyuna baştan başlar (envanter, bulmacalar, güç durumu temizlenir).</summary>
    public static void NewGame(string sceneName = FirstScene)
    {
        if (IsLoading) return;
        ResetSession();
        SaveSystem.BeginSession();
        LoadScene(sceneName);
    }

    /// <summary>Ana menüden, bırakılan odaya döner (oraya hangi kapıdan girildiyse oradan).</summary>
    public static void Continue()
    {
        if (IsLoading || !HasSession) return;

        // Oyun yeni açıldı: diskteki kayıt belleğe kurulur, sonra odası yüklenir
        if (string.IsNullOrEmpty(SessionScene))
        {
            if (!SaveSystem.ApplyLoaded(out string savedScene, out string savedPrevious)) return;
            SceneDoorMemory.PreviousScene = savedPrevious;
            SaveSystem.BeginSession();
            LoadScene(savedScene);
            return;
        }

        SaveSystem.BeginSession();
        string scene = SessionScene;
        SceneDoorMemory.PreviousScene = sessionPreviousScene;
        SessionScene = null;
        LoadScene(scene);
    }

    /// <summary>Oturumu koruyarak ana menüye çıkar.</summary>
    public static void ToMainMenu()
    {
        if (IsLoading || InMainMenu) return;
        if (!Application.CanStreamedLevelBeLoaded(MainMenuScene))
        {
            Debug.LogWarning("[GameFlow] MainMenu sahnesi yok: Hospital Escape > Oyun > Ana Menü Sahnesini Kur.");
            return;
        }
        SessionScene = SceneManager.GetActiveScene().name;
        sessionPreviousScene = SceneDoorMemory.PreviousScene;
        SaveSystem.SaveNow(true);
        LoadScene(MainMenuScene);
    }

    /// <summary>Oturumun bütün durumunu siler (bellek ve diskteki kayıt).</summary>
    public static void ResetSession()
    {
        SaveSystem.Delete();
        PuzzleMemory.Clear();
        SceneDoorMemory.PreviousScene = null;
        SessionScene = null;
        sessionPreviousScene = null;
        if (Inventory.Instance != null) Object.Destroy(Inventory.Instance.gameObject);
    }
}
