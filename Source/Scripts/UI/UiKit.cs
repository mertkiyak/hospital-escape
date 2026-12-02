using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Çalışma anında kurulan bütün arayüzlerin (envanter, HUD, menüler, inceleme) ortak teması ve kurulum
/// yardımcıları: renkler, yazı tipleri, yuvarlak köşeli 9-slice sprite'lar ve koddan çizilen çizgi ikonlar.
/// Sprite'lar ilk kullanımda üretilir ve oyun boyunca paylaşılır (Fast Play'de yok edildiyse yeniden üretilir).
/// </summary>
public static class UiKit
{
    public const int UiLayer = 5;
    public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

    /// <summary>Parmakla rahat basılan en küçük hedef (arayüz birimi); küçük butonların tıklama alanı buna büyür.</summary>
    public const float MinTouchSize = 100f;

    // ---------------------------------------------------------------- Tema

    public static readonly Color Panel = new Color(0.035f, 0.045f, 0.055f, 0.86f);
    public static readonly Color PanelSolid = new Color(0.045f, 0.055f, 0.065f, 0.97f);
    public static readonly Color Surface = new Color(0.13f, 0.15f, 0.16f, 0.94f);
    public static readonly Color SurfaceHover = new Color(0.2f, 0.23f, 0.24f, 0.98f);
    public static readonly Color SurfacePressed = new Color(0.09f, 0.1f, 0.11f, 0.98f);
    public static readonly Color Line = new Color(1f, 1f, 1f, 0.09f);
    public static readonly Color Accent = new Color(0.4f, 0.9f, 0.82f, 1f);
    public static readonly Color AccentDark = new Color(0.13f, 0.36f, 0.33f, 1f);
    public static readonly Color Text = new Color(0.93f, 0.95f, 0.95f, 1f);
    public static readonly Color TextDim = new Color(0.6f, 0.66f, 0.67f, 1f);
    public static readonly Color Danger = new Color(0.96f, 0.42f, 0.38f, 1f);
    /// <summary>Koleksiyon yıldızı / başarım rengi.</summary>
    public static readonly Color Gold = new Color(1f, 0.79f, 0.3f, 1f);
    public static readonly Color Scrim = new Color(0.01f, 0.015f, 0.02f, 0.78f);

    public static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }

    // ---------------------------------------------------------------- Yazı tipleri

    private static TMP_FontAsset titleFont;
    private static bool titleFontLoaded;

    /// <summary>Başlıklar için Oswald Bold (Türkçe harfler dahil; Hospital Escape > Arayüz > Türkçe Fontları Kur).
    /// Bulunamazsa varsayılan font.</summary>
    public static TMP_FontAsset TitleFont
    {
        get
        {
            if (!titleFontLoaded)
            {
                titleFontLoaded = true;
                titleFont = Resources.Load<TMP_FontAsset>("Fonts/Baslik SDF");
            }
            return titleFont != null ? titleFont : TMP_Settings.defaultFontAsset;
        }
    }

    // ---------------------------------------------------------------- Sprite'lar

    /// <summary>9-slice sprite'ların köşe yarıçapı (piksel); <see cref="SetRadius"/> bununla ölçekler.</summary>
    public const float SpriteRadius = 24f;

    private static Sprite rounded, ring, softCircle, gradientH, gradientV;
    private static Sprite chevron, doubleChevron, menu, close, arrowBack, check, spinner, play, star, starOutline, gear, bolt;

    public static Sprite Rounded => Ensure(ref rounded, () => CreateRounded("UiRounded", 64, SpriteRadius, 0f));
    public static Sprite Ring => Ensure(ref ring, () => CreateRounded("UiRing", 64, SpriteRadius, 3f));

    /// <summary>Ortası opak, kenara doğru sönen yuvarlak leke (vinyet, parıltı).</summary>
    public static Sprite SoftCircle => Ensure(ref softCircle, CreateSoftCircle);

    /// <summary>Soldan (opak) sağa (saydam) yatay geçiş.</summary>
    public static Sprite GradientH => Ensure(ref gradientH, () => CreateGradient("UiGradientH", true));

    /// <summary>Alttan (opak) üste (saydam) dikey geçiş.</summary>
    public static Sprite GradientV => Ensure(ref gradientV, () => CreateGradient("UiGradientV", false));

    /// <summary>Sağı gösteren ok başı (döndürerek her yön).</summary>
    public static Sprite Chevron => Ensure(ref chevron, () => CreateIcon("IconChevron", p =>
        Mathf.Min(Segment(p, new Vector2(-0.16f, -0.36f), new Vector2(0.2f, 0f)),
                  Segment(p, new Vector2(-0.16f, 0.36f), new Vector2(0.2f, 0f))) - Stroke));

    public static Sprite DoubleChevron => Ensure(ref doubleChevron, () => CreateIcon("IconDoubleChevron", p =>
        Mathf.Min(
            Mathf.Min(Segment(p, new Vector2(-0.34f, -0.3f), new Vector2(-0.04f, 0f)),
                      Segment(p, new Vector2(-0.34f, 0.3f), new Vector2(-0.04f, 0f))),
            Mathf.Min(Segment(p, new Vector2(0.02f, -0.3f), new Vector2(0.32f, 0f)),
                      Segment(p, new Vector2(0.02f, 0.3f), new Vector2(0.32f, 0f)))) - Stroke));

    public static Sprite Menu => Ensure(ref menu, () => CreateIcon("IconMenu", p =>
        Mathf.Min(Segment(p, new Vector2(-0.34f, 0.27f), new Vector2(0.34f, 0.27f)),
                  Mathf.Min(Segment(p, new Vector2(-0.34f, 0f), new Vector2(0.34f, 0f)),
                            Segment(p, new Vector2(-0.34f, -0.27f), new Vector2(0.34f, -0.27f)))) - Stroke));

    public static Sprite Close => Ensure(ref close, () => CreateIcon("IconClose", p =>
        Mathf.Min(Segment(p, new Vector2(-0.3f, -0.3f), new Vector2(0.3f, 0.3f)),
                  Segment(p, new Vector2(-0.3f, 0.3f), new Vector2(0.3f, -0.3f))) - Stroke));

    /// <summary>Sola bakan, gövdeli ok.</summary>
    public static Sprite ArrowBack => Ensure(ref arrowBack, () => CreateIcon("IconArrowBack", p =>
        Mathf.Min(Segment(p, new Vector2(-0.34f, 0f), new Vector2(0.36f, 0f)),
                  Mathf.Min(Segment(p, new Vector2(-0.34f, 0f), new Vector2(-0.04f, 0.3f)),
                            Segment(p, new Vector2(-0.34f, 0f), new Vector2(-0.04f, -0.3f)))) - Stroke));

    public static Sprite Check => Ensure(ref check, () => CreateIcon("IconCheck", p =>
        Mathf.Min(Segment(p, new Vector2(-0.32f, 0.02f), new Vector2(-0.08f, -0.24f)),
                  Segment(p, new Vector2(-0.08f, -0.24f), new Vector2(0.34f, 0.26f))) - Stroke));

    public static Sprite Play => Ensure(ref play, () => CreateIcon("IconPlay", p =>
        Triangle(p, new Vector2(-0.22f, 0.32f), new Vector2(-0.22f, -0.32f), new Vector2(0.32f, 0f)) - 0.03f));

    /// <summary>Dolu beş köşeli yıldız (koleksiyon, başarımlar).</summary>
    public static Sprite Star => Ensure(ref star, () => CreateIcon("IconStar", p => StarSdf(p, 0.42f, 0.45f)));

    /// <summary>İçi boş beş köşeli yıldız.</summary>
    public static Sprite StarOutline => Ensure(ref starOutline, () => CreateIcon("IconStarOutline", p =>
        Mathf.Abs(StarSdf(p, 0.38f, 0.45f)) - 0.035f));

    /// <summary>Ayarlar çarkı: sekiz dişli, ortası delik.</summary>
    public static Sprite Gear => Ensure(ref gear, () => CreateIcon("IconGear", GearSdf));

    /// <summary>Dolu şimşek (elektrik yok bildirimi).</summary>
    public static Sprite Bolt => Ensure(ref bolt, () => CreateIcon("IconBolt", p =>
        Mathf.Min(Triangle(p, new Vector2(0.17f, 0.44f), new Vector2(-0.24f, -0.05f), new Vector2(0.07f, -0.05f)),
                  Triangle(p, new Vector2(-0.13f, -0.44f), new Vector2(0.24f, 0.07f), new Vector2(-0.07f, 0.07f))) - 0.02f));

    /// <summary>Yükleniyor halkası (270°'lik yay).</summary>
    public static Sprite Spinner => Ensure(ref spinner, () => CreateIcon("IconSpinner", p =>
        Arc(p, 135f * Mathf.Deg2Rad, 0.34f) - Stroke));

    private const float Stroke = 0.055f; // ikon çizgi kalınlığının yarısı (ikon boyuna oranla)

    private static Sprite Ensure(ref Sprite sprite, Func<Sprite> create)
    {
        if (sprite == null) sprite = create();
        return sprite;
    }

    // ---------------------------------------------------------------- Kurulum yardımcıları

    /// <summary>Ekran üstü kanvas: 1920x1080 referanslı ölçekleyiciyle.</summary>
    public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = UiLayer;
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        ConfigureScaler(go.GetComponent<CanvasScaler>());
        return canvas;
    }

    /// <summary>Ölçekleyiciyi ortak ayara getirir (1920x1080 referansı, genişlik/yükseklik yarı yarıya).</summary>
    public static void ConfigureScaler(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
    }

    public static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = UiLayer;
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = UiLayer;
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = raycast;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return img;
    }

    /// <summary>Yuvarlak köşeli kutu; <paramref name="radius"/> arayüz birimi.</summary>
    public static Image CreatePanel(string name, Transform parent, Color color, float radius, bool raycast = false)
    {
        Image img = CreateImage(name, parent, color, Rounded, raycast);
        SetRadius(img, radius);
        return img;
    }

    /// <summary>9-slice köşe yarıçapını arayüz birimi cinsinden ayarlar (kenar halkası da aynı oranda incelir).</summary>
    public static void SetRadius(Image img, float radius)
    {
        img.pixelsPerUnitMultiplier = SpriteRadius / Mathf.Max(1f, radius);
    }

    public static TMP_Text CreateText(string name, Transform parent, string text, float size,
        Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, FontStyles style = FontStyles.Normal,
        TMP_FontAsset font = null)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = UiLayer;
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    /// <summary>
    /// Arka planlı buton (ikon ve/veya yazı). Görünümü (üstüne gelme, basma, devre dışı) <see cref="UiButtonFx"/> yönetir.
    /// </summary>
    public static Button CreateButton(string name, Transform parent, Vector2 size, float radius, Action onClick,
        Sprite icon = null, string label = null, float labelSize = 30f, Color? background = null)
    {
        Image bg = CreatePanel(name, parent, background ?? Surface, radius, true);
        bg.rectTransform.sizeDelta = size;

        var button = bg.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => Sfx.Play(SoundIds.UiClick));
        if (onClick != null) button.onClick.AddListener(() => onClick());

        ExpandTouchArea(bg, size);

        var fx = bg.gameObject.AddComponent<UiButtonFx>();
        fx.background = bg;
        fx.normal = background ?? Surface;
        fx.hover = background.HasValue ? Color.Lerp(background.Value, Color.white, 0.12f) : SurfaceHover;
        fx.pressed = background.HasValue ? Color.Lerp(background.Value, Color.black, 0.25f) : SurfacePressed;

        if (icon != null)
        {
            Image ic = CreateImage("Icon", bg.transform, Text, icon);
            ic.preserveAspect = true;
            float s = Mathf.Min(size.x, size.y) * 0.5f;
            RectTransform r = ic.rectTransform;
            if (string.IsNullOrEmpty(label))
            {
                r.sizeDelta = new Vector2(s, s);
            }
            else
            {
                r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
                r.sizeDelta = new Vector2(s * 0.8f, s * 0.8f);
                r.anchoredPosition = new Vector2(size.y * 0.5f, 0f);
            }
            fx.graphics.Add(ic);
        }

        if (!string.IsNullOrEmpty(label))
        {
            TMP_Text t = CreateText("Label", bg.transform, label, labelSize, Text);
            Stretch(t.rectTransform);
            if (icon != null) t.rectTransform.offsetMin = new Vector2(size.y * 0.75f, 0f);
            fx.graphics.Add(t);
        }
        return button;
    }

    /// <summary>Görünümü değiştirmeden tıklama alanını en az <see cref="MinTouchSize"/> yapar.</summary>
    public static void ExpandTouchArea(Image image, Vector2 size)
    {
        float x = Mathf.Max(0f, (MinTouchSize - size.x) * 0.5f);
        float y = Mathf.Max(0f, (MinTouchSize - size.y) * 0.5f);
        image.raycastPadding = new Vector4(-x, -y, -x, -y); // eksi değer alanı dışa büyütür
    }

    /// <summary>Çentik, kamera deliği ve sistem çubuklarının kapladığı kenarlar: x sol, y alt, z sağ, w üst (arayüz birimi).</summary>
    public static Vector4 SafeInsets(Canvas canvas)
    {
        Rect safe = Screen.safeArea;
        float k = Mathf.Max(0.0001f, canvas.scaleFactor);
        return new Vector4(
            Mathf.Max(0f, safe.xMin) / k,
            Mathf.Max(0f, safe.yMin) / k,
            Mathf.Max(0f, Screen.width - safe.xMax) / k,
            Mathf.Max(0f, Screen.height - safe.yMax) / k);
    }

    /// <summary>Kutunun etrafına ince açık çerçeve (aynı köşe yarıçapıyla).</summary>
    public static Image AddOutline(RectTransform target, float radius)
    {
        Image ring = CreateImage("Cerceve", target, Line, Ring);
        SetRadius(ring, radius);
        Stretch(ring.rectTransform);
        return ring;
    }

    /// <summary>Sahnede EventSystem yoksa yeni Input System modülüyle bir tane ekler.</summary>
    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;

        var go = new GameObject("EventSystem");
        go.SetActive(false);
        go.AddComponent<EventSystem>();
        go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
        go.SetActive(true);
    }

    // inset > 0 içeri, < 0 dışarı taşır
    public static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    /// <summary>Çapa + pivot aynı noktada, verilen konum ve boyutla.</summary>
    public static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    /// <summary>Kare hızından bağımsız üstel yaklaşma katsayısı.</summary>
    public static float Damp(float speed, float dt) => 1f - Mathf.Exp(-speed * dt);

    // Her kare çalışan arayüz kodu için: değer değişmediyse yazmaz. Aynı değeri yazmak da kanvası
    // kirletip her kare yeniden kurdurabilir (mobilde boşa CPU/GPU).

    public static void SetAnchoredPosition(RectTransform r, Vector2 v)
    {
        if ((r.anchoredPosition - v).sqrMagnitude > 1e-6f) r.anchoredPosition = v;
    }

    public static void SetSizeDelta(RectTransform r, Vector2 v)
    {
        if ((r.sizeDelta - v).sqrMagnitude > 1e-6f) r.sizeDelta = v;
    }

    public static void SetScale(Transform t, Vector3 v)
    {
        if ((t.localScale - v).sqrMagnitude > 1e-10f) t.localScale = v;
    }

    public static void SetAlpha(CanvasGroup g, float a)
    {
        if (g.alpha != a) g.alpha = a;
    }

    public static void SetBlocksRaycasts(CanvasGroup g, bool b)
    {
        if (g.blocksRaycasts != b) g.blocksRaycasts = b;
    }

    /// <summary>Lerp ile hedefe yaklaşır, çok yaklaşınca tam hedefe oturur (sonsuza dek küçük adımlarla yazmasın).</summary>
    public static Vector2 Approach(Vector2 from, Vector2 to, float k)
    {
        Vector2 v = Vector2.Lerp(from, to, k);
        return (v - to).sqrMagnitude < 1e-4f ? to : v;
    }

    /// <summary>Açı için <see cref="Approach(Vector2, Vector2, float)"/>.</summary>
    public static float ApproachAngle(float from, float to, float k)
    {
        float a = Mathf.LerpAngle(from, to, k);
        return Mathf.Abs(Mathf.DeltaAngle(a, to)) < 0.05f ? to : a;
    }

    // ---------------------------------------------------------------- Sprite üretimi

    private static Sprite CreateRounded(string spriteName, int size, float radius, float ringWidth)
    {
        Texture2D tex = NewTexture(spriteName, size, size);
        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                          + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius; // < 0: şeklin içi
                float a = Mathf.Clamp01(0.5f - d);
                if (ringWidth > 0f) a *= Mathf.Clamp01(d + ringWidth + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        float border = radius + 1f;
        Sprite s = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        s.name = spriteName;
        return s;
    }

    private static Sprite CreateSoftCircle()
    {
        const int size = 128;
        Texture2D tex = NewTexture("UiSoftCircle", size, size);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f).magnitude * 2f;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        Sprite s = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        s.name = "UiSoftCircle";
        return s;
    }

    private static Sprite CreateGradient(string spriteName, bool horizontal)
    {
        const int length = 256;
        Texture2D tex = horizontal ? NewTexture(spriteName, length, 1) : NewTexture(spriteName, 1, length);
        var pixels = new Color32[length];
        for (int i = 0; i < length; i++)
        {
            float a = 1f - (i + 0.5f) / length;
            a = a * a * (3f - 2f * a);
            pixels[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        Sprite s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        s.name = spriteName;
        return s;
    }

    // İşaretli uzaklık fonksiyonundan (ikon boyuna oranla, merkez 0, y yukarı) kenarı yumuşatılmış ikon
    private static Sprite CreateIcon(string spriteName, Func<Vector2, float> sdf)
    {
        const int size = 96;
        Texture2D tex = NewTexture(spriteName, size, size, true);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size - 0.5f, (y + 0.5f) / size - 0.5f);
                float d = sdf(p) * size;
                float a = Mathf.Clamp01(0.5f - d);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        Sprite s = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        s.name = spriteName;
        return s;
    }

    private static Texture2D NewTexture(string name, int w, int h, bool mips = false)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, mips)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
    }

    private static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude;
    }

    // Dolu üçgen (köşeler saat yönünde ya da tersi olabilir)
    private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d = Mathf.Min(Segment(p, a, b), Mathf.Min(Segment(p, b, c), Segment(p, c, a)));
        float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
        bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
        return inside ? -d : d;
    }

    // Ucu yukarıda beş köşeli yıldız; r dış yarıçap, rf iç/dış oranı (Inigo Quilez, sdStar5)
    private static float StarSdf(Vector2 p, float r, float rf)
    {
        var k1 = new Vector2(0.809016994375f, -0.587785252292f);
        var k2 = new Vector2(-k1.x, k1.y);
        p.y += 0.03f; // görsel merkez
        p.x = Mathf.Abs(p.x);
        p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
        p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
        p.x = Mathf.Abs(p.x);
        p.y -= r;
        Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
        float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
        return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
    }

    private static float GearSdf(Vector2 p)
    {
        const int teeth = 8;
        float r = p.magnitude;
        float sector = 2f * Mathf.PI / teeth;
        float a = Mathf.Atan2(p.x, p.y); // 0 = yukarı
        float rot = Mathf.Round(a / sector) * sector; // saat yönündeki açı kadar saat tersine döndür
        float c = Mathf.Cos(rot), s = Mathf.Sin(rot);
        var q = new Vector2(c * p.x - s * p.y, s * p.x + c * p.y); // en yakın diş yukarıda
        float tooth = Box(q - new Vector2(0f, 0.335f), new Vector2(0.062f, 0.075f)) - 0.012f;
        float body = r - 0.29f;
        float hole = 0.115f - r;
        return Mathf.Max(Mathf.Min(body, tooth), hole);
    }

    private static float Box(Vector2 p, Vector2 halfSize)
    {
        var d = new Vector2(Mathf.Abs(p.x) - halfSize.x, Mathf.Abs(p.y) - halfSize.y);
        return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    // Alttan ortalanmış, yarı açıklığı halfAperture olan yay (uçları yuvarlak), yarıçap r
    private static float Arc(Vector2 p, float halfAperture, float r)
    {
        p.x = Mathf.Abs(p.x);
        p.y = -p.y;
        var sc = new Vector2(Mathf.Sin(halfAperture), Mathf.Cos(halfAperture));
        return sc.y * p.x > sc.x * p.y ? (p - sc * r).magnitude : Mathf.Abs(p.magnitude - r);
    }
}

/// <summary>
/// Butonun üstüne gelme / basma / devre dışı görünümü: arka plan rengi ve hafif ölçek, zamandan bağımsız
/// (oyun duraklatılmışken de çalışır).
/// </summary>
[DisallowMultipleComponent]
public class UiButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public Image background;
    public Color normal = UiKit.Surface;
    public Color hover = UiKit.SurfaceHover;
    public Color pressed = UiKit.SurfacePressed;

    [Tooltip("Rengi seçili/üstünde durumuna göre değişen ikon ve yazılar.")]
    public System.Collections.Generic.List<Graphic> graphics = new System.Collections.Generic.List<Graphic>();

    public Color graphicColor = UiKit.Text;
    public Color graphicHoverColor = Color.white;

    [Tooltip("Kapalıysa ölçeğe dokunmaz (ölçeği başka bir script yönetiyorsa).")]
    public bool animateScale = true;

    [Range(0.8f, 1f)] public float pressedScale = 0.95f;
    [Range(1f, 1.15f)] public float hoverScale = 1.03f;

    /// <summary>Seçili (ör. açık sekme) görünümü: vurgulu arka plan.</summary>
    public bool highlighted;
    public Color highlightColor = UiKit.AccentDark;

    private Selectable selectable;
    private bool over, down;
    private float scale = 1f;

    private void Awake() => selectable = GetComponent<Selectable>();

    private void OnDisable()
    {
        over = down = false;
        scale = 1f;
        if (animateScale) transform.localScale = Vector3.one;
        Apply(1f);
    }

    [Tooltip("Fare üstüne gelince kısık ses (dokunmatikte çalmaz).")]
    public bool hoverSound = true;

    public void OnPointerEnter(PointerEventData e)
    {
        over = true;
        // Dokunmatikte üstüne gelme yok; fare imleci (pointerId < 0) gelince çalar
        bool interactable = selectable == null || selectable.IsInteractable();
        if (hoverSound && interactable && e.pointerId < 0) Sfx.Play(SoundIds.UiHover);
    }

    public void OnPointerExit(PointerEventData e) => over = down = false;
    public void OnPointerDown(PointerEventData e) => down = true;
    public void OnPointerUp(PointerEventData e) => down = false;

    private void Update() => Apply(UiKit.Damp(18f, Time.unscaledDeltaTime));

    private void Apply(float k)
    {
        bool interactable = selectable == null || selectable.IsInteractable();
        bool hot = interactable && over;

        Color target = highlighted ? highlightColor : normal;
        if (interactable && down) target = pressed;
        else if (hot) target = highlighted ? Color.Lerp(highlightColor, Color.white, 0.1f) : hover;
        if (!interactable) target.a *= 0.45f;

        if (background != null) background.color = Color.Lerp(background.color, target, k);

        Color g = hot || highlighted ? graphicHoverColor : graphicColor;
        if (!interactable) g.a *= 0.4f;
        foreach (Graphic graphic in graphics)
        {
            if (graphic != null) graphic.color = Color.Lerp(graphic.color, g, k);
        }

        if (!animateScale) return;
        float targetScale = interactable && down ? pressedScale : hot ? hoverScale : 1f;
        scale = Mathf.Lerp(scale, targetScale, k);
        transform.localScale = Vector3.one * scale;
    }
}

/// <summary>
/// Paneli yumuşakça açıp kapatır (saydamlık + hafif büyüme), zamandan bağımsız. Tamamen kapanınca nesneyi pasif yapar.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
public class UiFade : MonoBehaviour
{
    [Range(1f, 30f)] public float speed = 9f;
    [Range(0.8f, 1f)] public float hiddenScale = 0.96f;

    [Tooltip("Büyüyüp küçülen kısım (boşsa ölçek değişmez).")]
    public RectTransform scaleTarget;

    public bool Shown { get; private set; }

    private CanvasGroup group;
    private float t;

    private CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();

    public void Show(bool instant = false)
    {
        Shown = true;
        gameObject.SetActive(true);
        if (instant) t = 1f;
        Apply();
    }

    public void Hide(bool instant = false)
    {
        Shown = false;
        if (instant) t = 0f;
        Apply();
        if (t <= 0f) gameObject.SetActive(false);
    }

    private void Update()
    {
        t = Mathf.MoveTowards(t, Shown ? 1f : 0f, Time.unscaledDeltaTime * speed);
        Apply();
        if (!Shown && t <= 0f) gameObject.SetActive(false);
    }

    private void Apply()
    {
        float e = t * t * (3f - 2f * t);
        Group.alpha = e;
        Group.blocksRaycasts = Shown;
        Group.interactable = Shown;
        if (scaleTarget != null) scaleTarget.localScale = Vector3.one * Mathf.Lerp(hiddenScale, 1f, e);
    }
}
