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
    /// Borderless Editorial Cinema HD-2D Battle HUD (Issue #48 — Approved v2):
    /// - Zero closed boxes: feathered dark-ink atmospheric veils let the 5-layer battle diorama breathe
    /// - Whisper-thin tapering antique champagne-gold hairlines & crisp 4-point star cursor (✦)
    /// - Editorial Songti font (思源宋体 SemiBold SourceHanSerifSC-SemiBold.otf) + Cinzel Bold numerals with pure single-language typography
    /// - Laser-straight vertical alignment axis (left: 76px) + top-aligned dual-column skill/item drawer
    /// - Floating bottom-feathered 512x512 HD cel bust portraits + razor-thin 3.5px bars + etched diamond Buffs
    /// - Full KB+M / Gamepad / Mobile Touch & SafeArea navigation + 1:1 original cursor memory + Letterbox Victory
    /// </summary>
    public sealed partial class HD2DBattleHud : MonoBehaviour
    {
        private static readonly Color IvoryMain = new Color(0.98f, 0.96f, 0.92f, 1.00f);
        private static readonly Color IvoryIdle = new Color(0.94f, 0.92f, 0.87f, 0.88f);
        private static readonly Color IvoryMuted = new Color(0.88f, 0.85f, 0.79f, 0.84f);
        private static readonly Color GoldFocus = new Color(1.00f, 0.91f, 0.68f, 1.00f);
        private static readonly Color GoldSub = new Color(0.94f, 0.85f, 0.64f, 0.92f);
        private static readonly Color HpGold = new Color(0.95f, 0.84f, 0.50f, 1.00f);
        private static readonly Color HpDanger = new Color(0.95f, 0.44f, 0.40f, 1.00f);
        private static readonly Color HpEnemyRed = new Color(0.86f, 0.27f, 0.25f, 1.00f);
        private static readonly Color HpEnemyLowRed = new Color(0.95f, 0.39f, 0.22f, 1.00f);
        private static readonly Color MpCerulean = new Color(0.58f, 0.84f, 0.96f, 1.00f);
        private static readonly Color ExpJade = new Color(0.56f, 0.88f, 0.74f, 1.00f);
        private static readonly Color CoralDisabled = new Color(0.92f, 0.50f, 0.46f, 0.90f);
        private static readonly Color SlateDown = new Color(0.76f, 0.78f, 0.83f, 0.84f);

        private const float LeftAxisX = 56f;
        private const float RightMarginX = 44f;
        private const float BottomAxisY = 38f;
        // Issue #92 (C-1): lower party dock -8px vs CommandPanel so internal card padding + active lift don't float above left commands (matches exploration PartyStrip y=30)
        private const float PartyDockBottomY = 30f;
        private const float PartyDockHeight = 166f;
        private const float PartyCardHeight = 164f;
        private const float ActiveTurnLiftY = 16f;
        private const float AllyFocusedLiftY = 12f;
        private const float PortraitOutlinePadPx = 5f;

        private static float GetPartyCardBustSize(int heroCount) => heroCount >= 4 ? 136f : 140f;
        private static float GetPartyCardStatsLeft(int heroCount) => heroCount >= 4 ? 154f : 158f;
        private static float GetDesiredPartyDockWidth(int heroCount)
            => heroCount <= 1 ? 330f : (heroCount == 2 ? 680f : (heroCount == 3 ? 1016f : 1340f));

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
        private Font _cinzelFont;
        private ContentDatabase _db;
        private GameState _state;
        private BattleSession _session;
        private HD2DBattleStage _stage;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private GameObject _root;
        private RectTransform _rootRect;
        private RectTransform _overlayLayer;
        private RectTransform _enemyBodyHitLayer;
        private RectTransform _enemyPlateLayer;
        private RectTransform _enemyCursorLayer;
        private RectTransform _popupLayer;

        // Atmospheric Ink Veils (Zero closed boxes!)
        private GameObject _veilsRoot;
        private RectTransform _veilBLRect;

        // Top-Left Editorial Turn + Continuous Gold-Wire CTB Diamond Timeline
        private GameObject _turnHeaderGo;
        private GameObject _timelineHostGo;
        private Text _turnBadgeText;
        private Transform _turnOrderContainer;
        private RectTransform _turnOrderRect;
        private Image _timelineWire;
        private readonly List<TurnSlotEntry> _turnSlots = new List<TurnSlotEntry>();

        // Top-Right Borderless Typographic Speed Control (Zero Debug VFX Button!)
        private RectTransform _speedHitRect;
        private Text _speedBtnText;
        private Image _speedUnderline;
        private GameObject _speedKeyBadge;
        private Text _speedKeyBadgeText;

        // Top-Center Floating Mist Callout Banner
        private GameObject _calloutBanner;
        private Text _calloutText;
        private float _calloutTimer;

        // Ultimate Cut-In & Screen Effects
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
        private float _impactFlashPeakAlpha = 0.24f;

        private Image _encounterCurtainOverlay;
        private float _curtainTimer;
        private float _curtainDuration;
        private bool _curtainFadeOut;

        // World-Tracked Borderless Enemy Nameplates + Full-Body Hitboxes + Damage Popups
        private readonly List<EnemyPlate> _enemyPlates = new List<EnemyPlate>();
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();

        // Bottom-Left Laser-Aligned Borderless Command Deck + Dual-Column Drawer
        private GameObject _commandPanel;
        private RectTransform _commandPanelRect;
        private GameObject _mainDeckContainer;
        private Text _commandTitle;
        private Text _commandSubtitle;
        private readonly List<CommandRowEntry> _mainCmdRows = new List<CommandRowEntry>();
        private Button _runBtn;

        // Dual-Column Borderless Drawer Shell (Left Scrollable List + Right Top-Aligned Detail Note)
        private GameObject _drawerShell;
        private Text _drawerHeaderTitle;
        private Text _drawerHeaderSub;
        private GameObject _skillScrollHost;
        private ScrollRect _skillScrollRect;
        private Transform _skillListContainer;
        private readonly List<DrawerRowEntry> _skillRows = new List<DrawerRowEntry>();
        private GameObject _itemScrollHost;
        private ScrollRect _itemScrollRect;
        private Transform _itemListContainer;
        private readonly List<DrawerRowEntry> _itemRows = new List<DrawerRowEntry>();
        private Text _drawerBackText;

        private GameObject _detailCol;
        private Text _detailTitleText;
        private Text _detailScopeText;
        private Text _detailEffectKeyText;
        private Text _detailEffectValText;
        private Text _detailCostKeyText;
        private Text _detailCostValText;
        private Text _detailDescText;

        // Bottom-Right Borderless Architectural Party Ribbon
        private RectTransform _partyDockRect;
        private Transform _partyContainer;
        private HorizontalLayoutGroup _partyRowLayout;
        private readonly List<HeroCard> _heroCards = new List<HeroCard>();
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        // Quiet Bottom-Left Adaptive Control Legend (Aligned to LeftAxisX, hidden on Touch)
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

        private bool _pickingAlly;
        private bool _allyDeadOnly;
        private Action<int> _onAllyPicked;
        private Action _onAllyCancelled;

        // Cinema Letterbox Outcome & Victory Celebration
        private GameObject _outcomeBackdrop;
        private GameObject _outcomeSimpleRoot;
        private Text _outcomeSimpleTitle;
        private Text _outcomeSimpleBody;
        private Text _outcomeSimpleCta;
        private GameObject _victoryRichRoot;
        private Text _victoryTitleText;
        private Text _victoryExpValText;
        private Text _victoryGoldValText;
        private GameObject _victoryLootSep;
        private GameObject _victoryLootGroup;
        private Text _victoryLootValText;
        private Transform _victoryHeroesContainer;
        private Text _victoryCtaSubText;
        private bool _victoryAnimActive;
        private float _victoryAnimElapsed;
        private const float VictoryAnimDuration = 1.05f;
        private int _victoryTargetExp;
        private int _victoryTargetGold;
        private readonly List<VictoryHeroAnimRow> _victoryAnimRows = new List<VictoryHeroAnimRow>();

        public BattleInputMode ActiveInputMode => _simulatedInputMode ?? _inputMode;
        public bool IsPickingAlly => _pickingAlly;
        public bool IsSkillDrawerOpen => _drawerShell != null && _drawerShell.activeSelf && _skillScrollHost != null && _skillScrollHost.activeSelf;
        public bool IsItemDrawerOpen => _drawerShell != null && _drawerShell.activeSelf && _itemScrollHost != null && _itemScrollHost.activeSelf;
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
            public Text TurnsText;
        }

        private sealed class EnemyPlate
        {
            public int Index;
            public RectTransform FootRect;
            public CanvasGroup FootCanvasGroup;
            public Image MistBg;
            public RectTransform BodyHitRect;
            public RectTransform HeadCursorRect;
            public GameObject BossStar;
            public bool IsBoss;
            public Text NameLabel;
            public Text HpLabel;
            public Image HpTrackImage;
            public RectTransform HpTrackRect;
            public Image HpTrailFill;
            public Image HpFill;
            public GameObject CapLeft;
            public GameObject CapRight;
            public GameObject BuffRow;
            public BuffSlotUi AtkBuff;
            public BuffSlotUi DefBuff;
            public BuffSlotUi SpdBuff;
            public int DisplayedHp;
            public float VisualHpRatio = 1f;
            public float TrailHpRatio = 1f;
            public float PlateVisibility = 1f;
        }

        private sealed class HeroCard
        {
            public int Index;
            public RectTransform RootRect;
            public RectTransform ShiftRect;
            public CanvasGroup CardCg;
            public Image ActiveCardHighlight;
            public Image LiftDropShadow;
            public Image TopBeam;
            public Image TopFinial;
            public Image BottomBeam;
            public Image RadialAura;
            public RawImage PortraitRaw;
            public GameObject ActiveStar;
            public GameObject DownBadge;
            public GameObject TouchConfirmBadge;
            public GameObject AllyCursorArrow;
            public Text NameText;
            public Text LevelText;
            public Image HpTrailFill;
            public Image HpFill;
            public RectTransform HpEndCap;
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
            public Image Underline;
            public GameObject CursorStar;
            public Text Label;
            public Text DisabledTag;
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
            public string CostKey;
            public string CostVal;
            public string EffectSummary;
            public string FlavorDesc;
            public string DisabledReason;
            public Button Button;
            public Image Underline;
            public GameObject CursorStar;
            public Text Label;
            public Text RightMetaText;
            public RectTransform Rect;
        }

        public enum BattlePopupStyle
        {
            EnemyNormal = 0,
            Crit        = 1,
            AllyDamage  = 2,
            HealHp      = 3,
            HealMp      = 4,
            Revive      = 5,
            Miss        = 6,
            Buff        = 7,
        }

        private sealed class FloatingPopup
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public RectTransform ContentRect;
            public RectTransform[] DigitRects;
            public Image[] DigitImages;
            public Vector2[] DigitHomePos;
            public RectTransform TopBadgeRect;
            public CanvasGroup TopBadgeGroup;
            public Vector2 TopBadgeHomePos;
            public RectTransform SuffixRect;
            public CanvasGroup SuffixGroup;
            public Vector2 SuffixHomePos;
            public RectTransform FlareRect;
            public Image FlareImage;
            public Color FlareColor;
            public float FlareDuration;
            public Text Label;
            public Vector3 WorldAnchor;
            public bool FinishInRealtime;
            public float Age;
            public float Lifetime;
            public float PlaybackRate;
            public bool Rapid;
            public bool SimultaneousDigits;
            public float BaseScale;
            public Color BaseColor;
            public BattlePopupStyle Style;
            public float PushDirX;
        }

        // Cached bespoke Final Fantasy / HD-2D tall upright chiseled battle numeral atlas (13 cols x 5 rows, 80x96/cell)
        private const string DigitGlyphOrder = "0123456789+-!";
        private const int DigitAtlasCols = 13;
        private const int DigitAtlasRows = 5;
        private const int DigitCellW = 80;
        private const int DigitCellH = 96;
        private static readonly float[] DigitTightAdvance = { 42f, 26f, 40f, 37f, 44f, 36f, 40f, 38f, 40f, 40f, 29f, 26f, 16f };
        private static Sprite[,] _digitSprites;
        private static Sprite[] _recoveryUnits;
        private static Sprite _damageFlareSprite;
        private static bool _digitAtlasLoaded;

        private sealed class VictoryHeroAnimRow
        {
            public Image ExpFill;
            public Text ExpText;
            public GameObject DeltaGroup;
            public float StartRatio;
            public float EndRatio;
            public bool LeveledUp;
            public int ExpAfter;
            public int ExpNeedAfter;
        }

        public void Initialize(Font uiFont)
        {
            // Always prioritize the approved unified Chinese editorial Songti font (思源宋体 SemiBold)
            var editorial = JRPGUiArt.EditorialFont;
            _font = editorial != null ? editorial : (uiFont != null ? uiFont : JRPGUiArt.GameFont);
            _cinzelFont = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            BuildCanvasShell();
            Hide();
        }

        public void BindCursorMemory(BattleCursorMemory memory) => _cursorMemory = memory;

        public void NotifyInputMode(BattleInputMode mode)
        {
            if (_inputMode == mode) return;
            _inputMode = mode;
            if (!_simulatedInputMode.HasValue) RefreshDeviceHintVisuals();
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
            BindOrRefreshPrimaryBossHeader(snapTrail: true);
            RefreshDeviceHintVisuals();

            if (_veilsRoot != null) _veilsRoot.SetActive(true);
            if (_overlayLayer != null) _overlayLayer.gameObject.SetActive(true);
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
            ResetBossCinemaOnHide();
            ClearDynamicElements();
            if (_veilsRoot != null) _veilsRoot.SetActive(false);
            if (_overlayLayer != null) _overlayLayer.gameObject.SetActive(false);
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
                _speedBtnText.color = isDouble ? GoldFocus : IvoryMain;
            }
            if (_speedUnderline != null)
                _speedUnderline.color = isDouble ? GoldFocus : new Color(0.90f, 0.80f, 0.56f, 0.78f);
        }

        public void RefreshVfxPackButtonVisual() { }

        public void ShowUltimateCutIn(string casterName, string skillName, Color accentColor, float duration = 1.25f, bool isUltimate = true)
        {
            if (_ultimateCutIn == null) return;
            // Always suppress the top ActionCallout when the unified centered banner bar is active (ZERO duplicate skill titles!)
            if (_calloutBanner != null) _calloutBanner.SetActive(false);
            _calloutTimer = 0f;

            _ultimateDuration = Mathf.Max(0.45f, duration);
            _ultimateTimer = _ultimateDuration;
            if (_ultimateSubText != null) _ultimateSubText.text = isUltimate ? $"{casterName} · 奥义发动" : casterName;
            if (_ultimateTitleText != null)
            {
                _ultimateTitleText.text = $"✦  {skillName}  ✦";
                _ultimateTitleText.color = Color.Lerp(IvoryMain, accentColor, 0.25f);
            }
            if (_ultimateAccentLineTop != null) _ultimateAccentLineTop.color = accentColor;
            if (_ultimateAccentLineBot != null) _ultimateAccentLineBot.color = accentColor;
            _ultimateCutIn.SetActive(true);
            if (_ultimateCutInCg != null) _ultimateCutInCg.alpha = 0f;
        }

        public void TriggerImpactFlash(Color tint, float duration = 0.16f, float peakAlpha = 0.24f)
        {
            if (_impactFlashOverlay == null) return;
            _impactFlashColor = tint;
            _impactFlashDuration = Mathf.Max(0.06f, duration);
            _impactFlashPeakAlpha = Mathf.Clamp(peakAlpha, 0.04f, 0.55f);
            _impactFlashTimer = _impactFlashDuration;
            _impactFlashOverlay.gameObject.SetActive(true);
            _impactFlashOverlay.color = new Color(tint.r, tint.g, tint.b, _impactFlashPeakAlpha);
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
                SetLeftVeilExpanded(false);
                RefreshDeviceHintVisuals();
                return;
            }

            var hero = _session.Heroes[heroIndex];
            if (_commandPanel != null) _commandPanel.SetActive(true);
            if (_mainDeckContainer != null) _mainDeckContainer.SetActive(true);
            if (_drawerShell != null) _drawerShell.SetActive(false);
            SetLeftVeilExpanded(false);

            if (_commandTitle != null) _commandTitle.text = SpaceChars(hero.Name);
            if (_commandSubtitle != null) _commandSubtitle.text = "行动指令";

            if (_mainCmdRows.Count >= 4)
            {
                _mainCmdRows[3].Enabled = canRun;
                _mainCmdRows[3].DisabledReason = canRun ? "" : "本场战斗无法逃跑";
                if (_mainCmdRows[3].DisabledTag != null) _mainCmdRows[3].DisabledTag.gameObject.SetActive(!canRun);
            }

            PopulateSkillDrawer(hero);
            PopulateItemDrawer();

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
            SetLeftVeilExpanded(false);
            _focusedAllyIdx = ResolveInitialAllyFocus(deadOnly);

            if (_calloutBanner != null && _calloutText != null)
            {
                _calloutText.text = string.IsNullOrEmpty(promptText)
                    ? (deadOnly ? "✦ 请选择复活目标" : "✦ 请选择队友目标")
                    : promptText;
                _calloutBanner.SetActive(true);
                _calloutTimer = 999f;
            }
            UpdateHeroCardHighlights();
            UpdateTurnOrderTargetHighlight();
            RefreshDeviceHintVisuals();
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
                return _cursorMemory.ResolveAllyTarget(_session.Heroes[_activeHeroIdx].ActorId, eligible, smartFallback);
            return smartFallback;
        }

        public void CloseSubMenus() => CancelCurrentLayer(returnToParentDrawer: false);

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
                    ShowDrawerMode(isSkill: true);
                    RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
                }
                else if (backItem)
                {
                    ShowDrawerMode(isSkill: false);
                    RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
                }
                else
                {
                    if (_drawerShell != null) _drawerShell.SetActive(false);
                    if (_mainDeckContainer != null) _mainDeckContainer.SetActive(true);
                    SetLeftVeilExpanded(false);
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
                if (_drawerShell != null) _drawerShell.SetActive(false);
                if (_mainDeckContainer != null) _mainDeckContainer.SetActive(true);
                SetLeftVeilExpanded(false);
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

            ShowDrawerMode(isSkill: true);
            var ids = _skillRows.Select(r => r.EntityId).ToList();
            _drawerCursorIdx = _cursorMemory != null && ids.Count > 0
                ? _cursorMemory.ResolveSkillIndex(hero.ActorId, ids)
                : 0;
            if (_skillListContainer is RectTransform crt) LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
            RefreshDrawerFocusVisuals(_skillRows, _skillScrollRect);
            RefreshDeviceHintVisuals();
        }

        public void OpenItemDrawer()
        {
            if (_session == null || _activeHeroIdx < 0 || _activeHeroIdx >= _session.Heroes.Count) return;
            var hero = _session.Heroes[_activeHeroIdx];
            _cursorMemory?.RecordMainCommand(hero.ActorId, 2);
            _mainCursorIdx = 2;
            PopulateItemDrawer();

            ShowDrawerMode(isSkill: false);
            var ids = _itemRows.Select(r => r.EntityId).ToList();
            _drawerCursorIdx = _cursorMemory != null && ids.Count > 0
                ? _cursorMemory.ResolveItemIndex(hero.ActorId, ids)
                : 0;
            if (_itemListContainer is RectTransform crt) LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
            RefreshDrawerFocusVisuals(_itemRows, _itemScrollRect);
            RefreshDeviceHintVisuals();
        }

        private void ShowDrawerMode(bool isSkill)
        {
            if (_mainDeckContainer != null) _mainDeckContainer.SetActive(false);
            if (_drawerShell != null) _drawerShell.SetActive(true);
            if (_skillScrollHost != null) _skillScrollHost.SetActive(isSkill);
            if (_itemScrollHost != null) _itemScrollHost.SetActive(!isSkill);
            if (_drawerHeaderTitle != null) _drawerHeaderTitle.text = isSkill ? "魔 法" : "物 品";
            if (_drawerHeaderSub != null && _session != null && _activeHeroIdx >= 0 && _activeHeroIdx < _session.Heroes.Count)
                _drawerHeaderSub.text = _session.Heroes[_activeHeroIdx].Name;
            SetLeftVeilExpanded(true);
        }

        public void MoveCursorVertical(int delta)
        {
            if (delta == 0) return;
            if (_pickingAlly) { CycleFocusedAlly(delta); return; }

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
            if (_pickingAlly) { CycleFocusedAlly(delta); return true; }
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
                if (_drawerCursorIdx >= 0 && _drawerCursorIdx < _skillRows.Count) ActivateDrawerRow(_skillRows[_drawerCursorIdx]);
                return;
            }
            if (IsItemDrawerOpen)
            {
                if (_drawerCursorIdx >= 0 && _drawerCursorIdx < _itemRows.Count) ActivateDrawerRow(_itemRows[_drawerCursorIdx]);
                return;
            }
            if (_commandPanel != null && _commandPanel.activeSelf)
                ActivateMainCommand(_mainCursorIdx);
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
            SetLeftVeilExpanded(false);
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

        public int GetDisplayedHp(bool isPlayer, int index)
        {
            if (index < 0) return 0;
            if (isPlayer) return index < _heroCards.Count ? _heroCards[index].DisplayedHp : 0;
            return index < _enemyPlates.Count ? _enemyPlates[index].DisplayedHp : 0;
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
                if (hp >= 0) SyncBossHeaderOnHpUpdate(index, ep.DisplayedHp);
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
            BindOrRefreshPrimaryBossHeader(snapTrail: false);
            RefreshTurnOrder();
        }

        public void SetLogLines(IEnumerable<string> lines) { }

        private static void EnsureDamageDigitAtlas()
        {
            if (_digitAtlasLoaded && _digitSprites != null && _digitSprites[0, 0] != null) return;
            _digitAtlasLoaded = true;

            var atlasTex = Resources.Load<Texture2D>("HD/ui/battle_damage_digits");
            if (atlasTex != null && atlasTex.width >= DigitAtlasCols * DigitCellW && atlasTex.height >= DigitAtlasRows * DigitCellH)
            {
                atlasTex.filterMode = FilterMode.Bilinear;
                atlasTex.wrapMode = TextureWrapMode.Clamp;
                _digitSprites = new Sprite[DigitAtlasRows, DigitAtlasCols];
                for (int r = 0; r < DigitAtlasRows; r++)
                {
                    int py = (DigitAtlasRows - 1 - r) * DigitCellH;
                    for (int c = 0; c < DigitAtlasCols; c++)
                    {
                        var rect = new Rect(c * DigitCellW, py, DigitCellW, DigitCellH);
                        _digitSprites[r, c] = Sprite.Create(atlasTex, rect, new Vector2(0.5f, 0.5f), 100f);
                    }
                }
            }

            // Small caps baked with the same Cinzel weight, bevel and palette
            // as the digits. The rows are heal HP, restore MP and revival HP.
            var units = Resources.Load<Texture2D>("HD/ui/battle_recovery_units");
            if (units != null)
            {
                units.filterMode = FilterMode.Bilinear;
                _recoveryUnits = new Sprite[3];
                for (int i = 0; i < 3; ++i)
                {
                    var rect = new Rect(0, (2-i)*DigitCellH, i == 1 ? 122 : 110, DigitCellH);
                    _recoveryUnits[i] = Sprite.Create(units, rect, new Vector2(0.5f, 0.5f), 100f);
                }
            }

            var flareTex = Resources.Load<Texture2D>("HD/ui/battle_damage_flare");
            if (flareTex != null)
            {
                flareTex.filterMode = FilterMode.Bilinear;
                flareTex.wrapMode = TextureWrapMode.Clamp;
                _damageFlareSprite = Sprite.Create(flareTex, new Rect(0, 0, flareTex.width, flareTex.height), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        public void SpawnDamagePopup(Vector3 worldPos, string text, Color color, bool isBig)
        {
            BattlePopupStyle inferred = isBig ? BattlePopupStyle.Crit : BattlePopupStyle.EnemyNormal;
            if (!string.IsNullOrEmpty(text))
            {
                if (string.Equals(text, "MISS", StringComparison.OrdinalIgnoreCase)) inferred = BattlePopupStyle.Miss;
                else if (text.Contains("HP")) inferred = BattlePopupStyle.HealHp;
                else if (text.Contains("MP")) inferred = BattlePopupStyle.HealMp;
                else if (text.Contains("复活")) inferred = BattlePopupStyle.Revive;
            }
            SpawnCombatNumberPopup(worldPos, text, inferred, pushRight: false);
        }

        /// <summary>
        /// Tactical HD-2D floating battle number & callout popup:
        /// - Bespoke bold italic-serif metallic numeral atlas (0-9, +, -, !) with radiant outer glow
        /// - Horizontal luminous impact light-flare behind peak stamp
        /// - Anisotropic squash-and-stretch Crit slam + 45ms Normal stamp-and-tremor + steady readable hold!
        /// </summary>
        public void SpawnCombatNumberPopup(
            Vector3 worldPos,
            string primaryText,
            BattlePopupStyle style,
            bool pushRight = false,
            string topBadge = null,
            string rightSuffix = null,
            float displaySeconds = 0f,
            float size = 1f,
            bool rapid = false,
            bool simultaneousDigits = false)
        {
            if (_overlayLayer == null) return;
            EnsureDamageDigitAtlas();

            var rootGo = new GameObject($"DmgPopup_{style}");
            rootGo.transform.SetParent(_popupLayer != null ? _popupLayer : _overlayLayer, false);
            var rootRt = rootGo.AddComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(360f, 120f);
            var group = rootGo.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            group.alpha = 0f;

            // 1. Crisp impact glint ONLY on Crit / Revive / Buff (keeps Normal / Ally / Heal jewel-clean classic FF style!)
            RectTransform flareRt = null;
            Image flareImg = null;
            Color flareCol = Color.clear;
            float flareDur = 0.34f;
            bool useFlare = _damageFlareSprite != null
                && (style == BattlePopupStyle.Crit || style == BattlePopupStyle.Revive || style == BattlePopupStyle.Buff);
            if (useFlare)
            {
                var flareGo = new GameObject("ImpactLightFlare");
                flareGo.transform.SetParent(rootGo.transform, false);
                flareRt = flareGo.AddComponent<RectTransform>();
                flareImg = flareGo.AddComponent<Image>();
                flareImg.sprite = _damageFlareSprite;
                flareImg.raycastTarget = false;
                if (style == BattlePopupStyle.Crit)
                {
                    flareCol = new Color(1.0f, 0.86f, 0.38f, 0.90f);
                    flareRt.sizeDelta = new Vector2(270f, 54f);
                    flareDur = 0.38f;
                }
                else
                {
                    flareCol = new Color(1.0f, 0.92f, 0.50f, 0.78f);
                    flareRt.sizeDelta = new Vector2(205f, 40f);
                    flareDur = 0.36f;
                }
                flareImg.color = new Color(flareCol.r, flareCol.g, flareCol.b, 0f);
            }

            // 2. Main content container holding individually animated FF/HD-2D bouncing digit glyphs
            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(rootGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.sizeDelta = new Vector2(420f, 160f);

            int atlasRow = ResolveDigitAtlasRow(style);
            bool canRenderAtlasDigits = atlasRow >= 0 && _digitSprites != null && IsPureDigitString(primaryText);
            Text fallbackLabel = null;
            RectTransform[] digitRects = null;
            Image[] digitImages = null;
            Vector2[] digitHomePos = null;
            RectTransform topBadgeRt = null;
            CanvasGroup topBadgeGroup = null;
            Vector2 topBadgeHome = Vector2.zero;
            RectTransform suffixRt = null;
            CanvasGroup suffixGroup = null;
            Vector2 suffixHome = Vector2.zero;

            if (canRenderAtlasDigits)
            {
                // Tall crisp FF/HD-2D numerals (visible ink ~54..72px at 1080p!)
                float glyphH = style == BattlePopupStyle.Crit ? 104f
                    : (style == BattlePopupStyle.HealHp || style == BattlePopupStyle.HealMp ? 78f : 86f);
                float scaleFactor = glyphH / DigitCellH;
                float glyphW = DigitCellW * scaleFactor;
                float kerningTight = 0.96f;

                var validIndices = new List<int>(primaryText.Length);
                var advs = new List<float>(primaryText.Length);
                float totalW = 0f;
                for (int i = 0; i < primaryText.Length; i++)
                {
                    int gIdx = DigitGlyphOrder.IndexOf(primaryText[i]);
                    if (gIdx < 0) continue;
                    validIndices.Add(gIdx);
                    float adv = DigitTightAdvance[gIdx] * scaleFactor * kerningTight;
                    advs.Add(adv);
                    totalW += adv;
                }

                int count = validIndices.Count;
                digitRects = new RectTransform[count];
                digitImages = new Image[count];
                digitHomePos = new Vector2[count];

                int unitRow = rightSuffix == "MP" ? 1
                    : rightSuffix == "HP" ? (style == BattlePopupStyle.Revive ? 2 : 0) : -1;
                Sprite unit = unitRow < 0 ? null : _recoveryUnits?[unitRow];
                float unitScale = scaleFactor * 0.46f;
                float unitWidth = unit ? unit.rect.width * unitScale : 56f;
                float unitGap = 10f * scaleFactor;
                // Centre the number and its unit together. Reserve the full
                // advance even while the last digit grows from 80% to 100%.
                float suffixWidth = string.IsNullOrEmpty(rightSuffix) ? 0 : unitGap + unitWidth;
                float cursorX = -(totalW + suffixWidth) * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    var dGo = new GameObject($"D_{i}");
                    dGo.transform.SetParent(contentGo.transform, false);
                    var dRt = dGo.AddComponent<RectTransform>();
                    dRt.sizeDelta = new Vector2(glyphW, glyphH);
                    var home = new Vector2(cursorX + advs[i] * 0.5f, 0f);
                    dRt.anchoredPosition = home;
                    var dImg = dGo.AddComponent<Image>();
                    dImg.sprite = _digitSprites[atlasRow, validIndices[i]];
                    dImg.raycastTarget = false;
                    dImg.preserveAspect = true;
                    dImg.color = new Color(1f, 1f, 1f, 0f); // revealed sequentially by FF stagger cascade!
                    digitRects[i] = dRt;
                    digitImages[i] = dImg;
                    digitHomePos[i] = home;
                    cursorX += advs[i];
                }

                // Optional crisp micro-suffix (e.g. "HP" / "MP") riding the tail beat of the digit wave
                if (!string.IsNullOrEmpty(rightSuffix))
                {
                    var sGo = new GameObject("Suffix");
                    sGo.transform.SetParent(contentGo.transform, false);
                    suffixRt = sGo.AddComponent<RectTransform>();
                    suffixRt.pivot = new Vector2(0f, 0.5f);
                    suffixRt.sizeDelta = new Vector2(unitWidth, unit ? DigitCellH * unitScale : 34f);
                    suffixHome = new Vector2(cursorX + unitGap, -26f * (scaleFactor - unitScale));
                    suffixRt.anchoredPosition = suffixHome;
                    suffixGroup = sGo.AddComponent<CanvasGroup>();
                    suffixGroup.alpha = 0f;
                    if (unit)
                    {
                        var image = sGo.AddComponent<Image>();
                        image.sprite = unit;
                        image.raycastTarget = false;
                    }
                    else
                    {
                        var sLbl = sGo.AddComponent<Text>();
                        sLbl.font = IsAsciiOnly(rightSuffix) && _cinzelFont != null ? _cinzelFont : _font;
                        sLbl.text = rightSuffix;
                        sLbl.fontSize = 23;
                        sLbl.fontStyle = FontStyle.Bold;
                        sLbl.alignment = TextAnchor.MiddleLeft;
                        sLbl.color = style == BattlePopupStyle.HealMp
                            ? new Color(0.62f, 0.92f, 1.0f, 1f)
                            : new Color(0.58f, 1.0f, 0.72f, 1f);
                        sLbl.raycastTarget = false;
                        var sOut = sGo.AddComponent<Outline>();
                        sOut.effectColor = new Color(0.03f, 0.06f, 0.08f, 0.96f);
                        sOut.effectDistance = new Vector2(1.8f, -1.8f);
                    }
                }

                // Optional crisp top badge floating cleanly ABOVE the bouncing golden numerals (e.g. "暴击" / "复活")
                if (!string.IsNullOrEmpty(topBadge))
                {
                    var bGo = new GameObject("TopBadge");
                    bGo.transform.SetParent(contentGo.transform, false);
                    topBadgeRt = bGo.AddComponent<RectTransform>();
                    topBadgeRt.sizeDelta = new Vector2(210f, 40f);
                    topBadgeHome = new Vector2(0f, glyphH * 0.44f + 12f);
                    topBadgeRt.anchoredPosition = topBadgeHome;
                    topBadgeGroup = bGo.AddComponent<CanvasGroup>();
                    topBadgeGroup.alpha = 0f;
                    var bLbl = bGo.AddComponent<Text>();
                    bLbl.font = _font;
                    bLbl.text = topBadge;
                    bLbl.fontSize = style == BattlePopupStyle.Crit ? 26 : 23;
                    bLbl.fontStyle = FontStyle.Bold;
                    bLbl.alignment = TextAnchor.MiddleCenter;
                    bLbl.color = style == BattlePopupStyle.Crit
                        ? new Color(1.0f, 0.93f, 0.50f, 1f)
                        : new Color(1.0f, 0.96f, 0.68f, 1f);
                    bLbl.raycastTarget = false;
                    var bOut = bGo.AddComponent<Outline>();
                    bOut.effectColor = style == BattlePopupStyle.Crit
                        ? new Color(0.22f, 0.05f, 0.02f, 0.98f)
                        : new Color(0.08f, 0.08f, 0.14f, 0.96f);
                    bOut.effectDistance = new Vector2(2.0f, -2.0f);
                }
            }
            else
            {
                // Crisp upright editorial text callout (MISS / Buff tag / Status)
                var lblGo = new GameObject("CalloutLabel");
                lblGo.transform.SetParent(contentGo.transform, false);
                var lblRt = lblGo.AddComponent<RectTransform>();
                lblRt.sizeDelta = new Vector2(300f, 72f);
                var lbl = lblGo.AddComponent<Text>();
                lbl.font = _font;
                lbl.text = string.IsNullOrEmpty(rightSuffix) ? primaryText ?? "" : $"{primaryText} {rightSuffix}";
                lbl.fontSize = style == BattlePopupStyle.Miss ? 34 : 32;
                lbl.fontStyle = FontStyle.Bold;
                lbl.alignment = TextAnchor.MiddleCenter;
                lbl.color = ResolveCalloutColor(style);
                lbl.raycastTarget = false;
                var outline = lblGo.AddComponent<Outline>();
                outline.effectColor = new Color(0.04f, 0.04f, 0.08f, 0.98f);
                outline.effectDistance = new Vector2(2.2f, -2.2f);
                fallbackLabel = lbl;
            }

            int digitCount = digitRects != null ? digitRects.Length : 0;
            float cascadeExtra = Mathf.Max(0, digitCount - 1) * 0.040f;
            float lifetime = (style == BattlePopupStyle.Crit ? 1.24f
                : (style == BattlePopupStyle.HealHp || style == BattlePopupStyle.HealMp || style == BattlePopupStyle.Revive ? 1.12f : 1.04f)) + cascadeExtra;

            float jitterX = (UnityEngine.Random.value - 0.5f) * 0.18f;
            if (rapid) jitterX = 0f;
            Vector3 anchor = worldPos + new Vector3(jitterX, style == BattlePopupStyle.Crit ? 0.18f : 0.10f, 0f);

            _popups.Add(new FloatingPopup
            {
                Rect = rootRt,
                Group = group,
                ContentRect = contentRt,
                DigitRects = digitRects,
                DigitImages = digitImages,
                DigitHomePos = digitHomePos,
                TopBadgeRect = topBadgeRt,
                TopBadgeGroup = topBadgeGroup,
                TopBadgeHomePos = topBadgeHome,
                SuffixRect = suffixRt,
                SuffixGroup = suffixGroup,
                SuffixHomePos = suffixHome,
                FlareRect = flareRt,
                FlareImage = flareImg,
                FlareColor = flareCol,
                FlareDuration = flareDur,
                Label = fallbackLabel,
                WorldAnchor = anchor,
                Age = 0f,
                Lifetime = lifetime,
                PlaybackRate = displaySeconds > 0f ? lifetime / displaySeconds : 1f,
                Rapid = rapid,
                SimultaneousDigits = simultaneousDigits,
                BaseScale = size,
                BaseColor = Color.white,
                Style = style,
                PushDirX = pushRight ? 1f : -1f,
            });
        }

        private static int ResolveDigitAtlasRow(BattlePopupStyle style)
        {
            switch (style)
            {
                case BattlePopupStyle.EnemyNormal: return 0;
                case BattlePopupStyle.Crit:        return 1;
                case BattlePopupStyle.AllyDamage:  return 2;
                case BattlePopupStyle.HealHp:      return 3;
                case BattlePopupStyle.HealMp:      return 4;
                case BattlePopupStyle.Revive:      return 1; // luminous golden numbers for Revive!
                default: return -1;
            }
        }

        private static bool IsPureDigitString(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (DigitGlyphOrder.IndexOf(s[i]) < 0) return false;
            }
            return true;
        }

        private static Color ResolveCalloutColor(BattlePopupStyle style)
        {
            switch (style)
            {
                case BattlePopupStyle.Miss: return new Color(0.84f, 0.88f, 0.96f, 1f);
                case BattlePopupStyle.Buff: return new Color(1.0f, 0.90f, 0.44f, 1f);
                case BattlePopupStyle.Crit: return new Color(1.0f, 0.86f, 0.30f, 1f);
                case BattlePopupStyle.AllyDamage: return new Color(1.0f, 0.42f, 0.38f, 1f);
                case BattlePopupStyle.HealHp: return new Color(0.42f, 1.0f, 0.64f, 1f);
                case BattlePopupStyle.HealMp: return new Color(0.42f, 0.86f, 1.0f, 1f);
                default: return Color.white;
            }
        }

        private void SetTopBattleChromeVisible(bool visible)
        {
            _bossHeaderVisibleByChrome = visible;
            if (_turnHeaderGo != null) _turnHeaderGo.SetActive(visible);
            if (_timelineHostGo != null) _timelineHostGo.SetActive(visible);
            if (_speedHitRect != null) _speedHitRect.gameObject.SetActive(visible);
            if (_bossHeaderRoot != null)
                _bossHeaderRoot.SetActive(visible && !_bossHeaderSuppressForCinema && _bossHeaderEnemyIndex >= 0);
        }

        public void SetOutcomeVisible(bool visible, string title, string body)
        {
            if (_outcomeBackdrop == null) return;
            _outcomeBackdrop.SetActive(visible);
            _victoryAnimActive = false;
            if (visible)
            {
                if (_commandPanel != null) _commandPanel.SetActive(false);
                if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(false);
                if (_inputHintBar != null) _inputHintBar.SetActive(false);
                SetTopBattleChromeVisible(false);
                if (_victoryRichRoot != null) _victoryRichRoot.SetActive(false);
                if (_outcomeSimpleRoot != null) _outcomeSimpleRoot.SetActive(true);
                if (_outcomeSimpleTitle != null) _outcomeSimpleTitle.text = title;
                if (_outcomeSimpleBody != null) _outcomeSimpleBody.text = body;
                RefreshDeviceHintVisuals();
            }
            else
            {
                if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(true);
                SetTopBattleChromeVisible(true);
            }
        }

        /// <summary>
        /// Cinema Letterbox Victory & Level-Up Celebration (Zero closed box, pure single-language):
        /// horizontal feathered dark-ink veil + gold diamond ornament + 1..4 vertical hero columns!
        /// </summary>
        public void SetVictoryOutcome(
            BattleReward reward,
            BattleSession session,
            ContentDatabase db,
            IReadOnlyDictionary<int, int> preBattleExp,
            IReadOnlyDictionary<int, int> preBattleLevel)
        {
            if (_outcomeBackdrop == null || _victoryRichRoot == null)
            {
                SetOutcomeVisible(true, "战斗胜利", $"获得经验 +{reward?.TotalExp ?? 0}\n获得银币 +{reward?.TotalGold ?? 0}");
                return;
            }

            if (_commandPanel != null) _commandPanel.SetActive(false);
            if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(false);
            if (_inputHintBar != null) _inputHintBar.SetActive(false);
            SetTopBattleChromeVisible(false);
            _activeHeroIdx = -1;
            _outcomeBackdrop.SetActive(true);
            if (_outcomeSimpleRoot != null) _outcomeSimpleRoot.SetActive(false);
            _victoryRichRoot.SetActive(true);

            _victoryTargetExp = reward?.TotalExp ?? 0;
            _victoryTargetGold = reward?.TotalGold ?? 0;
            if (_victoryExpValText != null) _victoryExpValText.text = "+0";
            if (_victoryGoldValText != null) _victoryGoldValText.text = "+0";

            bool hasDrops = reward != null && reward.DroppedItemIds != null && reward.DroppedItemIds.Count > 0;
            if (_victoryLootSep != null) _victoryLootSep.SetActive(hasDrops);
            if (_victoryLootGroup != null) _victoryLootGroup.SetActive(hasDrops);
            if (hasDrops && _victoryLootValText != null)
            {
                var grouped = new Dictionary<int, int>();
                foreach (int itemId in reward.DroppedItemIds)
                {
                    grouped.TryGetValue(itemId, out int c);
                    grouped[itemId] = c + 1;
                }
                _victoryLootValText.text = string.Join("、", grouped.Select(kv =>
                {
                    string nm = db?.GetItem(kv.Key)?.Name ?? $"物品#{kv.Key}";
                    return $"{nm} ×{kv.Value}";
                }));
            }

            _victoryAnimRows.Clear();
            if (_victoryHeroesContainer != null)
            {
                for (int i = _victoryHeroesContainer.childCount - 1; i >= 0; i--)
                    SafeDestroy(_victoryHeroesContainer.GetChild(i).gameObject);
            }

            var deltaByHeroIdx = new Dictionary<int, HeroLevelUpDelta>();
            if (reward?.LevelUpDeltas != null)
                foreach (var d in reward.LevelUpDeltas) deltaByHeroIdx[d.HeroIndex] = d;

            int maxLv = db?.Rules != null ? db.Rules.MaxLevel : 28;
            int hCount = session != null ? session.Heroes.Count : 0;
            if (session != null && _victoryHeroesContainer != null)
            {
                for (int i = 0; i < hCount; i++)
                {
                    if (i > 0)
                    {
                        var vDiv = new GameObject($"VColDiv_{i}");
                        vDiv.transform.SetParent(_victoryHeroesContainer, false);
                        var vdImg = vDiv.AddComponent<Image>();
                        vdImg.sprite = JRPGUiArt.BattleHairlineVertical;
                        vdImg.color = new Color(1f, 1f, 1f, 0.56f);
                        vdImg.raycastTarget = false;
                        var vdLe = vDiv.AddComponent<LayoutElement>();
                        vdLe.minWidth = 1.5f;
                        vdLe.preferredWidth = 1.5f;
                        vdLe.flexibleWidth = 0f;
                        vdLe.flexibleHeight = 1f;
                    }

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

                    var colGo = new GameObject($"VictoryHeroCol_{i}");
                    colGo.transform.SetParent(_victoryHeroesContainer, false);
                    var colLe = colGo.AddComponent<LayoutElement>();
                    colLe.flexibleWidth = 1f;
                    colLe.minWidth = 240f;
                    colLe.preferredHeight = 250f;

                    // Top row: Floating Feathered Cel Bust (strict 1:1 square) + Name & Level
                    var bustRaw = new GameObject("Bust").AddComponent<RawImage>();
                    bustRaw.transform.SetParent(colGo.transform, false);
                    bustRaw.raycastTarget = false;
                    bustRaw.texture = LoadHeroAvatar(h.ActorId, out Rect uv, headCrop: false);
                    bustRaw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(bustRaw.texture, uv, 112f, 112f);
                    if (JRPGUiArt.FeatheredBustMaterial != null) bustRaw.material = JRPGUiArt.FeatheredBustMaterial;
                    SetRect(bustRaw.rectTransform, 0, 1, 0, 1, 14, 0, 112, 112, 0, -2);

                    var nameTxt = MakeText("Name", colGo.transform, h.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryMain, true);
                    AddShadow(nameTxt.gameObject);
                    SetRect(nameTxt.rectTransform, 0, 1, 1, 1, 134, -14, 0, 32, 0, -40);

                    string lvStr = delta != null ? $"Lv.{delta.LevelBefore} → Lv.{delta.LevelAfter}  ✦ 升级" : $"Lv.{lvAfter}";
                    var lvTxt = MakeText("Lv", colGo.transform, lvStr, delta == null ? JRPGUiArt.FontNumeralSmall : JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, delta != null ? GoldFocus : GoldSub, delta == null, bestFit: true, minBestFit: 14, fontOverride: delta == null ? _cinzelFont : null);
                    AddShadow(lvTxt.gameObject);
                    SetRect(lvTxt.rectTransform, 0, 1, 1, 1, 134, -14, 0, 24, 0, -76);

                    // EXP Meta + Razor-Thin Bar
                    var expKey = MakeText("ExpK", colGo.transform, "经验值", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryIdle, false);
                    AddShadow(expKey.gameObject);
                    SetRect(expKey.rectTransform, 0, 1, 0, 1, 22, 0, 72, 22, 0, -122);

                    var expVal = MakeText("ExpV", colGo.transform, lvAfter >= maxLv ? "满级" : $"{expBefore} / {needBefore}", lvAfter < maxLv ? JRPGUiArt.FontNumeralSmall : JRPGUiArt.FontLabel, TextAnchor.MiddleRight, IvoryMain, lvAfter < maxLv, fontOverride: lvAfter < maxLv ? _cinzelFont : null);
                    AddShadow(expVal.gameObject);
                    SetRect(expVal.rectTransform, 0, 1, 1, 1, 96, -22, 0, 22, 0, -122);

                    var expTrack = new GameObject("ExpTrack").AddComponent<Image>();
                    expTrack.transform.SetParent(colGo.transform, false);
                    expTrack.color = new Color(1f, 1f, 1f, 0.20f);
                    expTrack.raycastTarget = false;
                    SetRect(expTrack.rectTransform, 0, 1, 1, 1, 22, -22, 0, 4.5f, 0, -148);

                    var expFill = new GameObject("ExpFill").AddComponent<Image>();
                    expFill.transform.SetParent(expTrack.transform, false);
                    expFill.color = delta != null ? GoldFocus : ExpJade;
                    expFill.raycastTarget = false;
                    StretchFull(expFill.rectTransform, 0, 0, 0, 0);
                    expFill.rectTransform.anchorMax = new Vector2(startRatio, 1f);

                    GameObject deltaGroup = new GameObject("DeltaGroup");
                    deltaGroup.transform.SetParent(colGo.transform, false);
                    SetRect(deltaGroup.AddComponent<RectTransform>(), 0, 0, 1, 1, 22, -22, 0, 0, 6, -162);

                    if (delta != null)
                    {
                        var parts = new List<string>();
                        if (delta.MaxHpAfter > delta.MaxHpBefore) parts.Add($"生命 +{delta.MaxHpAfter - delta.MaxHpBefore}");
                        if (delta.MaxMpAfter > delta.MaxMpBefore) parts.Add($"魔力 +{delta.MaxMpAfter - delta.MaxMpBefore}");
                        if (delta.AtkAfter > delta.AtkBefore) parts.Add($"攻击 +{delta.AtkAfter - delta.AtkBefore}");
                        if (delta.DefAfter > delta.DefBefore) parts.Add($"防御 +{delta.DefAfter - delta.DefBefore}");
                        if (delta.SpdAfter > delta.SpdBefore) parts.Add($"速度 +{delta.SpdAfter - delta.SpdBefore}");
                        if (delta.WasRevivedByLevelUp) parts.Add("✦ 复苏");

                        var dTxt = MakeText("Stats", deltaGroup.transform, string.Join("  ", parts), JRPGUiArt.FontLabel, TextAnchor.UpperLeft, ExpJade, false, bestFit: false);
                        dTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                        dTxt.lineSpacing = 1.32f;
                        AddShadow(dTxt.gameObject);
                        SetRect(dTxt.rectTransform, 0, 1, 1, 1, 0, 0, 0, 52, 0, 0);

                        if (delta.LearnedSkillNames.Count > 0)
                        {
                            var sRule = new GameObject("SkillRule").AddComponent<Image>();
                            sRule.transform.SetParent(deltaGroup.transform, false);
                            sRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
                            sRule.color = new Color(1f, 1f, 1f, 0.55f);
                            sRule.raycastTarget = false;
                            SetRect(sRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, -56);

                            var skTxt = MakeText("LearnedSkill", deltaGroup.transform, $"✦ 习得新魔法 · {string.Join(" / ", delta.LearnedSkillNames)}", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldFocus, false, bestFit: true, minBestFit: 14);
                            AddShadow(skTxt.gameObject);
                            SetRect(skTxt.rectTransform, 0, 1, 1, 1, 0, 0, 0, 28, 0, -64);
                        }
                    }
                    else
                    {
                        int rem = Mathf.Max(0, needAfter - expAfter);
                        string remStr = lvAfter >= maxLv ? "已达最高等级" : $"距下一级还需 {rem} 经验";
                        var rTxt = MakeText("Remain", deltaGroup.transform, remStr, JRPGUiArt.FontLabel, TextAnchor.UpperLeft, new Color(0.94f, 0.92f, 0.86f, 0.92f), false);
                        AddShadow(rTxt.gameObject);
                        SetRect(rTxt.rectTransform, 0, 1, 1, 1, 0, 0, 0, 24, 0, 0);
                    }

                    _victoryAnimRows.Add(new VictoryHeroAnimRow
                    {
                        ExpFill = expFill,
                        ExpText = expVal,
                        DeltaGroup = deltaGroup,
                        StartRatio = startRatio,
                        EndRatio = endRatio,
                        LeveledUp = delta != null,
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
            if (_victoryExpValText != null) _victoryExpValText.text = $"+{Mathf.RoundToInt(_victoryTargetExp * ease)}";
            if (_victoryGoldValText != null) _victoryGoldValText.text = $"+{Mathf.RoundToInt(_victoryTargetGold * ease)}";

            for (int i = 0; i < _victoryAnimRows.Count; i++)
            {
                var r = _victoryAnimRows[i];
                float ratio = r.LeveledUp
                    ? (ease < 0.60f ? Mathf.Lerp(r.StartRatio, 1f, ease / 0.60f) : Mathf.Lerp(0f, r.EndRatio, (ease - 0.60f) / 0.40f))
                    : Mathf.Lerp(r.StartRatio, r.EndRatio, ease);

                if (r.ExpFill != null) r.ExpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
                if (r.ExpText != null && r.ExpNeedAfter > 0 && ease >= 0.99f)
                    r.ExpText.text = $"{r.ExpAfter} / {r.ExpNeedAfter}";
                if (r.DeltaGroup != null)
                    r.DeltaGroup.SetActive(!r.LeveledUp || ease >= 0.55f);
            }
        }

        private void LateUpdate()
        {
            if (_root == null || !_root.activeSelf) return;

            float dt = Time.deltaTime;
            float unscaledDt = Time.unscaledDeltaTime;

            UpdateBossCinemaAnimations(unscaledDt);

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
                _impactFlashOverlay.color = new Color(_impactFlashColor.r, _impactFlashColor.g, _impactFlashColor.b, _impactFlashPeakAlpha * u * u);
                if (_impactFlashTimer <= 0f) _impactFlashOverlay.gameObject.SetActive(false);
            }

            if (_curtainTimer > 0f && _encounterCurtainOverlay != null)
            {
                _curtainTimer -= dt;
                float t = 1f - Mathf.Clamp01(_curtainTimer / Mathf.Max(0.05f, _curtainDuration));
                if (_curtainFadeOut)
                {
                    _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, Mathf.SmoothStep(0f, 0.92f, t));
                }
                else
                {
                    if (t < 0.22f)
                        _encounterCurtainOverlay.color = Color.Lerp(new Color(1.0f, 0.96f, 0.86f, 0.80f), new Color(0.04f, 0.05f, 0.12f, 0.78f), t / 0.22f);
                    else
                    {
                        float f = (t - 0.22f) / 0.78f;
                        _encounterCurtainOverlay.color = new Color(0.04f, 0.05f, 0.12f, Mathf.Clamp01(0.78f * (1f - f * f)));
                    }
                    if (_curtainTimer <= 0f) _encounterCurtainOverlay.gameObject.SetActive(false);
                }
            }

            // Smooth hero elevation, HP drain trail, danger radial pulse & ally cursor float
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.8f);
            float cursorBob = Mathf.Sin(Time.unscaledTime * 5.6f) * 4.5f;
            for (int i = 0; i < _heroCards.Count; i++)
            {
                var hc = _heroCards[i];
                hc.CurrentLiftY = Mathf.Lerp(hc.CurrentLiftY, hc.TargetLiftY, Mathf.Clamp01(unscaledDt * 14f));
                if (hc.ShiftRect != null) hc.ShiftRect.anchoredPosition = new Vector2(0f, hc.CurrentLiftY);

                if (hc.TrailHpRatio > hc.VisualHpRatio)
                {
                    hc.TrailHpRatio = Mathf.MoveTowards(hc.TrailHpRatio, hc.VisualHpRatio, dt * 0.55f);
                    if (hc.HpTrailFill != null) hc.HpTrailFill.rectTransform.anchorMax = new Vector2(hc.TrailHpRatio, 1f);
                }

                if (hc.IsDanger && !hc.IsDown && !hc.IsAllyFocused && hc.RadialAura != null && hc.RadialAura.gameObject.activeSelf)
                {
                    hc.RadialAura.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.60f, 1.0f, pulse));
                }

                if (hc.AllyCursorArrow != null && hc.AllyCursorArrow.activeSelf)
                {
                    var rt = hc.AllyCursorArrow.GetComponent<RectTransform>();
                    if (rt != null) rt.anchoredPosition = new Vector2(0f, 36f + cursorBob);
                }
            }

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
            if (availW <= 100f || (!Application.isPlaying && availW < 960f)) availW = 1920f;

            int hCount = Mathf.Max(1, _session.Heroes.Count);
            float desiredW = GetDesiredPartyDockWidth(hCount);
            bool drawerOpen = IsSkillDrawerOpen || IsItemDrawerOpen;
            float leftReserve = drawerOpen ? (LeftAxisX + 560f + 24f) : (LeftAxisX + 268f + 72f);
            float maxW = Mathf.Max(260f, availW - leftReserve - RightMarginX);
            float finalW = Mathf.Min(desiredW, maxW);
            if (Mathf.Abs(_partyDockRect.sizeDelta.x - finalW) > 1f)
                _partyDockRect.sizeDelta = new Vector2(finalW, _partyDockRect.sizeDelta.y);

            if (_partyRowLayout != null)
            {
                float ratio = desiredW > 1f ? Mathf.Clamp01(finalW / desiredW) : 1f;
                float targetSpacing = hCount <= 1 ? 0f : Mathf.Lerp(6f, 22f, Mathf.InverseLerp(0.74f, 1.00f, ratio));
                if (Mathf.Abs(_partyRowLayout.spacing - targetSpacing) > 0.5f)
                    _partyRowLayout.spacing = targetSpacing;
            }
        }

        private void UpdateEnemyPlatesAndAntiOverlap(Camera cam, float dt, float bob)
        {
            if (_enemyPlates.Count == 0 || _stage == null) return;

            Rect normSafe = HD2DSafeAreaFitter.GetEffectiveNormalizedSafeArea();
            float cw = _canvasRect.rect.width;
            float ch = _canvasRect.rect.height;
            float safeMinX = (normSafe.xMin - 0.5f) * cw + 24f;
            float safeMaxX = (normSafe.xMax - 0.5f) * cw - 24f;
            float safeMaxY = (normSafe.yMax - 0.5f) * ch - 116f;
            float safeMinY = (normSafe.yMin - 0.5f) * ch + 254f;

            // Keep enemy plates cleanly clear of active Command Deck / Dual-Column Drawer
            bool avoidCmd = false;
            float cmdMinX = 0f, cmdMaxX = 0f, cmdTopY = safeMinY;
            if (_commandPanel != null && _commandPanel.activeInHierarchy && _commandPanelRect != null)
            {
                RectTransform activeRect = (_drawerShell != null && _drawerShell.activeInHierarchy)
                    ? _drawerShell.GetComponent<RectTransform>()
                    : _mainDeckContainer.GetComponent<RectTransform>();
                if (activeRect != null)
                {
                    var corners = new Vector3[4];
                    activeRect.GetWorldCorners(corners);
                    Vector2 bl = _canvasRect.InverseTransformPoint(corners[0]);
                    Vector2 tr = _canvasRect.InverseTransformPoint(corners[2]);
                    cmdMinX = Mathf.Min(bl.x, tr.x);
                    cmdMaxX = Mathf.Max(bl.x, tr.x);
                    cmdTopY = Mathf.Max(bl.y, tr.y) + 14f;
                    avoidCmd = true;
                }
            }

            int total = _enemyPlates.Count;
            var camDist = new float[total];
            var aliveIndices = new List<int>(total);
            var boxes = new List<BattlePlateLayoutSolver.PlateBox>(total);

            for (int i = 0; i < total; i++)
            {
                var ep = _enemyPlates[i];
                if (i >= _stage.EnemyViews.Count) continue;
                var view = _stage.EnemyViews[i];
                bool alive = ep.DisplayedHp > 0 && view.gameObject.activeSelf;
                bool actingHidden = view.IsPerformingAction;
                // Issue #51: Core Boss uses the Top-Center Boss Vital Header — suppress duplicate foot HP bar!
                bool suppressedByTopBossHeader = (i == _bossHeaderEnemyIndex && _bossHeaderEnemyIndex >= 0);

                // Smooth fade + gentle drop animation when monster/boss starts an action,
                // and crisp fade-in rise once it returns to its home stance!
                float targetVis = (alive && !actingHidden && !suppressedByTopBossHeader) ? 1f : 0f;
                float fadeSpeed = targetVis < ep.PlateVisibility ? 11.0f : 6.5f;
                ep.PlateVisibility = Mathf.MoveTowards(ep.PlateVisibility, targetVis, dt * fadeSpeed);
                float easedVis = ep.PlateVisibility * ep.PlateVisibility * (3f - 2f * ep.PlateVisibility);

                bool showFootGo = alive && ep.PlateVisibility > 0.005f;
                ep.FootRect.gameObject.SetActive(showFootGo);
                if (ep.FootCanvasGroup != null)
                {
                    ep.FootCanvasGroup.alpha = easedVis;
                    bool interact = alive && !actingHidden && ep.PlateVisibility > 0.85f;
                    ep.FootCanvasGroup.interactable = interact;
                    ep.FootCanvasGroup.blocksRaycasts = interact;
                }
                if (ep.BodyHitRect != null) ep.BodyHitRect.gameObject.SetActive(alive && !actingHidden);
                ep.HeadCursorRect.gameObject.SetActive(alive && !actingHidden && i == _selectedEnemyIdx && !_pickingAlly && !IsOutcomeVisible);
                if (!alive) continue;

                if (ep.TrailHpRatio > ep.VisualHpRatio)
                {
                    ep.TrailHpRatio = Mathf.MoveTowards(ep.TrailHpRatio, ep.VisualHpRatio, dt * 0.55f);
                    if (ep.HpTrailFill != null) ep.HpTrailFill.rectTransform.anchorMax = new Vector2(ep.TrailHpRatio, 1f);
                }

                // True 3D depth distance from camera along camera forward axis (smaller = closer front-row!)
                Vector3 groundedFootWorld = view.HomePosition + new Vector3(view.VisualFootOffsetX, 0f, 0f);
                camDist[i] = Vector3.Dot(groundedFootWorld - cam.transform.position, cam.transform.forward);

                // Anchor directly to grounded foot centroid (matching floor rings & shadows, no -0.40u drop!)
                bool hasFoot = WorldToCanvasPoint(cam, groundedFootWorld, out Vector2 footPt);
                bool hasHead = WorldToCanvasPoint(cam, view.TopWorldPos + new Vector3(view.VisualFootOffsetX, 0.24f, 0f), out Vector2 headPt);
                bool hasTopSprite = WorldToCanvasPoint(cam, view.TopWorldPos + new Vector3(view.VisualFootOffsetX, 0f, 0f), out Vector2 spriteTopPt);

                if (hasFoot && hasTopSprite)
                {
                    float bodyH = Mathf.Clamp(Mathf.Abs(spriteTopPt.y - footPt.y), 68f, 280f);
                    float spriteHalfW = Mathf.Max(0.32f, view.BillboardWidth * 0.42f);
                    float bodyW;
                    if (WorldToCanvasPoint(cam, groundedFootWorld + cam.transform.right * spriteHalfW, out Vector2 rightPt))
                        bodyW = Mathf.Clamp(Mathf.Abs(rightPt.x - footPt.x) * 2f, 56f, 220f);
                    else
                        bodyW = Mathf.Clamp(bodyH * 0.68f, 56f, 200f);

                    if (ep.BodyHitRect != null)
                    {
                        ep.BodyHitRect.anchoredPosition = new Vector2(footPt.x, (footPt.y + spriteTopPt.y) * 0.5f);
                        ep.BodyHitRect.sizeDelta = new Vector2(Mathf.Max(bodyW, 96f), Mathf.Max(bodyH + 18f, 108f));
                    }
                }

                if (showFootGo && hasFoot)
                {
                    float w = ep.FootRect.sizeDelta.x;
                    float h = ep.FootRect.sizeDelta.y;
                    // Sit tightly 5px beneath the grounded foot shadow (top edge of HP bar = footPt.y - 5px)
                    Vector2 platePos = new Vector2(footPt.x, footPt.y - (h * 0.5f + 5f));
                    if (avoidCmd)
                    {
                        bool overlapsX = (platePos.x + w * 0.5f) > (cmdMinX - 10f) && (platePos.x - w * 0.5f) < (cmdMaxX + 10f);
                        float minYForCmd = cmdTopY + h * 0.5f;
                        if (overlapsX && platePos.y < minYForCmd) platePos.y = minYForCmd;
                    }
                    aliveIndices.Add(i);
                    boxes.Add(new BattlePlateLayoutSolver.PlateBox
                    {
                        X = platePos.x,
                        Y = platePos.y,
                        Width = w,
                        Height = h,
                        IsPriority = i == _selectedEnemyIdx,
                    });
                }

                if (i == _selectedEnemyIdx && !_pickingAlly && !actingHidden && hasHead)
                    ep.HeadCursorRect.anchoredPosition = headPt + new Vector2(0f, bob);
            }

            if (boxes.Count > 0)
            {
                var arr = boxes.ToArray();
                // Authentic HD-2D standard: keep every enemy HP bar strictly centered directly under its
                // foot centroid & selection ring (no awkward sideways push); only de-overlap plate-vs-plate if needed.
                BattlePlateLayoutSolver.ResolveOverlaps(
                    arr,
                    safeMinX,
                    safeMaxX,
                    safeMinY,
                    safeMaxY,
                    padding: 8f,
                    iterations: 12);

                for (int k = 0; k < aliveIndices.Count; k++)
                {
                    var ep = _enemyPlates[aliveIndices[k]];
                    float easedVis = ep.PlateVisibility * ep.PlateVisibility * (3f - 2f * ep.PlateVisibility);
                    float slideOffsetY = (1f - easedVis) * -10f;
                    ep.FootRect.anchoredPosition = new Vector2(arr[k].X, arr[k].Y + slideOffsetY);
                }

                // Depth-sorted layering inside _enemyPlateLayer:
                // Back-row (larger camDist) drawn first -> Front-row (smaller camDist) above -> Selected target cleanly on top!
                aliveIndices.Sort((a, b) =>
                {
                    bool aSel = a == _selectedEnemyIdx;
                    bool bSel = b == _selectedEnemyIdx;
                    if (aSel != bSel) return aSel ? 1 : -1;
                    return camDist[b].CompareTo(camDist[a]);
                });
                for (int k = 0; k < aliveIndices.Count; k++)
                    _enemyPlates[aliveIndices[k]].FootRect.SetSiblingIndex(k);
            }
        }

        private void UpdateFloatingPopups(Camera cam, float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Age += p.FinishInRealtime ? Time.unscaledDeltaTime : dt * p.PlaybackRate;
                if (p.Age >= p.Lifetime)
                {
                    if (p.Rect != null) SafeDestroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }

                float age = p.Age;
                float fadeDur = 0.22f;
                float fadeStartAge = Mathf.Max(0.25f, p.Lifetime - fadeDur);
                float rootAlpha = age > fadeStartAge
                    ? Mathf.Clamp01(1f - (age - fadeStartAge) / fadeDur)
                    : 1f;

                if (p.Group != null) p.Group.alpha = rootAlpha;

                float rootOffsetX = 0f;
                float rootOffsetY = age > fadeStartAge ? ((age - fadeStartAge) / fadeDur) * 8f : 0f;

                if (p.DigitRects != null && p.DigitRects.Length > 0)
                {
                    // Classic Final Fantasy / SE HD-2D per-digit staggered double-bounce gravity wave!
                    bool isCrit = p.Style == BattlePopupStyle.Crit;
                    bool isHeal = p.Style == BattlePopupStyle.HealHp || p.Style == BattlePopupStyle.HealMp || p.Style == BattlePopupStyle.Revive;

                    float stagger = isCrit ? 0.042f : (isHeal ? 0.036f : 0.038f);
                    float b1Dur   = isCrit ? 0.26f  : (isHeal ? 0.25f  : 0.23f);
                    float b2Dur   = isCrit ? 0.14f  : (isHeal ? 0.11f  : 0.125f);
                    float peak1   = isCrit ? 54f    : (isHeal ? 22f    : 38f);
                    float peak2   = isCrit ? 17f    : (isHeal ? 6f     : 12f);

                    for (int d = 0; d < p.DigitRects.Length; d++)
                    {
                        var dRt = p.DigitRects[d];
                        var dImg = p.DigitImages[d];
                        if (dRt == null || dImg == null) continue;

                        // A six-frame pulse needs the entire value legible on contact.
                        // Keep one baseline until the next bolt, then let the finisher bounce.
                        if (p.Rapid)
                        {
                            dImg.color = Color.white;
                            dRt.anchoredPosition = p.DigitHomePos[d];
                            dRt.localScale = Vector3.one * (1f + .14f * Mathf.Clamp01(1f - age / .39f));
                            continue;
                        }
                        // On a heavy impact, stamp the full value at once while
                        // retaining the normal two-bounce motion.
                        float dAge = p.SimultaneousDigits ? age : age - d * stagger;
                        if (dAge < 0f)
                        {
                            dImg.color = new Color(1f, 1f, 1f, 0f);
                            continue;
                        }

                        float dAlpha = p.SimultaneousDigits ? 1f : Mathf.Clamp01(dAge / 0.025f);
                        dImg.color = new Color(1f, 1f, 1f, dAlpha);

                        float dy = 0f;
                        float dsx = 1f, dsy = 1f;
                        if (dAge < b1Dur)
                        {
                            // Bounce 1: crisp parabolic gravity arc!
                            float u1 = dAge / b1Dur;
                            dy = 4f * peak1 * u1 * (1f - u1);
                            if (isCrit)
                            {
                                if (dAge < 0.048f)
                                {
                                    float k = dAge / 0.048f;
                                    dsx = Mathf.Lerp(1.68f, 1.08f, k);
                                    dsy = Mathf.Lerp(1.76f, 1.12f, k);
                                }
                                else
                                {
                                    float k = Mathf.Clamp01((dAge - 0.048f) / 0.08f);
                                    dsx = Mathf.Lerp(1.08f, 1f, k);
                                    dsy = Mathf.Lerp(1.12f, 1f, k);
                                }
                            }
                            else if (!isHeal)
                            {
                                if (dAge < 0.042f)
                                {
                                    float k = dAge / 0.042f;
                                    float s = Mathf.Lerp(0.72f, 1.24f, k);
                                    dsx = s; dsy = s;
                                }
                                else
                                {
                                    float k = Mathf.Clamp01((dAge - 0.042f) / 0.075f);
                                    float s = Mathf.Lerp(1.24f, 1f, k);
                                    dsx = s; dsy = s;
                                }
                            }
                            else
                            {
                                float k = Mathf.Clamp01(dAge / 0.09f);
                                float s = Mathf.Lerp(0.80f, 1.0f, k);
                                dsx = s; dsy = s;
                            }
                        }
                        else if (dAge < b1Dur + b2Dur)
                        {
                            // Bounce 2: tactile floor-contact micro-squash + crisp secondary hop!
                            float u2 = (dAge - b1Dur) / b2Dur;
                            dy = 4f * peak2 * u2 * (1f - u2);
                            if (!isHeal && u2 < 0.24f)
                            {
                                float sq = 1f - (u2 / 0.24f);
                                dsx = 1f + 0.11f * sq;
                                dsy = 1f - 0.11f * sq;
                            }
                        }

                        dRt.anchoredPosition = p.DigitHomePos[d] + new Vector2(0f, dy);
                        dRt.localScale = new Vector3(dsx, dsy, 1f);
                    }

                    // Subtle micro impact tremor on Crit launch (0.00..0.16s)
                    if (isCrit && age < 0.16f)
                    {
                        float tr = 1f - (age / 0.16f);
                        rootOffsetX += Mathf.Sin(age * 92f) * 3.5f * tr;
                    }

                    // Stacked TopBadge ("暴击" / "复活") pops cleanly right above the bouncing digits
                    if (p.TopBadgeRect != null && p.TopBadgeGroup != null)
                    {
                        float bAge = age - 0.035f;
                        if (bAge < 0f)
                        {
                            p.TopBadgeGroup.alpha = 0f;
                        }
                        else
                        {
                            p.TopBadgeGroup.alpha = Mathf.Clamp01(bAge / 0.04f);
                            float pop = bAge < 0.07f
                                ? Mathf.Lerp(0.68f, 1.22f, bAge / 0.07f)
                                : Mathf.Lerp(1.22f, 1.00f, Mathf.Clamp01((bAge - 0.07f) / 0.10f));
                            float lift = bAge < 0.14f ? Mathf.Lerp(-8f, 4f, bAge / 0.14f) : 4f;
                            p.TopBadgeRect.anchoredPosition = p.TopBadgeHomePos + new Vector2(0f, lift);
                            p.TopBadgeRect.localScale = Vector3.one * pop;
                        }
                    }

                    // Micro-Suffix ("HP" / "MP") rides the final beat of the staggered wave
                    if (p.SuffixRect != null && p.SuffixGroup != null)
                    {
                        float sAge = age - p.DigitRects.Length * stagger;
                        if (sAge < 0f)
                        {
                            p.SuffixGroup.alpha = 0f;
                        }
                        else
                        {
                            p.SuffixGroup.alpha = Mathf.Clamp01(sAge / 0.04f);
                            float uS = Mathf.Clamp01(sAge / 0.18f);
                            float hop = 4f * 10f * uS * (1f - uS);
                            p.SuffixRect.anchoredPosition = p.SuffixHomePos + new Vector2(0f, hop);
                        }
                    }

                    if (p.ContentRect != null) p.ContentRect.localScale = Vector3.one * p.BaseScale;
                }
                else
                {
                    // Editorial non-numeric callout ("MISS" / Buff tag)
                    float cAlpha = Mathf.Clamp01(age / 0.04f);
                    if (p.Group != null) p.Group.alpha = rootAlpha * cAlpha;
                    if (p.Style == BattlePopupStyle.Miss)
                    {
                        float slide = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.22f), 3f);
                        rootOffsetX += p.PushDirX * (26f * slide);
                        float hop = age < 0.20f ? 4f * 14f * (age / 0.20f) * (1f - age / 0.20f) : 0f;
                        rootOffsetY += hop;
                    }
                    else
                    {
                        float lift = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.35f), 2.2f);
                        rootOffsetY += Mathf.Lerp(-8f, 14f, lift);
                    }
                    if (p.ContentRect != null)
                    {
                        float s = age < 0.08f
                            ? Mathf.Lerp(0.76f, 1.16f, age / 0.08f)
                            : Mathf.Lerp(1.16f, 1.00f, Mathf.Clamp01((age - 0.08f) / 0.12f));
                        p.ContentRect.localScale = Vector3.one * (s * p.BaseScale);
                    }
                }

                // Crisp horizontal impact glint (Crit / Revive / Buff only)
                if (p.FlareRect != null && p.FlareImage != null)
                {
                    float fu = Mathf.Clamp01(age / Mathf.Max(0.08f, p.FlareDuration));
                    float flareScaleX = fu < 0.28f
                        ? Mathf.Lerp(0.55f, 1.42f, fu / 0.28f)
                        : Mathf.Lerp(1.42f, 0.85f, (fu - 0.28f) / 0.72f);
                    float flareAlpha = fu < 0.16f
                        ? Mathf.Lerp(0f, p.FlareColor.a, fu / 0.16f)
                        : p.FlareColor.a * Mathf.Pow(1f - (fu - 0.16f) / 0.84f, 1.8f);
                    p.FlareRect.localScale = new Vector3(flareScaleX, 1f, 1f);
                    p.FlareRect.anchoredPosition = new Vector2(Mathf.Lerp(-12f, 12f, fu) * p.PushDirX, 6f);
                    p.FlareImage.color = new Color(p.FlareColor.r, p.FlareColor.g, p.FlareColor.b, flareAlpha);
                }

                if (WorldToCanvasPoint(cam, p.WorldAnchor, out Vector2 pt))
                {
                    p.Rect.anchoredPosition = pt + new Vector2(rootOffsetX, rootOffsetY);
                }
            }
        }

        private bool WorldToCanvasPoint(Camera cam, Vector3 worldPos, out Vector2 canvasPoint)
        {
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f) { canvasPoint = Vector2.zero; return false; }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, null, out canvasPoint);
        }

        public void RefreshTurnOrder()
        {
            if (_session == null || _turnOrderContainer == null) return;
            if (_turnBadgeText != null) _turnBadgeText.text = $"第 {Mathf.Max(1, _session.TurnNumber):00} 回合";

            for (int i = _turnOrderContainer.childCount - 1; i >= 0; i--)
                SafeDestroy(_turnOrderContainer.GetChild(i).gameObject);
            _turnSlots.Clear();

            var order = _session.GetPredictedTurnOrderDetailed(7, out int currentRoundCount);
            bool hasRoundSplit = currentRoundCount > 0 && currentRoundCount < order.Count;

            for (int i = 0; i < order.Count; i++)
            {
                if (hasRoundSplit && i == currentRoundCount) BuildTurnRoundDivider();

                var c = order[i];
                bool isCurrentRound = i < currentRoundCount || currentRoundCount == 0;
                bool isActive = isCurrentRound && c.IsPlayer && c.Index == _activeHeroIdx && i == 0;
                float slotSize = isActive ? 72f : (isCurrentRound ? 60f : 50f);

                var slot = new GameObject($"DiamondTurn_{i}");
                slot.transform.SetParent(_turnOrderContainer, false);
                var slotRt = slot.AddComponent<RectTransform>();
                slotRt.sizeDelta = new Vector2(slotSize, slotSize);
                var le = slot.AddComponent<LayoutElement>();
                le.minWidth = slotSize;
                le.minHeight = slotSize;
                le.preferredWidth = slotSize;
                le.preferredHeight = slotSize;

                if (!c.IsPlayer)
                {
                    int enemyIdx = c.Index;
                    var hitBtn = slot.AddComponent<Button>();
                    hitBtn.transition = Selectable.Transition.None;
                    hitBtn.onClick.AddListener(() => OnEnemyTargetSelected?.Invoke(enemyIdx));
                }

                var maskGo = new GameObject("DiamondMask");
                maskGo.transform.SetParent(slot.transform, false);
                StretchFull(maskGo.AddComponent<RectTransform>(), 4, 4, 4, 4);
                var maskImg = maskGo.AddComponent<Image>();
                maskImg.sprite = JRPGUiArt.DiamondMask;
                maskImg.color = c.IsPlayer
                    ? (isCurrentRound ? new Color(0.06f, 0.09f, 0.16f, 0.96f) : new Color(0.05f, 0.07f, 0.12f, 0.80f))
                    : (isCurrentRound ? new Color(0.14f, 0.06f, 0.08f, 0.96f) : new Color(0.10f, 0.05f, 0.07f, 0.80f));
                var mask = maskGo.AddComponent<Mask>();
                mask.showMaskGraphic = true;

                float iconInner = Mathf.Max(16f, slotSize - 18f);
                var raw = new GameObject("Icon").AddComponent<RawImage>();
                raw.transform.SetParent(maskGo.transform, false);
                if (c.IsPlayer)
                {
                    raw.texture = LoadHeroAvatar(c.ActorId, out Rect uv, headCrop: true);
                    raw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(raw.texture, uv, iconInner, iconInner);
                }
                else
                {
                    raw.texture = LoadEnemyIcon(c.ActorId, out Rect enemyUv);
                    raw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(raw.texture, enemyUv, iconInner, iconInner);
                }
                raw.color = isCurrentRound ? Color.white : new Color(0.84f, 0.86f, 0.92f, 0.84f);
                StretchFull(raw.rectTransform, 5, 5, 5, 5);

                var rimImg = new GameObject("DiamondRim").AddComponent<Image>();
                rimImg.transform.SetParent(slot.transform, false);
                StretchFull(rimImg.rectTransform, 0, 0, 0, 0);
                rimImg.raycastTarget = false;

                var tgtMarker = new GameObject("TargetLinkMarker");
                tgtMarker.transform.SetParent(slot.transform, false);
                var tmImg = tgtMarker.AddComponent<Image>();
                tmImg.sprite = JRPGUiArt.BattleHairlineDiamond;
                tmImg.color = HpEnemyRed;
                tmImg.raycastTarget = false;
                SetRect(tmImg.rectTransform, 0.5f, 0f, 0.5f, 0f, 0, 0, 10, 10, -8, 0);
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

            if (_timelineWire != null)
            {
                float approxW = Mathf.Clamp(order.Count * 76f + (hasRoundSplit ? 80f : 18f), 160f, 720f);
                SetRect(_timelineWire.rectTransform, 0, 0.5f, 0, 0.5f, -14, 0, approxW, 1.8f, 0, 0);
            }

            UpdateTurnOrderTargetHighlight();
        }

        private void BuildTurnRoundDivider()
        {
            var divGo = new GameObject("NextRoundDivider");
            divGo.transform.SetParent(_turnOrderContainer, false);
            var le = divGo.AddComponent<LayoutElement>();
            le.minWidth = 68f;
            le.preferredWidth = 68f;
            le.preferredHeight = 60f;

            var mist = new GameObject("Mist").AddComponent<Image>();
            mist.transform.SetParent(divGo.transform, false);
            mist.sprite = JRPGUiArt.BattleVeilLocalMist;
            mist.color = new Color(1f, 1f, 1f, 0.88f);
            mist.raycastTarget = false;
            SetRect(mist.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 74, 34, 0, 0);

            var topBar = new GameObject("TopLine").AddComponent<Image>();
            topBar.transform.SetParent(divGo.transform, false);
            topBar.sprite = JRPGUiArt.BattleHairlineVertical;
            topBar.raycastTarget = false;
            SetRect(topBar.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 1.5f, 14, 0, -2);

            var lbl = MakeText("NextLbl", divGo.transform, "下回合", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, false);
            AddOutline(lbl.gameObject);
            SetRect(lbl.rectTransform, 0, 0.5f, 1, 0.5f, 0, 0, 0, 24, -12, 0);

            var botBar = new GameObject("BotLine").AddComponent<Image>();
            botBar.transform.SetParent(divGo.transform, false);
            botBar.sprite = JRPGUiArt.BattleHairlineVertical;
            botBar.raycastTarget = false;
            SetRect(botBar.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 1.5f, 14, 2, 0);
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
                    s.RimImage.sprite = _pickingAlly ? JRPGUiArt.BattleWireDiamondGold : JRPGUiArt.BattleWireDiamondTarget;
                    if (s.TargetMarker != null)
                    {
                        s.TargetMarker.SetActive(true);
                        var tmImg = s.TargetMarker.GetComponent<Image>();
                        if (tmImg != null) tmImg.color = _pickingAlly ? ExpJade : HpEnemyRed;
                    }
                }
                else
                {
                    if (s.TargetMarker != null) s.TargetMarker.SetActive(false);
                    if (s.IsActive) s.RimImage.sprite = JRPGUiArt.BattleWireDiamondGold;
                    else if (!s.IsCurrentRound) s.RimImage.sprite = JRPGUiArt.BattleWireDiamondNext;
                    else s.RimImage.sprite = s.IsPlayer ? JRPGUiArt.BattleWireDiamondAlly : JRPGUiArt.BattleWireDiamondEnemy;
                }
            }
        }

        private void BuildEnemyPlates()
        {
            if (_session == null || _overlayLayer == null) return;
            Transform hitParent = _enemyBodyHitLayer != null ? _enemyBodyHitLayer : _overlayLayer;
            Transform plateParent = _enemyPlateLayer != null ? _enemyPlateLayer : _overlayLayer;
            Transform cursorParent = _enemyCursorLayer != null ? _enemyCursorLayer : _overlayLayer;

            for (int i = 0; i < _session.Enemies.Count; i++)
            {
                int idx = i;
                var e = _session.Enemies[i];

                // Direct sprite click/hover hitbox (bottom-most overlay sub-layer)
                var bodyHitGo = new GameObject($"EnemyBodyHit_{i}");
                bodyHitGo.transform.SetParent(hitParent, false);
                var bodyRt = bodyHitGo.AddComponent<RectTransform>();
                bodyRt.sizeDelta = new Vector2(120, 140);
                var bodyImg = bodyHitGo.AddComponent<Image>();
                bodyImg.color = new Color(0f, 0f, 0f, 0.004f);
                var bodyBtn = bodyHitGo.AddComponent<Button>();
                bodyBtn.transition = Selectable.Transition.None;
                bodyBtn.onClick.AddListener(() => OnEnemyClicked(idx));
                AttachPointerHover(bodyHitGo, () => OnEnemyHoverChanged(idx, true), () => OnEnemyHoverChanged(idx, false));

                // Classic Clean Grounded Enemy Foot Plate:
                // Top row = sculpted recessed obsidian-gold HP bar hugging the feet shadow;
                // Bottom row = crisp uncluttered name (+ compact Cinzel HP on selected).
                var footGo = new GameObject($"EnemyFootPlate_{i}");
                footGo.transform.SetParent(plateParent, false);
                var footRt = footGo.AddComponent<RectTransform>();
                footRt.sizeDelta = new Vector2(96, 32);
                var footCg = footGo.AddComponent<CanvasGroup>();
                footCg.alpha = 1f;

                var mistBg = footGo.AddComponent<Image>();
                mistBg.sprite = JRPGUiArt.BattleVeilLocalMist;
                mistBg.color = new Color(1f, 1f, 1f, 0.62f);
                var btn = footGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => OnEnemyClicked(idx));
                AttachPointerHover(footGo, () => OnEnemyHoverChanged(idx, true), () => OnEnemyHoverChanged(idx, false));

                // Top Row: Sculpted Recessed Obsidian + Champagne-Gold HP Track
                var track = new GameObject("HpTrack").AddComponent<Image>();
                track.transform.SetParent(footGo.transform, false);
                track.sprite = JRPGUiArt.BattleHpTrackFrameIdle;
                track.type = Image.Type.Sliced;
                track.color = Color.white;
                track.raycastTarget = false;
                SetRect(track.rectTransform, 0, 1, 1, 1, 4, -4, 0, 9f, 0, -2);

                // Inner groove inset (2px inside outer shadow + 1px metallic rim) so fill never bleeds onto the gold rim
                var fillHostGo = new GameObject("HpFillInset");
                fillHostGo.transform.SetParent(track.transform, false);
                var fillHostRt = fillHostGo.AddComponent<RectTransform>();
                StretchFull(fillHostRt, 2, -2, 2, -2);

                var hpTrail = new GameObject("HpTrail").AddComponent<Image>();
                hpTrail.transform.SetParent(fillHostRt, false);
                hpTrail.color = JRPGUiArt.CinemaHpTrail;
                hpTrail.raycastTarget = false;
                StretchFull(hpTrail.rectTransform, 0, 0, 0, 0);

                var hpFill = new GameObject("HpFill").AddComponent<Image>();
                hpFill.transform.SetParent(fillHostRt, false);
                hpFill.sprite = JRPGUiArt.BattleHpFillGradient;
                hpFill.color = HpEnemyRed;
                hpFill.raycastTarget = false;
                StretchFull(hpFill.rectTransform, 0, 0, 0, 0);

                var capL = new GameObject("CapL").AddComponent<Image>();
                capL.transform.SetParent(track.transform, false);
                capL.sprite = JRPGUiArt.BattleHairlineDiamond;
                capL.color = GoldFocus;
                capL.raycastTarget = false;
                SetRect(capL.rectTransform, 0, 0.5f, 0, 0.5f, -2.5f, 0, 5.5f, 5.5f, 0, 0);

                var capR = new GameObject("CapR").AddComponent<Image>();
                capR.transform.SetParent(track.transform, false);
                capR.sprite = JRPGUiArt.BattleHairlineDiamond;
                capR.color = GoldFocus;
                capR.raycastTarget = false;
                SetRect(capR.rectTransform, 1, 0.5f, 1, 0.5f, 2.5f, 0, 5.5f, 5.5f, 0, 0);

                // Bottom Row: Crisp Name (+ Boss 4-point star + Cinzel HP on selected)
                var bossStar = new GameObject("BossStar");
                bossStar.transform.SetParent(footGo.transform, false);
                var bsImg = bossStar.AddComponent<Image>();
                bsImg.sprite = JRPGUiArt.BattleCursorStar4;
                bsImg.raycastTarget = false;
                SetRect(bsImg.rectTransform, 0, 0, 0, 0, 5, 0, 14, 14, 4, 0);
                bossStar.SetActive(e.IsBoss);

                float nameLeft = e.IsBoss ? 22f : 5f;
                var nameLbl = MakeText("NameLbl", footGo.transform, e.Name, 15, TextAnchor.MiddleCenter, e.IsBoss ? GoldSub : IvoryMain, e.IsBoss, bestFit: true, minBestFit: 13);
                AddOutline(nameLbl.gameObject);
                SetRect(nameLbl.rectTransform, 0, 0, 1, 0, nameLeft, -5, 0, 21, 1, 0);

                var hpLbl = MakeText("HpLbl", footGo.transform, $"{e.Hp}/{e.MaxHp}", 13, TextAnchor.MiddleRight, IvoryMain, true, bestFit: true, minBestFit: 11, fontOverride: _cinzelFont);
                AddOutline(hpLbl.gameObject);
                SetRect(hpLbl.rectTransform, 1, 0, 1, 0, -5, 0, 56, 21, 1, 0);

                // Etched Diamond Buff Row tucked cleanly BELOW name row so buffs never overlap monster legs
                var buffRow = new GameObject("EnemyBuffRow");
                buffRow.transform.SetParent(footGo.transform, false);
                SetRect(buffRow.AddComponent<RectTransform>(), 0.5f, 0, 0.5f, 0, 0, 0, 120, 18, -18, 0);
                var brL = buffRow.AddComponent<HorizontalLayoutGroup>();
                brL.spacing = 6;
                brL.childAlignment = TextAnchor.MiddleCenter;
                brL.childControlWidth = false;
                brL.childControlHeight = false;

                var atkB = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondAtk, "攻");
                var defB = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondDef, "防");
                var spdB = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondSpd, "速");

                // Overhead Whisper-Fine Astrolabe Target Needle (dedicated cursor sub-layer above all plates)
                var headGo = new GameObject($"EnemyHeadCursor_{i}");
                headGo.transform.SetParent(cursorParent, false);
                var headRt = headGo.AddComponent<RectTransform>();
                headRt.sizeDelta = new Vector2(26, 44);
                var curImg = headGo.AddComponent<Image>();
                curImg.sprite = JRPGUiArt.BattleAstrolabeNeedle;
                curImg.preserveAspect = true;
                curImg.raycastTarget = false;

                float initRatio = e.MaxHp > 0 ? Mathf.Clamp01((float)e.Hp / e.MaxHp) : 0f;
                var plate = new EnemyPlate
                {
                    Index = i,
                    FootRect = footRt,
                    FootCanvasGroup = footCg,
                    MistBg = mistBg,
                    BodyHitRect = bodyRt,
                    HeadCursorRect = headRt,
                    BossStar = bossStar,
                    IsBoss = e.IsBoss,
                    NameLabel = nameLbl,
                    HpLabel = hpLbl,
                    HpTrackImage = track,
                    HpTrackRect = track.rectTransform,
                    HpTrailFill = hpTrail,
                    HpFill = hpFill,
                    CapLeft = capL.gameObject,
                    CapRight = capR.gameObject,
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
                float panelW = GetDesiredPartyDockWidth(hCount);
                SetRect(_partyDockRect, 1, 0, 1, 0, -RightMarginX, 0, panelW, PartyDockHeight, PartyDockBottomY, 0);
            }
            if (_partyRowLayout != null)
                _partyRowLayout.spacing = hCount <= 1 ? 0f : 22f;

            float bustSize = GetPartyCardBustSize(hCount);
            float statsLeft = GetPartyCardStatsLeft(hCount);
            float portraitBottom = bustSize > 136f ? 8f : 10f;

            for (int i = 0; i < hCount; i++)
            {
                if (i > 0)
                {
                    var vDiv = new GameObject($"HeroDivider_{i}");
                    vDiv.transform.SetParent(_partyContainer, false);
                    vDiv.AddComponent<RectTransform>();
                    var vdLe = vDiv.AddComponent<LayoutElement>();
                    vdLe.minWidth = 1.5f;
                    vdLe.preferredWidth = 1.5f;
                    vdLe.flexibleWidth = 0f;
                    vdLe.preferredHeight = PartyCardHeight;

                    var vdLine = new GameObject("Line").AddComponent<Image>();
                    vdLine.transform.SetParent(vDiv.transform, false);
                    vdLine.sprite = JRPGUiArt.BattleHairlineVertical;
                    vdLine.color = new Color(1f, 1f, 1f, 0.34f);
                    vdLine.raycastTarget = false;
                    StretchFull(vdLine.rectTransform, 0, 0, 18, 18);
                }

                int heroIdx = i;
                var h = _session.Heroes[i];

                var slotOuter = new GameObject($"HeroSlot_{i}");
                slotOuter.transform.SetParent(_partyContainer, false);
                var outerRt = slotOuter.AddComponent<RectTransform>();
                var le = slotOuter.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = 0f;
                le.preferredHeight = PartyCardHeight;

                var shiftGo = new GameObject("CardBody");
                shiftGo.transform.SetParent(slotOuter.transform, false);
                var shiftRt = shiftGo.AddComponent<RectTransform>();
                StretchFull(shiftRt, 0, 0, 0, 0);
                var cardCg = shiftGo.AddComponent<CanvasGroup>();

                // Transparent full-column touch/click hit surface (ZERO opaque card box!)
                var hitImg = shiftGo.AddComponent<Image>();
                hitImg.color = new Color(0f, 0f, 0f, 0.004f);
                var cardBtn = shiftGo.AddComponent<Button>();
                cardBtn.transition = Selectable.Transition.None;
                cardBtn.onClick.AddListener(() => OnHeroCardClicked(heroIdx));
                AttachPointerHover(shiftGo, () => OnHeroCardHovered(heroIdx), null);

                // Laser-straight elevation drop-shadow beneath the lifted active card (+16px floating depth!)
                var liftShadow = new GameObject("LiftDropShadow").AddComponent<Image>();
                liftShadow.transform.SetParent(shiftGo.transform, false);
                liftShadow.sprite = JRPGUiArt.BattleHeroLiftShadow;
                liftShadow.raycastTarget = false;
                SetRect(liftShadow.rectTransform, 0, 0, 1, 0, -6, 6, 0, 14f, -16f, 0);
                liftShadow.gameObject.SetActive(false);

                // Bespoke 9-sliced Crystalline Astral Frame echoing the active hero's pure white + electric ice-cyan aura!
                // Sprite has 14px outer glow padding, so (-20, -20, -16, -16) places the crisp 1.4px white frame symmetrically at
                // left=-6, right=+6, top=+2, bottom=-2 -> dead-centered between HeroDividers with ~20px clean padding on ALL 4 sides!
                var cardHighlight = new GameObject("ActiveCardHighlight").AddComponent<Image>();
                cardHighlight.transform.SetParent(shiftGo.transform, false);
                cardHighlight.sprite = JRPGUiArt.BattleActiveCardHighlight;
                cardHighlight.type = Image.Type.Sliced;
                cardHighlight.pixelsPerUnitMultiplier = 1f;
                cardHighlight.raycastTarget = false;
                StretchFull(cardHighlight.rectTransform, -20, -20, -16, -16);
                cardHighlight.gameObject.SetActive(false);

                // Soft atmospheric radial aura (reserved for low-HP danger pulse / ally eligibility so active card stays laser-straight!)
                var auraImg = new GameObject("RadialAura").AddComponent<Image>();
                auraImg.transform.SetParent(shiftGo.transform, false);
                auraImg.sprite = JRPGUiArt.BattleHeroAuraGold;
                auraImg.raycastTarget = false;
                SetRect(auraImg.rectTransform, 0, 0, 0, 1, -14, 0, bustSize + 44f, 0, 4, -4);
                auraImg.gameObject.SetActive(false);

                // Whisper-thin 1.6px laser-straight champagne-gold top hairline (uniform width, zero tapering/curvature!)
                var topBeam = new GameObject("TopGoldBeam").AddComponent<Image>();
                topBeam.transform.SetParent(shiftGo.transform, false);
                topBeam.color = new Color(0.98f, 0.90f, 0.66f, 0.86f);
                topBeam.raycastTarget = false;
                SetRect(topBeam.rectTransform, 0, 1, 1, 1, 4, -8, 0, 1.6f, 0, -2);
                topBeam.gameObject.SetActive(false);

                // Kept inactive on active turn so the top edge stays mathematically & optically dead-straight
                var topFinial = new GameObject("TopGoldFinial").AddComponent<Image>();
                topFinial.transform.SetParent(shiftGo.transform, false);
                topFinial.sprite = JRPGUiArt.BattleCursorStar4;
                topFinial.color = GoldFocus;
                topFinial.raycastTarget = false;
                SetRect(topFinial.rectTransform, 0.5f, 1f, 0.5f, 1f, 0, 0, 14, 14, 0, 5);
                topFinial.gameObject.SetActive(false);

                // Whisper-thin 1.5px laser-straight champagne-gold bottom hairline rising +16px with the active card
                var botBeam = new GameObject("BottomGoldBeam").AddComponent<Image>();
                botBeam.transform.SetParent(shiftGo.transform, false);
                botBeam.color = new Color(0.95f, 0.84f, 0.56f, 0.76f);
                botBeam.raycastTarget = false;
                SetRect(botBeam.rectTransform, 0, 0, 1, 0, 4, -8, 0, 1.5f, 2, 0);
                botBeam.gameObject.SetActive(false);

                // Overhead Astrolabe Needle for Ally Target Picker
                var allyCur = new GameObject("AllyCursorArrow");
                allyCur.transform.SetParent(shiftGo.transform, false);
                var acImg = allyCur.AddComponent<Image>();
                acImg.sprite = JRPGUiArt.BattleAstrolabeNeedle;
                acImg.color = ExpJade;
                acImg.preserveAspect = true;
                acImg.raycastTarget = false;
                SetRect(acImg.rectTransform, 0.5f, 1f, 0.5f, 1f, 0, 0, 30, 50, 0, 36);
                allyCur.SetActive(false);

                // Floating 512x512 HD Cel Bust Portrait with GPU bottom alpha-feather + active golden silhouette outline
                // Symmetric 5px transparent glow margin preserves strict 1:1 aspect ratio AND exact y=[10..146] alignment with Name/HP/MP
                // while guaranteeing the golden crown outline & halo above hair never clip!
                var raw = new GameObject("Portrait").AddComponent<RawImage>();
                raw.transform.SetParent(shiftGo.transform, false);
                raw.raycastTarget = false;
                raw.texture = LoadHeroAvatar(h.ActorId, out Rect uvRect, headCrop: false);
                Rect baseBustUv = JRPGUiArt.ComputeAspectPreservingUvRect(raw.texture, uvRect, bustSize, bustSize);
                float padUv = (PortraitOutlinePadPx / bustSize) * baseBustUv.width;
                raw.uvRect = new Rect(
                    baseBustUv.x - padUv,
                    baseBustUv.y - padUv,
                    baseBustUv.width + padUv * 2f,
                    baseBustUv.height + padUv * 2f);
                if (JRPGUiArt.FeatheredBustMaterial != null) raw.material = JRPGUiArt.FeatheredBustMaterial;
                float drawBustSize = bustSize + PortraitOutlinePadPx * 2f;
                SetRect(raw.rectTransform, 0, 0, 0, 0, 4f - PortraitOutlinePadPx, 0, drawBustSize, drawBustSize, portraitBottom - PortraitOutlinePadPx, 0);

                // Understated double-hairline crimson "阵 亡" editorial badge over downed bust (aligned to MP bar baseline)
                var downGo = new GameObject("DownBadge");
                downGo.transform.SetParent(shiftGo.transform, false);
                var dBg = downGo.AddComponent<Image>();
                dBg.color = new Color(0.06f, 0.03f, 0.04f, 0.86f);
                dBg.raycastTarget = false;
                SetRect(dBg.rectTransform, 0, 0, 0, 0, Mathf.Round((bustSize - 88f) * 0.5f) + 4f, 0, 88, 28, 18, 0);
                var dTop = new GameObject("TopRule").AddComponent<Image>();
                dTop.transform.SetParent(downGo.transform, false);
                dTop.color = new Color(0.88f, 0.42f, 0.38f, 0.88f);
                dTop.raycastTarget = false;
                SetRect(dTop.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.2f, 0, 0);
                var dBot = new GameObject("BotRule").AddComponent<Image>();
                dBot.transform.SetParent(downGo.transform, false);
                dBot.color = new Color(0.88f, 0.42f, 0.38f, 0.88f);
                dBot.raycastTarget = false;
                SetRect(dBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.2f, 0, 0);
                var dTxt = MakeText("Lbl", downGo.transform, "阵 亡", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, new Color(0.98f, 0.68f, 0.64f, 1f), false);
                StretchFull(dTxt.rectTransform, 2, 2, 0, 0);
                downGo.SetActive(false);

                // Touch Anti-Misclick micro-confirm tag
                var touchConfirm = new GameObject("TouchConfirmBadge");
                touchConfirm.transform.SetParent(shiftGo.transform, false);
                var tcBg = touchConfirm.AddComponent<Image>();
                tcBg.color = new Color(0.05f, 0.14f, 0.12f, 0.90f);
                tcBg.raycastTarget = false;
                SetRect(tcBg.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 96, 26, 0, 26);
                var tcTxt = MakeText("Lbl", touchConfirm.transform, "再点确认", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, ExpJade, false);
                StretchFull(tcTxt.rectTransform, 4, 4, 0, 0);
                touchConfirm.SetActive(false);

                // Right Stats Column — pixel-flush with Portrait band (top=-18 -> y=146 down to MP track bottom y=18)!
                var actStar = new GameObject("ActiveStar");
                actStar.transform.SetParent(shiftGo.transform, false);
                var asImg = actStar.AddComponent<Image>();
                asImg.sprite = JRPGUiArt.BattleCursorStar4;
                asImg.raycastTarget = false;
                SetRect(asImg.rectTransform, 0, 1, 0, 1, statsLeft - 1f, 0, 16, 16, 0, -25);
                actStar.SetActive(false);

                var nameTxt = MakeText("Name", shiftGo.transform, h.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryMain, true, bestFit: true, minBestFit: 18);
                AddShadow(nameTxt.gameObject);
                SetRect(nameTxt.rectTransform, 0, 1, 1, 1, statsLeft, -68, 0, 30, 0, -18);

                int lv = h.SourceHero != null ? h.SourceHero.Level : 1;
                var lvTxt = MakeText("Lv", shiftGo.transform, $"Lv.{lv}", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleRight, GoldSub, true, fontOverride: _cinzelFont);
                AddShadow(lvTxt.gameObject);
                SetRect(lvTxt.rectTransform, 1, 1, 1, 1, -16, 0, 56, 24, 0, -21);

                // HP Row (recessed dark-ink trough + crisp 6px bar + diamond endcap + Cinzel Bold readouts!)
                var hpKey = MakeText("HpKey", shiftGo.transform, "HP", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleLeft, new Color(0.98f, 0.89f, 0.64f, 1f), true, fontOverride: _cinzelFont);
                AddShadow(hpKey.gameObject);
                SetRect(hpKey.rectTransform, 0, 1, 0, 1, statsLeft, 0, 32, 24, 0, -60);
                var hpVal = MakeText("HpVal", shiftGo.transform, $"{h.Hp}/{h.MaxHp}", JRPGUiArt.FontNumeral, TextAnchor.MiddleRight, IvoryMain, true, bestFit: true, minBestFit: 16, fontOverride: _cinzelFont);
                AddShadow(hpVal.gameObject);
                SetRect(hpVal.rectTransform, 0, 1, 1, 1, statsLeft + 30f, -16, 0, 26, 0, -59);

                var hpTrack = new GameObject("HpTrack").AddComponent<Image>();
                hpTrack.transform.SetParent(shiftGo.transform, false);
                hpTrack.color = new Color(0.03f, 0.05f, 0.09f, 0.86f);
                hpTrack.raycastTarget = false;
                var hpTrackRim = hpTrack.gameObject.AddComponent<Outline>();
                hpTrackRim.effectColor = new Color(0.96f, 0.94f, 0.89f, 0.28f);
                hpTrackRim.effectDistance = new Vector2(1f, -1f);
                SetRect(hpTrack.rectTransform, 0, 1, 1, 1, statsLeft, -16, 0, 6f, 0, -90);

                var hpTrail = new GameObject("HpTrail").AddComponent<Image>();
                hpTrail.transform.SetParent(hpTrack.transform, false);
                hpTrail.color = JRPGUiArt.CinemaHpTrail;
                hpTrail.raycastTarget = false;
                StretchFull(hpTrail.rectTransform, 0, 0, 0, 0);

                var hpFill = new GameObject("HpFill").AddComponent<Image>();
                hpFill.transform.SetParent(hpTrack.transform, false);
                hpFill.color = HpGold;
                hpFill.raycastTarget = false;
                StretchFull(hpFill.rectTransform, 0, 0, 0, 0);

                var hpCap = new GameObject("HpCap").AddComponent<Image>();
                hpCap.transform.SetParent(hpFill.transform, false);
                hpCap.sprite = JRPGUiArt.BattleHairlineDiamond;
                hpCap.color = new Color(1f, 0.97f, 0.88f, 1f);
                hpCap.raycastTarget = false;
                SetRect(hpCap.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 9, 9, 0, 0);

                // MP Row (recessed dark-ink trough + crisp 6px bar aligned flush with portrait shoulder base at y=18!)
                var mpKey = MakeText("MpKey", shiftGo.transform, "MP", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleLeft, new Color(0.72f, 0.91f, 1.00f, 1f), true, fontOverride: _cinzelFont);
                AddShadow(mpKey.gameObject);
                SetRect(mpKey.rectTransform, 0, 1, 0, 1, statsLeft, 0, 32, 24, 0, -110);
                var mpVal = MakeText("MpVal", shiftGo.transform, $"{h.Mp}/{h.MaxMp}", JRPGUiArt.FontNumeral, TextAnchor.MiddleRight, IvoryMain, true, bestFit: true, minBestFit: 16, fontOverride: _cinzelFont);
                AddShadow(mpVal.gameObject);
                SetRect(mpVal.rectTransform, 0, 1, 1, 1, statsLeft + 30f, -16, 0, 26, 0, -109);

                var mpTrack = new GameObject("MpTrack").AddComponent<Image>();
                mpTrack.transform.SetParent(shiftGo.transform, false);
                mpTrack.color = new Color(0.03f, 0.05f, 0.09f, 0.86f);
                mpTrack.raycastTarget = false;
                var mpTrackRim = mpTrack.gameObject.AddComponent<Outline>();
                mpTrackRim.effectColor = new Color(0.96f, 0.94f, 0.89f, 0.28f);
                mpTrackRim.effectDistance = new Vector2(1f, -1f);
                SetRect(mpTrack.rectTransform, 0, 1, 1, 1, statsLeft, -16, 0, 6f, 0, -140);

                var mpFill = new GameObject("MpFill").AddComponent<Image>();
                mpFill.transform.SetParent(mpTrack.transform, false);
                mpFill.color = MpCerulean;
                mpFill.raycastTarget = false;
                StretchFull(mpFill.rectTransform, 0, 0, 0, 0);

                // Etched Diamond Buff Micro-Emblems Row (floats neatly above card top only when buffs are active, never disrupting the portrait/stats rail!)
                var buffRow = new GameObject("BuffRow");
                buffRow.transform.SetParent(shiftGo.transform, false);
                SetRect(buffRow.AddComponent<RectTransform>(), 0, 1, 1, 1, statsLeft, -10, 0, 26, 0, 28);
                var brL = buffRow.AddComponent<HorizontalLayoutGroup>();
                brL.spacing = 12;
                brL.childAlignment = TextAnchor.MiddleLeft;
                brL.childControlWidth = false;
                brL.childControlHeight = false;
                brL.childForceExpandWidth = false;
                brL.childForceExpandHeight = false;

                var atkB = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondAtk, "攻");
                var defB = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondDef, "防");
                var spdB = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondSpd, "速");

                float initHpR = h.MaxHp > 0 ? Mathf.Clamp01((float)h.Hp / h.MaxHp) : 0f;
                var hc = new HeroCard
                {
                    Index = i,
                    RootRect = outerRt,
                    ShiftRect = shiftRt,
                    CardCg = cardCg,
                    ActiveCardHighlight = cardHighlight,
                    LiftDropShadow = liftShadow,
                    TopBeam = topBeam,
                    TopFinial = topFinial,
                    BottomBeam = botBeam,
                    RadialAura = auraImg,
                    PortraitRaw = raw,
                    ActiveStar = actStar,
                    DownBadge = downGo,
                    TouchConfirmBadge = touchConfirm,
                    AllyCursorArrow = allyCur,
                    NameText = nameTxt,
                    LevelText = lvTxt,
                    HpTrailFill = hpTrail,
                    HpFill = hpFill,
                    HpEndCap = hpCap.rectTransform,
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
            if (!eligible) { OnUiCancelFeedback?.Invoke(); return; }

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
            if (!eligible) { OnUiCancelFeedback?.Invoke(); return; }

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
                SafeDestroy(_skillListContainer.GetChild(i).gameObject);
            _skillRows.Clear();

            bool anyDeadAlly = _session != null && _session.Heroes.Any(x => !x.IsAlive);
            int idx = 0;
            foreach (var sid in hero.SkillsOrAi)
            {
                var sk = _db.GetItem(sid);
                if (sk == null) continue;
                int rowIdx = idx++;
                string scope = sk.ResolveTargetScope();
                bool canAfford = hero.Mp >= sk.MpCost;
                bool hasTarget = scope != "DeadAlly" || anyDeadAlly;
                bool enabled = canAfford && hasTarget;
                string disabledReason = !canAfford ? $"魔力不足（需 {sk.MpCost} / 余 {hero.Mp}）"
                    : (!hasTarget ? "当前没有阵亡的队友" : "");

                string rightMeta = !canAfford ? "魔力不足" : (!hasTarget ? "无倒地" : $"{sk.MpCost} MP");
                var entry = BuildDrawerRow(
                    $"Skill_{sid}", _skillListContainer, rowIdx, sid, isSkill: true,
                    sk.Name, rightMeta, enabled, disabledReason,
                    FormatScopeLabel(scope), "魔力消耗", $"{sk.MpCost} MP（余 {hero.Mp}）",
                    BuildEffectSummary(sk), BuildFlavorDesc(sk),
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
                var empty = MakeText("NoSkill", _skillListContainer, "尚未习得魔法", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            }
        }

        private void PopulateItemDrawer()
        {
            if (_itemListContainer == null || _db == null) return;
            for (int i = _itemListContainer.childCount - 1; i >= 0; i--)
                SafeDestroy(_itemListContainer.GetChild(i).gameObject);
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
                    string rightMeta = !hasTarget ? "无倒地" : $"×{count}";

                    var entry = BuildDrawerRow(
                        $"Item_{itemId}", _itemListContainer, rowIdx, itemId, isSkill: false,
                        item.Name, rightMeta, enabled, disabledReason,
                        FormatScopeLabel(scope), "当前库存", $"剩余 {count} 件",
                        BuildEffectSummary(item), BuildFlavorDesc(item),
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
                var empty = MakeText("NoItem", _itemListContainer, "背包中暂无战斗消耗品", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            }
        }

        private DrawerRowEntry BuildDrawerRow(
            string goName, Transform parent, int rowIdx, int entityId, bool isSkill,
            string title, string rightMeta, bool enabled, string disabledReason,
            string scopeLabel, string costKey, string costVal, string effectSummary, string flavorDesc,
            Action onClick, Action onHover)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 50f;

            var hitImg = go.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.004f);
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            AttachPointerHover(go, onHover, null);

            // Option #4 Crisp 4-Point Gold Star Cursor in left gutter (x = -28px inside padded viewport!)
            var star = new GameObject("CursorStar").AddComponent<Image>();
            star.transform.SetParent(go.transform, false);
            star.sprite = JRPGUiArt.BattleCursorStar4;
            star.raycastTarget = false;
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 2, 0, 20, 20, 0, 0);
            star.gameObject.SetActive(false);

            // Text strictly aligned at x = 30 (matches viewport offset -30 -> exact LeftAxisX!)
            var lbl = MakeText("Label", go.transform, title, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, enabled ? IvoryIdle : SlateDown, false, bestFit: true, minBestFit: 15);
            AddShadow(lbl.gameObject);
            StretchFull(lbl.rectTransform, 30, 88, 0, 2);

            bool useCinzelMeta = isSkill && IsAsciiOnly(rightMeta);
            var metaTxt = MakeText("RightMeta", go.transform, rightMeta, JRPGUiArt.FontLabel, TextAnchor.MiddleRight,
                enabled ? (isSkill ? MpCerulean : GoldSub) : CoralDisabled, useCinzelMeta, fontOverride: useCinzelMeta ? _cinzelFont : null);
            AddShadow(metaTxt.gameObject);
            SetRect(metaTxt.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 86, 28, 0, 0);

            var ul = new GameObject("Underline").AddComponent<Image>();
            ul.transform.SetParent(go.transform, false);
            ul.sprite = JRPGUiArt.BattleHairlineFadeRight;
            ul.raycastTarget = false;
            SetRect(ul.rectTransform, 0, 0, 1, 0, 30, 0, 0, 1.8f, 2, 0);
            ul.gameObject.SetActive(false);

            return new DrawerRowEntry
            {
                Index = rowIdx,
                EntityId = entityId,
                IsSkill = isSkill,
                Enabled = enabled,
                Name = title,
                ScopeLabel = scopeLabel,
                CostKey = costKey,
                CostVal = costVal,
                EffectSummary = effectSummary,
                FlavorDesc = flavorDesc,
                DisabledReason = disabledReason,
                Button = btn,
                Underline = ul,
                CursorStar = star.gameObject,
                Label = lbl,
                RightMetaText = metaTxt,
                Rect = rt,
            };
        }

        private void RefreshMainCommandVisuals()
        {
            for (int i = 0; i < _mainCmdRows.Count; i++)
            {
                var r = _mainCmdRows[i];
                bool focused = i == _mainCursorIdx;
                if (r.CursorStar != null) r.CursorStar.SetActive(focused);
                if (r.Underline != null) r.Underline.gameObject.SetActive(focused);
                if (r.Label != null)
                {
                    r.Label.color = !r.Enabled ? SlateDown : (focused ? GoldFocus : IvoryIdle);
                    r.Label.fontStyle = focused && r.Enabled ? FontStyle.Bold : FontStyle.Normal;
                }
            }
        }

        private void RefreshDrawerFocusVisuals(List<DrawerRowEntry> rows, ScrollRect sr)
        {
            if (rows == null || rows.Count == 0)
            {
                if (_detailCol != null) _detailCol.SetActive(false);
                return;
            }
            if (_detailCol != null) _detailCol.SetActive(true);
            _drawerCursorIdx = Mathf.Clamp(_drawerCursorIdx, 0, rows.Count - 1);

            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                bool focused = i == _drawerCursorIdx;
                if (r.CursorStar != null) r.CursorStar.SetActive(focused);
                if (r.Underline != null)
                {
                    r.Underline.gameObject.SetActive(focused);
                    r.Underline.color = r.Enabled ? Color.white : CoralDisabled;
                }
                if (r.Label != null)
                {
                    r.Label.color = !r.Enabled ? SlateDown : (focused ? GoldFocus : IvoryIdle);
                    r.Label.fontStyle = focused && r.Enabled ? FontStyle.Bold : FontStyle.Normal;
                }
            }

            var sel = rows[_drawerCursorIdx];
            if (_detailTitleText != null) _detailTitleText.text = sel.Name;
            if (_detailScopeText != null) _detailScopeText.text = sel.ScopeLabel;
            if (_detailEffectKeyText != null) _detailEffectKeyText.text = sel.Enabled ? (sel.IsSkill ? "技能效果" : "物品效果") : "状态提示";
            if (_detailEffectValText != null)
            {
                _detailEffectValText.text = sel.Enabled ? sel.EffectSummary : sel.DisabledReason;
                _detailEffectValText.color = sel.Enabled ? ExpJade : CoralDisabled;
            }
            if (_detailCostKeyText != null) _detailCostKeyText.text = sel.CostKey;
            if (_detailCostValText != null)
            {
                _detailCostValText.text = sel.CostVal;
                _detailCostValText.color = sel.IsSkill ? MpCerulean : GoldFocus;
            }
            if (_detailDescText != null) _detailDescText.text = sel.FlavorDesc;

            ScrollDrawerToFocusedRow(sr, rows.Count, _drawerCursorIdx);
        }

        private static void ScrollDrawerToFocusedRow(ScrollRect sr, int totalCount, int focusedIdx)
        {
            if (sr == null || totalCount <= 1) { if (sr != null) sr.verticalNormalizedPosition = 1f; return; }
            if (sr.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
            float contentH = sr.content != null ? sr.content.rect.height : 0f;
            float vpH = sr.viewport != null ? sr.viewport.rect.height : 0f;
            if (contentH <= vpH + 2f) { sr.verticalNormalizedPosition = 1f; return; }
            float rowPitch = 52f;
            float itemTop = focusedIdx * rowPitch;
            float itemBot = itemTop + 50f;
            float scrollRange = contentH - vpH;
            float curY = (1f - sr.verticalNormalizedPosition) * scrollRange;
            if (itemTop < curY + 4f)
                sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(Mathf.Max(0f, itemTop - 4f) / scrollRange);
            else if (itemBot > curY + vpH - 4f)
                sr.verticalNormalizedPosition = 1f - Mathf.Clamp01(Mathf.Min(scrollRange, itemBot - vpH + 4f) / scrollRange);
        }

        private static string FormatScopeLabel(string scope) => scope switch
        {
            "SingleEnemy" => "单体敌方",
            "AllEnemies" => "全体敌方",
            "SingleAlly" => "单体队友",
            "AllAllies" => "全体队友",
            "DeadAlly" => "阵亡队友",
            "Self" => "自身",
            _ => "单体敌方",
        };

        private static string BuildEffectSummary(ItemDef def)
        {
            if (def == null) return "";
            string kind = def.ResolveEffectKind();
            var parts = new List<string>();
            if (kind == "Revive") parts.Add("复活阵亡队友");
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
                if (def.HpRestore > 0) parts.Add($"回复 {def.HpRestore} 生命");
                else if (def.Power > 0) parts.Add($"回复约 {def.Power} 生命");
                if (def.MpRestore > 0) parts.Add($"回复 {def.MpRestore} 魔力");
                if (parts.Count == 0) parts.Add("恢复生命值");
            }
            else
            {
                int pwr = Mathf.Abs(def.Power);
                if (pwr > 0) parts.Add($"威力 {pwr}");
                parts.Add(def.ResolveTargetScope() == "AllEnemies" ? "全体魔法打击" : "单体魔法打击");
            }
            return string.Join(" · ", parts);
        }

        private static string BuildFlavorDesc(ItemDef def)
        {
            if (def == null) return "";
            if (!string.IsNullOrEmpty(def.Desc)) return def.Desc;
            string kind = def.ResolveEffectKind();
            return kind switch
            {
                "Revive" => "以神圣光辉唤醒倒下的同伴并令其重返战阵。",
                "BuffAtk" => "凝聚战意祝福，显著强化同伴的物理打击威力。",
                "BuffDef" => "构筑坚韧护壁，减轻敌方猛攻带来的创伤。",
                "BuffSpd" => "借风之律动加快身法，抢占行动先机。",
                "Heal" => "柔和的治愈光流抚平伤痕，稳固战线。",
                _ => "唤起元素魔力直击敌阵要害。",
            };
        }

        private void RefreshHeroCardBars(HeroCard hc, Combatant h, bool snapTrail)
        {
            float hpRatio = h.MaxHp > 0 ? Mathf.Clamp01((float)hc.DisplayedHp / h.MaxHp) : 0f;
            hc.VisualHpRatio = hpRatio;
            if (snapTrail || hpRatio > hc.TrailHpRatio) hc.TrailHpRatio = hpRatio;

            hc.HpFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
            hc.HpTrailFill.rectTransform.anchorMax = new Vector2(hc.TrailHpRatio, 1f);
            if (hc.HpEndCap != null) hc.HpEndCap.gameObject.SetActive(hpRatio > 0.02f);

            hc.IsDown = hc.DisplayedHp <= 0;
            hc.IsDanger = !hc.IsDown && hpRatio < 0.28f;

            hc.HpFill.color = hc.IsDanger ? HpDanger : HpGold;
            hc.HpValueText.text = $"{hc.DisplayedHp}/{h.MaxHp}";
            hc.HpValueText.color = hc.IsDown ? SlateDown : (hc.IsDanger ? HpDanger : IvoryMain);

            float mpRatio = h.MaxMp > 0 ? Mathf.Clamp01((float)hc.DisplayedMp / h.MaxMp) : 0f;
            hc.MpFill.rectTransform.anchorMax = new Vector2(mpRatio, 1f);
            hc.MpValueText.text = $"{hc.DisplayedMp}/{h.MaxMp}";
            hc.MpValueText.color = hc.IsDown ? SlateDown : IvoryMain;

            int lv = h.SourceHero != null ? h.SourceHero.Level : 1;
            hc.LevelText.text = $"Lv.{lv}";
            if (hc.DownBadge != null) hc.DownBadge.SetActive(hc.IsDown);
            if (hc.PortraitRaw != null)
            {
                if (hc.IsDown && JRPGUiArt.FeatheredBustDownMaterial != null)
                    hc.PortraitRaw.material = JRPGUiArt.FeatheredBustDownMaterial;
                else if (hc.IsActiveTurn && JRPGUiArt.FeatheredBustActiveMaterial != null)
                    hc.PortraitRaw.material = JRPGUiArt.FeatheredBustActiveMaterial;
                else if (JRPGUiArt.FeatheredBustMaterial != null)
                    hc.PortraitRaw.material = JRPGUiArt.FeatheredBustMaterial;
                hc.PortraitRaw.color = hc.IsDown ? new Color(0.62f, 0.64f, 0.68f, 0.90f) : Color.white;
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
            ep.HpFill.color = hpRatio < 0.30f ? HpEnemyLowRed : HpEnemyRed;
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
            if (hc == null) return;

            float statsLeft = GetPartyCardStatsLeft(_heroCards.Count);
            if (_pickingAlly)
            {
                hc.CardCg.alpha = hc.IsAllyEligible ? 1f : 0.45f;
                hc.TargetLiftY = hc.IsAllyFocused ? AllyFocusedLiftY : 0f;
                if (hc.ActiveCardHighlight != null)
                {
                    hc.ActiveCardHighlight.gameObject.SetActive(hc.IsAllyFocused);
                    hc.ActiveCardHighlight.color = new Color(0.62f, 1.00f, 0.84f, 1f);
                }
                if (hc.LiftDropShadow != null) hc.LiftDropShadow.gameObject.SetActive(false);
                if (hc.TopBeam != null) hc.TopBeam.gameObject.SetActive(false);
                if (hc.TopFinial != null) hc.TopFinial.gameObject.SetActive(false);
                if (hc.BottomBeam != null) hc.BottomBeam.gameObject.SetActive(false);
                if (hc.RadialAura != null)
                {
                    hc.RadialAura.gameObject.SetActive(hc.IsAllyEligible);
                    hc.RadialAura.sprite = hc.IsAllyFocused ? JRPGUiArt.BattleHeroAuraTarget : JRPGUiArt.BattleHeroAuraGold;
                    hc.RadialAura.color = Color.white;
                }
                if (hc.ActiveStar != null) hc.ActiveStar.SetActive(false);
                if (hc.AllyCursorArrow != null) hc.AllyCursorArrow.SetActive(hc.IsAllyFocused);
                if (hc.TouchConfirmBadge != null)
                    hc.TouchConfirmBadge.SetActive(ActiveInputMode == BattleInputMode.Touch && _touchPendingAllyIdx == hc.Index && hc.IsAllyEligible);
                SetRect(hc.NameText.rectTransform, 0, 1, 1, 1, statsLeft, -68, 0, 30, 0, -18);
                hc.NameText.color = hc.IsAllyFocused ? ExpJade : (hc.IsAllyEligible ? IvoryMain : SlateDown);
                if (!Application.isPlaying && hc.ShiftRect != null)
                {
                    hc.CurrentLiftY = hc.TargetLiftY;
                    hc.ShiftRect.anchoredPosition = new Vector2(0f, hc.CurrentLiftY);
                }
                return;
            }

            if (hc.AllyCursorArrow != null) hc.AllyCursorArrow.SetActive(false);
            if (hc.TouchConfirmBadge != null) hc.TouchConfirmBadge.SetActive(false);

            bool showStar = hc.IsActiveTurn && !hc.IsDown;
            if (hc.ActiveStar != null) hc.ActiveStar.SetActive(showStar);
            SetRect(hc.NameText.rectTransform, 0, 1, 1, 1, showStar ? statsLeft + 19f : statsLeft, -68, 0, 30, 0, -18);

            // FF / Octopath HD-2D active turn highlight:
            // Active hero's aligned card smoothly rises +16px with illuminated champagne-gold pedestal & silhouette outline,
            // while inactive heroes stay calmly anchored on the shared horizontal baseline.
            if (hc.IsDown)
            {
                hc.CardCg.alpha = 0.90f;
                hc.TargetLiftY = 0f;
                if (hc.ActiveCardHighlight != null) hc.ActiveCardHighlight.gameObject.SetActive(false);
                if (hc.LiftDropShadow != null) hc.LiftDropShadow.gameObject.SetActive(false);
                if (hc.TopBeam != null) hc.TopBeam.gameObject.SetActive(false);
                if (hc.TopFinial != null) hc.TopFinial.gameObject.SetActive(false);
                if (hc.BottomBeam != null) hc.BottomBeam.gameObject.SetActive(false);
                if (hc.RadialAura != null) hc.RadialAura.gameObject.SetActive(false);
                hc.NameText.color = SlateDown;
                if (hc.LevelText != null) hc.LevelText.color = SlateDown;
            }
            else if (hc.IsActiveTurn)
            {
                hc.CardCg.alpha = 1f;
                hc.TargetLiftY = ActiveTurnLiftY;
                if (hc.ActiveCardHighlight != null)
                {
                    hc.ActiveCardHighlight.gameObject.SetActive(true);
                    hc.ActiveCardHighlight.color = Color.white;
                }
                if (hc.LiftDropShadow != null) hc.LiftDropShadow.gameObject.SetActive(false);
                // 9-sliced Crystalline Frame provides the seamless glowing white-core + ice-cyan border with zero duplicate lines
                if (hc.TopBeam != null) hc.TopBeam.gameObject.SetActive(false);
                if (hc.TopFinial != null) hc.TopFinial.gameObject.SetActive(false);
                if (hc.BottomBeam != null) hc.BottomBeam.gameObject.SetActive(false);
                if (hc.RadialAura != null) hc.RadialAura.gameObject.SetActive(false);
                hc.NameText.color = new Color(0.95f, 0.99f, 1.00f, 1f);
                if (hc.LevelText != null) hc.LevelText.color = new Color(0.72f, 0.92f, 1.00f, 0.96f);
            }
            else if (hc.IsDanger)
            {
                hc.CardCg.alpha = 0.94f;
                hc.TargetLiftY = 0f;
                if (hc.ActiveCardHighlight != null) hc.ActiveCardHighlight.gameObject.SetActive(false);
                if (hc.LiftDropShadow != null) hc.LiftDropShadow.gameObject.SetActive(false);
                if (hc.TopBeam != null) hc.TopBeam.gameObject.SetActive(false);
                if (hc.TopFinial != null) hc.TopFinial.gameObject.SetActive(false);
                if (hc.BottomBeam != null) hc.BottomBeam.gameObject.SetActive(false);
                if (hc.RadialAura != null)
                {
                    hc.RadialAura.gameObject.SetActive(true);
                    hc.RadialAura.sprite = JRPGUiArt.BattleHeroAuraDanger;
                }
                hc.NameText.color = IvoryMain;
                if (hc.LevelText != null) hc.LevelText.color = GoldSub;
            }
            else
            {
                hc.CardCg.alpha = 0.88f;
                hc.TargetLiftY = 0f;
                if (hc.ActiveCardHighlight != null) hc.ActiveCardHighlight.gameObject.SetActive(false);
                if (hc.LiftDropShadow != null) hc.LiftDropShadow.gameObject.SetActive(false);
                if (hc.TopBeam != null) hc.TopBeam.gameObject.SetActive(false);
                if (hc.TopFinial != null) hc.TopFinial.gameObject.SetActive(false);
                if (hc.BottomBeam != null) hc.BottomBeam.gameObject.SetActive(false);
                if (hc.RadialAura != null) hc.RadialAura.gameObject.SetActive(false);
                hc.NameText.color = IvoryMain;
                if (hc.LevelText != null) hc.LevelText.color = GoldSub;
            }

            if (!Application.isPlaying && hc.ShiftRect != null)
            {
                hc.CurrentLiftY = hc.TargetLiftY;
                hc.ShiftRect.anchoredPosition = new Vector2(0f, hc.CurrentLiftY);
            }
        }

        private void UpdateEnemyPlateHighlights()
        {
            int count = _enemyPlates.Count;
            for (int i = 0; i < count; i++)
            {
                var ep = _enemyPlates[i];
                bool sel = i == _selectedEnemyIdx;
                if (ep.CapLeft != null) ep.CapLeft.SetActive(sel);
                if (ep.CapRight != null) ep.CapRight.SetActive(sel);
                if (ep.MistBg != null) ep.MistBg.color = sel ? new Color(1f, 1f, 1f, 0.86f) : new Color(1f, 1f, 1f, 0.62f);
                if (ep.HpTrackImage != null)
                {
                    ep.HpTrackImage.sprite = sel ? JRPGUiArt.BattleHpTrackFrameSelected : JRPGUiArt.BattleHpTrackFrameIdle;
                    ep.HpTrackImage.type = Image.Type.Sliced;
                    ep.HpTrackImage.color = Color.white;
                }

                if (sel)
                {
                    // Restrained classic width (142px, never bloated 248px!) so plates never span two enemies
                    ep.FootRect.sizeDelta = new Vector2(142, 35);
                    ep.HpLabel.gameObject.SetActive(true);
                    ep.HpLabel.fontSize = 13;
                    ep.NameLabel.fontSize = 17;
                    ep.NameLabel.fontStyle = FontStyle.Bold;
                    ep.NameLabel.color = GoldFocus;
                    ep.NameLabel.alignment = TextAnchor.MiddleLeft;
                    float left = ep.BossStar != null && ep.BossStar.activeSelf ? 22f : 5f;
                    SetRect(ep.HpTrackRect, 0, 1, 1, 1, 5, -5, 0, 10f, 0, -2);
                    SetRect(ep.NameLabel.rectTransform, 0, 0, 1, 0, left, -60, 0, 21, 1, 0);
                    SetRect(ep.HpLabel.rectTransform, 1, 0, 1, 0, -5, 0, 56, 21, 1, 0);
                    if (ep.BossStar != null)
                        SetRect(ep.BossStar.GetComponent<RectTransform>(), 0, 0, 0, 0, 5, 0, 14, 14, 4, 0);
                }
                else
                {
                    ep.FootRect.sizeDelta = new Vector2(96, 32);
                    ep.HpLabel.gameObject.SetActive(false);
                    ep.NameLabel.fontSize = 15;
                    ep.NameLabel.fontStyle = ep.IsBoss ? FontStyle.Bold : FontStyle.Normal;
                    ep.NameLabel.color = ep.IsBoss ? GoldSub : IvoryMain;
                    ep.NameLabel.alignment = TextAnchor.MiddleCenter;
                    SetRect(ep.HpTrackRect, 0, 1, 1, 1, 4, -4, 0, 9f, 0, -2);
                    SetRect(ep.NameLabel.rectTransform, 0, 0, 1, 0, 2, -2, 0, 20, 1, 0);
                    if (ep.BossStar != null)
                        SetRect(ep.BossStar.GetComponent<RectTransform>(), 0, 0, 0, 0, 3, 0, 12, 12, 5, 0);
                }
            }
            UpdateTurnOrderTargetHighlight();
        }

        private void RefreshDeviceHintVisuals()
        {
            var mode = ActiveInputMode;
            bool showKeycaps = mode != BattleInputMode.Touch;

            if (_speedKeyBadge != null) _speedKeyBadge.SetActive(showKeycaps);
            if (_speedKeyBadgeText != null) _speedKeyBadgeText.text = mode == BattleInputMode.Gamepad ? "RB" : "F";
            if (_speedBtnText != null)
                SetRect(_speedBtnText.rectTransform, 1, 0.5f, 1, 0.5f, showKeycaps ? -36f : -2f, 0, 114, 32, 0, 0);

            if (_drawerBackText != null)
            {
                _drawerBackText.text = mode switch
                {
                    BattleInputMode.Gamepad => "←  返回指令  [B]",
                    BattleInputMode.Touch => "←  返回指令",
                    _ => "←  返回指令",
                };
            }

            if (_victoryCtaSubText != null)
            {
                _victoryCtaSubText.gameObject.SetActive(showKeycaps);
                _victoryCtaSubText.text = mode == BattleInputMode.Gamepad ? "按 A 键继续" : "按空格或回车继续";
            }
            if (_outcomeSimpleCta != null)
            {
                _outcomeSimpleCta.text = mode switch
                {
                    BattleInputMode.Gamepad => "✦  继续冒险  [A]  ✦",
                    BattleInputMode.Touch => "✦  继续冒险  ✦",
                    _ => "✦  继续冒险  ✦",
                };
            }

            // Keep the bottom margin completely clean and uncluttered (redundant keyboard legends removed).
            if (_inputHintBar != null) _inputHintBar.SetActive(false);
        }

        private void SetLeftVeilExpanded(bool expanded)
        {
            if (_veilBLRect != null)
                SetRect(_veilBLRect, 0, 0, 0, 0, 0, 0, expanded ? 1080f : 740f, expanded ? 600f : 540f, 0, 0);
            UpdateResponsivePartyDockWidth();
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static string SpaceChars(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 3) return s;
            return string.Join(" ", s.ToCharArray());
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
            int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(actorId, 1, 5);
            var hdPortrait = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadPortrait(spId);
            if (hdPortrait != null)
            {
                uvRect = headCrop
                    ? JRPGUiArt.DefaultHeadCropUv
                    : JRPGUiArt.DefaultBustPortraitUv;
                return hdPortrait;
            }
            if (def != null && !string.IsNullOrEmpty(def.BattleSprite))
            {
                var customBattle = LoadTextureCached(def.BattleSprite);
                if (customBattle != null) return customBattle;
            }
            var walk = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadWalkSheet(spId, def != null ? def.FieldSprite : null);
            if (walk.Texture != null)
            {
                int cols = def != null && def.SpriteGridCols > 0 ? def.SpriteGridCols : Mathf.Max(1, walk.Cols);
                int rows = def != null && def.SpriteGridRows > 0 ? def.SpriteGridRows : Mathf.Max(1, walk.Rows);
                float uW = 1f / cols, vH = 1f / rows;
                int rowFromTop = rows >= 3 ? 2 : 0;
                float uX = RainbowEngine.Unity.HD2D.HD2DSpriteSource.GetIdleCol(cols, rows) * uW;
                float hFrac = headCrop ? 0.78f : 1f;
                uvRect = new Rect(uX, 1f - (rowFromTop + hFrac) * vH, uW, vH * hFrac);
                return walk.Texture;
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
                    uvRect = JRPGUiArt.DefaultBustPortraitUv;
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
                if (_enemyPlates[i].FootRect != null) SafeDestroy(_enemyPlates[i].FootRect.gameObject);
                if (_enemyPlates[i].BodyHitRect != null) SafeDestroy(_enemyPlates[i].BodyHitRect.gameObject);
                if (_enemyPlates[i].HeadCursorRect != null) SafeDestroy(_enemyPlates[i].HeadCursorRect.gameObject);
            }
            _enemyPlates.Clear();

            for (int i = 0; i < _popups.Count; i++)
                if (_popups[i].Rect != null) SafeDestroy(_popups[i].Rect.gameObject);
            _popups.Clear();

            if (_partyContainer != null)
            {
                for (int i = _partyContainer.childCount - 1; i >= 0; i--)
                    SafeDestroy(_partyContainer.GetChild(i).gameObject);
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

            // 0. Feathered Atmospheric Dark-Ink Veils (full-canvas, zero closed boxes!)
            _veilsRoot = new GameObject("AtmosphericInkVeils");
            _veilsRoot.transform.SetParent(cGo.transform, false);
            StretchFull(_veilsRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);

            var vTL = new GameObject("VeilTL").AddComponent<Image>();
            vTL.transform.SetParent(_veilsRoot.transform, false);
            vTL.sprite = JRPGUiArt.BattleVeilCornerTL;
            vTL.raycastTarget = false;
            SetRect(vTL.rectTransform, 0, 1, 0, 1, 0, 0, 1320, 270, 0, 0);

            var vTR = new GameObject("VeilTR").AddComponent<Image>();
            vTR.transform.SetParent(_veilsRoot.transform, false);
            vTR.sprite = JRPGUiArt.BattleVeilCornerTR;
            vTR.raycastTarget = false;
            SetRect(vTR.rectTransform, 1, 1, 1, 1, 0, 0, 660, 230, 0, 0);

            var vBot = new GameObject("VeilBottom").AddComponent<Image>();
            vBot.transform.SetParent(_veilsRoot.transform, false);
            vBot.sprite = JRPGUiArt.BattleVeilBottomStrip;
            vBot.raycastTarget = false;
            SetRect(vBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 480, 0, 0);

            var vBL = new GameObject("VeilBL").AddComponent<Image>();
            vBL.transform.SetParent(_veilsRoot.transform, false);
            vBL.sprite = JRPGUiArt.BattleVeilCornerBL;
            vBL.raycastTarget = false;
            _veilBLRect = vBL.rectTransform;
            SetRect(_veilBLRect, 0, 0, 0, 0, 0, 0, 740, 540, 0, 0);

            // 1. World-Tracked Overlay Layer (full-canvas for 1:1 screen-space projection)
            // Strict sub-layer stack (bottom -> top): BodyHit -> EnemyPlates (3D depth-sorted) -> HeadCursors -> DamagePopups
            var ovGo = new GameObject("WorldOverlayLayer");
            ovGo.transform.SetParent(cGo.transform, false);
            _overlayLayer = ovGo.AddComponent<RectTransform>();
            StretchFull(_overlayLayer, 0, 0, 0, 0);

            var hitLayerGo = new GameObject("EnemyBodyHitLayer");
            hitLayerGo.transform.SetParent(_overlayLayer, false);
            _enemyBodyHitLayer = hitLayerGo.AddComponent<RectTransform>();
            StretchFull(_enemyBodyHitLayer, 0, 0, 0, 0);

            var plateLayerGo = new GameObject("EnemyPlateLayer");
            plateLayerGo.transform.SetParent(_overlayLayer, false);
            _enemyPlateLayer = plateLayerGo.AddComponent<RectTransform>();
            StretchFull(_enemyPlateLayer, 0, 0, 0, 0);

            var cursorLayerGo = new GameObject("EnemyCursorLayer");
            cursorLayerGo.transform.SetParent(_overlayLayer, false);
            _enemyCursorLayer = cursorLayerGo.AddComponent<RectTransform>();
            StretchFull(_enemyCursorLayer, 0, 0, 0, 0);

            var popupLayerGo = new GameObject("BattlePopupLayer");
            popupLayerGo.transform.SetParent(_overlayLayer, false);
            _popupLayer = popupLayerGo.AddComponent<RectTransform>();
            StretchFull(_popupLayer, 0, 0, 0, 0);

            // 2. SafeArea-Fitted HUD Root
            _root = new GameObject("BattleHudRoot");
            _root.transform.SetParent(cGo.transform, false);
            _rootRect = _root.AddComponent<RectTransform>();
            StretchFull(_rootRect, 0, 0, 0, 0);
            _root.AddComponent<HD2DSafeAreaFitter>();

            // 2a. Top-Left Editorial Turn Label + Continuous Gold-Wire CTB Diamond Timeline (aligned at LeftAxisX!)
            var turnBlock = new GameObject("TurnHeader");
            turnBlock.transform.SetParent(_root.transform, false);
            _turnHeaderGo = turnBlock;
            SetRect(turnBlock.AddComponent<RectTransform>(), 0, 1, 0, 1, LeftAxisX, 0, 172, 50, 0, -28);

            _turnBadgeText = MakeText("TurnBadge", turnBlock.transform, "第 01 回合", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryMain, true);
            AddOutline(_turnBadgeText.gameObject);
            SetRect(_turnBadgeText.rectTransform, 0, 1, 1, 1, 0, 0, 0, 40, 0, 0);

            var turnRule = new GameObject("TurnRule").AddComponent<Image>();
            turnRule.transform.SetParent(turnBlock.transform, false);
            turnRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            turnRule.raycastTarget = false;
            SetRect(turnRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.2f, 2, 0);

            var turnPin = new GameObject("TurnPin").AddComponent<Image>();
            turnPin.transform.SetParent(turnBlock.transform, false);
            turnPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            turnPin.raycastTarget = false;
            SetRect(turnPin.rectTransform, 0, 0, 0, 0, -2, 0, 7, 7, 0, 0);

            var tlHost = new GameObject("DiamondTurnStripHost");
            tlHost.transform.SetParent(_root.transform, false);
            _timelineHostGo = tlHost;
            var tlHostRt = tlHost.AddComponent<RectTransform>();
            SetRect(tlHostRt, 0, 1, 0, 1, LeftAxisX + 196f, 0, 760, 80, 0, -16);

            _timelineWire = new GameObject("TimelineGoldWire").AddComponent<Image>();
            _timelineWire.transform.SetParent(tlHost.transform, false);
            _timelineWire.sprite = JRPGUiArt.BattleHairlineFadeRight;
            _timelineWire.color = new Color(0.92f, 0.80f, 0.56f, 0.62f);
            _timelineWire.raycastTarget = false;
            SetRect(_timelineWire.rectTransform, 0, 0.5f, 0, 0.5f, -14, 0, 520, 1.8f, 0, 0);

            var tlGo = new GameObject("DiamondTurnStrip");
            tlGo.transform.SetParent(tlHost.transform, false);
            _turnOrderRect = tlGo.AddComponent<RectTransform>();
            StretchFull(_turnOrderRect, 0, 0, 0, 0);
            var tlLayout = tlGo.AddComponent<HorizontalLayoutGroup>();
            tlLayout.spacing = 14;
            tlLayout.childAlignment = TextAnchor.MiddleLeft;
            tlLayout.childControlWidth = true;
            tlLayout.childControlHeight = true;
            tlLayout.childForceExpandWidth = false;
            tlLayout.childForceExpandHeight = false;
            _turnOrderContainer = tlGo.transform;

            // 2b. Top-Right Borderless Typographic Speed Control ONLY (Zero Debug VFX Button, Zero Pill Box!)
            var spdGo = new GameObject("BtnSpeed");
            spdGo.transform.SetParent(_root.transform, false);
            var spdHit = spdGo.AddComponent<Image>();
            spdHit.color = new Color(0f, 0f, 0f, 0.004f);
            _speedHitRect = spdHit.rectTransform;
            SetRect(_speedHitRect, 1, 1, 1, 1, -RightMarginX, 0, 212, 54, 0, -28);
            var spdBtn = spdGo.AddComponent<Button>();
            spdBtn.transition = Selectable.Transition.None;
            spdBtn.onClick.AddListener(() => OnToggleDoubleSpeed?.Invoke());

            var clkImg = new GameObject("ClockDiamond").AddComponent<Image>();
            clkImg.transform.SetParent(spdGo.transform, false);
            clkImg.sprite = JRPGUiArt.BattleSpeedDiamondClock;
            clkImg.preserveAspect = true;
            clkImg.raycastTarget = false;
            SetRect(clkImg.rectTransform, 0, 0.5f, 0, 0.5f, 44, 0, 22, 22, 0, 0);

            _speedBtnText = MakeText("SpdLbl", spdGo.transform, "1× 原速", JRPGUiArt.FontBody, TextAnchor.MiddleRight, IvoryMain, true);
            AddOutline(_speedBtnText.gameObject);
            SetRect(_speedBtnText.rectTransform, 1, 0.5f, 1, 0.5f, -36, 0, 114, 32, 0, 0);

            var spdKeyImg = new GameObject("SpdKeyOutline").AddComponent<Image>();
            spdKeyImg.transform.SetParent(spdGo.transform, false);
            spdKeyImg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            spdKeyImg.type = Image.Type.Sliced;
            spdKeyImg.raycastTarget = false;
            SetRect(spdKeyImg.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 28, 24, 0, 0);
            _speedKeyBadge = spdKeyImg.gameObject;
            _speedKeyBadgeText = MakeText("KeyTxt", spdKeyImg.transform, "F", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: _cinzelFont);
            StretchFull(_speedKeyBadgeText.rectTransform, 2, 2, 0, 0);

            _speedUnderline = new GameObject("SpdUnderline").AddComponent<Image>();
            _speedUnderline.transform.SetParent(spdGo.transform, false);
            _speedUnderline.sprite = JRPGUiArt.BattleHairlineFadeLeft;
            _speedUnderline.raycastTarget = false;
            SetRect(_speedUnderline.rectTransform, 1, 0, 1, 0, 0, 0, 172, 2f, 6, 0);

            // 2c. Ultimate Cut-In & Flash/Curtain
            BuildCinematicOverlays(cGo.transform);
            BuildBossCinemaOverlays(cGo.transform);

            // 2d. Top-Center Floating Mist Callout Banner (Zero box border!)
            _calloutBanner = new GameObject("ActionCallout");
            _calloutBanner.transform.SetParent(_root.transform, false);
            var cbImg = _calloutBanner.AddComponent<Image>();
            cbImg.sprite = JRPGUiArt.BattleVeilLocalMist;
            cbImg.raycastTarget = false;
            SetRect(cbImg.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 720, 70, 0, -92);
            var cbRule = new GameObject("CalloutRule").AddComponent<Image>();
            cbRule.transform.SetParent(_calloutBanner.transform, false);
            cbRule.sprite = JRPGUiArt.BattleHairlineCenter;
            cbRule.color = new Color(1f, 1f, 1f, 0.72f);
            cbRule.raycastTarget = false;
            SetRect(cbRule.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 420, 1.8f, 6, 0);
            _calloutText = MakeText("CalloutTxt", _calloutBanner.transform, "", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, GoldFocus, true, bestFit: true, minBestFit: 17);
            AddOutline(_calloutText.gameObject);
            StretchFull(_calloutText.rectTransform, 24, 24, 4, 8);
            _calloutBanner.SetActive(false);

            // 2e. Bottom-Left Laser-Aligned Borderless Command Deck + Dual-Column Drawer
            BuildCommandAndDrawerDeck();

            // 2f. Bottom-Right Borderless Architectural Party Ribbon (aligned to PartyDockBottomY = 30px, Issue #92)
            var partyDock = new GameObject("PartyStatusDock");
            partyDock.transform.SetParent(_root.transform, false);
            _partyDockRect = partyDock.AddComponent<RectTransform>();
            SetRect(_partyDockRect, 1, 0, 1, 0, -RightMarginX, 0, 1340, PartyDockHeight, PartyDockBottomY, 0);

            var partyRow = new GameObject("PartyRow");
            partyRow.transform.SetParent(partyDock.transform, false);
            StretchFull(partyRow.AddComponent<RectTransform>(), 0, 0, 0, 2);
            var pLayout = partyRow.AddComponent<HorizontalLayoutGroup>();
            pLayout.spacing = 22;
            pLayout.childAlignment = TextAnchor.LowerRight;
            pLayout.childControlWidth = true;
            pLayout.childControlHeight = true;
            pLayout.childForceExpandWidth = false;
            pLayout.childForceExpandHeight = false;
            _partyRowLayout = pLayout;
            _partyContainer = partyRow.transform;

            // 2g. Quiet Bottom-Left Adaptive Control Legend (strictly aligned at LeftAxisX, zero pill!)
            var hintGo = new GameObject("InputHintFooter");
            hintGo.transform.SetParent(_root.transform, false);
            SetRect(hintGo.AddComponent<RectTransform>(), 0, 0, 0, 0, LeftAxisX, 0, 880, 28, 12, 0);
            _inputHintText = MakeText("HintTxt", hintGo.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.95f, 0.93f, 0.88f, 0.92f), false);
            AddShadow(_inputHintText.gameObject);
            StretchFull(_inputHintText.rectTransform, 0, 0, 0, 0);
            _inputHintBar = hintGo;
            _inputHintBar.SetActive(false);

            // 3. Cinema Letterbox Outcome & Victory Celebration
            BuildOutcomeLetterbox();
        }

        private void BuildCommandAndDrawerDeck()
        {
            _commandPanel = new GameObject("CommandPanel");
            _commandPanel.transform.SetParent(_root.transform, false);
            _commandPanelRect = _commandPanel.AddComponent<RectTransform>();
            SetRect(_commandPanelRect, 0, 0, 0, 0, LeftAxisX, 0, 620, 360, BottomAxisY, 0);

            // --- Level 0: Main Command Deck (width 268px, strictly aligned at x=0 -> screen LeftAxisX!) ---
            _mainDeckContainer = new GameObject("MainDeck");
            _mainDeckContainer.transform.SetParent(_commandPanel.transform, false);
            SetRect(_mainDeckContainer.AddComponent<RectTransform>(), 0, 0, 0, 0, 0, 0, 268, 286, 0, 0);

            var hdr = BuildEditorialColumnHeader(_mainDeckContainer.transform, 268, out _commandTitle, out _commandSubtitle, "丽 莎", "行动指令", JRPGUiArt.FontTitle);
            SetRect(hdr, 0, 1, 1, 1, 0, 0, 0, 54, 0, 0);

            var mainList = new GameObject("MainCmdList");
            mainList.transform.SetParent(_mainDeckContainer.transform, false);
            SetRect(mainList.AddComponent<RectTransform>(), 0, 0, 1, 1, 0, 0, 0, 0, 0, -62);
            var vl = mainList.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 2;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = true;

            _mainCmdRows.Clear();
            _mainCmdRows.Add(CreateMainCommandRow(0, "BtnAttack", mainList.transform, "攻 击"));
            _mainCmdRows.Add(CreateMainCommandRow(1, "BtnSkill", mainList.transform, "魔 法"));
            _mainCmdRows.Add(CreateMainCommandRow(2, "BtnItem", mainList.transform, "物 品"));
            var runRow = CreateMainCommandRow(3, "BtnRun", mainList.transform, "逃 跑", addDisabledTag: true);
            _mainCmdRows.Add(runRow);
            _runBtn = runRow.Button;

            // --- Level 1: Top-Aligned Dual-Column Skill/Item Drawer + Editorial Detail Note ---
            _drawerShell = new GameObject("DualColumnDrawer");
            _drawerShell.transform.SetParent(_commandPanel.transform, false);
            SetRect(_drawerShell.AddComponent<RectTransform>(), 0, 0, 0, 0, 0, 0, 560, 348, 0, 0);

            // Left Column (248px wide)
            var leftCol = new GameObject("DrawerLeftCol");
            leftCol.transform.SetParent(_drawerShell.transform, false);
            SetRect(leftCol.AddComponent<RectTransform>(), 0, 0, 0, 1, 0, 0, 248, 0, 0, 0);

            var dHdr = BuildEditorialColumnHeader(leftCol.transform, 248, out _drawerHeaderTitle, out _drawerHeaderSub, "魔 法", "丽莎", JRPGUiArt.FontTitle);
            SetRect(dHdr, 0, 1, 1, 1, 0, 0, 0, 52, 0, 0);

            _skillScrollHost = CreateBorderlessScrollHost("SkillList", leftCol.transform, out _skillScrollRect, out _skillListContainer);
            _itemScrollHost = CreateBorderlessScrollHost("ItemList", leftCol.transform, out _itemScrollRect, out _itemListContainer);

            var backGo = new GameObject("BtnDrawerBack");
            backGo.transform.SetParent(leftCol.transform, false);
            var backHit = backGo.AddComponent<Image>();
            backHit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(backHit.rectTransform, 0, 0, 1, 0, 0, 0, 0, 42, 0, 0);
            var backBtn = backGo.AddComponent<Button>();
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(() => CancelCurrentLayer(false));
            _drawerBackText = MakeText("BackLbl", backGo.transform, "←  返回指令", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
            AddShadow(_drawerBackText.gameObject);
            StretchFull(_drawerBackText.rectTransform, 0, 0, 0, 0);

            // Centered Vertical Fading Gold Divider
            var midRule = new GameObject("DrawerMidRule").AddComponent<Image>();
            midRule.transform.SetParent(_drawerShell.transform, false);
            midRule.sprite = JRPGUiArt.BattleHairlineVertical;
            midRule.raycastTarget = false;
            SetRect(midRule.rectTransform, 0, 0, 0, 1, 266, 0, 2f, 0, 8, -6);

            // Right Detail Column — TOP-ALIGNED TO EXACT SAME Y AS LEFT COLUMN!
            _detailCol = new GameObject("DrawerDetailCol");
            _detailCol.transform.SetParent(_drawerShell.transform, false);
            SetRect(_detailCol.AddComponent<RectTransform>(), 0, 0, 0, 1, 282, 0, 278, 0, 0, 0);

            var detHdr = BuildEditorialColumnHeader(_detailCol.transform, 278, out _detailTitleText, out _detailScopeText, "技能详情", "单体敌方", JRPGUiArt.FontTitle);
            SetRect(detHdr, 0, 1, 1, 1, 0, 0, 0, 52, 0, 0);

            _detailEffectKeyText = MakeText("EffK", _detailCol.transform, "技能效果", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
            AddShadow(_detailEffectKeyText.gameObject);
            SetRect(_detailEffectKeyText.rectTransform, 0, 1, 0, 1, 0, 0, 96, 30, 0, -68);

            _detailEffectValText = MakeText("EffV", _detailCol.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, ExpJade, false, bestFit: true, minBestFit: 14);
            AddShadow(_detailEffectValText.gameObject);
            SetRect(_detailEffectValText.rectTransform, 0, 1, 1, 1, 98, 0, 0, 30, 0, -68);

            _detailCostKeyText = MakeText("CostK", _detailCol.transform, "魔力消耗", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
            AddShadow(_detailCostKeyText.gameObject);
            SetRect(_detailCostKeyText.rectTransform, 0, 1, 0, 1, 0, 0, 96, 30, 0, -104);

            _detailCostValText = MakeText("CostV", _detailCol.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, MpCerulean, false, bestFit: true, minBestFit: 14);
            AddShadow(_detailCostValText.gameObject);
            SetRect(_detailCostValText.rectTransform, 0, 1, 1, 1, 98, 0, 0, 30, 0, -104);

            var descRule = new GameObject("DescRule").AddComponent<Image>();
            descRule.transform.SetParent(_detailCol.transform, false);
            descRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            descRule.color = new Color(1f, 1f, 1f, 0.36f);
            descRule.raycastTarget = false;
            SetRect(descRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, -144);

            _detailDescText = MakeText("DescTxt", _detailCol.transform, "", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, new Color(0.93f, 0.91f, 0.86f, 0.92f), false);
            _detailDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _detailDescText.lineSpacing = 1.46f;
            AddShadow(_detailDescText.gameObject);
            SetRect(_detailDescText.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0, 12, -158);

            _drawerShell.SetActive(false);
        }

        private RectTransform BuildEditorialColumnHeader(Transform parent, float width, out Text titleTxt, out Text subTxt, string initTitle, string initSub, int titleSize)
        {
            var go = new GameObject("ColumnHeader");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();

            titleTxt = MakeText("Title", go.transform, initTitle, titleSize, TextAnchor.LowerLeft, IvoryMain, true, bestFit: true, minBestFit: 20);
            AddShadow(titleTxt.gameObject);
            SetRect(titleTxt.rectTransform, 0, 0, 1, 1, 0, -104, 0, 0, 10, 0);

            subTxt = MakeText("Subtitle", go.transform, initSub, JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldSub, false);
            AddShadow(subTxt.gameObject);
            SetRect(subTxt.rectTransform, 1, 0, 1, 1, -108, 0, 108, 0, 13, 0);

            var rule = new GameObject("HeaderRule").AddComponent<Image>();
            rule.transform.SetParent(go.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.2f, 2, 0);

            var pin = new GameObject("AnchorDiamond").AddComponent<Image>();
            pin.transform.SetParent(go.transform, false);
            pin.sprite = JRPGUiArt.BattleHairlineDiamond;
            pin.raycastTarget = false;
            SetRect(pin.rectTransform, 0, 0, 0, 0, -2, 0, 7, 7, 0, 0);

            return rt;
        }

        private CommandRowEntry CreateMainCommandRow(int idx, string name, Transform parent, string label, bool addDisabledTag = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);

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

            // Option #4 Approved Crisp 4-Point Gold Star Cursor cleanly in left gutter (x = -30px!)
            var star = new GameObject("CursorStar").AddComponent<Image>();
            star.transform.SetParent(go.transform, false);
            star.sprite = JRPGUiArt.BattleCursorStar4;
            star.raycastTarget = false;
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, -30, 0, 22, 22, 0, 0);
            star.gameObject.SetActive(false);

            // Text starts strictly at x = 0 (aligned to LeftAxisX!)
            var t = MakeText("Label", go.transform, label, JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddShadow(t.gameObject);
            StretchFull(t.rectTransform, 0, 92, 0, 2);

            Text disTxt = null;
            if (addDisabledTag)
            {
                disTxt = MakeText("DisabledTag", go.transform, "不可逃跑", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, CoralDisabled, false);
                AddShadow(disTxt.gameObject);
                SetRect(disTxt.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 90, 28, 0, 0);
                disTxt.gameObject.SetActive(false);
            }

            var ul = new GameObject("Underline").AddComponent<Image>();
            ul.transform.SetParent(go.transform, false);
            ul.sprite = JRPGUiArt.BattleHairlineFadeRight;
            ul.raycastTarget = false;
            SetRect(ul.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2f, 3, 0);
            ul.gameObject.SetActive(false);

            return new CommandRowEntry
            {
                Index = idx,
                Button = btn,
                Underline = ul,
                CursorStar = star.gameObject,
                Label = t,
                DisabledTag = disTxt,
                Enabled = true,
            };
        }

        private GameObject CreateBorderlessScrollHost(string name, Transform parent, out ScrollRect scrollRect, out Transform contentContainer)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            var vpRt = host.AddComponent<RectTransform>();
            // Left offset = -30 so Option #4 4-point star at x=+2 sits cleanly in left gutter without being clipped by RectMask2D!
            SetRect(vpRt, 0, 0, 1, 1, -30, 0, 0, 0, 46, -58);
            host.AddComponent<RectMask2D>();
            var vpImg = host.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.004f);

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(host.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var vl = contentGo.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 2;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect = host.AddComponent<ScrollRect>();
            scrollRect.viewport = vpRt;
            scrollRect.content = contentRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.135f;
            scrollRect.scrollSensitivity = 36f;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.elasticity = 0.08f;

            host.SetActive(false);
            contentContainer = contentGo.transform;
            return host;
        }

        private void BuildCinematicOverlays(Transform canvasTransform)
        {
            _ultimateCutIn = new GameObject("UltimateCutInBanner");
            _ultimateCutIn.transform.SetParent(_root.transform, false);
            _ultimateCutInCg = _ultimateCutIn.AddComponent<CanvasGroup>();
            _ultimateCutInCg.blocksRaycasts = false;
            var uBg = _ultimateCutIn.AddComponent<Image>();
            uBg.color = new Color(0.02f, 0.035f, 0.06f, 0.86f);
            uBg.raycastTarget = false;
            SetRect(uBg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 124, 0, -104);

            _ultimateAccentLineTop = new GameObject("UltTrimTop").AddComponent<Image>();
            _ultimateAccentLineTop.transform.SetParent(_ultimateCutIn.transform, false);
            _ultimateAccentLineTop.sprite = JRPGUiArt.BattleHairlineCenter;
            _ultimateAccentLineTop.raycastTarget = false;
            SetRect(_ultimateAccentLineTop.rectTransform, 0, 1, 1, 1, 0, 0, 0, 2.5f, 0, 0);

            _ultimateAccentLineBot = new GameObject("UltTrimBot").AddComponent<Image>();
            _ultimateAccentLineBot.transform.SetParent(_ultimateCutIn.transform, false);
            _ultimateAccentLineBot.sprite = JRPGUiArt.BattleHairlineCenter;
            _ultimateAccentLineBot.raycastTarget = false;
            SetRect(_ultimateAccentLineBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.5f, 0, 0);

            // Harmonious ~1 : 1.54 editorial scale (26px gold eyebrow + 40px bold ivory title!)
            _ultimateSubText = MakeText("UltSub", _ultimateCutIn.transform, "", 26, TextAnchor.MiddleCenter, GoldFocus, false);
            AddShadow(_ultimateSubText.gameObject);
            SetRect(_ultimateSubText.rectTransform, 0, 1, 1, 1, 20, -20, 0, 36, 0, -14);

            _ultimateTitleText = MakeText("UltTitle", _ultimateCutIn.transform, "", JRPGUiArt.FontDisplay, TextAnchor.MiddleCenter, IvoryMain, true);
            AddOutline(_ultimateTitleText.gameObject);
            SetRect(_ultimateTitleText.rectTransform, 0, 0, 1, 1, 20, -20, 0, 0, 10, -48);
            _ultimateCutIn.SetActive(false);

            var flashGo = new GameObject("ImpactFlashOverlay");
            flashGo.transform.SetParent(canvasTransform, false);
            flashGo.transform.SetAsFirstSibling();
            _impactFlashOverlay = flashGo.AddComponent<Image>();
            var addFlashSh = Shader.Find("RainbowEngine/UIAdditiveFlash") ?? Resources.Load<Shader>("Shaders/UIAdditiveFlash");
            if (addFlashSh != null)
            {
                _impactFlashOverlay.material = new Material(addFlashSh) { name = "BattleHud_AdditiveFlashMat" };
            }
            _impactFlashOverlay.color = Color.clear;
            _impactFlashOverlay.raycastTarget = false;
            StretchFull(_impactFlashOverlay.rectTransform, 0, 0, 0, 0);
            flashGo.SetActive(false);

            var curtainGo = new GameObject("EncounterCurtainOverlay");
            curtainGo.transform.SetParent(canvasTransform, false);
            _encounterCurtainOverlay = curtainGo.AddComponent<Image>();
            _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, 0f);
            _encounterCurtainOverlay.raycastTarget = false;
            StretchFull(_encounterCurtainOverlay.rectTransform, 0, 0, 0, 0);
            curtainGo.SetActive(false);
        }

        private void BuildOutcomeLetterbox()
        {
            _outcomeBackdrop = new GameObject("OutcomeBackdrop");
            _outcomeBackdrop.transform.SetParent(_root.transform, false);
            var bdImg = _outcomeBackdrop.AddComponent<Image>();
            bdImg.sprite = JRPGUiArt.BattleVeilVictoryBand;
            StretchFull(bdImg.rectTransform, 0, 0, 0, 0);

            // Clicking anywhere on outcome backdrop fast-forwards or continues cleanly on mouse/touch
            var bdBtn = _outcomeBackdrop.AddComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(() =>
            {
                if (IsVictoryAnimating) FastForwardVictoryAnimation();
                else OnContinueAfterOutcome?.Invoke();
            });

            // 1. Simple Letterbox Outcome (Escaped / Defeat / Story end)
            _outcomeSimpleRoot = new GameObject("OutcomeSimpleRoot");
            _outcomeSimpleRoot.transform.SetParent(_outcomeBackdrop.transform, false);
            SetRect(_outcomeSimpleRoot.AddComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 760, 290, 0, 0);

            _outcomeSimpleTitle = MakeText("SimpleTitle", _outcomeSimpleRoot.transform, "战斗结束", JRPGUiArt.FontDisplay, TextAnchor.MiddleCenter, IvoryMain, true);
            AddShadow(_outcomeSimpleTitle.gameObject);
            SetRect(_outcomeSimpleTitle.rectTransform, 0, 1, 1, 1, 0, 0, 0, 56, 0, -14);

            var sOrn = new GameObject("SimpleOrnament").AddComponent<Image>();
            sOrn.transform.SetParent(_outcomeSimpleRoot.transform, false);
            sOrn.sprite = JRPGUiArt.BattleVictoryOrnament;
            sOrn.raycastTarget = false;
            SetRect(sOrn.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 520, 22, 0, -78);

            _outcomeSimpleBody = MakeText("SimpleBody", _outcomeSimpleRoot.transform, "", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, IvoryIdle, false, bestFit: true, minBestFit: 15);
            _outcomeSimpleBody.lineSpacing = 1.4f;
            SetRect(_outcomeSimpleBody.rectTransform, 0, 0, 1, 1, 24, -24, 0, 0, 74, -108);

            _outcomeSimpleCta = MakeText("SimpleCta", _outcomeSimpleRoot.transform, "✦  继续冒险  ✦", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, GoldFocus, true);
            AddShadow(_outcomeSimpleCta.gameObject);
            SetRect(_outcomeSimpleCta.rectTransform, 0, 0, 1, 0, 0, 0, 0, 34, 18, 0);
            _outcomeSimpleRoot.SetActive(false);

            // 2. Cinema Letterbox Victory Celebration (Zero box!)
            _victoryRichRoot = new GameObject("VictoryRichRoot");
            _victoryRichRoot.transform.SetParent(_outcomeBackdrop.transform, false);
            SetRect(_victoryRichRoot.AddComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 1180, 540, 0, 0);

            _victoryTitleText = MakeText("VictoryTitle", _victoryRichRoot.transform, "战  斗  胜  利", JRPGUiArt.FontDisplay, TextAnchor.MiddleCenter, IvoryMain, true);
            AddShadow(_victoryTitleText.gameObject);
            SetRect(_victoryTitleText.rectTransform, 0, 1, 1, 1, 0, 0, 0, 58, 0, -10);

            var vOrn = new GameObject("VictoryOrnament").AddComponent<Image>();
            vOrn.transform.SetParent(_victoryRichRoot.transform, false);
            vOrn.sprite = JRPGUiArt.BattleVictoryOrnament;
            vOrn.raycastTarget = false;
            SetRect(vOrn.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 680, 24, 0, -74);

            // Rewards Summary Line (获得经验 +120  ◇  获得银币 +800  ◇  战利品 ...)
            var rewRow = new GameObject("RewardsLine");
            rewRow.transform.SetParent(_victoryRichRoot.transform, false);
            SetRect(rewRow.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 38, 0, -108);
            var rHl = rewRow.AddComponent<HorizontalLayoutGroup>();
            rHl.spacing = 24;
            rHl.childAlignment = TextAnchor.MiddleCenter;
            rHl.childControlWidth = false;
            rHl.childControlHeight = false;
            rHl.childForceExpandWidth = false;
            rHl.childForceExpandHeight = false;

            BuildRewardItem(rewRow.transform, "获得经验", "+0", ExpJade, 174, out _victoryExpValText);
            BuildRewardSep(rewRow.transform);
            BuildRewardItem(rewRow.transform, "获得银币", "+0", GoldFocus, 174, out _victoryGoldValText);
            _victoryLootSep = BuildRewardSep(rewRow.transform);
            _victoryLootGroup = BuildRewardItem(rewRow.transform, "战利品", "", GoldFocus, 260, out _victoryLootValText);

            // Top & Bottom Gold Hairlines Framing the 4 Vertical Architectural Hero Columns
            var topRule = new GameObject("GridTopRule").AddComponent<Image>();
            topRule.transform.SetParent(_victoryRichRoot.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineCenter;
            topRule.color = new Color(1f, 1f, 1f, 0.52f);
            topRule.raycastTarget = false;
            SetRect(topRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, -168);

            var heroesRow = new GameObject("VictoryHeroesColumns");
            heroesRow.transform.SetParent(_victoryRichRoot.transform, false);
            SetRect(heroesRow.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 256, 0, -178);
            var hHl = heroesRow.AddComponent<HorizontalLayoutGroup>();
            hHl.spacing = 0;
            hHl.childAlignment = TextAnchor.UpperCenter;
            hHl.childControlWidth = true;
            hHl.childControlHeight = true;
            hHl.childForceExpandWidth = false;
            hHl.childForceExpandHeight = true;
            _victoryHeroesContainer = heroesRow.transform;

            var botRule = new GameObject("GridBotRule").AddComponent<Image>();
            botRule.transform.SetParent(_victoryRichRoot.transform, false);
            botRule.sprite = JRPGUiArt.BattleHairlineCenter;
            botRule.color = new Color(1f, 1f, 1f, 0.52f);
            botRule.raycastTarget = false;
            SetRect(botRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, -442);

            var ctaMain = MakeText("VictoryCtaMain", _victoryRichRoot.transform, "✦   继续冒险   ✦", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, GoldFocus, true);
            AddShadow(ctaMain.gameObject);
            SetRect(ctaMain.rectTransform, 0, 0, 1, 0, 0, 0, 0, 30, 42, 0);

            _victoryCtaSubText = MakeText("VictoryCtaSub", _victoryRichRoot.transform, "按空格或回车继续", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, new Color(0.96f, 0.93f, 0.86f, 0.94f), false);
            AddShadow(_victoryCtaSubText.gameObject);
            SetRect(_victoryCtaSubText.rectTransform, 0, 0, 1, 0, 0, 0, 0, 22, 16, 0);

            _victoryRichRoot.SetActive(false);
            _outcomeBackdrop.SetActive(false);
        }

        private GameObject BuildRewardItem(Transform parent, string label, string initVal, Color valColor, float width, out Text valText)
        {
            var go = new GameObject($"Rew_{label}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 34);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false;
            hl.childControlHeight = false;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;

            var k = MakeText("K", go.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, IvoryIdle, false);
            k.rectTransform.sizeDelta = new Vector2(78, 30);

            valText = MakeText("V", go.transform, initVal, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, valColor, true, bestFit: true, minBestFit: 14);
            AddShadow(valText.gameObject);
            valText.rectTransform.sizeDelta = new Vector2(width - 88, 32);
            return go;
        }

        private static GameObject BuildRewardSep(Transform parent)
        {
            var go = new GameObject("RewSep");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.BattleHairlineDiamond;
            img.color = new Color(0.92f, 0.80f, 0.56f, 0.72f);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(7, 7);
            return go;
        }

        private BuffSlotUi CreateEtchedBuffSlot(Transform parent, Sprite diamondSprite, string glyph)
        {
            var go = new GameObject($"Buff_{glyph}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(48, 28);

            var dia = new GameObject("Dia").AddComponent<Image>();
            dia.transform.SetParent(go.transform, false);
            dia.sprite = diamondSprite;
            dia.raycastTarget = false;
            SetRect(dia.rectTransform, 0, 0.5f, 0, 0.5f, 0, 0, 26, 26, 0, 0);

            var gTxt = MakeText("Ch", dia.transform, glyph, JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, IvoryMain, false);
            AddShadow(gTxt.gameObject);
            StretchFull(gTxt.rectTransform, 0, 0, 0, 1);

            var tTxt = MakeText("Turns", go.transform, "3", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleLeft, GoldFocus, false);
            AddOutline(tTxt.gameObject);
            SetRect(tTxt.rectTransform, 0, 0.5f, 1, 0.5f, 28, 0, 0, 22, -11, 0);

            go.SetActive(false);
            return new BuffSlotUi { Root = go, TurnsText = tTxt };
        }

        private static void UpdateBuffSlot(BuffSlotUi slot, int turns)
        {
            if (slot == null || slot.Root == null) return;
            bool active = turns > 0;
            slot.Root.SetActive(active);
            if (active && slot.TurnsText != null) slot.TurnsText.text = turns.ToString();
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

        private static bool IsAsciiOnly(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] >= 128) return false;
            }
            return true;
        }

        private Text MakeText(string name, Transform parent, string txt, int fontSize, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 12, Font fontOverride = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = fontOverride != null ? fontOverride : (_font != null ? _font : JRPGUiArt.EditorialFont);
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
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.015f, 0.03f, 0.84f);
            o.effectDistance = new Vector2(0.95f, -0.95f);

            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0.005f, 0.01f, 0.02f, 0.95f);
            s.effectDistance = new Vector2(0f, -1.8f);
        }

        private static void AddOutline(GameObject go)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.015f, 0.03f, 0.96f);
            o.effectDistance = new Vector2(1.4f, -1.4f);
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
