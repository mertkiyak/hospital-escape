using TMPro;
using UnityEngine;

/// <summary>
/// Duraklatma menüsü (<see cref="GameUI"/> kurar): her şey tek sayfada. Solda Devam Et / Başarımlar / Ana Menü;
/// sağda ayarlar (<see cref="SettingsRows"/>: ses, müzik, grafik kalitesi, ipuçları). Oyundan çıkış düğmesi yok. Ayrı sayfa açan tek şey Başarımlar (<see cref="AchievementsPanel"/>). Ayarlar menü kapanınca kaydedilir.
/// </summary>
[DisallowMultipleComponent]
public class PauseMenu : MonoBehaviour
{
    public UiFade Fade { get; private set; }

    private float panelHeight;
    private SettingsRows rows;
    private TMP_Text achievementsCount;

    public static PauseMenu Build(Transform parent, GameUI ui)
    {
        RectTransform root = UiKit.CreateRect("Duraklatma", parent);
        UiKit.Stretch(root);
        root.gameObject.AddComponent<CanvasGroup>();
        var menu = root.gameObject.AddComponent<PauseMenu>();
        menu.BuildUi(ui);
        return menu;
    }

    public void Show()
    {
        Refresh();
        MenuLayout.Fit(transform, panelHeight);
        Fade.Show();
    }

    private void OnEnable() => GameSettings.Changed += Refresh;

    private void OnDisable()
    {
        GameSettings.Changed -= Refresh;
        GameSettings.Save(); // menü kapandı (devam, ana menü, başarımlar sayfası)
    }

    private void Update() => MenuLayout.Fit(transform, panelHeight);

    private void Refresh()
    {
        rows.Refresh();
        achievementsCount.text = MenuLayout.AchievementProgress();
    }

    private void BuildUi(GameUI ui)
    {
        RectTransform panel = MenuLayout.CreatePanel(transform, "DURAKLATILDI", ui.Resume, out UiFade fade);
        Fade = fade;

        RectTransform left = MenuLayout.Column(panel, "Sol", MenuLayout.Side, MenuLayout.LeftWidth);
        float ly = MenuLayout.Top;
        MenuLayout.Button(left, "Devam Et", ref ly, ui.Resume, UiKit.Play, primary: true);
        achievementsCount = MenuLayout.AchievementsButton(left, ref ly, ui.OpenAchievements);
        MenuLayout.Button(left, "Ana Menü", ref ly, GameFlow.ToMainMenu, UiKit.ArrowBack);

        RectTransform right = MenuLayout.Column(panel, "Sag", MenuLayout.RightX, MenuLayout.RightWidth);
        rows = new SettingsRows(right, MenuLayout.RightWidth, MenuLayout.Top + 4f);
        rows.AddAll();

        panelHeight = MenuLayout.Finish(panel, ly, rows.Y);
        Fade.Hide(true);
    }
}
