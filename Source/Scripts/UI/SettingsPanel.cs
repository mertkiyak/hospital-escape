using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menüdeki çark butonunun açtığı ayarlar penceresi (<see cref="GameUI"/> kurar). Duraklatma menüsüyle aynı
/// düzen: sağ üstte kapatma (X), solda Başarımlar, sağda bütün ayarlar tek sayfada (<see cref="SettingsRows"/>). Her değişiklik
/// <see cref="GameSettings"/> üzerinden anında uygulanır, pencere kapanınca diske yazılır.
/// </summary>
[DisallowMultipleComponent]
public class SettingsPanel : MonoBehaviour
{
    public bool IsOpen => fade != null && fade.Shown;

    private UiFade fade;
    private RectTransform panel;
    private float panelHeight;
    private SettingsRows rows;
    private TMP_Text achievementsCount;

    public static SettingsPanel Build(Transform parent, GameUI ui)
    {
        RectTransform root = UiKit.CreateRect("Ayarlar", parent);
        UiKit.Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();
        var sp = root.gameObject.AddComponent<SettingsPanel>();
        sp.BuildUi(ui);
        return sp;
    }

    public void Open()
    {
        Refresh();
        MenuLayout.Fit(transform, panelHeight);
        fade.Show();
    }

    public void Close(bool instant = false)
    {
        GameSettings.Save();
        fade.Hide(instant);
    }

    private void OnEnable() => GameSettings.Changed += Refresh;
    private void OnDisable() => GameSettings.Changed -= Refresh;
    private void Update() => MenuLayout.Fit(transform, panelHeight);

    private void Refresh()
    {
        rows.Refresh();
        if (achievementsCount != null) achievementsCount.text = MenuLayout.AchievementProgress();
    }

    private void BuildUi(GameUI ui)
    {
        panel = MenuLayout.CreatePanel(transform, "AYARLAR", ui.CloseSettings, out fade);

        RectTransform left = MenuLayout.Column(panel, "Sol", MenuLayout.Side, MenuLayout.LeftWidth);
        float ly = MenuLayout.Top;
        achievementsCount = MenuLayout.AchievementsButton(left, ref ly, ui.OpenAchievements);

        RectTransform right = MenuLayout.Column(panel, "Sag", MenuLayout.RightX, MenuLayout.RightWidth);
        rows = new SettingsRows(right, MenuLayout.RightWidth, MenuLayout.Top + 4f);
        rows.AddAll();

        panelHeight = MenuLayout.Finish(panel, ly, rows.Y);
        fade.Hide(true);
    }
}

/// <summary>
/// Duraklatma menüsü ve ayarlar penceresinin ortak çerçevesi: başlık, sağ üstte kapatma (X), solda büyük
/// butonlar, sağda ayarlar. Kenar çizgisi / ayraç yok.
/// Telefona göre: butonlar ve satırlar en az ~90 birim yüksek, yazılar büyük; pencere ekrana sığmazsa küçülür.
/// </summary>
internal static class MenuLayout
{
    public const float Width = 1320f;
    public const float Side = 56f;
    public const float LeftWidth = 440f;
    public const float Gap = 64f;
    public const float Top = -150f;
    public const float ButtonHeight = 96f;
    public const float RightX = Side + LeftWidth + Gap;
    public const float RightWidth = Width - RightX - Side;

    public static RectTransform CreatePanel(Transform root, string title, Action onClose, out UiFade fade)
    {
        Image bg = UiKit.CreatePanel("Panel", root, UiKit.PanelSolid, 30f, true);
        RectTransform panel = bg.rectTransform;
        UiKit.Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, 700f));
        AddCloseButton(panel, onClose);

        fade = root.gameObject.AddComponent<UiFade>();
        fade.scaleTarget = panel;

        TMP_Text t = UiKit.CreateText("Baslik", panel, title, 54f, UiKit.Text,
            TextAlignmentOptions.Center, FontStyles.Normal, UiKit.TitleFont);
        t.characterSpacing = 8f;
        UiKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(900f, 72f));

        Image bar = UiKit.CreateImage("Cizgi", panel, UiKit.WithAlpha(UiKit.Accent, 0.8f));
        UiKit.Place(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(64f, 4f));
        return panel;
    }

    /// <summary>Pencerenin sağ üst köşesinde yuvarlak kapatma (X) butonu.</summary>
    public static Button AddCloseButton(RectTransform panel, Action onClose)
    {
        const float size = 96f;
        Button close = UiKit.CreateButton("Kapat", panel, new Vector2(size, size), size * 0.5f, onClose, UiKit.Close);
        UiKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(size, size));
        return close;
    }

    public static RectTransform Column(RectTransform panel, string name, float x, float width)
    {
        RectTransform col = UiKit.CreateRect(name, panel);
        col.anchorMin = col.anchorMax = col.pivot = new Vector2(0f, 1f);
        col.anchoredPosition = new Vector2(x, 0f);
        col.sizeDelta = new Vector2(width, 0f);
        return col;
    }

    /// <summary>Pencere yüksekliğini sütunlara göre ayarlar; yüksekliği döndürür.</summary>
    public static float Finish(RectTransform panel, float leftY, float rightY)
    {
        float height = Mathf.Max(-leftY, -rightY) + 40f;
        panel.sizeDelta = new Vector2(Width, height);
        return height;
    }

    /// <summary>Dar / alçak ekranda pencere taşmasın (butonlar erişilemez olur).</summary>
    public static void Fit(Transform root, float panelHeight)
    {
        Rect screen = ((RectTransform)root.parent).rect;
        float fit = Mathf.Min(1f, (screen.height - 24f) / panelHeight, (screen.width - 24f) / Width);
        root.localScale = Vector3.one * Mathf.Max(0.1f, fit);
    }

    /// <summary>Sol sütun butonu: ikon solda, yazı ortada; y bir sonraki butonun yeri olarak ilerler.</summary>
    public static Button Button(RectTransform col, string label, ref float y, Action onClick, Sprite icon,
        bool primary = false, bool danger = false)
    {
        Color? bg = primary ? UiKit.AccentDark : (Color?)null;
        var size = new Vector2(LeftWidth, ButtonHeight);
        Button b = UiKit.CreateButton("Buton_" + label, col, size, 22f, onClick, icon, label, 34f, bg);
        UiKit.Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(0f, y), size);
        y -= ButtonHeight + 18f;

        // Yazı ikonun sağındaki alanda değil butonun tam ortasında dursun
        TMP_Text t = b.GetComponentInChildren<TMP_Text>();
        t.rectTransform.offsetMin = Vector2.zero;
        t.rectTransform.offsetMax = Vector2.zero;
        Transform ic = b.transform.Find("Icon");
        if (ic != null) ((RectTransform)ic).anchoredPosition = new Vector2(52f, 0f);

        var fx = b.GetComponent<UiButtonFx>();
        if (danger)
        {
            fx.graphicColor = UiKit.Danger;
            fx.graphicHoverColor = Color.Lerp(UiKit.Danger, Color.white, 0.35f);
            foreach (Graphic g in fx.graphics) g.color = UiKit.Danger;
        }
        if (primary)
        {
            fx.graphicColor = Color.white;
            t.fontStyle = FontStyles.Bold;
        }
        return b;
    }

    /// <summary>Başarımlar sayfasını açan buton; sağında "n / m" ilerlemesi (döndürülen yazı).</summary>
    public static TMP_Text AchievementsButton(RectTransform col, ref float y, Action onClick)
    {
        Button b = Button(col, "Başarımlar", ref y, onClick, UiKit.Star);
        b.transform.Find("Icon").GetComponent<Image>().color = UiKit.Gold;
        var fx = b.GetComponent<UiButtonFx>();
        fx.graphics.RemoveAll(g => g.name == "Icon"); // yıldız altın kalsın

        TMP_Text count = UiKit.CreateText("Sayi", b.transform, "", 26f, UiKit.TextDim, TextAlignmentOptions.Right);
        UiKit.Place(count.rectTransform, new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(90f, 50f));
        return count;
    }

    public static string AchievementProgress()
    {
        int got = 0;
        foreach (Achievements.Def d in Achievements.All) if (Achievements.IsUnlocked(d.id)) got++;
        return got + "/" + Achievements.All.Length;
    }
}

/// <summary>
/// Bütün ayarlar tek sütunda (sekme yok): Ses, Müzik, Grafik (Düşük / Orta / Yüksek), İpuçları. Mobil oyun:
/// çözünürlük, kare hızı vb. yok. Satırlar dokunmaya göre büyük; ayar değişince <see cref="Refresh"/> çağrılmalı.
/// </summary>
public class SettingsRows
{
    private const float RowHeight = 92f;
    private const float ControlWidth = 430f;

    public float Y { get; private set; }

    private readonly RectTransform col;
    private readonly float width;
    private readonly List<Action> refreshers = new List<Action>();

    public SettingsRows(RectTransform col, float width, float startY)
    {
        this.col = col;
        this.width = width;
        Y = startY;
    }

    public void Refresh()
    {
        foreach (Action r in refreshers) r();
    }

    public void AddAll()
    {
        // Ses = efektler + ortam sesleri (arayüz de efekti izler); Müzik ayrı. Kapalı ana ses kaydırıcıyla açılır.
        AddSlider("Ses", () => GameSettings.SoundOn ? GameSettings.EffectsVolume : 0f, v =>
        {
            GameSettings.SetEffectsVolume(v);
            GameSettings.SetAmbienceVolume(v);
            if (v > 0.001f && !GameSettings.SoundOn) GameSettings.SetSoundOn(true);
        });
        AddSlider("Müzik", () => GameSettings.SoundOn ? GameSettings.MusicVolume : 0f, v =>
        {
            GameSettings.SetMusicVolume(v);
            if (v > 0.001f && !GameSettings.SoundOn) GameSettings.SetSoundOn(true);
        });

        var quality = GameSettings.QualityOptions();
        if (quality.Count > 1) // tek seviye varsa seçici anlamsız
        {
            var labels = new string[quality.Count];
            for (int i = 0; i < quality.Count; i++) labels[i] = quality[i].label;
            AddSegments("Grafik", labels,
                () => quality.FindIndex(o => o.level == GameSettings.Quality),
                i => GameSettings.SetQuality(quality[i].level));
        }

        AddToggle("İpuçları", () => GameSettings.ShowHints, GameSettings.SetShowHints);
    }

    // ---------------------------------------------------------------- Satırlar

    private RectTransform Row(string label)
    {
        RectTransform r = UiKit.CreateRect("Satir_" + label, col);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(0f, Y);
        r.sizeDelta = new Vector2(width, RowHeight);
        Y -= RowHeight;

        TMP_Text t = UiKit.CreateText("Etiket", r, label, 33f, UiKit.Text, TextAlignmentOptions.Left);
        UiKit.Place(t.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width - ControlWidth - 16f, 56f));
        t.enableAutoSizing = true;
        t.fontSizeMin = 24f;
        t.fontSizeMax = 33f;
        return r;
    }

    public void AddToggle(string label, Func<bool> get, Action<bool> set)
    {
        RectTransform r = Row(label);

        TMP_Text state = UiKit.CreateText("Durum", r, "", 28f, UiKit.TextDim, TextAlignmentOptions.Right);
        UiKit.Place(state.rectTransform, new Vector2(1f, 0.5f), new Vector2(-136f, 0f), new Vector2(180f, 50f));

        var size = new Vector2(116f, 60f);
        Image track = UiKit.CreatePanel("Anahtar", r, UiKit.Surface, 30f, true);
        UiKit.Place(track.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, size);
        // Dokunma alanı satırın sağ yarısı: küçük anahtarı tutturmak gerekmesin
        track.raycastPadding = new Vector4(-300f, -(RowHeight - size.y) * 0.5f, 0f, -(RowHeight - size.y) * 0.5f);
        var button = track.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => Sfx.Play(SoundIds.UiClick));
        button.onClick.AddListener(() => set(!get()));

        Image knob = UiKit.CreatePanel("Topuz", track.transform, Color.white, 24f);
        UiKit.Place(knob.rectTransform, new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(48f, 48f));

        var sw = track.gameObject.AddComponent<UiSwitch>();
        sw.track = track;
        sw.knob = knob.rectTransform;

        refreshers.Add(() =>
        {
            bool on = get();
            sw.On = on;
            state.text = on ? "Açık" : "Kapalı";
        });
    }

    public void AddSlider(string label, Func<float> get, Action<float> set)
    {
        RectTransform r = Row(label);

        TMP_Text value = UiKit.CreateText("Deger", r, "", 28f, UiKit.TextDim, TextAlignmentOptions.Right);
        UiKit.Place(value.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(86f, 50f));

        const float w = ControlWidth - 100f;
        RectTransform root = UiKit.CreateRect("Kaydirici", r);
        UiKit.Place(root, new Vector2(1f, 0.5f), new Vector2(-100f, 0f), new Vector2(w, RowHeight - 8f));
        UiKit.Stretch(UiKit.CreateImage("TiklamaAlani", root, Color.clear, null, true).rectTransform);

        Image track = UiKit.CreatePanel("Ray", root, UiKit.Surface, 7f, true);
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 14f);

        RectTransform fillArea = UiKit.CreateRect("DolguAlani", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 14f);
        Image fill = UiKit.CreatePanel("Dolgu", fillArea, UiKit.Accent, 7f);
        UiKit.Stretch(fill.rectTransform); // Slider yalnız x çapalarını değiştirir

        const float knob = 46f;
        RectTransform handleArea = UiKit.CreateRect("TopuzAlani", root);
        UiKit.Stretch(handleArea);
        handleArea.offsetMin = new Vector2(knob * 0.5f, 0f);
        handleArea.offsetMax = new Vector2(-knob * 0.5f, 0f);
        Image handle = UiKit.CreatePanel("Topuz", handleArea, Color.white, knob * 0.5f, true);
        // Slider y çapalarını 0-1 yapar: topuz satır yüksekliğinden bağımsız knob boyunda kalsın
        handle.rectTransform.sizeDelta = new Vector2(knob, knob - (RowHeight - 8f));

        var slider = root.gameObject.AddComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.minValue = 0f;
        slider.maxValue = 1f;

        bool refreshing = false;
        slider.onValueChanged.AddListener(v =>
        {
            if (refreshing) return;
            set(v);
            value.text = "%" + Mathf.RoundToInt(v * 100f);
        });

        refreshers.Add(() =>
        {
            refreshing = true;
            float v = get();
            slider.SetValueWithoutNotify(v);
            value.text = "%" + Mathf.RoundToInt(v * 100f);
            refreshing = false;
        });
    }

    /// <summary>Seçenekler yan yana düğmeler (Performans | Yüksek, 30 | 60 | 120 | Sınırsız).</summary>
    public void AddSegments(string label, string[] options, Func<int> get, Action<int> set)
    {
        RectTransform r = Row(label);
        int n = options.Length;
        const float h = 66f;
        float w = (ControlWidth - 8f) / n;

        Image box = UiKit.CreatePanel("Secici", r, UiKit.WithAlpha(UiKit.Surface, 0.8f), 18f);
        UiKit.Place(box.rectTransform, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(ControlWidth, h + 8f));

        var segments = new List<UiButtonFx>();
        for (int i = 0; i < n; i++)
        {
            int index = i;
            float fontSize = options[i].Length > 7 ? 22f : (n > 3 ? 26f : 28f);
            Button b = UiKit.CreateButton("Secenek_" + i, box.transform, new Vector2(w, h), 15f, () => set(index),
                label: options[i], labelSize: fontSize);
            UiKit.Place((RectTransform)b.transform, new Vector2(0f, 0.5f), new Vector2(4f + i * w, 0f), new Vector2(w, h));
            var fx = b.GetComponent<UiButtonFx>();
            fx.normal = Color.clear;
            fx.hover = UiKit.WithAlpha(Color.white, 0.07f);
            fx.graphicColor = UiKit.TextDim;
            fx.hoverScale = 1f;
            b.GetComponent<Image>().color = Color.clear;
            segments.Add(fx);
        }

        refreshers.Add(() =>
        {
            int current = get();
            for (int i = 0; i < segments.Count; i++) segments[i].highlighted = i == current;
        });
    }
}

/// <summary>Açık/kapalı anahtarının topuzunu ve rengini yumuşakça taşır.</summary>
[DisallowMultipleComponent]
public class UiSwitch : MonoBehaviour
{
    public Image track;
    public RectTransform knob;
    public bool On;

    private float t = -1f;

    private void Update()
    {
        float target = On ? 1f : 0f;
        t = t < 0f ? target : Mathf.MoveTowards(t, target, Time.unscaledDeltaTime * 8f);
        float e = t * t * (3f - 2f * t);

        float travel = ((RectTransform)transform).rect.width - knob.rect.width - 12f;
        knob.anchoredPosition = new Vector2(6f + travel * e, 0f);
        track.color = Color.Lerp(UiKit.Surface, UiKit.Accent, e);
        knob.GetComponent<Image>().color = Color.Lerp(new Color(0.75f, 0.79f, 0.8f, 1f), Color.white, e);
    }
}
