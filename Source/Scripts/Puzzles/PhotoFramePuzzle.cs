using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Duvardaki boş çerçeve: odaya dağılmış fotoğraf parçaları (<see cref="Pickup"/>) envanterden çerçeveye
/// bırakılınca her biri sırası fark etmeksizin kendi yerine oturur. Kamera <see cref="focusView"/>'e gider, parça
/// çerçevenin önünde eğik belirip panoya yerleşir, envanterden silinir; yerinde görünen parça çerçevenin pasif
/// child'ıdır (<see cref="slots"/>'taki <c>visual</c>).
/// Hepsi takılınca resim tamamlanır: çerçeve çividen kalkar, duvardan öne çıkar, dikey ekseninde döner ve arkası
/// odaya bakacak şekilde duvara geri yaslanır (arkasında kod yazılı). Bundan sonra çerçeveye tıklamak onu
/// <see cref="inspectable"/> ile incelemeye açar (arkası önde; çevirince resim görünür).
/// Çerçeveye tıklamak (tamamlanmadan) kamerayı <see cref="focusView"/>'e götürür; odak görünüşünün <c>back</c>'i
/// tıklanan oda görünüşü olur.
/// Durum (takılı parçalar) <see cref="PuzzleMemory"/>'de; odaya dönünce parçalar yerinde, tamamsa çerçeve ters.
/// Kurulum: çerçevenin kökünde (yerel +Z odaya, pivot arka yüzün ortası), kökte BoxCollider.
/// </summary>
[DisallowMultipleComponent]
public class PhotoFramePuzzle : Interactable, IItemDropTarget
{
    [System.Serializable]
    public class Slot
    {
        [Tooltip("Bu yere oturan parçanın Pickup.itemId'si.")]
        public string itemId;

        [Tooltip("Çerçevede görünen parça (kökün child'ı, oturmuş konumunda durur, başta pasif).")]
        public Transform visual;
    }

    [Header("Parçalar")]
    public Slot[] slots = new Slot[5];

    [Header("Bağlantılar")]
    [Tooltip("Çerçevenin yakın planı. Parça bırakılınca ya da çerçeveye tıklanınca kamera buraya gider.")]
    public CameraView focusView;

    [Tooltip("Resim tamamlanınca çerçeveye tıklamak bunu incelemeye açar (çerçevenin child'ında, collider'sız; " +
             "visualRoot = çerçeve).")]
    public Inspectable inspectable;

    [Header("Yerleştirme Animasyonu")]
    [Tooltip("Parçanın belirdiği yer, yerinin önünde (yerel +Z, metre).")]
    public float approachDistance = 0.12f;

    [Tooltip("Parçanın başta öne eğik durduğu açı (derece).")]
    public float approachTilt = 25f;

    public float appearDuration = 0.25f;
    public float insertDuration = 0.45f;

    [Header("Tamamlanınca (çerçeve döner)")]
    [Tooltip("Son parça oturduktan sonra beklenen süre (sn).")]
    public float revealDelay = 0.7f;

    [Tooltip("Çerçevenin çividen kalktığı yükseklik (metre).")]
    public float liftHeight = 0.025f;

    [Tooltip("Dönmeden önce duvardan ne kadar öne çıktığı (metre). Çerçevenin yarı genişliğinden büyük olmalı.")]
    public float swingOut = 0.3f;

    [Tooltip("Çerçevenin derinliği (metre): dönünce ön yüzü duvara yaslansın diye pivot bu kadar öne alınır.")]
    public float frameDepth = 0.03f;

    public float liftDuration = 0.45f;
    public float turnDuration = 0.9f;
    public float settleDuration = 0.45f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip insertSound;
    public AudioClip turnSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Her parça oturduğunda (animasyon bitince).")]
    public UnityEvent onPieceInserted;

    [Tooltip("Resim tamamlanıp çerçeve döndüğünde.")]
    public UnityEvent onCompleted;

    [Tooltip("Odaya dönüldüğünde resim zaten tamamsa.")]
    public UnityEvent onRestored;

    public bool IsComplete => filledMask == FullMask;

    private int FullMask => (1 << slots.Length) - 1;

    private string memoryKey;
    private int filledMask;    // animasyonu bitmiş parçalar
    private int reservedMask;  // animasyonu sürenlerle birlikte
    private int busy;
    private bool finishing;
    private bool turned;
    private Vector3 wallPos;
    private Quaternion wallRot;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        wallPos = transform.localPosition;
        wallRot = transform.localRotation;

        foreach (Slot s in slots)
            if (s != null && s.visual != null) s.visual.gameObject.SetActive(false);

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0)
            filledMask = reservedMask = state[0] & FullMask;
        for (int i = 0; i < slots.Length; i++)
            if ((filledMask & (1 << i)) != 0) SetSeated(i, true);

        if (IsComplete)
        {
            SetTurnedPose(1f);
            turned = true;
        }
    }

    private void Start()
    {
        if (IsComplete) onRestored?.Invoke();
    }

    // ---------------------------------------------------------------- Tıklama

    public override bool CanInteract => base.CanInteract && !finishing && busy == 0;

    public override void Interact()
    {
        if (turned && inspectable != null)
        {
            inspectable.Inspect();
            return;
        }

        CameraRig rig = CameraRig.Instance;
        if (focusView == null || rig == null || rig.Current == focusView) return;
        if (rig.Current != null && !rig.Current.IsFocusView) focusView.back = rig.Current;
        rig.GoTo(focusView);
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item) => item != null && !finishing && FreeSlotFor(item.Id) >= 0;

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        int index = FreeSlotFor(item.Id);
        reservedMask |= 1 << index;
        PuzzleMemory.Save(memoryKey, new[] { reservedMask });
        Inventory.Instance.Remove(item);
        StartCoroutine(InsertSequence(index));
    }

    private int FreeSlotFor(string id)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null || (reservedMask & (1 << i)) != 0) continue;
            if (slots[i].itemId == id) return i;
        }
        return -1;
    }

    // ---------------------------------------------------------------- Animasyon

    private IEnumerator InsertSequence(int index)
    {
        busy++;

        CameraRig rig = CameraRig.Instance;
        for (float t = 0f; t < 3f && CameraRig.IsBusy; t += Time.deltaTime) yield return null; // GoTo blend sırasında reddeder
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            if (rig.Current != null && !rig.Current.IsFocusView) focusView.back = rig.Current;
            rig.GoTo(focusView);
            for (float t = 0f; t < 3f && !rig.HasArrived(focusView); t += Time.deltaTime) yield return null;
        }

        Transform v = slots[index].visual;
        if (v != null)
        {
            // Oturmuş konum = visual'ın sahnedeki konumu; ondan öne çekilmiş ve eğik başlar
            SetSeated(index, true);
            Vector3 seatPos = v.localPosition;
            Quaternion seatRot = v.localRotation;
            Vector3 scale = v.localScale;
            Vector3 outPos = seatPos + Vector3.forward * approachDistance;
            Quaternion outRot = Quaternion.AngleAxis(approachTilt, Vector3.right) * seatRot;

            v.localPosition = outPos;
            v.localRotation = outRot;
            v.localScale = Vector3.zero;
            yield return Tween(appearDuration, t => v.localScale = scale * Smooth(t));

            yield return Tween(insertDuration, t =>
            {
                float e = Smooth(t);
                v.localPosition = Vector3.Lerp(outPos, seatPos, e);
                v.localRotation = Quaternion.Slerp(outRot, seatRot, Mathf.Min(t * 1.4f, 1f));
            });
            v.localPosition = seatPos;
            v.localRotation = seatRot;
            Play(insertSound, v.position);
        }

        filledMask |= 1 << index;
        onPieceInserted?.Invoke();
        busy--;

        if (IsComplete && busy == 0 && !finishing) StartCoroutine(FinishSequence());
    }

    private IEnumerator FinishSequence()
    {
        finishing = true;
        yield return new WaitForSeconds(revealDelay);

        Play(turnSound, transform.position);
        // 1) çividen kalk ve duvardan öne çık, 2) dön, 3) duvara yaslan
        float total = liftDuration + turnDuration + settleDuration;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            SetTurnedPose(t / total);
            yield return null;
        }
        SetTurnedPose(1f);

        turned = true;
        finishing = false;
        Sfx.Solved();
        onCompleted?.Invoke();
    }

    /// <summary>k: 0 duvarda (ön yüz odada), 1 ters (arka yüz odada, ön yüzü duvara yaslı).</summary>
    private void SetTurnedPose(float k)
    {
        float total = liftDuration + turnDuration + settleDuration;
        float a = liftDuration / total, b = (liftDuration + turnDuration) / total;

        Vector3 fwd = wallRot * Vector3.forward;   // odaya doğru (yerel uzayda, parent'a göre)
        Vector3 up = transform.parent != null ? transform.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
        Vector3 outPos = wallPos + up * liftHeight + fwd * swingOut;
        Vector3 endPos = wallPos + fwd * frameDepth;
        Quaternion endRot = Quaternion.AngleAxis(180f, up) * wallRot;

        if (k <= a)
        {
            float e = Smooth(k / a);
            transform.localPosition = Vector3.Lerp(wallPos, outPos, e);
            transform.localRotation = wallRot;
        }
        else if (k <= b)
        {
            float e = Smooth((k - a) / (b - a));
            transform.localPosition = outPos;
            transform.localRotation = Quaternion.AngleAxis(180f * e, up) * wallRot;
        }
        else
        {
            float e = Smooth((k - b) / (1f - b));
            transform.localPosition = Vector3.Lerp(outPos, endPos, e);
            transform.localRotation = endRot;
        }
    }

    private void SetSeated(int index, bool seated)
    {
        Transform v = slots[index]?.visual;
        if (v != null) v.gameObject.SetActive(seated);
    }

    // ---------------------------------------------------------------- Yardımcılar

    private static void Play(AudioClip clip, Vector3 at)
    {
        if (clip != null) Sfx.Play(clip, at);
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
}
