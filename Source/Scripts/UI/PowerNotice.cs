using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Elektrik yok" bildirimi (GameUI kurar, kanvas sırası 646). Tesis elektriği (<see cref="FacilityPower"/>)
/// gelmeden çalışmayan cihazlar (Scene08 bilgisayar kasası, Scene09 Lazarus cihazı) tıklanınca
/// <see cref="Require"/> çağırır: güç varsa true döner, yoksa ekranın üstünde, oyun alanının ortasında
/// şimşekli kısa bir uyarı belirir ve false döner. Alt satır eksik koşulu söyler: jeneratör çalışmıyorsa
/// "Jeneratörü çalıştır", jeneratör çalışıp sigortalar eksikse "Sigorta kutusunu tamamla".
/// Görünürken yeniden çağrılırsa uyarı sallanıp süresi baştan başlar.
/// </summary>
[DisallowMultipleComponent]
public class PowerNotice : MonoBehaviour
{
    private const float TopMargin = 28f;
    private const float PanelHeight = 96f;
    private const float MinWidth = 440f;

    public static PowerNotice Instance { get; private set; }

    public static string Title = "ELEKTRİK YOK";
    public static string GeneratorHint = "Jeneratörü çalıştır";
    public static string FusesHint = "Sigorta kutusunu tamamla";

    [Range(0.1f, 1f)] public float fadeInTime = 0.25f;
    [Range(0.5f, 6f)] public float holdTime = 2.4f;
    [Range(0.1f, 1.5f)] public float fadeOutTime = 0.5f;

    private Canvas canvas;
    private RectTransform root, panel;
    private CanvasGroup group;
    private TMP_Text hintText;
    private Image icon;
    private Coroutine routine;
    private float slide, shake;

    /// <summary>
    /// Güç varsa true. Yoksa bildirimi gösterir (ve "red" sesini çalar) ve false döner;
    /// çağıran cihaz o zaman hiçbir şey yapmamalı.
    /// </summary>
    public static bool Require()
    {
        if (FacilityPower.IsOn) return true;
        Show();
        return false;
    }

    /// <summary>Bildirimi eksik koşula göre gösterir.</summary>
    public static void Show()
    {
        if (Instance == null) return;
        string hint = !FacilityPower.GeneratorRunning ? GeneratorHint : FusesHint;
        Instance.Play(Title, hint);
    }

    /// <summary>Aynı bildirimi başka bir başlık ve alt satırla gösterir (ör. güçsüz tahliye asansörü).</summary>
    public static void ShowMessage(string title, string hint)
    {
        if (Instance == null) return;
        Instance.Play(title, hint);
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

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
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
        float x = (safe.x - strip) * 0.5f + Mathf.Sin(Time.unscaledTime * 55f) * 9f * shake;
        // Oda adı bildirimi görünürken onun altına iner
        float y = -(safe.w + TopMargin) + slide * 40f - (RoomNameToast.Visible ? 124f : 0f);
        root.anchoredPosition = new Vector2(x, y);
    }

    private void Play(string titleText, string hint)
    {
        hintText.text = hint;
        TMP_Text title = panel.Find("Baslik").GetComponent<TMP_Text>();
        title.text = titleText;
        float width = Mathf.Max(title.GetPreferredValues(title.text, 4000f, 60f).x,
                                hintText.GetPreferredValues(hint, 4000f, 60f).x) + 190f;
        panel.sizeDelta = new Vector2(Mathf.Max(MinWidth, width), PanelHeight);

        Sfx.Play(SoundIds.Denied);
        if (routine != null)
        {
            // zaten görünüyor: sallan, süre baştan
            StopCoroutine(routine);
            routine = StartCoroutine(Run(group.alpha > 0.5f));
            return;
        }
        routine = StartCoroutine(Run(false));
    }

    private IEnumerator Run(bool alreadyVisible)
    {
        if (!alreadyVisible)
        {
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / fadeInTime);
                float e = 1f - Mathf.Pow(1f - t, 3f);
                group.alpha = Covered() ? 0f : e;
                slide = 1f - e;
                yield return null;
            }
        }
        slide = 0f;

        // şimşek ikonu iki kez titrer, panel kısa sallanır
        for (float t = 0f; t < holdTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Covered() ? 0f : 1f;
            shake = Mathf.Max(0f, 1f - t / 0.35f);
            bool flicker = t < 0.5f && Mathf.Repeat(t, 0.16f) < 0.06f;
            icon.color = flicker ? UiKit.WithAlpha(UiKit.Gold, 0.25f) : UiKit.Gold;
            yield return null;
        }
        shake = 0f;
        icon.color = UiKit.Gold;

        float start = group.alpha;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / fadeOutTime);
            group.alpha = Mathf.Lerp(start, 0f, t);
            slide = -0.3f * t * t;
            yield return null;
        }
        group.alpha = 0f;
        slide = 0f;
        routine = null;
    }

    private static bool Covered() => EndingScreen.BlocksInput || GameFlow.InMainMenu;

    // ---------------------------------------------------------------- Kurulum

    private void BuildUi()
    {
        canvas = UiKit.CreateCanvas("ElektrikYokCanvas", transform, 646);

        root = UiKit.CreateRect("ElektrikYok", canvas.transform);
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

        // Solda şimşek, sağında iki satır yazı
        icon = UiKit.CreateImage("Simsek", panel, UiKit.Gold, UiKit.Bolt);
        RectTransform ir = icon.rectTransform;
        ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0f, 0.5f);
        ir.anchoredPosition = new Vector2(26f, 0f);
        ir.sizeDelta = new Vector2(64f, 64f);

        TMP_Text title = UiKit.CreateText("Baslik", panel, Title, 34f, UiKit.Danger,
            TextAlignmentOptions.Left, FontStyles.Bold);
        title.characterSpacing = 4f;
        RectTransform tr = title.rectTransform;
        tr.anchorMin = new Vector2(0f, 1f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(108f, -12f);
        tr.sizeDelta = new Vector2(-130f, 42f);

        hintText = UiKit.CreateText("Ipucu", panel, "", 25f, UiKit.Text, TextAlignmentOptions.Left);
        RectTransform hr = hintText.rectTransform;
        hr.anchorMin = new Vector2(0f, 0f);
        hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(0f, 0f);
        hr.anchoredPosition = new Vector2(108f, 12f);
        hr.sizeDelta = new Vector2(-130f, 34f);
    }
}
