using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RainbowEngine.Unity.Audio;
using UnityEngine;

namespace RainbowEngine.Core.Tests
{
    public sealed class SymphonicAudioIntegrityTests
    {
        private static readonly int[] AllBgmIds = { 0, 1, 2, 3, 4, 5, 7, 8, 10, 11, 12, 13, 15, 16, 17, 18, 20, 21, 22, 23, 24 };
        private static readonly string[] Platforms = { "Windows", "macOS", "Android", "iOS" };

        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        [Test]
        public void All21SymphonicBgmHarkenPacks_ExistAcrossAll4PlatformsWithRealSymphonicPayload()
        {
            string packsRoot = Path.Combine(Application.streamingAssetsPath, "Audio", "GeneratedPacks");
            foreach (string platform in Platforms)
            {
                string platDir = Path.Combine(packsRoot, platform);
                Assert.IsTrue(Directory.Exists(platDir), $"Missing Harken platform pack directory: {platDir}");
                Assert.IsTrue(File.Exists(Path.Combine(platDir, "Init.bytes")), $"Missing {platform}/Init.bytes");

                foreach (int id in AllBgmIds)
                {
                    string bytesPath = Path.Combine(platDir, $"Play_BGM_{id}.bytes");
                    string jsonPath = Path.Combine(platDir, $"Play_BGM_{id}.json");
                    Assert.IsTrue(File.Exists(bytesPath), $"Missing {platform}/Play_BGM_{id}.bytes");
                    Assert.IsTrue(File.Exists(jsonPath), $"Missing {platform}/Play_BGM_{id}.json");

                    long size = new FileInfo(bytesPath).Length;
                    // Victory Fanfare (bgm_3) is ~4.8s one-shot (>40KB); all 15 looping orchestral BGMs are 44-69s (>400KB)
                    long minExpected = (id == 3) ? 40_000L : 400_000L;
                    Assert.GreaterOrEqual(
                        size,
                        minExpected,
                        $"{platform}/Play_BGM_{id}.bytes is unexpectedly small ({size} bytes < {minExpected})"
                    );
                }
            }
        }

        [Test]
        public void HarkenProjectBusGuids_MatchHD2DAudioManagerConstants()
        {
            string bussesDir = Path.Combine(RepoRoot, "audio", "RainbowCastleAudio", "Busses");
            Assert.IsTrue(Directory.Exists(bussesDir), $"Missing Harken Busses directory: {bussesDir}");

            string bgmBusFile = Path.Combine(bussesDir, $"BGM__{HD2DAudioManager.HarkenBgmBusGuid}.vp");
            string sfxBusFile = Path.Combine(bussesDir, $"SFX__{HD2DAudioManager.HarkenSfxBusGuid}.vp");
            string uiBusFile  = Path.Combine(bussesDir, $"UI__{HD2DAudioManager.HarkenUiBusGuid}.vp");

            Assert.IsTrue(File.Exists(bgmBusFile), $"HD2DAudioManager.HarkenBgmBusGuid does not match Harken BGM bus file: {bgmBusFile}");
            Assert.IsTrue(File.Exists(sfxBusFile), $"HD2DAudioManager.HarkenSfxBusGuid does not match Harken SFX bus file: {sfxBusFile}");
            Assert.IsTrue(File.Exists(uiBusFile),  $"HD2DAudioManager.HarkenUiBusGuid does not match Harken UI bus file: {uiBusFile}");
        }

        [Test]
        public void HarkenBgmLoopFlags_KeepVictoryFanfareOneShotAndAll20OthersLooping()
        {
            string layersDir = Path.Combine(RepoRoot, "audio", "RainbowCastleAudio", "Layers");
            Assert.IsTrue(Directory.Exists(layersDir), $"Missing Harken Layers directory: {layersDir}");

            foreach (int id in AllBgmIds)
            {
                string[] matches = Directory.GetFiles(layersDir, $"bgm_{id}__*.vp");
                Assert.AreEqual(1, matches.Length, $"Expected exactly one Harken layer .vp for bgm_{id}");
                string content = File.ReadAllText(matches[0]);
                bool hasInfiniteLoop = content.Contains("\"loopCount\": 0");
                if (id == 3)
                {
                    Assert.IsFalse(hasInfiniteLoop, "bgm_3 Victory Fanfare must remain non-looping one-shot.");
                }
                else
                {
                    Assert.IsTrue(hasInfiniteLoop, $"bgm_{id} must have loopCount: 0 for seamless looping.");
                }
                Assert.IsTrue(
                    content.Contains(HD2DAudioManager.HarkenBgmBusGuid.ToString()),
                    $"bgm_{id} must route to Harken BGM bus GUID ({HD2DAudioManager.HarkenBgmBusGuid})."
                );
            }
        }

        [Test]
        public void BattleBgmResolution_RoutesEveryBiomeToDedicatedTrackAndBossToBgm1()
        {
            // Boss/Forced battles always resolve to bgm_1 regardless of biome
            Assert.AreEqual(1, HD2DAudioManager.ResolveBattleBgmTrackId(true, 1));
            Assert.AreEqual(1, HD2DAudioManager.ResolveBattleBgmTrackId(true, 2));
            Assert.AreEqual(1, HD2DAudioManager.ResolveBattleBgmTrackId(true, 3));
            Assert.AreEqual(1, HD2DAudioManager.ResolveBattleBgmTrackId(true, 6));
            Assert.AreEqual(1, HD2DAudioManager.ResolveBattleBgmTrackId(true, 7));
            Assert.AreEqual(1, HD2DAudioManager.ResolveBattleBgmTrackId(true, 8));

            // Normal battles resolve to biome-specific symphonic tracks
            Assert.AreEqual(2,  HD2DAudioManager.ResolveBattleBgmTrackId(false, 1));  // Meadow Plains
            Assert.AreEqual(20, HD2DAudioManager.ResolveBattleBgmTrackId(false, 8));  // Mist Forest
            Assert.AreEqual(21, HD2DAudioManager.ResolveBattleBgmTrackId(false, 2));  // Crystal Cavern
            Assert.AreEqual(22, HD2DAudioManager.ResolveBattleBgmTrackId(false, 3));  // Castle / Tower
            Assert.AreEqual(23, HD2DAudioManager.ResolveBattleBgmTrackId(false, 6));  // Ancient Temple
            Assert.AreEqual(23, HD2DAudioManager.ResolveBattleBgmTrackId(false, 7));  // Dark Altar
            Assert.AreEqual(2,  HD2DAudioManager.ResolveBattleBgmTrackId(false, 99)); // Unknown fallback
        }

        [Test]
        public void All21CoreSfxHarkenPacks_ExistAcrossAll4PlatformsAndRouteToCorrectBus()
        {
            var uiActions = new HashSet<string>
            {
                "Play_SFX_UI_Cursor", "Play_SFX_UI_Confirm", "Play_SFX_UI_Cancel", "Play_SFX_Dialog_Blip",
                "Play_SFX_Shop_Coin", "Play_SFX_Equip_Clink", "Play_SFX_Save_Chime"
            };
            var allSfx = HD2DAudioManager.AllPreloadSfxActions;
            Assert.AreEqual(21, allSfx.Count, "Expected exactly 21 preloaded core SFX actions.");

            string packsRoot = Path.Combine(Application.streamingAssetsPath, "Audio", "GeneratedPacks");
            foreach (string platform in Platforms)
            {
                string platDir = Path.Combine(packsRoot, platform);
                foreach (string action in allSfx)
                {
                    string bytesPath = Path.Combine(platDir, $"{action}.bytes");
                    string jsonPath  = Path.Combine(platDir, $"{action}.json");
                    Assert.IsTrue(File.Exists(bytesPath), $"Missing {platform}/{action}.bytes");
                    Assert.IsTrue(File.Exists(jsonPath),  $"Missing {platform}/{action}.json");
                    long size = new FileInfo(bytesPath).Length;
                    Assert.GreaterOrEqual(size, 2_000L, $"{platform}/{action}.bytes is unexpectedly small ({size} bytes)");
                }
            }

            string layersDir = Path.Combine(RepoRoot, "audio", "RainbowCastleAudio", "Layers");
            foreach (string action in allSfx)
            {
                string soundName = "sfx_" + action.Substring("Play_SFX_".Length).ToLowerInvariant();
                string[] matches = Directory.GetFiles(layersDir, $"{soundName}__*.vp");
                Assert.AreEqual(1, matches.Length, $"Expected exactly one Harken layer .vp for {soundName}");
                string content = File.ReadAllText(matches[0]);
                Guid expectedBus = uiActions.Contains(action) ? HD2DAudioManager.HarkenUiBusGuid : HD2DAudioManager.HarkenSfxBusGuid;
                Assert.IsTrue(
                    content.Contains(expectedBus.ToString()),
                    $"{soundName} must route to {(uiActions.Contains(action) ? "UI" : "SFX")} bus GUID ({expectedBus})."
                );
            }
        }

        [Test]
        public void ExistingOpeningCinemaAndBattleVfxAudioAssets_RemainIntact()
        {
            string[] openingClips =
            {
                "bgm_11", "bgm_15", "bgm_16", "bgm_17", "bgm_18",
                "sfx_magic_explode", "sfx_magic_fire", "sfx_magic_heal",
                "sfx_magic_thunder", "sfx_magic_wind", "sfx_sky_waterfall"
            };
            foreach (string clip in openingClips)
            {
                Assert.IsNotNull(
                    Resources.Load<AudioClip>($"Audio/OpeningCinema/{clip}"),
                    $"OpeningCinema clip missing: {clip}"
                );
            }

            string[] battleVfxClips =
            {
                "sfx_vfx_dark", "sfx_vfx_elf_arrow", "sfx_vfx_meteor",
                "sfx_vfx_rainbow_nova", "sfx_vfx_slash", "sfx_vfx_thunder"
            };
            foreach (string clip in battleVfxClips)
            {
                Assert.IsNotNull(
                    Resources.Load<AudioClip>($"Audio/BattleVfxSfx/{clip}"),
                    $"BattleVfxSfx clip missing: {clip}"
                );
            }
        }
    }
}
