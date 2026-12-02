using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Isıtma dolabı (Scene06, medical_equipment_003_Acilir). Envanterden <see cref="inputItemId"/> (tezgahta hazırlanan
/// karışım) dolaba bırakılınca: kamera <see cref="focusView"/>'e gider, kapak kapalıysa açılır, karışımın kopyası
/// dolabın önünde belirip rafa (<see cref="shelfPoint"/>) yerleşir, kapak kapanıp kilitlenir, içerisi turuncu ışıkla
/// <see cref="cookDuration"/> saniye ısınır (karışımın rengi <see cref="productColor"/>'a döner), ışık söner, kapak
/// açılır ve kopyanın yerinde alınabilir <see cref="product"/> (Pickup, başta pasif) durur. Karışım envanterden silinir.
/// Durum <see cref="PuzzleMemory"/>'de: dönüşte ürün raftadır (alındıysa Pickup kendini yok eder).
/// Kurulum: dolabın köküne eklenir; kökte ya da child'larında collider olmalı (bırakma hedefi).
/// </summary>
[DisallowMultipleComponent]
public class HeatingCabinet : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    [Header("Girdi / Çıktı")]
    [Tooltip("Dolaba konabilen eşya (Pickup.itemId).")]
    public string inputItemId = "serum_karisim";

    [Tooltip("Pişince rafta beliren eşya (Pickup, başta pasif, shelfPoint'te).")]
    public GameObject product;

    [Header("Parçalar")]
    public OpenableDoor door;

    [Tooltip("Karışımın oturacağı yer (rafın üstü). Kopya dolabın önünden (kökün +Z'si) buraya kayar.")]
    public Transform shelfPoint;

    [Tooltip("Isınırken yanan ışık (başta kapalı).")]
    public Light heatLight;

    [Tooltip("Isınırken kızaran rezistanslar (emisyonlu malzeme; MaterialPropertyBlock ile boyanır).")]
    public Renderer[] heaters;

    [Tooltip("Isınırken yanan iç lamba camı.")]
    public Renderer ovenLamp;

    [Tooltip("Dolaba bırakılınca kamera bu görünüşe gider.")]
    public CameraView focusView;

    [Header("Isıtma")]
    public float cookDuration = 4f;
    public Color productColor = new Color(0.75f, 0.25f, 1f);
    public Color heatColor = new Color(1f, 0.45f, 0.12f);
    public Color heaterGlow = new Color(1f, 0.3f, 0.05f);
    public float heaterIntensity = 2.5f;
    public Color lampGlow = new Color(1f, 0.8f, 0.5f);

    [Header("Ses (Opsiyonel)")]
    public AudioClip startSound;
    public AudioClip humSound;
    public AudioClip doneSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onCooked;
    public UnityEvent onRestored;

    public bool IsBusy { get; private set; }
    public bool IsCooked { get; private set; }

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_SurfaceColor");
    private static readonly int RimId = Shader.PropertyToID("_RimColor");

    private string memoryKey;
    private float heatIntensity;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        block = new MaterialPropertyBlock();
        if (heatLight != null)
        {
            heatIntensity = heatLight.intensity;
            heatLight.enabled = false;
        }
        SetHeat(0f, false);
        if (product != null) product.SetActive(false);

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0 && state[0] == 1)
        {
            IsCooked = true;
            if (product != null) product.SetActive(true); // alındıysa Pickup.Start kendini yok eder
        }
    }

    private void Start()
    {
        if (IsCooked) onRestored?.Invoke();
    }

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsBusy && !IsCooked && item != null && item.Source != null && item.Id == inputItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        Transform copy = MakeCopy(item.Source.VisualRoot);
        Inventory.Instance.Remove(item);
        IsBusy = true;
        IsCooked = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        StartCoroutine(CookRoutine(copy));
    }

    private IEnumerator CookRoutine(Transform copy)
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            for (float t = 0f; t < 5f && rig.Current != focusView; t += Time.deltaTime)
            {
                rig.GoTo(focusView);
                if (rig.Current != focusView) yield return null;
            }
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        if (door != null)
        {
            door.SetLocked(false);
            if (!door.IsOpen) door.Open();
            for (float t = 0f; t < 2f && !door.IsFullyOpen; t += Time.deltaTime) yield return null;
        }

        // Dolabın önünde belirir, rafa kayar
        Vector3 shelf = shelfPoint != null ? shelfPoint.position : transform.position;
        Vector3 outward = transform.forward;
        Vector3 front = shelf + outward * 0.45f + Vector3.up * 0.08f;
        Vector3 scale = copy.localScale;
        copy.position = front;
        copy.rotation = shelfPoint != null ? shelfPoint.rotation : transform.rotation;
        copy.localScale = Vector3.zero;
        copy.gameObject.SetActive(true);
        yield return Tween(0.3f, t => copy.localScale = scale * Smooth(t));
        yield return Tween(0.6f, t =>
        {
            float e = Smooth(t);
            copy.position = Vector3.Lerp(front, shelf, e) + Vector3.up * (0.05f * Mathf.Sin(e * Mathf.PI));
        });
        copy.position = shelf;

        // Kapak kapanır, kilitlenir, ısınır
        if (door != null)
        {
            yield return new WaitForSeconds(0.15f);
            door.Close();
            for (float t = 0f; t < 2f && door.IsOpen; t += Time.deltaTime) yield return null;
            door.SetLocked(true);
        }
        Play(startSound);
        Play(humSound, SoundIds.HeaterRun);
        Renderer liquid = FindLiquid(copy);
        Color start = Color.white;
        if (liquid != null)
        {
            liquid.GetPropertyBlock(block);
            Color c = block.GetColor(ColorId);
            start = c.a > 0f ? c : liquid.sharedMaterial.GetColor(ColorId);
        }
        if (heatLight != null)
        {
            heatLight.color = heatColor;
            heatLight.enabled = true;
        }
        yield return Tween(cookDuration, t =>
        {
            float ramp = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((1f - t) * 6f);
            float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(t * 14f, 0.3f);
            if (heatLight != null) heatLight.intensity = heatIntensity * ramp * flicker;
            SetHeat(ramp * flicker, ramp > 0.01f);
            if (liquid != null)
            {
                Color c = Color.Lerp(start, productColor, Smooth(t));
                liquid.GetPropertyBlock(block);
                block.SetColor(ColorId, c);
                block.SetColor(SurfaceId, Color.Lerp(c, Color.white, 0.3f));
                block.SetColor(RimId, Color.Lerp(c, Color.white, 0.5f) + productColor * (0.8f * Mathf.Sin(t * Mathf.PI)));
                liquid.SetPropertyBlock(block);
            }
        });
        if (heatLight != null) heatLight.enabled = false;
        SetHeat(0f, false);
        Play(doneSound, SoundIds.HeaterDone);

        // Ürün kopyanın yerini alır, kapak açılır
        if (product != null)
        {
            product.transform.position = shelf;
            product.SetActive(true);
        }
        Destroy(copy.gameObject);
        yield return new WaitForSeconds(0.3f);
        if (door != null)
        {
            door.SetLocked(false);
            door.Open();
        }
        IsBusy = false;
        onCooked?.Invoke();
    }

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    // Rezistanslar 0..1 kızarır (koyu kırmızıdan turuncuya), lamba ısıtma boyunca yanar
    private void SetHeat(float k, bool lampOn)
    {
        if (heaters != null)
        {
            Color c = Color.Lerp(heaterGlow * 0.4f, heatColor, k) * (heaterIntensity * k);
            foreach (Renderer r in heaters)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, c);
                r.SetPropertyBlock(block);
            }
        }
        if (ovenLamp != null)
        {
            ovenLamp.GetPropertyBlock(block);
            block.SetColor(EmissionId, lampOn ? lampGlow * 1.5f : Color.black);
            ovenLamp.SetPropertyBlock(block);
        }
    }

    // Görsel kopya: script'ler ve collider'lar atılır, sıvının yüzeyini tutan SloshingLiquid kalır
    private Transform MakeCopy(Transform source)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject, transform, false);
        copy.name = "Isitilan_Kopya";
        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
            if (!(mb is SloshingLiquid)) DestroyImmediate(mb);
        foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
        Transform t = copy.transform;
        Vector3 ps = transform.lossyScale;
        t.localScale = new Vector3(worldScale.x / ps.x, worldScale.y / ps.y, worldScale.z / ps.z);
        copy.SetActive(false);
        return t;
    }

    private static Renderer FindLiquid(Transform root)
    {
        foreach (SloshingLiquid s in root.GetComponentsInChildren<SloshingLiquid>(true))
            return s.GetComponent<Renderer>();
        return null;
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
}
