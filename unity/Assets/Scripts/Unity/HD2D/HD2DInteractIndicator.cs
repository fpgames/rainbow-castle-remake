using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Screen-Space projected floating interaction bubble anchored dead-center above the nearest interactable NPC's
    /// tilted billboard head (zero horizontal perspective parallax and zero wall clipping across all 16:9 positions).
    /// </summary>
    public sealed class HD2DInteractIndicator : MonoBehaviour
    {
        private Canvas _canvas;
        private RectTransform _bubbleRt;
        private Text _label;
        private HD2DBillboardSprite _targetBillboard;
        private Vector3 _npcHeadWorldPos;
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
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            var bgGo = new GameObject("BubbleBg");
            bgGo.transform.SetParent(transform, false);
            _bubbleRt = bgGo.AddComponent<RectTransform>();
            _bubbleRt.anchorMin = Vector2.zero;
            _bubbleRt.anchorMax = Vector2.zero;
            _bubbleRt.pivot = new Vector2(0.5f, 0f);
            _bubbleRt.sizeDelta = new Vector2(196f, 40f);

            // Unified Borderless Editorial obsidian veil + delicate 1px champagne-gold hairline frame
            var img = bgGo.AddComponent<Image>();
            img.color = new Color(0.022f, 0.032f, 0.058f, 0.90f);
            img.raycastTarget = false;

            var borderGo = new GameObject("HairlineBorder");
            borderGo.transform.SetParent(bgGo.transform, false);
            var bRt = borderGo.AddComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            var bImg = borderGo.AddComponent<Image>();
            bImg.sprite = RainbowEngine.Unity.UI.JRPGUiArt.BattleKeyMicroOutline;
            bImg.type = Image.Type.Sliced;
            bImg.color = new Color(0.96f, 0.86f, 0.60f, 0.85f);
            bImg.raycastTarget = false;

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(bgGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(10, 2);
            txtRt.offsetMax = new Vector2(-10, -2);

            _label = txtGo.AddComponent<Text>();
            _label.font = uiFont != null ? uiFont : RainbowEngine.Unity.UI.JRPGUiArt.EditorialFont;
            _label.fontSize = RainbowEngine.Unity.UI.JRPGUiArt.FontLabel;
            _label.fontStyle = FontStyle.Normal;
            _label.resizeTextForBestFit = true;
            _label.resizeTextMinSize = 15;
            _label.resizeTextMaxSize = RainbowEngine.Unity.UI.JRPGUiArt.FontLabel;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.color = new Color(0.98f, 0.94f, 0.80f, 1f);
            _label.raycastTarget = false;
            var sh = txtGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0.01f, 0.015f, 0.03f, 0.95f);
            sh.effectDistance = new Vector2(1.2f, -1.5f);
            _label.text = "✦ 空格  对话";

            gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            Canvas.willRenderCanvases += SyncScreenPosition;
        }

        private void OnDisable()
        {
            Canvas.willRenderCanvases -= SyncScreenPosition;
        }

        public void ShowAt(Vector3 npcWorldPos, string npcName, HD2DBillboardSprite npcBillboard = null)
        {
            _targetBillboard = npcBillboard;
            if (_targetBillboard != null)
            {
                _npcHeadWorldPos = _targetBillboard.GetExactHeadTopWorldPos();
            }
            else
            {
                // Fallback matching HD2DBillboardSprite (WorldHeight=1.44, BillboardTiltDegrees=28)
                const float tiltRad = 28f * Mathf.Deg2Rad;
                const float headLen = 1.44f * 0.94f;
                _npcHeadWorldPos = npcWorldPos + new Vector3(0f, headLen * Mathf.Cos(tiltRad), headLen * Mathf.Sin(tiltRad));
            }
            string displayName = string.IsNullOrEmpty(npcName) ? "对话" : npcName;
            if (_label != null) _label.text = $"✦ 空格  {displayName}";
            if (!_visible)
            {
                _visible = true;
                gameObject.SetActive(true);
            }
            SyncScreenPosition();
        }

        public void Hide()
        {
            _targetBillboard = null;
            if (_visible)
            {
                _visible = false;
                gameObject.SetActive(false);
            }
        }

        private void SyncScreenPosition()
        {
            if (!_visible || _bubbleRt == null || _canvas == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 headPos = _targetBillboard != null ? _targetBillboard.GetExactHeadTopWorldPos() : _npcHeadWorldPos;
            Vector3 vp = cam.WorldToViewportPoint(headPos);
            if (vp.z <= 0.1f)
            {
                _bubbleRt.gameObject.SetActive(false);
                return;
            }
            if (!_bubbleRt.gameObject.activeSelf) _bubbleRt.gameObject.SetActive(true);
            float scaleFactor = Mathf.Max(0.5f, _canvas.scaleFactor);
            float canvasH = _canvas.pixelRect.height / scaleFactor;
            float uiScale = Mathf.Max(0.5f, canvasH / 720f);
            float bobPx = Mathf.Sin(Time.time * 4.2f) * 3.5f;
            Vector2 anchor = new Vector2(vp.x, vp.y);
            _bubbleRt.anchorMin = anchor;
            _bubbleRt.anchorMax = anchor;
            _bubbleRt.localScale = Vector3.one * uiScale;
            _bubbleRt.anchoredPosition = new Vector2(0f, (4f + bobPx) * uiScale);
        }
    }
}
