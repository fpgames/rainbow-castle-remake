using UnityEngine;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Official Rainbow Castle HD-2D UI Art Kit (1:1 Reference Fidelity):
    /// - Razor-sharp thin silver-white hairline frames with delicate 4-corner filigree dots
    ///   over luminous deep Royal Sapphire Blue vertical gradient (#1A347E -> #081134)
    /// - Flush-left Chevron Turn-Order Ribbon + 45-deg Diamond Portrait Frames (gold active / silver idle)
    /// - Luminous golden rounded active-hero glow border + sleek azure command highlight bar
    /// - Authentic 2006 RC1 thin glossy bars (Golden-Yellow on Crimson HP, Electric Azure MP)
    /// - Soft glowing golden double-ring floor target aura & vertical diamond pointer
    /// </summary>
    public static class JRPGUiArt
    {
        public static readonly Color ClassicHpTrack = new Color(0.50f, 0.08f, 0.12f, 0.96f);
        public static readonly Color ClassicHpFill  = new Color(0.96f, 0.86f, 0.28f, 1.00f);
        public static readonly Color ClassicHpLow   = new Color(0.98f, 0.34f, 0.22f, 1.00f);
        public static readonly Color ClassicMpTrack = new Color(0.14f, 0.18f, 0.34f, 0.96f);
        public static readonly Color ClassicMpFill  = new Color(0.32f, 0.66f, 1.00f, 1.00f);
        public static readonly Color GoldHighlight  = new Color(1.00f, 0.90f, 0.48f, 1.00f);
        public static readonly Color CyanLabel      = new Color(0.45f, 0.82f, 1.00f, 1.00f);

        // Cinema HD-2D Battle UI Palette (Obsidian Velvet & Brushed Champagne Gold)
        public static readonly Color CinemaGoldLight   = new Color(0.96f, 0.85f, 0.54f, 1.00f);
        public static readonly Color CinemaGoldMid     = new Color(0.76f, 0.60f, 0.30f, 1.00f);
        public static readonly Color CinemaGoldMuted   = new Color(0.68f, 0.62f, 0.48f, 0.85f);
        public static readonly Color CinemaHpTrail     = new Color(1.00f, 0.95f, 0.78f, 0.88f);
        public static readonly Color CinemaHpHealthy   = new Color(0.95f, 0.82f, 0.30f, 1.00f);
        public static readonly Color CinemaHpDanger    = new Color(0.96f, 0.30f, 0.32f, 1.00f);
        public static readonly Color CinemaMpFill      = new Color(0.30f, 0.74f, 1.00f, 1.00f);
        public static readonly Color CinemaExpFill     = new Color(0.34f, 0.90f, 0.68f, 1.00f);
        public static readonly Color CinemaTextWarm    = new Color(0.97f, 0.95f, 0.90f, 1.00f);
        public static readonly Color CinemaTextMuted   = new Color(0.66f, 0.71f, 0.82f, 1.00f);
        public static readonly Color CinemaDangerText  = new Color(1.00f, 0.48f, 0.46f, 1.00f);
        public static readonly Color CinemaHealText    = new Color(0.46f, 0.96f, 0.78f, 1.00f);

        private static Font _gameFont;
        private static Font _editorialFont;
        private static Font _cinzelFont;
        private static Material _featheredBustMat;
        private static Material _featheredBustActiveMat;
        private static Material _featheredBustDownMat;
        private static Sprite _panelFrame;
        private static Sprite _activeHeroFrame;
        private static Sprite _idleHeroFrame;
        private static Sprite _chevronBanner;
        private static Sprite _diamondSilver;
        private static Sprite _diamondGold;
        private static Sprite _diamondMask;
        private static Sprite _minimapFrame;
        private static Sprite _octagonMask;
        private static Sprite _rainbowCrest;
        private static Sprite _buttonFrame;
        private static Sprite _barTrack;
        private static Sprite _barFill;
        private static Sprite _pillFrame;
        private static Sprite _selectStrip;
        private static Sprite _goldCursorDiamond;
        private static Sprite _targetArrowSprite;
        private static Texture2D _magicRingTex;
        private static Texture2D _shadowDiscTex;
        private static Texture2D _bokehOrbTex;
        private static Sprite _iconSword;
        private static Sprite _iconMagicBook;
        private static Sprite _iconPotion;
        private static Sprite _iconShield;
        private static Sprite _iconBoot;
        private static Sprite _iconClock;

        // Cinema HD-2D Battle UI Cached Sprites
        private static Sprite _battleGlassPanel;
        private static Sprite _battleDetailPanel;
        private static Sprite _battleHeroCardIdle;
        private static Sprite _battleHeroCardActive;
        private static Sprite _battleHeroCardDanger;
        private static Sprite _battleHeroCardDown;
        private static Sprite _battleHeroCardTarget;
        private static Sprite _battleCommandGlow;
        private static Sprite _battleRoundRibbon;
        private static Sprite _battleSpeedPill;
        private static Sprite _battleSpeedPillActive;
        private static Sprite _battleEnemyPlateBg;
        private static Sprite _battleEnemyPlateSelected;
        private static Sprite _battlePillBadge;
        private static Sprite _battlePortraitBacking;
        private static Sprite _battleVignetteBottom;
        private static Sprite _battleDiamondGold;
        private static Sprite _battleDiamondTarget;
        private static Sprite _battleDiamondAlly;
        private static Sprite _battleDiamondEnemy;
        private static Sprite _battleDiamondNextRound;
        private static Sprite _iconBuffAtk;
        private static Sprite _iconBuffDef;
        private static Sprite _iconBuffSpd;
        private static Sprite _iconBossCrown;
        private static Sprite _iconSparkleStar;

        // Borderless Editorial Battle UI Kit (v2 Approved: Ink Veils + Tapering Hairlines + 4-Point Star Cursor)
        private static Sprite _veilCornerTL;
        private static Sprite _veilCornerTR;
        private static Sprite _veilCornerBL;
        private static Sprite _veilBottomStrip;
        private static Sprite _veilLocalMist;
        private static Sprite _veilVictoryBand;
        private static Sprite _hairlineFadeRight;
        private static Sprite _hairlineFadeLeft;
        private static Sprite _hairlineCenter;
        private static Sprite _hairlineVertical;
        private static Sprite _cursorStar4;
        private static Sprite _hairlineDiamond;
        private static Sprite _astrolabeNeedle;
        private static Sprite _speedDiamondClock;
        private static Sprite _buffDiamondAtk;
        private static Sprite _buffDiamondDef;
        private static Sprite _buffDiamondSpd;
        private static Sprite _victoryOrnament;
        private static Sprite _heroAuraGold;
        private static Sprite _heroAuraDanger;
        private static Sprite _heroAuraTarget;
        private static Sprite _activeCardHighlight;
        private static Sprite _heroLiftShadow;
        private static Sprite _keyMicroOutline;
        private static Sprite _wireDiamondGold;
        private static Sprite _wireDiamondTarget;
        private static Sprite _wireDiamondAlly;
        private static Sprite _wireDiamondEnemy;
        private static Sprite _wireDiamondNext;
        private static Sprite _hpTrackFrameIdle;
        private static Sprite _hpTrackFrameSelected;
        private static Sprite _hpFillGradient;

        // Unified 5-Tier Editorial Chinese Typography Scale (1920x1080 Reference, LXGWNeoZhiSong) + Cinzel Numerals (Issue #85)
        public const int FontHero         = 74; // T0: Title screen monumental logo ONLY
        public const int FontDisplay      = 40; // T1: Victory / Ending / Black narration / Ultimate banner
        public const int FontTitle        = 28; // T2: Main menu items / Speaker name / Overlay headers / Turn badge / Main commands
        public const int FontBody         = 24; // T3: Dialogue prose / Location / Tabs / Save titles / Hero names / List item names
        public const int FontLabel        = 19; // T4: Hard floor for ALL Chinese secondary/quest/meta/hint/footer labels (zero muddy <19px Chinese)
        public const int FontNumeral      = 20; // Cinzel Bold: HP/MP/Gold values & Save slot numbers
        public const int FontNumeralSmall = 14; // Cinzel Bold: HP/MP/Lv tags & Keycaps ([Esc], [M], [Q/E], [F9])

        // Global Editorial UI Kit (Issue #63 / #85: Title Dark KV, Save Drawer Veil & Cards, Field Dialogue Veil, Octagon Gold Minimap, Touch Joystick)
        private static Texture2D _titleDarkCastleKvTex;
        private static Sprite _titleLeftInkVeil;
        private static Sprite _titleSaveDrawerVeil;
        private static Sprite _saveCardSelectedFrame;
        private static Sprite _saveCardIdleFrame;
        private static Sprite _saveCardEmptyFrame;
        private static Sprite _saveCardSelectedSheen;
        private static Sprite _fieldCornerVeilTL;
        private static Sprite _fieldCornerVeilTR;
        private static Sprite _fieldDialogueVeil;
        private static Sprite _octagonGoldBezel;
        private static Sprite _virtualJoystickRing;
        private static Sprite _virtualJoystickKnob;
        private static Sprite _softGoldDustSprite;
        private static Sprite _editorialGemLit;
        private static Sprite _editorialGemEmpty;

        /// <summary>
        /// Unified game-wide default Chinese UI font: LXGW Neo ZhiSong (霞鹜新致宋, IPA Font License 1.0,
        /// 100% RC1 glyph coverage), chosen for slender classical HD-2D JRPG editorial beauty paired with Cinzel Bold.
        /// </summary>
        public static Font GameFont
        {
            get
            {
                if (_gameFont != null) return _gameFont;
                _gameFont = Resources.Load<Font>("Fonts/LXGWNeoZhiSong");
                if (_gameFont == null)
                    _gameFont = Resources.Load<Font>("Fonts/SourceHanSerifSC-SemiBold");
                if (_gameFont == null)
                {
                    _gameFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Noto Serif CJK SC", "Songti SC", "SimSun", "Microsoft YaHei", "PingFang SC" }, 28);
                }
                if (_gameFont == null)
                    _gameFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _gameFont;
            }
        }

        /// <summary>
        /// Editorial Chinese Serif Font (霞鹜新致宋 — LXGWNeoZhiSong.ttf, IPA Font License 1.0,
        /// 100% RC1 glyph coverage): slender refined Songti typography matching commercial HD-2D JRPG aesthetics.
        /// </summary>
        public static Font EditorialFont
        {
            get
            {
                if (_editorialFont != null) return _editorialFont;
                _editorialFont = Resources.Load<Font>("Fonts/LXGWNeoZhiSong");
                if (_editorialFont == null) _editorialFont = GameFont;
                return _editorialFont;
            }
        }

        /// <summary>
        /// Chiseled Roman Serif numeral & battle HUD font (Cinzel, SIL OFL 1.1),
        /// matching Square Enix Final Fantasy / HD-2D display typography for battle HP/MP labels & readouts.
        /// </summary>
        public static Font CinzelFont
        {
            get
            {
                if (_cinzelFont != null) return _cinzelFont;
                _cinzelFont = Resources.Load<Font>("Fonts/Cinzel");
                if (_cinzelFont == null) _cinzelFont = EditorialFont;
                return _cinzelFont;
            }
        }

        /// <summary>
        /// Standard 1:1 HD cel bust UV crop (vMax = 1.00 preserves full hair/helmet plumes with zero top clipping).
        /// </summary>
        public static readonly Rect DefaultBustPortraitUv = new Rect(0.04f, 0.08f, 0.92f, 0.92f);

        /// <summary>
        /// Standard 1:1 square head-focus UV crop for diamond turn-order icons.
        /// </summary>
        public static readonly Rect DefaultHeadCropUv = new Rect(0.18f, 0.36f, 0.64f, 0.64f);

        /// <summary>
        /// Adjusts a normalized UV crop rectangle so the sampled pixel aspect ratio matches the target
        /// RawImage rect aspect ratio (rectWidth / rectHeight) with zero horizontal/vertical distortion.
        /// Horizontal excess is centered; vertical excess stays top-biased to preserve heads/faces.
        /// </summary>
        public static Rect ComputeAspectPreservingUvRect(Texture tex, Rect baseUv, float rectWidth, float rectHeight, float verticalBias = 0.85f)
        {
            if (tex == null || tex.width <= 0 || tex.height <= 0 || rectWidth <= 0.01f || rectHeight <= 0.01f)
                return baseUv;
            if (baseUv.width <= 0.0001f || baseUv.height <= 0.0001f)
                return baseUv;

            float texW = tex.width;
            float texH = tex.height;
            float cropAspect = (baseUv.width * texW) / (baseUv.height * texH);
            float rectAspect = rectWidth / rectHeight;
            if (Mathf.Abs(cropAspect - rectAspect) <= 0.001f)
                return baseUv;

            if (cropAspect > rectAspect)
            {
                float newW = Mathf.Min(baseUv.width, baseUv.height * (texH / texW) * rectAspect);
                float newX = baseUv.x + (baseUv.width - newW) * 0.5f;
                return new Rect(newX, baseUv.y, newW, baseUv.height);
            }
            else
            {
                float newH = Mathf.Min(baseUv.height, baseUv.width * (texW / texH) / rectAspect);
                float newY = baseUv.y + (baseUv.height - newH) * Mathf.Clamp01(verticalBias);
                return new Rect(baseUv.x, newY, baseUv.width, newH);
            }
        }

        public static Material FeatheredBustMaterial
        {
            get
            {
                if (_featheredBustMat != null) return _featheredBustMat;
                var sh = Resources.Load<Shader>("Shaders/RainbowUiFeatheredBust");
                if (sh == null) sh = Shader.Find("UI/RainbowFeatheredBust");
                if (sh == null) return null;
                _featheredBustMat = new Material(sh);
                _featheredBustMat.SetFloat("_UvMinY", 0.08f);
                _featheredBustMat.SetFloat("_UvMaxY", 1.00f);
                _featheredBustMat.SetFloat("_FadeFraction", 0.16f);
                _featheredBustMat.SetFloat("_Desaturate", 0f);
                _featheredBustMat.SetFloat("_OutlineStrength", 0f);
                return _featheredBustMat;
            }
        }

        /// <summary>
        /// Active-turn cel bust portrait material with silky champagne-gold silhouette outline,
        /// ethereal outer golden halo, and delicate warm inner rim kiss (FF / Octopath HD-2D style).
        /// </summary>
        public static Material FeatheredBustActiveMaterial
        {
            get
            {
                if (_featheredBustActiveMat != null) return _featheredBustActiveMat;
                var sh = Resources.Load<Shader>("Shaders/RainbowUiFeatheredBust");
                if (sh == null) sh = Shader.Find("UI/RainbowFeatheredBust");
                if (sh == null) return null;
                _featheredBustActiveMat = new Material(sh);
                _featheredBustActiveMat.SetFloat("_UvMinY", 0.08f);
                _featheredBustActiveMat.SetFloat("_UvMaxY", 1.00f);
                _featheredBustActiveMat.SetFloat("_FadeFraction", 0.16f);
                _featheredBustActiveMat.SetFloat("_Desaturate", 0f);
                _featheredBustActiveMat.SetFloat("_OutlineStrength", 1.0f);
                _featheredBustActiveMat.SetColor("_OutlineColorTop", new Color(1.00f, 0.99f, 0.96f, 1f));
                _featheredBustActiveMat.SetColor("_OutlineColorBot", new Color(0.66f, 0.88f, 1.00f, 1f));
                _featheredBustActiveMat.SetFloat("_OutlineRadius", 0.011f);
                _featheredBustActiveMat.SetFloat("_GlowRadius", 0.022f);
                return _featheredBustActiveMat;
            }
        }

        public static Material FeatheredBustDownMaterial
        {
            get
            {
                if (_featheredBustDownMat != null) return _featheredBustDownMat;
                var sh = Resources.Load<Shader>("Shaders/RainbowUiFeatheredBust");
                if (sh == null) sh = Shader.Find("UI/RainbowFeatheredBust");
                if (sh == null) return null;
                _featheredBustDownMat = new Material(sh);
                _featheredBustDownMat.SetFloat("_UvMinY", 0.08f);
                _featheredBustDownMat.SetFloat("_UvMaxY", 1.00f);
                _featheredBustDownMat.SetFloat("_FadeFraction", 0.16f);
                _featheredBustDownMat.SetFloat("_Desaturate", 1.0f);
                _featheredBustDownMat.SetFloat("_OutlineStrength", 0f);
                return _featheredBustDownMat;
            }
        }

        /// <summary>
        /// Calibrated vertical optical shift (in px at 1080p) to compensate CJK ascent/descent asymmetry
        /// inside Unity UGUI Text boxes so Chinese text sits optically dead-center vertically.
        /// </summary>
        public static float OpticalTextOffsetY = 0f;

        public static Sprite PanelFrame => _panelFrame != null ? _panelFrame : (_panelFrame = CreateReferenceRoyalPanel());
        public static Sprite ActiveHeroFrame => _activeHeroFrame != null ? _activeHeroFrame : (_activeHeroFrame = CreateRoundedGlowBox(true));
        public static Sprite IdleHeroFrame => _idleHeroFrame != null ? _idleHeroFrame : (_idleHeroFrame = CreateRoundedGlowBox(false));
        public static Sprite ChevronBanner => _chevronBanner != null ? _chevronBanner : (_chevronBanner = CreateChevronBannerSprite());
        public static Sprite DiamondFrameSilver => _diamondSilver != null ? _diamondSilver : (_diamondSilver = CreateDiamondFrameSprite(false));
        public static Sprite DiamondFrameGold => _diamondGold != null ? _diamondGold : (_diamondGold = CreateDiamondFrameSprite(true));
        public static Sprite DiamondMask => _diamondMask != null ? _diamondMask : (_diamondMask = CreateDiamondMaskSprite());
        public static Sprite MinimapFrame => _minimapFrame != null ? _minimapFrame : (_minimapFrame = LoadSprite("UI/RoyalSapphire/ui_minimap_frame"));
        public static Sprite OctagonMask => _octagonMask != null ? _octagonMask : (_octagonMask = LoadSprite("UI/RoyalSapphire/ui_octagon_mask"));
        public static Sprite RainbowCrest => _rainbowCrest != null ? _rainbowCrest : (_rainbowCrest = LoadSprite("UI/RoyalSapphire/ui_rainbow_crest"));
        public static Sprite ButtonFrame => _buttonFrame != null ? _buttonFrame : (_buttonFrame = CreateButtonSprite());
        public static Sprite BarTrack => _barTrack != null ? _barTrack : (_barTrack = CreateThinBarSprite(true));
        public static Sprite BarFill => _barFill != null ? _barFill : (_barFill = CreateThinBarSprite(false));
        public static Sprite PillFrame => _pillFrame != null ? _pillFrame : (_pillFrame = CreateSpeedPillSprite());
        public static Sprite SelectStrip => _selectStrip != null ? _selectStrip : (_selectStrip = CreateAzureSelectStripSprite());
        public static Sprite GoldCursorDiamond => _goldCursorDiamond != null ? _goldCursorDiamond : (_goldCursorDiamond = CreateGoldPointerSprite());
        public static Sprite TargetArrowSprite => _targetArrowSprite != null ? _targetArrowSprite : (_targetArrowSprite = CreateVerticalTargetArrowSprite());
        public static Texture2D MagicRingTexture => _magicRingTex != null ? _magicRingTex : (_magicRingTex = CreateMagicRingTexture());
        public static Texture2D ContactShadowTexture => _shadowDiscTex != null ? _shadowDiscTex : (_shadowDiscTex = CreateContactShadowTexture());
        public static Texture2D BokehOrbTexture => _bokehOrbTex != null ? _bokehOrbTex : (_bokehOrbTex = CreateBokehOrbTexture());
        public static Sprite IconSword => _iconSword != null ? _iconSword : (_iconSword = CreatePixelIconSword());
        public static Sprite IconMagicBook => _iconMagicBook != null ? _iconMagicBook : (_iconMagicBook = CreatePixelIconBook());
        public static Sprite IconPotion => _iconPotion != null ? _iconPotion : (_iconPotion = CreatePixelIconPotion());
        public static Sprite IconShield => _iconShield != null ? _iconShield : (_iconShield = CreatePixelIconShield());
        public static Sprite IconBoot => _iconBoot != null ? _iconBoot : (_iconBoot = CreatePixelIconBoot());
        public static Sprite IconClock => _iconClock != null ? _iconClock : (_iconClock = CreatePixelIconClock());

        // Cinema HD-2D Battle UI Accessors
        public static Sprite BattleGlassPanel => _battleGlassPanel != null ? _battleGlassPanel : (_battleGlassPanel = CreateCinemaObsidianPanel(0.89f, true));
        public static Sprite BattleDetailPanel => _battleDetailPanel != null ? _battleDetailPanel : (_battleDetailPanel = CreateCinemaObsidianPanel(0.93f, false));
        public static Sprite BattleHeroCardIdle => _battleHeroCardIdle != null ? _battleHeroCardIdle : (_battleHeroCardIdle = CreateCinemaHeroCardSprite(0));
        public static Sprite BattleHeroCardActive => _battleHeroCardActive != null ? _battleHeroCardActive : (_battleHeroCardActive = CreateCinemaHeroCardSprite(1));
        public static Sprite BattleHeroCardDanger => _battleHeroCardDanger != null ? _battleHeroCardDanger : (_battleHeroCardDanger = CreateCinemaHeroCardSprite(2));
        public static Sprite BattleHeroCardDown => _battleHeroCardDown != null ? _battleHeroCardDown : (_battleHeroCardDown = CreateCinemaHeroCardSprite(3));
        public static Sprite BattleHeroCardTarget => _battleHeroCardTarget != null ? _battleHeroCardTarget : (_battleHeroCardTarget = CreateCinemaHeroCardSprite(4));
        public static Sprite BattleCommandGlow => _battleCommandGlow != null ? _battleCommandGlow : (_battleCommandGlow = CreateCinemaCommandGlowSprite());
        public static Sprite BattleRoundRibbon => _battleRoundRibbon != null ? _battleRoundRibbon : (_battleRoundRibbon = CreateCinemaRoundRibbonSprite());
        public static Sprite BattleSpeedPill => _battleSpeedPill != null ? _battleSpeedPill : (_battleSpeedPill = CreateCinemaPillSprite(false));
        public static Sprite BattleSpeedPillActive => _battleSpeedPillActive != null ? _battleSpeedPillActive : (_battleSpeedPillActive = CreateCinemaPillSprite(true));
        public static Sprite BattleEnemyPlateBg => _battleEnemyPlateBg != null ? _battleEnemyPlateBg : (_battleEnemyPlateBg = CreateCinemaEnemyPlateSprite(false));
        public static Sprite BattleEnemyPlateSelected => _battleEnemyPlateSelected != null ? _battleEnemyPlateSelected : (_battleEnemyPlateSelected = CreateCinemaEnemyPlateSprite(true));
        public static Sprite BattlePillBadge => _battlePillBadge != null ? _battlePillBadge : (_battlePillBadge = CreateSoftRoundedBadgeSprite());
        public static Sprite BattlePortraitBacking => _battlePortraitBacking != null ? _battlePortraitBacking : (_battlePortraitBacking = CreatePortraitWellSprite());
        public static Sprite BattleVignetteBottom => _battleVignetteBottom != null ? _battleVignetteBottom : (_battleVignetteBottom = CreateBottomVignetteSprite());
        public static Sprite BattleDiamondGold => _battleDiamondGold != null ? _battleDiamondGold : (_battleDiamondGold = CreateCinemaDiamondFrame(new Color(1.00f, 0.86f, 0.42f, 1f), new Color(1.00f, 0.72f, 0.18f, 0.65f), true));
        public static Sprite BattleDiamondTarget => _battleDiamondTarget != null ? _battleDiamondTarget : (_battleDiamondTarget = CreateCinemaDiamondFrame(new Color(1.00f, 0.42f, 0.34f, 1f), new Color(1.00f, 0.24f, 0.24f, 0.72f), true));
        public static Sprite BattleDiamondAlly => _battleDiamondAlly != null ? _battleDiamondAlly : (_battleDiamondAlly = CreateCinemaDiamondFrame(new Color(0.84f, 0.79f, 0.64f, 0.96f), new Color(0.04f, 0.06f, 0.12f, 0.88f), false));
        public static Sprite BattleDiamondEnemy => _battleDiamondEnemy != null ? _battleDiamondEnemy : (_battleDiamondEnemy = CreateCinemaDiamondFrame(new Color(0.86f, 0.48f, 0.42f, 0.94f), new Color(0.10f, 0.04f, 0.06f, 0.88f), false));
        public static Sprite BattleDiamondNextRound => _battleDiamondNextRound != null ? _battleDiamondNextRound : (_battleDiamondNextRound = CreateCinemaDiamondFrame(new Color(0.56f, 0.62f, 0.74f, 0.76f), new Color(0.03f, 0.05f, 0.10f, 0.72f), false));
        public static Sprite IconBuffAtk => _iconBuffAtk != null ? _iconBuffAtk : (_iconBuffAtk = CreatePixelIconBuffAtk());
        public static Sprite IconBuffDef => _iconBuffDef != null ? _iconBuffDef : (_iconBuffDef = CreatePixelIconBuffDef());
        public static Sprite IconBuffSpd => _iconBuffSpd != null ? _iconBuffSpd : (_iconBuffSpd = CreatePixelIconBuffSpd());
        public static Sprite IconBossCrown => _iconBossCrown != null ? _iconBossCrown : (_iconBossCrown = CreatePixelIconBossCrown());
        public static Sprite IconSparkleStar => _iconSparkleStar != null ? _iconSparkleStar : (_iconSparkleStar = CreatePixelIconSparkleStar());

        // Borderless Editorial Battle UI Accessors
        public static Sprite BattleVeilCornerTL => _veilCornerTL != null ? _veilCornerTL : (_veilCornerTL = CreateRadialVeilSprite(256, 128, 0.16f, 1.00f, 0.94f, 0.94f, 0.91f));
        public static Sprite BattleVeilCornerTR => _veilCornerTR != null ? _veilCornerTR : (_veilCornerTR = CreateRadialVeilSprite(224, 112, 0.90f, 0.96f, 0.90f, 0.92f, 0.90f));
        public static Sprite BattleVeilCornerBL => _veilCornerBL != null ? _veilCornerBL : (_veilCornerBL = CreateRadialVeilSprite(256, 192, 0.16f, 0.08f, 0.92f, 0.88f, 0.93f));
        public static Sprite BattleVeilBottomStrip => _veilBottomStrip != null ? _veilBottomStrip : (_veilBottomStrip = CreateBottomInkStripSprite());
        public static Sprite BattleVeilLocalMist => _veilLocalMist != null ? _veilLocalMist : (_veilLocalMist = CreateRadialVeilSprite(160, 72, 0.50f, 0.48f, 0.49f, 0.48f, 0.88f));
        public static Sprite BattleVeilVictoryBand => _veilVictoryBand != null ? _veilVictoryBand : (_veilVictoryBand = CreateVictoryLetterboxVeilSprite());
        public static Sprite BattleHairlineFadeRight => _hairlineFadeRight != null ? _hairlineFadeRight : (_hairlineFadeRight = CreateHorizontalHairlineSprite(0));
        public static Sprite BattleHairlineFadeLeft => _hairlineFadeLeft != null ? _hairlineFadeLeft : (_hairlineFadeLeft = CreateHorizontalHairlineSprite(1));
        public static Sprite BattleHairlineCenter => _hairlineCenter != null ? _hairlineCenter : (_hairlineCenter = CreateHorizontalHairlineSprite(2));
        public static Sprite BattleHairlineVertical => _hairlineVertical != null ? _hairlineVertical : (_hairlineVertical = CreateVerticalHairlineSprite());
        public static Sprite BattleCursorStar4 => _cursorStar4 != null ? _cursorStar4 : (_cursorStar4 = CreateCrispStar4Sprite());
        public static Sprite BattleHairlineDiamond => _hairlineDiamond != null ? _hairlineDiamond : (_hairlineDiamond = CreateSmallSolidDiamondSprite());
        public static Sprite BattleAstrolabeNeedle => _astrolabeNeedle != null ? _astrolabeNeedle : (_astrolabeNeedle = CreateAstrolabeNeedleSprite());
        public static Sprite BattleSpeedDiamondClock => _speedDiamondClock != null ? _speedDiamondClock : (_speedDiamondClock = CreateSpeedDiamondClockSprite());
        public static Sprite BattleBuffDiamondAtk => _buffDiamondAtk != null ? _buffDiamondAtk : (_buffDiamondAtk = CreateEtchedBuffDiamondSprite(new Color(0.95f, 0.46f, 0.40f, 0.92f)));
        public static Sprite BattleBuffDiamondDef => _buffDiamondDef != null ? _buffDiamondDef : (_buffDiamondDef = CreateEtchedBuffDiamondSprite(new Color(0.50f, 0.74f, 0.94f, 0.92f)));
        public static Sprite BattleBuffDiamondSpd => _buffDiamondSpd != null ? _buffDiamondSpd : (_buffDiamondSpd = CreateEtchedBuffDiamondSprite(new Color(0.46f, 0.88f, 0.72f, 0.92f)));
        public static Sprite BattleVictoryOrnament => _victoryOrnament != null ? _victoryOrnament : (_victoryOrnament = CreateVictoryOrnamentSprite());
        public static Sprite BattleHeroAuraGold => _heroAuraGold != null ? _heroAuraGold : (_heroAuraGold = CreateColoredRadialAuraSprite(new Color(0.96f, 0.82f, 0.48f, 0.23f)));
        public static Sprite BattleHeroAuraDanger => _heroAuraDanger != null ? _heroAuraDanger : (_heroAuraDanger = CreateColoredRadialAuraSprite(new Color(0.92f, 0.28f, 0.27f, 0.24f)));
        public static Sprite BattleHeroAuraTarget => _heroAuraTarget != null ? _heroAuraTarget : (_heroAuraTarget = CreateColoredRadialAuraSprite(new Color(0.32f, 0.92f, 0.76f, 0.26f)));
        public static Sprite BattleActiveCardHighlight => _activeCardHighlight != null ? _activeCardHighlight : (_activeCardHighlight = CreateActiveCardHighlightSprite());
        public static Sprite BattleHeroLiftShadow => _heroLiftShadow != null ? _heroLiftShadow : (_heroLiftShadow = CreateHeroLiftShadowSprite());
        public static Sprite BattleKeyMicroOutline => _keyMicroOutline != null ? _keyMicroOutline : (_keyMicroOutline = CreateHairlineMicroBoxSprite());
        public static Sprite BattleWireDiamondGold => _wireDiamondGold != null ? _wireDiamondGold : (_wireDiamondGold = CreateWireDiamondFrame(new Color(0.96f, 0.85f, 0.58f, 1f), new Color(0.96f, 0.82f, 0.50f, 0.45f), 2.4f, true));
        public static Sprite BattleWireDiamondTarget => _wireDiamondTarget != null ? _wireDiamondTarget : (_wireDiamondTarget = CreateWireDiamondFrame(new Color(0.95f, 0.44f, 0.39f, 1f), new Color(0.94f, 0.36f, 0.32f, 0.52f), 2.4f, false));
        public static Sprite BattleWireDiamondAlly => _wireDiamondAlly != null ? _wireDiamondAlly : (_wireDiamondAlly = CreateWireDiamondFrame(new Color(0.88f, 0.79f, 0.59f, 0.72f), new Color(0.03f, 0.05f, 0.09f, 0.65f), 1.6f, false));
        public static Sprite BattleWireDiamondEnemy => _wireDiamondEnemy != null ? _wireDiamondEnemy : (_wireDiamondEnemy = CreateWireDiamondFrame(new Color(0.84f, 0.50f, 0.46f, 0.74f), new Color(0.06f, 0.03f, 0.04f, 0.65f), 1.6f, false));
        public static Sprite BattleWireDiamondNext => _wireDiamondNext != null ? _wireDiamondNext : (_wireDiamondNext = CreateWireDiamondFrame(new Color(0.74f, 0.76f, 0.82f, 0.48f), new Color(0.03f, 0.04f, 0.08f, 0.52f), 1.4f, false));
        public static Sprite BattleHpTrackFrameIdle => _hpTrackFrameIdle != null ? _hpTrackFrameIdle : (_hpTrackFrameIdle = CreateSculptedHpTrackSprite(selected: false));
        public static Sprite BattleHpTrackFrameSelected => _hpTrackFrameSelected != null ? _hpTrackFrameSelected : (_hpTrackFrameSelected = CreateSculptedHpTrackSprite(selected: true));
        public static Sprite BattleHpFillGradient => _hpFillGradient != null ? _hpFillGradient : (_hpFillGradient = CreateSculptedHpFillGradientSprite());

        // Global Editorial UI Accessors (Issue #63)
        public static Texture2D TitleDarkCastleKvTex
        {
            get
            {
                if (_titleDarkCastleKvTex != null) return _titleDarkCastleKvTex;
                _titleDarkCastleKvTex = Resources.Load<Texture2D>("UI/Title/title_dark_castle_kv");
                return _titleDarkCastleKvTex;
            }
        }
        public static Sprite TitleLeftInkVeil => _titleLeftInkVeil != null ? _titleLeftInkVeil : (_titleLeftInkVeil = CreateTitleLeftInkVeilSprite());
        public static Sprite TitleSaveDrawerVeil => _titleSaveDrawerVeil != null ? _titleSaveDrawerVeil : (_titleSaveDrawerVeil = CreateTitleSaveDrawerVeilSprite());
        public static Sprite SaveCardSelectedFrame => _saveCardSelectedFrame != null ? _saveCardSelectedFrame : (_saveCardSelectedFrame = CreateSaveCardFrameSprite(selected: true, empty: false));
        public static Sprite SaveCardIdleFrame => _saveCardIdleFrame != null ? _saveCardIdleFrame : (_saveCardIdleFrame = CreateSaveCardFrameSprite(selected: false, empty: false));
        public static Sprite SaveCardEmptyFrame => _saveCardEmptyFrame != null ? _saveCardEmptyFrame : (_saveCardEmptyFrame = CreateSaveCardFrameSprite(selected: false, empty: true));
        public static Sprite SaveCardSelectedSheen => _saveCardSelectedSheen != null ? _saveCardSelectedSheen : (_saveCardSelectedSheen = CreateSaveCardSelectedSheenSprite());
        public static Sprite FieldCornerVeilTL => _fieldCornerVeilTL != null ? _fieldCornerVeilTL : (_fieldCornerVeilTL = CreateFieldCornerVeilSprite(isRight: false));
        public static Sprite FieldCornerVeilTR => _fieldCornerVeilTR != null ? _fieldCornerVeilTR : (_fieldCornerVeilTR = CreateFieldCornerVeilSprite(isRight: true));
        public static Sprite FieldDialogueVeil => _fieldDialogueVeil != null ? _fieldDialogueVeil : (_fieldDialogueVeil = CreateFieldDialogueVeilSprite());
        public static Sprite OctagonGoldBezel => _octagonGoldBezel != null ? _octagonGoldBezel : (_octagonGoldBezel = CreateOctagonGoldBezelSprite());
        public static Sprite VirtualJoystickRing => _virtualJoystickRing != null ? _virtualJoystickRing : (_virtualJoystickRing = CreateJoystickRingSprite());
        public static Sprite VirtualJoystickKnob => _virtualJoystickKnob != null ? _virtualJoystickKnob : (_virtualJoystickKnob = CreateJoystickKnobSprite());
        public static Sprite SoftGoldDustSprite => _softGoldDustSprite != null ? _softGoldDustSprite : (_softGoldDustSprite = CreateSoftGoldDustSprite());
        public static Sprite EditorialGemLit => _editorialGemLit != null ? _editorialGemLit : (_editorialGemLit = CreateEditorialGemLitSprite());
        public static Sprite EditorialGemEmpty => _editorialGemEmpty != null ? _editorialGemEmpty : (_editorialGemEmpty = CreateEditorialGemEmptySprite());

        private static Sprite LoadSprite(string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// 1:1 Match to Reference Benchmark: ultra-crisp 1.5px silver-white hairline beveled frame,
        /// delicate 4-corner filigree flourishes, and smooth luminous Royal Sapphire Blue gradient (#1A347E -> #081134).
        /// </summary>
        private static Sprite CreateReferenceRoyalPanel()
        {
            const int s = 128;
            const int b = 20;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "JRPG_RefRoyalSapphirePanel",
            };

            Color topBlue = new Color(0.11f, 0.21f, 0.49f, 0.985f); // #1C357D luminous sapphire (blocks ground bloom bleed)
            Color midBlue = new Color(0.08f, 0.14f, 0.36f, 0.990f); // #14245C
            Color botBlue = new Color(0.04f, 0.07f, 0.20f, 0.995f); // #0A1233 deep royal midnight
            Color silverHi = new Color(0.94f, 0.96f, 1.00f, 0.98f);
            Color silverMid = new Color(0.68f, 0.76f, 0.90f, 0.85f);
            Color outerDark = new Color(0.02f, 0.04f, 0.10f, 0.92f);

            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / (s - 1);
                Color interior = ny > 0.5f
                    ? Color.Lerp(midBlue, topBlue, (ny - 0.5f) * 2f)
                    : Color.Lerp(botBlue, midBlue, ny * 2f);

                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    int d = Mathf.Min(dx, dy);

                    // Clean 6px chamfered rounded outer silhouette
                    if (dx + dy < 6) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d == 0 || dx + dy == 6) { tex.SetPixel(x, y, outerDark); continue; }
                    // Crisp 2px bright silver-white outer hairline
                    if (d == 1 || d == 2 || dx + dy == 7 || dx + dy == 8)
                    {
                        tex.SetPixel(x, y, Color.Lerp(silverMid, silverHi, ny * 0.65f + (d == 1 ? 0.35f : 0f)));
                        continue;
                    }
                    // Subtle dark inner groove (1px)
                    if (d == 3 || dx + dy == 9) { tex.SetPixel(x, y, new Color(0.03f, 0.06f, 0.16f, 0.90f)); continue; }
                    // Delicate fine corner flourish ornament
                    if (dx <= 11 && dy <= 11)
                    {
                        int cd = dx + dy;
                        if (cd == 12 || cd == 13 || (dx == 5 && dy <= 9) || (dy == 5 && dx <= 9))
                        {
                            tex.SetPixel(x, y, new Color(0.86f, 0.90f, 0.98f, 0.82f));
                            continue;
                        }
                    }
                    // Ultra-subtle inner top highlight sheen
                    Color c = interior;
                    if (dy == 4 && y > s / 2) c = Color.Lerp(c, new Color(0.45f, 0.65f, 1.0f, 0.95f), 0.22f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateRoundedGlowBox(bool isGoldActive)
        {
            const int s = 64;
            const int b = 14;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            Color rim = isGoldActive ? new Color(1.0f, 0.88f, 0.45f, 1.0f) : new Color(0.55f, 0.66f, 0.88f, 0.45f);
            Color glow = isGoldActive ? new Color(1.0f, 0.82f, 0.30f, 0.30f) : new Color(0.20f, 0.32f, 0.64f, 0.08f);
            Color fill = isGoldActive ? new Color(0.16f, 0.25f, 0.54f, 0.48f) : new Color(0.06f, 0.11f, 0.28f, 0.30f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    int d = Mathf.Min(dx, dy);
                    if (dx + dy < 7) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d <= 1 || dx + dy == 7) { tex.SetPixel(x, y, new Color(rim.r, rim.g, rim.b, rim.a * 0.42f)); continue; }
                    if (d == 2 || d == 3 || dx + dy == 8 || dx + dy == 9) { tex.SetPixel(x, y, rim); continue; }
                    if (d <= 6) { tex.SetPixel(x, y, Color.Lerp(fill, glow, (7 - d) / 4f)); continue; }
                    tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateChevronBannerSprite()
        {
            const int w = 256;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float distMid = Mathf.Abs(ny - 0.5f) * 2f; // 0 at center, 1 at top/bottom
                int tipX = w - 4 - Mathf.RoundToInt(distMid * 28f);
                Color bg = Color.Lerp(new Color(0.05f, 0.10f, 0.28f, 0.92f), new Color(0.14f, 0.25f, 0.58f, 0.92f), ny);

                for (int x = 0; x < w; x++)
                {
                    if (x > tipX) { tex.SetPixel(x, y, Color.clear); continue; }
                    bool isRim = y <= 2 || y >= h - 3 || (tipX - x) <= 2;
                    tex.SetPixel(x, y, isRim ? new Color(0.88f, 0.92f, 1.0f, 0.94f) : bg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateDiamondFrameSprite(bool isGold)
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = s * 0.5f;
            Color rimCol = isGold ? new Color(1.0f, 0.88f, 0.42f, 1f) : new Color(0.86f, 0.90f, 0.98f, 0.96f);
            Color outerCol = isGold ? new Color(0.95f, 0.72f, 0.20f, 0.55f) : new Color(0.04f, 0.06f, 0.14f, 0.85f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float manh = Mathf.Abs(x - half) + Mathf.Abs(y - half);
                    float rOuter = half - 3f;
                    float rInner = half - 8.5f;
                    if (manh > rOuter + 2.5f) tex.SetPixel(x, y, Color.clear);
                    else if (manh > rOuter) tex.SetPixel(x, y, outerCol);
                    else if (manh >= rInner) tex.SetPixel(x, y, rimCol);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateDiamondMaskSprite()
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float manh = Mathf.Abs(x - half) + Mathf.Abs(y - half);
                    tex.SetPixel(x, y, manh <= half - 7f ? Color.white : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateAzureSelectStripSprite()
        {
            const int w = 256;
            const int h = 44;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                bool line = y == 0 || y == h - 1;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float fade = nx < 0.55f ? 1f : Mathf.Clamp01(1f - (nx - 0.55f) / 0.45f);
                    if (line)
                        tex.SetPixel(x, y, new Color(0.62f, 0.84f, 1.0f, 0.65f * fade));
                    else
                        tex.SetPixel(x, y, new Color(0.24f, 0.52f, 0.96f, 0.55f * fade));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateGoldPointerSprite()
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(x - half) * 0.9f + Mathf.Abs(y - half) * 1.15f;
                    if (d <= 9.5f)
                        tex.SetPixel(x, y, d < 5.2f ? Color.white : new Color(1f, 0.86f, 0.34f, 1f));
                    else if (d <= 12f)
                        tex.SetPixel(x, y, new Color(1f, 0.76f, 0.18f, 0.45f));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateVerticalTargetArrowSprite()
        {
            const int w = 48;
            const int h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float cx = w * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    // Top elongated diamond (y = 32..68) + bottom sharp downward chevron (y = 6..28)
                    bool inDiamond = y >= 32 && y <= 68 && (dx / 12f + Mathf.Abs(y - 50f) / 18f) <= 1.0f;
                    bool inChevron = y >= 8 && y <= 28 && dx <= (y - 8) * 0.72f && dx >= (y - 16) * 0.72f;
                    if (inDiamond)
                    {
                        float inner = dx / 12f + Mathf.Abs(y - 50f) / 18f;
                        tex.SetPixel(x, y, inner < 0.55f ? Color.white : new Color(1f, 0.86f, 0.36f, 1f));
                    }
                    else if (inChevron)
                    {
                        tex.SetPixel(x, y, new Color(1f, 0.90f, 0.44f, 1f));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSpeedPillSprite()
        {
            const int w = 96;
            const int h = 44;
            const int r = 20;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float halfH = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float cx = x < halfH ? halfH : (x > w - halfH ? w - halfH : x);
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(cx, halfH));
                    if (dist > halfH - 0.5f) tex.SetPixel(x, y, Color.clear);
                    else if (dist > halfH - 2.2f) tex.SetPixel(x, y, new Color(0.88f, 0.92f, 1.0f, 0.92f));
                    else
                    {
                        Color bg = Color.Lerp(new Color(0.05f, 0.09f, 0.24f, 0.84f), new Color(0.14f, 0.22f, 0.46f, 0.84f), ny);
                        tex.SetPixel(x, y, bg);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, 4, r, 4));
        }

        private static Sprite CreateButtonSprite()
        {
            const int w = 64;
            const int h = 48;
            const int b = 10;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    int d = Mathf.Min(dx, dy);
                    if (dx + dy < 4) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d == 0 || dx + dy == 4) { tex.SetPixel(x, y, new Color(0.04f, 0.08f, 0.22f, 0.95f)); continue; }
                    if (d == 1 || dx + dy == 5) { tex.SetPixel(x, y, new Color(0.86f, 0.90f, 0.98f, 0.90f)); continue; }
                    float sheen = ny > 0.55f ? Mathf.Lerp(0.86f, 1.0f, (ny - 0.55f) / 0.45f) : Mathf.Lerp(0.68f, 0.86f, ny / 0.55f);
                    tex.SetPixel(x, y, new Color(sheen, sheen, sheen, 0.96f));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateThinBarSprite(bool isTrack)
        {
            const int w = 32;
            const int h = 10;
            const int b = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < 2) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (isTrack)
                    {
                        bool rim = dx == 0 || dy == 0;
                        tex.SetPixel(x, y, rim ? new Color(0.86f, 0.90f, 0.98f, 0.72f) : Color.white);
                    }
                    else
                    {
                        float gloss = ny > 0.55f ? 1.15f : Mathf.Lerp(0.80f, 1.0f, ny / 0.55f);
                        tex.SetPixel(x, y, new Color(Mathf.Min(1f, gloss), Mathf.Min(1f, gloss), Mathf.Min(1f, gloss), 1f));
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, 2, b, 2));
        }

        private static Texture2D CreateMagicRingTexture()
        {
            const int s = 512;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, mipChain: true)
            {
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 16
            };
            float half = (s - 1) * 0.5f;
            float SmoothStep01(float edge0, float edge1, float x)
            {
                float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
                return t * t * (3f - 2f * t);
            }
            float SmoothBand(float d, float halfW, float feather)
            {
                return 1f - SmoothStep01(halfW, halfW + feather, Mathf.Abs(d));
            }

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    if (r > 0.985f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Razor-sharp geometric double-ring filigree (zero wide Gaussian fog smudge!)
                    float outerRing = SmoothBand(r - 0.86f, 0.013f, 0.007f);
                    float innerRing = SmoothBand(r - 0.74f, 0.006f, 0.005f) * 0.82f;

                    // 4 crisp cardinal diamond compass markers on the outer ring
                    float dxA = Mathf.Abs(nx), dyA = Mathf.Abs(ny);
                    float dCard1 = Mathf.Abs(dxA - 0.86f) + dyA;
                    float dCard2 = dxA + Mathf.Abs(dyA - 0.86f);
                    float dCard = Mathf.Min(dCard1, dCard2);
                    float cardinal = 1f - SmoothStep01(0.036f, 0.044f, dCard);

                    // 8 crisp architectural compass tick bridges between inner & outer rings
                    float ang = Mathf.Atan2(ny, nx);
                    float sector = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, Mathf.Round(ang * Mathf.Rad2Deg / 45f) * 45f));
                    float tickRadial = (1f - SmoothStep01(0.855f, 0.868f, r)) * SmoothStep01(0.735f, 0.748f, r);
                    float ticks = (1f - SmoothStep01(1.0f, 1.7f, sector)) * tickRadial * 0.88f;

                    // Tight subtle micro-halo right along the crisp ring (sigma=0.024 -> clean luminance, zero blur blob!)
                    float tightHalo = Mathf.Exp(-Mathf.Pow((r - 0.86f) / 0.024f, 2f)) * 0.24f;

                    float alpha = Mathf.Clamp01(Mathf.Max(Mathf.Max(outerRing, innerRing), Mathf.Max(cardinal, ticks)) + tightHalo * (1f - outerRing));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply(updateMipmaps: true);
            return tex;
        }

        private static Texture2D CreateContactShadowTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    tex.SetPixel(x, y, new Color(0.02f, 0.02f, 0.06f, Mathf.Clamp01(1f - r * r) * 0.58f));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateBokehOrbTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = r >= 1f ? 0f : Mathf.SmoothStep(1f, 0.72f, r) * (0.65f + 0.35f * Mathf.Clamp01(r));
                    tex.SetPixel(x, y, new Color(1f, 0.95f, 0.78f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Sprite Build16x16Icon(string[] rows, System.Func<char, Color> palette, string name)
        {
            const int s = 16;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = name,
            };
            for (int y = 0; y < s; y++)
            {
                string row = rows[s - 1 - y];
                for (int x = 0; x < s; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    tex.SetPixel(x, y, ch == '.' ? Color.clear : palette(ch));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 16f);
        }

        private static Sprite CreatePixelIconSword()
        {
            string[] rows =
            {
                "............kk..",
                "...........kWWk.",
                "..........kWSSk.",
                ".........kWSSk..",
                "........kWSSk...",
                ".......kWSSk....",
                "......kWSSk.....",
                ".....kWSSk......",
                "...kkWSSk.......",
                "..kGGWkk........",
                "...kGGk.........",
                "..kBkkGk........",
                ".kBBk.kk........",
                "kGBk............",
                ".kk.............",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.08f, 0.09f, 0.16f, 1f),
                'W' => new Color(0.95f, 0.98f, 1.00f, 1f),
                'S' => new Color(0.68f, 0.78f, 0.92f, 1f),
                'G' => new Color(0.96f, 0.78f, 0.28f, 1f),
                'B' => new Color(0.56f, 0.34f, 0.18f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_Sword");
        }

        private static Sprite CreatePixelIconBook()
        {
            string[] rows =
            {
                "................",
                "..kkkk....kkkk..",
                ".kPPPPk..kPPPPk.",
                "kPWWWPPkkPPWWWPk",
                "kPWCCWPkkPWCCWPk",
                "kPWWWWPkkPWWWWPk",
                "kPWCCWPkkPWCCWPk",
                "kPWWWWPkkPWWWWPk",
                "kPWWWWPkkPWWWWPk",
                "kPPPPPPkkPPPPPPk",
                "kBBBBBBkkBBBBBBk",
                ".kBBBBGkkGBBBBk.",
                "..kkkkGkkGkkkk..",
                "......kkkk......",
                "................",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.10f, 0.08f, 0.14f, 1f),
                'P' => new Color(0.94f, 0.88f, 0.74f, 1f),
                'W' => new Color(1.00f, 0.98f, 0.92f, 1f),
                'C' => new Color(0.32f, 0.72f, 0.96f, 1f),
                'B' => new Color(0.54f, 0.30f, 0.18f, 1f),
                'G' => new Color(0.96f, 0.78f, 0.28f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_MagicBook");
        }

        private static Sprite CreatePixelIconPotion()
        {
            string[] rows =
            {
                "......kkkk......",
                ".....kBBBBk.....",
                "......kBBk......",
                ".....kSSSSk.....",
                "......kSSk......",
                ".....kSPPSk.....",
                "....kSWPPPSk....",
                "...kSWPPPPPSk...",
                "...kSWPPPPPSk...",
                "...kSPPPPPDSk...",
                "...kSPPPPPDSk...",
                "....kSPPPDSk....",
                ".....kSDDSk.....",
                "......kkkk......",
                "................",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.10f, 0.06f, 0.16f, 1f),
                'B' => new Color(0.72f, 0.48f, 0.24f, 1f),
                'S' => new Color(0.82f, 0.88f, 0.98f, 1f),
                'W' => new Color(0.98f, 0.86f, 1.00f, 1f),
                'P' => new Color(0.76f, 0.30f, 0.92f, 1f),
                'D' => new Color(0.46f, 0.14f, 0.66f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_Potion");
        }

        private static Sprite CreatePixelIconShield()
        {
            string[] rows =
            {
                "....kkkkkkkk....",
                "..kkGGGGGGGGkk..",
                ".kGGBBBBBBBBGk..",
                ".kGBBWWWWWWBGk..",
                ".kGBBWCCCCWBGk..",
                ".kGBBWCCCCWBGk..",
                ".kGBBWWWWWWBGk..",
                ".kGBBBBBBBBBGk..",
                "..kGBBBGGBBGk...",
                "..kGBBBGGBBGk...",
                "...kGBBBBBGk....",
                "....kGBBBGk.....",
                ".....kGBGk......",
                "......kGk.......",
                ".......k........",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.08f, 0.08f, 0.14f, 1f),
                'G' => new Color(0.96f, 0.78f, 0.28f, 1f),
                'B' => new Color(0.24f, 0.42f, 0.76f, 1f),
                'W' => new Color(0.92f, 0.96f, 1.00f, 1f),
                'C' => new Color(0.42f, 0.76f, 0.98f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_Shield");
        }

        private static Sprite CreatePixelIconBoot()
        {
            string[] rows =
            {
                "................",
                "......kkkkk.....",
                ".....kLLLLLk....",
                ".....kLBBBLk....",
                ".....kLBBBGk....",
                "..kk.kLBBBLk....",
                ".kWWk.kLBBBk....",
                ".....kLBBBBkk...",
                "..kkkLBBBBBBBk..",
                "....kLBBBBBBBBk.",
                "....kLBBBBBBBBk.",
                "....kDDDDDDDDDk.",
                ".....kkkkkkkkk..",
                "................",
                "................",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.10f, 0.07f, 0.06f, 1f),
                'L' => new Color(0.84f, 0.62f, 0.36f, 1f),
                'B' => new Color(0.62f, 0.38f, 0.20f, 1f),
                'D' => new Color(0.36f, 0.22f, 0.14f, 1f),
                'G' => new Color(0.96f, 0.80f, 0.30f, 1f),
                'W' => new Color(0.86f, 0.94f, 1.00f, 0.85f),
                _ => Color.clear
            }, "JRPG_Icon_Boot");
        }

        private static Sprite CreatePixelIconClock()
        {
            string[] rows =
            {
                ".....kkkkkk.....",
                "......kSSk......",
                "....kkSSSSkk....",
                "...kSSWWWWSSk...",
                "..kSWWWkkWWWSk..",
                "..kSWWWkWWWWSk..",
                ".kSWWWWkWWWWWSk.",
                ".kSWWWWkkkkWWSk.",
                ".kSWWWWWWWWWWSk.",
                ".kSWWWWWWWWWWSk.",
                "..kSWWWWWWWWSk..",
                "..kSWWWWWWWWSk..",
                "...kSSWWWWSSk...",
                "....kkSSSSkk....",
                "......kkkk......",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.10f, 0.14f, 0.28f, 1f),
                'S' => new Color(0.84f, 0.90f, 1.00f, 1f),
                'W' => new Color(0.98f, 0.99f, 1.00f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_Clock");
        }

        // =========================================================================
        // CINEMA HD-2D BATTLE UI ART KIT (Obsidian Velvet & Antique Champagne Gold)
        // =========================================================================

        private static Sprite CreateCinemaObsidianPanel(float opacity, bool cornerRivets)
        {
            const int s = 128;
            const int b = 22;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = cornerRivets ? "CinemaBattle_GlassPanel" : "CinemaBattle_DetailPanel",
            };

            Color topBg = new Color(0.075f, 0.105f, 0.195f, opacity);
            Color midBg = new Color(0.045f, 0.068f, 0.138f, Mathf.Min(0.96f, opacity + 0.03f));
            Color botBg = new Color(0.025f, 0.038f, 0.088f, Mathf.Min(0.97f, opacity + 0.05f));
            Color goldTop = new Color(0.95f, 0.84f, 0.54f, 0.96f);
            Color goldBot = new Color(0.56f, 0.43f, 0.22f, 0.86f);
            Color outerShadow = new Color(0.01f, 0.015f, 0.04f, 0.88f);
            Color innerGroove = new Color(0.015f, 0.02f, 0.05f, 0.82f);

            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / (s - 1);
                Color interior = ny > 0.5f
                    ? Color.Lerp(midBg, topBg, (ny - 0.5f) * 2f)
                    : Color.Lerp(botBg, midBg, ny * 2f);
                Color goldRim = Color.Lerp(goldBot, goldTop, Mathf.Pow(ny, 0.7f));

                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    int d = Mathf.Min(dx, dy);
                    int cd = dx + dy;

                    if (cd < 8) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d == 0 || cd == 8) { tex.SetPixel(x, y, outerShadow); continue; }
                    if (d == 1 || d == 2 || cd == 9 || cd == 10)
                    {
                        float spec = (d == 1 || cd == 9) ? 1.0f : 0.72f;
                        tex.SetPixel(x, y, new Color(goldRim.r * spec, goldRim.g * spec, goldRim.b * spec, goldRim.a));
                        continue;
                    }
                    if (d == 3 || cd == 11) { tex.SetPixel(x, y, innerGroove); continue; }

                    // Delicate antique-gold chamfered filigree pin in each corner
                    if (cornerRivets && dx <= 12 && dy <= 12)
                    {
                        bool pin = (Mathf.Abs(dx - 8) + Mathf.Abs(dy - 8)) <= 2;
                        bool brace = (dx == 5 && dy >= 5 && dy <= 11) || (dy == 5 && dx >= 5 && dx <= 11);
                        if (pin)
                        {
                            tex.SetPixel(x, y, new Color(0.98f, 0.88f, 0.58f, 0.92f));
                            continue;
                        }
                        if (brace)
                        {
                            tex.SetPixel(x, y, new Color(0.84f, 0.70f, 0.40f, 0.55f));
                            continue;
                        }
                    }

                    Color c = interior;
                    if (dy == 4 && y > s / 2)
                        c = Color.Lerp(c, new Color(0.96f, 0.86f, 0.58f, opacity), 0.24f);
                    else if (dy <= 10 && y > s / 2)
                        c = Color.Lerp(c, new Color(0.28f, 0.42f, 0.74f, opacity), (11 - dy) * 0.018f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // mode: 0=Idle, 1=ActiveGold, 2=DangerRed, 3=DownedSlate, 4=AllyTargetJade
        private static Sprite CreateCinemaHeroCardSprite(int mode)
        {
            const int s = 96;
            const int b = 18;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = $"CinemaBattle_HeroCard_{mode}",
            };

            Color topBg, botBg, rimTop, rimBot, innerGlow;
            switch (mode)
            {
                case 1: // Active Gold
                    topBg = new Color(0.13f, 0.16f, 0.28f, 0.93f);
                    botBg = new Color(0.05f, 0.07f, 0.15f, 0.96f);
                    rimTop = new Color(1.00f, 0.90f, 0.52f, 1.00f);
                    rimBot = new Color(0.88f, 0.64f, 0.22f, 0.96f);
                    innerGlow = new Color(1.00f, 0.84f, 0.34f, 0.30f);
                    break;
                case 2: // Danger Crimson
                    topBg = new Color(0.22f, 0.07f, 0.11f, 0.91f);
                    botBg = new Color(0.08f, 0.03f, 0.06f, 0.95f);
                    rimTop = new Color(1.00f, 0.44f, 0.42f, 1.00f);
                    rimBot = new Color(0.76f, 0.18f, 0.22f, 0.94f);
                    innerGlow = new Color(1.00f, 0.28f, 0.30f, 0.28f);
                    break;
                case 3: // Downed Slate
                    topBg = new Color(0.06f, 0.07f, 0.10f, 0.80f);
                    botBg = new Color(0.03f, 0.04f, 0.06f, 0.88f);
                    rimTop = new Color(0.46f, 0.49f, 0.58f, 0.68f);
                    rimBot = new Color(0.28f, 0.30f, 0.38f, 0.62f);
                    innerGlow = new Color(0f, 0f, 0f, 0f);
                    break;
                case 4: // Ally Target Jade
                    topBg = new Color(0.07f, 0.20f, 0.24f, 0.92f);
                    botBg = new Color(0.03f, 0.10f, 0.14f, 0.96f);
                    rimTop = new Color(0.42f, 1.00f, 0.86f, 1.00f);
                    rimBot = new Color(0.20f, 0.74f, 0.72f, 0.96f);
                    innerGlow = new Color(0.32f, 0.96f, 0.82f, 0.28f);
                    break;
                default: // Idle Obsidian
                    topBg = new Color(0.07f, 0.10f, 0.19f, 0.86f);
                    botBg = new Color(0.03f, 0.05f, 0.11f, 0.92f);
                    rimTop = new Color(0.76f, 0.68f, 0.48f, 0.78f);
                    rimBot = new Color(0.40f, 0.38f, 0.46f, 0.62f);
                    innerGlow = new Color(0.55f, 0.68f, 0.95f, 0.06f);
                    break;
            }

            bool thickRim = mode == 1 || mode == 2 || mode == 4;
            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / (s - 1);
                Color bg = Color.Lerp(botBg, topBg, ny);
                Color rim = Color.Lerp(rimBot, rimTop, ny);
                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    int d = Mathf.Min(dx, dy);
                    int cd = dx + dy;

                    if (cd < 7) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d == 0 || cd == 7)
                    {
                        tex.SetPixel(x, y, thickRim ? new Color(rim.r, rim.g, rim.b, 0.46f) : new Color(0.01f, 0.015f, 0.04f, 0.84f));
                        continue;
                    }
                    if (d == 1 || (thickRim && d == 2) || cd == 8 || (thickRim && cd == 9))
                    {
                        tex.SetPixel(x, y, rim);
                        continue;
                    }
                    if (d <= 6 && innerGlow.a > 0.01f)
                    {
                        float t = (7 - d) / 5f;
                        tex.SetPixel(x, y, Color.Lerp(bg, new Color(innerGlow.r, innerGlow.g, innerGlow.b, bg.a), t * innerGlow.a));
                        continue;
                    }
                    Color c = bg;
                    if (dy == 3 && y > s / 2) c = Color.Lerp(c, rimTop, thickRim ? 0.30f : 0.14f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateCinemaCommandGlowSprite()
        {
            const int w = 256;
            const int h = 48;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                bool isBorder = y == 0 || y == h - 1;
                float ny = (float)y / (h - 1);
                float centerBoost = 1f - Mathf.Abs(ny - 0.5f) * 0.42f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float fade = nx < 0.62f ? 1f : Mathf.Clamp01(1f - (nx - 0.62f) / 0.38f);
                    fade = fade * fade * (3f - 2f * fade);
                    if (x <= 3)
                    {
                        tex.SetPixel(x, y, new Color(1.00f, 0.86f, 0.42f, 0.98f));
                    }
                    else if (isBorder)
                    {
                        tex.SetPixel(x, y, new Color(0.96f, 0.84f, 0.48f, 0.76f * fade));
                    }
                    else
                    {
                        Color grad = Color.Lerp(new Color(0.56f, 0.42f, 0.16f, 0.48f), new Color(0.18f, 0.34f, 0.66f, 0.36f), nx);
                        tex.SetPixel(x, y, new Color(grad.r * centerBoost, grad.g * centerBoost, grad.b * centerBoost, grad.a * fade));
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCinemaRoundRibbonSprite()
        {
            const int w = 240;
            const int h = 56;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float distMid = Mathf.Abs(ny - 0.5f) * 2f;
                int tipX = w - 4 - Mathf.RoundToInt(distMid * 24f);
                Color bg = Color.Lerp(new Color(0.03f, 0.05f, 0.12f, 0.90f), new Color(0.10f, 0.14f, 0.25f, 0.88f), ny);
                Color gold = Color.Lerp(new Color(0.66f, 0.50f, 0.24f, 0.92f), new Color(0.96f, 0.85f, 0.52f, 0.98f), ny);
                for (int x = 0; x < w; x++)
                {
                    if (x > tipX) { tex.SetPixel(x, y, Color.clear); continue; }
                    bool outer = y == 0 || y == h - 1 || (tipX - x) == 0;
                    bool rim = y == 1 || y == 2 || y == h - 2 || y == h - 3 || (tipX - x) <= 2;
                    if (outer) tex.SetPixel(x, y, new Color(0.01f, 0.015f, 0.04f, 0.85f));
                    else if (rim) tex.SetPixel(x, y, gold);
                    else tex.SetPixel(x, y, bg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCinemaPillSprite(bool activeGold)
        {
            const int w = 96;
            const int h = 44;
            const int r = 20;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float halfH = h * 0.5f;
            Color rimTop = activeGold ? new Color(1.00f, 0.90f, 0.50f, 1.00f) : new Color(0.88f, 0.78f, 0.52f, 0.88f);
            Color rimBot = activeGold ? new Color(0.86f, 0.60f, 0.20f, 0.96f) : new Color(0.48f, 0.42f, 0.30f, 0.80f);
            Color bgTop = activeGold ? new Color(0.28f, 0.20f, 0.08f, 0.90f) : new Color(0.09f, 0.13f, 0.24f, 0.84f);
            Color bgBot = activeGold ? new Color(0.14f, 0.10f, 0.04f, 0.94f) : new Color(0.03f, 0.05f, 0.12f, 0.90f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                Color rim = Color.Lerp(rimBot, rimTop, ny);
                Color bg = Color.Lerp(bgBot, bgTop, ny);
                for (int x = 0; x < w; x++)
                {
                    float cx = x < halfH ? halfH : (x > w - halfH ? w - halfH : x);
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(cx, halfH));
                    if (dist > halfH - 0.5f) tex.SetPixel(x, y, Color.clear);
                    else if (dist > halfH - 2.3f) tex.SetPixel(x, y, rim);
                    else tex.SetPixel(x, y, bg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, 4, r, 4));
        }

        private static Sprite CreateCinemaEnemyPlateSprite(bool selected)
        {
            const int w = 96;
            const int h = 48;
            const int b = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color rim = selected ? new Color(0.98f, 0.84f, 0.44f, 0.96f) : new Color(0.68f, 0.66f, 0.62f, 0.48f);
            Color bgTop = selected ? new Color(0.08f, 0.07f, 0.14f, 0.88f) : new Color(0.04f, 0.05f, 0.10f, 0.70f);
            Color bgBot = selected ? new Color(0.03f, 0.03f, 0.07f, 0.94f) : new Color(0.02f, 0.02f, 0.05f, 0.78f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                Color bg = Color.Lerp(bgBot, bgTop, ny);
                for (int x = 0; x < w; x++)
                {
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    int d = Mathf.Min(dx, dy);
                    if (dx + dy < 5) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d == 0 || dx + dy == 5) { tex.SetPixel(x, y, new Color(0.01f, 0.01f, 0.03f, 0.82f)); continue; }
                    if (d == 1 || dx + dy == 6 || (selected && d == 2)) { tex.SetPixel(x, y, rim); continue; }
                    tex.SetPixel(x, y, bg);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateSoftRoundedBadgeSprite()
        {
            const int s = 32;
            const int b = 8;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    if (dx + dy < 4) { tex.SetPixel(x, y, Color.clear); continue; }
                    bool border = dx == 0 || dy == 0 || dx + dy == 4;
                    tex.SetPixel(x, y, border ? new Color(1f, 1f, 1f, 0.55f) : Color.white);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreatePortraitWellSprite()
        {
            const int s = 64;
            const int b = 10;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    int dx = Mathf.Min(x, s - 1 - x);
                    int dy = Mathf.Min(y, s - 1 - y);
                    int d = Mathf.Min(dx, dy);
                    if (dx + dy < 4) { tex.SetPixel(x, y, Color.clear); continue; }
                    if (d == 0 || dx + dy == 4) { tex.SetPixel(x, y, new Color(0.84f, 0.72f, 0.44f, 0.58f)); continue; }
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half * 1.08f)) / half;
                    float glow = Mathf.Clamp01(1f - r * 0.85f);
                    Color center = new Color(0.16f, 0.22f, 0.38f, 0.92f);
                    Color edge = new Color(0.03f, 0.05f, 0.11f, 0.96f);
                    Color c = Color.Lerp(edge, center, glow * (0.65f + 0.35f * ny));
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateBottomVignetteSprite()
        {
            const int w = 8;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0 = bottom, 1 = top
                float a = Mathf.Pow(1f - ny, 1.85f) * 0.52f;
                Color c = new Color(0.02f, 0.03f, 0.07f, a);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCinemaDiamondFrame(Color rimCol, Color outerCol, bool brightGlow)
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = s * 0.5f;
            float outerExtra = brightGlow ? 4.5f : 2.5f;
            float rOuter = half - 4.5f;
            float rInner = half - (brightGlow ? 10.5f : 9.0f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float manh = Mathf.Abs(x - half) + Mathf.Abs(y - half);
                    if (manh > rOuter + outerExtra) tex.SetPixel(x, y, Color.clear);
                    else if (manh > rOuter)
                    {
                        float f = 1f - (manh - rOuter) / outerExtra;
                        tex.SetPixel(x, y, new Color(outerCol.r, outerCol.g, outerCol.b, outerCol.a * f));
                    }
                    else if (manh >= rInner)
                    {
                        float hi = y > half ? 1.08f : 0.90f;
                        tex.SetPixel(x, y, new Color(Mathf.Min(1f, rimCol.r * hi), Mathf.Min(1f, rimCol.g * hi), Mathf.Min(1f, rimCol.b * hi), rimCol.a));
                    }
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreatePixelIconBuffAtk()
        {
            string[] rows =
            {
                ".......kk.......",
                "......kRRk......",
                ".....kRWWk......",
                "....kRRWWkk.....",
                "...kRRkWWkRk....",
                "..kRRk.kWkkRk...",
                "...kk..kWk.kk...",
                ".......kWk......",
                "......kGGWk.....",
                ".....kGGGGk.....",
                "......kGGk......",
                "......kBBk......",
                "......kBBk......",
                ".....kGGGGk.....",
                "......kkkk......",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.10f, 0.04f, 0.06f, 1f),
                'R' => new Color(1.00f, 0.36f, 0.32f, 1f),
                'W' => new Color(1.00f, 0.94f, 0.84f, 1f),
                'G' => new Color(1.00f, 0.80f, 0.30f, 1f),
                'B' => new Color(0.62f, 0.34f, 0.16f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_BuffAtk");
        }

        private static Sprite CreatePixelIconBuffDef()
        {
            string[] rows =
            {
                "....kkkkkkkk....",
                "..kkGGGGGGGGkk..",
                ".kGGBBWWWWBBGk..",
                ".kGBBWWCCWWBGk..",
                ".kGBWCCCCCCWBk..",
                ".kGBWCCWWCCWBk..",
                ".kGBWCCCCCCWBk..",
                ".kGBBWWCCWWBGk..",
                "..kGBBBCCBBGk...",
                "..kGBBCCCCBGk...",
                "...kGBBBBBGk....",
                "....kGBBBGk.....",
                ".....kGBGk......",
                "......kGk.......",
                ".......k........",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.06f, 0.09f, 0.18f, 1f),
                'G' => new Color(0.96f, 0.84f, 0.42f, 1f),
                'B' => new Color(0.24f, 0.56f, 0.96f, 1f),
                'C' => new Color(0.56f, 0.88f, 1.00f, 1f),
                'W' => new Color(0.96f, 0.99f, 1.00f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_BuffDef");
        }

        private static Sprite CreatePixelIconBuffSpd()
        {
            string[] rows =
            {
                "........kkk.....",
                ".......kGGk.....",
                "......kGWWk.....",
                ".....kGWWk......",
                "....kGWWkk......",
                "...kGWWWGGkk....",
                "..kGWWWWWWWGk...",
                "...kkkkkGWWk....",
                ".......kGWWk....",
                "......kGWWk.....",
                ".....kGWWk......",
                "....kGWWk.......",
                "...kGWWk........",
                "...kGGk.........",
                "....kk..........",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.04f, 0.14f, 0.12f, 1f),
                'G' => new Color(0.32f, 0.96f, 0.74f, 1f),
                'W' => new Color(0.94f, 1.00f, 0.86f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_BuffSpd");
        }

        private static Sprite CreatePixelIconBossCrown()
        {
            string[] rows =
            {
                "................",
                ".......kk.......",
                "..kk..kGGk..kk..",
                ".kGGk.kGWk.kGGk.",
                ".kGWkkGWWGkGWk..",
                ".kGWWGWRRWGWWk..",
                ".kGWWWRRRRWWGk..",
                ".kGGGGWRRWGGGk..",
                ".kGGRGGGGGGGRk..",
                "..kGGGGGGGGGGk..",
                "..kBBBBBBBBBBk..",
                "..kkkkkkkkkkkk..",
                "................",
                "................",
                "................",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.14f, 0.05f, 0.05f, 1f),
                'G' => new Color(1.00f, 0.82f, 0.30f, 1f),
                'W' => new Color(1.00f, 0.96f, 0.76f, 1f),
                'R' => new Color(0.96f, 0.24f, 0.28f, 1f),
                'B' => new Color(0.64f, 0.42f, 0.14f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_BossCrown");
        }

        private static Sprite CreatePixelIconSparkleStar()
        {
            string[] rows =
            {
                ".......kk.......",
                "......kGGk......",
                "......kWWk......",
                ".....kGWWGk.....",
                ".....kGWWGk.....",
                "...kkGWWWWGkk...",
                ".kkGGGWWWWGGGkk.",
                "kGWWWWWWWWWWWWGk",
                ".kkGGGWWWWGGGkk.",
                "...kkGWWWWGkk...",
                ".....kGWWGk.....",
                ".....kGWWGk.....",
                "......kWWk......",
                "......kGGk......",
                ".......kk.......",
                "................",
            };
            return Build16x16Icon(rows, c => c switch
            {
                'k' => new Color(0.32f, 0.20f, 0.04f, 0.92f),
                'G' => new Color(1.00f, 0.82f, 0.32f, 1f),
                'W' => new Color(1.00f, 0.98f, 0.86f, 1f),
                _ => Color.clear
            }, "JRPG_Icon_SparkleStar");
        }

        // =========================================================================
        // BORDERLESS EDITORIAL BATTLE UI KIT (Ink Veils, Tapering Hairlines, Star4)
        // =========================================================================

        private static Sprite CreateRadialVeilSprite(int w, int h, float cxNorm, float cyNorm, float rxNorm, float ryNorm, float peakAlpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float dx = (nx - cxNorm) / Mathf.Max(0.01f, rxNorm);
                    float dy = (ny - cyNorm) / Mathf.Max(0.01f, ryNorm);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : Mathf.Pow(1f - r, 1.55f) * peakAlpha;
                    tex.SetPixel(x, y, new Color(0.024f, 0.036f, 0.058f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateBottomInkStripSprite()
        {
            const int w = 8;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top
                float a;
                if (ny < 0.45f)
                {
                    a = Mathf.Lerp(0.96f, 0.90f, ny / 0.45f);
                }
                else if (ny < 0.72f)
                {
                    float t = Mathf.SmoothStep(0f, 1f, (ny - 0.45f) / 0.27f);
                    a = Mathf.Lerp(0.90f, 0.46f, t);
                }
                else
                {
                    float t = (ny - 0.72f) / 0.28f;
                    a = Mathf.Lerp(0.46f, 0f, Mathf.Pow(t, 1.35f));
                }
                Color c = new Color(0.018f, 0.026f, 0.044f, a);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Bespoke 9-sliced Crystalline Astral Active Turn Card Frame directly echoing the active hero's
        /// pure luminous white-core + electric ice-cyan silhouette aura (HD2DHeroTurnAura & FeatheredBustActiveMaterial):
        /// - Razor-straight 1.4px pure ice-white architectural hairline border with reinforced luminous L-corners & inset filigree ticks
        /// - Silky 15px outer electric ice-cyan/azure glow bloom fading smoothly to 0 alpha (zero chopped edge, zero curve illusion)
        /// - Airy translucent nocturnal-sapphire interior (alpha ~0.24) + delicate inner crystalline edge rim (zero solid opaque box, zero muddy yellow-on-green!)
        /// </summary>
        private static Sprite CreateActiveCardHighlightSprite()
        {
            const int s = 160;
            const float pad = 14f;
            const float center = (s - 1) * 0.5f; // 79.5
            const float halfExt = center - pad;   // 65.5 (crisp frame at [14..145])
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float SmoothStep01(float e0, float e1, float v)
            {
                float t = Mathf.Clamp01((v - e0) / Mathf.Max(1e-5f, e1 - e0));
                return t * t * (3f - 2f * t);
            }

            Color coreWhite = new Color(0.96f, 0.99f, 1.00f, 1f);
            Color iceCyan   = new Color(0.42f, 0.86f, 1.00f, 1f);
            Color deepAzure = new Color(0.18f, 0.60f, 1.00f, 1f);
            Color glassInk  = new Color(0.025f, 0.065f, 0.145f, 1f);

            for (int y = 0; y < s; y++)
            {
                float ay = Mathf.Abs(y - center);
                float qy = ay - halfExt;
                float dyCorner = Mathf.Abs(ay - halfExt);

                for (int x = 0; x < s; x++)
                {
                    float ax = Mathf.Abs(x - center);
                    float qx = ax - halfExt;
                    float dxCorner = Mathf.Abs(ax - halfExt);

                    float outD = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
                    float inD = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float sdf = outD + inD; // <0 inside, 0 on crisp frame border, >0 outside in glow halo

                    // Clean minimalist crystalline active-turn frame (ZERO inner corner clutter, razor-thin ~1.2px single hairline!)
                    bool isHorizEdge = Mathf.Abs(qy) <= Mathf.Abs(qx);
                    float cornerGlow = Mathf.Clamp01(
                        (1f - SmoothStep01(10f, 18f, halfExt - ax)) * (1f - SmoothStep01(10f, 18f, halfExt - ay)));

                    // 1) Airy nocturnal-sapphire interior glass + subtle inner ice-cyan crystal rim
                    float insideMask = 1f - SmoothStep01(-0.5f, 0.5f, sdf);
                    float inDepth = Mathf.Max(0f, -sdf);
                    float innerRim = Mathf.Exp(-Mathf.Pow(inDepth / 3.4f, 2f)) * 0.11f * insideMask;
                    float topGlass = Mathf.Pow(Mathf.Clamp01((y - pad) / (2f * halfExt)), 3.0f) * 0.04f * insideMask;
                    float baseA = 0.18f * insideMask;

                    // 2) Razor-thin pure ice-white single hairline (~1.2px clean architectural border)
                    float lineHalfW = isHorizEdge ? 0.44f : 0.38f;
                    float lineMask = 1f - SmoothStep01(lineHalfW, lineHalfW + 0.56f, Mathf.Abs(sdf));
                    float railWeight = Mathf.Lerp(isHorizEdge ? 0.92f : 0.76f, 1.00f, cornerGlow * 0.5f);
                    float coreA = Mathf.Clamp01(lineMask * railWeight);

                    // 3) Refined restrained electric ice-cyan outer glow halo
                    float outFade = 1f - SmoothStep01(pad - 3.5f, pad - 0.5f, outD);
                    float tightHalo = Mathf.Exp(-Mathf.Pow(Mathf.Max(0f, sdf) / 2.1f, 2f)) * 0.34f * outFade;
                    float wideHalo  = Mathf.Exp(-Mathf.Pow(Mathf.Max(0f, sdf) / 5.0f, 2f)) * 0.14f * outFade;
                    float haloA = (sdf >= -0.5f ? Mathf.Clamp01(Mathf.Max(tightHalo, wideHalo)) : 0f);

                    // Composite layers cleanly (premultiplied-safe over transparent background)
                    float r = glassInk.r * baseA + iceCyan.r * (innerRim + topGlass);
                    float g = glassInk.g * baseA + iceCyan.g * (innerRim + topGlass);
                    float b = glassInk.b * baseA + iceCyan.b * (innerRim + topGlass);
                    float a = Mathf.Clamp01(baseA + innerRim + topGlass);

                    // Blend outer ice-cyan -> deep azure bloom halo behind crisp hairline
                    if (haloA > 0.0001f)
                    {
                        float haloMix = Mathf.Clamp01(tightHalo / Mathf.Max(0.001f, tightHalo + wideHalo));
                        Color hCol = Color.Lerp(deepAzure, iceCyan, haloMix);
                        float addA = haloA * (1f - a);
                        r += hCol.r * addA;
                        g += hCol.g * addA;
                        b += hCol.b * addA;
                        a = Mathf.Clamp01(a + addA);
                    }

                    // Overlay crisp luminous pure white-ice single hairline on top
                    if (coreA > 0.001f)
                    {
                        Color lineCol = Color.Lerp(iceCyan, coreWhite, Mathf.Max(isHorizEdge ? 0.84f : 0.64f, cornerGlow * 0.9f));
                        r = Mathf.Lerp(r, lineCol.r, coreA);
                        g = Mathf.Lerp(g, lineCol.g, coreA);
                        b = Mathf.Lerp(b, lineCol.b, coreA);
                        a = Mathf.Max(a, coreA);
                    }

                    if (a > 0.0005f)
                        tex.SetPixel(x, y, new Color(Mathf.Clamp01(r / Mathf.Max(a, 0.25f)), Mathf.Clamp01(g / Mathf.Max(a, 0.25f)), Mathf.Clamp01(b / Mathf.Max(a, 0.25f)), a));
                    else
                        tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(42, 42, 42, 42));
        }

        /// <summary>
        /// Laser-straight horizontal drop-shadow directly under an elevated active hero card (+16px floating depth).
        /// </summary>
        private static Sprite CreateHeroLiftShadowSprite()
        {
            const int w = 8;
            const int h = 24;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top (card underside)
                float vMask = Mathf.Pow(ny, 1.6f);
                Color c = new Color(0.005f, 0.008f, 0.016f, 0.74f * vMask);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateVictoryLetterboxVeilSprite()
        {
            const int w = 8;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top
                float a;
                if (ny < 0.20f) a = Mathf.Lerp(0.36f, 0.93f, Mathf.SmoothStep(0f, 1f, ny / 0.20f));
                else if (ny > 0.80f) a = Mathf.Lerp(0.90f, 0.28f, Mathf.SmoothStep(0f, 1f, (ny - 0.80f) / 0.20f));
                else a = Mathf.Lerp(0.93f, 0.90f, (ny - 0.20f) / 0.60f);
                Color c = new Color(0.022f, 0.032f, 0.052f, a);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // mode: 0=fadeRight, 1=fadeLeft, 2=centerSymmetric
        private static Sprite CreateHorizontalHairlineSprite(int mode)
        {
            const int w = 256;
            const int h = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / (w - 1);
                float a;
                if (mode == 0)
                {
                    a = nx < 0.65f ? Mathf.Lerp(0.94f, 0.44f, nx / 0.65f) : Mathf.Lerp(0.44f, 0f, (nx - 0.65f) / 0.35f);
                }
                else if (mode == 1)
                {
                    float rx = 1f - nx;
                    a = rx < 0.65f ? Mathf.Lerp(0.82f, 0.36f, rx / 0.65f) : Mathf.Lerp(0.36f, 0f, (rx - 0.65f) / 0.35f);
                }
                else
                {
                    float d = Mathf.Abs(nx - 0.5f) * 2f;
                    a = Mathf.Pow(1f - d, 1.15f) * 0.96f;
                }
                Color col = Color.Lerp(new Color(0.85f, 0.73f, 0.48f, a), new Color(0.99f, 0.92f, 0.71f, a), a);
                for (int y = 0; y < h; y++)
                {
                    float vy = (y == 1 || y == 2) ? 1f : 0.26f;
                    tex.SetPixel(x, y, new Color(col.r, col.g, col.b, col.a * vy));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateVerticalHairlineSprite()
        {
            const int w = 4;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float d = Mathf.Abs(ny - 0.5f) * 2f;
                float a = Mathf.Pow(1f - d, 1.35f) * 0.56f;
                for (int x = 0; x < w; x++)
                {
                    float vx = (x == 1 || x == 2) ? 1f : 0.25f;
                    tex.SetPixel(x, y, new Color(0.89f, 0.78f, 0.55f, a * vx));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Option 4 Approved Crisp 4-Point Astrolabe Star Cursor (锐利四芒星徽):
        /// sharp concave celestial star in warm champagne gold with luminous white core.
        /// </summary>
        private static Sprite CreateCrispStar4Sprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            float outerR = half * 0.90f;
            float waist = 0.24f; // crisp sharp 4-point star waist ratio
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float ax = Mathf.Abs(x - half) / outerR;
                    float ay = Mathf.Abs(y - half) / outerR;
                    // Exact 4-point astroid / concave star field: (ax^0.55 + ay^0.55) <= 1 with sharp needle tips
                    float starField = Mathf.Pow(ax + 1e-4f, 0.54f) + Mathf.Pow(ay + 1e-4f, 0.54f);
                    float diag = (ax + ay);
                    float core = Mathf.Sqrt(ax * ax + ay * ay);
                    float inside = Mathf.Clamp01((1.02f - starField) * 9.5f);
                    float glow = Mathf.Exp(-core * 3.0f) * 0.28f;
                    if (inside > 0.01f)
                    {
                        float whiteCore = Mathf.Clamp01(1f - core / (waist * 1.15f));
                        Color c = Color.Lerp(new Color(0.98f, 0.89f, 0.64f, 1f), Color.white, whiteCore * 0.92f);
                        c.a = Mathf.Clamp01(inside);
                        tex.SetPixel(x, y, c);
                    }
                    else if (glow > 0.01f && diag < 1.15f)
                    {
                        tex.SetPixel(x, y, new Color(0.98f, 0.86f, 0.52f, glow));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSmallSolidDiamondSprite()
        {
            const int s = 24;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            float r = half - 2.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Abs(x - half) + Mathf.Abs(y - half);
                    float a = Mathf.Clamp01((r - d) * 1.3f);
                    tex.SetPixel(x, y, a > 0.01f ? new Color(0.96f, 0.85f, 0.58f, a) : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateAstrolabeNeedleSprite()
        {
            const int w = 52;
            const int h = 88;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float cx = (w - 1) * 0.5f;
            float dCy = 66f; // top hollow diamond center
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    Color outC = Color.clear;

                    // 1. Hollow antique-gold diamond at top (r=13) + bright core dot
                    float dDia = dx / 11f + Mathf.Abs(y - dCy) / 14f;
                    float diaRim = Mathf.Clamp01(1f - Mathf.Abs(dDia - 1.0f) * 6.5f);
                    float diaFill = dDia < 0.92f ? 0.22f : 0f;
                    float coreDot = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(cx, dCy)) / 4.2f);
                    if (diaRim > 0f || diaFill > 0f || coreDot > 0f)
                    {
                        float a = Mathf.Clamp01(Mathf.Max(diaRim, Mathf.Max(diaFill, coreDot)));
                        outC = Color.Lerp(new Color(0.96f, 0.86f, 0.58f, a), new Color(1f, 0.97f, 0.88f, a), coreDot);
                    }

                    // 2. Slender tapering vertical stem (y = 16..50)
                    if (y >= 15 && y <= 50 && dx < 2.2f)
                    {
                        float stemA = Mathf.Clamp01(1f - dx / 1.4f) * Mathf.Lerp(0.25f, 0.92f, (y - 15f) / 35f);
                        if (stemA > outC.a) outC = new Color(0.96f, 0.86f, 0.58f, stemA);
                    }

                    // 3. Sharp downward chevron V tip (y = 12..26)
                    if (y >= 11 && y <= 27)
                    {
                        float lineDist = Mathf.Abs(dx - (y - 12f) * 0.78f);
                        if (lineDist < 2.2f && y >= 12)
                        {
                            float chevA = Mathf.Clamp01(1f - lineDist / 1.8f);
                            if (chevA > outC.a) outC = new Color(0.98f, 0.89f, 0.62f, chevA);
                        }
                    }

                    tex.SetPixel(x, y, outC);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSpeedDiamondClockSprite()
        {
            const int s = 48;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * 0.5f;
            float r = c - 4f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float manh = Mathf.Abs(dx) + Mathf.Abs(dy);
                    float rimA = Mathf.Clamp01(1f - Mathf.Abs(manh - r) * 0.65f);
                    // Clock hands: 12 o'clock vertical (dx~0, dy in 0..9) + 4 o'clock diagonal
                    float hand1 = (dy >= -1f && dy <= 9.5f) ? Mathf.Clamp01(1f - Mathf.Abs(dx) * 0.72f) : 0f;
                    float t2 = Mathf.Clamp01((dx * 0.85f - dy * 0.52f) / 8.5f);
                    float dist2 = Vector2.Distance(new Vector2(dx, dy), new Vector2(0.85f, -0.52f) * (t2 * 8.5f));
                    float hand2 = Mathf.Clamp01(1f - dist2 * 0.68f);
                    float a = Mathf.Clamp01(Mathf.Max(rimA * 0.90f, Mathf.Max(hand1, hand2)));
                    Color col = (hand1 > 0.3f || hand2 > 0.3f)
                        ? new Color(0.98f, 0.92f, 0.74f, a)
                        : new Color(0.90f, 0.79f, 0.53f, a);
                    tex.SetPixel(x, y, a > 0.01f ? col : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateEtchedBuffDiamondSprite(Color rimColor)
        {
            const int s = 48;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * 0.5f;
            float r = c - 3.2f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float manh = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    if (manh > r + 2.0f) tex.SetPixel(x, y, Color.clear);
                    else if (Mathf.Abs(manh - r) <= 2.0f)
                    {
                        float a = Mathf.Clamp01(1f - Mathf.Abs(manh - r) / 2.2f);
                        tex.SetPixel(x, y, new Color(rimColor.r, rimColor.g, rimColor.b, rimColor.a * a));
                    }
                    else
                    {
                        tex.SetPixel(x, y, new Color(0.035f, 0.048f, 0.082f, 0.88f));
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateVictoryOrnamentSprite()
        {
            const int w = 512;
            const int h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float dy = Mathf.Abs(y - cy);
                    Color c = Color.clear;

                    // Symmetrical tapering outer gold lines (dx in 22..252)
                    if (dx >= 22f && dy < 1.8f)
                    {
                        float lineFade = Mathf.Clamp01(1f - (dx - 22f) / (cx - 22f));
                        float lineY = Mathf.Clamp01(1f - dy / 1.4f);
                        c = new Color(0.95f, 0.84f, 0.58f, lineFade * lineY * 0.90f);
                    }

                    // Flanking subtle dots at dx = 15
                    float dotDist = Vector2.Distance(new Vector2(dx, dy), new Vector2(15f, 0f));
                    if (dotDist < 2.6f)
                    {
                        float da = Mathf.Clamp01(1f - dotDist / 2.4f) * 0.78f;
                        if (da > c.a) c = new Color(0.92f, 0.80f, 0.52f, da);
                    }

                    // Central hollow diamond (r = 9.5) + luminous center dot
                    float manh = dx + dy;
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(manh - 9.5f) / 1.8f);
                    float fill = manh < 8.5f ? 0.24f : 0f;
                    float core = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), Vector2.zero) / 3.2f);
                    float dA = Mathf.Clamp01(Mathf.Max(rim, Mathf.Max(fill, core)));
                    if (dA > c.a)
                        c = Color.Lerp(new Color(0.95f, 0.84f, 0.56f, dA), new Color(1f, 0.97f, 0.88f, dA), core);

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateColoredRadialAuraSprite(Color tint)
        {
            const int w = 128;
            const int h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float ey = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ny / 0.18f))
                         * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - ny) / 0.18f));
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float ex = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(nx / 0.14f))
                             * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - nx) / 0.14f));
                    float dx = (nx - 0.44f) / 0.46f;
                    float dy = (ny - 0.46f) / 0.46f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r >= 1f ? 0f : Mathf.Pow(1f - r, 1.55f) * tint.a * ex * ey;
                    tex.SetPixel(x, y, new Color(tint.r, tint.g, tint.b, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateHairlineMicroBoxSprite()
        {
            const int s = 32;
            const int b = 6;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool rim = x == 0 || y == 0 || x == s - 1 || y == s - 1;
                    tex.SetPixel(x, y, rim ? new Color(0.89f, 0.78f, 0.57f, 0.52f) : new Color(0.04f, 0.06f, 0.09f, 0.44f));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite CreateWireDiamondFrame(Color rimCol, Color outerCol, float rimThickness, bool doubleOuterRing)
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            float rRim = doubleOuterRing ? (half - 10f) : (half - 6f);
            float rOuterRing = half - 3.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float manh = Mathf.Abs(x - half) + Mathf.Abs(y - half);
                    Color c = Color.clear;

                    float dMain = Mathf.Abs(manh - rRim);
                    if (dMain <= rimThickness + 1.2f)
                    {
                        float a = Mathf.Clamp01(1f - Mathf.Max(0f, dMain - rimThickness * 0.5f) / 1.4f);
                        c = new Color(rimCol.r, rimCol.g, rimCol.b, rimCol.a * a);
                    }
                    else if (manh > rRim && manh < rRim + 4.5f)
                    {
                        float g = 1f - (manh - rRim) / 4.5f;
                        c = new Color(outerCol.r, outerCol.g, outerCol.b, outerCol.a * g);
                    }

                    if (doubleOuterRing)
                    {
                        float dOut = Mathf.Abs(manh - rOuterRing);
                        if (dOut <= 1.6f)
                        {
                            float oa = Mathf.Clamp01(1f - dOut / 1.6f) * 0.42f;
                            if (oa > c.a) c = new Color(rimCol.r, rimCol.g, rimCol.b, oa);
                        }
                    }

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        // =========================================================================
        // GLOBAL EDITORIAL UI KIT (Issue #63: Title Veil, Dialogue Veil, Octagon Bezel, Touch Joystick)
        // =========================================================================

        private static Sprite CreateTitleLeftInkVeilSprite()
        {
            const int w = 256;
            const int h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top
                float botA = ny < 0.24f ? Mathf.Lerp(0.84f, 0f, Mathf.SmoothStep(0f, 1f, ny / 0.24f)) : 0f;
                float topA = ny > 0.82f ? Mathf.Lerp(0f, 0.34f, Mathf.SmoothStep(0f, 1f, (ny - 0.82f) / 0.18f)) : 0f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float leftA;
                    if (nx < 0.30f) leftA = Mathf.Lerp(0.86f, 0.64f, nx / 0.30f);
                    else if (nx < 0.56f) leftA = Mathf.Lerp(0.64f, 0.14f, Mathf.SmoothStep(0f, 1f, (nx - 0.30f) / 0.26f));
                    else if (nx < 0.76f) leftA = Mathf.Lerp(0.14f, 0f, Mathf.SmoothStep(0f, 1f, (nx - 0.56f) / 0.20f));
                    else leftA = 0f;

                    // Combine left-side ink veil with subtle top/bottom cinema framing (right castle stays crystal clear!)
                    float a = 1f - (1f - leftA) * (1f - botA) * (1f - topA);
                    tex.SetPixel(x, y, new Color(0.025f, 0.020f, 0.056f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateFieldCornerVeilSprite(bool isRight)
        {
            const int w = 256;
            const int h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top
                // Strong sunlit-proof obsidian plateau across the full HUD text zone (ny=0.40..1.0), then feather smoothly to 0
                float vy = ny >= 0.42f
                    ? Mathf.Lerp(0.92f, 0.98f, (ny - 0.42f) / 0.58f)
                    : Mathf.SmoothStep(0f, 0.92f, ny / 0.42f);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float distFromCorner = isRight ? (1f - nx) : nx;
                    float vx = distFromCorner <= 0.72f
                        ? Mathf.Lerp(1.0f, 0.88f, distFromCorner / 0.72f)
                        : Mathf.SmoothStep(0.88f, 0f, (distFromCorner - 0.72f) / 0.28f);
                    float a = vx * vy;
                    tex.SetPixel(x, y, new Color(0.014f, 0.020f, 0.038f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateFieldDialogueVeilSprite()
        {
            const int w = 8;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top
                float a;
                // Crisp, deep cinematic narrative band (solid-core lower 68% so dialogue reads clearly on any lit backdrop,
                // then clean rapid feather above without fogging half the screen!)
                if (ny < 0.68f) a = Mathf.Lerp(0.97f, 0.92f, ny / 0.68f);
                else if (ny < 0.86f) a = Mathf.Lerp(0.92f, 0.44f, Mathf.SmoothStep(0f, 1f, (ny - 0.68f) / 0.18f));
                else a = Mathf.Lerp(0.44f, 0f, Mathf.SmoothStep(0f, 1f, (ny - 0.86f) / 0.14f));
                Color c = new Color(0.014f, 0.018f, 0.034f, a);
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateOctagonGoldBezelSprite()
        {
            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            float rOuter = half - 5f;
            float rInner = half - 13f;
            const float invSqrt2 = 0.70710678f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float ax = Mathf.Abs(x - half);
                    float ay = Mathf.Abs(y - half);
                    // Regular octagon SDF distance (inradius = r)
                    float octDist = Mathf.Max(Mathf.Max(ax, ay), (ax + ay) * invSqrt2);

                    Color c = Color.clear;

                    // Outer crisp 2px champagne-gold hairline
                    float dOut = Mathf.Abs(octDist - rOuter);
                    if (dOut <= 2.4f)
                    {
                        float a = Mathf.Clamp01(1f - dOut / 2.2f) * 0.90f;
                        c = new Color(0.93f, 0.83f, 0.60f, a);
                    }

                    // Inner whisper-thin 1.2px secondary gold hairline
                    float dIn = Mathf.Abs(octDist - rInner);
                    if (dIn <= 1.6f)
                    {
                        float a = Mathf.Clamp01(1f - dIn / 1.5f) * 0.42f;
                        if (a > c.a) c = new Color(0.92f, 0.82f, 0.58f, a);
                    }

                    // Delicate cardinal diamond anchor pins (South, West, East; North has "北" label)
                    float dSouth = Mathf.Abs(x - half) + Mathf.Abs(y - (half - rOuter));
                    float dWest  = Mathf.Abs(x - (half - rOuter)) + Mathf.Abs(y - half);
                    float dEast  = Mathf.Abs(x - (half + rOuter)) + Mathf.Abs(y - half);
                    float dPin = Mathf.Min(dSouth, Mathf.Min(dWest, dEast));
                    if (dPin <= 6.2f)
                    {
                        float a = Mathf.Clamp01((6.2f - dPin) / 1.8f) * 0.94f;
                        c = new Color(0.98f, 0.91f, 0.70f, Mathf.Max(c.a, a));
                    }

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateJoystickRingSprite()
        {
            const int s = 192;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            float rOuter = half - 6f;
            float rInner = half - 14f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.clear;
                    if (r < rOuter)
                    {
                        // Soft obsidian radial tint inside ring
                        float fillA = Mathf.Lerp(0.28f, 0.14f, r / rOuter);
                        c = new Color(0.03f, 0.045f, 0.08f, fillA);
                    }
                    float dOut = Mathf.Abs(r - rOuter);
                    if (dOut <= 2.2f)
                    {
                        float a = Mathf.Clamp01(1f - dOut / 2.0f) * 0.76f;
                        c = Color.Lerp(c, new Color(0.94f, 0.83f, 0.58f, 1f), a);
                        c.a = Mathf.Max(c.a, a);
                    }
                    float dIn = Mathf.Abs(r - rInner);
                    if (dIn <= 1.4f)
                    {
                        float a = Mathf.Clamp01(1f - dIn / 1.3f) * 0.28f;
                        c = Color.Lerp(c, new Color(0.94f, 0.83f, 0.58f, 1f), a);
                        c.a = Mathf.Max(c.a, a);
                    }
                    // 4 tiny cardinal ticks on outer ring
                    float dN = Mathf.Abs(dx) + Mathf.Abs(dy - rOuter);
                    float dS = Mathf.Abs(dx) + Mathf.Abs(dy + rOuter);
                    float dW = Mathf.Abs(dx + rOuter) + Mathf.Abs(dy);
                    float dE = Mathf.Abs(dx - rOuter) + Mathf.Abs(dy);
                    float dTick = Mathf.Min(Mathf.Min(dN, dS), Mathf.Min(dW, dE));
                    if (dTick <= 5f)
                    {
                        float a = Mathf.Clamp01((5f - dTick) / 1.6f) * 0.86f;
                        c = new Color(0.98f, 0.90f, 0.68f, Mathf.Max(c.a, a));
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateJoystickKnobSprite()
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            float rOuter = half - 4f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.clear;
                    if (r <= rOuter)
                    {
                        float core = Mathf.Clamp01(1f - r / rOuter);
                        c = new Color(0.92f, 0.80f, 0.52f, 0.24f + core * 0.28f);
                    }
                    float dRim = Mathf.Abs(r - rOuter);
                    if (dRim <= 2.4f)
                    {
                        float a = Mathf.Clamp01(1f - dRim / 2.2f) * 0.92f;
                        c = new Color(0.98f, 0.90f, 0.68f, Mathf.Max(c.a, a));
                    }
                    float manh = Mathf.Abs(dx) + Mathf.Abs(dy);
                    if (manh <= 8.5f)
                    {
                        float a = Mathf.Clamp01((8.5f - manh) / 2.0f) * 0.95f;
                        c = new Color(1f, 0.97f, 0.86f, Mathf.Max(c.a, a));
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSoftGoldDustSprite()
        {
            const int s = 32;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float half = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float r = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float a = r >= 1f ? 0f : Mathf.Pow(1f - r, 2.2f);
                    tex.SetPixel(x, y, new Color(1f, 0.93f, 0.72f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Minimalist Borderless Editorial faceted diamond jewel (64x64 pure white luminance map, tinted cleanly via Image.color).
        /// Classic 4-facet beveled cut + crisp center table + hairline chamfer — zero noisy VFX texture clutter.
        /// </summary>
        private static Sprite CreateEditorialGemLitSprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * 0.5f;
            const float r = 21.5f;
            const float tableR = 9.4f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float manh = Mathf.Abs(dx) + Mathf.Abs(dy);
                    if (manh > r + 1.5f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float alpha = Mathf.Clamp01((r + 0.6f - manh) / 1.4f);
                    float lum;
                    if (manh <= tableR)
                    {
                        float sheen = Mathf.Clamp01(0.55f + (-dx + dy) / (tableR * 2.2f));
                        lum = Mathf.Lerp(0.91f, 1.00f, sheen);
                    }
                    else
                    {
                        if (dx <= 0f && dy >= 0f) lum = 0.94f;
                        else if (dx > 0f && dy >= 0f) lum = 0.78f;
                        else if (dx <= 0f && dy < 0f) lum = 0.70f;
                        else lum = 0.52f;

                        float axisDist = Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy));
                        if (axisDist < 1.1f)
                            lum = Mathf.Min(1.0f, lum + (1f - axisDist / 1.1f) * 0.08f);
                    }

                    float tableEdge = Mathf.Clamp01(1f - Mathf.Abs(manh - tableR) / 1.0f);
                    float outerEdge = Mathf.Clamp01(1f - Mathf.Abs(manh - (r - 0.8f)) / 1.1f);
                    lum = Mathf.Min(1.0f, lum + tableEdge * 0.11f + outerEdge * 0.14f);
                    tex.SetPixel(x, y, new Color(lum, lum, lum, alpha));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Minimalist hollow hairline diamond socket (64x64 pure white alpha map, matches BattleHairlineDiamond / BattleWireDiamond style).
        /// </summary>
        private static Sprite CreateEditorialGemEmptySprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float c = (s - 1) * 0.5f;
            const float r = 21.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float manh = Mathf.Abs(x - c) + Mathf.Abs(y - c);
                    float ringDist = Mathf.Abs(manh - r);
                    float ringA = ringDist <= 1.8f ? Mathf.Clamp01(1f - Mathf.Max(0f, ringDist - 0.55f) / 1.25f) : 0f;
                    float dotA = manh <= 3.6f ? Mathf.Clamp01((3.6f - manh) / 1.4f) * 0.42f : 0f;
                    float a = Mathf.Max(ringA, dotA);
                    tex.SetPixel(x, y, a > 0.005f ? new Color(1f, 1f, 1f, a) : Color.clear);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateTitleSaveDrawerVeilSprite()
        {
            const int w = 256;
            const int h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1); // 0=bottom, 1=top
                float botA = ny < 0.18f ? 0.72f * Mathf.Pow((0.18f - ny) / 0.18f, 1.4f) : 0f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float leftA;
                    if (nx <= 0.425f) leftA = Mathf.Lerp(0.89f, 0.85f, nx / 0.425f);
                    else if (nx <= 0.63f) leftA = Mathf.Lerp(0.85f, 0f, Mathf.SmoothStep(0f, 1f, (nx - 0.425f) / 0.205f));
                    else leftA = 0f;

                    float a = 1f - (1f - leftA) * (1f - botA);
                    tex.SetPixel(x, y, new Color(0.039f, 0.035f, 0.078f, a));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSaveCardFrameSprite(bool selected, bool empty)
        {
            const int s = 64;
            const int border = 12;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

            Color fill = selected
                ? new Color(0.102f, 0.114f, 0.188f, 0.78f)
                : (empty ? new Color(0.039f, 0.047f, 0.094f, 0.36f) : new Color(0.055f, 0.063f, 0.118f, 0.56f));
            Color edge = selected
                ? new Color(0.972f, 0.933f, 0.808f, 0.92f)
                : (empty ? new Color(0.573f, 0.588f, 0.675f, 0.18f) : new Color(0.753f, 0.690f, 0.541f, 0.30f));
            Color outerGlow = new Color(0.910f, 0.839f, 0.659f, selected ? 0.28f : 0f);
            Color leftAccent = new Color(0.965f, 0.855f, 0.549f, 1.0f);

            int pad = selected ? 2 : 1;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool outside = x < pad || x >= s - pad || y < pad || y >= s - pad;
                    if (outside)
                    {
                        bool isGlow = selected && (x == pad - 1 || x == s - pad || y == pad - 1 || y == s - pad)
                                      && x >= pad - 1 && x <= s - pad && y >= pad - 1 && y <= s - pad;
                        tex.SetPixel(x, y, isGlow ? outerGlow : Color.clear);
                        continue;
                    }

                    bool isBorder = x == pad || x == s - pad - 1 || y == pad || y == s - pad - 1;
                    bool isLeftAccent = selected && x >= pad && x <= pad + 2 && y > pad && y < s - pad - 1;
                    if (isLeftAccent)
                        tex.SetPixel(x, y, leftAccent);
                    else if (isBorder)
                        tex.SetPixel(x, y, edge);
                    else
                        tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateSaveCardSelectedSheenSprite()
        {
            const int w = 128;
            const int h = 4;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < w; x++)
            {
                float t = (float)x / (w - 1);
                float a = 0.135f * Mathf.Pow(1f - t, 2.2f);
                var c = new Color(0.973f, 0.878f, 0.596f, a);
                for (int y = 0; y < h; y++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Clean recessed obsidian-and-champagne-gold 9-slice HP bar groove:
        /// 1px deep obsidian outer shadow + 1px metallic rim + recessed dark track with 1px inner top shadow.
        /// </summary>
        private static Sprite CreateSculptedHpTrackSprite(bool selected)
        {
            const int w = 24;
            const int h = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color outerShadow = new Color(0.031f, 0.043f, 0.067f, 0.96f);
            Color rimTop = selected
                ? new Color(0.953f, 0.835f, 0.545f, 0.98f)
                : new Color(0.612f, 0.514f, 0.341f, 0.86f);
            Color rimSide = selected
                ? new Color(0.867f, 0.733f, 0.439f, 0.95f)
                : new Color(0.518f, 0.427f, 0.278f, 0.80f);
            Color innerTopShadow = new Color(0.016f, 0.020f, 0.035f, 0.96f);
            Color trackBg = new Color(0.055f, 0.063f, 0.094f, 0.92f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isOuter = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                    bool isRim = !isOuter && (x == 1 || x == w - 2 || y == 1 || y == h - 2);
                    if (isOuter)
                    {
                        tex.SetPixel(x, y, outerShadow);
                    }
                    else if (isRim)
                    {
                        tex.SetPixel(x, y, y == h - 2 ? rimTop : rimSide);
                    }
                    else if (y == h - 3)
                    {
                        tex.SetPixel(x, y, innerTopShadow);
                    }
                    else
                    {
                        tex.SetPixel(x, y, trackBg);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(4, 3, 4, 3));
        }

        /// <summary>
        /// Vertical 3-stop jewel sheen strip (soft top specular bevel -> rich body -> deep base shade).
        /// Multiply-tinted by Image.color for normal crimson or low-HP molten ember bars.
        /// </summary>
        private static Sprite CreateSculptedHpFillGradientSprite()
        {
            const int w = 4;
            const int h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int y = 0; y < h; y++)
            {
                // y=h-1 is top edge, y=0 is bottom edge
                float v = (float)y / (h - 1);
                Color c;
                if (v >= 0.86f)
                    c = new Color(1.00f, 0.94f, 0.90f, 1.0f); // crisp subtle top bevel highlight
                else if (v >= 0.45f)
                {
                    float t = (v - 0.45f) / 0.41f;
                    float l = Mathf.Lerp(0.84f, 0.96f, t);
                    c = new Color(l, l * 0.96f, l * 0.95f, 1.0f);
                }
                else
                {
                    float t = v / 0.45f;
                    float l = Mathf.Lerp(0.54f, 0.84f, t);
                    c = new Color(l, l * 0.90f, l * 0.92f, 1.0f);
                }
                for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
