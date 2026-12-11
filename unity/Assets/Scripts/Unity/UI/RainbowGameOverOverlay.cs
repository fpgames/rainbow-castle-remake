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
    /// Formal HD-2D Borderless Editorial Game Over Overlay (Issue #101):
    /// Replaces prototype auto-revive fallback with solemn defeat cinema + immediate recovery choices:
    ///   1. Load Latest Auto-Save (seamless retry without title-screen roundtrip)
    ///   2. Load Manual Save Slot (inline 3-slot picker)
    ///   3. Return to Title Screen (authentic original fallback)
    /// Unified LXGWNeoZhiSong + Cinzel Bold typography, full KB/M + Gamepad + Touch support.
    /// </summary>
    public sealed class RainbowGameOverOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;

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

        private GameObject _root;
        private CanvasGroup _canvasGroup;
        private Text _contextText;
        private Transform _actionContainer;
        private Text _legendText;
        private Font _font;
        private string _saveDir;

        private readonly List<ActionRow> _rows = new List<ActionRow>();
        private int _cursorIdx;
        private bool _showingManualSlots;
        private float _fadeTimer;
        private float _navCooldown;
        private float _animTime;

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

            if (_contextText != null)
            {
                string loc = RainbowUIManager.SanitizeDisplayLocation(defeatLocation);
                string partyInfo = "";
                if (state?.Party != null && state.Party.Count > 0)
                {
                    var lead = state.Party[0];
                    partyInfo = $"   ·   {lead.Name}  {lead.Level}级（{state.Party.Count}人队伍）";
                }
                _contextText.text = $"失利地点：{loc}{partyInfo}";
            }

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
            if (wasVisible) OnVisibilityChanged?.Invoke(false);
        }

        private void Update()
        {
            if (!IsVisible) return;
            float dt = Time.unscaledDeltaTime;
            _animTime += dt;
            if (_navCooldown > 0f) _navCooldown -= dt;

            if (_canvasGroup != null && _canvasGroup.alpha < 1f)
            {
                _fadeTimer += dt;
                _canvasGroup.alpha = Mathf.Clamp01(_fadeTimer / 0.55f);
            }

            float starScale = 1f + Mathf.Sin(_animTime * 3.6f) * 0.08f;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].Star != null && _rows[i].Star.gameObject.activeSelf)
                    _rows[i].Star.rectTransform.localScale = Vector3.one * starScale;
            }

            if (_fadeTimer < 0.25f) return;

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
            HD2DAudioManager.Instance?.PlayUiConfirm();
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
                        : "空白存档";
                    AddActionRow($"读取存档 {slotIdx}", meta, y, ms.Exists, () =>
                    {
                        Hide();
                        OnLoadSlotRequested?.Invoke(slotIdx);
                    });
                    y -= 66f;
                }
                AddActionRow("返回上一级", "选择其他方式", y - 8f, true, () =>
                {
                    _showingManualSlots = false;
                    RebuildActions();
                });

                if (_legendText != null) _legendText.text = "方向键  选择存档      ·      回车  读取进度      ·      退出键  返回";
            }
            else
            {
                bool hasAuto = autoSlot != null && autoSlot.Exists;
                string autoMeta = hasAuto
                    ? $"{RainbowUIManager.SanitizeDisplayLocation(autoSlot.SceneName)} · {RainbowTitleOverlay.FormatCompactSaveTime(autoSlot.SavedAtUtc)}"
                    : "暂无自动存档";
                AddActionRow("读取最近自动存档", autoMeta, 0f, hasAuto, () =>
                {
                    Hide();
                    OnLoadSlotRequested?.Invoke(SaveSystem.AutoSaveSlot);
                });

                bool hasAnyManual = false;
                foreach (var ms in manualSlots) if (ms.Exists) { hasAnyManual = true; break; }
                AddActionRow("选择手动存档读取", hasAnyManual ? "查看三个存档栏位" : "暂无手动存档", -68f, hasAnyManual, () =>
                {
                    _showingManualSlots = true;
                    RebuildActions();
                });

                AddActionRow("返回标题画面", "结束本次冒险", -136f, true, () =>
                {
                    Hide();
                    OnReturnToTitleRequested?.Invoke();
                });

                if (_legendText != null) _legendText.text = "方向键  选择      ·      回车  确认";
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
            SetRect(hit.rectTransform, 0, 1, 1, 1, 0, 0, 0, 58, 0, yOffset);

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
            SetRect(lbl.rectTransform, 0, 0, 1, 1, 38, -380, 0, 0, 2, 0);

            var metaTxt = MakeText("Meta", rowGo.transform, meta, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldSub, false);
            AddShadow(metaTxt.gameObject);
            SetRect(metaTxt.rectTransform, 1, 0, 1, 1, -380, 0, 376, 0, 2, 0);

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
            var rootRt = _root.AddComponent<RectTransform>();
            StretchFull(rootRt, 0, 0, 0, 0);
            _canvasGroup = _root.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;

            // Deep obsidian cinema ink backdrop
            var bg = _root.AddComponent<Image>();
            bg.color = new Color(0.012f, 0.008f, 0.016f, 0.94f);

            // Subtle solemn crimson horizontal atmospheric band
            var band = new GameObject("DefeatBandVeil").AddComponent<Image>();
            band.transform.SetParent(_root.transform, false);
            band.sprite = JRPGUiArt.BattleVeilVictoryBand;
            band.color = new Color(0.45f, 0.10f, 0.12f, 0.56f);
            band.raycastTarget = false;
            StretchFull(band.rectTransform, 0, 0, 0, 0);

            var safeGo = new GameObject("GameOverSafeRoot");
            safeGo.transform.SetParent(_root.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            var centerGo = new GameObject("GameOverCenter");
            centerGo.transform.SetParent(safeGo.transform, false);
            SetRect(centerGo.AddComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 760, 620, 0, 0);

            var title = MakeText("GameOverTitle", centerGo.transform, "全  军  覆  没", JRPGUiArt.FontHero, TextAnchor.MiddleCenter, CrimsonTitle, true);
            AddShadow(title.gameObject, 2.4f, -3.4f, 0.96f);
            SetRect(title.rectTransform, 0, 1, 1, 1, 0, 0, 0, 90, 0, -10);

            var orn = new GameObject("DefeatOrnament").AddComponent<Image>();
            orn.transform.SetParent(centerGo.transform, false);
            orn.sprite = JRPGUiArt.BattleVictoryOrnament;
            orn.color = CrimsonAccent;
            orn.raycastTarget = false;
            SetRect(orn.rectTransform, 0.5f, 1, 0.5f, 1, 0, 0, 560, 22, 0, -110);

            var sub = MakeText("GameOverSub", centerGo.transform,
                "冒险队伍已全员力竭倒下……\n整顿旗鼓，再度踏上寻回七彩宝石的征程。",
                JRPGUiArt.FontBody, TextAnchor.MiddleCenter, IvoryIdle, false);
            sub.lineSpacing = 1.62f;
            AddShadow(sub.gameObject);
            SetRect(sub.rectTransform, 0, 1, 1, 1, 20, -20, 0, 88, 0, -148);

            _contextText = MakeText("DefeatContext", centerGo.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldSub, false);
            AddShadow(_contextText.gameObject);
            SetRect(_contextText.rectTransform, 0, 1, 1, 1, 20, -20, 0, 32, 0, -244);

            var actionsGo = new GameObject("GameOverActions");
            actionsGo.transform.SetParent(centerGo.transform, false);
            SetRect(actionsGo.AddComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, 0, 0, 740, 290, 0, -308);
            _actionContainer = actionsGo.transform;

            _legendText = MakeText("GameOverLegend", safeGo.transform, "方向键  选择      ·      回车  确认",
                JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, new Color(0.88f, 0.85f, 0.80f, 0.84f), false);
            AddShadow(_legendText.gameObject);
            SetRect(_legendText.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 760, 30, 36, 0);

            _root.SetActive(false);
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
