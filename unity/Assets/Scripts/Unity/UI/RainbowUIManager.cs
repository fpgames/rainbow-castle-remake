using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.Scripting;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Issue #63 Borderless Editorial HD-2D Global UI Manager (1920x1080 CanvasScaler):
    /// - Zero closed blue boxes: feathered atmospheric dark-ink veils + 1px tapering champagne-gold hairlines
    /// - Top-Left laser-aligned Location / Gold / Live Quest Guidance axis (x = 76px, matching Battle HUD)
    /// - Top-Right quiet typographic shortcuts + double-hairline champagne-gold Octagonal Minimap (dev tools in F1 drawer)
    /// - Bottom-Right borderless floating-bust Party Ribbon matching Battle HUD 1:1
    /// - Full-width Cinema Dialogue Band with GPU-feathered 512x512 rising cel bust & Option #4 4-point star choices
    /// - Cinema Letterbox Stage Ending & whisper-fine champagne-gold Touch Virtual Joystick
    /// </summary>
    public sealed class RainbowUIManager : MonoBehaviour
    {
        public Font UiFont { get; private set; }
        public VirtualJoystick Joystick { get; private set; }
        public bool TouchSprintActive { get; private set; }
        public RainbowTitleOverlay TitleOverlay { get; private set; }
        public RainbowShopOverlay ShopOverlay { get; private set; }
        public RainbowBlackNarrationOverlay BlackNarrationOverlay { get; private set; }
        public RainbowPauseMenuOverlay PauseMenuOverlay { get; private set; }
        public RainbowGameOverOverlay GameOverOverlay { get; private set; }
        public RainbowChapter1EndingOverlay Chapter1EndingOverlay { get; private set; }

        public bool IsPauseMenuOpen => PauseMenuOverlay != null && PauseMenuOverlay.IsOpen;
        public bool IsDialogueVisible => (_dialogueRoot != null && _dialogueRoot.activeSelf) || (BlackNarrationOverlay != null && BlackNarrationOverlay.IsVisible);
        public bool IsTitleVisible => TitleOverlay != null && TitleOverlay.IsVisible;
        public bool IsShopOpen => ShopOverlay != null && ShopOverlay.IsOpen;
        public bool IsFilmBarsActive => _filmBarsActive;
        public bool IsEndingVisible => _endingRoot != null && _endingRoot.activeSelf;
        public bool IsGameOverVisible => GameOverOverlay != null && GameOverOverlay.IsVisible;
        public bool IsChapter1EndingVisible => Chapter1EndingOverlay != null && Chapter1EndingOverlay.IsVisible;
        public bool IsAnyBlockingModalOpen => IsTitleVisible || IsShopOpen || IsDialogueVisible || IsPauseMenuOpen || IsEndingVisible || IsGameOverVisible || IsChapter1EndingVisible;
        public string CurrentDialogueSpeaker => _dlgNameText != null ? _dlgNameText.text : "";
        public string CurrentDialogueText => _fullDialogueText ?? "";
        public bool IsDialogueTypewriterDone => _typewriterDone;

        public event Action OnAdvanceDialogueClicked;
        public event Action<int> OnChoiceSelected;
        public event Action OnQuickBattleClicked;
        public event Action<int, int, int> OnQuickJumpSceneClicked;
        public event Action OnTouchInteractClicked;
        public event Action OnToggleOverviewClicked;

        private const float LeftAxisX = 96f;
        private const float RightMarginX = 96f;
        private const float TopMarginY = 36f;
        private const float BottomMarginY = 36f;

        private static readonly Color IvoryBright = new Color(0.99f, 0.98f, 0.94f, 1.00f);
        private static readonly Color IvoryIdle   = new Color(0.93f, 0.90f, 0.85f, 0.78f);
        private static readonly Color IvoryMuted  = new Color(0.84f, 0.81f, 0.75f, 0.62f);
        private static readonly Color GoldFocus   = new Color(0.96f, 0.86f, 0.60f, 1.00f);
        private static readonly Color GoldSub     = new Color(0.91f, 0.82f, 0.63f, 0.78f);
        private static readonly Color HpAmber     = new Color(0.95f, 0.83f, 0.44f, 1.00f);
        private static readonly Color HpLowRed    = new Color(0.94f, 0.36f, 0.34f, 1.00f);
        private static readonly Color MpCerulean  = new Color(0.40f, 0.77f, 0.98f, 1.00f);
        private static readonly Color ColGold     = new Color(0.96f, 0.86f, 0.60f, 1.00f);
        private static readonly Color ColGoldSoft = new Color(0.88f, 0.76f, 0.48f, 0.62f);
        private static readonly Color ColPanelBg  = new Color(0.04f, 0.055f, 0.095f, 0.92f);

        private sealed class DialogueChoiceRow
        {
            public GameObject Root;
            public Image Backing;
            public Image StarCursor;
            public Image ActiveRule;
            public Text Label;
            public int Index;
        }

        private Canvas _canvas;
        private GameObject _fieldVeilsRoot;
        private GameObject _partyBottomVeil;
        private GameObject _locationRibbonRoot;
        private GameObject _quickToolbarRoot;
        private GameObject _devDrawerRoot;
        private Text _locationText;
        private Text _goldText;
        private Text _questObjectiveText;
        private Text _sprintBadge;
        private RectTransform _partyDockRect;
        private RectTransform _partyStripRoot;
        private RectTransform _minimapBox;
        private RawImage _minimapImg;
        private RectTransform _minimapOverlay;
        private RectTransform _playerDot;
        private GameObject _touchOverlay;
        private Text _touchSprintLabel;
        private GameObject _sceneJumpPopup;
        private Text _hdToggleBarLabel;
        private Text _audioToggleBarLabel;
        private Text _audioQuickLinkLabel;

        // Cinematic Letterbox Film Bars (film 1 / film 0)
        private RectTransform _filmTopBar;
        private RectTransform _filmBottomBar;
        private bool _filmBarsActive;
        private float _filmBarProgress;
        private bool _minimapUserVisible = true;
        private bool _touchUserVisible;
        private const float FilmBarTargetHeight = 84f;

        // Formal Stage Ending / Game Over Overlay (Cinema Letterbox)
        private GameObject _endingRoot;
        private Text _endingTitleText;
        private Text _endingSubText;
        private Action _onEndingReturnCallback;

        // Borderless Cinema Dialogue Band
        private GameObject _dialogueRoot;
        private CanvasGroup _dialogueCanvasGroup;
        private GameObject _dlgPortraitFrame;
        private RawImage _dlgPortrait;
        private RawImage _dlgBustPortrait;
        private RectTransform _dlgContentColumn;
        private RectTransform _dlgHeaderRt;
        private Text _dlgNameText;
        private Image _dlgHeaderRule;
        private Image _dlgHeaderPin;
        private Text _dlgBodyText;
        private RectTransform _dlgBodyRt;
        private Text _dlgContinueHint;
        private RectTransform _dlgChoicesRoot;
        private readonly List<DialogueChoiceRow> _dialogueChoices = new List<DialogueChoiceRow>();
        private int _dialogueChoiceCursor;
        private float _choiceNavCooldown;
        private int _activeDialogueSpriteId;
        private string _fullDialogueText = "";
        private float _typewriterElapsed;
        private bool _typewriterDone = true;
        private const float CharsPerSecond = 44f;

        // Data references
        private ContentDatabase _db;
        private GameState _state;
        private SceneDef _scene;
        private MapDef _map;
        private Texture2D _minimapTex;
        private string _saveDir;
        private string _lastQuestObjective = "";
        private readonly List<GameObject> _minimapMarkers = new List<GameObject>();
        private readonly List<GameObject> _partyCardPool = new List<GameObject>();
        private readonly Dictionary<int, Texture2D> _spriteTexCache = new Dictionary<int, Texture2D>();

        /// <summary>
        /// Cleans internal dev prefixes (e.g. "SC1003 · 彩虹城堡·主城与王宫（核心枢纽）") into refined player-facing titles.
        /// </summary>
        public static string SanitizeDisplayLocation(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return "彩虹城堡";
            string s = rawName.Trim();
            s = Regex.Replace(s, @"^SC\d+\s*[·•:\-：]?\s*", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"[（(][^）)]*(核心枢纽|通道|1层|2层|3层|入口|测试|副本|boss|首领|剧情)[^）)]*[）)]", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s*·\s*", " · ");
            s = s.Trim();
            return string.IsNullOrEmpty(s) ? "彩虹城堡" : s;
        }

        public void Initialize(ContentDatabase db, GameState state, string saveRootDir = null)
        {
            _db = db;
            _state = state;
            _saveDir = string.IsNullOrWhiteSpace(saveRootDir)
                ? System.IO.Path.Combine(Application.persistentDataPath, "RainbowCastleSaves")
                : saveRootDir;
            _touchUserVisible = Application.isMobilePlatform;
            UiFont = LoadCjkFont();
            EnsureEventSystem();
            BuildCanvasHierarchy();
            PauseMenuOverlay?.BindContext(_db, _state, _scene);
            RefreshHeader();
            RefreshPartyHud();
            SyncFieldChromeVisibility();
        }

        public void SetState(GameState newState)
        {
            _state = newState;
            _lastQuestObjective = "";
            PauseMenuOverlay?.BindContext(_db, _state, _scene);
            RefreshPartyHud();
            RefreshHeader();
        }

        private static Font LoadCjkFont()
        {
            var editorial = JRPGUiArt.EditorialFont;
            return editorial != null ? editorial : JRPGUiArt.GameFont;
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("RainbowHUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // 0. Atmospheric Corner & Bottom Ink Veils for Exploration HUD (full-canvas, zero closed boxes!)
            BuildFieldAtmosphericVeils(canvasGo.transform);

            // 1. Cinema Film Bars (film 1 / film 0)
            BuildFilmLetterboxBars(canvasGo.transform);

            // 2. SafeArea-Fitted HUD Root
            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            BuildTopLeftLocationRibbon(safeGo.transform);
            BuildTopRightMinimapAndToolbar(safeGo.transform);
            BuildBottomRightPartyHud(safeGo.transform);
            BuildDialoguePanel(canvasGo.transform, safeGo.transform);
            BuildTouchControls(safeGo.transform);

            // 3. Formal M4 Overlays (4-tab Pause Menu, Shop, Black Narration, Dark KV Title Screen)
            PauseMenuOverlay = gameObject.AddComponent<RainbowPauseMenuOverlay>();
            PauseMenuOverlay.Initialize(canvasGo.transform, UiFont, _saveDir);
            PauseMenuOverlay.OnVisibilityChanged += _ => SyncFieldChromeVisibility();
            PauseMenuOverlay.OnStateChanged += () =>
            {
                RefreshPartyHud();
                RefreshHeader();
                RefreshAudioMuteLabels();
            };

            ShopOverlay = gameObject.AddComponent<RainbowShopOverlay>();
            ShopOverlay.Initialize(canvasGo.transform, UiFont);
            ShopOverlay.OnVisibilityChanged += _ => SyncFieldChromeVisibility();

            BlackNarrationOverlay = gameObject.AddComponent<RainbowBlackNarrationOverlay>();
            BlackNarrationOverlay.Initialize(canvasGo.transform, UiFont);

            TitleOverlay = gameObject.AddComponent<RainbowTitleOverlay>();
            TitleOverlay.Initialize(canvasGo.transform, UiFont, _saveDir);
            TitleOverlay.OnVisibilityChanged += _ => SyncFieldChromeVisibility();
            TitleOverlay.Hide();

            GameOverOverlay = gameObject.AddComponent<RainbowGameOverOverlay>();
            GameOverOverlay.Initialize(canvasGo.transform, UiFont, _saveDir);
            GameOverOverlay.OnVisibilityChanged += _ => SyncFieldChromeVisibility();

            Chapter1EndingOverlay = gameObject.AddComponent<RainbowChapter1EndingOverlay>();
            Chapter1EndingOverlay.Initialize(canvasGo.transform, UiFont);
            Chapter1EndingOverlay.OnVisibilityChanged += _ => SyncFieldChromeVisibility();

            BuildStageEndingOverlay(canvasGo.transform);
        }

        private void BuildFieldAtmosphericVeils(Transform canvasRoot)
        {
            _fieldVeilsRoot = new GameObject("FieldAtmosphericVeils");
            _fieldVeilsRoot.transform.SetParent(canvasRoot, false);
            StretchFull(_fieldVeilsRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);

            var vTL = new GameObject("FieldVeilTL").AddComponent<Image>();
            vTL.transform.SetParent(_fieldVeilsRoot.transform, false);
            vTL.sprite = JRPGUiArt.FieldCornerVeilTL;
            vTL.raycastTarget = false;
            SetRect(vTL.rectTransform, 0, 1, 0, 1, 0, 0, 1060, 276, 0, 0);

            var vTR = new GameObject("FieldVeilTR").AddComponent<Image>();
            vTR.transform.SetParent(_fieldVeilsRoot.transform, false);
            vTR.sprite = JRPGUiArt.FieldCornerVeilTR;
            vTR.raycastTarget = false;
            SetRect(vTR.rectTransform, 1, 1, 1, 1, 0, 0, 1060, 286, 0, 0);

            var vBot = new GameObject("FieldVeilBottom").AddComponent<Image>();
            vBot.transform.SetParent(_fieldVeilsRoot.transform, false);
            vBot.sprite = JRPGUiArt.BattleVeilBottomStrip;
            vBot.raycastTarget = false;
            SetRect(vBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 290, 0, 0);
            _partyBottomVeil = vBot.gameObject;
        }

        private void BuildFilmLetterboxBars(Transform root)
        {
            var top = CreateFlatRect("FilmLetterboxTop", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0), new Color(0.012f, 0.015f, 0.024f, 1f));
            var topTrim = new GameObject("TopGoldTrim").AddComponent<Image>();
            topTrim.transform.SetParent(top, false);
            topTrim.sprite = JRPGUiArt.BattleHairlineCenter;
            topTrim.color = new Color(1f, 1f, 1f, 0.52f);
            topTrim.raycastTarget = false;
            SetRect(topTrim.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.5f, 0, 0);
            _filmTopBar = top;
            _filmTopBar.gameObject.SetActive(false);

            var bot = CreateFlatRect("FilmLetterboxBottom", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 0), new Color(0.012f, 0.015f, 0.024f, 1f));
            var botTrim = new GameObject("BotGoldTrim").AddComponent<Image>();
            botTrim.transform.SetParent(bot, false);
            botTrim.sprite = JRPGUiArt.BattleHairlineCenter;
            botTrim.color = new Color(1f, 1f, 1f, 0.52f);
            botTrim.raycastTarget = false;
            SetRect(botTrim.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, 0);
            _filmBottomBar = bot;
            _filmBottomBar.gameObject.SetActive(false);
        }

        private void BuildStageEndingOverlay(Transform root)
        {
            var bgGo = new GameObject("StageEndingOverlay");
            bgGo.transform.SetParent(root, false);
            var dimImg = bgGo.AddComponent<Image>();
            dimImg.color = new Color(0.008f, 0.012f, 0.024f, 0.78f);
            StretchFull(dimImg.rectTransform, 0, 0, 0, 0);
            var bgBtn = bgGo.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(TriggerEndingReturn);
            _endingRoot = bgGo;

            var bandImg = new GameObject("EndingBandVeil").AddComponent<Image>();
            bandImg.transform.SetParent(bgGo.transform, false);
            bandImg.sprite = JRPGUiArt.BattleVeilVictoryBand;
            bandImg.raycastTarget = false;
            StretchFull(bandImg.rectTransform, 0, 0, 0, 0);

            var centerGo = new GameObject("EndingCenter");
            centerGo.transform.SetParent(bgGo.transform, false);
            SetRect(centerGo.AddComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 1020, 400, 0, 0);

            _endingTitleText = MakeText("EndingTitle", centerGo.transform, "游  戏  通  关", JRPGUiArt.FontDisplay, TextAnchor.MiddleCenter, IvoryBright, true);
            AddShadow(_endingTitleText.gameObject);
            SetRect(_endingTitleText.rectTransform, 0, 1, 1, 1, 0, 0, 0, 64, 0, -24);

            var orn = new GameObject("EndingOrnament").AddComponent<Image>();
            orn.transform.SetParent(centerGo.transform, false);
            orn.sprite = JRPGUiArt.BattleVictoryOrnament;
            orn.raycastTarget = false;
            SetRect(orn.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 580, 22, 0, -104);

            _endingSubText = MakeText("EndingSub", centerGo.transform,
                "七彩宝石重归天空，彩虹城堡再度守护亚辛大陆。\n感谢游玩《彩虹城堡 · 七彩宝石篇》！",
                JRPGUiArt.FontBody, TextAnchor.MiddleCenter, IvoryBright, false, bestFit: true, minBestFit: 19);
            _endingSubText.lineSpacing = 1.62f;
            AddShadow(_endingSubText.gameObject);
            SetRect(_endingSubText.rectTransform, 0, 0, 1, 1, 40, -40, 0, 0, 112, -144);

            var ctaMain = MakeText("EndingCta", centerGo.transform, "✦   返回标题画面   ✦", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, GoldFocus, true);
            AddShadow(ctaMain.gameObject);
            SetRect(ctaMain.rectTransform, 0, 0, 1, 0, 0, 0, 0, 34, 52, 0);

            var ctaSub = MakeText("EndingCtaSub", centerGo.transform, "点击画面或按回车返回", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, new Color(0.95f, 0.93f, 0.87f, 0.92f), false);
            AddShadow(ctaSub.gameObject);
            SetRect(ctaSub.rectTransform, 0, 0, 1, 0, 0, 0, 0, 28, 16, 0);

            _endingRoot.SetActive(false);
        }

        private void BuildTopLeftLocationRibbon(Transform root)
        {
            // Spacious editorial safe axis at (LeftAxisX=96px, TopMarginY=36px) — ZERO blue box!
            var locGo = new GameObject("LocationRibbon");
            locGo.transform.SetParent(root, false);
            SetRect(locGo.AddComponent<RectTransform>(), 0, 1, 0, 1, LeftAxisX, 0, 524, 92, 0, -TopMarginY);
            _locationRibbonRoot = locGo;

            _locationText = MakeText("LocationText", locGo.transform, "彩虹城堡", JRPGUiArt.FontBody, TextAnchor.LowerLeft, IvoryBright, true, bestFit: true, minBestFit: 19);
            AddShadow(_locationText.gameObject);
            SetRect(_locationText.rectTransform, 0, 1, 1, 1, 0, -166, 0, 34, 0, 0);

            _goldText = MakeText("GoldText", locGo.transform, "银币 0", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldFocus, true);
            AddShadow(_goldText.gameObject);
            SetRect(_goldText.rectTransform, 1, 1, 1, 1, 0, 0, 160, 30, 0, -3);

            var rule = new GameObject("LocationRule").AddComponent<Image>();
            rule.transform.SetParent(locGo.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 1, 1, 1, 3, 0, 0, 1.6f, 0, -42);

            var pin = new GameObject("LocationPin").AddComponent<Image>();
            pin.transform.SetParent(locGo.transform, false);
            pin.sprite = JRPGUiArt.BattleHairlineDiamond;
            pin.raycastTarget = false;
            SetRect(pin.rectTransform, 0, 1, 0, 1, 0, 0, 6, 6, 0, -40f);

            var qDia = new GameObject("QuestDiamond").AddComponent<Image>();
            qDia.transform.SetParent(locGo.transform, false);
            qDia.sprite = JRPGUiArt.BattleHairlineDiamond;
            qDia.color = GoldFocus;
            qDia.raycastTarget = false;
            SetRect(qDia.rectTransform, 0, 1, 0, 1, 0, 0, 6.5f, 6.5f, 0, -61);

            _questObjectiveText = MakeText("QuestObjective", locGo.transform, "探寻七彩宝石线索", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.97f, 0.96f, 0.91f, 0.98f), false, bestFit: true, minBestFit: 16);
            AddShadow(_questObjectiveText.gameObject);
            SetRect(_questObjectiveText.rectTransform, 0, 1, 1, 1, 15, 0, 0, 30, 0, -49);
        }

        private void BuildTopRightMinimapAndToolbar(Transform root)
        {
            // 1. Quiet Borderless Typographic Shortcuts left of the Octagonal Minimap (ZERO 6-button red/blue dev bar!)
            var navGo = new GameObject("QuickToolbar");
            navGo.transform.SetParent(root, false);
            SetRect(navGo.AddComponent<RectTransform>(), 1, 1, 1, 1, -(RightMarginX + 172f), 0, 386, 74, 0, -(TopMarginY + 8f));
            _quickToolbarRoot = navGo;

            var linksRow = new GameObject("QuickLinksRow");
            linksRow.transform.SetParent(navGo.transform, false);
            SetRect(linksRow.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 30, 0, 0);
            var hlg = linksRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateQuickLinkItem(linksRow.transform, "BtnMenu", "Esc", "菜单", TogglePauseMenu, 98f, out _);
            CreateTinyDiamondSep(linksRow.transform);
            CreateQuickLinkItem(linksRow.transform, "BtnMap", "M", "地图", ToggleMinimap, 84f, out _);
            CreateTinyDiamondSep(linksRow.transform);
            CreateQuickLinkItem(linksRow.transform, "BtnAudioMute", "F9", "音效", ToggleAudioMute, 92f, out _audioQuickLinkLabel);

            var navRule = new GameObject("NavRule").AddComponent<Image>();
            navRule.transform.SetParent(navGo.transform, false);
            navRule.sprite = JRPGUiArt.BattleHairlineFadeLeft;
            navRule.color = new Color(1f, 1f, 1f, 0.78f);
            navRule.raycastTarget = false;
            SetRect(navRule.rectTransform, 1, 1, 1, 1, 0, 0, 344, 1.5f, 0, -38);

            _sprintBadge = MakeText("SprintBadge", navGo.transform, "Shift 疾跑 · 滚轮缩放视野", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.96f, 0.94f, 0.89f, 0.95f), false);
            AddShadow(_sprintBadge.gameObject);
            SetRect(_sprintBadge.rectTransform, 0, 1, 1, 1, 0, 0, 0, 28, 0, -45);

            // 2. Collapsible F1 Developer Quick Drawer (preserves Battle / Warp / Touch / HD QA controls cleanly!)
            BuildDevQuickDrawer(root);

            // 3. Double-Champagne-Gold-Hairline Octagonal Minimap (148x148 at RightMarginX/TopMarginY)
            var mmContainer = new GameObject("MinimapOctagonRoot");
            mmContainer.transform.SetParent(root, false);
            _minimapBox = mmContainer.AddComponent<RectTransform>();
            SetRect(_minimapBox, 1, 1, 1, 1, -RightMarginX, 0, 148, 148, 0, -(TopMarginY + 2f));

            var maskGo = new GameObject("MinimapOctagonMask");
            maskGo.transform.SetParent(mmContainer.transform, false);
            var maskRt = maskGo.AddComponent<RectTransform>();
            StretchFull(maskRt, 5, 5, 5, 5);
            var maskImg = maskGo.AddComponent<Image>();
            if (JRPGUiArt.OctagonMask != null) maskImg.sprite = JRPGUiArt.OctagonMask;
            maskImg.color = Color.white;
            var mask = maskGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            var imgGo = new GameObject("MinimapImage");
            imgGo.transform.SetParent(maskGo.transform, false);
            var imgRt = imgGo.AddComponent<RectTransform>();
            imgRt.anchorMin = new Vector2(0.5f, 0.5f);
            imgRt.anchorMax = new Vector2(0.5f, 0.5f);
            imgRt.pivot = new Vector2(0.5f, 0.5f);
            imgRt.sizeDelta = new Vector2(140, 140);
            _minimapImg = imgGo.AddComponent<RawImage>();
            _minimapImg.color = new Color(0.94f, 0.96f, 1.0f, 0.96f);

            var ovGo = new GameObject("MinimapMarkers");
            ovGo.transform.SetParent(imgGo.transform, false);
            _minimapOverlay = ovGo.AddComponent<RectTransform>();
            StretchFull(_minimapOverlay, 0, 0, 0, 0);

            var dotGo = new GameObject("PlayerDot");
            dotGo.transform.SetParent(_minimapOverlay, false);
            _playerDot = dotGo.AddComponent<RectTransform>();
            _playerDot.anchorMin = new Vector2(0, 1);
            _playerDot.anchorMax = new Vector2(0, 1);
            _playerDot.sizeDelta = new Vector2(8, 8);
            var dotImg = dotGo.AddComponent<Image>();
            dotImg.sprite = JRPGUiArt.BattleHairlineDiamond;
            dotImg.color = new Color(0.36f, 0.98f, 0.72f, 1f);

            var bezelGo = new GameObject("MinimapGoldBezel");
            bezelGo.transform.SetParent(mmContainer.transform, false);
            var bezelImg = bezelGo.AddComponent<Image>();
            bezelImg.sprite = JRPGUiArt.OctagonGoldBezel;
            bezelImg.raycastTarget = false;
            StretchFull(bezelImg.rectTransform, 0, 0, 0, 0);

            var northBg = new GameObject("CompassNorth");
            northBg.transform.SetParent(mmContainer.transform, false);
            var nImg = northBg.AddComponent<Image>();
            nImg.color = new Color(0.025f, 0.036f, 0.062f, 0.92f);
            nImg.raycastTarget = false;
            SetRect(nImg.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 30, 24, 0, 8);
            var nTxt = MakeText("N", northBg.transform, "北", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, true);
            StretchFull(nTxt.rectTransform, 0, 0, 0, 0);

            RefreshHdModeLabels();
            RefreshAudioMuteLabels();
        }

        private void BuildDevQuickDrawer(Transform root)
        {
            var devGo = new GameObject("DevQuickDrawer");
            devGo.transform.SetParent(root, false);
            var devBg = devGo.AddComponent<Image>();
            devBg.color = new Color(0.03f, 0.042f, 0.072f, 0.90f);
            SetRect(devBg.rectTransform, 1, 1, 1, 1, -(RightMarginX + 172f), 0, 268, 256, 0, -118);
            _devDrawerRoot = devGo;

            var topRule = new GameObject("Rule").AddComponent<Image>();
            topRule.transform.SetParent(devGo.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineFadeLeft;
            topRule.raycastTarget = false;
            SetRect(topRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, 0);

            var vl = devGo.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(14, 14, 12, 12);
            vl.spacing = 6;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = true;

            var hdr = MakeText("DevHdr", devGo.transform, "快捷调试（F1 收起）", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
            hdr.gameObject.AddComponent<LayoutElement>().preferredHeight = 26;

            CreateDevDrawerRow(devGo.transform, "BtnBattle", "◆ 快速遭遇战 [B]", () => OnQuickBattleClicked?.Invoke(), out _);
            CreateDevDrawerRow(devGo.transform, "BtnWarp", "◆ 场景跳转菜单", ToggleSceneJumpPopup, out _);
            CreateDevDrawerRow(devGo.transform, "BtnTouch", "◆ 切换触屏摇杆", ToggleTouchControls, out _);
            CreateDevDrawerRow(devGo.transform, "BtnHdMode", "✦ 画质：高清 [F8]", ToggleHdAssetMode, out _hdToggleBarLabel);
            CreateDevDrawerRow(devGo.transform, "BtnAudioDev", "♪ 音效：开 [F9]", ToggleAudioMute, out _audioToggleBarLabel);

            devGo.SetActive(false);

            // Scene Jump Popup (opens cleanly next to Dev Drawer when toggled)
            var pop = new GameObject("SceneJumpPopup");
            pop.transform.SetParent(root, false);
            var popImg = pop.AddComponent<Image>();
            popImg.color = new Color(0.03f, 0.042f, 0.072f, 0.94f);
            SetRect(popImg.rectTransform, 1, 1, 1, 1, -(RightMarginX + 436f), 0, 286, 260, 0, -114);
            _sceneJumpPopup = pop;

            var pRule = new GameObject("Rule").AddComponent<Image>();
            pRule.transform.SetParent(pop.transform, false);
            pRule.sprite = JRPGUiArt.BattleHairlineFadeLeft;
            pRule.raycastTarget = false;
            SetRect(pRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, 0);

            var pvl = pop.AddComponent<VerticalLayoutGroup>();
            pvl.padding = new RectOffset(14, 14, 12, 12);
            pvl.spacing = 6;
            pvl.childControlWidth = true;
            pvl.childControlHeight = true;

            var jumpTargets = new (string label, int sc, int x, int y)[]
            {
                ("彩虹城堡主城", 1003, 20, 24),
                ("东亚大陆地图", 1006, 22, 10),
                ("猎人切亚村", 1007, 15, 16),
                ("迷雾森林入口", 1008, 22, 22),
                ("暗黑魔神殿", 1074, 15, 22),
            };
            foreach (var t in jumpTargets)
            {
                var captured = t;
                CreateDevDrawerRow(pop.transform, $"Jump_{t.sc}", $"✦ {t.label}", () =>
                {
                    _sceneJumpPopup.SetActive(false);
                    _devDrawerRoot.SetActive(false);
                    OnQuickJumpSceneClicked?.Invoke(captured.sc, captured.x, captured.y);
                }, out _);
            }
            pop.SetActive(false);
        }

        private void BuildBottomRightPartyHud(Transform root)
        {
            // Borderless Architectural Party Ribbon matching Battle HUD 1:1 (right-aligned at RightMarginX)
            var dock = new GameObject("PartyStrip");
            dock.transform.SetParent(root, false);
            _partyDockRect = dock.AddComponent<RectTransform>();
            SetRect(_partyDockRect, 1, 0, 1, 0, -RightMarginX, 0, 298, 148, 30, 0);

            var rowGo = new GameObject("PartyRow");
            rowGo.transform.SetParent(dock.transform, false);
            _partyStripRoot = rowGo.AddComponent<RectTransform>();
            StretchFull(_partyStripRoot, 0, 0, 0, 2);
            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 0;
            hlg.childAlignment = TextAnchor.LowerRight;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
        }

        private void BuildDialoguePanel(Transform canvasRoot, Transform safeRoot)
        {
            // Full-width bottom cinema ink veil lives directly on canvasRoot so veil bleeds edge-to-edge cleanly
            _dialogueRoot = new GameObject("DialoguePanel");
            _dialogueRoot.transform.SetParent(canvasRoot, false);
            StretchFull(_dialogueRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _dialogueCanvasGroup = _dialogueRoot.AddComponent<CanvasGroup>();

            var veilGo = new GameObject("DialogueInkVeil");
            veilGo.transform.SetParent(_dialogueRoot.transform, false);
            var veilImg = veilGo.AddComponent<Image>();
            veilImg.sprite = JRPGUiArt.FieldDialogueVeil;
            SetRect(veilImg.rectTransform, 0, 0, 1, 0, 0, 0, 0, 356, 0, 0);

            // Clicking anywhere on the dialogue veil advances dialogue (when no branching choices block)
            var clickBtn = veilGo.AddComponent<Button>();
            clickBtn.transition = Selectable.Transition.None;
            clickBtn.onClick.AddListener(HandleDialogueBoxClick);

            var dlgSafe = new GameObject("DialogueSafeArea");
            dlgSafe.transform.SetParent(_dialogueRoot.transform, false);
            StretchFull(dlgSafe.AddComponent<RectTransform>(), 0, 0, 0, 0);
            dlgSafe.AddComponent<HD2DSafeAreaFitter>();

            // Rising 512x512 HD Cel Half-Body Portrait with GPU bottom alpha-feather (strict 1:1 square, harmonious 304x304 ratio!)
            var bustGo = new GameObject("PortraitBustHD");
            bustGo.transform.SetParent(dlgSafe.transform, false);
            var bustRt = bustGo.AddComponent<RectTransform>();
            SetRect(bustRt, 0, 0, 0, 0, 80, 0, 304, 304, 0, 0);
            _dlgBustPortrait = bustGo.AddComponent<RawImage>();
            _dlgBustPortrait.raycastTarget = false;
            if (JRPGUiArt.FeatheredBustMaterial != null) _dlgBustPortrait.material = JRPGUiArt.FeatheredBustMaterial;
            bustGo.SetActive(false);

            // Retro F8 fallback sprite (borderless, aligned to LeftAxisX!)
            var retroGo = new GameObject("PortraitFrame");
            retroGo.transform.SetParent(dlgSafe.transform, false);
            SetRect(retroGo.AddComponent<RectTransform>(), 0, 0, 0, 0, LeftAxisX, 0, 132, 196, BottomMarginY, 0);
            _dlgPortraitFrame = retroGo;
            var portGo = new GameObject("PortraitRaw");
            portGo.transform.SetParent(retroGo.transform, false);
            StretchFull(portGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _dlgPortrait = portGo.AddComponent<RawImage>();
            _dlgPortrait.raycastTarget = false;
            retroGo.SetActive(false);

            // Borderless Editorial Dialogue Column — single clean SpeakerRule below SpeakerName (zero ceiling line crush!)
            var contentGo = new GameObject("DialogueContentColumn");
            contentGo.transform.SetParent(dlgSafe.transform, false);
            _dlgContentColumn = contentGo.AddComponent<RectTransform>();
            SetRect(_dlgContentColumn, 0, 0, 1, 0, 408, -RightMarginX, 0, 204, BottomMarginY, 0);

            var hdrGo = new GameObject("SpeakerHeader");
            hdrGo.transform.SetParent(contentGo.transform, false);
            _dlgHeaderRt = hdrGo.AddComponent<RectTransform>();
            SetRect(_dlgHeaderRt, 0, 1, 0, 1, 0, 0, 524, 46, 0, 0);

            _dlgNameText = MakeText("SpeakerName", hdrGo.transform, "丽 莎", JRPGUiArt.FontTitle, TextAnchor.LowerLeft, GoldFocus, true);
            AddShadow(_dlgNameText.gameObject);
            SetRect(_dlgNameText.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0, 12, 0);

            _dlgHeaderRule = new GameObject("SpeakerRule").AddComponent<Image>();
            _dlgHeaderRule.transform.SetParent(hdrGo.transform, false);
            _dlgHeaderRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            _dlgHeaderRule.raycastTarget = false;
            SetRect(_dlgHeaderRule.rectTransform, 0, 0, 1, 0, 3, 0, 0, 1.5f, 2, 0);

            _dlgHeaderPin = new GameObject("SpeakerPin").AddComponent<Image>();
            _dlgHeaderPin.transform.SetParent(hdrGo.transform, false);
            _dlgHeaderPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            _dlgHeaderPin.raycastTarget = false;
            SetRect(_dlgHeaderPin.rectTransform, 0, 0, 0, 0, 0f, 0, 6, 6, 0, 0);

            _dlgBodyText = MakeText("BodyText", contentGo.transform, "", JRPGUiArt.FontBody, TextAnchor.UpperLeft, IvoryBright, false);
            _dlgBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _dlgBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _dlgBodyText.lineSpacing = 1.48f;
            AddShadow(_dlgBodyText.gameObject);
            _dlgBodyRt = _dlgBodyText.rectTransform;
            SetRect(_dlgBodyRt, 0, 0, 1, 1, 0, -24, 0, 0, 44, -60);

            // Right-side Borderless Editorial Choice Stack (Option #4 crisp 4-point star + dark ink pill backing!)
            var chGo = new GameObject("ChoiceRow");
            chGo.transform.SetParent(contentGo.transform, false);
            _dlgChoicesRoot = chGo.AddComponent<RectTransform>();
            SetRect(_dlgChoicesRoot, 1, 0, 1, 0, 0, 0, 328, 192, 6, 0);
            var chVl = chGo.AddComponent<VerticalLayoutGroup>();
            chVl.spacing = 8;
            chVl.childAlignment = TextAnchor.LowerLeft;
            chVl.childControlWidth = true;
            chVl.childControlHeight = false;
            chVl.childForceExpandWidth = true;
            chVl.childForceExpandHeight = false;

            // Crisp Bottom-Left Continue / Control Hint (T4=19px LXGWNeoZhiSong, bright champagne-ivory, zero outline!)
            _dlgContinueHint = MakeText("ContinueHint", contentGo.transform, "◆   点击画面或按空格继续", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.97f, 0.92f, 0.77f, 0.96f), false);
            AddShadow(_dlgContinueHint.gameObject);
            SetRect(_dlgContinueHint.rectTransform, 0, 0, 0, 0, 0, 0, 480, 28, 0, 0);

            _dialogueRoot.SetActive(false);
        }

        private void BuildTouchControls(Transform root)
        {
            var ov = new GameObject("MobileTouchControls");
            ov.transform.SetParent(root, false);
            StretchFull(ov.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _touchOverlay = ov;

            // Whisper-fine Champagne-Gold Virtual Joystick Ring + Luminous Diamond Knob
            var joyGo = new GameObject("JoystickBg");
            joyGo.transform.SetParent(ov.transform, false);
            var joyImg = joyGo.AddComponent<Image>();
            joyImg.sprite = JRPGUiArt.VirtualJoystickRing;
            var joyBg = joyImg.rectTransform;
            SetRect(joyBg, 0, 0, 0, 0, 76, 0, 184, 184, 68, 0);

            var handleGo = new GameObject("JoystickHandle");
            handleGo.transform.SetParent(joyGo.transform, false);
            var hImg = handleGo.AddComponent<Image>();
            hImg.sprite = JRPGUiArt.VirtualJoystickKnob;
            hImg.raycastTarget = false;
            var handle = hImg.rectTransform;
            handle.anchorMin = new Vector2(0.5f, 0.5f);
            handle.anchorMax = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(74, 74);

            Joystick = joyGo.AddComponent<VirtualJoystick>();
            Joystick.Background = joyBg;
            Joystick.Handle = handle;
            Joystick.MaxRadius = 62f;

            // Right-bottom Touch Action Rings (matching thin champagne-gold editorial language)
            CreateTouchActionCircle(ov.transform, "TouchInteract", "对话", new Vector2(-118, 178), 112f, () => OnTouchInteractClicked?.Invoke(), out _);
            CreateTouchActionCircle(ov.transform, "TouchSprint", "疾跑", new Vector2(-244, 152), 78f, () =>
            {
                TouchSprintActive = !TouchSprintActive;
                if (_touchSprintLabel != null)
                {
                    _touchSprintLabel.text = TouchSprintActive ? "疾跑开" : "疾跑";
                    _touchSprintLabel.color = TouchSprintActive ? GoldFocus : IvoryIdle;
                }
            }, out _touchSprintLabel);
            CreateTouchActionCircle(ov.transform, "TouchOverview", "视野", new Vector2(-224, 246), 72f, () => OnToggleOverviewClicked?.Invoke(), out _);

            _touchOverlay.SetActive(_touchUserVisible);
        }

        private void OnEnable()
        {
            RainbowEngine.Unity.HD2D.HD2DSpriteSource.OnAssetModeChanged += HandleAssetModeChanged;
        }

        private void OnDisable()
        {
            RainbowEngine.Unity.HD2D.HD2DSpriteSource.OnAssetModeChanged -= HandleAssetModeChanged;
        }

        private void ToggleHdAssetMode()
        {
            RainbowEngine.Unity.HD2D.HD2DSpriteSource.ToggleAssetMode();
        }

        private void HandleAssetModeChanged(bool _)
        {
            _spriteTexCache.Clear();
            RefreshHdModeLabels();
            RefreshPartyHud();
            if (IsDialogueVisible)
            {
                ApplyDialoguePortraitLayout(_activeDialogueSpriteId);
            }
        }

        private void ToggleAudioMute()
        {
            HD2DAudioManager.Instance?.ToggleMute();
            RefreshAudioMuteLabels();
        }

        public void RefreshAudioMuteLabels()
        {
            bool muted = HD2DAudioManager.Instance != null && HD2DAudioManager.Instance.IsMuted;
            if (_audioQuickLinkLabel != null)
            {
                _audioQuickLinkLabel.text = muted ? "静音" : "音效";
                _audioQuickLinkLabel.color = muted ? IvoryMuted : IvoryBright;
            }
            if (_audioToggleBarLabel != null)
                _audioToggleBarLabel.text = muted ? "✕ 音效：静音 [F9]" : "♪ 音效：开 [F9]";
        }

        private void RefreshHdModeLabels()
        {
            bool hd = RainbowEngine.Unity.HD2D.HD2DSpriteSource.UseHDAssets;
            if (_hdToggleBarLabel != null)
                _hdToggleBarLabel.text = hd ? "✦ 画质：高清 [F8]" : "▣ 画质：复古 [F8]";
        }

        public void SetFilmBars(bool active)
        {
            if (_filmBarsActive == active) return;
            _filmBarsActive = active;
            if (active)
            {
                if (_devDrawerRoot != null) _devDrawerRoot.SetActive(false);
                if (_sceneJumpPopup != null) _sceneJumpPopup.SetActive(false);
            }
            SyncFieldChromeVisibility();
        }

        public void ShowStageEnding(bool isVictory, Action onReturnToTitle)
        {
            if (_endingRoot == null)
            {
                onReturnToTitle?.Invoke();
                return;
            }
            _onEndingReturnCallback = onReturnToTitle;
            if (_endingTitleText != null)
            {
                _endingTitleText.text = isVictory ? "游  戏  通  关" : "游  戏  结  束";
                _endingTitleText.color = isVictory ? IvoryBright : new Color(0.96f, 0.46f, 0.44f, 1f);
            }
            if (_endingSubText != null)
            {
                _endingSubText.text = isVictory
                    ? "七彩宝石重归天空，彩虹城堡再度守护亚辛大陆。\n感谢游玩《彩虹城堡 · 七彩宝石篇》！"
                    : "冒险队伍已全员倒下……\n整顿旗鼓，再度踏上寻回七彩宝石的征程吧。";
            }
            _endingRoot.SetActive(true);
            SyncFieldChromeVisibility();
        }

        public void HideStageEnding()
        {
            if (_endingRoot != null) _endingRoot.SetActive(false);
            _onEndingReturnCallback = null;
            SyncFieldChromeVisibility();
        }

        public void TriggerEndingReturn()
        {
            var cb = _onEndingReturnCallback;
            HideStageEnding();
            cb?.Invoke();
        }

        private void SyncFieldChromeVisibility()
        {
            bool hideAllFieldChrome = IsTitleVisible || IsPauseMenuOpen || IsShopOpen || IsDialogueVisible || _filmBarsActive || IsEndingVisible || IsGameOverVisible || IsChapter1EndingVisible || (BlackNarrationOverlay != null && BlackNarrationOverlay.IsVisible);
            bool showField = !hideAllFieldChrome;
            bool showParty = showField && !IsDialogueVisible && !IsShopOpen && !IsPauseMenuOpen;

            if (_fieldVeilsRoot != null && _fieldVeilsRoot.activeSelf != showField)
                _fieldVeilsRoot.SetActive(showField);
            if (_partyBottomVeil != null && _partyBottomVeil.activeSelf != showParty)
                _partyBottomVeil.SetActive(showParty);
            if (_locationRibbonRoot != null && _locationRibbonRoot.activeSelf != showField)
                _locationRibbonRoot.SetActive(showField);
            if (_quickToolbarRoot != null && _quickToolbarRoot.activeSelf != showField)
                _quickToolbarRoot.SetActive(showField);
            if (_minimapBox != null)
            {
                bool showMm = showField && _minimapUserVisible;
                if (_minimapBox.gameObject.activeSelf != showMm) _minimapBox.gameObject.SetActive(showMm);
            }
            if (_partyDockRect != null && _partyDockRect.gameObject.activeSelf != showParty)
                _partyDockRect.gameObject.SetActive(showParty);
            if (_touchOverlay != null)
            {
                bool showTouch = showField && _touchUserVisible && !IsDialogueVisible && !IsShopOpen && !IsPauseMenuOpen;
                if (_touchOverlay.activeSelf != showTouch) _touchOverlay.SetActive(showTouch);
            }
            if (!showField)
            {
                if (_devDrawerRoot != null && _devDrawerRoot.activeSelf) _devDrawerRoot.SetActive(false);
                if (_sceneJumpPopup != null && _sceneJumpPopup.activeSelf) _sceneJumpPopup.SetActive(false);
            }

            // Prevent DialoguePanel from bleeding visually underneath full-screen overlays (PauseMenu / Shop / Title / Ending / GameOver / Finale)
            if (_dialogueCanvasGroup != null)
            {
                bool obscureDialogue = IsPauseMenuOpen || IsShopOpen || IsTitleVisible || IsEndingVisible || IsGameOverVisible || IsChapter1EndingVisible;
                float targetAlpha = obscureDialogue ? 0f : 1f;
                if (!Mathf.Approximately(_dialogueCanvasGroup.alpha, targetAlpha))
                {
                    _dialogueCanvasGroup.alpha = targetAlpha;
                    _dialogueCanvasGroup.blocksRaycasts = !obscureDialogue;
                    _dialogueCanvasGroup.interactable = !obscureDialogue;
                }
            }

            // Suppress the bottom cinema letterbox bar while Cinema Dialogue or Chapter 1 Finale's unified reading band / full-bleed acts are active
            bool dialogueBandActive = _dialogueRoot != null && _dialogueRoot.activeSelf;
            bool fullBleedFinale = IsChapter1EndingVisible && Chapter1EndingOverlay != null && Chapter1EndingOverlay.IsHorizonOpaque;
            if (_filmBottomBar != null)
            {
                bool showFilmBottom = _filmBarProgress > 0.005f && !dialogueBandActive && !IsChapter1EndingVisible;
                if (_filmBottomBar.gameObject.activeSelf != showFilmBottom)
                    _filmBottomBar.gameObject.SetActive(showFilmBottom);
            }
            if (_filmTopBar != null)
            {
                bool showFilmTop = _filmBarProgress > 0.005f && !fullBleedFinale;
                if (_filmTopBar.gameObject.activeSelf != showFilmTop)
                    _filmTopBar.gameObject.SetActive(showFilmTop);
            }
        }

        private void Update()
        {
            SyncFieldChromeVisibility();

            // F1 toggles quiet collapsible Developer Quick Drawer during exploration
            var kb = Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame && !IsTitleVisible && !IsEndingVisible && !IsGameOverVisible && !IsChapter1EndingVisible && !_filmBarsActive)
            {
                if (_devDrawerRoot != null)
                {
                    bool next = !_devDrawerRoot.activeSelf;
                    _devDrawerRoot.SetActive(next);
                    if (!next && _sceneJumpPopup != null) _sceneJumpPopup.SetActive(false);
                }
            }

            // Keyboard / Gamepad navigation for Cinema Dialogue Choices
            if (_dialogueRoot != null && _dialogueRoot.activeSelf && _dialogueChoices.Count > 0)
            {
                HandleDialogueChoiceInput();
            }

            // Cinema Letterbox Film Bar easing
            float targetFilm = _filmBarsActive ? 1f : 0f;
            if (!Mathf.Approximately(_filmBarProgress, targetFilm))
            {
                _filmBarProgress = Mathf.MoveTowards(_filmBarProgress, targetFilm, Time.unscaledDeltaTime * 4.2f);
                float h = Mathf.SmoothStep(0f, FilmBarTargetHeight, _filmBarProgress);
                bool showBars = _filmBarProgress > 0.005f;
                bool fullBleedFinale = IsChapter1EndingVisible && Chapter1EndingOverlay != null && Chapter1EndingOverlay.IsHorizonOpaque;
                if (_filmTopBar != null)
                {
                    _filmTopBar.gameObject.SetActive(showBars && !fullBleedFinale);
                    _filmTopBar.sizeDelta = new Vector2(0f, h);
                }
                if (_filmBottomBar != null)
                {
                    bool dialogueBandActive = _dialogueRoot != null && _dialogueRoot.activeSelf;
                    _filmBottomBar.gameObject.SetActive(showBars && !dialogueBandActive && !IsChapter1EndingVisible);
                    _filmBottomBar.sizeDelta = new Vector2(0f, h);
                }
            }

            // Dialogue typewriter reveal
            if (_dialogueRoot != null && _dialogueRoot.activeSelf && !_typewriterDone)
            {
                _typewriterElapsed += Time.deltaTime;
                int shown = Mathf.FloorToInt(_typewriterElapsed * CharsPerSecond);
                if (shown >= _fullDialogueText.Length)
                {
                    _dlgBodyText.text = _fullDialogueText;
                    _typewriterDone = true;
                }
                else
                {
                    _dlgBodyText.text = _fullDialogueText.Substring(0, shown);
                }
            }
        }

        private void HandleDialogueChoiceInput()
        {
            if (_choiceNavCooldown > 0f) _choiceNavCooldown -= Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.up.wasPressedThisFrame || (_choiceNavCooldown <= 0f && pad.leftStick.y.ReadValue() > 0.65f)));
            bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.down.wasPressedThisFrame || (_choiceNavCooldown <= 0f && pad.leftStick.y.ReadValue() < -0.65f)));
            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);

            if (up || down) _choiceNavCooldown = 0.18f;

            if (up)
            {
                _dialogueChoiceCursor = (_dialogueChoiceCursor - 1 + _dialogueChoices.Count) % _dialogueChoices.Count;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshDialogueChoiceVisuals();
            }
            else if (down)
            {
                _dialogueChoiceCursor = (_dialogueChoiceCursor + 1) % _dialogueChoices.Count;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshDialogueChoiceVisuals();
            }
            else if (confirm)
            {
                int idx = Mathf.Clamp(_dialogueChoiceCursor, 0, _dialogueChoices.Count - 1);
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnChoiceSelected?.Invoke(_dialogueChoices[idx].Index);
            }
        }

        public void SetHudVisible(bool visible)
        {
            if (_canvas != null) _canvas.enabled = visible;
        }

        public void SetScene(SceneDef scene, MapDef map)
        {
            _scene = scene;
            _map = map;
            PauseMenuOverlay?.BindContext(_db, _state, _scene);
            RefreshHeader();
            RebuildMinimap();
        }

        public void RefreshHeader(bool isSprinting = false)
        {
            if (_locationText != null)
            {
                _locationText.text = _scene != null ? SanitizeDisplayLocation(_scene.Name) : "彩虹城堡";
            }
            if (_goldText != null)
            {
                _goldText.text = $"银币 {_state?.Gold ?? 0:N0}";
            }
            if (_questObjectiveText != null && _state != null && _db != null)
            {
                var guide = QuestGuideResolver.Resolve(_state, _db);
                string obj = !string.IsNullOrEmpty(guide.Objective) ? guide.Objective : "探寻七彩宝石线索";
                if (!string.Equals(obj, _lastQuestObjective, StringComparison.Ordinal))
                {
                    _lastQuestObjective = obj;
                    _questObjectiveText.text = obj;
                }
            }
            if (_sprintBadge != null)
            {
                _sprintBadge.text = isSprinting ? "▶ 疾跑加速中" : "Shift 疾跑 · 滚轮缩放视野";
                _sprintBadge.color = isSprinting ? GoldFocus : new Color(0.98f, 0.96f, 0.90f, 0.96f);
            }
        }

        public void UpdatePlayerMinimapDot(Vector2Int tile)
        {
            if (_playerDot == null || _map == null || _minimapImg == null) return;
            var sz = _minimapImg.rectTransform.sizeDelta;
            float px = (tile.x + 0.5f) / Mathf.Max(1, _map.Width) * sz.x;
            float py = -(tile.y + 0.5f) / Mathf.Max(1, _map.Height) * sz.y;
            _playerDot.anchoredPosition = new Vector2(px, py);
        }

        public void ToggleMinimap()
        {
            _minimapUserVisible = !_minimapUserVisible;
            SyncFieldChromeVisibility();
        }

        public void ToggleTouchControls()
        {
            _touchUserVisible = !_touchUserVisible;
            SyncFieldChromeVisibility();
        }

        public void ToggleSceneJumpPopup()
        {
            if (_sceneJumpPopup != null) _sceneJumpPopup.SetActive(!_sceneJumpPopup.activeSelf);
        }

        public void TogglePauseMenu()
        {
            if (PauseMenuOverlay != null)
            {
                PauseMenuOverlay.BindContext(_db, _state, _scene);
                PauseMenuOverlay.Toggle();
            }
        }

        public void RefreshPartyHud()
        {
            if (_partyStripRoot == null || _state == null) return;
            foreach (var old in _partyCardPool)
            {
                if (old == null) continue;
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }
            _partyCardPool.Clear();

            int hCount = _state.Party.Count;
            if (_partyDockRect != null)
            {
                float w = hCount <= 1 ? 268f : (hCount == 2 ? 524f : (hCount == 3 ? 780f : 1036f));
                SetRect(_partyDockRect, 1, 0, 1, 0, -RightMarginX, 0, w, 128, 30, 0);
            }

            Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : UiFont;

            for (int i = 0; i < hCount; i++)
            {
                if (i > 0)
                {
                    var vDiv = new GameObject($"FieldHeroDiv_{i}");
                    vDiv.transform.SetParent(_partyStripRoot, false);
                    _partyCardPool.Add(vDiv);
                    var vdImg = vDiv.AddComponent<Image>();
                    vdImg.sprite = JRPGUiArt.BattleHairlineVertical;
                    vdImg.color = new Color(1f, 1f, 1f, 0.48f);
                    vdImg.raycastTarget = false;
                    var vdLe = vDiv.AddComponent<LayoutElement>();
                    vdLe.minWidth = 1.2f;
                    vdLe.preferredWidth = 1.2f;
                    vdLe.flexibleWidth = 0f;
                    vdLe.preferredHeight = 92f;
                }

                var member = _state.Party[i];
                var slot = new GameObject($"Party_{member.ActorId}");
                slot.transform.SetParent(_partyStripRoot, false);
                _partyCardPool.Add(slot);
                var le = slot.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = 252f;
                le.preferredHeight = 126f;

                var actorDef = _db?.GetActor(member.ActorId);
                int spId = actorDef != null && actorDef.SpriteId > 0
                    ? actorDef.SpriteId
                    : (member.ActorId <= 5 ? member.ActorId : 1);
                var hdPort = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadPortrait(spId);

                float statsLeft = 118f;
                if (hdPort != null)
                {
                    // Borderless GPU bottom-feathered floating cel bust (strict 1:1 square, same visual language as Battle HUD!)
                    var avGo = new GameObject("Portrait");
                    avGo.transform.SetParent(slot.transform, false);
                    var raw = avGo.AddComponent<RawImage>();
                    raw.texture = hdPort;
                    raw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(hdPort, JRPGUiArt.DefaultBustPortraitUv, 110f, 110f);
                    raw.raycastTarget = false;
                    if (JRPGUiArt.FeatheredBustMaterial != null) raw.material = JRPGUiArt.FeatheredBustMaterial;
                    SetRect(raw.rectTransform, 0, 0, 0, 0, 4, 0, 110, 110, 2, 0);
                }
                else
                {
                    statsLeft = 68f;
                    var avGo = new GameObject("Avatar");
                    avGo.transform.SetParent(slot.transform, false);
                    var raw = avGo.AddComponent<RawImage>();
                    raw.raycastTarget = false;
                    ApplyFrontStandingSprite(raw, spId);
                    SetRect(raw.rectTransform, 0, 0, 0, 0, 8, 0, 52, 78, 12, 0);
                }

                var nm = MakeText("Name", slot.transform, member.Name, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryBright, true, bestFit: true, minBestFit: 16);
                AddShadow(nm.gameObject);
                SetRect(nm.rectTransform, 0, 1, 1, 1, statsLeft, -56, 0, 26, 0, -12);

                var lv = MakeText("Lv", slot.transform, $"Lv.{member.Level}", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleRight, GoldSub, true, fontOverride: cinzel);
                AddShadow(lv.gameObject);
                SetRect(lv.rectTransform, 1, 1, 1, 1, -12, 0, 52, 22, 0, -14);

                float hpRatio = member.MaxHp > 0 ? Mathf.Clamp01((float)member.CurrentHp / member.MaxHp) : 0f;
                float mpRatio = member.MaxMp > 0 ? Mathf.Clamp01((float)member.CurrentMp / member.MaxMp) : 0f;

                BuildEditorialMiniBar(slot.transform, statsLeft, -45, "HP", $"{member.CurrentHp} / {member.MaxHp}", hpRatio,
                    hpRatio < 0.28f ? HpLowRed : HpAmber, new Color(0.98f, 0.89f, 0.64f, 1f), cinzel, showEndCap: true);
                BuildEditorialMiniBar(slot.transform, statsLeft, -80, "MP", $"{member.CurrentMp} / {member.MaxMp}", mpRatio,
                    MpCerulean, new Color(0.72f, 0.91f, 1.00f, 1f), cinzel, showEndCap: false);
            }
        }

        private void BuildEditorialMiniBar(Transform parent, float left, float topY, string key, string value, float ratio, Color fillCol, Color keyCol, Font numFont, bool showEndCap)
        {
            var k = MakeText($"{key}K", parent, key, JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleLeft, keyCol, true, fontOverride: numFont);
            AddShadow(k.gameObject);
            SetRect(k.rectTransform, 0, 1, 0, 1, left, 0, 34, 20, 0, topY);

            var v = MakeText($"{key}V", parent, value, JRPGUiArt.FontNumeral, TextAnchor.MiddleRight, IvoryBright, true, bestFit: true, minBestFit: 14, fontOverride: numFont);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 0, 1, 1, 1, left + 32f, -12, 0, 22, 0, topY + 2);

            var track = new GameObject($"{key}Track").AddComponent<Image>();
            track.transform.SetParent(parent, false);
            track.color = new Color(0.96f, 0.94f, 0.89f, 0.22f);
            track.raycastTarget = false;
            SetRect(track.rectTransform, 0, 1, 1, 1, left, -12, 0, 3.5f, 0, topY - 22f);

            var fill = new GameObject($"{key}Fill").AddComponent<Image>();
            fill.transform.SetParent(track.transform, false);
            fill.color = fillCol;
            fill.raycastTarget = false;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            if (showEndCap && ratio > 0.02f)
            {
                var cap = new GameObject("Cap").AddComponent<Image>();
                cap.transform.SetParent(track.transform, false);
                cap.sprite = JRPGUiArt.BattleHairlineDiamond;
                cap.color = IvoryBright;
                cap.raycastTarget = false;
                cap.rectTransform.anchorMin = new Vector2(Mathf.Clamp01(ratio), 0.5f);
                cap.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 0.5f);
                cap.rectTransform.sizeDelta = new Vector2(7f, 7f);
            }
        }

        /// <summary>
        /// Resolves original RC1 hero/character prefix lines encoded via `say -1 "\b阿达：\c..."`
        /// so dialogue boxes display the real speaker nameplate + portrait instead of "旁白".
        /// </summary>
        public static bool TryResolvePrefixedSpeaker(string rawText, out string speakerName, out int portraitSpriteId, out string cleanedBody)
        {
            speakerName = null;
            portraitSpriteId = 0;
            cleanedBody = null;
            if (string.IsNullOrWhiteSpace(rawText)) return false;

            string cleaned = RainbowBlackNarrationOverlay.CleanMarkup(rawText).Trim();
            int colonIdx = cleaned.IndexOf('：');
            if (colonIdx < 0) colonIdx = cleaned.IndexOf(':');
            if (colonIdx <= 0 || colonIdx > 8) return false;

            string prefix = cleaned.Substring(0, colonIdx).Trim();
            string body = cleaned.Substring(colonIdx + 1).Trim();
            if (string.IsNullOrEmpty(body)) return false;

            switch (prefix)
            {
                case "阿凯": portraitSpriteId = 1; break;
                case "丽莎": portraitSpriteId = 2; break;
                case "雷曼": portraitSpriteId = 3; break;
                case "艾亚":
                case "阿雅":
                case "精灵":
                case "精灵族长": portraitSpriteId = 4; break;
                case "阿达": portraitSpriteId = 5; break;
                case "国王": portraitSpriteId = 11; break;
                case "大臣": portraitSpriteId = 12; break;
                case "卫兵":
                case "卫兵队长": portraitSpriteId = 13; break;
                case "母亲": portraitSpriteId = 14; break;
                case "贤者":
                case "智者": portraitSpriteId = 17; break;
                case "村长":
                case "切亚": portraitSpriteId = 21; break;
                case "小猫": portraitSpriteId = 23; break;
                case "安多鲁将军":
                case "暗夜战士": portraitSpriteId = -11; break;
                case "安多鲁战士": portraitSpriteId = -12; break;
                case "森林守护者":
                case "树精": portraitSpriteId = -13; break;
                case "强盗头扎鲁":
                case "扎鲁": portraitSpriteId = -14; break;
                case "弓箭手":
                case "精灵弓手": portraitSpriteId = -15; break;
                case "女巫": portraitSpriteId = -16; break;
                case "巴拉姆": portraitSpriteId = -17; break;
                case "迪奥斯":
                case "暗夜祭司": portraitSpriteId = -18; break;
                case "黑暗骑士": portraitSpriteId = -19; break;
                case "黑暗将军": portraitSpriteId = -20; break;
                case "黑暗祭司": portraitSpriteId = -21; break;
                case "黑暗精灵王": portraitSpriteId = -22; break;
                case "索蒙":
                case "黑暗魔神索蒙": portraitSpriteId = -23; break;
                case "亚辛守护神": portraitSpriteId = -24; break;
                default: return false;
            }

            speakerName = prefix;
            cleanedBody = body;
            return true;
        }

        private void ApplyDialoguePortraitLayout(int spId)
        {
            _activeDialogueSpriteId = spId;
            Texture2D hdBust = spId > 0
                ? RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadPortrait(spId)
                : (spId < 0 ? RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadBossPortrait(-spId) : null);

            if (hdBust != null && _dlgBustPortrait != null)
            {
                _dlgBustPortrait.texture = hdBust;
                _dlgBustPortrait.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(hdBust, JRPGUiArt.DefaultBustPortraitUv, 304f, 304f);
                _dlgBustPortrait.color = Color.white;
                if (JRPGUiArt.FeatheredBustMaterial != null) _dlgBustPortrait.material = JRPGUiArt.FeatheredBustMaterial;
                _dlgBustPortrait.gameObject.SetActive(true);
                if (_dlgPortraitFrame != null) _dlgPortraitFrame.SetActive(false);
                SetRect(_dlgContentColumn, 0, 0, 1, 0, 408, -RightMarginX, 0, 204, BottomMarginY, 0);
                return;
            }

            if (_dlgBustPortrait != null) _dlgBustPortrait.gameObject.SetActive(false);
            if (spId < 0 && _dlgPortrait != null)
            {
                var retroBoss = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighterById(-spId);
                _dlgPortrait.texture = retroBoss;
                _dlgPortrait.uvRect = new Rect(0f, 0f, 1f, 1f);
                _dlgPortrait.color = retroBoss != null ? Color.white : new Color(1, 1, 1, 0);
            }
            else
            {
                ApplyFrontStandingSprite(_dlgPortrait, spId);
            }
            bool hasRetroPortrait = spId != 0 && _dlgPortrait != null && _dlgPortrait.texture != null && _dlgPortrait.color.a > 0.01f;
            if (_dlgPortraitFrame != null) _dlgPortraitFrame.SetActive(hasRetroPortrait);
            float colLeft = hasRetroPortrait ? (LeftAxisX + 160f) : 148f;
            float colRight = hasRetroPortrait ? -RightMarginX : -148f;
            SetRect(_dlgContentColumn, 0, 0, 1, 0, colLeft, colRight, 0, 204, BottomMarginY, 0);
        }

        public void ShowDialogue(ScriptYield yieldData, SceneDef scene)
        {
            if (_dialogueRoot == null || yieldData == null) return;
            _dialogueRoot.SetActive(true);
            SyncFieldChromeVisibility();

            bool isNarrator = yieldData.Kind == ScriptYieldKind.Info
                || string.IsNullOrEmpty(yieldData.SpeakerName)
                || yieldData.SpeakerName == "旁白";
            string speaker = isNarrator ? "旁白" : yieldData.SpeakerName;
            string displayBody = RainbowBlackNarrationOverlay.CleanMarkup(yieldData.Text);

            int spId = 0;
            if (isNarrator && yieldData.Kind == ScriptYieldKind.Say
                && TryResolvePrefixedSpeaker(yieldData.Text, out string resolvedName, out int resolvedSpId, out string strippedBody))
            {
                isNarrator = false;
                speaker = resolvedName;
                spId = resolvedSpId;
                displayBody = strippedBody;
            }
            else if (!isNarrator && yieldData.SpeakerId == 0)
            {
                spId = _state != null && _state.Party.Count > 0 ? Mathf.Clamp(_state.Party[0].ActorId, 1, 5) : 1;
            }
            else if (yieldData.SpeakerId > 0 && scene?.Npcs != null)
            {
                var npc = scene.Npcs.Find(n => n.Id == yieldData.SpeakerId);
                if (npc != null)
                {
                    spId = npc.SpriteId;
                    if (spId == 24)
                    {
                        var keeper = scene.Npcs.Find(o => o.SpriteId > 0 && o.SpriteId != 24
                            && Mathf.Abs(o.X - npc.X) <= 1 && Mathf.Abs(o.Y - npc.Y) <= 1)
                            ?? scene.Npcs.Find(o => o.SpriteId > 0 && o.SpriteId != 24
                                && Mathf.Abs(o.X - npc.X) <= 2 && Mathf.Abs(o.Y - npc.Y) <= 2);
                        spId = keeper != null ? keeper.SpriteId : 0;
                    }
                }
            }

            if (_dlgNameText != null) _dlgNameText.text = speaker;
            ApplyDialoguePortraitLayout(spId);

            _fullDialogueText = displayBody;
            _typewriterElapsed = 0f;
            _typewriterDone = false;
            if (_dlgBodyText != null) _dlgBodyText.text = "";

            // Clear previous choices
            _dialogueChoices.Clear();
            _dialogueChoiceCursor = 0;
            if (_dlgChoicesRoot != null)
            {
                for (int i = _dlgChoicesRoot.childCount - 1; i >= 0; i--)
                {
                    var ch = _dlgChoicesRoot.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(ch);
                    else DestroyImmediate(ch);
                }
            }

            bool hasChoices = yieldData.Kind == ScriptYieldKind.Choose && yieldData.ChoiceOptions != null && yieldData.ChoiceOptions.Length > 0;
            if (_dlgBodyRt != null)
            {
                float rightInset = hasChoices ? -352f : -24f;
                SetRect(_dlgBodyRt, 0, 0, 1, 1, 0, rightInset, 0, 0, 44, -60);
            }
            if (_dlgContinueHint != null)
            {
                _dlgContinueHint.text = hasChoices ? "◆   按 W/S 选择回应 · 回车确认" : "◆   点击画面或按空格继续";
            }

            if (hasChoices && _dlgChoicesRoot != null)
            {
                if (_dlgBodyText != null) _dlgBodyText.text = _fullDialogueText;
                _typewriterDone = true;

                for (int i = 0; i < yieldData.ChoiceOptions.Length; i++)
                {
                    int idx = i;
                    var row = CreateDialogueChoiceRow(_dlgChoicesRoot, idx, yieldData.ChoiceOptions[i]);
                    _dialogueChoices.Add(row);
                }
                RefreshDialogueChoiceVisuals();
            }
        }

        private DialogueChoiceRow CreateDialogueChoiceRow(Transform parent, int idx, string optionText)
        {
            var go = new GameObject($"Choice_{idx}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(320, 44);
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0.025f, 0.038f, 0.072f, 0.72f);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnChoiceSelected?.Invoke(idx);
            });
            AttachHover(go, () =>
            {
                if (_dialogueChoiceCursor != idx)
                {
                    _dialogueChoiceCursor = idx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    RefreshDialogueChoiceVisuals();
                }
            });

            var star = new GameObject("Star4").AddComponent<Image>();
            star.transform.SetParent(go.transform, false);
            star.sprite = JRPGUiArt.BattleCursorStar4;
            star.raycastTarget = false;
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 10, 0, 16, 16, 0, 0);

            var lbl = MakeText("Lbl", go.transform, optionText, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryIdle, false, bestFit: true, minBestFit: 16);
            AddShadow(lbl.gameObject);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, 34, -10, 0, 0, 4, 0);

            var rule = new GameObject("ActiveRule").AddComponent<Image>();
            rule.transform.SetParent(go.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 34, -8, 0, 1.4f, 3, 0);

            return new DialogueChoiceRow
            {
                Root = go,
                Backing = hit,
                StarCursor = star,
                ActiveRule = rule,
                Label = lbl,
                Index = idx,
            };
        }

        private void RefreshDialogueChoiceVisuals()
        {
            for (int i = 0; i < _dialogueChoices.Count; i++)
            {
                var c = _dialogueChoices[i];
                bool sel = i == _dialogueChoiceCursor;
                if (c.Backing != null)
                    c.Backing.color = sel ? new Color(0.055f, 0.080f, 0.145f, 0.90f) : new Color(0.025f, 0.038f, 0.072f, 0.70f);
                if (c.StarCursor != null) c.StarCursor.gameObject.SetActive(sel);
                if (c.ActiveRule != null) c.ActiveRule.gameObject.SetActive(sel);
                if (c.Label != null)
                {
                    c.Label.color = sel ? IvoryBright : new Color(0.95f, 0.92f, 0.87f, 0.86f);
                    c.Label.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal;
                }
            }
        }

        public void HideDialogue()
        {
            if (_dialogueRoot != null) _dialogueRoot.SetActive(false);
            _dialogueChoices.Clear();
            SyncFieldChromeVisibility();
        }

        /// <summary>Returns true if click/Space skipped typewriter; false if ready to advance to next script step.</summary>
        public bool TryCompleteTypewriterOrAdvance()
        {
            if (!IsDialogueVisible) return false;
            if (!_typewriterDone)
            {
                _dlgBodyText.text = _fullDialogueText;
                _typewriterDone = true;
                return true;
            }
            return false;
        }

        private void HandleDialogueBoxClick()
        {
            if (_dialogueChoices.Count > 0) return;
            if (TryCompleteTypewriterOrAdvance()) return;
            OnAdvanceDialogueClicked?.Invoke();
        }

        private void RebuildMinimap()
        {
            if (_map == null || _minimapImg == null) return;
            if (_minimapTex != null) Destroy(_minimapTex);
            _minimapTex = new Texture2D(_map.Width, _map.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            Color road = new Color(0.32f, 0.39f, 0.50f, 0.94f);
            Color wall = new Color(0.08f, 0.11f, 0.18f, 0.96f);
            for (int ty = 0; ty < _map.Height; ty++)
            {
                for (int tx = 0; tx < _map.Width; tx++)
                {
                    _minimapTex.SetPixel(tx, _map.Height - 1 - ty, _map.IsWalkable(tx, ty) ? road : wall);
                }
            }
            _minimapTex.Apply();
            _minimapImg.texture = _minimapTex;

            foreach (var m in _minimapMarkers) Destroy(m);
            _minimapMarkers.Clear();

            var sz = _minimapImg.rectTransform.sizeDelta;
            if (_scene?.TriggerZones != null)
            {
                foreach (var tz in _scene.TriggerZones)
                {
                    if (tz.Commands == null || tz.Coords == null) continue;
                    if (!tz.Commands.Exists(c => c != null && c.Count > 0 && c[0] == "scene")) continue;
                    foreach (var c in tz.Coords)
                    {
                        AddMinimapDot(c.X, c.Y, sz, new Color(0.32f, 0.88f, 0.98f, 1f), 6.5f);
                    }
                }
            }
            if (_scene?.Npcs != null)
            {
                foreach (var n in _scene.Npcs)
                {
                    if (n.SpriteId <= 0) continue;
                    AddMinimapDot(n.X, n.Y, sz, GoldFocus, 4.8f);
                }
            }
            if (_playerDot != null) _playerDot.SetAsLastSibling();
        }

        private void AddMinimapDot(int tx, int ty, Vector2 sz, Color col, float dotSize)
        {
            var go = new GameObject("Dot");
            go.transform.SetParent(_minimapOverlay, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(dotSize, dotSize);
            rt.anchoredPosition = new Vector2((tx + 0.5f) / Mathf.Max(1, _map.Width) * sz.x, -(ty + 0.5f) / Mathf.Max(1, _map.Height) * sz.y);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            _minimapMarkers.Add(go);
        }

        private void ApplyFrontStandingSprite(RawImage target, int spriteId)
        {
            if (target == null) return;
            if (spriteId <= 0)
            {
                target.color = new Color(1, 1, 1, 0);
                return;
            }
            var walk = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadWalkSheet(spriteId);
            var tex = walk.Texture;
            _spriteTexCache[spriteId] = tex;
            if (tex == null)
            {
                target.color = new Color(1, 1, 1, 0);
                return;
            }
            int cols = Mathf.Max(1, walk.Cols);
            int rows = Mathf.Max(1, walk.Rows);
            int rowFromTop = rows >= 3 ? 2 : 0;
            int idleCol = walk.IdleCol;
            float uW = 1f / cols;
            float vH = 1f / rows;
            float uPad = (cols == 16 && rows == 4) ? (uW * 0.19f) : 0f;
            float uX = idleCol * uW + uPad;
            float vY = 1f - (rowFromTop + 1) * vH;
            target.texture = tex;
            target.uvRect = new Rect(uX, vY, uW - uPad * 2f, vH);
            target.color = Color.white;
        }

        private void CreateQuickLinkItem(Transform parent, string name, string keycap, string label, Action onClick, float width, out Text labelText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 28);
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            float keyW = keycap.Length >= 3 ? 42f : (keycap.Length == 2 ? 34f : 26f);
            var keyFill = new GameObject("KeyFill").AddComponent<Image>();
            keyFill.transform.SetParent(go.transform, false);
            keyFill.color = new Color(0.025f, 0.038f, 0.070f, 0.86f);
            keyFill.raycastTarget = false;
            SetRect(keyFill.rectTransform, 0, 0.5f, 0, 0.5f, 0, 0, keyW, 24, 0, 0);

            var keyBg = new GameObject("Key").AddComponent<Image>();
            keyBg.transform.SetParent(keyFill.transform, false);
            keyBg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            keyBg.type = Image.Type.Sliced;
            keyBg.raycastTarget = false;
            StretchFull(keyBg.rectTransform, 0, 0, 0, 0);

            Font keyFont = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : UiFont;
            var kTxt = MakeText("K", keyFill.transform, keycap, JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: keyFont);
            StretchFull(kTxt.rectTransform, 2, 2, 0, 0);

            labelText = MakeText("Lbl", go.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryBright, false);
            AddShadow(labelText.gameObject);
            SetRect(labelText.rectTransform, 0, 0, 1, 1, keyW + 7f, 0, 0, 0, 0, 0);
        }

        private static void CreateTinyDiamondSep(Transform parent)
        {
            var go = new GameObject("Sep");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.BattleHairlineDiamond;
            img.color = new Color(0.95f, 0.85f, 0.62f, 0.80f);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(6, 6);
        }

        private void CreateDevDrawerRow(Transform parent, string name, string label, Action onClick, out Text labelText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0.08f, 0.10f, 0.16f, 0.52f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.onClick.AddListener(() => onClick?.Invoke());

            labelText = MakeText("Lbl", go.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryBright, false);
            StretchFull(labelText.rectTransform, 12, 8, 2, 2);
        }

        private void CreateTouchActionCircle(Transform parent, string name, string label, Vector2 pos, float diameter, Action onClick, out Text lblText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.VirtualJoystickRing;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(1, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(diameter, diameter);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            lblText = MakeText("Lbl", go.transform, label, diameter > 90f ? JRPGUiArt.FontBody : JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, IvoryBright, false);
            AddShadow(lblText.gameObject);
            StretchFull(lblText.rectTransform, 6, 6, 4, 4);
        }

        private static RectTransform CreateFlatRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        private Text MakeText(string name, Transform parent, string txt, int fontSize, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 12, Font fontOverride = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = fontOverride != null ? fontOverride : (UiFont != null ? UiFont : JRPGUiArt.EditorialFont);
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
            s.effectColor = new Color(0.01f, 0.015f, 0.03f, 0.94f);
            s.effectDistance = new Vector2(1.4f, -1.8f);
        }

        private static void AddOutline(GameObject go)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.015f, 0.03f, 0.96f);
            o.effectDistance = new Vector2(1.3f, -1.3f);
        }

        private static void AddSoftOutline(GameObject go, float alpha = 0.78f, float dist = 1.0f)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.015f, 0.03f, alpha);
            o.effectDistance = new Vector2(dist, -dist);
        }

        private static void AttachHover(GameObject target, Action onEnter)
        {
            if (target == null || onEnter == null) return;
            var trigger = target.GetComponent<EventTrigger>();
            if (trigger == null) trigger = target.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => onEnter());
            trigger.triggers.Add(entry);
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
