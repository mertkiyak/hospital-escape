using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Oyun açılırken ana menüden önce bir kez gösterilen logo: siyah ekranda amblem (kapı + çıkış tabelası)
/// ve HOSPITAL ESCAPE yazısı kararmayla gelir, durur, gider; arkasından ana menü açılır.
/// Dokunmak ya da bir tuşa basmak geçer. GameUI kurar (kanvas 1100, karartmanın üstünde).
/// Amblem <c>Resources/Simge/GirisAmblemi.png</c> (Tools/generate_game_icon.py).
/// </summary>
public class StartupLogo : MonoBehaviour
{
    /// <summary>Logo ekranda; dünya/menü girdisi yok sayılır (GameUI.BlocksInput).</summary>
    public static bool Active { get; private set; }

    private static bool shownThisLaunch;

    [Tooltip("Siyah ekranda başlamadan önce bekleme (sn).")]
    public float startDelay = 0.35f;
    [Tooltip("Amblem ve yazının belirme süresi (sn).")]
    public float fadeIn = 1.0f;
    [Tooltip("Tam görünür kalma süresi (sn).")]
    public float hold = 1.6f;
    [Tooltip("Amblem ve yazının kaybolma süresi (sn).")]
    public float fadeOut = 0.6f;
    [Tooltip("Siyah zeminin açılıp ana menüyü göstermesi (sn).")]
    public float reveal = 0.6f;
    [Tooltip("Amblemin boyu (arayüz birimi, 1920x1080 referans).")]
    public float emblemSize = 760f;

    private CanvasGroup root;
    private CanvasGroup content;
    private RectTransform emblem;
    private CanvasGroup title;
    private bool skip;

    // Fast Play static'leri sıfırlamaz
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active = false;
        shownThisLaunch = false;
    }

    /// <summary>Uygulama açılışında, ana menüdeysek bir kez gösterir.</summary>
    public static void ShowOnLaunch(Transform parent)
    {
        if (shownThisLaunch) return;
        shownThisLaunch = true;
        if (!GameFlow.InMainMenu) return; // editörde doğrudan bir odadan Play: logo yok
        var go = new GameObject("StartupLogo");
        go.transform.SetParent(parent, false);
        go.AddComponent<StartupLogo>();
    }

    private void Awake()
    {
        Active = true;
        Build();
    }

    private void OnDestroy()
    {
        Active = false;
    }

    private void Build()
    {
        Canvas canvas = UiKit.CreateCanvas("LogoCanvas", transform, 1100);
        Image black = UiKit.CreateImage("Zemin", canvas.transform, new Color(0.004f, 0.006f, 0.008f, 1f), null, true);
        UiKit.Stretch(black.rectTransform);
        root = black.gameObject.AddComponent<CanvasGroup>();

        RectTransform group = UiKit.CreateRect("Icerik", black.transform);
        UiKit.Stretch(group);
        content = group.gameObject.AddComponent<CanvasGroup>();
        content.alpha = 0f;

        var tex = Resources.Load<Texture2D>("Simge/GirisAmblemi");
        Image img = UiKit.CreateImage("Amblem", group, Color.white);
        if (tex != null)
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        else
            img.enabled = false;
        emblem = img.rectTransform;
        UiKit.Place(emblem, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(emblemSize, emblemSize));

        TMP_Text t = UiKit.CreateText("Baslik", group, "HOSPITAL ESCAPE", 92f, UiKit.Text, font: UiKit.TitleFont);
        t.characterSpacing = 14f;
        UiKit.Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -350f), new Vector2(1400f, 120f));
        title = t.gameObject.AddComponent<CanvasGroup>();
        title.alpha = 0f;
    }

    private void Start() => StartCoroutine(Run());

    private void Update()
    {
        if (skip) return;
        bool pressed = (Pointer.current != null && Pointer.current.press.wasPressedThisFrame) ||
                       (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);
        if (pressed) skip = true;
    }

    private IEnumerator Run()
    {
        // Sahne yüklemesinden sonraki takılan kareler animasyonu sıçratmasın
        float wait = 0f;
        while (wait < startDelay && !skip)
        {
            yield return null;
            wait += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        }

        // Belirme: amblem hafifçe büyüyerek, yazı biraz geriden
        float total = fadeIn * 1.6f;
        for (float e = 0f; e < total && !skip; e += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            float a = Smooth(e / fadeIn);
            content.alpha = a;
            emblem.localScale = Vector3.one * Mathf.Lerp(0.93f, 1f, Smooth(e / total));
            title.alpha = Smooth((e - fadeIn * 0.6f) / fadeIn);
            yield return null;
        }
        if (!skip)
        {
            content.alpha = 1f;
            title.alpha = 1f;
            emblem.localScale = Vector3.one;
        }

        for (float e = 0f; e < hold && !skip; e += Time.unscaledDeltaTime)
            yield return null;

        // Kaybolma
        float from = content.alpha;
        for (float e = 0f; e < fadeOut; e += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            content.alpha = Mathf.Lerp(from, 0f, Smooth(e / fadeOut));
            yield return null;
        }
        content.alpha = 0f;

        // Siyah zemin açılır, ana menü görünür
        root.blocksRaycasts = false;
        Active = false;
        for (float e = 0f; e < reveal; e += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            root.alpha = 1f - Smooth(e / reveal);
            yield return null;
        }
        Destroy(gameObject);
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
