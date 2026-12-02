using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Masadaki fotoğraf albümü. Tıklanınca ekranda açık bir albüm belirir: koyu sayfalarda köşeliklerle tutturulmuş,
/// beyaz kenarlı fotoğraflar, her açılımda iki sayfa. Sayfalar oklarla, A/D ve yön tuşlarıyla veya parmağı kaydırarak
/// çevrilir (sayfa sırttan dönerek kıvrılır); bir fotoğrafa tıklamak onu büyütür. Kapat, ESC, S, aşağı ok, sağ tık veya
/// Android geri tuşu kapatır. İlk sayfa iç kapaktır (<see cref="title"/>), sonra her sayfada bir fotoğraf.
/// Arayüz ilk açılışta koddan kurulur. Açıkken <see cref="IsOpen"/> dünya tıklamalarını ve kamera kısayollarını durdurur.
/// Model ve fotoğraflar: Tools/generate_photo_album.py (Assets/Models/Album, Assets/Textures/Album).
/// </summary>
[DisallowMultipleComponent]
public class PhotoAlbum : Interactable
{
    private static readonly Color Leather = new Color(0.30f, 0.09f, 0.09f, 1f);
    private static readonly Color LeatherEdge = new Color(0.17f, 0.05f, 0.05f, 1f);
    private static readonly Color PageColor = new Color(0.115f, 0.105f, 0.098f, 1f);
    private static readonly Color PrintBorder = new Color(0.95f, 0.94f, 0.9f, 1f);
    private static readonly Color CornerColor = new Color(0.05f, 0.045f, 0.04f, 1f);
    private static readonly Color Chalk = new Color(0.86f, 0.84f, 0.78f, 1f);

    private static readonly Vector2 PageSize = new Vector2(700f, 800f);
    private const float PhotoSize = 520f;
    private const float SwipePixels = 60f;

    [Header("Albüm")]
    [Tooltip("Sayfa sırasıyla fotoğraflar (Assets/Textures/Album/Album_NN.png).")]
    public Texture2D[] photos;

    [Tooltip("Fotoğrafların altına beyaz kalemle yazılan notlar (fotoğrafla aynı sıra; boş bırakılabilir).")]
    public string[] captions;

    [Tooltip("İç kapakta (ilk sayfa) yazan başlık; boşsa sadece süs çizgisi.")]
    public string title = "";

    [Header("Arayüz")]
    [Tooltip("Envanter panelinin (100) üstünde, incelemenin (500) altında.")]
    public int sortingOrder = 200;

    [Range(0.15f, 1.5f)]
    public float flipDuration = 0.55f;

    [Range(0f, 8f), Tooltip("Fotoğrafların sayfaya eğik yapıştırılma açısı (derece, sayfadan sayfaya değişir).")]
    public float photoTilt = 2.5f;

    private static bool open;
    private static int closedFrame = -1;

    /// <summary>Albüm açık mı? Kapandığı karede de true kalır ki aynı ESC/sağ tık kamerayı da geri götürmesin.</summary>
    public static bool IsOpen => open || Time.frameCount == closedFrame;

    private class PageView
    {
        public RectTransform root;
        public RectTransform print, gutter;
        public RawImage photo;
        public TMP_Text caption, titleText, pageNo;
        public GameObject ornament;
        public Image shade;
        public int photoIndex = -1;
    }

    private GameObject canvasGo;
    private CanvasGroup group;
    private RectTransform book;
    private PageView left, right, flipFront, flipBack;
    private RectTransform flip;
    private Image flipShade;
    private TMP_Text spreadText;
    private GameObject previousButton, nextButton;
    private GameObject zoomRoot;
    private RawImage zoomPhoto;
    private TMP_Text zoomCaption;
    private static Sprite cornerSprite;

    private int spread;          // açık açılım: sol sayfa 2*spread, sağ sayfa 2*spread+1
    private int flipDir;         // 0 yok, +1 ileri, -1 geri
    private float flipT;
    private float openT;
    private bool pointerDown;
    private Vector2 pressPos;

    private int PageCount => ((photos != null ? photos.Length : 0) + 2) / 2 * 2; // iç kapak + fotoğraflar, çifte yuvarlanır
    private int SpreadCount => PageCount / 2;

    private void Awake()
    {
        // Fast Play statikleri sıfırlamaz
        open = false;
        closedFrame = -1;
    }

    private void OnDisable()
    {
        if (open) Close();
    }

    public override bool CanInteract => base.CanInteract && !open;

    public override void Interact() => Open();

    public void Open()
    {
        if (open || InspectionManager.IsInspecting || ArchiveCardViewer.IsOpen) return;
        if (canvasGo == null) BuildUi();
        UiKit.EnsureEventSystem();
        canvasGo.SetActive(true);
        open = true;
        pointerDown = false;
        flipDir = 0;
        openT = 0f;
        zoomRoot.SetActive(false);
        spread = Mathf.Clamp(spread, 0, SpreadCount - 1);
        ShowSpread();
        Animate();
    }

    public void Close()
    {
        open = false;
        closedFrame = Time.frameCount;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    /// <summary>Önceki (-1) veya sonraki (+1) açılıma çevirir; uçlarda durur.</summary>
    public void Turn(int direction)
    {
        if (flipDir != 0) FinishFlip();
        int next = spread + direction;
        if (next < 0 || next >= SpreadCount) return;

        flipDir = direction;
        flipT = 0f;
        Sfx.Play(SoundIds.Paper);
        int oldSpread = spread;
        spread = next;

        if (direction > 0)
        {
            // eski sağ sayfa sırttan sola kıvrılır; altında yeni sağ sayfa, arkasında yeni sol sayfa
            Fill(left, oldSpread * 2);
            Fill(right, spread * 2 + 1);
            Fill(flipFront, oldSpread * 2 + 1);
            Fill(flipBack, spread * 2);
            SetSide(flipFront, true);
            SetSide(flipBack, false);
            flip.pivot = new Vector2(0f, 0.5f);
        }
        else
        {
            Fill(left, spread * 2);
            Fill(right, oldSpread * 2 + 1);
            Fill(flipFront, oldSpread * 2);
            Fill(flipBack, spread * 2 + 1);
            SetSide(flipFront, false);
            SetSide(flipBack, true);
            flip.pivot = new Vector2(1f, 0.5f);
        }
        flip.anchoredPosition = Vector2.zero;
        flip.gameObject.SetActive(true);
        RefreshControls();
        Animate();
    }

    private void FinishFlip()
    {
        flipDir = 0;
        flip.gameObject.SetActive(false);
        ShowSpread();
    }

    private void ShowSpread()
    {
        Fill(left, spread * 2);
        Fill(right, spread * 2 + 1);
        flip.gameObject.SetActive(false);
        RefreshControls();
    }

    private void RefreshControls()
    {
        spreadText.text = $"{spread + 1} / {SpreadCount}";
        previousButton.SetActive(spread > 0);
        nextButton.SetActive(spread < SpreadCount - 1);
    }

    private void Update()
    {
        if (!open) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

        if (flipDir != 0)
        {
            flipT += dt / flipDuration;
            if (flipT >= 1f) FinishFlip();
        }
        openT = Mathf.Min(1f, openT + dt / 0.25f);
        Animate();

        Keyboard kb = Keyboard.current;
        bool back = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                    || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame);
        if (back)
        {
            if (zoomRoot.activeSelf) zoomRoot.SetActive(false);
            else Close();
            return;
        }

        if (zoomRoot.activeSelf) return;

        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Turn(-1);
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Turn(1);
        }

        // Parmakla kaydırma: sola çekmek sonraki sayfayı getirir
        Pointer p = Pointer.current;
        if (p == null) return;
        if (p.press.wasPressedThisFrame)
        {
            pointerDown = true;
            pressPos = p.position.ReadValue();
        }
        else if (pointerDown && p.press.wasReleasedThisFrame)
        {
            pointerDown = false;
            float dx = p.position.ReadValue().x - pressPos.x;
            if (Mathf.Abs(dx) > InteractionController.TapSlop(SwipePixels)) Turn(dx < 0f ? 1 : -1);
        }
    }

    private void Animate()
    {
        float e = 1f - Mathf.Pow(1f - openT, 3f);
        group.alpha = e;
        book.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);

        if (flipDir == 0) return;
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flipT));
        float c = Mathf.Cos(t * Mathf.PI);
        float s = Mathf.Sin(t * Mathf.PI);
        // x ölçeği 1 → -1: sayfa sırt etrafında öbür tarafa geçer; arka yüz kendi içinde aynalı olduğundan düz okunur
        flip.localScale = new Vector3(c, 1f + 0.035f * s, 1f);
        bool front = c >= 0f;
        flipFront.root.gameObject.SetActive(front);
        flipBack.root.gameObject.SetActive(!front);
        flipShade.color = new Color(0f, 0f, 0f, 0.45f * s);
    }

    private void Fill(PageView view, int page)
    {
        int count = photos != null ? photos.Length : 0;
        bool isTitle = page == 0;
        int photoIndex = page - 1;
        bool hasPhoto = !isTitle && photoIndex < count && photos[photoIndex] != null;

        view.photoIndex = hasPhoto ? photoIndex : -1;
        view.print.gameObject.SetActive(hasPhoto);
        view.titleText.gameObject.SetActive(isTitle && !string.IsNullOrEmpty(title));
        view.titleText.text = title;
        view.ornament.SetActive(isTitle);
        view.pageNo.text = page > 0 && page <= count ? page.ToString() : "";

        string text = hasPhoto && captions != null && photoIndex < captions.Length ? captions[photoIndex] : "";
        view.caption.text = text;
        view.caption.gameObject.SetActive(!string.IsNullOrEmpty(text));
        if (!hasPhoto) return;

        Texture2D tex = photos[photoIndex];
        view.photo.texture = tex;
        float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
        Vector2 size = aspect >= 1f ? new Vector2(PhotoSize, PhotoSize / aspect) : new Vector2(PhotoSize * aspect, PhotoSize);
        view.print.sizeDelta = size + new Vector2(36f, 36f);

        // Her sayfada biraz farklı eğim ve kayma: elle yapıştırılmış gibi
        float r = Mathf.Sin(photoIndex * 12.9898f + 1.7f) * 43758.5453f;
        r -= Mathf.Floor(r);
        float tilt = (photoIndex % 2 == 0 ? -1f : 1f) * photoTilt * (0.35f + 0.65f * r);
        view.print.localRotation = Quaternion.Euler(0f, 0f, tilt);
        view.print.anchoredPosition = new Vector2((r - 0.5f) * 30f, string.IsNullOrEmpty(text) ? 10f : 45f);
    }

    /// <summary>Sırt gölgesini ve sayfa numarasını sağ (sırt solda) ya da sol sayfa düzenine getirir.</summary>
    private static void SetSide(PageView view, bool rightSide)
    {
        RectTransform g = view.gutter;
        g.anchorMin = new Vector2(rightSide ? 0f : 1f, 0f);
        g.anchorMax = new Vector2(rightSide ? 0f : 1f, 1f);
        g.pivot = new Vector2(0f, 0.5f);
        g.anchoredPosition = Vector2.zero;
        g.localScale = new Vector3(rightSide ? 1f : -1f, 1f, 1f);

        RectTransform n = view.pageNo.rectTransform;
        Vector2 a = new Vector2(rightSide ? 1f : 0f, 0f);
        n.anchorMin = n.anchorMax = n.pivot = a;
        n.anchoredPosition = new Vector2(rightSide ? -40f : 40f, 22f);
    }

    private void Zoom(PageView view)
    {
        if (flipDir != 0 || view.photoIndex < 0) return;
        Texture2D tex = photos[view.photoIndex];
        zoomPhoto.texture = tex;
        float aspect = tex.height > 0 ? (float)tex.width / tex.height : 1f;
        const float s = 880f;
        ((RectTransform)zoomPhoto.transform.parent).sizeDelta =
            (aspect >= 1f ? new Vector2(s, s / aspect) : new Vector2(s * aspect, s)) + new Vector2(44f, 44f);
        string text = captions != null && view.photoIndex < captions.Length ? captions[view.photoIndex] : "";
        zoomCaption.text = text;
        zoomRoot.SetActive(true);
    }

    // ---------------------------------------------------------------- Arayüz

    private void BuildUi()
    {
        Canvas canvas = UiKit.CreateCanvas("FotografAlbumu", transform, sortingOrder);
        canvasGo = canvas.gameObject;
        group = canvasGo.AddComponent<CanvasGroup>();

        // Tüm ekranı kaplar; tıklamalar dünyaya geçmez
        Image backdrop = UiKit.CreateImage("Arkaplan", canvasGo.transform, new Color(0.02f, 0.02f, 0.025f, 0.92f), null, true);
        UiKit.Stretch(backdrop.rectTransform);

        book = UiKit.CreateRect("Albüm", canvasGo.transform);
        UiKit.Place(book, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(PageSize.x * 2f + 70f, PageSize.y + 60f));
        book.pivot = new Vector2(0.5f, 0.5f);

        Image shadow = UiKit.CreateImage("Golge", book, new Color(0f, 0f, 0f, 0.55f), UiKit.SoftCircle);
        UiKit.Stretch(shadow.rectTransform, -90f);
        shadow.rectTransform.anchoredPosition = new Vector2(0f, -25f);

        Image coverEdge = UiKit.CreatePanel("Kapak_Kenar", book, LeatherEdge, 22f);
        UiKit.Stretch(coverEdge.rectTransform, -6f);
        Image cover = UiKit.CreatePanel("Kapak", book, Leather, 18f);
        UiKit.Stretch(cover.rectTransform);

        left = BuildPage(book, "Sol_Sayfa", false);
        right = BuildPage(book, "Sag_Sayfa", true);

        // Sırt: ortada iki sayfanın birleştiği koyu çizgi
        Image spine = UiKit.CreateImage("Sirt", book, new Color(0f, 0f, 0f, 0.6f));
        UiKit.Place(spine.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, PageSize.y));
        spine.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        // Dönen sayfa: sırtta duran, x ölçeği 1 → -1 giden kap; ön yüz ve (aynalı) arka yüz
        flip = UiKit.CreateRect("Donen_Sayfa", book);
        flip.anchorMin = flip.anchorMax = new Vector2(0.5f, 0.5f);
        flip.sizeDelta = PageSize;
        flipFront = BuildPage(flip, "On", true);
        flipBack = BuildPage(flip, "Arka", false);
        // Kap ileri çevirmede sırtın sağında, geride solunda durur; yüzler kabı doldurur
        UiKit.Stretch(flipFront.root);
        UiKit.Stretch(flipBack.root);
        flipFront.root.pivot = flipBack.root.pivot = new Vector2(0.5f, 0.5f); // arka yüz yerinde aynalansın
        flipBack.root.localScale = new Vector3(-1f, 1f, 1f);
        flipShade = UiKit.CreateImage("Golgelenme", flip, Color.clear);
        UiKit.Stretch(flipShade.rectTransform);
        flip.gameObject.SetActive(false);

        // Denetimler
        RectTransform root = (RectTransform)canvasGo.transform;
        previousButton = UiKit.CreateButton("Onceki", root, new Vector2(96f, 150f), 24f, () => Turn(-1), UiKit.Chevron).gameObject;
        UiKit.Place((RectTransform)previousButton.transform, new Vector2(0f, 0.5f), new Vector2(40f, 20f), new Vector2(96f, 150f));
        previousButton.transform.Find("Icon").localRotation = Quaternion.Euler(0f, 0f, 180f);
        nextButton = UiKit.CreateButton("Sonraki", root, new Vector2(96f, 150f), 24f, () => Turn(1), UiKit.Chevron).gameObject;
        UiKit.Place((RectTransform)nextButton.transform, new Vector2(1f, 0.5f), new Vector2(-40f, 20f), new Vector2(96f, 150f));

        Button close = UiKit.CreateButton("Kapat", root, new Vector2(96f, 96f), 48f, Close, UiKit.Close);
        UiKit.Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(-40f, -36f), new Vector2(96f, 96f));

        spreadText = UiKit.CreateText("Sayfa", root, "", 30f, UiKit.TextDim);
        UiKit.Place(spreadText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(300f, 50f));

        BuildZoom(root);
    }

    private PageView BuildPage(RectTransform parent, string pageName, bool rightSide)
    {
        var view = new PageView();
        Image paper = UiKit.CreateImage(pageName, parent, PageColor);
        view.root = paper.rectTransform;
        view.root.anchorMin = view.root.anchorMax = new Vector2(0.5f, 0.5f);
        view.root.pivot = new Vector2(rightSide ? 0f : 1f, 0.5f);
        view.root.anchoredPosition = Vector2.zero;
        view.root.sizeDelta = PageSize;

        // Sırta doğru koyulaşan kıvrım gölgesi
        Image gutter = UiKit.CreateImage("Sirt_Golgesi", view.root, new Color(0f, 0f, 0f, 0.5f), UiKit.GradientH);
        view.gutter = gutter.rectTransform;
        view.gutter.sizeDelta = new Vector2(110f, 0f);

        // Fotoğraf baskısı: beyaz kenar + fotoğraf + dört köşelik; tıklanınca büyür
        Image print = UiKit.CreateImage("Baski", view.root, PrintBorder, null, true);
        view.print = print.rectTransform;
        view.print.anchorMin = view.print.anchorMax = view.print.pivot = new Vector2(0.5f, 0.5f);
        Image printShadow = UiKit.CreateImage("Golge", view.print, new Color(0f, 0f, 0f, 0.5f));
        UiKit.Stretch(printShadow.rectTransform, -6f);
        printShadow.rectTransform.anchoredPosition = new Vector2(5f, -7f);
        printShadow.transform.SetAsFirstSibling();
        // gölge baskının child'ı ama arkada görünmeli: baskının rengi ayrı bir child'a taşınır
        print.color = Color.clear;
        Image face = UiKit.CreateImage("Kenar", view.print, PrintBorder);
        UiKit.Stretch(face.rectTransform);

        var photoGo = new GameObject("Foto", typeof(RectTransform), typeof(RawImage));
        photoGo.layer = canvasGo.layer;
        photoGo.transform.SetParent(view.print, false);
        view.photo = photoGo.GetComponent<RawImage>();
        view.photo.raycastTarget = false;
        UiKit.Stretch(view.photo.rectTransform, 18f);

        for (int i = 0; i < 4; i++)
        {
            Image corner = UiKit.CreateImage("Koselik_" + i, view.print, CornerColor, CornerSprite);
            var a = new Vector2(i % 2, i / 2);
            corner.rectTransform.anchorMin = corner.rectTransform.anchorMax = a;
            corner.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            corner.rectTransform.sizeDelta = new Vector2(62f, 62f);
            corner.rectTransform.anchoredPosition = new Vector2(a.x > 0.5f ? -10f : 10f, a.y > 0.5f ? -10f : 10f);
            // sprite'ın dolu üçgeni sol alt köşede; her köşe kendi yönüne döndürülür
            float angle = i == 0 ? 0f : i == 1 ? 90f : i == 3 ? 180f : 270f;
            corner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        var button = print.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => Zoom(view));

        view.caption = UiKit.CreateText("Not", view.root, "", 34f, Chalk, TextAlignmentOptions.Center, FontStyles.Italic);
        UiKit.Place(view.caption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(PageSize.x - 120f, 60f));
        view.caption.rectTransform.pivot = new Vector2(0.5f, 0f);
        view.caption.enableAutoSizing = true;
        view.caption.fontSizeMin = 20f;
        view.caption.fontSizeMax = 34f;

        view.titleText = UiKit.CreateText("Baslik", view.root, "", 64f, Chalk, TextAlignmentOptions.Center, FontStyles.Italic);
        UiKit.Place(view.titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(PageSize.x - 100f, 200f));
        view.titleText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        view.titleText.textWrappingMode = TextWrappingModes.Normal;

        // İç kapağın süsü: ince çerçeve
        view.ornament = UiKit.CreateRect("Sus", view.root).gameObject;
        RectTransform orn = (RectTransform)view.ornament.transform;
        UiKit.Stretch(orn, 60f);
        Image ring = UiKit.CreateImage("Cerceve", orn, new Color(Chalk.r, Chalk.g, Chalk.b, 0.35f), UiKit.Ring);
        UiKit.SetRadius(ring, 10f);
        UiKit.Stretch(ring.rectTransform);

        view.pageNo = UiKit.CreateText("No", view.root, "", 22f, new Color(Chalk.r, Chalk.g, Chalk.b, 0.45f));
        view.pageNo.rectTransform.sizeDelta = new Vector2(60f, 30f);
        SetSide(view, rightSide);
        return view;
    }

    private void BuildZoom(RectTransform root)
    {
        Image dim = UiKit.CreateImage("Buyutme", root, new Color(0f, 0f, 0f, 0.85f), null, true);
        UiKit.Stretch(dim.rectTransform);
        zoomRoot = dim.gameObject;
        var button = zoomRoot.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => zoomRoot.SetActive(false));

        Image frame = UiKit.CreateImage("Baski", dim.rectTransform, PrintBorder);
        UiKit.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 25f), new Vector2(924f, 924f));
        frame.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        var photoGo = new GameObject("Foto", typeof(RectTransform), typeof(RawImage));
        photoGo.layer = canvasGo.layer;
        photoGo.transform.SetParent(frame.transform, false);
        zoomPhoto = photoGo.GetComponent<RawImage>();
        zoomPhoto.raycastTarget = false;
        UiKit.Stretch(zoomPhoto.rectTransform, 22f);

        zoomCaption = UiKit.CreateText("Not", dim.rectTransform, "", 34f, Chalk, TextAlignmentOptions.Center, FontStyles.Italic);
        UiKit.Place(zoomCaption.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1400f, 50f));
        zoomRoot.SetActive(false);
    }

    /// <summary>Sol alt köşesi dolu dik üçgen (fotoğraf köşeliği).</summary>
    private static Sprite CornerSprite
    {
        get
        {
            if (cornerSprite != null) return cornerSprite;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "AlbumKoselik", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = (n - 1f) - (x + y); // köşegene uzaklık
                    byte a = (byte)(Mathf.Clamp01(d * 0.7f + 0.5f) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            cornerSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            cornerSprite.name = "AlbumKoselik";
            return cornerSprite;
        }
    }
}
