using UnityEditor;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Enforces crisp, uncompressed, NPOT-exact Point-filtered import settings for all pixel art
    /// under Assets/Resources/Retro/, Assets/Resources/VFX/Flipbooks/, and Assets/Art/Sprites/.
    /// </summary>
    public sealed class RetroPixelAssetImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            bool isOctopathPreview = assetPath.StartsWith("Assets/Resources/VFX/Flipbooks_Octopath/");
            bool isHdPortrait = assetPath.StartsWith("Assets/Resources/HD/portrait/");
            bool isVfxFlipbook = assetPath.StartsWith("Assets/Resources/VFX/Flipbooks");
            bool isRetroPixel = assetPath.StartsWith("Assets/Resources/Retro/")
                             || assetPath.StartsWith("Assets/Resources/HD/") // pixel-hd pipeline output
                             || assetPath.StartsWith("Assets/Art/Sprites/");
            if (!isVfxFlipbook && !isRetroPixel)
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = isHdPortrait;
            importer.filterMode = (isOctopathPreview || isHdPortrait) ? FilterMode.Bilinear : FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.isReadable = !isVfxFlipbook;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = isVfxFlipbook ? 4096 : (isHdPortrait ? 1024 : 2048);
        }
    }
}
