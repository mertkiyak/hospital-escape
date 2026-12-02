using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyuncunun topladığı eşyalar. Sahneler arası kalıcıdır (DontDestroyOnLoad); sahnede yoksa ilk eşya
/// toplandığında kendini oluşturur. Toplanan eşyanın kendisi burada pasif olarak saklanır, böylece envanterden
/// tekrar incelenebilir. Seçili eşya (Selected), kapı/bulmaca gibi nesnelerin "oyuncu hangi eşyayı kullanıyor?"
/// sorusunun cevabıdır. Görünümü aynı nesnedeki InventoryUI çizer.
/// Elle yerleştirilecekse ilk sahneye koyun; sonraki sahnelerdeki kopyalar kendini siler.
/// </summary>
[DisallowMultipleComponent]
public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; }

    [Header("Simge")]
    [Tooltip("Otomatik çekilen envanter simgelerinin çözünürlüğü (piksel).")]
    [Range(64, 1024)]
    public int iconResolution = 256;

    /// <summary>Eşya eklendiğinde. Rect: eşyanın toplandığı anda ekranda kapladığı alan (piksel).</summary>
    public event Action<InventoryItem, Rect> ItemAdded;

    public event Action<InventoryItem> ItemRemoved;

    /// <summary>Eşya kayıttan geri geldi (uçuşsuz, sessiz yuva).</summary>
    public event Action<InventoryItem> ItemRestored;

    /// <summary>Eşyanın simgesi sonradan çekildi (kayıttan dönen eşyalar ilk odada çekilir).</summary>
    public event Action<InventoryItem> ItemIconChanged;

    /// <summary>Eşya eklendikçe/çıktıkça/takıldıkça artar; kayıt sistemi buna bakar.</summary>
    public static int StateVersion { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => StateVersion = 0;

    /// <summary>Seçim değiştiğinde. Seçim kalktıysa null.</summary>
    public event Action<InventoryItem> SelectionChanged;

    public IReadOnlyList<InventoryItem> Items => items;

    public InventoryItem Selected { get; private set; }

    private readonly List<InventoryItem> items = new List<InventoryItem>();

    // Bir kez toplanan her şey; eşya kullanılıp envanterden çıksa bile odada tekrar belirmesin
    private readonly HashSet<string> collected = new HashSet<string>();

    // Dünyaya takılı eşyalar (yer anahtarı -> eşya), ör. pikaptaki plak. Sahneler arası burada yaşar
    private readonly Dictionary<string, InventoryItem> placed = new Dictionary<string, InventoryItem>();

    private Transform storage;

    /// <summary>Sahnedeki envanter; yoksa oluşturur.</summary>
    public static Inventory GetOrCreate()
    {
        if (Instance != null) return Instance;
        return new GameObject("Inventory").AddComponent<Inventory>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        storage = new GameObject("Stored").transform;
        storage.SetParent(transform, false);

        if (GetComponent<InventoryUI>() == null) gameObject.AddComponent<InventoryUI>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            Instance = null;
            StateVersion++;
        }

        foreach (InventoryItem item in items) DestroyGeneratedIcon(item);
        foreach (InventoryItem item in placed.Values) DestroyGeneratedIcon(item);
    }

    // ---------------------------------------------------------------- Sorgular

    public bool Has(string id) => Get(id) != null;

    public InventoryItem Get(string id)
    {
        foreach (InventoryItem item in items)
        {
            if (item.Id == id) return item;
        }
        return null;
    }

    /// <summary>Bu eşya daha önce toplandı mı (şu an envanterde olmasa bile)?</summary>
    public bool WasCollected(string id) => collected.Contains(id);

    /// <summary>Seçili eşya bu kimlikte mi? (ör. kapı: "oyuncu anahtar kartını seçip bana mı tıkladı?")</summary>
    public bool IsSelected(string id) => Selected != null && Selected.Id == id;

    // ---------------------------------------------------------------- Ekleme / çıkarma

    /// <summary>
    /// Eşyayı odadan kaldırıp envantere alır. fromScreenRect: uçuşun başlayacağı ekran alanı (piksel);
    /// boşsa eşyanın odadaki ekran alanı kullanılır (inceleme sırasında alınan eşya kendi kopyasından uçar).
    /// </summary>
    public InventoryItem Add(Pickup pickup, Rect? fromScreenRect = null)
    {
        if (pickup == null || pickup.IsCollected) return null;

        string id = pickup.ItemId;
        InventoryItem existing = Get(id);
        if (existing != null) return existing;

        // Simge ve uçuş başlangıcı nesne henüz odadayken hesaplanmalı
        InspectionManager manager = InspectionManager.Instance;
        Camera cam = manager != null ? manager.mainCamera : Camera.main;
        Rect screenRect = fromScreenRect ?? ScreenRectOf(pickup.VisualRoot, cam);
        Quaternion viewRotation = manager != null ? manager.GetViewRotation(pickup) : Quaternion.identity;

        Sprite icon = pickup.icon;
        bool generated = false;
        if (icon == null && manager != null)
        {
            Texture2D texture = manager.RenderIcon(pickup, viewRotation, iconResolution);
            if (texture != null)
            {
                icon = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                icon.name = texture.name;
                generated = true;
            }
        }

        string title = string.IsNullOrEmpty(pickup.Title) ? pickup.name : pickup.Title;
        var item = new InventoryItem(id, title, icon, pickup, viewRotation, generated);

        // Odadan kaldır: nesne (ve dışarıdaysa görsel kökü) envanterde pasif saklanır
        Stash(pickup.transform);
        if (!pickup.VisualRoot.IsChildOf(pickup.transform))
        {
            Stash(pickup.VisualRoot);
            item.SeparateVisual = pickup.VisualRoot.gameObject;
        }

        pickup.IsCollected = true;
        items.Add(item);
        collected.Add(id);
        StateVersion++;

        pickup.onPickedUp?.Invoke();
        ItemAdded?.Invoke(item, screenRect);
        return item;
    }

    /// <summary>Eşyayı envanterden tamamen çıkarır (ör. kullanıldı). Odaya geri dönmez.</summary>
    public bool Remove(string id) => Remove(Get(id));

    public bool Remove(InventoryItem item)
    {
        if (item == null || !items.Remove(item)) return false;
        StateVersion++;

        if (Selected == item) Select(null);
        ItemRemoved?.Invoke(item);

        if (item.Source != null) Destroy(item.Source.gameObject);
        if (item.SeparateVisual != null) Destroy(item.SeparateVisual);
        DestroyGeneratedIcon(item);
        return true;
    }

    // ---------------------------------------------------------------- Dünyaya takma

    /// <summary>Bu yere takılı eşya; yoksa null.</summary>
    public InventoryItem PlacedAt(string slotKey) => placed.TryGetValue(slotKey, out InventoryItem item) ? item : null;

    /// <summary>Eşyayı yuvasından alıp bir yere takar (ör. pikaptaki plak). Yok olmaz, TakeBack ile geri alınabilir.</summary>
    public bool Place(InventoryItem item, string slotKey)
    {
        if (item == null || placed.ContainsKey(slotKey) || !items.Remove(item)) return false;

        if (Selected == item) Select(null);
        placed[slotKey] = item;
        StateVersion++;
        ItemRemoved?.Invoke(item);
        return true;
    }

    /// <summary>Takılı eşyayı envantere geri alır; verilen nesnenin ekrandaki yerinden yuvasına uçar.</summary>
    public InventoryItem TakeBack(string slotKey, Transform from)
    {
        if (!placed.TryGetValue(slotKey, out InventoryItem item)) return null;

        InspectionManager manager = InspectionManager.Instance;
        Rect screenRect = ScreenRectOf(from, manager != null ? manager.mainCamera : Camera.main);

        placed.Remove(slotKey);
        items.Add(item);
        StateVersion++;
        RenderMissingIcon(item);
        ItemAdded?.Invoke(item, screenRect);
        return item;
    }

    // ---------------------------------------------------------------- Seçim / inceleme

    /// <summary>Eşyayı seçer; null seçimi kaldırır.</summary>
    public void Select(InventoryItem item)
    {
        if (item != null && !items.Contains(item)) return;
        if (Selected == item) return;

        Selected = item;
        SelectionChanged?.Invoke(item);
    }

    /// <summary>Eşyayı, verilen ekran dikdörtgeninden (ör. yuvası) büyüterek incelemeye açar.</summary>
    public void Inspect(InventoryItem item, Rect fromScreenRect)
    {
        if (item == null || item.Source == null) return;

        InspectionManager manager = InspectionManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning("[Inventory] Sahnede InspectionManager yok, eşya incelenemiyor.", this);
            return;
        }

        // InspectionManager görseli açılış anında kopyalar; saklanan nesne sadece bu çağrı boyunca aktif olur
        // (aynı karede kapandığı için ekrana hiç çizilmez)
        SetStoredActive(item, true);
        manager.Inspect(item.Source, fromScreenRect, item.ViewRotation);
        SetStoredActive(item, false);
    }

    // ---------------------------------------------------------------- Kayıt

    /// <summary>Envanterin durumunu kayda yazar.</summary>
    internal void ExportState(SaveData data)
    {
        foreach (InventoryItem item in items)
            data.items.Add(new SaveData.Item { id = item.Id, view = item.ViewRotation });
        data.collected.AddRange(collected);
        foreach (KeyValuePair<string, InventoryItem> kv in placed)
            data.placed.Add(new SaveData.Placed { slot = kv.Key, id = kv.Value.Id, view = kv.Value.ViewRotation });
    }

    /// <summary>
    /// Kayıttaki envanteri kurar: eşyalar <see cref="ItemCatalog"/>'daki kopyalarından oluşur. Katalogda olmayan
    /// eşya "toplanmadı" sayılır ki kendi odasında yeniden belirsin (oyuncu ilerleyemez hale gelmesin).
    /// Simgeler, sahnede InspectionManager olunca (ilk odada) çekilir.
    /// </summary>
    internal void RestoreState(SaveData data)
    {
        ItemCatalog catalog = ItemCatalog.Load();
        if (catalog == null)
            Debug.LogWarning("[Inventory] Eşya kataloğu yok (Hospital Escape > Kayıt > Eşya Kataloğunu Kur); " +
                             "kayıttaki eşyalar odalarında yeniden belirecek.");

        if (data.collected != null) collected.UnionWith(data.collected);

        if (data.items != null)
        {
            foreach (SaveData.Item saved in data.items)
            {
                if (string.IsNullOrEmpty(saved.id) || Has(saved.id)) continue;
                InventoryItem item = Spawn(catalog, saved.id, saved.view);
                if (item == null) continue;
                items.Add(item);
                ItemRestored?.Invoke(item);
            }
        }

        if (data.placed != null)
        {
            foreach (SaveData.Placed saved in data.placed)
            {
                if (string.IsNullOrEmpty(saved.slot) || placed.ContainsKey(saved.slot)) continue;
                InventoryItem item = Spawn(catalog, saved.id, saved.view);
                if (item != null) placed[saved.slot] = item;
            }
        }

        StateVersion++;
        RenderMissingIcons();
    }

    private InventoryItem Spawn(ItemCatalog catalog, string id, Quaternion view)
    {
        Pickup pickup = catalog != null ? catalog.Spawn(id, storage) : null;
        if (pickup == null)
        {
            Debug.LogWarning($"[Inventory] '{id}' katalogda yok; eşya odasında yeniden belirecek.");
            collected.Remove(id);
            return null;
        }

        pickup.IsCollected = true;
        if (view.x == 0f && view.y == 0f && view.z == 0f && view.w == 0f) view = Quaternion.identity;
        string title = string.IsNullOrEmpty(pickup.Title) ? pickup.name : pickup.Title;
        return new InventoryItem(id, title, pickup.icon, pickup, view, false) { NeedsIcon = pickup.icon == null };
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RenderMissingIcons();

    private void RenderMissingIcons()
    {
        foreach (InventoryItem item in items) RenderMissingIcon(item);
    }

    // Kayıttan dönen eşyanın simgesi: InspectionManager odadayken, eşya bir an açılıp çekilir
    // (aynı karede kapandığı için ekrana çizilmez, Start'ı da çalışmaz)
    private void RenderMissingIcon(InventoryItem item)
    {
        if (!item.NeedsIcon || item.Source == null) return;
        InspectionManager manager = InspectionManager.Instance;
        if (manager == null || !manager.isActiveAndEnabled) return;

        SetStoredActive(item, true);
        Texture2D texture = manager.RenderIcon(item.Source, item.ViewRotation, iconResolution);
        SetStoredActive(item, false);

        item.NeedsIcon = false;
        if (texture == null) return;
        Sprite icon = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        icon.name = texture.name;
        item.SetIcon(icon, true);
        ItemIconChanged?.Invoke(item);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private void Stash(Transform t)
    {
        t.SetParent(storage, true);
        t.gameObject.SetActive(false);
    }

    private static void SetStoredActive(InventoryItem item, bool active)
    {
        item.Source.gameObject.SetActive(active);
        if (item.SeparateVisual != null) item.SeparateVisual.SetActive(active);
    }

    private static void DestroyGeneratedIcon(InventoryItem item)
    {
        if (!item.OwnsIcon || item.Icon == null) return;
        Destroy(item.Icon.texture);
        Destroy(item.Icon);
    }

    // Nesnenin ekranda kapladığı dikdörtgen (piksel); bulunamazsa ekran ortası
    internal static Rect ScreenRectOf(Transform root, Camera cam)
    {
        var fallback = new Rect(Screen.width * 0.5f - 60f, Screen.height * 0.5f - 60f, 120f, 120f);
        if (cam == null) return fallback;

        bool hasBounds = false;
        Bounds b = default;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!hasBounds) { b = r.bounds; hasBounds = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!hasBounds) return fallback;

        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 s = cam.WorldToScreenPoint(corner);
            if (s.z <= 0f) return fallback;
            min = Vector2.Min(min, s);
            max = Vector2.Max(max, s);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}

/// <summary>Envanterdeki bir eşya.</summary>
public class InventoryItem
{
    public string Id { get; }
    public string DisplayName { get; }
    public Sprite Icon { get; private set; }

    /// <summary>Envanterde pasif saklanan asıl nesne.</summary>
    public Pickup Source { get; }

    /// <summary>Simgenin çekildiği ve incelemenin başladığı açı (kameraya göre).</summary>
    public Quaternion ViewRotation { get; }

    internal bool OwnsIcon { get; private set; }

    // Kayıttan döndü, simgesi henüz çekilmedi
    internal bool NeedsIcon { get; set; }

    internal void SetIcon(Sprite icon, bool owns)
    {
        Icon = icon;
        OwnsIcon = owns;
    }

    // Pickup'ın visualRoot'u kendi hiyerarşisinin dışındaysa o da ayrıca saklanır
    internal GameObject SeparateVisual { get; set; }

    internal InventoryItem(string id, string displayName, Sprite icon, Pickup source, Quaternion viewRotation, bool ownsIcon)
    {
        Id = id;
        DisplayName = displayName;
        Icon = icon;
        Source = source;
        ViewRotation = viewRotation;
        OwnsIcon = ownsIcon;
    }
}
