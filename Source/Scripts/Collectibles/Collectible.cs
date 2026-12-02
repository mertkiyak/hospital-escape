using System.Collections;
using UnityEngine;

/// <summary>
/// Gizli koleksiyon oyuncağı (<see cref="Collectibles"/>). Tıklanınca envantere girmez: hafifçe zıplayıp dönerek küçülür,
/// ekranın üstündeki yıldız rozetine (<see cref="CollectibleToast"/>) bir yıldız uçar ve nesne pasif olur.
/// Daha önce (başka bir oyunda bile) toplandıysa sahne açılırken kendini gizler. Collider yoksa Awake'te
/// tıklamayı engellemeyen bir trigger BoxCollider eklenir.
/// </summary>
[DisallowMultipleComponent]
public class Collectible : Interactable
{
    [Header("Koleksiyon")]
    [Tooltip("Collectibles.All içindeki kimlik (ordek, top, tren, domuz, kup).")]
    public string collectibleId;

    [Tooltip("Toplanma animasyonunun süresi (sn).")]
    [Range(0.2f, 2f)] public float collectDuration = 0.6f;

    [Tooltip("Animasyonda yukarı zıplama yüksekliği (m).")]
    [Range(0f, 0.5f)] public float hopHeight = 0.12f;

    [Tooltip("Toplanınca çalınacak ses (boş olabilir).")]
    public AudioClip collectSound;

    private bool collecting;

    public override bool CanInteract => !collecting && base.CanInteract;

    private void Awake()
    {
        if (Collectibles.IsCollected(collectibleId))
        {
            gameObject.SetActive(false);
            return;
        }
        if (GetComponentInChildren<Collider>() == null) AddTriggerBox();
    }

    public override void Interact()
    {
        if (collecting) return;
        if (Collectibles.IndexOf(collectibleId) < 0)
        {
            Debug.LogWarning($"Collectible '{name}': '{collectibleId}' Collectibles.All içinde yok.", this);
            return;
        }
        StartCoroutine(CollectRoutine());
    }

    private IEnumerator CollectRoutine()
    {
        collecting = true;

        Camera cam = CameraRig.Instance != null ? CameraRig.Instance.GetComponent<Camera>() : null;
        if (cam == null) cam = Camera.main;
        Vector3 center = WorldCenter();
        Vector2 screen = cam != null ? (Vector2)cam.WorldToScreenPoint(center) : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        bool first = Collectibles.Collect(collectibleId);
        CollectibleToast.Show(collectibleId, screen, first);
        Sfx.Play(collectSound, SoundIds.Collect, center);
        Sfx.Play(SoundIds.ToyPrefix + collectibleId, center); // oyuncağın kendi sesi (bankada "oyuncak_<id>" varsa)

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Vector3 startScale = transform.localScale;
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / collectDuration);
            float hop = Mathf.Sin(Mathf.Min(1f, t * 1.4f) * Mathf.PI) * hopHeight;
            transform.position = startPos + Vector3.up * hop;
            transform.rotation = Quaternion.AngleAxis(t * t * 540f, Vector3.up) * startRot;
            float pop = t < 0.25f ? Mathf.Lerp(1f, 1.18f, t / 0.25f) : Mathf.Lerp(1.18f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.75f));
            transform.localScale = startScale * pop;
            yield return null;
        }
        gameObject.SetActive(false);
    }

    private Vector3 WorldCenter()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return transform.position;
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b.center;
    }

    private void AddTriggerBox()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        var box = gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        if (renderers.Length == 0) return;

        // Renderer sınırlarını nesnenin yerel çerçevesine taşı
        Bounds local = default;
        bool any = false;
        foreach (Renderer r in renderers)
        {
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = transform.InverseTransformPoint(corner);
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                else local.Encapsulate(p);
            }
        }
        box.center = local.center;
        box.size = local.size;
    }
}
