using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Lazarus konsolunun 4 kadranlı sembol şifresi (Scene09). Her kadran (<see cref="SymbolDial"/>) çevrildikçe
/// <c>Konsol_Ekran</c>'daki kendi karosunda (<see cref="tiles"/>) o konumun sembolü görünür; çevrilmemiş kadranın
/// karosu boştur. Semboller elle çizilmiş karolardır: <c>Assets/Textures/KonsolSemboller.png</c> atlası
/// (Tools/generate_console_symbols.py), karo hücresi MaterialPropertyBlock ile seçilir.
/// Başta konsol lambaları ve kırmızı düğme sönüktür. Dört karo <see cref="solution"/>'a eşit olunca karolar yeşil
/// parlar, <c>Lambalar</c> yanıp sönmeye, düğme kırmızı parlamaya başlar, kadranlar kilitlenir (<see cref="onSolved"/>).
/// Düğmeye (<see cref="ConsoleButton"/>) basılınca içeri girip basılı kalır (<see cref="onButtonPressed"/>);
/// çözülmeden basılırsa girip geri çıkar. Dört kadran da çevrilmiş ve <see cref="errorCombination"/>'a eşitse
/// ekranda kısa süre <see cref="errorText"/> yanar. Durum <see cref="PuzzleMemory"/>'de (dönüşte <see cref="onRestored"/>).
/// </summary>
[DisallowMultipleComponent]
public class SymbolDialPuzzle : MonoBehaviour
{
    [Header("Kadranlar ve şifre")]
    [Tooltip("Soldan sağa kadranlar (1. kadran = 1. karo).")]
    public SymbolDial[] dials = new SymbolDial[0];

    [Tooltip("Doğru şifre: her kadranın konumu (soldan sağa). Konum 0 ibre yukarıda, sonra saat yönünde.")]
    public int[] solution = { 3, 2, 1, 0 };

    [Tooltip("Hata mesajı gösterilen yanlış kombinasyon (boş = yok).")]
    public int[] errorCombination = { 0, 1, 2, 3 };
    public string errorText = "SENKRON HATASI";

    [Header("Ekran karoları")]
    [Tooltip("Soldan sağa karolar (Quad'lar, atlas malzemeli).")]
    public Renderer[] tiles = new Renderer[0];
    [Tooltip("Atlastaki hücre sayısı (yatay).")]
    [Min(1)] public int atlasColumns = 5;
    [Tooltip("Çevrilmemiş kadranın karosu (atlas hücresi).")]
    public int emptyCell = 0;
    [Tooltip("Kadran konumu → atlas hücresi. Atlas: 0 boş, 1 Göz, 2 Spiral, 3 Üçgen, 4 Dalga.")]
    public int[] symbolCells = { 1, 2, 3, 4 };
    public Color tileColor = Color.white;
    public Color solvedTileColor = new Color(0.6f, 1f, 0.65f);

    [Tooltip("Hata yazısı (karoların üstünde yanar).")]
    public TextMeshPro screenText;
    public Color errorColor = new Color(1f, 0.3f, 0.25f);

    [Header("Lambalar ve düğme")]
    [Tooltip("Çözülünce yanıp sönecek lambalar (Lambalar); öncesinde sönüktür.")]
    public Renderer lamps;
    [Min(0.05f)] public float blinkInterval = 0.35f;

    [Tooltip("Kırmızı düğme (Konsol_Dugme). Çözülünce parlar, basılınca basılı kalır.")]
    public Transform button;
    [Tooltip("Düğmenin basılınca yerel konumuna eklenen kayma (ebeveyn uzayında).")]
    public Vector3 buttonPressOffset = new Vector3(0f, -0.011f, -0.0046f);
    [Min(0.01f)] public float buttonPressDuration = 0.15f;
    [Tooltip("Sönük düğmenin parlaklığı (malzeme rengine oranla).")]
    [Range(0f, 1f)] public float buttonOffShade = 0.4f;

    [Header("Tesis elektriği")]
    [Tooltip("Açıksa tesis elektriği (sigorta + jeneratör, FacilityPower) gelmeden cihaz hiç çalışmaz: kadran, düğme ve serum yuvası yalnız üstte 'Elektrik yok' bildirimi gösterir.")]
    public bool requireFacilityPower = true;

    [Header("Güç (kart)")]
    [Tooltip("Açıksa konsol, makineye kart takılıp PowerOn çağrılana kadar çalışmaz: ekran karoları kapalı, kadranlar ve düğme tepkisizdir.")]
    public bool requirePower = false;
    [Tooltip("Açılışta karoların ve lambaların yanıp sönme sayısı.")]
    [Min(1)] public int bootBlinks = 3;
    [Tooltip("Güçsüzken kadrana ya da düğmeye tıklanınca (ör. kart okuyucuyu göster).")]
    public UnityEvent onUnpoweredClick;
    [Tooltip("Güç gelince (açılış animasyonu bittiğinde).")]
    public UnityEvent onPowered;

    public UnityEvent onSolved;
    public UnityEvent onButtonPressed;
    public UnityEvent onRestored;

    public bool Solved { get; private set; }
    /// <summary>Konsol çalışıyor mu (requirePower kapalıysa hep evet).</summary>
    public bool Powered { get; private set; } = true;
    public bool ButtonPressed { get; private set; }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

    private string memoryKey;
    private Vector3 buttonRest;
    private Coroutine errorRoutine, buttonRoutine, blinkRoutine, bootRoutine;
    private MaterialPropertyBlock block;
    private float tileFlash;   // 0 normal, >0 beyaza doğru

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        memoryKey = PuzzleMemory.KeyOf(this);
        if (button != null) buttonRest = button.localPosition;
        if (requirePower) Powered = false;
    }

    private void Start()
    {
        if (screenText != null) screenText.text = "";
        // Kadranlar kendi Awake'lerinde dinlenme dönüşünü aldıktan sonra kayıt uygulanır
        if (PuzzleMemory.TryLoad(memoryKey, out int[] s) && s.Length == dials.Length * 2 + 2)
        {
            for (int i = 0; i < dials.Length; i++) dials[i].SetPosition(s[i], s[dials.Length + i] == 1);
            Solved = s[dials.Length * 2] == 1;
            ButtonPressed = s[dials.Length * 2 + 1] == 1;
        }

        LightLamps(false);
        LightButton(Solved ? 1f : 0f);
        if (ButtonPressed && button != null) button.localPosition = buttonRest + buttonPressOffset;
        if (Solved)
        {
            blinkRoutine = StartCoroutine(Blink());
            if (!ButtonPressed) buttonRoutine = StartCoroutine(ButtonPulse());
        }
        Refresh();
        if (!Powered) SetTilesVisible(false);
        if (Solved) onRestored.Invoke();
    }

    /// <summary>Makineye kart takıldı: konsol açılır (Play'de açılış animasyonuyla, instant ise hemen).</summary>
    public void PowerOn() => PowerOn(false);

    /// <summary>Animasyonsuz aç (kart daha önce takılmışsa).</summary>
    public void PowerOnInstant() => PowerOn(true);

    public void PowerOn(bool instant)
    {
        if (Powered || bootRoutine != null) return;
        if (instant || !isActiveAndEnabled)
        {
            Powered = true;
            SetTilesVisible(true);
            return;
        }
        bootRoutine = StartCoroutine(BootSequence());
    }

    /// <summary>
    /// Tesis elektriği var mı (requireFacilityPower kapalıysa hep evet). Yoksa üstte 'Elektrik yok' bildirimi çıkar;
    /// çağıran hiçbir şey yapmamalı.
    /// </summary>
    public bool CheckFacilityPower() => !requireFacilityPower || PowerNotice.Require();

    /// <summary>Güçsüzken kadran/düğmeye tıklandı.</summary>
    public void NotifyUnpowered() => onUnpoweredClick.Invoke();

    private IEnumerator BootSequence()
    {
        for (int k = 0; k < bootBlinks; k++)
        {
            SetTilesVisible(true);
            LightLamps(true);
            yield return new WaitForSeconds(0.12f);
            SetTilesVisible(false);
            LightLamps(false);
            yield return new WaitForSeconds(0.1f);
        }
        SetTilesVisible(true);
        Powered = true;
        bootRoutine = null;
        onPowered.Invoke();
    }

    /// <summary>Kadran bir adım döndüğünde çağrılır.</summary>
    public void OnDialTurned(SymbolDial dial)
    {
        if (Solved || !Powered) return;
        if (errorRoutine != null) { StopCoroutine(errorRoutine); errorRoutine = null; }
        if (screenText != null) screenText.text = "";

        if (Matches(solution))
        {
            Solved = true;
            Save();
            Refresh();
            StartCoroutine(SolveSequence());
            return;
        }
        Save();
        Refresh();
        if (errorCombination != null && errorCombination.Length == dials.Length && AllTurned() && Matches(errorCombination))
            errorRoutine = StartCoroutine(ShowError(errorText));
    }

    /// <summary>Kırmızı düğmeye basıldı (<see cref="ConsoleButton"/>).</summary>
    public void PressButton()
    {
        if (ButtonPressed || button == null) return;
        if (!CheckFacilityPower()) return;
        if (!Powered) { NotifyUnpowered(); return; }
        if (buttonRoutine != null) StopCoroutine(buttonRoutine);
        buttonRoutine = StartCoroutine(Solved ? PressAndHold() : PressAndRelease());
    }

    private bool AllTurned()
    {
        foreach (SymbolDial d in dials) if (!d.Turned) return false;
        return true;
    }

    private bool Matches(int[] combo)
    {
        if (combo == null || combo.Length != dials.Length) return false;
        for (int i = 0; i < dials.Length; i++)
            if (dials[i].Position != combo[i]) return false;
        return true;
    }

    private void Refresh()
    {
        Color tint = Solved ? solvedTileColor : tileColor;
        tint = Color.Lerp(tint, Color.white * 1.6f, tileFlash);
        for (int i = 0; i < tiles.Length && i < dials.Length; i++)
        {
            Renderer r = tiles[i];
            if (r == null) continue;
            SymbolDial d = dials[i];
            int cell = (d.Turned || Solved) && symbolCells.Length > 0
                ? symbolCells[d.Position % symbolCells.Length]
                : emptyCell;
            r.GetPropertyBlock(block);
            block.SetVector(BaseMapStId, new Vector4(1f / atlasColumns, 1f, (float)cell / atlasColumns, 0f));
            block.SetColor(BaseColorId, tint);
            r.SetPropertyBlock(block);
        }
    }

    private void SetTilesVisible(bool visible)
    {
        foreach (Renderer r in tiles) if (r != null) r.enabled = visible;
    }

    /// <summary>Konsol ekranında kısa süre kırmızı bir uyarı yakar (ör. serum yuvası: cihaz kalibre değil).</summary>
    public void FlashMessage(string text)
    {
        if (!Powered || string.IsNullOrEmpty(text)) return;
        if (errorRoutine != null) StopCoroutine(errorRoutine);
        errorRoutine = StartCoroutine(ShowError(text));
    }

    private IEnumerator ShowError(string text)
    {
        if (screenText == null) yield break;
        for (int k = 0; k < 3; k++)
        {
            SetTilesVisible(false);
            screenText.text = text;
            screenText.color = errorColor;
            yield return new WaitForSeconds(0.45f);
            screenText.text = "";
            yield return new WaitForSeconds(0.15f);
        }
        SetTilesVisible(Powered);
        errorRoutine = null;
        Refresh();
    }

    private IEnumerator SolveSequence()
    {
        // karolar üç kez parlar, sonra lambalar yanıp sönmeye, düğme parlamaya başlar
        for (int k = 0; k < 3; k++)
        {
            tileFlash = 1f;
            Refresh();
            yield return new WaitForSeconds(0.1f);
            tileFlash = 0f;
            Refresh();
            yield return new WaitForSeconds(0.12f);
        }
        blinkRoutine = StartCoroutine(Blink());
        buttonRoutine = StartCoroutine(ButtonPulse());
        Sfx.Solved();
        onSolved.Invoke();
    }

    private IEnumerator ButtonPulse()
    {
        // çözüldükten sonra basılana kadar: parlak kırmızı, hafif nabız
        for (float t = 0f; ; t += Time.deltaTime)
        {
            LightButton(0.8f + 0.2f * Mathf.Sin(t * 5f));
            yield return null;
        }
    }

    private IEnumerator PressAndRelease()
    {
        Vector3 down = buttonRest + buttonPressOffset;
        yield return MoveButton(buttonRest, down, buttonPressDuration);
        yield return MoveButton(down, buttonRest, buttonPressDuration * 1.2f);
        buttonRoutine = null;
    }

    private IEnumerator PressAndHold()
    {
        ButtonPressed = true;
        Save();
        yield return MoveButton(button.localPosition, buttonRest + buttonPressOffset, buttonPressDuration);
        LightButton(1f);
        buttonRoutine = null;
        onButtonPressed.Invoke();
    }

    private IEnumerator MoveButton(Vector3 from, Vector3 to, float duration)
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            button.localPosition = Vector3.Lerp(from, to, t);
            yield return null;
        }
        button.localPosition = to;
    }

    // 0 = sönük (koyu, ışımaz), 1 = tam parlak
    private void LightButton(float amount)
    {
        Renderer r = button != null ? button.GetComponent<Renderer>() : null;
        if (r == null) return;
        Material[] mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null) continue;
            r.GetPropertyBlock(block, i);
            if (m.HasProperty(BaseColorId))
                block.SetColor(BaseColorId, m.GetColor(BaseColorId) * Mathf.Lerp(buttonOffShade, 1f, amount));
            if (m.HasProperty(EmissionColorId))
                block.SetColor(EmissionColorId, m.GetColor(EmissionColorId) * (amount * 1.6f));
            r.SetPropertyBlock(block, i);
        }
    }

    private void LightLamps(bool on)
    {
        if (lamps == null) return;
        Material[] mats = lamps.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            Material m = mats[i];
            if (m == null) continue;
            Color baseCol = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            Color emis = m.HasProperty(EmissionColorId) ? m.GetColor(EmissionColorId) : Color.black;
            if (emis.maxColorComponent < 0.05f) emis = baseCol;
            lamps.GetPropertyBlock(block, i);
            block.SetColor(BaseColorId, on ? Color.Lerp(baseCol, Color.white, 0.35f) : baseCol * 0.18f);
            block.SetColor(EmissionColorId, on ? emis * 2.2f : Color.black);
            lamps.SetPropertyBlock(block, i);
        }
    }

    private IEnumerator Blink()
    {
        bool on = false;
        while (true)
        {
            on = !on;
            LightLamps(on);
            yield return new WaitForSeconds(blinkInterval);
        }
    }

    private void Save()
    {
        int n = dials.Length;
        var s = new int[n * 2 + 2];
        for (int i = 0; i < n; i++)
        {
            s[i] = dials[i].Position;
            s[n + i] = dials[i].Turned ? 1 : 0;
        }
        s[n * 2] = Solved ? 1 : 0;
        s[n * 2 + 1] = ButtonPressed ? 1 : 0;
        PuzzleMemory.Save(memoryKey, s);
    }
}
