using System;
using UnityEngine;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Cross-platform Display Settings helper for Desktop (Fullscreen / Windowed + 16:9 Presets)
    /// persisted cleanly to PlayerPrefs. Automatically hidden on Mobile platforms.
    /// </summary>
    public static class RainbowDisplaySettings
    {
        public const string PrefMode = "RainbowCastle.Display.Mode";
        public const string PrefPresetIndex = "RainbowCastle.Display.PresetIndex";

        public readonly struct DisplayPreset
        {
            public readonly string Label;
            public readonly int Width;
            public readonly int Height;
            public readonly bool Fullscreen;

            public DisplayPreset(string label, int width, int height, bool fullscreen)
            {
                Label = label;
                Width = width;
                Height = height;
                Fullscreen = fullscreen;
            }
        }

        private static readonly DisplayPreset[] DesktopPresets =
        {
            new DisplayPreset("无边框全屏", 0, 0, true),
            new DisplayPreset("窗口 1920 × 1080", 1920, 1080, false),
            new DisplayPreset("窗口 1600 × 900", 1600, 900, false),
            new DisplayPreset("窗口 1280 × 720", 1280, 720, false),
        };

        public static bool IsDesktopDisplaySupported => !Application.isMobilePlatform;

        public static int CurrentPresetIndex
        {
            get
            {
                int saved = PlayerPrefs.GetInt(PrefPresetIndex, -1);
                if (saved >= 0 && saved < DesktopPresets.Length) return saved;
                return Screen.fullScreen ? 0 : ResolveWindowedPresetIndex(Screen.width, Screen.height);
            }
        }

        public static string CurrentDisplayLabel
        {
            get
            {
                if (!IsDesktopDisplaySupported) return "自适应全屏";
                int idx = CurrentPresetIndex;
                return DesktopPresets[Mathf.Clamp(idx, 0, DesktopPresets.Length - 1)].Label;
            }
        }

        public static string CycleDisplayPreset(int delta = 1)
        {
            if (!IsDesktopDisplaySupported) return CurrentDisplayLabel;
            int next = (CurrentPresetIndex + delta + DesktopPresets.Length) % DesktopPresets.Length;
            ApplyPreset(next);
            return DesktopPresets[next].Label;
        }

        public static void ApplySavedDisplaySettings()
        {
            if (!IsDesktopDisplaySupported || Application.isEditor) return;
            int saved = PlayerPrefs.GetInt(PrefPresetIndex, -1);
            if (saved >= 0 && saved < DesktopPresets.Length)
            {
                ApplyPreset(saved, persist: false);
            }
        }

        public static void ApplyPreset(int index, bool persist = true)
        {
            if (!IsDesktopDisplaySupported) return;
            int clamped = Mathf.Clamp(index, 0, DesktopPresets.Length - 1);
            var preset = DesktopPresets[clamped];

            if (persist)
            {
                PlayerPrefs.SetInt(PrefPresetIndex, clamped);
                PlayerPrefs.SetInt(PrefMode, preset.Fullscreen ? 1 : 0);
                PlayerPrefs.Save();
            }

            if (Application.isEditor) return;

            if (preset.Fullscreen)
            {
                var native = Screen.currentResolution;
                int w = native.width > 0 ? native.width : 1920;
                int h = native.height > 0 ? native.height : 1080;
                Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            }
            else
            {
                int maxW = Math.Max(1280, Display.main.systemWidth);
                int maxH = Math.Max(720, Display.main.systemHeight);
                int w = Math.Min(preset.Width, maxW);
                int h = Math.Min(preset.Height, maxH);
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
            }
        }

        private static int ResolveWindowedPresetIndex(int width, int height)
        {
            if (width >= 1800) return 1;
            if (width >= 1440) return 2;
            return 3;
        }
    }
}
