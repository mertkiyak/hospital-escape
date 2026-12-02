using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Pikap. Envanterden sürüklenen plak (<see cref="VinylRecord"/>) bırakılınca tablaya oturur, tabla dönmeye başlar, kol
/// plağın üstüne gelir ve plağın sesi çalar. Çalan plağa/pikaba tıklamak plağı envantere geri alır; başka bir plak
/// bırakmak ikisini değiştirir. Hangi plağın takılı olduğu Inventory'de durur, odaya dönünce plak çalmaya devam eder.
/// Kurulum: Hospital Escape > Bulmaca > Pikabı Plaklı Yap.
/// </summary>
[DisallowMultipleComponent]
public class Turntable : Interactable, IItemDropTarget
{
    [Header("Parçalar")]
    [Tooltip("Dönen tabla (yerel Y ekseninde); plak bunun child'ıdır.")]
    public Transform platter;

    public MeshFilter recordFilter;
    public MeshRenderer recordRenderer;
    public Collider recordCollider;

    [Tooltip("Pikap kolu; pivotu dönme noktasında olmalı.")]
    public Transform arm;

    public AudioSource audioSource;

    [Tooltip("Plak çalarken müziğin altında dönen iğne cızırtısı (döngü); boşsa ses bankasındaki 'plak_cizirti'.")]
    public AudioClip crackleLoop;
    [Range(0f, 1f)] public float crackleVolume = 0.35f;

    [Header("Kol")]
    [Tooltip("Kol plağın dışındayken yerel Y açısı.")]
    public float armRestAngle = -28f;

    [Tooltip("Kol plağın üstündeyken yerel Y açısı.")]
    public float armPlayAngle = 0f;

    [Tooltip("Kolun dönme hızı (derece/sn).")]
    public float armSpeed = 45f;

    [Header("Dönme")]
    public float rpm = 33.3f;

    [Tooltip("Tablanın tam hıza çıkma / durma süresi (sn). Ses de bu sürede hızlanıp yavaşlar.")]
    public float spinUpTime = 1.2f;

    [Header("Yerleşme")]
    [Tooltip("Plağın tablaya indiği yükseklik.")]
    public float dropHeight = 0.05f;

    public float dropDuration = 0.25f;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Plak çalmaya başladığında.")]
    public UnityEvent onStarted;

    [Tooltip("Plak durduğunda (alındı, değiştirildi veya ses bitti).")]
    public UnityEvent onStopped;

    /// <summary>Takılı plak; yoksa null.</summary>
    public VinylRecord Current { get; private set; }

    public bool IsPlaying { get; private set; }

    private string memoryKey;
    private Vector3 recordSeat;
    private float armAngle;
    private float armTarget;
    private float spin;
    private float spinTarget;
    private SfxHandle crackle;

    public override bool CanInteract => Current != null && base.CanInteract;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        recordSeat = recordFilter.transform.localPosition;
        ShowRecord(null);
        armAngle = armTarget = armRestAngle;
        ApplyArm();
    }

    private void Start()
    {
        InventoryItem placed = Inventory.Instance != null ? Inventory.Instance.PlacedAt(memoryKey) : null;
        if (placed == null) return;

        // Odaya dönüldü: plak yerinde, animasyonsuz çalmaya devam eder
        Current = placed.Source as VinylRecord;
        ShowRecord(Current);
        armAngle = armTarget = armPlayAngle;
        spin = spinTarget = 1f;
        ApplyArm();
        StartAudio();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        spin = Mathf.MoveTowards(spin, spinTarget, dt / Mathf.Max(spinUpTime, 0.01f));
        if (spin > 0f) platter.Rotate(Vector3.up, rpm * 6f * spin * dt, Space.Self);

        if (!Mathf.Approximately(armAngle, armTarget))
        {
            armAngle = Mathf.MoveTowards(armAngle, armTarget, armSpeed * dt);
            ApplyArm();
        }

        if (!IsPlaying) return;
        audioSource.pitch = spin;
        if (Current != null) audioSource.volume = Current.volume * Sfx.CategoryVolume(SoundCategory.Muzik);
        if (audioSource.clip != null && !audioSource.loop && !audioSource.isPlaying) StopPlayback();
    }

    /// <summary>Tıklama: takılı plağı envantere geri alır.</summary>
    public override void Interact() => Eject();

    public bool CanAcceptItem(InventoryItem item) => item != null && item.Source is VinylRecord;

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        Eject();
        Inventory.Instance.Place(item, memoryKey);
        Current = (VinylRecord)item.Source;
        ShowRecord(Current);
        StartCoroutine(PlaySequence());
    }

    private void Eject()
    {
        if (Current == null) return;

        StopAllCoroutines();
        StopPlayback();
        Inventory.Instance.TakeBack(memoryKey, recordFilter.transform);
        Current = null;
        ShowRecord(null);
    }

    // Plak tablaya iner, tabla hızlanırken kol plağa gelir, kol varınca ses başlar
    private IEnumerator PlaySequence()
    {
        Transform record = recordFilter.transform;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(dropDuration, 0.01f))
        {
            record.localPosition = recordSeat + Vector3.up * (dropHeight * (1f - t * t));
            yield return null;
        }
        record.localPosition = recordSeat;

        spinTarget = 1f;
        armTarget = armPlayAngle;
        while (!Mathf.Approximately(armAngle, armTarget)) yield return null;

        StartAudio();
    }

    private void StartAudio()
    {
        IsPlaying = true;
        if (!crackle.IsValid)
            crackle = crackleLoop != null
                ? Sfx.Loop(crackleLoop, transform.position, this, SoundCategory.Efekt, crackleVolume, 0.4f)
                : Sfx.Loop(SoundIds.VinylCrackle, transform.position, this, crackleVolume, 0.4f);
        if (Current.clip == null)
        {
            Debug.LogWarning($"[Turntable] '{Current.name}' plağına ses atanmamış; tabla sessiz dönüyor.", Current);
        }
        else
        {
            audioSource.clip = Current.clip;
            audioSource.loop = Current.loop;
            audioSource.volume = Current.volume * Sfx.CategoryVolume(SoundCategory.Muzik);
            audioSource.pitch = spin;
            audioSource.spatialBlend = 0f; // ortografik kamera uzakta; 3D ses kısık duyulurdu
            audioSource.Play();
            Sfx.SuppressMusic(this, true); // plak çalarken oda müziği susar
        }
        onStarted?.Invoke();
    }

    // Kol geri döner, tabla yavaşlar; plak yerinde kalır
    private void StopPlayback()
    {
        armTarget = armRestAngle;
        spinTarget = 0f;
        audioSource.Stop();
        audioSource.clip = null;
        crackle.Stop(0.3f);
        Sfx.SuppressMusic(this, false);

        if (!IsPlaying) return;
        IsPlaying = false;
        onStopped?.Invoke();
    }

    // Plağın görseli tablanın child'ında çizilir; asıl nesne envanterde pasif saklanmaya devam eder
    private void ShowRecord(VinylRecord record)
    {
        MeshFilter sourceFilter = record != null ? record.VisualRoot.GetComponentInChildren<MeshFilter>(true) : null;
        MeshRenderer sourceRenderer = record != null ? record.VisualRoot.GetComponentInChildren<MeshRenderer>(true) : null;
        bool visible = sourceFilter != null && sourceRenderer != null;

        if (visible)
        {
            recordFilter.sharedMesh = sourceFilter.sharedMesh;
            recordRenderer.sharedMaterial = sourceRenderer.sharedMaterial;
        }
        recordFilter.transform.localPosition = recordSeat;
        recordRenderer.enabled = visible;
        if (recordCollider != null) recordCollider.enabled = visible;
    }

    private void ApplyArm()
    {
        if (arm != null) arm.localRotation = Quaternion.AngleAxis(armAngle, Vector3.up);
    }
}
