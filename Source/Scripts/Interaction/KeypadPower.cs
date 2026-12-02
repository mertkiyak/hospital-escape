using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Keypad'in elektriği. Güç yokken ekran boş, LED sönük; tuşlara basılır (tuş içeri girer) ama kod girilmez.
/// <see cref="PowerOn"/> (ör. <see cref="BatteryHolder"/> iki pil takılınca) keypad'i açar: LED birkaç kez yanıp söner,
/// ekranda kısa bir test yazısı belirir, sonra keypad normal çalışır.
/// Keypad'in kök nesnesine (KeypadController'ın yanına) eklenir; <see cref="KeypadKey"/> buna bakar.
/// Kalıcılık: güç durumunu tutan bileşen (BatteryHolder) dönüşte <c>PowerOn(true)</c> çağırır.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(KeypadController))]
public class KeypadPower : MonoBehaviour
{
    [Tooltip("Açık: keypad başta çalışır (pil yuvası yoksa).")]
    public bool startPowered = false;

    [Tooltip("Ekran yazısı. Boşsa child'lardaki ilk TMP_Text.")]
    public TMP_Text display;

    [Tooltip("Keypad LED'i. Boşsa 'Keypad_Led' adlı child.")]
    public Renderer led;

    [Header("Açılış")]
    [Tooltip("Açılırken ekranda bir an görünen test yazısı.")]
    public string bootText = "8888";

    [Tooltip("Açılış animasyonunun süresi (sn).")]
    public float bootDuration = 1.2f;

    [Tooltip("Güç yokken basılan tuşun sesi (opsiyonel).")]
    public AudioClip deadPressSound;

    [Tooltip("Açılış sesi (opsiyonel).")]
    public AudioClip bootSound;

    [Header("Olaylar (Opsiyonel)")]
    public UnityEvent onPoweredOn;

    public bool IsPowered { get; private set; }

    /// <summary>Açılış animasyonu sürüyor; bu sırada tuşlar çalışmaz.</summary>
    public bool IsBooting { get; private set; }

    public bool CanUse => IsPowered && !IsBooting;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Color OffColor = new Color(0.04f, 0.05f, 0.04f);

    private MaterialPropertyBlock block;
    private Color idleLed = new Color(0.25f, 0.85f, 0.40f);
    private bool started;

    private void Awake()
    {
        if (startPowered) IsPowered = true;
        if (display == null) display = GetComponentInChildren<TMP_Text>(true);
        if (led == null)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Keypad_Led") { led = t.GetComponent<Renderer>(); break; }
        }
        block = new MaterialPropertyBlock();
    }

    private void Start()
    {
        // KeypadController Awake'te LED'i bekleme rengine boyadı; açılınca o renge dönülür
        if (led != null)
        {
            led.GetPropertyBlock(block);
            if (block.HasColor(BaseColorId)) idleLed = block.GetColor(BaseColorId);
        }
        started = true;
        if (!IsPowered) ApplyOff();
    }

    /// <summary>Keypad'i açar. instant: animasyonsuz (odaya dönüşte).</summary>
    public void PowerOn(bool instant = false)
    {
        if (IsPowered) return;
        IsPowered = true;
        if (!started) return; // Start'ta kapalı hale getirilmez, keypad olduğu gibi kalır

        if (instant || !isActiveAndEnabled) ApplyOn();
        else StartCoroutine(Boot());
        onPoweredOn?.Invoke();
    }

    public void PowerOn() => PowerOn(false);

    /// <summary>Güç yokken tuşa basıldı (KeypadKey çağırır).</summary>
    public void DeadPress()
    {
        if (deadPressSound != null) Sfx.Play(deadPressSound, transform.position);
    }

    private IEnumerator Boot()
    {
        IsBooting = true;
        if (bootSound != null) Sfx.Play(bootSound, transform.position);

        // LED kararsız titrer, sonra ekran test yazısını gösterir
        float step = bootDuration / 8f;
        for (int i = 0; i < 3; i++)
        {
            SetLed(idleLed);
            yield return new WaitForSeconds(step * 0.5f);
            SetLed(OffColor);
            yield return new WaitForSeconds(step * 0.7f);
        }
        SetLed(idleLed);
        if (display != null) display.text = bootText;
        yield return new WaitForSeconds(step * 3f);
        if (display != null) display.text = "";

        IsBooting = false;
    }

    private void ApplyOff()
    {
        if (display != null) display.text = "";
        SetLed(OffColor);
    }

    private void ApplyOn()
    {
        if (display != null && display.text == bootText) display.text = "";
        SetLed(idleLed);
    }

    private void SetLed(Color c)
    {
        if (led == null) return;
        led.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(ColorId, c);
        led.SetPropertyBlock(block);
    }
}
