using System;
using System.Collections.Generic;
using RainbowEngine.Core.Models;
using UnityEngine;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Single place that decides whether the game renders HD-2D 2x remastered textures (Resources/HD/)
    /// or the untouched 2006 original retro textures (Resources/Retro/).
    ///
    /// Defaults to HD-2D (UseHDAssets = true), persisted via PlayerPrefs, and broadcasts
    /// OnAssetModeChanged so active maps, props, characters, battle sprites, and HUDs hot-swap live.
    /// </summary>
    public static class HD2DSpriteSource
    {
        private const string PrefKeyUseHd = "RainbowCastle.UseHDAssets";
        private const int RetroFrameW = 16;
        private const int RetroFrameH = 24;
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        private static bool _prefLoaded;
        private static bool _useHdAssets = true;

        /// <summary>Fired whenever the player toggles between HD-2D (true) and Original Retro (false).</summary>
        public static event Action<bool> OnAssetModeChanged;

        /// <summary>
        /// True = HD-2D 2x remastered art (default); False = 2006 original retro pixel art.
        /// </summary>
        public static bool UseHDAssets
        {
            get
            {
                EnsurePrefLoaded();
                return _useHdAssets;
            }
            set => SetUseHDAssets(value);
        }

        private static void EnsurePrefLoaded()
        {
            if (_prefLoaded) return;
            _prefLoaded = true;
            try
            {
                _useHdAssets = PlayerPrefs.GetInt(PrefKeyUseHd, 1) != 0;
            }
            catch
            {
                _useHdAssets = true;
            }
        }

        public static void SetUseHDAssets(bool useHd, bool notify = true)
        {
            EnsurePrefLoaded();
            bool changed = _useHdAssets != useHd;
            _useHdAssets = useHd;
            try
            {
                PlayerPrefs.SetInt(PrefKeyUseHd, useHd ? 1 : 0);
                PlayerPrefs.Save();
            }
            catch
            {
                // Safe in headless/edit-mode tests where PlayerPrefs may not persist.
            }

            if (changed && notify)
            {
                OnAssetModeChanged?.Invoke(_useHdAssets);
            }
        }

        public static bool ToggleAssetMode()
        {
            bool next = !UseHDAssets;
            SetUseHDAssets(next, notify: true);
            return next;
        }

        public struct Sheet
        {
            public Texture2D Texture;
            public Texture2D NormalMap;
            public int Cols;
            public int Rows;
            public float PixelScale; // texture pixels per original pixel (1 = original art)
            public bool IsHd;
            public int IdleCol => GetIdleCol(Cols, Rows);
        }

        /// <summary>
        /// Neutral standing idle column for a character walk sheet:
        /// - 4x4 HD sheets: [0=IdleA, 1=IdleB(breath), 2=StrideA, 3=StrideB] -> Col 0
        /// - 3x4 Retro hero sheets: [0=StrideA, 1=NeutralStand, 2=StrideB] -> Col 1
        /// - 2x4 Retro NPC sheets / 1x1: Col 0
        /// </summary>
        public static int GetIdleCol(int cols, int rows) => (cols == 3 && rows == 4) ? 1 : 0;

        public static Texture2D Load(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (Cache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) tex.filterMode = FilterMode.Point;
            Cache[resourcePath] = tex;
            return tex;
        }

        /// <summary>
        /// Load baked NeoPixel linear tangent normal + micro-spec mask (RGBA) from Resources/NeoPixelNormals/.
        /// </summary>
        public static Texture2D LoadNormal(string baseResourcePath, bool bilinear = false)
        {
            if (string.IsNullOrEmpty(baseResourcePath)) return null;
            string nrmPath = $"NeoPixelNormals/{baseResourcePath}_nrm";
            if (Cache.TryGetValue(nrmPath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(nrmPath);
            if (tex != null) tex.filterMode = bilinear ? FilterMode.Bilinear : FilterMode.Point;
            Cache[nrmPath] = tex;
            return tex;
        }

        public static void ClearCache() => Cache.Clear();

        /// <summary>
        /// Load painterly HD-2D dialogue / HUD bust portrait (512x512 RGBA transparent watercolor)
        /// from Resources/HD/portrait/{spriteId}. Returns null in Original Retro mode (UseHDAssets == false)
        /// so callers fall back cleanly to the classic retro sprite frame.
        /// </summary>
        public static Texture2D LoadPortrait(int spriteId)
        {
            if (!UseHDAssets || spriteId <= 0) return null;
            string path = $"HD/portrait/{spriteId}";
            if (Cache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
            }
            Cache[path] = tex;
            return tex;
        }

        /// <summary>
        /// Load hand-drawn cel-shaded Boss / Demon Lord bust portrait (512x512 RGBA transparent)
        /// from Resources/HD/portrait/boss_{fighterImgId}. Returns null in Original Retro mode (UseHDAssets == false).
        /// </summary>
        public static Texture2D LoadBossPortrait(int fighterImgId)
        {
            if (!UseHDAssets || fighterImgId <= 0) return null;
            string path = $"HD/portrait/boss_{fighterImgId}";
            if (Cache.TryGetValue(path, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(path);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
            }
            Cache[path] = tex;
            return tex;
        }

        /// <summary>
        /// Load giant HD-2D multi-pose Boss battle action sheet (Resources/HD/fighter/boss_battle_{fighterImgId}.png,
        /// horizontal strip with 5, 10 or 12 poses, including high-density cinematic sheets)
        /// plus its frame-aware NeoPixel normal map. Returns empty Sheet if unavailable or in Retro mode.
        /// </summary>
        public static Sheet LoadBossBattlePoseSheet(int fighterImgId)
        {
            if (!UseHDAssets || fighterImgId <= 0) return default;
            string path = $"HD/fighter/boss_battle_{fighterImgId}";
            var tex = Load(path);
            if (tex == null) return default;
            int cols = 5;
            if (tex.height > 0)
            {
                if (tex.width >= tex.height * 11) cols = 12;
                else if (tex.width >= tex.height * 8) cols = 10;
            }
            return new Sheet
            {
                Texture = tex,
                NormalMap = LoadNormal(path, false),
                Cols = cols,
                Rows = 1,
                IsHd = true,
                PixelScale = 2f,
            };
        }

        /// <summary>
        /// Load dedicated HD-2D battle KO / fallen sprite (Resources/HD/sprite/ko_{spriteId}) and its baked NeoPixel normal map.
        /// Returns an empty Sheet in Original Retro mode (UseHDAssets == false) so callers cleanly fall back to the tilted retro pose.
        /// </summary>
        public static Sheet LoadHeroKoSheet(int spriteId)
        {
            if (!UseHDAssets || spriteId <= 0) return default;
            string path = $"HD/sprite/ko_{spriteId}";
            var tex = Load(path);
            if (tex == null) return default;
            return new Sheet
            {
                Texture = tex,
                NormalMap = LoadNormal(path, false),
                Cols = 1,
                Rows = 1,
                PixelScale = tex.height > 0 ? (float)tex.height / RetroFrameH : 2f,
                IsHd = true,
            };
        }

        /// <summary>
        /// Load dedicated HD-2D 8-pose hero battle action sheet (Resources/HD/sprite/battle_{spriteId}, 768x88 = 8x 96x88)
        /// and its baked NeoPixel normal map. Columns: 0=Windup, 1=Strike, 2=Chant, 3=Release, 4=Guard, 5=Hurt, 6=Victory, 7=Ready.
        /// </summary>
        public static Sheet LoadHeroBattlePoseSheet(int spriteId)
        {
            if (!UseHDAssets || spriteId <= 0) return default;
            string path = $"HD/sprite/battle_{spriteId}";
            var tex = Load(path);
            if (tex == null) return default;
            return new Sheet
            {
                Texture = tex,
                NormalMap = LoadNormal(path, false),
                Cols = 8,
                Rows = 1,
                PixelScale = tex.height > 0 ? (float)tex.height / RetroFrameH : 2f,
                IsHd = true,
            };
        }

        /// <summary>Walking / overworld sprite sheet for a sprite id; honors UseHDAssets toggle.</summary>
        public static Sheet LoadWalkSheet(int spriteId, string explicitPath = null)
        {
            var retro = Load($"Retro/sprite/{spriteId}");
            Texture2D hd = null;
            string hdPath = null;
            if (UseHDAssets)
            {
                if (!string.IsNullOrEmpty(explicitPath))
                {
                    hd = Load(explicitPath);
                    if (hd != null) hdPath = explicitPath;
                }
                if (hd == null)
                {
                    hd = Load($"HD/sprite/{spriteId}");
                    if (hd != null) hdPath = $"HD/sprite/{spriteId}";
                }
                if (hd == null)
                {
                    hd = Load($"HD/sprite/walk_{spriteId}");
                    if (hd != null) hdPath = $"HD/sprite/walk_{spriteId}";
                }
            }

            var sheet = new Sheet
            {
                Texture = hd ?? retro,
                NormalMap = hd != null && !string.IsNullOrEmpty(hdPath) ? LoadNormal(hdPath, false) : null,
                IsHd = hd != null,
                PixelScale = 1f,
            };
            if (sheet.Texture == null) return sheet;

            if (retro != null)
            {
                sheet.Rows = Mathf.Max(1, retro.height / RetroFrameH);
                if (hd != null && retro.height > 0)
                {
                    sheet.PixelScale = (float)hd.height / retro.height;
                    // Recognize high-craft 16x4 wide-cell hero sheets (1024x224 or 1024x256: 8f Idle + 8f Walk)
                    if (sheet.Rows == 4 && hd.width == 1024 && (hd.height == 224 || hd.height == 256))
                    {
                        sheet.Cols = 16;
                    }
                    else
                    {
                        // Derive column count from actual HD texture width when HD expanded columns beyond Retro
                        // (e.g. unified 4-col 128x192 HD Idle+Walk sheets over 2/3-col Retro).
                        float hdFrameW = RetroFrameW * sheet.PixelScale;
                        bool expandedCols = Mathf.Abs(hd.width - retro.width * sheet.PixelScale) > 1f;
                        sheet.Cols = (expandedCols && hdFrameW > 0.5f)
                            ? Mathf.Max(1, Mathf.RoundToInt(hd.width / hdFrameW))
                            : Mathf.Max(1, retro.width / RetroFrameW);
                    }
                }
                else
                {
                    sheet.Cols = Mathf.Max(1, retro.width / RetroFrameW);
                }
            }
            else
            {
                // HD sheet without an original: assume the pipeline's default 2x of 16x24 frames.
                sheet.PixelScale = 2f;
                sheet.Cols = Mathf.Max(1, sheet.Texture.width / (RetroFrameW * 2));
                sheet.Rows = Mathf.Max(1, sheet.Texture.height / (RetroFrameH * 2));
            }
            return sheet;
        }

        /// <summary>Battle image for a monster or hero actor; honors UseHDAssets toggle.</summary>
        public static Sheet LoadFighter(ActorDef def)
        {
            var sheet = new Sheet { PixelScale = 1f, Cols = 1, Rows = 1 };
            if (def == null) return sheet;
            Texture2D retro = def.FighterImgId > 0 ? Load($"Retro/fighter/{def.FighterImgId}") : null;
            Texture2D tex = null;
            string hdPath = null;
            if (UseHDAssets)
            {
                if (!string.IsNullOrEmpty(def.BattleSprite))
                {
                    tex = Load(def.BattleSprite);
                    if (tex != null) hdPath = def.BattleSprite;
                }
                if (tex == null && def.FighterImgId > 0)
                {
                    tex = Load($"HD/fighter/{def.FighterImgId}");
                    if (tex != null) hdPath = $"HD/fighter/{def.FighterImgId}";
                }
                if (tex == null && def.FighterImgId > 0)
                {
                    tex = Load($"HD/fighter/battle_{def.FighterImgId}");
                    if (tex != null) hdPath = $"HD/fighter/battle_{def.FighterImgId}";
                }
            }
            sheet.IsHd = tex != null;
            sheet.NormalMap = sheet.IsHd && !string.IsNullOrEmpty(hdPath) ? LoadNormal(hdPath, false) : null;
            if (tex == null) tex = retro;
            sheet.Texture = tex;
            if (tex == null) return sheet;

            if (def.SpritePixelScale > 0.01f && sheet.IsHd) sheet.PixelScale = def.SpritePixelScale;
            else if (sheet.IsHd && retro != null && retro.height > 0) sheet.PixelScale = Mathf.Max(1f, (float)tex.height / retro.height);
            return sheet;
        }

        /// <summary>Load fighter texture directly by fighter image id; honors UseHDAssets toggle.</summary>
        public static Texture2D LoadFighterById(int fighterImgId)
        {
            if (fighterImgId <= 0) return null;
            if (UseHDAssets)
            {
                var hd = Load($"HD/fighter/{fighterImgId}") ?? Load($"HD/fighter/battle_{fighterImgId}");
                if (hd != null) return hd;
            }
            return Load($"Retro/fighter/{fighterImgId}");
        }

        /// <summary>Load map tileset texture (8-column grid); honors UseHDAssets toggle.</summary>
        public static Texture2D LoadMappic(int mappicId)
        {
            if (UseHDAssets)
            {
                var hd = Load($"HD/mappic/{mappicId}");
                if (hd != null) return hd;
            }
            return Load($"Retro/mappic/{mappicId}");
        }

        /// <summary>Load NeoPixel baked normal+spec map for the active tileset (HD only; Retro returns null).</summary>
        public static Texture2D LoadMappicNormal(int mappicId)
        {
            if (!UseHDAssets || mappicId <= 0) return null;
            return LoadNormal($"HD/mappic/{mappicId}", false);
        }

        /// <summary>
        /// Load 3D billboard prop texture. Supports direct paths like "BattleArt/..." as well as
        /// "Retro/props/name", "HD/props/name", or "props/name" (honoring UseHDAssets toggle).
        /// </summary>
        public static Texture2D LoadProp(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (resourcePath.StartsWith("BattleArt/", StringComparison.Ordinal))
            {
                var direct = Resources.Load<Texture2D>(resourcePath);
                if (direct != null) direct.filterMode = FilterMode.Bilinear;
                return direct;
            }
            string sub = resourcePath;
            if (sub.StartsWith("Retro/", StringComparison.Ordinal)) sub = sub.Substring("Retro/".Length);
            else if (sub.StartsWith("HD/", StringComparison.Ordinal)) sub = sub.Substring("HD/".Length);

            if (UseHDAssets)
            {
                var hd = Load($"HD/{sub}");
                if (hd != null) return hd;
            }
            return Load($"Retro/{sub}") ?? Load(resourcePath);
        }

        /// <summary>Load baked NeoPixel normal+spec map for a 3D billboard prop (BattleArt or HD/props).</summary>
        public static Texture2D LoadPropNormal(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (resourcePath.StartsWith("BattleArt/", StringComparison.Ordinal))
            {
                return LoadNormal(resourcePath, true);
            }
            if (!UseHDAssets) return null;
            string sub = resourcePath;
            if (sub.StartsWith("Retro/", StringComparison.Ordinal)) sub = sub.Substring("Retro/".Length);
            else if (sub.StartsWith("HD/", StringComparison.Ordinal)) sub = sub.Substring("HD/".Length);
            return LoadNormal($"HD/{sub}", false);
        }
    }
}
