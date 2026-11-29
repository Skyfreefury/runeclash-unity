using UnityEditor;
using UnityEngine;

/// Toda imagen dentro de Assets/_Game/Art se importa como pixel art:
/// sprite de 16 píxeles por unidad, filtro Point, sin compresión y sin mipmaps.
public class PixelArtImporter : AssetPostprocessor
{
    const string ArtFolder = "Assets/_Game/Art";
    const string UiFolder = "Assets/_Game/Resources/UI";
    public const int PixelsPerUnit = 16;

    /// Fuentes: rasterizado suave: con hinting la C y la B salían como O y G a 12-15 px.
    void OnPreprocessAsset()
    {
        if (assetImporter is TrueTypeFontImporter ttf)
            ttf.fontRenderingMode = FontRenderingMode.Smooth;
    }

    void OnPreprocessTexture()
    {
        // Interfaz (Resources/UI): textura normal para IMGUI, sin suavizado.
        if (assetPath.StartsWith(UiFolder))
        {
            var ui = (TextureImporter)assetImporter;
            ui.textureType = TextureImporterType.Default;
            ui.filterMode = FilterMode.Point;
            ui.textureCompression = TextureImporterCompression.Uncompressed;
            ui.mipmapEnabled = false;
            ui.alphaIsTransparency = true;
            ui.npotScale = TextureImporterNPOTScale.None;
            ui.wrapMode = TextureWrapMode.Clamp;
            return;
        }
        if (!assetPath.StartsWith(ArtFolder)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        // Un sprite por imagen: en modo Multiple Unity 6 trocea solo las piezas sueltas
        // (alma de la Nigromante, aureola de la Sacerdotisa) y el juego cogía solo el primer trozo.
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePivot = new Vector2(0.5f, 0.5f);
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
    }
}
