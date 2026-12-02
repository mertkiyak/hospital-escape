using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Oyunun sonları. Görülen sonlar PlayerPrefs'te (<c>HE.Son.*</c>) kalıcıdır, Yeni Oyun silmez; her son kendi
/// başarımını açar (<see cref="Achievements"/>). Ekranı <see cref="EndingScreen.Show"/> açar.
/// Slaytlar <c>Resources/Sonlar/&lt;ad&gt;</c> dokularıdır (<c>Tools/generate_ending_slides.py</c> üretir): önce iki sonda
/// da aynı olan hikâye (<see cref="Story"/>, H1..H7), sonra sonun kendi slaytları (<c>slidePrefix</c> + 1..n), her
/// biri sonun aynı sıradaki metin satırıyla (<c>lines</c>).
/// </summary>
public static class Endings
{
    private const string Prefix = "HE.Son.";
    public const string SlideFolder = "Sonlar/";

    /// <summary>Asıl son: D-07 kartıyla tahliye asansörü (Scene09 <see cref="EscapeElevator"/>).</summary>
    public const string Escape = "denek07";
    /// <summary>Karanlık son: serum Lazarus cihazına (Scene09 <see cref="LazarusSerumSlot"/>), Q-07'de yeniden uyanış.</summary>
    public const string Lazarus = "lazarus";

    public readonly struct Slide
    {
        public readonly string image, caption;
        public Slide(string image, string caption)
        {
            this.image = image;
            this.caption = caption;
        }
    }

    /// <summary>Her iki sonun başında gösterilen hikâye (Docs/Son_Gorsel_Promptlar.md, H1..H7).</summary>
    public static readonly Slide[] Story =
    {
        new Slide("H1", "Harrowgate'in kuzeyinde, unutmayı tedavi diye sunan bir hastane: Meridian."),
        new Slide("H2", "Denekler, kimsenin aramayacağı insanlardan seçildi. İsimlerinin yerine numaralar kondu."),
        new Slide("H3", "Bir müfettiş ve bir güvenlik şefi gerçeğin peşine düştü. Her gece biraz daha aşağı indiler."),
        new Slide("H4", "14 Mart, 03:17. Bütün saatler durdu. Müfettiş Daniel Ashford o gece D-07 oldu."),
        new Slide("H5", "Q-07'de, adını bilmeden uyandın. Bileğinde yalnızca bir numara vardı."),
        new Slide("H6", "Kartlar, yırtık bir mektubun parçaları, yeniden yanan ışıklar. Ve hoparlörde Voss'un sesi: \"D-07, hücrene dön.\""),
        new Slide("H7", "Lazarus'un önünde her şeyi hatırladın. Geriye tek bir karar kaldı."),
    };

    public readonly struct Def
    {
        public readonly string id, title, achievementTitle, achievementText;
        /// <summary>Sonun metin satırları; her biri bir slaydın altyazısı.</summary>
        public readonly string[] lines;
        /// <summary>Sonun slayt adlarının öneki: satır i → <c>slidePrefix + (i+1)</c> (D1.., L1..).</summary>
        public readonly string slidePrefix;
        /// <summary>Ekranın açılırken parladığı renk (asansör: siyah, Lazarus: beyaz).</summary>
        public readonly Color flash;
        /// <summary>Döngü sonu: ana düğme oyunu Q-07'den yeniden başlatır.</summary>
        public readonly bool loop;

        public Def(string id, string title, string slidePrefix, Color flash, bool loop, string achievementTitle,
            string achievementText, params string[] lines)
        {
            this.id = id;
            this.title = title;
            this.slidePrefix = slidePrefix;
            this.flash = flash;
            this.loop = loop;
            this.achievementTitle = achievementTitle;
            this.achievementText = achievementText;
            this.lines = lines;
        }

        public string AchievementId => "son_" + id;
        public string SlideImage(int line) => slidePrefix + (line + 1);
    }

    public static readonly Def[] All =
    {
        new Def(Escape, "DENEK 07", "D", Color.black, false, "Taburcu", "Tahliye asansörüyle hastaneden çık.",
            "Okuyucunun ekranında iki kelime: D-07 — TABURCU.",
            "Asansör yukarı çıkarken hoparlörden Voss'un kayıtlı sesi geliyor: \"Tedavi tamamlandı.\"",
            "Kapılar açıldığında dışarısı soğuk. Hâlâ gece.",
            "Kayıtlarda taburcu edilmiş bir hastasın. Adın yok, dosyan yok. Meridian'ı kimse sormayacak.",
            "Ama sen hatırlıyorsun.",
            "Daniel. Adın Daniel."),
        new Def(Lazarus, "LAZARUS", "L", Color.white, true, "Döngü", "Lazarus cihazına yeniden bağlan.",
            "Serum tüpten kablolara, kablolardan halkaya yürüyor.",
            "Kask iniyor. Halka dönmeye başlıyor.",
            "\"Hatırlamak istiyorsun. Hepsini.\"",
            "Beyaz bir parlama. Sonra karanlık.",
            "…",
            "Q-07. Bileğinde bir bileklik. Duvardaki saat 03:17'de durmuş."),
    };

    public static Def? Find(string id)
    {
        foreach (Def d in All)
            if (d.id == id) return d;
        return null;
    }

    public static int IndexOf(string id) => System.Array.FindIndex(All, d => d.id == id);

    public static bool IsSeen(string id) => PlayerPrefs.GetInt(Prefix + id, 0) == 1;

    public static int SeenCount
    {
        get
        {
            int n = 0;
            foreach (Def d in All) if (IsSeen(d.id)) n++;
            return n;
        }
    }

    public static void MarkSeen(string id)
    {
        Def? def = Find(id);
        if (def == null) return;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        Achievements.Unlock(def.Value.AchievementId);
    }

    public static void ResetAll()
    {
        foreach (Def d in All) PlayerPrefs.DeleteKey(Prefix + d.id);
        PlayerPrefs.Save();
    }
}

/// <summary>
/// Son ekranı: sonun renginde parlama, ardından slayt gösterisi. Önce hikâye slaytları (<see cref="Endings.Story"/>),
/// sonra sonun slaytları, her biri altyazısıyla tek tek: resim yavaşça yakınlaşır, sonraki resme yumuşak geçiş
/// yapılır. Slayt süresi altyazının uzunluğuna göre; ekrana dokunmak (ya da Boşluk / Enter / →) sonraki slayda geçer,
/// sağ üstteki "Geç" sona atlar. Bitince son resim kararır, "SON n / N" + sonun adı ve düğmeler çıkar (asıl son:
/// Ana Menü; döngü sonu: Uyan = Yeni Oyun, Ana Menü). Resmi bulunmayan slayt koyu zeminde yalnız altyazıyla geçer.
/// Açıkken <see cref="IsOpen"/> dünya girdisini, kamerayı ve duraklatmayı durdurur (<see cref="GameUI.BlocksInput"/>).
/// Sahneye ait geçici bir nesnedir: sahne değişince kendiliğinden gider. Ara sahne süren mekanizmalar
/// (<see cref="EscapeElevator"/>, <see cref="LazarusSerumSlot"/>) girdiyi <see cref="CutsceneActive"/> ile keser.
/// </summary>
public class EndingScreen : MonoBehaviour
{
    public const int SortingOrder = 900;

    private const float Crossfade = 1.1f;
    private const float Zoom = 0.06f;
    private const float MinSlide = 4.5f, MaxSlide = 9f;

    /// <summary>Son ekranı açık.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>Bir son ara sahnesi sürüyor (girdi kapalı; ekran henüz açılmadı).</summary>
    public static bool CutsceneActive { get; set; }

    public static bool BlocksInput => IsOpen || CutsceneActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
        CutsceneActive = false;
    }

    private Endings.Def def;
    private Image flash, shade;
    private RawImage[] frames = new RawImage[2];
    private int front;
    private Texture2D[] loaded = new Texture2D[2];
    private Image captionBand;
    private TMP_Text caption;
    private CanvasGroup captionGroup, endGroup, buttonGroup, skipGroup;
    private TMP_Text label, title;
    private bool advance, skipAll, ended;

    /// <summary>Sonu kaydeder ve ekranını açar.</summary>
    public static void Show(string endingId)
    {
        if (IsOpen) return;
        Endings.Def? def = Endings.Find(endingId);
        if (def == null)
        {
            Debug.LogError($"[EndingScreen] '{endingId}' diye bir son yok.");
            return;
        }
        Endings.MarkSeen(endingId);
        IsOpen = true;
        CutsceneActive = false;
        if (InspectionManager.Instance != null && InspectionManager.IsInspecting) InspectionManager.Instance.Close();
        var go = new GameObject("SonEkrani");
        go.AddComponent<EndingScreen>().Init(def.Value);
    }

    private void OnDestroy()
    {
        IsOpen = false;
        CutsceneActive = false;
        for (int i = 0; i < loaded.Length; i++) Unload(i);
    }

    // ---------------------------------------------------------------- Kurulum

    private void Init(Endings.Def d)
    {
        def = d;
        UiKit.EnsureEventSystem();
        Canvas canvas = UiKit.CreateCanvas("SonEkrani_Kanvas", transform, SortingOrder);

        // Zemin: dokunuşlar dünyaya geçmesin (ilerlemeyi Update yakalar)
        Image bg = UiKit.CreateImage("Zemin", canvas.transform, new Color(0.012f, 0.014f, 0.018f, 1f), null, true);
        UiKit.Stretch(bg.rectTransform);

        // İki resim katmanı kendi kapsayıcısında: biri görünürken öbürü yüklenip üstüne gelir. Sıra değişimi yalnız
        // bu kapsayıcının içinde olur, yani resimler altyazının ve son kartının hep altında kalır.
        RectTransform slides = UiKit.CreateRect("Slaytlar", canvas.transform);
        UiKit.Stretch(slides);
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("Slayt_" + i, typeof(RectTransform), typeof(RawImage));
            go.layer = canvas.gameObject.layer;
            go.transform.SetParent(slides, false);
            RawImage ri = go.GetComponent<RawImage>();
            ri.raycastTarget = false;
            ri.color = new Color(1f, 1f, 1f, 0f);
            var fitter = go.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;
            frames[i] = ri;
        }

        // Altyazı: altta koyu geçiş + ortalanmış yazı
        captionBand = UiKit.CreateImage("AltyaziZemini", canvas.transform, new Color(0f, 0f, 0f, 1f), UiKit.GradientV);
        RectTransform band = captionBand.rectTransform;
        band.anchorMin = new Vector2(0f, 0f);
        band.anchorMax = new Vector2(1f, 0f);
        band.pivot = new Vector2(0.5f, 0f);
        band.sizeDelta = new Vector2(0f, 560f);
        band.anchoredPosition = Vector2.zero;

        RectTransform capRoot = UiKit.CreateRect("Altyazi", canvas.transform);
        UiKit.Place(capRoot, new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(1500f, 170f));
        captionGroup = capRoot.gameObject.AddComponent<CanvasGroup>();
        captionGroup.alpha = 0f;
        captionGroup.blocksRaycasts = false;
        caption = UiKit.CreateText("Yazi", capRoot, "", 40f, UiKit.Text);
        caption.textWrappingMode = TextWrappingModes.Normal;
        caption.lineSpacing = 6f;
        caption.outlineWidth = 0.18f;
        caption.outlineColor = new Color32(0, 0, 0, 200);
        UiKit.Stretch(caption.rectTransform);

        // Son kartı: koyu perde, etiket, başlık, düğmeler
        shade = UiKit.CreateImage("Perde", canvas.transform, new Color(0.01f, 0.012f, 0.016f, 0f));
        UiKit.Stretch(shade.rectTransform);

        RectTransform endRoot = UiKit.CreateRect("SonKarti", canvas.transform);
        UiKit.Place(endRoot, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(1400f, 240f));
        endGroup = endRoot.gameObject.AddComponent<CanvasGroup>();
        endGroup.alpha = 0f;
        endGroup.blocksRaycasts = false;
        label = UiKit.CreateText("Etiket", endRoot, $"SON {Endings.IndexOf(def.id) + 1} / {Endings.All.Length}", 28f, UiKit.TextDim);
        UiKit.Place(label.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1400f, 44f));
        label.characterSpacing = 12f;
        title = UiKit.CreateText("Baslik", endRoot, def.title, 110f, UiKit.Text, TextAlignmentOptions.Center,
            FontStyles.Normal, UiKit.TitleFont);
        UiKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1400f, 140f));
        title.characterSpacing = 8f;

        RectTransform buttons = UiKit.CreateRect("Dugmeler", canvas.transform);
        UiKit.Place(buttons, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(900f, 110f));
        buttonGroup = buttons.gameObject.AddComponent<CanvasGroup>();
        buttonGroup.alpha = 0f;
        buttonGroup.interactable = buttonGroup.blocksRaycasts = false;
        var layout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 32f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        if (def.loop)
        {
            UiKit.CreateButton("Uyan", buttons, new Vector2(320f, 96f), 22f, WakeUp, UiKit.Play, "Uyan", 32f, UiKit.AccentDark);
            UiKit.CreateButton("AnaMenu", buttons, new Vector2(320f, 96f), 22f, ToMainMenu, null, "Ana Menü", 32f);
        }
        else
        {
            UiKit.CreateButton("AnaMenu", buttons, new Vector2(360f, 96f), 22f, ToMainMenu, null, "Ana Menü", 32f, UiKit.AccentDark);
        }

        // Geç: slaytları atlar
        Button skip = UiKit.CreateButton("Gec", canvas.transform, new Vector2(170f, 64f), 18f, () => skipAll = true,
            UiKit.DoubleChevron, "Geç", 26f, UiKit.WithAlpha(UiKit.Surface, 0.7f));
        Vector4 safe = UiKit.SafeInsets(canvas);
        UiKit.Place((RectTransform)skip.transform, new Vector2(1f, 1f), new Vector2(-40f - safe.z, -40f - safe.w), new Vector2(170f, 64f));
        skipGroup = skip.gameObject.AddComponent<CanvasGroup>();
        skipGroup.alpha = 0f;

        // Parlama en üstte
        flash = UiKit.CreateImage("Parlama", canvas.transform, UiKit.WithAlpha(def.flash, 0f));
        UiKit.Stretch(flash.rectTransform);

        StartCoroutine(Play());
    }

    // ---------------------------------------------------------------- Akış

    private void Update()
    {
        if (ended) return;
        // Ekranın herhangi bir yerine dokunmak (Geç düğmesi dahil, o zaten sona atlar) sonraki slayda geçer
        Pointer p = Pointer.current;
        if (p != null && p.press.wasPressedThisFrame) advance = true;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
            advance = true;
        if (kb.escapeKey.wasPressedThisFrame) skipAll = true;
    }

    private IEnumerator Play()
    {
        // Parlama: ekran sonun rengine kesilir, sonra ilk slayt onun ardından belirir
        yield return Fade(0.35f, a => flash.color = UiKit.WithAlpha(def.flash, a));
        yield return Wait(def.loop ? 1.0f : 0.5f);

        int total = Endings.Story.Length + def.lines.Length;
        for (int i = 0; i < total && !skipAll; i++)
        {
            bool story = i < Endings.Story.Length;
            int line = i - Endings.Story.Length;
            string image = story ? Endings.Story[i].image : def.SlideImage(line);
            string text = story ? Endings.Story[i].caption : def.lines[line];
            bool last = i == total - 1;

            yield return ShowSlide(image, i == 0);
            if (i == 0)
            {
                // İlk slayt parlamanın altında hazır; parlama açılır
                yield return Fade(1.2f, a => flash.color = UiKit.WithAlpha(def.flash, 1f - a));
                flash.raycastTarget = false;
                StartCoroutine(Fade(0.6f, a => skipGroup.alpha = a));
            }

            caption.text = text;
            caption.color = last ? UiKit.Accent : UiKit.Text;
            caption.fontSize = last ? 46f : 40f;
            yield return Fade(advance ? 0.2f : 0.6f, a => captionGroup.alpha = a);

            float hold = Mathf.Clamp(2.5f + text.Length * 0.06f, MinSlide, MaxSlide);
            for (float t = 0f; t < hold && !advance && !skipAll; t += Time.unscaledDeltaTime) yield return null;
            advance = false;
            if (!last && !skipAll) yield return Fade(0.3f, a => captionGroup.alpha = 1f - a);
        }

        if (skipAll)
        {
            // Atlandı: doğrudan sonun son slaydı
            int lastLine = def.lines.Length - 1;
            caption.text = "";
            captionGroup.alpha = 0f;
            yield return ShowSlide(def.SlideImage(lastLine), false);
            flash.color = UiKit.WithAlpha(def.flash, 0f);
            flash.raycastTarget = false;
        }

        // Son kartı
        ended = true;
        advance = false;
        Sfx.Play(SoundIds.Achievement);
        StartCoroutine(Fade(0.5f, a => skipGroup.alpha = 1f - a));
        skipGroup.blocksRaycasts = false;
        yield return Fade(1.4f, a =>
        {
            shade.color = new Color(shade.color.r, shade.color.g, shade.color.b, a * 0.72f);
            captionGroup.alpha = Mathf.Min(captionGroup.alpha, 1f - a);
            captionBand.color = new Color(0f, 0f, 0f, 1f - a);
        });
        yield return Fade(0.9f, a => endGroup.alpha = a);
        yield return Wait(0.4f);
        buttonGroup.interactable = buttonGroup.blocksRaycasts = true;
        yield return Fade(0.5f, a => buttonGroup.alpha = a);
    }

    // Yeni resmi arka katmana yükler, üste getirip yumuşakça belirtir; eski katman söner. Resimler yavaşça yakınlaşır.
    private IEnumerator ShowSlide(string image, bool instant)
    {
        int back = 1 - front;
        Unload(back);
        Texture2D tex = Resources.Load<Texture2D>(Endings.SlideFolder + image);
        loaded[back] = tex;
        RawImage incoming = frames[back], outgoing = frames[front];
        incoming.texture = tex;
        incoming.transform.SetAsLastSibling();
        incoming.rectTransform.localScale = Vector3.one;
        StopZoom(back);
        zoomRoutines[back] = StartCoroutine(SlowZoom(incoming.rectTransform));

        Color target = tex != null ? Color.white : new Color(1f, 1f, 1f, 0f);
        if (instant)
        {
            incoming.color = target;
            outgoing.color = new Color(1f, 1f, 1f, 0f);
        }
        else
        {
            Color from = outgoing.color;
            yield return Fade(advance ? 0.35f : Crossfade, a =>
            {
                incoming.color = Color.Lerp(new Color(1f, 1f, 1f, 0f), target, a);
                outgoing.color = Color.Lerp(from, new Color(1f, 1f, 1f, 0f), a);
            });
        }
        StopZoom(front);
        front = back;
    }

    private readonly Coroutine[] zoomRoutines = new Coroutine[2];

    private void StopZoom(int i)
    {
        if (zoomRoutines[i] != null) StopCoroutine(zoomRoutines[i]);
        zoomRoutines[i] = null;
    }

    private static IEnumerator SlowZoom(RectTransform rt)
    {
        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
            rt.localScale = Vector3.one * (1f + Zoom * Mathf.Clamp01(t / 12f));
            yield return null;
        }
    }

    private void Unload(int i)
    {
        if (loaded[i] != null) Resources.UnloadAsset(loaded[i]);
        loaded[i] = null;
    }

    private void WakeUp()
    {
        if (GameFlow.IsLoading) return;
        GameFlow.NewGame();
    }

    private void ToMainMenu()
    {
        if (GameFlow.IsLoading) return;
        // Oyun bitti: Devam Et bu oturuma dönmesin
        GameFlow.ResetSession();
        GameFlow.LoadScene(GameFlow.MainMenuScene);
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
    }

    private static IEnumerator Fade(float duration, System.Action<float> step)
    {
        duration = Mathf.Max(duration, 0.01f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
        {
            step(t * t * (3f - 2f * t));
            yield return null;
        }
        step(1f);
    }
}
