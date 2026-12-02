using UnityEditor;
using UnityEngine;

/// <summary>
/// Son ekranı slaytlarının (<c>Assets/Resources/Sonlar/</c>, <c>Tools/generate_ending_slides.py</c>) içe aktarma ayarları:
/// tam ekran arayüz resmi olarak mipmap'siz, kenarı kenetli, en çok 2048 px, sıkıştırılmış.
/// </summary>
public class EndingSlideImporter : AssetPostprocessor
{
    private const string Folder = "Assets/Resources/Sonlar/";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }
}
