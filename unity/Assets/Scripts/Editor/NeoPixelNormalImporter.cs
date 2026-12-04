using System;
using UnityEditor;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Automatically enforces exact linear, lossless RGBA32 import settings for all baked
    /// NeoPixel normal+spec maps under Assets/Resources/NeoPixelNormals/.
    ///
    /// Keeps textureType = Default (non-swizzled RGBA) with sRGBTexture = false so:
    ///   RGB = exact linear tangent-space normal (-1..+1)
    ///   A   = micro-specular / rim material mask (0..1)
    /// across PC, Mac, iOS, Android, and WebGL identically.
    /// </summary>
    public sealed class NeoPixelNormalImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string norm = assetPath.Replace('\\', '/');
            if (!norm.Contains("/Resources/NeoPixelNormals/", StringComparison.OrdinalIgnoreCase))
                return;

            var importer = (TextureImporter)assetImporter;
            bool isBattleArt = norm.Contains("/NeoPixelNormals/BattleArt/", StringComparison.OrdinalIgnoreCase);
            bool isBattleProp = isBattleArt && norm.Contains("arena_prop_", StringComparison.OrdinalIgnoreCase);
            bool isMappic = norm.Contains("/NeoPixelNormals/HD/mappic/", StringComparison.OrdinalIgnoreCase);

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;

            if (isBattleArt && !isBattleProp)
            {
                // Seamless tiled BattleArt floors/walls: Bilinear + mipmaps for smooth grazing angles
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (isBattleProp)
            {
                // Painterly 512x512 BattleArt props (oak tree, crystal, braziers, urns)
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else
            {
                // Crisp HD pixel art sprites, monsters, props & tilesets: Point filter + zero compression!
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.wrapMode = isMappic ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
            }
        }
    }
}
