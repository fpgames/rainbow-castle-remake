using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    public enum BattleInputMode
    {
        KeyboardMouse = 0,
        Gamepad = 1,
        Touch = 2,
    }

    /// <summary>
    /// Cinema-Grade HD-2D JRPG Battle HUD (Issue #48):
    /// - Obsidian Velvet & Brushed Champagne-Gold translucent glass language over the 5-layer battle stage
    /// - Zero debug clutter on formal HUD (no VFX pack toggle button)
    /// - Full 512x512 HD cel-shaded portraits on bottom party dock, CTB timeline (heroes + enemies), and Victory modal
    /// - Extended CTB timeline with explicit "本回合 / 下回合" round boundary divider & live target highlight link
    /// - Anti-overlap world-tracked enemy nameplates (name + Boss crown + HP + delayed drain trail + Buff turn badges)
    ///   plus full-body clickable/tappable enemy hitboxes
    /// - Full-hierarchy Keyboard + Mouse + Gamepad + Touch navigation with per-hero multi-level cursor memory,
    ///   auto-scrolling drawers, live Skill/Item detail strip, disabled-reason feedback, SafeArea adaptation,
    ///   and adaptive input-device prompt footer
    /// - Full JRPG Victory & Level-Up Celebration Modal driven by HeroLevelUpDelta (animated EXP, stat deltas, learned skills)
    /// </summary>
    public sealed class HD2DBattleHud : MonoBehaviour
    {
        private static readonly Color GoldLight = JRPGUiArt.CinemaGoldLight;
        private static readonly Color GoldMid = JRPGUiArt.CinemaGoldMid;
        private static readonly Color CyanLabel = JRPGUiArt.CyanLabel;
        private static readonly Color TextWarm = JRPGUiArt.CinemaTextWarm;
        private static readonly Color TextMuted = JRPGUiArt.CinemaTextMuted;
        private static readonly Color DangerText = JRPGUiArt.CinemaDangerText;
        private static readonly Color HealText = JRPGUiArt.CinemaHealText;
        private static readonly Color HpEnemyRed = new Color(0.92f, 0.25f, 0.28f, 1f);
        private static readonly Color DividerGold = new Color(0.86f, 0.74f, 0.44f, 0.42f);

        public event Action OnAttackClicked;
        public event Action<int> OnSkillClicked;
        public event Action<int> OnItemClicked;
        public event Action OnRunClicked;
        public event Action<int> OnEnemyTargetSelected;
        public event Action OnToggleDoubleSpeed;
        public event Action OnContinueAfterOutcome;
        public event Action<int> OnMainCommandFocused;
        public event Action OnUiCursorMoved;
        public event Action OnUiCancelFeedback;

        private Font _font;
        private ContentDatabase _db;
        private GameState _state;
        private BattleSession _session;
        private HD2DBattleStage _stage;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private GameObject _root;
        private RectTransform _rootRect;
        private RectTransform _overlayLayer;
        private Image _bottomVignette;

        // Top-Left Round Ribbon + Extended CTB Action Timeline
        private Text _turnBadgeText;
        private Transform _turnOrderContainer;
        private RectTransform _turnOrderRect;
        private readonly List<TurnSlotEntry> _turnSlots = new List<TurnSlotEntry>();

        // Top-Right Clean Speed Pill (ZERO debug VFX pack button!)
        private Text _speedBtnText;
        private Image _speedBtnBg;
        private GameObject _speedKeyBadge;
        private Text _speedKeyBadgeText;

        // Top-Center Action Callout Banner
        private GameObject _calloutBanner;
        private Text _calloutText;
        private float _calloutTimer;

        // Octopath-Style Ultimate Cut-In Banner & Impact Screen Flash
        private GameObject _ultimateCutIn;
        private CanvasGroup _ultimateCutInCg;
        private Text _ultimateSubText;
        private Text _ultimateTitleText;
        private Image _ultimateAccentLineTop;
        private Image _ultimateAccentLineBot;
        private float _ultimateTimer;
        private float _ultimateDuration = 1.25f;

        private Image _impactFlashOverlay;
        private Color _impactFlashColor = Color.white;
        private float _impactFlashTimer;
        private float _impactFlashDuration = 0.16f;

        private Image _encounterCurtainOverlay;
        private float _curtainTimer;
        private float _curtainDuration;
        private bool _curtainFadeOut;

        // World-Tracked Enemy Nameplates, Direct Sprite Hitboxes & Bouncing Damage Popups
        private readonly List<EnemyPlate> _enemyPlates = new List<EnemyPlate>();
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();

        // Bottom-Left Cinema Command Deck + Floating Detail Strip
        private GameObject _commandPanel;
        private RectTransform _commandPanelRect;
        private Text _commandTitle;
        private Text _commandBreadcrumb;
        private GameObject _mainCmdList;
        private readonly List<CommandRowEntry> _mainCmdRows = new List<CommandRowEntry>();
        private Button _runBtn;

        private GameObject _skillDrawer;
        private ScrollRect _skillScrollRect;
        private Transform _skillListContainer;
        private readonly List<DrawerRowEntry> _skillRows = new List<DrawerRowEntry>();
        private Text _skillBackKeyText;

        private GameObject _itemDrawer;
        private ScrollRect _itemScrollRect;
        private Transform _itemListContainer;
        private readonly List<DrawerRowEntry> _itemRows = new List<DrawerRowEntry>();
        private Text _itemBackKeyText;

        // Floating Skill/Item/Command Detail Strip
        private GameObject _detailStrip;
        private RectTransform _detailStripRect;
        private Text _detailTitleText;
        private GameObject _detailScopeBadge;
        private Text _detailScopeText;
        private GameObject _detailCostBadge;
        private Text _detailCostText;
        private Text _detailDescText;

        // Bottom-Right Cinema Party Dock
        private RectTransform _partyDockRect;
        private Transform _partyContainer;
        private readonly List<HeroCard> _heroCards = new List<HeroCard>();
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        // Adaptive Bottom-Center Input Hint Bar
        private GameObject _inputHintBar;
        private Text _inputHintText;
        private BattleInputMode _inputMode = BattleInputMode.KeyboardMouse;
        private BattleInputMode? _simulatedInputMode;

        // Cursor & Navigation State
        private int _selectedEnemyIdx;
        private int _hoveredEnemyIdx = -1;
        private int _activeHeroIdx = -1;
        private bool _canRun = true;
        private int _mainCursorIdx;
        private int _drawerCursorIdx;
        private int _focusedAllyIdx = -1;
        private int _touchPendingAllyIdx = -1;
        private bool _returnToSkillAfterAllyCancel;
        private bool _returnToItemAfterAllyCancel;
        private BattleCursorMemory _cursorMemory;

        // Manual Ally / Dead-Ally Target Picker state
        private bool _pickingAlly;
        private bool _allyDeadOnly;
        private Action<int> _onAllyPicked;
        private Action _onAllyCancelled;

        // Outcome Celebration Modal (Classic simple body OR rich Victory HeroLevelUpDelta showcase)
        private GameObject _outcomeBackdrop;
        private GameObject _outcomePanel;
        private RectTransform _outcomePanelRect;
        private Text _outcomeTitle;
        private Text _outcomeBody;
        private GameObject _victoryRichRoot;
        private Text _victoryExpValText;
        private Text _victoryGoldValText;
        private GameObject _victoryDropsRow;
        private Transform _victoryDropsContainer;
        private Transform _victoryHeroesContainer;
        private Text _outcomeContinueText;
        private bool _victoryAnimActive;
        private float _victoryAnimElapsed;
        private const float VictoryAnimDuration = 1.05f;
        private int _victoryTargetExp;
        private int _victoryTargetGold;
        private readonly List<VictoryHeroAnimRow> _victoryAnimRows = new List<VictoryHeroAnimRow>();

        public BattleInputMode ActiveInputMode => _simulatedInputMode ?? _inputMode;
        public bool IsPickingAlly => _pickingAlly;
        public bool IsSkillDrawerOpen => _skillDrawer != null && _skillDrawer.activeSelf;
        public bool IsItemDrawerOpen => _itemDrawer != null && _itemDrawer.activeSelf;
        public bool IsSubMenuOpen => IsSkillDrawerOpen || IsItemDrawerOpen || _pickingAlly;
        public bool IsCommandDeckVisible => _commandPanel != null && _commandPanel.activeSelf;
        public bool IsOutcomeVisible => _outcomeBackdrop != null && _outcomeBackdrop.activeSelf;
        public bool IsVictoryAnimating => _victoryAnimActive && _victoryAnimElapsed < VictoryAnimDuration;
        public int CurrentMainCursorIndex => _mainCursorIdx;
        public int CurrentDrawerCursorIndex => _drawerCursorIdx;
        public int FocusedAllyIndex => _focusedAllyIdx;
        public int EnemyPlateCount => _enemyPlates.Count;
        public int HeroCardCount => _heroCards.Count;
        public bool HasDebugVfxPackButton => false;

        private sealed class TurnSlotEntry
        {
            public bool IsPlayer;
            public int Index;
            public bool IsCurrentRound;
            public bool IsActive;
            public Image RimImage;
            public GameObject TargetMarker;
        }

        private sealed class BuffSlotUi
        {
            public GameObject Root;
            public Image Bg;
            public Image Icon;
            public Text TurnsText;
        }

        private sealed class EnemyPlate
        {
            public int Index;
            public RectTransform FootRect;
            public Image PlateBg;
            public RectTransform BodyHitRect;
            public RectTransform HeadCursorRect;
            public GameObject BossCrown;
            public Text NameLabel;
            public Text HpLabel;
            public RectTransform HpTrackRect;
            public Image HpTrailFill;
            public Image HpFill;
            public GameObject BuffRow;
            public BuffSlotUi AtkBuff;
            public BuffSlotUi DefBuff;
            public BuffSlotUi SpdBuff;
            public int DisplayedHp;
            public float VisualHpRatio = 1f;
            public float TrailHpRatio = 1f;
        }

        private sealed class HeroCard
        {
            public int Index;
            public RectTransform RootRect;
            public RectTransform CardShiftRect;
            public Image SlotFrame;
            public RawImage PortraitRaw;
            public Image PortraitWell;
            public GameObject ActiveTag;
            public GameObject DownBadge;
            public GameObject TouchConfirmBadge;
            public GameObject AllyCursorArrow;
            public Text NameText;
            public Text LevelText;
            public Image HpTrailFill;
            public Image HpFill;
            public Text HpValueText;
            public Image MpFill;
            public Text MpValueText;
            public BuffSlotUi AtkBuff;
            public BuffSlotUi DefBuff;
            public BuffSlotUi SpdBuff;
            public int DisplayedHp;
            public int DisplayedMp;
            public float VisualHpRatio = 1f;
            public float TrailHpRatio = 1f;
            public float TargetLiftY;
            public float CurrentLiftY;
            public bool IsDanger;
            public bool IsDown;
            public bool IsActiveTurn;
            public bool IsAllyEligible;
            public bool IsAllyFocused;
        }

        private sealed class CommandRowEntry
        {
            public int Index;
            public Button Button;
            public Image Bg;
            public GameObject Cursor;
            public Text Label;
            public GameObject KeyBadge;
            public Text KeyBadgeText;
            public GameObject DisabledTag;
            public bool Enabled = true;
            public string DisabledReason = "";
        }

        private sealed class DrawerRowEntry
        {
            public int Index;
            public int EntityId;
            public bool IsSkill;
            public bool Enabled;
            public string Name;
            public string ScopeLabel;
            public string CostLabel;
            public string EffectSummary;
            public string DisabledReason;
            public string RawScope;
            public Button Button;
            public Image Bg;
            public GameObject Cursor;
            public Text Label;
            public Text RightPillText;
            public Image RightPillBg;
            public RectTransform Rect;
        }

        private sealed class FloatingPopup
        {
            public RectTransform Rect;
            public Text Label;
            public Vector3 WorldAnchor;
            public float Age;
            public float Lifetime;
            public float BaseScale;
            public Color BaseColor;
        }

        private sealed class VictoryHeroAnimRow
        {
            public Image ExpFill;
            public Text ExpText;
            public GameObject LevelUpGroup;
            public float StartRatio;
            public float EndRatio;
            public bool LeveledUp;
            public int ExpBefore;
            public int ExpAfter;
            public int ExpNeedAfter;
        }

        public void Initialize(Font uiFont)
        {
            _font = uiFont != null ? uiFont : JRPGUiArt.GameFont;
            BuildCanvasShell();
            Hide();
        }

        public void BindCursorMemory(BattleCursorMemory memory)
        {
            _cursorMemory = memory;
        }

        public void NotifyInputMode(BattleInputMode mode)
        {
            if (_inputMode == mode) return;
            _inputMode = mode;
            if (!_simulatedInputMode.HasValue)
            {
                RefreshDeviceHintVisuals();
            }
        }

        public void SetSimulatedInputMode(BattleInputMode? mode)
        {
            _simulatedInputMode = mode;
            RefreshDeviceHintVisuals();
        }

        public void BindBattle(ContentDatabase db, GameState state, BattleSession session, HD2DBattleStage stage, bool doubleSpeed)
        {
            _db = db;
            _state = state;
            _session = session;
            _stage = stage;
            _selectedEnemyIdx = 0;
            _hoveredEnemyIdx = -1;
            _activeHeroIdx = -1;
            _canRun = session == null || session.CanRun;
            _mainCursorIdx = 0;
            _drawerCursorIdx = 0;
            _pickingAlly = false;
            _focusedAllyIdx = -1;
            _touchPendingAllyIdx = -1;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            _victoryAnimActive = false;

            ClearDynamicElements();
            BuildEnemyPlates();
            BuildPartyCards();
            SetDoubleSpeedVisual(doubleSpeed);
            RefreshTurnOrder();
            SetOutcomeVisible(false, "", "");
            RefreshDeviceHintVisuals();

            if (_overlayLayer != null) _overlayLayer.gameObject.SetActive(true);
            if (_bottomVignette != null) _bottomVignette.gameObject.SetActive(true);
            if (_root != null) _root.SetActive(true);
        }

        public void Hide()
        {
            _pickingAlly = false;
            _focusedAllyIdx = -1;
            _touchPendingAllyIdx = -1;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            _victoryAnimActive = false;
            ClearDynamicElements();
            if (_detailStrip != null) _detailStrip.SetActive(false);
            if (_overlayLayer != null) _overlayLayer.gameObject.SetActive(false);
            if (_bottomVignette != null) _bottomVignette.gameObject.SetActive(false);
            if (_root != null) _root.SetActive(false);
            _state = null;
            _session = null;
            _stage = null;
        }

        public void SetDoubleSpeedVisual(bool isDouble)
        {
            if (_speedBtnText != null)
            {
                _speedBtnText.text = isDouble ? "2× 倍速" : "1× 原速";
                _speedBtnText.color = isDouble ? GoldLight : TextWarm;
            }
            if (_speedBtnBg != null)
            {
                _speedBtnBg.sprite = isDouble ? JRPGUiArt.BattleSpeedPillActive : JRPGUiArt.BattleSpeedPill;
                _speedBtnBg.color = Color.white;
            }
        }

        /// <summary>
        /// Kept strictly as a backwards-compatible no-op; formal battle HUD no longer exposes
        /// development VFX pack switchers (moved to BattleSandbox debug console per Issue #48).
        /// </summary>
        public void RefreshVfxPackButtonVisual()
        {
        }

        public void ShowUltimateCutIn(string casterName, string skillName, Color accentColor, float duration = 1.25f)
        {
            if (_ultimateCutIn == null) return;
            _ultimateDuration = Mathf.Max(0.45f, duration);
            _ultimateTimer = _ultimateDuration;
            if (_ultimateSubText != null) _ultimateSubText.text = $"{casterName} · 奥义发动";
            if (_ultimateTitleText != null)
            {
                _ultimateTitleText.text = $"✦  {skillName}  ✦";
                _ultimateTitleText.color = Color.Lerp(Color.white, accentColor, 0.25f);
            }
            if (_ultimateAccentLineTop != null) _ultimateAccentLineTop.color = accentColor;
            if (_ultimateAccentLineBot != null) _ultimateAccentLineBot.color = accentColor;
            _ultimateCutIn.SetActive(true);
            if (_ultimateCutInCg != null) _ultimateCutInCg.alpha = 0f;
        }

        public void TriggerImpactFlash(Color tint, float duration = 0.16f)
        {
            if (_impactFlashOverlay == null) return;
            _impactFlashColor = tint;
            _impactFlashDuration = Mathf.Max(0.06f, duration);
            _impactFlashTimer = _impactFlashDuration;
            _impactFlashOverlay.gameObject.SetActive(true);
            _impactFlashOverlay.color = new Color(tint.r, tint.g, tint.b, 0.44f);
        }

        public void PlayEncounterReveal(float duration = 0.38f)
        {
            if (_encounterCurtainOverlay == null) return;
            _curtainFadeOut = false;
            _curtainDuration = Mathf.Max(0.18f, duration);
            _curtainTimer = _curtainDuration;
            _encounterCurtainOverlay.gameObject.SetActive(true);
            _encounterCurtainOverlay.transform.SetAsLastSibling();
            _encounterCurtainOverlay.color = new Color(1.0f, 0.96f, 0.86f, 0.80f);
        }

        public void PlayExitFadeOut(float duration = 0.22f)
        {
            if (_encounterCurtainOverlay == null) return;
            _curtainFadeOut = true;
            _curtainDuration = Mathf.Max(0.10f, duration);
            _curtainTimer = _curtainDuration;
            _encounterCurtainOverlay.gameObject.SetActive(true);
            _encounterCurtainOverlay.transform.SetAsLastSibling();
            _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, 0f);
        }

        public void ClearEncounterCurtain()
        {
            _curtainTimer = 0f;
            if (_encounterCurtainOverlay != null) _encounterCurtainOverlay.gameObject.SetActive(false);
        }

        public void ShowCommandDeckForHero(int heroIndex, int selectedEnemyIndex, bool canRun)
        {
            _activeHeroIdx = heroIndex;
            _selectedEnemyIdx = selectedEnemyIndex;
            _hoveredEnemyIdx = -1;
            _canRun = canRun;
            _pickingAlly = false;
            _focusedAllyIdx = -1;
            _touchPendingAllyIdx = -1;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            _returnToSkillAfterAllyCancel = false;
            _returnToItemAfterAllyCancel = false;

            if (_session == null || heroIndex < 0 || heroIndex >= _session.Heroes.Count)
            {
                if (_commandPanel != null) _commandPanel.SetActive(false);
                if (_detailStrip != null) _detailStrip.SetActive(false);
                RefreshDeviceHintVisuals();
                return;
            }

            var hero = _session.Heroes[heroIndex];
            if (_commandPanel != null) _commandPanel.SetActive(true);
            SetCommandPanelExpanded(false);
            if (_mainCmdList != null) _mainCmdList.SetActive(true);
            if (_skillDrawer != null) _skillDrawer.SetActive(false);
            if (_itemDrawer != null) _itemDrawer.SetActive(false);
            if (_commandTitle != null) _commandTitle.text = hero.Name;
            if (_commandBreadcrumb != null) _commandBreadcrumb.text = "指令";

            if (_mainCmdRows.Count >= 4)
            {
                _mainCmdRows[3].Enabled = canRun;
                _mainCmdRows[3].DisabledReason = canRun ? "" : "本场战斗无法逃跑（Boss / 剧情战）";
                if (_mainCmdRows[3].DisabledTag != null) _mainCmdRows[3].DisabledTag.SetActive(!canRun);
            }
            if (_runBtn != null) _runBtn.interactable = true; // Keep focusable so disabled reason explains clearly

            PopulateSkillDrawer(hero);
            PopulateItemDrawer();

            // Restore 1:1 original per-hero cursor memory (j.java:452-476)
            _mainCursorIdx = _cursorMemory != null
                ? _cursorMemory.GetMainCommandIndex(hero.ActorId, canRun)
                : 0;
            RefreshMainCommandVisuals();
            UpdateHeroCardHighlights();
            UpdateEnemyPlateHighlights();
            RefreshTurnOrder();
            RefreshDeviceHintVisuals();
        }

        public void EnterAllyTargetSelection(bool deadOnly, string promptText, Action<int> onPicked, Action onCancelled)
        {
            _returnToSkillAfterAllyCancel = IsSkillDrawerOpen;
            _returnToItemAfterAllyCancel = IsItemDrawerOpen;
            _pickingAlly = true;
            _allyDeadOnly = deadOnly;
            _onAllyPicked = onPicked;
            _onAllyCancelled = onCancelled;
            _touchPendingAllyIdx = -1;

            if (_commandPanel != null) _commandPanel.SetActive(false);
            if (_detailStrip != null) _detailStrip.SetActive(false);

            // Pick initial focused eligible ally using per-hero memory or smart lowest-HP / first-dead default
            _focusedAllyIdx = ResolveInitialAllyFocus(deadOnly);
            if (_touchPendingAllyIdx < 0 && ActiveInputMode == BattleInputMode.Touch)
                _touchPendingAllyIdx = -1;

            if (_calloutBanner != null && _calloutText != null)
            {
                _calloutText.text = string.IsNullOrEmpty(promptText)
                    ? BuildAllyPickPrompt(deadOnly)
                    : promptText;
                _calloutBanner.SetActive(true);
                _calloutTimer = 999f;
            }
            UpdateHeroCardHighlights();
            UpdateTurnOrderTargetHighlight();
            RefreshDeviceHintVisuals();
        }

        private string BuildAllyPickPrompt(bool deadOnly)
        {
            string basePrompt = deadOnly ? "选择复活目标" : "选择队友目标";
            return ActiveInputMode switch
            {
                BattleInputMode.Gamepad => $"{basePrompt}（✚ 切换 · [A] 确认 · [B] 返回）",
                BattleInputMode.Touch => $"{basePrompt}（点击队友卡片预览，再次点击确认）",
                _ => $"{basePrompt}（←→/点击选择 · Enter 确认 · Esc/右键返回）",
            };
        }

        private int ResolveInitialAllyFocus(bool deadOnly)
        {
            if (_session == null || _session.Heroes.Count == 0) return -1;
            var eligible = new bool[_session.Heroes.Count];
            int smartFallback = -1;
            float lowestHpRatio = 2f;
            for (int i = 0; i < _session.Heroes.Count; i++)
            {
                var h = _session.Heroes[i];
                bool ok = deadOnly ? !h.IsAlive : h.IsAlive;
                eligible[i] = ok;
                if (!ok) continue;
                if (deadOnly)
                {
                    if (smartFallback < 0) smartFallback = i;
                }
                else
                {
                    float r = h.MaxHp > 0 ? (float)h.Hp / h.MaxHp : 1f;
                    if (r < lowestHpRatio) { lowestHpRatio = r; smartFallback = i; }
                }
            }

            if (_cursorMemory != null && _activeHeroIdx >= 0 && _activeHeroIdx < _session.Heroes.Count)
            {
                int actorId = _session.Heroes[_activeHeroIdx].ActorId;
                return _cursorMemory.ResolveAllyTarget(actorId, eligible, smartFallback);
            }
            return smartFallback;
        }

        public void CloseSubMenus()
        {
            CancelCurrentLayer(returnToParentDrawer: false);
        }

        public bool CancelCurrentLayer(bool returnToParentDrawer = true)
        {
            if (_pickingAlly)
            {
                var cancel = _onAllyCancelled;
                bool backSkill = returnToParentDrawer && _returnToSkillAfterAllyCancel;
                bool backItem = returnToParentDrawer && _returnToItemAfterAllyCancel;
                _pickingAlly = false;
                _focusedAllyIdx = -1;
                _touchPendingAllyIdx = -1;
                _onAllyPicked = null;
                _onAllyCancelled = null;
                if (_calloutBanner != null) _calloutBanner.SetActive(false);
                _calloutTimer = 0f;
                if (_commandPanel != null) _commandPanel.SetActive(true);
                if (backSkill)
                {
                    SetCommandPanelExpanded(true);
                    if (_mainCmdList != null) _mainCmdList.SetActive(false);
                    if (_itemDrawer != null) _itemDrawer.SetActive(false);
                    if (_skillDrawer != null) _skillDrawer.SetActive(true);
                    if (_commandBreadcrumb != null) _commandBreadcrumb.text = "魔法";
                    RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
                }
                else if (backItem)
                {
                    SetCommandPanelExpanded(true);
                    if (_mainCmdList != null) _mainCmdList.SetActive(false);
                    if (_skillDrawer != null) _skillDrawer.SetActive(false);
                    if (_itemDrawer != null) _itemDrawer.SetActive(true);
                    if (_commandBreadcrumb != null) _commandBreadcrumb.text = "物品";
                    RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
                }
                else
                {
                    SetCommandPanelExpanded(false);
                    if (_skillDrawer != null) _skillDrawer.SetActive(false);
                    if (_itemDrawer != null) _itemDrawer.SetActive(false);
                    if (_mainCmdList != null) _mainCmdList.SetActive(true);
                    if (_commandBreadcrumb != null) _commandBreadcrumb.text = "指令";
                    RefreshMainCommandVisuals();
                }
                UpdateHeroCardHighlights();
                UpdateTurnOrderTargetHighlight();
                RefreshDeviceHintVisuals();
                cancel?.Invoke();
                return true;
            }

            if (IsSkillDrawerOpen || IsItemDrawerOpen)
            {
                if (_skillDrawer != null) _skillDrawer.SetActive(false);
                if (_itemDrawer != null) _itemDrawer.SetActive(false);
                if (_mainCmdList != null) _mainCmdList.SetActive(true);
                SetCommandPanelExpanded(false);
                if (_commandBreadcrumb != null) _commandBreadcrumb.text = "指令";
                RefreshMainCommandVisuals();
                RefreshDeviceHintVisuals();
                return true;
            }
            return false;
        }

        public void OpenSkillDrawer()
        {
            if (_session == null || _activeHeroIdx < 0 || _activeHeroIdx >= _session.Heroes.Count) return;
            var hero = _session.Heroes[_activeHeroIdx];
            _cursorMemory?.RecordMainCommand(hero.ActorId, 1);
            _mainCursorIdx = 1;
            PopulateSkillDrawer(hero);

            if (_mainCmdList != null) _mainCmdList.SetActive(false);
            if (_itemDrawer != null) _itemDrawer.SetActive(false);
            SetCommandPanelExpanded(true);
            if (_commandBreadcrumb != null) _commandBreadcrumb.text = "魔法";
            if (_skillDrawer != null)
            {
                _skillDrawer.SetActive(true);
                var ids = _skillRows.Select(r => r.EntityId).ToList();
                _drawerCursorIdx = _cursorMemory != null && ids.Count > 0
                    ? _cursorMemory.ResolveSkillIndex(hero.ActorId, ids)
                    : 0;
                if (_skillListContainer is RectTransform crt) LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
                RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
            }
            RefreshDeviceHintVisuals();
        }

        public void OpenItemDrawer()
        {
            if (_session == null || _activeHeroIdx < 0 || _activeHeroIdx >= _session.Heroes.Count) return;
            var hero = _session.Heroes[_activeHeroIdx];
            _cursorMemory?.RecordMainCommand(hero.ActorId, 2);
            _mainCursorIdx = 2;
            PopulateItemDrawer();

            if (_mainCmdList != null) _mainCmdList.SetActive(false);
            if (_skillDrawer != null) _skillDrawer.SetActive(false);
            SetCommandPanelExpanded(true);
            if (_commandBreadcrumb != null) _commandBreadcrumb.text = "物品";
            if (_itemDrawer != null)
            {
                _itemDrawer.SetActive(true);
                var ids = _itemRows.Select(r => r.EntityId).ToList();
                _drawerCursorIdx = _cursorMemory != null && ids.Count > 0
                    ? _cursorMemory.ResolveItemIndex(hero.ActorId, ids)
                    : 0;
                if (_itemListContainer is RectTransform crt) LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
                RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
            }
            RefreshDeviceHintVisuals();
        }

        public void MoveCursorVertical(int delta)
        {
            if (delta == 0) return;

            if (_pickingAlly)
            {
                CycleFocusedAlly(delta);
                return;
            }

            if (IsSkillDrawerOpen)
            {
                if (_skillRows.Count == 0) return;
                int next = (_drawerCursorIdx + delta + _skillRows.Count * 4) % _skillRows.Count;
                if (next != _drawerCursorIdx)
                {
                    _drawerCursorIdx = next;
                    RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
                    OnUiCursorMoved?.Invoke();
                }
                return;
            }

            if (IsItemDrawerOpen)
            {
                if (_itemRows.Count == 0) return;
                int next = (_drawerCursorIdx + delta + _itemRows.Count * 4) % _itemRows.Count;
                if (next != _drawerCursorIdx)
                {
                    _drawerCursorIdx = next;
                    RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
                    OnUiCursorMoved?.Invoke();
                }
                return;
            }

            if (_commandPanel != null && _commandPanel.activeSelf && _mainCmdRows.Count > 0)
            {
                int next = (_mainCursorIdx + delta + _mainCmdRows.Count * 4) % _mainCmdRows.Count;
                if (next != _mainCursorIdx)
                {
                    _mainCursorIdx = next;
                    RefreshMainCommandVisuals();
                    OnMainCommandFocused?.Invoke(_mainCursorIdx);
                    OnUiCursorMoved?.Invoke();
                }
            }
        }

        public bool MoveCursorHorizontal(int delta)
        {
            if (delta == 0) return false;
            if (_pickingAlly)
            {
                CycleFocusedAlly(delta);
                return true;
            }
            // In Main Command or Skill Drawer (when targeting an enemy skill), let presenter cycle Enemy Target
            return false;
        }

        public void SelectMainCommandCursor(int index)
        {
            if (_mainCmdRows.Count == 0) return;
            int clamped = Mathf.Clamp(index, 0, _mainCmdRows.Count - 1);
            if (_mainCursorIdx == clamped) return;
            _mainCursorIdx = clamped;
            RefreshMainCommandVisuals();
            OnMainCommandFocused?.Invoke(_mainCursorIdx);
        }

        public void ConfirmFocusedSelection()
        {
            if (_pickingAlly)
            {
                if (_focusedAllyIdx >= 0) ConfirmAllySelection(_focusedAllyIdx);
                return;
            }

            if (IsSkillDrawerOpen)
            {
                if (_drawerCursorIdx >= 0 && _drawerCursorIdx < _skillRows.Count)
                    ActivateDrawerRow(_skillRows[_drawerCursorIdx]);
                return;
            }

            if (IsItemDrawerOpen)
            {
                if (_drawerCursorIdx >= 0 && _drawerCursorIdx < _itemRows.Count)
                    ActivateDrawerRow(_itemRows[_drawerCursorIdx]);
                return;
            }

            if (_commandPanel != null && _commandPanel.activeSelf)
            {
                ActivateMainCommand(_mainCursorIdx);
            }
        }

        private void ActivateMainCommand(int idx)
        {
            if (idx < 0 || idx >= _mainCmdRows.Count) return;
            var row = _mainCmdRows[idx];
            if (!row.Enabled)
            {
                OnUiCancelFeedback?.Invoke();
                ShowActionCallout(string.IsNullOrEmpty(row.DisabledReason) ? "当前无法执行该指令" : row.DisabledReason, 1.25f);
                return;
            }

            if (_session != null && _activeHeroIdx >= 0 && _activeHeroIdx < _session.Heroes.Count)
                _cursorMemory?.RecordMainCommand(_session.Heroes[_activeHeroIdx].ActorId, idx);

            switch (idx)
            {
                case 0: OnAttackClicked?.Invoke(); break;
                case 1: OpenSkillDrawer(); break;
                case 2: OpenItemDrawer(); break;
                case 3: OnRunClicked?.Invoke(); break;
            }
        }

        private void ActivateDrawerRow(DrawerRowEntry row)
        {
            if (row == null) return;
            if (!row.Enabled)
            {
                OnUiCancelFeedback?.Invoke();
                ShowActionCallout(string.IsNullOrEmpty(row.DisabledReason) ? "当前无法使用" : row.DisabledReason, 1.3f);
                return;
            }

            if (_session != null && _activeHeroIdx >= 0 && _activeHeroIdx < _session.Heroes.Count)
            {
                int actorId = _session.Heroes[_activeHeroIdx].ActorId;
                if (row.IsSkill) _cursorMemory?.RecordSkillSelection(actorId, row.Index, row.EntityId);
                else _cursorMemory?.RecordItemSelection(actorId, row.Index, row.EntityId);
            }

            if (row.IsSkill) OnSkillClicked?.Invoke(row.EntityId);
            else OnItemClicked?.Invoke(row.EntityId);
        }

        private void CycleFocusedAlly(int dir)
        {
            if (_session == null || _session.Heroes.Count == 0) return;
            int n = _session.Heroes.Count;
            int start = _focusedAllyIdx >= 0 ? _focusedAllyIdx : 0;
            for (int step = 1; step <= n; step++)
            {
                int cand = (start + dir * step + n * 4) % n;
                var h = _session.Heroes[cand];
                bool eligible = _allyDeadOnly ? !h.IsAlive : h.IsAlive;
                if (eligible)
                {
                    if (_focusedAllyIdx != cand)
                    {
                        _focusedAllyIdx = cand;
                        _touchPendingAllyIdx = -1;
                        UpdateHeroCardHighlights();
                        UpdateTurnOrderTargetHighlight();
                        OnUiCursorMoved?.Invoke();
                    }
                    return;
                }
            }
        }

        public void HideCommandDeckForPlayback(int actingHeroIndex = -1)
        {
            _activeHeroIdx = actingHeroIndex;
            _pickingAlly = false;
            _focusedAllyIdx = -1;
            _touchPendingAllyIdx = -1;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            if (_commandPanel != null) _commandPanel.SetActive(false);
            if (_detailStrip != null) _detailStrip.SetActive(false);
            UpdateHeroCardHighlights();
            UpdateTurnOrderTargetHighlight();
            RefreshDeviceHintVisuals();
        }

        public void SetSelectedEnemy(int enemyIndex)
        {
            _selectedEnemyIdx = enemyIndex;
            UpdateEnemyPlateHighlights();
            UpdateTurnOrderTargetHighlight();
        }

        public void ShowActionCallout(string text, float duration = 1.0f)
        {
            if (_calloutBanner == null || _calloutText == null) return;
            _calloutText.text = text;
            _calloutBanner.SetActive(true);
            _calloutTimer = duration;
        }

        public void UpdateCombatantHpMp(bool isPlayer, int index, int hp, int mp = -1)
        {
            if (_session == null) return;
            if (isPlayer)
            {
                if (index < 0 || index >= _heroCards.Count || index >= _session.Heroes.Count) return;
                var hc = _heroCards[index];
                var h = _session.Heroes[index];
                if (hp >= 0) hc.DisplayedHp = Mathf.Clamp(hp, 0, h.MaxHp);
                if (mp >= 0) hc.DisplayedMp = Mathf.Clamp(mp, 0, h.MaxMp);
                RefreshHeroCardBars(hc, h, snapTrail: false);
            }
            else
            {
                if (index < 0 || index >= _enemyPlates.Count || index >= _session.Enemies.Count) return;
                var ep = _enemyPlates[index];
                var e = _session.Enemies[index];
                if (hp >= 0) ep.DisplayedHp = Mathf.Clamp(hp, 0, e.MaxHp);
                RefreshEnemyPlateBars(ep, e, snapTrail: false);
            }
        }

        public void SyncAllStatsFromSession()
        {
            if (_session == null) return;
            for (int i = 0; i < _session.Heroes.Count && i < _heroCards.Count; i++)
            {
                _heroCards[i].DisplayedHp = _session.Heroes[i].Hp;
                _heroCards[i].DisplayedMp = _session.Heroes[i].Mp;
                RefreshHeroCardBars(_heroCards[i], _session.Heroes[i], snapTrail: false);
            }
            for (int i = 0; i < _session.Enemies.Count && i < _enemyPlates.Count; i++)
            {
                _enemyPlates[i].DisplayedHp = _session.Enemies[i].Hp;
                RefreshEnemyPlateBars(_enemyPlates[i], _session.Enemies[i], snapTrail: false);
            }
            RefreshTurnOrder();
        }

        public void SetLogLines(IEnumerable<string> lines)
        {
            // Minimal cinema HUD: action callouts live in the sleek top banner so center stage stays 100% open.
        }

        public void SpawnDamagePopup(Vector3 worldPos, string text, Color color, bool isBig)
        {
            if (_overlayLayer == null) return;
            var go = new GameObject("DmgPopup");
            go.transform.SetParent(_overlayLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(280, 68);

            var lbl = go.AddComponent<Text>();
            lbl.font = _font;
            lbl.text = text;
            lbl.fontSize = isBig ? 46 : 34;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = color;
            lbl.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.02f, 0.06f, 0.98f);
            outline.effectDistance = new Vector2(2.6f, -2.6f);

            _popups.Add(new FloatingPopup
            {
                Rect = rt,
                Label = lbl,
                WorldAnchor = worldPos + new Vector3((UnityEngine.Random.value - 0.5f) * 0.30f, 0.15f, 0f),
                Age = 0f,
                Lifetime = isBig ? 1.15f : 0.92f,
                BaseScale = isBig ? 1.24f : 1.0f,
                BaseColor = color,
            });
        }

        public void SetOutcomeVisible(bool visible, string title, string body)
        {
            if (_outcomeBackdrop == null || _outcomePanel == null) return;
            _outcomeBackdrop.SetActive(visible);
            _outcomePanel.SetActive(visible);
            _victoryAnimActive = false;
            if (visible)
            {
                if (_commandPanel != null) _commandPanel.SetActive(false);
                if (_detailStrip != null) _detailStrip.SetActive(false);
                if (_victoryRichRoot != null) _victoryRichRoot.SetActive(false);
                if (_outcomeBody != null)
                {
                    _outcomeBody.gameObject.SetActive(true);
                    _outcomeBody.text = body;
                }
                if (_outcomeTitle != null) _outcomeTitle.text = title;
                SetRect(_outcomePanelRect, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 700, 320, 0, 0);
                RefreshDeviceHintVisuals();
            }
        }

        /// <summary>
        /// Cinema JRPG Victory & Level-Up Celebration Panel driven directly by #46 HeroLevelUpDelta:
        /// animated EXP bar growth, Gold & loot drop cards, per-stat level-up deltas, and learned-skill badges.
        /// </summary>
        public void SetVictoryOutcome(
            BattleReward reward,
            BattleSession session,
            ContentDatabase db,
            IReadOnlyDictionary<int, int> preBattleExp,
            IReadOnlyDictionary<int, int> preBattleLevel)
        {
            if (_outcomeBackdrop == null || _outcomePanel == null || _victoryRichRoot == null)
            {
                SetOutcomeVisible(true, "✦ 战斗胜利 ✦", $"获得经验值 +{reward?.TotalExp ?? 0} EXP\n获得银币 +{reward?.TotalGold ?? 0} G");
                return;
            }

            if (_commandPanel != null) _commandPanel.SetActive(false);
            if (_detailStrip != null) _detailStrip.SetActive(false);
            _outcomeBackdrop.SetActive(true);
            _outcomePanel.SetActive(true);
            if (_outcomeTitle != null) _outcomeTitle.text = "✦   战 斗 胜 利   ✦";
            if (_outcomeBody != null) _outcomeBody.gameObject.SetActive(false);
            _victoryRichRoot.SetActive(true);

            int heroCount = session != null ? session.Heroes.Count : 0;
            bool hasDrops = reward != null && reward.DroppedItemIds != null && reward.DroppedItemIds.Count > 0;
            float panelH = Mathf.Clamp(236f + Mathf.Max(1, heroCount) * 90f + (hasDrops ? 46f : 0f), 400f, 670f);
            float panelW = 940f;
            SetRect(_outcomePanelRect, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, panelW, panelH, 0, 0);

            if (_victoryHeroesContainer is RectTransform vhRt)
                StretchFull(vhRt, 0, 0, hasDrops ? 96f : 56f, 0);

            // Clear active turn crown on background party cards while celebrating victory
            _activeHeroIdx = -1;
            UpdateHeroCardHighlights();

            _victoryTargetExp = reward?.TotalExp ?? 0;
            _victoryTargetGold = reward?.TotalGold ?? 0;
            if (_victoryExpValText != null) _victoryExpValText.text = "+0 EXP";
            if (_victoryGoldValText != null) _victoryGoldValText.text = "+0 G";

            // Loot drop chips
            if (_victoryDropsContainer != null)
            {
                for (int i = _victoryDropsContainer.childCount - 1; i >= 0; i--)
                    Destroy(_victoryDropsContainer.GetChild(i).gameObject);
            }
            if (_victoryDropsRow != null) _victoryDropsRow.SetActive(hasDrops);
            if (hasDrops && _victoryDropsContainer != null)
            {
                var grouped = new Dictionary<int, int>();
                foreach (int itemId in reward.DroppedItemIds)
                {
                    grouped.TryGetValue(itemId, out int c);
                    grouped[itemId] = c + 1;
                }
                foreach (var kv in grouped)
                {
                    string itemName = db?.GetItem(kv.Key)?.Name ?? $"物品#{kv.Key}";
                    string chipTxt = kv.Value > 1 ? $"◆ {itemName} ×{kv.Value}" : $"◆ {itemName}";
                    var chip = MakePillBadge($"Loot_{kv.Key}", _victoryDropsContainer, chipTxt, 16, GoldLight, new Color(0.24f, 0.19f, 0.08f, 0.92f));
                    var le = chip.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = 32f;
                    le.minWidth = Mathf.Clamp(chipTxt.Length * 18f + 22f, 112f, 240f);
                }
            }

            // Party EXP + HeroLevelUpDelta cards
            _victoryAnimRows.Clear();
            if (_victoryHeroesContainer != null)
            {
                for (int i = _victoryHeroesContainer.childCount - 1; i >= 0; i--)
                    Destroy(_victoryHeroesContainer.GetChild(i).gameObject);
            }

            var deltaByHeroIdx = new Dictionary<int, HeroLevelUpDelta>();
            if (reward?.LevelUpDeltas != null)
            {
                foreach (var d in reward.LevelUpDeltas)
                    deltaByHeroIdx[d.HeroIndex] = d;
            }

            int maxLv = db?.Rules != null ? db.Rules.MaxLevel : 28;
            if (session != null && _victoryHeroesContainer != null)
            {
                for (int i = 0; i < session.Heroes.Count; i++)
                {
                    var h = session.Heroes[i];
                    var pm = h.SourceHero;
                    deltaByHeroIdx.TryGetValue(i, out var delta);

                    int lvAfter = pm != null ? pm.Level : 1;
                    int lvBefore = delta != null ? delta.LevelBefore : (preBattleLevel != null && preBattleLevel.TryGetValue(h.ActorId, out int pl) ? pl : lvAfter);
                    int expAfter = pm != null ? pm.Exp : 0;
                    int expBefore = preBattleExp != null && preBattleExp.TryGetValue(h.ActorId, out int pe) ? pe : Mathf.Max(0, expAfter - _victoryTargetExp);
                    int needBefore = lvBefore < maxLv ? Mathf.Max(1, BattleCalculator.ExpNeededForNextLevel(lvBefore, db?.GrowthProfiles)) : 1;
                    int needAfter = lvAfter < maxLv ? Mathf.Max(1, BattleCalculator.ExpNeededForNextLevel(lvAfter, db?.GrowthProfiles)) : 1;

                    float startRatio = lvBefore >= maxLv ? 1f : Mathf.Clamp01((float)expBefore / needBefore);
                    float endRatio = lvAfter >= maxLv ? 1f : Mathf.Clamp01((float)expAfter / needAfter);

                    var rowGo = new GameObject($"VictoryHero_{i}");
                    rowGo.transform.SetParent(_victoryHeroesContainer, false);
                    var rowBg = rowGo.AddComponent<Image>();
                    rowBg.sprite = delta != null ? JRPGUiArt.BattleHeroCardActive : JRPGUiArt.BattleHeroCardIdle;
                    rowBg.type = Image.Type.Sliced;
                    var le = rowGo.AddComponent<LayoutElement>();
                    le.preferredHeight = delta != null ? 88f : 74f;
                    le.flexibleWidth = 1f;

                    // 512x512 HD Cel Portrait
                    var portWell = new GameObject("PortWell").AddComponent<Image>();
                    portWell.transform.SetParent(rowGo.transform, false);
                    portWell.sprite = JRPGUiArt.BattlePortraitBacking;
                    portWell.type = Image.Type.Sliced;
                    SetRect(portWell.rectTransform, 0, 0.5f, 0, 0.5f, 12, 0, 58, 62, 0, 0);
                    portWell.gameObject.AddComponent<RectMask2D>();
                    var raw = new GameObject("Portrait").AddComponent<RawImage>();
                    raw.transform.SetParent(portWell.transform, false);
                    StretchFull(raw.rectTransform, 2, 2, 2, 2);
                    raw.texture = LoadHeroAvatar(h.ActorId, out Rect uv, headCrop: true);
                    raw.uvRect = uv;

                    // Name & Level (or Level-Up transition)
                    string lvStr = delta != null
                        ? $"Lv.{delta.LevelBefore} → Lv.{delta.LevelAfter}  ▲ LEVEL UP!"
                        : $"Lv.{lvAfter}";
                    var nameTxt = MakeText("Name", rowGo.transform, h.Name, 20, TextAnchor.MiddleLeft, TextWarm, false);
                    AddShadow(nameTxt.gameObject);
                    SetRect(nameTxt.rectTransform, 0, 1, 0, 1, 82, 0, 110, 28, 0, -8);

                    var lvTxt = MakeText("Level", rowGo.transform, lvStr, 17, TextAnchor.MiddleLeft, delta != null ? GoldLight : TextMuted, delta != null);
                    AddShadow(lvTxt.gameObject);
                    SetRect(lvTxt.rectTransform, 0, 1, 0, 1, 186, 0, 290, 28, 0, -8);

                    // EXP Progress Bar (Right top)
                    var expLbl = MakeText("ExpTxt", rowGo.transform, lvAfter >= maxLv ? "MAX" : $"EXP {expBefore}/{needBefore}", 14, TextAnchor.MiddleRight, TextMuted, false);
                    SetRect(expLbl.rectTransform, 1, 1, 1, 1, -16, 0, 190, 22, 0, -10);

                    var expTrack = MakeSlicedImage("ExpTrack", rowGo.transform, JRPGUiArt.BarTrack, new Color(0.08f, 0.14f, 0.22f, 0.94f));
                    SetRect(expTrack.rectTransform, 0, 1, 1, 1, 82, -16, 0, 10, 0, -40);
                    var expFill = MakeSlicedImage("ExpFill", expTrack.transform, JRPGUiArt.BarFill, delta != null ? GoldLight : JRPGUiArt.CinemaExpFill);
                    StretchFull(expFill.rectTransform, 1, 1, 1, 1);
                    expFill.rectTransform.anchorMax = new Vector2(startRatio, 1f);

                    GameObject lvUpGroup = null;
                    if (delta != null)
                    {
                        lvUpGroup = new GameObject("DeltaStrip");
                        lvUpGroup.transform.SetParent(rowGo.transform, false);
                        SetRect(lvUpGroup.AddComponent<RectTransform>(), 0, 0, 1, 0, 82, -16, 0, 28, 6, 0);

                        var parts = new List<string>();
                        if (delta.MaxHpAfter > delta.MaxHpBefore) parts.Add($"HP +{delta.MaxHpAfter - delta.MaxHpBefore}");
                        if (delta.MaxMpAfter > delta.MaxMpBefore) parts.Add($"MP +{delta.MaxMpAfter - delta.MaxMpBefore}");
                        if (delta.AtkAfter > delta.AtkBefore) parts.Add($"攻 +{delta.AtkAfter - delta.AtkBefore}");
                        if (delta.DefAfter > delta.DefBefore) parts.Add($"防 +{delta.DefAfter - delta.DefBefore}");
                        if (delta.SpdAfter > delta.SpdBefore) parts.Add($"速 +{delta.SpdAfter - delta.SpdBefore}");
                        if (delta.WasRevivedByLevelUp) parts.Add("✦ 复苏");

                        var deltaTxt = MakeText("StatsDelta", lvUpGroup.transform, string.Join("  ·  ", parts), 15, TextAnchor.MiddleLeft, HealText, false, bestFit: true, minBestFit: 12);
                        AddShadow(deltaTxt.gameObject);
                        SetRect(deltaTxt.rectTransform, 0, 0, 1, 1, 0, delta.LearnedSkillNames.Count > 0 ? -248 : 0, 0, 0, 0, 0);

                        if (delta.LearnedSkillNames.Count > 0)
                        {
                            string skLabel = $"✦ 新习得：{string.Join(" / ", delta.LearnedSkillNames)}";
                            var skBadge = MakePillBadge("LearnedSkillBadge", lvUpGroup.transform, skLabel, 14, GoldLight, new Color(0.32f, 0.22f, 0.06f, 0.96f));
                            SetRect(skBadge.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 240, 24, 0, 0);
                        }
                    }

                    _victoryAnimRows.Add(new VictoryHeroAnimRow
                    {
                        ExpFill = expFill,
                        ExpText = expLbl,
                        LevelUpGroup = lvUpGroup,
                        StartRatio = startRatio,
                        EndRatio = endRatio,
                        LeveledUp = delta != null,
                        ExpBefore = expBefore,
                        ExpAfter = expAfter,
                        ExpNeedAfter = lvAfter >= maxLv ? 0 : needAfter,
                    });
                }
            }

            _victoryAnimElapsed = 0f;
            _victoryAnimActive = true;
            RefreshDeviceHintVisuals();
        }

        public void FastForwardVictoryAnimation()
        {
            if (!_victoryAnimActive) return;
            _victoryAnimElapsed = VictoryAnimDuration;
            UpdateVictoryAnimation(1f);
            _victoryAnimActive = false;
        }

        private void UpdateVictoryAnimation(float t)
        {
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            if (_victoryExpValText != null)
                _victoryExpValText.text = $"+{Mathf.RoundToInt(_victoryTargetExp * ease)} EXP";
            if (_victoryGoldValText != null)
                _victoryGoldValText.text = $"+{Mathf.RoundToInt(_victoryTargetGold * ease)} G";

            for (int i = 0; i < _victoryAnimRows.Count; i++)
            {
                var r = _victoryAnimRows[i];
                float ratio;
                if (r.LeveledUp)
                {
                    // Fill smoothly to 100% in first 60%, then wrap to post-level-up remainder
                    if (ease < 0.60f)
                        ratio = Mathf.Lerp(r.StartRatio, 1f, ease / 0.60f);
                    else
                        ratio = Mathf.Lerp(0f, r.EndRatio, (ease - 0.60f) / 0.40f);
                }
                else
                {
                    ratio = Mathf.Lerp(r.StartRatio, r.EndRatio, ease);
                }

                if (r.ExpFill != null)
                    r.ExpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
                if (r.ExpText != null && r.ExpNeedAfter > 0 && ease >= 0.99f)
                    r.ExpText.text = $"EXP {r.ExpAfter}/{r.ExpNeedAfter}";
                if (r.LevelUpGroup != null)
                    r.LevelUpGroup.SetActive(!r.LeveledUp || ease >= 0.55f);
            }
        }

        private void LateUpdate()
        {
            if (_root == null || !_root.activeSelf) return;

            float dt = Time.deltaTime;
            float unscaledDt = Time.unscaledDeltaTime;

            if (_calloutTimer > 0f)
            {
                _calloutTimer -= dt;
                if (_calloutTimer <= 0f && _calloutBanner != null) _calloutBanner.SetActive(false);
            }

            if (_victoryAnimActive)
            {
                _victoryAnimElapsed += unscaledDt;
                float u = Mathf.Clamp01(_victoryAnimElapsed / VictoryAnimDuration);
                UpdateVictoryAnimation(u);
                if (u >= 1f) _victoryAnimActive = false;
            }

            if (_ultimateTimer > 0f && _ultimateCutIn != null)
            {
                _ultimateTimer -= dt;
                float u = 1f - Mathf.Clamp01(_ultimateTimer / Mathf.Max(0.1f, _ultimateDuration));
                if (_ultimateCutInCg != null)
                {
                    float a = u < 0.14f ? u / 0.14f : (u > 0.76f ? (1f - u) / 0.24f : 1f);
                    _ultimateCutInCg.alpha = Mathf.Clamp01(a);
                }
                if (_ultimateTimer <= 0f) _ultimateCutIn.SetActive(false);
            }

            if (_impactFlashTimer > 0f && _impactFlashOverlay != null)
            {
                _impactFlashTimer -= dt;
                float u = Mathf.Clamp01(_impactFlashTimer / Mathf.Max(0.04f, _impactFlashDuration));
                _impactFlashOverlay.color = new Color(_impactFlashColor.r, _impactFlashColor.g, _impactFlashColor.b, 0.44f * u * u);
                if (_impactFlashTimer <= 0f) _impactFlashOverlay.gameObject.SetActive(false);
            }

            if (_curtainTimer > 0f && _encounterCurtainOverlay != null)
            {
                _curtainTimer -= dt;
                float t = 1f - Mathf.Clamp01(_curtainTimer / Mathf.Max(0.05f, _curtainDuration));
                if (_curtainFadeOut)
                {
                    float a = Mathf.SmoothStep(0f, 0.92f, t);
                    _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, a);
                }
                else
                {
                    if (t < 0.22f)
                    {
                        float f = t / 0.22f;
                        _encounterCurtainOverlay.color = Color.Lerp(new Color(1.0f, 0.96f, 0.86f, 0.80f), new Color(0.04f, 0.05f, 0.12f, 0.78f), f);
                    }
                    else
                    {
                        float f = (t - 0.22f) / 0.78f;
                        _encounterCurtainOverlay.color = new Color(0.04f, 0.05f, 0.12f, Mathf.Clamp01(0.78f * (1f - f * f)));
                    }
                    if (_curtainTimer <= 0f) _encounterCurtainOverlay.gameObject.SetActive(false);
                }
            }

            // Smooth hero card lift, HP damage trail, low-HP crimson pulse & ally cursor bob
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
            float cursorBob = Mathf.Sin(Time.unscaledTime * 6.0f) * 5f;
            for (int i = 0; i < _heroCards.Count; i++)
            {
                var hc = _heroCards[i];
                hc.CurrentLiftY = Mathf.Lerp(hc.CurrentLiftY, hc.TargetLiftY, Mathf.Clamp01(unscaledDt * 14f));
                if (hc.CardShiftRect != null)
                    hc.CardShiftRect.anchoredPosition = new Vector2(0f, hc.CurrentLiftY);

                if (hc.TrailHpRatio > hc.VisualHpRatio)
                {
                    hc.TrailHpRatio = Mathf.MoveTowards(hc.TrailHpRatio, hc.VisualHpRatio, dt * 0.55f);
                    if (hc.HpTrailFill != null) hc.HpTrailFill.rectTransform.anchorMax = new Vector2(hc.TrailHpRatio, 1f);
                }

                if (hc.IsDanger && !hc.IsDown && !hc.IsAllyFocused && hc.SlotFrame != null)
                {
                    hc.SlotFrame.color = Color.Lerp(new Color(0.92f, 0.74f, 0.76f, 1f), new Color(1.12f, 0.96f, 0.96f, 1f), pulse);
                }
                else if (hc.SlotFrame != null && hc.SlotFrame.color != Color.white)
                {
                    hc.SlotFrame.color = Color.white;
                }

                if (hc.AllyCursorArrow != null && hc.AllyCursorArrow.activeSelf)
                {
                    var rt = hc.AllyCursorArrow.GetComponent<RectTransform>();
                    if (rt != null) rt.anchoredPosition = new Vector2(0f, 18f + cursorBob);
                }
            }

            // Responsive party dock width clamping so narrow / notched screens never overlap expanded drawers
            UpdateResponsivePartyDockWidth();

            Camera cam = _stage != null ? _stage.BattleCamera : Camera.main;
            if (cam == null || _canvasRect == null) return;

            UpdateEnemyPlatesAndAntiOverlap(cam, dt, cursorBob);
            UpdateFloatingPopups(cam, dt);
        }

        private void UpdateResponsivePartyDockWidth()
        {
            if (_partyDockRect == null || _rootRect == null || _session == null) return;
            float availW = _rootRect.rect.width;
            if (availW <= 100f) return;

            int hCount = Mathf.Max(1, _session.Heroes.Count);
            float desiredW = hCount <= 1 ? 306f : (hCount == 2 ? 598f : (hCount == 3 ? 866f : 1120f));
            float leftReserve = (IsSkillDrawerOpen || IsItemDrawerOpen) ? 498f : 386f;
            float maxW = Mathf.Max(280f, availW - leftReserve - 32f);
            float finalW = Mathf.Min(desiredW, maxW);
            if (Mathf.Abs(_partyDockRect.sizeDelta.x - finalW) > 1f)
            {
                _partyDockRect.sizeDelta = new Vector2(finalW, _partyDockRect.sizeDelta.y);
            }
        }

        private void UpdateEnemyPlatesAndAntiOverlap(Camera cam, float dt, float bob)
        {
            if (_enemyPlates.Count == 0 || _stage == null) return;

            // Compute safe screen-space rect inside canvas (respecting SafeArea + bottom docks + top timeline)
            Rect normSafe = HD2DSafeAreaFitter.GetEffectiveNormalizedSafeArea();
            float cw = _canvasRect.rect.width;
            float ch = _canvasRect.rect.height;
            float safeMinX = (normSafe.xMin - 0.5f) * cw + 20f;
            float safeMaxX = (normSafe.xMax - 0.5f) * cw - 20f;
            float safeMaxY = (normSafe.yMax - 0.5f) * ch - 110f;
            float safeMinY = (normSafe.yMin - 0.5f) * ch + 216f;

            // Also keep enemy plates cleanly above the active left Command Panel (+ floating Detail Strip when open)
            bool avoidCmd = false;
            float cmdMinX = 0f, cmdMaxX = 0f, cmdTopY = safeMinY;
            if (_commandPanel != null && _commandPanel.activeInHierarchy && _commandPanelRect != null)
            {
                var corners = new Vector3[4];
                _commandPanelRect.GetWorldCorners(corners);
                Vector2 bl = _canvasRect.InverseTransformPoint(corners[0]);
                Vector2 tr = _canvasRect.InverseTransformPoint(corners[2]);
                cmdMinX = Mathf.Min(bl.x, tr.x);
                cmdMaxX = Mathf.Max(bl.x, tr.x);
                cmdTopY = Mathf.Max(bl.y, tr.y) + 12f;
                avoidCmd = true;

                if (_detailStrip != null && _detailStrip.activeInHierarchy && _detailStripRect != null)
                {
                    _detailStripRect.GetWorldCorners(corners);
                    Vector2 dbl = _canvasRect.InverseTransformPoint(corners[0]);
                    Vector2 dtr = _canvasRect.InverseTransformPoint(corners[2]);
                    cmdMinX = Mathf.Min(cmdMinX, Mathf.Min(dbl.x, dtr.x));
                    cmdMaxX = Mathf.Max(cmdMaxX, Mathf.Max(dbl.x, dtr.x));
                    cmdTopY = Mathf.Max(cmdTopY, Mathf.Max(dbl.y, dtr.y) + 12f);
                }
            }

            var aliveIndices = new List<int>(_enemyPlates.Count);
            var boxes = new List<BattlePlateLayoutSolver.PlateBox>(_enemyPlates.Count);

            for (int i = 0; i < _enemyPlates.Count; i++)
            {
                var ep = _enemyPlates[i];
                if (i >= _stage.EnemyViews.Count) continue;
                var view = _stage.EnemyViews[i];
                bool alive = ep.DisplayedHp > 0 && view.gameObject.activeSelf;
                ep.FootRect.gameObject.SetActive(alive);
                if (ep.BodyHitRect != null) ep.BodyHitRect.gameObject.SetActive(alive);
                ep.HeadCursorRect.gameObject.SetActive(alive && i == _selectedEnemyIdx && !_pickingAlly);
                if (!alive) continue;

                // Smooth enemy damage drain trail
                if (ep.TrailHpRatio > ep.VisualHpRatio)
                {
                    ep.TrailHpRatio = Mathf.MoveTowards(ep.TrailHpRatio, ep.VisualHpRatio, dt * 0.55f);
                    if (ep.HpTrailFill != null) ep.HpTrailFill.rectTransform.anchorMax = new Vector2(ep.TrailHpRatio, 1f);
                }

                bool hasFoot = WorldToCanvasPoint(cam, view.FootWorldPos + new Vector3(0f, -0.22f, 0f), out Vector2 footPt);
                bool hasHead = WorldToCanvasPoint(cam, view.TopWorldPos + new Vector3(0f, 0.34f, 0f), out Vector2 headPt);

                // Direct sprite click/tap hitbox over enemy body
                if (ep.BodyHitRect != null && hasFoot && hasHead)
                {
                    float bodyH = Mathf.Clamp(Mathf.Abs(headPt.y - footPt.y) + 26f, 110f, 340f);
                    float bodyW = Mathf.Clamp(bodyH * 0.78f, 96f, 240f);
                    ep.BodyHitRect.anchoredPosition = new Vector2(footPt.x, (footPt.y + headPt.y) * 0.5f);
                    ep.BodyHitRect.sizeDelta = new Vector2(bodyW, bodyH);
                }

                if (hasFoot)
                {
                    float w = ep.FootRect.sizeDelta.x;
                    float h = ep.FootRect.sizeDelta.y;
                    if (avoidCmd)
                    {
                        bool overlapsX = (footPt.x + w * 0.5f) > (cmdMinX - 10f) && (footPt.x - w * 0.5f) < (cmdMaxX + 10f);
                        float minYForCmd = cmdTopY + h * 0.5f;
                        if (overlapsX && footPt.y < minYForCmd) footPt.y = minYForCmd;
                    }
                    aliveIndices.Add(i);
                    boxes.Add(new BattlePlateLayoutSolver.PlateBox
                    {
                        X = footPt.x,
                        Y = footPt.y,
                        Width = w,
                        Height = h,
                        IsPriority = i == _selectedEnemyIdx,
                    });
                }

                if (i == _selectedEnemyIdx && !_pickingAlly && hasHead)
                {
                    ep.HeadCursorRect.anchoredPosition = headPt + new Vector2(0f, bob);
                }
            }

            if (boxes.Count > 0)
            {
                var arr = boxes.ToArray();
                BattlePlateLayoutSolver.ResolveOverlaps(arr, safeMinX, safeMaxX, safeMinY, safeMaxY, padding: 8f, iterations: 12);
                for (int k = 0; k < aliveIndices.Count; k++)
                {
                    var ep = _enemyPlates[aliveIndices[k]];
                    ep.FootRect.anchoredPosition = new Vector2(arr[k].X, arr[k].Y);
                }
            }
        }

        private void UpdateFloatingPopups(Camera cam, float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    Destroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }

                float u = p.Age / p.Lifetime;
                float bounceY = Mathf.Sin(Mathf.Clamp01(u * 2.2f) * Mathf.PI) * 0.45f + u * 0.85f;
                if (WorldToCanvasPoint(cam, p.WorldAnchor + new Vector3(0f, bounceY, 0f), out Vector2 pt))
                {
                    p.Rect.anchoredPosition = pt;
                }

                float scale = u < 0.16f ? Mathf.Lerp(0.45f, p.BaseScale * 1.18f, u / 0.16f) : Mathf.Lerp(p.BaseScale * 1.18f, p.BaseScale, (u - 0.16f) * 2.2f);
                p.Rect.localScale = Vector3.one * scale;
                Color c = p.BaseColor;
                c.a = u > 0.68f ? Mathf.Clamp01(1f - (u - 0.68f) / 0.32f) : 1f;
                p.Label.color = c;
            }
        }

        private bool WorldToCanvasPoint(Camera cam, Vector3 worldPos, out Vector2 canvasPoint)
        {
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f)
            {
                canvasPoint = Vector2.zero;
                return false;
            }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, null, out canvasPoint);
        }

        public void RefreshTurnOrder()
        {
            if (_session == null || _turnOrderContainer == null) return;
            if (_turnBadgeText != null) _turnBadgeText.text = $"第 {Mathf.Max(1, _session.TurnNumber)} 回合";

            for (int i = _turnOrderContainer.childCount - 1; i >= 0; i--)
                Destroy(_turnOrderContainer.GetChild(i).gameObject);
            _turnSlots.Clear();

            var order = _session.GetPredictedTurnOrderDetailed(7, out int currentRoundCount);
            bool hasRoundSplit = currentRoundCount > 0 && currentRoundCount < order.Count;

            for (int i = 0; i < order.Count; i++)
            {
                // Explicit "下回合 ▸" visual round-boundary divider between current round & next round!
                if (hasRoundSplit && i == currentRoundCount)
                {
                    BuildTurnRoundDivider();
                }

                var c = order[i];
                bool isCurrentRound = i < currentRoundCount || currentRoundCount == 0;
                bool isActive = isCurrentRound && c.IsPlayer && c.Index == _activeHeroIdx && i == 0;
                float slotSize = isActive ? 74f : (isCurrentRound ? 62f : 54f);

                var slot = new GameObject($"DiamondTurn_{i}");
                slot.transform.SetParent(_turnOrderContainer, false);
                var slotRt = slot.AddComponent<RectTransform>();
                slotRt.sizeDelta = new Vector2(slotSize, slotSize);
                var le = slot.AddComponent<LayoutElement>();
                le.minWidth = slotSize;
                le.minHeight = slotSize;
                le.preferredWidth = slotSize;
                le.preferredHeight = slotSize;

                // Click enemy diamond to directly target that enemy!
                if (!c.IsPlayer)
                {
                    int enemyIdx = c.Index;
                    var hitBtn = slot.AddComponent<Button>();
                    hitBtn.transition = Selectable.Transition.None;
                    hitBtn.onClick.AddListener(() => OnEnemyTargetSelected?.Invoke(enemyIdx));
                }

                var maskGo = new GameObject("DiamondMask");
                maskGo.transform.SetParent(slot.transform, false);
                StretchFull(maskGo.AddComponent<RectTransform>(), 3, 3, 3, 3);
                var maskImg = maskGo.AddComponent<Image>();
                maskImg.sprite = JRPGUiArt.DiamondMask;
                maskImg.color = c.IsPlayer
                    ? (isCurrentRound ? new Color(0.11f, 0.17f, 0.34f, 0.96f) : new Color(0.08f, 0.12f, 0.24f, 0.84f))
                    : (isCurrentRound ? new Color(0.28f, 0.10f, 0.16f, 0.96f) : new Color(0.18f, 0.08f, 0.12f, 0.84f));
                var mask = maskGo.AddComponent<Mask>();
                mask.showMaskGraphic = true;

                var raw = new GameObject("Icon").AddComponent<RawImage>();
                raw.transform.SetParent(maskGo.transform, false);
                if (c.IsPlayer)
                {
                    raw.texture = LoadHeroAvatar(c.ActorId, out Rect uv, headCrop: true);
                    raw.uvRect = uv;
                }
                else
                {
                    raw.texture = LoadEnemyIcon(c.ActorId, out Rect enemyUv);
                    raw.uvRect = enemyUv;
                }
                raw.color = isCurrentRound ? Color.white : new Color(0.84f, 0.88f, 0.96f, 0.84f);
                StretchFull(raw.rectTransform, 8, 8, 7, 9);

                var rimGo = new GameObject("DiamondRim");
                rimGo.transform.SetParent(slot.transform, false);
                StretchFull(rimGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
                var rimImg = rimGo.AddComponent<Image>();
                rimImg.raycastTarget = false;

                // Small target-link indicator badge at bottom vertex of diamond
                var tgtMarker = new GameObject("TargetLinkMarker");
                tgtMarker.transform.SetParent(slot.transform, false);
                var tmImg = tgtMarker.AddComponent<Image>();
                tmImg.sprite = JRPGUiArt.GoldCursorDiamond;
                tmImg.color = new Color(1.0f, 0.42f, 0.34f, 1f);
                tmImg.raycastTarget = false;
                SetRect(tmImg.rectTransform, 0.5f, 0f, 0.5f, 0f, 0, 0, 14, 14, -5, 0);
                tgtMarker.SetActive(false);

                _turnSlots.Add(new TurnSlotEntry
                {
                    IsPlayer = c.IsPlayer,
                    Index = c.Index,
                    IsCurrentRound = isCurrentRound,
                    IsActive = isActive,
                    RimImage = rimImg,
                    TargetMarker = tgtMarker,
                });
            }

            UpdateTurnOrderTargetHighlight();
        }

        private void BuildTurnRoundDivider()
        {
            var divGo = new GameObject("NextRoundDivider");
            divGo.transform.SetParent(_turnOrderContainer, false);
            var le = divGo.AddComponent<LayoutElement>();
            le.minWidth = 54f;
            le.preferredWidth = 54f;
            le.preferredHeight = 52f;

            var line = new GameObject("GoldBar").AddComponent<Image>();
            line.transform.SetParent(divGo.transform, false);
            line.color = new Color(0.95f, 0.82f, 0.45f, 0.72f);
            line.raycastTarget = false;
            SetRect(line.rectTransform, 0f, 0.5f, 0f, 0.5f, 4, 0, 2, 42, 0, 0);

            var pill = MakePillBadge("NextRoundTag", divGo.transform, "下回合", 12, GoldLight, new Color(0.08f, 0.11f, 0.22f, 0.88f));
            SetRect(pill.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 4, 0, 46, 24, 0, 0);
        }

        private void UpdateTurnOrderTargetHighlight()
        {
            int targetEnemy = _hoveredEnemyIdx >= 0 ? _hoveredEnemyIdx : _selectedEnemyIdx;
            for (int i = 0; i < _turnSlots.Count; i++)
            {
                var s = _turnSlots[i];
                if (s.RimImage == null) continue;

                bool linkedTarget = _pickingAlly
                    ? (s.IsPlayer && s.Index == _focusedAllyIdx)
                    : (!s.IsPlayer && s.Index == targetEnemy && _commandPanel != null && _commandPanel.activeSelf);

                if (linkedTarget)
                {
                    s.RimImage.sprite = _pickingAlly ? JRPGUiArt.BattleDiamondGold : JRPGUiArt.BattleDiamondTarget;
                    if (s.TargetMarker != null)
                    {
                        s.TargetMarker.SetActive(true);
                        var tmImg = s.TargetMarker.GetComponent<Image>();
                        if (tmImg != null) tmImg.color = _pickingAlly ? HealText : new Color(1f, 0.42f, 0.34f, 1f);
                    }
                }
                else
                {
                    if (s.TargetMarker != null) s.TargetMarker.SetActive(false);
                    if (s.IsActive) s.RimImage.sprite = JRPGUiArt.BattleDiamondGold;
                    else if (!s.IsCurrentRound) s.RimImage.sprite = JRPGUiArt.BattleDiamondNextRound;
                    else s.RimImage.sprite = s.IsPlayer ? JRPGUiArt.BattleDiamondAlly : JRPGUiArt.BattleDiamondEnemy;
                }
            }
        }

        private void BuildEnemyPlates()
        {
            if (_session == null || _overlayLayer == null) return;
            for (int i = 0; i < _session.Enemies.Count; i++)
            {
                int idx = i;
                var e = _session.Enemies[i];

                // 1. Direct clickable & hoverable screen-space body hitbox over enemy sprite
                var bodyHitGo = new GameObject($"EnemyBodyHit_{i}");
                bodyHitGo.transform.SetParent(_overlayLayer, false);
                var bodyRt = bodyHitGo.AddComponent<RectTransform>();
                bodyRt.sizeDelta = new Vector2(120, 140);
                var bodyImg = bodyHitGo.AddComponent<Image>();
                bodyImg.color = new Color(0f, 0f, 0f, 0.004f);
                var bodyBtn = bodyHitGo.AddComponent<Button>();
                bodyBtn.transition = Selectable.Transition.None;
                bodyBtn.onClick.AddListener(() => OnEnemyClicked(idx));
                AttachPointerHover(bodyHitGo, () => OnEnemyHoverChanged(idx, true), () => OnEnemyHoverChanged(idx, false));

                // 2. Sleek Obsidian-Gold Enemy Nameplate & HP Bar
                var footGo = new GameObject($"EnemyFootPlate_{i}");
                footGo.transform.SetParent(_overlayLayer, false);
                var footRt = footGo.AddComponent<RectTransform>();
                footRt.sizeDelta = new Vector2(146, 36);

                var plateBg = footGo.AddComponent<Image>();
                plateBg.sprite = JRPGUiArt.BattleEnemyPlateBg;
                plateBg.type = Image.Type.Sliced;
                var btn = footGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => OnEnemyClicked(idx));
                AttachPointerHover(footGo, () => OnEnemyHoverChanged(idx, true), () => OnEnemyHoverChanged(idx, false));

                // Boss Crown icon (shown when e.IsBoss)
                var crownGo = new GameObject("BossCrown");
                crownGo.transform.SetParent(footGo.transform, false);
                var crownImg = crownGo.AddComponent<Image>();
                crownImg.sprite = JRPGUiArt.IconBossCrown;
                crownImg.preserveAspect = true;
                crownImg.raycastTarget = false;
                SetRect(crownImg.rectTransform, 0, 1, 0, 1, 8, 0, 16, 16, 0, -5);
                crownGo.SetActive(e.IsBoss);

                float nameLeft = e.IsBoss ? 27f : 9f;
                var nameLbl = MakeText("NameLbl", footGo.transform, e.Name, 14, TextAnchor.MiddleLeft, e.IsBoss ? GoldLight : TextWarm, false, bestFit: true, minBestFit: 11);
                AddShadow(nameLbl.gameObject);
                SetRect(nameLbl.rectTransform, 0, 1, 1, 1, nameLeft, -8, 0, 20, 0, -3);

                var hpLbl = MakeText("HpLbl", footGo.transform, $"{e.Hp}/{e.MaxHp}", 14, TextAnchor.MiddleRight, Color.white, false, bestFit: true, minBestFit: 11);
                AddShadow(hpLbl.gameObject);
                SetRect(hpLbl.rectTransform, 1, 1, 1, 1, -9, 0, 96, 20, 0, -3);

                var track = MakeSlicedImage("HpTrack", footGo.transform, JRPGUiArt.BarTrack, new Color(0.14f, 0.05f, 0.08f, 0.94f));
                SetRect(track.rectTransform, 0, 0, 1, 0, 8, -8, 0, 8, 6, 0);

                var hpTrail = MakeSlicedImage("HpTrail", track.transform, JRPGUiArt.BarFill, JRPGUiArt.CinemaHpTrail);
                StretchFull(hpTrail.rectTransform, 1, 1, 1, 1);

                var hpFill = MakeSlicedImage("HpFill", track.transform, JRPGUiArt.BarFill, HpEnemyRed);
                StretchFull(hpFill.rectTransform, 1, 1, 1, 1);

                // Buff Icon Row cleanly anchored above plate (only visible when enemy has active buffs)
                var buffRow = new GameObject("EnemyBuffRow");
                buffRow.transform.SetParent(footGo.transform, false);
                var brRt = buffRow.AddComponent<RectTransform>();
                SetRect(brRt, 0.5f, 1, 0.5f, 1, 0, 0, 150, 22, 0, 24);
                var brLayout = buffRow.AddComponent<HorizontalLayoutGroup>();
                brLayout.spacing = 4;
                brLayout.childAlignment = TextAnchor.MiddleCenter;
                brLayout.childControlWidth = false;
                brLayout.childControlHeight = false;

                var atkB = CreateBuffSlot(buffRow.transform, JRPGUiArt.IconBuffAtk, new Color(0.36f, 0.10f, 0.12f, 0.92f));
                var defB = CreateBuffSlot(buffRow.transform, JRPGUiArt.IconBuffDef, new Color(0.10f, 0.22f, 0.42f, 0.92f));
                var spdB = CreateBuffSlot(buffRow.transform, JRPGUiArt.IconBuffSpd, new Color(0.08f, 0.30f, 0.24f, 0.92f));

                // Overhead Golden Diamond Target Pointer
                var headGo = new GameObject($"EnemyHeadCursor_{i}");
                headGo.transform.SetParent(_overlayLayer, false);
                var headRt = headGo.AddComponent<RectTransform>();
                headRt.sizeDelta = new Vector2(34, 50);
                var curImg = headGo.AddComponent<Image>();
                curImg.sprite = JRPGUiArt.TargetArrowSprite;
                curImg.preserveAspect = true;
                curImg.raycastTarget = false;

                float initRatio = e.MaxHp > 0 ? Mathf.Clamp01((float)e.Hp / e.MaxHp) : 0f;
                var plate = new EnemyPlate
                {
                    Index = i,
                    FootRect = footRt,
                    PlateBg = plateBg,
                    BodyHitRect = bodyRt,
                    HeadCursorRect = headRt,
                    BossCrown = crownGo,
                    NameLabel = nameLbl,
                    HpLabel = hpLbl,
                    HpTrackRect = track.rectTransform,
                    HpTrailFill = hpTrail,
                    HpFill = hpFill,
                    BuffRow = buffRow,
                    AtkBuff = atkB,
                    DefBuff = defB,
                    SpdBuff = spdB,
                    DisplayedHp = e.Hp,
                    VisualHpRatio = initRatio,
                    TrailHpRatio = initRatio,
                };
                _enemyPlates.Add(plate);
                RefreshEnemyPlateBars(plate, e, snapTrail: true);
            }
            UpdateEnemyPlateHighlights();
        }

        private void OnEnemyHoverChanged(int enemyIdx, bool entered)
        {
            if (ActiveInputMode == BattleInputMode.Touch) return;
            _hoveredEnemyIdx = entered ? enemyIdx : (_hoveredEnemyIdx == enemyIdx ? -1 : _hoveredEnemyIdx);
            UpdateTurnOrderTargetHighlight();
        }

        private void OnEnemyClicked(int enemyIdx)
        {
            if (_pickingAlly) return;
            OnEnemyTargetSelected?.Invoke(enemyIdx);
        }

        private void BuildPartyCards()
        {
            if (_session == null || _partyContainer == null) return;
            int hCount = _session.Heroes.Count;
            if (_partyDockRect != null)
            {
                float panelW = hCount <= 1 ? 306f : (hCount == 2 ? 598f : (hCount == 3 ? 866f : 1120f));
                SetRect(_partyDockRect, 1, 0, 1, 0, -32, 0, panelW, 166, 44, 0);
            }

            float portW = hCount >= 4 ? 86f : 96f;
            float statsLeft = portW + 18f;

            for (int i = 0; i < hCount; i++)
            {
                int heroIdx = i;
                var h = _session.Heroes[i];

                var slotOuter = new GameObject($"HeroSlot_{i}");
                slotOuter.transform.SetParent(_partyContainer, false);
                var outerRt = slotOuter.AddComponent<RectTransform>();
                var le = slotOuter.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = hCount >= 4 ? 228f : 254f;
                le.preferredHeight = 152f;

                // Inner shift container enables crisp upward lift animation on active hero / ally focus
                var cardGo = new GameObject("CardBody");
                cardGo.transform.SetParent(slotOuter.transform, false);
                var cardRt = cardGo.AddComponent<RectTransform>();
                StretchFull(cardRt, 0, 0, 0, 0);

                var slotFrame = cardGo.AddComponent<Image>();
                slotFrame.sprite = JRPGUiArt.BattleHeroCardIdle;
                slotFrame.type = Image.Type.Sliced;
                slotFrame.color = Color.white;

                var cardBtn = cardGo.AddComponent<Button>();
                cardBtn.transition = Selectable.Transition.None;
                cardBtn.onClick.AddListener(() => OnHeroCardClicked(heroIdx));
                AttachPointerHover(cardGo, () => OnHeroCardHovered(heroIdx), null);

                // Overhead Ally Selection Cursor Arrow (visible when focused during Ally Picker)
                var allyCur = new GameObject("AllyCursorArrow");
                allyCur.transform.SetParent(cardGo.transform, false);
                var acImg = allyCur.AddComponent<Image>();
                acImg.sprite = JRPGUiArt.TargetArrowSprite;
                acImg.color = HealText;
                acImg.preserveAspect = true;
                acImg.raycastTarget = false;
                SetRect(acImg.rectTransform, 0.5f, 1f, 0.5f, 1f, 0, 0, 28, 40, 0, 22);
                allyCur.SetActive(false);

                // Big 512x512 HD Cel Portrait inside sculpted dark well
                var portWell = new GameObject("PortraitWell").AddComponent<Image>();
                portWell.transform.SetParent(cardGo.transform, false);
                portWell.sprite = JRPGUiArt.BattlePortraitBacking;
                portWell.type = Image.Type.Sliced;
                portWell.raycastTarget = false;
                SetRect(portWell.rectTransform, 0, 0.5f, 0, 0.5f, 10, 0, portW, 130, 0, 0);
                portWell.gameObject.AddComponent<RectMask2D>();

                var raw = new GameObject("Portrait").AddComponent<RawImage>();
                raw.transform.SetParent(portWell.transform, false);
                raw.raycastTarget = false;
                StretchFull(raw.rectTransform, 2, 2, 2, 2);
                raw.texture = LoadHeroAvatar(h.ActorId, out Rect uvRect, headCrop: false);
                raw.uvRect = uvRect;

                // Sleek "行动中" crown pill docked on top gold rim of card (100% clear of the 512x512 cel portrait!)
                var activeTag = MakePillBadge("ActiveTag", cardGo.transform, "行动中", 12, new Color(0.10f, 0.07f, 0.02f, 1f), GoldLight);
                SetRect(activeTag.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 58, 19, 0, 9);
                activeTag.gameObject.SetActive(false);

                // Downed crimson-slate badge across bottom of portrait
                var downBadge = MakePillBadge("DownBadge", portWell.transform, "阵亡", 13, Color.white, new Color(0.56f, 0.14f, 0.18f, 0.94f));
                SetRect(downBadge.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 56, 22, 6, 0);
                downBadge.gameObject.SetActive(false);

                // Touch Anti-Misclick confirmation pill (shown on first tap in Touch Ally Picker)
                var touchConfirm = MakePillBadge("TouchConfirmBadge", cardGo.transform, "再点确认", 13, new Color(0.06f, 0.12f, 0.10f, 1f), HealText);
                SetRect(touchConfirm.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 84, 24, 0, 12);
                touchConfirm.gameObject.SetActive(false);

                // Right Stats Column: Name + Lv / HP / MP / Buff Icons!
                int lv = h.SourceHero != null ? h.SourceHero.Level : 1;
                var nameTxt = MakeText("Name", cardGo.transform, h.Name, hCount >= 4 ? 19 : 21, TextAnchor.MiddleLeft, TextWarm, false, bestFit: true, minBestFit: 14);
                AddShadow(nameTxt.gameObject);
                SetRect(nameTxt.rectTransform, 0, 1, 1, 1, statsLeft, -62, 0, 26, 0, -10);

                var lvTxt = MakeText("Lv", cardGo.transform, $"Lv.{lv}", 14, TextAnchor.MiddleRight, GoldMid, false);
                AddShadow(lvTxt.gameObject);
                SetRect(lvTxt.rectTransform, 1, 1, 1, 1, -12, 0, 56, 24, 0, -11);

                // HP Row
                var hpKey = MakeText("HpKey", cardGo.transform, "HP", 13, TextAnchor.MiddleLeft, GoldLight, false);
                SetRect(hpKey.rectTransform, 0, 1, 0, 1, statsLeft, 0, 30, 20, 0, -40);
                var hpVal = MakeText("HpVal", cardGo.transform, $"{h.Hp}/{h.MaxHp}", 16, TextAnchor.MiddleRight, TextWarm, false, bestFit: true, minBestFit: 12);
                AddShadow(hpVal.gameObject);
                SetRect(hpVal.rectTransform, 0, 1, 1, 1, statsLeft + 28f, -12, 0, 20, 0, -40);

                var hpTrack = MakeSlicedImage("HpTrack", cardGo.transform, JRPGUiArt.BarTrack, JRPGUiArt.ClassicHpTrack);
                SetRect(hpTrack.rectTransform, 0, 1, 1, 1, statsLeft, -12, 0, 9, 0, -63);
                var hpTrail = MakeSlicedImage("HpTrail", hpTrack.transform, JRPGUiArt.BarFill, JRPGUiArt.CinemaHpTrail);
                StretchFull(hpTrail.rectTransform, 1, 1, 1, 1);
                var hpFill = MakeSlicedImage("HpFill", hpTrack.transform, JRPGUiArt.BarFill, JRPGUiArt.CinemaHpHealthy);
                StretchFull(hpFill.rectTransform, 1, 1, 1, 1);

                // MP Row
                var mpKey = MakeText("MpKey", cardGo.transform, "MP", 13, TextAnchor.MiddleLeft, CyanLabel, false);
                SetRect(mpKey.rectTransform, 0, 1, 0, 1, statsLeft, 0, 30, 20, 0, -78);
                var mpVal = MakeText("MpVal", cardGo.transform, $"{h.Mp}/{h.MaxMp}", 16, TextAnchor.MiddleRight, TextWarm, false, bestFit: true, minBestFit: 12);
                AddShadow(mpVal.gameObject);
                SetRect(mpVal.rectTransform, 0, 1, 1, 1, statsLeft + 28f, -12, 0, 20, 0, -78);

                var mpTrack = MakeSlicedImage("MpTrack", cardGo.transform, JRPGUiArt.BarTrack, JRPGUiArt.ClassicMpTrack);
                SetRect(mpTrack.rectTransform, 0, 1, 1, 1, statsLeft, -12, 0, 8, 0, -101);
                var mpFill = MakeSlicedImage("MpFill", mpTrack.transform, JRPGUiArt.BarFill, JRPGUiArt.CinemaMpFill);
                StretchFull(mpFill.rectTransform, 1, 1, 1, 1);

                // Dedicated Buff Icon Row (⚔️ 攻N / 🛡️ 防N / ⚡ 速N)
                var buffRow = new GameObject("BuffRow");
                buffRow.transform.SetParent(cardGo.transform, false);
                SetRect(buffRow.AddComponent<RectTransform>(), 0, 0, 1, 0, statsLeft, -10, 0, 24, 10, 0);
                var brL = buffRow.AddComponent<HorizontalLayoutGroup>();
                brL.spacing = 5;
                brL.childAlignment = TextAnchor.MiddleLeft;
                brL.childControlWidth = false;
                brL.childControlHeight = false;

                var atkB = CreateBuffSlot(buffRow.transform, JRPGUiArt.IconBuffAtk, new Color(0.38f, 0.11f, 0.13f, 0.94f));
                var defB = CreateBuffSlot(buffRow.transform, JRPGUiArt.IconBuffDef, new Color(0.11f, 0.24f, 0.44f, 0.94f));
                var spdB = CreateBuffSlot(buffRow.transform, JRPGUiArt.IconBuffSpd, new Color(0.08f, 0.30f, 0.24f, 0.94f));

                float initHpR = h.MaxHp > 0 ? Mathf.Clamp01((float)h.Hp / h.MaxHp) : 0f;
                var hc = new HeroCard
                {
                    Index = i,
                    RootRect = outerRt,
                    CardShiftRect = cardRt,
                    SlotFrame = slotFrame,
                    PortraitRaw = raw,
                    PortraitWell = portWell,
                    ActiveTag = activeTag.gameObject,
                    DownBadge = downBadge.gameObject,
                    TouchConfirmBadge = touchConfirm.gameObject,
                    AllyCursorArrow = allyCur,
                    NameText = nameTxt,
                    LevelText = lvTxt,
                    HpTrailFill = hpTrail,
                    HpFill = hpFill,
                    HpValueText = hpVal,
                    MpFill = mpFill,
                    MpValueText = mpVal,
                    AtkBuff = atkB,
                    DefBuff = defB,
                    SpdBuff = spdB,
                    DisplayedHp = h.Hp,
                    DisplayedMp = h.Mp,
                    VisualHpRatio = initHpR,
                    TrailHpRatio = initHpR,
                };
                _heroCards.Add(hc);
                RefreshHeroCardBars(hc, h, snapTrail: true);
            }
            UpdateHeroCardHighlights();
        }

        private void OnHeroCardHovered(int heroIdx)
        {
            if (!_pickingAlly || ActiveInputMode == BattleInputMode.Touch || _session == null) return;
            if (heroIdx < 0 || heroIdx >= _session.Heroes.Count) return;
            var h = _session.Heroes[heroIdx];
            bool eligible = _allyDeadOnly ? !h.IsAlive : h.IsAlive;
            if (!eligible) return;
            if (_focusedAllyIdx != heroIdx)
            {
                _focusedAllyIdx = heroIdx;
                UpdateHeroCardHighlights();
                UpdateTurnOrderTargetHighlight();
            }
        }

        private void OnHeroCardClicked(int heroIdx)
        {
            if (!_pickingAlly || _session == null || heroIdx < 0 || heroIdx >= _session.Heroes.Count) return;
            var h = _session.Heroes[heroIdx];
            bool eligible = _allyDeadOnly ? !h.IsAlive : h.IsAlive;
            if (!eligible)
            {
                OnUiCancelFeedback?.Invoke();
                return;
            }

            // On Touch devices, first tap selects & previews the ally card (anti-misclick!), second tap confirms!
            if (ActiveInputMode == BattleInputMode.Touch && _touchPendingAllyIdx != heroIdx)
            {
                _focusedAllyIdx = heroIdx;
                _touchPendingAllyIdx = heroIdx;
                UpdateHeroCardHighlights();
                UpdateTurnOrderTargetHighlight();
                OnUiCursorMoved?.Invoke();
                return;
            }

            ConfirmAllySelection(heroIdx);
        }

        private void ConfirmAllySelection(int heroIdx)
        {
            if (!_pickingAlly || _session == null || heroIdx < 0 || heroIdx >= _session.Heroes.Count) return;
            var h = _session.Heroes[heroIdx];
            bool eligible = _allyDeadOnly ? !h.IsAlive : h.IsAlive;
            if (!eligible)
            {
                OnUiCancelFeedback?.Invoke();
                return;
            }

            if (_activeHeroIdx >= 0 && _activeHeroIdx < _session.Heroes.Count)
                _cursorMemory?.RecordAllyTarget(_session.Heroes[_activeHeroIdx].ActorId, heroIdx);

            var cb = _onAllyPicked;
            _pickingAlly = false;
            _focusedAllyIdx = -1;
            _touchPendingAllyIdx = -1;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            if (_calloutBanner != null) _calloutBanner.SetActive(false);
            _calloutTimer = 0f;
            UpdateHeroCardHighlights();
            UpdateTurnOrderTargetHighlight();
            RefreshDeviceHintVisuals();
            cb?.Invoke(heroIdx);
        }

        private void PopulateSkillDrawer(Combatant hero)
        {
            if (_skillListContainer == null || _db == null) return;
            for (int i = _skillListContainer.childCount - 1; i >= 0; i--)
                Destroy(_skillListContainer.GetChild(i).gameObject);
            _skillRows.Clear();

            bool anyDeadAlly = _session != null && _session.Heroes.Any(x => !x.IsAlive);
            int idx = 0;
            foreach (var sid in hero.SkillsOrAi)
            {
                var sk = _db.GetItem(sid);
                if (sk == null) continue;
                int rowIdx = idx++;
                string scope = sk.ResolveTargetScope();
                string kind = sk.ResolveEffectKind();

                bool canAfford = hero.Mp >= sk.MpCost;
                bool hasTarget = scope != "DeadAlly" || anyDeadAlly;
                bool enabled = canAfford && hasTarget;
                string disabledReason = !canAfford
                    ? $"MP 不足（需要 {sk.MpCost} / 当前 {hero.Mp}）"
                    : (!hasTarget ? "当前没有阵亡的队友" : "");

                string rightPill = !canAfford ? $"{sk.MpCost} MP"
                    : (!hasTarget ? "无倒地" : $"{sk.MpCost} MP");
                Sprite icon = kind == "Revive" ? JRPGUiArt.IconSparkleStar
                    : (sk.IsSupportSkill() ? JRPGUiArt.IconPotion : JRPGUiArt.IconMagicBook);

                var entry = BuildDrawerRow(
                    $"Skill_{sid}", _skillListContainer, rowIdx, sid, isSkill: true,
                    sk.Name, rightPill, enabled, disabledReason,
                    FormatScopeLabel(scope), $"{sk.MpCost} MP", BuildEffectSummary(sk), scope, icon,
                    () =>
                    {
                        _drawerCursorIdx = rowIdx;
                        RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
                        ActivateDrawerRow(_skillRows[rowIdx]);
                    },
                    () =>
                    {
                        if (ActiveInputMode != BattleInputMode.Touch && _drawerCursorIdx != rowIdx)
                        {
                            _drawerCursorIdx = rowIdx;
                            RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
                        }
                    });
                _skillRows.Add(entry);
            }

            if (_skillRows.Count == 0)
            {
                var empty = MakeText("NoSkill", _skillListContainer, "当前等级尚未习得魔法", 17, TextAnchor.MiddleCenter, TextMuted, false);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            }
        }

        private void PopulateItemDrawer()
        {
            if (_itemListContainer == null || _db == null) return;
            for (int i = _itemListContainer.childCount - 1; i >= 0; i--)
                Destroy(_itemListContainer.GetChild(i).gameObject);
            _itemRows.Clear();

            bool anyDeadAlly = _session != null && _session.Heroes.Any(x => !x.IsAlive);
            int idx = 0;
            if (_state != null && _state.Inventory != null)
            {
                var ids = new List<int>(_state.Inventory.Keys);
                ids.Sort();
                for (int i = 0; i < ids.Count; i++)
                {
                    int itemId = ids[i];
                    int count = _state.GetItemCount(itemId);
                    if (count <= 0) continue;
                    var item = _db.GetItem(itemId);
                    if (item == null || !item.IsBattleConsumable) continue;

                    int rowIdx = idx++;
                    string scope = item.ResolveTargetScope();
                    bool hasTarget = scope != "DeadAlly" || anyDeadAlly;
                    bool enabled = hasTarget;
                    string disabledReason = !hasTarget ? "当前没有阵亡的队友" : "";
                    string rightPill = !hasTarget ? "无倒地" : $"×{count}";

                    var entry = BuildDrawerRow(
                        $"Item_{itemId}", _itemListContainer, rowIdx, itemId, isSkill: false,
                        item.Name, rightPill, enabled, disabledReason,
                        FormatScopeLabel(scope), $"库存 ×{count}", BuildEffectSummary(item), scope, JRPGUiArt.IconPotion,
                        () =>
                        {
                            _drawerCursorIdx = rowIdx;
                            RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
                            ActivateDrawerRow(_itemRows[rowIdx]);
                        },
                        () =>
                        {
                            if (ActiveInputMode != BattleInputMode.Touch && _drawerCursorIdx != rowIdx)
                            {
                                _drawerCursorIdx = rowIdx;
                                RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
                            }
                        });
                    _itemRows.Add(entry);
                }
            }

            if (_itemRows.Count == 0)
            {
                var empty = MakeText("NoItem", _itemListContainer, "背包中暂无战斗消耗品", 17, TextAnchor.MiddleCenter, TextMuted, false);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            }
        }

        private DrawerRowEntry BuildDrawerRow(
            string goName, Transform parent, int rowIdx, int entityId, bool isSkill,
            string title, string rightPill, bool enabled, string disabledReason,
            string scopeLabel, string costLabel, string effectSummary, string rawScope,
            Sprite icon, Action onClick, Action onHover)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 48f; // ≥44-56px comfortable touch hit area!

            var bg = go.AddComponent<Image>();
            bg.sprite = JRPGUiArt.BattleCommandGlow;
            bg.color = new Color(1f, 1f, 1f, 0.01f);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            AttachPointerHover(go, onHover, null);

            var cur = new GameObject("Cursor").AddComponent<Image>();
            cur.transform.SetParent(go.transform, false);
            cur.sprite = JRPGUiArt.GoldCursorDiamond;
            cur.raycastTarget = false;
            SetRect(cur.rectTransform, 0, 0.5f, 0, 0.5f, 6, 0, 16, 16, 0, 0);
            cur.gameObject.SetActive(false);

            var ic = new GameObject("Icon").AddComponent<Image>();
            ic.transform.SetParent(go.transform, false);
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            ic.color = enabled ? Color.white : new Color(0.55f, 0.58f, 0.65f, 0.72f);
            SetRect(ic.rectTransform, 0, 0.5f, 0, 0.5f, 26, 0, 22, 22, 0, 0);

            var lbl = MakeText("Label", go.transform, title, 18, TextAnchor.MiddleLeft, enabled ? TextWarm : new Color(0.56f, 0.60f, 0.68f, 0.85f), false, bestFit: true, minBestFit: 13);
            AddShadow(lbl.gameObject);
            StretchFull(lbl.rectTransform, 56, 98, 0, 2);

            var pillBg = MakePillBadge("RightPill", go.transform, rightPill, 14,
                enabled ? (isSkill ? CyanLabel : GoldLight) : DangerText,
                enabled ? new Color(0.08f, 0.14f, 0.26f, 0.88f) : new Color(0.28f, 0.09f, 0.12f, 0.88f));
            SetRect(pillBg.rectTransform, 1, 0.5f, 1, 0.5f, -8, 0, 82, 28, 0, 0);

            return new DrawerRowEntry
            {
                Index = rowIdx,
                EntityId = entityId,
                IsSkill = isSkill,
                Enabled = enabled,
                Name = title,
                ScopeLabel = scopeLabel,
                CostLabel = costLabel,
                EffectSummary = effectSummary,
                DisabledReason = disabledReason,
                RawScope = rawScope,
                Button = btn,
                Bg = bg,
                Cursor = cur.gameObject,
                Label = lbl,
                RightPillBg = pillBg,
                RightPillText = pillBg.GetComponentInChildren<Text>(),
                Rect = rt,
            };
        }

        private void RefreshMainCommandVisuals()
        {
            for (int i = 0; i < _mainCmdRows.Count; i++)
            {
                var r = _mainCmdRows[i];
                bool focused = i == _mainCursorIdx;
                if (r.Bg != null) r.Bg.color = focused ? Color.white : new Color(1f, 1f, 1f, 0.01f);
                if (r.Cursor != null) r.Cursor.SetActive(focused);
                if (r.Label != null)
                {
                    r.Label.color = !r.Enabled
                        ? new Color(0.54f, 0.58f, 0.66f, 0.78f)
                        : (focused ? GoldLight : TextWarm);
                }
            }

            // Show floating detail strip on Main Deck only when Run is disabled & focused so normal Attack view stays super clean
            if (_mainCursorIdx >= 0 && _mainCursorIdx < _mainCmdRows.Count && !_mainCmdRows[_mainCursorIdx].Enabled)
            {
                ShowDetailStrip(_mainCmdRows[_mainCursorIdx].Label.text, "受限", "", "", _mainCmdRows[_mainCursorIdx].DisabledReason);
            }
            else if (_detailStrip != null && !IsSkillDrawerOpen && !IsItemDrawerOpen)
            {
                _detailStrip.SetActive(false);
            }
        }

        private void RefreshDrawerFocusVisuals(List<DrawerRowEntry> rows, ScrollRect sr)
        {
            if (rows == null || rows.Count == 0)
            {
                if (_detailStrip != null) _detailStrip.SetActive(false);
                return;
            }
            _drawerCursorIdx = Mathf.Clamp(_drawerCursorIdx, 0, rows.Count - 1);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                bool focused = i == _drawerCursorIdx;
                if (r.Bg != null) r.Bg.color = focused ? (r.Enabled ? Color.white : new Color(0.85f, 0.45f, 0.48f, 0.52f)) : new Color(1f, 1f, 1f, 0.01f);
                if (r.Cursor != null) r.Cursor.SetActive(focused);
                if (r.Label != null)
                    r.Label.color = !r.Enabled ? new Color(0.58f, 0.62f, 0.70f, 0.85f) : (focused ? GoldLight : TextWarm);
            }

            var sel = rows[_drawerCursorIdx];
            ShowDetailStrip(sel.Name, sel.ScopeLabel, sel.CostLabel, sel.EffectSummary, sel.Enabled ? "" : sel.DisabledReason);
            ScrollDrawerToFocusedRow(sr, rows.Count, _drawerCursorIdx);
        }

        private static void ScrollDrawerToFocusedRow(ScrollRect sr, int totalCount, int focusedIdx)
        {
            if (sr == null || totalCount <= 1) { if (sr != null) sr.verticalNormalizedPosition = 1f; return; }
            if (sr.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
            float contentH = sr.content != null ? sr.content.rect.height : 0f;
            float vpH = sr.viewport != null ? sr.viewport.rect.height : 0f;
            if (contentH <= vpH + 2f)
            {
                sr.verticalNormalizedPosition = 1f;
                return;
            }
            float rowPitch = 53f; // 48 height + 5 spacing
            float itemTop = focusedIdx * rowPitch;
            float itemBot = itemTop + 48f;
            float scrollRange = contentH - vpH;
            float currentScrollY = (1f - sr.verticalNormalizedPosition) * scrollRange;
            if (itemTop < currentScrollY + 4f)
            {
                float targetY = Mathf.Max(0f, itemTop - 4f);
                sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(targetY / scrollRange);
            }
            else if (itemBot > currentScrollY + vpH - 4f)
            {
                float targetY = Mathf.Min(scrollRange, itemBot - vpH + 4f);
                sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(targetY / scrollRange);
            }
        }

        private void ShowDetailStrip(string title, string scopeTag, string costTag, string effectSummary, string disabledReason)
        {
            if (_detailStrip == null) return;
            _detailStrip.SetActive(true);
            if (_detailTitleText != null) _detailTitleText.text = title;
            if (_detailScopeBadge != null) _detailScopeBadge.SetActive(!string.IsNullOrEmpty(scopeTag));
            if (_detailScopeText != null) _detailScopeText.text = scopeTag;
            if (_detailCostBadge != null) _detailCostBadge.SetActive(!string.IsNullOrEmpty(costTag));
            if (_detailCostText != null) _detailCostText.text = costTag;
            if (_detailDescText != null)
            {
                bool hasErr = !string.IsNullOrEmpty(disabledReason);
                _detailDescText.text = hasErr ? $"⚠ {disabledReason}" : effectSummary;
                _detailDescText.color = hasErr ? DangerText : TextWarm;
            }
        }

        private static string FormatScopeLabel(string scope)
        {
            return scope switch
            {
                "SingleEnemy" => "单体敌方",
                "AllEnemies" => "全体敌方",
                "SingleAlly" => "单体队友",
                "AllAllies" => "全体队友",
                "DeadAlly" => "阵亡队友",
                "Self" => "自身",
                _ => "单体敌方",
            };
        }

        private static string BuildEffectSummary(ItemDef def)
        {
            if (def == null) return "";
            string kind = def.ResolveEffectKind();
            var parts = new List<string>();
            if (kind == "Revive")
            {
                parts.Add("复活阵亡队友并恢复体力");
            }
            else if (kind == "BuffAtk")
            {
                parts.Add(def.BuffFlatBonus > 0 ? $"攻击 +{def.BuffFlatBonus}" : "提升攻击力");
                if (def.BuffTurns > 0) parts.Add($"持续 {def.BuffTurns} 回合");
            }
            else if (kind == "BuffDef")
            {
                parts.Add(def.BuffFlatBonus > 0 ? $"防御 +{def.BuffFlatBonus}" : "提升防御力");
                if (def.BuffTurns > 0) parts.Add($"持续 {def.BuffTurns} 回合");
            }
            else if (kind == "BuffSpd")
            {
                parts.Add(def.BuffFlatBonus > 0 ? $"速度 +{def.BuffFlatBonus}" : "提升速度");
                if (def.BuffTurns > 0) parts.Add($"持续 {def.BuffTurns} 回合");
            }
            else if (kind == "Heal")
            {
                if (def.HpRestore > 0) parts.Add($"回复 {def.HpRestore} HP");
                else if (def.Power > 0) parts.Add($"回复约 {def.Power} HP");
                if (def.MpRestore > 0) parts.Add($"回复 {def.MpRestore} MP");
                if (parts.Count == 0) parts.Add("恢复生命值");
            }
            else
            {
                int pwr = Mathf.Abs(def.Power);
                if (pwr > 0) parts.Add($"威力 {pwr}");
                parts.Add(def.ResolveTargetScope() == "AllEnemies" ? "全体魔法打击" : "强力单体魔法");
            }

            if (def.HpRestore > 0 && kind != "Heal" && kind != "Revive") parts.Add($"+{def.HpRestore} HP");
            if (def.MpRestore > 0 && kind != "Heal") parts.Add($"+{def.MpRestore} MP");

            string summary = string.Join(" · ", parts);
            if (!string.IsNullOrEmpty(def.Desc) && def.Desc.Length <= 26 && !summary.Contains(def.Desc))
                return $"{summary}（{def.Desc}）";
            return summary;
        }

        private void RefreshHeroCardBars(HeroCard hc, Combatant h, bool snapTrail)
        {
            float hpRatio = h.MaxHp > 0 ? Mathf.Clamp01((float)hc.DisplayedHp / h.MaxHp) : 0f;
            hc.VisualHpRatio = hpRatio;
            if (snapTrail || hpRatio > hc.TrailHpRatio) hc.TrailHpRatio = hpRatio;

            hc.HpFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
            hc.HpTrailFill.rectTransform.anchorMax = new Vector2(hc.TrailHpRatio, 1f);
            hc.IsDown = hc.DisplayedHp <= 0;
            hc.IsDanger = !hc.IsDown && hpRatio < 0.28f;

            hc.HpFill.color = hc.IsDanger ? JRPGUiArt.CinemaHpDanger : JRPGUiArt.CinemaHpHealthy;
            hc.HpValueText.text = $"{hc.DisplayedHp}/{h.MaxHp}";
            hc.HpValueText.color = hc.IsDown ? TextMuted : (hc.IsDanger ? DangerText : TextWarm);

            float mpRatio = h.MaxMp > 0 ? Mathf.Clamp01((float)hc.DisplayedMp / h.MaxMp) : 0f;
            hc.MpFill.rectTransform.anchorMax = new Vector2(mpRatio, 1f);
            hc.MpValueText.text = $"{hc.DisplayedMp}/{h.MaxMp}";

            int lv = h.SourceHero != null ? h.SourceHero.Level : 1;
            hc.LevelText.text = $"Lv.{lv}";
            if (hc.DownBadge != null) hc.DownBadge.SetActive(hc.IsDown);
            if (hc.PortraitRaw != null)
            {
                hc.PortraitRaw.color = hc.IsDown
                    ? new Color(0.42f, 0.45f, 0.54f, 0.80f)
                    : Color.white;
            }

            UpdateBuffSlot(hc.AtkBuff, h.IsAlive ? h.AtkBuffTurns : 0);
            UpdateBuffSlot(hc.DefBuff, h.IsAlive ? h.DefBuffTurns : 0);
            UpdateBuffSlot(hc.SpdBuff, h.IsAlive ? h.SpdBuffTurns : 0);
            ApplyHeroCardVisualState(hc);
        }

        private void RefreshEnemyPlateBars(EnemyPlate ep, Combatant e, bool snapTrail)
        {
            float hpRatio = e.MaxHp > 0 ? Mathf.Clamp01((float)ep.DisplayedHp / e.MaxHp) : 0f;
            ep.VisualHpRatio = hpRatio;
            if (snapTrail || hpRatio > ep.TrailHpRatio) ep.TrailHpRatio = hpRatio;

            ep.HpFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
            ep.HpTrailFill.rectTransform.anchorMax = new Vector2(ep.TrailHpRatio, 1f);
            ep.HpLabel.text = $"{ep.DisplayedHp}/{e.MaxHp}";

            bool anyBuff = e.IsActive && (e.AtkBuffTurns > 0 || e.DefBuffTurns > 0 || e.SpdBuffTurns > 0);
            if (ep.BuffRow != null) ep.BuffRow.SetActive(anyBuff);
            UpdateBuffSlot(ep.AtkBuff, e.IsActive ? e.AtkBuffTurns : 0);
            UpdateBuffSlot(ep.DefBuff, e.IsActive ? e.DefBuffTurns : 0);
            UpdateBuffSlot(ep.SpdBuff, e.IsActive ? e.SpdBuffTurns : 0);
        }

        private void UpdateHeroCardHighlights()
        {
            for (int i = 0; i < _heroCards.Count; i++)
            {
                var hc = _heroCards[i];
                if (_session != null && i < _session.Heroes.Count)
                {
                    var h = _session.Heroes[i];
                    hc.IsActiveTurn = !_pickingAlly && i == _activeHeroIdx && h.IsAlive;
                    hc.IsAllyEligible = _pickingAlly && (_allyDeadOnly ? !h.IsAlive : h.IsAlive);
                    hc.IsAllyFocused = _pickingAlly && i == _focusedAllyIdx && hc.IsAllyEligible;
                    RefreshHeroCardBars(hc, h, snapTrail: false);
                }
                else
                {
                    hc.IsActiveTurn = false;
                    hc.IsAllyEligible = false;
                    hc.IsAllyFocused = false;
                    ApplyHeroCardVisualState(hc);
                }
            }
        }

        private void ApplyHeroCardVisualState(HeroCard hc)
        {
            if (hc == null || hc.SlotFrame == null) return;

            if (_pickingAlly)
            {
                if (hc.IsAllyFocused)
                {
                    hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardTarget;
                    hc.TargetLiftY = 14f;
                }
                else if (hc.IsAllyEligible)
                {
                    hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardActive;
                    hc.TargetLiftY = 4f;
                }
                else
                {
                    hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardDown;
                    hc.TargetLiftY = 0f;
                }
                if (hc.ActiveTag != null) hc.ActiveTag.SetActive(false);
                if (hc.AllyCursorArrow != null) hc.AllyCursorArrow.SetActive(hc.IsAllyFocused);
                if (hc.TouchConfirmBadge != null)
                    hc.TouchConfirmBadge.SetActive(ActiveInputMode == BattleInputMode.Touch && _touchPendingAllyIdx == hc.Index && hc.IsAllyEligible);

                var cg = hc.CardShiftRect.GetComponent<CanvasGroup>();
                if (cg == null) cg = hc.CardShiftRect.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = hc.IsAllyEligible ? 1f : 0.44f;
                return;
            }

            var existingCg = hc.CardShiftRect.GetComponent<CanvasGroup>();
            if (existingCg != null) existingCg.alpha = 1f;
            if (hc.AllyCursorArrow != null) hc.AllyCursorArrow.SetActive(false);
            if (hc.TouchConfirmBadge != null) hc.TouchConfirmBadge.SetActive(false);

            if (hc.IsDown)
            {
                hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardDown;
                hc.TargetLiftY = 0f;
            }
            else if (hc.IsActiveTurn)
            {
                hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardActive;
                hc.TargetLiftY = 12f;
            }
            else if (hc.IsDanger)
            {
                hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardDanger;
                hc.TargetLiftY = 0f;
            }
            else
            {
                hc.SlotFrame.sprite = JRPGUiArt.BattleHeroCardIdle;
                hc.TargetLiftY = 0f;
            }

            if (hc.ActiveTag != null) hc.ActiveTag.SetActive(hc.IsActiveTurn);
            if (hc.NameText != null) hc.NameText.color = hc.IsDown ? TextMuted : (hc.IsActiveTurn ? GoldLight : TextWarm);
        }

        private void UpdateEnemyPlateHighlights()
        {
            int count = _enemyPlates.Count;
            for (int i = 0; i < count; i++)
            {
                var ep = _enemyPlates[i];
                bool sel = i == _selectedEnemyIdx;
                if (ep.PlateBg != null)
                    ep.PlateBg.sprite = sel ? JRPGUiArt.BattleEnemyPlateSelected : JRPGUiArt.BattleEnemyPlateBg;

                if (sel)
                {
                    ep.FootRect.sizeDelta = new Vector2(212, 46);
                    ep.HpLabel.gameObject.SetActive(true);
                    ep.NameLabel.gameObject.SetActive(true);
                    ep.NameLabel.fontSize = 15;
                    float left = ep.BossCrown != null && ep.BossCrown.activeSelf ? 27f : 10f;
                    SetRect(ep.NameLabel.rectTransform, 0, 1, 1, 1, left, -96, 0, 22, 0, -4);
                    SetRect(ep.HpTrackRect, 0, 0, 1, 0, 10, -10, 0, 9, 7, 0);
                }
                else
                {
                    // Compact sleek plate on non-selected enemies (even cleaner when 4-5 enemies swarm!)
                    bool compactSwarm = count >= 4;
                    ep.FootRect.sizeDelta = compactSwarm ? new Vector2(126, 32) : new Vector2(146, 36);
                    ep.HpLabel.gameObject.SetActive(false);
                    ep.NameLabel.gameObject.SetActive(true);
                    ep.NameLabel.fontSize = compactSwarm ? 12 : 13;
                    float left = ep.BossCrown != null && ep.BossCrown.activeSelf ? 24f : 8f;
                    SetRect(ep.NameLabel.rectTransform, 0, 1, 1, 1, left, -8, 0, 18, 0, -2);
                    SetRect(ep.HpTrackRect, 0, 0, 1, 0, 8, -8, 0, 7, 5, 0);
                }
            }
            UpdateTurnOrderTargetHighlight();
        }

        private void RefreshDeviceHintVisuals()
        {
            var mode = ActiveInputMode;
            bool showKeycaps = mode != BattleInputMode.Touch;

            // Speed button shortcut badge & balanced Touch centering
            if (_speedKeyBadge != null) _speedKeyBadge.SetActive(showKeycaps);
            if (_speedKeyBadgeText != null) _speedKeyBadgeText.text = mode == BattleInputMode.Gamepad ? "RB" : "F";
            if (_speedBtnBg != null)
                SetRect(_speedBtnBg.rectTransform, 1, 1, 1, 1, -28, 0, showKeycaps ? 212f : 172f, 48, 0, -20);
            if (_speedBtnText != null)
                StretchFull(_speedBtnText.rectTransform, 42, showKeycaps ? 50 : 18, 0, 2);

            // Main command row shortcut badges
            string[] kbKeys = { "1", "2", "3", "4" };
            string[] padKeys = { "A", "X", "Y", "LB" };
            for (int i = 0; i < _mainCmdRows.Count && i < 4; i++)
            {
                var r = _mainCmdRows[i];
                if (r.KeyBadge != null) r.KeyBadge.SetActive(showKeycaps && r.Enabled);
                if (r.KeyBadgeText != null) r.KeyBadgeText.text = mode == BattleInputMode.Gamepad ? padKeys[i] : kbKeys[i];
            }

            // Drawer back button shortcut text
            string backHint = mode == BattleInputMode.Touch ? "←  返回"
                : (mode == BattleInputMode.Gamepad ? "←  返回  [B]" : "←  返回  [Esc]");
            if (_skillBackKeyText != null) _skillBackKeyText.text = backHint;
            if (_itemBackKeyText != null) _itemBackKeyText.text = backHint;

            // Victory / Outcome button prompt
            if (_outcomeContinueText != null)
            {
                _outcomeContinueText.text = mode switch
                {
                    BattleInputMode.Gamepad => "继续冒险 ▶   [A]",
                    BattleInputMode.Touch => "继续冒险 ▶",
                    _ => "继续冒险 ▶   [Space]",
                };
            }

            // Bottom-center adaptive prompt footer (hidden on Touch!)
            if (_inputHintBar != null)
            {
                bool showFooter = showKeycaps && !IsOutcomeVisible && (_commandPanel != null && _commandPanel.activeSelf || _pickingAlly);
                _inputHintBar.SetActive(showFooter);
                if (showFooter && _inputHintText != null)
                {
                    if (_pickingAlly)
                    {
                        _inputHintText.text = mode == BattleInputMode.Gamepad
                            ? "✚ 切换队友   ·   [A] 确认目标   ·   [B] 返回"
                            : "←→ / 点击 选择队友   ·   Enter 确认   ·   Esc / 右键 返回";
                    }
                    else if (IsSkillDrawerOpen || IsItemDrawerOpen)
                    {
                        _inputHintText.text = mode == BattleInputMode.Gamepad
                            ? "✚ 浏览列表   ·   [A] 确认施放   ·   [B] 返回   ·   [RB] 倍速"
                            : "↑↓ 选择   ·   ←→ 换目标   ·   Enter 确认   ·   Esc / 右键 返回";
                    }
                    else
                    {
                        _inputHintText.text = mode == BattleInputMode.Gamepad
                            ? "✚ 选指令/目标   ·   [A] 确认   ·   [X] 魔法   ·   [Y] 物品   ·   [RB] 倍速"
                            : "↑↓ 选指令   ·   ←→ 切目标   ·   Enter 确认   ·   1-4 快捷   ·   F 倍速";
                    }
                }
            }
        }

        private void SetCommandPanelExpanded(bool expanded)
        {
            if (_commandPanelRect == null) return;
            float w = expanded ? 444f : 326f;
            float h = expanded ? 304f : 292f;
            SetRect(_commandPanelRect, 0, 0, 0, 0, 32, 0, w, h, 44, 0);
            if (_detailStripRect != null)
                SetRect(_detailStripRect, 0, 0, 0, 0, 32, 0, w, 66, 44 + h + 8f, 0);
        }

        private Texture2D LoadTextureCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_texCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) tex.filterMode = FilterMode.Point;
            _texCache[resourcePath] = tex;
            return tex;
        }

        private Texture2D LoadHeroAvatar(int actorId, out Rect uvRect, bool headCrop)
        {
            uvRect = new Rect(0f, 0f, 1f, 1f);
            var def = _db?.GetActor(actorId);

            if (def != null && !string.IsNullOrEmpty(def.PortraitSprite))
            {
                var customPort = LoadTextureCached(def.PortraitSprite);
                if (customPort != null) return customPort;
            }

            // New 512x512 HD-2D cel-shaded bust portraits (Resources/HD/portrait/{spriteId})
            int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(actorId, 1, 5);
            var hdPortrait = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadPortrait(spId);
            if (hdPortrait != null)
            {
                uvRect = headCrop
                    ? new Rect(0.16f, 0.38f, 0.68f, 0.60f)
                    : new Rect(0.10f, 0.16f, 0.80f, 0.82f);
                return hdPortrait;
            }

            if (def != null && !string.IsNullOrEmpty(def.BattleSprite))
            {
                var customBattle = LoadTextureCached(def.BattleSprite);
                if (customBattle != null)
                {
                    int c = def.SpriteGridCols > 0 ? def.SpriteGridCols : 1;
                    int r = def.SpriteGridRows > 0 ? def.SpriteGridRows : 1;
                    if (c > 1 || r > 1)
                    {
                        float uW = 1f / c;
                        float vH = 1f / r;
                        int rowFromTop = r >= 3 ? 2 : 0;
                        float uX = RainbowEngine.Unity.HD2D.HD2DSpriteSource.GetIdleCol(c, r) * uW;
                        float hFrac = headCrop ? 0.78f : 1f;
                        uvRect = new Rect(uX, 1f - (rowFromTop + hFrac) * vH, uW, vH * hFrac);
                    }
                    return customBattle;
                }
            }

            var walk = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadWalkSheet(spId, def != null ? def.FieldSprite : null);
            var spTex = walk.Texture;
            if (spTex != null)
            {
                int cols = def != null && def.SpriteGridCols > 0 ? def.SpriteGridCols : Mathf.Max(1, walk.Cols);
                int rows = def != null && def.SpriteGridRows > 0 ? def.SpriteGridRows : Mathf.Max(1, walk.Rows);
                float uW = 1f / cols;
                float vH = 1f / rows;
                int rowFromTop = rows >= 3 ? 2 : 0;
                float uX = RainbowEngine.Unity.HD2D.HD2DSpriteSource.GetIdleCol(cols, rows) * uW;
                float hFrac = headCrop ? 0.78f : 1f;
                uvRect = new Rect(uX, 1f - (rowFromTop + hFrac) * vH, uW, vH * hFrac);
                return spTex;
            }

            int imgId = def != null && def.FighterImgId > 0 ? def.FighterImgId : (59 + Mathf.Clamp(actorId, 1, 5));
            return RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighterById(imgId);
        }

        private Texture2D LoadEnemyIcon(int actorId, out Rect uvRect)
        {
            uvRect = new Rect(0f, 0f, 1f, 1f);
            var def = _db?.GetActor(actorId);
            if (def != null && !string.IsNullOrEmpty(def.PortraitSprite))
            {
                var p = LoadTextureCached(def.PortraitSprite);
                if (p != null) return p;
            }
            if (def != null && def.FighterImgId > 0)
            {
                var bossPort = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadBossPortrait(def.FighterImgId);
                if (bossPort != null)
                {
                    uvRect = new Rect(0.08f, 0.14f, 0.84f, 0.84f);
                    return bossPort;
                }
            }
            if (def != null)
            {
                var fighter = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighter(def);
                if (fighter.Texture != null) return fighter.Texture;
            }
            int imgId = def != null && def.FighterImgId > 0 ? def.FighterImgId : 11;
            return RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighterById(imgId);
        }

        private void ClearDynamicElements()
        {
            for (int i = 0; i < _enemyPlates.Count; i++)
            {
                if (_enemyPlates[i].FootRect != null) Destroy(_enemyPlates[i].FootRect.gameObject);
                if (_enemyPlates[i].BodyHitRect != null) Destroy(_enemyPlates[i].BodyHitRect.gameObject);
                if (_enemyPlates[i].HeadCursorRect != null) Destroy(_enemyPlates[i].HeadCursorRect.gameObject);
            }
            _enemyPlates.Clear();

            for (int i = 0; i < _popups.Count; i++)
                if (_popups[i].Rect != null) Destroy(_popups[i].Rect.gameObject);
            _popups.Clear();

            if (_partyContainer != null)
            {
                for (int i = _partyContainer.childCount - 1; i >= 0; i--)
                    Destroy(_partyContainer.GetChild(i).gameObject);
            }
            _heroCards.Clear();
            _turnSlots.Clear();
            _skillRows.Clear();
            _itemRows.Clear();
            _victoryAnimRows.Clear();
        }

        private void BuildCanvasShell()
        {
            if (_canvas != null) return;
            var cGo = new GameObject("RainbowBattleHUD_Canvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();
            _canvasRect = cGo.GetComponent<RectTransform>();

            // 0. Subtle bottom cinema vignette so floating obsidian-gold docks integrate organically into the stage
            var vigGo = new GameObject("BottomCinemaVignette");
            vigGo.transform.SetParent(cGo.transform, false);
            _bottomVignette = vigGo.AddComponent<Image>();
            _bottomVignette.sprite = JRPGUiArt.BattleVignetteBottom;
            _bottomVignette.raycastTarget = false;
            SetRect(_bottomVignette.rectTransform, 0, 0, 1, 0, 0, 0, 0, 230, 0, 0);

            // 1. World-Tracked Overlay Layer stays full-canvas so WorldToCanvasPoint matches 1:1 on notched devices
            var ovGo = new GameObject("WorldOverlayLayer");
            ovGo.transform.SetParent(cGo.transform, false);
            _overlayLayer = ovGo.AddComponent<RectTransform>();
            StretchFull(_overlayLayer, 0, 0, 0, 0);

            // 2. SafeArea-fitted HUD Root
            _root = new GameObject("BattleHudRoot");
            _root.transform.SetParent(cGo.transform, false);
            _rootRect = _root.AddComponent<RectTransform>();
            StretchFull(_rootRect, 0, 0, 0, 0);
            _root.AddComponent<HD2DSafeAreaFitter>();

            // 2a. Top-Left Cinema Obsidian-Gold Round Ribbon + Extended CTB Diamond Strip
            var chevGo = new GameObject("ChevronTurnBanner");
            chevGo.transform.SetParent(_root.transform, false);
            var chevImg = chevGo.AddComponent<Image>();
            chevImg.sprite = JRPGUiArt.BattleRoundRibbon;
            chevImg.raycastTarget = false;
            SetRect(chevImg.rectTransform, 0, 1, 0, 1, 0, 0, 212, 52, 0, -18);

            var chevDot = new GameObject("RibbonDiamond").AddComponent<Image>();
            chevDot.transform.SetParent(chevGo.transform, false);
            chevDot.sprite = JRPGUiArt.GoldCursorDiamond;
            chevDot.raycastTarget = false;
            SetRect(chevDot.rectTransform, 0, 0.5f, 0, 0.5f, 14, 0, 14, 14, 0, 0);

            _turnBadgeText = MakeText("TurnBadge", chevGo.transform, "第 1 回合", 21, TextAnchor.MiddleCenter, GoldLight, false);
            AddShadow(_turnBadgeText.gameObject);
            StretchFull(_turnBadgeText.rectTransform, 28, 30, 0, 2);

            var tlGo = new GameObject("DiamondTurnStrip");
            tlGo.transform.SetParent(_root.transform, false);
            _turnOrderRect = tlGo.AddComponent<RectTransform>();
            SetRect(_turnOrderRect, 0, 1, 0, 1, 204, 0, 620, 80, 0, -8);
            var tlLayout = tlGo.AddComponent<HorizontalLayoutGroup>();
            tlLayout.spacing = 4;
            tlLayout.childAlignment = TextAnchor.MiddleLeft;
            tlLayout.childControlWidth = true;
            tlLayout.childControlHeight = true;
            tlLayout.childForceExpandWidth = false;
            tlLayout.childForceExpandHeight = false;
            _turnOrderContainer = tlGo.transform;

            // 2b. Top-Right Clean Speed Pill ONLY (debug VFX pack button permanently removed!)
            var spdGo = new GameObject("BtnSpeed");
            spdGo.transform.SetParent(_root.transform, false);
            _speedBtnBg = spdGo.AddComponent<Image>();
            _speedBtnBg.sprite = JRPGUiArt.BattleSpeedPill;
            _speedBtnBg.type = Image.Type.Sliced;
            SetRect(_speedBtnBg.rectTransform, 1, 1, 1, 1, -28, 0, 212, 48, 0, -20);
            var spdBtn = spdGo.AddComponent<Button>();
            spdBtn.onClick.AddListener(() => OnToggleDoubleSpeed?.Invoke());

            var clkImg = new GameObject("ClockIcon").AddComponent<Image>();
            clkImg.transform.SetParent(spdGo.transform, false);
            clkImg.sprite = JRPGUiArt.IconClock;
            clkImg.preserveAspect = true;
            clkImg.raycastTarget = false;
            SetRect(clkImg.rectTransform, 0, 0.5f, 0, 0.5f, 16, 0, 22, 22, 0, 0);

            _speedBtnText = MakeText("SpdLbl", spdGo.transform, "1× 原速", 19, TextAnchor.MiddleCenter, TextWarm, false);
            AddShadow(_speedBtnText.gameObject);
            StretchFull(_speedBtnText.rectTransform, 40, 50, 0, 2);

            var spdKey = MakePillBadge("SpdKeyBadge", spdGo.transform, "F", 13, GoldLight, new Color(0.14f, 0.18f, 0.30f, 0.92f));
            SetRect(spdKey.rectTransform, 1, 0.5f, 1, 0.5f, -12, 0, 34, 24, 0, 0);
            _speedKeyBadge = spdKey.gameObject;
            _speedKeyBadgeText = spdKey.GetComponentInChildren<Text>();

            // 2c. Octopath-Style Full-Width Ultimate Cut-In Banner
            _ultimateCutIn = new GameObject("UltimateCutInBanner");
            _ultimateCutIn.transform.SetParent(_root.transform, false);
            _ultimateCutInCg = _ultimateCutIn.AddComponent<CanvasGroup>();
            _ultimateCutInCg.blocksRaycasts = false;
            var uBg = _ultimateCutIn.AddComponent<Image>();
            uBg.color = new Color(0.03f, 0.05f, 0.11f, 0.86f);
            uBg.raycastTarget = false;
            SetRect(uBg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 108, 0, -108);

            _ultimateAccentLineTop = new GameObject("UltTrimTop").AddComponent<Image>();
            _ultimateAccentLineTop.transform.SetParent(_ultimateCutIn.transform, false);
            _ultimateAccentLineTop.color = GoldLight;
            _ultimateAccentLineTop.raycastTarget = false;
            SetRect(_ultimateAccentLineTop.rectTransform, 0, 1, 1, 1, 0, 0, 0, 3, 0, 0);

            _ultimateAccentLineBot = new GameObject("UltTrimBot").AddComponent<Image>();
            _ultimateAccentLineBot.transform.SetParent(_ultimateCutIn.transform, false);
            _ultimateAccentLineBot.color = GoldLight;
            _ultimateAccentLineBot.raycastTarget = false;
            SetRect(_ultimateAccentLineBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 3, 0, 0);

            _ultimateSubText = MakeText("UltSub", _ultimateCutIn.transform, "", 18, TextAnchor.MiddleCenter, GoldLight, false);
            AddShadow(_ultimateSubText.gameObject);
            SetRect(_ultimateSubText.rectTransform, 0, 1, 1, 1, 20, -20, 0, 30, 0, -10);

            _ultimateTitleText = MakeText("UltTitle", _ultimateCutIn.transform, "", 38, TextAnchor.MiddleCenter, Color.white, true);
            AddOutline(_ultimateTitleText.gameObject);
            SetRect(_ultimateTitleText.rectTransform, 0, 0, 1, 1, 20, -20, 0, 0, 8, -36);
            _ultimateCutIn.SetActive(false);

            // Screen Impact Flash & Encounter Curtain
            var flashGo = new GameObject("ImpactFlashOverlay");
            flashGo.transform.SetParent(cGo.transform, false);
            _impactFlashOverlay = flashGo.AddComponent<Image>();
            _impactFlashOverlay.color = Color.clear;
            _impactFlashOverlay.raycastTarget = false;
            StretchFull(_impactFlashOverlay.rectTransform, 0, 0, 0, 0);
            flashGo.SetActive(false);

            var curtainGo = new GameObject("EncounterCurtainOverlay");
            curtainGo.transform.SetParent(cGo.transform, false);
            _encounterCurtainOverlay = curtainGo.AddComponent<Image>();
            _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, 0f);
            _encounterCurtainOverlay.raycastTarget = false;
            StretchFull(_encounterCurtainOverlay.rectTransform, 0, 0, 0, 0);
            curtainGo.SetActive(false);

            // 2d. Top-Center Action Callout Banner
            _calloutBanner = MakeCinemaPanel("ActionCallout", _root.transform, detailStyle: true);
            SetRect(_calloutBanner.GetComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, 0, 0, 580, 50, 0, -86);
            _calloutText = MakeText("CalloutTxt", _calloutBanner.transform, "", 21, TextAnchor.MiddleCenter, GoldLight, false, bestFit: true, minBestFit: 15);
            AddShadow(_calloutText.gameObject);
            StretchFull(_calloutText.rectTransform, 20, 20, 4, 4);
            _calloutBanner.SetActive(false);

            // 2e. Floating Skill/Item/Command Detail Strip (above Command Panel)
            _detailStrip = MakeCinemaPanel("SkillDetailStrip", _root.transform, detailStyle: true);
            _detailStripRect = _detailStrip.GetComponent<RectTransform>();
            SetRect(_detailStripRect, 0, 0, 0, 0, 32, 0, 444, 66, 356, 0);

            _detailTitleText = MakeText("DetailTitle", _detailStrip.transform, "", 17, TextAnchor.MiddleLeft, GoldLight, false, bestFit: true, minBestFit: 13);
            AddShadow(_detailTitleText.gameObject);
            SetRect(_detailTitleText.rectTransform, 0, 1, 1, 1, 14, -186, 0, 24, 0, -7);

            var scopePill = MakePillBadge("ScopePill", _detailStrip.transform, "单体敌方", 13, TextWarm, new Color(0.14f, 0.22f, 0.36f, 0.92f));
            SetRect(scopePill.rectTransform, 1, 1, 1, 1, -94, 0, 82, 22, 0, -8);
            _detailScopeBadge = scopePill.gameObject;
            _detailScopeText = scopePill.GetComponentInChildren<Text>();

            var costPill = MakePillBadge("CostPill", _detailStrip.transform, "12 MP", 13, CyanLabel, new Color(0.08f, 0.16f, 0.28f, 0.94f));
            SetRect(costPill.rectTransform, 1, 1, 1, 1, -10, 0, 78, 22, 0, -8);
            _detailCostBadge = costPill.gameObject;
            _detailCostText = costPill.GetComponentInChildren<Text>();

            _detailDescText = MakeText("DetailDesc", _detailStrip.transform, "", 15, TextAnchor.MiddleLeft, TextWarm, false, bestFit: true, minBestFit: 12);
            AddShadow(_detailDescText.gameObject);
            SetRect(_detailDescText.rectTransform, 0, 0, 1, 0, 14, -12, 0, 24, 7, 0);
            _detailStrip.SetActive(false);

            // 2f. Bottom-Left Cinema Obsidian-Gold Command Deck
            _commandPanel = MakeCinemaPanel("CommandPanel", _root.transform, detailStyle: false);
            _commandPanelRect = _commandPanel.GetComponent<RectTransform>();
            SetRect(_commandPanelRect, 0, 0, 0, 0, 32, 0, 326, 292, 44, 0);

            var hdrDot = new GameObject("HdrDiamond").AddComponent<Image>();
            hdrDot.transform.SetParent(_commandPanel.transform, false);
            hdrDot.sprite = JRPGUiArt.GoldCursorDiamond;
            hdrDot.raycastTarget = false;
            SetRect(hdrDot.rectTransform, 0, 1, 0, 1, 16, 0, 14, 14, 0, -17);

            _commandTitle = MakeText("CmdTitle", _commandPanel.transform, "阿凯", 22, TextAnchor.MiddleLeft, GoldLight, false, bestFit: true, minBestFit: 16);
            AddShadow(_commandTitle.gameObject);
            SetRect(_commandTitle.rectTransform, 0, 1, 1, 1, 36, -86, 0, 38, 0, -5);

            var breadPill = MakePillBadge("Breadcrumb", _commandPanel.transform, "指令", 13, TextMuted, new Color(0.10f, 0.14f, 0.24f, 0.85f));
            SetRect(breadPill.rectTransform, 1, 1, 1, 1, -14, 0, 62, 24, 0, -12);
            _commandBreadcrumb = breadPill.GetComponentInChildren<Text>();

            var cmdDiv = new GameObject("CmdDivider").AddComponent<Image>();
            cmdDiv.transform.SetParent(_commandPanel.transform, false);
            cmdDiv.color = DividerGold;
            cmdDiv.raycastTarget = false;
            SetRect(cmdDiv.rectTransform, 0, 1, 1, 1, 14, -14, 0, 1.5f, 0, -46);

            _mainCmdList = new GameObject("MainCmdList");
            _mainCmdList.transform.SetParent(_commandPanel.transform, false);
            SetRect(_mainCmdList.AddComponent<RectTransform>(), 0, 0, 1, 1, 12, -12, 0, 0, 12, -52);
            var cmdVl = _mainCmdList.AddComponent<VerticalLayoutGroup>();
            cmdVl.spacing = 6;
            cmdVl.childControlWidth = true;
            cmdVl.childControlHeight = true;
            cmdVl.childForceExpandWidth = true;
            cmdVl.childForceExpandHeight = true;

            _mainCmdRows.Clear();
            _mainCmdRows.Add(CreateMainCommandRow(0, "BtnAttack", "攻击", JRPGUiArt.IconSword, "1"));
            _mainCmdRows.Add(CreateMainCommandRow(1, "BtnSkill", "魔法", JRPGUiArt.IconMagicBook, "2"));
            _mainCmdRows.Add(CreateMainCommandRow(2, "BtnItem", "物品", JRPGUiArt.IconPotion, "3"));
            var runRow = CreateMainCommandRow(3, "BtnRun", "逃跑", JRPGUiArt.IconBoot, "4", addDisabledTag: true);
            _mainCmdRows.Add(runRow);
            _runBtn = runRow.Button;

            _skillDrawer = CreateScrollableDrawer("SkillDrawer", _commandPanel.transform, out _skillScrollRect, out _skillListContainer, out _skillBackKeyText, () => CancelCurrentLayer(false));
            _itemDrawer = CreateScrollableDrawer("ItemDrawer", _commandPanel.transform, out _itemScrollRect, out _itemListContainer, out _itemBackKeyText, () => CancelCurrentLayer(false));

            // 2g. Bottom-Right Cinema Party Dock (No redundant header bar — lets 512x512 cel portraits shine!)
            var partyDock = new GameObject("PartyStatusDock");
            partyDock.transform.SetParent(_root.transform, false);
            _partyDockRect = partyDock.AddComponent<RectTransform>();
            SetRect(_partyDockRect, 1, 0, 1, 0, -32, 0, 1120, 166, 44, 0);

            var pLayout = partyDock.AddComponent<HorizontalLayoutGroup>();
            pLayout.spacing = 10;
            pLayout.childAlignment = TextAnchor.LowerRight;
            pLayout.childControlWidth = true;
            pLayout.childControlHeight = true;
            pLayout.childForceExpandWidth = true;
            pLayout.childForceExpandHeight = false;
            _partyContainer = partyDock.transform;

            // 2h. Adaptive Bottom-Center Subtle Input Prompt Ribbon (auto-hidden on Touch!)
            var hintBg = MakePillBadge("InputHintFooter", _root.transform, "", 14, TextMuted, new Color(0.03f, 0.05f, 0.11f, 0.78f));
            SetRect(hintBg.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 740, 28, 8, 0);
            _inputHintBar = hintBg.gameObject;
            _inputHintText = hintBg.GetComponentInChildren<Text>();
            _inputHintBar.SetActive(false);

            // 3. Cinema Outcome & Victory Celebration Modal
            BuildOutcomeModal();
        }

        private void BuildOutcomeModal()
        {
            _outcomeBackdrop = new GameObject("OutcomeBackdrop");
            _outcomeBackdrop.transform.SetParent(_root.transform, false);
            var bdImg = _outcomeBackdrop.AddComponent<Image>();
            bdImg.color = new Color(0.02f, 0.03f, 0.08f, 0.68f);
            StretchFull(bdImg.rectTransform, 0, 0, 0, 0);

            _outcomePanel = MakeCinemaPanel("OutcomeModal", _outcomeBackdrop.transform, detailStyle: false);
            _outcomePanelRect = _outcomePanel.GetComponent<RectTransform>();
            SetRect(_outcomePanelRect, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 940, 560, 0, 0);

            _outcomeTitle = MakeText("OutTitle", _outcomePanel.transform, "✦   战 斗 胜 利   ✦", 32, TextAnchor.MiddleCenter, GoldLight, false);
            AddShadow(_outcomeTitle.gameObject);
            SetRect(_outcomeTitle.rectTransform, 0, 1, 1, 1, 24, -24, 0, 54, 0, -14);

            var outDiv = new GameObject("OutDivider").AddComponent<Image>();
            outDiv.transform.SetParent(_outcomePanel.transform, false);
            outDiv.color = DividerGold;
            outDiv.raycastTarget = false;
            SetRect(outDiv.rectTransform, 0, 1, 1, 1, 32, -32, 0, 1.5f, 0, -72);

            // Simple text body (for Escaped / Defeat / custom messages)
            _outcomeBody = MakeText("OutBody", _outcomePanel.transform, "", 21, TextAnchor.MiddleCenter, TextWarm, false, bestFit: true, minBestFit: 16);
            _outcomeBody.lineSpacing = 1.32f;
            SetRect(_outcomeBody.rectTransform, 0, 0, 1, 1, 36, -36, 0, 0, 88, -86);

            // Rich Victory Celebration Body (EXP, Gold, Loot Chips, HeroLevelUpDelta Cards)
            _victoryRichRoot = new GameObject("VictoryRichRoot");
            _victoryRichRoot.transform.SetParent(_outcomePanel.transform, false);
            StretchFull(_victoryRichRoot.AddComponent<RectTransform>(), 28, 28, 82, 82);

            // Rewards Summary Row (EXP + Gold)
            var rewRow = new GameObject("RewardsSummaryRow");
            rewRow.transform.SetParent(_victoryRichRoot.transform, false);
            SetRect(rewRow.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 44, 0, 0);
            var rewHl = rewRow.AddComponent<HorizontalLayoutGroup>();
            rewHl.spacing = 16;
            rewHl.childAlignment = TextAnchor.MiddleCenter;
            rewHl.childControlWidth = false;
            rewHl.childControlHeight = false;

            var expPill = MakePillBadge("ExpGainPill", rewRow.transform, "+0 EXP", 20, HealText, new Color(0.07f, 0.22f, 0.20f, 0.92f));
            expPill.rectTransform.sizeDelta = new Vector2(220, 40);
            _victoryExpValText = expPill.GetComponentInChildren<Text>();

            var goldPill = MakePillBadge("GoldGainPill", rewRow.transform, "+0 G", 20, GoldLight, new Color(0.24f, 0.18f, 0.07f, 0.92f));
            goldPill.rectTransform.sizeDelta = new Vector2(200, 40);
            _victoryGoldValText = goldPill.GetComponentInChildren<Text>();

            // Loot Drop Chips Row
            _victoryDropsRow = new GameObject("VictoryDropsRow");
            _victoryDropsRow.transform.SetParent(_victoryRichRoot.transform, false);
            SetRect(_victoryDropsRow.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 38, 0, -50);
            var dropHl = _victoryDropsRow.AddComponent<HorizontalLayoutGroup>();
            dropHl.spacing = 10;
            dropHl.childAlignment = TextAnchor.MiddleCenter;
            dropHl.childControlWidth = false;
            dropHl.childControlHeight = false;
            var dropTag = MakeText("DropHdr", _victoryDropsRow.transform, "战利品：", 16, TextAnchor.MiddleRight, TextMuted, false);
            dropTag.rectTransform.sizeDelta = new Vector2(72, 32);
            var dropsInner = new GameObject("DropsInner");
            dropsInner.transform.SetParent(_victoryDropsRow.transform, false);
            var dInHl = dropsInner.AddComponent<HorizontalLayoutGroup>();
            dInHl.spacing = 8;
            dInHl.childAlignment = TextAnchor.MiddleLeft;
            dInHl.childControlWidth = true;
            dInHl.childControlHeight = false;
            dInHl.childForceExpandWidth = false;
            _victoryDropsContainer = dropsInner.transform;

            // Hero EXP & Level-Up Cards Vertical List
            var heroesList = new GameObject("VictoryHeroesList");
            heroesList.transform.SetParent(_victoryRichRoot.transform, false);
            StretchFull(heroesList.AddComponent<RectTransform>(), 0, 0, 94, 0);
            var hVl = heroesList.AddComponent<VerticalLayoutGroup>();
            hVl.spacing = 8;
            hVl.childAlignment = TextAnchor.UpperCenter;
            hVl.childControlWidth = true;
            hVl.childControlHeight = true;
            hVl.childForceExpandWidth = true;
            hVl.childForceExpandHeight = false;
            _victoryHeroesContainer = heroesList.transform;
            _victoryRichRoot.SetActive(false);

            // Bottom Tactile Gold-Rimmed Continue Button
            var contGo = new GameObject("BtnContinue");
            contGo.transform.SetParent(_outcomePanel.transform, false);
            var cImg = contGo.AddComponent<Image>();
            cImg.sprite = JRPGUiArt.BattleSpeedPillActive;
            cImg.type = Image.Type.Sliced;
            SetRect(cImg.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 290, 50, 20, 0);
            contGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (IsVictoryAnimating) FastForwardVictoryAnimation();
                else OnContinueAfterOutcome?.Invoke();
            });
            _outcomeContinueText = MakeText("Lbl", contGo.transform, "继续冒险 ▶   [Space]", 19, TextAnchor.MiddleCenter, GoldLight, false);
            AddShadow(_outcomeContinueText.gameObject);
            StretchFull(_outcomeContinueText.rectTransform, 10, 10, 0, 2);

            _outcomeBackdrop.SetActive(false);
        }

        private CommandRowEntry CreateMainCommandRow(int idx, string name, string label, Sprite icon, string keyHint, bool addDisabledTag = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_mainCmdList.transform, false);
            var bg = go.AddComponent<Image>();
            bg.sprite = JRPGUiArt.BattleCommandGlow;
            bg.color = new Color(1f, 1f, 1f, 0.01f);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                _mainCursorIdx = idx;
                RefreshMainCommandVisuals();
                ActivateMainCommand(idx);
            });
            AttachPointerHover(go, () =>
            {
                if (ActiveInputMode != BattleInputMode.Touch && _mainCursorIdx != idx)
                {
                    _mainCursorIdx = idx;
                    RefreshMainCommandVisuals();
                    OnMainCommandFocused?.Invoke(idx);
                }
            }, null);

            var ptr = new GameObject("GoldPointer").AddComponent<Image>();
            ptr.transform.SetParent(go.transform, false);
            ptr.sprite = JRPGUiArt.GoldCursorDiamond;
            ptr.raycastTarget = false;
            SetRect(ptr.rectTransform, 0, 0.5f, 0, 0.5f, 10, 0, 18, 18, 0, 0);
            ptr.gameObject.SetActive(false);

            var ic = new GameObject("Icon").AddComponent<Image>();
            ic.transform.SetParent(go.transform, false);
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            SetRect(ic.rectTransform, 0, 0.5f, 0, 0.5f, 38, 0, 26, 26, 0, 0);

            var t = MakeText("Label", go.transform, label, 22, TextAnchor.MiddleLeft, TextWarm, false);
            AddShadow(t.gameObject);
            StretchFull(t.rectTransform, 78, 88, 0, 2);

            var keyPill = MakePillBadge("KeyHint", go.transform, keyHint, 13, GoldLight, new Color(0.12f, 0.16f, 0.28f, 0.88f));
            SetRect(keyPill.rectTransform, 1, 0.5f, 1, 0.5f, -12, 0, 32, 24, 0, 0);

            GameObject disTag = null;
            if (addDisabledTag)
            {
                var dt = MakePillBadge("DisabledTag", go.transform, "不可逃跑", 12, DangerText, new Color(0.32f, 0.09f, 0.12f, 0.90f));
                SetRect(dt.rectTransform, 1, 0.5f, 1, 0.5f, -10, 0, 72, 24, 0, 0);
                disTag = dt.gameObject;
                disTag.SetActive(false);
            }

            return new CommandRowEntry
            {
                Index = idx,
                Button = btn,
                Bg = bg,
                Cursor = ptr.gameObject,
                Label = t,
                KeyBadge = keyPill.gameObject,
                KeyBadgeText = keyPill.GetComponentInChildren<Text>(),
                DisabledTag = disTag,
                Enabled = true,
            };
        }

        private GameObject CreateScrollableDrawer(string name, Transform parent, out ScrollRect scrollRect, out Transform contentContainer, out Text backText, Action onBack)
        {
            var drawer = new GameObject(name);
            drawer.transform.SetParent(parent, false);
            var sdRt = drawer.AddComponent<RectTransform>();
            SetRect(sdRt, 0, 0, 1, 1, 12, -12, 0, 0, 10, -52);

            var vpGo = new GameObject("Viewport");
            vpGo.transform.SetParent(drawer.transform, false);
            var vpRt = vpGo.AddComponent<RectTransform>();
            SetRect(vpRt, 0, 0, 1, 1, 0, 0, 0, 0, 48, 0);
            vpGo.AddComponent<RectMask2D>();
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.005f);

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(vpGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var vl = contentGo.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 5;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect = vpGo.AddComponent<ScrollRect>();
            scrollRect.viewport = vpRt;
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.135f;
            scrollRect.scrollSensitivity = 36f;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.08f;

            // Touch-friendly bottom Back bar (height 44px!)
            var backGo = new GameObject($"Btn{name}Back");
            backGo.transform.SetParent(drawer.transform, false);
            var backBg = backGo.AddComponent<Image>();
            backBg.sprite = JRPGUiArt.BattleSpeedPill;
            backBg.type = Image.Type.Sliced;
            SetRect(backBg.rectTransform, 0, 0, 1, 0, 0, 0, 0, 42, 0, 0);
            var backBtn = backGo.AddComponent<Button>();
            backBtn.onClick.AddListener(() => onBack?.Invoke());
            backText = MakeText("BackLbl", backGo.transform, "←  返回  [Esc]", 16, TextAnchor.MiddleCenter, GoldLight, false);
            AddShadow(backText.gameObject);
            StretchFull(backText.rectTransform, 10, 10, 0, 2);

            drawer.SetActive(false);
            contentContainer = contentGo.transform;
            return drawer;
        }

        private BuffSlotUi CreateBuffSlot(Transform parent, Sprite icon, Color bgTint)
        {
            var go = new GameObject("BuffPill");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(44, 22);

            var bg = go.AddComponent<Image>();
            bg.sprite = JRPGUiArt.BattlePillBadge;
            bg.type = Image.Type.Sliced;
            bg.color = bgTint;
            bg.raycastTarget = false;

            var ic = new GameObject("Icon").AddComponent<Image>();
            ic.transform.SetParent(go.transform, false);
            ic.sprite = icon;
            ic.preserveAspect = true;
            ic.raycastTarget = false;
            SetRect(ic.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 16, 16, 0, 0);

            var txt = MakeText("Turns", go.transform, "3", 13, TextAnchor.MiddleRight, Color.white, true);
            AddShadow(txt.gameObject);
            StretchFull(txt.rectTransform, 20, 6, 0, 1);

            go.SetActive(false);
            return new BuffSlotUi { Root = go, Bg = bg, Icon = ic, TurnsText = txt };
        }

        private static void UpdateBuffSlot(BuffSlotUi slot, int turns)
        {
            if (slot == null || slot.Root == null) return;
            bool active = turns > 0;
            slot.Root.SetActive(active);
            if (active && slot.TurnsText != null)
                slot.TurnsText.text = turns.ToString();
        }

        private Image MakePillBadge(string name, Transform parent, string text, int fontSize, Color textColor, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.BattlePillBadge;
            img.type = Image.Type.Sliced;
            img.color = bgColor;
            img.raycastTarget = false;

            var t = MakeText("Text", go.transform, text, fontSize, TextAnchor.MiddleCenter, textColor, false, bestFit: true, minBestFit: 10);
            AddShadow(t.gameObject);
            StretchFull(t.rectTransform, 6, 6, 1, 1);
            return img;
        }

        private static void AttachPointerHover(GameObject target, Action onEnter, Action onExit)
        {
            if (target == null) return;
            var trigger = target.GetComponent<EventTrigger>();
            if (trigger == null) trigger = target.AddComponent<EventTrigger>();
            if (onEnter != null)
            {
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                entry.callback.AddListener(_ => onEnter());
                trigger.triggers.Add(entry);
            }
            if (onExit != null)
            {
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                entry.callback.AddListener(_ => onExit());
                trigger.triggers.Add(entry);
            }
        }

        private static GameObject MakeCinemaPanel(string name, Transform parent, bool detailStyle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = detailStyle ? JRPGUiArt.BattleDetailPanel : JRPGUiArt.BattleGlassPanel;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            return go;
        }

        private static Image MakeSlicedImage(string name, Transform parent, Sprite sp, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        private Text MakeText(string name, Transform parent, string txt, int fontSize, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 12)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font != null ? _font : JRPGUiArt.GameFont;
            t.text = txt;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            if (bestFit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = Mathf.Max(10, minBestFit);
                t.resizeTextMaxSize = fontSize;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Truncate;
            }
            else
            {
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
            }
            t.raycastTarget = false;
            return t;
        }

        private static void AddShadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0.01f, 0.02f, 0.05f, 0.92f);
            s.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private static void AddOutline(GameObject go)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.02f, 0.06f, 0.96f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void StretchFull(RectTransform rt, float left, float right, float top, float bottom)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetRect(RectTransform rt, float axMin, float ayMin, float axMax, float ayMax,
            float leftOrPosX, float right, float width, float height, float bottom, float topOrPosY)
        {
            rt.anchorMin = new Vector2(axMin, ayMin);
            rt.anchorMax = new Vector2(axMax, ayMax);
            if (Mathf.Approximately(axMin, axMax) && Mathf.Approximately(ayMin, ayMax))
            {
                rt.pivot = new Vector2(axMin, ayMin);
                rt.anchoredPosition = new Vector2(leftOrPosX, ayMin > 0.5f ? topOrPosY : bottom);
                rt.sizeDelta = new Vector2(width, height);
            }
            else if (Mathf.Approximately(ayMin, ayMax))
            {
                rt.pivot = new Vector2(0.5f, ayMin);
                rt.offsetMin = new Vector2(leftOrPosX, ayMin > 0.5f ? topOrPosY - height : bottom);
                rt.offsetMax = new Vector2(right, ayMin > 0.5f ? topOrPosY : bottom + height);
            }
            else if (Mathf.Approximately(axMin, axMax))
            {
                rt.pivot = new Vector2(axMin, 0.5f);
                rt.offsetMin = new Vector2(leftOrPosX, bottom);
                rt.offsetMax = new Vector2(leftOrPosX + width, topOrPosY);
            }
            else
            {
                rt.offsetMin = new Vector2(leftOrPosX, bottom);
                rt.offsetMax = new Vector2(right, topOrPosY);
            }
        }
    }
}
