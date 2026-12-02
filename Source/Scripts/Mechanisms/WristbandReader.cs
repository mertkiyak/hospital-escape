using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Kapı yanındaki bileklik okuyucu (LowPolyWristReader). Kapı (<see cref="door"/>) Awake'te kilitlenir; envanterden
/// <see cref="wristbandItemId"/> eşyası okuyucuya ya da kapıya (Awake'te ItemDropRelay eklenir) bırakılınca kamera
/// <see cref="focusView"/>'de değilse önce oraya gider, bilekliğin görsel kopyası okuma alanının önünde belirir,
/// kimlik plakası okuyucuya bakacak şekilde yaklaşır, değer; LED sarı yanıp söner (okuma), yeşile döner, bileklik
/// geri çekilip küçülerek kaybolur (envanterden silinir). Ardından kapının kilidi açılır ve kapı açılır
/// (<see cref="openDoorOnAccept"/>; kapıda DoorSceneSwitch varsa geçiş otomatik olur). Durum <see cref="PuzzleMemory"/>'de:
/// odaya dönünce kapı kilitsiz, LED yeşil, kapıdan serbestçe girilip çıkılır (<see cref="onRestored"/>).
/// Bilekliksiz okuyucuya ya da kilitli kapıya tıklamak LED'i kırmızı yanıp söndürür (ve kamerayı okuyucuya götürür).
/// Kurulum: <c>Hospital Escape &gt; Bulmaca &gt; Seçili Kapıya Bileklik Okuyucu Ekle</c> (WristbandReaderBuilder).
/// <see cref="scanPoint"/>'in orijini okuma alanının ön yüzünün ortası, yerel +Z dışarı bakar.
/// </summary>
[DisallowMultipleComponent]
public class WristbandReader : Interactable, IItemDropTarget, IBusyMechanism
{
    [Header("Bileklik")]
    [Tooltip("Kapıyı açan bilekliğin kimliği (Pickup.itemId).")]
    public string wristbandItemId = "bileklik";

    [Tooltip("Bilekliğin okutulan plakasının yüzü, bilekliğin kendi yerel ekseninde (LowPolyWristband: +Z).")]
    public Vector3 tagAxis = Vector3.forward;

    [Tooltip("Bilekliğin yukarısı, kendi yerel ekseninde (LowPolyWristband: +Y). Okutulurken dünyada yukarı bakar.")]
    public Vector3 tagUp = Vector3.up;

    [Tooltip("Plakanın ön yüzünün ortası, bilekliğin yerel uzayında (LowPolyWristband: 0, 0.01, 0.0355).")]
    public Vector3 tagOffset = new Vector3(0f, 0.01f, 0.0355f);

    [Header("Parçalar")]
    [Tooltip("Okuma noktası: orijin okuma alanının ön yüzünün ortası, yerel +Z dışarı.")]
    public Transform scanPoint;

    [Tooltip("Durum LED'i (bekleme: kırmızı, okuma: sarı, kabul: yeşil).")]
    public Renderer statusLed;

    [Tooltip("Okuyucunun açtığı kapı (kanat). Awake'te kilitlenir.")]
    public OpenableDoor door;

    [Tooltip("Bileklik bunlara bırakılınca da okutulur (ör. kapı). Collider'ları kendilerinde ya da child'larında olmalı.")]
    public GameObject[] extraDropTargets;

    [Tooltip("Okutulurken kamera bu görünüşte değilse önce buraya gider (okuyucunun yakın planı).")]
    public CameraView focusView;

    [Tooltip("Kabulden sonra kapı da açılsın (kapıda DoorSceneSwitch varsa sahne geçişi başlar).")]
    public bool openDoorOnAccept = true;

    [Tooltip("Kapı açılmadan önce kameranın döneceği genel görünüş. Boşsa odak görünüşünün 'Geri'si.")]
    public CameraView returnView;

    [Header("Renkler")]
    [ColorUsage(false, true)] public Color idleColor = new Color(1.6f, 0.05f, 0.03f);
    [ColorUsage(false, true)] public Color busyColor = new Color(2.0f, 1.1f, 0.05f);
    [ColorUsage(false, true)] public Color okColor = new Color(0.1f, 2.2f, 0.25f);

    [Header("Animasyon")]
    [Tooltip("Bilekliğin okuyucunun önünde belirdiği uzaklık (metre).")]
    public float approachDistance = 0.12f;
    [Tooltip("Değdiğinde plaka ile okuma alanı arasındaki boşluk (metre).")]
    public float touchGap = 0.003f;
    public float appearDuration = 0.25f;
    public float approachDuration = 0.55f;
    [Tooltip("Okuma süresi (sn).")]
    public float readDuration = 0.9f;
    public float vanishDuration = 0.35f;
    [Tooltip("Bileklik kaybolduktan sonra kapının açılmasına kadar bekleme (sn).")]
    public float openDelay = 0.4f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip readSound;
    public AudioClip acceptSound;
    public AudioClip deniedSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Bileklik kabul edilip kapının kilidi açıldığında.")]
    public UnityEvent onAccepted;
    [Tooltip("Odaya dönüldüğünde bileklik zaten okutulmuşsa (kapı kilitsiz).")]
    public UnityEvent onRestored;

    public bool IsUnlocked { get; private set; }
    public bool IsBusy { get; private set; }

    public override bool CanInteract => !IsUnlocked && !IsBusy && base.CanInteract;

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private string memoryKey;
    private MaterialPropertyBlock block;
    private Coroutine denied;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        if (scanPoint == null) scanPoint = transform;

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0 && state[0] == 1)
            IsUnlocked = true;

        if (door != null)
        {
            door.SetLocked(!IsUnlocked);
            door.onLockedClick.AddListener(OnDoorLockedClick);
        }

        if (extraDropTargets != null)
            foreach (GameObject go in extraDropTargets)
            {
                if (go == null) continue;
                ItemDropRelay relay = go.GetComponent<ItemDropRelay>();
                if (relay == null) relay = go.AddComponent<ItemDropRelay>();
                relay.target = this;
            }

        SetLed(IsUnlocked ? okColor : idleColor * 0.6f);
    }

    private void Start()
    {
        if (IsUnlocked) onRestored?.Invoke();
    }

    private void OnDestroy()
    {
        if (door != null) door.onLockedClick.RemoveListener(OnDoorLockedClick);
    }

    // ---------------------------------------------------------------- Bilekliksiz tıklama

    public override void Interact() => Deny();

    private void OnDoorLockedClick() => Deny();

    /// <summary>Okuyucu bileklik ister: kamera okuyucuya gider, LED kırmızı yanıp söner.</summary>
    public void Deny()
    {
        if (IsUnlocked || IsBusy) return;
        if (denied != null) StopCoroutine(denied);
        denied = StartCoroutine(DeniedBlink());
    }

    // Ses ve kırmızı LED kamera okuyucuya varınca (odaktayken) çalar, yolda değil
    private IEnumerator DeniedBlink()
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }
        Play(deniedSound, SoundIds.Denied);
        for (int i = 0; i < 3; i++)
        {
            SetLed(idleColor * 1.8f);
            yield return new WaitForSeconds(0.12f);
            SetLed(Color.black);
            yield return new WaitForSeconds(0.1f);
        }
        SetLed(idleColor * 0.6f);
        denied = null;
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsUnlocked && !IsBusy && item != null && item.Source != null && item.Id == wristbandItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        // Görsel kopya alınır, asıl bileklik envanterden silinir (Remove kaynağı yok eder)
        Transform band = MakeVisualCopy(item.Source.VisualRoot);
        Inventory.Instance.Remove(item);

        IsBusy = true;
        IsUnlocked = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        if (denied != null) { StopCoroutine(denied); denied = null; }
        StartCoroutine(ScanSequence(band));
    }

    // ---------------------------------------------------------------- Ana akış

    private IEnumerator ScanSequence(Transform band)
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        // Plaka okuma alanına bakar, bilekliğin yukarısı dünyada yukarı
        Quaternion rot = scanPoint.rotation * AlignRotation(tagAxis.normalized, tagUp.normalized, Vector3.back, Vector3.up);
        Vector3 tag = rot * Vector3.Scale(tagOffset, band.localScale);
        Vector3 fwd = scanPoint.forward;
        Vector3 touch = scanPoint.position + fwd * touchGap - tag;
        Vector3 start = touch + fwd * approachDistance + Vector3.down * 0.02f;
        Vector3 back = touch + fwd * 0.03f;
        Vector3 scale = band.localScale;
        Quaternion startRot = rot * Quaternion.Euler(18f, -12f, 0f);

        // Okuyucunun önünde belirir
        band.SetPositionAndRotation(start, startRot);
        band.localScale = Vector3.zero;
        band.gameObject.SetActive(true);
        yield return Tween(appearDuration, t => band.localScale = scale * Smooth(t));

        // Yaklaşır, plaka düzleşerek okuma alanına değer
        yield return Tween(approachDuration, t =>
        {
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            band.SetPositionAndRotation(Vector3.LerpUnclamped(start, touch, e), Quaternion.Slerp(startRot, rot, e));
        });

        // Okuma: LED sarı yanıp söner, bileklik hafifçe kıpırdar
        Play(readSound, SoundIds.Beep);
        for (float t = 0f; t < readDuration; t += Time.deltaTime)
        {
            SetLed(Mathf.Repeat(t, 0.2f) < 0.1f ? busyColor : Color.black);
            band.position = touch + scanPoint.right * (Mathf.Sin(t * 40f) * 0.0008f);
            yield return null;
        }
        band.position = touch;

        // Kabul: LED yeşil, bileklik geri çekilip küçülerek kaybolur
        SetLed(okColor);
        Play(acceptSound, SoundIds.Accept);
        yield return Tween(vanishDuration, t =>
        {
            band.position = Vector3.Lerp(touch, back, Smooth(t));
            band.localScale = scale * (1f - Smooth(t));
        });
        Destroy(band.gameObject);

        if (door != null) door.SetLocked(false);
        IsBusy = false;
        onAccepted?.Invoke();

        if (openDoorOnAccept && door != null)
        {
            yield return new WaitForSeconds(openDelay);
            // Kapı yakın planda değil, genel görünüşe dönüldükten sonra açılır
            CameraView ret = returnView != null ? returnView : (focusView != null ? focusView.back : null);
            if (rig != null && ret != null) rig.GoToThen(ret, door.Open);
            else door.Open();
        }
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static Transform MakeVisualCopy(Transform source)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject);
        copy.name = "OkutulanBileklik";
        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in copy.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
        copy.transform.localScale = worldScale;
        copy.SetActive(false);
        return copy.transform;
    }

    private void SetLed(Color emission)
    {
        if (statusLed == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        statusLed.GetPropertyBlock(block);
        block.SetColor(EmissionId, emission);
        float m = Mathf.Max(emission.r, Mathf.Max(emission.g, emission.b));
        Color baseColor = m > 0.001f ? new Color(emission.r / m, emission.g / m, emission.b / m) * 0.8f
                                     : new Color(0.05f, 0.05f, 0.05f);
        block.SetColor(BaseColorId, baseColor);
        statusLed.SetPropertyBlock(block);
    }

    // Klip boşsa bankadaki ortak ses (fallback) çalar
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

    // a -> A ve b -> B olacak şekilde döndürme
    private static Quaternion AlignRotation(Vector3 a, Vector3 b, Vector3 A, Vector3 B)
    {
        Quaternion local = Quaternion.LookRotation(Vector3.Cross(b, a), a);
        Quaternion world = Quaternion.LookRotation(Vector3.Cross(B, A), A);
        return world * Quaternion.Inverse(local);
    }

    private void OnDrawGizmosSelected()
    {
        Transform p = scanPoint != null ? scanPoint : transform;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(p.position, p.position + p.forward * approachDistance);
        Gizmos.DrawWireSphere(p.position, 0.01f);
    }
}
