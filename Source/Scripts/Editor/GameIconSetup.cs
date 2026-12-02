using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// Hospital Escape > Oyun > Oyun Simgesini Ata: Tools/generate_game_icon.py'nin ürettiği simgeleri
/// Player Settings'e atar (varsayılan, Android uyarlanabilir/yuvarlak/eski, iOS, Windows) ve
/// Unity'nin kendi açılış ekranını kapatır (yerine StartupLogo gösterilir).
/// </summary>
public static class GameIconSetup
{
    private const string Folder = "Assets/Textures/Simge/";
    private const string FullPath = Folder + "OyunSimgesi.png";
    private const string BackPath = Folder + "OyunSimgesi_Arka.png";
    private const string FrontPath = Folder + "OyunSimgesi_On.png";
    private const string EmblemPath = "Assets/Resources/Simge/GirisAmblemi.png";

    [MenuItem("Hospital Escape/Oyun/Oyun Simgesini Ata", priority = 4)]
    private static void Menu()
    {
        if (Apply(out string report, out string error))
            EditorUtility.DisplayDialog("Oyun Simgesi", report, "Tamam");
        else
            EditorUtility.DisplayDialog("Oyun Simgesi", error, "Tamam");
    }

    public static bool Apply(out string report, out string error)
    {
        report = "";
        error = null;

        ConfigureImporter(FullPath, false);
        ConfigureImporter(BackPath, false);
        ConfigureImporter(FrontPath, true);
        ConfigureImporter(EmblemPath, true);

        var full = AssetDatabase.LoadAssetAtPath<Texture2D>(FullPath);
        var back = AssetDatabase.LoadAssetAtPath<Texture2D>(BackPath);
        var front = AssetDatabase.LoadAssetAtPath<Texture2D>(FrontPath);
        if (full == null || back == null || front == null)
        {
            error = "Simge dokuları bulunamadı. Önce çalıştır:\npython Tools/generate_game_icon.py";
            return false;
        }

        // Varsayılan simge (bütün platformlar bunu kullanır, özel atanmadıysa)
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
        report += "Varsayılan simge atandı.\n";

        foreach (NamedBuildTarget target in new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone })
        {
            int count = 0;
            try
            {
                foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(target))
                {
                    PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
                    foreach (PlatformIcon icon in icons)
                    {
                        // Android uyarlanabilir simge: 0 arka katman, 1 ön katman
                        if (icon.maxLayerCount >= 2) icon.SetTextures(back, front);
                        else icon.SetTexture(full);
                        count++;
                    }
                    PlayerSettings.SetPlatformIcons(target, kind, icons);
                }
            }
            catch (Exception e)
            {
                report += $"{target.TargetName}: atlanadı ({e.Message})\n";
                continue;
            }
            report += $"{target.TargetName}: {count} simge yuvası dolduruldu.\n";
        }

        // Unity'nin açılış ekranı yerine oyunun kendi logosu (StartupLogo)
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.004f, 0.006f, 0.008f, 1f);
        PlayerSettings.SplashScreen.show = false;
        report += PlayerSettings.SplashScreen.show
            ? "Unity açılış ekranı bu lisansla kapatılamadı."
            : "Unity açılış ekranı kapatıldı.";

        AssetDatabase.SaveAssets();
        return true;
    }

    private static void ConfigureImporter(string path, bool alpha)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
        bool dirty = ti.textureType != TextureImporterType.Default || ti.mipmapEnabled ||
                     ti.npotScale != TextureImporterNPOTScale.None ||
                     ti.textureCompression != TextureImporterCompression.Uncompressed ||
                     ti.alphaIsTransparency != alpha || ti.maxTextureSize < 1024;
        if (!dirty) return;
        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.alphaIsTransparency = alpha;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = Mathf.Max(ti.maxTextureSize, 1024);
        ti.SaveAndReimport();
    }
}
