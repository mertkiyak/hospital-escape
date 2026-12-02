using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oda adı bildirimi (GameUI kurar, kanvas sırası 645): her odaya girişte (sahne geçişi bittikten sonra) ekranın
/// üstünde, oyun alanının (envanter şeridinin solu) ortasında odanın katı ve adı yukarıdan kayarak belirir,
/// birkaç saniye durup söner. Adlar <see cref="Rooms"/> tablosunda (sahne adı → kat, oda adı); tabloda olmayan
/// sahnede (ana menü) bildirim çıkmaz. Görünürken öğretici kartı gizlenir (<see cref="Visible"/>).
/// </summary>
[DisallowMultipleComponent]
public class RoomNameToast : MonoBehaviour
{
    private const float TopMargin = 28f;
    private const float PanelHeight = 108f;
    private const float SidePadding = 70f;
    private const float MinWidth = 420f;

    public struct Room
    {
        public string scene, floor, name;
        public Room(string scene, string floor, string name) { this.scene = scene; this.floor = floor; this.name = name; }
    }

    /// <summary>Sahne → oda adı. Yeni oda sahnesi eklenince buraya da kayıt eklenmeli.</summary>
    public static readonly Room[] Rooms =
    {
        new Room("Scene01", "ZEMİN KAT", "Q-07 Karantina Hücresi"),
        new Room("Scene02", "ZEMİN KAT", "Q-Blok Koridoru"),
        new Room("Scene03", "ZEMİN KAT", "Gözlem Odası"),
        new Room("Scene04", "ZEMİN KAT", "Resepsiyon"),
        new Room("Scene05", "BODRUM KAT", "Jeneratör Odası"),
        new Room("Scene06", "ZEMİN KAT", "Eczane"),
        new Room("Scene07", "ÜST KAT", "Dr. Voss'un Ofisi"),
        new Room("Scene08", "ZEMİN KAT", "Güvenlik Odası ve Arşiv"),
        new Room("Scene09", "BODRUM KAT", "Lazarus Laboratuvarı"),
    };

    public static RoomNameToast Instance { get; private set; }

    /// <summary>Bildirim ekranda mı (öğretici kartı bu sırada gizlenir).</summary>
    public static bool Visible => Instance != null && Instance.routine != null;

    [Tooltip("Geçiş bittikten sonra bildirimin belirmesine kadar geçen süre (sn).")]
    [Range(0f, 2f)] public float delay = 0.35f;
    [Range(0.1f, 1.5f)] public float fadeInTime = 0.45f;
    [Range(0.5f, 8f)] public float holdTime = 2.6f;
    [Range(0.1f, 2f)] public float fadeOutTime = 0.6f;

    private Canvas canvas;
    private RectTransform root;
    private RectTransform panel;
    private CanvasGroup group;
    private TMP_Text floorText;
    private TMP_Text nameText;
    private RectTransform lineLeft, lineRight;
    private Coroutine routine;
    private float slide; // 0 yerinde, 1 yukarıda

    public static bool TryGetRoom(string sceneName, out Room room)
    {
        foreach (Room r in Rooms)
            if (r.scene == sceneName) { room = r; return true; }
        room = default;
        return false;
    }

    /// <summary>Verilen sahnenin oda adını gösterir (geçiş sürüyorsa bitmesini bekler).</summary>
    public static void Show(string sceneName)
    {
        if (Instance == null || !TryGetRoom(sceneName, out Room room)) return;
        if (Instance.routine != null) Instance.StopCoroutine(Instance.routine);
        Instance.routine = Instance.StartCoroutine(Instance.Play(room));
    }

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

    // GameUI ilk sahne yüklendikten sonra kurulur, yani ilk sahnenin sceneLoaded'ını kaçırır
    // (editörde doğrudan bir odadan Play'e girilince).
    private void Start() => Show(SceneManager.GetActiveScene().name);

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (TryGetRoom(scene.name, out _)) Show(scene.name);
        else Hide();
    }

    private void Hide()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        group.alpha = 0f;
    }

    private void LateUpdate()
    {
        Vector4 safe = UiKit.SafeInsets(canvas);
        float strip = safe.z;
        if (Inventory.Instance != null && Inventory.Instance.TryGetComponent(out InventoryUI inventoryUi))
            strip = inventoryUi.StripWidth;
        root.anchoredPosition = new Vector2((safe.x - strip) * 0.5f, -(safe.w + TopMargin) + slide * 50f);
    }

    private IEnumerator Play(Room room)
    {
        group.alpha = 0f;
        floorText.text = room.floor;
        nameText.text = room.name.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        float width = Mathf.Max(MinWidth, nameText.GetPreferredValues(nameText.text, 4000f, 60f).x + SidePadding * 2f);
        panel.sizeDelta = new Vector2(width, PanelHeight);

        // Geçiş (kayma / yaklaşma) bitene kadar bekle
        while (GameFlow.IsLoading) yield return null;
        for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;

        // Yukarıdan kayarak belirir, yan çizgiler ortadan dışa açılır
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / fadeInTime);
            float e = 1f - Mathf.Pow(1f - t, 3f);
            group.alpha = Covered() ? 0f : e;
            slide = 1f - e;
            SetLines(Ease(Mathf.Clamp01(t * 1.4f - 0.2f)));
            LateUpdate();
            yield return null;
        }

        for (float t = 0f; t < holdTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Covered() ? 0f : 1f;
            yield return null;
        }

        float start = group.alpha;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / fadeOutTime);
            group.alpha = Mathf.Lerp(start, 0f, t);
            slide = -0.3f * Ease(t);
            yield return null;
        }
        group.alpha = 0f;
        slide = 0f;
        routine = null;
    }

    private static bool Covered() => EndingScreen.BlocksInput || GameFlow.InMainMenu;

    private void SetLines(float open)
    {
        float w = 54f * open;
        lineLeft.sizeDelta = new Vector2(w, 2f);
        lineRight.sizeDelta = new Vector2(w, 2f);
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    // ---------------------------------------------------------------- Kurulum

    private void BuildUi()
    {
        canvas = UiKit.CreateCanvas("OdaAdiCanvas", transform, 645);

        root = UiKit.CreateRect("OdaAdi", canvas.transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = Vector2.zero;

        Image bg = UiKit.CreatePanel("Kutu", root, UiKit.PanelSolid, 22f);
        panel = bg.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(MinWidth, PanelHeight);
        group = bg.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Üstte kat: "—— ZEMİN KAT ——"
        floorText = UiKit.CreateText("Kat", panel, "", 19f, UiKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
        floorText.characterSpacing = 8f;
        RectTransform fr = floorText.rectTransform;
        fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(0.5f, 1f);
        fr.anchoredPosition = new Vector2(0f, -16f);
        fr.sizeDelta = new Vector2(300f, 26f);

        lineLeft = MakeLine("CizgiSol", new Vector2(1f, 0.5f), -95f);
        lineRight = MakeLine("CizgiSag", new Vector2(0f, 0.5f), 95f);
        SetLines(0f);

        // Altta oda adı (Türkçe harfler: varsayılan font)
        nameText = UiKit.CreateText("Ad", panel, "", 40f, UiKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
        nameText.characterSpacing = 3f;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform nr = nameText.rectTransform;
        nr.anchorMin = new Vector2(0f, 0f);
        nr.anchorMax = new Vector2(1f, 0f);
        nr.pivot = new Vector2(0.5f, 0f);
        nr.anchoredPosition = new Vector2(0f, 14f);
        nr.sizeDelta = new Vector2(-40f, 56f);
    }

    private RectTransform MakeLine(string name, Vector2 pivot, float x)
    {
        Image line = UiKit.CreateImage(name, panel, UiKit.WithAlpha(UiKit.Accent, 0.6f));
        RectTransform r = line.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
        r.pivot = pivot;
        r.anchoredPosition = new Vector2(x, -29f);
        return r;
    }
}
