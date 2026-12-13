using RainbowEngine.Core.Combat;
using RainbowEngine.Unity.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Issue #51 Epic Boss Cinema HUD Extension (partial HD2DBattleHud):
    /// 1. Borderless Cinema Letterbox & Editorial Title Plate for Boss Intro Showcase (skippable)
    /// 2. Top-Center Borderless Boss Vital Header (84px lossless 512 portrait Diamond Medallion + sculpted crimson/gold
    ///    dual-layer HP bar + 50%/25% phase notches + Cinzel readout + icon-first Elemental Telegraph Seal + etched Buffs)
    /// 3. Borderless Phase Evolution Quote Strip (50% / 25% HP lore-faithful short battle cry)
    /// 4. Sleek 0.18x Slow-Mo Finisher Letterbox framing
    /// </summary>
    public sealed partial class HD2DBattleHud
    {
        // Cinema Letterbox Bars (Intro Showcase & 0.18x Finisher)
        private RectTransform _cinemaLetterboxTop;
        private RectTransform _cinemaLetterboxBot;
        private float _cinemaBarHeightCur;
        private float _cinemaBarHeightTarget;

        // Boss Intro Editorial Title Plate (Zero closed boxes!)
        private GameObject _bossIntroRoot;
        private CanvasGroup _bossIntroCg;
        private Text _bossIntroEpithetText;
        private Text _bossIntroNameText;
        private RectTransform _bossIntroRuleRect;
        private Image _bossIntroRuleImg;
        private Image _bossIntroStarImg;
        private Text _bossIntroSkipHint;
        private bool _bossIntroVisible;
        private float _bossIntroElapsed;

        // Top-Center Borderless Editorial Boss Vital Header
        private GameObject _bossHeaderRoot;
        private RectTransform _bossHeaderRect;
        private CanvasGroup _bossHeaderCg;
        private RawImage _bossPortraitRaw;
        private Image _bossPortraitRim;
        private Text _bossEpithetText;
        private Image _bossTitleDot;
        private Text _bossNameText;
        private Text _bossHpNumText;
        private Image _bossHpTrailFill;
        private Image _bossHpFill;
        private Image _bossNotch50;
        private Image _bossNotch25;
        private Image _bossNotch50Gem;
        private Image _bossNotch25Gem;
        private readonly Image[] _bossPhasePips = new Image[3];
        private BuffSlotUi _bossBuffAtk;
        private BuffSlotUi _bossBuffDef;
        private BuffSlotUi _bossBuffSpd;

        // Icon-First Read-Only Elemental Telegraph Seal (Right side of Boss Header)
        private GameObject _bossTelegraphRoot;
        private RectTransform _bossTelegraphRect;
        private Image _bossTelegraphGlow;
        private Image _bossTelegraphGem;
        private Text _bossTelegraphGlyph;
        private bool _bossTelegraphActive;
        private Color _bossTelegraphColor = new Color(0.80f, 0.46f, 1.00f, 1f);

        // Borderless Phase Quote Strip (50% / 25% Battle Cry)
        private GameObject _bossQuoteRoot;
        private CanvasGroup _bossQuoteCg;
        private Image _bossQuoteRuleImg;
        private Text _bossQuoteText;
        private float _bossQuoteTimer;
        private float _bossQuoteDuration = 1.9f;

        // Runtime tracking
        private int _bossHeaderEnemyIndex = -1;
        private int _bossHeaderDisplayedHp;
        private int _bossHeaderMaxHp = 1;
        private float _bossHeaderHpRatio = 1f;
        private float _bossHeaderTrailRatio = 1f;
        private float _bossHeaderTrailHold;
        private int _bossHeaderPhase = 1;
        private Color _bossThemeColor = new Color(0.76f, 0.44f, 1.00f, 1f);
        private bool _bossHeaderSuppressForCinema;
        private bool _bossHeaderVisibleByChrome = true;
        private float _bossHeaderAlphaCur;

        public bool HasActiveTopBossHeader => _bossHeaderEnemyIndex >= 0 && _bossHeaderRoot != null;
        public int PrimaryBossHeaderEnemyIndex => _bossHeaderEnemyIndex;
        public bool IsBossIntroOverlayVisible => _bossIntroVisible;

        private void BuildBossCinemaOverlays(Transform canvasTransform)
        {
            // 1. Sleek Top & Bottom Cinema Letterbox Bars (shared by Intro Showcase & 0.18x Finisher)
            var topBarGo = new GameObject("BossCinemaLetterboxTop");
            topBarGo.transform.SetParent(canvasTransform, false);
            var topImg = topBarGo.AddComponent<Image>();
            topImg.color = new Color(0.02f, 0.022f, 0.04f, 0.96f);
            topImg.raycastTarget = false;
            _cinemaLetterboxTop = topImg.rectTransform;
            SetRect(_cinemaLetterboxTop, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0);

            var botBarGo = new GameObject("BossCinemaLetterboxBot");
            botBarGo.transform.SetParent(canvasTransform, false);
            var botImg = botBarGo.AddComponent<Image>();
            botImg.color = new Color(0.02f, 0.022f, 0.04f, 0.96f);
            botImg.raycastTarget = false;
            _cinemaLetterboxBot = botImg.rectTransform;
            SetRect(_cinemaLetterboxBot, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0);

            // 2. Boss Intro Editorial Title Plate (Golden-Ratio Right-Lower-Third, zero box!)
            _bossIntroRoot = new GameObject("BossIntroTitlePlate");
            _bossIntroRoot.transform.SetParent(_root.transform, false);
            _bossIntroCg = _bossIntroRoot.AddComponent<CanvasGroup>();
            _bossIntroCg.blocksRaycasts = false;
            _bossIntroCg.alpha = 0f;
            var introRt = _bossIntroRoot.AddComponent<RectTransform>();
            SetRect(introRt, 1f, 0f, 1f, 0f, -88f, 0f, 700f, 220f, 134f, 0f);

            var introVeil = new GameObject("IntroMistVeil").AddComponent<Image>();
            introVeil.transform.SetParent(_bossIntroRoot.transform, false);
            introVeil.sprite = JRPGUiArt.BattleVeilLocalMist;
            introVeil.color = new Color(0.03f, 0.025f, 0.07f, 0.94f);
            introVeil.raycastTarget = false;
            StretchFull(introVeil.rectTransform, -70f, -70f, -34f, -34f);

            _bossIntroEpithetText = MakeText("IntroEpithet", _bossIntroRoot.transform, "", 28, TextAnchor.MiddleCenter, new Color(1.00f, 0.91f, 0.64f, 1f), false);
            AddOutline(_bossIntroEpithetText.gameObject);
            SetRect(_bossIntroEpithetText.rectTransform, 0, 1, 1, 1, 16, -16, 0, 44, 0, -24);

            var ruleHost = new GameObject("IntroGoldRule").AddComponent<Image>();
            ruleHost.transform.SetParent(_bossIntroRoot.transform, false);
            ruleHost.sprite = JRPGUiArt.BattleHairlineCenter;
            ruleHost.color = new Color(1.00f, 0.90f, 0.60f, 0.98f);
            ruleHost.raycastTarget = false;
            _bossIntroRuleImg = ruleHost;
            _bossIntroRuleRect = ruleHost.rectTransform;
            SetRect(_bossIntroRuleRect, 0.5f, 1f, 0.5f, 1f, 0, 0, 12f, 3.0f, 0, -78f);

            _bossIntroStarImg = new GameObject("IntroRuleStar").AddComponent<Image>();
            _bossIntroStarImg.transform.SetParent(_bossIntroRoot.transform, false);
            _bossIntroStarImg.sprite = JRPGUiArt.BattleCursorStar4;
            _bossIntroStarImg.color = new Color(1.00f, 0.94f, 0.72f, 1f);
            _bossIntroStarImg.raycastTarget = false;
            SetRect(_bossIntroStarImg.rectTransform, 0.5f, 1f, 0.5f, 1f, 0, 0, 22f, 22f, 0, -68f);

            _bossIntroNameText = MakeText("IntroName", _bossIntroRoot.transform, "", 58, TextAnchor.MiddleCenter, IvoryMain, true, bestFit: true, minBestFit: 36);
            AddOutline(_bossIntroNameText.gameObject);
            SetRect(_bossIntroNameText.rectTransform, 0, 1, 1, 1, 12, -12, 0, 82, 0, -92);

            _bossIntroSkipHint = MakeText("IntroSkipHint", botBarGo.transform, "空格 / 点击 跳过", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.92f, 0.90f, 0.84f, 0.58f), false);
            SetRect(_bossIntroSkipHint.rectTransform, 1, 0.5f, 1, 0.5f, -48f, 0f, 220f, 28f, 0f, 0f);
            _bossIntroSkipHint.gameObject.SetActive(false);

            _bossIntroRoot.SetActive(false);

            // 3. Top-Center Borderless Editorial Boss Vital Header (strictly centered, below Top-Left CTB timeline!)
            _bossHeaderRoot = new GameObject("TopBossVitalHeader");
            _bossHeaderRoot.transform.SetParent(_root.transform, false);
            _bossHeaderRect = _bossHeaderRoot.AddComponent<RectTransform>();
            SetRect(_bossHeaderRect, 0.5f, 1f, 0.5f, 1f, 0f, 0f, 700f, 96f, 0f, -100f);
            _bossHeaderCg = _bossHeaderRoot.AddComponent<CanvasGroup>();
            _bossHeaderCg.alpha = 0f;

            // Layered horizontal feathered dark-ink veil (zero boxed rectangle, crisp readability on bright skies!)
            var headerVeilWide = new GameObject("BossHeaderMistWide").AddComponent<Image>();
            headerVeilWide.transform.SetParent(_bossHeaderRoot.transform, false);
            headerVeilWide.sprite = JRPGUiArt.BattleVeilLocalMist;
            headerVeilWide.color = new Color(0.03f, 0.03f, 0.07f, 0.92f);
            headerVeilWide.raycastTarget = false;
            SetRect(headerVeilWide.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 16f, 0f, 860f, 138f, 0f, 0f);

            var headerVeilCore = new GameObject("BossHeaderMistCore").AddComponent<Image>();
            headerVeilCore.transform.SetParent(_bossHeaderRoot.transform, false);
            headerVeilCore.sprite = JRPGUiArt.BattleVeilLocalMist;
            headerVeilCore.color = new Color(0.02f, 0.02f, 0.05f, 0.78f);
            headerVeilCore.raycastTarget = false;
            SetRect(headerVeilCore.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 26f, 0f, 670f, 98f, 0f, 0f);

            // Clickable transparent hit area to target the primary Boss cleanly
            var headerHit = _bossHeaderRoot.AddComponent<Image>();
            headerHit.color = new Color(0f, 0f, 0f, 0.004f);
            var headerBtn = _bossHeaderRoot.AddComponent<Button>();
            headerBtn.transition = Selectable.Transition.None;
            headerBtn.onClick.AddListener(() =>
            {
                if (_bossHeaderEnemyIndex >= 0) OnEnemyTargetSelected?.Invoke(_bossHeaderEnemyIndex);
            });

            // 3a. Left Sculpted 92x92 Lossless Boss Portrait Diamond Medallion (matches CTB diamond language!)
            var portHost = new GameObject("BossPortraitMedallion");
            portHost.transform.SetParent(_bossHeaderRoot.transform, false);
            var portHostRt = portHost.AddComponent<RectTransform>();
            SetRect(portHostRt, 0f, 0.5f, 0f, 0.5f, 0f, 0f, 92f, 92f, 0f, 0f);

            var maskGo = new GameObject("PortraitDiamondMask");
            maskGo.transform.SetParent(portHost.transform, false);
            StretchFull(maskGo.AddComponent<RectTransform>(), 5f, 5f, 5f, 5f);
            var maskImg = maskGo.AddComponent<Image>();
            maskImg.sprite = JRPGUiArt.DiamondMask;
            maskImg.color = new Color(0.11f, 0.05f, 0.11f, 0.98f);
            maskImg.raycastTarget = false;
            var mask = maskGo.AddComponent<Mask>();
            mask.showMaskGraphic = true;

            _bossPortraitRaw = new GameObject("BossPortraitImg").AddComponent<RawImage>();
            _bossPortraitRaw.transform.SetParent(maskGo.transform, false);
            _bossPortraitRaw.raycastTarget = false;
            StretchFull(_bossPortraitRaw.rectTransform, 2f, 2f, 2f, 2f);

            _bossPortraitRim = new GameObject("BossPortraitRim").AddComponent<Image>();
            _bossPortraitRim.transform.SetParent(portHost.transform, false);
            _bossPortraitRim.sprite = JRPGUiArt.BattleDiamondGold;
            _bossPortraitRim.raycastTarget = false;
            StretchFull(_bossPortraitRim.rectTransform, 0f, 0f, 0f, 0f);

            // 3b. Right Vital Assembly (x = 104 .. 700, width = 596px)
            var vitalGo = new GameObject("BossVitalAssembly");
            vitalGo.transform.SetParent(_bossHeaderRoot.transform, false);
            var vitalRt = vitalGo.AddComponent<RectTransform>();
            SetRect(vitalRt, 0f, 0f, 1f, 1f, 104f, 0f, 0f, 0f, 0f, 0f);

            // Top Title & Readout Row (y = -4..-42)
            var titleRow = new GameObject("BossTitleRow");
            titleRow.transform.SetParent(vitalGo.transform, false);
            var titleRowRt = titleRow.AddComponent<RectTransform>();
            SetRect(titleRowRt, 0f, 1f, 1f, 1f, 0f, 0f, 0f, 38f, 0f, -4f);

            var titleLeft = new GameObject("TitleLeftFlow");
            titleLeft.transform.SetParent(titleRow.transform, false);
            SetRect(titleLeft.AddComponent<RectTransform>(), 0f, 0f, 1f, 1f, 0f, -208f, 0f, 0f, 0f, 0f);
            var tlHlg = titleLeft.AddComponent<HorizontalLayoutGroup>();
            tlHlg.spacing = 9f;
            tlHlg.childAlignment = TextAnchor.MiddleLeft;
            tlHlg.childControlWidth = false;
            tlHlg.childControlHeight = true;
            tlHlg.childForceExpandWidth = false;
            tlHlg.childForceExpandHeight = true;

            _bossEpithetText = MakeText("BossEpithet", titleLeft.transform, "", 22, TextAnchor.MiddleLeft, new Color(1.00f, 0.94f, 0.74f, 1f), false);
            AddStrongOutline(_bossEpithetText.gameObject);
            _bossEpithetText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var epFitter = _bossEpithetText.gameObject.AddComponent<ContentSizeFitter>();
            epFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var dotWrap = new GameObject("TitleDotWrap");
            dotWrap.transform.SetParent(titleLeft.transform, false);
            dotWrap.AddComponent<RectTransform>().sizeDelta = new Vector2(10f, 38f);
            _bossTitleDot = new GameObject("TitleDot").AddComponent<Image>();
            _bossTitleDot.transform.SetParent(dotWrap.transform, false);
            _bossTitleDot.sprite = JRPGUiArt.BattleHairlineDiamond;
            _bossTitleDot.color = GoldFocus;
            _bossTitleDot.raycastTarget = false;
            SetRect(_bossTitleDot.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 7.5f, 7.5f, 0f, 0f);

            _bossNameText = MakeText("BossName", titleLeft.transform, "", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryMain, true);
            AddStrongOutline(_bossNameText.gameObject);
            _bossNameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var nmFitter = _bossNameText.gameObject.AddComponent<ContentSizeFitter>();
            nmFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Cinzel Bold HP Number Readout (right-aligned, leaves crisp 42px slot on right for Telegraph Seal!)
            _bossHpNumText = MakeText("BossHpNum", titleRow.transform, "2500 / 2500", JRPGUiArt.FontNumeral, TextAnchor.MiddleRight, IvoryMain, true, fontOverride: _cinzelFont);
            AddStrongOutline(_bossHpNumText.gameObject);
            SetRect(_bossHpNumText.rectTransform, 1f, 0f, 1f, 1f, -204f, 0f, 160f, 0f, 0f, 0f);

            // Icon-First Read-Only Elemental Telegraph Seal (34x34 high-contrast gemstone diamond!)
            _bossTelegraphRoot = new GameObject("BossTelegraphSeal");
            _bossTelegraphRoot.transform.SetParent(titleRow.transform, false);
            _bossTelegraphRect = _bossTelegraphRoot.AddComponent<RectTransform>();
            SetRect(_bossTelegraphRect, 1f, 0.5f, 1f, 0.5f, 0f, 0f, 34f, 34f, 0f, 0f);

            var sealShadow = new GameObject("TelegraphDarkHalo").AddComponent<Image>();
            sealShadow.transform.SetParent(_bossTelegraphRoot.transform, false);
            sealShadow.sprite = JRPGUiArt.BattleVeilLocalMist;
            sealShadow.color = new Color(0.02f, 0.01f, 0.06f, 0.90f);
            sealShadow.raycastTarget = false;
            SetRect(sealShadow.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 52f, 52f, 0f, 0f);

            _bossTelegraphGlow = new GameObject("TelegraphGlow").AddComponent<Image>();
            _bossTelegraphGlow.transform.SetParent(_bossTelegraphRoot.transform, false);
            _bossTelegraphGlow.sprite = JRPGUiArt.BattleVeilLocalMist;
            _bossTelegraphGlow.raycastTarget = false;
            SetRect(_bossTelegraphGlow.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 56f, 56f, 0f, 0f);

            _bossTelegraphGem = new GameObject("TelegraphGem").AddComponent<Image>();
            _bossTelegraphGem.transform.SetParent(_bossTelegraphRoot.transform, false);
            _bossTelegraphGem.sprite = JRPGUiArt.DiamondMask;
            _bossTelegraphGem.raycastTarget = false;
            StretchFull(_bossTelegraphGem.rectTransform, 1.5f, 1.5f, 1.5f, 1.5f);

            var sealRim = new GameObject("TelegraphRim").AddComponent<Image>();
            sealRim.transform.SetParent(_bossTelegraphRoot.transform, false);
            sealRim.sprite = JRPGUiArt.BattleDiamondGold;
            sealRim.raycastTarget = false;
            StretchFull(sealRim.rectTransform, -1.5f, -1.5f, -1.5f, -1.5f);

            _bossTelegraphGlyph = MakeText("TelegraphGlyph", _bossTelegraphRoot.transform, "暗", 18, TextAnchor.MiddleCenter, Color.white, true);
            AddStrongOutline(_bossTelegraphGlyph.gameObject);
            StretchFull(_bossTelegraphGlyph.rectTransform, 0f, 0f, 0f, 0f);
            _bossTelegraphRoot.SetActive(false);

            // Middle Row: Sculpted Giant Boss HP Track (height = 18px, y = -46..-64)
            var track = new GameObject("BossHpTrack").AddComponent<Image>();
            track.transform.SetParent(vitalGo.transform, false);
            track.sprite = JRPGUiArt.BattleHpTrackFrameSelected;
            track.type = Image.Type.Sliced;
            track.color = Color.white;
            track.raycastTarget = false;
            SetRect(track.rectTransform, 0f, 1f, 1f, 1f, 0f, 0f, 0f, 18f, 0f, -46f);

            var fillHost = new GameObject("BossHpInset");
            fillHost.transform.SetParent(track.transform, false);
            StretchFull(fillHost.AddComponent<RectTransform>(), 2.5f, 2.5f, 2.5f, 2.5f);

            _bossHpTrailFill = new GameObject("BossHpTrail").AddComponent<Image>();
            _bossHpTrailFill.transform.SetParent(fillHost.transform, false);
            _bossHpTrailFill.color = JRPGUiArt.CinemaHpTrail;
            _bossHpTrailFill.raycastTarget = false;
            StretchFull(_bossHpTrailFill.rectTransform, 0f, 0f, 0f, 0f);

            _bossHpFill = new GameObject("BossHpFill").AddComponent<Image>();
            _bossHpFill.transform.SetParent(fillHost.transform, false);
            _bossHpFill.sprite = JRPGUiArt.BattleHpFillGradient;
            _bossHpFill.color = new Color(0.86f, 0.21f, 0.25f, 1f);
            _bossHpFill.raycastTarget = false;
            StretchFull(_bossHpFill.rectTransform, 0f, 0f, 0f, 0f);

            // Crisp 50% & 25% Phase Threshold Notches + tiny gold crown diamonds
            CreateBossHpNotch(track.transform, 0.50f, out _bossNotch50, out _bossNotch50Gem);
            CreateBossHpNotch(track.transform, 0.25f, out _bossNotch25, out _bossNotch25Gem);

            var capL = new GameObject("BossCapL").AddComponent<Image>();
            capL.transform.SetParent(track.transform, false);
            capL.sprite = JRPGUiArt.BattleHairlineDiamond;
            capL.color = GoldFocus;
            capL.raycastTarget = false;
            SetRect(capL.rectTransform, 0f, 0.5f, 0f, 0.5f, -3.5f, 0f, 8f, 8f, 0f, 0f);

            var capR = new GameObject("BossCapR").AddComponent<Image>();
            capR.transform.SetParent(track.transform, false);
            capR.sprite = JRPGUiArt.BattleHairlineDiamond;
            capR.color = GoldFocus;
            capR.raycastTarget = false;
            SetRect(capR.rectTransform, 1f, 0.5f, 1f, 0.5f, 3.5f, 0f, 8f, 8f, 0f, 0f);

            // Bottom Micro Row: Etched Buff Icons (Left) + 3-Diamond Phase Pips (Right)
            var microRow = new GameObject("BossMicroRow");
            microRow.transform.SetParent(vitalGo.transform, false);
            SetRect(microRow.AddComponent<RectTransform>(), 0f, 1f, 1f, 1f, 0f, 0f, 0f, 22f, 0f, -68f);

            var buffRow = new GameObject("BossBuffRow");
            buffRow.transform.SetParent(microRow.transform, false);
            SetRect(buffRow.AddComponent<RectTransform>(), 0f, 0f, 0.65f, 1f, 0f, 0f, 0f, 0f, 0f, 0f);
            var brL = buffRow.AddComponent<HorizontalLayoutGroup>();
            brL.spacing = 6f;
            brL.childAlignment = TextAnchor.MiddleLeft;
            brL.childControlWidth = false;
            brL.childControlHeight = false;

            _bossBuffAtk = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondAtk, "攻");
            _bossBuffDef = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondDef, "防");
            _bossBuffSpd = CreateEtchedBuffSlot(buffRow.transform, JRPGUiArt.BattleBuffDiamondSpd, "速");

            var pipRow = new GameObject("BossPhasePips");
            pipRow.transform.SetParent(microRow.transform, false);
            SetRect(pipRow.AddComponent<RectTransform>(), 1f, 0f, 1f, 1f, -84f, 0f, 84f, 0f, 0f, 0f);
            var pL = pipRow.AddComponent<HorizontalLayoutGroup>();
            pL.spacing = 10f;
            pL.childAlignment = TextAnchor.MiddleRight;
            pL.childControlWidth = false;
            pL.childControlHeight = false;

            for (int p = 0; p < 3; p++)
            {
                var pip = new GameObject($"PhasePip_{p}").AddComponent<Image>();
                pip.transform.SetParent(pipRow.transform, false);
                pip.sprite = JRPGUiArt.BattleHairlineDiamond;
                pip.color = GoldFocus;
                pip.raycastTarget = false;
                pip.rectTransform.sizeDelta = new Vector2(10.5f, 10.5f);
                AddStrongOutline(pip.gameObject);
                _bossPhasePips[p] = pip;
            }

            _bossHeaderRoot.SetActive(false);

            // 4. Borderless Boss Phase Battle-Cry Strip (floats cleanly below Boss Vital Header!)
            _bossQuoteRoot = new GameObject("BossPhaseQuoteStrip");
            _bossQuoteRoot.transform.SetParent(_root.transform, false);
            _bossQuoteCg = _bossQuoteRoot.AddComponent<CanvasGroup>();
            _bossQuoteCg.blocksRaycasts = false;
            _bossQuoteCg.alpha = 0f;
            var qBg = _bossQuoteRoot.AddComponent<Image>();
            qBg.sprite = JRPGUiArt.BattleVeilLocalMist;
            qBg.color = new Color(0.05f, 0.03f, 0.09f, 0.88f);
            qBg.raycastTarget = false;
            SetRect(qBg.rectTransform, 0.5f, 1f, 0.5f, 1f, 0f, 0f, 760f, 58f, 0f, -204f);

            _bossQuoteRuleImg = new GameObject("QuoteRule").AddComponent<Image>();
            _bossQuoteRuleImg.transform.SetParent(_bossQuoteRoot.transform, false);
            _bossQuoteRuleImg.sprite = JRPGUiArt.BattleHairlineCenter;
            _bossQuoteRuleImg.color = GoldFocus;
            _bossQuoteRuleImg.raycastTarget = false;
            SetRect(_bossQuoteRuleImg.rectTransform, 0.5f, 0f, 0.5f, 0f, 0f, 0f, 440f, 1.8f, 4f, 0f);

            _bossQuoteText = MakeText("QuoteTxt", _bossQuoteRoot.transform, "", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, IvoryMain, true, bestFit: true, minBestFit: 19);
            AddOutline(_bossQuoteText.gameObject);
            StretchFull(_bossQuoteText.rectTransform, 28f, 28f, 4f, 8f);
            _bossQuoteRoot.SetActive(false);
        }

        private static void AddStrongOutline(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.96f);
            sh.effectDistance = new Vector2(1.5f, -2.0f);
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.02f, 0.02f, 0.06f, 0.94f);
            ol.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private static void CreateBossHpNotch(Transform trackParent, float normalizedX, out Image lineImg, out Image gemImg)
        {
            lineImg = new GameObject($"Notch_{Mathf.RoundToInt(normalizedX * 100)}").AddComponent<Image>();
            lineImg.transform.SetParent(trackParent, false);
            lineImg.color = new Color(1.00f, 0.90f, 0.62f, 0.92f);
            lineImg.raycastTarget = false;
            SetRect(lineImg.rectTransform, normalizedX, 0f, normalizedX, 1f, -0.9f, 0f, 1.8f, 0f, 1.5f, -1.5f);

            gemImg = new GameObject($"NotchGem_{Mathf.RoundToInt(normalizedX * 100)}").AddComponent<Image>();
            gemImg.transform.SetParent(trackParent, false);
            gemImg.sprite = JRPGUiArt.BattleHairlineDiamond;
            gemImg.color = GoldFocus;
            gemImg.raycastTarget = false;
            SetRect(gemImg.rectTransform, normalizedX, 1f, normalizedX, 1f, 0f, 0f, 6.5f, 6.5f, 0f, 2f);
        }

        /// <summary>
        /// Binds or promotes the Top-Center Boss Vital Header to the primary living Cinema Boss in the session.
        /// Automatically clears on standard wild encounters.
        /// </summary>
        public void BindOrRefreshPrimaryBossHeader(bool snapTrail = true)
        {
            if (_bossHeaderRoot == null) return;

            int primaryIdx = HD2DBossCinemaCatalog.ResolvePrimaryBossIndex(_session);
            if (primaryIdx < 0 || _session == null || primaryIdx >= _session.Enemies.Count)
            {
                _bossHeaderEnemyIndex = -1;
                _bossTelegraphActive = false;
                if (_bossTelegraphRoot != null) _bossTelegraphRoot.SetActive(false);
                _bossHeaderRoot.SetActive(false);
                SyncCalloutBannerVerticalAnchor();
                return;
            }

            bool switchedBoss = _bossHeaderEnemyIndex != primaryIdx;
            _bossHeaderEnemyIndex = primaryIdx;
            var boss = _session.Enemies[primaryIdx];
            var theme = HD2DBossCinemaCatalog.ResolveTheme(boss.ActorId, HD2DBossCinemaCatalog.IsEpicTier(boss));
            _bossThemeColor = theme.PrimaryColor;

            HD2DBossCinemaCatalog.SplitBossTitle(boss.BossTitle, boss.Name, out string epithet, out string displayName);
            if (_bossEpithetText != null)
            {
                _bossEpithetText.text = epithet;
                _bossEpithetText.gameObject.SetActive(!string.IsNullOrEmpty(epithet));
                _bossEpithetText.color = Color.Lerp(new Color(1.00f, 0.94f, 0.74f, 1f), theme.PrimaryColor, 0.16f);
            }
            if (_bossTitleDot != null)
                _bossTitleDot.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(epithet));
            if (_bossNameText != null)
                _bossNameText.text = displayName;

            if (_bossPortraitRaw != null)
            {
                var tex = LoadEnemyIcon(boss.ActorId, out Rect uv);
                // Frame Boss face & crown tightly inside the sculpted Diamond Medallion!
                Rect headUv = (tex != null && tex.width >= 256 && tex.height >= 256)
                    ? new Rect(0.06f, 0.36f, 0.62f, 0.62f)
                    : uv;
                _bossPortraitRaw.texture = tex;
                _bossPortraitRaw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(tex, headUv, 82f, 82f);
                _bossPortraitRaw.color = Color.white;
            }

            _bossHeaderMaxHp = Mathf.Max(1, boss.MaxHp);
            int curHp = Mathf.Clamp(boss.Hp, 0, _bossHeaderMaxHp);
            _bossHeaderDisplayedHp = curHp;
            float ratio = (float)curHp / _bossHeaderMaxHp;
            _bossHeaderHpRatio = ratio;
            if (snapTrail || switchedBoss)
            {
                _bossHeaderTrailRatio = ratio;
                _bossHeaderTrailHold = 0f;
            }

            bool showPhases = HD2DBossCinemaCatalog.ShowsHealthPhases(boss.ActorId);
            _bossNotch50.gameObject.SetActive(showPhases);
            _bossNotch50Gem.gameObject.SetActive(showPhases);
            _bossNotch25.gameObject.SetActive(showPhases);
            _bossNotch25Gem.gameObject.SetActive(showPhases);
            _bossPhasePips[0].transform.parent.gameObject.SetActive(showPhases);
            ApplyBossHeaderVisuals(boss);
            _bossHeaderRoot.SetActive(!_bossHeaderSuppressForCinema && _bossHeaderVisibleByChrome);
            SyncCalloutBannerVerticalAnchor();
        }

        private void SyncBossHeaderOnHpUpdate(int enemyIndex, int hpAfter)
        {
            if (_bossHeaderEnemyIndex < 0 || enemyIndex != _bossHeaderEnemyIndex || _session == null) return;
            if (enemyIndex < 0 || enemyIndex >= _session.Enemies.Count) return;

            var boss = _session.Enemies[enemyIndex];
            _bossHeaderMaxHp = Mathf.Max(1, boss.MaxHp);
            int clampedHp = Mathf.Clamp(hpAfter, 0, _bossHeaderMaxHp);
            float prevRatio = _bossHeaderHpRatio;
            float nextRatio = (float)clampedHp / _bossHeaderMaxHp;

            _bossHeaderDisplayedHp = clampedHp;
            _bossHeaderHpRatio = nextRatio;
            if (nextRatio < prevRatio)
            {
                _bossHeaderTrailHold = 0.26f;
            }
            else if (nextRatio > _bossHeaderTrailRatio)
            {
                _bossHeaderTrailRatio = nextRatio;
            }

            ApplyBossHeaderVisuals(boss);
        }

        private void ApplyBossHeaderVisuals(Combatant boss)
        {
            _bossHeaderPhase = HD2DBossCinemaCatalog.ShowsHealthPhases(boss.ActorId)
                ? HD2DBossCinemaCatalog.ComputePhaseFromHp(_bossHeaderDisplayedHp, _bossHeaderMaxHp) : 1;
            if (_bossHpNumText != null)
                _bossHpNumText.text = $"{_bossHeaderDisplayedHp} / {_bossHeaderMaxHp}";

            if (_bossHpFill != null)
            {
                _bossHpFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_bossHeaderHpRatio), 1f);
                _bossHpFill.color = _bossHeaderPhase >= 3
                    ? new Color(0.95f, 0.20f, 0.24f, 1f)
                    : (_bossHeaderPhase == 2 ? new Color(0.91f, 0.22f, 0.24f, 1f) : new Color(0.84f, 0.22f, 0.26f, 1f));
            }
            if (_bossHpTrailFill != null)
                _bossHpTrailFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_bossHeaderTrailRatio), 1f);

            // 50% & 25% threshold notches dim once broken!
            bool past50 = _bossHeaderHpRatio <= 0.50f;
            bool past25 = _bossHeaderHpRatio <= 0.25f;
            Color intactCol = new Color(1.00f, 0.90f, 0.62f, 0.94f);
            Color brokenCol = new Color(0.55f, 0.45f, 0.42f, 0.34f);
            if (_bossNotch50 != null) _bossNotch50.color = past50 ? brokenCol : intactCol;
            if (_bossNotch50Gem != null) _bossNotch50Gem.color = past50 ? brokenCol : GoldFocus;
            if (_bossNotch25 != null) _bossNotch25.color = past25 ? brokenCol : intactCol;
            if (_bossNotch25Gem != null) _bossNotch25Gem.color = past25 ? brokenCol : GoldFocus;

            // 3-Diamond Phase Pips (right -> left remaining phases: Phase 1 = 3 lit, Phase 2 = 2 lit, Phase 3 = 1 pulsing!)
            int remainingBars = _bossHeaderPhase <= 0 ? 0 : (4 - _bossHeaderPhase);
            for (int p = 0; p < _bossPhasePips.Length; p++)
            {
                if (_bossPhasePips[p] == null) continue;
                bool lit = p < remainingBars;
                _bossPhasePips[p].color = lit
                    ? (_bossHeaderPhase >= 3 ? new Color(1.00f, 0.36f, 0.38f, 1f) : Color.Lerp(GoldFocus, _bossThemeColor, 0.35f))
                    : new Color(0.45f, 0.42f, 0.46f, 0.28f);
            }

            if (_bossPortraitRim != null)
            {
                _bossPortraitRim.color = _bossHeaderPhase >= 3
                    ? Color.Lerp(GoldFocus, _bossThemeColor, 0.68f)
                    : (_bossHeaderPhase == 2 ? Color.Lerp(GoldFocus, _bossThemeColor, 0.38f) : Color.white);
            }

            if (boss != null)
            {
                if (_bossBuffAtk?.Root != null)
                {
                    _bossBuffAtk.Root.SetActive(boss.AtkBuffTurns > 0);
                    if (_bossBuffAtk.TurnsText != null) _bossBuffAtk.TurnsText.text = boss.AtkBuffTurns.ToString();
                }
                if (_bossBuffDef?.Root != null)
                {
                    _bossBuffDef.Root.SetActive(boss.DefBuffTurns > 0);
                    if (_bossBuffDef.TurnsText != null) _bossBuffDef.TurnsText.text = boss.DefBuffTurns.ToString();
                }
                if (_bossBuffSpd?.Root != null)
                {
                    _bossBuffSpd.Root.SetActive(boss.SpdBuffTurns > 0);
                    if (_bossBuffSpd.TurnsText != null) _bossBuffSpd.TurnsText.text = boss.SpdBuffTurns.ToString();
                }
            }
        }

        /// <summary>
        /// Updates the icon-first read-only Elemental Telegraph Seal on the Top Boss Header.
        /// </summary>
        public void SetBossTelegraphVisual(BossTelegraphInfo info)
        {
            _bossTelegraphActive = info.IsActive && _bossHeaderEnemyIndex >= 0;
            if (_bossTelegraphRoot == null) return;

            if (!_bossTelegraphActive)
            {
                _bossTelegraphRoot.SetActive(false);
                return;
            }

            _bossTelegraphColor = info.ElementColor;
            if (_bossTelegraphGem != null)
                _bossTelegraphGem.color = Color.Lerp(new Color(0.10f, 0.04f, 0.16f, 0.98f), info.ElementColor, 0.44f);
            if (_bossTelegraphGlow != null)
                _bossTelegraphGlow.color = new Color(info.ElementColor.r, info.ElementColor.g, info.ElementColor.b, 0.78f);
            if (_bossTelegraphGlyph != null)
                _bossTelegraphGlyph.text = string.IsNullOrEmpty(info.SealGlyph) ? "破" : info.SealGlyph;
            _bossTelegraphRoot.SetActive(true);
        }

        /// <summary>
        /// Enters or exits the Boss Intro Showcase Cinema mode (hides normal battle HUD, slides in velvet letterbox bars
        /// and sweeps open the Borderless Editorial Boss Title Plate).
        /// </summary>
        public void ShowBossIntroOverlay(string rawBossTitle, string fallbackName, Color themeColor, bool isEpicBoss)
        {
            _bossHeaderSuppressForCinema = true;
            _bossIntroVisible = true;
            _bossIntroElapsed = 0f;
            _cinemaBarHeightTarget = 72f;
            // The command dock's bottom gradient otherwise dims the floor seal.
            if (_veilsRoot != null) _veilsRoot.SetActive(false);

            SetTopBattleChromeVisible(false);
            if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(false);
            if (_commandPanel != null) _commandPanel.SetActive(false);
            if (_inputHintBar != null) _inputHintBar.SetActive(false);
            if (_enemyPlateLayer != null) _enemyPlateLayer.gameObject.SetActive(false);
            if (_enemyCursorLayer != null) _enemyCursorLayer.gameObject.SetActive(false);

            HD2DBossCinemaCatalog.SplitBossTitle(rawBossTitle, fallbackName, out string epithet, out string displayName);
            if (_bossIntroEpithetText != null)
            {
                _bossIntroEpithetText.text = string.IsNullOrEmpty(epithet)
                    ? (isEpicBoss ? "强 敌 降 临" : "首 领 遭 遇")
                    : SpaceChars(epithet);
                _bossIntroEpithetText.color = Color.Lerp(GoldFocus, themeColor, 0.30f);
            }
            if (_bossIntroNameText != null)
            {
                _bossIntroNameText.text = SpaceChars(displayName);
                _bossIntroNameText.color = IvoryMain;
            }
            if (_bossIntroRuleImg != null)
                _bossIntroRuleImg.color = Color.Lerp(GoldFocus, themeColor, 0.25f);
            if (_bossIntroStarImg != null)
                _bossIntroStarImg.color = Color.Lerp(GoldFocus, themeColor, 0.38f);
            if (_bossIntroRuleRect != null)
                _bossIntroRuleRect.sizeDelta = new Vector2(12f, 2.4f);

            if (_bossIntroRoot != null)
            {
                _bossIntroRoot.SetActive(true);
                if (_bossIntroCg != null) _bossIntroCg.alpha = 0f;
            }
            if (_bossIntroSkipHint != null) _bossIntroSkipHint.gameObject.SetActive(true);
        }

        public void HideBossIntroOverlay(bool restoreBattleChrome = true)
        {
            _bossIntroVisible = false;
            _cinemaBarHeightTarget = 0f;
            _bossHeaderSuppressForCinema = false;
            if (_bossIntroRoot != null) _bossIntroRoot.SetActive(false);
            if (_bossIntroSkipHint != null) _bossIntroSkipHint.gameObject.SetActive(false);

            if (restoreBattleChrome)
            {
                if (_veilsRoot != null) _veilsRoot.SetActive(true);
                SetTopBattleChromeVisible(true);
                if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(true);
                if (_enemyPlateLayer != null) _enemyPlateLayer.gameObject.SetActive(true);
                if (_enemyCursorLayer != null) _enemyCursorLayer.gameObject.SetActive(true);
                if (_bossHeaderRoot != null && _bossHeaderEnemyIndex >= 0)
                {
                    _bossHeaderRoot.SetActive(true);
                    _bossHeaderAlphaCur = 0f;
                }
            }
        }

        /// <summary>
        /// Displays a crisp, borderless 1-line Boss Phase Battle Cry right below the Top Boss Header (50% / 25% HP).
        /// </summary>
        public void ShowBossPhaseQuote(string bossDisplayName, string quote, Color themeColor, float duration = 2.0f)
        {
            if (_bossQuoteRoot == null || _bossQuoteText == null || string.IsNullOrEmpty(quote)) return;
            string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(GoldFocus, themeColor, 0.32f));
            _bossQuoteText.supportRichText = true;
            _bossQuoteText.text = $"<color=#{hex}>{bossDisplayName}</color>　「{quote}」";
            if (_bossQuoteRuleImg != null)
                _bossQuoteRuleImg.color = Color.Lerp(GoldFocus, themeColor, 0.35f);
            _bossQuoteDuration = Mathf.Max(0.8f, duration);
            _bossQuoteTimer = _bossQuoteDuration;
            _bossQuoteRoot.SetActive(true);
            if (_bossQuoteCg != null) _bossQuoteCg.alpha = 0f;
        }

        // Only the number at the killing blow must beat the witch's slow-motion cut.
        public void FinishImpactNumber(Vector3 top)
        {
            foreach (var number in _popups)
            {
                if ((number.WorldAnchor - top).sqrMagnitude > 0.36f) continue;
                number.FinishInRealtime = true;
                number.Lifetime = Mathf.Min(number.Lifetime, number.Age + 0.44f);
            }
        }

        /// <summary>
        /// Engages or releases sleek 54px cinema framing bars for the 0.18x Epic Boss Slow-Mo Shatter Finisher.
        /// Cleanly hides top/bottom battle chrome so the letterbox bars NEVER slice through turn icons or party cards!
        /// </summary>
        public void SetFinisherLetterbox(bool active)
        {
            _cinemaBarHeightTarget = active ? 62f : 0f;
            if (_veilsRoot != null) _veilsRoot.SetActive(!active);
            if (active)
            {
                _bossHeaderSuppressForCinema = true;
                if (_turnHeaderGo != null) _turnHeaderGo.SetActive(false);
                if (_timelineHostGo != null) _timelineHostGo.SetActive(false);
                if (_speedHitRect != null) _speedHitRect.gameObject.SetActive(false);
                if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(false);
                if (_commandPanel != null) _commandPanel.SetActive(false);
                if (_inputHintBar != null) _inputHintBar.SetActive(false);
                if (_enemyCursorLayer != null) _enemyCursorLayer.gameObject.SetActive(false);
            }
            else
            {
                _bossHeaderSuppressForCinema = false;
                if (_enemyCursorLayer != null) _enemyCursorLayer.gameObject.SetActive(true);
                if (_session != null && _session.Outcome == BattleOutcome.Ongoing)
                {
                    SetTopBattleChromeVisible(true);
                    if (_partyDockRect != null) _partyDockRect.gameObject.SetActive(true);
                }
            }
        }

        private void ResetBossCinemaOnHide()
        {
            _bossHeaderEnemyIndex = -1;
            _bossIntroVisible = false;
            _bossTelegraphActive = false;
            _bossHeaderSuppressForCinema = false;
            _bossQuoteTimer = 0f;
            _cinemaBarHeightTarget = 0f;
            _cinemaBarHeightCur = 0f;
            if (_cinemaLetterboxTop != null) _cinemaLetterboxTop.sizeDelta = new Vector2(0f, 0f);
            if (_cinemaLetterboxBot != null) _cinemaLetterboxBot.sizeDelta = new Vector2(0f, 0f);
            if (_bossIntroRoot != null) _bossIntroRoot.SetActive(false);
            if (_bossIntroSkipHint != null) _bossIntroSkipHint.gameObject.SetActive(false);
            if (_bossHeaderRoot != null) _bossHeaderRoot.SetActive(false);
            if (_bossQuoteRoot != null) _bossQuoteRoot.SetActive(false);
            if (_bossTelegraphRoot != null) _bossTelegraphRoot.SetActive(false);
        }

        private void SyncCalloutBannerVerticalAnchor()
        {
            if (_calloutBanner == null) return;
            var rt = _calloutBanner.GetComponent<RectTransform>();
            if (rt == null) return;
            float targetY = _bossHeaderEnemyIndex >= 0 ? -204f : -92f;
            if (Mathf.Abs(rt.anchoredPosition.y - targetY) > 0.5f)
                rt.anchoredPosition = new Vector2(0f, targetY);
        }

        private void UpdateBossCinemaAnimations(float unscaledDt)
        {
            // 1. Cinema Letterbox Bars (smooth ease in unscaled time so 0.18x slow-mo stays silky!)
            if (Mathf.Abs(_cinemaBarHeightCur - _cinemaBarHeightTarget) > 0.15f)
            {
                _cinemaBarHeightCur = Mathf.Lerp(_cinemaBarHeightCur, _cinemaBarHeightTarget, 1f - Mathf.Exp(-10.5f * unscaledDt));
                if (_cinemaLetterboxTop != null) _cinemaLetterboxTop.sizeDelta = new Vector2(0f, _cinemaBarHeightCur);
                if (_cinemaLetterboxBot != null) _cinemaLetterboxBot.sizeDelta = new Vector2(0f, _cinemaBarHeightCur);
            }

            // 2. Boss Intro Editorial Title Plate Sweep-In
            if (_bossIntroVisible && _bossIntroRoot != null && _bossIntroRoot.activeSelf)
            {
                _bossIntroElapsed += unscaledDt;
                float fadeIn = Mathf.Clamp01(_bossIntroElapsed / 0.28f);
                if (_bossIntroCg != null) _bossIntroCg.alpha = fadeIn * fadeIn * (3f - 2f * fadeIn);
                if (_bossIntroRuleRect != null)
                {
                    float u = Mathf.Clamp01((_bossIntroElapsed - 0.08f) / 0.42f);
                    float ease = 1f - Mathf.Pow(1f - u, 3f);
                    _bossIntroRuleRect.sizeDelta = new Vector2(Mathf.Lerp(12f, 520f, ease), 2.4f);
                }
            }

            // 3. Top Boss Vital Header Delayed Amber Trail + Cut-In Auto-Yield + Telegraph Seal Pulse
            if (_bossHeaderRoot != null && _bossHeaderEnemyIndex >= 0)
            {
                bool cutInActive = _ultimateTimer > 0.01f && _ultimateCutIn != null && _ultimateCutIn.activeSelf;
                bool shouldShow = !_bossHeaderSuppressForCinema && _bossHeaderVisibleByChrome && !cutInActive;
                float targetAlpha = shouldShow ? 1f : 0f;
                _bossHeaderAlphaCur = Mathf.MoveTowards(_bossHeaderAlphaCur, targetAlpha, unscaledDt * (shouldShow ? 5.5f : 9.0f));
                if (_bossHeaderCg != null) _bossHeaderCg.alpha = _bossHeaderAlphaCur;
                bool goActive = _bossHeaderAlphaCur > 0.005f;
                if (_bossHeaderRoot.activeSelf != goActive) _bossHeaderRoot.SetActive(goActive);

                if (_bossHeaderTrailRatio > _bossHeaderHpRatio)
                {
                    if (_bossHeaderTrailHold > 0f)
                        _bossHeaderTrailHold -= unscaledDt;
                    else
                    {
                        _bossHeaderTrailRatio = Mathf.MoveTowards(_bossHeaderTrailRatio, _bossHeaderHpRatio, unscaledDt * 0.48f);
                        if (_bossHpTrailFill != null)
                            _bossHpTrailFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_bossHeaderTrailRatio), 1f);
                    }
                }

                if (_bossTelegraphActive && _bossTelegraphRoot != null && _bossTelegraphRoot.activeSelf)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.6f);
                    float s = 1.00f + pulse * 0.11f;
                    if (_bossTelegraphRect != null) _bossTelegraphRect.localScale = new Vector3(s, s, 1f);
                    if (_bossTelegraphGlow != null)
                        _bossTelegraphGlow.color = new Color(_bossTelegraphColor.r, _bossTelegraphColor.g, _bossTelegraphColor.b, 0.36f + pulse * 0.46f);
                }
            }

            // 4. Phase Quote Strip Smooth Fade In/Out
            if (_bossQuoteTimer > 0f && _bossQuoteRoot != null)
            {
                _bossQuoteTimer -= unscaledDt;
                float u = 1f - Mathf.Clamp01(_bossQuoteTimer / Mathf.Max(0.1f, _bossQuoteDuration));
                float a = u < 0.12f ? (u / 0.12f) : (u > 0.78f ? (1f - u) / 0.22f : 1f);
                if (_bossQuoteCg != null) _bossQuoteCg.alpha = Mathf.Clamp01(a);
                if (_bossQuoteTimer <= 0f) _bossQuoteRoot.SetActive(false);
            }
        }
    }
}
