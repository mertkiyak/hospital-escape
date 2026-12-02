using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Koleksiyon bildirimi (GameUI kurar, kanvas sırası 640): oyuncak toplanınca ekranın üstünde, oyun alanının
/// (envanter şeridinin solu) ortasında yıldızlı "n / 5" rozeti belirir; oyuncağın ekrandaki yerinden rozete bir yıldız
/// uçar, sayı artar, rozet birkaç saniye sonra söner. Sonuncusu toplanınca altında "BAŞARIM KAZANILDI" şeridi çıkar.
/// </summary>
[DisallowMultipleComponent]
public class CollectibleToast : MonoBehaviour
{
    private const float TopMargin = 28f;
    private static readonly Vector2 BadgeSize = new Vector2(230f, 80f);
    private static readonly Vector2 BannerSize = new Vector2(640f, 96f);

    public static CollectibleToast Instance { get; private set; }

    [Range(0.3f, 2f)] public float flyTime = 0.75f;
    [Range(0.5f, 6f)] public float holdTime = 2.2f;
    [Range(1f, 8f)] public float bannerTime = 3.8f;

    private Canvas canvas;
    private RectTransform canvasRect;
    private RectTransform root;
    private RectTransform badge;
    private CanvasGroup badgeGroup;
    private Image badgeStar;
    private TMP_Text badgeCount;
    private RectTransform banner;
    private CanvasGroup bannerGroup;
    private TMP_Text bannerTitle;
    private Image flyer;
    private Coroutine routine;

    /// <summary>Bildirimi oynatır; <paramref name="screenPos"/> oyuncağın ekran noktası (piksel).</summary>
    public static void Show(string id, Vector2 screenPos, bool newlyCollected)
    {
        if (Instance == null) return;
        if (Instance.routine != null) Instance.StopCoroutine(Instance.routine);
        Instance.routine = Instance.StartCoroutine(Instance.Play(screenPos, newlyCollected));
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

    private void LateUpdate()
    {
        Vector4 safe = UiKit.SafeInsets(canvas);
        float strip = safe.z;
        if (Inventory.Instance != null && Inventory.Instance.TryGetComponent(out InventoryUI inventoryUi))
            strip = inventoryUi.StripWidth;
        root.anchoredPosition = new Vector2((safe.x - strip) * 0.5f, -(safe.w + TopMargin));
    }

    private IEnumerator Play(Vector2 screenPos, bool newlyCollected)
    {
        int count = Collectibles.Count;
        int shownCount = newlyCollected ? count - 1 : count;
        bool achievement = newlyCollected && count >= Collectibles.Total;

        SetCount(shownCount);
        badgeStar.color = shownCount > 0 ? UiKit.Gold : UiKit.WithAlpha(UiKit.Gold, 0.5f);
        bannerGroup.alpha = 0f;
        flyer.gameObject.SetActive(false);
        LateUpdate();

        // Rozet belirir
        float startAlpha = badgeGroup.alpha;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.2f);
            badgeGroup.alpha = Mathf.Lerp(startAlpha, 1f, t);
            badge.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, Ease(t));
            yield return null;
        }

        if (newlyCollected)
        {
            // Yıldız oyuncağın yerinden rozete uçar
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 from);
            flyer.gameObject.SetActive(true);
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / flyTime);
                Vector2 to = canvasRect.InverseTransformPoint(badgeStar.rectTransform.position);
                Vector2 control = new Vector2(Mathf.Lerp(from.x, to.x, 0.3f), Mathf.Max(from.y, to.y) + 120f);
                float e = Ease(t);
                Vector2 a = Vector2.Lerp(from, control, e), b = Vector2.Lerp(control, to, e);
                flyer.rectTransform.anchoredPosition = Vector2.Lerp(a, b, e);
                float s = t < 0.2f ? Mathf.Lerp(0.4f, 1.5f, t / 0.2f) : Mathf.Lerp(1.5f, 0.75f, (t - 0.2f) / 0.8f);
                flyer.rectTransform.localScale = Vector3.one * s;
                flyer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 360f);
                yield return null;
            }
            flyer.gameObject.SetActive(false);

            // Sayı artar, rozet atar
            SetCount(count);
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.35f);
                float pulse = Mathf.Sin(t * Mathf.PI);
                badge.localScale = Vector3.one * (1f + 0.18f * pulse);
                badgeStar.color = Color.Lerp(UiKit.Gold, Color.white, pulse * 0.7f);
                yield return null;
            }
            badgeStar.color = UiKit.Gold;
            badge.localScale = Vector3.one;
        }

        float hold = holdTime;
        if (achievement)
        {
            Achievements.Def? def = Achievements.Find(Achievements.AllToys);
            bannerTitle.text = def.HasValue ? def.Value.title : "";
            Sfx.Play(SoundIds.Achievement);
            for (float t = 0f; t < 1f;)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.3f);
                bannerGroup.alpha = t;
                banner.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, Ease(t));
                yield return null;
            }
            hold = bannerTime;
        }

        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;

        float badgeStart = badgeGroup.alpha, bannerStart = bannerGroup.alpha;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.4f);
            badgeGroup.alpha = Mathf.Lerp(badgeStart, 0f, t);
            bannerGroup.alpha = Mathf.Lerp(bannerStart, 0f, t);
            yield return null;
        }
        routine = null;
    }

    private void SetCount(int n) => badgeCount.text = n + " / " + Collectibles.Total;

    private static float Ease(float t) => t * t * (3f - 2f * t);

    // ---------------------------------------------------------------- Kurulum

    private void BuildUi()
    {
        canvas = UiKit.CreateCanvas("KoleksiyonCanvas", transform, 640);
        canvasRect = (RectTransform)canvas.transform;

        root = UiKit.CreateRect("Koleksiyon", canvas.transform);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = Vector2.zero;

        // Rozet: yıldız + sayı
        Image badgeBg = UiKit.CreatePanel("Rozet", root, UiKit.PanelSolid, BadgeSize.y * 0.5f);
        badge = badgeBg.rectTransform;
        badge.anchorMin = badge.anchorMax = new Vector2(0.5f, 1f);
        badge.pivot = new Vector2(0.5f, 0.5f);
        badge.sizeDelta = BadgeSize;
        badge.anchoredPosition = new Vector2(0f, -BadgeSize.y * 0.5f);
        badgeGroup = badgeBg.gameObject.AddComponent<CanvasGroup>();
        badgeGroup.alpha = 0f;
        badgeGroup.blocksRaycasts = false;

        badgeStar = UiKit.CreateImage("Yildiz", badge, UiKit.Gold, UiKit.Star);
        UiKit.Place(badgeStar.rectTransform, new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(60f, 60f));
        badgeStar.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        badgeCount = UiKit.CreateText("Sayi", badge, "0 / 5", 36f, UiKit.Text, TextAlignmentOptions.Center,
            FontStyles.Bold, UiKit.TitleFont);
        UiKit.Place(badgeCount.rectTransform, new Vector2(0f, 0.5f), new Vector2(92f, 0f), new Vector2(120f, 60f));

        // Başarım şeridi
        Image bannerBg = UiKit.CreatePanel("Basarim", root, UiKit.PanelSolid, 24f);
        banner = bannerBg.rectTransform;
        banner.anchorMin = banner.anchorMax = new Vector2(0.5f, 1f);
        banner.pivot = new Vector2(0.5f, 0.5f);
        banner.sizeDelta = BannerSize;
        banner.anchoredPosition = new Vector2(0f, -BadgeSize.y - 22f - BannerSize.y * 0.5f);
        bannerGroup = bannerBg.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;

        Image bannerStar = UiKit.CreateImage("Yildiz", banner, UiKit.Gold, UiKit.Star);
        UiKit.Place(bannerStar.rectTransform, new Vector2(0f, 0.5f), new Vector2(60f, 0f), new Vector2(64f, 64f));
        bannerStar.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        TMP_Text caption = UiKit.CreateText("Ust", banner, "BAŞARIM KAZANILDI", 22f, UiKit.Gold, TextAlignmentOptions.Left,
            FontStyles.Bold);
        caption.characterSpacing = 6f;
        UiKit.Place(caption.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, 18f), new Vector2(500f, 30f));

        bannerTitle = UiKit.CreateText("Baslik", banner, "", 32f, UiKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
        UiKit.Place(bannerTitle.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f, -16f), new Vector2(500f, 40f));

        // Uçan yıldız
        flyer = UiKit.CreateImage("UcanYildiz", canvas.transform, UiKit.Gold, UiKit.Star);
        flyer.rectTransform.anchorMin = flyer.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        flyer.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        flyer.rectTransform.sizeDelta = new Vector2(64f, 64f);
        flyer.gameObject.SetActive(false);
    }
}
