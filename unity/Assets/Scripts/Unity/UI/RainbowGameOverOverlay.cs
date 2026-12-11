using System;
using System.Collections.Generic;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Formal HD-2D Borderless Editorial Game Over &amp; Resurrection Overlay (Issue #101):
    /// - Displays the actual party's HD pixel heroes lying fallen in solemn pure monochrome gray (ko_1..5.png)
    ///   beneath falling silver ash motes and minimalist crimson typography.
    /// - Selecting Auto-Save or any Manual Save triggers a theatrical ~2.1s Revival Ceremony:
    ///   defeat UI dissolves -> warm golden-prism light pillar &amp; ascending star motes descend ->
    ///   color floods back into each fallen hero -> staggered parabolic spring-up leap ->
    ///   iconic weapon-raised Victory pose -> warm champagne-ivory dream veil seamlessly restoring the loaded 3D world!
    /// </summary>
    public sealed class RainbowGameOverOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;
        public bool IsReviving => _revivePhase > 0;

        public event Action<int> OnLoadSlotRequested;
        public event Action OnReturnToTitleRequested;
        public event Action<bool> OnVisibilityChanged;

        private static readonly Color IvoryBright    = new Color(0.99f, 0.97f, 0.94f, 1.00f);
        private static readonly Color IvoryIdle      = new Color(0.91f, 0.88f, 0.84f, 0.80f);
        private static readonly Color IvoryMuted     = new Color(0.72f, 0.70f, 0.72f, 0.56f);
        private static readonly Color CrimsonTitle   = new Color(0.96f, 0.76f, 0.73f, 1.00f);
        private static readonly Color CrimsonAccent  = new Color(0.92f, 0.42f, 0.40f, 0.90f);
        private static readonly Color GoldFocus      = new Color(0.97f, 0.87f, 0.60f, 1.00f);
        private static readonly Color GoldSub        = new Color(0.90f, 0.80f, 0.58f, 0.86f);
        private static readonly Color JadeGlow       = new Color(0.38f, 0.94f, 0.66f, 1.00f);
        private static readonly Color SkyGlow        = new Color(0.46f, 0.82f, 0.99f, 1.00f);

        private static readonly Dictionary<int, Texture2D> GrayKoCache = new Dictionary<int, Texture2D>();

        private sealed class ActionRow
        {
            public GameObject Root;
            public Image Star;
            public Image ActiveRule;
            public Text Label;
            public Text Meta;
            public Button Button;
            public bool Interactable = true;
            public Action OnActivate;
        }

        private sealed class HeroRevivalActor
        {
            public RectTransform SlotRt;
            public Image Shadow;
            public RawImage KoGray;
            public RawImage KoColor;
            public RawImage StandFront;
            public RawImage VictoryPose;
            public Image AwakenStar;
            public float StaggerDelay;
            public bool VictoryChimePlayed;
        }

        private sealed class AmbientMote
        {
            public RectTransform Rt;
            public Image Img;
            public Vector2 BasePos;
            public float Speed;
            public float DriftAmp;
            public float Phase;
            public float BaseAlpha;
            public Color RevivalColor;
            public bool IsStar;
        }

        private GameObject _root;
        private CanvasGroup _canvasGroup;
        private GameObject _backdropRoot;
        private Image _bandVeil;
        private Image _revivalBeam;
        private GameObject _stageRoot;
        private RectTransform _heroStageRt;
        private Transform _heroStageParent;
        private CanvasGroup _uiGroupCg;
        private Text _contextText;
        private Transform _actionContainer;
        private Image _dreamVeil;
        private Font _font;
        private string _saveDir;

        private readonly List<ActionRow> _rows = new List<ActionRow>();
        private readonly List<HeroRevivalActor> _heroActors = new List<HeroRevivalActor>();
        private readonly List<AmbientMote> _motes = new List<AmbientMote>();

        private int _cursorIdx;
        private bool _showingManualSlots;
        private float _fadeTimer;
        private float _navCooldown;
        private float _animTime;

        // Revival state machine: 0 = Defeat menu, 1 = Rising & Awakening ceremony, 2 = Post-load ivory dream fade-out
        private int _revivePhase;
        private float _reviveElapsed;
        private int _pendingLoadSlot = -1;
        private bool _reviveSfxPlayed;

        private const float ReviveUiFadeSec = 0.20f;
        private const float ReviveDreamStartSec = 1.24f;
        private const float ReviveLoadTriggerSec = 1.66f;
        private const float RevivePostFadeOutSec = 0.46f;

        public void Initialize(Transform parentCanvas, Font uiFont, string saveRootDir)
        {
            var editorial = JRPGUiArt.EditorialFont;
            _font = editorial != null ? editorial : (uiFont != null ? uiFont : JRPGUiArt.GameFont);
            _saveDir = saveRootDir;
            BuildUi(parentCanvas);
        }

        public void Show(string defeatLocation, GameState state)
        {
            if (_root == null) return;
            _showingManualSlots = false;
            _fadeTimer = 0f;
            _animTime = 0f;
            _revivePhase = 0;
            _reviveElapsed = 0f;
            _pendingLoadSlot = -1;
            _reviveSfxPlayed = false;

            if (_backdropRoot != null) _backdropRoot.SetActive(true);
            if (_stageRoot != null) _stageRoot.SetActive(true);
            if (_heroStageRt != null) _heroStageRt.anchoredPosition = new Vector2(0f, -4f);
            if (_uiGroupCg != null)
            {
                _uiGroupCg.alpha = 1f;
                _uiGroupCg.interactable = true;
                _uiGroupCg.blocksRaycasts = true;
            }
            if (_bandVeil != null) _bandVeil.color = new Color(0.45f, 0.10f, 0.12f, 0.42f);
            if (_revivalBeam != null)
            {
                _revivalBeam.color = new Color(0.72f, 0.78f, 0.92f, 0.12f);
                _revivalBeam.rectTransform.localScale = new Vector3(0.78f, 0.48f, 1f);
                _revivalBeam.rectTransform.anchoredPosition = new Vector2(0f, 188f);
            }
            if (_dreamVeil != null)
            {
                _dreamVeil.color = new Color(1.00f, 0.94f, 0.78f, 0f);
                _dreamVeil.raycastTarget = false;
            }

            if (_contextText != null)
            {
                string loc = RainbowUIManager.SanitizeDisplayLocation(defeatLocation);
                string partyInfo = "";
                if (state?.Party != null && state.Party.Count > 0)
                {
                    var lead = state.Party[0];
                    partyInfo = $"   ·   {lead.Name}  {lead.Level}级（{state.Party.Count}人队伍）";
                }
                _contextText.text = $"{loc}{partyInfo}";
            }

            RebuildFallenHeroStage(state);
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
            _root.SetActive(true);
            RebuildActions();
            OnVisibilityChanged?.Invoke(true);
        }

        public void Hide()
        {
            if (_root == null) return;
            bool wasVisible = _root.activeSelf;
            _root.SetActive(false);
            _showingManualSlots = false;
            _revivePhase = 0;
            _reviveElapsed = 0f;
            _pendingLoadSlot = -1;
            if (wasVisible) OnVisibilityChanged?.Invoke(false);
        }

        /// <summary>
        /// Triggers the theatrical revival sequence and loads the target save slot at the luminous peak.
        /// Used both by player selection and playtest verification.
        /// </summary>
        public void BeginRevivalForSlot(int slotIndex)
        {
            if (!IsVisible || _revivePhase > 0) return;
            _pendingLoadSlot = slotIndex;
            _revivePhase = 1;
            _reviveElapsed = 0f;
            _reviveSfxPlayed = false;
            if (_uiGroupCg != null)
            {
                _uiGroupCg.interactable = false;
                _uiGroupCg.blocksRaycasts = false;
            }
            if (_dreamVeil != null) _dreamVeil.raycastTarget = true;
            HD2DAudioManager.Instance?.StopBgm(650);
            HD2DAudioManager.Instance?.PlayUiConfirm();
        }

        private void Update()
        {
            if (!IsVisible) return;
            float dt = Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
            _animTime += dt;
            if (_navCooldown > 0f) _navCooldown -= dt;

            if (_revivePhase == 0)
            {
                if (_canvasGroup != null && _canvasGroup.alpha < 1f)
                {
                    _fadeTimer += dt;
                    _canvasGroup.alpha = Mathf.Clamp01(_fadeTimer / 0.55f);
                }
                AnimateAmbientMotes(dt, reviving: false);

                float starScale = 1f + Mathf.Sin(_animTime * 3.6f) * 0.08f;
                for (int i = 0; i < _rows.Count; i++)
                {
                    if (_rows[i].Star != null && _rows[i].Star.gameObject.activeSelf)
                        _rows[i].Star.rectTransform.localScale = Vector3.one * starScale;
                }

                if (_fadeTimer < 0.25f) return;
                HandleDefeatMenuInput();
            }
            else if (_revivePhase == 1)
            {
                if (_canvasGroup != null) _canvasGroup.alpha = 1f;
                UpdateRevivalCeremony(dt);
            }
            else if (_revivePhase == 2)
            {
                UpdatePostLoadDreamFadeOut(dt);
            }
        }

        private void HandleDefeatMenuInput()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.up.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() > 0.65f)));
            bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.down.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() < -0.65f)));
            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
            bool cancel = (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame);

            if (up || down) _navCooldown = 0.18f;

            if (cancel && _showingManualSlots)
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                _showingManualSlots = false;
                RebuildActions();
                return;
            }

            if (_rows.Count == 0) return;
            if (up) StepCursor(-1);
            else if (down) StepCursor(1);
            else if (confirm) ActivateRow(_cursorIdx);
        }

        private void UpdateRevivalCeremony(float dt)
        {
            _reviveElapsed += dt;
            AnimateAmbientMotes(dt, reviving: true);

            if (!_reviveSfxPlayed && _reviveElapsed >= 0.06f)
            {
                _reviveSfxPlayed = true;
                HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal");
            }

            // 1. Briskly dissolve defeat typography first, then glide fallen heroes into center stage (zero text crossing!)
            if (_uiGroupCg != null)
            {
                _uiGroupCg.alpha = 1f - Mathf.Clamp01(_reviveElapsed / ReviveUiFadeSec);
            }
            if (_heroStageRt != null)
            {
                float glideU = Mathf.Clamp01((_reviveElapsed - 0.14f) / 0.42f);
                float glideEase = 1f - Mathf.Pow(1f - glideU, 3f);
                _heroStageRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(-4f, -210f, glideEase));
            }

            // 2. Shift cold moonlight spotlight -> warm golden-prism radiance expanding radially into dream transition
            float beamU = Mathf.Clamp01((_reviveElapsed - 0.08f) / 0.52f);
            float beamEase = 1f - Mathf.Pow(1f - beamU, 3f);
            float swellU = Mathf.Clamp01((_reviveElapsed - ReviveDreamStartSec) / (ReviveLoadTriggerSec - ReviveDreamStartSec));
            float swellEase = Mathf.SmoothStep(0f, 1f, swellU);
            if (_bandVeil != null)
            {
                Color defeatTint = new Color(0.45f, 0.10f, 0.12f, 0.42f);
                Color reviveTint = new Color(0.95f, 0.80f, 0.42f, 0.34f);
                _bandVeil.color = Color.Lerp(defeatTint, reviveTint, beamEase);
            }
            if (_revivalBeam != null)
            {
                float pulse = 0.94f + 0.06f * Mathf.Sin(_reviveElapsed * 7.5f);
                Color coldSpot = new Color(0.72f, 0.78f, 0.92f, 0.12f);
                Color goldGlow = new Color(1.00f, 0.92f, 0.62f, 0.40f * pulse);
                Color peakSun  = new Color(1.00f, 0.96f, 0.82f, 0.92f);
                Color baseCol = Color.Lerp(coldSpot, goldGlow, beamEase);
                _revivalBeam.color = Color.Lerp(baseCol, peakSun, swellEase);
                float sx = Mathf.Lerp(Mathf.Lerp(0.78f, 1.08f, beamEase), 2.85f, swellEase);
                float sy = Mathf.Lerp(Mathf.Lerp(0.48f, 1.00f, beamEase), 2.60f, swellEase);
                _revivalBeam.rectTransform.localScale = new Vector3(sx, sy, 1f);
                _revivalBeam.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(188f, 12f, beamEase));
            }

            // 3. Staggered per-hero revival: monochrome -> color bloom -> parabolic spring-up -> heroic weapon-raise pose
            for (int i = 0; i < _heroActors.Count; i++)
            {
                var h = _heroActors[i];
                float ht = _reviveElapsed - (0.16f + h.StaggerDelay);
                if (ht <= 0f) continue;

                if (ht < 0.30f)
                {
                    // Phase A: Color floods smoothly back into the fallen hero + tiny wake-up stir
                    float cu = Mathf.Clamp01(ht / 0.28f);
                    float cEase = Mathf.SmoothStep(0f, 1f, cu);
                    if (h.KoColor != null) h.KoColor.color = new Color(1f, 1f, 1f, cEase);
                    if (h.KoGray != null) h.KoGray.color = new Color(1f, 1f, 1f, 1f - cEase * 0.65f);
                    if (h.Shadow != null)
                    {
                        h.Shadow.color = Color.Lerp(new Color(0.01f, 0.01f, 0.02f, 0.72f), new Color(1.00f, 0.88f, 0.48f, 0.44f), cEase);
                        h.Shadow.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.0f, 1.16f, cEase);
                    }
                    // Gentle wake-up tremor right before springing up
                    float stirX = ht > 0.22f ? Mathf.Sin((ht - 0.22f) * 95f) * 2.5f : 0f;
                    if (h.KoColor != null) h.KoColor.rectTransform.anchoredPosition = new Vector2(stirX, 0f);
                }
                else if (ht < 0.64f)
                {
                    // Phase B: Joyful JRPG parabolic leap up from fallen pose into upright standing!
                    if (h.KoGray != null && h.KoGray.gameObject.activeSelf) h.KoGray.gameObject.SetActive(false);
                    if (h.KoColor != null && h.KoColor.gameObject.activeSelf) h.KoColor.gameObject.SetActive(false);
                    if (h.StandFront != null && !h.StandFront.gameObject.activeSelf) h.StandFront.gameObject.SetActive(true);

                    float lu = Mathf.Clamp01((ht - 0.30f) / 0.34f);
                    float jumpY = Mathf.Sin(lu * Mathf.PI) * 44f;
                    float sx = lu < 0.25f ? Mathf.Lerp(0.86f, 1.0f, lu / 0.25f) : (lu > 0.82f ? Mathf.Lerp(1.0f, 1.14f, (lu - 0.82f) / 0.18f) : 1f);
                    float sy = lu < 0.25f ? Mathf.Lerp(1.16f, 1.0f, lu / 0.25f) : (lu > 0.82f ? Mathf.Lerp(1.0f, 0.86f, (lu - 0.82f) / 0.18f) : 1f);

                    if (h.StandFront != null)
                    {
                        h.StandFront.rectTransform.anchoredPosition = new Vector2(0f, jumpY);
                        h.StandFront.rectTransform.localScale = new Vector3(sx, sy, 1f);
                    }
                    if (h.Shadow != null)
                    {
                        float shScale = Mathf.Lerp(1.15f, 0.72f, Mathf.Sin(lu * Mathf.PI));
                        h.Shadow.rectTransform.localScale = new Vector3(shScale, shScale * 0.88f, 1f);
                    }
                    if (h.AwakenStar != null)
                    {
                        float su = Mathf.Sin(lu * Mathf.PI);
                        h.AwakenStar.color = new Color(1.00f, 0.95f, 0.72f, su * 0.95f);
                        h.AwakenStar.rectTransform.anchoredPosition = new Vector2(0f, 118f + jumpY * 0.65f);
                        h.AwakenStar.rectTransform.localScale = Vector3.one * (0.45f + su * 0.85f);
                        h.AwakenStar.rectTransform.localEulerAngles = new Vector3(0f, 0f, lu * 48f);
                    }
                }
                else
                {
                    // Phase C: Iconic heroic weapon-raised Victory pose with crisp landing settle!
                    if (h.StandFront != null && h.StandFront.gameObject.activeSelf) h.StandFront.gameObject.SetActive(false);
                    if (h.VictoryPose != null && !h.VictoryPose.gameObject.activeSelf)
                    {
                        h.VictoryPose.gameObject.SetActive(true);
                        if (!h.VictoryChimePlayed && i == 0)
                        {
                            h.VictoryChimePlayed = true;
                            HD2DAudioManager.Instance?.PlayUiCursor();
                        }
                    }

                    float vu = Mathf.Clamp01((ht - 0.64f) / 0.22f);
                    float hopY = Mathf.Sin(vu * Mathf.PI) * 10f;
                    float settleSx = Mathf.Lerp(1.10f, 1.0f, 1f - Mathf.Pow(1f - vu, 3f));
                    float settleSy = Mathf.Lerp(0.90f, 1.0f, 1f - Mathf.Pow(1f - vu, 3f));
                    if (h.VictoryPose != null)
                    {
                        h.VictoryPose.rectTransform.anchoredPosition = new Vector2(0f, hopY);
                        h.VictoryPose.rectTransform.localScale = new Vector3(settleSx, settleSy, 1f);
                    }
                    if (h.Shadow != null)
                    {
                        h.Shadow.color = new Color(1.00f, 0.88f, 0.50f, 0.48f);
                        h.Shadow.rectTransform.localScale = new Vector3(1.12f, 1.0f, 1f);
                    }
                    if (h.AwakenStar != null)
                    {
                        float fadeStar = Mathf.Clamp01(1f - (ht - 0.64f) / 0.26f);
                        h.AwakenStar.color = new Color(1.00f, 0.96f, 0.78f, fadeStar * 0.75f);
                        h.AwakenStar.rectTransform.anchoredPosition = new Vector2(0f, 162f + (1f - fadeStar) * 16f);
                    }
                }
            }

            // 4. Warm golden-champagne dream veil blooms gently at the tail of the radial sunlight expansion
            if (_reviveElapsed >= ReviveDreamStartSec && _dreamVeil != null)
            {
                float du = Mathf.Clamp01((_reviveElapsed - (ReviveDreamStartSec + 0.12f)) / (ReviveLoadTriggerSec - (ReviveDreamStartSec + 0.12f)));
                float dEase = du * du * (3f - 2f * du);
                _dreamVeil.color = new Color(1.00f, 0.95f, 0.82f, dEase * 0.95f);
            }

            // 5. At peak luminosity, load the save cleanly behind the warm veil & fade smoothly into the live 3D world!
            if (_reviveElapsed >= ReviveLoadTriggerSec)
            {
                int slotToLoad = _pendingLoadSlot;
                _revivePhase = 2;
                _reviveElapsed = 0f;
                if (_backdropRoot != null) _backdropRoot.SetActive(false);
                if (_stageRoot != null) _stageRoot.SetActive(false);
                if (_dreamVeil != null)
                {
                    _dreamVeil.color = new Color(1.00f, 0.95f, 0.82f, 0.95f);
                    _dreamVeil.raycastTarget = false;
                }
                OnLoadSlotRequested?.Invoke(slotToLoad);
            }
        }

        private void UpdatePostLoadDreamFadeOut(float dt)
        {
            _reviveElapsed += dt;
            float u = Mathf.Clamp01(_reviveElapsed / RevivePostFadeOutSec);
            float ease = Mathf.SmoothStep(0f, 1f, u);
            if (_dreamVeil != null)
            {
                _dreamVeil.color = new Color(1.00f, 0.95f, 0.82f, (1f - ease) * 0.95f);
            }
            if (u >= 1f)
            {
                Hide();
            }
        }

        private void AnimateAmbientMotes(float dt, bool reviving)
        {
            for (int i = 0; i < _motes.Count; i++)
            {
                var m = _motes[i];
                if (m.Rt == null || m.Img == null) continue;
                float dir = reviving ? 1f : -0.35f;
                float speedMul = reviving ? 3.2f : 1.0f;
                m.BasePos.y += m.Speed * dir * speedMul * dt;
                if (m.BasePos.y > 560f) m.BasePos.y = -520f;
                if (m.BasePos.y < -560f) m.BasePos.y = 520f;

                float x = m.BasePos.x + Mathf.Sin(_animTime * (reviving ? 1.8f : 0.7f) + m.Phase) * m.DriftAmp;
                m.Rt.anchoredPosition = new Vector2(x, m.BasePos.y);
                if (m.IsStar) m.Rt.localEulerAngles = new Vector3(0f, 0f, _animTime * (reviving ? 70f : 15f) + m.Phase * 40f);

                float twinkle = 0.55f + 0.45f * Mathf.Sin(_animTime * (reviving ? 4.8f : 1.6f) + m.Phase);
                if (reviving)
                {
                    float a = Mathf.Clamp01(m.BaseAlpha * 2.4f * twinkle);
                    m.Img.color = new Color(m.RevivalColor.r, m.RevivalColor.g, m.RevivalColor.b, a);
                }
                else
                {
                    m.Img.color = new Color(0.76f, 0.74f, 0.78f, m.BaseAlpha * 0.55f * twinkle);
                }
            }
        }

        private void RebuildFallenHeroStage(GameState state)
        {
            if (_heroStageParent == null) return;
            for (int i = _heroStageParent.childCount - 1; i >= 0; i--)
            {
                var ch = _heroStageParent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }
            _heroActors.Clear();

            var spriteIds = new List<int>();
            if (state?.Party != null && state.Party.Count > 0)
            {
                for (int i = 0; i < state.Party.Count && i < 4; i++)
                {
                    int aid = state.Party[i].ActorId;
                    spriteIds.Add(aid >= 1 && aid <= 5 ? aid : 1);
                }
            }
            else
            {
                spriteIds.Add(1);
            }

            int n = spriteIds.Count;
            const float strideX = 182f;
            float startX = -0.5f * (n - 1) * strideX;

            for (int i = 0; i < n; i++)
            {
                int sid = spriteIds[i];
                var slotGo = new GameObject($"FallenHero_{sid}");
                slotGo.transform.SetParent(_heroStageParent, false);
                var slotRt = slotGo.AddComponent<RectTransform>();
                slotRt.anchorMin = new Vector2(0.5f, 0f);
                slotRt.anchorMax = new Vector2(0.5f, 0f);
                slotRt.pivot = new Vector2(0.5f, 0f);
                slotRt.anchoredPosition = new Vector2(startX + i * strideX, 12f);
                slotRt.sizeDelta = new Vector2(192f, 180f);

                // Soft elliptical ground shadow (shifts to warm golden aura on revival)
                var shadow = new GameObject("GroundShadow").AddComponent<Image>();
                shadow.transform.SetParent(slotGo.transform, false);
                shadow.sprite = JRPGUiArt.SoftGoldDustSprite;
                shadow.color = new Color(0.01f, 0.01f, 0.02f, 0.72f);
                shadow.raycastTarget = false;
                var shRt = shadow.rectTransform;
                shRt.anchorMin = new Vector2(0.5f, 0f);
                shRt.anchorMax = new Vector2(0.5f, 0f);
                shRt.pivot = new Vector2(0.5f, 0.5f);
                shRt.anchoredPosition = new Vector2(0f, 8f);
                shRt.sizeDelta = new Vector2(148f, 34f);

                var koColorTex = LoadCrispPointTexture($"HD/sprite/ko_{sid}");
                var koGrayTex = GetGrayscaleKoTexture(sid, koColorTex);
                var walkTex = LoadCrispPointTexture($"HD/sprite/{sid}");
                var battleTex = LoadCrispPointTexture($"HD/sprite/battle_{sid}");

                // 1. Monochrome pure gray fallen KO sprite (exact 2x integer pixel scale: 80x56 -> 160x112)
                var koGray = MakeHeroRawImage("KoGray", slotGo.transform, koGrayTex != null ? koGrayTex : koColorTex, 160f, 112f, new Rect(0f, 0f, 1f, 1f));
                koGray.color = koGrayTex != null ? Color.white : new Color(0.55f, 0.55f, 0.58f, 1f);

                // 2. Full-color fallen KO sprite (starts alpha=0, blooms in smoothly as life returns)
                var koColor = MakeHeroRawImage("KoColor", slotGo.transform, koColorTex, 160f, 112f, new Rect(0f, 0f, 1f, 1f));
                koColor.color = new Color(1f, 1f, 1f, 0f);

                // 3. Full-color upright front-facing pixel sprite (64x56 @ 2x -> 128x112, row 2 = front-facing)
                var stand = MakeHeroRawImage("StandFront", slotGo.transform, walkTex, 128f, 112f, new Rect(0f, 0.25f, 1f / 16f, 0.25f));
                stand.gameObject.SetActive(false);

                // 4. Full-color heroic Victory raised-weapon pose (96x88 @ 2x -> 192x176, pose 6 of 8)
                var victory = MakeHeroRawImage("VictoryPose", slotGo.transform, battleTex, 192f, 176f, new Rect(6f / 8f, 0f, 1f / 8f, 1f));
                victory.gameObject.SetActive(false);

                // 5. Crisp 4-point awakening star burst above head
                var star = new GameObject("AwakenStar").AddComponent<Image>();
                star.transform.SetParent(slotGo.transform, false);
                star.sprite = JRPGUiArt.BattleCursorStar4;
                star.color = new Color(1f, 0.96f, 0.78f, 0f);
                star.raycastTarget = false;
                var stRt = star.rectTransform;
                stRt.anchorMin = new Vector2(0.5f, 0f);
                stRt.anchorMax = new Vector2(0.5f, 0f);
                stRt.pivot = new Vector2(0.5f, 0.5f);
                stRt.anchoredPosition = new Vector2(0f, 118f);
                stRt.sizeDelta = new Vector2(36f, 36f);

                _heroActors.Add(new HeroRevivalActor
                {
                    SlotRt = slotRt,
                    Shadow = shadow,
                    KoGray = koGray,
                    KoColor = koColor,
                    StandFront = stand,
                    VictoryPose = victory,
                    AwakenStar = star,
                    StaggerDelay = i * 0.10f,
                });
            }
        }

        private static RawImage MakeHeroRawImage(string name, Transform parent, Texture2D tex, float width, float height, Rect uvRect)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var raw = go.AddComponent<RawImage>();
            raw.texture = tex;
            raw.uvRect = uvRect;
            raw.raycastTarget = false;
            var rt = raw.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
            return raw;
        }

        private static Texture2D LoadCrispPointTexture(string resourcePath)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null && tex.filterMode != FilterMode.Point)
                tex.filterMode = FilterMode.Point;
            return tex;
        }

        private static Texture2D GetGrayscaleKoTexture(int spriteId, Texture2D src)
        {
            if (src == null) return null;
            if (GrayKoCache.TryGetValue(spriteId, out var cached) && cached != null)
                return cached;
            if (!src.isReadable) return null;

            var px = src.GetPixels32();
            var outPx = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a == 0)
                {
                    outPx[i] = new Color32(0, 0, 0, 0);
                    continue;
                }
                // Pure monochrome fallen grayscale (per feedback_battle_ko_and_procedural_juice.md)
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((0.299f * c.r + 0.587f * c.g + 0.114f * c.b) * 0.88f), 0, 255);
                outPx[i] = new Color32(g, g, g, c.a);
            }

            var gray = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            gray.SetPixels32(outPx);
            gray.Apply();
            GrayKoCache[spriteId] = gray;
            return gray;
        }

        private void StepCursor(int delta)
        {
            int count = _rows.Count;
            int next = _cursorIdx;
            for (int tries = 0; tries < count; tries++)
            {
                next = (next + delta + count) % count;
                if (_rows[next].Interactable) break;
            }
            if (next != _cursorIdx)
            {
                _cursorIdx = next;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshRowVisuals();
            }
        }

        private void ActivateRow(int idx)
        {
            if (idx < 0 || idx >= _rows.Count) return;
            var r = _rows[idx];
            if (!r.Interactable)
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                return;
            }
            r.OnActivate?.Invoke();
        }

        private void RebuildActions()
        {
            if (_actionContainer == null) return;
            for (int i = _actionContainer.childCount - 1; i >= 0; i--)
            {
                var ch = _actionContainer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }
            _rows.Clear();

            var slots = SaveSystem.ListSlots(_saveDir);
            SaveSlotSummary autoSlot = null;
            var manualSlots = new List<SaveSlotSummary>();
            foreach (var s in slots)
            {
                if (s == null) continue;
                if (s.SlotIndex == SaveSystem.AutoSaveSlot) autoSlot = s;
                else manualSlots.Add(s);
            }

            if (_showingManualSlots)
            {
                float y = 0f;
                foreach (var ms in manualSlots)
                {
                    int slotIdx = ms.SlotIndex;
                    string meta = ms.Exists
                        ? $"{RainbowUIManager.SanitizeDisplayLocation(ms.SceneName)} · {RainbowTitleOverlay.FormatCompactSaveTime(ms.SavedAtUtc)}"
                        : "空";
                    AddActionRow($"存档 {slotIdx}", meta, y, ms.Exists, () => BeginRevivalForSlot(slotIdx));
                    y -= 64f;
                }
                AddActionRow("返回", "", y - 6f, true, () =>
                {
                    HD2DAudioManager.Instance?.PlayUiCancel();
                    _showingManualSlots = false;
                    RebuildActions();
                });
            }
            else
            {
                bool hasAuto = autoSlot != null && autoSlot.Exists;
                string autoMeta = hasAuto
                    ? $"{RainbowUIManager.SanitizeDisplayLocation(autoSlot.SceneName)} · {RainbowTitleOverlay.FormatCompactSaveTime(autoSlot.SavedAtUtc)}"
                    : "无";
                AddActionRow("读取自动存档", autoMeta, 0f, hasAuto, () => BeginRevivalForSlot(SaveSystem.AutoSaveSlot));

                bool hasAnyManual = false;
                foreach (var ms in manualSlots) if (ms.Exists) { hasAnyManual = true; break; }
                AddActionRow("读取手动存档", hasAnyManual ? "" : "无", -66f, hasAnyManual, () =>
                {
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    _showingManualSlots = true;
                    RebuildActions();
                });

                AddActionRow("返回标题画面", "", -132f, true, () =>
                {
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    Hide();
                    OnReturnToTitleRequested?.Invoke();
                });
            }

            _cursorIdx = 0;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Interactable) { _cursorIdx = i; break; }
            }
            RefreshRowVisuals();
        }

        private void AddActionRow(string label, string meta, float yOffset, bool interactable, Action onActivate)
        {
            int idx = _rows.Count;
            var rowGo = new GameObject($"GameOverRow_{idx}");
            rowGo.transform.SetParent(_actionContainer, false);
            var hit = rowGo.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(hit.rectTransform, 0, 1, 1, 1, 0, 0, 0, 56, 0, yOffset);

            var btn = rowGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.interactable = interactable;
            btn.onClick.AddListener(() =>
            {
                _cursorIdx = idx;
                RefreshRowVisuals();
                ActivateRow(idx);
            });
            AttachHover(rowGo, () =>
            {
                if (idx < _rows.Count && _rows[idx].Interactable && _cursorIdx != idx)
                {
                    _cursorIdx = idx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    RefreshRowVisuals();
                }
            });

            var star = new GameObject("Star4").AddComponent<Image>();
            star.transform.SetParent(rowGo.transform, false);
            star.sprite = JRPGUiArt.BattleCursorStar4;
            star.raycastTarget = false;
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 8f, 0, 17, 17, 0, 0);

            var lbl = MakeText("Label", rowGo.transform, label, JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddShadow(lbl.gameObject);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, 38, -360, 0, 0, 2, 0);

            var metaTxt = MakeText("Meta", rowGo.transform, meta, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldSub, false);
            AddShadow(metaTxt.gameObject);
            SetRect(metaTxt.rectTransform, 1, 0, 1, 1, -4, 0, 360, 0, 2, 0);

            var rule = new GameObject("ActiveRule").AddComponent<Image>();
            rule.transform.SetParent(rowGo.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 38, 0, 0, 1.5f, 4, 0);

            _rows.Add(new ActionRow
            {
                Root = rowGo,
                Star = star,
                ActiveRule = rule,
                Label = lbl,
                Meta = metaTxt,
                Button = btn,
                Interactable = interactable,
                OnActivate = onActivate,
            });
        }

        private void RefreshRowVisuals()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                var r = _rows[i];
                bool sel = i == _cursorIdx && r.Interactable;
                if (r.Star != null) r.Star.gameObject.SetActive(sel);
                if (r.ActiveRule != null) r.ActiveRule.gameObject.SetActive(sel);
                if (r.Label != null)
                {
                    r.Label.color = !r.Interactable ? IvoryMuted : (sel ? IvoryBright : IvoryIdle);
                    r.Label.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal;
                }
                if (r.Meta != null)
                {
                    r.Meta.color = !r.Interactable ? IvoryMuted : (sel ? GoldFocus : GoldSub);
                }
            }
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowGameOverOverlay");
            _root.transform.SetParent(parentCanvas, false);
            StretchFull(_root.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _canvasGroup = _root.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;

            // Backdrop root (hidden right as post-load ivory dream fades back into the live 3D world)
            _backdropRoot = new GameObject("GameOverBackdrop");
            _backdropRoot.transform.SetParent(_root.transform, false);
            StretchFull(_backdropRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);

            var bg = _backdropRoot.AddComponent<Image>();
            bg.color = new Color(0.012f, 0.008f, 0.016f, 0.985f);

            _bandVeil = new GameObject("DefeatBandVeil").AddComponent<Image>();
            _bandVeil.transform.SetParent(_backdropRoot.transform, false);
            _bandVeil.sprite = JRPGUiArt.BattleVeilVictoryBand;
            _bandVeil.color = new Color(0.45f, 0.10f, 0.12f, 0.42f);
            _bandVeil.raycastTarget = false;
            StretchFull(_bandVeil.rectTransform, 0, 0, 0, 0);

            // Soft golden-prism vertical revival radiance behind the hero stage
            _revivalBeam = new GameObject("RevivalBeam").AddComponent<Image>();
            _revivalBeam.transform.SetParent(_backdropRoot.transform, false);
            _revivalBeam.sprite = JRPGUiArt.SoftGoldDustSprite;
            _revivalBeam.color = new Color(1.00f, 0.90f, 0.56f, 0f);
            _revivalBeam.raycastTarget = false;
            SetRect(_revivalBeam.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 960, 760, 0, 0);

            BuildAmbientMotes(_backdropRoot.transform);

            // Stage & Editorial UI Root
            _stageRoot = new GameObject("GameOverSafeRoot");
            _stageRoot.transform.SetParent(_root.transform, false);
            StretchFull(_stageRoot.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _stageRoot.AddComponent<HD2DSafeAreaFitter>();

            var centerGo = new GameObject("GameOverCenter");
            centerGo.transform.SetParent(_stageRoot.transform, false);
            SetRect(centerGo.AddComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 820, 740, 0, 0);

            // Fallen Hero Pixel Stage (stays visible through the entire Revival Ceremony!)
            var stageGo = new GameObject("FallenHeroStage");
            stageGo.transform.SetParent(centerGo.transform, false);
            _heroStageRt = stageGo.AddComponent<RectTransform>();
            SetRect(_heroStageRt, 0.5f, 1f, 0.5f, 1f, 0, 0, 780, 192, 0, -4);
            _heroStageParent = stageGo.transform;

            // Editorial Defeat UI Group (dissolves smoothly to alpha=0 as soon as revival begins!)
            var uiGo = new GameObject("DefeatUiGroup");
            uiGo.transform.SetParent(centerGo.transform, false);
            StretchFull(uiGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _uiGroupCg = uiGo.AddComponent<CanvasGroup>();

            var title = MakeText("GameOverTitle", uiGo.transform, "全  军  覆  没", JRPGUiArt.FontHero, TextAnchor.MiddleCenter, CrimsonTitle, true);
            AddShadow(title.gameObject, 2.4f, -3.4f, 0.96f);
            SetRect(title.rectTransform, 0, 1, 1, 1, 0, 0, 0, 88, 0, -214);

            var orn = new GameObject("DefeatOrnament").AddComponent<Image>();
            orn.transform.SetParent(uiGo.transform, false);
            orn.sprite = JRPGUiArt.BattleVictoryOrnament;
            orn.color = CrimsonAccent;
            orn.raycastTarget = false;
            SetRect(orn.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 520, 22, 0, -310);

            _contextText = MakeText("DefeatContext", uiGo.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldSub, false);
            AddShadow(_contextText.gameObject);
            SetRect(_contextText.rectTransform, 0, 1, 1, 1, 20, -20, 0, 32, 0, -348);

            var actionsGo = new GameObject("GameOverActions");
            actionsGo.transform.SetParent(uiGo.transform, false);
            SetRect(actionsGo.AddComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, 0, 0, 660, 260, 0, -420);
            _actionContainer = actionsGo.transform;

            // Top-most warm champagne-ivory dream transition veil for seamless post-revival save load
            _dreamVeil = new GameObject("RevivalDreamVeil").AddComponent<Image>();
            _dreamVeil.transform.SetParent(_root.transform, false);
            _dreamVeil.color = new Color(0.99f, 0.96f, 0.88f, 0f);
            _dreamVeil.raycastTarget = false;
            StretchFull(_dreamVeil.rectTransform, 0, 0, 0, 0);

            _root.SetActive(false);
        }

        private void BuildAmbientMotes(Transform parent)
        {
            _motes.Clear();
            var rng = new System.Random(10177);
            Color[] palette = { GoldFocus, IvoryBright, JadeGlow, SkyGlow };
            for (int i = 0; i < 28; i++)
            {
                bool isStar = (i % 4) == 0;
                var img = new GameObject($"Mote_{i}").AddComponent<Image>();
                img.transform.SetParent(parent, false);
                img.sprite = isStar ? JRPGUiArt.BattleCursorStar4 : JRPGUiArt.SoftGoldDustSprite;
                img.raycastTarget = false;
                float sz = isStar ? (10f + (float)rng.NextDouble() * 10f) : (7f + (float)rng.NextDouble() * 13f);
                float x = (float)(rng.NextDouble() * 1440.0 - 720.0);
                float y = (float)(rng.NextDouble() * 960.0 - 480.0);
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(x, y);
                rt.sizeDelta = new Vector2(sz, sz);

                _motes.Add(new AmbientMote
                {
                    Rt = rt,
                    Img = img,
                    BasePos = new Vector2(x, y),
                    Speed = 24f + (float)rng.NextDouble() * 36f,
                    DriftAmp = 10f + (float)rng.NextDouble() * 22f,
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    BaseAlpha = 0.20f + (float)rng.NextDouble() * 0.26f,
                    RevivalColor = palette[i % palette.Length],
                    IsStar = isStar,
                });
            }
        }

        private Text MakeText(string name, Transform parent, string text, int size, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 19)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = _font != null ? _font : JRPGUiArt.EditorialFont;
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
            var trigger = go.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => onEnter?.Invoke());
            trigger.triggers.Add(entry);
        }

        private static void StretchFull(RectTransform rt, float left, float right, float bottom, float top)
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
                rt.offsetMin = new Vector2(axMin > 0.5f ? leftOrPosX - width : leftOrPosX, bottom);
                rt.offsetMax = new Vector2(axMin > 0.5f ? leftOrPosX : leftOrPosX + width, topOrPosY);
            }
            else
            {
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = new Vector2(leftOrPosX, bottom);
                rt.offsetMax = new Vector2(right, topOrPosY);
            }
        }
    }
}
