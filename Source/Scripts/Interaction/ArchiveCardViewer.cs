using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Arşiv çekmecesinde bir harf sekmesine tıklanınca o harfin hasta kartlarını ekranda gösterir. Kartlar yan yana dizilir,
/// oklarla, A/D ve yön tuşlarıyla veya parmağı kaydırarak gezilir; Kapat, ESC, S, aşağı ok, sağ tık veya Android geri tuşu kapatır.
/// Arayüz ilk açılışta kurulur. Veri Tools/generate_archive_files.py'den gelir (Assets/Textures/ArsivDosyalari.json).
/// Açıkken <see cref="IsOpen"/> dünya tıklamalarını ve kamera kısayollarını durdurur.
/// </summary>
[DisallowMultipleComponent]
public class ArchiveCardViewer : MonoBehaviour
{
    [Serializable]
    public class AtlasRect
    {
        public int x, y, w, h;
    }

    [Serializable]
    public class Card
    {
        public string surname, firstName, birthDate, city, profession;
        public int portrait;
    }

    [Serializable]
    public class LetterEntry
    {
        public string letter;
        public AtlasRect tabRect;
        public int tabSlot;
        public Card[] cards;
    }

    [Serializable]
    public class DrawerEntry
    {
        public string label;
        public AtlasRect labelRect;
        public LetterEntry[] letters;
    }

    [Serializable]
    public class ArchiveData
    {
        public int atlasWidth, atlasHeight;
        public int portraitWidth, portraitHeight, portraitColumns, portraitSheetSize;
        public AtlasRect[] palette;
        public DrawerEntry[] drawers;
    }

    private static readonly Color Backdrop = new Color32(0x11, 0x11, 0x11, 0xFF);
    private static readonly Color Border = new Color(0.07f, 0.06f, 0.05f);
    private static readonly Color Paper = new Color(0.76f, 0.71f, 0.56f);
    private static readonly Color Ink = new Color(0.62f, 0.13f, 0.10f);
    private static readonly Color Rule = new Color(0.2f, 0.18f, 0.15f);
    private static readonly Color Caption = new Color(0.27f, 0.25f, 0.21f);
    private static readonly Color ButtonColor = new Color(0.24f, 0.24f, 0.24f, 0.9f);

    private static readonly Vector2 CardSize = new Vector2(860f, 560f);
    private const float CardSpacing = 1000f;
    private const float SwipePixels = 60f;

    [Header("Veri")]
    [Tooltip("Tools/generate_archive_files.py çıktısı: ArsivDosyalari.json")]
    public TextAsset dataFile;

    [Tooltip("Kartlardaki vesikalıkların atlası: ArsivPortreler.png")]
    public Texture2D portraits;

    [Header("Arayüz")]
    [Tooltip("Envanter panelinin (100) üstünde kalmalı.")]
    public int sortingOrder = 200;

    [Range(0.05f, 1f)]
    public float slideDuration = 0.22f;

    private static bool open;
    private static int closedFrame = -1;

    /// <summary>Kartlar açık mı? Kapandığı karede de true kalır ki aynı ESC/sağ tık kamerayı da geri götürmesin.</summary>
    public static bool IsOpen => open || Time.frameCount == closedFrame;

    private class CardView
    {
        public RectTransform root;
        public TMP_Text surname, firstName, birthDate, city, profession, stamp;
        public RawImage portrait;
    }

    private ArchiveData data;
    private GameObject canvasGo;
    private readonly CardView[] views = new CardView[3]; // önceki, şu anki, sonraki
    private TMP_Text pageText;
    private GameObject previousButton, nextButton;

    private LetterEntry current;
    private int index;
    private float offset;
    private bool pointerDown;
    private Vector2 pressPos;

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

    /// <summary>Verilen harfin ilk kartını açar.</summary>
    public void Open(string letter)
    {
        if (open || InspectionManager.IsInspecting) return;
        if (data == null) data = JsonUtility.FromJson<ArchiveData>(dataFile.text);

        current = FindLetter(letter);
        if (current == null || current.cards.Length == 0) return;

        if (canvasGo == null) BuildUi();
        InventoryUI.EnsureEventSystem();
        canvasGo.SetActive(true);
        open = true;
        pointerDown = false;
        index = 0;
        offset = 0f;
        Refresh();
    }

    public void Close()
    {
        open = false;
        closedFrame = Time.frameCount;
        if (canvasGo != null) canvasGo.SetActive(false);
    }

    /// <summary>Önceki (-1) veya sonraki (+1) karta geçer; uçlarda durur.</summary>
    public void Step(int direction)
    {
        int next = index + direction;
        if (current == null || next < 0 || next >= current.cards.Length) return;
        index = next;
        offset = direction * CardSpacing;
        Sfx.Play(SoundIds.Paper);
        Refresh();
    }

    private LetterEntry FindLetter(string letter)
    {
        foreach (DrawerEntry drawer in data.drawers)
        {
            foreach (LetterEntry entry in drawer.letters)
            {
                if (entry.letter == letter) return entry;
            }
        }
        return null;
    }

    private void Update()
    {
        if (!open) return;

        offset = Mathf.MoveTowards(offset, 0f, CardSpacing * Time.unscaledDeltaTime / slideDuration);
        Place();

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Step(-1);
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Step(1);
        }

        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            Close();
            return;
        }

        // Parmakla kaydırma: sola çekmek sonraki kartı getirir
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
            if (Mathf.Abs(dx) > InteractionController.TapSlop(SwipePixels)) Step(dx < 0f ? 1 : -1);
        }
    }

    private void Refresh()
    {
        Fill(views[0], index - 1);
        Fill(views[1], index);
        Fill(views[2], index + 1);
        pageText.text = $"{current.letter}   {index + 1} / {current.cards.Length}";
        previousButton.SetActive(index > 0);
        nextButton.SetActive(index < current.cards.Length - 1);
        Place();
    }

    private void Place()
    {
        for (int i = 0; i < views.Length; i++)
        {
            views[i].root.anchoredPosition = new Vector2((i - 1) * CardSpacing + offset, 0f);
        }
    }

    private void Fill(CardView view, int cardIndex)
    {
        bool exists = cardIndex >= 0 && cardIndex < current.cards.Length;
        view.root.gameObject.SetActive(exists);
        if (!exists) return;

        Card card = current.cards[cardIndex];
        view.surname.text = card.surname;
        view.firstName.text = card.firstName;
        view.birthDate.text = card.birthDate;
        view.city.text = card.city;
        view.profession.text = card.profession;
        view.stamp.text = current.letter;

        view.portrait.texture = portraits;
        float size = data.portraitSheetSize;
        int column = card.portrait % data.portraitColumns;
        int row = card.portrait / data.portraitColumns;
        view.portrait.uvRect = new Rect(column * data.portraitWidth / size, 1f - (row + 1) * data.portraitHeight / size,
            data.portraitWidth / size, data.portraitHeight / size);
    }

    // ---------------------------------------------------------------- Arayüz

    private void BuildUi()
    {
        canvasGo = new GameObject("ArsivKartlari", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = 5; // UI
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Tüm ekranı kaplar; tıklamalar dünyaya geçmez
        Image backdrop = CreateImage("Arkaplan", canvasGo.transform, Backdrop);
        Stretch(backdrop.rectTransform);

        for (int i = 0; i < views.Length; i++) views[i] = BuildCard(canvasGo.transform, i);

        pageText = CreateText("Sayfa", canvasGo.transform, 40f, Color.white, TextAlignmentOptions.Center);
        Anchor(pageText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(500f, 70f));

        previousButton = CreateButton("Onceki", "<", new Vector2(0f, 0.5f), new Vector2(90f, 0f), new Vector2(110f, 150f), () => Step(-1));
        nextButton = CreateButton("Sonraki", ">", new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(110f, 150f), () => Step(1));
        CreateButton("Kapat", "Kapat", new Vector2(0.5f, 0f), new Vector2(0f, 80f), new Vector2(220f, 80f), Close);
    }

    private static CardView BuildCard(Transform parent, int viewIndex)
    {
        Image border = CreateImage("Kart_" + viewIndex, parent, Border);
        RectTransform root = border.rectTransform;
        Anchor(root, new Vector2(0.5f, 0.5f), Vector2.zero, CardSize);
        border.raycastTarget = false;

        Image paper = CreateImage("Kagit", root, Paper);
        Stretch(paper.rectTransform, 8f);
        paper.raycastTarget = false;
        RectTransform page = paper.rectTransform;

        var view = new CardView { root = root };
        view.surname = CreateField(page, 0, "soyadı", 40f);
        view.firstName = CreateField(page, 1, "adı", 40f);
        view.birthDate = CreateField(page, 2, "doğum tarihi", 40f);
        view.city = CreateField(page, 3, "memleket", 40f);
        view.profession = CreateField(page, 4, "meslek", 40f);

        // Eğik duran vesikalık
        Image frame = CreateImage("Vesikalik", page, Border);
        frame.raycastTarget = false;
        Anchor(frame.rectTransform, new Vector2(1f, 1f), new Vector2(-155f, -190f), new Vector2(240f, 310f));
        frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -5f);

        var photo = new GameObject("Foto", typeof(RectTransform), typeof(RawImage));
        photo.layer = 5;
        photo.transform.SetParent(frame.transform, false);
        view.portrait = photo.GetComponent<RawImage>();
        view.portrait.raycastTarget = false;
        Stretch(view.portrait.rectTransform, 7f);

        // Kartın köşesindeki harf damgası
        view.stamp = CreateText("Damga", page, 54f, Ink, TextAlignmentOptions.Center);
        view.stamp.fontStyle = FontStyles.Bold;
        Anchor(view.stamp.rectTransform, new Vector2(1f, 0f), new Vector2(-70f, 50f), new Vector2(90f, 70f));
        return view;
    }

    // Değer, altında çizgi, onun altında küçük başlık
    private static TMP_Text CreateField(RectTransform page, int row, string caption, float size)
    {
        const float left = 36f, width = 500f, rowHeight = 100f, top = 26f;
        float y = -top - row * rowHeight;

        TMP_Text value = CreateText("Deger_" + caption, page, size, Ink, TextAlignmentOptions.BottomLeft);
        value.enableAutoSizing = true;
        value.fontSizeMin = 22f;
        value.fontSizeMax = size;
        PlaceTopLeft(value.rectTransform, new Vector2(left + 10f, y), new Vector2(width - 10f, 58f));

        Image line = CreateImage("Cizgi", page, Rule);
        line.raycastTarget = false;
        PlaceTopLeft(line.rectTransform, new Vector2(left, y - 60f), new Vector2(width, 3f));

        TMP_Text label = CreateText("Baslik_" + caption, page, 22f, Caption, TextAlignmentOptions.TopLeft);
        PlaceTopLeft(label.rectTransform, new Vector2(left + 2f, y - 65f), new Vector2(width, 30f));
        label.text = caption;
        return value;
    }

    private GameObject CreateButton(string objName, string text, Vector2 anchor, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        Image image = CreateImage(objName, canvasGo.transform, ButtonColor);
        Anchor(image.rectTransform, anchor, position, size);
        var button = image.gameObject.AddComponent<Button>();
        button.onClick.AddListener(onClick);

        TMP_Text label = CreateText("Yazi", image.transform, 44f, Color.white, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        label.text = text;
        return image.gameObject;
    }

    private static Image CreateImage(string objName, Transform parent, Color color)
    {
        var go = new GameObject(objName, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text CreateText(string objName, Transform parent, float size, Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
