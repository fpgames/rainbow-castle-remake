using System;
using System.Collections.Generic;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.HD2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Cinematic 4-Act Chapter 1 Finale &amp; "敬请期待" Director Sequence (Issue #101):
    /// Built on the exact same unified film &amp; typography playback system as Opening Cinema &amp; Field Dialogue:
    ///   Act 0: Live 3D SC1003 Rainbow Altar with ALL 4 pixel party heroes standing in formation before the blazing
    ///          twin Yellow &amp; Green volumetric gem pillars + unified DialoguePanel-style typewriter reading band.
    ///   Act 1: Dedicated full-screen Grand Companion Showcase featuring large lossless 1:1 HD cel portraits
    ///          (430-480px) over a twilight golden-emerald atmospheric stage + unified typewriter reading band.
    ///   Act 2: Blood-Eclipse Floating Castle horizon + unified RainbowBlackNarrationOverlay typewriter cinema beats.
    ///   Act 3: Interactive Borderless Editorial Completion Plaque ("虹辉初燃"), 7-gem faceted crest &amp; East Asia
    ///          Adventure Chronicle, Chapter 2 Northwest Continent Teaser ("敬请期待"), and Continue/Title choices.
    /// </summary>
    public sealed class RainbowChapter1EndingOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;
        public int CurrentAct => _currentAct;
        // Only hide top letterbox bar once full-screen Act 1 Showcase or Act 2/3 Horizon has finished dissolving to full opacity!
        public bool IsHorizonOpaque =>
            _currentAct >= 3
            || (_currentAct == 2 && _horizonCg != null && _horizonCg.alpha >= 0.99f)
            || (_currentAct == 1 && _showcaseCg != null && _showcaseCg.alpha >= 0.99f);
        public bool IsTypewriterDone => _typewriterDone;
        public string ActiveNarrationText => _fullNarrationText ?? "";

        public event Action OnContinueExploringRequested;
        public event Action OnReturnToTitleRequested;
        public event Action<bool> OnVisibilityChanged;

        private const float CharsPerSec = 36f; // Exact unified typewriter cadence (Acts 0 & 1 reading band)
        private const float Act0PostHoldSec = 2.6f;
        private const float Act1PostHoldSec = 2.8f;

        // Act 2 ("To Be Continued" epic epilogue): full-sentence cinema fade-in -> serene hold -> soft fade-out -> sky breath
        private const float Act2LeadInBeat0Sec = 0.30f;
        private const float Act2FadeInSec = 1.05f;
        private const float Act2HoldBeat0Sec = 2.15f;
        private const float Act2HoldBeat1Sec = 2.40f;
        private const float Act2FadeOutSec = 0.78f;
        private const float Act2BreathSec = 0.22f;
        private const float Act3PlaqueFadeInSec = 0.95f;
        private const float NarOverlineBaseY = 118f;
        private const float NarMainBaseY = -10f;

        private static readonly Color IvoryBright = new Color(0.99f, 0.98f, 0.94f, 1.00f);
        private static readonly Color IvoryIdle   = new Color(0.94f, 0.91f, 0.86f, 0.88f);
        private static readonly Color IvoryMuted  = new Color(0.82f, 0.80f, 0.77f, 0.72f);
        private static readonly Color GoldFocus   = new Color(0.97f, 0.87f, 0.58f, 1.00f);
        private static readonly Color GoldSub     = new Color(0.93f, 0.84f, 0.64f, 0.92f);
        private static readonly Color TopazYellow = new Color(1.00f, 0.88f, 0.30f, 1.00f);
        private static readonly Color JadeGreen   = new Color(0.28f, 0.94f, 0.60f, 1.00f);

        private sealed class FinaleChoiceRow
        {
            public GameObject Root;
            public Image Star;
            public Image ActiveRule;
            public Text Label;
            public Text Meta;
            public Action OnActivate;
        }

        private sealed class DustMote
        {
            public RectTransform Rect;
            public Image Img;
            public Vector2 BasePos;
            public float SpeedY;
            public float DriftAmp;
            public float Phase;
            public float BaseAlpha;
        }

        private sealed class ShowcaseHeroCard
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 BasePos;
            public float Delay;
        }

        private GameObject _root;
        private Font _font;

        // Unified DialoguePanel-style Bottom Cinema Reading Band (Acts 0 & 1)
        private GameObject _cinemaBandRoot;
        private CanvasGroup _cinemaBandCg;
        private Text _bandSpeakerText;
        private Text _bandBodyText;
        private Text _bandContinueHint;

        // Act 1: Dedicated Full-Screen Grand Companion Showcase (430-480px lossless HD cel art)
        private GameObject _showcaseRoot;
        private CanvasGroup _showcaseCg;
        private RectTransform _showcaseStageRect;
        private Transform _showcaseHeroesParent;
        private readonly List<ShowcaseHeroCard> _showcaseCards = new List<ShowcaseHeroCard>();

        // Acts 2 & 3: Blood-Eclipse Floating Castle Horizon Backdrop + Unified BlackNarration Playback
        private GameObject _horizonRoot;
        private CanvasGroup _horizonCg;
        private RectTransform _kvRect;
        private Image _horizonVeilImg;
        private GameObject _narrationGroup;
        private CanvasGroup _narrationCg;
        private CanvasGroup _narrationOverlineCg;
        private CanvasGroup _narrationMainCg;
        private Text _narrationOverline;
        private Text _narrationMain;
        private Text _narrationHint;

        // Act 3: Interactive Completion Plaque & Chapter 2 Teaser
        private GameObject _plaqueRoot;
        private CanvasGroup _plaqueCg;
        private Transform _chronicleBody;
        private Transform _choiceContainer;

        // Unified Top-Right Skip Control (matches RainbowBlackNarrationOverlay at exact 96/36 safe margin)
        private GameObject _skipHintRoot;

        private readonly List<FinaleChoiceRow> _choiceRows = new List<FinaleChoiceRow>();
        private readonly List<DustMote> _motes = new List<DustMote>();

        private HD2DCutsceneDirector _director;
        private ContentDatabase _db;
        private GameState _state;
        private int _currentAct = -1;
        private int _act2BeatIndex;
        private float _actElapsed;
        private float _altarCameraElapsed;
        private float _beatElapsed;
        private float _animTime;
        private float _navCooldown;
        private int _choiceCursorIdx;
        private bool _ended3dCinematography;

        // Unified typewriter playback state
        private string _fullNarrationText = "";
        private float _typewriterElapsed;
        private float _postTypewriterHold;
        private bool _typewriterDone = true;

        public void Initialize(Transform parentCanvas, Font uiFont)
        {
            var editorial = JRPGUiArt.EditorialFont;
            _font = editorial != null ? editorial : (uiFont != null ? uiFont : JRPGUiArt.GameFont);
            BuildUi(parentCanvas);
        }

        public void BeginSequence(HD2DCutsceneDirector director, ContentDatabase db, GameState state, int jumpToAct = -1)
        {
            if (_root == null) return;
            _director = director;
            _db = db;
            _state = state;
            _animTime = 0f;
            _choiceCursorIdx = 0;
            _ended3dCinematography = false;

            RebuildGrandShowcase();
            RebuildAdventureChronicle();
            RebuildPlaqueChoices();

            _root.SetActive(true);
            OnVisibilityChanged?.Invoke(true);

            // Play Suno V6 orchestral Sky Castle theme for true cinematic sweep
            HD2DAudioManager.Instance?.PlayFieldBgm(15, 700);
            HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal");

            if (jumpToAct >= 0 && jumpToAct <= 3)
            {
                if (jumpToAct == 0)
                {
                    _director?.BeginChapter1AltarCinematography(_db);
                }
                EnterAct(jumpToAct, instant: true);
            }
            else
            {
                _director?.BeginChapter1AltarCinematography(_db);
                EnterAct(0, instant: false);
            }
        }

        public void Hide()
        {
            if (_root == null) return;
            Cleanup3DCinematographyIfNeeded();
            bool wasVisible = _root.activeSelf;
            _root.SetActive(false);
            _currentAct = -1;
            _typewriterDone = true;
            if (wasVisible) OnVisibilityChanged?.Invoke(false);
        }

        /// <summary>
        /// Unified cutscene text advance API matching RainbowBlackNarrationOverlay &amp; RainbowUIManager:
        /// first press completes typewriter immediately; second press advances to the next beat/act.
        /// </summary>
        public bool TryCompleteOrAdvance()
        {
            if (!IsVisible || _currentAct < 0 || _currentAct >= 3) return false;
            if (!_typewriterDone)
            {
                CompleteTypewriterNow();
                return true;
            }
            AdvanceCurrentBeatOrAct();
            return true;
        }

        private void Cleanup3DCinematographyIfNeeded()
        {
            if (_ended3dCinematography) return;
            _ended3dCinematography = true;
            _director?.EndChapter1AltarCinematography();
        }

        private void StartTypewriter(string text, bool instant)
        {
            _fullNarrationText = text ?? "";
            _typewriterElapsed = 0f;
            _postTypewriterHold = 0f;
            _typewriterDone = instant || string.IsNullOrEmpty(_fullNarrationText);
            string shown = _typewriterDone ? _fullNarrationText : _fullNarrationText.Substring(0, 1);
            ApplyActiveNarrationDisplay(shown);
        }

        private void CompleteTypewriterNow()
        {
            _typewriterDone = true;
            _postTypewriterHold = 0f;
            ApplyActiveNarrationDisplay(_fullNarrationText);
            if (_currentAct == 2)
            {
                float leadIn = _act2BeatIndex == 0 ? Act2LeadInBeat0Sec : 0f;
                _beatElapsed = Mathf.Max(_beatElapsed, leadIn + Act2FadeInSec);
                ApplyAct2VisualState(masterAlpha: 1f, overlineAlpha: 1f, mainAlpha: 1f, overlineYOffset: 0f, mainYOffset: 0f, mainScale: 1f, hintAlpha: 0.92f);
            }
        }

        private void ApplyActiveNarrationDisplay(string visibleText)
        {
            if (_currentAct <= 1)
            {
                if (_bandBodyText != null) _bandBodyText.text = visibleText;
            }
            else if (_currentAct == 2)
            {
                if (_narrationMain != null) _narrationMain.text = visibleText;
            }
        }

        private void AdvanceCurrentBeatOrAct()
        {
            HD2DAudioManager.Instance?.PlayDialogBlip();
            if (_currentAct == 0)
            {
                EnterAct(1, instant: false);
            }
            else if (_currentAct == 1)
            {
                EnterAct(2, instant: false);
            }
            else if (_currentAct == 2)
            {
                if (_act2BeatIndex == 0)
                {
                    EnterAct2Beat(1, instant: false);
                }
                else
                {
                    EnterAct(3, instant: false);
                }
            }
        }

        private void EnterAct(int act, bool instant)
        {
            _currentAct = act;
            _actElapsed = instant ? 2.2f : 0f;
            _beatElapsed = instant ? 2.2f : 0f;
            _act2BeatIndex = 0;

            bool useReadingBand = act <= 1;
            // Keep Act 1 Showcase + Reading Band visible underneath during Act 1 -> Act 2 cross-dissolve so neither the 3D map nor bottom band snaps!
            bool keepShowcaseForDissolve = act == 2 && !instant && _showcaseRoot != null && _showcaseRoot.activeSelf;
            if (_showcaseRoot != null) _showcaseRoot.SetActive(act == 1 || keepShowcaseForDissolve);
            if (_cinemaBandRoot != null) _cinemaBandRoot.SetActive(useReadingBand || keepShowcaseForDissolve);
            if (_horizonRoot != null) _horizonRoot.SetActive(act >= 2);
            if (_narrationGroup != null) _narrationGroup.SetActive(act == 2);
            if (_plaqueRoot != null) _plaqueRoot.SetActive(act == 3);
            if (_skipHintRoot != null) _skipHintRoot.SetActive(act < 3);

            if (act == 0)
            {
                _altarCameraElapsed = instant ? 3.8f : 0f;
                if (_showcaseCg != null) _showcaseCg.alpha = 0f;
                if (_horizonCg != null) _horizonCg.alpha = 0f;
                if (_bandSpeakerText != null) _bandSpeakerText.text = "第一章  ·  东亚大陆篇";
                if (_cinemaBandCg != null) _cinemaBandCg.alpha = instant ? 1f : 0f;
                StartTypewriter("东亚的战尘渐息，黄宝石与绿宝石在天穹神坛重燃璀璨虹辉。", instant);
                _director?.UpdateChapter1AltarCamera(0, instant ? 0.85f : 0f);
            }
            else if (act == 1)
            {
                if (instant) Cleanup3DCinematographyIfNeeded();
                if (_showcaseCg != null) _showcaseCg.alpha = instant ? 1f : 0f;
                if (_bandSpeakerText != null) _bandSpeakerText.text = "同行之誓  ·  四道身影";
                // Keep bottom reading veil continuously opaque across Act 0 -> Act 1 (zero 1-frame veil blink!)
                if (_cinemaBandCg != null) _cinemaBandCg.alpha = 1f;
                foreach (var c in _showcaseCards)
                {
                    if (c.Group != null) c.Group.alpha = instant ? 1f : 0f;
                    if (c.Rect != null) c.Rect.anchoredPosition = instant ? c.BasePos : (c.BasePos + new Vector2(0f, -26f));
                }
                StartTypewriter("阿凯、丽莎、雷曼、艾亚并肩而行，照亮了重塑彩虹的第一步。", instant);
            }
            else if (act == 2)
            {
                Cleanup3DCinematographyIfNeeded();
                if (_horizonVeilImg != null) _horizonVeilImg.sprite = JRPGUiArt.TitleSaveDrawerVeil;
                if (_horizonCg != null) _horizonCg.alpha = instant ? 1f : 0f;
                EnterAct2Beat(0, instant);
            }
            else if (act == 3)
            {
                Cleanup3DCinematographyIfNeeded();
                if (_horizonVeilImg != null) _horizonVeilImg.sprite = JRPGUiArt.TitleSaveDrawerVeil;
                if (_horizonCg != null) _horizonCg.alpha = 1f;
                if (_plaqueCg != null) _plaqueCg.alpha = instant ? 1f : 0f;
                _typewriterDone = true;
                RefreshChoiceVisuals();
            }

            // Notify UIManager AFTER CanvasGroup alphas are initialized so IsHorizonOpaque never fires prematurely on Frame 0!
            OnVisibilityChanged?.Invoke(true);
        }

        private void EnterAct2Beat(int beatIdx, bool instant)
        {
            _act2BeatIndex = beatIdx;
            float leadIn = beatIdx == 0 ? Act2LeadInBeat0Sec : 0f;
            _beatElapsed = instant ? (leadIn + Act2FadeInSec + 0.5f) : 0f;
            _postTypewriterHold = 0f;
            _typewriterElapsed = 0f;

            string line;
            if (beatIdx == 0)
            {
                if (_narrationOverline != null) _narrationOverline.text = "亚辛大陆编年  ·  未竟之途";
                line = "然而，其余五颗彩虹宝石仍散落于亚辛大陆四方……";
            }
            else
            {
                if (_narrationOverline != null) _narrationOverline.text = "第二章预告  ·  西北大陆";
                line = "失踪的哥哥阿达，与安多鲁、索比伊两国的战云，\n正于西北传送阵的彼端静候。";
            }

            // Epic cinema title-card reveal: always assign the full centered sentence immediately (NO typewriter slicing!),
            // and animate via staggered fade-in -> serene hold -> soft fade-out -> sky breath.
            _fullNarrationText = line;
            _typewriterDone = instant;
            ApplyActiveNarrationDisplay(_fullNarrationText);
            if (instant)
                ApplyAct2VisualState(masterAlpha: 1f, overlineAlpha: 1f, mainAlpha: 1f, overlineYOffset: 0f, mainYOffset: 0f, mainScale: 1f, hintAlpha: 0.92f);
            else
                ApplyAct2VisualState(masterAlpha: 0f, overlineAlpha: 0f, mainAlpha: 0f, overlineYOffset: -10f, mainYOffset: -14f, mainScale: 0.982f, hintAlpha: 0f);
        }

        private void ApplyAct2VisualState(float masterAlpha, float overlineAlpha, float mainAlpha, float overlineYOffset, float mainYOffset, float mainScale, float hintAlpha)
        {
            if (_narrationCg != null) _narrationCg.alpha = masterAlpha;
            if (_narrationOverlineCg != null) _narrationOverlineCg.alpha = overlineAlpha;
            if (_narrationMainCg != null) _narrationMainCg.alpha = mainAlpha;
            if (_narrationOverline != null)
                _narrationOverline.rectTransform.anchoredPosition = new Vector2(0f, NarOverlineBaseY + overlineYOffset);
            if (_narrationMain != null)
            {
                _narrationMain.rectTransform.anchoredPosition = new Vector2(0f, NarMainBaseY + mainYOffset);
                _narrationMain.rectTransform.localScale = new Vector3(mainScale, mainScale, 1f);
            }
            if (_narrationHint != null)
            {
                var c = _narrationHint.color;
                c.a = hintAlpha;
                _narrationHint.color = c;
            }
        }

        private void Update()
        {
            if (!IsVisible) return;
            float dt = Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
            _animTime += dt;
            _actElapsed += dt;
            _beatElapsed += dt;
            if (_navCooldown > 0f) _navCooldown -= dt;

            AnimateBackdropAndMotes(dt);

            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (_currentAct >= 0 && _currentAct < 3)
            {
                if (CheckSkipKey(kb, pad))
                {
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    EnterAct(3, instant: false);
                    return;
                }

                // Unified typewriter progression for Acts 0 & 1 bottom reading band (Act 2 uses full-sentence epic fade-in/out!)
                if (_currentAct <= 1)
                {
                    if (!_typewriterDone)
                    {
                        _typewriterElapsed += dt;
                        int shown = Mathf.FloorToInt(_typewriterElapsed * CharsPerSec);
                        if (shown >= _fullNarrationText.Length)
                        {
                            _typewriterDone = true;
                            ApplyActiveNarrationDisplay(_fullNarrationText);
                        }
                        else
                        {
                            ApplyActiveNarrationDisplay(_fullNarrationText.Substring(0, Mathf.Max(1, shown)));
                        }
                    }
                    else
                    {
                        _postTypewriterHold += dt;
                    }

                    // Pulse continue hint once typewriter completes
                    float hintPulse = _typewriterDone ? (0.72f + 0.28f * Mathf.Sin(_animTime * 3.2f)) : 0.42f;
                    if (_bandContinueHint != null)
                    {
                        var c = _bandContinueHint.color;
                        c.a = hintPulse;
                        _bandContinueHint.color = c;
                    }
                }

                if (_actElapsed > 0.35f && CheckAdvanceKey(kb, pad))
                {
                    TryCompleteOrAdvance();
                    return;
                }
            }

            if (_currentAct == 0)
            {
                _altarCameraElapsed += dt;
                const float camDuration = 4.5f;
                _director?.UpdateChapter1AltarCamera(0, Mathf.Clamp01(_altarCameraElapsed / camDuration));
                if (_cinemaBandCg != null) _cinemaBandCg.alpha = Mathf.Clamp01(_actElapsed / 0.55f);

                if (_typewriterDone && _postTypewriterHold >= Act0PostHoldSec)
                {
                    EnterAct(1, instant: false);
                }
            }
            else if (_currentAct == 1)
            {
                float bgAlpha = Mathf.Clamp01(_actElapsed / 0.80f);
                if (_showcaseCg != null) _showcaseCg.alpha = bgAlpha;
                if (bgAlpha >= 0.99f)
                {
                    Cleanup3DCinematographyIfNeeded();
                }
                else
                {
                    // Continue the exact same monotonic camera glide underneath the dissolve — zero jump, zero reversal!
                    _altarCameraElapsed += dt;
                    const float camDuration = 4.5f;
                    _director?.UpdateChapter1AltarCamera(1, Mathf.Clamp01(_altarCameraElapsed / camDuration));
                }

                if (_cinemaBandCg != null) _cinemaBandCg.alpha = 1f;

                // Subtle theatrical Ken Burns drift + staggered entrance on the 4 large lossless portraits
                if (_showcaseStageRect != null)
                {
                    float scale = 1.00f + Mathf.Clamp01(_actElapsed / 6.5f) * 0.032f;
                    _showcaseStageRect.localScale = new Vector3(scale, scale, 1f);
                }
                foreach (var c in _showcaseCards)
                {
                    float u = Mathf.Clamp01((_actElapsed - c.Delay) / 0.55f);
                    float ease = 1f - Mathf.Pow(1f - u, 3f);
                    if (c.Group != null) c.Group.alpha = ease;
                    if (c.Rect != null)
                    {
                        float floatY = Mathf.Sin(_animTime * 1.15f + c.Delay * 3.1f) * 3.5f;
                        c.Rect.anchoredPosition = Vector2.Lerp(c.BasePos + new Vector2(0f, -26f), c.BasePos, ease) + new Vector2(0f, floatY * ease);
                    }
                }

                if (_typewriterDone && _postTypewriterHold >= Act1PostHoldSec)
                {
                    EnterAct(2, instant: false);
                }
            }
            else if (_currentAct == 2)
            {
                float hAlpha = Mathf.Clamp01(_actElapsed / 0.85f);
                if (_horizonCg != null) _horizonCg.alpha = hAlpha;
                if (hAlpha >= 0.99f)
                {
                    if (_showcaseRoot != null && _showcaseRoot.activeSelf) _showcaseRoot.SetActive(false);
                    if (_cinemaBandRoot != null && _cinemaBandRoot.activeSelf) _cinemaBandRoot.SetActive(false);
                }

                // Epic "To Be Continued" cinema title-card cadence: staggered fade-in -> serene hold -> soft fade-out -> sky breath
                float leadIn = _act2BeatIndex == 0 ? Act2LeadInBeat0Sec : 0f;
                float holdSec = _act2BeatIndex == 0 ? Act2HoldBeat0Sec : Act2HoldBeat1Sec;
                float t = _beatElapsed - leadIn;
                float fadeOutStart = Act2FadeInSec + holdSec;
                float fadeOutEnd = fadeOutStart + Act2FadeOutSec;
                float totalDur = fadeOutEnd + Act2BreathSec;
                float hintPulse = 0.72f + 0.28f * Mathf.Sin(_animTime * 3.0f);

                if (t <= 0f)
                {
                    ApplyAct2VisualState(0f, 0f, 0f, -10f, -14f, 0.982f, 0f);
                }
                else if (t < Act2FadeInSec)
                {
                    float ovU = Mathf.Clamp01(t / 0.72f);
                    float ovEase = 1f - Mathf.Pow(1f - ovU, 3f);
                    float mainU = Mathf.Clamp01((t - 0.18f) / (Act2FadeInSec - 0.18f));
                    float mainEase = 1f - Mathf.Pow(1f - mainU, 3f);
                    float hintU = Mathf.Clamp01((t - 0.65f) / 0.40f);
                    ApplyAct2VisualState(
                        masterAlpha: 1f,
                        overlineAlpha: ovEase,
                        mainAlpha: mainEase,
                        overlineYOffset: Mathf.Lerp(-10f, 0f, ovEase),
                        mainYOffset: Mathf.Lerp(-14f, 0f, mainEase),
                        mainScale: Mathf.Lerp(0.982f, 1.000f, mainEase),
                        hintAlpha: hintPulse * hintU);
                }
                else if (t < fadeOutStart)
                {
                    _typewriterDone = true;
                    float holdU = Mathf.Clamp01((t - Act2FadeInSec) / holdSec);
                    ApplyAct2VisualState(
                        masterAlpha: 1f,
                        overlineAlpha: 1f,
                        mainAlpha: 1f,
                        overlineYOffset: 0f,
                        mainYOffset: 0f,
                        mainScale: Mathf.Lerp(1.000f, 1.016f, holdU),
                        hintAlpha: hintPulse);
                }
                else if (t < fadeOutEnd)
                {
                    _typewriterDone = true;
                    float foU = Mathf.Clamp01((t - fadeOutStart) / Act2FadeOutSec);
                    float foEase = Mathf.SmoothStep(0f, 1f, foU);
                    ApplyAct2VisualState(
                        masterAlpha: 1f - foEase,
                        overlineAlpha: 1f,
                        mainAlpha: 1f,
                        overlineYOffset: Mathf.Lerp(0f, 8f, foEase),
                        mainYOffset: Mathf.Lerp(0f, 10f, foEase),
                        mainScale: Mathf.Lerp(1.016f, 1.025f, foEase),
                        hintAlpha: hintPulse * (1f - foEase));
                }
                else if (t < totalDur)
                {
                    _typewriterDone = true;
                    ApplyAct2VisualState(0f, 1f, 1f, 8f, 10f, 1.025f, 0f);
                }
                else
                {
                    if (_act2BeatIndex == 0) EnterAct2Beat(1, instant: false);
                    else EnterAct(3, instant: false);
                }
            }
            else if (_currentAct == 3)
            {
                if (_plaqueCg != null)
                {
                    float u = Mathf.Clamp01(_actElapsed / Act3PlaqueFadeInSec);
                    _plaqueCg.alpha = 1f - Mathf.Pow(1f - u, 3f);
                }
                HandlePlaqueNavigation(kb, pad);
            }
        }

        private void HandlePlaqueNavigation(Keyboard kb, Gamepad pad)
        {
            if (_choiceRows.Count == 0) return;

            bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.up.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() > 0.65f)));
            bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.down.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() < -0.65f)));
            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);

            if (up || down) _navCooldown = 0.18f;
            if (up)
            {
                _choiceCursorIdx = (_choiceCursorIdx - 1 + _choiceRows.Count) % _choiceRows.Count;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshChoiceVisuals();
            }
            else if (down)
            {
                _choiceCursorIdx = (_choiceCursorIdx + 1) % _choiceRows.Count;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshChoiceVisuals();
            }
            else if (confirm)
            {
                ActivatePlaqueChoice(_choiceCursorIdx);
            }
        }

        private void ActivatePlaqueChoice(int idx)
        {
            if (idx < 0 || idx >= _choiceRows.Count) return;
            HD2DAudioManager.Instance?.PlayUiConfirm();
            _choiceRows[idx].OnActivate?.Invoke();
        }

        private static bool CheckAdvanceKey(Keyboard kb, Gamepad pad)
        {
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        private static bool CheckSkipKey(Keyboard kb, Gamepad pad)
        {
            return (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.startButton.wasPressedThisFrame);
        }

        private void AnimateBackdropAndMotes(float dt)
        {
            if (_kvRect != null && _horizonRoot != null && _horizonRoot.activeSelf)
            {
                float s = 1.032f + Mathf.Sin(_animTime * 0.24f) * 0.014f;
                _kvRect.localScale = new Vector3(s, s, 1f);
            }

            for (int i = 0; i < _motes.Count; i++)
            {
                var m = _motes[i];
                if (m.Rect == null || m.Img == null) continue;
                Vector2 p = m.Rect.anchoredPosition;
                p.y += m.SpeedY * dt;
                if (p.y > 580f) p.y = -580f;
                p.x = m.BasePos.x + Mathf.Sin(_animTime * 0.65f + m.Phase) * m.DriftAmp;
                m.Rect.anchoredPosition = p;
                var c = m.Img.color;
                c.a = m.BaseAlpha * (0.52f + 0.48f * Mathf.Sin(_animTime * 1.55f + m.Phase));
                m.Img.color = c;
            }
        }

        private void RebuildGrandShowcase()
        {
            _showcaseCards.Clear();
            if (_showcaseHeroesParent == null) return;
            ClearChildren(_showcaseHeroesParent);

            var members = new List<(string name, string role, int spriteId, Color accent)>();
            var defaultRoles = new Dictionary<int, (string role, Color accent)>
            {
                { 1, ("寻兄少年", TopazYellow) },
                { 2, ("治愈圣咏", new Color(0.96f, 0.72f, 0.88f, 1f)) },
                { 3, ("破阵骑士", new Color(0.95f, 0.56f, 0.48f, 1f)) },
                { 4, ("密林精灵", JadeGreen) },
            };

            if (_state?.Party != null && _state.Party.Count > 0)
            {
                foreach (var p in _state.Party)
                {
                    var def = _db?.GetActor(p.ActorId);
                    int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(p.ActorId, 1, 5);
                    (string role, Color accent) meta = defaultRoles.TryGetValue(spId, out var r) ? r : ("同行伙伴", GoldFocus);
                    members.Add((p.Name, meta.role, spId, meta.accent));
                }
            }
            if (members.Count == 0)
            {
                members.Add(("阿凯", "寻兄少年", 1, TopazYellow));
                members.Add(("丽莎", "治愈圣咏", 2, new Color(0.96f, 0.72f, 0.88f, 1f)));
                members.Add(("雷曼", "破阵骑士", 3, new Color(0.95f, 0.56f, 0.48f, 1f)));
                members.Add(("艾亚", "密林精灵", 4, JadeGreen));
            }

            // Theatrical movie-poster 4-hero formation: massive lossless 430-484px 1:1 HD cel portraits!
            // Order visually: Leiman (far-left), Akai (center-left lead), Lisa (center-right), Aiya (far-right)
            var visualOrder = new List<(string name, string role, int spriteId, Color accent)>();
            if (members.Count >= 4)
            {
                visualOrder.Add(members[2]); // Leiman left flank
                visualOrder.Add(members[0]); // Akai center-left hero lead
                visualOrder.Add(members[1]); // Lisa center-right heroine
                visualOrder.Add(members[3]); // Aiya right flank
            }
            else
            {
                visualOrder.AddRange(members);
            }

            Vector2[] positions4 =
            {
                new Vector2(-560f, -12f),
                new Vector2(-190f,  16f),
                new Vector2( 190f,  12f),
                new Vector2( 560f, -12f),
            };
            float[] sizes4 = { 436f, 488f, 474f, 436f };
            float[] delays4 = { 0.24f, 0.04f, 0.14f, 0.34f };

            // Render flanks first, center leads on top for movie-poster depth!
            int[] drawOrder = visualOrder.Count == 4 ? new[] { 0, 3, 2, 1 } : BuildSequentialOrder(visualOrder.Count);

            foreach (int idx in drawOrder)
            {
                var m = visualOrder[idx];
                Vector2 basePos = visualOrder.Count == 4
                    ? positions4[idx]
                    : new Vector2((idx - (visualOrder.Count - 1) * 0.5f) * 390f, 8f);
                float portraitSz = visualOrder.Count == 4 ? sizes4[idx] : 450f;
                float delay = visualOrder.Count == 4 ? delays4[idx] : idx * 0.12f;

                var cardGo = new GameObject($"HeroShowcase_{m.spriteId}");
                cardGo.transform.SetParent(_showcaseHeroesParent, false);
                var rt = cardGo.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(portraitSz, portraitSz + 84f);
                rt.anchoredPosition = basePos;
                var cg = cardGo.AddComponent<CanvasGroup>();

                // Soft luminous aura behind each hero silhouette (pure atmosphere, zero box!)
                var aura = new GameObject("BackAura").AddComponent<Image>();
                aura.transform.SetParent(cardGo.transform, false);
                aura.sprite = JRPGUiArt.SoftGoldDustSprite;
                aura.color = new Color(m.accent.r, m.accent.g, m.accent.b, 0.18f);
                aura.raycastTarget = false;
                SetRect(aura.rectTransform, 0.5f, 0.56f, 0.5f, 0.56f, 0, 0, portraitSz * 0.96f, portraitSz * 0.96f, 0, 0);

                // Lossless 1:1 feathered HD cel portrait (512x512 native mipmap-free source!)
                var bust = new GameObject("PortraitLarge").AddComponent<RawImage>();
                bust.transform.SetParent(cardGo.transform, false);
                bust.raycastTarget = false;
                var tex = HD2DSpriteSource.LoadPortrait(m.spriteId);
                if (tex != null)
                {
                    bust.texture = tex;
                    bust.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(tex, JRPGUiArt.DefaultBustPortraitUv, portraitSz, portraitSz);
                    if (JRPGUiArt.FeatheredBustMaterial != null) bust.material = JRPGUiArt.FeatheredBustMaterial;
                }
                SetRect(bust.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, portraitSz, portraitSz, 0, 0);

                // Delicate tapering gold hairline + true classical Songti Regular hero name & role
                var rule = new GameObject("NameRule").AddComponent<Image>();
                rule.transform.SetParent(cardGo.transform, false);
                rule.sprite = JRPGUiArt.BattleHairlineCenter;
                rule.color = new Color(m.accent.r, m.accent.g, m.accent.b, 0.65f);
                rule.raycastTarget = false;
                SetRect(rule.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 180, 1.5f, 52, 0);

                var nm = MakeText("HeroName", cardGo.transform, m.name, JRPGUiArt.FontTitle, TextAnchor.MiddleCenter, IvoryBright, bold: false);
                AddShadow(nm.gameObject, 1.8f, -2.2f, 0.96f);
                SetRect(nm.rectTransform, 0, 0, 1, 0, 0, 0, 0, 36, 16, 0);

                var rl = MakeText("HeroRole", cardGo.transform, m.role, JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldSub, bold: false);
                AddShadow(rl.gameObject);
                SetRect(rl.rectTransform, 0, 0, 1, 0, 0, 0, 0, 24, -10, 0);

                _showcaseCards.Add(new ShowcaseHeroCard
                {
                    Rect = rt,
                    Group = cg,
                    BasePos = basePos,
                    Delay = delay,
                });
            }
        }

        private static int[] BuildSequentialOrder(int count)
        {
            var arr = new int[count];
            for (int i = 0; i < count; i++) arr[i] = i;
            return arr;
        }

        private void RebuildAdventureChronicle()
        {
            if (_chronicleBody == null) return;
            ClearChildren(_chronicleBody);

            // Visual 7-Gem Faceted Crystal Crest (Yellow & Green lit brightly, 5 remaining gems awaiting Chapter 2+)
            BuildSevenGemCrest(_chronicleBody, 0f);

            float y = -114f;
            AddChronicleRow(_chronicleBody, "已归位彩虹宝石", "黄宝石  ·  绿宝石", "2 / 7", TopazYellow, y);
            y -= 94f;

            string partyNames = "阿凯  ·  丽莎  ·  雷曼  ·  艾亚";
            if (_state?.Party != null && _state.Party.Count > 0)
            {
                var parts = new List<string>();
                foreach (var p in _state.Party) parts.Add($"{p.Name} {p.Level}级");
                partyNames = string.Join("  ·  ", parts);
            }
            AddChronicleRow(_chronicleBody, "同行冒险伙伴", partyNames, null, IvoryBright, y);
            y -= 94f;

            int gold = _state != null ? _state.Gold : 0;
            AddChronicleRow(_chronicleBody, "累计持有银币", $"{gold:N0} 银币", null, GoldFocus, y);
            y -= 94f;

            int caveChests = 0;
            bool caveUnlocked = _state != null && _state.GetFlag(46);
            if (_state != null)
            {
                for (int fid = 40; fid <= 44; fid++) if (_state.GetFlag(fid)) caveChests++;
            }
            string caveStatus = caveChests >= 5
                ? "◆  秘宝全收集"
                : (caveUnlocked || caveChests > 0 ? $"已发掘 {caveChests} / 5 件秘宝（可继续探索）" : "待发掘（布兰卡花种支线开启）");
            AddChronicleRow(_chronicleBody, "东亚秘闻  ·  藏宝山洞", caveStatus, caveChests >= 5 ? "5 / 5" : null, caveChests >= 5 ? JadeGreen : IvoryIdle, y);
        }

        private void BuildSevenGemCrest(Transform parent, float topY)
        {
            var crestGo = new GameObject("SevenGemCrest");
            crestGo.transform.SetParent(parent, false);
            SetRect(crestGo.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 88, 0, topY);

            var hl = crestGo.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 24;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = false;
            hl.childControlHeight = false;

            var gemTex = Resources.Load<Texture2D>("VFX/Particles/ult_gem_crystal_256")
                ?? Resources.Load<Texture2D>("HD/vfx/rainbow_gem_facet");

            // Canonical 7 Rainbow Gems: Yellow & Green awakened in Chapter 1; remaining 5 dimmed in twilight slate
            (string label, Color col, bool lit)[] gems =
            {
                ("黄", TopazYellow, true),
                ("绿", JadeGreen, true),
                ("红", new Color(0.58f, 0.30f, 0.34f, 0.42f), false),
                ("紫", new Color(0.46f, 0.34f, 0.58f, 0.42f), false),
                ("蓝", new Color(0.30f, 0.44f, 0.62f, 0.42f), false),
                ("青", new Color(0.28f, 0.52f, 0.56f, 0.42f), false),
                ("橙", new Color(0.58f, 0.42f, 0.28f, 0.42f), false),
            };

            foreach (var g in gems)
            {
                var slot = new GameObject($"Gem_{g.label}");
                slot.transform.SetParent(crestGo.transform, false);
                slot.AddComponent<RectTransform>().sizeDelta = new Vector2(64, 82);

                if (g.lit)
                {
                    var halo = new GameObject("Glow").AddComponent<Image>();
                    halo.transform.SetParent(slot.transform, false);
                    halo.sprite = JRPGUiArt.SoftGoldDustSprite;
                    halo.color = new Color(g.col.r, g.col.g, g.col.b, 0.52f);
                    halo.raycastTarget = false;
                    SetRect(halo.rectTransform, 0.5f, 0.60f, 0.5f, 0.60f, 0, 0, 74, 74, 0, 0);
                }

                if (gemTex != null)
                {
                    var raw = new GameObject("Crystal").AddComponent<RawImage>();
                    raw.transform.SetParent(slot.transform, false);
                    raw.texture = gemTex;
                    raw.color = g.col;
                    raw.raycastTarget = false;
                    float sz = g.lit ? 54f : 42f;
                    SetRect(raw.rectTransform, 0.5f, 0.60f, 0.5f, 0.60f, 0, 0, sz, sz, 0, 0);
                }

                var lbl = MakeText("Lbl", slot.transform, g.label, JRPGUiArt.FontLabel, TextAnchor.MiddleCenter,
                    g.lit ? IvoryBright : new Color(0.68f, 0.70f, 0.76f, 0.52f), bold: false);
                AddShadow(lbl.gameObject);
                SetRect(lbl.rectTransform, 0, 0, 1, 0, 0, 0, 0, 24, 0, 0);
            }
        }

        private void AddChronicleRow(Transform parent, string label, string value, string numeralTag, Color valueColor, float topY)
        {
            var row = new GameObject($"Chron_{label}");
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 74, 0, topY);

            var k = MakeText("K", row.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, bold: false);
            AddShadow(k.gameObject);
            SetRect(k.rectTransform, 0, 1, 1, 1, 0, 0, 0, 26, 0, 0);

            var v = MakeText("V", row.transform, value, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, valueColor, bold: false, bestFit: true, minBestFit: 19);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 0, 1, 1, 1, 0, string.IsNullOrEmpty(numeralTag) ? 0f : -120f, 0, 36, 0, -30);

            if (!string.IsNullOrEmpty(numeralTag))
            {
                var num = MakeText("NumTag", row.transform, numeralTag, JRPGUiArt.FontNumeral, TextAnchor.MiddleRight, valueColor, bold: true, fontOverride: JRPGUiArt.CinzelFont);
                AddShadow(num.gameObject);
                SetRect(num.rectTransform, 1, 1, 1, 1, -116, 0, 116, 36, 0, -30);
            }

            var sep = new GameObject("Sep").AddComponent<Image>();
            sep.transform.SetParent(row.transform, false);
            sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
            sep.color = new Color(1f, 1f, 1f, 0.24f);
            sep.raycastTarget = false;
            SetRect(sep.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.2f, 2, 0);
        }

        private void RebuildPlaqueChoices()
        {
            if (_choiceContainer == null) return;
            ClearChildren(_choiceContainer);
            _choiceRows.Clear();

            AddPlaqueChoiceRow("留在东亚大陆继续探索", "补完藏宝山洞与远古神殿", 0f, () =>
            {
                Hide();
                OnContinueExploringRequested?.Invoke();
            });
            AddPlaqueChoiceRow("返回标题画面", "保存当前完结进度", -70f, () =>
            {
                Hide();
                OnReturnToTitleRequested?.Invoke();
            });

            _choiceCursorIdx = 0;
            RefreshChoiceVisuals();
        }

        private void AddPlaqueChoiceRow(string label, string meta, float yOffset, Action onActivate)
        {
            int idx = _choiceRows.Count;
            var rowGo = new GameObject($"FinaleChoice_{idx}");
            rowGo.transform.SetParent(_choiceContainer, false);
            var hit = rowGo.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(hit.rectTransform, 0, 1, 1, 1, 0, 0, 0, 58, 0, yOffset);

            var btn = rowGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                _choiceCursorIdx = idx;
                RefreshChoiceVisuals();
                ActivatePlaqueChoice(idx);
            });
            AttachHover(rowGo, () =>
            {
                if (_choiceCursorIdx != idx)
                {
                    _choiceCursorIdx = idx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    RefreshChoiceVisuals();
                }
            });

            var star = new GameObject("Star4").AddComponent<Image>();
            star.transform.SetParent(rowGo.transform, false);
            star.sprite = JRPGUiArt.BattleCursorStar4;
            star.raycastTarget = false;
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, -24, 0, 18, 18, 0, 0);

            var lbl = MakeText("Lbl", rowGo.transform, label, JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryIdle, bold: false);
            AddShadow(lbl.gameObject, 1.6f, -2.0f, 0.94f);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, 0, -250, 0, 0, 6, 0);

            var mTxt = MakeText("Meta", rowGo.transform, meta, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldSub, bold: false);
            AddShadow(mTxt.gameObject);
            SetRect(mTxt.rectTransform, 1, 0, 1, 1, -264, 0, 264, 0, 6, 0);

            var rule = new GameObject("ActiveRule").AddComponent<Image>();
            rule.transform.SetParent(rowGo.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.8f, 2, 0);

            _choiceRows.Add(new FinaleChoiceRow
            {
                Root = rowGo,
                Star = star,
                ActiveRule = rule,
                Label = lbl,
                Meta = mTxt,
                OnActivate = onActivate,
            });
        }

        private void RefreshChoiceVisuals()
        {
            for (int i = 0; i < _choiceRows.Count; i++)
            {
                bool sel = i == _choiceCursorIdx;
                var r = _choiceRows[i];
                if (r.Star != null) r.Star.gameObject.SetActive(sel);
                if (r.ActiveRule != null) r.ActiveRule.gameObject.SetActive(sel);
                if (r.Label != null)
                {
                    r.Label.color = sel ? GoldFocus : IvoryIdle;
                    // Pure graceful LXGWNeoZhiSong Regular (zero muddy faux-bold distortion); star + gold rule + color show focus!
                    r.Label.fontStyle = FontStyle.Normal;
                }
                if (r.Meta != null) r.Meta.color = sel ? IvoryBright : GoldSub;
            }
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowChapter1EndingOverlay");
            _root.transform.SetParent(parentCanvas, false);
            StretchFull(_root.AddComponent<RectTransform>(), 0, 0, 0, 0);

            // =================================================================
            // LAYER 1: Act 1 Dedicated Full-Screen Grand Companion Showcase
            // =================================================================
            _showcaseRoot = new GameObject("GrandCompanionShowcase");
            _showcaseRoot.transform.SetParent(_root.transform, false);
            StretchFull(_showcaseRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _showcaseCg = _showcaseRoot.AddComponent<CanvasGroup>();

            var showBg = _showcaseRoot.AddComponent<Image>();
            showBg.color = new Color(0.022f, 0.026f, 0.058f, 1f);
            showBg.raycastTarget = false;

            // Subtle twin-gem atmospheric radiance (golden topaz left + emerald jade right) behind the 4 large cel portraits
            var leftGlow = new GameObject("TopazGlow").AddComponent<Image>();
            leftGlow.transform.SetParent(_showcaseRoot.transform, false);
            leftGlow.sprite = JRPGUiArt.SoftGoldDustSprite;
            leftGlow.color = new Color(1.00f, 0.84f, 0.28f, 0.22f);
            leftGlow.raycastTarget = false;
            SetRect(leftGlow.rectTransform, 0.24f, 0.62f, 0.24f, 0.62f, 0, 0, 1180, 920, 0, 0);

            var rightGlow = new GameObject("EmeraldGlow").AddComponent<Image>();
            rightGlow.transform.SetParent(_showcaseRoot.transform, false);
            rightGlow.sprite = JRPGUiArt.SoftGoldDustSprite;
            rightGlow.color = new Color(0.20f, 0.92f, 0.56f, 0.20f);
            rightGlow.raycastTarget = false;
            SetRect(rightGlow.rectTransform, 0.76f, 0.62f, 0.76f, 0.62f, 0, 0, 1180, 920, 0, 0);

            BuildDustMotes(_showcaseRoot.transform, 18, topazEmeraldMix: true);

            var stageGo = new GameObject("ShowcaseHeroStage");
            stageGo.transform.SetParent(_showcaseRoot.transform, false);
            _showcaseStageRect = stageGo.AddComponent<RectTransform>();
            SetRect(_showcaseStageRect, 0, 0, 1, 1, 0, 0, 0, 0, 210, -40);
            _showcaseHeroesParent = stageGo.transform;

            // =================================================================
            // LAYER 2: Unified DialoguePanel-Style Cinema Reading Band (Acts 0 & 1)
            // Exact same editorial layout, FieldDialogueVeil, SpeakerRule & 36px safe margin as Field Dialogue!
            // =================================================================
            _cinemaBandRoot = new GameObject("UnifiedCinemaReadingBand");
            _cinemaBandRoot.transform.SetParent(_root.transform, false);
            StretchFull(_cinemaBandRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _cinemaBandCg = _cinemaBandRoot.AddComponent<CanvasGroup>();

            var clickAdvVeil = new GameObject("CinemaAdvanceClick");
            clickAdvVeil.transform.SetParent(_cinemaBandRoot.transform, false);
            StretchFull(clickAdvVeil.AddComponent<RectTransform>(), 0, 0, 0, 0);
            var clickAdvImg = clickAdvVeil.AddComponent<Image>();
            clickAdvImg.color = new Color(0f, 0f, 0f, 0.004f);
            var clickAdvBtn = clickAdvVeil.AddComponent<Button>();
            clickAdvBtn.transition = Selectable.Transition.None;
            clickAdvBtn.onClick.AddListener(() => TryCompleteOrAdvance());

            var bandVeil = new GameObject("CinemaDialogueVeil").AddComponent<Image>();
            bandVeil.transform.SetParent(_cinemaBandRoot.transform, false);
            bandVeil.sprite = JRPGUiArt.FieldDialogueVeil;
            bandVeil.color = Color.white;
            bandVeil.raycastTarget = false;
            SetRect(bandVeil.rectTransform, 0, 0, 1, 0, 0, 0, 0, 356, 0, 0);

            var bandSafe = new GameObject("CinemaBandSafe");
            bandSafe.transform.SetParent(_cinemaBandRoot.transform, false);
            StretchFull(bandSafe.AddComponent<RectTransform>(), 0, 0, 0, 0);
            bandSafe.AddComponent<HD2DSafeAreaFitter>();

            var bandCol = new GameObject("CinemaTextColumn");
            bandCol.transform.SetParent(bandSafe.transform, false);
            SetRect(bandCol.AddComponent<RectTransform>(), 0, 0, 1, 0, 96, -96, 0, 184, 36, 0);

            var hdrGo = new GameObject("Header");
            hdrGo.transform.SetParent(bandCol.transform, false);
            SetRect(hdrGo.AddComponent<RectTransform>(), 0, 1, 0, 1, 0, 0, 560, 44, 0, 0);

            _bandSpeakerText = MakeText("BandHeader", hdrGo.transform, "", JRPGUiArt.FontTitle, TextAnchor.LowerLeft, GoldFocus, bold: false);
            AddShadow(_bandSpeakerText.gameObject);
            SetRect(_bandSpeakerText.rectTransform, 0, 0, 1, 1, 0, 0, 0, 0, 10, 0);

            var hdrRule = new GameObject("SpeakerRule").AddComponent<Image>();
            hdrRule.transform.SetParent(hdrGo.transform, false);
            hdrRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            hdrRule.raycastTarget = false;
            SetRect(hdrRule.rectTransform, 0, 0, 1, 0, 3, 0, 0, 1.5f, 2, 0);

            var hdrPin = new GameObject("SpeakerPin").AddComponent<Image>();
            hdrPin.transform.SetParent(hdrGo.transform, false);
            hdrPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            hdrPin.raycastTarget = false;
            SetRect(hdrPin.rectTransform, 0, 0, 0, 0, 0, 0, 6, 6, 0, 0);

            _bandBodyText = MakeText("BandBody", bandCol.transform, "", JRPGUiArt.FontBody, TextAnchor.UpperLeft, IvoryBright, bold: false);
            _bandBodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bandBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            _bandBodyText.lineSpacing = 1.50f;
            AddShadow(_bandBodyText.gameObject, 1.6f, -2.0f, 0.96f);
            SetRect(_bandBodyText.rectTransform, 0, 0, 1, 1, 0, -24, 0, 0, 40, -56);

            _bandContinueHint = MakeText("BandContinueHint", bandCol.transform, "◆   点击画面或按空格继续",
                JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.97f, 0.92f, 0.77f, 0.95f), bold: false);
            AddShadow(_bandContinueHint.gameObject);
            SetRect(_bandContinueHint.rectTransform, 0, 0, 0, 0, 0, 0, 480, 28, 0, 0);

            // =================================================================
            // LAYER 3: Horizon Vista Backdrop & Unified BlackNarration (Acts 2 & 3)
            // =================================================================
            _horizonRoot = new GameObject("HorizonVistaBackdrop");
            _horizonRoot.transform.SetParent(_root.transform, false);
            StretchFull(_horizonRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _horizonCg = _horizonRoot.AddComponent<CanvasGroup>();
            var solidBg = _horizonRoot.AddComponent<Image>();
            solidBg.color = new Color(0.016f, 0.014f, 0.032f, 1f);

            var kvGo = new GameObject("HorizonCastleKv");
            kvGo.transform.SetParent(_horizonRoot.transform, false);
            _kvRect = kvGo.AddComponent<RectTransform>();
            StretchFull(_kvRect, 0, 0, 0, 0);
            _kvRect.pivot = new Vector2(0.5f, 1.0f);
            var kvRaw = kvGo.AddComponent<RawImage>();
            kvRaw.raycastTarget = false;
            var kvTex = JRPGUiArt.TitleDarkCastleKvTex;
            if (kvTex != null)
            {
                kvRaw.texture = kvTex;
                kvRaw.uvRect = new Rect(0f, 0.155f, 1f, 0.845f);
                kvRaw.color = new Color(0.92f, 0.90f, 0.94f, 1f);
            }
            else
            {
                kvRaw.color = new Color(0.03f, 0.035f, 0.07f, 1f);
            }

            BuildDustMotes(_horizonRoot.transform, 22, topazEmeraldMix: false);

            _horizonVeilImg = new GameObject("HorizonInkVeil").AddComponent<Image>();
            _horizonVeilImg.transform.SetParent(_horizonRoot.transform, false);
            _horizonVeilImg.sprite = JRPGUiArt.TitleSaveDrawerVeil;
            _horizonVeilImg.raycastTarget = false;
            StretchFull(_horizonVeilImg.rectTransform, 0, 0, 0, 0);

            // Persistent obsidian dim shared seamlessly across Act 2 Beats and Act 3 Plaque (zero brightness flash!)
            var horizonDim = new GameObject("HorizonSceneDim").AddComponent<Image>();
            horizonDim.transform.SetParent(_horizonRoot.transform, false);
            horizonDim.color = new Color(0.010f, 0.012f, 0.025f, 0.60f);
            horizonDim.raycastTarget = false;
            StretchFull(horizonDim.rectTransform, 0, 0, 0, 0);

            // Act 2: Unified RainbowBlackNarrationOverlay Cinema Presentation
            _narrationGroup = new GameObject("HorizonNarration");
            _narrationGroup.transform.SetParent(_horizonRoot.transform, false);
            StretchFull(_narrationGroup.AddComponent<RectTransform>(), 0, 0, 0, 0);

            var narClickImg = _narrationGroup.AddComponent<Image>();
            narClickImg.color = new Color(0f, 0f, 0f, 0.004f);
            var narClickBtn = _narrationGroup.AddComponent<Button>();
            narClickBtn.transition = Selectable.Transition.None;
            narClickBtn.onClick.AddListener(() => TryCompleteOrAdvance());

            var narSafe = new GameObject("NarrationSafeRoot");
            narSafe.transform.SetParent(_narrationGroup.transform, false);
            StretchFull(narSafe.AddComponent<RectTransform>(), 0, 0, 0, 0);
            narSafe.AddComponent<HD2DSafeAreaFitter>();
            _narrationCg = narSafe.AddComponent<CanvasGroup>();

            _narrationOverline = MakeText("NarOverline", narSafe.transform, "", JRPGUiArt.FontBody, TextAnchor.MiddleCenter, GoldFocus, bold: false);
            AddShadow(_narrationOverline.gameObject, 1.5f, -2.0f, 0.95f);
            SetRect(_narrationOverline.rectTransform, 0.5f, 0.52f, 0.5f, 0.52f, 0, 0, 960, 36, NarOverlineBaseY, NarOverlineBaseY);
            _narrationOverlineCg = _narrationOverline.gameObject.AddComponent<CanvasGroup>();

            _narrationMain = MakeText("NarMain", narSafe.transform, "", JRPGUiArt.FontDisplay, TextAnchor.MiddleCenter, IvoryBright, bold: false);
            _narrationMain.lineSpacing = 1.58f;
            AddShadow(_narrationMain.gameObject, 2.0f, -2.6f, 0.96f);
            SetRect(_narrationMain.rectTransform, 0.5f, 0.52f, 0.5f, 0.52f, 0, 0, 1440, 220, NarMainBaseY, NarMainBaseY);
            _narrationMainCg = _narrationMain.gameObject.AddComponent<CanvasGroup>();

            _narrationHint = MakeText("NarHint", narSafe.transform, "◆   点击画面或按空格继续",
                JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, new Color(0.97f, 0.91f, 0.74f, 0.95f), bold: false);
            AddShadow(_narrationHint.gameObject, 1.2f, -1.5f, 0.90f);
            SetRect(_narrationHint.rectTransform, 0.5f, 0.09f, 0.5f, 0.09f, 0, 0, 560, 36, 0, 0);

            // =================================================================
            // LAYER 4: Act 3 Interactive Completion Plaque & Chapter 2 Teaser
            // =================================================================
            _plaqueRoot = new GameObject("Chapter1FinalePlaque");
            _plaqueRoot.transform.SetParent(_horizonRoot.transform, false);
            StretchFull(_plaqueRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _plaqueCg = _plaqueRoot.AddComponent<CanvasGroup>();

            var safeGo = new GameObject("PlaqueSafeRoot");
            safeGo.transform.SetParent(_plaqueRoot.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // Left Monument Column (x = 96, w = 880)
            var leftCol = new GameObject("LeftFinaleMonument");
            leftCol.transform.SetParent(safeGo.transform, false);
            SetRect(leftCol.AddComponent<RectTransform>(), 0, 0, 0, 1, 96, 0, 880, 0, 76, -80);

            var overline = MakeText("Overline", leftCol.transform, "第一期主线完结   ·   东亚大陆篇", JRPGUiArt.FontBody, TextAnchor.MiddleLeft, GoldFocus, bold: false);
            AddShadow(overline.gameObject);
            SetRect(overline.rectTransform, 0, 1, 1, 1, 0, 0, 0, 34, 0, 0);

            var heroTitle = MakeText("FinaleHeroTitle", leftCol.transform, "虹  辉  初  燃", JRPGUiArt.FontHero, TextAnchor.MiddleLeft, IvoryBright, bold: true);
            AddShadow(heroTitle.gameObject, 2.8f, -4.0f, 0.96f);
            SetRect(heroTitle.rectTransform, 0, 1, 1, 1, 0, 0, 0, 96, 0, -44);

            var goldRule = new GameObject("TitleRule").AddComponent<Image>();
            goldRule.transform.SetParent(leftCol.transform, false);
            goldRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            goldRule.raycastTarget = false;
            SetRect(goldRule.rectTransform, 0, 1, 0, 1, 0, 0, 560, 1.8f, 0, -156);

            var pin = new GameObject("TitlePin").AddComponent<Image>();
            pin.transform.SetParent(leftCol.transform, false);
            pin.sprite = JRPGUiArt.BattleHairlineDiamond;
            pin.raycastTarget = false;
            SetRect(pin.rectTransform, 0, 1, 0, 1, -3, 0, 6, 6, 0, -154);

            var subHero = MakeText("FinaleSub", leftCol.transform, "《彩虹城堡 · 七彩宝石篇》第一篇章圆满达成", JRPGUiArt.FontBody, TextAnchor.MiddleLeft, GoldSub, bold: false);
            AddShadow(subHero.gameObject);
            SetRect(subHero.rectTransform, 0, 1, 1, 1, 0, 0, 0, 36, 0, -176);

            // Chapter 2 Teaser ("敬请期待") with delicate champagne-gold vertical spine & true 4-point star sprite
            var teaserGo = new GameObject("Chapter2Teaser");
            teaserGo.transform.SetParent(leftCol.transform, false);
            SetRect(teaserGo.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 260, 0, -256);

            var tSpine = new GameObject("Spine").AddComponent<Image>();
            tSpine.transform.SetParent(teaserGo.transform, false);
            tSpine.sprite = JRPGUiArt.BattleHairlineVertical;
            tSpine.color = GoldFocus;
            tSpine.raycastTarget = false;
            SetRect(tSpine.rectTransform, 0, 0, 0, 1, 0, 0, 2.4f, 0, 10, -8);

            var tStar = new GameObject("TeaserStar").AddComponent<Image>();
            tStar.transform.SetParent(teaserGo.transform, false);
            tStar.sprite = JRPGUiArt.BattleCursorStar4;
            tStar.raycastTarget = false;
            SetRect(tStar.rectTransform, 0, 1, 0, 1, 22, 0, 18, 18, 0, -10);

            var tBadge = MakeText("TeaserBadge", teaserGo.transform, "下一篇章预告  ·  敬请期待", JRPGUiArt.FontBody, TextAnchor.MiddleLeft, GoldFocus, bold: false);
            AddShadow(tBadge.gameObject);
            SetRect(tBadge.rectTransform, 0, 1, 1, 1, 48, 0, 0, 32, 0, -4);

            var tTitle = MakeText("TeaserTitle", teaserGo.transform, "第二章 · 西北大陆《双国战云与魔塔迷影》", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, bold: false);
            AddShadow(tTitle.gameObject, 1.6f, -2.0f, 0.94f);
            SetRect(tTitle.rectTransform, 0, 1, 1, 1, 24, 0, 0, 42, 0, -48);

            var tDesc = MakeText("TeaserDesc", teaserGo.transform,
                "穿过西北大陆传送阵，调停安多鲁与索比伊两国的烽火内乱，潜入王城暗道与巴拉姆魔塔，夺回紫宝石与红宝石——阿达失踪背后的魔界阴谋即将浮出水面。",
                JRPGUiArt.FontBody, TextAnchor.UpperLeft, IvoryIdle, bold: false);
            tDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            tDesc.lineSpacing = 1.54f;
            AddShadow(tDesc.gameObject);
            SetRect(tDesc.rectTransform, 0, 1, 1, 1, 24, 0, 0, 152, 0, -104);

            // Interactive Choices Container
            var choicesGo = new GameObject("PlaqueChoices");
            choicesGo.transform.SetParent(leftCol.transform, false);
            SetRect(choicesGo.AddComponent<RectTransform>(), 0, 0, 0, 0, 0, 0, 720, 148, 30, 0);
            _choiceContainer = choicesGo.transform;

            // Vertical divider between Left Monument & Right Chronicle
            var vRule = new GameObject("FinaleVerticalRule").AddComponent<Image>();
            vRule.transform.SetParent(safeGo.transform, false);
            vRule.sprite = JRPGUiArt.BattleHairlineVertical;
            vRule.color = new Color(0.95f, 0.85f, 0.56f, 0.34f);
            vRule.raycastTarget = false;
            SetRect(vRule.rectTransform, 0, 0, 0, 1, 996, 0, 1.5f, 0, 90, -86);

            // Right East Asia Adventure Chronicle Column with soft obsidian readability veil
            var rightBackdrop = new GameObject("RightChronicleVeil").AddComponent<Image>();
            rightBackdrop.transform.SetParent(safeGo.transform, false);
            rightBackdrop.color = new Color(0.012f, 0.014f, 0.028f, 0.56f);
            rightBackdrop.raycastTarget = false;
            SetRect(rightBackdrop.rectTransform, 1, 0, 1, 1, -876, 0, 816, 0, 76, -64);

            var rightCol = new GameObject("RightAdventureChronicle");
            rightCol.transform.SetParent(safeGo.transform, false);
            SetRect(rightCol.AddComponent<RectTransform>(), 1, 0, 1, 1, -844, 0, 752, 0, 96, -92);

            var chronTitle = MakeText("ChronTitle", rightCol.transform, "东亚冒险纪要", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, bold: false);
            AddShadow(chronTitle.gameObject);
            SetRect(chronTitle.rectTransform, 0, 1, 1, 1, 0, 0, 0, 38, 0, 0);

            var chronRule = new GameObject("ChronRule").AddComponent<Image>();
            chronRule.transform.SetParent(rightCol.transform, false);
            chronRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            chronRule.raycastTarget = false;
            SetRect(chronRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.6f, 0, -48);

            var bodyGo = new GameObject("ChronicleBody");
            bodyGo.transform.SetParent(rightCol.transform, false);
            SetRect(bodyGo.AddComponent<RectTransform>(), 0, 0, 1, 1, 0, 0, 0, 0, 0, -70);
            _chronicleBody = bodyGo.transform;

            var legend = MakeText("FinaleLegend", safeGo.transform, "方向键  选择      ·      回车  确认      ·      已自动保存完结进度",
                JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.90f, 0.87f, 0.82f, 0.86f), bold: false);
            AddShadow(legend.gameObject);
            SetRect(legend.rectTransform, 0, 0, 0, 0, 96, 0, 840, 30, 36, 0);

            // =================================================================
            // LAYER 5: Unified Top-Right Skip Cutscene Control (96/36 safe margin, matching RainbowBlackNarrationOverlay!)
            // =================================================================
            var skipSafe = new GameObject("SkipSafeArea");
            skipSafe.transform.SetParent(_root.transform, false);
            StretchFull(skipSafe.AddComponent<RectTransform>(), 0, 0, 0, 0);
            skipSafe.AddComponent<HD2DSafeAreaFitter>();

            _skipHintRoot = new GameObject("SkipToPlaqueControl");
            _skipHintRoot.transform.SetParent(skipSafe.transform, false);
            SetRect(_skipHintRoot.AddComponent<RectTransform>(), 1, 1, 1, 1, -96, 0, 224, 36, 0, -36);
            var skipHit = _skipHintRoot.AddComponent<Image>();
            skipHit.color = new Color(0f, 0f, 0f, 0.004f);
            var skipBtn = _skipHintRoot.AddComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                EnterAct(3, instant: false);
            });

            var keyGo = new GameObject("SkipKeyCap");
            keyGo.transform.SetParent(_skipHintRoot.transform, false);
            var keyImg = keyGo.AddComponent<Image>();
            keyImg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            keyImg.type = Image.Type.Sliced;
            keyImg.color = new Color(0.95f, 0.87f, 0.66f, 0.78f);
            keyImg.raycastTarget = false;
            SetRect(keyImg.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 46, 24, 0, 0);

            var keyTxt = MakeText("SkipKeyTxt", keyGo.transform, "ESC", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter,
                GoldFocus, bold: true, fontOverride: JRPGUiArt.CinzelFont);
            StretchFull(keyTxt.rectTransform, 0, 0, 0, 0);

            var skipLbl = MakeText("SkipLbl", _skipHintRoot.transform, "跳过至完结页", JRPGUiArt.FontLabel, TextAnchor.MiddleRight,
                new Color(0.94f, 0.90f, 0.80f, 0.88f), bold: false);
            AddShadow(skipLbl.gameObject);
            SetRect(skipLbl.rectTransform, 0, 0, 1, 1, 0, -56, 0, 0, 0, 0);

            _root.SetActive(false);
        }

        private void BuildDustMotes(Transform parent, int count, bool topazEmeraldMix)
        {
            var rng = new System.Random(topazEmeraldMix ? 1012026 : 1012027);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"FinaleMote_{i}");
                go.transform.SetParent(parent, false);
                var img = go.AddComponent<Image>();
                img.sprite = JRPGUiArt.SoftGoldDustSprite;
                img.raycastTarget = false;
                float alpha = 0.24f + (float)rng.NextDouble() * 0.42f;
                Color c;
                if (topazEmeraldMix)
                    c = i % 2 == 0 ? new Color(1.00f, 0.88f, 0.34f, alpha) : new Color(0.26f, 0.95f, 0.58f, alpha);
                else
                    c = i % 3 == 0 ? new Color(0.36f, 0.90f, 0.62f, alpha) : new Color(0.98f, 0.88f, 0.44f, alpha);
                img.color = c;

                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                float sz = 7f + (float)rng.NextDouble() * 14f;
                rt.sizeDelta = new Vector2(sz, sz);
                Vector2 bp = new Vector2((float)(rng.NextDouble() * 1840.0 - 920.0), (float)(rng.NextDouble() * 1040.0 - 520.0));
                rt.anchoredPosition = bp;

                _motes.Add(new DustMote
                {
                    Rect = rt,
                    Img = img,
                    BasePos = bp,
                    SpeedY = 14f + (float)rng.NextDouble() * 24f,
                    DriftAmp = 14f + (float)rng.NextDouble() * 26f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    BaseAlpha = alpha,
                });
            }
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var ch = parent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }
        }

        private Text MakeText(string name, Transform parent, string text, int size, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 19, Font fontOverride = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = fontOverride != null ? fontOverride : (_font != null ? _font : JRPGUiArt.EditorialFont);
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (bestFit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = minBestFit;
                t.resizeTextMaxSize = size;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            return t;
        }

        private static void AddShadow(GameObject go, float x = 1.4f, float y = -1.8f, float alpha = 0.92f)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, alpha);
            sh.effectDistance = new Vector2(x, y);
        }

        private static void AttachHover(GameObject go, Action onEnter)
        {
            var trig = go.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => onEnter?.Invoke());
            trig.triggers.Add(entry);
        }

        private static void StretchFull(RectTransform rt, float l, float r, float b, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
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
