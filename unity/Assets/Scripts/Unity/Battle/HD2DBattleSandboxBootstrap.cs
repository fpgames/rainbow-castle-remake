using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RainbowEngine.Unity.Battle
{
    [Serializable]
    public sealed class BattleSandboxPresetCatalog
    {
        [JsonProperty("schemaVersion")] public int SchemaVersion = 1;
        [JsonProperty("defaultPresetId")] public string DefaultPresetId = "arena_castle_boss";
        [JsonProperty("presets")] public List<BattleSandboxPreset> Presets = new List<BattleSandboxPreset>();
    }

    [Serializable]
    public sealed class BattleSandboxPreset
    {
        [JsonProperty("id")] public string Id = "";
        [JsonProperty("category")] public string Category = "arenas";
        [JsonProperty("label")] public string Label = "";
        [JsonProperty("description")] public string Description = "";
        [JsonProperty("bgId")] public int BgId = 3;
        [JsonProperty("canRun")] public bool CanRun = true;
        [JsonProperty("loseIsGameOver")] public bool LoseIsGameOver;
        [JsonProperty("heroIds")] public List<int> HeroIds = new List<int>();
        [JsonProperty("heroLevel")] public int HeroLevel = 10;
        [JsonProperty("enemyIds")] public List<int> EnemyIds = new List<int>();
        [JsonProperty("fallenHeroIndices")] public List<int> FallenHeroIndices = new List<int>();
        [JsonProperty("woundedHeroIndices")] public List<int> WoundedHeroIndices = new List<int>();
        [JsonProperty("enemyHpOverride")] public int EnemyHpOverride;
        [JsonProperty("giveAllBattleItems")] public bool GiveAllBattleItems = true;
        [JsonProperty("extraHeroSkills")] public Dictionary<string, List<int>> ExtraHeroSkills = new Dictionary<string, List<int>>();

        public BattleSandboxLaunchSpec ToLaunchSpec()
        {
            var spec = new BattleSandboxLaunchSpec
            {
                PresetId = Id ?? "",
                Label = string.IsNullOrEmpty(Label) ? Id : Label,
                BgId = BgId > 0 ? BgId : 3,
                CanRun = CanRun,
                LoseIsGameOver = LoseIsGameOver,
                HeroIds = HeroIds != null && HeroIds.Count > 0 ? new List<int>(HeroIds) : new List<int> { 1, 2 },
                HeroLevel = Mathf.Clamp(HeroLevel, 1, 28),
                EnemyIds = EnemyIds != null && EnemyIds.Count > 0 ? new List<int>(EnemyIds) : new List<int> { 14 },
                FallenHeroIndices = FallenHeroIndices != null ? new List<int>(FallenHeroIndices) : new List<int>(),
                WoundedHeroIndices = WoundedHeroIndices != null ? new List<int>(WoundedHeroIndices) : new List<int>(),
                EnemyHpOverride = Math.Max(0, EnemyHpOverride),
                GiveAllBattleItems = GiveAllBattleItems,
                ExtraHeroSkills = new Dictionary<int, List<int>>(),
            };
            if (ExtraHeroSkills != null)
            {
                foreach (var kv in ExtraHeroSkills)
                {
                    if (int.TryParse(kv.Key, out int heroIdx) && kv.Value != null)
                    {
                        spec.ExtraHeroSkills[heroIdx] = new List<int>(kv.Value);
                    }
                }
            }
            return spec;
        }
    }

    public sealed class BattleSandboxLaunchSpec
    {
        public string PresetId = "";
        public string Label = "自定义战斗";
        public int BgId = 3;
        public bool CanRun = true;
        public bool LoseIsGameOver;
        public List<int> HeroIds = new List<int> { 1, 2 };
        public int HeroLevel = 10;
        public List<int> EnemyIds = new List<int> { 14 };
        public List<int> FallenHeroIndices = new List<int>();
        public List<int> WoundedHeroIndices = new List<int>();
        public int EnemyHpOverride;
        public bool GiveAllBattleItems = true;
        public bool GrantReviveSkillToAll;
        public Dictionary<int, List<int>> ExtraHeroSkills = new Dictionary<int, List<int>>();
    }

    /// <summary>
    /// Dedicated, lightweight standalone Battle Simulator & Sandbox Bootstrap for BattleSandbox.unity.
    /// - Reuses 100% of the production combat stack (BattleSession, HD2DBattlePresenter, HD2DBattleStage,
    ///   HD2DBattleVfxSystem, HD2DBattleHud, HD2DAudioManager) without loading overworld maps or NPCs.
    /// - Provides a collapsible in-game configurator (F2) + pure-capture toggle (H) + preset playlist
    ///   (prev/replay/next) for humans, and clean structured runtime APIs for Agent CLI automation.
    /// </summary>
    public sealed class HD2DBattleSandboxBootstrap : MonoBehaviour
    {
        public static HD2DBattleSandboxBootstrap ActiveInstance { get; private set; }

        public string PackId = "rc1";
        public string InitialPresetId = "arena_castle_boss";
        public bool StartWithDrawerOpen = false;

        public ContentDatabase CurrentDatabase => _db;
        public GameState CurrentState => _state;
        public HD2DBattlePresenter BattlePresenter => _battlePresenter;
        public HD2DBattleStage BattleStage => _battlePresenter != null ? _battlePresenter.GetComponent<HD2DBattleStage>() : null;
        public HD2DBattleVfxSystem BattleVfx => _battlePresenter != null ? _battlePresenter.GetComponent<HD2DBattleVfxSystem>() : null;
        public BattleSandboxPresetCatalog Catalog => _catalog;
        public BattleSandboxLaunchSpec CurrentSpec => _currentSpec;
        public int CurrentPresetIndex => _currentPresetIndex;
        public int CurrentArenaBgId => _currentSpec != null ? _currentSpec.BgId : 3;
        public bool IsDrawerOpen => _drawerOpen;
        public bool IsOverlayVisible => _overlayVisible;
        public string LastOutcomeSummary => _lastOutcomeSummary;

        private static readonly int[] ArenaBgIds = { 1, 2, 3, 6, 7, 8 };
        private static readonly string[] ArenaBgNames = { "1 草原", "2 洞窟", "3 古堡", "6 神殿", "7 魔神殿", "8 幽林" };
        private static readonly int[] PlayableHeroPool = { 1, 2, 3, 4, 5 };

        private ContentDatabase _db;
        private GameState _state;
        private HD2DBattlePresenter _battlePresenter;
        private BattleSandboxPresetCatalog _catalog;
        private BattleSandboxLaunchSpec _currentSpec;
        private int _currentPresetIndex = -1;
        private string _lastOutcomeSummary = "";

        private List<ActorDef> _allEnemies = new List<ActorDef>();
        private List<ActorDef> _filteredEnemies = new List<ActorDef>();

        // Custom builder editor state
        private readonly int[] _customHeroSlots = { 1, 2, 0, 0 }; // 0 = empty
        private readonly List<int> _customEnemyIds = new List<int> { 14 };
        private int _customBgId = 3;
        private int _customHeroLevel = 12;
        private bool _customCanRun = true;
        private bool _customGiveAllItems = true;
        private bool _customFirstHeroFallen;
        private bool _customGrantReviveSkill;
        private int _enemyFilterMode; // 0=All, 1=Boss, 2=Wild
        private int _presetCategoryFilter; // 0=All, 1=arenas, 2=bosses, 3=formations, 4=qa
        private int _vfxGroupFilter; // 0=All, 1..8=groups
        private int _activeTab; // 0=Presets, 1=Custom, 2=VfxLab

        // Overlay UGUI references
        private Canvas _overlayCanvas;
        private GameObject _topBarRoot;
        private Text _topBarTitleText;
        private GameObject _drawerRoot;
        private RectTransform _drawerBodyContainer;
        private Button _tabPresetsBtn;
        private Button _tabCustomBtn;
        private Button _tabVfxLabBtn;
        private Text _statusFooterText;
        private GameObject _postBattleBanner;
        private Text _postBattleText;
        private bool _drawerOpen;
        private bool _overlayVisible = true;
        private Font _font;

        private void Awake()
        {
            ActiveInstance = this;
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
        }

        private void Start()
        {
            EnsureCameraAndPostProcessing();
            EnsureEventSystem();
            HD2DAudioManager.EnsureInstance();

            _font = JRPGUiArt.GameFont;
            ReloadPackAndPresets();

            _battlePresenter = GetComponent<HD2DBattlePresenter>();
            if (_battlePresenter == null) _battlePresenter = gameObject.AddComponent<HD2DBattlePresenter>();
            _battlePresenter.Configure(_font);

            BuildSandboxOverlayUi();
            SetDrawerOpen(StartWithDrawerOpen);
            SetOverlayVisible(true);

            string startId = !string.IsNullOrWhiteSpace(InitialPresetId)
                ? InitialPresetId
                : (_catalog?.DefaultPresetId ?? "");
            if (!StartPresetById(startId))
            {
                if (_catalog?.Presets != null && _catalog.Presets.Count > 0)
                    StartPresetByIndex(0);
                else
                    StartCustomBattle(new BattleSandboxLaunchSpec());
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f2Key.wasPressedThisFrame)
            {
                if (!_overlayVisible) SetOverlayVisible(true);
                SetDrawerOpen(!_drawerOpen);
            }
            else if (kb.hKey.wasPressedThisFrame)
            {
                SetOverlayVisible(!_overlayVisible);
            }
            else if (kb.f5Key.wasPressedThisFrame)
            {
                ReplayCurrentBattle();
            }
            else if (kb.leftBracketKey.wasPressedThisFrame)
            {
                StartPrevPreset();
            }
            else if (kb.rightBracketKey.wasPressedThisFrame)
            {
                StartNextPreset();
            }
        }

        public void ReloadPackAndPresets()
        {
            string packDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", PackId);
            _db = ContentDatabase.LoadFromDirectory(packDir);

            _allEnemies = _db.Actors.Values
                .Where(a => !a.IsPlayable)
                .OrderBy(a => a.Id)
                .ToList();
            RebuildFilteredEnemyPool();

            string presetPath = Path.Combine(packDir, "battle_sandbox_presets.json");
            _catalog = LoadPresetsFromFile(presetPath);
            if (_catalog == null || _catalog.Presets == null || _catalog.Presets.Count == 0)
            {
                _catalog = BuildFallbackCatalog();
            }
        }

        public static BattleSandboxPresetCatalog LoadPresetsFromFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                string raw = File.ReadAllText(path);
                return JsonConvert.DeserializeObject<BattleSandboxPresetCatalog>(raw);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HD2DBattleSandbox] Failed to load presets from {path}: {ex.Message}");
                return null;
            }
        }

        public bool StartPresetById(string presetId, bool? hideUi = null, bool? openDrawer = null)
        {
            if (_catalog?.Presets == null || string.IsNullOrWhiteSpace(presetId)) return false;
            int idx = _catalog.Presets.FindIndex(p => string.Equals(p.Id, presetId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return false;
            return StartPresetByIndex(idx, hideUi, openDrawer);
        }

        public bool StartPresetByIndex(int index, bool? hideUi = null, bool? openDrawer = null)
        {
            if (_catalog?.Presets == null || _catalog.Presets.Count == 0) return false;
            int count = _catalog.Presets.Count;
            int norm = ((index % count) + count) % count;
            _currentPresetIndex = norm;
            var preset = _catalog.Presets[norm];
            var spec = preset.ToLaunchSpec();
            SyncCustomFieldsFromSpec(spec);
            StartCustomBattle(spec, isPresetLaunch: true);

            if (hideUi.HasValue) SetOverlayVisible(!hideUi.Value);
            if (openDrawer.HasValue) SetDrawerOpen(openDrawer.Value);
            return true;
        }

        public bool StartNextPreset()
        {
            if (_catalog?.Presets == null || _catalog.Presets.Count == 0) return false;
            int next = _currentPresetIndex < 0 ? 0 : (_currentPresetIndex + 1) % _catalog.Presets.Count;
            return StartPresetByIndex(next);
        }

        public bool StartPrevPreset()
        {
            if (_catalog?.Presets == null || _catalog.Presets.Count == 0) return false;
            int prev = _currentPresetIndex < 0 ? _catalog.Presets.Count - 1 : (_currentPresetIndex - 1 + _catalog.Presets.Count) % _catalog.Presets.Count;
            return StartPresetByIndex(prev);
        }

        public bool ReplayCurrentBattle()
        {
            if (_currentSpec == null) return StartPresetByIndex(0);
            StartCustomBattle(_currentSpec, isPresetLaunch: _currentPresetIndex >= 0);
            return true;
        }

        public void StartCustomBattle(BattleSandboxLaunchSpec spec, bool isPresetLaunch = false)
        {
            if (_db == null) ReloadPackAndPresets();
            if (_battlePresenter == null) return;
            if (spec == null) spec = new BattleSandboxLaunchSpec();

            if (!isPresetLaunch)
            {
                _currentPresetIndex = -1;
                if (string.IsNullOrWhiteSpace(spec.Label)) spec.Label = "自定义战斗";
            }

            _currentSpec = spec;
            _lastOutcomeSummary = "";
            if (_postBattleBanner != null) _postBattleBanner.SetActive(false);

            // Abort any running battle cleanly so stage/HUD/coroutines reset deterministically
            _battlePresenter.ForceAbortBattle();

            int flagCount = _db.Manifest != null && _db.Manifest.FlagCount > 0 ? _db.Manifest.FlagCount : 154;
            _state = new GameState(PackId, flagCount)
            {
                CurrentSceneId = 1003,
                Gold = 9999,
            };

            // Build party (1..4 playable heroes) at exact configured level with authentic learnTable skills
            var heroIds = (spec.HeroIds != null && spec.HeroIds.Count > 0 ? spec.HeroIds : new List<int> { 1, 2 })
                .Take(4)
                .ToList();
            int heroLv = Mathf.Clamp(spec.HeroLevel, 1, _db.Rules != null ? _db.Rules.MaxLevel : 28);

            for (int i = 0; i < heroIds.Count; i++)
            {
                var def = _db.GetActor(heroIds[i]);
                if (def == null) continue;
                var member = BuildHeroStateAtLevel(def, heroLv);
                if (spec.GrantReviveSkillToAll && !member.KnownSkills.Contains(72))
                    member.KnownSkills.Add(72);
                if (spec.ExtraHeroSkills != null && spec.ExtraHeroSkills.TryGetValue(i, out var extra))
                {
                    foreach (int skId in extra)
                        if (!member.KnownSkills.Contains(skId)) member.KnownSkills.Add(skId);
                }
                if (spec.FallenHeroIndices != null && spec.FallenHeroIndices.Contains(i))
                {
                    member.CurrentHp = 0;
                    member.CurrentMp = 0;
                }
                else if (spec.WoundedHeroIndices != null && spec.WoundedHeroIndices.Contains(i))
                {
                    member.CurrentHp = Mathf.Max(1, Mathf.RoundToInt(member.MaxHp * 0.52f));
                }
                _state.Party.Add(member);
            }

            if (_state.Party.Count == 0)
            {
                var fallback = _db.GetActor(1);
                if (fallback != null) _state.Party.Add(BuildHeroStateAtLevel(fallback, heroLv));
            }

            // Seed battle consumables so Item drawer & revive tests work immediately
            if (spec.GiveAllBattleItems)
            {
                foreach (var item in _db.Items.Values.Where(it => it.IsBattleConsumable))
                    _state.AddItem(item.Id, 5);
            }
            else
            {
                _state.AddItem(30, 5);
                _state.AddItem(33, 3);
                _state.AddItem(35, 2);
            }

            // Validate enemy IDs (1..5 enemies)
            var enemyIds = (spec.EnemyIds != null ? spec.EnemyIds : new List<int>())
                .Where(id => _db.GetActor(id) != null)
                .Take(5)
                .ToArray();
            if (enemyIds.Length == 0) enemyIds = new[] { 14 };

            int bgId = spec.BgId > 0 ? spec.BgId : 3;

            _battlePresenter.StartBattle(
                _db,
                _state,
                enemyIds,
                spec.CanRun,
                spec.LoseIsGameOver,
                HandleBattleCompleted,
                bgId,
                exploreCamRig: null);

            // Apply optional enemy HP override for quick Victory/Level-Up OR high-HP VFX showcase testing
            if (spec.EnemyHpOverride > 0 && _battlePresenter.ActiveSession != null)
            {
                foreach (var e in _battlePresenter.ActiveSession.Enemies)
                {
                    if (spec.EnemyHpOverride > e.MaxHp) e.MaxHp = spec.EnemyHpOverride;
                    e.Hp = Mathf.Clamp(spec.EnemyHpOverride, 1, e.MaxHp);
                }
                var hud = _battlePresenter.GetComponent<HD2DBattleHud>();
                hud?.SyncAllStatsFromSession();
            }

            RefreshTopBarTitle();
            if (_drawerOpen) RebuildDrawerBody();
        }

        private void HandleBattleCompleted(BattleOutcome outcome)
        {
            _lastOutcomeSummary = outcome switch
            {
                BattleOutcome.Victory => "本场战斗已胜利结束 — 点顶部「↻ 重开」或「▶ 下一场」继续测试",
                BattleOutcome.Escaped => "队伍已成功撤离 — 点顶部「↻ 重开」或「▶ 下一场」继续测试",
                BattleOutcome.Defeat => "本场战斗已战败结束 — 点顶部「↻ 重开」或「⚙ 配阵」调整等级/阵容",
                _ => "本场战斗已结束",
            };
            if (_postBattleBanner != null && _postBattleText != null)
            {
                _postBattleText.text = _lastOutcomeSummary;
                _postBattleBanner.SetActive(_overlayVisible);
            }
            RefreshTopBarTitle();
        }

        public void SetDrawerOpen(bool open)
        {
            _drawerOpen = open;
            if (_drawerRoot != null) _drawerRoot.SetActive(_overlayVisible && _drawerOpen);
            if (_drawerOpen) RebuildDrawerBody();
        }

        public void SetDrawerTab(int tabIndex)
        {
            _activeTab = Mathf.Clamp(tabIndex, 0, 1);
            if (_drawerOpen) RebuildDrawerBody();
        }

        public void SetOverlayVisible(bool visible)
        {
            _overlayVisible = visible;
            if (_topBarRoot != null) _topBarRoot.SetActive(_overlayVisible);
            if (_drawerRoot != null) _drawerRoot.SetActive(_overlayVisible && _drawerOpen);
            if (_postBattleBanner != null)
            {
                bool showPost = _overlayVisible && !string.IsNullOrEmpty(_lastOutcomeSummary) && (_battlePresenter == null || !_battlePresenter.IsBattleActive);
                _postBattleBanner.SetActive(showPost);
            }
        }

        private PartyMemberState BuildHeroStateAtLevel(ActorDef def, int targetLevel)
        {
            int lvl = Math.Max(1, targetLevel);
            var learn = _db.GetLearnTable(def.ClassId);
            var snap = BattleCalculator.SimulateHeroAtLevel(def, lvl, learn, _db.Rules, _db.GrowthProfiles);
            var skills = new List<int>(def.SkillsOrAi ?? new List<int>());
            foreach (int sk in snap.Skills)
                if (!skills.Contains(sk)) skills.Add(sk);

            var member = new PartyMemberState
            {
                ActorId = def.Id,
                Name = def.Name,
                ClassId = def.ClassId,
                Level = snap.Level,
                Exp = 0,
                BaseMaxHp = snap.MaxHp,
                BaseMaxMp = snap.MaxMp,
                BaseAtk = snap.Atk,
                BaseDef = snap.Def,
                BaseSpd = snap.Spd,
                CurrentHp = snap.MaxHp,
                MaxHp = snap.MaxHp,
                CurrentMp = snap.MaxMp,
                MaxMp = snap.MaxMp,
                Atk = snap.Atk,
                Def = snap.Def,
                Spd = snap.Spd,
                KnownSkills = skills,
            };
            member.RecalculateEffectiveStats(_db.Items);
            return member;
        }

        private void SyncCustomFieldsFromSpec(BattleSandboxLaunchSpec spec)
        {
            if (spec == null) return;
            _customBgId = spec.BgId > 0 ? spec.BgId : 3;
            _customHeroLevel = Mathf.Clamp(spec.HeroLevel, 1, 28);
            _customCanRun = spec.CanRun;
            _customGiveAllItems = spec.GiveAllBattleItems;
            _customFirstHeroFallen = spec.FallenHeroIndices != null && spec.FallenHeroIndices.Contains(0);
            _customGrantReviveSkill = spec.GrantReviveSkillToAll;

            for (int i = 0; i < 4; i++)
                _customHeroSlots[i] = (spec.HeroIds != null && i < spec.HeroIds.Count) ? spec.HeroIds[i] : 0;

            _customEnemyIds.Clear();
            if (spec.EnemyIds != null)
            {
                foreach (int eid in spec.EnemyIds.Take(5)) _customEnemyIds.Add(eid);
            }
            if (_customEnemyIds.Count == 0) _customEnemyIds.Add(14);
        }

        private void ApplyCustomFieldsAndStart(bool reloadPack)
        {
            if (reloadPack) ReloadPackAndPresets();

            var heroes = _customHeroSlots.Where(id => id > 0).ToList();
            if (heroes.Count == 0) heroes.Add(1);
            var enemies = _customEnemyIds.Where(id => _db.GetActor(id) != null).Take(5).ToList();
            if (enemies.Count == 0) enemies.Add(14);

            var spec = new BattleSandboxLaunchSpec
            {
                PresetId = "",
                Label = $"自定义 · {heroes.Count}v{enemies.Count} (bg={_customBgId})",
                BgId = _customBgId,
                CanRun = _customCanRun,
                LoseIsGameOver = false,
                HeroIds = heroes,
                HeroLevel = _customHeroLevel,
                EnemyIds = enemies,
                FallenHeroIndices = _customFirstHeroFallen ? new List<int> { 0 } : new List<int>(),
                GiveAllBattleItems = _customGiveAllItems,
                GrantReviveSkillToAll = _customGrantReviveSkill,
            };
            StartCustomBattle(spec, isPresetLaunch: false);
        }

        private void RebuildFilteredEnemyPool()
        {
            _filteredEnemies = _allEnemies.Where(a =>
            {
                if (_enemyFilterMode == 1) return a.IsBoss;
                if (_enemyFilterMode == 2) return !a.IsBoss;
                return true;
            }).ToList();
            if (_filteredEnemies.Count == 0) _filteredEnemies = new List<ActorDef>(_allEnemies);
        }

        // =========================================================================
        // Scene Infrastructure (Camera, URP Volume, EventSystem)
        // =========================================================================

        /// <summary>
        /// Creates the minimal standalone scene hierarchy (Main Camera + URP post-processing +
        /// EventSystem + BattleSandboxBootstrap) for Assets/Scenes/BattleSandbox.unity.
        /// </summary>
        public static HD2DBattleSandboxBootstrap CreateDefaultSceneObjects()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.11f, 0.20f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 120f;
            cam.fieldOfView = 28f;
            camGo.transform.position = new Vector3(0f, 3.85f, -13.2f);
            camGo.transform.LookAt(new Vector3(0f, 0.72f, 0.35f));
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            var bootGo = new GameObject("BattleSandboxBootstrap");
            var boot = bootGo.AddComponent<HD2DBattleSandboxBootstrap>();
            boot.PackId = "rc1";
            boot.InitialPresetId = "arena_castle_boss";
            boot.StartWithDrawerOpen = false;
            return boot;
        }

        private static void EnsureCameraAndPostProcessing()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.11f, 0.20f, 1f);
                cam.nearClipPlane = 0.5f;
                cam.farClipPlane = 120f;
                camGo.AddComponent<AudioListener>();
            }

            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;

            // Ensure Global URP Volume with Bloom / DepthOfField / SplitToning / Vignette / ColorAdjustments
            var existingVol = FindAnyObjectByType<Volume>();
            if (existingVol == null || existingVol.sharedProfile == null)
            {
                var volGo = existingVol != null ? existingVol.gameObject : new GameObject("HD2D_BattleSandbox_Volume");
                var vol = existingVol != null ? existingVol : volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "BattleSandbox_URP_Profile";

                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.28f);
                bloom.scatter.Override(0.62f);
                bloom.clamp.Override(6.0f);
                bloom.highQualityFiltering.Override(true);

                var dof = profile.Add<DepthOfField>(false);
                dof.active = false;
                dof.mode.Override(DepthOfFieldMode.Off);
                dof.focusDistance.Override(14.0f);
                dof.focalLength.Override(38f);
                dof.aperture.Override(6.4f);

                var split = profile.Add<SplitToning>(true);
                split.shadows.Override(new Color(0.45f, 0.52f, 0.72f, 1f));
                split.highlights.Override(new Color(1.0f, 0.94f, 0.84f, 1f));
                split.balance.Override(0f);

                var vig = profile.Add<Vignette>(true);
                vig.active = false;
                vig.intensity.Override(0.18f);
                vig.smoothness.Override(0.35f);

                var colorAdj = profile.Add<ColorAdjustments>(true);
                colorAdj.postExposure.Override(0.0f);
                colorAdj.contrast.Override(12f);
                colorAdj.saturation.Override(8f);

                vol.sharedProfile = profile;
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private static BattleSandboxPresetCatalog BuildFallbackCatalog()
        {
            return new BattleSandboxPresetCatalog
            {
                DefaultPresetId = "arena_castle_boss",
                Presets = new List<BattleSandboxPreset>
                {
                    new BattleSandboxPreset { Id = "arena_meadow_wild", Category = "arenas", Label = "草原 · 野外三怪遭遇战", BgId = 1, CanRun = true, HeroIds = new List<int> { 1, 2, 3, 4 }, HeroLevel = 10, EnemyIds = new List<int> { 33, 34, 35 } },
                    new BattleSandboxPreset { Id = "arena_castle_boss", Category = "arenas", Label = "古堡 · 强盗高塔扎鲁", BgId = 3, CanRun = false, HeroIds = new List<int> { 1, 2 }, HeroLevel = 11, EnemyIds = new List<int> { 14 } },
                },
            };
        }

        // =========================================================================
        // Collapsible In-Game Sandbox Overlay UI (UGUI, Canvas sortingOrder = 150)
        // =========================================================================

        private static readonly Color PanelBg = new Color(0.05f, 0.08f, 0.16f, 0.92f);
        private static readonly Color CardBg = new Color(0.10f, 0.14f, 0.26f, 0.94f);
        private static readonly Color CardActiveBg = new Color(0.18f, 0.28f, 0.48f, 0.98f);
        private static readonly Color GoldAccent = new Color(0.95f, 0.80f, 0.38f, 1f);
        private static readonly Color AccentBlue = new Color(0.20f, 0.44f, 0.78f, 0.96f);
        private static readonly Color AccentGreen = new Color(0.16f, 0.56f, 0.36f, 0.96f);
        private static readonly Color AccentRed = new Color(0.58f, 0.18f, 0.22f, 0.94f);
        private static readonly Color SubtleText = new Color(0.75f, 0.81f, 0.92f, 1f);

        private void BuildSandboxOverlayUi()
        {
            var canvasGo = new GameObject("BattleSandbox_OverlayCanvas");
            canvasGo.transform.SetParent(transform, false);
            _overlayCanvas = canvasGo.AddComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = 150;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            BuildTopControlBar(canvasGo.transform);
            BuildLeftConfigDrawer(canvasGo.transform);
            BuildPostBattleBanner(canvasGo.transform);
        }

        private void BuildTopControlBar(Transform parent)
        {
            _topBarRoot = MakeFramedPanel("TopSandboxBar", parent, PanelBg);
            var rt = _topBarRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(-30f, -14f);
            rt.sizeDelta = new Vector2(760f, 46f);

            var hlg = _topBarRoot.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 6, 6);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            _topBarTitleText = MakeText("Title", _topBarRoot.transform, "◆ 战斗模拟器", 17, TextAnchor.MiddleLeft, GoldAccent, bold: true);
            var titleLe = _topBarTitleText.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;
            titleLe.minWidth = 220f;

            MakeSmallButton(_topBarRoot.transform, "◀", 38f, CardBg, () => StartPrevPreset());
            MakeSmallButton(_topBarRoot.transform, "重开", 68f, AccentBlue, () => ReplayCurrentBattle());
            MakeSmallButton(_topBarRoot.transform, "▶", 38f, CardBg, () => StartNextPreset());
            MakeSmallButton(_topBarRoot.transform, "配阵 F2", 96f, AccentGreen, () => SetDrawerOpen(!_drawerOpen));
            MakeSmallButton(_topBarRoot.transform, "纯净 H", 86f, CardBg, () => SetOverlayVisible(false));
        }

        private void BuildLeftConfigDrawer(Transform parent)
        {
            _drawerRoot = MakeFramedPanel("SandboxConfigDrawer", parent, PanelBg);
            var rt = _drawerRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(18f, -10f);
            rt.sizeDelta = new Vector2(520f, -150f);

            var vlg = _drawerRoot.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 12);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header row (fixed height, flexibleHeight = 0)
            var header = MakeHRow("Header", _drawerRoot.transform, 38f, 8f);
            var hTxt = MakeText("HeaderTitle", header.transform, "◆ 战斗模拟器 · 配阵与场次控制台", 20, TextAnchor.MiddleLeft, GoldAccent, bold: true);
            var hLe = hTxt.gameObject.AddComponent<LayoutElement>();
            hLe.flexibleWidth = 1f;
            hLe.flexibleHeight = 0f;
            MakeSmallButton(header.transform, "收起", 68f, AccentRed, () => SetDrawerOpen(false));

            // Tabs row (fixed height, flexibleHeight = 0)
            var tabs = MakeHRow("Tabs", _drawerRoot.transform, 38f, 6f);
            _tabPresetsBtn = MakeFlexButton(tabs.transform, "预设场次", CardActiveBg, () => { _activeTab = 0; RebuildDrawerBody(); });
            _tabCustomBtn = MakeFlexButton(tabs.transform, "自由配阵", CardBg, () => { _activeTab = 1; RebuildDrawerBody(); });
            _tabVfxLabBtn = MakeFlexButton(tabs.transform, "⚡ 50特效", CardBg, () => { _activeTab = 2; RebuildDrawerBody(); });

            // Scrollable body takes ALL remaining vertical space
            var scrollGo = new GameObject("DrawerScroll");
            scrollGo.transform.SetParent(_drawerRoot.transform, false);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 200f;
            var scrollImg = scrollGo.AddComponent<Image>();
            scrollImg.color = new Color(0.03f, 0.05f, 0.12f, 0.78f);
            var mask = scrollGo.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 36f;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(scrollGo.transform, false);
            _drawerBodyContainer = contentGo.AddComponent<RectTransform>();
            _drawerBodyContainer.anchorMin = new Vector2(0f, 1f);
            _drawerBodyContainer.anchorMax = new Vector2(1f, 1f);
            _drawerBodyContainer.pivot = new Vector2(0.5f, 1f);
            _drawerBodyContainer.anchoredPosition = Vector2.zero;
            _drawerBodyContainer.sizeDelta = new Vector2(0f, 0f);

            var contentVlg = contentGo.AddComponent<VerticalLayoutGroup>();
            contentVlg.padding = new RectOffset(8, 8, 8, 12);
            contentVlg.spacing = 7f;
            contentVlg.childControlWidth = true;
            contentVlg.childControlHeight = true;
            contentVlg.childForceExpandWidth = true;
            contentVlg.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = _drawerBodyContainer;
            scrollRect.viewport = scrollGo.GetComponent<RectTransform>();

            // Footer hint (fixed height, flexibleHeight = 0)
            _statusFooterText = MakeText("Footer", _drawerRoot.transform, "快捷键：F2 开关面板 · H 纯净隐藏 · [ / ] 切场 · F5 重开", 14, TextAnchor.MiddleCenter, SubtleText);
            var fLe = _statusFooterText.gameObject.AddComponent<LayoutElement>();
            fLe.preferredHeight = 22f;
            fLe.minHeight = 22f;
            fLe.flexibleHeight = 0f;
        }

        private void BuildPostBattleBanner(Transform parent)
        {
            _postBattleBanner = MakeFramedPanel("PostBattleBanner", parent, PanelBg);
            var rt = _postBattleBanner.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(680f, 128f);

            var vlg = _postBattleBanner.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 16, 16);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childForceExpandHeight = false;

            _postBattleText = MakeText("Summary", _postBattleBanner.transform, "", 20, TextAnchor.MiddleCenter, Color.white, bold: true);
            var btns = MakeHRow("Buttons", _postBattleBanner.transform, 42f, 14f);
            MakeFlexButton(btns.transform, "重播本场", AccentBlue, () => ReplayCurrentBattle());
            MakeFlexButton(btns.transform, "下一场预设", AccentGreen, () => StartNextPreset());
            MakeFlexButton(btns.transform, "打开配阵器", CardBg, () => SetDrawerOpen(true));

            _postBattleBanner.SetActive(false);
        }

        private void RefreshTopBarTitle()
        {
            if (_topBarTitleText == null) return;
            int total = _catalog?.Presets?.Count ?? 0;
            string idxTag = _currentPresetIndex >= 0 ? $"{_currentPresetIndex + 1}/{total} " : "自定义 ";
            string label = _currentSpec != null ? _currentSpec.Label : "待命";
            int bg = _currentSpec != null ? _currentSpec.BgId : 3;
            _topBarTitleText.text = $"◆ {idxTag}{label} [bg={bg}]";
        }

        private void RebuildDrawerBody()
        {
            if (_drawerBodyContainer == null) return;
            for (int i = _drawerBodyContainer.childCount - 1; i >= 0; i--)
                Destroy(_drawerBodyContainer.GetChild(i).gameObject);

            if (_tabPresetsBtn != null)
            {
                _tabPresetsBtn.GetComponent<Image>().color = _activeTab == 0 ? CardActiveBg : CardBg;
                var t = _tabPresetsBtn.GetComponentInChildren<Text>();
                if (t != null) t.text = $"预设场次 ({_catalog?.Presets?.Count ?? 0})";
            }
            if (_tabCustomBtn != null)
                _tabCustomBtn.GetComponent<Image>().color = _activeTab == 1 ? CardActiveBg : CardBg;
            if (_tabVfxLabBtn != null)
                _tabVfxLabBtn.GetComponent<Image>().color = _activeTab == 2 ? CardActiveBg : CardBg;

            if (_activeTab == 0)
                PopulatePresetsTab();
            else if (_activeTab == 1)
                PopulateCustomBuilderTab();
            else
                PopulateVfxLabTab();
        }

        private void PopulateVfxLabTab()
        {
            MakeSectionTitle("主角战斗动作测试（5主角 8姿势 1:1像素）");
            var poseRow1 = MakeHRow("PoseRow1", _drawerBodyContainer, 32f, 4f);
            MakeFlexButton(poseRow1.transform, "蓄力", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.AttackWindup));
            MakeFlexButton(poseRow1.transform, "挥击", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.AttackStrike));
            MakeFlexButton(poseRow1.transform, "咏唱", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.CastChant));
            MakeFlexButton(poseRow1.transform, "释放", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.CastRelease));
            var poseRow2 = MakeHRow("PoseRow2", _drawerBodyContainer, 32f, 4f);
            MakeFlexButton(poseRow2.transform, "格挡", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.Guard));
            MakeFlexButton(poseRow2.transform, "受击", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.Hurt));
            MakeFlexButton(poseRow2.transform, "胜利", CardBg, () => TriggerHeroPosePreview(HeroBattlePose.Victory));
            MakeFlexButton(poseRow2.transform, "待机", AccentBlue, () => TriggerHeroPosePreview(HeroBattlePose.Idle));

            MakeSectionTitle("50套全量战斗特效直点试播（含5层层级+实时光效+压暗）");
            string[] gLabels = { "全50", "5大招", "近战", "火爆", "风雷", "辅助", "普攻", "分阶", "周期" };
            string[] gKeys = { "", "Ultimates", "A_Melee", "B_FireExplosion", "C_WindThunder", "D_Support", "E_HeroMonsterAttacks", "F_TieredAndSpecials", "G_LifecycleDeathStates" };

            var fRow1 = MakeHRow("VfxF1", _drawerBodyContainer, 30f, 4f);
            for (int i = 0; i < 5; i++)
            {
                int ci = i;
                MakeFlexButton(fRow1.transform, gLabels[i], _vfxGroupFilter == ci ? AccentBlue : CardBg, () => { _vfxGroupFilter = ci; RebuildDrawerBody(); });
            }
            var fRow2 = MakeHRow("VfxF2", _drawerBodyContainer, 30f, 4f);
            for (int i = 5; i < gLabels.Length; i++)
            {
                int ci = i;
                MakeFlexButton(fRow2.transform, gLabels[i], _vfxGroupFilter == ci ? AccentBlue : CardBg, () => { _vfxGroupFilter = ci; RebuildDrawerBody(); });
            }

            string wantGroup = gKeys[Mathf.Clamp(_vfxGroupFilter, 0, gKeys.Length - 1)];
            var entries = HD2DBattleVfxSystem.All50Catalog;
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                if (!string.IsNullOrEmpty(wantGroup) && !string.Equals(e.Group, wantGroup, StringComparison.OrdinalIgnoreCase))
                    continue;

                var captured = e;
                var card = MakePanel($"VfxBtn_{e.Key}", _drawerBodyContainer, CardBg);
                var btn = card.AddComponent<Button>();
                btn.onClick.AddListener(() => TriggerVfxCatalogEntry(captured));
                var hlg = card.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(10, 10, 6, 6);
                hlg.spacing = 6f;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = true;

                var lbl = MakeText("Lbl", card.transform, $"#{e.Id:00}  {e.LabelCn}   [{e.Key}]", 15, TextAnchor.MiddleLeft, Color.white, bold: e.Group == "Ultimates");
                var lLe = lbl.gameObject.AddComponent<LayoutElement>();
                lLe.flexibleWidth = 1f;
                var badge = MakeText("Tier", card.transform, e.Tier, 13, TextAnchor.MiddleRight, GoldAccent);
                var bLe = badge.gameObject.AddComponent<LayoutElement>();
                bLe.preferredWidth = 115f;
            }
        }

        public void TriggerHeroPosePreview(HeroBattlePose pose)
        {
            var stage = BattleStage;
            if (stage == null || stage.HeroViews == null) return;
            for (int i = 0; i < stage.HeroViews.Count; i++)
            {
                var hv = stage.HeroViews[i];
                if (hv != null) hv.SetBattlePose(pose);
            }
        }

        public void TriggerVfxCatalogEntry(HD2DBattleVfxSystem.VfxCatalogEntry entry)
        {
            var vfx = BattleVfx;
            var stage = BattleStage;
            if (vfx == null || stage == null) return;
            vfx.InvalidateCache(entry.Key);

            // Trigger matching battle pose on alive lead hero for instant 3-in-1 visual preview!
            if (stage.HeroViews != null && stage.HeroViews.Count > 0)
            {
                var caster = stage.HeroViews[0];
                if (caster != null && entry.SuggestedHeroPose != HeroBattlePose.Idle)
                    caster.SetBattlePose(entry.SuggestedHeroPose);
            }

            HD2DBattleActorView target = null;
            if (entry.TargetSelfOrAlly && stage.HeroViews != null && stage.HeroViews.Count > 0)
                target = stage.HeroViews[0];
            else if (stage.EnemyViews != null && stage.EnemyViews.Count > 0)
                target = stage.EnemyViews[0];

            if (target == null) return;
            Color accent = HD2DBattleVfxSystem.GetAccentColorForKey(entry.Key);
            vfx.PlayEffectByKey(entry.Key, target.FootWorldPos, target.CenterWorldPos, false, 1.08f, 1.0f, target.BillboardHeight);
            stage.PulseVfxLight(target.CenterWorldPos, accent, 15f, 8.5f, 0.85f);
        }

        private void PopulatePresetsTab()
        {
            string[] catLabels = { "全部", "舞台", "Boss", "阵型", "专项" };
            string[] catKeys = { "", "arenas", "bosses", "formations", "qa" };

            var filterRow = MakeHRow("CatFilter", _drawerBodyContainer, 34f, 6f);
            for (int i = 0; i < catLabels.Length; i++)
            {
                int ci = i;
                MakeFlexButton(filterRow.transform, catLabels[i], _presetCategoryFilter == ci ? AccentBlue : CardBg, () =>
                {
                    _presetCategoryFilter = ci;
                    RebuildDrawerBody();
                });
            }

            if (_catalog?.Presets == null) return;
            string filterKey = catKeys[Mathf.Clamp(_presetCategoryFilter, 0, catKeys.Length - 1)];

            for (int i = 0; i < _catalog.Presets.Count; i++)
            {
                var p = _catalog.Presets[i];
                if (!string.IsNullOrEmpty(filterKey) && !string.Equals(p.Category, filterKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                int presetIdx = i;
                bool isCurrent = i == _currentPresetIndex;
                var card = MakePanel($"Preset_{p.Id}", _drawerBodyContainer, isCurrent ? CardActiveBg : CardBg);
                var btn = card.AddComponent<Button>();
                btn.onClick.AddListener(() => StartPresetByIndex(presetIdx));

                var vlg = card.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(12, 12, 8, 8);
                vlg.spacing = 4f;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                string enemySummary = string.Join(" + ", (p.EnemyIds ?? new List<int>()).Select(id => _db.GetActor(id)?.Name ?? $"#{id}"));
                MakeText("Label", card.transform, $"{i + 1}. {p.Label}   [bg={p.BgId} · {(p.CanRun ? "可逃" : "禁逃")}]", 17, TextAnchor.MiddleLeft, isCurrent ? GoldAccent : Color.white, bold: true);
                MakeText("Meta", card.transform, $"我方 Lv.{p.HeroLevel} ({p.HeroIds?.Count ?? 0}人)  vs  {enemySummary}", 14, TextAnchor.MiddleLeft, SubtleText);
                if (!string.IsNullOrEmpty(p.Description))
                    MakeText("Desc", card.transform, p.Description, 13, TextAnchor.MiddleLeft, new Color(0.62f, 0.70f, 0.84f, 1f));
            }
        }

        private void PopulateCustomBuilderTab()
        {
            // 1. Arena selector
            MakeSectionTitle("1. 战斗舞台（bgId）");
            var arenaRow = MakeHRow("ArenaRow", _drawerBodyContainer, 38f, 6f);
            for (int i = 0; i < ArenaBgIds.Length; i++)
            {
                int bg = ArenaBgIds[i];
                MakeFlexButton(arenaRow.transform, ArenaBgNames[i], _customBgId == bg ? AccentBlue : CardBg, () =>
                {
                    _customBgId = bg;
                    RebuildDrawerBody();
                });
            }

            // 2. Hero level & rules
            MakeSectionTitle($"2. 我方编队（1~4人） · 统一等级 Lv.{_customHeroLevel}");
            var lvRow = MakeHRow("LevelRow", _drawerBodyContainer, 36f, 6f);
            MakeFlexButton(lvRow.transform, "-5 级", CardBg, () => { _customHeroLevel = Mathf.Clamp(_customHeroLevel - 5, 1, 28); RebuildDrawerBody(); });
            MakeFlexButton(lvRow.transform, "-1 级", CardBg, () => { _customHeroLevel = Mathf.Clamp(_customHeroLevel - 1, 1, 28); RebuildDrawerBody(); });
            MakeFlexButton(lvRow.transform, "+1 级", CardBg, () => { _customHeroLevel = Mathf.Clamp(_customHeroLevel + 1, 1, 28); RebuildDrawerBody(); });
            MakeFlexButton(lvRow.transform, "+5 级", CardBg, () => { _customHeroLevel = Mathf.Clamp(_customHeroLevel + 5, 1, 28); RebuildDrawerBody(); });
            MakeFlexButton(lvRow.transform, "Lv.28", AccentBlue, () => { _customHeroLevel = 28; RebuildDrawerBody(); });

            // 4 Hero slots
            var heroOptions = new List<int> { 0 };
            heroOptions.AddRange(PlayableHeroPool);
            for (int s = 0; s < 4; s++)
            {
                int slot = s;
                int curId = _customHeroSlots[slot];
                var def = curId > 0 ? _db.GetActor(curId) : null;
                string hLabel = def != null ? $"#{def.Id} {def.Name} ({def.ClassName})" : "（空槽位）";

                var row = MakeHRow($"HeroSlot_{s}", _drawerBodyContainer, 36f, 6f);
                var idxTxt = MakeText("Idx", row.transform, $"主角{s + 1}", 15, TextAnchor.MiddleLeft, SubtleText);
                idxTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 58f;

                MakeSmallButton(row.transform, "<", 38f, CardBg, () =>
                {
                    int pos = Math.Max(0, heroOptions.IndexOf(_customHeroSlots[slot]));
                    _customHeroSlots[slot] = heroOptions[(pos - 1 + heroOptions.Count) % heroOptions.Count];
                    RebuildDrawerBody();
                });
                var nameBtn = MakeFlexButton(row.transform, hLabel, curId > 0 ? CardActiveBg : CardBg, () =>
                {
                    int pos = Math.Max(0, heroOptions.IndexOf(_customHeroSlots[slot]));
                    _customHeroSlots[slot] = heroOptions[(pos + 1) % heroOptions.Count];
                    RebuildDrawerBody();
                });
                _ = nameBtn;
                MakeSmallButton(row.transform, ">", 38f, CardBg, () =>
                {
                    int pos = Math.Max(0, heroOptions.IndexOf(_customHeroSlots[slot]));
                    _customHeroSlots[slot] = heroOptions[(pos + 1) % heroOptions.Count];
                    RebuildDrawerBody();
                });
            }

            // Rule toggles
            var togRow1 = MakeHRow("Toggles1", _drawerBodyContainer, 36f, 6f);
            MakeFlexButton(togRow1.transform, _customCanRun ? "✓ 允许逃跑" : "✕ 禁逃(Boss)", _customCanRun ? AccentGreen : AccentRed, () => { _customCanRun = !_customCanRun; RebuildDrawerBody(); });
            MakeFlexButton(togRow1.transform, _customGiveAllItems ? "✓ 全战斗道具" : "基础道具", _customGiveAllItems ? AccentGreen : CardBg, () => { _customGiveAllItems = !_customGiveAllItems; RebuildDrawerBody(); });

            var togRow2 = MakeHRow("Toggles2", _drawerBodyContainer, 36f, 6f);
            MakeFlexButton(togRow2.transform, _customFirstHeroFallen ? "✓ 1号位开局倒地" : "全员满血开局", _customFirstHeroFallen ? AccentRed : CardBg, () => { _customFirstHeroFallen = !_customFirstHeroFallen; RebuildDrawerBody(); });
            MakeFlexButton(togRow2.transform, _customGrantReviveSkill ? "✓ 全员带灵魂召唤" : "原版习得技能", _customGrantReviveSkill ? AccentBlue : CardBg, () => { _customGrantReviveSkill = !_customGrantReviveSkill; RebuildDrawerBody(); });

            // 3. Enemy placement (1..5 slots)
            MakeSectionTitle($"3. 敌方放置（{_customEnemyIds.Count}/5 只）");
            var eFilterRow = MakeHRow("EnemyFilter", _drawerBodyContainer, 34f, 6f);
            MakeFlexButton(eFilterRow.transform, "全部魔物", _enemyFilterMode == 0 ? AccentBlue : CardBg, () => { _enemyFilterMode = 0; RebuildFilteredEnemyPool(); RebuildDrawerBody(); });
            MakeFlexButton(eFilterRow.transform, "仅 Boss", _enemyFilterMode == 1 ? AccentBlue : CardBg, () => { _enemyFilterMode = 1; RebuildFilteredEnemyPool(); RebuildDrawerBody(); });
            MakeFlexButton(eFilterRow.transform, "野外怪", _enemyFilterMode == 2 ? AccentBlue : CardBg, () => { _enemyFilterMode = 2; RebuildFilteredEnemyPool(); RebuildDrawerBody(); });

            var eActRow = MakeHRow("EnemyActions", _drawerBodyContainer, 34f, 6f);
            MakeFlexButton(eActRow.transform, "+ 添加怪物", AccentGreen, () =>
            {
                if (_customEnemyIds.Count < 5 && _filteredEnemies.Count > 0)
                {
                    _customEnemyIds.Add(_filteredEnemies[0].Id);
                    RebuildDrawerBody();
                }
            });
            MakeFlexButton(eActRow.transform, "随机 3 怪", CardBg, () =>
            {
                var rng = new System.Random();
                _customEnemyIds.Clear();
                for (int k = 0; k < 3 && _filteredEnemies.Count > 0; k++)
                    _customEnemyIds.Add(_filteredEnemies[rng.Next(_filteredEnemies.Count)].Id);
                RebuildDrawerBody();
            });
            MakeFlexButton(eActRow.transform, "清空留 1", AccentRed, () =>
            {
                int first = _customEnemyIds.Count > 0 ? _customEnemyIds[0] : 14;
                _customEnemyIds.Clear();
                _customEnemyIds.Add(first);
                RebuildDrawerBody();
            });

            for (int i = 0; i < _customEnemyIds.Count; i++)
            {
                int slot = i;
                int eid = _customEnemyIds[slot];
                var def = _db.GetActor(eid);
                string tag = def != null && def.IsBoss ? "[B]" : "[怪]";
                string eLabel = def != null ? $"{tag} #{def.Id} {def.Name} (HP:{def.MaxHp})" : $"#{eid}";

                var row = MakeHRow($"EnemySlot_{i}", _drawerBodyContainer, 36f, 6f);
                var idxTxt = MakeText("Idx", row.transform, $"敌{i + 1}", 15, TextAnchor.MiddleLeft, SubtleText);
                idxTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 36f;

                MakeSmallButton(row.transform, "<", 36f, CardBg, () =>
                {
                    CycleEnemySlot(slot, -1);
                    RebuildDrawerBody();
                });
                MakeFlexButton(row.transform, eLabel, def != null && def.IsBoss ? new Color(0.36f, 0.16f, 0.28f, 0.96f) : CardActiveBg, () =>
                {
                    CycleEnemySlot(slot, 1);
                    RebuildDrawerBody();
                });
                MakeSmallButton(row.transform, ">", 36f, CardBg, () =>
                {
                    CycleEnemySlot(slot, 1);
                    RebuildDrawerBody();
                });
                if (_customEnemyIds.Count > 1)
                {
                    MakeSmallButton(row.transform, "×", 34f, AccentRed, () =>
                    {
                        _customEnemyIds.RemoveAt(slot);
                        RebuildDrawerBody();
                    });
                }
            }

            // 4. Launch actions & Sandbox-only VFX Pack debug switch
            MakeSectionTitle("4. 启动战斗 & 调试开关");
            var launchRow = MakeHRow("LaunchRow", _drawerBodyContainer, 42f, 8f);
            MakeFlexButton(launchRow.transform, "▶ 应用配置并开战", AccentGreen, () => ApplyCustomFieldsAndStart(reloadPack: false));
            MakeFlexButton(launchRow.transform, "热重载 JSON 开战", AccentBlue, () => ApplyCustomFieldsAndStart(reloadPack: true));

            var vfxRow = MakeHRow("VfxDebugRow", _drawerBodyContainer, 36f, 8f);
            string curVfxName = HD2DBattleVfxSystem.GetPackDisplayName(HD2DBattleVfxSystem.ActiveVfxPackId);
            MakeFlexButton(vfxRow.transform, $"特效包调试：{curVfxName}（点击切换）", CardBg, () =>
            {
                HD2DBattleVfxSystem.ActiveVfxPackId = HD2DBattleVfxSystem.CycleNextPackId(HD2DBattleVfxSystem.ActiveVfxPackId);
                RebuildDrawerBody();
            });
        }

        private void CycleEnemySlot(int slot, int dir)
        {
            if (slot < 0 || slot >= _customEnemyIds.Count || _filteredEnemies.Count == 0) return;
            int curId = _customEnemyIds[slot];
            int idx = _filteredEnemies.FindIndex(a => a.Id == curId);
            if (idx < 0) idx = 0;
            else idx = (idx + dir + _filteredEnemies.Count) % _filteredEnemies.Count;
            _customEnemyIds[slot] = _filteredEnemies[idx].Id;
        }

        private void MakeSectionTitle(string title)
        {
            var txt = MakeText("Section", _drawerBodyContainer, title, 16, TextAnchor.MiddleLeft, GoldAccent, bold: true);
            var le = txt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 24f;
            le.minHeight = 24f;
            le.flexibleHeight = 0f;
        }

        private static GameObject MakeFramedPanel(string name, Transform parent, Color fallbackBg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.PanelFrame != null)
            {
                img.sprite = JRPGUiArt.PanelFrame;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = fallbackBg;
            }
            return go;
        }

        private static GameObject MakePanel(string name, Transform parent, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            return go;
        }

        private static GameObject MakeHRow(string name, Transform parent, float height, float spacing)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleHeight = 0f;
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            return go;
        }

        private Text MakeText(string name, Transform parent, string text, int fontSize, TextAnchor anchor, Color color, bool bold = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private Button MakeSmallButton(Transform parent, string label, float width, Color bg, Action onClick)
        {
            var go = MakePanel($"Btn_{label}", parent, bg);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Text", go.transform, label, 15, TextAnchor.MiddleCenter, Color.white, bold: true);
            StretchFull(txt.rectTransform);
            return btn;
        }

        private Button MakeFlexButton(Transform parent, string label, Color bg, Action onClick)
        {
            var go = MakePanel($"Btn_{label}", parent, bg);
            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minWidth = 54f;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Text", go.transform, label, 15, TextAnchor.MiddleCenter, Color.white, bold: true);
            StretchFull(txt.rectTransform);
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4f, 2f);
            rt.offsetMax = new Vector2(-4f, -2f);
        }
    }
}
