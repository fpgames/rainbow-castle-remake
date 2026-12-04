using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Modern World-Space floating speech/interaction bubble hovering smoothly over the nearest interactable NPC.
    /// </summary>
    public sealed class HD2DInteractIndicator : MonoBehaviour
    {
        private Canvas _canvas;
        private Text _label;
        private Vector3 _targetBasePos;
        private bool _visible;

        public static HD2DInteractIndicator Create(Font uiFont)
        {
            var go = new GameObject("HD2D_InteractBubble");
            var ind = go.AddComponent<HD2DInteractIndicator>();
            ind.BuildVisual(uiFont);
            return ind;
        }

        private void BuildVisual(Font uiFont)
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.sortingOrder = 50;

            var rt = _canvas.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(244f, 52f);
            rt.localScale = Vector3.one * 0.011f;

            var bgGo = new GameObject("BubbleBg");
            bgGo.transform.SetParent(transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var img = bgGo.AddComponent<Image>();
            img.color = new Color(0.08f, 0.11f, 0.22f, 0.92f);
            var outline = bgGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.96f, 0.80f, 0.34f, 0.95f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(bgGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(10, 2);
            txtRt.offsetMax = new Vector2(-10, -2);

            _label = txtGo.AddComponent<Text>();
            _label.font = uiFont != null ? uiFont : RainbowEngine.Unity.UI.JRPGUiArt.GameFont;
            _label.fontSize = 23;
            _label.fontStyle = FontStyle.Normal;
            _label.resizeTextForBestFit = true;
            _label.resizeTextMinSize = 16;
            _label.resizeTextMaxSize = 23;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.color = new Color(1f, 0.94f, 0.68f, 1f);
            _label.text = "◆ [Space] 对话";

            gameObject.SetActive(false);
        }

        public void ShowAt(Vector3 npcWorldPos, string npcName)
        {
            _targetBasePos = npcWorldPos + new Vector3(0f, 1.85f, 0f);
            string displayName = string.IsNullOrEmpty(npcName) ? "对话" : npcName;
            if (_label != null) _label.text = $"◆ [Space] {displayName}";
            if (!_visible)
            {
                _visible = true;
                gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            if (_visible)
            {
                _visible = false;
                gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (!_visible) return;
            float bob = Mathf.Sin(Time.time * 4.2f) * 0.08f;
            transform.position = _targetBasePos + new Vector3(0f, bob, 0f);
            var cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation;
            }
        }
    }
}
