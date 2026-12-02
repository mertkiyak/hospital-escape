using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vidalarla tutturulmuş kapak (ör. havalandırma kapağı). Envanterden tornavida (<see cref="toolItemId"/>) kapağa veya
/// vidalardan birine bırakılınca tornavida sırayla her vidaya gelir, vidayı çevirerek söker, vida yere düşer. Bütün
/// vidalar çıkınca kapak öne devrilip yere düşer; ardından tornavida, kapak ve vidalar yok olur. Tornavida
/// envanterden silinir. Durum <see cref="PuzzleMemory"/>'de; odaya dönünce kapak ve vidalar yoktur.
/// Kurulum: bileşeni kapağın kök nesnesine ekle, vidaları sökülecekleri sırayla <see cref="screws"/>'a koy.
/// Vidanın yerel +Y'si kafasına (odaya) bakmalı, gövdesi -Y'de olmalı (LowPolyScrew modelinde öyle).
/// Kapakta collider yoksa Awake'te renderer'ının boyunda bir trigger BoxCollider eklenir (trigger, tıklamaları
/// engellemesin diye); vidalara ve <see cref="extraDropTargets"/>'a <see cref="ItemDropRelay"/> eklenir.
/// </summary>
[DisallowMultipleComponent]
public class ScrewedCover : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [Header("Alet")]
    [Tooltip("Vidaları sökmek için gereken eşyanın kimliği (Pickup.itemId).")]
    public string toolItemId = "tornavida";

    [Tooltip("Aletin uç yönü, kendi yerel ekseninde (LowPolyScrewdriver: +Y).")]
    public Vector3 toolTipAxis = Vector3.up;

    [Tooltip("Aletin ucunun düz yüzünün yönü, kendi yerel ekseninde; vida kafasındaki yarığa hizalanır.")]
    public Vector3 toolBladeAxis = Vector3.right;

    [Header("Vidalar")]
    [Tooltip("Sökülme sırasıyla vidalar.")]
    public Transform[] screws = new Transform[0];

    [Tooltip("Vida kafasındaki yarığın yönü, vidanın yerel ekseninde (LowPolyScrew: X).")]
    public Vector3 screwSlotAxis = Vector3.right;

    [Tooltip("Sökerken vidanın kaç tur döneceği.")]
    public float unscrewTurns = 3f;

    [Tooltip("Bir vidanın sökülme süresi (sn).")]
    public float unscrewDuration = 1.2f;

    [Tooltip("Vida gövdesinin boyuna ek olarak ne kadar dışarı çıkacağı (metre).")]
    public float extraPull = 0.01f;

    [Header("Bırakma Hedefi")]
    [Tooltip("Tornavidanın bırakılabileceği başka nesneler (ör. havalandırma çerçevesi). Collider'ı olmayana BoxCollider eklenir.")]
    public GameObject[] extraDropTargets = new GameObject[0];

    [Header("Düşme ve Kaybolma")]
    [Tooltip("Zemin bulunamazsa düşülecek yükseklik (metre).")]
    public float fallbackDrop = 1.5f;

    [Tooltip("Kapak yere düştükten sonra kaybolmadan önce beklenen süre (sn).")]
    public float vanishDelay = 0.6f;

    [Tooltip("Küçülerek kaybolma süresi (sn).")]
    public float vanishDuration = 0.35f;

    [Header("Ses (Opsiyonel)")]
    [Tooltip("Vida dönerken tekrar tekrar çalan tık; boşsa ses bankasındaki 'vida_sok'.")]
    public AudioClip unscrewSound;
    [Tooltip("Söküş sırasında tıkın yinelenme aralığı (sn).")]
    [Min(0.05f)] public float clickInterval = 0.2f;
    public AudioClip screwDropSound;
    public AudioClip coverDropSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Kapak düşüp her şey kaybolduğunda.")]
    public UnityEvent onOpened;

    [Tooltip("Odaya dönüldüğünde kapak zaten açıksa.")]
    public UnityEvent onRestored;

    public bool IsOpen { get; private set; }
    public bool IsBusy { get; private set; }

    private const float Gravity = 9.81f;

    private string memoryKey;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);

        if (GetComponentInChildren<Collider>(true) == null) AddBoundsCollider(gameObject, true);

        foreach (Transform screw in screws)
        {
            if (screw != null) AddRelay(screw.gameObject);
        }
        foreach (GameObject go in extraDropTargets)
        {
            if (go == null) continue;
            if (go.GetComponentInChildren<Collider>(true) == null) AddBoundsCollider(go, true);
            AddRelay(go);
        }
    }

    private void Start()
    {
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length == 0 || state[0] != 1) return;

        IsOpen = true;
        foreach (Transform screw in screws)
        {
            if (screw != null) screw.gameObject.SetActive(false);
        }
        gameObject.SetActive(false);
        onRestored?.Invoke();
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsOpen && !IsBusy && item != null && item.Source != null && item.Id == toolItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        // Görsel kopya alınır, asıl eşya envanterden silinir (kullanıldı)
        Transform tool = MakeVisualCopy(item.Source.VisualRoot);
        Inventory.Instance.Remove(item);

        IsBusy = true;
        IsOpen = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });

        StartCoroutine(OpenSequence(tool));
    }

    // ---------------------------------------------------------------- Ana akış

    // Kapak bu coroutine'in en son adımında pasif olur; o ana kadar bütün animasyonlar kapak üzerinde koşar
    private IEnumerator OpenSequence(Transform tool)
    {
        var fallen = new List<Transform>();
        var falls = new List<Coroutine>();

        Vector3 toolScale = tool.localScale;
        Vector3 tipLocal = TipLocal(tool); // ölçek 0'a çekilmeden önce
        tool.localScale = Vector3.zero;
        bool first = true;

        foreach (Transform screw in screws)
        {
            if (screw == null || !screw.gameObject.activeInHierarchy) continue;

            // Vida tıklanınca sallanmasın, düşerken collider zemini bulan ışını engellemesin
            foreach (Interactable i in screw.GetComponentsInChildren<Interactable>()) i.enabled = false;
            foreach (Collider c in screw.GetComponentsInChildren<Collider>()) c.enabled = false;

            Vector3 axis = screw.up;
            GetLocalExtents(screw, Vector3.up, out float minY, out float maxY);
            float pull = -minY * screw.lossyScale.y + extraPull;
            Vector3 headTop = screw.TransformPoint(new Vector3(0f, maxY, 0f));
            Vector3 slot = screw.TransformDirection(screwSlotAxis).normalized;

            Quaternion toolRot = AlignRotation(toolTipAxis, toolBladeAxis, -axis, slot);
            Vector3 engagedPos = headTop - toolRot * Vector3.Scale(tipLocal, toolScale);
            Vector3 approachPos = engagedPos + axis * 0.08f;

            if (first)
            {
                // Vidanın önünde belirir
                tool.SetPositionAndRotation(approachPos, toolRot);
                tool.gameObject.SetActive(true);
                yield return Tween(0.25f, t => tool.localScale = toolScale * Smooth(t));
                first = false;
            }
            else
            {
                // Bir önceki vidadan bu vidanın önüne geçer
                Vector3 fromPos = tool.position;
                Quaternion fromRot = tool.rotation;
                yield return Tween(0.35f, t =>
                {
                    float e = Smooth(t);
                    tool.SetPositionAndRotation(Vector3.Lerp(fromPos, approachPos, e), Quaternion.Slerp(fromRot, toolRot, e));
                });
            }

            // Vidaya oturur
            yield return Tween(0.2f, t => tool.position = Vector3.Lerp(approachPos, engagedPos, Smooth(t)));

            // Söker: alet ve vida birlikte saat yönünün tersine döner, vida dışarı çıkar
            // Alet dönerken tık tık: vida dönene kadar her clickInterval sn'de bir yinelenir
            Coroutine clicks = StartCoroutine(UnscrewClicks(screw.position));
            Vector3 screwStartPos = screw.position;
            Quaternion screwStartRot = screw.rotation;
            float totalAngle = -360f * unscrewTurns; // +axis kameraya bakar; eksi açı oradan bakınca saat yönünün tersi
            yield return Tween(unscrewDuration, t =>
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                Quaternion spin = Quaternion.AngleAxis(totalAngle * e, axis);
                Vector3 offset = axis * (pull * e);
                screw.SetPositionAndRotation(screwStartPos + offset, spin * screwStartRot);
                tool.SetPositionAndRotation(engagedPos + offset, spin * toolRot);
            });
            StopCoroutine(clicks);

            // Vida düşer, alet biraz geri çekilir
            fallen.Add(screw);
            falls.Add(StartCoroutine(FallScrew(screw, axis)));
            Vector3 heldPos = tool.position;
            yield return Tween(0.2f, t => tool.position = Vector3.Lerp(heldPos, heldPos + axis * 0.04f, Smooth(t)));
        }

        // Alet kaybolur
        Vector3 toolCenter = BoundsCenter(tool);
        yield return Shrink(tool, toolCenter, vanishDuration);
        Destroy(tool.gameObject);

        // Kapak devrilip düşer
        yield return FallCover(screws.Length > 0 && screws[0] != null ? screws[0].up : -transform.forward);
        foreach (Coroutine c in falls) yield return c;

        yield return new WaitForSeconds(vanishDelay);

        // Kapak ve vidalar yok olur
        var shrinking = new List<Coroutine> { StartCoroutine(Shrink(transform, BoundsCenter(transform), vanishDuration)) };
        foreach (Transform s in fallen) shrinking.Add(StartCoroutine(Shrink(s, BoundsCenter(s), vanishDuration)));
        foreach (Coroutine c in shrinking) yield return c;

        foreach (Transform s in fallen) s.gameObject.SetActive(false);
        IsBusy = false;
        onOpened?.Invoke();
        gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- Düşmeler

    // Vida biraz öne savrulur, dönerek düşer ve yere yan yatar
    private IEnumerator FallScrew(Transform screw, Vector3 outward)
    {
        GetLocalExtents(screw, Vector3.right, out float minX, out float maxX);
        float radius = Mathf.Max(-minX, maxX) * screw.lossyScale.x;

        Vector3 start = screw.position;
        float floorY = FloorBelow(start + outward * 0.15f, start.y - fallbackDrop);
        float restY = floorY + radius;
        float height = Mathf.Max(0.01f, start.y - restY);
        float duration = Mathf.Sqrt(2f * height / Gravity);

        Quaternion startRot = screw.rotation;
        Vector3 lieDir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        Quaternion lieRot = Quaternion.FromToRotation(screw.up, lieDir) * startRot;
        Vector3 drift = outward * 0.35f;

        yield return Tween(duration, t =>
        {
            float time = t * duration;
            Vector3 p = start + drift * time;
            p.y = start.y - 0.5f * Gravity * time * time;
            screw.SetPositionAndRotation(p, Quaternion.Slerp(startRot, lieRot, t));
        });

        if (screwDropSound != null) Sfx.Play(screwDropSound, screw.position);

        // Küçük sekme
        Vector3 landed = screw.position;
        yield return Tween(0.18f, t => screw.position = landed + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.015f));
    }

    // Kapak alt ön kenarı üzerinde öne devrilir, devrilmeye devam ederek düşer ve yere yatar
    private IEnumerator FallCover(Vector3 outward)
    {
        outward = Vector3.ProjectOnPlane(outward, Vector3.up).normalized;
        if (outward.sqrMagnitude < 0.5f) outward = -transform.forward;

        Bounds b = WorldBounds(transform);
        float frontExtent = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(outward.x), 0f, Mathf.Abs(outward.z)));
        Vector3 pivot = new Vector3(b.center.x, b.min.y, b.center.z) + outward * frontExtent;
        Vector3 hinge = Vector3.Cross(Vector3.up, outward).normalized; // +açı üst kenarı dışarı devirir

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        Vector3 armToRoot = startPos - pivot;

        void Pose(Vector3 p, float angle)
        {
            Quaternion r = Quaternion.AngleAxis(angle, hinge);
            transform.SetPositionAndRotation(p + r * armToRoot, r * startRot);
        }

        // Vidalar çıkınca üst kenar duvardan ayrılır
        const float tipAngle = 15f;
        yield return Tween(0.3f, t => Pose(pivot, tipAngle * t * t));

        // Serbest düşme; yere değerken yatay olur
        float floorY = FloorBelow(pivot + outward * 0.3f, pivot.y - fallbackDrop);
        float height = Mathf.Max(0.01f, pivot.y - floorY);
        float duration = Mathf.Sqrt(2f * height / Gravity);
        Vector3 drift = outward * 0.4f;

        yield return Tween(duration, t =>
        {
            float time = t * duration;
            Vector3 p = pivot + drift * time;
            p.y = pivot.y - 0.5f * Gravity * time * time;
            Pose(p, Mathf.Lerp(tipAngle, 90f, t));
        });

        Sfx.Play(coverDropSound, SoundIds.CoverDrop, transform.position);

        // Yere çarpınca hafifçe sekip oturur
        Vector3 landedPivot = pivot + drift * duration;
        landedPivot.y = floorY;
        yield return Tween(0.25f, t =>
        {
            float s = Mathf.Sin(t * Mathf.PI);
            Pose(landedPivot + Vector3.up * (s * 0.02f), 90f - s * 6f);
        });
        Pose(landedPivot, 90f);
    }

    private static float FloorBelow(Vector3 from, float fallbackY)
    {
        if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return fallbackY;
    }

    // ---------------------------------------------------------------- Yardımcılar

    // Durdurulana kadar (vida dönmeyi bitirince) her clickInterval'da bir tık
    private IEnumerator UnscrewClicks(Vector3 at)
    {
        while (true)
        {
            Sfx.Play(unscrewSound, SoundIds.Unscrew, at);
            yield return new WaitForSeconds(clickInterval * Random.Range(0.85f, 1.15f));
        }
    }

    private static IEnumerator Shrink(Transform t, Vector3 around, float duration)
    {
        Vector3 startPos = t.position;
        Vector3 startScale = t.localScale;
        yield return Tween(duration, k =>
        {
            float s = 1f - k * k;
            t.position = around + (startPos - around) * s;
            t.localScale = startScale * s;
        });
    }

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

    // a -> A ve b -> B olacak şekilde döndürme (b ve B, a/A'ya dik olmak zorunda değil)
    private static Quaternion AlignRotation(Vector3 a, Vector3 b, Vector3 A, Vector3 B)
    {
        Quaternion local = Quaternion.LookRotation(Vector3.Cross(b, a), a);
        Quaternion world = Quaternion.LookRotation(Vector3.Cross(B, A), A);
        return world * Quaternion.Inverse(local);
    }

    // Aletin ucu (ölçeksiz yerel uzayda), uç ekseni boyunca en uzak nokta
    private Vector3 TipLocal(Transform tool)
    {
        Vector3 axis = toolTipAxis.normalized;
        GetLocalExtents(tool, axis, out _, out float max);
        return axis * max;
    }

    // Nesnenin mesh'lerinin, kendi (ölçeksiz) yerel uzayında verilen eksen boyunca uzanımı
    private static void GetLocalExtents(Transform root, Vector3 axis, out float min, out float max)
    {
        min = float.MaxValue;
        max = float.MinValue;
        Matrix4x4 toRoot = Matrix4x4.TRS(root.position, root.rotation, root.lossyScale).inverse;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float d = Vector3.Dot(m.MultiplyPoint3x4(corner), axis);
                min = Mathf.Min(min, d);
                max = Mathf.Max(max, d);
            }
        }
        if (min > max) min = max = 0f;
    }

    private static Bounds WorldBounds(Transform root)
    {
        bool has = false;
        Bounds b = new Bounds(root.position, Vector3.zero);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static Vector3 BoundsCenter(Transform root) => WorldBounds(root).center;

    // Envanterdeki (pasif) eşyanın sadece görselini taşıyan kopyası; sahnede pasif doğar
    private static Transform MakeVisualCopy(Transform source)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject);
        copy.name = "Tornavida_Animasyon";
        copy.SetActive(false);

        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in copy.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }

        copy.transform.localScale = worldScale;
        return copy.transform;
    }

    private void AddRelay(GameObject go)
    {
        ItemDropRelay relay = go.GetComponent<ItemDropRelay>();
        if (relay == null) relay = go.AddComponent<ItemDropRelay>();
        relay.target = this;
    }

    private static void AddBoundsCollider(GameObject go, bool trigger)
    {
        Bounds world = WorldBounds(go.transform);
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = trigger;
        // Kaba yaklaşım: dünya kutusunun köşelerini yerel uzaya taşı
        Vector3 min = Vector3.one * float.MaxValue, max = Vector3.one * float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = world.center + Vector3.Scale(world.extents, new Vector3(
                (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 l = go.transform.InverseTransformPoint(corner);
            min = Vector3.Min(min, l);
            max = Vector3.Max(max, l);
        }
        box.center = (min + max) * 0.5f;
        box.size = max - min;
    }
}
