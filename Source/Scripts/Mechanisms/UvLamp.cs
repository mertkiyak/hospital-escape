using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

/// <summary>
/// Duvar lambası → UV lambası (Scene06 eczane). Odadan lambaya tıklamak kamerayı lambanın yakın planına
/// (<see cref="focusView"/>) götürür; varınca difüzör kapağı aşağı açılır, içindeki sarı ampul görünür. Görünüşten
/// çıkınca kapak kapanır. Envanterden fener (<see cref="toolItemId"/>) lambaya bırakılınca: eski ampul sökülüp
/// düşer, fenerin kopyası lambanın önünde belirir, başından UV ampulü çıkar, havada dönüp duya vidalanır, fener
/// kaybolur, kapak kapanır ve lamba mor yanar (difüzör, ampul, kısa menzilli mor ışık ve lambanın odaya düşen
/// ışıkları, <see cref="roomLights"/>, <see cref="roomUvColor"/>'a döner). Ardından kamera duvara (<see cref="wallView"/>) geçer ve UV mürekkebiyle çizilmiş semboller
/// (<see cref="symbols"/>, HospitalEscape/UvMurekkep) belirir.
/// Durum <see cref="PuzzleMemory"/>'de; odaya dönünce lamba mor, semboller görünür. Fener envanterde kalır
/// (<see cref="consumeTool"/>).
/// Kurulum: Hospital Escape > Bulmaca > Seçili Lambayı UV Lambası Yap (UvLampBuilder). Kökte tıklama/bırakma için
/// katı bir BoxCollider olmalı. Ampullerin pivotu vida dibinde, ekseni yerel +Z (lambanın dışına doğru).
/// </summary>
[DisallowMultipleComponent]
public class UvLamp : Interactable, IItemDropTarget, IBusyMechanism
{
    [Header("Fener")]
    [Tooltip("Lambaya bırakılınca UV ampulünü veren eşya (Pickup.itemId).")]
    public string toolItemId = "fener";

    [Tooltip("Açıksa fener kullanıldıktan sonra envanterden silinir; kapalıysa envanterde kalır.")]
    public bool consumeTool = false;

    [Tooltip("Fenerin ucunun (camın) baktığı yerel eksen. Tool_Flashlight_01: +Y.")]
    public Vector3 toolHeadAxis = Vector3.up;

    [Tooltip("Fenerin ucunun duydan uzaklığı (lambanın yerel uzayında, metre). Yandan gelir ki yakın planda fener " +
             "boyuna görünsün ve ampulün çıkışını örtmesin (yerel -X: odadan bakınca sağ).")]
    public Vector3 toolHeadOffset = new Vector3(-0.22f, -0.04f, 0.14f);

    [Header("Görünüşler")]
    [Tooltip("Lambanın yakın planı. Geri alanı tıklamanın yapıldığı oda görünüşüne ayarlanır.")]
    public CameraView focusView;

    [Tooltip("Lamba mor yandıktan sonra sembolleri gösteren duvar görünüşü.")]
    public CameraView wallView;

    [Header("Parçalar")]
    [Tooltip("Difüzör kapağının menteşesi (yerel X ekseninde döner).")]
    public Transform coverHinge;

    [Tooltip("Kapağın açık açısı (derece, yerel X). Artı: kapak öne/aşağı.")]
    public float coverOpenAngle = 90f;

    public Renderer diffuser;

    [Tooltip("Lambadaki eski (sarı) ampul.")]
    public Transform oldBulb;

    [Tooltip("Fenerden gelen UV ampulü (başta pasif).")]
    public Transform uvBulb;

    [Tooltip("Takılı ampulün vida dibinin yerel konumu.")]
    public Vector3 bulbSeat = new Vector3(0f, 0f, 0.022f);

    [Tooltip("Ampul malzemelerinden camın sırası (LowPolyUvLampParts: Dip 0, Cam 1).")]
    public int bulbGlassIndex = 1;

    [Tooltip("Mor ışık (başta kapalı). Şiddeti Inspector'daki değerdir.")]
    public Light uvLight;

    [Tooltip("UV mürekkebiyle çizilmiş semboller (HospitalEscape/UvMurekkep malzemesi).")]
    public Renderer[] symbols;

    [Header("Renkler")]
    public Color warmGlow = new Color(1f, 0.82f, 0.4f);
    public float warmIntensity = 1.2f;
    public Color uvGlow = new Color(0.55f, 0.2f, 1f);

    [Tooltip("Lambanın odaya düşen ışıkları (ör. sarı Point Light). UV ampul takılınca rengi roomUvColor'a döner.")]
    public Light[] roomLights;

    public Color roomUvColor = new Color(0.62f, 0.38f, 1f);

    [Tooltip("UV yanarken difüzörün rengi (sarı dokusu beyaza çevrilip bununla boyanır).")]
    public Color diffuserUvColor = new Color(0.72f, 0.55f, 1f);
    public float uvIntensity = 1.4f;

    [Tooltip("Sembollerin UV ışığı menzili (metre); uzaktaki çizgiler sönükleşir.")]
    public float symbolRange = 3f;

    [Header("Süreler")]
    public float coverDuration = 0.5f;
    public float unscrewDuration = 0.8f;
    public float flightDuration = 0.9f;
    public float screwDuration = 0.9f;
    public float revealDuration = 2.5f;

    [Header("Ses (Opsiyonel)")]
    public AudioClip coverSound;
    public AudioClip unscrewSound;
    public AudioClip screwSound;
    public AudioClip powerOnSound;

    [Header("Olaylar (Opsiyonel)")]
    [Tooltip("Lamba mor yanıp semboller göründüğünde.")]
    public UnityEvent onActivated;

    [Tooltip("Odaya dönüldüğünde lamba zaten mor yanıyorsa.")]
    public UnityEvent onRestored;

    public bool IsActivated { get; private set; }
    public bool IsBusy { get; private set; }
    public bool IsCoverOpen { get; private set; }

    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int RevealId = Shader.PropertyToID("_Reveal");
    private static readonly int UvPosId = Shader.PropertyToID("_UvPos");
    private static readonly int UvRangeId = Shader.PropertyToID("_UvRange");

    private string memoryKey;
    private MaterialPropertyBlock block;
    private Quaternion coverClosed;
    private Coroutine coverRoutine;
    private float lightIntensity;
    private bool lightOn;
    private bool autoOpened;
    private Color[] roomColors;
    private Texture diffuserTexture;
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public override bool CanInteract => base.CanInteract && !IsBusy;

    private void Awake()
    {
        memoryKey = PuzzleMemory.KeyOf(this);
        block = new MaterialPropertyBlock();
        if (coverHinge != null) coverClosed = coverHinge.localRotation;
        if (uvLight != null)
        {
            lightIntensity = uvLight.intensity;
            uvLight.enabled = false;
        }
        if (roomLights != null)
        {
            roomColors = new Color[roomLights.Length];
            for (int i = 0; i < roomLights.Length; i++)
                if (roomLights[i] != null) roomColors[i] = roomLights[i].color;
        }

        if (uvBulb != null) uvBulb.gameObject.SetActive(false);
        SetBulbGlow(oldBulb, warmGlow * warmIntensity);
        SetDiffuserGlow(warmGlow * (warmIntensity * 0.5f));
        SetReveal(0f);

        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length > 0 && state[0] == 1)
        {
            IsActivated = true;
            if (oldBulb != null) oldBulb.gameObject.SetActive(false);
            if (uvBulb != null)
            {
                uvBulb.gameObject.SetActive(true);
                uvBulb.localPosition = bulbSeat;
                uvBulb.localRotation = Quaternion.identity;
            }
            PowerUv(1f);
            SetReveal(1f);
        }
    }

    private void Start()
    {
        if (IsActivated) onRestored?.Invoke();
    }

    private void Update()
    {
        if (IsActivated || IsBusy || coverHinge == null) return;
        CameraRig rig = CameraRig.Instance;
        if (rig == null) return;

        // Yakın plana varınca kapak bir kez açılır (sonra tıklamayla açılıp kapanabilir), görünüşten çıkınca kapanır
        if (rig.Current == focusView)
        {
            if (!autoOpened && rig.HasArrived(focusView))
            {
                autoOpened = true;
                SetCover(true);
            }
        }
        else
        {
            autoOpened = false;
            if (IsCoverOpen) SetCover(false);
        }
    }

    private void LateUpdate()
    {
        // Duvar gizlenince (HideableWall difüzörü kapatır / gölgeye çevirir) mor ışık da odayı aydınlatmasın
        if (uvLight == null || !lightOn) return;
        bool wallVisible = diffuser == null || (diffuser.enabled && diffuser.shadowCastingMode != ShadowCastingMode.ShadowsOnly);
        uvLight.enabled = wallVisible;
    }

    // ---------------------------------------------------------------- Tıklama

    public override void Interact()
    {
        CameraRig rig = CameraRig.Instance;
        if (rig == null) return;

        // Yakın plandayken tıklamak kapağı açıp kapatır
        if (!IsActivated && rig.Current == focusView)
        {
            SetCover(!IsCoverOpen);
            return;
        }

        CameraView target = IsActivated && wallView != null ? wallView : focusView;
        if (target == null || rig.Current == target) return;
        RememberOrigin(rig.Current);
        rig.GoTo(target);
    }

    // Odak görünüşlerinin Geri'si oyuncunun tıkladığı oda görünüşü olur
    private void RememberOrigin(CameraView current)
    {
        if (current == null || current.IsFocusView) return;
        if (focusView != null) focusView.back = current;
        if (wallView != null) wallView.back = current;
    }

    // ---------------------------------------------------------------- IItemDropTarget

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsActivated && !IsBusy && item != null && item.Source != null && item.Id == toolItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;
        Transform tool = MakeToolCopy(item.Source.VisualRoot);
        if (consumeTool) Inventory.Instance.Remove(item);

        IsBusy = true;
        IsActivated = true;
        PuzzleMemory.Save(memoryKey, new[] { 1 });
        StartCoroutine(InstallSequence(tool));
    }

    // ---------------------------------------------------------------- Ana akış

    private IEnumerator InstallSequence(Transform tool)
    {
        CameraRig rig = CameraRig.Instance;
        if (focusView != null && rig != null && rig.Current != focusView)
        {
            RememberOrigin(rig.Current);
            yield return MoveCamera(rig, focusView);
        }

        if (!IsCoverOpen)
        {
            SetCover(true);
            yield return new WaitForSeconds(coverDuration + 0.1f);
        }

        // 1. Eski ampul söner, sökülür ve aşağı düşüp kaybolur
        if (oldBulb != null && oldBulb.gameObject.activeSelf)
        {
            yield return Flicker(k => SetBulbGlow(oldBulb, warmGlow * (warmIntensity * k)), false);
            SetDiffuserGlow(Color.black);
            Play(unscrewSound);
            Vector3 seat = oldBulb.localPosition;
            Vector3 outPos = seat + Vector3.forward * 0.035f;
            yield return Tween(unscrewDuration, t =>
            {
                float e = Smooth(t);
                oldBulb.localPosition = Vector3.Lerp(seat, outPos, e);
                oldBulb.localRotation = Quaternion.AngleAxis(-720f * e, Vector3.forward);
            });
            Vector3 scale = oldBulb.localScale;
            yield return Tween(0.45f, t =>
            {
                oldBulb.localPosition = outPos + new Vector3(0f, -0.3f * t * t, 0.04f * t);
                oldBulb.localRotation = Quaternion.AngleAxis(-720f, Vector3.forward) * Quaternion.AngleAxis(140f * t, Vector3.right);
                oldBulb.localScale = scale * (1f - t * t);
            });
            oldBulb.gameObject.SetActive(false);
            oldBulb.localScale = scale;
        }

        // 2. Fener lambanın önünde, ucu duya dönük belirir; başı çevrilip açılır
        Vector3 socket = bulbSeat;
        Vector3 head = socket + toolHeadOffset;
        Vector3 dir = (socket - head).normalized;
        Quaternion toolRot = Quaternion.FromToRotation(toolHeadAxis.normalized, dir);
        Vector3 toolScale = tool.localScale;
        float headDist = HeadDistance(tool, toolHeadAxis.normalized);
        tool.localRotation = toolRot;
        tool.localPosition = head - toolRot * (toolHeadAxis.normalized * headDist);
        tool.localScale = Vector3.zero;
        tool.gameObject.SetActive(true);
        yield return Tween(0.35f, t => tool.localScale = toolScale * Smooth(t));
        yield return Tween(0.4f, t => tool.localRotation = Quaternion.AngleAxis(-120f * Smooth(t), dir) * toolRot);

        // 3. UV ampulü fenerin başından çıkar (camı önde), havada döner, duyun önüne gelir
        if (uvBulb != null)
        {
            Vector3 bulbScale = uvBulb.localScale;
            Quaternion outRot = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 inHead = head - dir * 0.03f;
            Vector3 outHead = head + dir * 0.03f;
            uvBulb.localPosition = inHead;
            uvBulb.localRotation = outRot;
            uvBulb.localScale = bulbScale * 0.4f;
            uvBulb.gameObject.SetActive(true);
            SetBulbGlow(uvBulb, uvGlow * 0.6f);
            yield return Tween(0.45f, t =>
            {
                float e = Smooth(t);
                uvBulb.localPosition = Vector3.Lerp(inHead, outHead, e);
                uvBulb.localScale = bulbScale * Mathf.Lerp(0.4f, 1f, e);
            });
            SetBulbGlow(uvBulb, Color.black);

            Vector3 front = socket + Vector3.forward * 0.045f;
            Vector3 lift = new Vector3(0f, 0.06f, 0.08f);
            yield return Tween(flightDuration, t =>
            {
                float e = Smooth(t);
                uvBulb.localPosition = Vector3.Lerp(outHead, front, e) + lift * Mathf.Sin(e * Mathf.PI);
                uvBulb.localRotation = Quaternion.Slerp(outRot, Quaternion.identity, e);
            });

            // 4. Duya vidalanır
            Play(screwSound);
            yield return Tween(screwDuration, t =>
            {
                float e = Smooth(t);
                uvBulb.localPosition = Vector3.Lerp(front, socket, e);
                uvBulb.localRotation = Quaternion.AngleAxis(720f * e, Vector3.forward);
            });
            uvBulb.localPosition = socket;
            uvBulb.localRotation = Quaternion.identity;
        }

        // 5. Fener küçülüp kaybolur (asıl eşya envanterde)
        yield return Tween(0.35f, t => tool.localScale = toolScale * (1f - t * t));
        Destroy(tool.gameObject);

        // 6. Ampul bir an titreyip mor yanar, kapak kapanır
        Play(powerOnSound);
        yield return Flicker(PowerUv, true);
        PowerUv(1f);
        yield return new WaitForSeconds(0.3f);
        SetCover(false);
        yield return new WaitForSeconds(coverDuration + 0.3f);

        // 7. Duvara bakılır, semboller belirir
        if (wallView != null && rig != null)
        {
            if (focusView != null && focusView.back != null) wallView.back = focusView.back;
            yield return MoveCamera(rig, wallView);
        }
        yield return Tween(revealDuration, t =>
        {
            float flicker = t < 0.6f ? (Random.value < 0.25f ? 0.3f : 1f) : 1f;
            SetReveal(Smooth(t) * flicker);
        });
        SetReveal(1f);

        IsBusy = false;
        Sfx.Solved();
        onActivated?.Invoke();
    }

    // GoTo geçiş sürerken (ya da inceleme açıkken) reddedilir; kabul edilene kadar dene, sonra varmasını bekle
    private static IEnumerator MoveCamera(CameraRig rig, CameraView view)
    {
        for (float t = 0f; t < 5f && rig.Current != view; t += Time.deltaTime)
        {
            rig.GoTo(view);
            if (rig.Current != view) yield return null;
        }
        for (float t = 0f; t < 3f && !rig.HasArrived(view); t += Time.deltaTime) yield return null;
    }

    // ---------------------------------------------------------------- Kapak

    private void SetCover(bool open)
    {
        if (coverHinge == null || open == IsCoverOpen) return;
        IsCoverOpen = open;
        Play(coverSound);
        if (coverRoutine != null) StopCoroutine(coverRoutine);
        coverRoutine = StartCoroutine(CoverRoutine(open));
    }

    private IEnumerator CoverRoutine(bool open)
    {
        Quaternion from = coverHinge.localRotation;
        Quaternion to = open ? coverClosed * Quaternion.AngleAxis(coverOpenAngle, Vector3.right) : coverClosed;
        yield return Tween(coverDuration, t =>
        {
            // Açılırken sonda hafif sekme, kapanırken yumuşak
            float e = open ? EaseOutBack(t) : Smooth(t);
            coverHinge.localRotation = Quaternion.SlerpUnclamped(from, to, e);
        });
        coverHinge.localRotation = to;
        coverRoutine = null;
    }

    // ---------------------------------------------------------------- Işık

    /// <summary>0: sönük, 1: tam mor.</summary>
    private void PowerUv(float k)
    {
        lightOn = k > 0.01f;
        if (uvLight != null)
        {
            uvLight.intensity = lightIntensity * k;
            uvLight.enabled = lightOn;
        }
        SetBulbGlow(uvBulb, uvGlow * (uvIntensity * k));
        SetDiffuserGlow(uvGlow * (uvIntensity * 0.6f * k));
        SetDiffuserTint(k);
        if (roomLights != null && roomColors != null)
            for (int i = 0; i < roomLights.Length; i++)
                if (roomLights[i] != null) roomLights[i].color = Color.Lerp(roomColors[i], roomUvColor, k);
    }

    // Floresan gibi birkaç kez kesik kesik yanar (on) ya da söner (!on); step 0..1 şiddeti uygular
    private IEnumerator Flicker(System.Action<float> step, bool on)
    {
        float[] pattern = on ? new[] { 1f, 0f, 0.6f, 0f, 1f, 0.2f } : new[] { 0.3f, 1f, 0f, 0.6f, 0f };
        foreach (float k in pattern)
        {
            step(k);
            yield return new WaitForSeconds(Random.Range(0.04f, 0.11f));
        }
        step(on ? 1f : 0f);
    }

    private void SetBulbGlow(Transform bulb, Color emission)
    {
        if (bulb == null) return;
        Renderer r = bulb.GetComponent<Renderer>();
        if (r == null) return;
        int index = Mathf.Clamp(bulbGlassIndex, 0, r.sharedMaterials.Length - 1);
        r.GetPropertyBlock(block, index);
        block.SetColor(EmissionId, emission);
        r.SetPropertyBlock(block, index);
    }

    // Difüzörün dokusu sarı; UV yanarken doku beyaza, rengi diffuserUvColor'a döner ki lamba mor görünsün
    private void SetDiffuserTint(float k)
    {
        if (diffuser == null) return;
        if (diffuserTexture == null && diffuser.sharedMaterial != null && diffuser.sharedMaterial.HasProperty(BaseMapId))
            diffuserTexture = diffuser.sharedMaterial.GetTexture(BaseMapId);
        diffuser.GetPropertyBlock(block);
        bool uv = k > 0.01f;
        Texture tex = uv ? Texture2D.whiteTexture : diffuserTexture;
        if (tex != null) block.SetTexture(BaseMapId, tex);
        block.SetColor(BaseColorId, uv ? Color.Lerp(Color.white, diffuserUvColor, k) : Color.white);
        diffuser.SetPropertyBlock(block);
    }

    private void SetDiffuserGlow(Color emission)
    {
        if (diffuser == null) return;
        diffuser.GetPropertyBlock(block);
        block.SetColor(EmissionId, emission);
        diffuser.SetPropertyBlock(block);
    }

    private void SetReveal(float k)
    {
        if (symbols == null) return;
        Vector3 pos = uvLight != null ? uvLight.transform.position : transform.position;
        foreach (Renderer r in symbols)
        {
            if (r == null) continue;
            r.GetPropertyBlock(block);
            block.SetFloat(RevealId, k);
            block.SetVector(UvPosId, pos);
            block.SetFloat(UvRangeId, symbolRange);
            r.SetPropertyBlock(block);
        }
    }

    // ---------------------------------------------------------------- Fenerin kopyası

    private Transform MakeToolCopy(Transform source)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject, transform, false);
        copy.name = "Fener_Kopya";
        foreach (MonoBehaviour mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in copy.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
        Transform t = copy.transform;
        Vector3 parentScale = transform.lossyScale;
        t.localScale = new Vector3(worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
        copy.SetActive(false);
        return t;
    }

    // Kopyanın pivotundan ucuna (eksen boyunca en uzak nokta) uzaklık, kopyanın yerel ölçeğinde
    private static float HeadDistance(Transform tool, Vector3 axis)
    {
        float max = 0f;
        foreach (MeshFilter mf in tool.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds b = mf.sharedMesh.bounds;
            Matrix4x4 m = tool.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
                max = Mathf.Max(max, Vector3.Dot(p, axis));
            }
        }
        return max;
    }

    // ---------------------------------------------------------------- Yardımcılar

    private void Play(AudioClip clip)
    {
        if (clip != null) Sfx.Play(clip, transform.position);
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

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.4f, c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.6f, 0.3f, 1f);
        Gizmos.DrawWireSphere(bulbSeat, 0.01f);
        Gizmos.DrawLine(bulbSeat, bulbSeat + toolHeadOffset);
    }
}
