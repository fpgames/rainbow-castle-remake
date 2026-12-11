using System;
using System.Collections.Generic;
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
    /// Issue #63 / #85 Borderless Editorial Title Screen over the Blood-Eclipse Floating Rainbow Castle KV.
    /// - Unified LXGWNeoZhiSong 5-tier typography scale (74/40/28/24/19) paired with Cinzel Bold numerals & keycaps
    /// - Full unobstructed right-side Blood-Eclipse Rainbow Castle KV with gentle Ken Burns breathing & drifting embers
    /// - Option #4 crisp 4-point star cursor in independent left gutter with full KB/M + Gamepad + Touch navigation
    /// - Dedicated left obsidian Save Slot drawer (hides title lockup to eliminate clutter; 3-column structured cards)
    /// </summary>
    public sealed class RainbowTitleOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;

        public event Action OnNewGamePrologue;
        public event Action OnQuickStartCastle;
        public event Action<int> OnContinueSlot;
        public event Action<bool> OnVisibilityChanged;

        private static readonly Color IvoryBright = new Color(1.00f, 0.99f, 0.95f, 1.00f);
        private static readonly Color IvoryIdle   = new Color(0.95f, 0.93f, 0.89f, 0.84f);
        private static readonly Color IvoryMuted  = new Color(0.70f, 0.72f, 0.78f, 0.68f);
        private static readonly Color GoldFocus   = new Color(0.97f, 0.87f, 0.58f, 1.00f);
        private static readonly Color GoldSub     = new Color(0.91f, 0.82f, 0.58f, 0.90f);

        private const string MainLegendCopy     = "W/S  选择      回车  确认      F8  画面风格      F9  音效开关";
        private const string SaveLegendCopy     = "W / S  选择存档      ·      回车  读取进度      ·      Esc  返回标题";
        private const string SettingsLegendCopy = "";

        private enum DrawerMode { None, SaveSlots, SettingsAndGuide }

        private sealed class MenuRow
        {
            public GameObject Root;
            public Image StarCursor;
            public Image ActiveRule;
            public Text Label;
            public Text Meta;
            public Button Button;
            public bool Interactable = true;
            public Action OnActivate;
        }

        private sealed class SlotRow
        {
            public GameObject Root;
            public Image CardFrame;
            public Image CardSheen;
            public Image StarCursor;
            public Image Divider;
            public Text TagText;
            public Text InfoText;
            public Text MetaText;
            public Text GoldText;
            public Text TimeText;
            public bool Exists;
            public bool IsAuto;
            public int SlotIndex;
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
        private RawImage _kvRaw;
        private RectTransform _kvRect;
        private Image _leftInkVeil;
        private GameObject _drawerSpineLine;
        private GameObject _titleLockup;
        private GameObject _mainMenuGroup;
        private GameObject _slotDrawer;
        private Transform _slotContainer;
        private GameObject _settingsDrawer;
        private Transform _settingsContent;
        private Text _settingsSubTabAudioLabel;
        private Text _settingsSubTabGuideLabel;
        private Image _settingsSubTabAudioLine;
        private Image _settingsSubTabGuideLine;
        private DrawerMode _drawerMode = DrawerMode.None;
        private int _settingsSubTab;
        private int _guidePlatformTab;
        private Text _continueMeta;
        private Text _legendText;
        private GameObject _editionMark;
        private Font _font;
        private string _saveDir;

        private readonly List<MenuRow> _mainRows = new List<MenuRow>();
        private readonly List<SlotRow> _slotRows = new List<SlotRow>();
        private readonly List<DustMote> _motes = new List<DustMote>();

        private int _mainCursorIdx;
        private int _slotCursorIdx;
        private bool _hasAnySave;
        private float _navCooldown;
        private float _animTime;

        public void Initialize(Transform parentCanvas, Font uiFont, string saveRootDir)
        {
            var editorial = JRPGUiArt.EditorialFont;
            _font = editorial != null ? editorial : (uiFont != null ? uiFont : JRPGUiArt.GameFont);
            _saveDir = saveRootDir;
            BuildUi(parentCanvas);
        }

        public void Show()
        {
            if (_root == null) return;
            _root.SetActive(true);
            ApplyDrawerModeChrome(DrawerMode.None);
            _mainCursorIdx = 0;
            RefreshContinueAvailability();
            RefreshMainMenuVisuals();
            OnVisibilityChanged?.Invoke(true);
        }

        private void ApplyDrawerModeChrome(DrawerMode mode)
        {
            _drawerMode = mode;
            bool drawerOpen = mode != DrawerMode.None;
            if (_titleLockup != null) _titleLockup.SetActive(!drawerOpen);
            if (_mainMenuGroup != null) _mainMenuGroup.SetActive(!drawerOpen);
            if (_slotDrawer != null) _slotDrawer.SetActive(mode == DrawerMode.SaveSlots);
            if (_settingsDrawer != null) _settingsDrawer.SetActive(mode == DrawerMode.SettingsAndGuide);
            if (_drawerSpineLine != null) _drawerSpineLine.SetActive(drawerOpen);
            if (_editionMark != null) _editionMark.SetActive(!drawerOpen);
            if (_leftInkVeil != null)
                _leftInkVeil.sprite = drawerOpen ? JRPGUiArt.TitleSaveDrawerVeil : JRPGUiArt.TitleLeftInkVeil;
            if (_legendText != null)
            {
                _legendText.text = mode == DrawerMode.SaveSlots
                    ? SaveLegendCopy
                    : (mode == DrawerMode.SettingsAndGuide ? SettingsLegendCopy : MainLegendCopy);
                var rt = _legendText.rectTransform;
                rt.anchoredPosition = new Vector2(drawerOpen ? 84f : 116f, 30f);
            }
        }

        public void Hide()
        {
            if (_root == null) return;
            bool wasVisible = _root.activeSelf;
            _root.SetActive(false);
            if (wasVisible) OnVisibilityChanged?.Invoke(false);
        }

        public void RefreshContinueAvailability()
        {
            _hasAnySave = SaveSystem.HasAnySave(_saveDir);
            string summary = "暂无存档";
            if (_hasAnySave)
            {
                var slots = SaveSystem.ListSlots(_saveDir);
                SaveSlotSummary best = null;
                foreach (var s in slots)
                {
                    if (s != null && s.Exists) { best = s; break; }
                }
                if (best != null)
                {
                    string cleanScene = RainbowUIManager.SanitizeDisplayLocation(best.SceneName);
                    int dotIdx = cleanScene.IndexOf('·');
                    summary = dotIdx >= 0 && dotIdx + 1 < cleanScene.Length
                        ? cleanScene.Substring(dotIdx + 1).Trim()
                        : cleanScene;
                }
                else
                {
                    summary = "读取进度";
                }
            }

            if (_continueMeta != null) _continueMeta.text = summary;
            if (_mainRows.Count >= 3)
            {
                _mainRows[2].Interactable = _hasAnySave;
                if (_mainRows[2].Button != null) _mainRows[2].Button.interactable = _hasAnySave;
            }
            if (_mainCursorIdx == 2 && !_hasAnySave) _mainCursorIdx = 0;
            RefreshMainMenuVisuals();
        }

        private void Update()
        {
            if (!IsVisible) return;

            float dt = Time.unscaledDeltaTime;
            _animTime += dt;
            if (_navCooldown > 0f) _navCooldown -= dt;

            AnimateBackgroundAndMotes(dt);
            HandleNavigationInput();
        }

        private void AnimateBackgroundAndMotes(float dt)
        {
            // Subtle Ken Burns breathing zoom on the Blood-Eclipse Floating Rainbow Castle KV (anchored from top so spire flag never clips!)
            if (_kvRect != null)
            {
                float s = 1.008f + Mathf.Sin(_animTime * 0.22f) * 0.008f;
                float driftX = Mathf.Sin(_animTime * 0.16f) * 4f;
                _kvRect.localScale = new Vector3(s, s, 1f);
                _kvRect.anchoredPosition = new Vector2(driftX, 0f);
            }

            // Gentle floating golden stardust / ember motes across the storm sky
            for (int i = 0; i < _motes.Count; i++)
            {
                var m = _motes[i];
                if (m.Rect == null || m.Img == null) continue;
                float y = m.Rect.anchoredPosition.y + m.SpeedY * dt;
                if (y > 560f) y = -560f;
                float x = m.BasePos.x + Mathf.Sin(_animTime * 0.65f + m.Phase) * m.DriftAmp;
                m.Rect.anchoredPosition = new Vector2(x, y);
                float pulse = 0.55f + 0.45f * Mathf.Sin(_animTime * 1.4f + m.Phase * 1.7f);
                var c = m.Img.color;
                c.a = m.BaseAlpha * pulse;
                m.Img.color = c;
            }

            // Subtle breathing sheen on active 4-point star cursor
            float starScale = 1.0f + Mathf.Sin(_animTime * 3.8f) * 0.08f;
            if (_slotDrawer != null && _slotDrawer.activeSelf)
            {
                for (int i = 0; i < _slotRows.Count; i++)
                {
                    if (_slotRows[i].StarCursor != null && _slotRows[i].StarCursor.gameObject.activeSelf)
                        _slotRows[i].StarCursor.rectTransform.localScale = Vector3.one * starScale;
                }
            }
            else
            {
                for (int i = 0; i < _mainRows.Count; i++)
                {
                    if (_mainRows[i].StarCursor != null && _mainRows[i].StarCursor.gameObject.activeSelf)
                        _mainRows[i].StarCursor.rectTransform.localScale = Vector3.one * starScale;
                }
            }
        }

        private void HandleNavigationInput()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool upPressed = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.up.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() > 0.65f)));
            bool downPressed = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                || (pad != null && (pad.dpad.down.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() < -0.65f)));
            bool confirmPressed = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
            bool cancelPressed = (kb != null && kb.escapeKey.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame);

            if (upPressed || downPressed) _navCooldown = 0.20f;

            if (_drawerMode == DrawerMode.SettingsAndGuide)
            {
                if (cancelPressed)
                {
                    HD2DAudioManager.Instance?.PlayUiCancel();
                    CloseSettingsDrawer();
                    return;
                }
                bool switchSub = (kb != null && (kb.qKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
                    || (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame));
                if (switchSub)
                {
                    _settingsSubTab = (_settingsSubTab + 1) % 2;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    RefreshSettingsDrawerContent();
                }
                return;
            }

            if (_slotDrawer != null && _slotDrawer.activeSelf)
            {
                if (cancelPressed)
                {
                    HD2DAudioManager.Instance?.PlayUiCancel();
                    CloseSaveSlotDrawer();
                    return;
                }

                if (_slotRows.Count > 0)
                {
                    if (upPressed)
                    {
                        _slotCursorIdx = (_slotCursorIdx - 1 + _slotRows.Count) % _slotRows.Count;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        RefreshSlotVisuals();
                    }
                    else if (downPressed)
                    {
                        _slotCursorIdx = (_slotCursorIdx + 1) % _slotRows.Count;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        RefreshSlotVisuals();
                    }
                    else if (confirmPressed)
                    {
                        ActivateSlotRow(_slotCursorIdx);
                    }
                }
                return;
            }

            if (_mainRows.Count == 0) return;

            if (upPressed)
            {
                StepMainCursor(-1);
            }
            else if (downPressed)
            {
                StepMainCursor(1);
            }
            else if (confirmPressed)
            {
                ActivateMainRow(_mainCursorIdx);
            }
        }

        private void StepMainCursor(int delta)
        {
            int count = _mainRows.Count;
            int next = _mainCursorIdx;
            for (int tries = 0; tries < count; tries++)
            {
                next = (next + delta + count) % count;
                if (_mainRows[next].Interactable) break;
            }
            if (next != _mainCursorIdx)
            {
                _mainCursorIdx = next;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshMainMenuVisuals();
            }
        }

        private void ActivateMainRow(int idx)
        {
            if (idx < 0 || idx >= _mainRows.Count) return;
            var row = _mainRows[idx];
            if (!row.Interactable)
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                return;
            }
            HD2DAudioManager.Instance?.PlayUiConfirm();
            row.OnActivate?.Invoke();
        }

        private void ActivateSlotRow(int idx)
        {
            if (idx < 0 || idx >= _slotRows.Count) return;
            var s = _slotRows[idx];
            if (!s.Exists)
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                return;
            }
            HD2DAudioManager.Instance?.PlayUiConfirm();
            CloseSaveSlotDrawer();
            OnContinueSlot?.Invoke(s.SlotIndex);
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowTitleOverlay");
            _root.transform.SetParent(parentCanvas, false);
            var rootRt = _root.AddComponent<RectTransform>();
            StretchFull(rootRt, 0, 0, 0, 0);

            // Solid obsidian backing behind KV
            var solidBg = _root.AddComponent<Image>();
            solidBg.color = new Color(0.024f, 0.020f, 0.048f, 1f);

            // 1. Full-bleed Blood-Eclipse Floating Rainbow Castle KV (top-preserving 8% headroom!)
            var kvGo = new GameObject("TitleDarkKvBackdrop");
            kvGo.transform.SetParent(_root.transform, false);
            _kvRect = kvGo.AddComponent<RectTransform>();
            StretchFull(_kvRect, 0, 0, 0, 0);
            _kvRect.pivot = new Vector2(0.5f, 1.0f);
            _kvRaw = kvGo.AddComponent<RawImage>();
            _kvRaw.raycastTarget = false;
            var kvTex = JRPGUiArt.TitleDarkCastleKvTex;
            if (kvTex != null)
            {
                _kvRaw.texture = kvTex;
                // Source 1536x1024 (3:2) -> 16:9 viewport: preserve full top spire + golden flag + blazing eclipse ring
                _kvRaw.uvRect = new Rect(0f, 0.155f, 1f, 0.845f);
                _kvRaw.color = Color.white;
            }
            else
            {
                _kvRaw.color = new Color(0.04f, 0.04f, 0.09f, 1f);
            }

            // 2. Subtle floating golden dust motes over the storm sky
            BuildAmbientMotes(_root.transform);

            // 3. Asymmetric silky left-side + bottom atmospheric ink veil (swaps to deeper obsidian drawer veil in Save Select)
            var veilGo = new GameObject("TitleLeftInkVeil");
            veilGo.transform.SetParent(_root.transform, false);
            _leftInkVeil = veilGo.AddComponent<Image>();
            _leftInkVeil.sprite = JRPGUiArt.TitleLeftInkVeil;
            _leftInkVeil.raycastTarget = false;
            StretchFull(_leftInkVeil.rectTransform, 0, 0, 0, 0);

            // 4. SafeArea-fitted editorial layout container
            var safeGo = new GameObject("TitleSafeRoot");
            safeGo.transform.SetParent(_root.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // Delicate vertical golden book-spine hairline separating the Save Drawer from the Blood-Eclipse Castle vista
            var spineGo = new GameObject("DrawerSpineLine");
            spineGo.transform.SetParent(safeGo.transform, false);
            var spineImg = spineGo.AddComponent<Image>();
            spineImg.sprite = JRPGUiArt.BattleHairlineVertical;
            spineImg.color = new Color(0.90f, 0.80f, 0.56f, 0.32f);
            spineImg.raycastTarget = false;
            SetRect(spineImg.rectTransform, 0, 0, 0, 1, 798f, 0, 1.5f, 0, 82f, -66f);
            spineGo.SetActive(false);
            _drawerSpineLine = spineGo;

            const float leftAxis = 116f;

            // --- Left Golden-Ratio Monumental Typography Lockup (Pure Typography, hides gracefully in Save Select!) ---
            var titleBlock = new GameObject("TitleLockup");
            titleBlock.transform.SetParent(safeGo.transform, false);
            SetRect(titleBlock.AddComponent<RectTransform>(), 0, 1, 0, 1, leftAxis, 0, 520, 200, 0, -206);
            _titleLockup = titleBlock;

            var mainLogo = MakeText("TitleMain", titleBlock.transform, "彩 虹 城 堡", JRPGUiArt.FontHero, TextAnchor.MiddleLeft, IvoryBright, true);
            AddCinemaShadow(mainLogo.gameObject, 2.8f, -4.0f, 0.96f);
            SetRect(mainLogo.rectTransform, 0, 1, 1, 1, 0, 0, 0, 96, 0, 0);

            var titleRule = new GameObject("TitleGoldRule").AddComponent<Image>();
            titleRule.transform.SetParent(titleBlock.transform, false);
            titleRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            titleRule.raycastTarget = false;
            SetRect(titleRule.rectTransform, 0, 1, 0, 1, 0, 0, 412, 1.6f, 0, -112);

            var titlePin = new GameObject("TitleAnchorPin").AddComponent<Image>();
            titlePin.transform.SetParent(titleBlock.transform, false);
            titlePin.sprite = JRPGUiArt.BattleHairlineDiamond;
            titlePin.raycastTarget = false;
            SetRect(titlePin.rectTransform, 0, 1, 0, 1, -3, 0, 6, 6, 0, -110f);

            var subLogo = MakeText("TitleSub", titleBlock.transform, "七  彩  宝  石  篇", JRPGUiArt.FontBody, TextAnchor.MiddleLeft, GoldFocus, false);
            AddCinemaShadow(subLogo.gameObject, 1.8f, -2.2f, 0.96f);
            SetRect(subLogo.rectTransform, 0, 1, 1, 1, 2, 0, 0, 38, 0, -128);

            // --- Left-Aligned Minimalist Main Menu (x = 116px; ZERO permanent row dividers — ONLY active golden underline + 4-point star!) ---
            _mainMenuGroup = new GameObject("TitleMainMenu");
            _mainMenuGroup.transform.SetParent(safeGo.transform, false);
            SetRect(_mainMenuGroup.AddComponent<RectTransform>(), 0, 1, 0, 1, leftAxis, 0, 440, 272, 0, -496);

            _mainRows.Clear();
            _mainRows.Add(CreateMainRow(0, _mainMenuGroup.transform, "开始新冒险", "完整序章", 0f, () => OnNewGamePrologue?.Invoke()));
            _mainRows.Add(CreateMainRow(1, _mainMenuGroup.transform, "直达彩虹城堡", "快速启程", -64f, () => OnQuickStartCastle?.Invoke()));
            var contRow = CreateMainRow(2, _mainMenuGroup.transform, "继续冒险", "暂无存档", -128f, OpenSaveSlotDrawer);
            _continueMeta = contRow.Meta;
            _mainRows.Add(contRow);
            _mainRows.Add(CreateMainRow(3, _mainMenuGroup.transform, "系统与指南", "声音 · 画面 · 操作", -192f, () => OpenSettingsDrawer(0)));

            // --- Structured Obsidian 3-Column Save Slot Drawer & Settings/Guide Drawer ---
            BuildSaveSlotDrawer(safeGo.transform);
            BuildSettingsDrawer(safeGo.transform);

            // --- Context-Aware Bottom-Left Single-Language Control Legend (T4 = 19px crisp LXGWNeoZhiSong) ---
            _legendText = MakeText("TitleLegend", safeGo.transform,
                MainLegendCopy,
                JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.95f, 0.93f, 0.88f, 0.92f), false);
            AddCinemaShadow(_legendText.gameObject, 1.2f, -1.6f, 0.95f);
            SetRect(_legendText.rectTransform, 0, 0, 0, 0, leftAxis, 0, 820, 30, 30, 0);

            var verMark = MakeText("TitleEdition", safeGo.transform,
                "重制典藏版 · 亚辛大陆编年",
                JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.92f, 0.89f, 0.84f, 0.78f), false);
            AddCinemaShadow(verMark.gameObject, 1.2f, -1.6f, 0.92f);
            SetRect(verMark.rectTransform, 1, 0, 1, 0, -76, 0, 380, 30, 30, 0);
            _editionMark = verMark.gameObject;

            RefreshContinueAvailability();
            RefreshMainMenuVisuals();
        }

        private void BuildAmbientMotes(Transform parent)
        {
            _motes.Clear();
            var host = new GameObject("TitleAmbientMotes");
            host.transform.SetParent(parent, false);
            StretchFull(host.AddComponent<RectTransform>(), 0, 0, 0, 0);

            var rng = new System.Random(200607);
            for (int i = 0; i < 18; i++)
            {
                var go = new GameObject($"Mote_{i}");
                go.transform.SetParent(host.transform, false);
                var img = go.AddComponent<Image>();
                img.sprite = JRPGUiArt.SoftGoldDustSprite;
                img.raycastTarget = false;

                float sz = Mathf.Lerp(5f, 13f, (float)rng.NextDouble());
                float bx = Mathf.Lerp(-860f, 880f, (float)rng.NextDouble());
                float by = Mathf.Lerp(-520f, 520f, (float)rng.NextDouble());
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(sz, sz);
                rt.anchoredPosition = new Vector2(bx, by);

                float baseA = Mathf.Lerp(0.18f, 0.52f, (float)rng.NextDouble());
                bool warmRose = i % 3 == 0;
                img.color = warmRose
                    ? new Color(1.0f, 0.72f, 0.56f, baseA)
                    : new Color(1.0f, 0.90f, 0.64f, baseA);

                _motes.Add(new DustMote
                {
                    Rect = rt,
                    Img = img,
                    BasePos = new Vector2(bx, by),
                    SpeedY = Mathf.Lerp(9f, 24f, (float)rng.NextDouble()),
                    DriftAmp = Mathf.Lerp(10f, 28f, (float)rng.NextDouble()),
                    Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
                    BaseAlpha = baseA,
                });
            }
        }

        private MenuRow CreateMainRow(int idx, Transform parent, string label, string meta, float yOffset, Action onActivate)
        {
            var rowGo = new GameObject($"TitleRow_{idx}");
            rowGo.transform.SetParent(parent, false);
            var hitImg = rowGo.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(hitImg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 62, 0, yOffset);

            var btn = rowGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int captured = idx;
            btn.onClick.AddListener(() =>
            {
                _mainCursorIdx = captured;
                RefreshMainMenuVisuals();
                ActivateMainRow(captured);
            });
            AttachHover(rowGo, () =>
            {
                if (captured < _mainRows.Count && _mainRows[captured].Interactable && _mainCursorIdx != captured)
                {
                    _mainCursorIdx = captured;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    RefreshMainMenuVisuals();
                }
            });

            // Independent left-gutter Option #4 crisp 4-point star
            var starImg = new GameObject("Star4").AddComponent<Image>();
            starImg.transform.SetParent(rowGo.transform, false);
            starImg.sprite = JRPGUiArt.BattleCursorStar4;
            starImg.raycastTarget = false;
            SetRect(starImg.rectTransform, 0, 0.5f, 0, 0.5f, -30f, 0, 17, 17, 0, 0);

            var lbl = MakeText("Label", rowGo.transform, label, JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddCinemaShadow(lbl.gameObject, 1.8f, -2.2f, 0.96f);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, 0, -196, 0, 0, 4, 0);

            var metaTxt = MakeText("Meta", rowGo.transform, meta, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.95f, 0.87f, 0.66f, 0.90f), false, bestFit: true, minBestFit: 15);
            AddCinemaShadow(metaTxt.gameObject, 1.4f, -1.8f, 0.95f);
            SetRect(metaTxt.rectTransform, 1, 0, 1, 1, -196, 0, 196, 0, 4, 0);

            var activeRule = new GameObject("ActiveRule").AddComponent<Image>();
            activeRule.transform.SetParent(rowGo.transform, false);
            activeRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            activeRule.raycastTarget = false;
            SetRect(activeRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.5f, 6, 0);

            return new MenuRow
            {
                Root = rowGo,
                StarCursor = starImg,
                ActiveRule = activeRule,
                Label = lbl,
                Meta = metaTxt,
                Button = btn,
                OnActivate = onActivate,
            };
        }

        private void BuildSaveSlotDrawer(Transform safeParent)
        {
            const float drawerLeft = 84f;
            const float drawerWidth = 666f;

            _slotDrawer = new GameObject("ContinueSlotDrawer");
            _slotDrawer.transform.SetParent(safeParent, false);
            SetRect(_slotDrawer.AddComponent<RectTransform>(), 0, 1, 0, 1, drawerLeft, 0, drawerWidth, 760, 0, -96);

            // Top Header Row: "选择存档" (T2=28px Bold) left, clickable "[Esc] 返回标题" right
            var hdrTitle = MakeText("DrawerTitle", _slotDrawer.transform, "选择存档", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, true);
            AddCinemaShadow(hdrTitle.gameObject, 1.4f, -1.8f, 0.96f);
            SetRect(hdrTitle.rectTransform, 0, 1, 0, 1, 0, 0, 260, 42, 0, 0);

            var backGo = new GameObject("BtnBackTitle");
            backGo.transform.SetParent(_slotDrawer.transform, false);
            var backHit = backGo.AddComponent<Image>();
            backHit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(backHit.rectTransform, 1, 1, 1, 1, 0, 0, 152, 34, 0, -5);
            var backBtn = backGo.AddComponent<Button>();
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                CloseSaveSlotDrawer();
            });

            var keyFill = new GameObject("KeyFill").AddComponent<Image>();
            keyFill.transform.SetParent(backGo.transform, false);
            keyFill.color = new Color(0.06f, 0.08f, 0.14f, 0.84f);
            keyFill.raycastTarget = false;
            SetRect(keyFill.rectTransform, 0, 0.5f, 0, 0.5f, 0, 0, 46, 26, 0, 0);

            var keyBorder = new GameObject("KeyBorder").AddComponent<Image>();
            keyBorder.transform.SetParent(keyFill.transform, false);
            keyBorder.sprite = JRPGUiArt.BattleKeyMicroOutline;
            keyBorder.type = Image.Type.Sliced;
            keyBorder.color = new Color(0.88f, 0.78f, 0.55f, 0.78f);
            keyBorder.raycastTarget = false;
            StretchFull(keyBorder.rectTransform, 0, 0, 0, 0);

            var keyTxt = MakeText("KeyTxt", keyFill.transform, "Esc", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: JRPGUiArt.CinzelFont);
            StretchFull(keyTxt.rectTransform, 2, 2, 0, 0);

            var backTxt = MakeText("Lbl", backGo.transform, "返回标题", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.94f, 0.89f, 0.78f, 0.94f), false);
            AddCinemaShadow(backTxt.gameObject, 1.2f, -1.6f, 0.94f);
            SetRect(backTxt.rectTransform, 0, 0, 1, 1, 54, 0, 0, 0, 0, 0);

            // Header tapering champagne-gold hairline + anchor diamond
            var hdrRule = new GameObject("DrawerHeaderRule").AddComponent<Image>();
            hdrRule.transform.SetParent(_slotDrawer.transform, false);
            hdrRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            hdrRule.raycastTarget = false;
            SetRect(hdrRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.6f, 0, -52);

            var hdrPin = new GameObject("DrawerHeaderPin").AddComponent<Image>();
            hdrPin.transform.SetParent(_slotDrawer.transform, false);
            hdrPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            hdrPin.raycastTarget = false;
            SetRect(hdrPin.rectTransform, 0, 1, 0, 1, -3, 0, 6, 6, 0, -50f);

            var listGo = new GameObject("SlotList");
            listGo.transform.SetParent(_slotDrawer.transform, false);
            SetRect(listGo.AddComponent<RectTransform>(), 0, 0, 1, 1, 0, 0, 0, 0, 0, -88);
            var vl = listGo.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 21;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            _slotContainer = listGo.transform;

            _slotDrawer.SetActive(false);
        }

        private void OpenSaveSlotDrawer()
        {
            if (_slotDrawer == null || _slotContainer == null) return;
            for (int i = _slotContainer.childCount - 1; i >= 0; i--)
            {
                var ch = _slotContainer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }
            _slotRows.Clear();

            List<SaveSlotSummary> slots = SaveSystem.ListSlots(_saveDir);
            int firstExisting = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                int rowIdx = i;
                if (s.Exists && firstExisting < 0) firstExisting = i;
                bool isAuto = s.SlotIndex == SaveSystem.AutoSaveSlot;

                var rowGo = new GameObject($"Slot_{s.SlotIndex}");
                rowGo.transform.SetParent(_slotContainer, false);
                var rt = rowGo.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(666, 112);

                // 9-slice minimalist obsidian card frame (swaps between Selected / Idle / Empty)
                var cardFrame = rowGo.AddComponent<Image>();
                cardFrame.sprite = s.Exists ? JRPGUiArt.SaveCardIdleFrame : JRPGUiArt.SaveCardEmptyFrame;
                cardFrame.type = Image.Type.Sliced;
                cardFrame.color = Color.white;

                var btn = rowGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    _slotCursorIdx = rowIdx;
                    RefreshSlotVisuals();
                    ActivateSlotRow(rowIdx);
                });
                AttachHover(rowGo, () =>
                {
                    if (_slotCursorIdx != rowIdx)
                    {
                        _slotCursorIdx = rowIdx;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        RefreshSlotVisuals();
                    }
                });

                // Seamless champagne horizontal sheen inside selected card
                var sheen = new GameObject("CardSheen").AddComponent<Image>();
                sheen.transform.SetParent(rowGo.transform, false);
                sheen.sprite = JRPGUiArt.SaveCardSelectedSheen;
                sheen.raycastTarget = false;
                StretchFull(sheen.rectTransform, 4, 3, 3, 3);
                sheen.gameObject.SetActive(false);

                // Option #4 crisp 4-point star cursor in left gutter
                var star = new GameObject("Star4").AddComponent<Image>();
                star.transform.SetParent(rowGo.transform, false);
                star.sprite = JRPGUiArt.BattleCursorStar4;
                star.raycastTarget = false;
                SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, -30f, 0, 19, 19, 0, 0);

                // Column 1: Fixed-width badge ("自动" in LXGW T4=19px, or "01".."03" in Cinzel 20px; Bold when populated)
                string tag = isAuto ? "自动" : s.SlotIndex.ToString("00");
                var tagTxt = MakeText("Tag", rowGo.transform, tag,
                    isAuto ? JRPGUiArt.FontLabel : JRPGUiArt.FontNumeral,
                    TextAnchor.MiddleCenter,
                    s.Exists ? GoldFocus : IvoryMuted,
                    bold: s.Exists,
                    fontOverride: isAuto ? _font : JRPGUiArt.CinzelFont);
                AddCinemaShadow(tagTxt.gameObject, 1.2f, -1.6f, 0.95f);
                SetRect(tagTxt.rectTransform, 0, 0, 0, 1, 2, 0, 88, 0, 0, 0);

                // Delicate vertical divider between Column 1 and Column 2
                var divImg = new GameObject("ColDivider").AddComponent<Image>();
                divImg.transform.SetParent(rowGo.transform, false);
                divImg.sprite = JRPGUiArt.BattleHairlineVertical;
                divImg.color = new Color(0.90f, 0.80f, 0.56f, 0.36f);
                divImg.raycastTarget = false;
                SetRect(divImg.rectTransform, 0, 0, 0, 1, 90, 0, 1.5f, 0, 18, -18);

                // Column 2: Primary location (T3=24px Bold) & Party state (T4=19px Regular), or clean single empty line
                Text infoTxt;
                Text metaTxt = null;
                Text goldTxt = null;
                Text timeTxt = null;

                if (s.Exists)
                {
                    string mainInfo = RainbowUIManager.SanitizeDisplayLocation(s.SceneName);
                    infoTxt = MakeText("Info", rowGo.transform, mainInfo, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, true, bestFit: true, minBestFit: 19);
                    AddCinemaShadow(infoTxt.gameObject, 1.2f, -1.6f, 0.95f);
                    SetRect(infoTxt.rectTransform, 0, 1, 1, 1, 114, -196, 0, 34, 0, -18);

                    string partyInfo = $"{s.LeadName} · Lv.{s.LeadLevel} · {s.PartyCount}人队伍";
                    metaTxt = MakeText("Meta", rowGo.transform, partyInfo, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.93f, 0.93f, 0.95f, 0.94f), false);
                    AddCinemaShadow(metaTxt.gameObject, 1.0f, -1.4f, 0.92f);
                    SetRect(metaTxt.rectTransform, 0, 0, 1, 0, 114, -196, 0, 30, 18, 0);

                    // Column 3: Right-aligned Gold & Compact Timestamp (T4=19px)
                    goldTxt = MakeText("Gold", rowGo.transform, $"{s.Gold:N0} 银币", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldFocus, false);
                    AddCinemaShadow(goldTxt.gameObject, 1.0f, -1.4f, 0.92f);
                    SetRect(goldTxt.rectTransform, 1, 1, 1, 1, -24, 0, 176, 30, 0, -22);

                    timeTxt = MakeText("Time", rowGo.transform, FormatCompactSaveTime(s.SavedAtUtc), JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.84f, 0.86f, 0.91f, 0.90f), false);
                    AddCinemaShadow(timeTxt.gameObject, 1.0f, -1.4f, 0.90f);
                    SetRect(timeTxt.rectTransform, 1, 0, 1, 0, -24, 0, 176, 30, 18, 0);
                }
                else
                {
                    infoTxt = MakeText("Info", rowGo.transform, "—  空白存档  —", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
                    AddCinemaShadow(infoTxt.gameObject, 1.0f, -1.4f, 0.80f);
                    SetRect(infoTxt.rectTransform, 0, 0, 1, 1, 114, -24, 0, 0, 0, 0);
                }

                _slotRows.Add(new SlotRow
                {
                    Root = rowGo,
                    CardFrame = cardFrame,
                    CardSheen = sheen,
                    StarCursor = star,
                    Divider = divImg,
                    TagText = tagTxt,
                    InfoText = infoTxt,
                    MetaText = metaTxt,
                    GoldText = goldTxt,
                    TimeText = timeTxt,
                    Exists = s.Exists,
                    IsAuto = isAuto,
                    SlotIndex = s.SlotIndex,
                });
            }

            _slotCursorIdx = firstExisting >= 0 ? firstExisting : 0;
            ApplyDrawerModeChrome(DrawerMode.SaveSlots);
            RefreshSlotVisuals();
        }

        private void CloseSaveSlotDrawer()
        {
            ApplyDrawerModeChrome(DrawerMode.None);
            RefreshMainMenuVisuals();
        }

        public void OpenSettingsDrawer(int subTab = 0)
        {
            if (_settingsDrawer == null) return;
            _settingsSubTab = Mathf.Clamp(subTab, 0, 1);
            ApplyDrawerModeChrome(DrawerMode.SettingsAndGuide);
            RefreshSettingsDrawerContent();
        }

        private void CloseSettingsDrawer()
        {
            ApplyDrawerModeChrome(DrawerMode.None);
            RefreshMainMenuVisuals();
        }

        private void BuildSettingsDrawer(Transform safeParent)
        {
            const float drawerLeft = 84f;
            const float drawerWidth = 666f;

            _settingsDrawer = new GameObject("TitleSettingsDrawer");
            _settingsDrawer.transform.SetParent(safeParent, false);
            SetRect(_settingsDrawer.AddComponent<RectTransform>(), 0, 1, 0, 1, drawerLeft, 0, drawerWidth, 820, 0, -96);

            var hdrTitle = MakeText("DrawerTitle", _settingsDrawer.transform, "系统与指南", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, true);
            AddCinemaShadow(hdrTitle.gameObject, 1.4f, -1.8f, 0.96f);
            SetRect(hdrTitle.rectTransform, 0, 1, 0, 1, 0, 0, 260, 42, 0, 0);

            var backGo = new GameObject("BtnBackTitleFromSettings");
            backGo.transform.SetParent(_settingsDrawer.transform, false);
            var backHit = backGo.AddComponent<Image>();
            backHit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(backHit.rectTransform, 1, 1, 1, 1, 0, 0, 152, 34, 0, -5);
            var backBtn = backGo.AddComponent<Button>();
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                CloseSettingsDrawer();
            });

            var keyFill = new GameObject("KeyFill").AddComponent<Image>();
            keyFill.transform.SetParent(backGo.transform, false);
            keyFill.color = new Color(0.06f, 0.08f, 0.14f, 0.84f);
            keyFill.raycastTarget = false;
            SetRect(keyFill.rectTransform, 0, 0.5f, 0, 0.5f, 0, 0, 48, 24, 0, 0);
            var keyOutline = new GameObject("KeyOutline").AddComponent<Image>();
            keyOutline.transform.SetParent(keyFill.transform, false);
            keyOutline.sprite = JRPGUiArt.BattleKeyMicroOutline;
            keyOutline.type = Image.Type.Sliced;
            keyOutline.raycastTarget = false;
            StretchFull(keyOutline.rectTransform, 0, 0, 0, 0);
            var keyTxt = MakeText("KeyTxt", keyFill.transform, "ESC", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: JRPGUiArt.CinzelFont);
            StretchFull(keyTxt.rectTransform, 0, 0, 0, 0);

            var backLbl = MakeText("BackLbl", backGo.transform, "返回标题", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, IvoryIdle, false);
            AddCinemaShadow(backLbl.gameObject, 1.0f, -1.4f, 0.90f);
            SetRect(backLbl.rectTransform, 0, 0, 1, 1, 56, 0, 0, 0, 0, 0);

            // Sub-tab bar: 声音与画面 | 操作指南
            var tabBar = new GameObject("SettingsSubTabs");
            tabBar.transform.SetParent(_settingsDrawer.transform, false);
            SetRect(tabBar.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 44, 0, -56);

            CreateDrawerSubTab(tabBar.transform, "声音与画面", 0f, 180f, 0, out _settingsSubTabAudioLabel, out _settingsSubTabAudioLine);
            CreateDrawerSubTab(tabBar.transform, "操作指南", 204f, 160f, 1, out _settingsSubTabGuideLabel, out _settingsSubTabGuideLine);

            var topRule = new GameObject("SettingsRule").AddComponent<Image>();
            topRule.transform.SetParent(_settingsDrawer.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            topRule.color = new Color(1f, 1f, 1f, 0.42f);
            topRule.raycastTarget = false;
            SetRect(topRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.4f, 0, -104);

            var bodyGo = new GameObject("SettingsContent");
            bodyGo.transform.SetParent(_settingsDrawer.transform, false);
            SetRect(bodyGo.AddComponent<RectTransform>(), 0, 0, 1, 1, 0, 0, 0, 0, 0, -120);
            _settingsContent = bodyGo.transform;

            _settingsDrawer.SetActive(false);
        }

        private void CreateDrawerSubTab(Transform parent, string title, float x, float width, int tabIdx, out Text labelOut, out Image lineOut)
        {
            var go = new GameObject($"SubTab_{tabIdx}");
            go.transform.SetParent(parent, false);
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(hit.rectTransform, 0, 0, 0, 1, x, 0, width, 0, 0, 0);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (_settingsSubTab != tabIdx)
                {
                    _settingsSubTab = tabIdx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    RefreshSettingsDrawerContent();
                }
            });

            labelOut = MakeText("Lbl", go.transform, title, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddCinemaShadow(labelOut.gameObject, 1.2f, -1.6f, 0.92f);
            StretchFull(labelOut.rectTransform, 0, 0, 4, 0);

            lineOut = new GameObject("Line").AddComponent<Image>();
            lineOut.transform.SetParent(go.transform, false);
            lineOut.sprite = JRPGUiArt.BattleHairlineFadeRight;
            lineOut.raycastTarget = false;
            SetRect(lineOut.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.0f, 0, 0);
        }

        private void RefreshSettingsDrawerContent()
        {
            if (_settingsContent == null) return;
            for (int i = _settingsContent.childCount - 1; i >= 0; i--)
            {
                var ch = _settingsContent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(ch);
                else DestroyImmediate(ch);
            }

            bool isAudioTab = _settingsSubTab == 0;
            if (_settingsSubTabAudioLabel != null)
            {
                _settingsSubTabAudioLabel.color = isAudioTab ? IvoryBright : IvoryMuted;
                _settingsSubTabAudioLabel.fontStyle = isAudioTab ? FontStyle.Bold : FontStyle.Normal;
            }
            if (_settingsSubTabAudioLine != null) _settingsSubTabAudioLine.gameObject.SetActive(isAudioTab);
            if (_settingsSubTabGuideLabel != null)
            {
                _settingsSubTabGuideLabel.color = !isAudioTab ? IvoryBright : IvoryMuted;
                _settingsSubTabGuideLabel.fontStyle = !isAudioTab ? FontStyle.Bold : FontStyle.Normal;
            }
            if (_settingsSubTabGuideLine != null) _settingsSubTabGuideLine.gameObject.SetActive(!isAudioTab);

            if (!isAudioTab)
            {
                RenderTitleVisualControlsGuide(_settingsContent);
                return;
            }

            float y = -8f;
            const float stride = 92f;
            var audio = HD2DAudioManager.Instance;
            bool muted = audio != null && audio.IsMuted;
            float master = audio != null ? audio.MasterVolume : 0.85f;
            float bgm = audio != null ? audio.BgmVolume : 0.85f;
            float sfx = audio != null ? audio.SfxVolume : 0.90f;

            BuildTitleSettingCycleRow(_settingsContent, y, "画面风格", HD2DSpriteSource.UseHDAssets ? "高清重制" : "经典复古像素", () =>
            {
                HD2DSpriteSource.ToggleAssetMode();
                HD2DAudioManager.Instance?.PlayUiConfirm();
                RefreshSettingsDrawerContent();
            });
            y -= stride;

            BuildTitleVolumeRow(_settingsContent, y, "总音量", muted ? 0f : master, muted ? "已静音" : null,
                v => { if (audio != null) { if (audio.IsMuted && v > 0f) audio.SetMuted(false); audio.SetMasterVolume(v); audio.PlayUiCursor(); RefreshSettingsDrawerContent(); } },
                () => { audio?.ToggleMute(); RefreshSettingsDrawerContent(); });
            y -= stride;

            BuildTitleVolumeRow(_settingsContent, y, "背景音乐", bgm, null,
                v => { if (audio != null) { audio.SetBgmVolume(v); audio.PlayUiCursor(); RefreshSettingsDrawerContent(); } },
                null);
            y -= stride;

            BuildTitleVolumeRow(_settingsContent, y, "游戏音效", sfx, null,
                v => { if (audio != null) { audio.SetSfxVolume(v); audio.PlayUiCursor(); RefreshSettingsDrawerContent(); } },
                null);
            y -= stride;

            if (RainbowDisplaySettings.IsDesktopDisplaySupported)
            {
                BuildTitleSettingCycleRow(_settingsContent, y, "显示模式", RainbowDisplaySettings.CurrentDisplayLabel, () =>
                {
                    RainbowDisplaySettings.CycleDisplayPreset(1);
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    RefreshSettingsDrawerContent();
                });
            }
        }

        private void BuildTitleSettingCycleRow(Transform parent, float topY, string title, string valueText, Action onClick)
        {
            var rowGo = new GameObject($"TitleSet_{title}");
            rowGo.transform.SetParent(parent, false);
            var frame = rowGo.AddComponent<Image>();
            frame.sprite = JRPGUiArt.SaveCardIdleFrame;
            frame.type = Image.Type.Sliced;
            SetRect(frame.rectTransform, 0, 1, 1, 1, 0, 0, 0, 74, 0, topY);

            var btn = rowGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var t = MakeText("Title", rowGo.transform, title, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, false);
            AddCinemaShadow(t.gameObject, 1.2f, -1.6f, 0.92f);
            SetRect(t.rectTransform, 0, 0, 0, 1, 22, 0, 200, 0, 0, 0);

            var v = MakeText("Val", rowGo.transform, valueText, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldFocus, false);
            AddCinemaShadow(v.gameObject, 1.2f, -1.6f, 0.92f);
            SetRect(v.rectTransform, 1, 0, 1, 1, -344, 0, 320, 0, 0, 0);
        }

        private void BuildTitleVolumeRow(Transform parent, float topY, string title, float vol01, string mutedBadge, Action<float> onSetVolume, Action onMuteToggle)
        {
            var rowGo = new GameObject($"TitleVol_{title}");
            rowGo.transform.SetParent(parent, false);
            var frame = rowGo.AddComponent<Image>();
            frame.sprite = JRPGUiArt.SaveCardIdleFrame;
            frame.type = Image.Type.Sliced;
            SetRect(frame.rectTransform, 0, 1, 1, 1, 0, 0, 0, 74, 0, topY);

            var t = MakeText("Title", rowGo.transform, title, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, false);
            AddCinemaShadow(t.gameObject, 1.2f, -1.6f, 0.92f);
            SetRect(t.rectTransform, 0, 0, 0, 1, 22, 0, 148, 0, 0, 0);

            // Interactive scrub track: click anywhere on the gold track bar to jump straight to that volume!
            var trackHit = new GameObject("TrackHit").AddComponent<Image>();
            trackHit.transform.SetParent(rowGo.transform, false);
            trackHit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(trackHit.rectTransform, 0, 0.5f, 1, 0.5f, 174, -218, 0, 32, -16f, 0);

            var track = new GameObject("Track").AddComponent<Image>();
            track.transform.SetParent(trackHit.transform, false);
            track.color = new Color(0.08f, 0.10f, 0.16f, 0.92f);
            track.raycastTarget = false;
            SetRect(track.rectTransform, 0, 0.5f, 1, 0.5f, 0, 0, 0, 7, -3.5f, 0);

            float clamped = Mathf.Clamp01(vol01);
            var fill = new GameObject("Fill").AddComponent<Image>();
            fill.transform.SetParent(track.transform, false);
            fill.color = string.IsNullOrEmpty(mutedBadge) ? GoldFocus : new Color(0.94f, 0.42f, 0.40f, 1f);
            fill.raycastTarget = false;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(clamped, 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            var thumb = new GameObject("Thumb").AddComponent<Image>();
            thumb.transform.SetParent(track.transform, false);
            thumb.sprite = JRPGUiArt.BattleHairlineDiamond;
            thumb.color = string.IsNullOrEmpty(mutedBadge) ? IvoryBright : new Color(0.94f, 0.42f, 0.40f, 1f);
            thumb.raycastTarget = false;
            SetRect(thumb.rectTransform, clamped, 0.5f, clamped, 0.5f, 0, 0, 13, 13, 0, 0);
            thumb.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            var trackRt = trackHit.rectTransform;
            var trigger = trackHit.gameObject.AddComponent<EventTrigger>();
            void ApplyPointerVol(BaseEventData bed)
            {
                if (onSetVolume == null || !(bed is PointerEventData ped)) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(trackRt, ped.position, ped.pressEventCamera, out Vector2 lp))
                {
                    float w = Mathf.Max(1f, trackRt.rect.width);
                    float u = Mathf.Clamp01((lp.x - trackRt.rect.xMin) / w);
                    float snapped = Mathf.Round(u * 20f) / 20f;
                    onSetVolume(snapped);
                }
            }
            var pd = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            pd.callback.AddListener(ApplyPointerVol);
            trigger.triggers.Add(pd);

            BuildTitleTinyStepBtn(rowGo.transform, "－", -158f, () => onSetVolume?.Invoke(Mathf.Clamp01(Mathf.Round((clamped - 0.1f) * 10f) / 10f)));

            bool isMuted = !string.IsNullOrEmpty(mutedBadge);
            string pct = isMuted ? mutedBadge : $"{Mathf.RoundToInt(clamped * 100f)}%";
            var pctTxt = MakeText("Pct", rowGo.transform, pct, isMuted ? JRPGUiArt.FontLabel : JRPGUiArt.FontNumeral, TextAnchor.MiddleCenter,
                isMuted ? new Color(0.94f, 0.46f, 0.44f, 1f) : GoldFocus, !isMuted, fontOverride: isMuted ? null : JRPGUiArt.CinzelFont);
            AddCinemaShadow(pctTxt.gameObject, 1.0f, -1.4f, 0.90f);
            SetRect(pctTxt.rectTransform, 1, 0, 1, 1, -152, 0, 82, 0, 0, 0);
            if (onMuteToggle != null)
            {
                var muteBtn = pctTxt.gameObject.AddComponent<Button>();
                muteBtn.transition = Selectable.Transition.None;
                muteBtn.onClick.AddListener(() => onMuteToggle());
            }

            BuildTitleTinyStepBtn(rowGo.transform, "＋", -22f, () => onSetVolume?.Invoke(Mathf.Clamp01(Mathf.Round((clamped + 0.1f) * 10f) / 10f)));
        }

        private void BuildTitleTinyStepBtn(Transform parent, string symbol, float rightX, Action onClick)
        {
            var go = new GameObject($"Step_{symbol}");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.18f, 0.15f, 0.08f, 0.78f);
            SetRect(bg.rectTransform, 1, 0.5f, 1, 0.5f, rightX, 0, 44, 38, 0, 0);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var lbl = MakeText("Lbl", go.transform, symbol, JRPGUiArt.FontBody, TextAnchor.MiddleCenter, IvoryBright, false);
            StretchFull(lbl.rectTransform, 0, 0, 0, 0);
        }

        private void RenderTitleVisualControlsGuide(Transform parent)
        {
            // Icon-first segmented platform switcher (键鼠 | 手柄 | 触屏) + crisp 2-column visual keycap grid (ZERO prose walls!)
            string[] platforms = { "键鼠", "手柄", "触屏" };
            for (int i = 0; i < platforms.Length; i++)
            {
                int capIdx = i;
                bool active = _guidePlatformTab == i;
                var pill = new GameObject($"Plat_{i}");
                pill.transform.SetParent(parent, false);
                var bg = pill.AddComponent<Image>();
                bg.color = active ? new Color(0.24f, 0.19f, 0.09f, 0.72f) : new Color(0.08f, 0.10f, 0.15f, 0.44f);
                SetRect(bg.rectTransform, 0, 1, 0, 1, i * 116f, 0, 104, 36, 0, -6f);

                var btn = pill.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (_guidePlatformTab != capIdx)
                    {
                        _guidePlatformTab = capIdx;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        RefreshSettingsDrawerContent();
                    }
                });

                var lbl = MakeText("Lbl", pill.transform, platforms[i], JRPGUiArt.FontLabel, TextAnchor.MiddleCenter,
                    active ? GoldFocus : IvoryMuted, false);
                StretchFull(lbl.rectTransform, 0, 0, 0, 0);

                if (active)
                {
                    var line = new GameObject("ActiveLine").AddComponent<Image>();
                    line.transform.SetParent(pill.transform, false);
                    line.sprite = JRPGUiArt.BattleHairlineCenter;
                    line.color = GoldFocus;
                    line.raycastTarget = false;
                    SetRect(line.rectTransform, 0, 0, 1, 0, 6, -6, 0, 1.8f, 0, 0);
                }
            }

            (string keycap, bool ascii, string action)[] bindings;
            if (_guidePlatformTab == 0)
            {
                bindings = new[]
                {
                    ("WASD", true, "移动"),
                    ("SHIFT", true, "疾跑"),
                    ("SPACE", true, "确认 / 交互"),
                    ("ESC", true, "主菜单"),
                    ("M", true, "小地图"),
                    ("F8", true, "画面风格"),
                    ("F9", true, "静音"),
                };
            }
            else if (_guidePlatformTab == 1)
            {
                bindings = new[]
                {
                    ("LS", true, "移动"),
                    ("A", true, "确认 / 交互"),
                    ("B", true, "取消 / 返回"),
                    ("LB / RB", true, "菜单切页"),
                    ("START", true, "主菜单"),
                    ("SELECT", true, "小地图"),
                };
            }
            else
            {
                bindings = new[]
                {
                    ("左摇杆", false, "自由移动"),
                    ("疾跑钮", false, "切换快走"),
                    ("交互钮", false, "对话 / 宝箱"),
                    ("双指", false, "缩放镜头"),
                };
            }

            const float startY = -66f;
            const float rowH = 68f;
            const float colW = 316f;
            for (int i = 0; i < bindings.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                var b = bindings[i];

                var cell = new GameObject($"Bind_{i}");
                cell.transform.SetParent(parent, false);
                var frame = cell.AddComponent<Image>();
                frame.sprite = JRPGUiArt.SaveCardIdleFrame;
                frame.type = Image.Type.Sliced;
                frame.raycastTarget = false;
                SetRect(frame.rectTransform, 0, 1, 0, 1, col * (colW + 16f), 0, colW, 56, 0, startY - row * rowH);

                var capGo = new GameObject("KeyCap");
                capGo.transform.SetParent(cell.transform, false);
                var capImg = capGo.AddComponent<Image>();
                capImg.sprite = JRPGUiArt.BattleKeyMicroOutline;
                capImg.type = Image.Type.Sliced;
                capImg.color = new Color(0.95f, 0.86f, 0.62f, 0.90f);
                capImg.raycastTarget = false;
                SetRect(capImg.rectTransform, 0, 0.5f, 0, 0.5f, 14, 0, 96, 32, 0, 0);

                var capTxt = MakeText("CapTxt", capGo.transform, b.keycap,
                    b.ascii ? JRPGUiArt.FontNumeralSmall : JRPGUiArt.FontLabel,
                    TextAnchor.MiddleCenter, GoldFocus, b.ascii,
                    fontOverride: b.ascii ? JRPGUiArt.CinzelFont : null);
                StretchFull(capTxt.rectTransform, 2, 2, 0, 0);

                var actTxt = MakeText("Act", cell.transform, b.action, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, false);
                AddCinemaShadow(actTxt.gameObject, 1.0f, -1.4f, 0.90f);
                SetRect(actTxt.rectTransform, 0, 0, 1, 1, 124, -12, 0, 0, 0, 0);
            }
        }

        private void RefreshMainMenuVisuals()
        {
            for (int i = 0; i < _mainRows.Count; i++)
            {
                var r = _mainRows[i];
                bool sel = i == _mainCursorIdx && r.Interactable;
                if (r.StarCursor != null) r.StarCursor.gameObject.SetActive(sel);
                if (r.ActiveRule != null) r.ActiveRule.gameObject.SetActive(sel);
                if (r.Label != null)
                {
                    r.Label.color = !r.Interactable ? IvoryMuted : (sel ? IvoryBright : IvoryIdle);
                    r.Label.fontStyle = sel ? FontStyle.Bold : FontStyle.Normal;
                }
                if (r.Meta != null)
                {
                    // Minimalist calm: show right sub-label softly ONLY on the focused row (or muted "暂无存档" if disabled)
                    bool showMeta = sel || !r.Interactable;
                    r.Meta.gameObject.SetActive(showMeta);
                    r.Meta.color = !r.Interactable ? new Color(0.75f, 0.72f, 0.66f, 0.45f) : new Color(0.95f, 0.87f, 0.66f, 0.86f);
                }
            }
        }

        public static string FormatCompactSaveTime(string rawUtc)
        {
            if (string.IsNullOrWhiteSpace(rawUtc)) return "";
            string s = rawUtc.Trim();
            // Convert "2026-12-09 05:31:13" -> "12-09 05:31"
            if (s.Length >= 16 && s[4] == '-' && s[7] == '-')
                return s.Substring(5, 11);
            return s;
        }

        private void RefreshSlotVisuals()
        {
            for (int i = 0; i < _slotRows.Count; i++)
            {
                var r = _slotRows[i];
                bool sel = i == _slotCursorIdx;
                if (r.StarCursor != null) r.StarCursor.gameObject.SetActive(sel);
                if (r.CardFrame != null)
                {
                    r.CardFrame.sprite = sel
                        ? JRPGUiArt.SaveCardSelectedFrame
                        : (r.Exists ? JRPGUiArt.SaveCardIdleFrame : JRPGUiArt.SaveCardEmptyFrame);
                }
                if (r.CardSheen != null) r.CardSheen.gameObject.SetActive(sel);
                if (r.Divider != null)
                    r.Divider.color = new Color(0.90f, 0.80f, 0.56f, sel ? 0.56f : 0.28f);
                if (r.InfoText != null)
                    r.InfoText.color = !r.Exists ? IvoryMuted : (sel ? IvoryBright : new Color(0.95f, 0.94f, 0.90f, 0.94f));
                if (r.TagText != null)
                    r.TagText.color = !r.Exists ? IvoryMuted : (sel ? GoldFocus : GoldSub);
                if (r.MetaText != null)
                    r.MetaText.color = sel ? new Color(0.94f, 0.94f, 0.96f, 0.96f) : new Color(0.84f, 0.85f, 0.89f, 0.90f);
                if (r.GoldText != null)
                    r.GoldText.color = sel ? GoldFocus : new Color(0.91f, 0.82f, 0.58f, 0.92f);
                if (r.TimeText != null)
                    r.TimeText.color = sel ? new Color(0.86f, 0.87f, 0.91f, 0.92f) : new Color(0.76f, 0.78f, 0.84f, 0.86f);
            }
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
                t.resizeTextMinSize = minBestFit;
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

        private static void AddCinemaShadow(GameObject go, float dx, float dy, float alpha)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0.015f, 0.012f, 0.04f, alpha);
            s.effectDistance = new Vector2(dx, dy);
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
