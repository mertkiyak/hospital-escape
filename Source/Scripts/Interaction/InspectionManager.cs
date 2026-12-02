using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Inspectable nesnelere tıklanınca nesnenin görsel kopyasını ekranın ortasında büyütür, arka planı karartır
/// ve sürükleyerek döndürmeye izin verir. Sahnede bir tane olması yeterlidir. Hangi nesneye tıklandığını
/// InteractionController bulur; bu script sadece inceleme açıkken girdiyi yönetir.
///
/// Kopya, ana kameraya stack'lenen ayrı bir URP Overlay kamerasıyla ve sadece "Inspect" layer'ında çizilir;
/// böylece odadaki duvarlar/eşyalar kopyanın önüne geçemez ve karartma sadece arka planı etkiler.
/// Asıl nesneye dokunulmaz (sadece görünmez yapılır), kapanınca her şey eski haline döner.
/// </summary>
[DisallowMultipleComponent]
public class InspectionManager : MonoBehaviour
{
    public static InspectionManager Instance { get; private set; }

    /// <summary>Bir nesne incelenirken (açılış/kapanış animasyonu dahil) true. Oda döndürme vb. bunu kontrol eder.</summary>
    public static bool IsInspecting => Instance != null && Instance.state != State.Idle;

    private enum State { Idle, Opening, Inspecting, Closing }

    [Header("Kamera")]
    [Tooltip("Oyuncunun gördüğü kamera. Boş bırakılırsa ekrana en son çizen Base kamera seçilir.")]
    public Camera mainCamera;

    [Tooltip("İncelenen kopyanın çizildiği layer. Project Settings > Tags and Layers'ta bu isimde bir layer olmalı.")]
    public string inspectLayerName = "Inspect";

    [Header("Girdi")]
    [Tooltip("Basma ile bırakma arasında imleç bu kadar pikselden fazla kayarsa dokunma değil sürükleme (döndürme) sayılır.")]
    public float tapThreshold = 12f;

    [Header("Görünüm")]
    [Tooltip("Kopyanın inceleme kamerasına uzaklığı.")]
    public float inspectDistance = 2f;

    [Range(15f, 90f)]
    public float inspectFieldOfView = 35f;

    [Tooltip("Nesnenin ekranın kısa kenarında kaplayacağı oran. Dönerken taşmaması için nesnenin çevrel küresine göre hesaplanır.")]
    [Range(0.2f, 1.2f)]
    public float screenFill = 0.85f;

    [Tooltip("Ekran merkezinden kaydırma (ekran yüksekliğinin oranı). Alttaki başlıkla çakışmasın diye hafif yukarıda.")]
    public Vector2 screenOffset = new Vector2(0f, 0.04f);

    [Range(0.05f, 2f)]
    public float openDuration = 0.35f;

    [Range(0.05f, 2f)]
    public float closeDuration = 0.25f;

    public AnimationCurve easeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Tooltip("İncelenirken odadaki asıl nesneyi gizle (nesne yerinden kalkmış gibi görünür).")]
    public bool hideOriginal = true;

    [Header("Karartma")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.75f);

    [Tooltip("Karartma paneli için şeffaf URP/Unlit materyal. Build'de shader'ın dahil olması için atanması önerilir; boşsa çalışma anında oluşturulur.")]
    public Material dimMaterial;

    [Header("Işık")]
    [Tooltip("Kopyayı aydınlatan, kameraya bağlı ek ışık. Karanlık odalarda nesne siyah görünmesin diye.")]
    public bool useInspectLight = true;

    public Color lightColor = Color.white;

    [Range(0f, 20f)]
    public float lightIntensity = 1.2f;

    [Header("Döndürme")]
    [Tooltip("Sürüklenen her piksel için dönüş (derece).")]
    public float rotateSpeed = 0.35f;

    public bool invertVertical = false;

    [Tooltip("Bırakınca dönüşün ne kadar çabuk duracağı. 0 = hiç durmaz, yüksek = anında durur.")]
    public float inertiaDamping = 6f;

    [Header("Yakınlaştırma")]
    [Tooltip("Fare tekerleği / iki parmak ile yakınlaştırma.")]
    public bool allowZoom = true;

    public float minZoom = 0.6f;
    public float maxZoom = 2f;
    public float scrollZoomStep = 0.12f;
    public float pinchZoomSpeed = 0.004f;

    [Header("Kapatma")]
    [Tooltip("Nesnenin dışına (karanlık alana) dokununca kapat.")]
    public bool closeOnBackgroundTap = true;

    [Tooltip("ESC tuşu veya sağ tık ile kapat.")]
    public bool closeWithEscapeOrRightClick = true;

    [Header("Arayüz")]
    public bool showTitle = true;
    public bool showCloseButton = true;

    [Tooltip("Boşsa TextMeshPro varsayılan fontu kullanılır.")]
    public TMP_FontAsset font;

    [Tooltip("İnceleme sırasında gizlenecek nesneler (ör. oda döndürme okları).")]
    public List<GameObject> hideWhileInspecting = new List<GameObject>();

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onInspectStart;
    public UnityEvent onInspectEnd;

    public Inspectable Current => current;

    private State state = State.Idle;
    private Inspectable current;
    private int inspectLayer;

    // İnceleme kamerası ve arayüz
    private Camera inspectCamera;
    private UniversalAdditionalCameraData mainCameraData;
    private Light inspectLight;
    private GameObject dimQuad;
    private Material dimMaterialInstance;
    private float dimAlpha;
    private Canvas hudCanvas;
    private CanvasGroup hudGroup;
    private GameObject titleBar;
    private TMP_Text titleText;
    private TMP_Text hintText;
    private GameObject closeButton;

    // Kopya: inspectCamera > pivot (sürükleme dönüşü + ölçek) > content (başlangıç açısı) > kopya kökü
    private Transform pivot;
    private Transform content;
    private Vector3 centerLocal;        // görsel merkez, content uzayında
    private Quaternion roomContentRot;  // odadaki görünüşe denk gelen açı
    private Quaternion targetContentRot;
    private Vector3 roomPos;
    private Vector3 restPos;
    private float roomScale;
    private float baseScale;
    private float zoom = 1f;
    private float zoomTarget = 1f;
    private bool turntable;
    private float yaw;
    private float pitch;
    private Vector2 angularVelocity;
    private Coroutine anim;

    private readonly List<Renderer> hiddenOriginals = new List<Renderer>();
    private readonly List<Mesh> bakedMeshes = new List<Mesh>();
    private readonly List<GameObject> hiddenUi = new List<GameObject>();
    private readonly List<KeyValuePair<Pickup, Transform>> childPickups = new List<KeyValuePair<Pickup, Transform>>();

    // Girdi
    private bool pointerDown;
    private bool dragging;
    private Vector2 pressPos;
    private Vector2 lastPos;
    private float lastPinchDistance = -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[InspectionManager] Sahnede birden fazla InspectionManager var, bu devre dışı.", this);
            enabled = false;
            return;
        }
        Instance = this;

        if (mainCamera == null) mainCamera = FindDisplayCamera();
        if (mainCamera == null)
        {
            Debug.LogError("[InspectionManager] Ana kamera bulunamadı.", this);
            enabled = false;
            return;
        }

        inspectLayer = LayerMask.NameToLayer(inspectLayerName);
        if (inspectLayer < 0)
        {
            inspectLayer = 31;
            Debug.LogWarning($"[InspectionManager] '{inspectLayerName}' layer'ı yok, 31. layer kullanılıyor. " +
                             "Project Settings > Tags and Layers'tan ekleyin.", this);
        }

        // Ana kamera kopyayı çizmesin
        mainCamera.cullingMask &= ~(1 << inspectLayer);

        BuildInspectCamera();
        BuildDim();
        BuildUi();
    }

    private void OnDisable()
    {
        if (state != State.Idle) FinishClose();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (mainCameraData != null && inspectCamera != null) mainCameraData.cameraStack.Remove(inspectCamera);
        if (dimMaterialInstance != null) Destroy(dimMaterialInstance);
    }

    private void Update()
    {
        if (state != State.Inspecting) return;

        Pointer p = Pointer.current;
        if (p != null && p.press.isPressed) lastPos = p.position.ReadValue();
        HandleInspectInput(p);
    }

    // ---------------------------------------------------------------- Açma / kapama

    /// <summary>Verilen nesneyi incelemeye açar. Başka bir inceleme sürüyorsa veya kamera geçiş yaparken yok sayılır.</summary>
    public void Inspect(Inspectable target) => Begin(target, null, Quaternion.identity);

    /// <summary>
    /// Nesneyi odadaki yerinden değil, bir ekran dikdörtgeninden (ör. envanter yuvası, piksel) büyüterek açar;
    /// kapanınca oraya küçülür. fromRotation: nesnenin o dikdörtgende göründüğü açı (kameraya göre).
    /// </summary>
    public void Inspect(Inspectable target, Rect fromScreenRect, Quaternion fromRotation) =>
        Begin(target, fromScreenRect, fromRotation);

    /// <summary>Nesnenin incelemede (ve envanter simgesinde) görüneceği açı, kameraya göre.</summary>
    public Quaternion GetViewRotation(Inspectable target)
    {
        return target.startView == Inspectable.StartView.Ozel
            ? Quaternion.Euler(target.inspectRotation)
            : Quaternion.Inverse(mainCamera.transform.rotation) * target.VisualRoot.rotation;
    }

    private bool fromInventory;

    private void Begin(Inspectable target, Rect? fromScreenRect, Quaternion fromRotation)
    {
        if (target == null || state != State.Idle || !isActiveAndEnabled || CameraRig.IsBusy) return;

        Transform src = target.VisualRoot;
        List<Renderer> sourceRenderers = CollectRenderers(src);
        if (sourceRenderers.Count == 0)
        {
            Debug.LogWarning($"[InspectionManager] '{target.name}' üzerinde görünür mesh yok.", target);
            return;
        }

        Bounds worldBounds = sourceRenderers[0].bounds;
        for (int i = 1; i < sourceRenderers.Count; i++) worldBounds.Encapsulate(sourceRenderers[i].bounds);

        current = target;
        fromInventory = fromScreenRect.HasValue; // envanterden incelemede ses yok
        if (!fromInventory) Sfx.Play(SoundIds.InspectOpen);

        // Kopyayı kur
        pivot = new GameObject("InspectPivot").transform;
        pivot.gameObject.layer = inspectLayer;
        pivot.SetParent(inspectCamera.transform, false);

        content = new GameObject("Content").transform;
        content.gameObject.layer = inspectLayer;
        content.SetParent(pivot, false);

        var nodeMap = new Dictionary<Transform, Transform>();
        Transform cloneRoot = CloneNode(src, content, new HashSet<Renderer>(sourceRenderers), nodeMap);
        cloneRoot.localPosition = Vector3.zero;
        cloneRoot.localRotation = Quaternion.identity;
        cloneRoot.localScale = src.lossyScale;
        BuildChildPickups(target, src, nodeMap);

        // Kopya content uzayında asıl nesneyle aynı yönde durur; görsel merkezi o uzayda sakla ki dönerken merkez sabit kalsın
        centerLocal = Quaternion.Inverse(src.rotation) * (worldBounds.center - src.position);
        roomContentRot = fromScreenRect.HasValue
            ? fromRotation
            : Quaternion.Inverse(inspectCamera.transform.rotation) * src.rotation;
        targetContentRot = target.startView == Inspectable.StartView.Ozel
            ? Quaternion.Euler(target.inspectRotation)
            : roomContentRot;

        // Hedef ölçek: çevrel küre ekranın kısa kenarına sığsın
        float radius = Mathf.Max(worldBounds.extents.magnitude, 0.0001f);
        float halfHeight = inspectDistance * Mathf.Tan(inspectFieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfShort = halfHeight * Mathf.Min(1f, inspectCamera.aspect);
        baseScale = halfShort * screenFill * target.sizeMultiplier / radius;
        zoom = zoomTarget = 1f;

        restPos = new Vector3(screenOffset.x * halfHeight * 2f, screenOffset.y * halfHeight * 2f, inspectDistance);

        // Başlangıç: odada ekranda nerede ve ne büyüklükte görünüyorsa oradan büyümeye başlasın
        Vector3 screenPoint = mainCamera.WorldToScreenPoint(worldBounds.center);
        if (fromScreenRect.HasValue)
        {
            // Çevrel küre dikdörtgenin kısa kenarına sığsın (envanter simgesi de böyle çekiliyor)
            Rect r = fromScreenRect.Value;
            Vector3 world = inspectCamera.ScreenToWorldPoint(new Vector3(r.center.x, r.center.y, inspectDistance));
            roomPos = inspectCamera.transform.InverseTransformPoint(world);
            roomScale = Mathf.Min(r.width, r.height) / inspectCamera.pixelHeight * halfHeight / radius;
        }
        else if (screenPoint.z > 0f)
        {
            Vector3 world = inspectCamera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, inspectDistance));
            roomPos = inspectCamera.transform.InverseTransformPoint(world);

            float mainHalf = mainCamera.orthographic
                ? mainCamera.orthographicSize
                : screenPoint.z * Mathf.Tan(mainCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            roomScale = mainHalf > 0.0001f ? halfHeight / mainHalf : baseScale * 0.3f;
        }
        else
        {
            roomPos = restPos;
            roomScale = baseScale * 0.3f;
        }

        pivot.localPosition = roomPos;
        pivot.localRotation = Quaternion.identity;
        pivot.localScale = Vector3.one * roomScale;
        SetContentRotation(roomContentRot);

        yaw = pitch = 0f;
        angularVelocity = Vector2.zero;
        turntable = target.rotationAxes != Inspectable.RotationAxes.Serbest || target.maxPitch > 0f;
        pointerDown = dragging = false;
        lastPinchDistance = -1f;

        if (hideOriginal)
        {
            // enabled yerine forceRenderingOff: HideableWall'un açıp kapattığı renderer'larla çakışmaz
            foreach (Renderer r in sourceRenderers)
            {
                if (r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                hiddenOriginals.Add(r);
            }
        }

        foreach (GameObject go in hideWhileInspecting)
        {
            if (go == null || !go.activeSelf) continue;
            go.SetActive(false);
            hiddenUi.Add(go);
        }

        titleText.text = target.Title;
        hintText.gameObject.SetActive(GameSettings.ShowHints);
        titleBar.SetActive(showTitle && !string.IsNullOrEmpty(target.Title));
        closeButton.SetActive(showCloseButton);

        inspectCamera.enabled = true;
        if (inspectLight != null) inspectLight.enabled = true;
        SetDimAlpha(0f);
        FitDimToScreen();
        hudGroup.alpha = 0f;
        hudGroup.blocksRaycasts = true;
        dimQuad.SetActive(true);
        hudCanvas.gameObject.SetActive(true);

        state = State.Opening;
        target.onInspectStart?.Invoke();
        onInspectStart?.Invoke();

        anim = StartCoroutine(Animate(
            roomPos, restPos, roomScale, baseScale,
            Quaternion.identity, Quaternion.identity, roomContentRot, targetContentRot,
            0f, 1f, openDuration,
            () => state = State.Inspecting));
    }

    /// <summary>İncelemeyi kapatır (X butonu, arka plana dokunma, ESC, sağ tık).</summary>
    public void Close()
    {
        if (state != State.Opening && state != State.Inspecting) return;

        if (anim != null) StopCoroutine(anim);
        state = State.Closing;
        if (!fromInventory) Sfx.Play(SoundIds.InspectClose);
        hudGroup.blocksRaycasts = false;
        angularVelocity = Vector2.zero;

        anim = StartCoroutine(Animate(
            pivot.localPosition, roomPos, pivot.localScale.x, roomScale,
            pivot.localRotation, Quaternion.identity, content.localRotation, roomContentRot,
            dimAlpha, 0f, closeDuration,
            FinishClose));
    }

    private void FinishClose()
    {
        if (anim != null) StopCoroutine(anim);
        anim = null;

        if (pivot != null) Destroy(pivot.gameObject);
        pivot = null;
        content = null;
        childPickups.Clear();

        foreach (Mesh m in bakedMeshes)
        {
            if (m != null) Destroy(m);
        }
        bakedMeshes.Clear();

        foreach (Renderer r in hiddenOriginals)
        {
            if (r != null) r.forceRenderingOff = false;
        }
        hiddenOriginals.Clear();

        foreach (GameObject go in hiddenUi)
        {
            if (go != null) go.SetActive(true);
        }
        hiddenUi.Clear();

        if (inspectCamera != null) inspectCamera.enabled = false;
        if (inspectLight != null) inspectLight.enabled = false;
        if (dimQuad != null) dimQuad.SetActive(false);
        if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);

        state = State.Idle;
        pointerDown = dragging = false;

        Inspectable closed = current;
        current = null;
        if (closed != null) closed.onInspectEnd?.Invoke();
        onInspectEnd?.Invoke();
    }

    private IEnumerator Animate(
        Vector3 fromPos, Vector3 toPos, float fromScale, float toScale,
        Quaternion fromPivotRot, Quaternion toPivotRot, Quaternion fromContentRot, Quaternion toContentRot,
        float fromAlpha, float toAlpha, float duration, Action onDone)
    {
        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
            float e = easeCurve.Evaluate(t);

            pivot.localPosition = Vector3.LerpUnclamped(fromPos, toPos, e);
            pivot.localScale = Vector3.one * Mathf.LerpUnclamped(fromScale, toScale, e);
            pivot.localRotation = Quaternion.Slerp(fromPivotRot, toPivotRot, e);
            SetContentRotation(Quaternion.Slerp(fromContentRot, toContentRot, e));

            float a = Mathf.Lerp(fromAlpha, toAlpha, e);
            SetDimAlpha(a);
            hudGroup.alpha = a;
            yield return null;
        }

        anim = null;
        onDone?.Invoke();
    }

    private void SetDimAlpha(float alpha)
    {
        dimAlpha = alpha;
        Color c = dimColor;
        c.a *= alpha;
        dimMaterialInstance.SetColor(BaseColorId, c);
    }

    private void SetContentRotation(Quaternion rotation)
    {
        content.localRotation = rotation;
        content.localPosition = -(rotation * centerLocal);
    }

    // ---------------------------------------------------------------- İnceleme girdisi

    private void HandleInspectInput(Pointer p)
    {
        float dt = Time.unscaledDeltaTime;

        if (closeWithEscapeOrRightClick &&
            ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
             (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)))
        {
            Close();
            return;
        }

        if (allowZoom)
        {
            if (Mouse.current != null)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    zoomTarget = Mathf.Clamp(zoomTarget * (1f + Mathf.Sign(scroll) * scrollZoomStep), minZoom, maxZoom);
            }

            if (HandlePinch())
            {
                // İki parmak bırakılınca "arka plana dokunma" sayılmasın
                pointerDown = dragging = false;
                angularVelocity = Vector2.zero;
            }

            zoom = Mathf.Lerp(zoom, zoomTarget, 1f - Mathf.Exp(-12f * dt));
            pivot.localScale = Vector3.one * (baseScale * zoom);
        }

        if (p != null && lastPinchDistance < 0f)
        {
            if (p.press.wasPressedThisFrame)
            {
                pointerDown = true;
                dragging = false;
                pressPos = p.position.ReadValue();
                lastPos = pressPos;
                angularVelocity = Vector2.zero;
            }
            else if (pointerDown && p.press.isPressed)
            {
                Vector2 pos = p.position.ReadValue();
                if (!dragging && (pos - pressPos).magnitude > InteractionController.TapSlop(tapThreshold)) dragging = true;

                if (dragging)
                {
                    Vector2 degrees = p.delta.ReadValue() * rotateSpeed;
                    ApplyRotation(degrees);
                    if (dt > 0f) angularVelocity = Vector2.Lerp(angularVelocity, degrees / dt, 0.5f);
                }
            }
            else if (pointerDown && p.press.wasReleasedThisFrame)
            {
                pointerDown = false;
                if (!dragging)
                {
                    // İncelenen nesnenin içindeki toplanabilir eşya (ör. kıyafetin cebindeki kart)
                    if (TryCollectChildPickup(lastPos)) return;

                    if (closeOnBackgroundTap && !HitsClone(lastPos))
                    {
                        Close();
                        return;
                    }
                }
                dragging = false;
            }
        }

        // Bırakınca bir süre dönmeye devam et
        if (!pointerDown && angularVelocity.sqrMagnitude > 0.01f)
        {
            ApplyRotation(angularVelocity * dt);
            angularVelocity *= Mathf.Exp(-inertiaDamping * dt);
        }
    }

    private void ApplyRotation(Vector2 degrees)
    {
        Inspectable.RotationAxes axes = current.rotationAxes;
        if (axes == Inspectable.RotationAxes.Kapali) return;

        float dx = axes == Inspectable.RotationAxes.SadeceDikey ? 0f : degrees.x;
        float dy = axes == Inspectable.RotationAxes.SadeceYatay ? 0f : degrees.y * (invertVertical ? -1f : 1f);

        // Sağa sürükleyince ön yüz sağa, yukarı sürükleyince yukarı gider (nesneyi tutup çeviriyormuş gibi)
        if (turntable)
        {
            yaw -= dx;
            pitch += dy;
            if (current.maxPitch > 0f) pitch = Mathf.Clamp(pitch, -current.maxPitch, current.maxPitch);
            pivot.localRotation = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(yaw, Vector3.up);
        }
        else
        {
            pivot.localRotation = Quaternion.AngleAxis(-dx, Vector3.up) *
                                  Quaternion.AngleAxis(dy, Vector3.right) *
                                  pivot.localRotation;
        }
    }

    // İki parmakla yakınlaştırma. Pinch sürüyorsa true döner.
    private bool HandlePinch()
    {
        Touchscreen ts = Touchscreen.current;
        if (ts == null)
        {
            lastPinchDistance = -1f;
            return false;
        }

        int count = 0;
        Vector2 a = default, b = default;
        foreach (var touch in ts.touches)
        {
            if (!touch.press.isPressed) continue;
            if (count == 0) a = touch.position.ReadValue();
            else if (count == 1) b = touch.position.ReadValue();
            count++;
        }

        if (count < 2)
        {
            lastPinchDistance = -1f;
            return false;
        }

        float distance = Vector2.Distance(a, b);
        if (lastPinchDistance > 0f)
            zoomTarget = Mathf.Clamp(zoomTarget * (1f + (distance - lastPinchDistance) * pinchZoomSpeed), minZoom, maxZoom);
        lastPinchDistance = distance;
        return true;
    }

    // ---------------------------------------------------------------- İçindeki eşyalar

    // İncelenen nesnenin child'ı olan Pickup'ların kopyadaki karşılığına (Inspect layer'ında) tıklama collider'ı
    // koyar; kopyanın kendisinde collider olmadığı için tıklamayı InteractionController yakalayamaz.
    private void BuildChildPickups(Inspectable target, Transform src, Dictionary<Transform, Transform> nodeMap)
    {
        childPickups.Clear();
        foreach (Pickup pk in src.GetComponentsInChildren<Pickup>())
        {
            if (pk == target || pk.IsCollected) continue;
            if (!nodeMap.TryGetValue(pk.transform, out Transform node)) continue;
            if (AddPickupCollider(node, pk.transform)) childPickups.Add(new KeyValuePair<Pickup, Transform>(pk, node));
        }
    }

    private static bool AddPickupCollider(Transform node, Transform source)
    {
        bool has = false;
        Bounds local = default;
        foreach (MeshFilter mf in node.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 p = node.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!has) { local = new Bounds(p, Vector3.zero); has = true; }
                else local.Encapsulate(p);
            }
        }
        if (!has) return false;

        // Düz kart gibi neredeyse sıfır kalınlıklı eşyalar ışına çarpabilsin
        const float minThickness = 0.03f;
        Vector3 scale = source.lossyScale;
        Vector3 size = local.size;
        for (int i = 0; i < 3; i++)
            size[i] = Mathf.Max(size[i], minThickness / Mathf.Max(Mathf.Abs(scale[i]), 0.0001f));

        var box = node.gameObject.AddComponent<BoxCollider>();
        box.center = local.center;
        box.size = size;
        return true;
    }

    private bool TryCollectChildPickup(Vector2 screenPos)
    {
        if (childPickups.Count == 0 || pivot == null) return false;

        Physics.SyncTransforms();
        Ray ray = inspectCamera.ScreenPointToRay(screenPos);
        if (!Physics.Raycast(ray, out RaycastHit hit, inspectDistance * 6f, 1 << inspectLayer,
                QueryTriggerInteraction.Ignore))
            return false;

        for (int i = 0; i < childPickups.Count; i++)
        {
            Pickup pk = childPickups[i].Key;
            Transform node = childPickups[i].Value;
            if (node == null || hit.collider.transform != node) continue;

            childPickups.RemoveAt(i);
            if (pk == null || !pk.CanInteract) return false;

            // Uçuş kopyanın ekrandaki yerinden başlasın; kopya kaybolur, inceleme açık kalır
            Rect from = Inventory.ScreenRectOf(node, inspectCamera);
            pk.CollectFrom(from);
            node.gameObject.SetActive(false);
            return true;
        }
        return false;
    }

    private bool HitsClone(Vector2 screenPos)
    {
        if (pivot == null) return false;
        Ray ray = inspectCamera.ScreenPointToRay(screenPos);
        foreach (Renderer r in pivot.GetComponentsInChildren<Renderer>())
        {
            if (r.bounds.IntersectRay(ray)) return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- Envanter simgesi

    /// <summary>
    /// Nesnenin şeffaf arka planlı kare resmini çeker (envanter simgesi). Kopya, inceleme ekranındaki gibi
    /// kurulur ve aynı ışıkla aydınlatılır; rotation kameraya göre açıdır (bkz. GetViewRotation).
    /// Çevrel küre karenin kenarlarına değer. Görünür mesh yoksa null döner.
    /// </summary>
    public Texture2D RenderIcon(Inspectable target, Quaternion rotation, int size = 256)
    {
        if (target == null || !isActiveAndEnabled) return null;

        Transform src = target.VisualRoot;
        List<Renderer> sourceRenderers = CollectRenderers(src);
        if (sourceRenderers.Count == 0) return null;

        Bounds worldBounds = sourceRenderers[0].bounds;
        for (int i = 1; i < sourceRenderers.Count; i++) worldBounds.Encapsulate(sourceRenderers[i].bounds);

        // Stüdyo: odadaki ışıkların ulaşmadığı uzak bir noktada, sadece Inspect layer'ını gören geçici kamera
        var studio = new GameObject("IconStudio").transform;
        studio.position = new Vector3(0f, -1000f, 0f);

        var cam = new GameObject("IconCamera").AddComponent<Camera>();
        cam.transform.SetParent(studio, false);
        cam.enabled = false;
        cam.orthographic = false;
        cam.fieldOfView = inspectFieldOfView;
        cam.aspect = 1f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = inspectDistance * 6f;
        cam.cullingMask = 1 << inspectLayer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        cam.allowHDR = false; // HDR ara dokusunda alfa kanalı yok; arka plan şeffaf kalsın
        cam.allowMSAA = false;

        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.renderShadows = false;

        if (useInspectLight) CreateInspectLight(cam.transform).enabled = true;

        // inceleme ekranıyla aynı düzen: pivot (ölçek) > content (açı) > kopya kökü
        float halfHeight = inspectDistance * Mathf.Tan(inspectFieldOfView * 0.5f * Mathf.Deg2Rad);
        float radius = Mathf.Max(worldBounds.extents.magnitude, 0.0001f);

        var iconPivot = new GameObject("IconPivot") { layer = inspectLayer }.transform;
        iconPivot.SetParent(cam.transform, false);
        iconPivot.localPosition = new Vector3(0f, 0f, inspectDistance);
        iconPivot.localScale = Vector3.one * (halfHeight / radius);

        var iconContent = new GameObject("Content") { layer = inspectLayer }.transform;
        iconContent.SetParent(iconPivot, false);
        iconContent.localRotation = rotation;
        iconContent.localPosition = -(rotation * (Quaternion.Inverse(src.rotation) * (worldBounds.center - src.position)));

        int bakedBefore = bakedMeshes.Count;
        Transform cloneRoot = CloneNode(src, iconContent, new HashSet<Renderer>(sourceRenderers));
        cloneRoot.localPosition = Vector3.zero;
        cloneRoot.localRotation = Quaternion.identity;
        cloneRoot.localScale = src.lossyScale;

        RenderTexture rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
        RenderInto(cam, rt);

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            name = $"Icon_{target.name}",
            wrapMode = TextureWrapMode.Clamp
        };
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        texture.ReadPixels(new Rect(0f, 0f, size, size), 0, 0);
        texture.Apply(true, true); // mipmap: yuvada küçük gösterilirken kenarlar yumuşak kalsın
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        // Stüdyoyu ve sadece bu çekim için pişirilen mesh'leri temizle
        studio.gameObject.SetActive(false);
        Destroy(studio.gameObject);
        for (int i = bakedMeshes.Count - 1; i >= bakedBefore; i--)
        {
            if (bakedMeshes[i] != null) Destroy(bakedMeshes[i]);
            bakedMeshes.RemoveAt(i);
        }

        return texture;
    }

    private static void RenderInto(Camera cam, RenderTexture rt)
    {
        var request = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, request))
        {
            RenderPipeline.SubmitRenderRequest(cam, request);
            return;
        }

        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
    }

    // ---------------------------------------------------------------- Kopyalama

    // Görünür mesh renderer'lar; LODGroup varsa sadece LOD0
    private static List<Renderer> CollectRenderers(Transform root)
    {
        var skip = new HashSet<Renderer>();
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>())
        {
            LOD[] lods = group.GetLODs();
            for (int i = 1; i < lods.Length; i++)
            {
                foreach (Renderer r in lods[i].renderers)
                {
                    if (r != null) skip.Add(r);
                }
            }
        }

        var result = new List<Renderer>();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r.forceRenderingOff || skip.Contains(r)) continue;

            if (r is SkinnedMeshRenderer smr)
            {
                if (smr.sharedMesh != null) result.Add(r);
            }
            else if (r is MeshRenderer)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) result.Add(r);
            }
        }
        return result;
    }

    // Sadece görseli kopyalar (MeshFilter + MeshRenderer); script, collider, rigidbody kopyalanmaz,
    // böylece kopyanın Awake/OnEnable'ı oyun mantığını tetiklemez
    private Transform CloneNode(Transform source, Transform parent, HashSet<Renderer> include,
        Dictionary<Transform, Transform> map = null)
    {
        var go = new GameObject(source.name) { layer = inspectLayer };
        Transform t = go.transform;
        map?.Add(source, t);
        t.SetParent(parent, false);
        t.localPosition = source.localPosition;
        t.localRotation = source.localRotation;
        t.localScale = source.localScale;

        Renderer r = source.GetComponent<Renderer>();
        if (r != null && include.Contains(r))
        {
            Mesh mesh;
            if (r is SkinnedMeshRenderer smr)
            {
                mesh = new Mesh();
                smr.BakeMesh(mesh);
                bakedMeshes.Add(mesh);
            }
            else
            {
                mesh = source.GetComponent<MeshFilter>().sharedMesh;
            }

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = r.sharedMaterials;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            if (r.HasPropertyBlock())
            {
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                mr.SetPropertyBlock(block);
            }

            // Sıvı yüzeyi kopyanın kendi dönüşüne göre hesaplanmalı (elde çevirince sallansın)
            SloshingLiquid liquid = source.GetComponent<SloshingLiquid>();
            if (liquid != null) liquid.CloneOnto(go);
        }

        foreach (Transform child in source)
        {
            if (child.gameObject.activeSelf) CloneNode(child, t, include, map);
        }
        return t;
    }

    // ---------------------------------------------------------------- Kurulum

    // Ekrana en son çizen (en yüksek depth'li) Base kamera; oyuncunun gördüğü görüntü odur.
    // Camera.main'e güvenilmez: sahnede MainCamera etiketli ama üstü başka kamerayla örtülen bir kamera olabilir.
    private static Camera FindDisplayCamera()
    {
        Camera best = null;
        foreach (Camera cam in FindObjectsByType<Camera>())
        {
            if (!cam.isActiveAndEnabled || cam.targetTexture != null) continue;
            if (cam.GetUniversalAdditionalCameraData().renderType != CameraRenderType.Base) continue;
            if (best == null || cam.depth > best.depth) best = cam;
        }
        return best != null ? best : Camera.main;
    }

    private void BuildInspectCamera()
    {
        var camGo = new GameObject("InspectCamera");
        camGo.transform.SetParent(mainCamera.transform, false);

        inspectCamera = camGo.AddComponent<Camera>();
        inspectCamera.orthographic = false;
        inspectCamera.fieldOfView = inspectFieldOfView;
        inspectCamera.nearClipPlane = 0.05f;
        inspectCamera.farClipPlane = inspectDistance * 6f;
        inspectCamera.cullingMask = 1 << inspectLayer;
        inspectCamera.enabled = false;

        UniversalAdditionalCameraData data = inspectCamera.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Overlay;
        data.renderPostProcessing = false;
        data.renderShadows = false;

        mainCameraData = mainCamera.GetUniversalAdditionalCameraData();
        if (mainCameraData.renderType != CameraRenderType.Base)
            Debug.LogWarning("[InspectionManager] Ana kamera Base tipinde değil; inceleme kamerası stack'e eklenemeyebilir.", this);
        mainCameraData.cameraStack.Add(inspectCamera);

        if (useInspectLight) inspectLight = CreateInspectLight(camGo.transform);
    }

    // Sol üstten vuran, menzili kısa tutulmuş nokta ışık; odadaki nesnelere neredeyse hiç ulaşmaz
    private Light CreateInspectLight(Transform cameraTransform)
    {
        var lightGo = new GameObject("InspectLight");
        lightGo.transform.SetParent(cameraTransform, false);
        lightGo.transform.localPosition = new Vector3(-0.4f, 0.5f, 0f) * inspectDistance;

        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = inspectDistance * 2.5f;
        light.color = lightColor;
        light.intensity = lightIntensity;
        light.shadows = LightShadows.None;
        light.cullingMask = 1 << inspectLayer;
        light.enabled = false;
        return light;
    }

    // Karartma: inceleme kamerasının önünde, kopyanın ARKASINDA duran ekran boyutu yarı saydam quad.
    // Kopya daha yakında olduğu için derinlik testiyle önde kalır. (Overlay kamerada uGUI canvas'ı
    // çizilmediği için canvas yerine mesh kullanılıyor.)
    private void BuildDim()
    {
        dimQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        dimQuad.name = "InspectDim";
        dimQuad.layer = inspectLayer;
        Destroy(dimQuad.GetComponent<Collider>());
        dimQuad.transform.SetParent(inspectCamera.transform, false);

        dimMaterialInstance = dimMaterial != null ? new Material(dimMaterial) : CreateDimMaterial();
        var mr = dimQuad.GetComponent<MeshRenderer>();
        mr.sharedMaterial = dimMaterialInstance;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        SetDimAlpha(0f);
        dimQuad.SetActive(false);
    }

    // Ekran oranı değişmiş olabilir; her açılışta ekranı tamamen kaplayacak şekilde boyutlandır
    private void FitDimToScreen()
    {
        float distance = inspectDistance * 4f;
        float height = 2f * distance * Mathf.Tan(inspectFieldOfView * 0.5f * Mathf.Deg2Rad) * 1.1f;
        dimQuad.transform.localPosition = new Vector3(0f, 0f, distance);
        dimQuad.transform.localRotation = Quaternion.identity;
        dimQuad.transform.localScale = new Vector3(height * inspectCamera.aspect, height, 1f);
    }

    private static Material CreateDimMaterial()
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "InspectDim (runtime)" };
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 0f);   // Alpha
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private void BuildUi()
    {
        // Üst arayüz: başlık, kapatma butonu ve arkadaki UI'a tıklanmasını engelleyen görünmez panel
        var hudGo = new GameObject("InspectHUD",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        hudGo.layer = 5; // UI
        hudGo.transform.SetParent(transform, false);
        hudCanvas = hudGo.GetComponent<Canvas>();
        hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        hudCanvas.sortingOrder = 500;
        UiKit.ConfigureScaler(hudGo.GetComponent<CanvasScaler>());
        hudGroup = hudGo.GetComponent<CanvasGroup>();

        Image blocker = CreateImage("InputBlocker", hudGo.transform, Color.clear);
        Stretch(blocker.rectTransform);

        // Alt ortada, yazıya göre genişleyen başlık kutusu (+ ipucu satırı)
        Image bar = UiKit.CreatePanel("TitleBar", hudGo.transform, UiKit.Panel, 26f);
        RectTransform barRect = bar.rectTransform;
        barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.anchoredPosition = new Vector2(0f, 44f);
        var column = bar.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 16, 18);
        column.spacing = 2f;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        var fitter = bar.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        titleBar = bar.gameObject;

        titleText = CreateText("Title", bar.transform, 42f, FontStyles.Bold);
        hintText = CreateText("Hint", bar.transform, 22f, FontStyles.Normal);
        hintText.color = UiKit.WithAlpha(UiKit.Accent, 0.85f);
        hintText.text = "Çevirmek için sürükle  ·  iki parmakla yakınlaştır";

        Button closeBtn = UiKit.CreateButton("CloseButton", hudGo.transform, new Vector2(88f, 88f), 44f, Close,
            UiKit.Close, null, 0f, UiKit.Panel);
        RectTransform closeRect = (RectTransform)closeBtn.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(0.5f, 0.5f);
        closeRect.anchoredPosition = new Vector2(-40f - 44f, -36f - 44f);
        closeButton = closeBtn.gameObject;

        hudGo.SetActive(false);
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private static Image CreateImage(string objName, Transform parent, Color color)
    {
        var go = new GameObject(objName, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    private TMP_Text CreateText(string objName, Transform parent, float size, FontStyles style)
    {
        var go = new GameObject(objName, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
