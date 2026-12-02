using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Envanterin ekrandaki görünümü; Inventory ile aynı nesnede durur ve arayüzü çalışma anında kurar.
/// Ekranın sağında boydan boya bir şerittir: büyük yuvalar yukarıdan aşağıya dizilir, boş yuvalar soluk görünür.
/// Yuva boyu ekrana göre ayarlanır (<see cref="minSlotSize"/> altına inecekse satır azalır). Sütun dolunca eşyalar
/// ikinci, üçüncü... sütuna (sola doğru) geçer ve yuvaların altında bir ok belirir: ok kapalıyken yalnız ilk sütun
/// görünür (gizli eşya sayısı rozette), oka basınca diğer sütunlar sola doğru açılır, tekrar basınca kapanır.
/// Toplanan eşya odadaki yerinden yuvasına uçar (yuvası kapalı sütundaysa oka). Yuvaya ilk tıklama eşyayı seçer
/// (çerçeve + yanında isim etiketi), seçili yuvaya tekrar tıklama eşyayı yuvadan büyüterek incelemeye açar.
/// Yuva dışında herhangi bir yere tıklama seçimi kaldırır; orası eşyayı kabul eden hedefse eşya önce kullanılır.
/// Yuvadan sürüklenen eşya dünyadaki bir IItemDropTarget'a bırakılabilir; hedef yoksa (ya da şeridin üstüne
/// bırakılırsa) yuvasına döner. Ana menüde, inceleme ve arşiv kartları açıkken gizlenir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Inventory))]
public class InventoryUI : MonoBehaviour
{
    [Header("Yerleşim (1920x1080 referansında)")]
    [Tooltip("Yuvanın en büyük boyu; ekran kısaysa küçülür.")]
    public float maxSlotSize = 144f;

    [Tooltip("Yuva bundan küçük kalacaksa satır sayısı azalır (parmakla basılabilsin).")]
    public float minSlotSize = 112f;

    public float slotSpacing = 12f;
    public float panelPadding = 16f;

    [Tooltip("Bir sütundaki en fazla yuva; ekran yüksekliği yetmezse daha az olur.")]
    [Range(1, 12)]
    public int maxRowsPerColumn = 6;

    [Tooltip("Simgenin yuva kenarından içeride kalan boşluğu.")]
    public float iconInset = 12f;

    [Tooltip("Diğer arayüzlerin üstünde, inceleme ekranının (500) altında kalmalı.")]
    public int sortingOrder = 100;

    [Header("Renkler")]
    public Color panelColor = new Color(0.035f, 0.045f, 0.055f, 1f);
    public Color slotColor = new Color(0.15f, 0.17f, 0.18f, 0.94f);
    public Color emptySlotColor = new Color(0.15f, 0.17f, 0.18f, 0.38f);
    public Color accentColor = new Color(0.4f, 0.9f, 0.82f, 1f);

    [Header("Yazı")]
    [Tooltip("Boşsa TextMeshPro varsayılan fontu kullanılır.")]
    public TMP_FontAsset font;

    public string inspectHint = "İncelemek için tekrar tıkla";

    [Tooltip("Dokunmatik cihazlardaki ipucu.")]
    public string inspectHintTouch = "İncelemek için tekrar dokun";

    [Header("Animasyon")]
    [Range(0.1f, 2f)]
    public float flyDuration = 0.6f;

    [Tooltip("Uçuş yayının yüksekliği.")]
    public float flyArc = 140f;

    [Tooltip("Seçili yuvanın büyüme oranı.")]
    [Range(1f, 1.3f)]
    public float selectedScale = 1.06f;

    public float fadeSpeed = 7f;

    [Header("Sürükleme")]
    [Tooltip("Sürüklenen simgenin, geçerli bir hedefin üstündeyken büyüme oranı.")]
    [Range(1f, 1.6f)]
    public float dragOverTargetScale = 1.25f;

    [Tooltip("Hedefe bırakılmayan eşyanın yuvasına dönüş süresi (sn).")]
    [Range(0.05f, 1f)]
    public float dragReturnDuration = 0.2f;

    private const float ToggleHeight = 88f;
    private const float LabelGap = 14f;

    /// <summary>Şeridin ekranın sağ kenarından kapladığı genişlik (güvenli alan payı dahil, arayüz birimi).</summary>
    public float StripWidth => panel.sizeDelta.x;

    /// <summary>
    /// Kapalı şeridin ekran genişliğine oranı; CameraRig oyun alanını bunun soluna ortalar. Açılan sütunlar sayılmaz
    /// (oda kaymasın, üstüne açılırlar). Envanter yeniden kurulurken (Yeni Oyun) son değer kalır.
    /// </summary>
    public static float ScreenFraction { get; private set; }

    // Fast Play static'leri sıfırlamaz
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => ScreenFraction = 0f;

    private class Slot
    {
        public InventoryItem item;
        public RectTransform root;  // yerini bu script belirler
        public RectTransform body;  // ölçeklenen görsel
        public CanvasGroup group;   // kapalı sütunda söner
        public Image icon;
        public Image frame;
        public bool arrived = true;
        public bool placed;         // ilk yerleşimde kaymadan yerine konsun
        public int column;
        public float selectBlend;
        public float popT = 1f;
    }

    private Inventory inventory;
    private Canvas canvas;
    private RectTransform canvasRect;
    private CanvasGroup contentGroup;
    private RectTransform flyLayer;
    private RectTransform panel;
    private RectTransform slotArea;
    private RectTransform emptyArea;
    private readonly List<RectTransform> emptySlots = new List<RectTransform>();
    private Vector4 safe;
    private float slotSize;
    private RectTransform label;
    private CanvasGroup labelGroup;
    private TMP_Text nameText;
    private TMP_Text hintText;
    private readonly List<Slot> slots = new List<Slot>();

    private RectTransform toggle;
    private CanvasGroup toggleGroup;
    private RectTransform toggleIcon;
    private CanvasGroup badgeGroup;
    private TMP_Text badgeText;
    private bool expanded;
    private float visibleColumns = 1f;
    private float toggleAngle = 180f;
    private int shownBadgeCount = -1;
    private float togglePopT = 1f;
    private int columns = 1;

    private bool pressOnSlot;
    private Slot dragSlot;
    private RectTransform dragGhost;
    private InteractionController dragController;

    private void Awake()
    {
        inventory = GetComponent<Inventory>();
        BuildUi();
    }

    private void OnEnable()
    {
        inventory.ItemAdded += OnItemAdded;
        inventory.ItemRemoved += OnItemRemoved;
        inventory.ItemRestored += OnItemRestored;
        inventory.ItemIconChanged += OnItemIconChanged;
        inventory.SelectionChanged += OnSelectionChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameSettings.Changed += OnSettingsChanged;
    }

    private void OnDisable()
    {
        inventory.ItemAdded -= OnItemAdded;
        inventory.ItemRemoved -= OnItemRemoved;
        inventory.ItemRestored -= OnItemRestored;
        inventory.ItemIconChanged -= OnItemIconChanged;
        inventory.SelectionChanged -= OnSelectionChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameSettings.Changed -= OnSettingsChanged;
    }

    private void Start()
    {
        EnsureEventSystem();

        // Bu bileşen sonradan eklendiyse mevcut eşyaları animasyonsuz göster
        foreach (InventoryItem item in inventory.Items)
        {
            if (FindSlot(item) == null) AddSlot(item);
        }
        Layout(0f, true);
        OnSelectionChanged(inventory.Selected);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float step = dt * fadeSpeed;

        // Ana menüde, inceleme ve arşiv kartları sırasında gizli
        // (inceleme yuvadan büyüdüğü için envanter arkada soluklaşır)
        bool visible = CameraRig.Instance != null && !InspectionManager.IsInspecting && !ArchiveCardViewer.IsOpen && !PhotoAlbum.IsOpen && !GameFlow.InMainMenu && !EndingScreen.BlocksInput;
        // Arayüze yalnız değer değişince yazılır (UiKit.Set*); aynı değeri her kare yazmak kanvası yeniden kurdurur
        UiKit.SetAlpha(contentGroup, Mathf.MoveTowards(contentGroup.alpha, visible ? 1f : 0f, step));
        UiKit.SetBlocksRaycasts(contentGroup, visible && contentGroup.alpha > 0.5f);

        Layout(dt, false);

        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f);
        foreach (Slot s in slots)
        {
            bool selected = s.item == inventory.Selected;
            s.selectBlend = Mathf.MoveTowards(s.selectBlend, selected ? 1f : 0f, step);
            s.popT = Mathf.Min(1f, s.popT + dt / 0.3f);

            float pop = 1f + 0.12f * Mathf.Sin(s.popT * Mathf.PI);
            UiKit.SetScale(s.body, Vector3.one * (Mathf.Lerp(1f, selectedScale, s.selectBlend) * pop));

            Color frameColor = accentColor;
            frameColor.a *= s.selectBlend * pulse;
            s.frame.color = frameColor;
        }

        // Seçili eşyanın etiketi, yuvasının solunda
        Slot sel = inventory.Selected != null ? FindSlot(inventory.Selected) : null;
        bool showLabel = sel != null && visible && sel.group.alpha > 0.9f && dragSlot == null && !GameUI.IsMenuOpen;
        UiKit.SetAlpha(labelGroup, Mathf.MoveTowards(labelGroup.alpha, showLabel ? 1f : 0f, step));
        if (sel != null)
        {
            Vector2 target = LabelPosition(sel);
            UiKit.SetAnchoredPosition(label, labelGroup.alpha <= 0.01f
                ? target
                : UiKit.Approach(label.anchoredPosition, target, UiKit.Damp(16f, dt)));
        }
    }

    // LateUpdate şart: seçili eşyayı hedefte kullanan InteractionController bırakışı Update'te işler, seçim ondan sonra kalkmalı
    private void LateUpdate()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null || !pointer.press.wasReleasedThisFrame) return;

        bool startedOnSlot = pressOnSlot;
        pressOnSlot = false;
        if (!startedOnSlot) inventory.Select(null);
    }

    // ---------------------------------------------------------------- Yerleşim

    private void Layout(float dt, bool instant)
    {
        safe = UiKit.SafeInsets(canvas);

        // Yuvalar + ok bölgesi güvenli alana sığacak en çok satır (ok yokken de yeri ayrılır ki yuvalar zıplamasın)
        float usable = canvasRect.rect.height - safe.y - safe.w;
        float forSlots = usable - panelPadding * 2f - slotSpacing - ToggleHeight;
        int rows = Mathf.Max(1, maxRowsPerColumn);
        while (rows > 1 && (forSlots - (rows - 1) * slotSpacing) / rows < minSlotSize) rows--;
        float previousSize = slotSize;
        slotSize = Mathf.Clamp((forSlots - (rows - 1) * slotSpacing) / rows, 1f, maxSlotSize);
        bool snap = instant || !Mathf.Approximately(previousSize, slotSize); // ekran değişince kaymadan otursun

        int count = slots.Count;
        columns = Mathf.Max(1, (count + rows - 1) / rows);
        if (columns <= 1) expanded = false;

        float targetColumns = expanded ? columns : 1f;
        visibleColumns = instant ? targetColumns : Mathf.Lerp(visibleColumns, targetColumns, UiKit.Damp(12f, dt));
        if (Mathf.Abs(visibleColumns - targetColumns) < 0.002f) visibleColumns = targetColumns;

        float stepSize = slotSize + slotSpacing;
        UiKit.SetSizeDelta(panel, new Vector2(safe.z + panelPadding * 2f + slotSize + (visibleColumns - 1f) * stepSize, 0f));

        if (canvasRect.rect.width > 0f)
            ScreenFraction = (safe.z + panelPadding * 2f + slotSize) / canvasRect.rect.width;

        // Yuvalar ve ok birlikte dikeyde ortalanır
        float blockHeight = rows * stepSize + ToggleHeight;
        float top = safe.w + (usable - blockHeight) * 0.5f;
        var first = new Vector2(-(safe.z + panelPadding + slotSize * 0.5f), -(top + slotSize * 0.5f));
        var size = new Vector2(slotSize, slotSize);
        float k = snap ? 1f : UiKit.Damp(14f, dt);

        LayoutEmptySlots(rows, Mathf.Max(columns, Mathf.CeilToInt(visibleColumns)), first, stepSize, size);

        for (int i = 0; i < count; i++)
        {
            Slot s = slots[i];
            s.column = i / rows;
            var target = first + new Vector2(-s.column * stepSize, -(i % rows) * stepSize);
            UiKit.SetSizeDelta(s.root, size);
            UiKit.SetAnchoredPosition(s.root, s.placed ? UiKit.Approach(s.root.anchoredPosition, target, k) : target);
            s.placed = true;

            float columnAlpha = s.column == 0 ? 1f : Mathf.Clamp01(visibleColumns - s.column);
            UiKit.SetAlpha(s.group, columnAlpha);
            UiKit.SetBlocksRaycasts(s.group, columnAlpha > 0.95f);
        }

        // Sütun oku: yuvaların altında, yalnız birden fazla sütun varken
        bool showToggle = columns > 1;
        UiKit.SetAlpha(toggleGroup, instant ? (showToggle ? 1f : 0f) : Mathf.MoveTowards(toggleGroup.alpha, showToggle ? 1f : 0f, dt * fadeSpeed));
        UiKit.SetBlocksRaycasts(toggleGroup, showToggle && toggleGroup.alpha > 0.5f);
        UiKit.SetSizeDelta(toggle, new Vector2(slotSize, ToggleHeight));
        UiKit.SetAnchoredPosition(toggle, new Vector2(first.x, -(top + rows * stepSize)));

        // Kapalıyken sola (açılır), açıkken sağa (kapanır) bakar
        float previousAngle = toggleAngle;
        toggleAngle = UiKit.ApproachAngle(toggleAngle, expanded ? 0f : 180f, instant ? 1f : UiKit.Damp(14f, dt));
        togglePopT = Mathf.Min(1f, togglePopT + dt / 0.3f);
        if (toggleAngle != previousAngle || instant) toggleIcon.localRotation = Quaternion.Euler(0f, 0f, toggleAngle);
        UiKit.SetScale(toggle, Vector3.one * (1f + 0.18f * Mathf.Sin(togglePopT * Mathf.PI)));

        int hidden = expanded ? 0 : Mathf.Max(0, count - rows);
        if (hidden > 0 && hidden != shownBadgeCount)
        {
            badgeText.text = "+" + hidden;
            shownBadgeCount = hidden;
        }
        UiKit.SetAlpha(badgeGroup, Mathf.MoveTowards(badgeGroup.alpha, hidden > 0 ? 1f : 0f, instant ? 1f : dt * fadeSpeed));
    }

    private void LayoutEmptySlots(int rows, int shownColumns, Vector2 first, float stepSize, Vector2 size)
    {
        int needed = rows * shownColumns;
        while (emptySlots.Count < needed)
        {
            RectTransform empty = UiKit.CreatePanel("BosYuva", emptyArea, emptySlotColor, 20f).rectTransform;
            empty.anchorMin = empty.anchorMax = new Vector2(1f, 1f);
            emptySlots.Add(empty);
        }
        for (int i = 0; i < emptySlots.Count; i++)
        {
            RectTransform empty = emptySlots[i];
            int column = i / rows;
            bool show = i < needed && (column == 0 || visibleColumns > column + 0.01f);
            if (empty.gameObject.activeSelf != show) empty.gameObject.SetActive(show);
            if (!show) continue;
            UiKit.SetSizeDelta(empty, size);
            UiKit.SetAnchoredPosition(empty, first + new Vector2(-column * stepSize, -(i % rows) * stepSize));
        }
    }

    // Etiket yuvanın solunda; sağ dönme okuyla aynı hizadaysa okun da soluna geçer
    private Vector2 LabelPosition(Slot slot)
    {
        float x = StripWidth + LabelGap;
        float y = slot.root.anchoredPosition.y;

        CameraRig rig = CameraRig.Instance;
        if (rig != null && rig.Current != null && rig.Current.right != null)
        {
            float arrowY = -canvasRect.rect.height * 0.5f + (safe.y - safe.w) * 0.5f;
            if (Mathf.Abs(y - arrowY) < (GameHud.ArrowBandHeight + label.rect.height) * 0.5f)
                x += GameHud.ArrowColumnWidth;
        }
        return new Vector2(-x, y);
    }

    private void OnToggleClicked()
    {
        if (columns <= 1) return;
        expanded = !expanded;

        // Kapanan sütundaki eşya seçili kalmasın
        if (!expanded && inventory.Selected != null)
        {
            Slot sel = FindSlot(inventory.Selected);
            if (sel != null && sel.column > 0) inventory.Select(null);
        }
    }

    // Yuvası kapalı sütunda kalan eşya oka uçar
    private bool IsHidden(Slot s) => s.column > 0 && visibleColumns < s.column + 0.95f;

    private Vector3 TargetPosition(Slot s) => IsHidden(s) ? toggleIcon.position : s.icon.rectTransform.position;

    // ---------------------------------------------------------------- Envanter olayları

    private void OnItemAdded(InventoryItem item, Rect fromScreenRect)
    {
        Slot slot = AddSlot(item);
        Layout(0f, false);
        Sfx.Play(SoundIds.Pickup);
        StartCoroutine(Fly(slot, fromScreenRect));
    }

    // Kayıttan dönen eşya: uçuş ve ses yok, yuvasında belirir
    private void OnItemRestored(InventoryItem item)
    {
        if (FindSlot(item) != null) return;
        AddSlot(item);
        Layout(0f, true);
    }

    private void OnItemIconChanged(InventoryItem item)
    {
        Slot slot = FindSlot(item);
        if (slot == null) return;
        slot.icon.sprite = item.Icon;
        slot.icon.color = item.Icon != null ? Color.white : Color.clear;
        Transform fallback = slot.icon.transform.Find("Name");
        if (fallback != null && item.Icon != null) Destroy(fallback.gameObject);
    }

    private void OnItemRemoved(InventoryItem item)
    {
        Slot slot = FindSlot(item);
        if (slot == null) return;
        slots.Remove(slot);
        Destroy(slot.root.gameObject);
    }

    private void OnSelectionChanged(InventoryItem item)
    {
        // Seçim kalkınca eski yazı sönerken görünmeye devam etsin
        if (item == null) return;
        nameText.text = item.DisplayName;
        RefreshHint();
    }

    private void OnSettingsChanged() => RefreshHint();

    private void RefreshHint()
    {
        // Seçili eşyanın yanında yalnız adı yazar; "incelemek için tekrar tıkla" satırı gösterilmez
        hintText.text = "";
        hintText.gameObject.SetActive(false);
    }

    private void OnSlotClicked(Slot slot)
    {
        if (!slot.arrived || dragSlot != null || InspectionManager.IsInspecting) return;

        if (inventory.Selected == slot.item)
            inventory.Inspect(slot.item, ScreenRect(slot.icon.rectTransform));
        else
        {
            Sfx.Play(SoundIds.SlotSelect);
            inventory.Select(slot.item);
        }
    }

    // ---------------------------------------------------------------- Sürükleme

    private void OnSlotBeginDrag(Slot slot, PointerEventData e)
    {
        if (!slot.arrived || dragSlot != null || slot.item.Icon == null || InspectionManager.IsInspecting) return;

        // Bırakınca yuvanın üstünde kalırsa tıklama sayılmasın
        e.eligibleForClick = false;

        inventory.Select(slot.item);
        dragController = FindAnyObjectByType<InteractionController>();
        dragSlot = slot;

        Image ghost = UiKit.CreateImage("DragGhost", flyLayer, Color.white, slot.item.Icon);
        ghost.type = Image.Type.Simple;
        ghost.preserveAspect = true;
        dragGhost = ghost.rectTransform;
        dragGhost.anchorMin = dragGhost.anchorMax = Vector2.zero;
        dragGhost.sizeDelta = Vector2.one * (slotSize - iconInset * 2f);
        dragGhost.position = e.position;

        SetIconAlpha(slot, 0.3f);
    }

    private void OnSlotDrag(Slot slot, PointerEventData e)
    {
        if (dragSlot != slot) return;

        dragGhost.position = e.position;
        bool overTarget = FindDropTarget(slot, e.position) != null;
        dragGhost.localScale = Vector3.one * (overTarget ? dragOverTargetScale : 1f);
    }

    private void OnSlotEndDrag(Slot slot, PointerEventData e)
    {
        if (dragSlot != slot) return;

        RectTransform ghost = dragGhost;
        IItemDropTarget target = FindDropTarget(slot, e.position);
        dragSlot = null;
        dragGhost = null;

        if (target == null)
        {
            Sfx.Play(SoundIds.DropCancel);
            StartCoroutine(ReturnGhost(slot, ghost));
            return;
        }

        Destroy(ghost.gameObject);
        SetIconAlpha(slot, 1f);
        target.AcceptItem(slot.item);
        inventory.Select(null); // hedefe dokunarak kullanmakla aynı
    }

    private IItemDropTarget FindDropTarget(Slot slot, Vector2 screenPos)
    {
        if (dragController == null) return null;
        // Şeridin üstüne bırakmak vazgeçmektir; arkada kalan nesneye kullanılmasın
        if (RectTransformUtility.RectangleContainsScreenPoint(panel, screenPos, canvas.worldCamera)) return null;
        return dragController.PickDropTarget(screenPos, slot.item);
    }

    // Hedefe bırakılmayan eşya yuvasına süzülür
    private IEnumerator ReturnGhost(Slot slot, RectTransform ghost)
    {
        slot.arrived = false;
        Vector3 start = ghost.position;
        Vector3 startScale = ghost.localScale;

        float t = 0f;
        while (t < 1f && slot.root != null)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / dragReturnDuration);
            float e = t * t * (3f - 2f * t);
            ghost.position = Vector3.Lerp(start, TargetPosition(slot), e);
            ghost.localScale = Vector3.Lerp(startScale, Vector3.one, e);
            yield return null;
        }

        Destroy(ghost.gameObject);
        if (slot.root == null) yield break;

        SetIconAlpha(slot, 1f);
        slot.arrived = true;
    }

    // Eşya odadaki yerinden yuvasına yay çizerek uçar, yuvaya oturunca yuva (ya da sütun oku) hafifçe zıplar
    private IEnumerator Fly(Slot slot, Rect from)
    {
        slot.arrived = false;
        SetIconAlpha(slot, 0f);

        Image flyer = UiKit.CreateImage("Flyer", flyLayer, Color.white, slot.item.Icon);
        flyer.type = Image.Type.Simple;
        flyer.preserveAspect = true;
        flyer.enabled = slot.item.Icon != null;
        RectTransform fr = flyer.rectTransform;
        fr.anchorMin = fr.anchorMax = Vector2.zero;

        float k = canvas.scaleFactor;
        float iconSize = slotSize - iconInset * 2f;
        float startSize = Mathf.Clamp(Mathf.Max(from.width, from.height) / k, iconSize, iconSize * 2.5f);
        Vector3 start = from.center;
        bool toToggle = false;

        float t = 0f;
        while (t < 1f && slot.root != null)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / flyDuration);
            float e = t * t * (3f - 2f * t);

            // Hedef her kare yeniden okunur (yerleşim değişebilir)
            toToggle = IsHidden(slot);
            Vector3 end = TargetPosition(slot);
            Vector3 control = (start + end) * 0.5f + Vector3.up * (flyArc * k);
            fr.position = Vector3.Lerp(Vector3.Lerp(start, control, e), Vector3.Lerp(control, end, e), e);
            fr.sizeDelta = Vector2.one * Mathf.Lerp(startSize, toToggle ? iconSize * 0.5f : iconSize, e);
            flyer.color = new Color(1f, 1f, 1f, toToggle ? Mathf.Lerp(1f, 0.2f, e * e) : 1f);
            yield return null;
        }

        Destroy(flyer.gameObject);
        if (slot.root == null) yield break;

        SetIconAlpha(slot, 1f); // eşya alınırken yalnız alma tıkı çalar, yuvaya varınca ses yok
        if (toToggle) togglePopT = 0f;
        else slot.popT = 0f;
        slot.arrived = true;
    }

    // ---------------------------------------------------------------- Kurulum

    private void BuildUi()
    {
        canvas = UiKit.CreateCanvas("InventoryCanvas", transform, sortingOrder);
        canvasRect = (RectTransform)canvas.transform;

        // Panel, ok ve etiket birlikte söner; uçan simgeler ayrı katmanda ki panel görünmeden de uçabilsinler
        RectTransform content = UiKit.CreateRect("Content", canvas.transform);
        UiKit.Stretch(content);
        contentGroup = content.gameObject.AddComponent<CanvasGroup>();
        contentGroup.alpha = 0f;
        contentGroup.blocksRaycasts = false;

        flyLayer = UiKit.CreateRect("FlyLayer", canvas.transform);
        UiKit.Stretch(flyLayer);

        // Şerit: ekranın sağ kenarına yapışık, boydan boya; sütunlar açılınca sola büyür. Arkasına tıklama geçirmez
        Image panelImage = UiKit.CreateImage("Panel", content, panelColor, null, true);
        panel = panelImage.rectTransform;
        panel.anchorMin = new Vector2(1f, 0f);
        panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(maxSlotSize + panelPadding * 2f, 0f);

        Image edge = UiKit.CreateImage("Kenar", panel, UiKit.Line);
        edge.rectTransform.anchorMin = Vector2.zero;
        edge.rectTransform.anchorMax = new Vector2(0f, 1f);
        edge.rectTransform.pivot = new Vector2(0f, 0.5f);
        edge.rectTransform.sizeDelta = new Vector2(2f, 0f);

        // Açılırken sütunlar şeridin kenarından kırpılarak belirsin
        slotArea = UiKit.CreateRect("Yuvalar", panel);
        UiKit.Stretch(slotArea);
        slotArea.gameObject.AddComponent<RectMask2D>();

        emptyArea = UiKit.CreateRect("BosYuvalar", slotArea);
        UiKit.Stretch(emptyArea);

        BuildToggle(content);
        BuildLabel(content);
    }

    private void BuildToggle(RectTransform content)
    {
        Button button = UiKit.CreateButton("SutunOku", content, new Vector2(maxSlotSize, ToggleHeight), 20f,
            OnToggleClicked, UiKit.Chevron, null, 0f, slotColor);
        toggle = (RectTransform)button.transform;
        toggle.anchorMin = toggle.anchorMax = new Vector2(1f, 1f);
        toggle.pivot = new Vector2(0.5f, 1f);

        toggleIcon = (RectTransform)toggle.GetChild(0);
        toggleIcon.sizeDelta = new Vector2(52f, 52f);
        toggleGroup = button.gameObject.AddComponent<CanvasGroup>();
        toggleGroup.alpha = 0f;
        toggleGroup.blocksRaycasts = false;
        var toggleFx = button.GetComponent<UiButtonFx>();
        toggleFx.graphicColor = accentColor;
        toggleFx.animateScale = false; // zıplamayı Layout yönetir

        // Kapalıyken gizli eşya sayısı
        Image badge = UiKit.CreatePanel("Rozet", toggle, accentColor, 15f);
        UiKit.Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(6f, 8f), new Vector2(54f, 38f));
        UiKit.SetRadius(badge, 19f);
        badgeGroup = badge.gameObject.AddComponent<CanvasGroup>();
        badgeGroup.alpha = 0f;
        badgeGroup.blocksRaycasts = false;
        badgeText = UiKit.CreateText("Sayi", badge.transform, "", 25f, new Color(0.03f, 0.08f, 0.08f, 1f),
            TextAlignmentOptions.Center, FontStyles.Bold, font);
        UiKit.Stretch(badgeText.rectTransform);
    }

    private void BuildLabel(RectTransform content)
    {
        Image labelImage = UiKit.CreatePanel("Label", content, UiKit.WithAlpha(panelColor, 0.9f), 18f);
        label = labelImage.rectTransform;
        label.anchorMin = label.anchorMax = new Vector2(1f, 1f);
        label.pivot = new Vector2(1f, 0.5f);

        var column = label.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(22, 22, 12, 14);
        column.spacing = 2f;
        column.childAlignment = TextAnchor.MiddleRight;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        var fitter = label.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        labelGroup = label.gameObject.AddComponent<CanvasGroup>();
        labelGroup.alpha = 0f;
        labelGroup.blocksRaycasts = false;

        nameText = UiKit.CreateText("Name", label, "", 36f, Color.white, TextAlignmentOptions.Right, FontStyles.Bold, font);
        hintText = UiKit.CreateText("Hint", label, "", 26f, UiKit.WithAlpha(accentColor, 0.85f),
            TextAlignmentOptions.Right, FontStyles.Normal, font);
    }

    private Slot AddSlot(InventoryItem item)
    {
        RectTransform root = UiKit.CreateRect("Slot_" + item.DisplayName, slotArea);
        root.anchorMin = root.anchorMax = new Vector2(1f, 1f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(slotSize, slotSize);
        var group = root.gameObject.AddComponent<CanvasGroup>();

        Image body = UiKit.CreatePanel("Body", root, slotColor, 20f, true);
        UiKit.Stretch(body.rectTransform);

        var button = body.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var fx = body.gameObject.AddComponent<UiButtonFx>();
        fx.background = body;
        fx.normal = slotColor;
        fx.hover = Color.Lerp(slotColor, Color.white, 0.12f);
        fx.pressed = Color.Lerp(slotColor, Color.black, 0.3f);
        fx.animateScale = false; // ölçeği seçim/zıplama yönetir

        Image frame = UiKit.CreateImage("Frame", body.transform, Color.clear, UiKit.Ring);
        UiKit.SetRadius(frame, 22f);
        UiKit.Stretch(frame.rectTransform, -4f);

        Image icon = UiKit.CreateImage("Icon", body.transform, Color.white, item.Icon);
        icon.preserveAspect = true;
        icon.type = Image.Type.Simple;
        UiKit.Stretch(icon.rectTransform, iconInset);

        // Görünür mesh'i olmayan eşya için simge yerine isim
        if (item.Icon == null)
        {
            icon.color = Color.clear;
            TMP_Text fallback = UiKit.CreateText("Name", icon.transform, item.DisplayName, 18f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold, font);
            fallback.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Stretch(fallback.rectTransform);
        }

        var slot = new Slot { item = item, root = root, body = body.rectTransform, group = group, icon = icon, frame = frame };
        button.onClick.AddListener(() => OnSlotClicked(slot));

        var drag = body.gameObject.AddComponent<InventorySlotDrag>();
        drag.pressed = e => { if (e.button == PointerEventData.InputButton.Left) pressOnSlot = true; };
        drag.began = e => OnSlotBeginDrag(slot, e);
        drag.moved = e => OnSlotDrag(slot, e);
        drag.ended = e => OnSlotEndDrag(slot, e);

        slots.Add(slot);
        return slot;
    }

    /// <summary>Eşyanın yuvası (uçuşu bitmediyse ya da kapalı sütundaysa null); öğretici işaretler.</summary>
    public RectTransform SlotRectOf(InventoryItem item)
    {
        Slot s = FindSlot(item);
        return s != null && s.arrived && s.group.alpha > 0.9f ? s.root : null;
    }

    private Slot FindSlot(InventoryItem item)
    {
        foreach (Slot s in slots)
        {
            if (s.item == item) return s;
        }
        return null;
    }

    private static void SetIconAlpha(Slot slot, float alpha)
    {
        if (slot.item.Icon == null) return;
        slot.icon.color = new Color(1f, 1f, 1f, alpha);
    }

    // Overlay canvas'ta dünya köşeleri ekran pikseli
    private static Rect ScreenRect(RectTransform rect)
    {
        var corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    // Sahnede EventSystem yoksa (ör. Scene02/03) yuvalara tıklanabilsin diye o sahneye bir tane ekle
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureEventSystem();

    public static void EnsureEventSystem() => UiKit.EnsureEventSystem();
}

/// <summary>Yuvanın basma ve sürükleme olaylarını InventoryUI'a iletir.</summary>
internal class InventorySlotDrag : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public System.Action<PointerEventData> pressed;
    public System.Action<PointerEventData> began;
    public System.Action<PointerEventData> moved;
    public System.Action<PointerEventData> ended;

    public void OnPointerDown(PointerEventData eventData) => pressed?.Invoke(eventData);
    public void OnBeginDrag(PointerEventData eventData) => began?.Invoke(eventData);
    public void OnDrag(PointerEventData eventData) => moved?.Invoke(eventData);
    public void OnEndDrag(PointerEventData eventData) => ended?.Invoke(eventData);
}
