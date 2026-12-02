using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oyun içi gezinme arayüzü (GameUI kurar): ekranın dikey ortasında sol / sağ dönme okları (sağ ok envanter şeridinin
/// solunda durur, şerit açılınca onunla kayar), altta oyun alanının ortasında Geri (odak görünüşlerinde), sol üstte
/// menü butonu. Hepsi çentik / sistem çubuğu dışındaki güvenli alanda kalır. Sahnelerdeki eski ok/geri butonlarını
/// (CameraRig.leftButton / rightButton / backButton) yükleme anında gizler ve görünürlüğü CameraRig'in o anki
/// görünüşünden kendisi hesaplar. İnceleme, arşiv kartları, menüler ve sahne geçişi sırasında gizlenir.
/// </summary>
[DisallowMultipleComponent]
public class GameHud : MonoBehaviour
{
    private const float Margin = 24f;
    private const float ArrowSize = 100f;
    private const float ArrowGap = 16f;
    private const float MenuSize = 100f;
    private static readonly Vector2 ArrowTouch = new Vector2(128f, 180f);
    private static readonly Vector2 BackSize = new Vector2(264f, 108f);

    /// <summary>Sağ okun, envanter şeridinin solunda kapladığı genişlik.</summary>
    public const float ArrowColumnWidth = ArrowGap + ArrowSize;

    /// <summary>Okun dikey olarak kapladığı alan (dokunma payıyla).</summary>
    public static float ArrowBandHeight => ArrowTouch.y;

    private class HudButton
    {
        public RectTransform rect;
        public CanvasGroup group;
        public float shown;
    }

    public static GameHud Instance { get; private set; }

    private Canvas canvas;
    private CanvasGroup rootGroup;
    private HudButton left, right, back, menu;

    /// <summary>Şu an görünen butonların alanı (gizliyse null); öğretici bunları işaretler.</summary>
    public RectTransform LeftArrow => Visible(left);
    public RectTransform RightArrow => Visible(right);
    public RectTransform BackButton => Visible(back);
    public RectTransform MenuButton => Visible(menu);

    private RectTransform Visible(HudButton b) =>
        b != null && rootGroup.alpha > 0.9f && b.shown > 0.9f && b.group.blocksRaycasts ? b.rect : null;

    private void Awake()
    {
        Instance = this;
        BuildUi();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // Sahne objelerinin Awake'inden sonra, CameraRig.Start'tan önce çalışır
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (CameraRig.Instance != null) HideLegacyButtons(CameraRig.Instance);
    }

    private void Update()
    {
        CameraRig rig = CameraRig.Instance;
        if (rig != null) HideLegacyButtons(rig);

        bool inGame = rig != null && rig.isActiveAndEnabled && !GameFlow.InMainMenu;
        bool covered = InspectionManager.IsInspecting || ArchiveCardViewer.IsOpen || PhotoAlbum.IsOpen || GameUI.IsMenuOpen || GameFlow.IsLoading || EndingScreen.BlocksInput;
        float dt = Time.unscaledDeltaTime;

        // Envanter şeridi eşya yokken de görünür
        if (inGame && !GameFlow.IsLoading && Inventory.Instance == null) Inventory.GetOrCreate();

        UiKit.SetAlpha(rootGroup, Mathf.MoveTowards(rootGroup.alpha, inGame && !covered ? 1f : 0f, dt * 7f));
        UiKit.SetBlocksRaycasts(rootGroup, inGame && !covered && rootGroup.alpha > 0.5f);

        CameraView view = inGame ? rig.Current : null;
        bool blending = rig != null && rig.IsBlending;
        Animate(left, view != null && view.left != null, blending, dt);
        Animate(right, view != null && view.right != null, blending, dt);
        Animate(back, view != null && view.back != null, blending, dt);
        Animate(menu, inGame, false, dt);
    }

    // Envanter Update'te genişliğini hesapladıktan sonra
    private void LateUpdate()
    {
        Vector4 safe = UiKit.SafeInsets(canvas);
        float strip = safe.z;
        if (Inventory.Instance != null && Inventory.Instance.TryGetComponent(out InventoryUI inventoryUi))
            strip = inventoryUi.StripWidth;

        float middle = (safe.y - safe.w) * 0.5f;
        // Yalnız değişince yazılır (UiKit.Set*), yoksa kanvas her kare yeniden kurulur
        UiKit.SetAnchoredPosition(left.rect, new Vector2(safe.x + Margin + ArrowSize * 0.5f, middle));
        UiKit.SetAnchoredPosition(right.rect, new Vector2(-(strip + ArrowGap + ArrowSize * 0.5f), middle));
        UiKit.SetAnchoredPosition(back.rect, new Vector2((safe.x - strip) * 0.5f, safe.y + Margin + BackSize.y * 0.5f));
        UiKit.SetAnchoredPosition(menu.rect, new Vector2(safe.x + Margin + MenuSize * 0.5f, -(safe.w + Margin + MenuSize * 0.5f)));
    }

    private static void Animate(HudButton b, bool visible, bool dim, float dt)
    {
        b.shown = Mathf.MoveTowards(b.shown, visible ? 1f : 0f, dt * 6f);
        float e = b.shown * b.shown * (3f - 2f * b.shown);
        UiKit.SetAlpha(b.group, e * (dim ? 0.55f : 1f));
        UiKit.SetBlocksRaycasts(b.group, visible && b.shown > 0.5f);
        UiKit.SetScale(b.rect, Vector3.one * Mathf.Lerp(0.85f, 1f, e));
    }

    // Sahnedeki eski (düz kare) butonlar yerine bu HUD kullanılır
    private static void HideLegacyButtons(CameraRig rig)
    {
        if (rig.leftButton != null) { rig.leftButton.SetActive(false); rig.leftButton = null; }
        if (rig.rightButton != null) { rig.rightButton.SetActive(false); rig.rightButton = null; }
        if (rig.backButton != null) { rig.backButton.SetActive(false); rig.backButton = null; }
    }

    // ---------------------------------------------------------------- Kurulum

    private void BuildUi()
    {
        canvas = UiKit.CreateCanvas("HudCanvas", transform, 90);
        rootGroup = canvas.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;

        left = ArrowButton(canvas.transform, "SolOk", 0f, 180f,
            () => { if (CameraRig.Instance != null) CameraRig.Instance.RotateLeft(); });
        right = ArrowButton(canvas.transform, "SagOk", 1f, 0f,
            () => { if (CameraRig.Instance != null) CameraRig.Instance.RotateRight(); });

        Button backButton = UiKit.CreateButton("Geri", canvas.transform, BackSize, BackSize.y * 0.5f,
            () => { if (CameraRig.Instance != null) CameraRig.Instance.Back(); },
            UiKit.ArrowBack, "Geri", 38f, UiKit.Panel);
        back = Wrap(backButton, new Vector2(0.5f, 0f));

        Button menuButton = UiKit.CreateButton("Menu", canvas.transform, new Vector2(MenuSize, MenuSize), 24f,
            GameUI.RequestPause, UiKit.Menu, null, 0f, UiKit.Panel);
        menu = Wrap(menuButton, new Vector2(0f, 1f));
    }

    private static HudButton ArrowButton(Transform parent, string name, float anchorX, float iconAngle, System.Action onClick)
    {
        Button b = UiKit.CreateButton(name, parent, new Vector2(ArrowSize, ArrowSize), ArrowSize * 0.5f, onClick,
            UiKit.Chevron, null, 0f, UiKit.WithAlpha(UiKit.Panel, 0.65f));
        var icon = (RectTransform)b.transform.GetChild(0);
        icon.localRotation = Quaternion.Euler(0f, 0f, iconAngle);
        icon.sizeDelta = new Vector2(56f, 56f);

        // Görünen daireden daha geniş ve uzun dokunma alanı
        Vector2 extra = (ArrowTouch - new Vector2(ArrowSize, ArrowSize)) * 0.5f;
        b.GetComponent<Image>().raycastPadding = new Vector4(-extra.x, -extra.y, -extra.x, -extra.y);

        return Wrap(b, new Vector2(anchorX, 0.5f));
    }

    // Butonu bir tutucuya koyar: tutucu görünürlükle ölçeklenir, buton kendi üstüne gelme/basma ölçeğini korur
    private static HudButton Wrap(Button b, Vector2 anchor)
    {
        var rect = (RectTransform)b.transform;
        RectTransform holder = UiKit.CreateRect(b.name + "_Tutucu", rect.parent);
        holder.anchorMin = holder.anchorMax = anchor;
        holder.pivot = new Vector2(0.5f, 0.5f);
        holder.sizeDelta = rect.sizeDelta;

        rect.SetParent(holder, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;

        var group = holder.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        return new HudButton { rect = holder, group = group };
    }
}
