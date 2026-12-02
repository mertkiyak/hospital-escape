using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kameraya bakan (kamera ile oda arasında kalan) HideableWall'ları gizler.
/// İsimlere bakmaz; "en yakın N duvar" yerine duvarın yüz yönünü kullanır, böylece parçalı duvarlar da
/// bütün olarak gizlenir. Her karede çalışır; kamera Cinemachine ile hareket ediyorsa Brain kamerayı
/// güncelledikten hemen sonra çalışır ki geçiş sırasında duvarlar bir kare geriden gelmesin.
/// </summary>
public class WallHider : MonoBehaviour
{
    [Header("Referanslar")]
    [Tooltip("Boş bırakılırsa Camera.main kullanılır.")]
    public Camera targetCamera;

    [Tooltip("Odanın merkezi. Boşsa duvarların ortalaması kullanılır.")]
    public Transform roomCenter;

    [Header("Gizleme Ayarları")]
    [Tooltip("Duvarın yüzü ile kamera yönü arasındaki benzerlik bu değeri geçerse duvar gizlenir. " +
             "0.3: kameraya dönük duvarlar gizlenir, yan duvarlar kalır. Düşürdükçe daha çok duvar gizlenir.")]
    [Range(-0.5f, 0.99f)]
    public float hideThreshold = 0.3f;

    [Tooltip("Gizlenen duvarlar gölge düşürmeye devam etsin (oda aydınlatması dönüşte değişmesin).")]
    public bool keepShadows = true;

    [Tooltip("Gizlenen duvarların ve üzerindekilerin collider'larını kapat; arkadaki nesnelere tıklanabilsin.")]
    public bool disableColliders = true;

    private readonly List<HideableWall> walls = new List<HideableWall>();
    private bool updatedByBrain;

    // Kamera dururken güncellemeyi atlamak için son durum
    private const float RefreshInterval = 0.5f;
    private Vector3 lastToCamera, lastCenter;
    private float nextRefresh;
    private bool forceUpdate = true;

    private void OnEnable()
    {
        RescanWalls();
        SceneManager.sceneLoaded += OnSceneLoaded;
        CinemachineCore.CameraUpdatedEvent.AddListener(OnBrainUpdated);
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        CinemachineCore.CameraUpdatedEvent.RemoveListener(OnBrainUpdated);
        foreach (var w in walls)
        {
            if (w != null) w.SetHidden(false, keepShadows, disableColliders);
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RescanWalls();

    /// <summary>Sahneye çalışma anında duvar eklenirse/çıkarılırsa çağırın.</summary>
    public void RescanWalls()
    {
        walls.Clear();
        walls.AddRange(FindObjectsByType<HideableWall>());
        forceUpdate = true;
    }

    /// <summary>Kamera yerinde dursa da bir sonraki karede duvarları yeniden değerlendir.</summary>
    public void Refresh() => forceUpdate = true;

    private void OnValidate() => forceUpdate = true;

    private Camera TargetCamera =>targetCamera != null ? targetCamera : Camera.main;

    // Brain kamerayı bu kare konumlandırdı; duvarları kameranın son konumuna göre güncelle
    private void OnBrainUpdated(CinemachineBrain brain)
    {
        if (brain.OutputCamera != TargetCamera) return;
        updatedByBrain = true;
        UpdateWalls();
    }

    // Kamera Cinemachine ile sürülmüyorsa (Brain yoksa) yedek olarak her karenin sonunda güncelle
    private void LateUpdate()
    {
        if (!updatedByBrain) UpdateWalls();
    }

    private void UpdateWalls()
    {
        Camera cam = TargetCamera;
        if (cam == null || walls.Count == 0) return;

        // Kameraya doğru yatay yön. Pozisyon yerine bakış yönü kullanılır; ortografik kamerada da doğru çalışır
        Vector3 toCamera = -cam.transform.forward;
        toCamera.y = 0f;
        if (toCamera.sqrMagnitude < 1e-6f) return; // tam tepeden bakıyorsa hiçbir duvar gizlenmez
        toCamera.Normalize();

        Vector3 center = GetRoomCenter();

        // Kamera ve oda yerinde duruyorsa sonuç değişmez; her kare bütün duvarları dolaşma.
        // Duvarlar açılıp kapanırsa diye arada bir (refreshInterval) yine de baştan bakılır.
        if (!forceUpdate && (toCamera - lastToCamera).sqrMagnitude < 1e-8f && (center - lastCenter).sqrMagnitude < 1e-8f &&
            Time.unscaledTime < nextRefresh)
            return;
        forceUpdate = false;
        lastToCamera = toCamera;
        lastCenter = center;
        nextRefresh = Time.unscaledTime + RefreshInterval;

        // Önce her duvarın kendi yönüne göre kararı, sonra alsoHideWhen bağlantıları; sıra fark etmesin diye iki geçiş
        desired.Clear();
        foreach (var w in walls)
        {
            if (w == null || !w.isActiveAndEnabled) continue;
            Vector3 normal = w.GetOutwardNormal(center);
            desired[w] = normal != Vector3.zero && Vector3.Dot(normal, toCamera) > hideThreshold;
        }

        foreach (var w in walls)
        {
            if (w == null || !w.isActiveAndEnabled) continue;
            bool hide = desired[w];
            if (!hide)
            {
                foreach (var other in w.alsoHideWhen)
                {
                    if (other != null && desired.TryGetValue(other, out bool h) && h) { hide = true; break; }
                }
            }
            w.SetHidden(hide, keepShadows, disableColliders);
        }
    }

    private readonly Dictionary<HideableWall, bool> desired = new Dictionary<HideableWall, bool>();

    private Vector3 GetRoomCenter()
    {
        if (roomCenter != null) return roomCenter.position;

        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (var w in walls)
        {
            if (w == null) continue;
            sum += w.WorldCenter;
            count++;
        }
        return count > 0 ? sum / count : transform.position;
    }

#if UNITY_EDITOR
    [ContextMenu("İsminde 'wall' Geçenlere HideableWall Ekle")]
    private void AddHideableWallToNamedWalls()
    {
        int added = 0;
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name.IndexOf("wall", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            // Grup klasörlerini ("Walls" gibi) tek duvar saymamak için sadece mesh'i olan nesneler
            if (t.GetComponent<Renderer>() == null || t.GetComponent<HideableWall>() != null) continue;
            UnityEditor.Undo.AddComponent<HideableWall>(t.gameObject);
            added++;
        }
        Debug.Log($"[WallHider] {added} nesneye HideableWall eklendi.");
    }
#endif
}
