using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Bir monitörün ekranı: ışıyan ekran yüzeyi + üstünde 3D yazı (rakamlar, semboller). Kapalıyken ekran siyahtır,
/// <see cref="PowerOn"/> ile kısa bir açılış (parlama + <see cref="bootText"/>) sonrası <see cref="content"/> görünür.
/// İçerik Inspector'dan değiştirilir (editörde anında görünür); TMP zengin metin etiketleri kullanılabilir
/// (ör. &lt;color=#ff5050&gt;▲&lt;/color&gt; 7). Semboller LiberationSans'ın yedek fontundan gelir:
/// ▲ ▼ ► ◄ ■ □ ● ○ ◊ ♦ ♥ ♠ ♣ ☼ Ω Δ Σ π ∞ ≈ ± × ÷ çalışır (◆ ve ★ yok).
/// Ekranı açan genelde <see cref="ComputerCase"/>'tir. Kurulum: ComputerCaseBuilder.AddScreen (monitörün child'ı
/// "Ekran": Quad + TextMeshPro, yerel -Z izleyiciye bakar).
/// </summary>
[DisallowMultipleComponent]
public class MonitorScreen : MonoBehaviour
{
    [Header("İçerik")]
    [Tooltip("Ekranda görünecek yazı. Satır için Enter; TMP etiketleri (<color>, <size>, <b>) kullanılabilir.")]
    [TextArea(3, 10)]
    public string content = "▲ 7";

    [Tooltip("Opsiyonel ek sayfalar: doluysa ekran güvenlik kamerası gibi içerik → sayfa 1 → sayfa 2 … arasında döner.")]
    [TextArea(3, 10)]
    public string[] pages = new string[0];

    [Tooltip("Sayfa başına süre (sn).")]
    [Min(0.5f)] public float pageDuration = 6f;

    [Tooltip("Sayfa geçişinde ekranın karardığı kısa parazit süresi (sn).")]
    [Min(0f)] public float pageSwitchDuration = 0.18f;

    [Tooltip("Yazı rengi.")]
    public Color textColor = new Color(0.45f, 1f, 0.62f);

    [Tooltip("Açıkken ekranın zemin rengi.")]
    public Color screenColor = new Color(0.02f, 0.08f, 0.05f);

    [Tooltip("Kapalıyken ekranın rengi.")]
    public Color offColor = new Color(0.012f, 0.014f, 0.016f);

    [Tooltip("En büyük yazı boyutu; yazı ekrana sığmazsa otomatik küçülür.")]
    [Min(0.1f)] public float maxFontSize = 4f;

    public TextAlignmentOptions alignment = TextAlignmentOptions.Center;

    [Header("Açılış")]
    [Tooltip("Açılırken içerikten önce kısa süre görünen yazı (boşsa doğrudan içerik).")]
    [TextArea(2, 4)]
    public string bootText = "MERIDIAN GÜVENLİK\n<size=60%>BAŞLATILIYOR_</size>";

    [Tooltip("Açılış yazısının ekranda kalma süresi (sn).")]
    [Min(0f)] public float bootDuration = 1.2f;

    [Tooltip("Açıkken parlaklıkta hafif titreme (eski monitör).")]
    public bool flicker = true;

    [Header("Parçalar (kurulumda atanır)")]
    public Renderer screen;
    public TextMeshPro text;

    [Tooltip("Opsiyonel: ekranın önüne düşen hafif ışık; açılınca bu şiddete çıkar.")]
    public Light glow;
    [Min(0f)] public float glowIntensity = 0.25f;

    public bool IsOn { get; private set; }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;
    private Coroutine routine;
    private float brightness;
    private float phase;
    private int page;
    private float pageTimer;

    private void Awake()
    {
        phase = Random.value * 10f;
        if (Application.isPlaying) SetOnInstant(false);
    }

    /// <summary>Ekranı aç: delay sonra parlama, açılış yazısı, içerik.</summary>
    public void PowerOn(float delay = 0f)
    {
        if (IsOn) return;
        IsOn = true;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(BootSequence(delay));
    }

    /// <summary>Animasyonsuz aç/kapat (ör. odaya dönüldüğünde bilgisayar zaten açıksa).</summary>
    public void SetOnInstant(bool on)
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        IsOn = on;
        brightness = on ? 1f : 0f;
        page = 0;
        pageTimer = 0f;
        ApplyText(on ? content : "");
        Apply();
    }

    /// <summary>İçeriği koddan değiştir (ekran açıksa hemen görünür).</summary>
    public void SetContent(string value)
    {
        content = value;
        page = 0;
        pageTimer = 0f;
        if (IsOn && routine == null) ApplyText(content);
    }

    private IEnumerator BootSequence(float delay)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Sfx.Play(SoundIds.CrtOn, transform.position);

        // Tüp ısınırken önce parlak bir çizgi gibi yanar, sonra zemin rengine oturur
        ApplyText("");
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            brightness = t < 0.3f ? Mathf.Lerp(0f, 2.2f, t / 0.3f) : Mathf.Lerp(2.2f, 1f, (t - 0.3f) / 0.7f);
            Apply();
            yield return null;
        }
        brightness = 1f;
        Apply();

        if (!string.IsNullOrEmpty(bootText) && bootDuration > 0f)
        {
            ApplyText(bootText);
            yield return new WaitForSeconds(bootDuration);
            ApplyText("");
            yield return new WaitForSeconds(0.12f);
        }
        page = 0;
        pageTimer = 0f;
        ApplyText(content);
        routine = null;
    }

    private int PageCount => 1 + (pages != null ? pages.Length : 0);

    private string PageText(int i) => i == 0 ? content : pages[i - 1];

    // Sayfa geçişi: ekran bir an kararır, kısa bir parlama geçer, sonraki sayfa gelir
    private IEnumerator SwitchPage()
    {
        ApplyText("");
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.01f, pageSwitchDuration))
        {
            brightness = t < 0.5f ? Mathf.Lerp(1f, 0.25f, t * 2f) : Mathf.Lerp(1.6f, 1f, (t - 0.5f) * 2f);
            Apply();
            yield return null;
        }
        page = (page + 1) % PageCount;
        pageTimer = 0f;
        brightness = 1f;
        Apply();
        ApplyText(PageText(page));
        routine = null;
    }

    private void Update()
    {
        if (!IsOn || routine != null) return;
        if (PageCount > 1)
        {
            pageTimer += Time.deltaTime;
            if (pageTimer >= pageDuration)
            {
                routine = StartCoroutine(SwitchPage());
                return;
            }
        }
        if (!flicker) return;
        // Yavaş dalgalanma + seyrek kısa titreme
        float b = 1f + Mathf.Sin(Time.time * 7.3f + phase) * 0.025f;
        if (Random.value < 0.004f) b = 0.82f;
        brightness = b;
        Apply();
    }

    private void Apply()
    {
        if (screen != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Color c = brightness <= 0f ? offColor : Color.LerpUnclamped(offColor, screenColor, brightness);
            if (brightness > 1f) c = Color.Lerp(screenColor, Color.white * 0.6f, (brightness - 1f) * 0.5f);
            screen.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            screen.SetPropertyBlock(block);
        }
        if (glow != null) glow.intensity = glowIntensity * Mathf.Clamp01(brightness);
    }

    private void ApplyText(string value)
    {
        if (text == null) return;
        text.text = value;
        text.color = textColor;
        text.alignment = alignment;
        text.enableAutoSizing = true;
        text.fontSizeMax = maxFontSize;
        text.fontSizeMin = 0.2f;
        text.gameObject.SetActive(!string.IsNullOrEmpty(value));
    }

#if UNITY_EDITOR
    // Editörde içerik/renk değişince ekran açıkmış gibi önizlenir (OnValidate içinde TMP güncellenemez)
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || Application.isPlaying) return;
            brightness = 1f;
            ApplyText(content);
            Apply();
        };
    }
#endif
}
