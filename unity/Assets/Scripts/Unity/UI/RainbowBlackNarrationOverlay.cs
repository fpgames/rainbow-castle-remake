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
    /// Issue #89: Pure minimalist cinema typography (zero redundant top/bottom framing rules) and unified [ESC] Skip prompt.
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

            // Borderless top-right Skip Cutscene editorial link aligned to 96/36 safe margin + Cinzel Esc keycap
            _skipBtnGo = new GameObject("BtnSkipCutscene");
            _skipBtnGo.transform.SetParent(safeGo.transform, false);
            var sRt = _skipBtnGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1, 1);
            sRt.anchorMax = new Vector2(1, 1);
            sRt.pivot = new Vector2(1, 1);
            sRt.anchoredPosition = new Vector2(-96, -36);
            sRt.sizeDelta = new Vector2(216, 36);
            var sHit = _skipBtnGo.AddComponent<Image>();
            sHit.color = new Color(0f, 0f, 0f, 0.004f);
            var sBtn = _skipBtnGo.AddComponent<Button>();
            sBtn.transition = Selectable.Transition.None;
            sBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnSkipCutsceneRequested?.Invoke();
            });

            var keyGo = new GameObject("KeyCap");
            keyGo.transform.SetParent(_skipBtnGo.transform, false);
            var keyImg = keyGo.AddComponent<Image>();
            keyImg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            keyImg.type = Image.Type.Sliced;
            keyImg.color = new Color(0.95f, 0.87f, 0.66f, 0.72f);
            keyImg.raycastTarget = false;
            var kRt = keyImg.rectTransform;
            kRt.anchorMin = new Vector2(1, 0.5f);
            kRt.anchorMax = new Vector2(1, 0.5f);
            kRt.pivot = new Vector2(1, 0.5f);
            kRt.anchoredPosition = Vector2.zero;
            kRt.sizeDelta = new Vector2(46, 24);

            var kTxtGo = new GameObject("K");
            kTxtGo.transform.SetParent(keyGo.transform, false);
            var ktRt = kTxtGo.AddComponent<RectTransform>();
            ktRt.anchorMin = Vector2.zero;
            ktRt.anchorMax = Vector2.one;
            ktRt.offsetMin = Vector2.zero;
            ktRt.offsetMax = Vector2.zero;
            var kTxt = kTxtGo.AddComponent<Text>();
            kTxt.font = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            kTxt.fontSize = JRPGUiArt.FontNumeralSmall;
            kTxt.fontStyle = FontStyle.Bold;
            kTxt.color = new Color(0.96f, 0.88f, 0.68f, 0.90f);
            kTxt.alignment = TextAnchor.MiddleCenter;
            kTxt.text = "ESC";
            kTxt.raycastTarget = false;

            var sLblGo = new GameObject("Lbl");
            sLblGo.transform.SetParent(_skipBtnGo.transform, false);
            var slRt = sLblGo.AddComponent<RectTransform>();
            slRt.anchorMin = Vector2.zero;
            slRt.anchorMax = Vector2.one;
            slRt.offsetMin = Vector2.zero;
            slRt.offsetMax = new Vector2(-56, 0);
            var sTxt = sLblGo.AddComponent<Text>();
            sTxt.font = _font;
            sTxt.fontSize = JRPGUiArt.FontLabel;
            sTxt.color = new Color(0.94f, 0.89f, 0.78f, 0.84f);
            sTxt.alignment = TextAnchor.MiddleRight;
            sTxt.text = "跳过开场剧情";
            sTxt.raycastTarget = false;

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
