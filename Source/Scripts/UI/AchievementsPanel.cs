using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Başarımlar sayfası (<see cref="GameUI"/> kurar): duraklatma menüsünden ve ana menünün ayarlar penceresinden
/// açılan tek ek sayfa. Her başarım bir kart (yıldız, başlık, açıklama, varsa ilerleme yıldızları); liste uzarsa
/// kaydırılır. Geri butonu / ESC açıldığı pencereye döner.
/// </summary>
[DisallowMultipleComponent]
public class AchievementsPanel : MonoBehaviour
{
    private const float Width = 1040f;
    private const float Side = 56f;
    private const float CardHeight = 156f;
    private const float CardGap = 16f;
    private const float ListTop = -150f;
    private const float MaxListHeight = 600f;

    public UiFade Fade { get; private set; }
    public bool IsOpen => Fade != null && Fade.Shown;

    private float panelHeight;
    private TMP_Text summary;
    private readonly List<System.Action> refreshers = new List<System.Action>();

    public static AchievementsPanel Build(Transform parent, GameUI ui)
    {
        RectTransform root = UiKit.CreateRect("Basarimlar", parent);
        UiKit.Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();
        var p = root.gameObject.AddComponent<AchievementsPanel>();
        p.BuildUi(ui);
        return p;
    }

    public void Show()
    {
        foreach (System.Action r in refreshers) r();
        summary.text = MenuLayout.AchievementProgress();
        Fit();
        Fade.Show();
    }

    public void Hide(bool instant = false) => Fade.Hide(instant);

    private void Update() => Fit();

    private void Fit()
    {
        Rect screen = ((RectTransform)transform.parent).rect;
        float fit = Mathf.Min(1f, (screen.height - 24f) / panelHeight, (screen.width - 24f) / Width);
        transform.localScale = Vector3.one * Mathf.Max(0.1f, fit);
    }

    private void BuildUi(GameUI ui)
    {
        Image bg = UiKit.CreatePanel("Panel", transform, UiKit.PanelSolid, 30f, true);
        RectTransform panel = bg.rectTransform;

        Fade = gameObject.AddComponent<UiFade>();
        Fade.scaleTarget = panel;

        TMP_Text title = UiKit.CreateText("Baslik", panel, "BAŞARIMLAR", 54f, UiKit.Text,
            TextAlignmentOptions.Center, FontStyles.Normal);
        title.characterSpacing = 8f;
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(640f, 72f));

        Image bar = UiKit.CreateImage("Cizgi", panel, UiKit.WithAlpha(UiKit.Accent, 0.8f));
        UiKit.Place(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(64f, 4f));

        // Sol üstte geri, sağ üstte kazanılan sayısı
        Button back = UiKit.CreateButton("Geri", panel, new Vector2(88f, 88f), 44f, ui.CloseAchievements, UiKit.ArrowBack);
        UiKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(36f, -30f), new Vector2(88f, 88f));

        RectTransform badge = UiKit.CreateRect("Ozet", panel);
        UiKit.Place(badge, new Vector2(1f, 1f), new Vector2(-40f, -44f), new Vector2(160f, 60f));
        Image star = UiKit.CreateImage("Yildiz", badge, UiKit.Gold, UiKit.Star);
        UiKit.Place(star.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
        summary = UiKit.CreateText("Sayi", badge, "", 34f, UiKit.Text, TextAlignmentOptions.Right, FontStyles.Bold);
        UiKit.Place(summary.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(100f, 60f));

        // Kaydırılabilir kart listesi
        Achievements.Def[] all = Achievements.All;
        float contentHeight = all.Length * (CardHeight + CardGap) - CardGap;
        float listHeight = Mathf.Min(contentHeight, MaxListHeight);
        float listWidth = Width - Side * 2f;

        RectTransform viewport = UiKit.CreateRect("Liste", panel);
        UiKit.Place(viewport, new Vector2(0.5f, 1f), new Vector2(0f, ListTop), new Vector2(listWidth, listHeight));
        UiKit.Stretch(UiKit.CreateImage("TiklamaAlani", viewport, Color.clear, null, true).rectTransform);
        viewport.gameObject.AddComponent<RectMask2D>();

        RectTransform content = UiKit.CreateRect("Icerik", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, contentHeight);

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = contentHeight > listHeight;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;

        float y = 0f;
        foreach (Achievements.Def def in all)
        {
            AddCard(content, listWidth, y, def);
            y -= CardHeight + CardGap;
        }

        panelHeight = -ListTop + listHeight + 48f;
        UiKit.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, panelHeight));

        Fade.Hide(true);
    }

    private void AddCard(RectTransform parent, float width, float y, Achievements.Def def)
    {
        Image card = UiKit.CreatePanel("Basarim_" + def.id, parent, UiKit.WithAlpha(UiKit.Surface, 0.7f), 22f);
        UiKit.Place(card.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(width, CardHeight));

        Image icon = UiKit.CreateImage("Ikon", card.transform, UiKit.Gold, UiKit.Star);
        UiKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 0f), new Vector2(96f, 96f));
        icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        const float textX = 140f;
        TMP_Text title = UiKit.CreateText("Baslik", card.transform, def.title, 34f, UiKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
        UiKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(textX, -18f), new Vector2(width - textX - 220f, 44f));

        TMP_Text state = UiKit.CreateText("Durum", card.transform, "", 24f, UiKit.Gold, TextAlignmentOptions.Right, FontStyles.Bold);
        state.characterSpacing = 4f;
        UiKit.Place(state.rectTransform, new Vector2(1f, 1f), new Vector2(-26f, -24f), new Vector2(200f, 34f));

        TMP_Text desc = UiKit.CreateText("Aciklama", card.transform, def.description, 26f, UiKit.TextDim, TextAlignmentOptions.Left);
        desc.textWrappingMode = TextWrappingModes.Normal;
        UiKit.Place(desc.rectTransform, new Vector2(0f, 1f), new Vector2(textX, -64f), new Vector2(width - textX - 26f, 36f));

        // İlerleme: koleksiyon yıldızları + sayı
        var stars = new List<Image>();
        int target = def.progress != null ? def.progress().target : 0;
        for (int i = 0; i < target; i++)
        {
            Image s = UiKit.CreateImage("Yildiz_" + i, card.transform, UiKit.Gold, UiKit.Star);
            UiKit.Place(s.rectTransform, new Vector2(0f, 0f), new Vector2(textX + i * 44f, 16f), new Vector2(38f, 38f));
            stars.Add(s);
        }
        TMP_Text count = UiKit.CreateText("Sayi", card.transform, "", 28f, UiKit.Text, TextAlignmentOptions.Left);
        UiKit.Place(count.rectTransform, new Vector2(0f, 0f), new Vector2(textX + target * 44f + 10f, 14f), new Vector2(120f, 42f));
        count.gameObject.SetActive(def.progress != null);

        refreshers.Add(() =>
        {
            bool unlocked = Achievements.IsUnlocked(def.id);
            icon.sprite = unlocked ? UiKit.Star : UiKit.StarOutline;
            icon.color = unlocked ? UiKit.Gold : UiKit.WithAlpha(UiKit.TextDim, 0.7f);
            title.color = unlocked ? UiKit.Text : UiKit.WithAlpha(UiKit.Text, 0.8f);
            state.text = unlocked ? "KAZANILDI" : "";

            if (def.progress == null) return;
            (int current, int max) = def.progress();
            count.text = current + " / " + max;
            for (int i = 0; i < stars.Count; i++)
            {
                bool got = i < current;
                stars[i].sprite = got ? UiKit.Star : UiKit.StarOutline;
                stars[i].color = got ? UiKit.Gold : UiKit.WithAlpha(UiKit.TextDim, 0.55f);
            }
        });
    }
}
