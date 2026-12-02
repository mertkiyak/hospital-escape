using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Anahtarla açılan kilit (ör. çekmece kilidi). Envanterden <see cref="keyItemId"/> eşyası kilide ya da kilitlediği
/// çekmeceye/kapağa bırakılınca anahtar deliğin önünde belirir, içeri girer, göbekle birlikte <see cref="turnAngle"/>
/// kadar döner; kilit açılır, anahtar küçülerek kaybolur (envanterden silinir) ve (istenirse) çekmece/kapak açılır.
/// <see cref="consumeKey"/> kapalıysa anahtar kilitte kalır (çekmeceyle birlikte kayar), Inventory'de takılı eşya
/// olarak durur ve odaya dönünce yine dönmüş halde görünür. Kilit açık durumu
/// <see cref="PuzzleMemory"/>'de. Kilitliyken çekmeceye tıklamak onu hafifçe sarsar.
/// Kurulum: bileşeni kilit modelinin (LowPolyKeyhole) köküne ekle; kök, kilitlediği çekmecenin/kapağın child'ı olsun
/// ki onunla birlikte hareket etsin. Kökün yerel +Z'si dışarı bakar. Kökte tıklamaları engellemeyen bir trigger
/// collider olmalı (bırakma hedefi); çekmeceye/kapağa Awake'te <see cref="ItemDropRelay"/> eklenir.
/// </summary>
[DisallowMultipleComponent]
public class KeyLock : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [Header("Anahtar")]
    [Tooltip("Kilidi açan eşyanın kimliği (Pickup.itemId).")]
    public string keyItemId = "anahtar_cekmece";

    [Tooltip("Anahtarın uç (diş) yönü, kendi yerel ekseninde. LowPolyKey: -X (OBJ'de +X, ama Unity'nin OBJ içe aktarıcısı X'i ters çevirir).")]
    public Vector3 keyTipAxis = Vector3.left;

    [Tooltip("Anahtarın dişlerinin tersi yön, kendi yerel ekseninde (LowPolyKey: +Y). Takılırken yukarı bakar.")]
    public Vector3 keyUpAxis = Vector3.up;

    [Header("Kilit")]
    [Tooltip("Kilitlenen çekmece. Kilit açılınca SetLocked(false) (+ istenirse Open()).")]
    public OpenableDrawer drawer;

    [Tooltip("Kilitlenen kapak/kapı (çekmece yerine ya da onunla birlikte).")]
    public OpenableDoor door;

    [Tooltip("Anahtarla birlikte dönen göbek (LowPolyKeyhole: Silindir). Pivotu dönme ekseninde olmalı.")]
    public Transform plug;

    [Tooltip("Anahtar yolunun merkezi (dönme ekseni ile ön yüzün kesiştiği nokta), kökün yerel uzayında.")]
    public Vector3 keyholeCenter = new Vector3(0f, 0f, 0.0059f);

    [Tooltip("Takılı anahtarın pivotunun anahtar yolunun ön yüzünden ne kadar dışarıda durduğu (metre). " +
             "LowPolyKey'in pivotu sapın başında; 0'da dişlerin tamamı içeride kalır.")]
    public float insertOffset = 0f;

    [Tooltip("Açarken anahtarın döneceği açı (derece); önden bakınca + saat yönü.")]
    public float turnAngle = 90f;

    [Tooltip("Açık: kilit açılınca anahtar kaybolur ve envanterden silinir. Kapalı: anahtar kilitte takılı kalır.")]
    public bool consumeKey = true;

    [Tooltip("Kilit açılınca çekmece/kapak kendiliğinden açılsın mı?")]
    public bool openOnUnlock = true;

    [Tooltip("Anahtar bırakıldığında kamera bu görünüşte değilse önce buraya gider (ör. çekmecelerin yakın planı).")]
    public CameraView focusView;

    [Header("Animasyon")]
    [Tooltip("Anahtarın deliğin önünde belirdiği uzaklık (metre).")]
    public float approachDistance = 0.12f;

    [Tooltip("Belirme süresi (sn).")]
    public float appearDuration = 0.25f;

    [Tooltip("İçeri girme süresi (sn).")]
    public float insertDuration = 0.55f;

    [Tooltip("Çevirme süresi (sn).")]
    public float turnDuration = 0.5f;

    [Tooltip("Anahtarın küçülerek kaybolma süresi (sn); consumeKey açıksa.")]
    public float vanishDuration = 0.35f;

    [Tooltip("Çevirdikten sonra çekmece açılmadan önceki bekleme (sn).")]
    public float openDelay = 0.3f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip insertSound;
    public AudioClip turnSound;
    [Tooltip("Kilitliyken çekmeceye/kapağa tıklanınca.")]
    public AudioClip lockedSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Anahtar dönüp kilit açıldığında.")]
    public UnityEvent onUnlocked;

    [Tooltip("Odaya dönüldüğünde kilit zaten açıksa.")]
    public UnityEvent onRestored;

    public bool IsUnlocked { get; private set; }
    public bool IsBusy { get; private set; }

    private string memoryKey;
    private Transform mountedKey;
    private Quaternion keyRotation;   // takılı anahtarın dönmemiş yerel dönüşü
    private Quaternion plugRotation;  // göbeğin dönmemiş yerel dönüşü
    private Coroutine rattle;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (plug != null) plugRotation = plug.localRotation;
        keyRotation = AlignRotation(keyTipAxis, keyUpAxis, Vector3.back, Vector3.up);

        SetTargetLocked(true);
        if (drawer != null)
        {
            AddRelay(drawer.gameObject);
            drawer.onLockedClick.AddListener(OnLockedClick);
        }
        if (door != null)
        {
            AddRelay(door.gameObject);
            door.onLockedClick.AddListener(OnLockedClick);
        }
    }

    private void Start()
    {
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length == 0 || state[0] != 1) return;

        // Odaya dönüldü: kilit açık, anahtar dönmüş halde yerinde; çekmece kapalı ama kilitsiz
        IsUnlocked = true;
        SetTargetLocked(false);
        InventoryItem placed = Inventory.Instance != null ? Inventory.Instance.PlacedAt(memoryKey) : null;
        if (placed != null && placed.Source != null) MountKey(placed.Source.VisualRoot);
        ApplyTurn(1f);
        onRestored?.Invoke();
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsUnlocked && !IsBusy && item != null && item.Source != null && item.Id == keyItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        if (consumeKey)
        {
            // Görsel kopya alınır, asıl eşya envanterden silinir (Remove kaynağı yok eder)
            MountKey(item.Source.VisualRoot);
            Inventory.Instance.Remove(item);
        }
        else
        {
            if (!Inventory.Instance.Place(item, memoryKey)) return;
            MountKey(item.Source.VisualRoot);
        }

        IsBusy = true;
        IsUnlocked = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        mountedKey.gameObject.SetActive(false);
        StartCoroutine(UnlockSequence());
    }

    // ---------------------------------------------------------------- Ana akış

    private IEnumerator UnlockSequence()
    {
        // Gerekirse önce kilide bakan görünüşe geç
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        if (rattle != null) StopCoroutine(rattle);

        Vector3 engaged = EngagedPosition();
        Vector3 approach = engaged + Vector3.forward * (approachDistance / Mathf.Max(transform.lossyScale.z, 0.0001f));
        Vector3 scale = mountedKey.localScale;

        // Deliğin önünde belirir
        mountedKey.localPosition = approach;
        mountedKey.localRotation = keyRotation;
        mountedKey.localScale = Vector3.zero;
        mountedKey.gameObject.SetActive(true);
        yield return Tween(appearDuration, t => mountedKey.localScale = scale * Smooth(t));

        // İçeri girer: hızlı başlar, deliğe değince yavaşlar, sonunda küçük bir itiş
        Play(insertSound, SoundIds.KeyInsert);
        yield return Tween(insertDuration, t =>
        {
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            mountedKey.localPosition = Vector3.LerpUnclamped(approach, engaged, e);
        });
        Vector3 pushed = engaged + Vector3.back * 0.002f;
        yield return Tween(0.12f, t =>
            mountedKey.localPosition = Vector3.Lerp(engaged, pushed, Mathf.Sin(t * Mathf.PI)));
        mountedKey.localPosition = engaged;

        // Göbekle birlikte döner; sona doğru hafif aşıp yerine oturur (kilit dili çekildi)
        yield return new WaitForSeconds(0.1f);
        Play(turnSound, SoundIds.KeyTurn);
        yield return Tween(turnDuration, t => ApplyTurn(EaseOutBack(t)));
        ApplyTurn(1f);

        // Anahtar görünür kısmının ortasına doğru küçülerek kaybolur
        if (consumeKey)
        {
            yield return new WaitForSeconds(0.15f);
            Vector3 center = VisibleCenter(mountedKey);
            Vector3 startPos = mountedKey.position;
            Vector3 startScale = mountedKey.localScale;
            yield return Tween(vanishDuration, k =>
            {
                float s = 1f - k * k;
                mountedKey.position = center + (startPos - center) * s;
                mountedKey.localScale = startScale * s;
            });
            Destroy(mountedKey.gameObject);
            mountedKey = null;
        }

        SetTargetLocked(false);
        IsBusy = false;
        onUnlocked?.Invoke();

        if (openOnUnlock)
        {
            yield return new WaitForSeconds(openDelay);
            if (drawer != null) drawer.Open();
            if (door != null) door.Open();
        }
    }

    // t = 0: dönmemiş, t = 1: turnAngle kadar dönmüş
    private void ApplyTurn(float t)
    {
        Quaternion spin = Quaternion.AngleAxis(turnAngle * t, Vector3.forward);
        if (plug != null) plug.localRotation = spin * plugRotation;
        if (mountedKey != null)
        {
            Vector3 axisPoint = new Vector3(keyholeCenter.x, keyholeCenter.y, 0f);
            mountedKey.localPosition = axisPoint + spin * (EngagedPosition() - axisPoint);
            mountedKey.localRotation = spin * keyRotation;
        }
    }

    private Vector3 EngagedPosition()
    {
        return keyholeCenter + Vector3.forward * (insertOffset / Mathf.Max(transform.lossyScale.z, 0.0001f));
    }

    // ---------------------------------------------------------------- Kilitliyken tıklama

    private void OnLockedClick()
    {
        if (IsUnlocked) return;
        Play(lockedSound);
        if (drawer != null && !drawer.IsOpen && rattle == null) rattle = StartCoroutine(Rattle(drawer));
    }

    // Kilitli çekmece birkaç milimetre oynayıp kilit diline takılır
    private IEnumerator Rattle(OpenableDrawer d)
    {
        Transform t = d.transform;
        Vector3 rest = t.localPosition;
        Vector3 axis = t.localRotation * d.slideAxis.normalized;
        yield return Tween(0.3f, k =>
        {
            float pulse = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2f)) * (1f - k * 0.5f);
            t.localPosition = rest + axis * (0.006f * pulse);
        });
        t.localPosition = rest;
        rattle = null;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private void SetTargetLocked(bool value)
    {
        if (drawer != null) drawer.SetLocked(value);
        if (door != null) door.SetLocked(value);
    }

    // Anahtarın görseli kilidin child'ında çizilir; asıl nesne envanterde pasif saklanmaya devam eder
    private void MountKey(Transform source)
    {
        if (mountedKey != null) Destroy(mountedKey.gameObject);

        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject, transform, false);
        copy.name = "TakiliAnahtar";
        StripToVisual(copy);

        mountedKey = copy.transform;
        Vector3 parentScale = transform.lossyScale;
        mountedKey.localScale = new Vector3(
            worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
        mountedKey.localPosition = EngagedPosition();
        mountedKey.localRotation = keyRotation;
        copy.SetActive(true);
    }

    private static void StripToVisual(GameObject go)
    {
        // Önce script'ler (RequireComponent bağımlılıkları), sonra collider vb.
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in go.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
    }

    // Anahtarın kilidin önünde kalan (görünen) kısmının ortası; içerideki uç sayılmaz
    private Vector3 VisibleCenter(Transform key)
    {
        Plane face = new Plane(transform.forward, transform.TransformPoint(keyholeCenter));
        bool has = false;
        Bounds b = new Bounds(key.position, Vector3.zero);
        foreach (MeshFilter mf in key.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
                if (!face.GetSide(p)) p = face.ClosestPointOnPlane(p);
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; }
                else b.Encapsulate(p);
            }
        }
        return b.center;
    }

    private void AddRelay(GameObject go)
    {
        ItemDropRelay relay = go.GetComponent<ItemDropRelay>();
        if (relay == null) relay = go.AddComponent<ItemDropRelay>();
        relay.target = this;
    }

    private void Play(AudioClip clip, string fallback = null) => Sfx.Play(clip, fallback, transform.position);

    private static IEnumerator Tween(float duration, System.Action<float> step)
    {
        duration = Mathf.Max(duration, 0.01f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            step(t);
            yield return null;
        }
        step(1f);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.4f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    // a -> A ve b -> B olacak şekilde döndürme (b ve B, a/A'ya dik olmak zorunda değil)
    private static Quaternion AlignRotation(Vector3 a, Vector3 b, Vector3 A, Vector3 B)
    {
        Quaternion local = Quaternion.LookRotation(Vector3.Cross(b, a), a);
        Quaternion world = Quaternion.LookRotation(Vector3.Cross(B, A), A);
        return world * Quaternion.Inverse(local);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 c = transform.TransformPoint(keyholeCenter);
        Gizmos.DrawLine(c, c + transform.forward * approachDistance);
        Gizmos.DrawWireSphere(c, 0.004f);
    }
}
