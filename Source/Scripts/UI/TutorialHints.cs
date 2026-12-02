using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// İlk oyunda Scene01'de başlayan öğretici bildirimleri (GameUI kurar). Oyun alanının üstünde küçük bir ipucu kartı
/// çıkar, anlattığı arayüz parçası (oklar, Geri, envanter yuvası, menü) nabız gibi atan bir halkayla işaretlenir.
/// Her ipucu oyuncu anlatılanı yapınca kendiliğinden kapanır (bazıları bir süre sonra da); oyuncu ipucunu
/// önceden yaptıysa hiç gösterilmez. Sıra: döndürme → yakından bakma → eşya alma → Geri → envanter seçme/inceleme →
/// eşyayı kullanma → menü. Bir kez bitince (ya da "Öğreticiyi geç") PlayerPrefs'e yazılır, bir daha çıkmaz;
/// Ayarlar'daki ipuçları kapalıysa da gösterilmez. Sıfırlamak: <see cref="ResetProgress"/>
/// (editörde Hospital Escape > Oyun > Öğreticiyi Sıfırla). Başladıktan sonra başka odaya geçilirse orada sürer.
/// </summary>
[DisallowMultipleComponent]
public class TutorialHints : MonoBehaviour
{
    private const string DoneKey = "HE.Ogretici.Bitti";
    private const float CardWidth = 820f;
    private const float TopMargin = 28f;

    public static TutorialHints Instance { get; private set; }

    [Tooltip("Sahneye girdikten sonra ilk ipucuna kadar beklenen süre (sn).")]
    public float startDelay = 1.6f;

    [Tooltip("Bir ipucu kapandıktan sonra yenisine kadar beklenen süre (sn).")]
    public float gap = 0.9f;

    [Tooltip("Bir ipucu en az bu kadar ekranda kalır, oyuncu hemen yapsa da (sn).")]
    public float minShowTime = 1.2f;

    private class Hint
    {
        public string id;
        public Func<string> text;
        public Func<bool> ready;            // şimdi gösterilebilir mi
        public Func<bool> done;             // anlatılan yapıldı mı
        public Func<IEnumerable<(RectTransform rect, bool round)>> targets;
        public float timeout;               // > 0: gösterildikten bu kadar sonra tamam sayılır
        public bool finished;
    }

    private readonly List<Hint> hints = new List<Hint>();
    private Hint current;
    private float shownAt;
    private float waitUntil;
    private bool running;

    // Oyuncunun yaptıkları (ipucu gösterilmeden yapıldıysa o ipucu atlanır)
    private CameraView lastView;
    private bool rotated, focused, returned, pickedUp, selected, inspectedItem, usedItem;
    private int lastItemCount;

    private Canvas canvas;
    private RectTransform canvasRect;
    private RectTransform card;
    private CanvasGroup cardGroup;
    private TMP_Text bodyText;
    private float cardShown;
    private readonly List<Image> rings = new List<Image>();

    // Mobil oyun: ipuçları dokunmatik anlatılır, klavye tuşu yazılmaz
    private const string Tap = "dokun";

    /// <summary>Öğreticiyi baştan gösterilecek hale getirir (bir sonraki Scene01 girişinde başlar).</summary>
    public static void ResetProgress()
    {
        PlayerPrefs.DeleteKey(DoneKey);
        PlayerPrefs.Save();
        if (Instance != null) Instance.Restart();
    }

    public static bool Completed => PlayerPrefs.GetInt(DoneKey, 0) == 1;

    private void Awake()
    {
        Instance = this;
        BuildUi();
        DefineHints();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // GameUI ilk sahne yüklendikten sonra kurulur, yani ilk sahnenin sceneLoaded'ını kaçırır
    private void Start()
    {
        if (!Completed && SceneManager.GetActiveScene().name == GameFlow.FirstScene) Restart();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        lastView = null;
        lastItemCount = Inventory.Instance != null ? Inventory.Instance.Items.Count : 0;
        waitUntil = Time.unscaledTime + startDelay;
        if (current != null) HideCurrent(false);
        if (!running && !Completed && scene.name == GameFlow.FirstScene) running = true;
    }

    private void Restart()
    {
        foreach (Hint h in hints) h.finished = false;
        rotated = focused = returned = pickedUp = selected = inspectedItem = usedItem = false;
        lastView = null;
        lastItemCount = Inventory.Instance != null ? Inventory.Instance.Items.Count : 0;
        current = null;
        running = SceneManager.GetActiveScene().name == GameFlow.FirstScene;
        waitUntil = Time.unscaledTime + startDelay;
    }

    // ---------------------------------------------------------------- İpuçları

    private void DefineHints()
    {
        hints.Add(new Hint
        {
            id = "Dondur",
            text = () => "Odanın etrafında dönmek için kenarlardaki <color=#66E6D1>oklara</color> dokun.",
            ready = InRoomView,
            done = () => rotated,
            targets = () => Hud(h => h.LeftArrow, h => h.RightArrow),
            timeout = 30f,
        });
        hints.Add(new Hint
        {
            id = "Yaklas",
            text = () => $"Masalara, dolaplara ve eşyalara {Tap}: kamera yakına gider ya da nesneyi incelersin.",
            ready = () => rotated && InRoomView(),
            done = () => focused,
            timeout = 16f,
        });
        hints.Add(new Hint
        {
            id = "EsyaAl",
            text = () => $"Alınabilen bir eşyaya {Tap}: <color=#66E6D1>envanterine</color> girer. Çekmeceleri ve kapakları açmayı unutma.",
            ready = () => focused && !pickedUp,
            done = () => pickedUp,
            timeout = 14f,
        });
        hints.Add(new Hint
        {
            id = "Geri",
            text = () => "Odaya dönmek için <color=#66E6D1>Geri</color>'ye dokun.",
            ready = InFocusView,
            done = () => returned,
            targets = () => Hud(h => h.BackButton),
        });
        hints.Add(new Hint
        {
            id = "Envanter",
            text = () => $"Aldığın eşyalar sağdaki <color=#66E6D1>envanterde</color>. Bir kez {Tap}: seçilir. Tekrar {Tap}: elinde çevirip incelersin.",
            ready = () => pickedUp && !InspectionManager.IsInspecting,
            done = () => selected && inspectedItem,
            targets = InventoryTargets,
            timeout = 20f,
        });
        hints.Add(new Hint
        {
            id = "Kullan",
            text = () => "Eşyayı kullanmak için yuvasından <color=#66E6D1>sürükleyip</color> odadaki yerine bırak ya da seçip hedefe dokun.",
            ready = () => pickedUp && HasItems(),
            done = () => usedItem,
            targets = InventoryTargets,
            timeout = 16f,
        });
        hints.Add(new Hint
        {
            id = "Menu",
            text = () => "Duraklatma menüsü ve ayarlar sol üstte.",
            ready = () => hints.TrueForAll(o => o.finished || o.id == "Menu"),
            done = () => false,
            targets = () => Hud(h => h.MenuButton),
            timeout = 7f,
        });
    }

    private static bool InRoomView()
    {
        CameraView v = CameraRig.Instance != null ? CameraRig.Instance.Current : null;
        return v != null && v.back == null;
    }

    private static bool InFocusView()
    {
        CameraView v = CameraRig.Instance != null ? CameraRig.Instance.Current : null;
        return v != null && v.back != null;
    }

    private static bool HasItems() => Inventory.Instance != null && Inventory.Instance.Items.Count > 0;

    private static IEnumerable<(RectTransform, bool)> Hud(params Func<GameHud, RectTransform>[] pick)
    {
        GameHud hud = GameHud.Instance;
        if (hud == null) yield break;
        foreach (Func<GameHud, RectTransform> p in pick)
        {
            RectTransform r = p(hud);
            if (r != null) yield return (r, true);
        }
    }

    private static IEnumerable<(RectTransform, bool)> InventoryTargets()
    {
        Inventory inv = Inventory.Instance;
        if (inv == null || inv.Items.Count == 0 || !inv.TryGetComponent(out InventoryUI ui)) yield break;
        RectTransform r = ui.SlotRectOf(inv.Selected ?? inv.Items[inv.Items.Count - 1]);
        if (r != null) yield return (r, false);
    }

    // ---------------------------------------------------------------- Akış

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        CameraRig rig = CameraRig.Instance;
        bool inGame = running && rig != null && rig.isActiveAndEnabled && !GameFlow.InMainMenu;
        bool covered = !inGame || GameFlow.IsLoading || GameUI.IsMenuOpen || EndingScreen.BlocksInput || ArchiveCardViewer.IsOpen || PhotoAlbum.IsOpen ||
                       InspectionManager.IsInspecting || !GameSettings.ShowHints || RoomNameToast.Visible;

        if (inGame) Track(rig);

        if (running && !covered && !rig.IsBlending) Step();

        // Kart: aşağı kayarak belirir
        bool show = current != null && !covered;
        cardShown = Mathf.MoveTowards(cardShown, show ? 1f : 0f, dt * 6f);
        float e = cardShown * cardShown * (3f - 2f * cardShown);
        cardGroup.alpha = e;
        cardGroup.blocksRaycasts = show && cardShown > 0.5f;
        PlaceCard(e);
        UpdateRings(show ? current : null, dt);
    }

    private void Track(CameraRig rig)
    {
        CameraView v = rig.Current;
        if (v != lastView)
        {
            if (lastView != null && v != null)
            {
                bool wasFocus = lastView.back != null, isFocus = v.back != null;
                if (!wasFocus && !isFocus) rotated = true;
                if (isFocus) focused = true;
                if (wasFocus && !isFocus) returned = true;
            }
            lastView = v;
        }

        if (InspectionManager.IsInspecting)
        {
            focused = true;
            if (selected) inspectedItem = true;
        }

        Inventory inv = Inventory.Instance;
        int count = inv != null ? inv.Items.Count : 0;
        if (count > lastItemCount) pickedUp = true;
        else if (count < lastItemCount) usedItem = true;
        lastItemCount = count;
        if (inv != null && inv.Selected != null) selected = true;
    }

    private void Step()
    {
        float now = Time.unscaledTime;

        // Yapılmış ipuçlarını sessizce geç
        foreach (Hint h in hints)
            if (!h.finished && h != current && h.done()) h.finished = true;

        if (current != null)
        {
            bool timedOut = current.timeout > 0f && now - shownAt > current.timeout;
            if ((current.done() || timedOut) && now - shownAt > minShowTime) HideCurrent(true);
            return;
        }

        if (now < waitUntil) return;

        foreach (Hint h in hints)
        {
            if (h.finished || !h.ready()) continue;
            Show(h);
            return;
        }

        if (hints.TrueForAll(h => h.finished)) Finish();
    }

    private void Show(Hint h)
    {
        current = h;
        shownAt = Time.unscaledTime;
        bodyText.text = h.text();
        float height = bodyText.GetPreferredValues(bodyText.text, CardWidth - 150f, 0f).y;
        bodyText.rectTransform.sizeDelta = new Vector2(CardWidth - 150f, height);
        card.sizeDelta = new Vector2(CardWidth, Mathf.Max(132f, height + 84f));
    }

    private void HideCurrent(bool markDone)
    {
        if (current != null && markDone) current.finished = true;
        current = null;
        waitUntil = Time.unscaledTime + gap;
    }

    private void Finish()
    {
        running = false;
        current = null;
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();
    }

    private void SkipAll()
    {
        foreach (Hint h in hints) h.finished = true;
        Finish();
    }

    // ---------------------------------------------------------------- Görünüm

    private void PlaceCard(float e)
    {
        Vector4 safe = UiKit.SafeInsets(canvas);
        float strip = safe.z;
        if (Inventory.Instance != null && Inventory.Instance.TryGetComponent(out InventoryUI ui)) strip = ui.StripWidth;
        float y = -(safe.w + TopMargin + card.sizeDelta.y * 0.5f) + (1f - e) * 40f;
        card.anchoredPosition = new Vector2((safe.x - strip) * 0.5f, y);
    }

    private void UpdateRings(Hint h, float dt)
    {
        int n = 0;
        if (h != null && h.targets != null && cardShown > 0.5f)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            foreach ((RectTransform rect, bool round) in h.targets())
            {
                if (n == rings.Count) rings.Add(CreateRing());
                Image ring = rings[n++];
                if (!PlaceOver(ring.rectTransform, rect, round)) { n--; continue; }
                ring.gameObject.SetActive(true);
                ring.color = UiKit.WithAlpha(UiKit.Accent, Mathf.Lerp(0.45f, 1f, pulse) * cardGroup.alpha);
                ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.1f, pulse);
            }
        }
        for (int i = n; i < rings.Count; i++) rings[i].gameObject.SetActive(false);
    }

    // Başka kanvastaki alanın üstüne halkayı oturtur (hepsi ekran üstü kanvas: dünya koordinatı = ekran pikseli)
    private bool PlaceOver(RectTransform ring, RectTransform target, bool round)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, corners[0], null, out Vector2 a) ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, corners[2], null, out Vector2 b))
            return false;

        Vector2 size = b - a;
        float pad = 14f;
        if (round)
        {
            float d = Mathf.Max(size.x, size.y) + pad * 2f;
            ring.sizeDelta = new Vector2(d, d);
            UiKit.SetRadius(ring.GetComponent<Image>(), d * 0.5f);
        }
        else
        {
            ring.sizeDelta = size + Vector2.one * pad * 2f;
            UiKit.SetRadius(ring.GetComponent<Image>(), 22f);
        }
        ring.anchoredPosition = (a + b) * 0.5f;
        return true;
    }

    private Image CreateRing()
    {
        Image ring = UiKit.CreateImage("Isaret", canvas.transform, UiKit.Accent, UiKit.Ring);
        RectTransform r = ring.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.SetAsFirstSibling(); // kartın altında
        return ring;
    }

    private void BuildUi()
    {
        // İnceleme (500) üstünde, menüler (800) altında; incelemede zaten gizli
        canvas = UiKit.CreateCanvas("OgreticiCanvas", transform, 650);
        canvasRect = (RectTransform)canvas.transform;

        Image bg = UiKit.CreatePanel("IpucuKarti", canvas.transform, UiKit.PanelSolid, 22f);
        card = bg.rectTransform;
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 1f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.sizeDelta = new Vector2(CardWidth, 132f);
        cardGroup = card.gameObject.AddComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;

        // Solda vurgu şeridi
        Image bar = UiKit.CreatePanel("Vurgu", card, UiKit.Accent, 4f);
        RectTransform br = bar.rectTransform;
        br.anchorMin = new Vector2(0f, 0f);
        br.anchorMax = new Vector2(0f, 1f);
        br.pivot = new Vector2(0f, 0.5f);
        br.sizeDelta = new Vector2(8f, -36f);
        br.anchoredPosition = new Vector2(22f, 0f);

        TMP_Text title = UiKit.CreateText("Baslik", card, "İPUCU", 22f, UiKit.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        RectTransform tr = title.rectTransform;
        tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(50f, -18f);
        tr.sizeDelta = new Vector2(200f, 30f);
        title.characterSpacing = 6f;

        bodyText = UiKit.CreateText("Metin", card, "", 30f, UiKit.Text, TextAlignmentOptions.TopLeft);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        RectTransform tb = bodyText.rectTransform;
        tb.anchorMin = tb.anchorMax = tb.pivot = new Vector2(0f, 1f);
        tb.anchoredPosition = new Vector2(50f, -56f);

        // Sağ üstte: ipucunu kapat; altında öğreticiyi tümden geç
        Button close = UiKit.CreateButton("Kapat", card, new Vector2(56f, 56f), 28f,
            () => HideCurrent(true), UiKit.Close, null, 0f, UiKit.Surface);
        var cr = (RectTransform)close.transform;
        cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(1f, 1f);
        cr.anchoredPosition = new Vector2(-16f, -16f);

        Button skip = UiKit.CreateButton("Gec", card, new Vector2(84f, 34f), 17f, SkipAll, null, "Geç", 20f,
            UiKit.WithAlpha(UiKit.Surface, 0f));
        var sr = (RectTransform)skip.transform;
        sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1f, 0f);
        sr.anchoredPosition = new Vector2(-2f, 10f);
        TMP_Text skipLabel = skip.GetComponentInChildren<TMP_Text>();
        if (skipLabel != null) skipLabel.color = UiKit.TextDim;
    }
}
