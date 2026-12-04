using System.IO;
using Harken.Unity;
using UnityEditor;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Creates and configures Assets/Resources/HarkenProjectSettings.asset
    /// so Harken Audio Engine 0.10.0 automatically loads StreamingAssets/Audio/GeneratedPacks.
    /// </summary>
    public static class HarkenAudioSetupMenu
    {
        private const string AssetPath = "Assets/Resources/HarkenProjectSettings.asset";
        private const string PackDir = "Assets/StreamingAssets/Audio/GeneratedPacks";

        [MenuItem("RainbowEngine/Audio/Configure Harken Project Settings")]
        public static void ConfigureHarkenProjectSettings()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources"));

            var settings = AssetDatabase.LoadAssetAtPath<HarkenProjectSettings>(AssetPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<HarkenProjectSettings>();
                AssetDatabase.CreateAsset(settings, AssetPath);
            }

            var so = new SerializedObject(settings);
            SetString(so, "packDirectory", PackDir);
            SetString(so, "initPack", "Init.bytes");
            SetString(so, "packPlatform", HarkenAudioSystem.CurrentPackBasePlatform() ?? "Windows");
            SetString(so, "language", string.Empty);
            SetString(so, "remoteApplicationName", "RainbowCastleHD2D");
            SetBool(so, "enableCommunicationInBuilds", true);
            SetBool(so, "enableRemoteDiscovery", true);
            SetBool(so, "suppressUnityAudio", false);

            var exportsProp = so.FindProperty("playerExports");
            if (exportsProp != null && exportsProp.isArray)
            {
                exportsProp.arraySize = 4;
                exportsProp.GetArrayElementAtIndex(0).stringValue = "Windows";
                exportsProp.GetArrayElementAtIndex(1).stringValue = "macOS";
                exportsProp.GetArrayElementAtIndex(2).stringValue = "Android";
                exportsProp.GetArrayElementAtIndex(3).stringValue = "iOS";
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[HarkenAudioSetup] Configured {AssetPath} -> packDirectory='{PackDir}', exports=[Windows, macOS, Android, iOS]");
        }

        private static void SetString(SerializedObject so, string propName, string value)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.stringValue = value;
        }

        private static void SetBool(SerializedObject so, string propName, bool value)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.boolValue = value;
        }
    }
}
