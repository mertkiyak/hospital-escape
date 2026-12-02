using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Ana menü (MainMenu sahnesi; oyun her açılışta buradan başlar). Arayüzü çalışma anında kurar: başlık, altında
/// büyük oynat butonu (oturum varsa Devam Et, yoksa Oyna; oturum varsa altında Yeni Oyun), sağ üstte ayarlar çarkı
/// (oyundan çıkış düğmesi yok), köşede durmuş saat. Telefona göre: büyük dokunma alanları, sağ üst köşe güvenli alanda. Arka plan sahnenin kamerasındaki
/// oda gökyüzü malzemesidir; kamera yavaşça döndükçe bantlar kayar. Ayarlar ve onay pencereleri <see cref="GameUI"/>'dadır.
/// Sahneyi Hospital Escape > Oyun > Ana Menü Sahnesini Kur kurar.
/// </summary>
[DisallowMultipleComponent]
public class MainMenuScreen : MonoBehaviour
{
    [Header("Arka Plan")]
    [Tooltip("Dönen kamera; boşsa ana kamera.")]
    public Transform cameraTransform;

    [Tooltip("Kameranın dönme hızı (derece/sn). Gökyüzü bantları bununla kayar.")]
    public float yawSpeed = 2.5f;

    [Tooltip("Yukarı/aşağı salınım genliği (derece).")]
    public float pitchSway = 2.5f;

    [Range(0, 120)] public int dustCount = 48;

    [Header("Yazılar")]
    public string overline = "MERIDIAN ARAŞTIRMA HASTANESİ";
    public string titleTop = "HOSPITAL";
    public string titleBottom = "ESCAPE";
    public string clockText = "03:17";
    public string dateText = "14.03.2021";

    private class Entry
    {
        public RectTransform rect;
        public CanvasGroup group;
        public float delay;
        public float baseX;
        public bool slide = true;
    }

    private Canvas canvas;
    private RectTransform canvasRect;
    private readonly List<Entry> entries = new List<Entry>();
    private CanvasGroup titleGroup;
    private TMP_Text titleAccent;
    private TMP_Text clock;
    private RectTransform dustLayer;
    private RectTransform titleRect, menuRect, cornerRect;
    private Image playGlow;
    private readonly List<(RectTransform rect, Image img, float speed, float phase, float alpha)> dust =
        new List<(RectTransform, Image, float, float, float)>();

    private float time;
    private float nextFlicker = 2.5f;
    private float flickerEnd = -1f;
    private float baseYaw, basePitch;

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (cameraTransform != null)
        {
            baseYaw = cameraTransform.eulerAngles.y;
            basePitch = cameraTransform.eulerAngles.x;
        }

        Time.timeScale = 1f;
        GameUI.Ensure();
        BuildUi();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        time += dt;

        if (cameraTransform != null)
        {
            float yaw = baseYaw + time * yawSpeed;
            float pitch = basePitch + Mathf.Sin(time * 0.21f) * pitchSway;
            cameraTransform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // Giriş: başlık, sonra butonlar sırayla soldan kayarak
        titleGroup.alpha = Mathf.Clamp01((time - 0.25f) / 0.9f);
        foreach (Entry e in entries)
        {
            float k = Mathf.Clamp01((time - e.delay) / 0.45f);
            float ease = 1f - Mathf.Pow(1f - k, 3f);
            e.group.alpha = ease;
            e.group.blocksRaycasts = k > 0.6f;
            if (e.slide) e.rect.anchoredPosition = new Vector2(e.baseX + Mathf.Lerp(-40f, 0f, ease), e.rect.anchoredPosition.y);
        }

        // Çentik / kamera deliği: sol içerik ve sağ üst butonlar güvenli alanda
        Vector4 inset = UiKit.SafeInsets(canvas);
        titleRect.anchoredPosition = new Vector2(TitleX + inset.x, TitleY);
        menuRect.anchoredPosition = new Vector2(MenuX + inset.x, MenuY);
        cornerRect.anchoredPosition = new Vector2(-44f - inset.z, -40f - inset.w);

        // Oynat butonunun çerçevesi yavaşça nabız gibi parlar
        if (playGlow != null)
            playGlow.color = UiKit.WithAlpha(UiKit.Accent, 0.35f + 0.3f * (0.5f + 0.5f * Mathf.Sin(time * 2.2f)));

        UpdateFlicker();

        // Durmuş saat: iki nokta yanıp söner
        bool colon = Mathf.Repeat(time, 1.6f) < 0.8f;
        clock.text = colon ? clockText : clockText.Replace(':', ' ');

        UpdateDust(dt);
    }

    // Arızalı floresan gibi: arada bir kısa titreşim
    private void UpdateFlicker()
    {
        if (time >= nextFlicker)
        {
            flickerEnd = time + Random.Range(0.15f, 0.45f);
            nextFlicker = flickerEnd + Random.Range(3f, 8f);
        }

        float a = 1f;
        if (time < flickerEnd) a = Mathf.PerlinNoise(time * 40f, 0.3f) > 0.45f ? 1f : 0.25f;
        Color c = UiKit.Accent;
        c.a = a * titleGroup.alpha;
        titleAccent.color = c;
    }

    private void UpdateDust(float dt)
    {
        Rect r = canvasRect.rect;
        for (int i = 0; i < dust.Count; i++)
        {
            var d = dust[i];
            Vector2 p = d.rect.anchoredPosition;
            p.y += d.speed * dt;
            p.x += Mathf.Sin(time * 0.4f + d.phase) * 6f * dt;
            if (p.y > r.height + 20f)
            {
                p.y = -20f;
                p.x = Random.Range(0f, r.width);
            }
            d.rect.anchoredPosition = p;
            float twinkle = 0.6f + 0.4f * Mathf.Sin(time * 0.9f + d.phase * 3f);
            d.img.color = new Color(0.75f, 0.92f, 0.9f, d.alpha * twinkle * titleGroup.alpha);
        }
    }

    // ---------------------------------------------------------------- Kurulum

    private void BuildUi()
    {
        UiKit.EnsureEventSystem();
        canvas = UiKit.CreateCanvas("AnaMenuCanvas", transform, 50);
        canvasRect = (RectTransform)canvas.transform;

        // Okunabilirlik için kenarları koyulaştır (sol, alt, üst)
        Image left = UiKit.CreateImage("SolKarartma", canvas.transform, new Color(0f, 0f, 0f, 0.82f), UiKit.GradientH);
        left.rectTransform.anchorMin = new Vector2(0f, 0f);
        left.rectTransform.anchorMax = new Vector2(0f, 1f);
        left.rectTransform.pivot = new Vector2(0f, 0.5f);
        left.rectTransform.sizeDelta = new Vector2(1250f, 0f);

        Image bottom = UiKit.CreateImage("AltKarartma", canvas.transform, new Color(0f, 0f, 0f, 0.6f), UiKit.GradientV);
        bottom.rectTransform.anchorMin = new Vector2(0f, 0f);
        bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
        bottom.rectTransform.pivot = new Vector2(0.5f, 0f);
        bottom.rectTransform.sizeDelta = new Vector2(0f, 380f);

        Image top = UiKit.CreateImage("UstKarartma", canvas.transform, new Color(0f, 0f, 0f, 0.45f), UiKit.GradientV);
        top.rectTransform.anchorMin = new Vector2(0f, 1f);
        top.rectTransform.anchorMax = new Vector2(1f, 1f);
        top.rectTransform.pivot = new Vector2(0.5f, 1f);
        top.rectTransform.sizeDelta = new Vector2(0f, 260f);
        top.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);

        dustLayer = UiKit.CreateRect("Toz", canvas.transform);
        UiKit.Stretch(dustLayer);
        BuildDust();

        BuildTitle();
        BuildEntries();
        BuildCorners();
    }

    private const float TitleX = 150f, TitleY = 110f;
    private const float MenuX = 150f, MenuY = 10f;

    private void BuildTitle()
    {
        RectTransform group = UiKit.CreateRect("Baslik", canvas.transform);
        UiKit.Place(group, new Vector2(0f, 0.5f), new Vector2(TitleX, TitleY), new Vector2(900f, 360f));
        titleRect = group;
        group.pivot = new Vector2(0f, 0f);
        titleGroup = group.gameObject.AddComponent<CanvasGroup>();
        titleGroup.alpha = 0f;

        TMP_Text over = UiKit.CreateText("UstYazi", group, overline, 26f, UiKit.TextDim, TextAlignmentOptions.BottomLeft);
        over.characterSpacing = 14f;
        UiKit.Place(over.rectTransform, new Vector2(0f, 1f), new Vector2(4f, -10f), new Vector2(900f, 40f));
        over.rectTransform.pivot = new Vector2(0f, 1f);

        TMP_Text t1 = UiKit.CreateText("Satir1", group, titleTop, 132f, UiKit.Text, TextAlignmentOptions.BottomLeft,
            FontStyles.Normal, UiKit.TitleFont);
        t1.characterSpacing = 10f;
        UiKit.Place(t1.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 128f), new Vector2(900f, 170f));
        t1.rectTransform.pivot = new Vector2(0f, 0f);

        titleAccent = UiKit.CreateText("Satir2", group, titleBottom, 132f, UiKit.Accent, TextAlignmentOptions.BottomLeft,
            FontStyles.Normal, UiKit.TitleFont);
        titleAccent.characterSpacing = 10f;
        UiKit.Place(titleAccent.rectTransform, new Vector2(0f, 0f), new Vector2(0f, -6f), new Vector2(900f, 170f));
        titleAccent.rectTransform.pivot = new Vector2(0f, 0f);

        Image bar = UiKit.CreateImage("Cizgi", group, UiKit.Accent);
        UiKit.Place(bar.rectTransform, new Vector2(0f, 0f), new Vector2(6f, -30f), new Vector2(96f, 5f));
        bar.rectTransform.pivot = new Vector2(0f, 0f);
    }

    private void BuildEntries()
    {
        RectTransform list = UiKit.CreateRect("Menu", canvas.transform);
        UiKit.Place(list, new Vector2(0f, 0.5f), new Vector2(MenuX, MenuY), new Vector2(600f, 500f));
        list.pivot = new Vector2(0f, 1f);
        menuRect = list;

        float y = 0f;
        float delay = 0.7f;
        bool session = GameFlow.HasSession;
        AddPlayButton(list, session ? "DEVAM ET" : "OYNA", session ? (System.Action)GameFlow.Continue : () => GameFlow.NewGame(),
            ref y, ref delay);
        if (session) AddEntry(list, "Yeni Oyun", OnNewGame, ref y, ref delay, false, 34f);

#if UNITY_EDITOR
        // Editörde Play'e başka bir sahne açıkken basıldıysa o sahneye kısayol
        string editorScene = UnityEditor.SessionState.GetString("HospitalEscape.EditorStartScene", "");
        if (!string.IsNullOrEmpty(editorScene) && editorScene != GameFlow.MainMenuScene &&
            Application.CanStreamedLevelBeLoaded(editorScene))
        {
            AddEntry(list, "Editör: " + editorScene + " sahnesinden başla", () => GameFlow.NewGame(editorScene),
                ref y, ref delay, false, 26f);
        }
#endif

        // Sağ üst: ayarlar çarkı
        cornerRect = UiKit.CreateRect("KoseButonlari", canvas.transform);
        UiKit.Place(cornerRect, new Vector2(1f, 1f), new Vector2(-44f, -40f), new Vector2(116f, 116f));
        float x = 0f;
        AddCornerButton("Ayarlar", UiKit.Gear, () => GameUI.Ensure().OpenSettings(), ref x, ref delay);
    }

    // Büyük, dolgulu oynat butonu: ikon + kalın yazı, nabız gibi parlayan çerçeve
    private void AddPlayButton(RectTransform list, string text, System.Action onClick, ref float y, ref float delay)
    {
        const float w = 520f, h = 132f;
        Button b = UiKit.CreateButton("Oyna", list, new Vector2(w, h), 34f, onClick, UiKit.Play, text, 54f, UiKit.AccentDark);
        RectTransform rect = (RectTransform)b.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f); // hover ölçeği ortadan büyüsün
        rect.anchoredPosition = new Vector2(w * 0.5f, y - h * 0.5f);
        y -= h + 26f;

        var fx = b.GetComponent<UiButtonFx>();
        fx.graphicColor = Color.white;
        TMP_Text label = b.GetComponentInChildren<TMP_Text>();
        label.font = UiKit.TitleFont; // DEVAM ET / OYNA yalnız ASCII
        label.characterSpacing = 6f;
        label.rectTransform.offsetMin = new Vector2(70f, 0f); // ikonun sağında, kalan alanın ortasında
        Transform icon = b.transform.Find("Icon");
        ((RectTransform)icon).sizeDelta = new Vector2(64f, 64f);
        ((RectTransform)icon).anchoredPosition = new Vector2(78f, 0f);

        playGlow = UiKit.AddOutline(rect, 34f);

        var group = b.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        entries.Add(new Entry { rect = rect, group = group, delay = delay, baseX = w * 0.5f });
        delay += 0.12f;
    }

    private void AddCornerButton(string name, Sprite icon, System.Action onClick, ref float x, ref float delay)
    {
        const float size = 116f;
        Button b = UiKit.CreateButton(name, cornerRect, new Vector2(size, size), size * 0.5f, onClick, icon,
            background: UiKit.WithAlpha(UiKit.Surface, 0.85f));
        UiKit.Place((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(-x, 0f), new Vector2(size, size));
        ((RectTransform)b.transform.Find("Icon")).sizeDelta = new Vector2(66f, 66f);
        UiKit.AddOutline((RectTransform)b.transform, size * 0.5f);
        x += size + 22f;

        var group = b.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        entries.Add(new Entry { rect = (RectTransform)b.transform, group = group, delay = delay, slide = false });
        delay += 0.08f;
    }

    private void OnNewGame()
    {
        if (!GameFlow.HasSession)
        {
            GameFlow.NewGame();
            return;
        }
        GameUI.Ensure().Confirm("YENİ OYUN", "Yeni oyuna başlarsan şimdiki ilerlemen silinir.",
            "Baştan Başla", () => GameFlow.NewGame());
    }

    private void AddEntry(RectTransform list, string text, System.Action onClick, ref float y, ref float delay,
        bool primary, float size = 40f)
    {
        float height = size + 36f;
        Image hit = UiKit.CreateImage("Secenek_" + text, list, Color.clear, null, true);
        RectTransform rect = hit.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(520f, height);
        y -= height + 4f;

        var button = hit.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => Sfx.Play(SoundIds.UiClick));
        button.onClick.AddListener(() => onClick());

        Image bar = UiKit.CreateImage("Vurgu", rect, UiKit.Accent);
        bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = bar.rectTransform.pivot = new Vector2(0f, 0.5f);
        bar.rectTransform.anchoredPosition = new Vector2(10f, 0f);
        bar.rectTransform.sizeDelta = new Vector2(4f, size * 0.85f);

        TMP_Text label = UiKit.CreateText("Yazi", rect, text, size, primary ? Color.white : UiKit.TextDim,
            TextAlignmentOptions.Left, primary ? FontStyles.Bold : FontStyles.Normal);
        label.rectTransform.anchorMin = new Vector2(0f, 0f);
        label.rectTransform.anchorMax = new Vector2(1f, 1f);
        label.rectTransform.offsetMin = new Vector2(30f, 0f);
        label.rectTransform.offsetMax = Vector2.zero;

        var fx = hit.gameObject.AddComponent<MenuEntryFx>();
        fx.label = label;
        fx.bar = bar;
        fx.primary = primary;

        var group = hit.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        entries.Add(new Entry { rect = rect, group = group, delay = delay });
        delay += 0.08f;
    }

    private void BuildCorners()
    {
        // Sağ altta durmuş saat
        TMP_FontAsset clockFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Electronic Highway Sign SDF");
        clock = UiKit.CreateText("Saat", canvas.transform, clockText, 72f, new Color(0.85f, 0.2f, 0.16f, 0.85f),
            TextAlignmentOptions.BottomRight, FontStyles.Normal, clockFont);
        UiKit.Place(clock.rectTransform, new Vector2(1f, 0f), new Vector2(-70f, 84f), new Vector2(320f, 90f));

        TMP_Text date = UiKit.CreateText("Tarih", canvas.transform, dateText, 24f, UiKit.WithAlpha(UiKit.TextDim, 0.7f),
            TextAlignmentOptions.BottomRight);
        date.characterSpacing = 8f;
        UiKit.Place(date.rectTransform, new Vector2(1f, 0f), new Vector2(-72f, 52f), new Vector2(320f, 36f));

        TMP_Text version = UiKit.CreateText("Surum", canvas.transform, "v" + Application.version, 22f,
            UiKit.WithAlpha(UiKit.TextDim, 0.5f), TextAlignmentOptions.BottomLeft);
        UiKit.Place(version.rectTransform, new Vector2(0f, 0f), new Vector2(56f, 40f), new Vector2(300f, 32f));
    }

    private void BuildDust()
    {
        var rng = new System.Random(317);
        for (int i = 0; i < dustCount; i++)
        {
            Image img = UiKit.CreateImage("Zerre", dustLayer, Color.clear, UiKit.SoftCircle);
            RectTransform r = img.rectTransform;
            r.anchorMin = r.anchorMax = Vector2.zero;
            float size = 4f + (float)rng.NextDouble() * 10f;
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = new Vector2((float)rng.NextDouble() * 1920f, (float)rng.NextDouble() * 1080f);
            dust.Add((r, img, 8f + (float)rng.NextDouble() * 22f, (float)rng.NextDouble() * 10f,
                0.06f + (float)rng.NextDouble() * 0.22f));
        }
    }
}

/// <summary>Ana menü seçeneği: üstüne gelince yazı sağa kayar ve parlar, solda vurgu çizgisi belirir.</summary>
[DisallowMultipleComponent]
public class MenuEntryFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public TMP_Text label;
    public Image bar;
    public bool primary;

    private bool over, down;
    private float hover;

    public void OnPointerEnter(PointerEventData e)
    {
        over = true;
        if (e.pointerId < 0) Sfx.Play(SoundIds.UiHover); // yalnız fare
    }
    public void OnPointerExit(PointerEventData e) => over = down = false;
    public void OnPointerDown(PointerEventData e) => down = true;
    public void OnPointerUp(PointerEventData e) => down = false;

    private void OnDisable() => over = down = false;

    private void Update()
    {
        hover = Mathf.MoveTowards(hover, over ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        float e = hover * hover * (3f - 2f * hover);

        label.rectTransform.offsetMin = new Vector2(30f + 18f * e, 0f);
        Color baseColor = primary ? Color.white : UiKit.TextDim;
        label.color = Color.Lerp(baseColor, down ? UiKit.Accent : Color.white, e);
        bar.color = UiKit.WithAlpha(UiKit.Accent, primary ? Mathf.Lerp(0.55f, 1f, e) : e);
        bar.rectTransform.localScale = new Vector3(1f, Mathf.Lerp(primary ? 0.7f : 0.2f, 1f, e), 1f);
    }
}
