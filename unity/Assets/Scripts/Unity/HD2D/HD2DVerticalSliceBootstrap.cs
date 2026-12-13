using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Modern 16:9 HD-2D Runtime Coordinator:
    /// - Wires ContentDatabase + GameState + ScriptVM + HD2DPlayerController + 3D Interact Indicator
    /// - Drives the formal 16:9 UGUI RainbowUIManager (zero exploration OnGUI!)
    /// - Handles seamless cross-scene portal transitions, trigger zones, random encounters & battles
    /// </summary>
    public sealed class HD2DVerticalSliceBootstrap : MonoBehaviour
    {
        public string PackId = "rc1";
        public int SceneId = 1003;
        public int SpawnX = 20;
        public int SpawnY = 24;
        public bool ShowTitleOnStart = true;
        public bool Phase1ChapterGateEnabled = true;
        public HD2DPlayerController PlayerController;
        public HD2DCameraRig CameraRig;

        public ContentDatabase CurrentDatabase => _db;
        public GameState CurrentState => _state;
        public SceneDef CurrentScene => _scene;
        public MapDef CurrentMap => _map;
        public RainbowUIManager CurrentUi => _ui;
        public HD2DBattlePresenter BattlePresenter => _battlePresenter;
        public HD2DCutsceneDirector CutsceneDirector => _cutsceneDirector;
        public ScriptYield CurrentYield => _currentYield;
        public HD2DPlaytestAgent PlaytestAgent => _playtestAgent;
        public static string SaveRootDirOverride;
        public string SaveRootDir => !string.IsNullOrWhiteSpace(SaveRootDirOverride)
            ? SaveRootDirOverride
            : Path.Combine(Application.persistentDataPath, "RainbowCastleSaves");

        /// <summary>
        /// Builds the minimal standalone Main.unity scene hierarchy (GameBootstrap + URP Main Camera),
        /// keeping startup lightweight with zero statically baked maps.
        /// </summary>
        public static HD2DVerticalSliceBootstrap CreateMainStartupSceneObjects(string packId = "rc1")
        {
            var root = new GameObject("GameBootstrap");
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.05f, 0.09f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 120f;
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None;
            var rig = camGo.AddComponent<HD2DCameraRig>();

            var boot = root.AddComponent<HD2DVerticalSliceBootstrap>();
            boot.PackId = packId;
            boot.SceneId = 1003;
            boot.SpawnX = 20;
            boot.SpawnY = 24;
            boot.ShowTitleOnStart = true;
            boot.CameraRig = rig;
            return boot;
        }

        private ContentDatabase _db;
        private GameState _state;
        private SceneDef _scene;
        private MapDef _map;
        private ScriptVM _activeVm;
        private ScriptYield _currentYield;
        private HD2DBattlePresenter _battlePresenter;
        private HD2DCutsceneDirector _cutsceneDirector;
        private RainbowUIManager _ui;
        private HD2DInteractIndicator _interactBubble;
        private HD2DPlaytestAgent _playtestAgent;
        private bool _playerEventsBound;
        private bool _hadEvent47BeforeScript;
        private bool _awaitingPhase1GateChoice;

        private readonly Dictionary<int, GameObject> _npcObjects = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, List<SerialStep>> _sceneSerialPaths = new Dictionary<int, List<SerialStep>>();
        private readonly System.Random _encounterRng = new System.Random();
        private int _nextEncounterThreshold = 18;

        private void Start()
        {
            var packPath = Path.Combine(Application.streamingAssetsPath, "ContentPacks", PackId);
            _db = ContentDatabase.LoadFromDirectory(packPath);
            _state = new GameState(PackId, _db.Manifest.FlagCount)
            {
                CurrentSceneId = SceneId,
                PlayerX = SpawnX,
                PlayerY = SpawnY,
                Gold = 200,
            };

            var starterHeroId = (_db.BattleConfig?.DemoHeroIds != null && _db.BattleConfig.DemoHeroIds.Count > 0)
                ? _db.BattleConfig.DemoHeroIds[0]
                : 1;
            var starterHero = _db.GetActor(starterHeroId);
            if (starterHero != null)
            {
                var member = BuildHeroStateFromDef(starterHero, Math.Max(5, starterHero.Level));
                // Equip authentic starter weapon from items.json (Iron Sword id=75 if compatible)
                var starterSword = _db.GetItem(75);
                if (starterSword != null) member.EquipItem(starterSword, _db.Items);
                _state.Party.Add(member);
            }

            // Seed authentic battle consumables from items.json so the 物品 command is immediately playable
            _state.AddItem(30, 3); // 生命药草
            _state.AddItem(33, 2); // 魔法药水
            _state.AddItem(35, 1); // 神圣果实 (复活)

            _battlePresenter = GetComponent<HD2DBattlePresenter>();
            if (_battlePresenter == null) _battlePresenter = gameObject.AddComponent<HD2DBattlePresenter>();

            _cutsceneDirector = GetComponent<HD2DCutsceneDirector>();
            if (_cutsceneDirector == null) _cutsceneDirector = gameObject.AddComponent<HD2DCutsceneDirector>();

            _ui = GetComponent<RainbowUIManager>();
            if (_ui == null) _ui = gameObject.AddComponent<RainbowUIManager>();
            _ui.Initialize(_db, _state, SaveRootDir);
            _battlePresenter.Configure(_ui.UiFont);
            _ui.OnAdvanceDialogueClicked += HandleAdvanceDialogue;
            _ui.OnChoiceSelected += HandleChoiceSelected;
            _ui.OnQuickBattleClicked += LaunchQuickDemoBattle;
            _ui.OnQuickJumpSceneClicked += (sid, x, y) => TransitionToScene(sid, x, y, 2);
            _ui.OnTouchInteractClicked += () => PlayerController?.TriggerInteractButton();
            _ui.OnToggleOverviewClicked += () => CameraRig?.ToggleOverview();

            if (_ui.TitleOverlay != null)
            {
                _ui.TitleOverlay.OnNewGamePrologue += () => StartNewGame(startPrologue: true);
                _ui.TitleOverlay.OnQuickStartCastle += () => StartNewGame(startPrologue: false);
                _ui.TitleOverlay.OnContinueSlot += slot => LoadFromSaveSlot(slot);
            }
            if (_ui.BlackNarrationOverlay != null)
            {
                _ui.BlackNarrationOverlay.OnAdvanceRequested += HandleAdvanceDialogue;
                _ui.BlackNarrationOverlay.OnSkipCutsceneRequested += SkipOpeningCutscene;
            }
            if (_ui.PauseMenuOverlay != null)
            {
                _ui.PauseMenuOverlay.OnSaveSlotRequested += SaveToSlot;
                _ui.PauseMenuOverlay.OnLoadSlotRequested += slot => LoadFromSaveSlot(slot);
                _ui.PauseMenuOverlay.OnReturnToTitleRequested += ReturnToTitleScreen;
            }
            if (_ui.GameOverOverlay != null)
            {
                _ui.GameOverOverlay.OnLoadSlotRequested += slot => LoadFromSaveSlot(slot);
                _ui.GameOverOverlay.OnReturnToTitleRequested += ReturnToTitleScreen;
            }
            if (_ui.Chapter1EndingOverlay != null)
            {
                _ui.Chapter1EndingOverlay.OnContinueExploringRequested += HandleChapter1FinaleContinueExploring;
                _ui.Chapter1EndingOverlay.OnReturnToTitleRequested += HandleChapter1FinaleReturnToTitle;
            }
            RainbowDisplaySettings.ApplySavedDisplaySettings();

            _interactBubble = HD2DInteractIndicator.Create(_ui.UiFont);
            _interactBubble.transform.SetParent(transform, false);

            _playtestAgent = GetComponent<HD2DPlaytestAgent>();
            if (_playtestAgent == null) _playtestAgent = gameObject.AddComponent<HD2DPlaytestAgent>();
            _playtestAgent.Bind(this);

            bool hasPrebakedScene = PlayerController != null;
            RollNextEncounterThreshold();

            // Boot XD Harken Audio Engine
            var audio = HD2DAudioManager.EnsureInstance();

            if (hasPrebakedScene)
            {
                _scene = _db.GetScene(SceneId);
                _map = _scene != null ? _db.GetMap(_scene.MapId) : null;
                AttachMapTilesetSwitchers(_scene != null ? _scene.MappicId : 2);
                CacheSceneNpcs();

                if (_scene != null && _map != null)
                {
                    PlayerController.Billboard?.SetOcclusionSilhouette(true);
                    PlayerController.BindScene(_scene, _map, SpawnX, SpawnY);
                    BindPlayerEvents();
                }
                _cutsceneDirector?.Bind(PlayerController, CameraRig, _map, _state, _npcObjects, transform);
                if (CameraRig != null && _map != null)
                {
                    CameraRig.SetMapBounds(_map.Width, _map.Height);
                    CameraRig.SnapToTarget();
                }

                _ui.SetScene(_scene, _map);
                _ui.UpdatePlayerMinimapDot(new Vector2Int(SpawnX, SpawnY));

                if (ShowTitleOnStart && _ui.TitleOverlay != null)
                {
                    _ui.TitleOverlay.Show();
                    audio.PlayFieldBgm(0, 200); // 0.mid = Official Title Theme
                }
                else
                {
                    PlayInitialSceneBgm(audio, _scene);
                }
            }
            else if (ShowTitleOnStart && _ui.TitleOverlay != null)
            {
                // Lightweight standalone Main.unity boot: present Title immediately with zero wasted map build!
                _ui.TitleOverlay.Show();
                audio.PlayFieldBgm(0, 200); // 0.mid = Official Title Theme
            }
            else
            {
                // Direct-to-field boot from lightweight Main.unity when ShowTitleOnStart is unchecked
                TransitionToScene(SceneId, SpawnX, SpawnY, 2, autoSave: false, runEnterScripts: false);
                PlayInitialSceneBgm(audio, _scene);
            }
        }

        private void BindPlayerEvents()
        {
            if (PlayerController == null || _playerEventsBound) return;
            PlayerController.OnNpcInteractRequested += HandleNpcInteract;
            PlayerController.OnAdvanceDialogueRequested += HandleAdvanceDialogue;
            PlayerController.OnTileEntered += HandleTileEntered;
            _playerEventsBound = true;
        }

        private void EnsurePlayerAndCameraRig()
        {
            if (PlayerController == null)
            {
                var playerGo = new GameObject("Hero_Akai");
                playerGo.transform.SetParent(transform, false);
                var heroBb = playerGo.AddComponent<HD2DBillboardSprite>();
                heroBb.EnableOcclusionSilhouette = true;
                heroBb.Initialize(1, 2, "Hero_Akai");
                PlayerController = playerGo.AddComponent<HD2DPlayerController>();
                PlayerController.Billboard = heroBb;
            }
            BindPlayerEvents();

            if (CameraRig == null)
            {
                CameraRig = GetComponentInChildren<HD2DCameraRig>(includeInactive: true);
                if (CameraRig == null && Camera.main != null)
                    CameraRig = Camera.main.GetComponent<HD2DCameraRig>();
                if (CameraRig == null)
                {
                    var camGo = new GameObject("Main Camera");
                    camGo.tag = "MainCamera";
                    camGo.transform.SetParent(transform, false);
                    var cam = camGo.AddComponent<Camera>();
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.08f, 0.11f, 0.20f, 1f);
                    cam.nearClipPlane = 0.5f;
                    cam.farClipPlane = 120f;
                    var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.None;
                    CameraRig = camGo.AddComponent<HD2DCameraRig>();
                }
            }
            if (CameraRig != null && PlayerController != null)
            {
                CameraRig.Target = PlayerController.transform;
            }
        }

        private void ResetRuntimeBeforeSceneReload()
        {
            _battlePresenter?.ForceAbortBattle();
            _cutsceneDirector?.ClearAll();
            _sceneSerialPaths.Clear();
            PlaytestAgent?.CancelMovement("reset", "Game state reset", "reset");
            _ui.SetHudVisible(true);
            _ui.SetFilmBars(false);
            _ui.HideStageEnding();
            _ui.GameOverOverlay?.Hide();
            _ui.Chapter1EndingOverlay?.Hide();
            _ui.ShopOverlay?.Close();
            _ui.PauseMenuOverlay?.Close();
            _ui.BlackNarrationOverlay?.Hide();
            _ui.HideDialogue();
            _activeVm = null;
            _currentYield = null;
            _awaitingPhase1GateChoice = false;
        }

        public void StartNewGame(bool startPrologue)
        {
            ResetRuntimeBeforeSceneReload();
            _ui.TitleOverlay?.Hide();

            _state = new GameState(PackId, _db.Manifest.FlagCount)
            {
                CurrentSceneId = startPrologue ? 100 : 1003,
                Gold = startPrologue ? 0 : 200,
                // Matches original flags.json event[0]: splayer 5 (Ada) before entering SC100 -> SC104 -> SC1001
                PlayerSpriteId = startPrologue ? 5 : 1,
            };

            if (startPrologue)
            {
                // Authentic original RC1 opening: Sprite (#6) in SC100 -> SC104 -> Ada (#5) in SC1001 -> Akai (#1) in SC1002
                var spriteActor = _db.GetActor(6);
                if (spriteActor != null) _state.Party.Add(PartyMemberState.FromActorDef(spriteActor));
                _ui.SetState(_state);
                TransitionToScene(100, 24, 17, 0, autoSave: false);
            }
            else
            {
                // Quick-start at Rainbow Castle courtyard already grants the King's 200G commission & starter gear
                _state.SetFlag(15, true);
                SeedQuickCastleStarterParty(_state);
                _ui.SetState(_state);
                TransitionToScene(1003, 20, 24, 2, autoSave: true);
                PlayInitialSceneBgm(HD2DAudioManager.Instance, _scene);
            }
        }

        private void SeedQuickCastleStarterParty(GameState targetState)
        {
            var akai = _db.GetActor(1);
            if (akai != null)
            {
                var member = BuildHeroStateFromDef(akai, Math.Max(1, akai.Level));
                var sword = _db.GetItem(75);
                var armor = _db.GetItem(114);
                var shield = _db.GetItem(125);
                var helm = _db.GetItem(136);
                if (sword != null) member.EquipItem(sword, _db.Items);
                if (armor != null) member.EquipItem(armor, _db.Items);
                if (shield != null) member.EquipItem(shield, _db.Items);
                if (helm != null) member.EquipItem(helm, _db.Items);
                targetState.Party.Add(member);
            }
            targetState.AddItem(30, 5); // 生命药草
            targetState.AddItem(33, 2); // 魔法药水
        }

        private void SkipOpeningCutscene()
        {
            ResetRuntimeBeforeSceneReload();

            _state = new GameState(PackId, _db.Manifest.FlagCount)
            {
                CurrentSceneId = 1002,
                Gold = 0,
            };
            SeedQuickCastleStarterParty(_state);
            _ui.SetState(_state);
            TransitionToScene(1002, 6, 7, 2, autoSave: true);
        }

        public void SaveToSlot(int slotIndex)
        {
            if (_state == null || _db == null) return;
            if (_scene != null && !_scene.CanSave) return;
            if (PlayerController != null)
            {
                _state.PlayerX = PlayerController.CurrentTile.x;
                _state.PlayerY = PlayerController.CurrentTile.y;
                _state.PlayerDir = PlayerController.FacingDir;
            }
            _state.CurrentSceneId = SceneId;
            SaveSystem.SaveToDirectory(SaveRootDir, slotIndex, _state, _db);
            _ui.TitleOverlay?.RefreshContinueAvailability();
        }

        public bool LoadFromSaveSlot(int slotIndex)
        {
            var loaded = SaveSystem.LoadFromDirectory(SaveRootDir, slotIndex, _db);
            if (loaded?.State == null) return false;

            ResetRuntimeBeforeSceneReload();
            _ui.TitleOverlay?.Hide();

            _state = loaded.State;
            _ui.SetState(_state);
            TransitionToScene(_state.CurrentSceneId, _state.PlayerX, _state.PlayerY, _state.PlayerDir, autoSave: false, runEnterScripts: false);
            PlayInitialSceneBgm(HD2DAudioManager.Instance, _scene);
            return true;
        }

        public void ReturnToTitleScreen()
        {
            ResetRuntimeBeforeSceneReload();
            _ui.TitleOverlay?.Show();
            HD2DAudioManager.Instance?.PlayFieldBgm(0, 250);
        }

        private static void PlayInitialSceneBgm(HD2DAudioManager audio, SceneDef scene)
        {
            if (audio == null) return;
            if (scene?.EnterCommands != null)
            {
                foreach (var cmd in scene.EnterCommands)
                {
                    if (cmd != null && cmd.Count >= 2 && string.Equals(cmd[0], "psound", StringComparison.OrdinalIgnoreCase))
                    {
                        audio.PlayBgmFromFile(cmd[1], 250);
                        return;
                    }
                }
            }
            audio.PlayFieldBgm(4, 250);
        }

        private void OnDestroy()
        {
            if (PlayerController != null)
            {
                PlayerController.OnNpcInteractRequested -= HandleNpcInteract;
                PlayerController.OnAdvanceDialogueRequested -= HandleAdvanceDialogue;
                PlayerController.OnTileEntered -= HandleTileEntered;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _ui == null) return;

            bool inBattle = _battlePresenter != null && _battlePresenter.IsBattleActive;
            _ui.SetHudVisible(!inBattle);
            var kbAny = Keyboard.current;
            if (kbAny != null && kbAny.f8Key.wasPressedThisFrame)
            {
                HD2DSpriteSource.ToggleAssetMode();
                HD2DAudioManager.Instance?.PlayUiConfirm();
            }
            if (kbAny != null && kbAny.f9Key.wasPressedThisFrame)
            {
                HD2DAudioManager.Instance?.ToggleMute();
                _ui.RefreshAudioMuteLabels();
            }

            if (inBattle)
            {
                _interactBubble?.Hide();
                return;
            }

            // Feed virtual joystick + touch sprint (or AI playtest agent A* controller) into player controller
            if (PlayerController != null)
            {
                if (_playtestAgent != null && _playtestAgent.IsDrivingMovement)
                {
                    PlayerController.ExternalMoveInput = _playtestAgent.CurrentMoveInput;
                    PlayerController.ExternalSprintHeld = _playtestAgent.CurrentSprintHeld;
                }
                else
                {
                    PlayerController.ExternalMoveInput = _ui.Joystick != null ? _ui.Joystick.Value : Vector2.zero;
                    PlayerController.ExternalSprintHeld = _ui.TouchSprintActive;
                }
                PlayerController.InputLocked = _ui.IsAnyBlockingModalOpen
                    || (_cutsceneDirector != null && _cutsceneDirector.IsBlockingCutscene);
                _ui.RefreshHeader(PlayerController.IsSprinting);
                _ui.UpdatePlayerMinimapDot(PlayerController.CurrentTile);

                // Update floating speech bubble anchored to exact measured hair-top of nearest interactable NPC
                if (!PlayerController.InputLocked && PlayerController.NearestInteractableNpc != null)
                {
                    HD2DBillboardSprite npcBb = null;
                    if (_npcObjects.TryGetValue(PlayerController.NearestInteractableNpc.Id, out var npcGo) && npcGo != null)
                    {
                        npcBb = npcGo.GetComponent<HD2DBillboardSprite>();
                    }
                    _interactBubble?.ShowAt(PlayerController.NearestInteractableWorldPos, PlayerController.NearestInteractableNpc.Name, npcBb);
                }
                else
                {
                    _interactBubble?.Hide();
                }
            }

            if (_ui.IsTitleVisible || _ui.IsShopOpen || (_ui.ShopOverlay != null && _ui.ShopOverlay.WasClosedThisFrame) || _ui.IsEndingVisible || _ui.IsGameOverVisible || _ui.IsChapter1EndingVisible) return;
            if (_cutsceneDirector != null && _cutsceneDirector.IsBlockingCutscene) return;

            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool pausePressed = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
                || (pad != null && pad.startButton.wasPressedThisFrame)
                || (_ui.IsPauseMenuOpen && pad != null && pad.buttonEast.wasPressedThisFrame);

            if (pausePressed)
            {
                if (!_ui.IsDialogueVisible) _ui.TogglePauseMenu();
                return;
            }

            if (!_ui.IsAnyBlockingModalOpen)
            {
                if (pad != null && pad.selectButton.wasPressedThisFrame) _ui.ToggleMinimap();
                if (kb == null) return;
                if (kb.bKey.wasPressedThisFrame) LaunchQuickDemoBattle();
                else if (kb.mKey.wasPressedThisFrame) _ui.ToggleMinimap();
                else if (kb.digit1Key.wasPressedThisFrame) TransitionToScene(1003, 20, 24, 2);
                else if (kb.digit2Key.wasPressedThisFrame) TransitionToScene(1006, 22, 10, 2);
                else if (kb.digit3Key.wasPressedThisFrame) TransitionToScene(1007, 15, 16, 2);
            }
        }

        private void AttachMapTilesetSwitchers(int fallbackMappicId)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                var m = Regex.Match(child.name, @"^Tilemap_M\d+_Tileset(\d+)");
                if (!m.Success) continue;
                int mappicId = int.TryParse(m.Groups[1].Value, out var parsed) ? parsed : fallbackMappicId;
                var mr = child.GetComponent<MeshRenderer>();
                if (mr == null || mr.sharedMaterial == null) continue;
                var sw = child.GetComponent<HD2DMapTilesetSwitcher>();
                if (sw == null) sw = child.gameObject.AddComponent<HD2DMapTilesetSwitcher>();
                sw.Initialize(mappicId, mr.sharedMaterial);
            }
        }

        private void CacheSceneNpcs()
        {
            _npcObjects.Clear();
            var npcContainer = transform.Find("NPCs");
            if (npcContainer == null) return;
            for (int i = 0; i < npcContainer.childCount; i++)
            {
                var child = npcContainer.GetChild(i).gameObject;
                var m = Regex.Match(child.name, @"^NPC_(\d+)_");
                if (m.Success && int.TryParse(m.Groups[1].Value, out var nid))
                {
                    _npcObjects[nid] = child;
                    child.GetComponent<HD2DBillboardSprite>()?.SetOcclusionSilhouette(false);
                }
            }
        }

        public void TransitionToScene(int targetSceneId, int tx, int ty, int dir, bool autoSave = true, bool runEnterScripts = true)
        {
            var nextScene = _db.GetScene(targetSceneId);
            if (nextScene == null) return;
            var nextMap = _db.GetMap(nextScene.MapId);
            if (nextMap == null) return;

            EnsurePlayerAndCameraRig();
            _cutsceneDirector?.ClearAll();
            _sceneSerialPaths.Clear();
            _ui?.SetFilmBars(false);
            _ui?.HideStageEnding();

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var ch = transform.GetChild(i).gameObject;
                if ((PlayerController != null && ch == PlayerController.gameObject)
                    || (CameraRig != null && ch == CameraRig.gameObject)
                    || (_interactBubble != null && ch == _interactBubble.gameObject)
                    || ch.name == "RainbowHUD_Canvas"
                    || ch.name == "RainbowBattleHUD_Canvas")
                    continue;
                // Detach immediately before deferred Destroy so transform.Find("NPCs") in CacheSceneNpcs()
                // never matches the previous scene's pending-destroy NPCs container!
                ch.SetActive(false);
                ch.transform.SetParent(null, false);
                Destroy(ch);
            }

            SceneId = targetSceneId;
            _scene = nextScene;
            _map = nextMap;
            _state.CurrentSceneId = targetSceneId;
            _state.StepsSinceEncounter = 0;

            bool isSkyCutscene = targetSceneId >= 100 && targetSceneId <= 103;
            if (!isSkyCutscene && !nextMap.IsWalkable(tx, ty))
            {
                HD2DMapBuilder.FindWalkableSpawnPublic(nextMap, out tx, out ty);
            }

            _state.PlayerX = tx;
            _state.PlayerY = ty;
            _state.PlayerDir = dir;

            HD2DMapBuilder.BuildSceneContentsInto(
                transform,
                _db,
                _scene,
                _map,
                HD2DMapBuilder.TileToWorld(tx, ty, nextMap.Height, 0.01f),
                PlayerController != null ? PlayerController.transform : null);
            AttachMapTilesetSwitchers(_scene.MappicId);
            CacheSceneNpcs();

            PlayerController.BindScene(_scene, _map, tx, ty, dir);
            if (_state.PlayerSpriteId > 0) PlayerController.SetVisualSprite(_state.PlayerSpriteId);
            ApplyPersistedHiddenNpcsForCurrentScene();
            _cutsceneDirector?.Bind(PlayerController, CameraRig, _map, _state, _npcObjects, transform);
            if (CameraRig != null)
            {
                CameraRig.SetMapBounds(_map.Width, _map.Height);
                CameraRig.SnapToTarget();
            }

            _ui.SetScene(_scene, _map);
            _ui.UpdatePlayerMinimapDot(new Vector2Int(tx, ty));

            if (autoSave && _scene.CanSave && _state.Party.Count > 0)
            {
                SaveSystem.SaveToDirectory(SaveRootDir, SaveSystem.AutoSaveSlot, _state, _db);
                _ui.TitleOverlay?.RefreshContinueAvailability();
            }

            if (runEnterScripts && _scene.EnterCommands != null && _scene.EnterCommands.Count > 0)
            {
                RunScript(_scene.EnterCommands);
            }
        }

        private void ApplyPersistedHiddenNpcsForCurrentScene()
        {
            if (_state?.HiddenNpcsByScene == null) return;
            if (!_state.HiddenNpcsByScene.TryGetValue(SceneId, out var hiddenIds) || hiddenIds == null) return;
            PlayerController?.SetHiddenNpcs(hiddenIds);
            foreach (int nid in hiddenIds)
            {
                if (_npcObjects.TryGetValue(nid, out var go) && go != null) go.SetActive(false);
            }
        }

        private void HandleTileEntered(Vector2Int tile)
        {
            if (_activeVm != null || (_battlePresenter != null && _battlePresenter.IsBattleActive)) return;
            HD2DAudioManager.Instance?.PlayFootstep();

            if (_scene?.TriggerZones != null)
            {
                foreach (var tz in _scene.TriggerZones)
                {
                    if (tz.Coords != null && tz.Coords.Exists(c => c.X == tile.x && c.Y == tile.y))
                    {
                        RunScript(tz.Commands);
                        return;
                    }
                }
            }

            if (_scene?.EncounterTable?.Entries != null && _scene.EncounterTable.Entries.Count > 0)
            {
                _state.StepsSinceEncounter++;
                if (_state.StepsSinceEncounter >= _nextEncounterThreshold)
                {
                    _state.StepsSinceEncounter = 0;
                    RollNextEncounterThreshold();
                    LaunchRandomEncounter();
                }
            }
        }

        public void TriggerNpcInteractFromPlaytest(NpcDef npc) => HandleNpcInteract(npc);
        public void AdvanceDialogueForPlaytest() => HandleAdvanceDialogue();
        public void SelectChoiceForPlaytest(int choiceIndex) => HandleChoiceSelected(choiceIndex);
        public void SkipOpeningForPlaytest() => SkipOpeningCutscene();

        private void HandleNpcInteract(NpcDef npc)
        {
            if (npc == null || _activeVm != null || (_battlePresenter != null && _battlePresenter.IsBattleActive)) return;
            HD2DAudioManager.Instance?.PlayUiConfirm();
            RunScript(npc.InteractCommands);
        }

        private void HandleAdvanceDialogue()
        {
            if (_ui != null && _ui.IsEndingVisible)
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                _ui.TriggerEndingReturn();
                return;
            }
            if (_cutsceneDirector != null && _cutsceneDirector.TryFastForwardBlockingCue())
            {
                return;
            }
            if (_currentYield == null || _activeVm == null) return;
            if (_currentYield.Kind == ScriptYieldKind.Choose) return;
            if (_currentYield.Kind == ScriptYieldKind.BlackNarration && _ui.BlackNarrationOverlay != null)
            {
                if (_ui.BlackNarrationOverlay.TryCompleteOrAdvance()) return;
                AdvanceScript();
                return;
            }
            if (!(SceneId >= 100 && SceneId <= 104))
            {
                HD2DAudioManager.Instance?.PlayDialogBlip();
            }
            if (_ui.TryCompleteTypewriterOrAdvance()) return;
            AdvanceScript();
        }

        private void HandleChoiceSelected(int choiceIndex)
        {
            if (_activeVm == null) return;
            HD2DAudioManager.Instance?.PlayUiConfirm();
            if (_awaitingPhase1GateChoice)
            {
                _awaitingPhase1GateChoice = false;
                if (choiceIndex == 0)
                {
                    _activeVm = null;
                    _currentYield = null;
                    _ui.HideDialogue();
                    PlayChapter1FinaleForPreview(-1);
                    return;
                }
            }
            _activeVm.ProvideChoiceResult(choiceIndex);
            AdvanceScript();
        }

        private void RunScript(List<List<string>> commands)
        {
            _hadEvent47BeforeScript = _state != null && _state.GetFlag(47);
            _activeVm = new ScriptVM(_db, _state, _scene, emitCutsceneCues: true, sharedSerialPaths: _sceneSerialPaths);
            _activeVm.Load(commands);
            AdvanceScript();
        }

        private void AdvanceScript()
        {
            if (_activeVm == null) return;
            while (true)
            {
                var y = _activeVm.Step();
                _ui.RefreshPartyHud();
                _ui.RefreshHeader();

                if (y.Kind == ScriptYieldKind.Completed)
                {
                    _activeVm = null;
                    _currentYield = null;
                    _ui.HideDialogue();
                    _ui.BlackNarrationOverlay?.Hide();

                    bool justPlacedCh1Gems = SceneId == 1003
                        && !_hadEvent47BeforeScript
                        && _state != null
                        && _state.GetFlag(47)
                        && !_state.Chapter1FinaleCompleted;
                    if (justPlacedCh1Gems)
                    {
                        _state.Chapter1FinaleCompleted = true;
                        SaveToSlot(SaveSystem.AutoSaveSlot);
                        StartChapter1FinaleCinematography(-1);
                        return;
                    }

                    if (_ui.IsFilmBarsActive && !(SceneId >= 100 && SceneId <= 104))
                    {
                        _ui.SetFilmBars(false);
                    }
                    return;
                }
                if (y.Kind == ScriptYieldKind.HideNpc)
                {
                    if (_cutsceneDirector != null && _cutsceneDirector.HideDynamicSpriteIfPresent(y.NpcId))
                    {
                        continue;
                    }
                    _state.MarkSceneNpcHidden(SceneId, y.NpcId);
                    if (_npcObjects.TryGetValue(y.NpcId, out var go) && go != null) go.SetActive(false);
                    PlayerController?.MarkNpcHidden(y.NpcId);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.SetFilmBars)
                {
                    _ui.SetFilmBars(y.BoolFlag);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.SetPlayerSprite)
                {
                    PlayerController?.SetVisualSprite(y.CutsceneSpriteId);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.SetActorVisible)
                {
                    _cutsceneDirector?.SetActorVisible(y.NpcId, y.BoolFlag);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.SetCameraTarget)
                {
                    _cutsceneDirector?.SetCameraTarget(y.NpcId);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.MoveActor)
                {
                    _ui.BlackNarrationOverlay?.Hide();
                    _cutsceneDirector?.MoveActor(y.NpcId, y.TargetX, y.TargetY, y.TargetDir);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.SpawnCutsceneSprite)
                {
                    _ui.BlackNarrationOverlay?.Hide();
                    _ui.HideDialogue();
                    if (y.SerialBlocksScript && _cutsceneDirector != null)
                    {
                        _currentYield = null;
                        _cutsceneDirector.SpawnCutsceneSprite(y, AdvanceScript);
                        return;
                    }
                    _cutsceneDirector?.SpawnCutsceneSprite(y);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.RunSerialPath)
                {
                    _ui.BlackNarrationOverlay?.Hide();
                    _ui.HideDialogue();
                    if (y.SerialBlocksScript && _cutsceneDirector != null)
                    {
                        _currentYield = null;
                        _cutsceneDirector.ExecuteSerialPath(y.NpcId, y.SerialSteps, true, 0, AdvanceScript);
                        return;
                    }
                    _cutsceneDirector?.ExecuteSerialPath(y.NpcId, y.SerialSteps, false, 0, null);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.Delay)
                {
                    _ui.BlackNarrationOverlay?.Hide();
                    _ui.HideDialogue();
                    if (_cutsceneDirector != null)
                    {
                        _currentYield = null;
                        _cutsceneDirector.StartDelay(y.DelayFrames, AdvanceScript);
                        return;
                    }
                    continue;
                }
                if (y.Kind == ScriptYieldKind.PanCameraToTile)
                {
                    _ui.BlackNarrationOverlay?.Hide();
                    _ui.HideDialogue();
                    if (_cutsceneDirector != null)
                    {
                        _currentYield = null;
                        _cutsceneDirector.StartCameraPan(y.TargetX, y.TargetY, y.SpriteSpeedLevel, AdvanceScript);
                        return;
                    }
                    continue;
                }
                if (y.Kind == ScriptYieldKind.StageTransition)
                {
                    if (y.StageId == 0 && y.StageSubId == 2)
                    {
                        _activeVm = null;
                        _currentYield = null;
                        _ui.HideDialogue();
                        _ui.BlackNarrationOverlay?.Hide();
                        _ui.SetFilmBars(false);
                        bool isVictory = _state.Party.Count == 0 || _state.Party[0].CurrentHp > 0;
                        _ui.ShowStageEnding(isVictory, ReturnToTitleScreen);
                        return;
                    }
                    continue;
                }
                if (y.Kind == ScriptYieldKind.PlaySound)
                {
                    HD2DAudioManager.Instance?.PlayBgmFromFile(y.SoundFile);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.StopSound)
                {
                    HD2DAudioManager.Instance?.StopBgm(350);
                    continue;
                }
                if (y.Kind == ScriptYieldKind.Backward)
                {
                    PlayerController?.StepBackwardOneTile();
                    continue;
                }
                if (y.Kind == ScriptYieldKind.Shop)
                {
                    _currentYield = y;
                    _ui.HideDialogue();
                    _ui.BlackNarrationOverlay?.Hide();
                    if (_ui.ShopOverlay != null)
                    {
                        _ui.ShopOverlay.Open(_db, _state, y.ShopMode, y.ShopItemIds, () =>
                        {
                            _currentYield = null;
                            _ui.RefreshPartyHud();
                            _ui.RefreshHeader();
                            AdvanceScript();
                        });
                        return;
                    }
                    continue;
                }
                if (y.Kind == ScriptYieldKind.SceneTransition)
                {
                    _activeVm = null;
                    _currentYield = null;
                    _ui.HideDialogue();
                    _ui.BlackNarrationOverlay?.Hide();
                    if (Phase1ChapterGateEnabled && y.TargetSceneId >= 1027)
                    {
                        TriggerPhase1ChapterGateNotice();
                        return;
                    }
                    if (SceneId < 100 || SceneId > 104)
                    {
                        HD2DAudioManager.Instance?.PlayPortalWarp();
                    }
                    TransitionToScene(y.TargetSceneId, y.TargetX, y.TargetY, y.TargetDir);
                    return;
                }
                if (y.Kind == ScriptYieldKind.Fight)
                {
                    _currentYield = null;
                    _ui.HideDialogue();
                    _ui.BlackNarrationOverlay?.Hide();
                    int bgId = y.FightBgId > 0 ? y.FightBgId : (_scene != null ? _scene.MappicId : 2);
                    _battlePresenter.StartBattle(_db, _state, y.FightEnemyIds, y.FightCanRun, y.FightLoseGameOver, (outcome) =>
                    {
                        if (outcome == BattleOutcome.Defeat && y.FightLoseGameOver)
                        {
                            // Abort the defeated Boss/event script so post-fight flags never leak,
                            // and present formal Game Over screen (AutoSave / Manual Save / Title).
                            TriggerFormalGameOver();
                            return;
                        }
                        _ui.RefreshPartyHud();
                        _activeVm?.ProvideBattleResult(outcome == BattleOutcome.Victory);
                        AdvanceScript();
                    }, bgId, CameraRig);
                    return;
                }
                if (y.Kind == ScriptYieldKind.BlackNarration)
                {
                    _currentYield = y;
                    _ui.HideDialogue();
                    if (_ui.BlackNarrationOverlay != null)
                    {
                        _ui.BlackNarrationOverlay.Show(y.Text, SceneId >= 100 && SceneId <= 104);
                        return;
                    }
                    _ui.ShowDialogue(y, _scene);
                    return;
                }
                if (y.Kind == ScriptYieldKind.Say || y.Kind == ScriptYieldKind.Info || y.Kind == ScriptYieldKind.Choose)
                {
                    _currentYield = y;
                    _ui.BlackNarrationOverlay?.Hide();
                    _ui.ShowDialogue(y, _scene);
                    _cutsceneDirector?.OnDialogueShown(y);
                    return;
                }
            }
        }

        private sealed class SystemRandomSource : IRandomSource
        {
            private readonly System.Random _rng;
            public SystemRandomSource(System.Random rng) => _rng = rng;
            public int NextInt(int maxExclusive) => _rng.Next(maxExclusive);
        }

        private void LaunchRandomEncounter()
        {
            var ids = BattleCalculator.RollRandomEncounterEnemies(
                _scene.EncounterTable,
                _db?.Rules,
                new SystemRandomSource(_encounterRng));
            if (ids == null || ids.Length == 0) return;

            int bgId = _scene.EncounterTable.DefaultBgEffectId > 0
                ? _scene.EncounterTable.DefaultBgEffectId
                : (_scene != null ? _scene.MappicId : 2);
            _battlePresenter.StartBattle(_db, _state, ids, canRun: true, loseIsGameOver: true, (outcome) =>
            {
                if (outcome == BattleOutcome.Defeat)
                {
                    TriggerFormalGameOver();
                    return;
                }
                _ui.RefreshPartyHud();
            }, bgId, CameraRig);
        }

        public void TriggerFormalGameOver()
        {
            _activeVm = null;
            _currentYield = null;
            _awaitingPhase1GateChoice = false;
            _cutsceneDirector?.ClearAll();
            _ui?.HideDialogue();
            _ui?.BlackNarrationOverlay?.Hide();
            _ui?.PauseMenuOverlay?.Close();
            _ui?.ShopOverlay?.Close();
            _ui?.SetFilmBars(false);
            HD2DAudioManager.Instance?.PlayGameOverBgm(550);
            _ui?.RefreshPartyHud();
            _ui?.RefreshHeader();
            if (_ui?.GameOverOverlay != null)
            {
                _ui.GameOverOverlay.Show(_scene != null ? _scene.Name : "彩虹城堡", _state);
            }
            else
            {
                _ui?.ShowStageEnding(false, ReturnToTitleScreen);
            }
        }

        public void TriggerPhase1ChapterGateNotice()
        {
            PlayerController?.StepBackwardOneTile();
            _awaitingPhase1GateChoice = true;
            var gateCommands = new List<List<string>>
            {
                new List<string> { "say", "-1", "西北大陆的彩虹传送阵正流转着耀眼辉光——第二章《西北大陆篇》正在精心制作中，敬请期待！" },
                new List<string> { "choose", "-1", "是否重温第一章《虹辉初燃》电影完结演出？", "重温完结演出|暂留东亚继续探索" },
            };
            RunScript(gateCommands);
        }

        private void StartChapter1FinaleCinematography(int jumpToAct)
        {
            _activeVm = null;
            _currentYield = null;
            _awaitingPhase1GateChoice = false;
            _ui?.HideDialogue();
            _ui?.BlackNarrationOverlay?.Hide();
            _ui?.PauseMenuOverlay?.Close();
            _ui?.ShopOverlay?.Close();
            _ui?.SetFilmBars(jumpToAct <= 0);
            _ui?.Chapter1EndingOverlay?.BeginSequence(_cutsceneDirector, _db, _state, jumpToAct);
        }

        public void PlayChapter1FinaleForPreview(int jumpToAct = -1)
        {
            _ui?.TitleOverlay?.Hide();
            _ui?.GameOverOverlay?.Hide();
            _cutsceneDirector?.ClearAll();
            if (_state != null && _db != null)
            {
                int[] ch1Heroes = { 1, 2, 3, 4 };
                foreach (int hid in ch1Heroes)
                {
                    var existing = _state.Party.Find(p => p.ActorId == hid);
                    if (existing == null)
                    {
                        var def = _db.GetActor(hid);
                        if (def != null) _state.Party.Add(BuildHeroStateFromDef(def, Math.Max(10, def.Level)));
                    }
                    else if (existing.Level < 10)
                    {
                        var def = _db.GetActor(hid);
                        if (def != null)
                        {
                            int idx = _state.Party.IndexOf(existing);
                            var upgraded = BuildHeroStateFromDef(def, 10);
                            upgraded.EquippedItems = new Dictionary<int, int>(existing.EquippedItems);
                            upgraded.RecalculateEffectiveStats(_db.Items);
                            upgraded.CurrentHp = upgraded.MaxHp;
                            upgraded.CurrentMp = upgraded.MaxMp;
                            _state.Party[idx] = upgraded;
                        }
                    }
                }
                _state.SetFlag(14, true); // Skip Akai's mother intro cutscene on reload
                _state.SetFlag(47, true);
                _state.Chapter1FinaleCompleted = true;
            }
            if (SceneId != 1003 || PlayerController == null)
            {
                TransitionToScene(1003, 7, 10, 0, autoSave: false, runEnterScripts: false);
            }
            else
            {
                PlayerController.SnapToTile(7, 10);
                PlayerController.Billboard?.SetDirection(0);
                CameraRig?.SnapToTarget();
            }
            StartChapter1FinaleCinematography(jumpToAct);
        }

        private void HandleChapter1FinaleContinueExploring()
        {
            _ui?.SetFilmBars(false);
            SaveToSlot(SaveSystem.AutoSaveSlot);
            PlayInitialSceneBgm(HD2DAudioManager.Instance, _scene);
            _ui?.RefreshPartyHud();
            _ui?.RefreshHeader();
        }

        private void HandleChapter1FinaleReturnToTitle()
        {
            _ui?.SetFilmBars(false);
            SaveToSlot(SaveSystem.AutoSaveSlot);
            ReturnToTitleScreen();
        }

        private PartyMemberState BuildHeroStateFromDef(ActorDef def, int targetLevel)
        {
            int lvl = Math.Max(1, targetLevel);
            var learn = _db.GetLearnTable(def.ClassId);
            var snap = BattleCalculator.SimulateHeroAtLevel(def, lvl, learn, _db.Rules, _db.GrowthProfiles);
            var skills = new List<int>(def.SkillsOrAi ?? new List<int>());
            foreach (int sk in snap.Skills)
            {
                if (!skills.Contains(sk)) skills.Add(sk);
            }
            var member = new PartyMemberState
            {
                ActorId = def.Id,
                Name = def.Name,
                ClassId = def.ClassId,
                Level = snap.Level,
                BaseMaxHp = Math.Max(20, snap.MaxHp),
                BaseMaxMp = Math.Max(0, snap.MaxMp),
                BaseAtk = Math.Max(5, snap.Atk),
                BaseDef = Math.Max(1, snap.Def),
                BaseSpd = Math.Max(1, snap.Spd),
                CurrentHp = Math.Max(20, snap.MaxHp),
                CurrentMp = Math.Max(0, snap.MaxMp),
                KnownSkills = skills,
            };
            member.RecalculateEffectiveStats(_db.Items);
            member.CurrentHp = member.MaxHp;
            member.CurrentMp = member.MaxMp;
            return member;
        }

        public void ReloadContentDatabaseFromDisk()
        {
            string packPath = System.IO.Path.Combine(Application.streamingAssetsPath, "ContentPacks", PackId);
            if (System.IO.Directory.Exists(packPath))
            {
                _db = ContentDatabase.LoadFromDirectory(packPath);
            }
        }

        /// <summary>
        /// Editor Studio live debug hook: hot-reloads ContentPack from disk and launches a 3D battle
        /// using the exact hero & enemy ActorDefs edited in RainbowActorSkillStudioWindow!
        /// </summary>
        private int ResolveFallbackBattleBgId()
        {
            if (_scene?.EncounterTable != null && _scene.EncounterTable.DefaultBgEffectId > 0)
                return _scene.EncounterTable.DefaultBgEffectId;
            if (_scene != null && _scene.MappicId == 1) return 1; // Overworld meadow
            return 3; // Castle / Town / Tower stone hall
        }

        public bool WarpSceneForPlaytest(int targetSceneId, int spawnX = -1, int spawnY = -1)
        {
            if (_db == null || _state == null) return false;
            var targetScene = _db.GetScene(targetSceneId);
            if (targetScene == null) return false;
            var targetMap = _db.GetMap(targetScene.MapId);
            int sx = spawnX >= 0 ? spawnX : (targetMap != null ? Mathf.Clamp(targetMap.Width / 2, 1, Math.Max(1, targetMap.Width - 2)) : 8);
            int sy = spawnY >= 0 ? spawnY : (targetMap != null ? Mathf.Clamp(targetMap.Height / 2, 1, Math.Max(1, targetMap.Height - 2)) : 8);
            ResetRuntimeBeforeSceneReload();
            _ui?.TitleOverlay?.Hide();
            TransitionToScene(targetSceneId, sx, sy, 2, autoSave: false, runEnterScripts: false);
            PlayInitialSceneBgm(HD2DAudioManager.Instance, _scene);
            return true;
        }

        // Run the real forest trigger, including its dialogue, battle callback
        // and post-fight flags. The battle-only preview skips all three.
        internal bool PreviewWitchStory(int level)
        {
            if (_db == null || _state == null || _battlePresenter == null || _battlePresenter.IsBattleActive)
                return false;
            var party = new List<PartyMemberState>();
            for (int id = 1; id <= 4; ++id)
            {
                var hero = _db.GetActor(id);
                if (hero == null) return false;
                party.Add(BuildHeroStateFromDef(hero, Mathf.Clamp(level, hero.Level, 35)));
            }
            if (!WarpSceneForPlaytest(1023, 11, 9)) return false;
            _state.Party.Clear();
            _state.Party.AddRange(party);
            _state.SetFlag(33, true);
            _state.SetFlag(37, false);
            if (_state.GetItemCount(7) == 0) _state.AddItem(7, 1);
            HandleTileEntered(new Vector2Int(11, 9));
            return _activeVm != null;
        }

        public void LaunchCustomTestBattle(int[] heroActorIds, int[] enemyActorIds, int overrideBgId = 0, int minHeroLevel = 1, bool canRun = true)
        {
            if (_battlePresenter == null) return;
            ReloadContentDatabaseFromDisk();

            if (heroActorIds != null && heroActorIds.Length > 0)
            {
                _state.Party.Clear();
                foreach (int hid in heroActorIds)
                {
                    var def = _db.GetActor(hid);
                    if (def == null) continue;
                    var member = BuildHeroStateFromDef(def, Math.Max(minHeroLevel, def.Level));
                    _state.Party.Add(member);
                }
                _ui?.RefreshPartyHud();
            }

            int[] defaultEnemies = (_db.BattleConfig?.DemoEnemyIds != null && _db.BattleConfig.DemoEnemyIds.Count > 0)
                ? _db.BattleConfig.DemoEnemyIds.ToArray()
                : _db.Actors.Values.Where(a => !a.IsPlayable).Take(2).Select(a => a.Id).ToArray();
            int[] enemies = (enemyActorIds != null && enemyActorIds.Length > 0) ? enemyActorIds : defaultEnemies;
            int bgId = overrideBgId > 0 ? overrideBgId : ResolveFallbackBattleBgId();

            _battlePresenter.StartBattle(_db, _state, enemies, canRun: canRun, loseIsGameOver: false, (outcome) =>
            {
                if (outcome == BattleOutcome.Defeat) RestorePartyForPrototype();
                _ui?.RefreshPartyHud();
                _ui?.RefreshHeader();
            }, bgId, CameraRig);
        }

        public void LaunchQuickDemoBattle()
        {
            if (_battlePresenter == null || _battlePresenter.IsBattleActive) return;

            var demoHeroes = _db.BattleConfig?.DemoHeroIds;
            if (demoHeroes != null && demoHeroes.Count > 0)
            {
                foreach (int hid in demoHeroes)
                {
                    if (_state.Party.Any(p => p.ActorId == hid)) continue;
                    var def = _db.GetActor(hid);
                    if (def == null) continue;
                    _state.Party.Add(BuildHeroStateFromDef(def, Math.Max(5, def.Level)));
                }
                _ui?.RefreshPartyHud();
            }

            int[] enemies = (_db.BattleConfig?.DemoEnemyIds != null && _db.BattleConfig.DemoEnemyIds.Count > 0)
                ? _db.BattleConfig.DemoEnemyIds.ToArray()
                : _db.Actors.Values.Where(a => !a.IsPlayable).Take(2).Select(a => a.Id).ToArray();

            _battlePresenter.StartBattle(_db, _state, enemies, canRun: true, loseIsGameOver: false, (outcome) =>
            {
                if (outcome == BattleOutcome.Defeat) RestorePartyForPrototype();
                _ui.RefreshPartyHud();
                _ui.RefreshHeader();
            }, ResolveFallbackBattleBgId(), CameraRig);
        }

        private void RecoverPartyFromDefeat()
        {
            RestorePartyForPrototype();
            if (PlayerController == null || _map == null || _scene == null) return;

            var triggerTiles = new HashSet<Vector2Int>();
            if (_scene.TriggerZones != null)
            {
                foreach (var tz in _scene.TriggerZones)
                {
                    if (tz.Coords == null) continue;
                    foreach (var c in tz.Coords) triggerTiles.Add(new Vector2Int(c.X, c.Y));
                }
            }

            var cur = PlayerController.CurrentTile;
            if (!triggerTiles.Contains(cur)) return;

            var blockedNpcs = new HashSet<Vector2Int>();
            if (_scene.Npcs != null)
            {
                foreach (var n in _scene.Npcs)
                {
                    if (n.SpriteId > 0 && !_state.IsSceneNpcHidden(SceneId, n.Id))
                        blockedNpcs.Add(new Vector2Int(n.X, n.Y));
                }
            }

            var visited = new HashSet<Vector2Int> { cur };
            var queue = new Queue<(Vector2Int tile, int dist)>();
            queue.Enqueue((cur, 0));
            Vector2Int bestSafe = cur;
            bool foundAnySafe = false;
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                var (t, d) = queue.Dequeue();
                if (d > 8) break;
                if (d > 0 && !triggerTiles.Contains(t))
                {
                    if (!foundAnySafe)
                    {
                        bestSafe = t;
                        foundAnySafe = true;
                    }
                    if (d >= 2)
                    {
                        bestSafe = t;
                        break;
                    }
                }
                for (int k = 0; k < 4; k++)
                {
                    var nt = new Vector2Int(t.x + dx[k], t.y + dy[k]);
                    if (visited.Contains(nt)) continue;
                    if (!_map.IsWalkable(nt.x, nt.y) || blockedNpcs.Contains(nt)) continue;
                    visited.Add(nt);
                    queue.Enqueue((nt, d + 1));
                }
            }

            if (foundAnySafe)
            {
                PlayerController.SnapToTile(bestSafe.x, bestSafe.y);
                _state.PlayerX = bestSafe.x;
                _state.PlayerY = bestSafe.y;
                _ui?.UpdatePlayerMinimapDot(bestSafe);
                CameraRig?.SnapToTarget();
            }
        }

        private void RestorePartyForPrototype()
        {
            foreach (var p in _state.Party)
            {
                p.CurrentHp = p.MaxHp;
                p.CurrentMp = p.MaxMp;
            }
        }

        private void RollNextEncounterThreshold()
        {
            int min = _db?.Rules != null ? _db.Rules.EncounterStepMin : 16;
            int max = _db?.Rules != null ? _db.Rules.EncounterStepMax : 21;
            _nextEncounterThreshold = _encounterRng.Next(min, max + 1);
        }
    }
}
