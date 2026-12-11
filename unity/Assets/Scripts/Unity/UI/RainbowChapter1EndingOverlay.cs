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
    /// Built on the exact same film language as SC100-SC104 Opening Cinema:
    ///   Act 0 (0.0 - 4.4s): Live 3D SC1003 Rainbow Altar low-angle crane-in + dual Yellow/Green gem pillars + caption
    ///   Act 1 (4.4 - 9.4s): Majestic 3D pullback over Rainbow Castle courtyard + 4 lossless feathered companion busts
    ///   Act 2 (9.4 - 15.2s): Cinema obsidian dissolve -> Blood-Eclipse Floating Castle horizon + two rhythmic narration beats
    ///   Act 3 (15.2s+): Interactive Borderless Editorial Completion Plaque, live East Asia Adventure Chronicle,
    ///                   Chapter 2 Northwest Continent Teaser ("敬请期待"), and Continue Exploring / Return to Title choices.
    /// </summary>
    public sealed class RainbowChapter1EndingOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;
        public int CurrentAct => _currentAct;
        public bool IsHorizonOpaque => _currentAct >= 3 || (_currentAct == 2 && _horizonCg != null && _horizonCg.alpha >= 0.99f);

        public event Action OnContinueExploringRequested;
        public event Action OnReturnToTitleRequested;
        public event Action<bool> OnVisibilityChanged;

        private const float Act0Duration = 4.4f;
        private const float Act1Duration = 5.0f;
        private const float Act2BeatADuration = 2.9f;
        private const float Act2BeatBDuration = 3.1f;

        private static readonly Color IvoryBright = new Color(0.99f, 0.98f, 0.94f, 1.00f);
        private static readonly Color IvoryIdle   = new Color(0.93f, 0.90f, 0.85f, 0.84f);
        private static readonly Color IvoryMuted  = new Color(0.80f, 0.78f, 0.75f, 0.68f);
        private static readonly Color GoldFocus   = new Color(0.97f, 0.87f, 0.58f, 1.00f);
        private static readonly Color GoldSub     = new Color(0.91f, 0.82f, 0.60f, 0.88f);
        private static readonly Color TopazYellow = new Color(0.98f, 0.86f, 0.36f, 1.00f);
        private static readonly Color JadeGreen   = new Color(0.36f, 0.90f, 0.62f, 1.00f);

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

        private GameObject _root;
        private Font _font;

        // Live 3D cinema overlays (Acts 0 & 1)
        private GameObject _liveCaptionGroup;
        private CanvasGroup _liveCaptionCg;
        private Text _liveOverlineText;
        private Text _liveCaptionText;
        private GameObject _companionBandRoot;
        private CanvasGroup _companionBandCg;
        private Transform _companionSlotsParent;

        // Cross-dissolve obsidian curtain & Dark Castle Horizon backdrop (Acts 2 & 3)
        private GameObject _horizonRoot;
        private CanvasGroup _horizonCg;
        private RectTransform _kvRect;
        private Image _horizonVeilImg;
        private GameObject _narrationGroup;
        private CanvasGroup _narrationCg;
        private Text _narrationOverline;
        private Text _narrationMain;

        // Act 3 Interactive Plaque
        private GameObject _plaqueRoot;
        private CanvasGroup _plaqueCg;
        private Transform _chronicleBody;
        private Transform _choiceContainer;
        private GameObject _skipHintRoot;

        private readonly List<FinaleChoiceRow> _choiceRows = new List<FinaleChoiceRow>();
        private readonly List<DustMote> _motes = new List<DustMote>();

        private HD2DCutsceneDirector _director;
        private ContentDatabase _db;
        private GameState _state;
        private int _currentAct = -1;
        private float _actElapsed;
        private float _animTime;
        private float _navCooldown;
        private int _choiceCursorIdx;
        private bool _ended3dCinematography;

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

            RebuildCompanionBand();
            RebuildAdventureChronicle();
            RebuildPlaqueChoices();

            _root.SetActive(true);
            OnVisibilityChanged?.Invoke(true);

            // Play Suno V6 orchestral Sky Castle theme for true cinematic sweep
            HD2DAudioManager.Instance?.PlayFieldBgm(15, 700);
            HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal");

            if (jumpToAct >= 0 && jumpToAct <= 3)
            {
                if (jumpToAct <= 1)
                {
                    _director?.BeginChapter1AltarCinematography();
                }
                EnterAct(jumpToAct, instant: true);
            }
            else
            {
                _director?.BeginChapter1AltarCinematography();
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
            if (wasVisible) OnVisibilityChanged?.Invoke(false);
        }

        private void Cleanup3DCinematographyIfNeeded()
        {
            if (_ended3dCinematography) return;
            _ended3dCinematography = true;
            _director?.EndChapter1AltarCinematography();
        }

        private void EnterAct(int act, bool instant)
        {
            _currentAct = act;
            _actElapsed = instant ? 1.5f : 0f;

            bool isLive3D = act <= 1;
            if (_liveCaptionGroup != null) _liveCaptionGroup.SetActive(isLive3D);
            if (_companionBandRoot != null) _companionBandRoot.SetActive(act == 1);
            if (_horizonRoot != null) _horizonRoot.SetActive(!isLive3D);
            if (_narrationGroup != null) _narrationGroup.SetActive(act == 2);
            if (_plaqueRoot != null) _plaqueRoot.SetActive(act == 3);
            if (_skipHintRoot != null) _skipHintRoot.SetActive(act < 3);

            if (act == 0)
            {
                if (_liveOverlineText != null) _liveOverlineText.text = "第一章  ·  东亚大陆篇";
                if (_liveCaptionText != null) _liveCaptionText.text = "东亚的战尘渐息，黄宝石与绿宝石的虹辉重燃于天穹神坛。";
                if (_liveCaptionCg != null) _liveCaptionCg.alpha = instant ? 1f : 0f;
                _director?.UpdateChapter1AltarCamera(0, instant ? 0.62f : 0f);
            }
            else if (act == 1)
            {
                if (_liveOverlineText != null) _liveOverlineText.text = "同行之誓  ·  四道身影";
                if (_liveCaptionText != null) _liveCaptionText.text = "阿凯、丽莎、雷曼、艾亚并肩而行，照亮了重塑彩虹的第一步。";
                if (_liveCaptionCg != null) _liveCaptionCg.alpha = instant ? 1f : 0f;
                if (_companionBandCg != null) _companionBandCg.alpha = instant ? 1f : 0f;
                _director?.UpdateChapter1AltarCamera(1, instant ? 0.58f : 0f);
            }
            else if (act == 2)
            {
                if (instant) Cleanup3DCinematographyIfNeeded();
                if (_horizonVeilImg != null) _horizonVeilImg.sprite = JRPGUiArt.TitleLeftInkVeil;
                if (_horizonCg != null) _horizonCg.alpha = instant ? 1f : 0f;
                if (_narrationOverline != null) _narrationOverline.text = "亚辛大陆编年  ·  未竟之途";
                if (_narrationMain != null) _narrationMain.text = "然而，其余五颗彩虹宝石仍散落于亚辛大陆四方……";
                if (_narrationCg != null) _narrationCg.alpha = instant ? 1f : 0f;
            }
            else if (act == 3)
            {
                Cleanup3DCinematographyIfNeeded();
                if (_horizonVeilImg != null) _horizonVeilImg.sprite = JRPGUiArt.TitleSaveDrawerVeil;
                if (_horizonCg != null) _horizonCg.alpha = 1f;
                if (_plaqueCg != null) _plaqueCg.alpha = instant ? 1f : 0f;
                RefreshChoiceVisuals();
            }
        }

        private void Update()
        {
            if (!IsVisible) return;
            float dt = Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
            _animTime += dt;
            _actElapsed += dt;
            if (_navCooldown > 0f) _navCooldown -= dt;

            AnimateHorizonAndMotes(dt);

            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (_currentAct == 0)
            {
                float t = Mathf.Clamp01(_actElapsed / Act0Duration);
                _director?.UpdateChapter1AltarCamera(0, t);
                if (_liveCaptionCg != null)
                    _liveCaptionCg.alpha = ComputeFadeEnvelope(_actElapsed, Act0Duration, 0.65f, 0.55f);

                if (CheckSkipKey(kb, pad)) { HD2DAudioManager.Instance?.PlayUiCursor(); EnterAct(3, instant: false); return; }
                if ((_actElapsed > 0.7f && CheckAdvanceKey(kb, pad)) || _actElapsed >= Act0Duration)
                {
                    EnterAct(1, instant: false);
                }
            }
            else if (_currentAct == 1)
            {
                float t = Mathf.Clamp01(_actElapsed / Act1Duration);
                _director?.UpdateChapter1AltarCamera(1, t);
                if (_liveCaptionCg != null)
                    _liveCaptionCg.alpha = ComputeFadeEnvelope(_actElapsed, Act1Duration, 0.55f, 0.65f);
                if (_companionBandCg != null)
                    _companionBandCg.alpha = ComputeFadeEnvelope(_actElapsed, Act1Duration, 0.80f, 0.65f);

                if (CheckSkipKey(kb, pad)) { HD2DAudioManager.Instance?.PlayUiCursor(); EnterAct(3, instant: false); return; }
                if ((_actElapsed > 0.7f && CheckAdvanceKey(kb, pad)) || _actElapsed >= Act1Duration)
                {
                    EnterAct(2, instant: false);
                }
            }
            else if (_currentAct == 2)
            {
                float total = Act2BeatADuration + Act2BeatBDuration;
                if (_horizonCg != null)
                {
                    _horizonCg.alpha = Mathf.Clamp01(_actElapsed / 0.95f);
                    if (_horizonCg.alpha >= 0.99f) Cleanup3DCinematographyIfNeeded();
                }

                bool isBeatB = _actElapsed >= Act2BeatADuration;
                if (isBeatB)
                {
                    if (_narrationOverline != null) _narrationOverline.text = "第二章预告  ·  西北大陆";
                    if (_narrationMain != null) _narrationMain.text = "失踪的哥哥阿达，与安多鲁、索比伊两国的战云，\n正于西北传送阵的彼端静候。";
                    if (_narrationCg != null)
                        _narrationCg.alpha = ComputeFadeEnvelope(_actElapsed - Act2BeatADuration, Act2BeatBDuration, 0.55f, 0.65f);
                }
                else
                {
                    if (_narrationCg != null)
                        _narrationCg.alpha = ComputeFadeEnvelope(_actElapsed, Act2BeatADuration, 0.65f, 0.55f);
                }

                if (CheckSkipKey(kb, pad)) { HD2DAudioManager.Instance?.PlayUiCursor(); EnterAct(3, instant: false); return; }
                if ((_actElapsed > 0.65f && CheckAdvanceKey(kb, pad)) || _actElapsed >= total)
                {
                    if (!isBeatB && _actElapsed < Act2BeatADuration)
                    {
                        _actElapsed = Act2BeatADuration;
                    }
                    else
                    {
                        EnterAct(3, instant: false);
                    }
                }
            }
            else if (_currentAct == 3)
            {
                if (_plaqueCg != null && _plaqueCg.alpha < 1f)
                    _plaqueCg.alpha = Mathf.Clamp01(_actElapsed / 0.75f);

                float starScale = 1f + Mathf.Sin(_animTime * 3.6f) * 0.08f;
                for (int i = 0; i < _choiceRows.Count; i++)
                {
                    if (_choiceRows[i].Star != null && _choiceRows[i].Star.gameObject.activeSelf)
                        _choiceRows[i].Star.rectTransform.localScale = Vector3.one * starScale;
                }

                if (_actElapsed < 0.25f) return;

                bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                    || (pad != null && (pad.dpad.up.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() > 0.65f)));
                bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                    || (pad != null && (pad.dpad.down.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() < -0.65f)));
                bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                    || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));

                if (up || down)
                {
                    _navCooldown = 0.18f;
                    if (_choiceRows.Count > 1)
                    {
                        _choiceCursorIdx = (_choiceCursorIdx + (down ? 1 : -1) + _choiceRows.Count) % _choiceRows.Count;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        RefreshChoiceVisuals();
                    }
                }
                else if (confirm && _choiceCursorIdx >= 0 && _choiceCursorIdx < _choiceRows.Count)
                {
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    _choiceRows[_choiceCursorIdx].OnActivate?.Invoke();
                }
            }
        }

        private static bool CheckSkipKey(Keyboard kb, Gamepad pad)
        {
            return (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        }

        private static bool CheckAdvanceKey(Keyboard kb, Gamepad pad)
        {
            return (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        private static float ComputeFadeEnvelope(float t, float duration, float fadeIn, float fadeOut)
        {
            if (t < 0f) return 0f;
            float aIn = fadeIn > 0.001f ? Mathf.Clamp01(t / fadeIn) : 1f;
            float remain = duration - t;
            float aOut = fadeOut > 0.001f ? Mathf.Clamp01(remain / fadeOut) : 1f;
            return Mathf.Min(aIn, aOut);
        }

        private void AnimateHorizonAndMotes(float dt)
        {
            if (_horizonRoot == null || !_horizonRoot.activeSelf) return;
            if (_kvRect != null)
            {
                float s = 1.012f + Mathf.Sin(_animTime * 0.20f) * 0.010f;
                float driftX = Mathf.Sin(_animTime * 0.14f) * 6f;
                _kvRect.localScale = new Vector3(s, s, 1f);
                _kvRect.anchoredPosition = new Vector2(driftX, 0f);
            }
            for (int i = 0; i < _motes.Count; i++)
            {
                var m = _motes[i];
                if (m.Rect == null || m.Img == null) continue;
                float y = m.Rect.anchoredPosition.y + m.SpeedY * dt;
                if (y > 560f) y = -560f;
                float x = m.BasePos.x + Mathf.Sin(_animTime * 0.6f + m.Phase) * m.DriftAmp;
                m.Rect.anchoredPosition = new Vector2(x, y);
                float pulse = 0.55f + 0.45f * Mathf.Sin(_animTime * 1.5f + m.Phase * 1.4f);
                var c = m.Img.color;
                c.a = m.BaseAlpha * pulse;
                m.Img.color = c;
            }
        }

        private void RebuildCompanionBand()
        {
            if (_companionSlotsParent == null) return;
            ClearChildren(_companionSlotsParent);

            var members = new List<(int spriteId, string name, int lv)>();
            if (_state?.Party != null && _state.Party.Count > 0)
            {
                foreach (var p in _state.Party)
                {
                    var def = _db?.GetActor(p.ActorId);
                    int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(p.ActorId, 1, 5);
                    members.Add((spId, p.Name, p.Level));
                }
            }
            else
            {
                members.Add((1, "阿凯", 10));
                members.Add((2, "丽莎", 10));
                members.Add((3, "雷曼", 10));
                members.Add((4, "艾亚", 10));
            }

            foreach (var m in members)
            {
                var card = new GameObject($"HeroEpilogue_{m.spriteId}");
                card.transform.SetParent(_companionSlotsParent, false);
                card.AddComponent<RectTransform>().sizeDelta = new Vector2(210, 210);

                var bustGo = new GameObject("Bust");
                bustGo.transform.SetParent(card.transform, false);
                var raw = bustGo.AddComponent<RawImage>();
                raw.raycastTarget = false;
                var tex = HD2DSpriteSource.LoadPortrait(m.spriteId);
                if (tex != null)
                {
                    raw.texture = tex;
                    raw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(tex, JRPGUiArt.DefaultBustPortraitUv, 168f, 168f);
                    if (JRPGUiArt.FeatheredBustMaterial != null) raw.material = JRPGUiArt.FeatheredBustMaterial;
                }
                else
                {
                    raw.color = new Color(1f, 1f, 1f, 0f);
                }
                SetRect(raw.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 168, 168, 0, 0);

                var nm = MakeText("Nm", card.transform, m.name, JRPGUiArt.FontBody, TextAnchor.MiddleCenter, IvoryBright, true);
                AddShadow(nm.gameObject);
                SetRect(nm.rectTransform, 0, 0, 1, 0, 0, 0, 0, 32, 6, 0);
            }
        }

        private void RebuildAdventureChronicle()
        {
            if (_chronicleBody == null) return;
            ClearChildren(_chronicleBody);

            float y = 0f;
            AddChronicleRow(_chronicleBody, "已归位宝石", "黄宝石 · 绿宝石（2 / 7）", TopazYellow, y);
            y -= 78f;

            string partyNames = "阿凯 · 丽莎 · 雷曼 · 艾亚";
            if (_state?.Party != null && _state.Party.Count > 0)
            {
                var parts = new List<string>();
                foreach (var p in _state.Party) parts.Add($"{p.Name} {p.Level}级");
                partyNames = string.Join("  ·  ", parts);
            }
            AddChronicleRow(_chronicleBody, "同行冒险伙伴", partyNames, IvoryBright, y);
            y -= 78f;

            int gold = _state != null ? _state.Gold : 0;
            AddChronicleRow(_chronicleBody, "累计持有银币", $"{gold:N0} 银币", GoldFocus, y);
            y -= 78f;

            // Treasure Cave 1 (flags 40..44 = 5 chests, flag 46 = cave unlocked)
            int caveChests = 0;
            bool caveUnlocked = _state != null && _state.GetFlag(46);
            if (_state != null)
            {
                for (int fid = 40; fid <= 44; fid++) if (_state.GetFlag(fid)) caveChests++;
            }
            string caveStatus = caveChests >= 5
                ? "✦ 5 / 5 秘宝全收集"
                : (caveUnlocked || caveChests > 0 ? $"已发掘 {caveChests} / 5 件秘宝（可继续探索）" : "待发掘（布兰卡花种支线开启）");
            AddChronicleRow(_chronicleBody, "东亚秘闻 · 藏宝山洞", caveStatus, caveChests >= 5 ? JadeGreen : IvoryIdle, y);
            y -= 78f;

            // Party portrait strip at bottom of chronicle
            if (_state?.Party != null && _state.Party.Count > 0)
            {
                var stripGo = new GameObject("ChroniclePortraits");
                stripGo.transform.SetParent(_chronicleBody, false);
                SetRect(stripGo.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 146, 0, y - 10f);
                var hl = stripGo.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = 18;
                hl.childAlignment = TextAnchor.MiddleLeft;
                hl.childControlWidth = false;
                hl.childControlHeight = false;

                foreach (var p in _state.Party)
                {
                    var def = _db?.GetActor(p.ActorId);
                    int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(p.ActorId, 1, 5);
                    var pGo = new GameObject($"P_{p.ActorId}");
                    pGo.transform.SetParent(stripGo.transform, false);
                    pGo.AddComponent<RectTransform>().sizeDelta = new Vector2(138, 140);

                    var bust = new GameObject("Bust").AddComponent<RawImage>();
                    bust.transform.SetParent(pGo.transform, false);
                    bust.raycastTarget = false;
                    var tex = HD2DSpriteSource.LoadPortrait(spId);
                    if (tex != null)
                    {
                        bust.texture = tex;
                        bust.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(tex, JRPGUiArt.DefaultBustPortraitUv, 118f, 118f);
                        if (JRPGUiArt.FeatheredBustMaterial != null) bust.material = JRPGUiArt.FeatheredBustMaterial;
                    }
                    SetRect(bust.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 118, 118, 0, 0);

                    var nm = MakeText("Nm", pGo.transform, p.Name, JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldSub, true);
                    AddShadow(nm.gameObject);
                    SetRect(nm.rectTransform, 0, 0, 1, 0, 0, 0, 0, 24, 0, 0);
                }
            }
        }

        private void AddChronicleRow(Transform parent, string label, string value, Color valueColor, float topY)
        {
            var row = new GameObject($"Chron_{label}");
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 64, 0, topY);

            var k = MakeText("K", row.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
            AddShadow(k.gameObject);
            SetRect(k.rectTransform, 0, 1, 1, 1, 0, 0, 0, 24, 0, 0);

            var v = MakeText("V", row.transform, value, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, valueColor, true, bestFit: true, minBestFit: 19);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 0, 0, 1, 0, 0, 0, 0, 32, 8, 0);

            var sep = new GameObject("Sep").AddComponent<Image>();
            sep.transform.SetParent(row.transform, false);
            sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
            sep.color = new Color(1f, 1f, 1f, 0.22f);
            sep.raycastTarget = false;
            SetRect(sep.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.2f, 0, 0);
        }

        private void RebuildPlaqueChoices()
        {
            if (_choiceContainer == null) return;
            ClearChildren(_choiceContainer);
            _choiceRows.Clear();

            AddPlaqueChoice(0, "留在东亚大陆继续探索", "补完藏宝山洞与远古神殿", 0f, () =>
            {
                Hide();
                OnContinueExploringRequested?.Invoke();
            });
            AddPlaqueChoice(1, "返回标题画面", "保存当前完结进度", -66f, () =>
            {
                Hide();
                OnReturnToTitleRequested?.Invoke();
            });
            RefreshChoiceVisuals();
        }

        private void AddPlaqueChoice(int idx, string label, string meta, float yOffset, Action onActivate)
        {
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
                HD2DAudioManager.Instance?.PlayUiConfirm();
                onActivate?.Invoke();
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
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 4f, 0, 17, 17, 0, 0);

            var lbl = MakeText("Label", rowGo.transform, label, JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddShadow(lbl.gameObject);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, 34, -270, 0, 0, 2, 0);

            var metaTxt = MakeText("Meta", rowGo.transform, meta, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldSub, false);
            AddShadow(metaTxt.gameObject);
            SetRect(metaTxt.rectTransform, 1, 0, 1, 1, -280, 0, 276, 0, 2, 0);

            var rule = new GameObject("ActiveRule").AddComponent<Image>();
            rule.transform.SetParent(rowGo.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 34, 0, 0, 1.5f, 4, 0);

            _choiceRows.Add(new FinaleChoiceRow
            {
                Root = rowGo,
                Star = star,
                ActiveRule = rule,
                Label = lbl,
                Meta = metaTxt,
                OnActivate = onActivate,
            });
        }

        private void RefreshChoiceVisuals()
        {
            for (int i = 0; i < _choiceRows.Count; i++)
            {
                var r = _choiceRows[i];
                bool sel = i == _choiceCursorIdx;
                if (r.Star != null) r.Star.gameObject.SetActive(sel);
                if (r.ActiveRule != null) r.ActiveRule.gameObject.SetActive(sel);
                if (r.Label != null)
                {
                    r.Label.color = sel ? IvoryBright : IvoryIdle;
                    r.Label.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal;
                }
                if (r.Meta != null) r.Meta.color = sel ? GoldFocus : GoldSub;
            }
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowChapter1EndingOverlay");
            _root.transform.SetParent(parentCanvas, false);
            StretchFull(_root.AddComponent<RectTransform>(), 0, 0, 0, 0);

            // =================================================================
            // LAYER 1: Live 3D Cinema Caption & Companion Epilogue Band (Acts 0 & 1)
            // =================================================================
            _liveCaptionGroup = new GameObject("Live3DCinemaCaptions");
            _liveCaptionGroup.transform.SetParent(_root.transform, false);
            StretchFull(_liveCaptionGroup.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _liveCaptionCg = _liveCaptionGroup.AddComponent<CanvasGroup>();

            var capVeil = new GameObject("CaptionBottomVeil").AddComponent<Image>();
            capVeil.transform.SetParent(_liveCaptionGroup.transform, false);
            capVeil.sprite = JRPGUiArt.FieldDialogueVeil;
            capVeil.color = new Color(1f, 1f, 1f, 0.52f);
            capVeil.raycastTarget = false;
            SetRect(capVeil.rectTransform, 0, 0, 1, 0, 0, 0, 0, 210, 0, 0);

            _companionBandRoot = new GameObject("CompanionEpilogueBand");
            _companionBandRoot.transform.SetParent(_liveCaptionGroup.transform, false);
            SetRect(_companionBandRoot.AddComponent<RectTransform>(), 0.5f, 0, 0.5f, 0, 0, 0, 960, 214, 112, 0);
            _companionBandCg = _companionBandRoot.AddComponent<CanvasGroup>();
            var hl = _companionBandRoot.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 24;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false;
            hl.childControlHeight = false;
            _companionSlotsParent = _companionBandRoot.transform;

            _liveOverlineText = MakeText("LiveOverline", _liveCaptionGroup.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, false);
            AddShadow(_liveOverlineText.gameObject);
            SetRect(_liveOverlineText.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 960, 24, 52, 0);

            _liveCaptionText = MakeText("LiveCaption", _liveCaptionGroup.transform, "", JRPGUiArt.FontTitle, TextAnchor.MiddleCenter, IvoryBright, false);
            AddShadow(_liveCaptionText.gameObject, 1.8f, -2.2f, 0.96f);
            SetRect(_liveCaptionText.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 1480, 40, 10, 0);

            // =================================================================
            // LAYER 2: Horizon Vista Backdrop & Narration (Acts 2 & 3)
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

            BuildHorizonMotes(_horizonRoot.transform);

            _horizonVeilImg = new GameObject("HorizonInkVeil").AddComponent<Image>();
            _horizonVeilImg.transform.SetParent(_horizonRoot.transform, false);
            _horizonVeilImg.sprite = JRPGUiArt.TitleLeftInkVeil;
            _horizonVeilImg.raycastTarget = false;
            StretchFull(_horizonVeilImg.rectTransform, 0, 0, 0, 0);

            // Act 2 Pure Cinema Narration
            _narrationGroup = new GameObject("HorizonNarration");
            _narrationGroup.transform.SetParent(_horizonRoot.transform, false);
            StretchFull(_narrationGroup.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _narrationCg = _narrationGroup.AddComponent<CanvasGroup>();

            var narDim = _narrationGroup.AddComponent<Image>();
            narDim.color = new Color(0.008f, 0.010f, 0.020f, 0.62f);
            narDim.raycastTarget = false;

            _narrationOverline = MakeText("NarOverline", _narrationGroup.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, false);
            AddShadow(_narrationOverline.gameObject);
            SetRect(_narrationOverline.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 960, 30, 88, 88);

            _narrationMain = MakeText("NarMain", _narrationGroup.transform, "", JRPGUiArt.FontDisplay, TextAnchor.MiddleCenter, IvoryBright, false);
            _narrationMain.lineSpacing = 1.62f;
            AddShadow(_narrationMain.gameObject, 2.0f, -2.6f, 0.96f);
            SetRect(_narrationMain.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 1420, 148, -14, -14);

            // =================================================================
            // LAYER 3: Act 3 Interactive Completion Plaque & Chapter 2 Teaser
            // =================================================================
            _plaqueRoot = new GameObject("Chapter1FinalePlaque");
            _plaqueRoot.transform.SetParent(_horizonRoot.transform, false);
            StretchFull(_plaqueRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _plaqueCg = _plaqueRoot.AddComponent<CanvasGroup>();

            var plaqueDim = _plaqueRoot.AddComponent<Image>();
            plaqueDim.color = new Color(0.010f, 0.012f, 0.024f, 0.56f);
            plaqueDim.raycastTarget = false;

            var safeGo = new GameObject("PlaqueSafeRoot");
            safeGo.transform.SetParent(_plaqueRoot.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // Left Monument Column (x = 96, w = 860)
            var leftCol = new GameObject("LeftFinaleMonument");
            leftCol.transform.SetParent(safeGo.transform, false);
            SetRect(leftCol.AddComponent<RectTransform>(), 0, 0, 0, 1, 96, 0, 860, 0, 76, -86);

            var overline = MakeText("Overline", leftCol.transform, "第一期主线完结   ·   东亚大陆篇", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldFocus, true);
            AddShadow(overline.gameObject);
            SetRect(overline.rectTransform, 0, 1, 1, 1, 0, 0, 0, 30, 0, 0);

            var heroTitle = MakeText("FinaleHeroTitle", leftCol.transform, "虹  辉  初  燃", JRPGUiArt.FontHero, TextAnchor.MiddleLeft, IvoryBright, true);
            AddShadow(heroTitle.gameObject, 2.8f, -4.0f, 0.96f);
            SetRect(heroTitle.rectTransform, 0, 1, 1, 1, 0, 0, 0, 96, 0, -40);

            var goldRule = new GameObject("TitleRule").AddComponent<Image>();
            goldRule.transform.SetParent(leftCol.transform, false);
            goldRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            goldRule.raycastTarget = false;
            SetRect(goldRule.rectTransform, 0, 1, 0, 1, 0, 0, 560, 1.8f, 0, -152);

            var pin = new GameObject("TitlePin").AddComponent<Image>();
            pin.transform.SetParent(leftCol.transform, false);
            pin.sprite = JRPGUiArt.BattleHairlineDiamond;
            pin.raycastTarget = false;
            SetRect(pin.rectTransform, 0, 1, 0, 1, -3, 0, 6, 6, 0, -150);

            var subHero = MakeText("FinaleSub", leftCol.transform, "《彩虹城堡 · 七彩宝石篇》第一篇章圆满达成", JRPGUiArt.FontBody, TextAnchor.MiddleLeft, GoldSub, false);
            AddShadow(subHero.gameObject);
            SetRect(subHero.rectTransform, 0, 1, 1, 1, 0, 0, 0, 36, 0, -172);

            // Chapter 2 Teaser ("敬请期待") with delicate champagne-gold vertical spine
            var teaserGo = new GameObject("Chapter2Teaser");
            teaserGo.transform.SetParent(leftCol.transform, false);
            SetRect(teaserGo.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 214, 0, -256);

            var tSpine = new GameObject("Spine").AddComponent<Image>();
            tSpine.transform.SetParent(teaserGo.transform, false);
            tSpine.sprite = JRPGUiArt.BattleHairlineVertical;
            tSpine.color = GoldFocus;
            tSpine.raycastTarget = false;
            SetRect(tSpine.rectTransform, 0, 0, 0, 1, 0, 0, 2.4f, 0, 10, -8);

            var tBadge = MakeText("TeaserBadge", teaserGo.transform, "✦  下一篇章预告  ·  敬请期待", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldFocus, true);
            AddShadow(tBadge.gameObject);
            SetRect(tBadge.rectTransform, 0, 1, 1, 1, 24, 0, 0, 28, 0, -4);

            var tTitle = MakeText("TeaserTitle", teaserGo.transform, "第二章 · 西北大陆《双国战云与魔塔迷影》", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, true);
            AddShadow(tTitle.gameObject);
            SetRect(tTitle.rectTransform, 0, 1, 1, 1, 24, 0, 0, 40, 0, -40);

            var tDesc = MakeText("TeaserDesc", teaserGo.transform,
                "穿过西北大陆传送阵，调停安多鲁与索比伊两国的烽火内乱，潜入王城暗道与巴拉姆魔塔，夺回紫宝石与红宝石——阿达失踪背后的魔界阴谋即将浮出水面。",
                JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryIdle, false);
            tDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            tDesc.lineSpacing = 1.62f;
            AddShadow(tDesc.gameObject);
            SetRect(tDesc.rectTransform, 0, 1, 1, 1, 24, 0, 0, 114, 0, -90);

            // Interactive Choices Container
            var choicesGo = new GameObject("PlaqueChoices");
            choicesGo.transform.SetParent(leftCol.transform, false);
            SetRect(choicesGo.AddComponent<RectTransform>(), 0, 0, 0, 0, 0, 0, 700, 148, 36, 0);
            _choiceContainer = choicesGo.transform;

            // Vertical divider between Left Monument & Right Chronicle
            var vRule = new GameObject("FinaleVerticalRule").AddComponent<Image>();
            vRule.transform.SetParent(safeGo.transform, false);
            vRule.sprite = JRPGUiArt.BattleHairlineVertical;
            vRule.color = new Color(0.92f, 0.82f, 0.58f, 0.34f);
            vRule.raycastTarget = false;
            SetRect(vRule.rectTransform, 0, 0, 0, 1, 1024, 0, 1.5f, 0, 96, -96);

            // Right Adventure Chronicle Column (x = 1076, w = 748) with soft obsidian readability wash over castle spires
            var rightScrim = new GameObject("RightChronicleScrim").AddComponent<Image>();
            rightScrim.transform.SetParent(safeGo.transform, false);
            rightScrim.color = new Color(0.012f, 0.014f, 0.028f, 0.62f);
            rightScrim.raycastTarget = false;
            SetRect(rightScrim.rectTransform, 0, 0, 0, 1, 1044, 0, 812, 0, 66, -68);

            var rightCol = new GameObject("RightAdventureChronicle");
            rightCol.transform.SetParent(safeGo.transform, false);
            SetRect(rightCol.AddComponent<RectTransform>(), 0, 0, 0, 1, 1076, 0, 748, 0, 76, -86);

            var rHdr = MakeText("ChronicleHdr", rightCol.transform, "东亚冒险纪要", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, true);
            AddShadow(rHdr.gameObject);
            SetRect(rHdr.rectTransform, 0, 1, 1, 1, 0, 0, 0, 38, 0, -4);

            var rRule = new GameObject("ChronRule").AddComponent<Image>();
            rRule.transform.SetParent(rightCol.transform, false);
            rRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rRule.raycastTarget = false;
            SetRect(rRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.5f, 0, -52);

            var rBody = new GameObject("ChronicleBody");
            rBody.transform.SetParent(rightCol.transform, false);
            SetRect(rBody.AddComponent<RectTransform>(), 0, 0, 1, 1, 0, 0, 0, 0, 24, -80);
            _chronicleBody = rBody.transform;

            var plaqueLegend = MakeText("PlaqueLegend", safeGo.transform, "方向键  选择      ·      回车  确认      ·      已自动保存完结进度",
                JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.90f, 0.87f, 0.82f, 0.86f), false);
            AddShadow(plaqueLegend.gameObject);
            SetRect(plaqueLegend.rectTransform, 0, 0, 0, 0, 96, 0, 820, 30, 32, 0);

            // Subtle bottom-right skip hint during Acts 0-2 (aligned vertically inside 84px cinema bar & 96px safe margin)
            _skipHintRoot = new GameObject("FinaleSkipHint");
            _skipHintRoot.transform.SetParent(_root.transform, false);
            SetRect(_skipHintRoot.AddComponent<RectTransform>(), 1, 0, 1, 0, -96, 0, 210, 32, 26, 0);

            var skKeyBg = new GameObject("SkipKey").AddComponent<Image>();
            skKeyBg.transform.SetParent(_skipHintRoot.transform, false);
            skKeyBg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            skKeyBg.type = Image.Type.Sliced;
            skKeyBg.raycastTarget = false;
            SetRect(skKeyBg.rectTransform, 0, 0.5f, 0, 0.5f, 0, 0, 48, 24, 0, 0);
            var skKeyTxt = MakeText("SkipKeyTxt", skKeyBg.transform, "ESC", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true,
                fontOverride: JRPGUiArt.CinzelFont);
            StretchFull(skKeyTxt.rectTransform, 0, 0, 0, 0);

            var skLbl = MakeText("SkipLbl", _skipHintRoot.transform, "跳过至完结页", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddShadow(skLbl.gameObject);
            SetRect(skLbl.rectTransform, 0, 0, 1, 1, 58, 0, 0, 0, 0, 0);

            _root.SetActive(false);
        }

        private void BuildHorizonMotes(Transform parent)
        {
            _motes.Clear();
            var host = new GameObject("FinaleHorizonMotes");
            host.transform.SetParent(parent, false);
            StretchFull(host.AddComponent<RectTransform>(), 0, 0, 0, 0);

            var rng = new System.Random(202601);
            for (int i = 0; i < 22; i++)
            {
                var go = new GameObject($"FMote_{i}");
                go.transform.SetParent(host.transform, false);
                var img = go.AddComponent<Image>();
                img.sprite = JRPGUiArt.SoftGoldDustSprite;
                img.raycastTarget = false;
                // Blend champagne gold & emerald jade motes celebrating the 2 restored gems!
                Color baseCol = (i % 3 == 0) ? JadeGreen : TopazYellow;
                float alpha = 0.24f + (float)rng.NextDouble() * 0.42f;
                img.color = new Color(baseCol.r, baseCol.g, baseCol.b, alpha);

                float sz = 7f + (float)rng.NextDouble() * 14f;
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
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
