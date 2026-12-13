using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Thin Battle Orchestrator connecting pure C# 1:1 Original CTB BattleSession (Core) with:
    /// - HD2DBattleStage (config-driven 3D diorama + formations + camera)
    /// - HD2DBattleVfxSystem (config-driven pixelfx dual-pass VFX + point light + pixel sparks)
    /// - HD2DBattleHud (authentic 4-command deck: 攻击 / 魔法 / 物品 / 逃跑, scrollable drawers, manual ally picker)
    /// Zero hardcoded character/skill/stage logic!
    /// </summary>
    public sealed partial class HD2DBattlePresenter : MonoBehaviour
    {
        public bool IsBattleActive => _session != null;
        public bool IsWaitingForPlayerInput => _session != null && !_isPlayingAction && !_outcomeShown && _session.WaitingHero != null;
        public int CurrentWaitingHeroIndex => _session?.WaitingHero != null ? _session.WaitingHero.Index : -1;
        public BattleSession ActiveSession => _session;
        public bool IsOutcomeShown => _outcomeShown;
        public bool IsPlayingAction => _isPlayingAction;
        public bool IsDoubleSpeed => _doubleSpeed;

        public void SetDoubleSpeed(bool enabled)
        {
            _doubleSpeed = enabled;
            _hud?.SetDoubleSpeedVisual(_doubleSpeed);
        }

        public bool SubmitPlaytestBattleAction(ActionKind kind, int skillOrItemId, int targetIndex, out string message)
        {
            message = "";
            if (_session == null) { message = "当前不在战斗中"; return false; }
            if (_outcomeShown) { message = "战斗已结算，请先确认结束"; return false; }
            if (_isPlayingAction || _session.WaitingHero == null) { message = "正在播放战斗动画，等待回合"; return false; }

            var hero = _session.WaitingHero;
            if (kind == ActionKind.Run)
            {
                if (!_session.CanRun) { message = "本场战斗无法逃跑"; return false; }
                SubmitAndPlayHeroAction(new BattleAction { ActorIndex = hero.Index, Kind = ActionKind.Run, TargetIndex = hero.Index });
                message = $"{hero.Name} 尝试撤离战斗";
                return true;
            }

            if (kind == ActionKind.Attack)
            {
                int enemyIdx = (targetIndex >= 0 && targetIndex < _session.Enemies.Count && _session.Enemies[targetIndex].IsActive)
                    ? targetIndex
                    : FirstActiveEnemyIndex();
                if (enemyIdx < 0) { message = "无有效敌方目标"; return false; }
                _selectedEnemyIdx = enemyIdx;
                SubmitAndPlayHeroAction(new BattleAction { ActorIndex = hero.Index, Kind = ActionKind.Attack, TargetIndex = enemyIdx });
                message = $"{hero.Name} 攻击 {_session.Enemies[enemyIdx].Name}";
                return true;
            }

            if (kind == ActionKind.Skill)
            {
                var sk = _db?.GetItem(skillOrItemId);
                if (sk == null) { message = $"无效技能 #{skillOrItemId}"; return false; }
                if (hero.Mp < sk.MpCost) { message = $"{hero.Name} MP 不足（需要 {sk.MpCost}）"; return false; }
                string scope = sk.ResolveTargetScope();
                int resolvedTarget = ResolvePlaytestTarget(scope, hero.Index, targetIndex);
                if (resolvedTarget < 0) { message = "无有效技能目标"; return false; }
                SubmitAndPlayHeroAction(new BattleAction { ActorIndex = hero.Index, Kind = ActionKind.Skill, SkillOrItemId = skillOrItemId, TargetIndex = resolvedTarget });
                message = $"{hero.Name} 施放【{sk.Name}】";
                return true;
            }

            if (kind == ActionKind.Item)
            {
                var item = _db?.GetItem(skillOrItemId);
                if (item == null || !item.IsBattleConsumable) { message = $"无效战斗道具 #{skillOrItemId}"; return false; }
                if (_state == null || _state.GetItemCount(skillOrItemId) <= 0) { message = $"道具【{item.Name}】数量不足"; return false; }
                string scope = item.ResolveTargetScope();
                int resolvedTarget = ResolvePlaytestTarget(scope, hero.Index, targetIndex);
                if (resolvedTarget < 0) { message = "无有效道具目标"; return false; }
                SubmitAndPlayHeroAction(new BattleAction { ActorIndex = hero.Index, Kind = ActionKind.Item, SkillOrItemId = skillOrItemId, TargetIndex = resolvedTarget });
                message = $"{hero.Name} 使用【{item.Name}】";
                return true;
            }

            message = $"不支持的战斗动作: {kind}";
            return false;
        }

        public bool DismissOutcomeForPlaytest()
        {
            if (_session == null || !_outcomeShown) return false;
            FinishBattleAndClose();
            return true;
        }

        private int ResolvePlaytestTarget(string scope, int heroIndex, int requestedIndex)
        {
            if (scope == "Self" || scope == "AllAllies") return heroIndex;
            if (scope == "DeadAlly")
            {
                if (requestedIndex >= 0 && requestedIndex < _session.Heroes.Count && !_session.Heroes[requestedIndex].IsAlive)
                    return requestedIndex;
                for (int i = 0; i < _session.Heroes.Count; i++)
                    if (!_session.Heroes[i].IsAlive) return i;
                return -1;
            }
            if (scope == "SingleAlly")
            {
                if (requestedIndex >= 0 && requestedIndex < _session.Heroes.Count && _session.Heroes[requestedIndex].IsAlive)
                    return requestedIndex;
                int lowest = heroIndex;
                float lowestRatio = 2f;
                for (int i = 0; i < _session.Heroes.Count; i++)
                {
                    var h = _session.Heroes[i];
                    if (!h.IsAlive || h.MaxHp <= 0) continue;
                    float r = (float)h.Hp / h.MaxHp;
                    if (r < lowestRatio) { lowestRatio = r; lowest = i; }
                }
                return lowest;
            }
            if (requestedIndex >= 0 && requestedIndex < _session.Enemies.Count && _session.Enemies[requestedIndex].IsActive)
                return requestedIndex;
            return FirstActiveEnemyIndex();
        }

        private ContentDatabase _db;
        private GameState _state;
        private BattleSession _session;
        private Action<BattleOutcome> _onCompleted;

        private HD2DBattleStage _stage;
        private HD2DBattleVfxSystem _vfx;
        private HD2DBattleHud _hud;

        private int _selectedEnemyIdx;
        private bool _isPlayingAction;
        private bool _outcomeShown;
        private bool _doubleSpeed;
        private float _navRepeatTimer;
        private int _lastHeldVertDir;
        private int _lastHeldHorizDir;
        private Vector2 _lastMousePos;
        private Font _uiFont;

        private readonly BattleCursorMemory _cursorMemory = new BattleCursorMemory();
        private readonly Dictionary<int, int> _preBattleHeroExp = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _preBattleHeroLevel = new Dictionary<int, int>();

        public HD2DBattleHud Hud => _hud;
        public BattleCursorMemory CursorMemory => _cursorMemory;

        public void Configure(Font uiFont)
        {
            _uiFont = uiFont;
            EnsureSubsystems();
        }

        public void StartBattle(
            ContentDatabase db,
            GameState state,
            int[] enemyIds,
            bool canRun,
            bool loseIsGameOver,
            Action<BattleOutcome> onCompleted,
            int biomeMappicId = 2,
            HD2DCameraRig exploreCamRig = null)
        {
            EnsureSubsystems();
            StopAllCoroutines();
            ResetBossCinemaState();

            _db = db;
            _state = state;
            _onCompleted = onCompleted;
            _cursorMemory.Clear();
            _preBattleHeroExp.Clear();
            _preBattleHeroLevel.Clear();
            if (state?.Party != null)
            {
                for (int i = 0; i < state.Party.Count; i++)
                {
                    var pm = state.Party[i];
                    _preBattleHeroExp[pm.ActorId] = pm.Exp;
                    _preBattleHeroLevel[pm.ActorId] = pm.Level;
                }
            }

            _session = new BattleSession(db, state, enemyIds, canRun, loseIsGameOver, new SeededRandomSource(Environment.TickCount));
            _selectedEnemyIdx = FirstActiveEnemyIndex();
            _isPlayingAction = false;
            _outcomeShown = false;

            _stage.OpenStage(db, _session, biomeMappicId, exploreCamRig);
            _hud.BindCursorMemory(_cursorMemory);
            _hud.BindBattle(db, state, _session, _stage, _doubleSpeed);
            _hud.PlayEncounterReveal(0.38f);

            HD2DAudioManager.Instance?.PlayBattleEncounter();
            int resolvedArenaId = _stage.ResolvedArenaId > 0 ? _stage.ResolvedArenaId : biomeMappicId;
            HD2DAudioManager.Instance?.PlayBattleBgm(!canRun, resolvedArenaId);

            // Authentic 2006 CTB: optionally play Issue #51 Boss Intro Showcase, then advance until hero turn!
            StartCoroutine(HD2DBossCinemaCatalog.HasAnyCinemaBoss(_session)
                ? StartBattleWithOptionalBossIntroRoutine() : CtbAdvanceLoopRoutine());
        }

        private void EnsureSubsystems()
        {
            if (_stage == null)
            {
                _stage = GetComponent<HD2DBattleStage>();
                if (_stage == null) _stage = gameObject.AddComponent<HD2DBattleStage>();
            }
            if (_vfx == null)
            {
                _vfx = GetComponent<HD2DBattleVfxSystem>();
                if (_vfx == null) _vfx = gameObject.AddComponent<HD2DBattleVfxSystem>();
            }
            if (_hud == null)
            {
                _hud = GetComponent<HD2DBattleHud>();
                if (_hud == null) _hud = gameObject.AddComponent<HD2DBattleHud>();
                _hud.Initialize(_uiFont);
                _hud.BindCursorMemory(_cursorMemory);
                _hud.OnAttackClicked += HandleAttackClicked;
                _hud.OnSkillClicked += HandleSkillClicked;
                _hud.OnItemClicked += HandleItemClicked;
                _hud.OnRunClicked += HandleRunClicked;
                _hud.OnEnemyTargetSelected += SelectEnemyTarget;
                _hud.OnToggleDoubleSpeed += ToggleDoubleSpeed;
                _hud.OnContinueAfterOutcome += FinishBattleAndClose;
                _hud.OnUiCursorMoved += () => HD2DAudioManager.Instance?.PlayUiCursor();
                _hud.OnUiCancelFeedback += () => HD2DAudioManager.Instance?.PlayUiCancel();
            }
        }

        private void DetectActiveInputDevice(Keyboard kb, Mouse mouse, Gamepad pad, Touchscreen touch)
        {
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
            {
                _hud?.NotifyInputMode(BattleInputMode.Touch);
                return;
            }

            if (pad != null)
            {
                bool padActive = pad.buttonSouth.wasPressedThisFrame
                    || pad.buttonEast.wasPressedThisFrame
                    || pad.buttonWest.wasPressedThisFrame
                    || pad.buttonNorth.wasPressedThisFrame
                    || pad.leftShoulder.wasPressedThisFrame
                    || pad.rightShoulder.wasPressedThisFrame
                    || pad.startButton.wasPressedThisFrame
                    || pad.dpad.ReadValue().sqrMagnitude > 0.25f
                    || pad.leftStick.ReadValue().sqrMagnitude > 0.30f;
                if (padActive)
                {
                    _hud?.NotifyInputMode(BattleInputMode.Gamepad);
                    return;
                }
            }

            bool kbActive = kb != null && kb.anyKey.wasPressedThisFrame;
            bool mouseActive = false;
            if (mouse != null)
            {
                Vector2 mPos = mouse.position.ReadValue();
                mouseActive = mouse.leftButton.wasPressedThisFrame
                    || mouse.rightButton.wasPressedThisFrame
                    || (_lastMousePos != Vector2.zero && (mPos - _lastMousePos).sqrMagnitude > 36f);
                _lastMousePos = mPos;
            }
            if (kbActive || mouseActive)
            {
                _hud?.NotifyInputMode(BattleInputMode.KeyboardMouse);
            }
        }

        private void Update()
        {
            if (_session == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            var touch = Touchscreen.current;
            DetectActiveInputDevice(kb, mouse, pad, touch);

            if (_navRepeatTimer > 0f) _navRepeatTimer -= Time.unscaledDeltaTime;

            if (_outcomeShown)
            {
                bool confirmOutcome = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
                if (confirmOutcome)
                {
                    if (_hud != null && _hud.IsVictoryAnimating)
                    {
                        _hud.FastForwardVictoryAnimation();
                    }
                    else
                    {
                        FinishBattleAndClose();
                    }
                }
                return;
            }

            if (_bossIntroPlaying)
            {
                bool skipPressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                    || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                    || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                    || (touch != null && touch.primaryTouch.press.wasPressedThisFrame);
                if (skipPressed) RequestSkipBossIntro();
                return;
            }

            if ((kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame))
                ToggleDoubleSpeed();

            if (_isPlayingAction || _session.WaitingHero == null) return;

            // 1. Hierarchical Cancel at EVERY depth (Ally Picker -> Skill/Item Drawer -> Main Command Deck)
            bool cancelPressed = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                || (mouse != null && mouse.rightButton.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (cancelPressed)
            {
                if (_hud.IsSubMenuOpen)
                {
                    HD2DAudioManager.Instance?.PlayUiCancel();
                    _hud.CancelCurrentLayer(returnToParentDrawer: true);
                    return;
                }
            }

            // 2. Full-hierarchy Directional Navigation (Main Deck + Skill/Item Drawer + Ally Target Picker)
            int vertDir = ReadVerticalDirection(kb, pad, out bool vertEdge);
            if (vertDir != 0)
            {
                if (vertEdge || vertDir != _lastHeldVertDir)
                {
                    _hud.MoveCursorVertical(vertDir);
                    _lastHeldVertDir = vertDir;
                    _navRepeatTimer = 0.28f;
                }
                else if (_navRepeatTimer <= 0f)
                {
                    _hud.MoveCursorVertical(vertDir);
                    _navRepeatTimer = 0.10f;
                }
            }
            else
            {
                _lastHeldVertDir = 0;
            }

            int horizDir = ReadHorizontalDirection(kb, pad, out bool horizEdge);
            if (horizDir != 0)
            {
                if (horizEdge || horizDir != _lastHeldHorizDir)
                {
                    if (!_hud.MoveCursorHorizontal(horizDir))
                        CycleEnemyTarget(horizDir);
                    _lastHeldHorizDir = horizDir;
                    _navRepeatTimer = 0.24f;
                }
                else if (_navRepeatTimer <= 0f)
                {
                    if (!_hud.MoveCursorHorizontal(horizDir))
                        CycleEnemyTarget(horizDir);
                    _navRepeatTimer = 0.12f;
                }
            }
            else
            {
                _lastHeldHorizDir = 0;
            }

            // 3. Universal Confirm across ALL depths (Main Command / Skill Drawer / Item Drawer / Ally Target Picker)
            bool confirmPressed = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (confirmPressed)
            {
                _hud.ConfirmFocusedSelection();
                return;
            }

            // 4. Direct Main-Command Hotkeys (only when at root command deck)
            if (_hud.IsSubMenuOpen) return;

            if (pad != null)
            {
                if (pad.buttonWest.wasPressedThisFrame) { HD2DAudioManager.Instance?.PlayUiCursor(); _hud.OpenSkillDrawer(); return; }
                if (pad.buttonNorth.wasPressedThisFrame) { HD2DAudioManager.Instance?.PlayUiCursor(); _hud.OpenItemDrawer(); return; }
                if (pad.leftShoulder.wasPressedThisFrame)
                {
                    if (_session.CanRun) HandleRunClicked();
                    else { HD2DAudioManager.Instance?.PlayUiCancel(); _hud.ShowActionCallout("本场战斗无法逃跑", 1.2f); }
                    return;
                }
            }

            if (kb == null) return;

            if (kb.digit1Key.wasPressedThisFrame)
            {
                _hud.SelectMainCommandCursor(0);
                HandleAttackClicked();
            }
            else if (kb.digit2Key.wasPressedThisFrame)
            {
                HD2DAudioManager.Instance?.PlayUiCursor();
                _hud.OpenSkillDrawer();
            }
            else if (kb.digit3Key.wasPressedThisFrame)
            {
                HD2DAudioManager.Instance?.PlayUiCursor();
                _hud.OpenItemDrawer();
            }
            else if (kb.digit4Key.wasPressedThisFrame)
            {
                _hud.SelectMainCommandCursor(3);
                if (_session.CanRun) HandleRunClicked();
                else { HD2DAudioManager.Instance?.PlayUiCancel(); _hud.ShowActionCallout("本场战斗无法逃跑", 1.2f); }
            }
        }

        private static int ReadVerticalDirection(Keyboard kb, Gamepad pad, out bool isEdge)
        {
            isEdge = false;
            if (kb != null)
            {
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) { isEdge = true; return -1; }
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) { isEdge = true; return 1; }
                if (kb.upArrowKey.isPressed || kb.wKey.isPressed) return -1;
                if (kb.downArrowKey.isPressed || kb.sKey.isPressed) return 1;
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) { isEdge = true; return -1; }
                if (pad.dpad.down.wasPressedThisFrame) { isEdge = true; return 1; }
                float y = pad.dpad.y.ReadValue();
                if (Mathf.Abs(y) < 0.25f) y = pad.leftStick.y.ReadValue();
                if (y > 0.50f) return -1;
                if (y < -0.50f) return 1;
            }
            return 0;
        }

        private static int ReadHorizontalDirection(Keyboard kb, Gamepad pad, out bool isEdge)
        {
            isEdge = false;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) { isEdge = true; return -1; }
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) { isEdge = true; return 1; }
                if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) return -1;
                if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) return 1;
            }
            if (pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame) { isEdge = true; return -1; }
                if (pad.dpad.right.wasPressedThisFrame) { isEdge = true; return 1; }
                float x = pad.dpad.x.ReadValue();
                if (Mathf.Abs(x) < 0.25f) x = pad.leftStick.x.ReadValue();
                if (x < -0.50f) return -1;
                if (x > 0.50f) return 1;
            }
            return 0;
        }

        private void ToggleDoubleSpeed()
        {
            _doubleSpeed = !_doubleSpeed;
            _hud?.SetDoubleSpeedVisual(_doubleSpeed);
        }

        private void SelectEnemyTarget(int idx)
        {
            if (_session == null || _isPlayingAction || _outcomeShown || _hud.IsPickingAlly) return;
            if (idx < 0 || idx >= _session.Enemies.Count || !_session.Enemies[idx].IsActive) return;
            if (_selectedEnemyIdx != idx) HD2DAudioManager.Instance?.PlayUiCursor();
            _selectedEnemyIdx = idx;
            if (_session.WaitingHero != null)
                _cursorMemory.RecordEnemyTarget(_session.WaitingHero.ActorId, idx);
            _stage.SetTargetHighlight(_selectedEnemyIdx);
            _hud.SetSelectedEnemy(_selectedEnemyIdx);
        }

        private void CycleEnemyTarget(int dir)
        {
            if (_session == null || _session.Enemies.Count == 0) return;
            int n = _session.Enemies.Count;
            for (int step = 1; step <= n; step++)
            {
                int cand = (_selectedEnemyIdx + dir * step + n * 4) % n;
                if (_session.Enemies[cand].IsActive)
                {
                    SelectEnemyTarget(cand);
                    return;
                }
            }
        }

        private IEnumerator CtbAdvanceLoopRoutine()
        {
            _isPlayingAction = true;
            _stage.SetTargetHighlight(-1);
            _stage.SetActiveHeroHighlight(-1);
            _hud.HideCommandDeckForPlayback();

            var enemyEntries = _session.AdvanceUntilHeroTurnOrEnd();
            if (enemyEntries.Count > 0)
            {
                float spd = _doubleSpeed ? 1.85f : 1.0f;
                yield return StartCoroutine(PlayEntrySliceRoutine(enemyEntries, spd));
            }

            _stage.ResetCameraToWide();
            _hud.SyncAllStatsFromSession();
            _hud.RefreshTurnOrder();
            _isPlayingAction = false;

            if (_session.Outcome != BattleOutcome.Ongoing)
            {
                ShowOutcomeModal();
                yield break;
            }

            PromptWaitingHero();
        }

        private void PromptWaitingHero()
        {
            if (_session == null || _session.WaitingHero == null) return;

            var activeHero = _session.WaitingHero;
            var activeMask = new bool[_session.Enemies.Count];
            for (int i = 0; i < _session.Enemies.Count; i++) activeMask[i] = _session.Enemies[i].IsActive;
            int resolvedEnemy = _cursorMemory.ResolveEnemyTarget(activeHero.ActorId, activeMask, _selectedEnemyIdx);
            _selectedEnemyIdx = resolvedEnemy >= 0 ? resolvedEnemy : FirstActiveEnemyIndex();

            _stage.ResetCameraToWide();
            _stage.SetActiveHeroHighlight(activeHero.Index);
            _stage.SetTargetHighlight(_selectedEnemyIdx);
            if (HD2DBossCinemaCatalog.HasAnyCinemaBoss(_session)) RefreshBossTelegraphAndVitalHeader();
            _hud.ShowCommandDeckForHero(activeHero.Index, _selectedEnemyIdx, _session.CanRun);
        }

        private void HandleAttackClicked()
        {
            var hero = _session?.WaitingHero;
            if (hero == null || _isPlayingAction || _outcomeShown) return;
            _cursorMemory.RecordMainCommand(hero.ActorId, 0);
            _cursorMemory.RecordEnemyTarget(hero.ActorId, _selectedEnemyIdx);
            SubmitAndPlayHeroAction(new BattleAction
            {
                ActorIndex = hero.Index,
                Kind = ActionKind.Attack,
                TargetIndex = _selectedEnemyIdx,
            });
        }

        private void HandleSkillClicked(int skillId)
        {
            var hero = _session?.WaitingHero;
            if (hero == null || _isPlayingAction || _outcomeShown) return;
            var sk = _db.GetItem(skillId);
            if (sk == null) return;

            string scope = sk.ResolveTargetScope();
            if (scope == "DeadAlly")
            {
                bool anyDead = _session.Heroes.Any(h => !h.IsAlive);
                if (!anyDead)
                {
                    _hud.ShowActionCallout("当前没有阵亡的队友", 1.1f);
                    return;
                }
                _hud.EnterAllyTargetSelection(true, $"✦ 复活目标：{sk.Name}",
                    pickedIdx => SubmitAndPlayHeroAction(new BattleAction
                    {
                        ActorIndex = hero.Index,
                        Kind = ActionKind.Skill,
                        SkillOrItemId = skillId,
                        TargetIndex = pickedIdx,
                    }),
                    () => _stage.SetActiveHeroHighlight(hero.Index));
                return;
            }

            if (scope == "SingleAlly")
            {
                if (_session.Heroes.Count(h => h.IsAlive) <= 1)
                {
                    SubmitAndPlayHeroAction(new BattleAction
                    {
                        ActorIndex = hero.Index,
                        Kind = ActionKind.Skill,
                        SkillOrItemId = skillId,
                        TargetIndex = hero.Index,
                    });
                    return;
                }

                _hud.EnterAllyTargetSelection(false, $"✦ 施放目标：{sk.Name}",
                    pickedIdx => SubmitAndPlayHeroAction(new BattleAction
                    {
                        ActorIndex = hero.Index,
                        Kind = ActionKind.Skill,
                        SkillOrItemId = skillId,
                        TargetIndex = pickedIdx,
                    }),
                    () => _stage.SetActiveHeroHighlight(hero.Index));
                return;
            }

            int targetIdx = (scope == "Self" || scope == "AllAllies") ? hero.Index : _selectedEnemyIdx;
            SubmitAndPlayHeroAction(new BattleAction
            {
                ActorIndex = hero.Index,
                Kind = ActionKind.Skill,
                SkillOrItemId = skillId,
                TargetIndex = targetIdx,
            });
        }

        private void HandleItemClicked(int itemId)
        {
            var hero = _session?.WaitingHero;
            if (hero == null || _isPlayingAction || _outcomeShown) return;
            var item = _db.GetItem(itemId);
            if (item == null || !item.IsBattleConsumable) return;
            if (_state != null && _state.GetItemCount(itemId) <= 0)
            {
                _hud.ShowActionCallout($"{item.Name} 数量不足", 1.0f);
                return;
            }

            string scope = item.ResolveTargetScope();
            if (scope == "DeadAlly")
            {
                bool anyDead = _session.Heroes.Any(h => !h.IsAlive);
                if (!anyDead)
                {
                    _hud.ShowActionCallout("当前没有阵亡的队友", 1.1f);
                    return;
                }
                _hud.EnterAllyTargetSelection(true, $"◆ 复活目标：{item.Name}",
                    pickedIdx => SubmitAndPlayHeroAction(new BattleAction
                    {
                        ActorIndex = hero.Index,
                        Kind = ActionKind.Item,
                        SkillOrItemId = itemId,
                        TargetIndex = pickedIdx,
                    }),
                    () => _stage.SetActiveHeroHighlight(hero.Index));
                return;
            }

            if (scope == "AllAllies")
            {
                SubmitAndPlayHeroAction(new BattleAction
                {
                    ActorIndex = hero.Index,
                    Kind = ActionKind.Item,
                    SkillOrItemId = itemId,
                    TargetIndex = hero.Index,
                });
                return;
            }

            if (_session.Heroes.Count(h => h.IsAlive) <= 1)
            {
                SubmitAndPlayHeroAction(new BattleAction
                {
                    ActorIndex = hero.Index,
                    Kind = ActionKind.Item,
                    SkillOrItemId = itemId,
                    TargetIndex = hero.Index,
                });
                return;
            }

            _hud.EnterAllyTargetSelection(false, $"◆ 使用目标：{item.Name}",
                pickedIdx => SubmitAndPlayHeroAction(new BattleAction
                {
                    ActorIndex = hero.Index,
                    Kind = ActionKind.Item,
                    SkillOrItemId = itemId,
                    TargetIndex = pickedIdx,
                }),
                () => _stage.SetActiveHeroHighlight(hero.Index));
        }

        private void HandleRunClicked()
        {
            if (_session == null || !_session.CanRun) return;
            var hero = _session.WaitingHero;
            if (hero == null || _isPlayingAction || _outcomeShown) return;
            SubmitAndPlayHeroAction(new BattleAction
            {
                ActorIndex = hero.Index,
                Kind = ActionKind.Run,
                TargetIndex = hero.Index,
            });
        }

        private void SubmitAndPlayHeroAction(BattleAction action)
        {
            if (_isPlayingAction || _outcomeShown || _session == null) return;
            var hero = _session.WaitingHero;
            if (hero != null && action != null && !_session.CanExecuteHeroAction(hero, action, out string rejectReason))
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                _hud?.ShowActionCallout(string.IsNullOrEmpty(rejectReason) ? "当前无法执行该操作" : rejectReason, 1.5f);
                return;
            }
            HD2DAudioManager.Instance?.PlayUiConfirm();
            StartCoroutine(ExecuteHeroAndContinueCtbRoutine(action));
        }

        private IEnumerator ExecuteHeroAndContinueCtbRoutine(BattleAction action)
        {
            _isPlayingAction = true;
            _stage.SetTargetHighlight(-1);
            _stage.SetActiveHeroHighlight(-1);
            _hud.HideCommandDeckForPlayback(action.ActorIndex);

            var heroEntries = _session.SubmitHeroAction(action);
            float spd = _doubleSpeed ? 1.85f : 1.0f;
            if (heroEntries.Count > 0)
            {
                yield return StartCoroutine(PlayEntrySliceRoutine(heroEntries, spd));
            }

            _stage.ResetCameraToWide();
            _hud.SyncAllStatsFromSession();
            _hud.RefreshTurnOrder();

            if (_session.Outcome != BattleOutcome.Ongoing)
            {
                _isPlayingAction = false;
                ShowOutcomeModal();
                yield break;
            }

            // Immediately continue CTB loop for the next fastest active combatant!
            yield return StartCoroutine(CtbAdvanceLoopRoutine());
        }

        private IEnumerator PlayEntrySliceRoutine(List<BattleLogEntry> entries, float spd)
        {
            int cursor = 0;
            while (cursor < entries.Count)
            {
                int groupId = entries[cursor].ActionGroupId;
                var group = new List<BattleLogEntry> { entries[cursor] };
                cursor++;
                while (cursor < entries.Count && groupId > 0 && entries[cursor].ActionGroupId == groupId)
                {
                    group.Add(entries[cursor]);
                    cursor++;
                }

                var primary = group[0];
                var actorView = GetActorView(primary.ActorIsPlayer, primary.ActorIndex);

                // Non-destructive MP update on cast (hp = -1 preserves displayed HP until hit beat!)
                if (primary.ActorIsPlayer)
                {
                    _hud.UpdateCombatantHpMp(true, primary.ActorIndex, -1, primary.ActorMpAfter);
                }

                // Only show floating top ActionCallout for items/escape; named skills & ultimates use the ONE unified centered banner bar!
                if (primary.IsItem || primary.SkillId == -2)
                {
                    string bannerPrefix = primary.IsItem ? "◆ " : "✦ ";
                    _hud.ShowActionCallout($"{bannerPrefix}{primary.ActorName} · {primary.ActionName}", 0.90f / spd);
                }

                if (actorView != null && primary.SkillId == -2)
                {
                    string txt = primary.IsEnemyEscape ? "逃走了!" : (primary.Missed ? "撤退失败" : "撤离成功!");
                    _hud.SpawnDamagePopup(actorView.TopWorldPos, txt, new Color(1f, 0.88f, 0.45f), false);
                    if (primary.IsEnemyEscape)
                    {
                        actorView.SetAlive(false);
                    }
                    yield return new WaitForSeconds(0.55f / spd);
                }
                else if (actorView != null)
                {
                    bool cinema = HD2DBossCinemaCatalog.HasAnyCinemaBoss(_session);
                    if (cinema && !primary.ActorIsPlayer)
                    {
                        ClearEnemyTelegraphBeforeAction(primary.ActorIndex);
                    }
                    yield return StartCoroutine(PlayActionGroupTimelineRoutine(group, actorView, spd));
                    if (cinema) yield return StartCoroutine(CheckAndPlayBossPhaseShiftRoutine(group, spd));
                }

                // Clean inter-turn breathing beat so next combatant never collides with previous impact
                yield return new WaitForSeconds(0.18f / spd);
            }
        }

        private IEnumerator PlayActionGroupTimelineRoutine(
            List<BattleLogEntry> group,
            HD2DBattleActorView actorView,
            float speedScale)
        {
            var primary = group[0];
            var primaryTargetView = GetActorView(primary.TargetIsPlayer, primary.TargetIndex) ?? actorView;
            bool anyCrit = group.Any(e => e.IsCrit);
            bool allSameFaction = group.All(e => e.TargetIsPlayer == e.ActorIsPlayer);

            var combatant = primary.ActorIsPlayer
                ? (primary.ActorIndex >= 0 && primary.ActorIndex < _session.Heroes.Count ? _session.Heroes[primary.ActorIndex] : null)
                : (primary.ActorIndex >= 0 && primary.ActorIndex < _session.Enemies.Count ? _session.Enemies[primary.ActorIndex] : null);
            var actorDef = combatant != null ? _db.GetActor(combatant.ActorId) : null;

            bool treatAsHealPresentation = primary.IsHeal || primary.IsRevive || primary.IsItem;
            var pres = _db.ResolveSkillPresentation(
                primary.IsItem ? 0 : primary.SkillId,
                primary.ActorIsPlayer,
                anyCrit,
                treatAsHealPresentation,
                actorDef != null ? actorDef.BasicAttackPresentationId : 0);

            // Smart bespoke VFX routing for hero weapon attacks & consumables
            string resolvedVfxKey = pres.VfxKey;
            bool isHeroRangedBasic = false;
            bool isHeroArrowBasic = false;
            if (primary.IsItem)
            {
                var usedItem = primary.SkillId > 0 ? _db.GetItem(primary.SkillId) : null;
                if (primary.IsRevive)
                {
                    resolvedVfxKey = "revive_sacred_fruit";
                }
                else if (usedItem != null && usedItem.MpRestore > 0 && usedItem.HpRestore <= 0)
                {
                    resolvedVfxKey = "mp_restore";
                }
                else if (group.Count > 1 || (usedItem != null && string.Equals(usedItem.TargetScope, "AllAllies", StringComparison.OrdinalIgnoreCase)))
                {
                    resolvedVfxKey = "heal_all";
                }
                else
                {
                    resolvedVfxKey = "heal";
                }
            }
            else if (primary.ActorIsPlayer && primary.SkillId == 0 && actorDef != null)
            {
                // Distinct signature weapon attack per protagonist (applies on BOTH normal hits and crits!):
                // 1=Kai(melee slash), 2=Lisa(ranged staff_bolt), 3=Rayman(melee heavy_cleave), 4=Aya(ranged elf_arrow), 5=Ada(melee slash)
                if (actorDef.SpriteId == 2)
                {
                    resolvedVfxKey = "staff_bolt";
                    isHeroRangedBasic = true;
                }
                else if (actorDef.SpriteId == 3)
                {
                    if (!anyCrit) resolvedVfxKey = "heavy_cleave";
                }
                else if (actorDef.SpriteId == 4)
                {
                    resolvedVfxKey = "elf_arrow";
                    isHeroRangedBasic = true;
                    isHeroArrowBasic = true;
                }
            }

            // 1. Camera Cue & Octopath-style Dynamic Stage Spotlight Dimming
            bool isUltimate = string.Equals(pres.CameraCue, "Ultimate", StringComparison.OrdinalIgnoreCase);
            bool isRevive = primary.IsRevive;
            bool isSupport = treatAsHealPresentation || primary.IsBuff;
            bool isAoe = group.Count > 1;
            bool isMagicOrSkill = primary.SkillId > 0 && !primary.IsItem;
            var cast = ElementalCast.Resolve(primary.SkillId, primary.ActorIsPlayer && isMagicOrSkill &&
                HD2DBattleVfxSystem.ActiveVfxPackId == HD2DBattleVfxSystem.PackBlender);
            bool wandPose = cast.Enabled && actorDef != null && actorDef.SpriteId == 2;
            var chargePose = wandPose ? cast.ChargePose : HeroBattlePose.CastChant;
            var releasePose = wandPose ? cast.ReleasePose : HeroBattlePose.CastRelease;
            bool isCinematicUltimate = isUltimate || isRevive;
            float actionDim = isUltimate ? 0.68f : (isRevive ? 0.56f : (isMagicOrSkill ? 0.36f : (anyCrit ? 0.24f : 0f)));
            if (resolvedVfxKey == "thunder") actionDim = Mathf.Max(actionDim, .57f);
            bool firstWitch = !primary.ActorIsPlayer && !primary.IsItem && actorDef != null
                && actorDef.Id == 16 && HD2DBossCinemaCatalog.IsCinemaBoss(_session.Enemies[primary.ActorIndex]);
            bool thorn = firstWitch && primary.SkillId == 0 && !allSameFaction;
            bool firstHellfire = firstWitch && (primary.SkillId == 163 || primary.SkillId == 164);
            bool forestMend = firstWitch && primary.SkillId == 165;
            Color accentCol = firstHellfire ? new Color(0.57f, 0.21f, 1f) :
                thorn ? new Color(0.62f, 0.30f, 1f) :
                HD2DBattleVfxSystem.GetAccentColorForKey(resolvedVfxKey);

            Vector3 groupCentroid = Vector3.zero;
            int validTargetCount = 0;
            for (int k = 0; k < group.Count; k++)
            {
                var tv = GetActorView(group[k].TargetIsPlayer, group[k].TargetIndex);
                if (tv != null)
                {
                    groupCentroid += tv.HomePosition;
                    validTargetCount++;
                }
            }
            groupCentroid = validTargetCount > 0 ? (groupCentroid / validTargetCount) : primaryTargetView.HomePosition;

            // Resolve ActionStyle BEFORE camera & charge choreography so melee dash skills never spawn a stray cast circle!
            string style = pres.ActionStyle ?? "StepCast";
            if (allSameFaction && (string.Equals(style, "MeleeLunge", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(style, "JumpSlam", StringComparison.OrdinalIgnoreCase)))
            {
                style = "SelfAura";
            }

            bool isMeleeStrike = string.Equals(style, "MeleeLunge", StringComparison.OrdinalIgnoreCase)
                || string.Equals(style, "JumpSlam", StringComparison.OrdinalIgnoreCase);

            // Issue #49/#50: Route ranged basic attacks (Lisa staff / Aya bow / ranged monsters) cleanly to StepCast —
            // NEVER let a mage or archer dash/jump across the arena into melee range!
            bool useEnemyArchetype = !primary.ActorIsPlayer && !allSameFaction && isMeleeStrike && !primary.IsItem;
            bool isEnemyRangedBasic = thorn || (useEnemyArchetype && actorView.AttackArchetype == EnemyAttackArchetype.CasterRanged);
            bool isEnemyHeavySlam = useEnemyArchetype && actorView.AttackArchetype == EnemyAttackArchetype.HeavySlam;
            if (isEnemyRangedBasic || isHeroRangedBasic)
            {
                isMeleeStrike = false;
                style = "StepCast";
            }

            // 1. Camera Cue & Octopath-style Dynamic Stage Spotlight Dimming
            if (actionDim > 0.01f)
            {
                _stage.SetArenaDimming(actionDim);
            }

            string unifiedCasterLabel = actorDef != null && !string.IsNullOrEmpty(actorDef.Name) ? actorDef.Name : (primary.ActorIsPlayer ? "勇者" : "强敌");
            var castSkillItem = (primary.SkillId > 0 && !primary.IsItem) ? _db.GetItem(primary.SkillId) : null;
            string unifiedSkillLabel = castSkillItem != null && !string.IsNullOrEmpty(castSkillItem.Name) ? castSkillItem.Name : pres.Label;

            if (isCinematicUltimate)
            {
                _stage.FocusCameraOnUltimate(actorView.HomePosition);
                _hud.ShowUltimateCutIn(unifiedCasterLabel, unifiedSkillLabel, accentCol, 1.30f / speedScale, isUltimate: true);
            }
            else if (isMagicOrSkill && !isMeleeStrike)
            {
                if (primary.SkillId > 0 && !primary.IsItem && !string.IsNullOrEmpty(unifiedSkillLabel))
                    _hud.ShowUltimateCutIn(unifiedCasterLabel, unifiedSkillLabel, accentCol, 0.92f / speedScale, isUltimate: false);
                if (isSupport)
                    _stage.FocusCameraOnSupport(groupCentroid, isRevive: false);
                else
                    _stage.FocusCameraOnSkillImpact(groupCentroid, isAoe, isUltimate: false);
            }
            else if (primary.SkillId > 0 && !primary.IsItem && !string.IsNullOrEmpty(unifiedSkillLabel))
            {
                _hud.ShowUltimateCutIn(unifiedCasterLabel, unifiedSkillLabel, accentCol, 0.92f / speedScale, isUltimate: false);
                if (string.Equals(pres.CameraCue, "CritBreath", StringComparison.OrdinalIgnoreCase) || anyCrit)
                    _stage.FocusCameraOnAction(actorView.HomePosition, primaryTargetView.HomePosition, true);
                else if (string.Equals(pres.CameraCue, "SubtleBreath", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(pres.ActionStyle, "MeleeLunge", StringComparison.OrdinalIgnoreCase)
                         || string.Equals(pres.ActionStyle, "JumpSlam", StringComparison.OrdinalIgnoreCase))
                    _stage.FocusCameraOnAction(actorView.HomePosition, primaryTargetView.HomePosition, false);
                else
                    _stage.ResetCameraToWide();
            }
            else if (string.Equals(pres.CameraCue, "CritBreath", StringComparison.OrdinalIgnoreCase) || anyCrit)
                _stage.FocusCameraOnAction(actorView.HomePosition, primaryTargetView.HomePosition, true);
            else if (string.Equals(pres.CameraCue, "SubtleBreath", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(pres.ActionStyle, "MeleeLunge", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(pres.ActionStyle, "JumpSlam", StringComparison.OrdinalIgnoreCase))
                _stage.FocusCameraOnAction(actorView.HomePosition, primaryTargetView.HomePosition, false);
            else
                _stage.ResetCameraToWide();

            // 2. Beat 1 — Movement / Wind-Up FIRST (so StepCast caster reaches castPos BEFORE magic circle unfolds!)
            // Issue #49: Smoothly fade out the acting enemy/boss HP bar before its attack/cast motion begins,
            // then fade it back in once it settles cleanly back at HomePosition!
            if (!primary.ActorIsPlayer)
            {
                actorView.SetPerformingAction(true);
                yield return new WaitForSeconds(0.07f / speedScale);
            }

            if (useEnemyArchetype)
            {
                yield return StartCoroutine(actorView.PlayArchetypeAttackWindup(primaryTargetView.HomePosition, speedScale, accentCol, _vfx));
            }
            else if (string.Equals(style, "MeleeLunge", StringComparison.OrdinalIgnoreCase))
            {
                _vfx.SpawnFloorDustPuff(actorView.FootWorldPos, 0.90f, primary.ActorIsPlayer);
                yield return StartCoroutine(actorView.DashToStrikePos(primaryTargetView.HomePosition, false, speedScale, accentCol));
            }
            else if (string.Equals(style, "JumpSlam", StringComparison.OrdinalIgnoreCase))
            {
                _vfx.SpawnFloorDustPuff(actorView.FootWorldPos, 1.20f, primary.ActorIsPlayer);
                yield return StartCoroutine(actorView.DashToStrikePos(primaryTargetView.HomePosition, true, speedScale, accentCol));
            }
            else if (string.Equals(style, "StepCast", StringComparison.OrdinalIgnoreCase))
            {
                yield return StartCoroutine(actorView.StepForwardCast(speedScale, accentCol, isCinematicUltimate, chargePose));
                if (isHeroRangedBasic)
                {
                    actorView.SetBattlePose(HeroBattlePose.AttackWindup);
                }
            }
            else
            {
                // SelfAura (defend / guard_all / heal / buff / item): step subtly and lock matching battle pose!
                bool isGuardAction = string.Equals(resolvedVfxKey, "defend", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(resolvedVfxKey, "guard_all", StringComparison.OrdinalIgnoreCase);
                if (primary.ActorIsPlayer)
                {
                    if (isGuardAction)
                    {
                        actorView.SetBattlePose(HeroBattlePose.Guard);
                        yield return new WaitForSeconds(0.10f / speedScale);
                    }
                    else
                    {
                        yield return StartCoroutine(actorView.StepForwardCast(speedScale, accentCol, isCinematicUltimate));
                    }
                }
                else
                {
                    if (actorView.HasBossPoseSheet) actorView.SetBattlePose(HeroBattlePose.CastChant);
                    yield return new WaitForSeconds((actorView.HasBossPoseSheet ? 0.08f : 0.05f) / speedScale);
                }
            }

            // 2.5 Beat 2 — Caster Ground Magic Circle Unfolds DIRECTLY UNDER Arrived Cast Feet & Charges Before Release!
            // Locked onto actorView's live X/Z + floor Y so circle NEVER stays behind at HomePosition!
            bool isGuardVfx = string.Equals(resolvedVfxKey, "defend", StringComparison.OrdinalIgnoreCase)
                || string.Equals(resolvedVfxKey, "guard_all", StringComparison.OrdinalIgnoreCase);
            bool showCasterSigil = !isMeleeStrike && !isHeroRangedBasic && !isGuardVfx && (isMagicOrSkill || isCinematicUltimate);
            int weather = !isSupport && HD2DBattleVfxSystem.ActiveVfxPackId == HD2DBattleVfxSystem.PackBlender
                ? HD2DBattleVfxSystem.WeatherIndex(resolvedVfxKey) : -1;
            StormChant chant = null;
            // Let the fracture travel while the witch is still winding up.
            // Neither the release sound nor the combat hit clock needs to move.
            float baseCharge = isCinematicUltimate ? 0.48f : (isAoe ? 0.42f : 0.28f);
            if (firstHellfire)
            {
                var feet = new Vector3[group.Count];
                for (int i = 0; i < group.Count; i++)
                {
                    var target = GetActorView(group[i].TargetIsPlayer, group[i].TargetIndex) ?? actorView;
                    feet[i] = target.FootWorldPos;
                }
                _vfx.PlayFirstHellfire(feet, primaryTargetView.VisualBodyHeight, speedScale,
                    pres.HitTime, _stage, showCasterSigil ? baseCharge : 0f);
            }
            if (showCasterSigil)
            {
                Vector3 castGroundPos = new Vector3(actorView.FootWorldPos.x, actorView.HomePosition.y, actorView.FootWorldPos.z);
                // Give Ultimates & AOE/high-tier magic (like Triple Thunder / Meteor) an unmistakable cast beat
                // so the hero's step-forward pose, raised weapon/staff, and unfolding floor magic circle read clearly!
                float chargeHold = baseCharge / speedScale;
                float sigilDur = chargeHold + (isCinematicUltimate ? 0.22f : 0.16f) / speedScale;
                float sigilScaleH = actorView.BillboardHeight * (isCinematicUltimate ? 1.05f : 0.94f);

                if (cast.Channels && (weather == 2 || weather == 5))
                    chant = new StormChant(weather == 5, speedScale, pres.HitTime, Time.time + chargeHold);
                if (firstHellfire)
                {
                    _vfx.ChargeWitchFire(actorView, chargeHold, _stage);
                }
                else if (forestMend)
                {
                    float h = actorView.VisualBodyHeight;
                    var hand = actorView.FootWorldPos + new Vector3(0.232f,0.937f,0.095f)*h;
                    _vfx.GatherForestBud(hand,h,chargeHold,_stage);
                }
                else if (!_vfx.TryPlayElementalCast(cast, actorView, _stage, chargeHold, sigilDur, chant))
                {
                    chant = null;
                    _vfx.PlayUltimateChargeAura(castGroundPos, resolvedVfxKey, sigilDur, sigilScaleH,
                        actorView.transform, actorView.VisualFootOffsetX, actorView.HomePosition.y);
                    _stage.PulseVfxLight(actorView.CenterWorldPos, accentCol,
                        isCinematicUltimate ? 11.5f : 7.8f, isCinematicUltimate ? 7.2f : 5.6f, sigilDur);
                    if (resolvedVfxKey == "thunder_bolt" &&
                        HD2DBattleVfxSystem.ActiveVfxPackId == HD2DBattleVfxSystem.PackBlender)
                        _vfx.StartCoroutine(_vfx.ChargeChain(actorView, chargeHold));
                }
                yield return new WaitForSeconds(chargeHold);

                if (isCinematicUltimate)
                {
                    if (isRevive)
                        _stage.FocusCameraOnSupport(primaryTargetView.HomePosition, isRevive: true);
                    else
                        _stage.FocusCameraOnSkillImpact(groupCentroid, isAoe, isUltimate: true);
                }
            }
            else if (isCinematicUltimate)
            {
                yield return new WaitForSeconds(0.24f / speedScale);
                _stage.FocusCameraOnSkillImpact(groupCentroid, isAoe, isUltimate: true);
            }

            // 3. Launch data-driven VFX across targets (with FF-style cascading wave stagger for AOE Thunder!)
            bool reverseDir = !primary.ActorIsPlayer;
            float vfxScale = pres.VfxScale > 0.05f ? pres.VfxScale : 1.0f;
            bool isThunderVfx = !string.IsNullOrEmpty(resolvedVfxKey)
                && resolvedVfxKey.IndexOf("thunder", StringComparison.OrdinalIgnoreCase) >= 0;
            bool useStaggeredWave = weather < 0 && isAoe && !isSupport && group.Count > 1 && isThunderVfx;
            float waveStagger = useStaggeredWave ? (0.085f / speedScale) : 0f;

            if (!isHeroRangedBasic && !thorn)
            {
                // Reserve room for the short synchronized accents on the multi-hit variants.
                float bedGain = weather == 5 ? .46f : weather == 2 ? .55f : 1f;
                HD2DAudioManager.Instance?.PlaySkillSfx(resolvedVfxKey, anyCrit, treatAsHealPresentation,
                    bedGain, weather == 5 ? ThunderRoll.Rumble : null);
            }

            var activeCoroutines = new List<Coroutine>();
            Coroutine attackerActionCoroutine = null;
            if (isHeroRangedBasic)
            {
                actorView.SetBattlePose(HeroBattlePose.AttackWindup);
                yield return new WaitForSeconds(0.14f / speedScale);
                actorView.SetBattlePose(HeroBattlePose.AttackStrike);
                // Fire bowstring/staff release SFX on the exact frame the projectile leaves the weapon!
                HD2DAudioManager.Instance?.PlaySkillSfx(resolvedVfxKey, anyCrit, treatAsHealPresentation);
                Color projCol = isHeroArrowBasic
                    ? new Color(0.32f, 1.0f, 0.72f, 1f)
                    : new Color(0.42f, 0.78f, 1.0f, 1f);
                yield return StartCoroutine(_vfx.PlayArchetypeProjectileRoutine(
                    actorView.CenterWorldPos + new Vector3(-0.34f, 0.08f, 0f),
                    primaryTargetView.CenterWorldPos,
                    projCol,
                    isHeroArrowBasic,
                    speedScale,
                    _stage));
            }
            else if (thorn)
            {
                attackerActionCoroutine = StartCoroutine(actorView.PlayCastReleasePulse(accentCol, false, speedScale));
                activeCoroutines.Add(attackerActionCoroutine);
                if (actorView.HasBossPoseSheet)
                {
                    // The pose queue advances on unscaled time. At fast battle
                    // speeds the wrist can still be raised after the old delay.
                    float wait=0;
                    while (!actorView.IsPointingBriar && wait<0.22f)
                    {
                        yield return null;
                        wait+=Time.unscaledDeltaTime;
                    }
                    yield return _vfx.FlyBriar(actorView.WitchBriarOrigin, primaryTargetView.CenterWorldPos, speedScale, primary.Missed, _stage);
                }
                else
                {
                    yield return new WaitForSeconds(0.09f / speedScale);
                    Vector3 fingertip = actorView.FootWorldPos + new Vector3(0.35f, 0.59f, -0.06f) * actorView.VisualBodyHeight;
                    yield return _vfx.PlayWitchThorn(fingertip, primaryTargetView.CenterWorldPos, speedScale, primary.Missed);
                }
                if (!primary.Missed)
                {
                    HD2DAudioManager.Instance?.PlaySkillSfx(resolvedVfxKey, anyCrit, false);
                }
            }
            else if (isEnemyRangedBasic)
            {
                Color projCol = actorView.IsArrowAttacker
                    ? new Color(0.76f, 1.0f, 0.45f, 1f)
                    : Color.Lerp(accentCol, new Color(0.84f, 0.42f, 1.0f, 1f), 0.55f);
                attackerActionCoroutine = StartCoroutine(actorView.PlayCastReleasePulse(projCol, false, speedScale));
                activeCoroutines.Add(attackerActionCoroutine);
                yield return StartCoroutine(_vfx.PlayArchetypeProjectileRoutine(
                    actorView.CenterWorldPos,
                    primaryTargetView.CenterWorldPos,
                    projCol,
                    actorView.IsArrowAttacker,
                    speedScale,
                    _stage));
            }
            else if (chant == null && !isMeleeStrike && !isGuardVfx && (isMagicOrSkill || isCinematicUltimate || primary.IsItem))
            {
                attackerActionCoroutine = StartCoroutine(actorView.PlayCastReleasePulse(accentCol, isCinematicUltimate, speedScale, releasePose));
                activeCoroutines.Add(attackerActionCoroutine);
            }
            else if (isMeleeStrike && primary.ActorIsPlayer)
            {
                // Snap into AttackStrike pose right as the sword slash arc ignites so weapon swing & slash VFX match frame-for-frame!
                actorView.SetBattlePose(HeroBattlePose.AttackStrike);
            }

            if (actorView != null)
            {
                _vfx.SetActiveCasterCenter(actorView.CenterWorldPos);
            }

            int[] contactOrder = null;
            float releaseClock = Time.time;
            chant?.Launch(releaseClock);
            if (weather >= 0)
            {
                // The first arc travels from the caster to the nearest side of the formation.
                // Use a separate presentation order so battle state and log order stay untouched.
                float direction = weather == 3 && primary.ActorIsPlayer ? -1f : 1f;
                group = group.OrderBy(e => direction * (GetActorView(e.TargetIsPlayer, e.TargetIndex)
                    ?? actorView).HomePosition.x).ToList();
                var targets = group.Select(e => GetActorView(e.TargetIsPlayer, e.TargetIndex) ?? actorView).ToArray();
                contactOrder = Enumerable.Range(0, group.Count)
                    .OrderBy(k => HD2DBattleVfxSystem.WeatherDelay(weather, k, group.Count)).ToArray();
                // Audio and camera use the same stroke clock as the mesh, once for the formation.
                void OnStormImpact(int beat)
                {
                    if (weather == 2)
                    {
                        HD2DAudioManager.Instance?.PlayImpactAccent(beat == 0 ? "storm_lift"
                            : beat == 1 ? "storm_turn" : "storm_finish");
                        _stage.TriggerCameraImpact(BattleCameraShake.WindKick(beat, pres.ShakeAmp),
                            pres.ShakeDur * (beat == 0 ? .79f : beat == 1 ? 1.16f : 1.69f) / speedScale);
                        return;
                    }
                    HD2DAudioManager.Instance?.PlayImpactAccent(ThunderRoll.Sound(beat));
                    bool final = beat == ThunderRoll.Count - 1;
                    float gain = ThunderRoll.CameraGain(beat);
                    if (gain == 0f) return;
                    float tilt = final ? -.24f : .15f;
                    _stage.TriggerCameraImpact(new Vector2(tilt,-1f) * (pres.ShakeAmp * gain),
                        pres.ShakeDur * (final ? 1.18f : .24f) / speedScale,
                        final ? ThunderRoll.FinalHold / speedScale : 0f);
                }
                _vfx.PlayWeather(weather, actorView, targets, speedScale, pres.HitTime, vfxScale, _stage,
                    weather == 2 || weather == 5 ? OnStormImpact : null);
            }
            for (int k = 0; weather < 0 && !firstHellfire && k < group.Count; k++)
            {
                var entry = group[k];
                // FF/HD-2D authenticity: magic spells still descend/erupt visually even if the target dodges (MISS)!
                if (thorn || (entry.Missed && !isMagicOrSkill)) continue;
                var tv = GetActorView(entry.TargetIsPlayer, entry.TargetIndex) ?? actorView;
                float peakInt = isCinematicUltimate ? 20f : (isMagicOrSkill ? 14.5f : 9.0f);
                float lightRange = isCinematicUltimate ? 9.5f : (isMagicOrSkill ? 7.6f : 5.8f);
                float lightDur = Mathf.Clamp((Mathf.Max(0.28f, pres.HitTime) + 0.34f) / speedScale, 0.36f, 0.95f);
                bool emitLight = (isMagicOrSkill || isCinematicUltimate || anyCrit)
                    && !HD2DBattleVfxSystem.SkillOwnsStageLighting(resolvedVfxKey);

                if (waveStagger > 0.001f && k > 0)
                {
                    activeCoroutines.Add(StartCoroutine(DelayedLaunchTargetVfxRoutine(
                        k * waveStagger, resolvedVfxKey, tv, reverseDir, vfxScale, speedScale,
                        emitLight, accentCol, peakInt, lightRange, lightDur)));
                }
                else
                {
                    if (forestMend)
                        _vfx.PlayWitchMend(tv, (pres.HitTime+1.21f)/speedScale, _stage);
                    else if (firstWitch && entry.SkillId == 161 && resolvedVfxKey == "dark_storm"
                        && HD2DBattleVfxSystem.ActiveVfxPackId == HD2DBattleVfxSystem.PackBlender)
                        _vfx.PlayWitchStorm(tv.FootWorldPos, tv.CenterWorldPos, vfxScale, speedScale);
                    else
                    {
                        // Keep the shared blade at its normal actor size. Fitting
                        // to the entire mantle puts the arc across her face.
                        bool highArc = tv.HasFirstWitchSheet && entry.ActorIsPlayer &&
                            (resolvedVfxKey == "heavy_cleave" || resolvedVfxKey == "crit_slash");
                        var contact = tv.CenterWorldPos;
                        if (highArc) contact.y -= tv.VisualBodyHeight * 0.065f;
                        _vfx.PlayEffectByKey(resolvedVfxKey, tv.FootWorldPos, contact, reverseDir,
                            vfxScale, speedScale, highArc ? actorView.BillboardHeight : tv.BillboardHeight);
                    }
                    if (emitLight && !forestMend)
                    {
                        _stage.PulseVfxLight(tv.CenterWorldPos, accentCol, peakInt, lightRange, lightDur);
                    }
                }
            }

            // 4. Synchronized Timeline Clock: Wait until exact HitTime peak frame!
            // Ranged arrow/orb already completed physical flight into the target, so impact pops immediately (0.025s)!
            float vfxElapsed = 0f;
            float hitAt = thorn ? 0f : isHeroArrowBasic
                ? (0.025f / speedScale)
                : (Mathf.Max(0f, pres.HitTime) / speedScale);
            float waveSpan = waveStagger * Mathf.Max(0, group.Count - 1);
            if (contactOrder != null)
                waveSpan = HD2DBattleVfxSystem.WeatherDelay(weather, contactOrder[group.Count-1], group.Count) / speedScale;
            float releaseAt = Mathf.Max(hitAt + waveSpan + 0.24f / speedScale, Mathf.Max(0.35f, pres.ReleaseTime) / speedScale + waveSpan);

            // Let the storm shadow gather ahead of the first strike only.
            if (weather == 5) _stage.SetArenaDimming(.79f);
            while (vfxElapsed < hitAt)
            {
                vfxElapsed += Time.deltaTime;
                yield return null;
            }
            if (weather == 5) _stage.SetArenaDimming(actionDim);

            // Both storms drive their own per-beat impulses from the common field.
            bool triggeredShake = weather == 2 || weather == 5;
            bool triggeredAttackerRam = false;

            for (int beat = 0; beat < group.Count; beat++)
            {
                int k = contactOrder == null ? beat : contactOrder[beat];
                if (contactOrder != null)
                {
                    float contact = hitAt + HD2DBattleVfxSystem.WeatherDelay(weather, k, group.Count) / speedScale;
                    while (vfxElapsed < contact)
                    {
                        vfxElapsed += Time.deltaTime;
                        yield return null;
                    }
                }
                var entry = group[k];
                var tv = GetActorView(entry.TargetIsPlayer, entry.TargetIndex) ?? actorView;

                if (entry.IsBuff)
                {
                    string tag = string.IsNullOrEmpty(entry.BuffTag) ? "强化" : entry.BuffTag;
                    _hud.SpawnCombatNumberPopup(tv.TopWorldPos, tag, HD2DBattleHud.BattlePopupStyle.Buff, entry.TargetIsPlayer);
                    activeCoroutines.Add(StartCoroutine(tv.PlaySupportShimmer(new Color(1.0f, 0.86f, 0.34f, 1f), speedScale)));
                }
                else if (entry.Missed)
                {
                    _vfx.PlayEffectByKey("dodge_evade_miss", tv.FootWorldPos, tv.CenterWorldPos, !entry.TargetIsPlayer, 0.95f, speedScale, tv.BillboardHeight);
                    _hud.SpawnCombatNumberPopup(tv.TopWorldPos, "MISS", HD2DBattleHud.BattlePopupStyle.Miss, entry.TargetIsPlayer);
                    activeCoroutines.Add(StartCoroutine(tv.PlayEvadeSidestep(speedScale)));
                }
                else if (entry.IsRevive)
                {
                    tv.SetAlive(true);
                    _hud.TriggerImpactFlash(Color.Lerp(accentCol, Color.white, 0.35f), 0.18f, 0.16f);
                    _hud.SpawnCombatNumberPopup(
                        tv.TopWorldPos,
                        $"+{entry.Value}",
                        HD2DBattleHud.BattlePopupStyle.Revive,
                        entry.TargetIsPlayer,
                        topBadge: "复活",
                        rightSuffix: "HP");
                    _hud.UpdateCombatantHpMp(entry.TargetIsPlayer, entry.TargetIndex, entry.TargetHpAfter, entry.TargetMpAfter);
                    activeCoroutines.Add(StartCoroutine(tv.PlaySupportShimmer(new Color(1.0f, 0.94f, 0.45f, 1f), speedScale)));
                }
                else if (entry.IsHeal || entry.IsItem)
                {
                    if (entry.Value > 0)
                    {
                        _hud.SpawnCombatNumberPopup(
                            tv.TopWorldPos,
                            $"+{entry.Value}",
                            HD2DBattleHud.BattlePopupStyle.HealHp,
                            entry.TargetIsPlayer,
                            rightSuffix: "HP");
                    }
                    if (entry.MpValue > 0)
                    {
                        _hud.SpawnCombatNumberPopup(
                            tv.TopWorldPos + new Vector3(0f, entry.Value > 0 ? 0.36f : 0f, 0f),
                            $"+{entry.MpValue}",
                            HD2DBattleHud.BattlePopupStyle.HealMp,
                            entry.TargetIsPlayer,
                            rightSuffix: "MP");
                    }
                    _hud.UpdateCombatantHpMp(entry.TargetIsPlayer, entry.TargetIndex, entry.TargetHpAfter, entry.TargetMpAfter);
                    activeCoroutines.Add(StartCoroutine(tv.PlaySupportShimmer(new Color(0.34f, 1.0f, 0.62f, 1f), speedScale, forestMend)));
                }
                else
                {
                    float hitstop = entry.IsCrit ? Mathf.Max(pres.Hitstop, 0.068f) : Mathf.Max(pres.Hitstop, 0.036f);

                    if (!triggeredAttackerRam && isMeleeStrike)
                    {
                        triggeredAttackerRam = true;
                        attackerActionCoroutine = StartCoroutine(actorView.PlayCollisionImpactThrust(
                            primaryTargetView.HomePosition, accentCol, anyCrit, hitstop, speedScale));
                        activeCoroutines.Add(attackerActionCoroutine);
                        if (isEnemyHeavySlam)
                        {
                            _vfx.SpawnHeavyShockwaveRing(primaryTargetView.FootWorldPos, accentCol, 1.15f);
                        }
                        else if (string.Equals(style, "JumpSlam", StringComparison.OrdinalIgnoreCase))
                        {
                            _vfx.SpawnFloorDustPuff(primaryTargetView.FootWorldPos, 1.35f, !primary.ActorIsPlayer);
                        }
                    }

                    if (!triggeredShake)
                    {
                        float baseShake = isEnemyHeavySlam ? 0.056f : (isHeroArrowBasic ? 0.048f : 0.042f);
                        float shakeAmp = isUltimate ? Mathf.Max(pres.ShakeAmp, 0.135f) : (anyCrit ? Mathf.Max(pres.ShakeAmp, 0.072f) : Mathf.Max(pres.ShakeAmp, baseShake));
                        float shakeDur = isUltimate ? Mathf.Max(pres.ShakeDur, 0.25f) : (anyCrit ? Mathf.Max(pres.ShakeDur, 0.15f) : Mathf.Max(pres.ShakeDur, isEnemyHeavySlam ? 0.13f : 0.11f));
                        if (shakeAmp > 0.001f) _stage.TriggerCameraShake(shakeAmp, Mathf.Max(0.05f, shakeDur));
                        // NEVER paint a flat solid-color full-screen UI wash (_hud.TriggerImpactFlash):
                        // it turns dark HD-2D shadows muddy yellow/orange! Rely on real 3D URP point lights & rim bounce.
                        triggeredShake = true;
                    }

                    if ((weather == 2 || weather == 5) && entry.Value > 0)
                    {
                        activeCoroutines.Add(StartCoroutine(PlayStormContacts(entry, tv, accentCol,
                            hitstop, speedScale, releaseClock + hitAt, weather == 5)));
                    }
                    else if (waveStagger > 0.001f && k > 0)
                    {
                        activeCoroutines.Add(StartCoroutine(DelayedOffensiveImpactRoutine(
                            k * waveStagger, entry, tv, accentCol, hitstop, speedScale)));
                    }
                    else
                    {
                        ApplyOffensiveImpactBeat(entry, tv, accentCol, hitstop, speedScale, activeCoroutines, weather >= 0);
                    }
                }
            }

            // 6. Follow-through hold + wait for attacker collision/cast recoil before smooth return
            float followHold = (string.Equals(style, "StepCast", StringComparison.OrdinalIgnoreCase) ? 0.22f : 0.14f) / speedScale;
            float holdEnd = vfxElapsed + followHold;
            // A volley is one cast. Keep the actor in the ring through the last contact
            // and let the backstep use the existing recovery time before the turn gate.
            while (chant != null ? chant.Age(Time.time) < chant.LastContact + StormChant.Fade : vfxElapsed < holdEnd)
            {
                vfxElapsed += Time.deltaTime;
                yield return null;
            }
            if (attackerActionCoroutine != null)
            {
                float waitStart = Time.time;
                yield return attackerActionCoroutine;
                vfxElapsed += Mathf.Max(0f, Time.time - waitStart);
            }

            float retStart = Time.time;
            yield return StartCoroutine(actorView.ReturnHome(speedScale, releasePose));
            if (!primary.ActorIsPlayer) actorView.SetPerformingAction(false);
            vfxElapsed += Mathf.Max(0f, Time.time - retStart);

            // 7. Turn Release Gate: wait until VFX main phase (releaseTime) AND all target hit/defeat coroutines finish!
            while (vfxElapsed < releaseAt)
            {
                vfxElapsed += Time.deltaTime;
                yield return null;
            }

            for (int c = 0; c < activeCoroutines.Count; c++)
            {
                if (activeCoroutines[c] != null) yield return activeCoroutines[c];
            }

            if (actionDim > 0.01f)
            {
                _stage.SetArenaDimming(0f);
            }
            _stage.ResetCameraToWide();
        }

        private IEnumerator DelayedLaunchTargetVfxRoutine(
            float delay,
            string vfxKey,
            HD2DBattleActorView tv,
            bool reverseDir,
            float vfxScale,
            float speedScale,
            bool emitLight,
            Color accentCol,
            float peakInt,
            float lightRange,
            float lightDur)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (tv == null) yield break;
            _vfx.PlayEffectByKey(vfxKey, tv.FootWorldPos, tv.CenterWorldPos, reverseDir, vfxScale, speedScale, tv.BillboardHeight);
            if (emitLight)
            {
                _stage.PulseVfxLight(tv.CenterWorldPos, accentCol, peakInt, lightRange, lightDur);
            }
        }

        private IEnumerator DelayedOffensiveImpactRoutine(
            float delay,
            BattleLogEntry entry,
            HD2DBattleActorView tv,
            Color accentCol,
            float hitstop,
            float speedScale)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (tv == null) yield break;
            var sub = new List<Coroutine>();
            ApplyOffensiveImpactBeat(entry, tv, accentCol, hitstop, speedScale, sub);
            for (int i = 0; i < sub.Count; i++)
            {
                if (sub[i] != null) yield return sub[i];
            }
        }

        private IEnumerator PlayStormContacts(BattleLogEntry entry, HD2DBattleActorView target,
            Color accent, float hitstop, float speed, float firstHit, bool thunder)
        {
            var hits = new StormHitSequence(entry.Value,
                _hud.GetDisplayedHp(entry.TargetIsPlayer, entry.TargetIndex), entry.TargetHpAfter, thunder);
            var reactions = new List<Coroutine>(2);
            for (int beat = 0; beat < hits.Count; beat++)
            {
                while (Time.time < firstHit + hits.Offset(beat) / speed) yield return null;
                if (!target) yield break;
                bool final = beat == hits.Count - 1;
                float next = final ? float.PositiveInfinity : firstHit + hits.Offset(beat + 1) / speed;
                float strength = thunder ? ThunderRoll.Strength(beat)
                    : beat == 0 ? .64f : beat == 1 ? .96f : 1.32f;
                float size = thunder ? (final ? 1.09f : .69f + .23f*strength) : beat == 0 ? .79f : beat == 1 ? .94f : 1.12f;
                float flash = (thunder ? .10f : .105f) * strength;
                float hold = hitstop * (thunder && !final ? .56f : strength);
                if (thunder && final) hold += .018f;
                int amount = hits.Damage(beat);
                if (amount > 0)
                {
                    float lifetime = final ? .88f / speed : Mathf.Max(.001f, next - Time.time);
                    if (thunder && ThunderRoll.IsReturn(beat))
                        lifetime = Mathf.Min(lifetime, .205f / speed);
                    ShowDamage(entry, target, amount, hits.HpAfter(beat), final, speed, reactions,
                        lifetime, size, thunder && !final, simultaneousDigits: thunder && final);
                }

                // The last strike already started the defeat animation in ShowDamage.
                if (final && IsCinemaDefeat(entry)) break;

                // A target has one animation writer. Drive its short recoil inline up to
                // the next absolute contact so the previous recovery cannot undo that hit.
                var recoil = target.PlayHitFlashAndKnockback(entry.IsCrit && final,
                    speed, hold, accent, flash, strength, next);
                while (target && recoil.MoveNext()) yield return recoil.Current;
            }
            foreach (var reaction in reactions) yield return reaction;
        }

        private void ApplyOffensiveImpactBeat(
            BattleLogEntry entry,
            HD2DBattleActorView tv,
            Color accentCol,
            float hitstop,
            float speedScale,
            List<Coroutine> activeCoroutines,
            bool elementalContact = false)
        {
            if (!IsCinemaDefeat(entry))
            {
                bool fromWitch = !entry.ActorIsPlayer && entry.TargetIsPlayer && !entry.IsItem
                    && entry.ActorIndex >= 0 && entry.ActorIndex < _session.Enemies.Count
                    && _session.Enemies[entry.ActorIndex].ActorId == 16
                    && HD2DBossCinemaCatalog.IsCinemaBoss(_session.Enemies[entry.ActorIndex]);
                bool witchHit = fromWitch && entry.SkillId != 161;
                if (witchHit && entry.SkillId == 0)
                    _vfx.PlayBriarContact(tv.CenterWorldPos, entry.IsCrit, speedScale, _stage);
                else if (!witchHit && !elementalContact)
                    _vfx.SpawnHitImpactSparks(tv.CenterWorldPos, accentCol, entry.IsCrit, entry.TargetIsPlayer);
                activeCoroutines.Add(StartCoroutine(tv.PlayHitFlashAndKnockback(entry.IsCrit, speedScale, hitstop, accentCol,
                    flashGain: elementalContact ? .105f : 1f,
                    stormHit: fromWitch && entry.SkillId == 161, witchHit: witchHit)));
            }
            ShowDamage(entry, tv, entry.Value, entry.TargetHpAfter, true, speedScale, activeCoroutines);
        }

        private bool IsCinemaDefeat(BattleLogEntry entry)
        {
            return entry.TargetHpAfter <= 0 && !entry.TargetIsPlayer
                && HD2DBossCinemaCatalog.IsCinemaBoss(_session.Enemies[entry.TargetIndex]);
        }

        private void ShowDamage(BattleLogEntry entry, HD2DBattleActorView tv, int amount, int hp,
            bool final, float speedScale, List<Coroutine> activeCoroutines, float seconds = 0f, float size = 1f, bool rapid = false,
            bool simultaneousDigits = false)
        {
            bool crit = entry.IsCrit && final;
            var dmgStyle = crit
                ? HD2DBattleHud.BattlePopupStyle.Crit
                : (entry.TargetIsPlayer ? HD2DBattleHud.BattlePopupStyle.AllyDamage : HD2DBattleHud.BattlePopupStyle.EnemyNormal);
            string numStr = crit ? $"{amount}!" : $"{amount}";
            _hud.SpawnCombatNumberPopup(
                tv.TopWorldPos,
                numStr,
                dmgStyle,
                pushRight: entry.TargetIsPlayer,
                topBadge: crit ? "暴击" : null, displaySeconds: seconds, size: size, rapid: rapid,
                simultaneousDigits: simultaneousDigits);
            _hud.UpdateCombatantHpMp(entry.TargetIsPlayer, entry.TargetIndex, hp);

            if (final && entry.TargetHpAfter <= 0)
            {
                if (IsCinemaDefeat(entry))
                {
                    bool finisher = ShouldTriggerEpicBossFinisher(entry.TargetIndex);
                    activeCoroutines.Add(StartCoroutine(PlayBossDefeatRoutine(tv, entry.TargetIndex, finisher, speedScale)));
                }
                else
                {
                    float collapseDelay = tv.IsPlayer ? (0.22f / speedScale) : (0.14f / speedScale);
                    activeCoroutines.Add(StartCoroutine(DelayedDefeatCollapse(tv, _vfx, collapseDelay, speedScale, entry.IsCrit)));
                }
            }
        }

        private static IEnumerator DelayedDefeatCollapse(HD2DBattleActorView view, HD2DBattleVfxSystem vfx, float delay, float speedScale, bool isCritKill = false)
        {
            yield return new WaitForSeconds(delay);
            if (view != null)
            {
                if (vfx != null)
                {
                    string defeatKey = view.IsPlayer
                        ? "hero_ko_collapse"
                        : (view.IsBossOrElite ? "boss_death_shatter" : "enemy_death_dissolve");
                    vfx.PlayEffectByKey(defeatKey, view.FootWorldPos, view.CenterWorldPos, !view.IsPlayer, 1.0f, speedScale, view.BillboardHeight);
                }
                yield return view.PlayDefeatCollapse(speedScale, () =>
                {
                    if (vfx != null && view != null && view.IsPlayer)
                        vfx.SpawnFloorDustPuff(view.FootWorldPos, 1.15f, view.IsPlayer);
                }, isCritKill, vfx);
            }
        }

        private void ShowOutcomeModal()
        {
            _outcomeShown = true;
            if (_session.Outcome == BattleOutcome.Victory)
            {
                // Sync 3D hero stage views so any fallen hero revived by Victory level-up stands back up!
                bool anyHeroLeveledUp = false;
                if (_state?.Party != null)
                {
                    for (int p = 0; p < _state.Party.Count; p++)
                    {
                        var pm = _state.Party[p];
                        if (_preBattleHeroLevel.TryGetValue(pm.ActorId, out int preLv) && pm.Level > preLv)
                        {
                            anyHeroLeveledUp = true;
                            break;
                        }
                    }
                }
                for (int i = 0; i < _session.Heroes.Count; i++)
                {
                    var hero = _session.Heroes[i];
                    var hv = GetActorView(true, i);
                    if (hv != null)
                    {
                        hv.SetAlive(hero.IsAlive);
                        if (!HD2DBossCinemaCatalog.HasAnyCinemaBoss(_session))
                        {
                            if (hero.IsAlive && _vfx != null)
                                _vfx.PlayEffectByKey("victory_levelup_beam", hv.FootWorldPos, hv.CenterWorldPos, false, 0.92f, 1f, hv.BillboardHeight);
                            continue;
                        }
                        // Only trigger a subtle golden level-up shimmer on the specific hero who actually leveled up.
                        bool thisHeroLeveledUp = false;
                        if (_state?.Party != null)
                        {
                            for (int p = 0; p < _state.Party.Count; p++)
                            {
                                var pm = _state.Party[p];
                                if (pm.ActorId == hero.ActorId && _preBattleHeroLevel.TryGetValue(pm.ActorId, out int preLv) && pm.Level > preLv)
                                {
                                    thisHeroLeveledUp = true;
                                    break;
                                }
                            }
                        }
                        if (hero.IsAlive && thisHeroLeveledUp && _vfx != null)
                        {
                            _vfx.PlayEffectByKey("blessing_aura", hv.FootWorldPos, hv.CenterWorldPos, false, 0.85f, 1f, hv.BillboardHeight);
                        }
                    }
                }
                _stage.SetAllAliveHeroesVictoryPose();
                _hud.SyncAllStatsFromSession();

                HD2DAudioManager.Instance?.PlayVictoryFanfare();
                if (anyHeroLeveledUp)
                {
                    HD2DAudioManager.Instance?.PlayLevelUp();
                }
                _hud.SetVictoryOutcome(_session.Reward, _session, _db, _preBattleHeroExp, _preBattleHeroLevel);
                return;
            }

            string title;
            string body;
            if (_session.Outcome == BattleOutcome.Escaped)
            {
                title = "◆ 成功撤离 ◆";
                body = "队伍顺利脱离了战场。";
            }
            else if (_session.LoseIsGameOver)
            {
                HD2DAudioManager.Instance?.PlayGameOverBgm(500);
                title = "— GAME OVER —";
                body = "队伍全灭……按确认键返回并恢复队伍状态。";
            }
            else
            {
                title = "◆ 战斗结束 ◆";
                body = "虽败犹荣，剧情将继续推进……";
            }

            _hud.SetOutcomeVisible(true, title, body);
        }

        private void FinishBattleAndClose()
        {
            if (_session == null) return;
            var outcome = _session.Outcome;
            bool loseIsGameOver = _session.LoseIsGameOver;
            var cb = _onCompleted;
            _session = null;
            _outcomeShown = false;
            _isPlayingAction = false;
            _onCompleted = null;
            StartCoroutine(FinishBattleTransitionRoutine(outcome, loseIsGameOver, cb));
        }

        private IEnumerator FinishBattleTransitionRoutine(BattleOutcome outcome, bool loseIsGameOver, Action<BattleOutcome> cb)
        {
            _hud?.PlayExitFadeOut(0.22f);
            if (!(outcome == BattleOutcome.Defeat && loseIsGameOver))
            {
                HD2DAudioManager.Instance?.RestoreFieldBgm(450);
            }
            yield return new WaitForSeconds(0.22f);
            _hud?.ClearEncounterCurtain();
            _hud?.Hide();
            _stage?.CloseStage();
            cb?.Invoke(outcome);
        }

        /// <summary>
        /// Immediately tears down any active battle stage, HUD, and coroutines without invoking
        /// the battle completion callback. Used when starting a new game, loading a save,
        /// skipping the opening, or returning to the title screen mid-battle.
        /// </summary>
        public void ForceAbortBattle()
        {
            StopAllCoroutines();
            ResetBossCinemaState();
            _session = null;
            _outcomeShown = false;
            _isPlayingAction = false;
            _selectedEnemyIdx = 0;
            _onCompleted = null;
            _hud?.ClearEncounterCurtain();
            _hud?.Hide();
            _stage?.CloseStage();
        }

        private HD2DBattleActorView GetActorView(bool isPlayer, int idx)
        {
            if (_stage == null || idx < 0) return null;
            if (isPlayer) return idx < _stage.HeroViews.Count ? _stage.HeroViews[idx] : null;
            return idx < _stage.EnemyViews.Count ? _stage.EnemyViews[idx] : null;
        }

        private int FirstActiveEnemyIndex()
        {
            if (_session == null) return -1;
            for (int i = 0; i < _session.Enemies.Count; i++)
                if (_session.Enemies[i].IsActive) return i;
            return -1;
        }
    }
}
