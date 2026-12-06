using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Incremental Windows Standalone Playtest Player (.exe) builder.
    /// Produces a lightweight (~250 MB RAM), physically isolated executable with embedded
    /// HD2DPlaytestHttpServer so AI playtests &amp; cutscene recordings never collide with the main Unity Editor.
    /// </summary>
    public static class RainbowPlaytestPlayerBuilder
    {
        private const string Group = "rc";
        private const string DefaultOutputRel = "../builds/playtest/RainbowCastlePlaytest.exe";

        [CliGroupCommand(Group, "Build isolated Windows Standalone Playtest Player (.exe) for fast, zero-interference AI playtesting.", Effect = CommandEffect.Additive)]
        internal static ExitCode BuildPlaytestPlayer(
            CommandContext cmd,
            [CliArg("output-path", "Output .exe path relative to unity/ or absolute (default: ../builds/playtest/RainbowCastlePlaytest.exe)")] string outputPath = DefaultOutputRel,
            [CliArg("development", "Enable Development build for faster incremental builds & log diagnostics (default: true)")] bool development = true)
        {
            var result = BuildInternal(outputPath, development);
            cmd.Result.Write(result);
            return result.TryGetValue("ok", out var okVal) && okVal is bool b && b ? ExitCode.Success : ExitCode.Failed;
        }

        /// <summary>
        /// Batch-mode entry point compatible with `unity build --execute-method RainbowEngine.Editor.RainbowPlaytestPlayerBuilder.PerformBuild`.
        /// </summary>
        public static void PerformBuild()
        {
            string outPath = DefaultOutputRel;
            bool development = true;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if ((args[i] == "-buildOutput" || args[i] == "--output-path") && i + 1 < args.Length)
                {
                    outPath = args[i + 1];
                }
                else if (args[i] == "--release" || args[i] == "-release" || args[i] == "--development=false")
                {
                    development = false;
                }
            }

            var res = BuildInternal(outPath, development: development);
            if (!(res.TryGetValue("ok", out var okVal) && okVal is bool b && b))
            {
                throw new Exception($"Playtest Player build failed: {res["error"]}");
            }
        }

        private static Dictionary<string, object> BuildInternal(string outputPath, bool development)
        {
            if (EditorApplication.isPlaying)
            {
                return new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = "Cannot build Playtest Player while Unity Editor is in PlayMode. Stop PlayMode first."
                };
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string fullExePath = Path.IsPathRooted(outputPath)
                ? Path.GetFullPath(outputPath)
                : Path.GetFullPath(Path.Combine(projectRoot, outputPath));

            string outDir = Path.GetDirectoryName(fullExePath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            const string primaryGameScene = "Assets/Scenes/VerticalSlice_SC1003.unity";
            string[] scenes;
            if (File.Exists(Path.Combine(projectRoot, primaryGameScene)))
            {
                scenes = new[] { primaryGameScene };
            }
            else
            {
                scenes = EditorBuildSettings.scenes
                    .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                    .Select(s => s.path)
                    .ToArray();
            }

            // Temporarily apply clean 1280x720 windowed background-safe player settings without dirtying ProjectSettings
            bool prevRunInBg = PlayerSettings.runInBackground;
            FullScreenMode prevFullScreen = PlayerSettings.fullScreenMode;
            int prevWidth = PlayerSettings.defaultScreenWidth;
            int prevHeight = PlayerSettings.defaultScreenHeight;
            bool prevResizable = PlayerSettings.resizableWindow;

            try
            {
                PlayerSettings.runInBackground = true;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.resizableWindow = true;

                var options = BuildOptions.None;
                if (development) options |= BuildOptions.Development;

                var buildOptions = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = fullExePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = options,
                };

                BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    return new Dictionary<string, object>
                    {
                        ["ok"] = true,
                        ["outputPath"] = fullExePath,
                        ["target"] = summary.platform.ToString(),
                        ["totalTimeSec"] = Math.Round(summary.totalTime.TotalSeconds, 2),
                        ["totalSizeBytes"] = summary.totalSize,
                        ["totalErrors"] = summary.totalErrors,
                        ["totalWarnings"] = summary.totalWarnings,
                        ["scenes"] = scenes,
                    };
                }

                return new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = $"Build {summary.result} (errors={summary.totalErrors}, warnings={summary.totalWarnings})",
                    ["outputPath"] = fullExePath,
                    ["totalErrors"] = summary.totalErrors,
                    ["totalWarnings"] = summary.totalWarnings,
                };
            }
            finally
            {
                PlayerSettings.runInBackground = prevRunInBg;
                PlayerSettings.fullScreenMode = prevFullScreen;
                PlayerSettings.defaultScreenWidth = prevWidth;
                PlayerSettings.defaultScreenHeight = prevHeight;
                PlayerSettings.resizableWindow = prevResizable;
            }
        }
    }
}
