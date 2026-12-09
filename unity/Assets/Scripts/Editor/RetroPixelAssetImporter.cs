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
            bool isUiArt = assetPath.StartsWith("Assets/Resources/UI/");
            bool isVfxFlipbook = assetPath.StartsWith("Assets/Resources/VFX/Flipbooks");
            bool isRetroPixel = assetPath.StartsWith("Assets/Resources/Retro/")
                             || assetPath.StartsWith("Assets/Resources/HD/") // pixel-hd pipeline output
                             || assetPath.StartsWith("Assets/Art/Sprites/");
            if (!isVfxFlipbook && !isRetroPixel && !isUiArt)
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            // 2D UI portraits, title KV, and UI ornaments must NOT generate mipmaps or NPOT-stretch —
            // sample the crisp lossless original texture directly.
            importer.mipmapEnabled = false;
            importer.filterMode = (isOctopathPreview || isHdPortrait || isUiArt) ? FilterMode.Bilinear : FilterMode.Point;
            importer.anisoLevel = 1;
            importer.mipMapBias = 0f;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.isReadable = !isVfxFlipbook && !isUiArt;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = isVfxFlipbook ? 4096 : (isHdPortrait ? 1024 : 2048);
        }
    }
}
