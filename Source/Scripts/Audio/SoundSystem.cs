using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyunun bütün sesleri buradan çalar. Kullanım:
/// <code>
/// Sfx.Play(SoundIds.DoorOpen, transform.position);   // bankadaki ortak ses
/// Sfx.Play(clip, transform.position);                // bileşendeki klip
/// Sfx.Play(acceptSound, SoundIds.Accept, pos);       // klip boşsa bankadaki ses
/// SfxHandle h = Sfx.Loop(humClip, pos, this);        // döngü; sahibi yok olunca kendiliğinden susar
/// </code>
/// Kamera ortografik ve odadan uzakta durduğu için dünya sesleri 3D değil 2D çalar: ses seviyesi kameraya uzaklıkla
/// değişmez, yalnız nesnenin ekrandaki yerine göre hafifçe sola / sağa kayar. Seviye = ses × kategori ayarı
/// (Ayarlar > Ses) × kısma (menü, inceleme); ana ses <see cref="AudioListener.volume"/>'dan gelir.
/// </summary>
public static class Sfx
{
    /// <summary>Klibi çalar. <paramref name="at"/> verilirse ekrandaki yerine göre sola / sağa kayar.</summary>
    public static SfxHandle Play(AudioClip clip, Vector3? at = null, SoundCategory category = SoundCategory.Efekt, float volume = 1f)
    {
        SoundSystem s = SoundSystem.Ensure();
        return s == null ? default : s.PlayClip(clip, at, category, volume, RandomPitch(category), false, null, 0f);
    }

    /// <summary>Konumsuz (tam ortada) çalar.</summary>
    public static SfxHandle Play2D(AudioClip clip, SoundCategory category = SoundCategory.Efekt, float volume = 1f) =>
        Play(clip, (Vector3?)null, category, volume);

    /// <summary>Ses bankasındaki ortak sesi çalar (<see cref="SoundIds"/>). Kaydın klibi yoksa hiçbir şey olmaz.</summary>
    public static SfxHandle Play(string id, Vector3? at = null, float volume = 1f)
    {
        SoundSystem s = SoundSystem.Ensure();
        return s == null ? default : s.PlayEntry(id, at, volume, false, null, 0f);
    }

    /// <summary>Klip atanmışsa onu, boşsa bankadaki <paramref name="fallbackId"/> sesini çalar.</summary>
    public static SfxHandle Play(AudioClip clip, string fallbackId, Vector3? at = null) =>
        clip != null ? Play(clip, at) : Play(fallbackId, at);

    /// <summary>Bulmaca çözüldü imza sesi.</summary>
    public static void Solved() => Play(SoundIds.Solved);

    /// <summary>
    /// Döngü başlatır (motor, uğultu...). Dönen tutamakla seviye / perde değiştirilir, <see cref="SfxHandle.Stop"/> ile
    /// susturulur. <paramref name="owner"/> yok olunca (sahne değişince) döngü kendiliğinden kısılıp durur.
    /// </summary>
    public static SfxHandle Loop(AudioClip clip, Vector3? at, UnityEngine.Object owner,
        SoundCategory category = SoundCategory.Efekt, float volume = 1f, float fadeIn = 0.3f)
    {
        SoundSystem s = SoundSystem.Ensure();
        return s == null ? default : s.PlayClip(clip, at, category, volume, 1f, true, owner, fadeIn);
    }

    /// <summary>Bankadaki sesi döngü olarak çalar.</summary>
    public static SfxHandle Loop(string id, Vector3? at, UnityEngine.Object owner, float volume = 1f, float fadeIn = 0.3f)
    {
        SoundSystem s = SoundSystem.Ensure();
        return s == null ? default : s.PlayEntry(id, at, volume, true, owner, fadeIn);
    }

    /// <summary>Bankada bu adın çalınabilir bir klibi var mı?</summary>
    public static bool Has(string id)
    {
        SoundBank.Entry e = SoundSystem.Bank != null ? SoundSystem.Bank.Find(id) : null;
        if (e == null || e.clips == null) return false;
        foreach (AudioClip c in e.clips) if (c != null) return true;
        return false;
    }

    /// <summary>Ayarlar'daki kategori seviyesi (ana ses hariç).</summary>
    public static float CategoryVolume(SoundCategory category)
    {
        switch (category)
        {
            case SoundCategory.Muzik: return GameSettings.MusicVolume;
            case SoundCategory.Ortam: return GameSettings.AmbienceVolume;
            default: return GameSettings.EffectsVolume;
        }
    }

    /// <summary>Oda müziğini susturur (ör. pikapta plak çalarken). Her çağıran kendi anahtarıyla açar / kapatır.</summary>
    public static void SuppressMusic(object key, bool on)
    {
        SoundSystem s = on ? SoundSystem.Ensure() : SoundSystem.Instance;
        if (s != null) s.SetMusicSuppressed(key, on);
    }

    private static float RandomPitch(SoundCategory category)
    {
        switch (category)
        {
            case SoundCategory.Efekt: return UnityEngine.Random.Range(0.95f, 1.05f);
            case SoundCategory.Arayuz: return UnityEngine.Random.Range(0.98f, 1.02f);
            default: return 1f;
        }
    }
}

/// <summary>Çalan bir sesin tutamağı. Ses bitip kaynağı başka sese verilince geçersiz olur (çağrılar etkisizdir).</summary>
public readonly struct SfxHandle
{
    private readonly SoundSystem.Voice voice;
    private readonly int generation;

    internal SfxHandle(SoundSystem.Voice voice, int generation)
    {
        this.voice = voice;
        this.generation = generation;
    }

    public bool IsValid => voice != null && voice.busy && voice.generation == generation;
    public bool IsPlaying => IsValid && (voice.source.isPlaying || AudioListener.pause);

    /// <summary>Altta çalan kaynak (geçersizse null). Klibini / döngüsünü değiştirme; havuz yönetir.</summary>
    public AudioSource Source => IsValid ? voice.source : null;

    /// <summary>Sesin kendi seviyesi (kategori ve kısma bunun üstüne çarpılır).</summary>
    public float Volume
    {
        get => IsValid ? voice.volume : 0f;
        set { if (IsValid) voice.volume = value; }
    }

    public float Pitch
    {
        get => IsValid ? voice.source.pitch : 1f;
        set { if (IsValid) voice.source.pitch = value; }
    }

    /// <summary>Sesi durdurur; <paramref name="fade"/> sn içinde kısılarak.</summary>
    public void Stop(float fade = 0f)
    {
        if (IsValid) SoundSystem.StopVoice(voice, fade);
    }
}

/// <summary>
/// <see cref="Sfx"/>'in arkasındaki kalıcı nesne (DontDestroyOnLoad, oyun açılınca kendini kurar): ses kaynağı havuzu,
/// kategori seviyeleri, kısma, oda müziği ve ortam sesi (<see cref="RoomAudio"/>).
/// </summary>
[DefaultExecutionOrder(-50)]
public class SoundSystem : MonoBehaviour
{
    internal sealed class Voice
    {
        public AudioSource source;
        public int generation;
        public bool busy;
        public bool loop;
        public SoundCategory category;
        public float volume = 1f;
        public float fade = 1f;
        public float fadeTarget = 1f;
        public float fadeSpeed;
        public bool stopWhenSilent;
        public UnityEngine.Object owner;
        public bool hasOwner;
        public float startTime;
        public int retries;
    }

    private sealed class Layer
    {
        public AudioClip clip;
        public SfxHandle handle;
    }

    private const int MaxVoices = 40;

    public static SoundSystem Instance { get; private set; }

    /// <summary>Resources'tan yüklenen ses bankası (yoksa null; o zaman yalnız klipli sesler çalar).</summary>
    public static SoundBank Bank { get; private set; }

    private static bool quitting;
    private static bool roomDirty = true;
    private static bool warnedNoBank;

    private readonly List<Voice> voices = new List<Voice>();
    private readonly Dictionary<AudioClip, float> lastPlayed = new Dictionary<AudioClip, float>();
    private readonly HashSet<object> musicSuppressors = new HashSet<object>();
    private readonly float[] duck = { 1f, 1f, 1f, 1f };
    private static readonly Predicate<object> IsDestroyed = o => o is UnityEngine.Object u && u == null;

    private readonly Layer music = new Layer();
    private readonly Layer ambience = new Layer();
    private SoundBank.RoomSet randomSet;
    private float randomTimer;
    private float pendingFade = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Bank = null;
        quitting = false;
        roomDirty = true;
        warnedNoBank = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot() => Ensure();

    /// <summary>Sistemi kurar (yalnız Play'de; yoksa null döner).</summary>
    public static SoundSystem Ensure()
    {
        if (Instance != null) return Instance;
        if (!Application.isPlaying || quitting) return null;
        var go = new GameObject("SesSistemi");
        DontDestroyOnLoad(go);
        return go.AddComponent<SoundSystem>();
    }

    /// <summary>Oda sesleri bir sonraki karede yeniden seçilsin (RoomAudio açıldı / kapandı, sahne değişti).</summary>
    public static void MarkRoomDirty() => roomDirty = true;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        Bank = Resources.Load<SoundBank>(SoundBank.ResourcePath);
        if (Bank == null && !warnedNoBank)
        {
            warnedNoBank = true;
            Debug.LogWarning("[Ses] Ses bankası yok (Resources/" + SoundBank.ResourcePath +
                             "). Kurmak için: Hospital Escape > Ses > Ses Bankasını Kur.");
        }
    }

    private void OnEnable()
    {
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
        FacilityPower.Changed += OnPowerChanged;
    }

    private void OnDisable()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        FacilityPower.Changed -= OnPowerChanged;
    }

    private void OnApplicationQuit() => quitting = true;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnActiveSceneChanged(Scene from, Scene to) => roomDirty = true;

    private void OnPowerChanged(bool on, bool animate)
    {
        roomDirty = true;
        if (animate && Bank != null) pendingFade = Bank.powerFade;
    }

    // ---------------------------------------------------------------- Çalma

    internal SfxHandle PlayEntry(string id, Vector3? at, float volume, bool loop, UnityEngine.Object owner, float fadeIn)
    {
        SoundBank.Entry e = Bank != null ? Bank.Find(id) : null;
        AudioClip clip = SoundBank.PickClip(e);
        if (clip == null) return default;
        float pitch = loop ? 1f : UnityEngine.Random.Range(e.pitch.x, e.pitch.y);
        return PlayClip(clip, at, e.category, e.volume * volume, pitch, loop, owner, fadeIn);
    }

    internal SfxHandle PlayClip(AudioClip clip, Vector3? at, SoundCategory category, float volume, float pitch,
        bool loop, UnityEngine.Object owner, float fadeIn)
    {
        if (clip == null) return default;

        // Aynı klip aynı anda birkaç kez tetiklenirse (ör. birlikte açılan kapaklar) üst üste binip patlamasın
        float now = Time.unscaledTime;
        if (!loop && lastPlayed.TryGetValue(clip, out float last) && now - last < 0.04f) return default;
        lastPlayed[clip] = now;

        Voice v = Acquire();
        if (v == null) return default;

        AudioSource s = v.source;
        s.clip = clip;
        s.loop = loop;
        s.pitch = pitch;
        s.panStereo = at.HasValue ? PanFor(at.Value) : 0f;
        // Duraklatma menüsünde arayüz sesleri ve müzik sürsün, dünya sesleri dursun
        s.ignoreListenerPause = category == SoundCategory.Arayuz || category == SoundCategory.Muzik;
        s.priority = category == SoundCategory.Muzik ? 0 : category == SoundCategory.Ortam ? 64 : 128;

        v.generation++;
        v.busy = true;
        v.loop = loop;
        v.category = category;
        v.volume = volume;
        v.owner = owner;
        v.hasOwner = owner != null;
        v.fade = fadeIn > 0f ? 0f : 1f;
        v.fadeTarget = 1f;
        v.fadeSpeed = fadeIn > 0f ? 1f / fadeIn : 0f;
        v.stopWhenSilent = false;
        v.startTime = now;
        v.retries = 0;
        ApplyVolume(v);
        s.Play();
        return new SfxHandle(v, v.generation);
    }

    internal static void StopVoice(Voice v, float fade)
    {
        if (v == null || !v.busy) return;
        if (fade <= 0f)
        {
            Release(v);
            return;
        }
        v.fadeTarget = 0f;
        v.fadeSpeed = 1f / fade;
        v.stopWhenSilent = true;
    }

    private static void Release(Voice v)
    {
        if (v.source != null)
        {
            v.source.Stop();
            v.source.clip = null;
        }
        v.busy = false;
        v.owner = null;
        v.hasOwner = false;
        v.generation++;
    }

    private Voice Acquire()
    {
        foreach (Voice v in voices)
            if (!v.busy) return v;

        if (voices.Count < MaxVoices)
        {
            var go = new GameObject("Ses_" + voices.Count);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            var v = new Voice { source = src };
            voices.Add(v);
            return v;
        }

        // Havuz dolu: en eski tek seferlik efekti kes
        Voice oldest = null;
        foreach (Voice v in voices)
        {
            if (v.loop || v.category == SoundCategory.Muzik) continue;
            if (oldest == null || v.startTime < oldest.startTime) oldest = v;
        }
        if (oldest != null) Release(oldest);
        return oldest;
    }

    private float PanFor(Vector3 world)
    {
        Camera cam = MainCamera();
        if (cam == null) return 0f;
        Vector3 vp = cam.WorldToViewportPoint(world);
        if (vp.z < 0f) return 0f;
        // Oyun alanı envanter şeridinin solu; ortası orası
        float center = (1f - InventoryUI.ScreenFraction) * 0.5f;
        float half = Mathf.Max(0.2f, center);
        float width = Bank != null ? Bank.stereoWidth : 0.45f;
        return Mathf.Clamp((vp.x - center) / half, -1f, 1f) * width;
    }

    private static Camera MainCamera()
    {
        if (CameraRig.Instance != null && CameraRig.Instance.TryGetComponent(out Camera cam)) return cam;
        return Camera.main;
    }

    internal void SetMusicSuppressed(object key, bool on)
    {
        if (key == null) return;
        if (on) musicSuppressors.Add(key);
        else musicSuppressors.Remove(key);
    }

    // ---------------------------------------------------------------- Kare

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (roomDirty)
        {
            roomDirty = false;
            float fade = pendingFade >= 0f ? pendingFade : Bank != null ? Bank.roomFade : 1.5f;
            pendingFade = -1f;
            ApplyRoom(fade);
        }

        UpdateDuck(dt);
        UpdateRandomSounds(dt);

        bool listenerPaused = AudioListener.pause;
        foreach (Voice v in voices)
        {
            if (!v.busy) continue;

            if (v.hasOwner && v.owner == null) StopVoice(v, 0.25f);

            if (!Mathf.Approximately(v.fade, v.fadeTarget))
                v.fade = v.fadeSpeed > 0f ? Mathf.MoveTowards(v.fade, v.fadeTarget, v.fadeSpeed * dt) : v.fadeTarget;

            if (v.stopWhenSilent && v.fade <= 0.0001f)
            {
                Release(v);
                continue;
            }

            // Duraklatılmış kaynak çalmıyor görünür; bitti sayılmasın
            bool paused = listenerPaused && !v.source.ignoreListenerPause;
            if (!paused && !v.source.isPlaying)
            {
                AudioClip c = v.source.clip;
                bool streaming = c != null && c.loadType == AudioClipLoadType.Streaming;
                bool loading = c != null && c.loadState == AudioDataLoadState.Loading;
                // Akışla yüklenen klip (müzik) yüklenmeden Play çağrılınca sessizce başlamıyor: yüklenince yeniden dene.
                // isPlaying Play'den sonraki kareye kadar false kalabilir; kısa süre bekle.
                if (loading || Time.unscaledTime - v.startTime < 0.15f)
                {
                    ApplyVolume(v);
                    continue;
                }
                if (v.loop || (streaming && v.retries < 2 && v.source.timeSamples == 0))
                {
                    v.retries++;
                    v.startTime = Time.unscaledTime;
                    v.source.Play();
                    ApplyVolume(v);
                    continue;
                }
                Release(v);
                continue;
            }
            ApplyVolume(v);
        }
    }

    private void ApplyVolume(Voice v)
    {
        v.source.volume = Mathf.Clamp01(v.volume * v.fade * Sfx.CategoryVolume(v.category) * duck[(int)v.category]);
    }

    private void UpdateDuck(float dt)
    {
        musicSuppressors.RemoveWhere(IsDestroyed);

        float inspect = Bank != null ? Bank.inspectDuck : 0.75f;
        bool inspecting = InspectionManager.IsInspecting || ArchiveCardViewer.IsOpen || PhotoAlbum.IsOpen;

        float musicTarget = 1f;
        if (GameUI.IsMenuOpen && !GameFlow.InMainMenu) musicTarget *= Bank != null ? Bank.menuMusicDuck : 0.5f;
        if (inspecting) musicTarget *= inspect;
        if (musicSuppressors.Count > 0) musicTarget = 0f;

        float ambienceTarget = inspecting ? inspect : 1f;

        duck[(int)SoundCategory.Muzik] = Mathf.MoveTowards(duck[(int)SoundCategory.Muzik], musicTarget, dt * 1.5f);
        duck[(int)SoundCategory.Ortam] = Mathf.MoveTowards(duck[(int)SoundCategory.Ortam], ambienceTarget, dt * 1.5f);
    }

    // ---------------------------------------------------------------- Oda sesleri

    private SoundBank.RoomSet ResolveRoom()
    {
        Scene active = SceneManager.GetActiveScene();
        for (int i = RoomAudio.Active.Count - 1; i >= 0; i--)
        {
            RoomAudio room = RoomAudio.Active[i];
            if (room != null && room.gameObject.scene == active) return room.Resolve(Bank);
        }
        if (Bank == null) return null;
        return GameFlow.InMainMenu ? Bank.mainMenu : Bank.defaultRoom;
    }

    private void ApplyRoom(float fade)
    {
        SoundBank.RoomSet set = ResolveRoom();
        bool powered = FacilityPower.IsOn && !GameFlow.InMainMenu;

        AudioClip m = null, a = null;
        if (set != null)
        {
            m = powered && set.musicPowered != null ? set.musicPowered : set.music;
            a = powered && set.ambiencePowered != null ? set.ambiencePowered : set.ambience;
        }
        SetLayer(music, m, set != null ? set.musicVolume : 0f, SoundCategory.Muzik, fade);
        SetLayer(ambience, a, set != null ? set.ambienceVolume : 0f, SoundCategory.Ortam, fade);

        if (randomSet != set)
        {
            randomSet = set;
            randomTimer = NextRandomDelay();
        }
    }

    private void SetLayer(Layer layer, AudioClip clip, float volume, SoundCategory category, float fade)
    {
        if (layer.clip == clip && layer.handle.IsValid)
        {
            layer.handle.Volume = volume;
            return;
        }
        layer.handle.Stop(fade);
        layer.clip = clip;
        layer.handle = clip != null ? PlayClip(clip, null, category, volume, 1f, true, null, fade) : default;
    }

    private float NextRandomDelay()
    {
        if (randomSet == null) return 30f;
        Vector2 r = randomSet.randomInterval;
        return UnityEngine.Random.Range(Mathf.Max(1f, r.x), Mathf.Max(1f, r.y));
    }

    private void UpdateRandomSounds(float dt)
    {
        if (randomSet == null || randomSet.randomSounds == null || randomSet.randomSounds.Length == 0) return;
        if (AudioListener.pause || GameFlow.IsLoading) return;

        randomTimer -= dt;
        if (randomTimer > 0f) return;
        randomTimer = NextRandomDelay();

        AudioClip clip = randomSet.randomSounds[UnityEngine.Random.Range(0, randomSet.randomSounds.Length)];
        SfxHandle h = PlayClip(clip, null, SoundCategory.Ortam, randomSet.randomVolume * UnityEngine.Random.Range(0.6f, 1f),
            UnityEngine.Random.Range(0.9f, 1.08f), false, null, 0f);
        if (h.IsValid) h.Source.panStereo = UnityEngine.Random.Range(-0.7f, 0.7f);
    }
}
