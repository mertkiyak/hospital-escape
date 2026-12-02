using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Dizel jeneratör (Oda 5). İki parçalı:
/// 1) Yakıt: envanterden <see cref="fuelItemId"/> (benzin bidonu) jeneratöre bırakılınca kamera gerekirse
///    <see cref="fuelView"/>'e gider, bidonun görsel kopyası doldurma kapağının üstünde belirir, kapağını açıp
///    eğilerek boşaltır ve küçülüp kaybolur; bidon envanterden silinir. Doldurma ağzı (<see cref="filler"/>, kırmızı
///    kapak + sarı YAKIT tabelası) bidon envanterde seçiliyken nabız gibi parlar, boşaltırken kapağı açılır.
/// 2) Çalıştırma paneli (<see cref="GeneratorControl"/>): POMPA, ISITMA, SOĞUTMA anahtarları ve MARŞ.
///    Üç anahtar açıkken (sıraları önemsiz) MARŞ'a basılırsa ve yakıt varsa motor çalışır: fan döner, devir
///    ibresi kalkar, sıcaklık yavaşça yükselir, gövde titrer, egzozdan arada bir duman çıkar.
///    <see cref="requireOrder"/> açıksa sıra POMPA → ISITMA → SOĞUTMA olmalı; yanlışsa motor öksürür, durur ve
///    anahtarlar sıfırlanır (ceza yok).
///    Yakıt yoksa ya da anahtarlar eksikse marş sadece boşa döner.
///    Soğutma (<see cref="coolingReady"/>, vanalar = <see cref="CoolingLine"/>) hazır değilken SOĞUTMA anahtarı tutmaz,
///    geri düşer; hazırsa SOĞUTMA açılınca fan motor dururken de yavaşça döner.
/// ISITMA açıkken ön ısıtma lambası yanar. Çalışırken anahtarlar kilitlidir. Durum (yakıt, çalışıyor)
/// <see cref="PuzzleMemory"/>'de; odaya dönünce motor çalışır halde başlar.
/// Kurulum: modelin köküne; menü Hospital Escape > Bulmaca > Jeneratörü Kur. Kökte tıklamayı engellemeyen trigger
/// BoxCollider olmalı (bırakma hedefi). Konumlar kökün yerel uzayındadır (LowPolyGenerator, X ters).
/// </summary>
[DisallowMultipleComponent]
public class DieselGenerator : MonoBehaviour, IItemDropTarget, IBusyMechanism
{
    public enum Control { Pompa, Isitma, Sogutma, Mars }

    [Header("Yakıt")]
    [Tooltip("Jeneratöre doldurulan eşyanın kimliği (Pickup.itemId).")]
    public string fuelItemId = "benzin_bidonu";

    [Tooltip("Bidon bırakıldığında kamera bu görünüşte değilse önce buraya gider.")]
    public CameraView fuelView;

    [Tooltip("Boşaltırken bidonun ağzının durduğu nokta (yerel; doldurma kapağının biraz üstü).")]
    public Vector3 pourPoint = new Vector3(0.62f, 0.43f, 0.45f);

    [Tooltip("Boşaltma eğimi (derece, yerel Z ekseni etrafında).")]
    public float pourTilt = 125f;

    [Tooltip("Bidonun boşaltma süresi (sn).")]
    public float pourDuration = 1.8f;

    [Tooltip("Başlangıçta yakıt dolu mu? (Test için.)")]
    public bool startFueled = false;

    [Header("Doldurma Ağzı (LowPolyFuelFiller)")]
    [Tooltip("Tankın üstündeki doldurma ağzı (kırmızı kapak + sarı YAKIT tabelası). Boşsa işaret ve kapak animasyonu yok.")]
    public Transform filler;

    [Tooltip("Ağzın kapağı (filler'ın child'ı); bidon boşaltılırken açılır, sonra kapanır.")]
    public Transform fillerCap;

    [Tooltip("Kapağın menteşe noktası (filler'ın yerel uzayında) ve açılma açısı (X ekseni; eksi ön kenarı kaldırır).")]
    public Vector3 fillerCapHinge = new Vector3(0f, 0.085f, -0.056f);
    public float fillerCapAngle = -110f;

    [Tooltip("Envanterde bidon seçiliyken / sürüklenirken işaretin (sarı halka + tabela) nabız gibi parlama rengi.")]
    [ColorUsage(false, true)] public Color hintGlow = new Color(1f, 0.72f, 0.1f) * 1.6f;

    [Tooltip("Işıtılan malzemenin adı (filler'daki renderer'larda).")]
    public string hintMaterial = "Isaret_Sari";

    [Header("Bidon Modeli (LowPolyJerrycan, bidonun yerel uzayında)")]
    [Tooltip("Ağzın ucu.")]
    public Vector3 canSpout = new Vector3(-0.152f, 0.389f, 0f);

    [Tooltip("Kapak alt nesnesinin adı (boşsa kapak açılmaz).")]
    public string canCapName = "Kapak";

    [Tooltip("Kapağın menteşe noktası (Z ekseni).")]
    public Vector3 canCapHinge = new Vector3(-0.1237f, 0.4064f, 0f);

    [Tooltip("Kapağın açılma açısı (derece).")]
    public float canCapAngle = -110f;

    [Header("Panel")]
    public GeneratorControl pump;
    public GeneratorControl heater;
    public GeneratorControl cooler;
    public GeneratorControl starter;

    [Tooltip("Açıksa anahtarlar POMPA → ISITMA → SOĞUTMA sırasıyla kaldırılmalı (yanlış sırada motor öksürür, " +
             "anahtarlar sıfırlanır). Kapalıysa sıra önemsiz: üçü açık olması yeter.")]
    public bool requireOrder = false;

    [Tooltip("Ön ısıtma lambası; ISITMA açıkken lampOnMaterial'a geçer.")]
    public Renderer preheatLamp;
    public Material lampOnMaterial;

    [Tooltip("Diğer alt sistemler (vana, sigortalar, kablolama) hazır mı? Hazır değilken marş sadece boşa döner. " +
             "Bu sistemler gelince false yap ve onlardan SetOtherSystemsReady(true) çağır.")]
    public bool otherSystemsReady = true;

    [Header("Soğutma")]
    [Tooltip("Soğutma hattı hazır mı? Değilken SOĞUTMA anahtarı kalkar ama tutmaz, geri düşer; motor çalıştırılamaz. " +
             "Sahnede bir CoolingLine varsa bunu kendisi yönetir (Awake'te kapatır, vanalar tamamlanınca açar).")]
    public bool coolingReady = true;

    [Tooltip("Motor dururken SOĞUTMA açıksa fanın dönme hızı (derece/sn): soğutma tarafının çalıştığını gösterir.")]
    public float coolingFanSpeed = 140f;

    [Tooltip("Tesisin ana elektriğini besler: çalışınca güç için gereken iki koşuldan biri sağlanır " +
             "(FacilityPower; öbürü tamamlanmış sigorta kutusu, sırası fark etmez).")]
    public bool mainPower = true;

    [Header("Hareketli Parçalar")]
    public Transform fan;
    public Vector3 fanPivot = new Vector3(1.185f, 0.76f, 0f);
    public Vector3 fanAxis = Vector3.right;
    [Tooltip("Çalışırken fan hızı (derece/sn).")]
    public float fanSpeed = 720f;

    public Transform rpmNeedle;
    public Vector3 rpmPivot = new Vector3(-0.62f, 1.33f, 0.22f);
    public Transform tempNeedle;
    public Vector3 tempPivot = new Vector3(-0.75f, 1.33f, 0.22f);
    [Tooltip("İbrelerin dönme ekseni ve tam ölçek açısı (derece).")]
    public Vector3 needleAxis = Vector3.forward;
    public float needleSweep = 270f;
    [Range(0f, 1f)] public float runningRpm = 0.55f;
    [Range(0f, 1f)] public float runningTemp = 0.45f;

    [Tooltip("Çalışırken gövdenin titreme genliği (metre).")]
    public float vibration = 0.0015f;

    [Header("Duman")]
    public ExhaustSmoke smoke;
    [Tooltip("Çalışırken iki duman arasındaki süre (sn).")]
    public Vector2 smokeInterval = new Vector2(2.5f, 6f);

    [Header("Ses (Opsiyonel)")]
    public AudioClip switchSound;
    public AudioClip crankSound;
    public AudioClip startSound;
    public AudioClip coughSound;
    public AudioClip pourSound;
    [Tooltip("Soğutma hazır değilken SOĞUTMA anahtarı geri düşünce.")]
    public AudioClip coolingFailSound;
    [Tooltip("Soğutma hattı ilk kez dolunca (fan kısa bir süre hızlanır).")]
    public AudioClip coolingPrimeSound;
    [Tooltip("Çalışırken döngüde çalar.")]
    public AudioClip runLoop;
    [Tooltip("Motor yakaladıktan sonra çalışma sesinin yavaşça indiği seviye (tam sese göre).")]
    [Range(0f, 1f)] public float runVolume = 0.5f;
    [Tooltip("Tam sesten runVolume'a inme süresi (sn).")]
    public float runSettleTime = 6f;
    [Tooltip("Odadan çıkarken (geçiş başlayınca) çalışma sesinin kısılma süresi (sn). Ses yalnız jeneratörün odasında duyulur.")]
    public float leaveFade = 0.6f;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onFueled;
    [Tooltip("Motor çalıştığında (ör. ışıkları yak).")]
    public UnityEvent onStarted;
    [Tooltip("Marş basıldı ama motor çalışmadı.")]
    public UnityEvent onStartFailed;
    [Tooltip("Odaya dönüldüğünde motor zaten çalışıyorsa.")]
    public UnityEvent onRestored;
    [Tooltip("Soğutma hazır değilken SOĞUTMA açılmak istendi (anahtar geri düştü).")]
    public UnityEvent onCoolingRefused;

    public bool IsFueled { get; private set; }
    public bool IsRunning { get; private set; }
    public bool IsBusy { get; private set; }

    private readonly List<Control> order = new List<Control>();
    private string memoryKey;
    private Material lampOffMaterial;
    private Vector3 restPos;
    private Vector3 fanRestPos, rpmRestPos, tempRestPos;
    private Quaternion fanRestRot, rpmRestRot, tempRestRot;
    private float fanAngle, fanRate, fanTarget;
    private float rpm, rpmTarget, temp;
    private float shake;
    private float primeUntil;
    private float nextSmoke;
    private SfxHandle loopSound;
    private Renderer[] hintRenderers;
    private int[][] hintSlots;
    private float hintLevel;
    private Vector3 fillerCapRestPos;
    private Quaternion fillerCapRestRot;

    private void Awake()
    {
        if (fillerCap != null) { fillerCapRestPos = fillerCap.localPosition; fillerCapRestRot = fillerCap.localRotation; }
        if (filler != null)
        {
            hintRenderers = filler.GetComponentsInChildren<Renderer>(true);
            hintSlots = new int[hintRenderers.Length][];
            for (int i = 0; i < hintRenderers.Length; i++)
            {
                hintSlots[i] = GlowUtil.Slots(hintRenderers[i], hintMaterial);
                if (hintSlots[i].Length == 0) continue;
                GlowUtil.Prepare(hintRenderers[i], hintSlots[i]);
                GlowUtil.Set(hintRenderers[i], hintSlots[i], Color.black);
            }
        }

        memoryKey = PuzzleMemory.KeyOf(this);
        restPos = transform.localPosition;
        if (fan != null) { fanRestPos = fan.localPosition; fanRestRot = fan.localRotation; }
        if (rpmNeedle != null) { rpmRestPos = rpmNeedle.localPosition; rpmRestRot = rpmNeedle.localRotation; }
        if (tempNeedle != null) { tempRestPos = tempNeedle.localPosition; tempRestRot = tempNeedle.localRotation; }
        if (preheatLamp != null) lampOffMaterial = preheatLamp.sharedMaterial;
        foreach (GeneratorControl c in Controls()) c.generator = this;
        IsFueled = startFueled;
    }

    private void Start()
    {
        if (!PuzzleMemory.TryLoad(memoryKey, out int[] state) || state.Length < 2) return;

        IsFueled = state[0] == 1;
        if (state[1] != 1) return;

        // Odaya dönüldü: motor çalışır halde
        order.Clear();
        order.AddRange(new[] { Control.Pompa, Control.Isitma, Control.Sogutma });
        foreach (GeneratorControl c in Switches()) c.SetOn(true, true);
        IsRunning = true;
        fanRate = fanTarget = fanSpeed;
        rpm = rpmTarget = runningRpm;
        temp = runningTemp;
        UpdateLamp();
        // Döngü sesi burada başlamaz: sahne hâlâ yükleniyor; UpdateLoopAudio yükleme bitince sakin seste başlatır
        nextSmoke = Time.time + Random.Range(0.5f, smokeInterval.x);
        if (mainPower) FacilityPower.SetGeneratorRunning(true, animate: false);
        onRestored?.Invoke();
    }

    /// <summary>Vana, sigortalar, kablolama gibi diğer alt sistemler hazır olunca çağrılır.</summary>
    public void SetOtherSystemsReady(bool ready) => otherSystemsReady = ready;

    /// <summary>Soğutma hattının durumu (CoolingLine çağırır). animate: hat ilk kez doldu, fan kısa bir süre hızlanır.</summary>
    public void SetCoolingReady(bool ready, bool animate = false)
    {
        coolingReady = ready;
        if (!ready || !animate || IsRunning) return;
        Play(coolingPrimeSound, SoundIds.FanSpinUp);
        primeUntil = Time.time + 2.2f;
    }

    // ---------------------------------------------------------------- Yakıt (IItemDropTarget)

    public bool CanAcceptItem(InventoryItem item)
    {
        return !IsFueled && !IsBusy && item != null && item.Source != null && item.Id == fuelItemId;
    }

    public void AcceptItem(InventoryItem item)
    {
        if (!CanAcceptItem(item)) return;

        // Görsel kopya alınır, asıl eşya envanterden silinir (Remove kaynağı yok eder)
        Transform can = MountCan(item.Source.VisualRoot);
        Inventory.Instance.Remove(item);

        IsFueled = true;
        IsBusy = true;
        Save();
        StartCoroutine(PourSequence(can));
    }

    private IEnumerator PourSequence(Transform can)
    {
        CameraRig rig = CameraRig.Instance;
        if (fuelView != null && rig != null && rig.Current != fuelView)
        {
            rig.GoTo(fuelView);
            for (float t = 0f; t < 3f && !rig.HasArrived(fuelView); t += Time.deltaTime) yield return null;
        }

        Vector3 scale = can.localScale;
        Vector3 spout = Vector3.Scale(canSpout, scale);
        Transform cap = string.IsNullOrEmpty(canCapName) ? null : can.Find(canCapName);
        Vector3 capRestPos = cap != null ? cap.localPosition : Vector3.zero;
        Quaternion capRestRot = cap != null ? cap.localRotation : Quaternion.identity;
        Vector3 lift = new Vector3(0.12f, 0.25f, 0f);

        // tilt: 0 = dik, 1 = boşaltıyor. approach: 1 = yukarıda, 0 = ağız doldurma noktasında
        void Pose(float tilt, float approach, float wobble)
        {
            Quaternion q = Quaternion.AngleAxis(pourTilt * tilt + wobble, Vector3.forward);
            can.localRotation = q;
            can.localPosition = pourPoint + lift * approach - q * spout;
        }

        // Doldurma ağzının kapağı açılır
        if (fillerCap != null)
            yield return Tween(0.3f, t => SetFillerCap(Smooth(t)));

        // Kapağın üstünde belirir, kapağını açar
        Pose(0f, 1f, 0f);
        can.localScale = Vector3.zero;
        can.gameObject.SetActive(true);
        yield return Tween(0.3f, t => can.localScale = scale * Smooth(t));
        if (cap != null)
            yield return Tween(0.25f, t => GeneratorControl.RotateAbout(cap, capRestPos, capRestRot, canCapHinge, Vector3.forward, canCapAngle * Smooth(t)));

        // Eğilir, ağzı doldurma kapağına gelir
        yield return Tween(0.7f, t => Pose(Smooth(t), 1f - Smooth(t), 0f));

        // Lıkır lıkır boşalır
        Play(pourSound, SoundIds.FuelPour);
        yield return Tween(pourDuration, t => Pose(1f, 0f, Mathf.Sin(t * Mathf.PI * 6f) * 3f * (1f - t) + 8f * t));

        // Doğrulup küçülerek kaybolur
        yield return Tween(0.4f, t => Pose(1f - 0.6f * Smooth(t), 0.4f * Smooth(t), 8f * (1f - t)));
        Vector3 center = can.TransformPoint(new Vector3(0f, 0.2f, 0f));
        Vector3 startPos = can.position;
        yield return Tween(0.35f, k =>
        {
            float s = 1f - k * k;
            can.position = center + (startPos - center) * s;
            can.localScale = scale * s;
        });
        Destroy(can.gameObject);

        if (fillerCap != null)
            yield return Tween(0.3f, t => SetFillerCap(1f - Smooth(t)));

        IsBusy = false;
        onFueled?.Invoke();
    }

    // 0 = kapalı, 1 = açık
    private void SetFillerCap(float k)
    {
        if (fillerCap == null) return;
        GeneratorControl.RotateAbout(fillerCap, fillerCapRestPos, fillerCapRestRot, fillerCapHinge, Vector3.right, fillerCapAngle * k);
    }

    // Bidon envanterde seçiliyken (sürüklemek de seçer) doldurma ağzının sarı işareti nabız gibi parlar:
    // oyuncu bidonu nereye bırakacağını görür.
    private void UpdateFillerHint()
    {
        if (hintRenderers == null) return;
        Inventory inv = Inventory.Instance;
        bool want = !IsFueled && !IsBusy && inv != null && inv.Selected != null && inv.Selected.Id == fuelItemId;
        float before = hintLevel;
        hintLevel = Mathf.MoveTowards(hintLevel, want ? 1f : 0f, Time.deltaTime * 4f);
        if (hintLevel <= 0f && before <= 0f) return;

        float pulse = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
        Color c = hintGlow * (hintLevel * pulse);
        for (int i = 0; i < hintRenderers.Length; i++)
            if (hintSlots[i].Length > 0) GlowUtil.Set(hintRenderers[i], hintSlots[i], c);
    }

    // Bidonun görseli jeneratörün child'ında çizilir
    private Transform MountCan(Transform source)
    {
        Vector3 worldScale = source.lossyScale;
        GameObject copy = Instantiate(source.gameObject, transform, false);
        copy.name = "Bidon_Dolduruyor";
        copy.SetActive(false);
        StripToVisual(copy);

        Transform t = copy.transform;
        Vector3 parentScale = transform.lossyScale;
        t.localScale = new Vector3(worldScale.x / parentScale.x, worldScale.y / parentScale.y, worldScale.z / parentScale.z);
        return t;
    }

    // ---------------------------------------------------------------- Panel

    public void OnControl(GeneratorControl c)
    {
        if (IsBusy || IsRunning)
        {
            c.Jiggle();
            return;
        }

        if (c.control == Control.Mars)
        {
            StartCoroutine(Crank());
            return;
        }

        if (c.control == Control.Sogutma && !c.IsOn && !coolingReady)
        {
            StartCoroutine(RefuseCooling(c));
            return;
        }

        Play(switchSound, SoundIds.Switch);
        c.SetOn(!c.IsOn);
        order.Remove(c.control);
        if (c.IsOn) order.Add(c.control);
        UpdateLamp();
    }

    // Soğutma hattında su yok: anahtar kalkar, fan kıpırdar ama dönmez, anahtar geri düşer (sıra bozulmaz)
    private IEnumerator RefuseCooling(GeneratorControl c)
    {
        IsBusy = true;
        Play(switchSound, SoundIds.Switch);
        c.SetOn(true);
        fanTarget = 60f;
        yield return new WaitForSeconds(0.45f);
        fanTarget = 0f;
        c.SetOn(false);
        Play(coolingFailSound, SoundIds.FanTwitch);
        yield return new WaitForSeconds(0.1f);
        c.Jiggle();
        IsBusy = false;
        onCoolingRefused?.Invoke();
    }

    private IEnumerator Crank()
    {
        IsBusy = true;
        if (starter != null) starter.Press();
        Play(crankSound, SoundIds.GeneratorCrank);

        bool allOn = pump != null && pump.IsOn && heater != null && heater.IsOn && cooler != null && cooler.IsOn;
        bool orderOk = !requireOrder ||
                       (order.Count == 3 && order[0] == Control.Pompa && order[1] == Control.Isitma && order[2] == Control.Sogutma);
        bool ready = IsFueled && otherSystemsReady && allOn;

        // Marş motoru motoru çevirir: fan ağır döner, ibre titrer
        fanTarget = 160f;
        float crankTime = 1.1f;
        for (float t = 0f; t < crankTime; t += Time.deltaTime)
        {
            rpmTarget = 0.08f + Mathf.PerlinNoise(Time.time * 9f, 0f) * 0.08f;
            shake = 0.6f;
            yield return null;
        }

        if (ready && orderOk)
        {
            // Çalıştı: kara duman, devir kalkar
            Play(startSound, SoundIds.GeneratorStart);
            if (smoke != null) smoke.Puff(7, 1f);
            IsRunning = true;
            fanTarget = fanSpeed;
            rpmTarget = runningRpm;
            Save();
            UpdateLamp();
            StartLoop();
            nextSmoke = Time.time + Random.Range(smokeInterval.x, smokeInterval.y);
            IsBusy = false;
            if (mainPower) FacilityPower.SetGeneratorRunning(true);
            onStarted?.Invoke();
            yield break;
        }

        if (ready)
        {
            // Yanlış sıra: iki kez öksürür, durur, anahtarlar sıfırlanır
            for (int i = 0; i < 2; i++)
            {
                Play(coughSound, SoundIds.GeneratorCough);
                if (smoke != null) smoke.Puff(3, 0.9f);
                fanTarget = 420f;
                rpmTarget = 0.3f;
                shake = 1f;
                yield return new WaitForSeconds(0.35f);
                fanTarget = 90f;
                rpmTarget = 0.05f;
                shake = 0.3f;
                yield return new WaitForSeconds(0.45f);
            }
        }

        fanTarget = 0f;
        rpmTarget = 0f;
        shake = 0f;
        yield return new WaitForSeconds(0.6f);

        if (ready)
        {
            foreach (GeneratorControl c in Switches())
            {
                if (!c.IsOn) continue;
                c.SetOn(false);
                Play(switchSound, SoundIds.Switch);
                yield return new WaitForSeconds(0.15f);
            }
            order.Clear();
            UpdateLamp();
        }

        IsBusy = false;
        onStartFailed?.Invoke();
    }

    // ---------------------------------------------------------------- Her kare

    private void Update()
    {
        UpdateFillerHint();
        UpdateLoopAudio();

        // Motor dururken fanı soğutma tarafı çevirir: hat yeni dolduysa kısa bir hızlanma, SOĞUTMA açıksa yavaş dönüş
        if (!IsRunning && !IsBusy)
        {
            bool cooling = coolingReady && cooler != null && cooler.IsOn;
            fanTarget = Time.time < primeUntil ? coolingFanSpeed * 2.5f : cooling ? coolingFanSpeed : 0f;
        }

        // Fan: hedef hıza yumuşakça yaklaşır (çalışırken hızlanması ~2 sn)
        fanRate = Mathf.MoveTowards(fanRate, fanTarget, Time.deltaTime * (fanTarget > fanRate ? 400f : 250f));
        if (fan != null && fanRate > 0.01f)
        {
            fanAngle = (fanAngle + fanRate * Time.deltaTime) % 360f;
            GeneratorControl.RotateAbout(fan, fanRestPos, fanRestRot, fanPivot, fanAxis, fanAngle);
        }

        // Devir ibresi (çalışırken hafif dalgalanır), sıcaklık yavaşça çıkar
        float wantRpm = IsRunning ? runningRpm + (Mathf.PerlinNoise(Time.time * 2f, 3f) - 0.5f) * 0.04f : rpmTarget;
        rpm = Mathf.Lerp(rpm, wantRpm, Time.deltaTime * 4f);
        temp = Mathf.MoveTowards(temp, IsRunning ? runningTemp : 0f, Time.deltaTime * (IsRunning ? runningTemp / 25f : 0f));
        if (rpmNeedle != null) GeneratorControl.RotateAbout(rpmNeedle, rpmRestPos, rpmRestRot, rpmPivot, needleAxis, needleSweep * rpm);
        if (tempNeedle != null) GeneratorControl.RotateAbout(tempNeedle, tempRestPos, tempRestRot, tempPivot, needleAxis, needleSweep * temp);

        // Titreme
        float amp = IsRunning ? 1f : shake;
        if (amp > 0f && vibration > 0f)
        {
            float tt = Time.time * 40f;
            Vector3 n = new Vector3(Mathf.PerlinNoise(tt, 0f), Mathf.PerlinNoise(0f, tt), Mathf.PerlinNoise(tt, tt)) - Vector3.one * 0.5f;
            transform.localPosition = restPos + n * (2f * vibration * amp);
        }
        else transform.localPosition = restPos;

        // Arada bir duman
        if (IsRunning && smoke != null && Time.time >= nextSmoke)
        {
            smoke.Puff(Random.Range(2, 5), Random.Range(0.1f, 0.45f));
            nextSmoke = Time.time + Random.Range(smokeInterval.x, smokeInterval.y);
        }
    }

    // ---------------------------------------------------------------- Yardımcılar

    private IEnumerable<GeneratorControl> Switches()
    {
        if (pump != null) yield return pump;
        if (heater != null) yield return heater;
        if (cooler != null) yield return cooler;
    }

    private IEnumerable<GeneratorControl> Controls()
    {
        foreach (GeneratorControl c in Switches()) yield return c;
        if (starter != null) yield return starter;
    }

    private void UpdateLamp()
    {
        if (preheatLamp == null || lampOnMaterial == null) return;
        bool on = heater != null && heater.IsOn && !IsRunning;
        preheatLamp.sharedMaterial = on ? lampOnMaterial : lampOffMaterial;
    }

    // Motor sesi yalnız jeneratörün odası etkin ve yerleşmişken duyulur. Odadan çıkarken (geçiş başlar başlamaz)
    // kısılır; önden yüklenip vazgeçilen sahne karanlıkta etkinleşse bile (IsLoading) ses başlamaz.
    private bool LoopAudible => !GameFlow.IsLoading && gameObject.scene == SceneManager.GetActiveScene();

    private void UpdateLoopAudio()
    {
        if (!IsRunning) return;
        bool audible = LoopAudible;
        if (audible && !loopSound.IsValid) StartLoop(settle: false);
        else if (!audible && loopSound.IsValid) loopSound.Stop(leaveFade);
    }

    // settle: yeni çalıştı, tam sesle başlar ve runSettleTime içinde runVolume'a iner
    private void StartLoop(bool settle = true)
    {
        if (loopSound.IsValid || !LoopAudible) return;
        float v = settle ? 1f : runVolume;
        loopSound = runLoop != null
            ? Sfx.Loop(runLoop, transform.position, this, SoundCategory.Efekt, v, 1.5f)
            : Sfx.Loop(SoundIds.GeneratorRun, transform.position, this, v, 1.5f);
        if (settle) StartCoroutine(SettleLoop());
    }

    // Çalıştırma anında gürültülü, sonra motor oturur: döngünün seviyesi yavaşça runVolume katına iner
    private IEnumerator SettleLoop()
    {
        SfxHandle h = loopSound;
        float full = h.Volume;
        for (float t = 0f; t < 1f && h.IsValid; t += Time.deltaTime / Mathf.Max(runSettleTime, 0.01f))
        {
            h.Volume = full * Mathf.Lerp(1f, runVolume, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        if (h.IsValid) h.Volume = full * runVolume;
    }

    private void Save() => PuzzleMemory.Save(memoryKey, new[] { IsFueled ? 1 : 0, IsRunning ? 1 : 0 });

    // Alan boşsa bankadaki ortak ses çalar
    private void Play(AudioClip clip, string fallback) => Sfx.Play(clip, fallback, transform.position);

    private static void StripToVisual(GameObject go)
    {
        // Önce script'ler (RequireComponent bağımlılıkları), sonra collider vb.
        foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
        foreach (Component c in go.GetComponentsInChildren<Component>(true))
        {
            if (c is Transform || c is MeshFilter || c is MeshRenderer) continue;
            DestroyImmediate(c);
        }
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

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.TransformPoint(pourPoint), 0.02f);
        Gizmos.DrawWireSphere(transform.TransformPoint(fanPivot), 0.03f);
    }
}
