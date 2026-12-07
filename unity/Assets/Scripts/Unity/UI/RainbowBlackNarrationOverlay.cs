using System;
using System.Text.RegularExpressions;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Full-screen cinema black narration overlay for ScriptYieldKind.BlackNarration (e.g. SC100..SC104 opening).
    /// Supports typewriter reveal, click/Space/A advance, and optional Skip Cutscene button.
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
            _font = uiFont != null ? uiFont : JRPGUiArt.GameFont;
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
            bg.color = new Color(0.01f, 0.015f, 0.04f, 1.0f);
            var clickBtn = _root.AddComponent<Button>();
            clickBtn.transition = Selectable.Transition.None;
            clickBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayDialogBlip();
                OnAdvanceRequested?.Invoke();
            });

            var txtGo = new GameObject("NarrationText");
            txtGo.transform.SetParent(_root.transform, false);
            var tRt = txtGo.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0.52f);
            tRt.anchorMax = new Vector2(0.5f, 0.52f);
            tRt.pivot = new Vector2(0.5f, 0.5f);
            tRt.sizeDelta = new Vector2(1380, 320);
            _bodyText = txtGo.AddComponent<Text>();
            _bodyText.font = _font;
            _bodyText.fontSize = 40;
            _bodyText.fontStyle = FontStyle.Bold;
            _bodyText.color = new Color(0.98f, 0.95f, 0.84f);
            _bodyText.alignment = TextAnchor.MiddleCenter;
            _bodyText.lineSpacing = 1.4f;
            _bodyText.raycastTarget = false;

            var hintGo = new GameObject("NarrationHint");
            hintGo.transform.SetParent(_root.transform, false);
            var hRt = hintGo.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0.08f);
            hRt.anchorMax = new Vector2(0.5f, 0.08f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.sizeDelta = new Vector2(600, 40);
            _hintText = hintGo.AddComponent<Text>();
            _hintText.font = _font;
            _hintText.fontSize = 21;
            _hintText.color = new Color(0.75f, 0.82f, 0.95f, 0.85f);
            _hintText.alignment = TextAnchor.MiddleCenter;
            _hintText.text = "点击画面 / Space / A 继续 ▶";
            _hintText.raycastTarget = false;

            // Optional Skip Cutscene button (top-right)
            _skipBtnGo = new GameObject("BtnSkipCutscene");
            _skipBtnGo.transform.SetParent(_root.transform, false);
            var sRt = _skipBtnGo.AddComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1, 1);
            sRt.anchorMax = new Vector2(1, 1);
            sRt.pivot = new Vector2(1, 1);
            sRt.anchoredPosition = new Vector2(-32, -28);
            sRt.sizeDelta = new Vector2(210, 48);
            var sImg = _skipBtnGo.AddComponent<Image>();
            if (JRPGUiArt.ButtonFrame != null) { sImg.sprite = JRPGUiArt.ButtonFrame; sImg.type = Image.Type.Sliced; }
            sImg.color = new Color(0.24f, 0.28f, 0.48f, 0.92f);
            var sBtn = _skipBtnGo.AddComponent<Button>();
            sBtn.onClick.AddListener(() =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnSkipCutsceneRequested?.Invoke();
            });
            var sLblGo = new GameObject("Lbl");
            sLblGo.transform.SetParent(_skipBtnGo.transform, false);
            var slRt = sLblGo.AddComponent<RectTransform>();
            slRt.anchorMin = Vector2.zero; slRt.anchorMax = Vector2.one;
            slRt.offsetMin = Vector2.zero; slRt.offsetMax = Vector2.zero;
            var sTxt = sLblGo.AddComponent<Text>();
            sTxt.font = _font;
            sTxt.fontSize = 20;
            sTxt.fontStyle = FontStyle.Bold;
            sTxt.color = Color.white;
            sTxt.alignment = TextAnchor.MiddleCenter;
            sTxt.text = "跳过开场动画 ⏭";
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
