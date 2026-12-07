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
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Production-grade 16:9 UGUI Framework (1920x1080 CanvasScaler) for Rainbow Castle Remake Series:
    /// - Top-Left Location & Gold Ribbon
    /// - Bottom-Left Party Status Cards (Cropped Pixel Avatar + Live HP/MP Bars)
    /// - Top-Right Interactive Minimap + Quick Action Bar
    /// - Bottom-Center HD-2D AVG/JRPG Dialogue Panel (Speaker Portrait + Nameplate + Typewriter + Choices)
    /// - Toggleable 360-deg Mobile Touch Controls (VirtualJoystick + Interact + Sprint)
    /// - Full Party / Seven Rainbow Gems / Inventory Pause Overlay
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

        public bool IsPauseMenuOpen => PauseMenuOverlay != null && PauseMenuOverlay.IsOpen;
        public bool IsDialogueVisible => (_dialogueRoot != null && _dialogueRoot.activeSelf) || (BlackNarrationOverlay != null && BlackNarrationOverlay.IsVisible);
        public bool IsTitleVisible => TitleOverlay != null && TitleOverlay.IsVisible;
        public bool IsShopOpen => ShopOverlay != null && ShopOverlay.IsOpen;
        public bool IsFilmBarsActive => _filmBarsActive;
        public bool IsEndingVisible => _endingRoot != null && _endingRoot.activeSelf;
        public bool IsAnyBlockingModalOpen => IsTitleVisible || IsShopOpen || IsDialogueVisible || IsPauseMenuOpen || IsEndingVisible;
        public string CurrentDialogueSpeaker => _dlgNameText != null ? _dlgNameText.text : "";
        public string CurrentDialogueText => _fullDialogueText ?? "";
        public bool IsDialogueTypewriterDone => _typewriterDone;

        public event Action OnAdvanceDialogueClicked;
        public event Action<int> OnChoiceSelected;
        public event Action OnQuickBattleClicked;
        public event Action<int, int, int> OnQuickJumpSceneClicked;
        public event Action OnTouchInteractClicked;
        public event Action OnToggleOverviewClicked;

        private Canvas _canvas;
        private GameObject _locationRibbonRoot;
        private GameObject _quickToolbarRoot;
        private Text _locationText;
        private Text _goldText;
        private Text _sprintBadge;
        private RectTransform _partyStripRoot;
        private RectTransform _minimapBox;
        private RawImage _minimapImg;
        private RectTransform _minimapOverlay;
        private RectTransform _playerDot;
        private GameObject _touchOverlay;
        private Text _touchSprintLabel;
        private GameObject _sceneJumpPopup;
        private Text _hdToggleBarLabel;
        private Text _hdTogglePauseLabel;
        private Text _audioToggleBarLabel;
        private Text _audioTogglePauseLabel;

        // Cinematic Letterbox Film Bars (film 1 / film 0)
        private RectTransform _filmTopBar;
        private RectTransform _filmBottomBar;
        private bool _filmBarsActive;
        private float _filmBarProgress;
        private bool _minimapVisibleBeforeFilm = true;
        private bool _touchVisibleBeforeFilm;
        private const float FilmBarTargetHeight = 84f;

        // Formal Stage Ending / Game Over Overlay (e.java: stage 0 2)
        private GameObject _endingRoot;
        private Text _endingTitleText;
        private Text _endingSubText;
        private Action _onEndingReturnCallback;

        // Dialogue Panel
        private GameObject _dialogueRoot;
        private GameObject _dlgPortraitFrame;
        private RawImage _dlgPortrait;
        private RawImage _dlgBustPortrait;
        private RectTransform _dlgNameplateRt;
        private Text _dlgNameText;
        private Text _dlgBodyText;
        private RectTransform _dlgBodyRt;
        private Text _dlgContinueHint;
        private RectTransform _dlgChoicesRoot;
        private int _activeDialogueSpriteId;
        private string _fullDialogueText = "";
        private float _typewriterElapsed;
        private bool _typewriterDone = true;
        private const float CharsPerSecond = 48f;

        // Pause / Party / Gems / Inventory Overlay
        private GameObject _pausePanel;
        private Text _pausePartyText;
        private Text _pauseGemsText;
        private Text _pauseInvText;

        private ContentDatabase _db;
        private GameState _state;
        private SceneDef _scene;
        private MapDef _map;
        private Texture2D _minimapTex;
        private readonly List<GameObject> _partyCardPool = new List<GameObject>();
        private readonly List<GameObject> _minimapMarkers = new List<GameObject>();
        private readonly Dictionary<int, Texture2D> _spriteTexCache = new Dictionary<int, Texture2D>();

        private static readonly Color ColNavyBg = new Color(0.04f, 0.08f, 0.42f, 0.92f);
        private static readonly Color ColPanelBg = new Color(0.06f, 0.11f, 0.48f, 0.94f);
        private static readonly Color ColGold = new Color(1.0f, 0.90f, 0.46f, 1f);
        private static readonly Color ColGoldSoft = new Color(0.92f, 0.80f, 0.42f, 0.82f);
        private static readonly Color ColHp = JRPGUiArt.ClassicHpFill;
        private static readonly Color ColMp = JRPGUiArt.ClassicMpFill;
        private static readonly Color ColTextSub = new Color(0.84f, 0.89f, 0.98f, 1f);

        private static readonly (int id, string name)[] SevenGems =
        {
            (5, "黄宝石"), (8, "绿宝石"), (11, "紫宝石"), (13, "红宝石"),
            (15, "橙宝石"), (16, "靛宝石"), (17, "蓝宝石"),
        };

        private string _saveDir;

        public void Initialize(ContentDatabase db, GameState state, string saveRootDir = null)
        {
            _db = db;
            _state = state;
            _saveDir = string.IsNullOrWhiteSpace(saveRootDir)
                ? System.IO.Path.Combine(Application.persistentDataPath, "RainbowCastleSaves")
                : saveRootDir;
            UiFont = ResolveChineseFont();
            EnsureEventSystem();
            BuildCanvasHierarchy();
            PauseMenuOverlay?.BindContext(_db, _state, _scene);
            RefreshPartyHud();
            RefreshHeader();
        }

        public void SetState(GameState newState)
        {
            _state = newState;
            PauseMenuOverlay?.BindContext(_db, _state, _scene);
            RefreshPartyHud();
            RefreshHeader();
        }

        private static Font ResolveChineseFont()
        {
            return JRPGUiArt.GameFont;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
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

            BuildFilmLetterboxBars(canvasGo.transform);

            var safeGo = new GameObject("SafeAreaRoot");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            BuildTopLeftLocationRibbon(safeGo.transform);
            BuildTopRightMinimapAndToolbar(safeGo.transform);
            BuildBottomLeftPartyHud(safeGo.transform);
            BuildDialoguePanel(safeGo.transform);
            BuildTouchControls(safeGo.transform);
            BuildPauseOverlay(canvasGo.transform);

            // Formal M4 overlays (4-tab Pause Menu, Shop, Black Narration, Title Screen)
            PauseMenuOverlay = gameObject.AddComponent<RainbowPauseMenuOverlay>();
            PauseMenuOverlay.Initialize(canvasGo.transform, UiFont, _saveDir);
            PauseMenuOverlay.OnStateChanged += () =>
            {
                RefreshPartyHud();
                RefreshHeader();
                RefreshAudioMuteLabels();
            };

            ShopOverlay = gameObject.AddComponent<RainbowShopOverlay>();
            ShopOverlay.Initialize(canvasGo.transform, UiFont);

            BlackNarrationOverlay = gameObject.AddComponent<RainbowBlackNarrationOverlay>();
            BlackNarrationOverlay.Initialize(canvasGo.transform, UiFont);

            TitleOverlay = gameObject.AddComponent<RainbowTitleOverlay>();
            TitleOverlay.Initialize(canvasGo.transform, UiFont, _saveDir);
            TitleOverlay.Hide();

            BuildStageEndingOverlay(canvasGo.transform);
        }

        private void BuildFilmLetterboxBars(Transform root)
        {
            var top = CreatePanel("FilmLetterboxTop", root, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0), new Color(0.01f, 0.01f, 0.02f, 1f), false);
            var topImg = top.GetComponent<Image>();
            if (topImg != null) topImg.raycastTarget = false;
            var topTrim = CreatePanel("TopGoldTrim", top, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 2), new Color(0.86f, 0.72f, 0.36f, 0.65f), false);
            topTrim.GetComponent<Image>().raycastTarget = false;
            _filmTopBar = top;
            _filmTopBar.gameObject.SetActive(false);

            var bot = CreatePanel("FilmLetterboxBottom", root, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 0), new Color(0.01f, 0.01f, 0.02f, 1f), false);
            var botImg = bot.GetComponent<Image>();
            if (botImg != null) botImg.raycastTarget = false;
            var botTrim = CreatePanel("BotGoldTrim", bot, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 2), new Color(0.86f, 0.72f, 0.36f, 0.65f), false);
            botTrim.GetComponent<Image>().raycastTarget = false;
            _filmBottomBar = bot;
            _filmBottomBar.gameObject.SetActive(false);
        }

        private void BuildStageEndingOverlay(Transform root)
        {
            var bg = CreatePanel("StageEndingOverlay", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.025f, 0.06f, 0.96f), false);
            bg.offsetMin = Vector2.zero;
            bg.offsetMax = Vector2.zero;
            _endingRoot = bg.gameObject;

            var card = CreatePanel("EndingCard", bg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960, 440), ColPanelBg, true);

            _endingTitleText = CreateText("EndingTitle", card, new Vector2(40, -64), new Vector2(880, 92), 64, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
            _endingTitleText.text = "游戏通关";

            _endingSubText = CreateText("EndingSub", card, new Vector2(60, -178), new Vector2(840, 110), 26, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            _endingSubText.lineSpacing = 1.4f;
            _endingSubText.text = "七彩宝石重归天空，彩虹城堡再度守护亚辛大陆。\n感谢游玩《彩虹城堡1 · 七彩宝石篇》HD-2D 重制版！";

            var retBtn = CreateButton("BtnEndingReturn", card, "✦ 返回标题画面 (Enter / Space)", TriggerEndingReturn, new Color(0.18f, 0.36f, 0.62f, 0.96f));
            var rRt = retBtn.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0);
            rRt.anchorMax = new Vector2(0.5f, 0);
            rRt.pivot = new Vector2(0.5f, 0);
            rRt.anchoredPosition = new Vector2(0, 48);
            rRt.sizeDelta = new Vector2(420, 62);

            _endingRoot.SetActive(false);
        }

        private void BuildTopLeftLocationRibbon(Transform root)
        {
            var panel = CreatePanel("LocationRibbon", root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -22), new Vector2(608, 86), Color.white, true);
            _locationRibbonRoot = panel.gameObject;
            if (JRPGUiArt.RainbowCrest != null)
            {
                var crestGo = new GameObject("RainbowCrest");
                crestGo.transform.SetParent(panel, false);
                var cRt = crestGo.AddComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0, 0.5f);
                cRt.anchorMax = new Vector2(0, 0.5f);
                cRt.pivot = new Vector2(0, 0.5f);
                cRt.anchoredPosition = new Vector2(18, 0);
                cRt.sizeDelta = new Vector2(46, 46);
                var cImg = crestGo.AddComponent<Image>();
                cImg.sprite = JRPGUiArt.RainbowCrest;
                cImg.preserveAspect = true;
            }

            _locationText = CreateText("LocationText", panel.transform, new Vector2(74, -10), new Vector2(514, 36), 21, FontStyle.Normal, new Color(1f, 0.95f, 0.74f), TextAnchor.MiddleLeft);
            _locationText.resizeTextForBestFit = true;
            _locationText.resizeTextMinSize = 13;
            _locationText.resizeTextMaxSize = 21;
            _locationText.lineSpacing = 1.0f;
            _locationText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _locationText.verticalOverflow = VerticalWrapMode.Truncate;
            _goldText = CreateText("GoldText", panel.transform, new Vector2(74, -48), new Vector2(214, 28), 18, FontStyle.Normal, ColGold, TextAnchor.MiddleLeft);
            _goldText.verticalOverflow = VerticalWrapMode.Overflow;
            _sprintBadge = CreateText("SprintBadge", panel.transform, new Vector2(292, -48), new Vector2(294, 28), 16, FontStyle.Normal, ColTextSub, TextAnchor.MiddleRight);
            _sprintBadge.verticalOverflow = VerticalWrapMode.Overflow;
            _sprintBadge.text = "Shift 疾跑 · 滚轮缩放";
        }

        private void BuildTopRightMinimapAndToolbar(Transform root)
        {
            // Quick Action Bar (slim Royal Sapphire pill toolbar cleanly left of octagonal minimap!)
            var bar = CreatePanel("QuickToolbar", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-264, -30), new Vector2(648, 54), Color.white, true);
            _quickToolbarRoot = bar.gameObject;
            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 9, 9);
            hlg.spacing = 8;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;

            CreateButton("BtnBattle", bar.transform, "◆ 战斗", () => OnQuickBattleClicked?.Invoke(), new Color(0.62f, 0.16f, 0.24f, 0.95f));
            CreateButton("BtnMenu", bar.transform, "◆ 队伍", TogglePauseMenu, ColPanelBg);
            CreateButton("BtnWarp", bar.transform, "◆ 切图", ToggleSceneJumpPopup, ColPanelBg);
            CreateButton("BtnTouch", bar.transform, "◆ 摇杆", ToggleTouchControls, ColPanelBg);
            var hdBarBtn = CreateButton("BtnHdMode", bar.transform, "✦ 高清", ToggleHdAssetMode, new Color(0.16f, 0.42f, 0.48f, 0.96f));
            _hdToggleBarLabel = hdBarBtn.GetComponentInChildren<Text>();
            var audioBarBtn = CreateButton("BtnAudioMute", bar.transform, "♪ 音效", ToggleAudioMute, new Color(0.18f, 0.34f, 0.56f, 0.95f));
            _audioToggleBarLabel = audioBarBtn.GetComponentInChildren<Text>();
            RefreshHdModeLabels();
            RefreshAudioMuteLabels();

            // Scene Jump Mini Popup (Prologue & Chapter 1 key landmarks)
            var popup = CreatePanel("SceneJumpPopup", root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-264, -92), new Vector2(280, 420), Color.white, true);
            var vlg = popup.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 6;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            CreateButton("JumpSC1001", popup.transform, "SC1001 · 萨班帝都(序章)", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1001, -1, -1); }, ColNavyBg);
            CreateButton("JumpSC1003", popup.transform, "SC1003 · 彩虹城堡", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1003, 20, 24); }, ColNavyBg);
            CreateButton("JumpSC1006", popup.transform, "SC1006 · 东亚北部大地图", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1006, 22, 10); }, ColNavyBg);
            CreateButton("JumpSC1007", popup.transform, "SC1007 · 亚古太村（猎人切亚）", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1007, 15, 16); }, ColNavyBg);
            CreateButton("JumpSC1008", popup.transform, "SC1008 · 迷雾森林", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1008, -1, -1); }, ColNavyBg);
            CreateButton("JumpSC1012", popup.transform, "SC1012 · 太和古城", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1012, -1, -1); }, ColNavyBg);
            CreateButton("JumpSC1013", popup.transform, "SC1013 · 金雷克村(雷曼)", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1013, -1, -1); }, ColNavyBg);
            CreateButton("JumpSC1016", popup.transform, "SC1016 · 强盗高塔顶(扎鲁)", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1016, -1, -1); }, ColNavyBg);
            CreateButton("JumpSC1019", popup.transform, "SC1019 · 布兰卡村", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1019, -1, -1); }, ColNavyBg);
            CreateButton("JumpSC1020", popup.transform, "SC1020 · 精灵村(艾亚)", () => { popup.gameObject.SetActive(false); OnQuickJumpSceneClicked?.Invoke(1020, -1, -1); }, ColNavyBg);
            popup.gameObject.SetActive(false);
            _sceneJumpPopup = popup.gameObject;

            // Pure Ornate Octagonal Masked Minimap (NO square box behind it — exact Concept 2!)
            var mmContainer = new GameObject("MinimapOctagonRoot");
            mmContainer.transform.SetParent(root, false);
            _minimapBox = mmContainer.AddComponent<RectTransform>();
            _minimapBox.anchorMin = new Vector2(1, 1);
            _minimapBox.anchorMax = new Vector2(1, 1);
            _minimapBox.pivot = new Vector2(1, 1);
            _minimapBox.anchoredPosition = new Vector2(-24, -20);
            _minimapBox.sizeDelta = new Vector2(220, 220);

            var maskGo = new GameObject("MinimapOctagonMask");
            maskGo.transform.SetParent(_minimapBox, false);
            var maskRt = maskGo.AddComponent<RectTransform>();
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = new Vector2(10, 10);
            maskRt.offsetMax = new Vector2(-10, -10);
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
            imgRt.anchoredPosition = Vector2.zero;
            imgRt.sizeDelta = new Vector2(200, 200);
            _minimapImg = imgGo.AddComponent<RawImage>();

            var ovGo = new GameObject("MinimapMarkers");
            ovGo.transform.SetParent(imgGo.transform, false);
            _minimapOverlay = ovGo.AddComponent<RectTransform>();
            _minimapOverlay.anchorMin = Vector2.zero;
            _minimapOverlay.anchorMax = Vector2.one;
            _minimapOverlay.offsetMin = Vector2.zero;
            _minimapOverlay.offsetMax = Vector2.zero;

            var pDotGo = new GameObject("PlayerDot");
            pDotGo.transform.SetParent(_minimapOverlay, false);
            _playerDot = pDotGo.AddComponent<RectTransform>();
            _playerDot.sizeDelta = new Vector2(10, 10);
            _playerDot.anchorMin = new Vector2(0, 1);
            _playerDot.anchorMax = new Vector2(0, 1);
            var pImg = pDotGo.AddComponent<Image>();
            pImg.color = new Color(0.20f, 1f, 0.45f, 1f);
            var pOut = pDotGo.AddComponent<Outline>();
            pOut.effectColor = Color.black;

            // Ornate Octagonal Silver-Gold Minimap Bezel directly framing the masked octagon
            if (JRPGUiArt.MinimapFrame != null)
            {
                var bezelGo = new GameObject("MinimapOctagonBezel");
                bezelGo.transform.SetParent(_minimapBox, false);
                var bRt = bezelGo.AddComponent<RectTransform>();
                bRt.anchorMin = Vector2.zero;
                bRt.anchorMax = Vector2.one;
                bRt.offsetMin = Vector2.zero;
                bRt.offsetMax = Vector2.zero;
                var bImg = bezelGo.AddComponent<Image>();
                bImg.sprite = JRPGUiArt.MinimapFrame;
                bImg.raycastTarget = false;
            }
        }

        private void BuildBottomLeftPartyHud(Transform root)
        {
            var go = new GameObject("PartyStatusStrip");
            go.transform.SetParent(root, false);
            _partyStripRoot = go.AddComponent<RectTransform>();
            _partyStripRoot.anchorMin = new Vector2(0, 0);
            _partyStripRoot.anchorMax = new Vector2(0, 0);
            _partyStripRoot.pivot = new Vector2(0, 0);
            _partyStripRoot.anchoredPosition = new Vector2(26, 24);
            _partyStripRoot.sizeDelta = new Vector2(1160, 104);

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12;
            hlg.childAlignment = TextAnchor.LowerLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
        }

        private void BuildDialoguePanel(Transform root)
        {
            var dlg = CreatePanel("AVG_DialoguePanel", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 32), new Vector2(1260, 250), ColPanelBg, true);
            _dialogueRoot = dlg.gameObject;

            // Click anywhere on dialogue box to skip typewriter / advance
            var clickBtn = dlg.gameObject.AddComponent<Button>();
            clickBtn.transition = Selectable.Transition.None;
            clickBtn.onClick.AddListener(HandleDialogueBoxClick);

            // Floating Speaker Nameplate on top-left (shifts right when HD pop-out bust portrait is active)
            var np = CreatePanel("Nameplate", dlg, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(24, -4), new Vector2(260, 48), new Color(0.14f, 0.19f, 0.36f, 0.98f), true);
            _dlgNameplateRt = np;
            _dlgNameText = CreateText("SpeakerName", np, new Vector2(14, -4), new Vector2(232, 40), 25, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);

            // Left Speaker Pixel Portrait Frame (used in Retro F8 mode or fallback without HD bust)
            var portFrame = CreatePanel("PortraitFrame", dlg, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(150, 186), ColNavyBg, true);
            _dlgPortraitFrame = portFrame.gameObject;
            var portGo = new GameObject("PortraitRaw");
            portGo.transform.SetParent(portFrame, false);
            var portRt = portGo.AddComponent<RectTransform>();
            portRt.anchorMin = new Vector2(0.5f, 0.5f);
            portRt.anchorMax = new Vector2(0.5f, 0.5f);
            portRt.sizeDelta = new Vector2(108, 162);
            _dlgPortrait = portGo.AddComponent<RawImage>();

            // Sword-of-Convallaria style HD-2D transparent half-body bust rising above the left edge of the dialogue box
            var bustGo = new GameObject("PortraitBustHD");
            bustGo.transform.SetParent(dlg, false);
            var bustRt = bustGo.AddComponent<RectTransform>();
            bustRt.anchorMin = new Vector2(0, 0);
            bustRt.anchorMax = new Vector2(0, 0);
            bustRt.pivot = new Vector2(0, 0);
            bustRt.anchoredPosition = new Vector2(-8, 6);
            bustRt.sizeDelta = new Vector2(356, 356);
            _dlgBustPortrait = bustGo.AddComponent<RawImage>();
            _dlgBustPortrait.raycastTarget = false;
            bustGo.SetActive(false);

            // Body Text
            _dlgBodyText = CreateText("BodyText", dlg, new Vector2(204, -26), new Vector2(1020, 152), 28, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            _dlgBodyRt = _dlgBodyText.rectTransform;
            _dlgBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _dlgBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _dlgBodyText.lineSpacing = 1.25f;

            // Continue Hint bottom-right
            _dlgContinueHint = CreateText("ContinueHint", dlg, new Vector2(960, -206), new Vector2(276, 34), 20, FontStyle.Bold, ColGold, TextAnchor.MiddleRight);
            _dlgContinueHint.text = "▼ 点击 / Space 继续";

            // Choice Buttons container
            var chGo = new GameObject("ChoiceRow");
            chGo.transform.SetParent(dlg, false);
            _dlgChoicesRoot = chGo.AddComponent<RectTransform>();
            _dlgChoicesRoot.anchorMin = new Vector2(0, 0);
            _dlgChoicesRoot.anchorMax = new Vector2(1, 0);
            _dlgChoicesRoot.pivot = new Vector2(0, 0);
            _dlgChoicesRoot.offsetMin = new Vector2(204, 18);
            _dlgChoicesRoot.offsetMax = new Vector2(-36, 74);
            var hlg = chGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;

            _dialogueRoot.SetActive(false);
        }

        private void BuildTouchControls(Transform root)
        {
            var ov = new GameObject("MobileTouchControls");
            ov.transform.SetParent(root, false);
            var ovRt = ov.AddComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero;
            ovRt.offsetMax = Vector2.zero;
            _touchOverlay = ov;

            // Left-bottom Virtual Joystick (above party bar)
            var joyBg = CreatePanel("JoystickBg", ov.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(158, 250), new Vector2(190, 190), new Color(0.08f, 0.11f, 0.22f, 0.55f), true);
            var handle = CreatePanel("JoystickHandle", joyBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78, 78), new Color(0.95f, 0.80f, 0.36f, 0.82f), false);

            Joystick = joyBg.gameObject.AddComponent<VirtualJoystick>();
            Joystick.Background = joyBg;
            Joystick.Handle = handle;
            Joystick.MaxRadius = 64f;

            // Right-bottom Touch Action Buttons
            var actBtn = CreateButton("TouchInteract", ov.transform, "◆\n对话", () => OnTouchInteractClicked?.Invoke(), new Color(0.16f, 0.45f, 0.72f, 0.88f));
            var actRt = actBtn.GetComponent<RectTransform>();
            actRt.anchorMin = new Vector2(1, 0);
            actRt.anchorMax = new Vector2(1, 0);
            actRt.pivot = new Vector2(0.5f, 0.5f);
            actRt.anchoredPosition = new Vector2(-130, 150);
            actRt.sizeDelta = new Vector2(126, 126);

            var sprBtn = CreateButton("TouchSprint", ov.transform, "疾跑: 关", () =>
            {
                TouchSprintActive = !TouchSprintActive;
                if (_touchSprintLabel != null) _touchSprintLabel.text = TouchSprintActive ? "疾跑: 开" : "疾跑: 关";
            }, new Color(0.14f, 0.20f, 0.34f, 0.88f));
            var sprRt = sprBtn.GetComponent<RectTransform>();
            sprRt.anchorMin = new Vector2(1, 0);
            sprRt.anchorMax = new Vector2(1, 0);
            sprRt.pivot = new Vector2(0.5f, 0.5f);
            sprRt.anchoredPosition = new Vector2(-280, 125);
            sprRt.sizeDelta = new Vector2(138, 72);
            _touchSprintLabel = sprBtn.GetComponentInChildren<Text>();

            var ovBtn = CreateButton("TouchOverview", ov.transform, "俯视镜头", () => OnToggleOverviewClicked?.Invoke(), new Color(0.16f, 0.34f, 0.56f, 0.88f));
            var oRt = ovBtn.GetComponent<RectTransform>();
            oRt.anchorMin = new Vector2(1, 0);
            oRt.anchorMax = new Vector2(1, 0);
            oRt.pivot = new Vector2(1, 0);
            oRt.anchoredPosition = new Vector2(-216, 174);
            oRt.sizeDelta = new Vector2(124, 58);

            // Auto-enable on mobile; hidden by default on desktop until toggled with 📱 button
            _touchOverlay.SetActive(Application.isMobilePlatform);
        }

        private void BuildPauseOverlay(Transform root)
        {
            var backdrop = CreatePanel("PauseMenuBackdrop", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.08f, 0.78f), false);
            backdrop.offsetMin = Vector2.zero;
            backdrop.offsetMax = Vector2.zero;
            _pausePanel = backdrop.gameObject;

            var card = CreatePanel("PauseCard", backdrop, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 720), ColPanelBg, true);
            var title = CreateText("PauseTitle", card, new Vector2(30, -18), new Vector2(700, 48), 32, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
            title.text = "✦ 彩虹城堡 · 队伍状态 / 七彩宝石 / 背包";

            var hdPauseBtn = CreateButton("BtnHdModePause", card, "✦ 画质：HD-2D 高清 (F8)", ToggleHdAssetMode, new Color(0.16f, 0.42f, 0.48f, 0.96f));
            var hRt = hdPauseBtn.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(1, 1);
            hRt.anchorMax = new Vector2(1, 1);
            hRt.pivot = new Vector2(1, 1);
            hRt.anchoredPosition = new Vector2(-408, -22);
            hRt.sizeDelta = new Vector2(256, 46);
            _hdTogglePauseLabel = hdPauseBtn.GetComponentInChildren<Text>();
            RefreshHdModeLabels();

            var audioPauseBtn = CreateButton("BtnAudioPause", card, "♪ 音频：开 (F9)", ToggleAudioMute, new Color(0.18f, 0.34f, 0.56f, 0.96f));
            var aRt = audioPauseBtn.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(1, 1);
            aRt.anchorMax = new Vector2(1, 1);
            aRt.pivot = new Vector2(1, 1);
            aRt.anchoredPosition = new Vector2(-202, -22);
            aRt.sizeDelta = new Vector2(194, 46);
            _audioTogglePauseLabel = audioPauseBtn.GetComponentInChildren<Text>();
            RefreshAudioMuteLabels();

            var closeBtn = CreateButton("BtnClosePause", card, "✕ 关闭 (Esc)", TogglePauseMenu, new Color(0.52f, 0.16f, 0.24f, 0.95f));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1, 1);
            cRt.anchorMax = new Vector2(1, 1);
            cRt.pivot = new Vector2(1, 1);
            cRt.anchoredPosition = new Vector2(-24, -22);
            cRt.sizeDelta = new Vector2(168, 46);

            _pauseGemsText = CreateText("GemsText", card, new Vector2(30, -82), new Vector2(1120, 56), 22, FontStyle.Bold, new Color(0.98f, 0.92f, 0.68f), TextAnchor.MiddleLeft);
            _pausePartyText = CreateText("PartyDetailText", card, new Vector2(30, -156), new Vector2(540, 520), 22, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
            _pausePartyText.lineSpacing = 1.35f;
            _pauseInvText = CreateText("InvDetailText", card, new Vector2(600, -156), new Vector2(540, 520), 22, FontStyle.Normal, ColTextSub, TextAnchor.UpperLeft);
            _pauseInvText.lineSpacing = 1.35f;

            _pausePanel.SetActive(false);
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
            if (_audioToggleBarLabel != null)
                _audioToggleBarLabel.text = muted ? "✕ 静音" : "♪ 音效";
            if (_audioTogglePauseLabel != null)
                _audioTogglePauseLabel.text = muted ? "✕ 音频：静音 (F9)" : "♪ 音频：开 (F9)";
        }

        private void RefreshHdModeLabels()
        {
            bool hd = RainbowEngine.Unity.HD2D.HD2DSpriteSource.UseHDAssets;
            if (_hdToggleBarLabel != null)
                _hdToggleBarLabel.text = hd ? "✦ 高清" : "▣ 复古";
            if (_hdTogglePauseLabel != null)
                _hdTogglePauseLabel.text = hd ? "✦ 画质：HD-2D 高清 (F8)" : "▣ 画质：2006 原汁原味 (F8)";
        }

        public void SetFilmBars(bool active)
        {
            if (_filmBarsActive == active) return;
            _filmBarsActive = active;

            if (active)
            {
                _minimapVisibleBeforeFilm = _minimapBox != null && _minimapBox.gameObject.activeSelf;
                _touchVisibleBeforeFilm = _touchOverlay != null && _touchOverlay.activeSelf;
                if (_locationRibbonRoot != null) _locationRibbonRoot.SetActive(false);
                if (_quickToolbarRoot != null) _quickToolbarRoot.SetActive(false);
                if (_sceneJumpPopup != null) _sceneJumpPopup.SetActive(false);
                if (_minimapBox != null) _minimapBox.gameObject.SetActive(false);
                if (_touchOverlay != null) _touchOverlay.SetActive(false);
            }
            else
            {
                if (_locationRibbonRoot != null) _locationRibbonRoot.SetActive(true);
                if (_quickToolbarRoot != null) _quickToolbarRoot.SetActive(true);
                if (_minimapBox != null) _minimapBox.gameObject.SetActive(_minimapVisibleBeforeFilm);
                if (_touchOverlay != null) _touchOverlay.SetActive(_touchVisibleBeforeFilm);
            }
            SyncPartyStripVisibility();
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
                _endingTitleText.text = isVictory ? "游戏通关" : "游戏结束";
                _endingTitleText.color = isVictory ? ColGold : new Color(0.95f, 0.36f, 0.38f);
            }
            if (_endingSubText != null)
            {
                _endingSubText.text = isVictory
                    ? "七彩宝石重归天空，彩虹城堡再度守护亚辛大陆。\n感谢游玩《彩虹城堡1 · 七彩宝石篇》HD-2D 重制版！"
                    : "冒险队伍已全员倒下……\n整顿旗鼓，再度踏上寻回七彩宝石的征程吧。";
            }
            _endingRoot.SetActive(true);
        }

        public void HideStageEnding()
        {
            if (_endingRoot != null) _endingRoot.SetActive(false);
            _onEndingReturnCallback = null;
        }

        public void TriggerEndingReturn()
        {
            var cb = _onEndingReturnCallback;
            HideStageEnding();
            cb?.Invoke();
        }

        private void SyncPartyStripVisibility()
        {
            if (_partyStripRoot == null) return;
            bool shouldShow = !IsDialogueVisible && !_filmBarsActive;
            if (_partyStripRoot.gameObject.activeSelf != shouldShow)
                _partyStripRoot.gameObject.SetActive(shouldShow);
        }

        private void Update()
        {
            SyncPartyStripVisibility();
            float targetFilm = _filmBarsActive ? 1f : 0f;
            if (!Mathf.Approximately(_filmBarProgress, targetFilm))
            {
                _filmBarProgress = Mathf.MoveTowards(_filmBarProgress, targetFilm, Time.unscaledDeltaTime * 4.2f);
                float h = Mathf.SmoothStep(0f, FilmBarTargetHeight, _filmBarProgress);
                bool showBars = _filmBarProgress > 0.005f;
                if (_filmTopBar != null)
                {
                    _filmTopBar.gameObject.SetActive(showBars);
                    _filmTopBar.sizeDelta = new Vector2(0f, h);
                }
                if (_filmBottomBar != null)
                {
                    _filmBottomBar.gameObject.SetActive(showBars);
                    _filmBottomBar.sizeDelta = new Vector2(0f, h);
                }
            }

            if (IsDialogueVisible && !_typewriterDone)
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
                _locationText.text = _scene != null ? $"✦ SC{_scene.Id} · {_scene.Name}" : "✦ 彩虹城堡";
            }
            if (_goldText != null)
            {
                _goldText.text = $"银币：{_state?.Gold ?? 0} G";
            }
            if (_sprintBadge != null)
            {
                _sprintBadge.text = isSprinting ? "▶ 疾跑加速中" : "Shift 疾跑 · 滚轮缩放";
                _sprintBadge.color = isSprinting ? new Color(1f, 0.88f, 0.35f) : new Color(0.55f, 0.85f, 0.72f);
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
            if (_minimapBox != null) _minimapBox.gameObject.SetActive(!_minimapBox.gameObject.activeSelf);
        }

        public void ToggleTouchControls()
        {
            if (_touchOverlay != null) _touchOverlay.SetActive(!_touchOverlay.activeSelf);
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
                return;
            }
            if (_pausePanel == null) return;
            bool next = !_pausePanel.activeSelf;
            _pausePanel.SetActive(next);
            if (next) RefreshPauseContent();
        }

        public void RefreshPartyHud()
        {
            if (_partyStripRoot == null || _state == null) return;
            foreach (var old in _partyCardPool) Destroy(old);
            _partyCardPool.Clear();

            foreach (var member in _state.Party)
            {
                var card = CreatePanel($"Party_{member.ActorId}", _partyStripRoot, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(268, 100), ColNavyBg, true);
                _partyCardPool.Add(card.gameObject);

                var actorDef = _db?.GetActor(member.ActorId);
                int spId = actorDef != null && actorDef.SpriteId > 0
                    ? actorDef.SpriteId
                    : (member.ActorId <= 5 ? member.ActorId : 1);
                var hdPort = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadPortrait(spId);

                if (hdPort != null)
                {
                    var bezel = CreatePanel("AvatarFrame", card, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(64, 64), ColNavyBg, true);
                    var avGo = new GameObject("Avatar");
                    avGo.transform.SetParent(bezel, false);
                    var avRt = avGo.AddComponent<RectTransform>();
                    avRt.anchorMin = Vector2.zero;
                    avRt.anchorMax = Vector2.one;
                    avRt.offsetMin = new Vector2(4, 4);
                    avRt.offsetMax = new Vector2(-4, -4);
                    var raw = avGo.AddComponent<RawImage>();
                    raw.texture = hdPort;
                    raw.uvRect = new Rect(0.18f, 0.36f, 0.64f, 0.64f);
                    raw.color = Color.white;
                    raw.raycastTarget = false;
                }
                else
                {
                    // Classic Retro standing sprite avatar
                    var avGo = new GameObject("Avatar");
                    avGo.transform.SetParent(card, false);
                    var avRt = avGo.AddComponent<RectTransform>();
                    avRt.anchorMin = new Vector2(0, 0.5f);
                    avRt.anchorMax = new Vector2(0, 0.5f);
                    avRt.pivot = new Vector2(0, 0.5f);
                    avRt.anchoredPosition = new Vector2(10, 0);
                    avRt.sizeDelta = new Vector2(50, 74);
                    var raw = avGo.AddComponent<RawImage>();
                    ApplyFrontStandingSprite(raw, spId);
                }

                float textLeft = hdPort != null ? 82f : 70f;
                float nameW = hdPort != null ? 176f : 188f;
                float barW = hdPort != null ? 172f : 184f;

                var nm = CreateText("Name", card, new Vector2(textLeft, -7), new Vector2(nameW, 32), 18, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
                nm.resizeTextForBestFit = true;
                nm.resizeTextMinSize = 13;
                nm.resizeTextMaxSize = 18;
                nm.verticalOverflow = VerticalWrapMode.Overflow;
                nm.text = $"{member.Name}  Lv.{member.Level}";

                CreateMiniBar(card, new Vector2(textLeft, -42), new Vector2(barW, 21), member.CurrentHp, member.MaxHp, ColHp, $"HP {member.CurrentHp}/{member.MaxHp}");
                CreateMiniBar(card, new Vector2(textLeft, -68), new Vector2(barW, 19), member.CurrentMp, Mathf.Max(1, member.MaxMp), ColMp, $"MP {member.CurrentMp}/{member.MaxMp}");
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
                // Boss / Demon Lord speakers (negative id encodes -fighterImgId -> HD/portrait/boss_{id})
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
                _dlgBustPortrait.uvRect = new Rect(0f, 0f, 1f, 1f);
                _dlgBustPortrait.color = Color.white;
                _dlgBustPortrait.gameObject.SetActive(true);
                if (_dlgPortraitFrame != null) _dlgPortraitFrame.SetActive(false);
                if (_dlgNameplateRt != null) _dlgNameplateRt.anchoredPosition = new Vector2(358, -4);
                if (_dlgBodyRt != null)
                {
                    _dlgBodyRt.anchoredPosition = new Vector2(358, -26);
                    _dlgBodyRt.sizeDelta = new Vector2(866, 152);
                }
                if (_dlgChoicesRoot != null)
                {
                    _dlgChoicesRoot.offsetMin = new Vector2(358, 18);
                }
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
            if (_dlgNameplateRt != null) _dlgNameplateRt.anchoredPosition = new Vector2(24, -4);
            if (_dlgBodyRt != null)
            {
                _dlgBodyRt.anchoredPosition = hasRetroPortrait ? new Vector2(204, -26) : new Vector2(40, -26);
                _dlgBodyRt.sizeDelta = hasRetroPortrait ? new Vector2(1020, 152) : new Vector2(1184, 152);
            }
            if (_dlgChoicesRoot != null)
            {
                _dlgChoicesRoot.offsetMin = hasRetroPortrait ? new Vector2(204, 18) : new Vector2(40, 18);
            }
        }

        public void ShowDialogue(ScriptYield yieldData, SceneDef scene)
        {
            if (_dialogueRoot == null || yieldData == null) return;
            _dialogueRoot.SetActive(true);
            SyncPartyStripVisibility();

            bool isNarrator = yieldData.Kind == ScriptYieldKind.Info
                || string.IsNullOrEmpty(yieldData.SpeakerName)
                || yieldData.SpeakerName == "旁白";
            string speaker = isNarrator ? "旁白" : yieldData.SpeakerName;
            string displayBody = RainbowBlackNarrationOverlay.CleanMarkup(yieldData.Text);

            // Resolve speaker sprite portrait (narrator / info lines must not borrow hero portrait,
            // unless the original script uses an explicit "\b<HeroName>：\c..." prefix like SC104's "阿达：阿达领命。")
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
                spId = _state.Party.Count > 0 ? Mathf.Clamp(_state.Party[0].ActorId, 1, 5) : 1;
            }
            else if (yieldData.SpeakerId > 0 && scene?.Npcs != null)
            {
                var npc = scene.Npcs.Find(n => n.Id == yieldData.SpeakerId);
                if (npc != null)
                {
                    spId = npc.SpriteId;
                    // Invisible counter trigger (spriteId == 24): borrow the visible shopkeeper NPC standing right behind the counter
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
            _dlgNameText.text = speaker;
            ApplyDialoguePortraitLayout(spId);

            _fullDialogueText = displayBody;
            _typewriterElapsed = 0f;
            _typewriterDone = false;
            _dlgBodyText.text = "";

            // Clear previous choice buttons
            for (int i = _dlgChoicesRoot.childCount - 1; i >= 0; i--)
                Destroy(_dlgChoicesRoot.GetChild(i).gameObject);

            bool hasChoices = yieldData.Kind == ScriptYieldKind.Choose && yieldData.ChoiceOptions != null && yieldData.ChoiceOptions.Length > 0;
            _dlgContinueHint.gameObject.SetActive(!hasChoices);
            if (hasChoices)
            {
                _dlgBodyText.text = _fullDialogueText;
                _typewriterDone = true;
                for (int i = 0; i < yieldData.ChoiceOptions.Length; i++)
                {
                    int idx = i;
                    var btn = CreateButton($"Choice_{i}", _dlgChoicesRoot, $"▸ {yieldData.ChoiceOptions[i]}", () => OnChoiceSelected?.Invoke(idx), new Color(0.16f, 0.25f, 0.48f, 0.96f));
                    btn.GetComponent<RectTransform>().sizeDelta = new Vector2(210, 48);
                }
            }
        }

        public void HideDialogue()
        {
            if (_dialogueRoot != null) _dialogueRoot.SetActive(false);
            SyncPartyStripVisibility();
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
            if (TryCompleteTypewriterOrAdvance()) return;
            OnAdvanceDialogueClicked?.Invoke();
        }

        private void RefreshPauseContent()
        {
            if (_state == null || _db == null) return;

            var gemStrs = SevenGems.Select(g =>
            {
                bool owned = _state.GetItemCount(g.id) > 0;
                return owned ? $"◆{g.name}" : $"◇{g.name}";
            });
            _pauseGemsText.text = "七彩宝石收集：" + string.Join("   ", gemStrs);

            var partyLines = new List<string> { "【当前出战队伍】" };
            foreach (var m in _state.Party)
            {
                var skillNames = m.KnownSkills.Select(sid => _db.GetItem(sid)?.Name).Where(n => !string.IsNullOrEmpty(n)).Take(4);
                string skStr = skillNames.Any() ? string.Join(" / ", skillNames) : "无";
                partyLines.Add($"• {m.Name} (Lv.{m.Level})\n   HP {m.CurrentHp}/{m.MaxHp}  MP {m.CurrentMp}/{m.MaxMp}\n   ATK {m.Atk} · DEF {m.Def} · SPD {m.Spd}\n   技能：{skStr}");
            }
            _pausePartyText.text = string.Join("\n\n", partyLines);

            var invLines = new List<string> { $"【持有道具与贵重品】（银币：{_state.Gold} G）" };
            if (_state.Inventory.Count == 0)
            {
                invLines.Add("（背包暂空——可在城镇商店购置装备或探索宝箱获得）");
            }
            else
            {
                foreach (var kv in _state.Inventory.Take(14))
                {
                    var it = _db.GetItem(kv.Key);
                    invLines.Add($"• {(it != null ? it.Name : $"道具#{kv.Key}")} × {kv.Value}");
                }
            }
            _pauseInvText.text = string.Join("\n", invLines);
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
            Color road = new Color(0.36f, 0.43f, 0.56f, 0.94f);
            Color wall = new Color(0.10f, 0.13f, 0.22f, 0.96f);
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
                        AddMinimapDot(c.X, c.Y, sz, new Color(0.24f, 0.90f, 1f, 1f), 7f);
                    }
                }
            }
            if (_scene?.Npcs != null)
            {
                foreach (var n in _scene.Npcs)
                {
                    if (n.SpriteId <= 0) continue;
                    AddMinimapDot(n.X, n.Y, sz, ColGold, 5f);
                }
            }
            _playerDot.SetAsLastSibling();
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
            // Walking sheet: HD remaster when published, else the original; frame grid follows the original.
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
            // Row 2 from top is Front/Down for 4-row character sheets; row 0 for 1-row sheets
            int rowFromTop = rows >= 3 ? 2 : 0;
            int idleCol = walk.IdleCol;
            float uW = 1f / cols;
            float vH = 1f / rows;
            float uX = idleCol * uW;
            float vY = 1f - (rowFromTop + 1) * vH;
            target.texture = tex;
            target.uvRect = new Rect(uX, vY, uW, vH);
            target.color = Color.white;
        }

        private void CreateMiniBar(Transform parent, Vector2 pos, Vector2 size, int cur, int max, Color fillCol, string label)
        {
            bool isHp = label != null && label.StartsWith("HP");
            var bgGo = new GameObject("BarBg");
            bgGo.transform.SetParent(parent, false);
            var bg = bgGo.AddComponent<RectTransform>();
            bg.anchorMin = new Vector2(0, 1);
            bg.anchorMax = new Vector2(0, 1);
            bg.pivot = new Vector2(0, 1);
            bg.anchoredPosition = pos;
            bg.sizeDelta = size;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = JRPGUiArt.BarTrack;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = isHp ? JRPGUiArt.ClassicHpTrack : JRPGUiArt.ClassicMpTrack;

            float ratio = max > 0 ? Mathf.Clamp01((float)cur / max) : 0f;
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(bg, false);
            var fill = fillGo.AddComponent<RectTransform>();
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(ratio, 1f);
            fill.offsetMin = new Vector2(1, 1);
            fill.offsetMax = new Vector2(-1, -1);
            var fImg = fillGo.AddComponent<Image>();
            fImg.sprite = JRPGUiArt.BarFill;
            fImg.type = Image.Type.Sliced;
            fImg.color = fillCol;

            var txt = CreateText("Lbl", bg, Vector2.zero, size, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            var ol = txt.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.04f, 0.04f, 0.08f, 0.96f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
            txt.text = label;
        }

        private RectTransform CreatePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool goldBorder)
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
            if (goldBorder)
            {
                img.sprite = JRPGUiArt.PanelFrame;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.0f;
                img.color = Color.white;
            }
            else
            {
                img.color = color;
            }
            return rt;
        }

        private Text CreateText(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = UiFont;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.7f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private Button CreateButton(string name, Transform parent, string label, Action onClick, Color bgCol)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            img.color = bgCol;
            var ol = go.AddComponent<Outline>();
            ol.effectColor = ColGoldSoft;
            ol.effectDistance = new Vector2(1.5f, -1.5f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var tGo = new GameObject("Label");
            tGo.transform.SetParent(go.transform, false);
            var tRt = tGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(4, 3);
            tRt.offsetMax = new Vector2(-4, -1);
            var t = tGo.AddComponent<Text>();
            t.font = UiFont;
            t.fontSize = 18;
            t.fontStyle = FontStyle.Normal;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 13;
            t.resizeTextMaxSize = 18;
            t.color = Color.white;
            t.alignment = TextAnchor.MiddleCenter;
            t.text = label;
            var sh = tGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
            return btn;
        }
    }
}
