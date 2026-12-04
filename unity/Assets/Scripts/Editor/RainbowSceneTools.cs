using System.IO;
using RainbowEngine.Core.Database;
using RainbowEngine.Unity.HD2D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Authoring & AI-friendly menu tools for building HD-2D scenes from any ContentPack
    /// (works for Rainbow Castle 1, 2, 3 and spin-offs).
    /// </summary>
    public static class RainbowSceneTools
    {
        [MenuItem("Rainbow Castle/Build HD-2D Scene (SC1003 Rainbow Castle)", false, 10)]
        public static void BuildRainbowCastleSC1003()
        {
            BuildAndSaveScene("rc1", 1003, 20, 24);
        }

        [MenuItem("Rainbow Castle/Build HD-2D Scene (SC1006 East Asia Overworld)", false, 11)]
        public static void BuildEastAsiaSC1006()
        {
            BuildAndSaveScene("rc1", 1006, -1, -1);
        }

        [MenuItem("Rainbow Castle/Build HD-2D Scene (SC1007 Yagutai Village)", false, 12)]
        public static void BuildYagutaiSC1007()
        {
            BuildAndSaveScene("rc1", 1007, -1, -1);
        }

        public static void BuildAndSaveScene(string packId, int sceneId, int spawnX, int spawnY)
        {
            var packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", packId);
            var db = ContentDatabase.LoadFromDirectory(packPath);

            // Start a clean empty scene
            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var result = HD2DMapBuilder.BuildScene(db, sceneId, spawnX, spawnY);
            if (result == null)
            {
                Debug.LogError($"[RainbowSceneTools] Failed to build SC{sceneId}.");
                return;
            }

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Scenes"));
            string sceneAssetPath = $"Assets/Scenes/VerticalSlice_SC{sceneId}.unity";
            EditorSceneManager.SaveScene(newScene, sceneAssetPath);
            AssetDatabase.Refresh();

            // Focus Scene View camera onto the hero courtyard so the user sees it immediately
            if (SceneView.lastActiveSceneView != null && result.PlayerObject != null)
            {
                SceneView.lastActiveSceneView.LookAt(
                    result.PlayerObject.transform.position + new Vector3(0f, 1.0f, 0f),
                    Quaternion.Euler(35f, 0f, 0f),
                    15f);
                SceneView.lastActiveSceneView.Repaint();
            }

            Debug.Log($"[RainbowSceneTools] Built & saved HD-2D scene '{sceneAssetPath}' ({result.Scene.Name}, {result.Map.Width}x{result.Map.Height}, {result.SpawnedNpcs} NPCs).");
        }
    }
}
