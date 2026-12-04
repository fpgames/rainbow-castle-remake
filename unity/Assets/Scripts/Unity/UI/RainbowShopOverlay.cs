using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// 16:9 JRPG Buy/Sell Shop Overlay handling ScriptYieldKind.Shop (mode 0 = Buy, mode 1 = Sell).
    /// Supports touch, mouse, keyboard Esc, and Gamepad B close.
    /// </summary>
    public sealed class RainbowShopOverlay : MonoBehaviour
    {
        public bool IsOpen => _root != null && _root.activeSelf;
        public int CurrentMode => _mode;
        public int[] CurrentGoods => _goods;

        public bool TryBuyFromPlaytest(int itemId, out string msg)
        {
            msg = "";
            if (!IsOpen || _mode != 0 || _state == null || _db == null)
            {
                msg = "商店当前未处于购买模式";
                return false;
            }
            if (_goods == null || Array.IndexOf(_goods, itemId) < 0)
            {
                msg = $"货架上没有物品 #{itemId}";
                return false;
            }
            bool ok = SaveSystem.TryBuyItem(_state, _db, itemId, out msg);
            if (ok) HD2DAudioManager.Instance?.PlayUiConfirm();
            else HD2DAudioManager.Instance?.PlayUiCancel();
            if (_toastText != null)
            {
                _toastText.text = msg;
                _toastText.color = ok ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.52f, 0.48f);
            }
            RebuildList();
            return ok;
        }

        public bool TrySellFromPlaytest(int itemId, out string msg)
        {
            msg = "";
            if (!IsOpen || _mode != 1 || _state == null || _db == null)
            {
                msg = "商店当前未处于出售模式";
                return false;
            }
            bool ok = SaveSystem.TrySellItem(_state, _db, itemId, out msg);
            if (ok) HD2DAudioManager.Instance?.PlayUiConfirm();
            else HD2DAudioManager.Instance?.PlayUiCancel();
            if (_toastText != null)
            {
                _toastText.text = msg;
                _toastText.color = ok ? new Color(1f, 0.90f, 0.46f) : new Color(1f, 0.52f, 0.48f);
            }
            RebuildList();
            return ok;
        }

        private GameObject _root;
        private Text _titleText;
        private Text _goldText;
        private Text _toastText;
        private Transform _listContent;
        private Font _font;

        private ContentDatabase _db;
        private GameState _state;
        private int _mode; // 0 = Buy, 1 = Sell
        private int[] _goods = Array.Empty<int>();
        private Action _onClosed;

        public void Initialize(Transform parentCanvas, Font uiFont)
        {
            _font = uiFont != null ? uiFont : JRPGUiArt.GameFont;
            BuildUi(parentCanvas);
        }

        public void Open(ContentDatabase db, GameState state, int shopMode, int[] itemIds, Action onClosed)
        {
            _db = db;
            _state = state;
            _mode = shopMode;
            _goods = itemIds ?? Array.Empty<int>();
            _onClosed = onClosed;

            if (_root != null) _root.SetActive(true);
            if (_toastText != null) _toastText.text = _mode == 0 ? "点击物品即可购入（银币自动结算）" : "点击背包物品按原价 50% 出售";
            RebuildList();
        }

        public void Close()
        {
            if (!IsOpen) return;
            HD2DAudioManager.Instance?.PlayUiCancel();
            _root.SetActive(false);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!IsOpen) return;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
            {
                Close();
            }
        }

        private void RebuildList()
        {
            if (_listContent == null || _state == null || _db == null) return;
            for (int i = _listContent.childCount - 1; i >= 0; i--)
                Destroy(_listContent.GetChild(i).gameObject);

            if (_titleText != null)
                _titleText.text = _mode == 0 ? "✦ 冒险商铺 · 购入货品" : "✦ 冒险商铺 · 出售物品";
            if (_goldText != null)
                _goldText.text = $"当前银币：{_state.Gold} G";

            if (_mode == 0)
            {
                foreach (int itemId in _goods)
                {
                    var item = _db.GetItem(itemId);
                    if (item == null) continue;
                    int owned = _state.GetItemCount(itemId);
                    bool canAfford = _state.Gold >= item.Price;
                    string summary = FormatItemStats(item);
                    string rowText = $"【{item.Name}】  {item.Price} G   |   已拥有: {owned}   |   {summary}";

                    int capturedId = itemId;
                    var btn = CreateRowButton(_listContent, rowText, () =>
                    {
                        bool ok = SaveSystem.TryBuyItem(_state, _db, capturedId, out string msg);
                        if (ok) HD2DAudioManager.Instance?.PlayUiConfirm();
                        else HD2DAudioManager.Instance?.PlayUiCancel();
                        if (_toastText != null)
                        {
                            _toastText.text = msg;
                            _toastText.color = ok ? new Color(0.55f, 1f, 0.65f) : new Color(1f, 0.52f, 0.48f);
                        }
                        RebuildList();
                    }, canAfford ? new Color(0.11f, 0.24f, 0.54f, 0.94f) : new Color(0.18f, 0.14f, 0.22f, 0.78f));
                    btn.interactable = true;
                }
            }
            else
            {
                var sellable = _state.Inventory
                    .Where(kv => kv.Value > 0)
                    .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                    .Where(x => x.item != null && x.item.Price > 0 && x.item.Type != 3)
                    .OrderBy(x => x.item.Type)
                    .ThenBy(x => x.item.Id)
                    .ToList();

                if (sellable.Count == 0)
                {
                    var empty = MakeText("EmptyLbl", _listContent, "背包中暂无可出售的物品或装备。", 22, FontStyle.Normal, new Color(0.76f, 0.82f, 0.92f), TextAnchor.MiddleCenter);
                    empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
                    return;
                }

                foreach (var entry in sellable)
                {
                    int sellPrice = SaveSystem.GetSellPrice(entry.item);
                    string rowText = $"【{entry.item.Name}】 ×{entry.count}   |   售价: +{sellPrice} G   |   {FormatItemStats(entry.item)}";
                    int capturedId = entry.item.Id;
                    CreateRowButton(_listContent, rowText, () =>
                    {
                        bool ok = SaveSystem.TrySellItem(_state, _db, capturedId, out string msg);
                        if (ok) HD2DAudioManager.Instance?.PlayUiConfirm();
                        else HD2DAudioManager.Instance?.PlayUiCancel();
                        if (_toastText != null)
                        {
                            _toastText.text = msg;
                            _toastText.color = ok ? new Color(1f, 0.90f, 0.46f) : new Color(1f, 0.52f, 0.48f);
                        }
                        RebuildList();
                    }, new Color(0.18f, 0.26f, 0.44f, 0.94f));
                }
            }
        }

        private static string FormatItemStats(ItemDef item)
        {
            if (item == null) return "";
            if (item.IsEquipment && item.EquipBonuses != null && item.EquipBonuses.Count > 0)
            {
                var parts = new List<string>();
                foreach (var b in item.EquipBonuses)
                {
                    string stat = b.StatIdx switch
                    {
                        2 => "HP",
                        4 => "MP",
                        6 => "攻",
                        7 => "防",
                        8 => "速",
                        _ => "属性"
                    };
                    parts.Add(b.IsPercent ? $"{stat}+{b.Delta}%" : $"{stat}+{b.Delta}");
                }
                return string.Join(" ", parts);
            }
            if (item.IsBattleConsumable)
            {
                if (item.EffectKind == "Revive") return "复活阵亡队友";
                if (item.EffectKind == "RestoreMp" || item.EffectKind == "HealMp") return $"恢复 {Math.Abs(item.Power)} MP";
                return $"恢复 {Math.Abs(item.Power)} HP";
            }
            return "实用道具";
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowShopOverlay");
            _root.transform.SetParent(parentCanvas, false);
            var rootRt = _root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.08f, 0.72f);

            var card = new GameObject("ShopCard");
            card.transform.SetParent(_root.transform, false);
            var cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1060, 680);
            var cardImg = card.AddComponent<Image>();
            if (JRPGUiArt.PanelFrame != null)
            {
                cardImg.sprite = JRPGUiArt.PanelFrame;
                cardImg.type = Image.Type.Sliced;
            }
            else cardImg.color = new Color(0.06f, 0.11f, 0.44f, 0.96f);

            _titleText = MakeText("ShopTitle", card.transform, "✦ 冒险商铺", 30, FontStyle.Bold, new Color(1f, 0.90f, 0.46f), TextAnchor.MiddleLeft);
            SetAnchored(_titleText.rectTransform, 0, 1, 0, 1, new Vector2(30, -22), new Vector2(520, 44));

            _goldText = MakeText("ShopGold", card.transform, "当前银币：0 G", 24, FontStyle.Bold, new Color(1f, 0.94f, 0.62f), TextAnchor.MiddleRight);
            SetAnchored(_goldText.rectTransform, 1, 1, 1, 1, new Vector2(-190, -24), new Vector2(300, 40));

            var closeBtn = CreateSimpleButton(card.transform, "✕ 离开 (Esc)", Close, new Color(0.54f, 0.16f, 0.24f, 0.95f));
            SetAnchored(closeBtn.GetComponent<RectTransform>(), 1, 1, 1, 1, new Vector2(-24, -22), new Vector2(150, 44));

            // ScrollView for goods
            var svGo = new GameObject("ShopScrollView");
            svGo.transform.SetParent(card.transform, false);
            var svRt = svGo.AddComponent<RectTransform>();
            svRt.anchorMin = Vector2.zero;
            svRt.anchorMax = Vector2.one;
            svRt.offsetMin = new Vector2(28, 78);
            svRt.offsetMax = new Vector2(-28, -86);
            svGo.AddComponent<RectMask2D>();
            var svImg = svGo.AddComponent<Image>();
            svImg.color = new Color(0.02f, 0.04f, 0.14f, 0.55f);

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(svGo.transform, false);
            var cRt = contentGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0, 1);
            cRt.anchorMax = new Vector2(1, 1);
            cRt.pivot = new Vector2(0.5f, 1);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            var vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 10;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = svGo.AddComponent<ScrollRect>();
            sr.viewport = svRt;
            sr.content = cRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;
            _listContent = contentGo.transform;

            _toastText = MakeText("ShopToast", card.transform, "", 21, FontStyle.Bold, new Color(0.75f, 0.92f, 1f), TextAnchor.MiddleLeft);
            SetAnchored(_toastText.rectTransform, 0, 0, 0, 0, new Vector2(30, 22), new Vector2(980, 40));

            _root.SetActive(false);
        }

        private Button CreateRowButton(Transform parent, string text, Action onClick, Color bgColor)
        {
            var go = new GameObject("ShopRow");
            go.transform.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 56;
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.ButtonFrame != null)
            {
                img.sprite = JRPGUiArt.ButtonFrame;
                img.type = Image.Type.Sliced;
            }
            img.color = bgColor;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Lbl", go.transform, text, 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(20, 4);
            txt.rectTransform.offsetMax = new Vector2(-20, -4);
            return btn;
        }

        private Button CreateSimpleButton(Transform parent, string label, Action onClick, Color bgColor)
        {
            var go = new GameObject("Btn");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.ButtonFrame != null) { img.sprite = JRPGUiArt.ButtonFrame; img.type = Image.Type.Sliced; }
            img.color = bgColor;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Lbl", go.transform, label, 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        private Text MakeText(string name, Transform parent, string text, int size, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static void SetAnchored(RectTransform rt, float ax, float ay, float px, float py, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
