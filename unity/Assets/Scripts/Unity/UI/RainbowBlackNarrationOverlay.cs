using System;
using System.Text.RegularExpressions;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Full-screen cinema dark-ink narration overlay for ScriptYieldKind.BlackNarration (e.g. SC100..SC104 opening).
    /// Issue #63 / #81: SourceHanSerifSC-SemiBold editorial typography, subtle gold framing hairlines, and borderless Skip prompt.
    /// </summary>
    public sealed class RainbowBlackNarrationOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;
        public string CleanedText => _fullText;

        public event Action OnAdvanceRequested;
        public event Action OnSkipCutsceneRequested;

        private GameObject _root;
        private Text _bodyText;
        private Text _hintText;
        private GameObject _skipBtnGo;
        private Font _font;

        private string _fullText = "";
        private float _elapsed;
        private bool _done = true;
        private const float CharsPerSec = 36f;
        private const int ImmediateTitleThreshold = 28;

        public void Initialize(Transform parentCanvas, Font uiFont)
        {
            var editorial = JRPGUiArt.EditorialFont;
            _font = editorial != null ? editorial : (uiFont != null ? uiFont : JRPGUiArt.GameFont);
            BuildUi(parentCanvas);
        }

        public void Show(string rawText, bool allowSkipCutscene)
        {
            if (_root == null) return;
            _fullText = CleanMarkup(rawText);
            _elapsed = 0f;
            bool showImmediately = string.IsNullOrEmpty(_fullText) || _fullText.Length <= ImmediateTitleThreshold;
            _done = showImmediately;
            if (_bodyText != null)
            {
                _bodyText.text = showImmediately ? _fullText : _fullText.Substring(0, 1);
            }
            if (_skipBtnGo != null) _skipBtnGo.SetActive(allowSkipCutscene);
            _root.SetActive(true);
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
            _done = true;
        }

        public bool TryCompleteOrAdvance()
        {
            if (!IsVisible) return false;
            if (!_done)
            {
                _done = true;
                if (_bodyText != null) _bodyText.text = _fullText;
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!IsVisible) return;
            if (!_done)
            {
                _elapsed += Time.deltaTime;
                int shown = Mathf.FloorToInt(_elapsed * CharsPerSec);
                if (shown >= _fullText.Length)
                {
                    _done = true;
                    if (_bodyText != null) _bodyText.text = _fullText;
                }
                else if (_bodyText != null)
                {
                    _bodyText.text = _fullText.Substring(0, shown);
                }
            }

            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool press = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (press)
            {
                HD2DAudioManager.Instance?.PlayDialogBlip();
                OnAdvanceRequested?.Invoke();
                return;
            }

            if (_skipBtnGo != null && _skipBtnGo.activeSelf)
            {
                bool skipPress = (kb != null && kb.escapeKey.wasPressedThisFrame)
                    || (pad != null && pad.startButton.wasPressedThisFrame);
                if (skipPress)
                {
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    OnSkipCutsceneRequested?.Invoke();
                }
            }
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowBlackNarrationOverlay");
            _root.transform.SetParent(parentCanvas, false);
            var rt = _root.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var bg = _root.AddComponent<Image>();
            bg.color = new Color(0.018f, 0.022f, 0.038f, 1.0f);
            var clickBtn = _root.AddComponent<Button>();
            clickBtn.transition = Selectable.Transition.None;
            clickBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayDialogBlip();
                OnAdvanceRequested?.Invoke();
            });

            var safeGo = new GameObject("NarrationSafeRoot");
            safeGo.transform.SetParent(_root.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // Delicate top & bottom editorial champagne-gold hairlines framing the narration prose
            var topRule = new GameObject("NarrationTopRule").AddComponent<Image>();
            topRule.transform.SetParent(safeGo.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineCenter;
            topRule.color = new Color(1f, 1f, 1f, 0.52f);
            topRule.raycastTarget = false;
            var trRt = topRule.rectTransform;
            trRt.anchorMin = new Vector2(0.5f, 0.70f);
            trRt.anchorMax = new Vector2(0.5f, 0.70f);
            trRt.sizeDelta = new Vector2(680f, 1.8f);

            var botRule = new GameObject("NarrationBotRule").AddComponent<Image>();
            botRule.transform.SetParent(safeGo.transform, false);
            botRule.sprite = JRPGUiArt.BattleHairlineCenter;
            botRule.color = new Color(1f, 1f, 1f, 0.52f);
            botRule.raycastTarget = false;
            var brRt = botRule.rectTransform;
            brRt.anchorMin = new Vector2(0.5f, 0.34f);
            brRt.anchorMax = new Vector2(0.5f, 0.34f);
            brRt.sizeDelta = new Vector2(680f, 1.8f);

            var txtGo = new GameObject("NarrationText");
            txtGo.transform.SetParent(safeGo.transform, false);
            var tRt = txtGo.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0.52f);
            tRt.anchorMax = new Vector2(0.5f, 0.52f);
            tRt.pivot = new Vector2(0.5f, 0.5f);
            tRt.sizeDelta = new Vector2(1380, 340);
            _bodyText = txtGo.AddComponent<Text>();
            _bodyText.font = _font;
            _bodyText.fontSize = JRPGUiArt.FontDisplay;
            _bodyText.fontStyle = FontStyle.Normal;
            _bodyText.color = new Color(0.98f, 0.96f, 0.90f, 1f);
            _bodyText.alignment = TextAnchor.MiddleCenter;
            _bodyText.lineSpacing = 1.56f;
            _bodyText.raycastTarget = false;
            var bodySh = txtGo.AddComponent<Shadow>();
            bodySh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            bodySh.effectDistance = new Vector2(1.5f, -2.0f);

            var hintGo = new GameObject("NarrationHint");
            hintGo.transform.SetParent(safeGo.transform, false);
            var hRt = hintGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0.09f);
            hRt.anchorMax = new Vector2(0.5f, 0.09f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.sizeDelta = new Vector2(560, 36);
            _hintText = hintGo.AddComponent<Text>();
            _hintText.font = _font;
            _hintText.fontSize = JRPGUiArt.FontLabel;
            _hintText.color = new Color(0.97f, 0.91f, 0.74f, 0.95f);
            _hintText.alignment = TextAnchor.MiddleCenter;
            _hintText.text = "◆   点击画面或按空格继续";
            _hintText.raycastTarget = false;
            var hintSh = hintGo.AddComponent<Shadow>();
            hintSh.effectColor = new Color(0f, 0f, 0f, 0.90f);
            hintSh.effectDistance = new Vector2(1.2f, -1.5f);

            // Borderless top-right Skip Cutscene editorial link (ZERO blue box!)
            _skipBtnGo = new GameObject("BtnSkipCutscene");
            _skipBtnGo.transform.SetParent(safeGo.transform, false);
            var sRt = _skipBtnGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1, 1);
            sRt.anchorMax = new Vector2(1, 1);
            sRt.pivot = new Vector2(1, 1);
            sRt.anchoredPosition = new Vector2(-76, -34);
            sRt.sizeDelta = new Vector2(240, 42);
            var sHit = _skipBtnGo.AddComponent<Image>();
            sHit.color = new Color(0f, 0f, 0f, 0.004f);
            var sBtn = _skipBtnGo.AddComponent<Button>();
            sBtn.transition = Selectable.Transition.None;
            sBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnSkipCutsceneRequested?.Invoke();
            });

            var sLblGo = new GameObject("Lbl");
            sLblGo.transform.SetParent(_skipBtnGo.transform, false);
            var slRt = sLblGo.AddComponent<RectTransform>();
            slRt.anchorMin = Vector2.zero;
            slRt.anchorMax = Vector2.one;
            slRt.offsetMin = new Vector2(0, 8);
            slRt.offsetMax = Vector2.zero;
            var sTxt = sLblGo.AddComponent<Text>();
            sTxt.font = _font;
            sTxt.fontSize = JRPGUiArt.FontLabel;
            sTxt.color = new Color(0.96f, 0.88f, 0.68f, 0.96f);
            sTxt.alignment = TextAnchor.MiddleRight;
            sTxt.text = "跳过开场剧情  [Esc]";
            sTxt.raycastTarget = false;

            var sRule = new GameObject("SkipRule").AddComponent<Image>();
            sRule.transform.SetParent(_skipBtnGo.transform, false);
            sRule.sprite = JRPGUiArt.BattleHairlineFadeLeft;
            sRule.color = new Color(1f, 1f, 1f, 0.72f);
            sRule.raycastTarget = false;
            var srRt = sRule.rectTransform;
            srRt.anchorMin = new Vector2(0, 0);
            srRt.anchorMax = new Vector2(1, 0);
            srRt.offsetMin = new Vector2(24, 2);
            srRt.offsetMax = new Vector2(0, 3.6f);

            _root.SetActive(false);
        }

        public static string CleanMarkup(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string stripped = Regex.Replace(raw, @"\\[a-zA-Z]", "");
            var lines = stripped.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Regex.Replace(lines[i], @"[ \t]{2,}", " ").Trim();
            }
            return string.Join("\n", lines).Trim();
        }
    }
}
