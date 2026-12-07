using System;
using System.Collections.Generic;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Configures the HD-2D application icon (Default Icon inherited by PC/Mac/iOS/Android)
    /// and enforces crisp uncompressed 1024x1024 Texture2D import settings.
    /// </summary>
    public static class RainbowAppIconSetup
    {
        public const string DefaultIconAssetPath = "Assets/Art/AppIcon/RainbowCastleAppIcon.png";
        private const string Group = "rc";

        [MenuItem("Rainbow Castle/Configure App Icon")]
        public static void ApplyDefaultIconMenu()
        {
            var res = ApplyIconInternal(DefaultIconAssetPath);
            if (res.TryGetValue("ok", out var ok) && ok is bool b && b)
            {
                Debug.Log($"[RainbowAppIconSetup] Configured Unity Default App Icon -> {res["assetPath"]} ({res["width"]}x{res["height"]})");
            }
            else
            {
                Debug.LogError($"[RainbowAppIconSetup] Failed to configure App Icon: {res["error"]}");
            }
        }

        /// <summary>
        /// Batchmode entry point:
        ///   Unity.exe -batchmode -quit -nographics -projectPath ./unity -executeMethod RainbowEngine.Editor.RainbowAppIconSetup.ApplyDefaultIcon
        /// </summary>
        public static void ApplyDefaultIcon()
        {
            var res = ApplyIconInternal(DefaultIconAssetPath);
            if (!(res.TryGetValue("ok", out var ok) && ok is bool b && b))
            {
                throw new Exception($"RainbowAppIconSetup failed: {res["error"]}");
            }

            Debug.Log($"[RainbowAppIconSetup] Configured Unity Default App Icon -> {res["assetPath"]} ({res["width"]}x{res["height"]})");
        }

        [CliGroupCommand(Group, "Configure Unity Default Application Icon from Assets/Art/AppIcon/RainbowCastleAppIcon.png.", Effect = CommandEffect.Additive)]
        internal static ExitCode ConfigureAppIcon(
            CommandContext cmd,
            [CliArg("asset-path", "Unity project-relative asset path to the square PNG icon")] string assetPath = DefaultIconAssetPath)
        {
            var res = ApplyIconInternal(string.IsNullOrWhiteSpace(assetPath) ? DefaultIconAssetPath : assetPath);
            cmd.Result.Write(res);
            return res.TryGetValue("ok", out var ok) && ok is bool b && b ? ExitCode.Success : ExitCode.Failed;
        }

        private static Dictionary<string, object> ApplyIconInternal(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = $"TextureImporter not found at '{assetPath}'. Ensure the PNG exists inside unity/Assets/."
                };
            }

            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = false;
            importer.isReadable = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (icon == null)
            {
                return new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = $"Failed to load Texture2D at '{assetPath}'."
                };
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            AssetDatabase.SaveAssets();

            var verify = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            bool applied = verify != null && verify.Length > 0 && verify[0] == icon;
            if (!applied)
            {
                return new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = "PlayerSettings.GetIcons verification returned null or mismatched texture."
                };
            }

            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            return new Dictionary<string, object>
            {
                ["ok"] = true,
                ["assetPath"] = assetPath,
                ["guid"] = guid,
                ["width"] = icon.width,
                ["height"] = icon.height,
            };
        }
    }
}
