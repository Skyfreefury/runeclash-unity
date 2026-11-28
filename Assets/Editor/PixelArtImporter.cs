using UnityEditor;
using UnityEngine;

/// Toda imagen dentro de Assets/_Game/Art se importa como pixel art:
/// sprite de 16 píxeles por unidad, filtro Point, sin compresión y sin mipmaps.
public class PixelArtImporter : AssetPostprocessor
{
    const string ArtFolder = "Assets/_Game/Art";
    public const int PixelsPerUnit = 16;

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(ArtFolder)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
    }
}
