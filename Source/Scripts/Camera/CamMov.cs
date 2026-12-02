using System.Collections;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CamMov : MonoBehaviour
{
    [Header("Hedef Transform (Oda / Dünya Pivotu)")]
    [Tooltip("Döndürülecek oda veya dünya pivot nesnesi. Boş bırakılırsa bu scriptin bağlı olduğu nesne kullanılır.")]
    public Transform targetTransform;

    [Header("Dönüş Ayarları")]
    [Tooltip("90 derecelik dönüşün tamamlanma süresi (saniye)")]
    [Range(0.05f, 2f)]
    public float rotationDuration = 0.4f;

    [Tooltip("Dönüş hızlanma ve yavaşlama eğrisi")]
    public AnimationCurve rotationCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Tooltip("Dönüş yönünü tersine çevir (Sağa basınca sağdaki yüzün öne gelmesi için)")]
    public bool invertDirection = false;

    [Tooltip("Dönüş esnasında yeni tıklamaları engelle")]
    public bool blockInputDuringRotation = true;

    [Header("Dönüş Merkezi")]
    [Tooltip("Odanın ortasına koyulan boş bir nesne. Dönüş her zaman bu noktanın etrafında yapılır; kamera açısı/konumu değişse de oda yerinde kalır. Boş bırakılırsa kameranın baktığı nokta (zemin yüksekliğinde) kullanılır.")]
    public Transform rotationCenter;

    [Tooltip("Dönüş Merkezi boşsa: kameranın bakış ışınının kesiştiği zeminin Y yüksekliği.")]
    public float floorHeight = 0f;

    [Header("Klavye Kontrolleri (Opsiyonel)")]
    [Tooltip("A/D veya Sol/Sağ yön tuşlarıyla dönüş yapılabilir.")]
    public bool enableKeyboardShortcuts = true;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onRotationStart;
    public UnityEvent onRotationComplete;

    private Coroutine currentRotationCoroutine;
    private bool isRotating = false;
    private float remainingAngle = 0f;

    public bool IsRotating => isRotating;

    private void Awake()
    {
        if (targetTransform == null)
        {
            targetTransform = transform;
        }
    }

    private void Update()
    {
        if (!enableKeyboardShortcuts) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
            {
                RotateLeft();
            }
            else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
            {
                RotateRight();
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            RotateLeft();
        }
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
        {
            RotateRight();
        }
#endif
    }

    /// <summary>
    /// Dünyayı / Odayı 90 derece sola döndürür (UI Butonu için).
    /// </summary>
    public void RotateLeft()
    {
        float step = invertDirection ? -90f : 90f;
        RotateAngle(step);
    }

    /// <summary>
    /// Dünyayı / Odayı 90 derece sağa döndürür (UI Butonu için).
    /// </summary>
    public void RotateRight()
    {
        float step = invertDirection ? 90f : -90f;
        RotateAngle(step);
    }

    /// <summary>
    /// Belirtilen açı kadar Y ekseninde döndürür.
    /// </summary>
    public void RotateAngle(float angle)
    {
        if (isRotating && blockInputDuringRotation)
            return;

        // Bir nesne incelenirken oda dönmesin
        if (InspectionManager.IsInspecting)
            return;

        // Yarıda kalan dönüş varsa, kalan açıyı yeni dönüşe ekle
        if (currentRotationCoroutine != null)
        {
            StopCoroutine(currentRotationCoroutine);
            angle += remainingAngle;
        }

        currentRotationCoroutine = StartCoroutine(SmoothRotateRoutine(GetRotationCenter(), angle));
    }

    /// <summary>
    /// Dönüşün yapılacağı dünya noktası. Mutlak açı yerine bu nokta etrafında göreli dönüş yapıldığı için
    /// pivotun konumu veya kameranın açısı değişse bile görüntü kaymaz.
    /// </summary>
    private Vector3 GetRotationCenter()
    {
        if (rotationCenter != null)
            return rotationCenter.position;

        Camera cam = targetTransform.GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main;

        if (cam != null)
        {
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            Plane floor = new Plane(Vector3.up, new Vector3(0f, floorHeight, 0f));
            if (floor.Raycast(ray, out float distance))
                return ray.GetPoint(distance);
        }

        return targetTransform.position;
    }

    private IEnumerator SmoothRotateRoutine(Vector3 center, float angle)
    {
        isRotating = true;
        onRotationStart?.Invoke();

        Vector3 startPosition = targetTransform.position;
        Quaternion startRotation = targetTransform.rotation;
        remainingAngle = angle;

        float elapsed = 0f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / rotationDuration);
            float appliedAngle = angle * rotationCurve.Evaluate(progress);

            ApplyOrbit(center, startPosition, startRotation, appliedAngle);
            remainingAngle = angle - appliedAngle;
            yield return null;
        }

        ApplyOrbit(center, startPosition, startRotation, angle);
        remainingAngle = 0f;
        isRotating = false;
        currentRotationCoroutine = null;
        onRotationComplete?.Invoke();
    }

    // Başlangıç pozunu, merkezden geçen dünya Y ekseni etrafında 'angle' kadar döndürür
    private void ApplyOrbit(Vector3 center, Vector3 startPosition, Quaternion startRotation, float angle)
    {
        Quaternion q = Quaternion.AngleAxis(angle, Vector3.up);
        targetTransform.SetPositionAndRotation(center + q * (startPosition - center), q * startRotation);
    }

    // Duvar gizleme artık WallHider + HideableWall tarafından yapılıyor
}

