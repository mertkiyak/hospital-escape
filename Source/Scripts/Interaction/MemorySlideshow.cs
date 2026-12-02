using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Lazarus monitöründe (Scene09, <c>Ekran_Dalga</c>'nın önünde) dönen hafıza kareleri.
/// Odadan ekrana tıklamak <see cref="focusView"/>'e götürür (görünüşün <c>back</c>'i tıklanan oda görünüşü olur).
/// Kamera odağa yönelince ekran parazitsiz, doğrudan kareyle açılır; kareler kendiliğinden döner (<see cref="slideDuration"/>); oyuncu ekrandaki
/// ◄ ► tuşlarıyla (<see cref="MemorySlideButton"/>), A/D/yön tuşlarıyla ya da parmağıyla/fareyle sağa sola
/// sürükleyerek gezer. Sürüklerken iki kare ekranın kenarında kırpılarak birlikte kayar (shader
/// <c>HospitalEscape/AniEkrani</c>). Odaktan çıkınca ekran kapanır, altındaki beyin dalgası görünür.
/// Kareler <c>Tools/generate_memory_slides.py</c> ile üretilir (<c>Assets/Textures/Anilar/</c>).
/// <see cref="locked"/> açıksa (ör. kadran bulmacası bağlanınca) <see cref="Unlock"/> çağrılana kadar ekran
/// dalgayı gösterir ve tıklanmaz. Bütün kareler bir kez görülünce <see cref="onAllSeen"/> (kalıcı, PuzzleMemory).
/// </summary>
[DisallowMultipleComponent]
public class MemorySlideshow : Interactable
{
    [Serializable]
    public struct Slide
    {
        public Texture2D image;
        [Tooltip("Opsiyonel: kare gelince çalınacak ses (ör. son karede Kessler'in sesi).")]
        public AudioClip voice;
        [Tooltip("Kare gelince ekran beyaz parlar (03:17).")]
        public bool flash;
        [Tooltip("Bu karenin ekranda kalma süresi (sn). 0 = varsayılan.")]
        [Min(0f)] public float duration;
    }

    [Header("Kareler")]
    public Slide[] slides = new Slide[0];

    [Header("Görünüş")]
    [Tooltip("Ekrana önden bakan odak görünüşü.")]
    public CameraView focusView;

    [Tooltip("Açıksa Unlock() çağrılana kadar ekran tıklanmaz ve dalgayı gösterir.")]
    public bool locked;

    [Header("Zamanlama")]
    [Tooltip("Bir karenin ekranda kalma süresi (sn); sonra kendiliğinden sonrakine geçer.")]
    [Min(1f)] public float slideDuration = 7f;

    [Tooltip("Oyuncu kaydırdıktan sonra otomatik dönüşün yeniden başlaması için beklenen süre (sn).")]
    [Min(0f)] public float resumeAfterInput = 10f;

    [Tooltip("Kareden kareye kayma süresi (sn).")]
    [Min(0.05f)] public float transitionTime = 0.55f;

    [Tooltip("Parmak bırakılınca sonraki kareye geçmek için ekran genişliğinin bu oranı kadar sürüklenmeli.")]
    [Range(0.05f, 0.5f)] public float swipeThreshold = 0.18f;

    [Header("Parçalar (kurulumda atanır)")]
    public Renderer screen;
    [Tooltip("Kare göstergesi (● ○ ○ ...).")]
    public TextMeshPro dots;
    [Tooltip("Ekran açıkken görünen ◄ ► tuşları ve gösterge.")]
    public GameObject overlay;
    public AudioSource voiceSource;
    private SfxHandle voiceSound;

    [Header("Olaylar")]
    public UnityEvent onAllSeen;

    public bool IsOn { get; private set; }
    public int Index => Mod(Mathf.RoundToInt(target), slides.Length);

    private static readonly int TexAId = Shader.PropertyToID("_TexA");
    private static readonly int TexBId = Shader.PropertyToID("_TexB");
    private static readonly int SplitId = Shader.PropertyToID("_Split");
    private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");
    private static readonly int StaticId = Shader.PropertyToID("_Static");

    private MaterialPropertyBlock block;
    private float pos;          // sürekli kare konumu (2.3 = 3. karenin %30'u kaymış)
    private float target;       // varılacak kare (tam sayı, döngü için sınırsız)
    private float velocity;
    private float timer;        // şu anki karede geçen süre
    private float idleUntil;    // bu zamana kadar otomatik dönüş yok
    private float brightness = 1f;
    private float noise;
    private Coroutine powerRoutine;

    private bool pressing, dragging;
    private Vector2 pressPos;
    private float pressSlidePos;
    private float lastDragX, lastDragTime, dragVelocity;

    private int lastShown = -1;
    private bool[] seen;
    private bool allSeen;
    private string memoryKey;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (screen == null) screen = GetComponent<Renderer>();
        memoryKey = PuzzleMemory.KeyOf(this);
        seen = new bool[slides.Length];
        if (PuzzleMemory.TryLoad(memoryKey, out int[] state) && state.Length >= 2)
        {
            allSeen = state[0] == 1;
            if (state[1] == 1) locked = false;
        }
        SetOnInstant(false);
    }

    /// <summary>Kilidi açar (ör. kadran bulmacası çözülünce). Kalıcıdır.</summary>
    public void Unlock()
    {
        locked = false;
        Save();
    }

    /// <summary>
    /// Kilidi açar ve kısa bir beklemeden sonra kamerayı ekrana götürür (konsol düğmesine basılınca). Geri tuşu,
    /// gelinen odak görünüşünün oda görünüşüne döner.
    /// </summary>
    public void UnlockAndShow()
    {
        Unlock();
        StartCoroutine(ShowAfter(0.8f));
    }

    private IEnumerator ShowAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        CameraRig rig = CameraRig.Instance;
        if (rig == null || focusView == null || rig.Current == focusView) yield break;
        CameraView cur = rig.Current;
        if (cur != null) focusView.back = cur.IsFocusView && cur.back != null ? cur.back : cur;
        rig.GoToThen(focusView, null);
    }

    public override bool CanInteract => base.CanInteract && !locked && slides.Length > 0 && !InFocus;

    public override void Interact()
    {
        CameraRig rig = CameraRig.Instance;
        if (rig == null || focusView == null) return;
        // geri tuşu tıklanan oda görünüşüne dönsün
        if (rig.Current != null && !rig.Current.IsFocusView) focusView.back = rig.Current;
        rig.GoTo(focusView);
    }

    public void Next() => Step(1);
    public void Previous() => Step(-1);

    private bool InFocus => CameraRig.Instance != null && focusView != null && CameraRig.Instance.Current == focusView;

    private void Step(int dir)
    {
        if (!IsOn) return;
        target = Mathf.Round(target) + dir;
        idleUntil = Time.time + resumeAfterInput;
        timer = 0f;
    }

    private void Update()
    {
        // Kamera ekrana yönelir yönelmez kareler görünür (dalga/parazit girişi yok)
        bool want = InFocus && !locked && slides.Length > 0;
        if (want != IsOn && powerRoutine == null)
        {
            if (want) PowerOn();
            else powerRoutine = StartCoroutine(PowerOff());
        }
        if (!IsOn) return;

        HandleKeyboard();
        HandlePointer();

        if (!dragging)
        {
            pos = Mathf.SmoothDamp(pos, target, ref velocity, transitionTime * 0.35f);
            if (Mathf.Abs(pos - target) < 0.0005f) pos = target;

            timer += Time.deltaTime;
            Slide cur = slides[Index];
            float dur = cur.duration > 0f ? cur.duration : slideDuration;
            if (timer >= dur && Time.time >= idleUntil && !pressing)
            {
                target = Mathf.Round(target) + 1;
                timer = 0f;
            }
        }

        OnSlideChanged();
        brightness = Mathf.MoveTowards(brightness, 1f, Time.deltaTime * 1.4f);
        Apply();
    }

    private void HandleKeyboard()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || InspectionManager.IsInspecting || GameUI.BlocksInput) return;
        if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Previous();
        else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Next();
    }

    // Parmakla/fareyle sürükleme: ekran nereden tutulursa tutulsun (odaktayken), kare parmağı izler.
    private void HandlePointer()
    {
        Pointer p = Pointer.current;
        if (p == null) return;
        Vector2 cur = p.position.ReadValue();

        if (p.press.wasPressedThisFrame)
        {
            pressing = !InspectionManager.IsInspecting && !ArchiveCardViewer.IsOpen && !PhotoAlbum.IsOpen && !GameUI.BlocksInput && !OverUi(cur);
            dragging = false;
            pressPos = cur;
            pressSlidePos = pos;
            lastDragX = cur.x;
            lastDragTime = Time.unscaledTime;
            dragVelocity = 0f;
            return;
        }
        if (!pressing) return;

        float width = ScreenPixelWidth();
        if (p.press.isPressed)
        {
            if (!dragging && Mathf.Abs(cur.x - pressPos.x) > InteractionController.TapSlop(12f))
            {
                dragging = true;
                pressSlidePos = pos;
                pressPos = cur;
            }
            if (dragging)
            {
                pos = pressSlidePos - (cur.x - pressPos.x) / width;
                float dt = Time.unscaledTime - lastDragTime;
                if (dt > 0.0001f) dragVelocity = Mathf.Lerp(dragVelocity, (cur.x - lastDragX) / width / dt, 0.5f);
                lastDragX = cur.x;
                lastDragTime = Time.unscaledTime;
                idleUntil = Time.time + resumeAfterInput;
            }
            return;
        }

        // bırakıldı
        pressing = false;
        if (!dragging) return;
        dragging = false;
        float moved = pos - pressSlidePos;
        float baseSlide = Mathf.Round(pressSlidePos);
        if (moved > swipeThreshold || dragVelocity < -1.2f) target = baseSlide + 1;
        else if (moved < -swipeThreshold || dragVelocity > 1.2f) target = baseSlide - 1;
        else target = baseSlide;
        velocity = 0f;
        timer = 0f;
        idleUntil = Time.time + resumeAfterInput;
    }

    private float ScreenPixelWidth()
    {
        Camera cam = Camera.main;
        if (CameraRig.Instance != null) cam = CameraRig.Instance.GetComponent<Camera>();
        if (cam == null) return Screen.width * 0.6f;
        Transform t = screen.transform;
        Vector3 a = cam.WorldToScreenPoint(t.TransformPoint(new Vector3(-0.5f, 0f, 0f)));
        Vector3 b = cam.WorldToScreenPoint(t.TransformPoint(new Vector3(0.5f, 0f, 0f)));
        return Mathf.Max(50f, Mathf.Abs(b.x - a.x));
    }

    private static bool OverUi(Vector2 screenPos)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        var hits = new System.Collections.Generic.List<RaycastResult>();
        es.RaycastAll(new PointerEventData(es) { position = screenPos }, hits);
        return hits.Count > 0;
    }

    private void OnSlideChanged()
    {
        int shown = Index;
        if (shown == lastShown) return;
        lastShown = shown;
        Slide s = slides[shown];
        if (s.flash) brightness = 3.2f;
        // Ses kaynağı atanmamışsa ses sistemi çalar
        voiceSound.Stop();
        if (voiceSource != null)
        {
            voiceSource.Stop();
            if (s.voice != null) voiceSource.PlayOneShot(s.voice, Sfx.CategoryVolume(SoundCategory.Efekt));
        }
        else if (s.voice != null) voiceSound = Sfx.Play2D(s.voice);
        UpdateDots(shown);

        if (shown < seen.Length) seen[shown] = true;
        if (!allSeen && Array.TrueForAll(seen, v => v))
        {
            allSeen = true;
            Save();
            onAllSeen.Invoke();
        }
    }

    private void UpdateDots(int current)
    {
        if (dots == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < slides.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(i == current ? "●" : "<alpha=#66>●<alpha=#FF>");
        }
        dots.text = sb.ToString();
    }

    // Ekran parazitsiz, doğrudan o anki kareyle açılır
    private void PowerOn()
    {
        Sfx.Play(SoundIds.CrtOn, transform.position);
        lastShown = -1;
        pos = target = Mathf.Round(target);
        velocity = 0f;
        timer = 0f;
        idleUntil = 0f;
        SetOnInstant(true);
    }

    private IEnumerator PowerOff()
    {
        if (overlay != null) overlay.SetActive(false);
        if (voiceSource != null) voiceSource.Stop();
        voiceSound.Stop(0.2f);
        pressing = dragging = false;
        pos = target = Mathf.Round(pos);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            noise = t;
            brightness = 1f - t * 0.6f;
            Apply();
            yield return null;
        }
        SetOnInstant(false);
        powerRoutine = null;
    }

    private void SetOnInstant(bool on)
    {
        IsOn = on;
        noise = 0f;
        brightness = 1f;
        if (screen != null) screen.enabled = on;
        if (overlay != null) overlay.SetActive(on);
        if (on) Apply();
    }

    private void Apply()
    {
        if (screen == null || slides.Length == 0) return;
        int i = Mathf.FloorToInt(pos);
        float f = pos - i;
        Texture a = slides[Mod(i, slides.Length)].image;
        Texture b = slides[Mod(i + 1, slides.Length)].image;
        screen.GetPropertyBlock(block);
        if (a != null) block.SetTexture(TexAId, a);
        if (b != null) block.SetTexture(TexBId, b);
        block.SetFloat(SplitId, f);
        block.SetFloat(BrightnessId, brightness);
        block.SetFloat(StaticId, Mathf.Max(noise, Mathf.Abs(velocity) > 0.5f ? 0.06f : 0f));
        screen.SetPropertyBlock(block);
    }

    private void Save() => PuzzleMemory.Save(memoryKey, new[] { allSeen ? 1 : 0, locked ? 0 : 1 });

    private static int Mod(int a, int n) => n <= 0 ? 0 : ((a % n) + n) % n;
}
