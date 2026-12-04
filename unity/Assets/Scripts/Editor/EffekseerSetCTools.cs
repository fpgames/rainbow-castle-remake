using System;
using System.IO;
using System.Linq;
using Effekseer;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.HD2D;
using UnityEditor;
using UnityEngine;

namespace RainbowEngine.Editor
{
    public static class EffekseerSetCTools
    {
        [MenuItem("RainbowEngine/Effekseer/1. Ensure URP Settings Asset")]
        public static void EnsureUrpSettingsAsset()
        {
            const string path = "Assets/Resources/EffekseerSettings.asset";
            var asset = AssetDatabase.LoadAssetAtPath<EffekseerSettings>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<EffekseerSettings>();
                AssetDatabase.CreateAsset(asset, path);
            }

            asset.RendererType = EffekseerRendererType.Unity;
            asset.enableURPRasterPass = true;
            asset.enableDistortion = false;
            asset.enableDepth = false;
            asset.MaintainGammaColorInLinearSpace = true;
            asset.DoStartNetworkAutomatically = false;
            asset.drawInSceneView = true;

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[EffekseerSetCTools] Saved {path}: RendererType={asset.RendererType}, URPRaster={asset.enableURPRasterPass}, MaintainGammaInLinear={asset.MaintainGammaColorInLinearSpace}");
        }

        [MenuItem("RainbowEngine/Effekseer/2. Audit 18 Set C Assets")]
        public static void AuditSetCAssets()
        {
            int ok = 0;
            int missing = 0;
            foreach (string key in HD2DEffekseerVfxPlayer.AllKeys.OrderBy(k => k))
            {
                var spec = HD2DEffekseerVfxPlayer.GetSpec(key);
                var asset = Resources.Load<EffekseerEffectAsset>($"Effekseer/{spec.ResourcePath}");
                if (asset != null)
                {
                    ok++;
                    int texCount = asset.textureResources != null ? asset.textureResources.Length : 0;
                    int nullTex = asset.textureResources != null ? asset.textureResources.Count(t => t == null || t.texture == null) : 0;
                    int mdlCount = asset.modelResources != null ? asset.modelResources.Length : 0;
                    int nullMdl = asset.modelResources != null ? asset.modelResources.Count(m => m == null || m.asset == null) : 0;
                    Debug.Log($"[EffekseerAudit] OK '{key}' -> {spec.ResourcePath} (bytes={asset.efkBytes?.Length ?? 0}, tex={texCount}, nullTex={nullTex}, mdl={mdlCount}, nullMdl={nullMdl})");
                }
                else
                {
                    missing++;
                    Debug.LogError($"[EffekseerAudit] MISSING '{key}' -> Effekseer/{spec.ResourcePath}");
                }
            }
            Debug.Log($"[EffekseerAudit] Summary: {ok} OK, {missing} MISSING.");
        }

        [MenuItem("RainbowEngine/Effekseer/3. Capture 18 Set C Battle Frames (PlayMode)")]
        public static void CaptureSetCBattleAuditMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[EffekseerSetCTools] Enter PlayMode first before running Capture 18 Set C Battle Frames.");
                return;
            }
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string outDir = Path.Combine(repoRoot, "project-hub", "screenshots", "effekseer_audit");
            HD2DDemoRecorder.CaptureSetCBattleAudit(outDir);
            Debug.Log($"[EffekseerSetCTools] Started PlayMode Set C 3D battle audit capture -> {outDir}");
        }

        [MenuItem("RainbowEngine/Effekseer/4. Bake 18 Set C Studio Flipbooks (PlayMode)")]
        public static void BakeSetCStudioFlipbooksMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogError("[EffekseerSetCTools] Enter PlayMode first before running Bake 18 Set C Studio Flipbooks.");
                return;
            }
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources", "VFX", "Flipbooks_Octopath"));
            HD2DDemoRecorder.BakeSetCStudioFlipbooks(outDir);
            Debug.Log($"[EffekseerSetCTools] Started PlayMode Set C Studio flipbook bake -> {outDir}");
        }
    }
}
