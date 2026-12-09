using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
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
    /// Issue #63 Full-Screen Borderless Editorial High-Clarity Adventurer Shop Overlay (1920x1080):
    /// - Unified Ink-Veil aesthetic (zero closed blue boxes), SourceHanSerifSC-SemiBold font, Option #4 4-point star cursor,
    ///   GPU bottom-feathered floating 512x512 party busts.
    /// - Elevated operational clarity: high-contrast [Q]/[E] Buy/Sell mode toggle, explicit top-right clickable
    ///   "离开商铺 [Esc]" exit CTA, pixel-aligned tabular shelf with clear owned/price readout, live 4-hero equipment
    ///   stat comparison, luminous double-hairline Primary CTA bar with post-transaction balance, and 16pt legend.
    /// - 100% compatible with ScriptYieldKind.Shop and HD2DPlaytestService (TryBuyFromPlaytest / TrySellFromPlaytest).
    /// </summary>
    public sealed class RainbowShopOverlay : MonoBehaviour
    {
        public bool IsOpen => _root != null && _root.activeSelf;
        public int CurrentMode => _mode;
        public int[] CurrentGoods => _goods;
        public bool WasClosedThisFrame => _closedFrame == Time.frameCount;
        public event Action<bool> OnVisibilityChanged;

        private static readonly string[] SlotNames = { "武器", "头盔", "铠甲", "盾牌", "饰品" };

        private static readonly Color IvoryBright = new Color(0.99f, 0.98f, 0.95f, 1.00f);
        private static readonly Color IvoryIdle   = new Color(0.94f, 0.91f, 0.86f, 0.86f);
        private static readonly Color IvorySub    = new Color(0.88f, 0.84f, 0.78f, 0.80f);
        private static readonly Color GoldFocus   = new Color(0.98f, 0.89f, 0.63f, 1.00f);
        private static readonly Color GoldSub     = new Color(0.94f, 0.85f, 0.66f, 0.88f);
        private static readonly Color JadeUp      = new Color(0.42f, 0.93f, 0.71f, 1.00f);
        private static readonly Color RoseWarn    = new Color(0.97f, 0.49f, 0.46f, 1.00f);
        private static readonly Color RoseMuted   = new Color(0.90f, 0.73f, 0.70f, 0.84f);
        private static readonly Color HpAmber     = new Color(0.95f, 0.83f, 0.44f, 1.00f);
        private static readonly Color HpLowRed    = new Color(0.94f, 0.36f, 0.34f, 1.00f);
        private static readonly Color MpCerulean  = new Color(0.40f, 0.77f, 0.98f, 1.00f);

        private sealed class ShelfEntry
        {
            public ItemDef Item;
            public int Price;
            public int OwnedCount;
            public bool Affordable;
        }

        private GameObject _root;
        private Font _font;

        // Header refs
        private Text _shopTitleText;
        private Text _goldValueText;
        private Image _buyStar;
        private Text _buyLabel;
        private Image _buyUnderline;
        private Image _sellStar;
        private Text _sellLabel;
        private Image _sellUnderline;

        // Left shelf refs
        private Text _colHeaderPriceText;
        private Transform _shelfContent;
        private ScrollRect _shelfScroll;
        private Text _emptyShelfText;

        // Right detail / comparison / CTA refs
        private Transform _detailRoot;
        private Text _toastText;

        private ContentDatabase _db;
        private GameState _state;
        private int _mode; // 0 = Buy, 1 = Sell
        private int[] _goods = Array.Empty<int>();
        private Action _onClosed;

        private readonly List<ShelfEntry> _entries = new List<ShelfEntry>();
        private int _selectedIndex;
        private int _openedFrame = -1;
        private int _closedFrame = -1;

        public void Initialize(Transform parentCanvas, Font uiFont)
        {
            _font = uiFont != null ? uiFont : JRPGUiArt.EditorialFont;
            BuildUi(parentCanvas);
        }

        public void Open(ContentDatabase db, GameState state, int shopMode, int[] itemIds, Action onClosed)
        {
            _db = db;
            _state = state;
            _goods = itemIds ?? Array.Empty<int>();
            _mode = shopMode == 1 ? 1 : 0;
            _onClosed = onClosed;
            _selectedIndex = 0;
            _openedFrame = Time.frameCount;

            if (_root != null) _root.SetActive(true);
            OnVisibilityChanged?.Invoke(true);
            SetToast(_mode == 0 ? "挑选商品可预览属性与队伍状态，按回车或点击确认购入。" : "挑选背包物品按原价 50% 寄售，剧情道具受保护不可出售。", true, neutral: true);
            RefreshAll();
        }

        public void Close()
        {
            if (!IsOpen) return;
            _closedFrame = Time.frameCount;
            HD2DAudioManager.Instance?.PlayUiCancel();
            _root.SetActive(false);
            OnVisibilityChanged?.Invoke(false);
            var cb = _onClosed;
            _onClosed = null;
            cb?.Invoke();
        }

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

            // Keep cursor synced to the bought item for clean visual inspection
            int idx = _entries.FindIndex(e => e.Item != null && e.Item.Id == itemId);
            if (idx >= 0) _selectedIndex = idx;

            SetToast(FormatTransactionToast(ok, true, _db.GetItem(itemId), msg), ok);
            RefreshAll();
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
            var soldItem = _db.GetItem(itemId);
            bool ok = SaveSystem.TrySellItem(_state, _db, itemId, out msg);
            if (ok) HD2DAudioManager.Instance?.PlayUiConfirm();
            else HD2DAudioManager.Instance?.PlayUiCancel();

            SetToast(FormatTransactionToast(ok, false, soldItem, msg), ok);
            RefreshAll();
            return ok;
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedFrame) return;

            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool esc = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (esc)
            {
                Close();
                return;
            }

            bool prevMode = (kb != null && (kb.qKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame))
                || (pad != null && pad.leftShoulder.wasPressedThisFrame);
            bool nextMode = (kb != null && (kb.eKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
                || (pad != null && pad.rightShoulder.wasPressedThisFrame);
            if (prevMode) SwitchMode(0);
            else if (nextMode) SwitchMode(1);

            bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                || (pad != null && pad.dpad.up.wasPressedThisFrame);
            bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                || (pad != null && pad.dpad.down.wasPressedThisFrame);
            if (up && _entries.Count > 0)
            {
                _selectedIndex = (_selectedIndex - 1 + _entries.Count) % _entries.Count;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshAll();
                ScrollSelectionIntoView(_shelfScroll, _selectedIndex, _entries.Count);
            }
            else if (down && _entries.Count > 0)
            {
                _selectedIndex = (_selectedIndex + 1) % _entries.Count;
                HD2DAudioManager.Instance?.PlayUiCursor();
                RefreshAll();
                ScrollSelectionIntoView(_shelfScroll, _selectedIndex, _entries.Count);
            }

            bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (confirm && _entries.Count > 0)
            {
                ExecuteSelectedTransaction();
            }
        }

        private void SwitchMode(int targetMode)
        {
            if (targetMode == _mode) return;
            if (targetMode == 0 && (_goods == null || _goods.Length == 0))
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                SetToast("该商铺当前仅提供背包物品寄售回收服务。", false);
                return;
            }
            _mode = targetMode;
            _selectedIndex = 0;
            HD2DAudioManager.Instance?.PlayUiCursor();
            SetToast(_mode == 0 ? "已切换至【购买】货架。" : "已切换至【出售】清单（按原价 50% 回收）。", true, neutral: true);
            RefreshAll();
        }

        private void ExecuteSelectedTransaction()
        {
            if (_state == null || _db == null || _selectedIndex < 0 || _selectedIndex >= _entries.Count) return;
            var entry = _entries[_selectedIndex];
            if (entry?.Item == null) return;

            bool ok;
            string msg;
            if (_mode == 0)
            {
                ok = SaveSystem.TryBuyItem(_state, _db, entry.Item.Id, out msg);
            }
            else
            {
                ok = SaveSystem.TrySellItem(_state, _db, entry.Item.Id, out msg);
            }

            if (ok) HD2DAudioManager.Instance?.PlayUiConfirm();
            else HD2DAudioManager.Instance?.PlayUiCancel();

            SetToast(FormatTransactionToast(ok, _mode == 0, entry.Item, msg), ok);
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (_state == null || _db == null) return;

            // Recalculate party stats cleanly before comparing
            for (int i = 0; i < _state.Party.Count; i++)
                _state.Party[i]?.RecalculateEffectiveStats(_db.Items);

            UpdateHeader();
            RebuildEntries();
            RenderShelfList();
            RenderDetailColumn();
        }

        private void UpdateHeader()
        {
            if (_shopTitleText != null)
                _shopTitleText.text = ResolveShopDisplayTitle();

            if (_goldValueText != null)
                _goldValueText.text = $"{_state.Gold:N0}";

            bool buyActive = _mode == 0;
            bool buyAvailable = _goods != null && _goods.Length > 0;

            if (_buyStar != null) _buyStar.enabled = buyActive;
            if (_buyLabel != null)
            {
                _buyLabel.color = buyActive ? GoldFocus : (buyAvailable ? IvoryIdle : new Color(0.68f, 0.66f, 0.62f, 0.42f));
                _buyLabel.fontStyle = buyActive ? FontStyle.Bold : FontStyle.Normal;
            }
            if (_buyUnderline != null) _buyUnderline.enabled = buyActive;

            if (_sellStar != null) _sellStar.enabled = !buyActive;
            if (_sellLabel != null)
            {
                _sellLabel.color = !buyActive ? GoldFocus : IvoryIdle;
                _sellLabel.fontStyle = !buyActive ? FontStyle.Bold : FontStyle.Normal;
            }
            if (_sellUnderline != null) _sellUnderline.enabled = !buyActive;

            if (_colHeaderPriceText != null)
                _colHeaderPriceText.text = buyActive ? "售价（银币）" : "回收价（银币）";
        }

        private string ResolveShopDisplayTitle()
        {
            if (_mode == 1 && (_goods == null || _goods.Length == 0)) return "冒险商铺";
            if (_goods == null || _goods.Length == 0 || _db == null) return "冒险商铺";

            int weapons = 0, armors = 0, consumables = 0;
            foreach (int id in _goods)
            {
                var it = _db.GetItem(id);
                if (it == null) continue;
                if (it.Type == 10) weapons++;
                else if (it.Type >= 11 && it.Type <= 14) armors++;
                else if (it.IsBattleConsumable) consumables++;
            }
            if (weapons > 0 && armors == 0 && consumables == 0) return "武器商铺";
            if (armors > 0 && weapons == 0 && consumables == 0) return "防具商铺";
            if (consumables > 0 && weapons == 0 && armors == 0) return "道具商铺";
            return "冒险商铺";
        }

        private void RebuildEntries()
        {
            _entries.Clear();
            if (_mode == 0)
            {
                if (_goods != null)
                {
                    foreach (int id in _goods)
                    {
                        var it = _db.GetItem(id);
                        if (it == null) continue;
                        _entries.Add(new ShelfEntry
                        {
                            Item = it,
                            Price = it.Price,
                            OwnedCount = _state.GetItemCount(it.Id),
                            Affordable = _state.Gold >= it.Price,
                        });
                    }
                }
            }
            else
            {
                var sellable = _state.Inventory
                    .Where(kv => kv.Value > 0)
                    .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                    .Where(x => x.item != null && x.item.Price > 0 && x.item.Type != 3 && x.item.Type != 30)
                    .OrderBy(x => x.item.IsEquipment ? 0 : 1)
                    .ThenBy(x => x.item.Type)
                    .ThenBy(x => x.item.Price);

                foreach (var s in sellable)
                {
                    _entries.Add(new ShelfEntry
                    {
                        Item = s.item,
                        Price = SaveSystem.GetSellPrice(s.item),
                        OwnedCount = s.count,
                        Affordable = true,
                    });
                }
            }

            if (_entries.Count == 0) _selectedIndex = 0;
            else _selectedIndex = Mathf.Clamp(_selectedIndex, 0, _entries.Count - 1);
        }

        private void RenderShelfList()
        {
            ClearChildren(_shelfContent);

            if (_emptyShelfText != null)
            {
                _emptyShelfText.gameObject.SetActive(_entries.Count == 0);
                if (_entries.Count == 0)
                {
                    _emptyShelfText.text = _mode == 0
                        ? "当前货架暂无可购商品。"
                        : "背包中暂无可出售的装备或道具（剧情关键物品受保护不可出售）。";
                }
            }

            for (int i = 0; i < _entries.Count; i++)
            {
                int rowIdx = i;
                var entry = _entries[i];
                bool sel = i == _selectedIndex;

                var rowGo = new GameObject($"ShelfRow_{i}");
                rowGo.transform.SetParent(_shelfContent, false);
                rowGo.AddComponent<LayoutElement>().preferredHeight = 66f;

                var bg = rowGo.AddComponent<Image>();
                bg.color = sel
                    ? (_mode == 0
                        ? (entry.Affordable ? new Color(0.16f, 0.13f, 0.06f, 0.60f) : new Color(0.24f, 0.08f, 0.09f, 0.60f))
                        : new Color(0.07f, 0.20f, 0.15f, 0.60f))
                    : new Color(0f, 0f, 0f, 0.004f);

                var btn = rowGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (_selectedIndex != rowIdx)
                    {
                        _selectedIndex = rowIdx;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        RefreshAll();
                    }
                    else
                    {
                        ExecuteSelectedTransaction();
                    }
                });

                AttachHover(rowGo, () =>
                {
                    if (_selectedIndex != rowIdx)
                    {
                        _selectedIndex = rowIdx;
                        RefreshAll();
                    }
                });

                if (sel)
                {
                    var topHair = new GameObject("TopHair").AddComponent<Image>();
                    topHair.transform.SetParent(rowGo.transform, false);
                    topHair.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    topHair.color = new Color(1f, 0.94f, 0.78f, 0.42f);
                    topHair.raycastTarget = false;
                    SetRect(topHair.rectTransform, 0, 1, 1, 1, 24, -4, 0, 1.1f, 0, 0);

                    var botHair = new GameObject("BotHair").AddComponent<Image>();
                    botHair.transform.SetParent(rowGo.transform, false);
                    botHair.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    botHair.color = _mode == 0 && !entry.Affordable
                        ? new Color(0.96f, 0.50f, 0.48f, 0.88f)
                        : new Color(1f, 0.92f, 0.70f, 0.92f);
                    botHair.raycastTarget = false;
                    SetRect(botHair.rectTransform, 0, 0, 1, 0, 24, -4, 0, 1.8f, 1, 0);

                    var star = new GameObject("Star4").AddComponent<Image>();
                    star.transform.SetParent(rowGo.transform, false);
                    star.sprite = JRPGUiArt.BattleCursorStar4;
                    star.raycastTarget = false;
                    SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 18, 18, 0, 0);
                }
                else
                {
                    var sep = new GameObject("RowSep").AddComponent<Image>();
                    sep.transform.SetParent(rowGo.transform, false);
                    sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    sep.color = new Color(1f, 1f, 1f, 0.16f);
                    sep.raycastTarget = false;
                    SetRect(sep.rectTransform, 0, 0, 1, 0, 28, -8, 0, 1f, 0, 0);
                }

                // Col 1: Item Name (x = 30 .. 330)
                Color nameCol = sel ? IvoryBright : (_mode == 0 && !entry.Affordable ? new Color(0.84f, 0.78f, 0.74f, 0.72f) : IvoryIdle);
                var nameTxt = MakeText("Name", rowGo.transform, entry.Item.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, nameCol, sel);
                AddShadow(nameTxt.gameObject);
                SetRect(nameTxt.rectTransform, 0, 0, 0, 1, 30, 0, 300, 0, 0, 0);

                // Col 2: Primary Stat / Effect (x = 336 .. 560)
                string brief = FormatItemBrief(entry.Item);
                Color statCol = entry.Item.IsEquipment ? JadeUp : new Color(0.64f, 0.92f, 0.98f, 0.96f);
                if (!sel) statCol = new Color(statCol.r, statCol.g, statCol.b, 0.84f);
                var statTxt = MakeText("Stat", rowGo.transform, brief, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, statCol, false);
                AddShadow(statTxt.gameObject);
                SetRect(statTxt.rectTransform, 0, 0, 0, 1, 336, 0, 224, 0, 0, 0);

                // Col 3: Owned count (x = 574 .. 670)
                string ownedStr = entry.OwnedCount > 0 ? $"持有 {entry.OwnedCount}" : "持有 0";
                Color ownedCol = entry.OwnedCount > 0 ? GoldSub : new Color(0.82f, 0.79f, 0.74f, 0.72f);
                var ownedTxt = MakeText("Owned", rowGo.transform, ownedStr, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, ownedCol, false);
                AddShadow(ownedTxt.gameObject);
                SetRect(ownedTxt.rectTransform, 0, 0, 0, 1, 574, 0, 96, 0, 0, 0);

                // Col 4: Price (x = 682 .. 826)
                string priceStr = _mode == 0 ? $"{entry.Price:N0} 银币" : $"+{entry.Price:N0} 银币";
                Color priceCol = _mode == 0
                    ? (entry.Affordable ? GoldFocus : RoseWarn)
                    : JadeUp;
                var priceTxt = MakeText("Price", rowGo.transform, priceStr, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, priceCol, true);
                AddShadow(priceTxt.gameObject);
                SetRect(priceTxt.rectTransform, 0, 0, 0, 1, 682, 0, 144, 0, 0, 0);
            }
        }

        private void RenderDetailColumn()
        {
            ClearChildren(_detailRoot);

            if (_entries.Count == 0 || _selectedIndex < 0 || _selectedIndex >= _entries.Count)
            {
                var emptyTitle = MakeText("NoSelTitle", _detailRoot, _mode == 0 ? "商铺货架" : "背包寄售", JRPGUiArt.FontBody, TextAnchor.UpperLeft, GoldFocus, true);
                SetRect(emptyTitle.rectTransform, 0, 1, 1, 1, 0, 0, 0, 36, 0, -10);
                var emptyHint = MakeText("NoSelHint", _detailRoot, "按 [Q/E] 可切换买卖页签，按 [Esc] 离开商铺返回冒险。", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvorySub, false);
                SetRect(emptyHint.rectTransform, 0, 1, 1, 1, 0, 0, 0, 40, 0, -58);
                return;
            }

            var entry = _entries[_selectedIndex];
            var item = entry.Item;

            // 1. Selected Item Header (y = 0 .. -46)
            string catTag = item.IsEquipment
                ? $"{SlotNames[Mathf.Clamp(item.Type - 10, 0, 4)]} · 背包持有 {entry.OwnedCount} 件"
                : $"消耗道具 · 背包持有 {entry.OwnedCount} 件";
            BuildColumnHeader(_detailRoot, FormatSpacedName(item.Name), catTag, titleColor: GoldFocus, titleSize: JRPGUiArt.FontTitle);

            // 2. Stat Readout + Unit Price Row (y = -58 .. -94)
            var statMain = MakeText("StatMain", _detailRoot, FormatItemDetailedBonus(item), JRPGUiArt.FontBody, TextAnchor.MiddleLeft,
                item.IsEquipment ? JadeUp : new Color(0.62f, 0.92f, 0.99f, 1f), false);
            AddShadow(statMain.gameObject);
            SetRect(statMain.rectTransform, 0, 1, 1, 1, 0, -240, 0, 32, 0, -56);

            string priceInfo = _mode == 0 ? $"售价 {entry.Price:N0} 银币" : $"回收价 +{entry.Price:N0} 银币";
            var priceMain = MakeText("PriceMain", _detailRoot, priceInfo, JRPGUiArt.FontLabel, TextAnchor.MiddleRight,
                _mode == 0 ? (entry.Affordable ? GoldFocus : RoseWarn) : JadeUp, true);
            AddShadow(priceMain.gameObject);
            SetRect(priceMain.rectTransform, 1, 1, 1, 1, 0, 0, 236, 32, 0, -56);

            // 3. Flavor Description (y = -96 .. -152)
            var descTxt = MakeText("ItemDesc", _detailRoot, BuildItemDescription(item), JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryIdle, false);
            descTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            descTxt.lineSpacing = 1.45f;
            AddShadow(descTxt.gameObject);
            SetRect(descTxt.rectTransform, 0, 1, 1, 1, 0, 0, 0, 56, 0, -96);

            // 4. Party Comparison / Status Section (y = -168 .. -586)
            var secHeader = new GameObject("CompareHeader");
            secHeader.transform.SetParent(_detailRoot, false);
            SetRect(secHeader.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 34, 0, -166);

            var secLbl = MakeText("Lbl", secHeader.transform,
                item.IsEquipment ? "全队穿戴实时对比" : "当前队伍状态", JRPGUiArt.FontLabel, TextAnchor.LowerLeft, GoldSub, false);
            AddShadow(secLbl.gameObject);
            SetRect(secLbl.rectTransform, 0, 0, 1, 1, 0, -240, 0, 0, 6, 0);

            var secSub = MakeText("Sub", secHeader.transform,
                item.IsEquipment ? "穿戴后属性变化预览" : "参考各成员生命与魔力状态", JRPGUiArt.FontLabel, TextAnchor.LowerRight, IvorySub, false);
            SetRect(secSub.rectTransform, 1, 0, 1, 1, -240, 0, 240, 0, 8, 0);

            var secRule = new GameObject("Rule").AddComponent<Image>();
            secRule.transform.SetParent(secHeader.transform, false);
            secRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            secRule.color = new Color(1f, 0.94f, 0.78f, 0.65f);
            secRule.raycastTarget = false;
            SetRect(secRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.4f, 0, 0);

            float rowTop = -212f;
            float rowHeight = 88f;
            float rowStep = 94f;
            int equipSlot = Mathf.Clamp(item.Type - 10, 0, 4);

            for (int i = 0; i < _state.Party.Count && i < 4; i++)
            {
                var m = _state.Party[i];
                if (m == null) continue;
                float y = rowTop - i * rowStep;

                var cardGo = new GameObject($"ShopHero_{i}");
                cardGo.transform.SetParent(_detailRoot, false);
                SetRect(cardGo.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, rowHeight, 0, y);

                bool canEquip = item.IsEquipment && m.CanEquip(item);
                // Keep hero rows 100% borderless (no rectangle box!) so floating cel busts merge into obsidian space.

                // Floating GPU-feathered cel portrait bust (strict 1:1 square, zero border!)
                BuildHeroPortraitRaw(cardGo.transform, m.ActorId, 4f, 84f, 84f);

                // Name + Level
                var nm = MakeText("Nm", cardGo.transform, m.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft,
                    item.IsEquipment && !canEquip ? IvorySub : IvoryBright, true);
                AddShadow(nm.gameObject);
                SetRect(nm.rectTransform, 0, 1, 0, 1, 98, 0, 110, 28, 0, -14);

                Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
                var lv = MakeText("Lv", cardGo.transform, $"Lv.{m.Level}", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleLeft, GoldFocus, true, fontOverride: cinzel);
                AddShadow(lv.gameObject);
                SetRect(lv.rectTransform, 0, 1, 0, 1, 98, 0, 86, 22, 0, -46);

                if (item.IsEquipment)
                {
                    int curEqId = m.EquippedItems != null && m.EquippedItems.TryGetValue(equipSlot, out int eid) ? eid : 0;
                    var curEq = curEqId > 0 ? _db.GetItem(curEqId) : null;
                    string curEqText = curEq != null
                        ? $"当前{SlotNames[equipSlot]}：{curEq.Name}"
                        : $"当前{SlotNames[equipSlot]}：未装备";

                    var curLbl = MakeText("CurEq", cardGo.transform, curEqText, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvorySub, false);
                    AddShadow(curLbl.gameObject);
                    SetRect(curLbl.rectTransform, 0, 1, 0, 1, 210, 0, 280, 24, 0, -16);

                    if (canEquip)
                    {
                        var preview = ComputeEquipPreview(m, item);
                        var (deltaSummary, deltaCol) = FormatPrimaryDelta(m, preview);

                        var diffTxt = MakeText("Diff", cardGo.transform, deltaSummary, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, deltaCol, false);
                        AddShadow(diffTxt.gameObject);
                        SetRect(diffTxt.rectTransform, 1, 1, 1, 1, -12, 0, 368, 26, 0, -15);

                        var badge = MakeText("EquipOk", cardGo.transform, "✦ 可装备", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, JadeUp, false);
                        AddShadow(badge.gameObject);
                        SetRect(badge.rectTransform, 1, 1, 1, 1, -12, 0, 208, 22, 0, -46);
                    }
                    else
                    {
                        var cant = MakeText("EquipNo", cardGo.transform, "职业不可装备", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, RoseMuted, false);
                        AddShadow(cant.gameObject);
                        SetRect(cant.rectTransform, 1, 0.5f, 1, 0.5f, -12, 0, 210, 28, 0, 0);
                    }
                }
                else
                {
                    // Consumable: display HP & MP thin bars cleanly
                    float hpR = m.MaxHp > 0 ? Mathf.Clamp01((float)m.CurrentHp / m.MaxHp) : 0f;
                    float mpR = m.MaxMp > 0 ? Mathf.Clamp01((float)m.CurrentMp / m.MaxMp) : 0f;
                    BuildThinStatBar(cardGo.transform, 216f, -18f, 300f, "HP", $"{m.CurrentHp} / {m.MaxHp}", hpR, hpR < 0.28f ? HpLowRed : HpAmber, true);
                    BuildThinStatBar(cardGo.transform, 548f, -18f, 300f, "MP", $"{m.CurrentMp} / {m.MaxMp}", mpR, MpCerulean, false);
                }

                if (i < _state.Party.Count - 1)
                {
                    var sep = new GameObject("Sep").AddComponent<Image>();
                    sep.transform.SetParent(_detailRoot, false);
                    sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    sep.color = new Color(1f, 1f, 1f, 0.18f);
                    sep.raycastTarget = false;
                    SetRect(sep.rectTransform, 0, 1, 1, 1, 12, -12, 0, 1.1f, 0, y - rowHeight - 3f);
                }
            }

            // 5. HIGH-CLARITY LUMINOUS DOUBLE-HAIRLINE PRIMARY CTA BAR (bottom = 18, h = 74)
            bool canAct = _mode == 1 || entry.Affordable;
            string ctaMain;
            string balanceSub;
            if (_mode == 0)
            {
                if (entry.Affordable)
                {
                    ctaMain = $"确认购入【{item.Name}】· {entry.Price:N0} 银币";
                    balanceSub = $"购后余额  {_state.Gold - entry.Price:N0} 银币";
                }
                else
                {
                    int deficit = entry.Price - _state.Gold;
                    ctaMain = $"银币不足 · 还差 {deficit:N0} 银币";
                    balanceSub = $"当前银币  {_state.Gold:N0}";
                }
            }
            else
            {
                ctaMain = $"确认出售【{item.Name}】· +{entry.Price:N0} 银币";
                balanceSub = $"售后余额  {_state.Gold + entry.Price:N0} 银币";
            }

            BuildShopPrimaryCta(_detailRoot, ctaMain, balanceSub, canAct, _mode == 1, ExecuteSelectedTransaction);
        }

        private void BuildShopPrimaryCta(Transform parent, string mainText, string balanceText, bool enabled, bool isSell, Action onClick)
        {
            var go = new GameObject("ShopPrimaryCta");
            go.transform.SetParent(parent, false);

            Color wash = !enabled
                ? new Color(0.25f, 0.09f, 0.10f, 0.76f)
                : (isSell ? new Color(0.08f, 0.22f, 0.16f, 0.82f) : new Color(0.22f, 0.17f, 0.08f, 0.82f));
            Color ruleCol = !enabled
                ? new Color(0.96f, 0.50f, 0.48f, 0.86f)
                : (isSell ? new Color(0.55f, 0.96f, 0.78f, 0.94f) : new Color(1.00f, 0.92f, 0.68f, 0.96f));

            var bg = go.AddComponent<Image>();
            bg.color = wash;
            SetRect(bg.rectTransform, 0, 0, 1, 0, 0, 0, 0, 74, 18, 0);

            var topRule = new GameObject("TopRule").AddComponent<Image>();
            topRule.transform.SetParent(go.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineCenter;
            topRule.color = ruleCol;
            topRule.raycastTarget = false;
            SetRect(topRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 2.0f, 0, 0);

            var botRule = new GameObject("BotRule").AddComponent<Image>();
            botRule.transform.SetParent(go.transform, false);
            botRule.sprite = JRPGUiArt.BattleHairlineCenter;
            botRule.color = ruleCol;
            botRule.raycastTarget = false;
            SetRect(botRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.0f, 0, 0);

            var leftPin = new GameObject("PinL").AddComponent<Image>();
            leftPin.transform.SetParent(go.transform, false);
            leftPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            leftPin.color = ruleCol;
            leftPin.raycastTarget = false;
            SetRect(leftPin.rectTransform, 0, 0.5f, 0, 0.5f, -3, 0, 6, 6, 0, 0);

            var rightPin = new GameObject("PinR").AddComponent<Image>();
            rightPin.transform.SetParent(go.transform, false);
            rightPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            rightPin.color = ruleCol;
            rightPin.raycastTarget = false;
            SetRect(rightPin.rectTransform, 1, 0.5f, 1, 0.5f, 3, 0, 6, 6, 0, 0);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.interactable = enabled;
            btn.onClick.AddListener(() => onClick?.Invoke());

            if (enabled)
            {
                var star = new GameObject("Star4").AddComponent<Image>();
                star.transform.SetParent(go.transform, false);
                star.sprite = JRPGUiArt.BattleCursorStar4;
                star.raycastTarget = false;
                SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 20, 0, 20, 20, 0, 0);
            }

            var lbl = MakeText("CtaMain", go.transform, mainText, JRPGUiArt.FontBody, TextAnchor.MiddleLeft,
                enabled ? IvoryBright : new Color(1f, 0.80f, 0.78f, 1f), enabled, bestFit: true, minBestFit: 16);
            AddShadow(lbl.gameObject);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, enabled ? 50 : 22, -290, 0, 0, 0, 0);

            var bal = MakeText("CtaBalance", go.transform, balanceText, JRPGUiArt.FontLabel, TextAnchor.MiddleRight,
                enabled ? GoldFocus : IvorySub, false);
            AddShadow(bal.gameObject);
            SetRect(bal.rectTransform, 1, 0, 1, 1, -282, 0, 192, 0, 0, 0);

            var keyBg = new GameObject("KeyEnter").AddComponent<Image>();
            keyBg.transform.SetParent(go.transform, false);
            keyBg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            keyBg.type = Image.Type.Sliced;
            keyBg.color = enabled ? Color.white : new Color(0.8f, 0.6f, 0.6f, 0.55f);
            keyBg.raycastTarget = false;
            SetRect(keyBg.rectTransform, 1, 0.5f, 1, 0.5f, -18, 0, 62, 28, 0, 0);

            var keyTxt = MakeText("KeyTxt", keyBg.transform, "回车", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter,
                enabled ? GoldFocus : RoseMuted, false);
            StretchFull(keyTxt.rectTransform, 2, 2, 0, 0);
        }

        // =====================================================================
        // ROOT UI SKELETON
        // =====================================================================
        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowShopOverlay");
            _root.transform.SetParent(parentCanvas, false);
            StretchFull(_root.AddComponent<RectTransform>(), 0, 0, 0, 0);

            // Full-screen obsidian cinema ink veil (calibrated for Linear URP: deep gallery ink even over bright daylight towns)
            var bg = _root.AddComponent<Image>();
            bg.color = new Color(0.012f, 0.018f, 0.032f, 0.986f);

            var safeGo = new GameObject("ShopSafeRoot");
            safeGo.transform.SetParent(_root.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // 1. Top Header Bar (x = 76 .. 1844, y = top -40, h = 56)
            var topBar = new GameObject("ShopTopHeader");
            topBar.transform.SetParent(safeGo.transform, false);
            SetRect(topBar.AddComponent<RectTransform>(), 0, 1, 1, 1, 76, -76, 0, 56, 0, -40);

            _shopTitleText = MakeText("ShopTitle", topBar.transform, "冒险商铺", JRPGUiArt.FontTitle, TextAnchor.MiddleLeft, IvoryBright, true);
            AddShadow(_shopTitleText.gameObject);
            SetRect(_shopTitleText.rectTransform, 0, 0, 0, 1, 0, 0, 148, 0, 0, 0);

            // Mode toggle cluster: [Q]  ✦ 购 买   出 售  [E]
            var sepHead = new GameObject("HeadSep").AddComponent<Image>();
            sepHead.transform.SetParent(topBar.transform, false);
            sepHead.sprite = JRPGUiArt.BattleHairlineDiamond;
            sepHead.color = GoldSub;
            sepHead.raycastTarget = false;
            SetRect(sepHead.rectTransform, 0, 0.5f, 0, 0.5f, 162, 0, 6, 6, 0, 0);

            BuildMicroKeycap(topBar.transform, "Q", 190f, 0f, 28f);

            BuildModeTab(topBar.transform, "TabBuy", 234f, 128f, "购 买", () => SwitchMode(0),
                out _buyStar, out _buyLabel, out _buyUnderline);
            BuildModeTab(topBar.transform, "TabSell", 380f, 128f, "出 售", () => SwitchMode(1),
                out _sellStar, out _sellLabel, out _sellUnderline);

            BuildMicroKeycap(topBar.transform, "E", 522f, 0f, 28f);

            // Top-Right: Gold display + Explicit high-clarity Exit button ("离开商铺 [Esc]")
            var rightCluster = new GameObject("TopRightCluster");
            rightCluster.transform.SetParent(topBar.transform, false);
            SetRect(rightCluster.AddComponent<RectTransform>(), 1, 0, 1, 1, -540, 0, 540, 0, 0, 0);

            var goldLbl = MakeText("GoldLbl", rightCluster.transform, "持有银币", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldSub, false);
            AddShadow(goldLbl.gameObject);
            SetRect(goldLbl.rectTransform, 1, 0, 1, 1, -536, 0, 96, 0, 0, 0);

            _goldValueText = MakeText("GoldVal", rightCluster.transform, "0", JRPGUiArt.FontTitle, TextAnchor.MiddleRight, GoldFocus, true);
            AddShadow(_goldValueText.gameObject);
            SetRect(_goldValueText.rectTransform, 1, 0, 1, 1, -432, 0, 210, 0, 0, 0);

            var exitSep = new GameObject("ExitSep").AddComponent<Image>();
            exitSep.transform.SetParent(rightCluster.transform, false);
            exitSep.sprite = JRPGUiArt.BattleHairlineDiamond;
            exitSep.color = GoldSub;
            exitSep.raycastTarget = false;
            SetRect(exitSep.rectTransform, 1, 0.5f, 1, 0.5f, -196, 0, 6, 6, 0, 0);

            var exitGo = new GameObject("BtnExitShop");
            exitGo.transform.SetParent(rightCluster.transform, false);
            var exitBg = exitGo.AddComponent<Image>();
            exitBg.color = new Color(0.16f, 0.13f, 0.06f, 0.66f);
            SetRect(exitBg.rectTransform, 1, 0.5f, 1, 0.5f, 0, 0, 172, 42, 0, 0);

            var exitTop = new GameObject("Top").AddComponent<Image>();
            exitTop.transform.SetParent(exitGo.transform, false);
            exitTop.sprite = JRPGUiArt.BattleHairlineCenter;
            exitTop.color = new Color(1f, 0.92f, 0.68f, 0.78f);
            exitTop.raycastTarget = false;
            SetRect(exitTop.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.4f, 0, 0);

            var exitBot = new GameObject("Bot").AddComponent<Image>();
            exitBot.transform.SetParent(exitGo.transform, false);
            exitBot.sprite = JRPGUiArt.BattleHairlineCenter;
            exitBot.color = exitTop.color;
            exitBot.raycastTarget = false;
            SetRect(exitBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.4f, 0, 0);

            var exitBtn = exitGo.AddComponent<Button>();
            exitBtn.transition = Selectable.Transition.None;
            exitBtn.onClick.AddListener(Close);

            var exitTxt = MakeText("ExitLbl", exitGo.transform, "离开商铺 [Esc]", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, false);
            AddShadow(exitTxt.gameObject);
            StretchFull(exitTxt.rectTransform, 6, 6, 0, 0);

            // Header full-width gold hairline
            var headerRule = new GameObject("HeaderRule").AddComponent<Image>();
            headerRule.transform.SetParent(safeGo.transform, false);
            headerRule.sprite = JRPGUiArt.BattleHairlineCenter;
            headerRule.color = new Color(1f, 1f, 1f, 0.64f);
            headerRule.raycastTarget = false;
            SetRect(headerRule.rectTransform, 0, 1, 1, 1, 76, -76, 0, 1.6f, 0, -100);

            // 2. Main Dual-Column Body (x = 76 .. 1844, y = 84 .. 954)
            var body = new GameObject("ShopBody");
            body.transform.SetParent(safeGo.transform, false);
            SetRect(body.AddComponent<RectTransform>(), 0, 0, 1, 1, 76, -76, 0, 0, 80, -124);

            // Left Column: Tabular Shelf (width = 832)
            var leftCol = new GameObject("LeftShelfCol");
            leftCol.transform.SetParent(body.transform, false);
            SetRect(leftCol.AddComponent<RectTransform>(), 0, 0, 0, 1, 0, 0, 832, 0, 0, 0);

            var shelfHead = new GameObject("ShelfTableHeader");
            shelfHead.transform.SetParent(leftCol.transform, false);
            SetRect(shelfHead.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 42, 0, 0);

            var hName = MakeText("HName", shelfHead.transform, "商品清单", JRPGUiArt.FontLabel, TextAnchor.LowerLeft, GoldSub, false);
            SetRect(hName.rectTransform, 0, 0, 0, 1, 30, 0, 260, 0, 10, 0);
            var hStat = MakeText("HStat", shelfHead.transform, "属性与效果", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldSub, false);
            SetRect(hStat.rectTransform, 0, 0, 0, 1, 336, 0, 224, 0, 10, 0);
            var hOwn = MakeText("HOwn", shelfHead.transform, "已持有", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldSub, false);
            SetRect(hOwn.rectTransform, 0, 0, 0, 1, 574, 0, 96, 0, 10, 0);
            _colHeaderPriceText = MakeText("HPrice", shelfHead.transform, "售价（银币）", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldSub, false);
            SetRect(_colHeaderPriceText.rectTransform, 0, 0, 0, 1, 682, 0, 144, 0, 10, 0);

            var hRule = new GameObject("Rule").AddComponent<Image>();
            hRule.transform.SetParent(shelfHead.transform, false);
            hRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            hRule.raycastTarget = false;
            SetRect(hRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.8f, 2, 0);

            var hPin = new GameObject("Pin").AddComponent<Image>();
            hPin.transform.SetParent(shelfHead.transform, false);
            hPin.sprite = JRPGUiArt.BattleHairlineDiamond;
            hPin.raycastTarget = false;
            SetRect(hPin.rectTransform, 0, 0, 0, 0, -3, 0, 6, 6, 0, 0);

            // Borderless ScrollView for shelf rows
            var svGo = new GameObject("ShelfScroll");
            svGo.transform.SetParent(leftCol.transform, false);
            var svRt = svGo.AddComponent<RectTransform>();
            StretchFull(svRt, 0, 0, 54, 10);
            svGo.AddComponent<RectMask2D>();
            var svHit = svGo.AddComponent<Image>();
            svHit.color = new Color(0f, 0f, 0f, 0.004f);

            var cGo = new GameObject("Content");
            cGo.transform.SetParent(svGo.transform, false);
            var cRt = cGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0, 1);
            cRt.anchorMax = new Vector2(1, 1);
            cRt.pivot = new Vector2(0.5f, 1);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            var vlg = cGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            cGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _shelfScroll = svGo.AddComponent<ScrollRect>();
            _shelfScroll.viewport = svRt;
            _shelfScroll.content = cRt;
            _shelfScroll.horizontal = false;
            _shelfScroll.vertical = true;
            _shelfScroll.scrollSensitivity = 36f;
            _shelfContent = cGo.transform;

            _emptyShelfText = MakeText("EmptyShelf", leftCol.transform, "", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvorySub, false);
            _emptyShelfText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _emptyShelfText.lineSpacing = 1.5f;
            SetRect(_emptyShelfText.rectTransform, 0, 1, 1, 1, 24, -24, 0, 90, 0, -84);
            _emptyShelfText.gameObject.SetActive(false);

            // Center Vertical Hairline
            var vRule = new GameObject("CenterVertRule").AddComponent<Image>();
            vRule.transform.SetParent(body.transform, false);
            vRule.sprite = JRPGUiArt.BattleHairlineVertical;
            vRule.color = new Color(1f, 1f, 1f, 0.56f);
            vRule.raycastTarget = false;
            SetRect(vRule.rectTransform, 0, 0, 0, 1, 862, 0, 1.5f, 0, 18, -8);

            // Right Column: Detail + 4-Hero Comparison + High-Clarity Primary CTA (x = 892, w = 876)
            var rightCol = new GameObject("RightDetailCol");
            rightCol.transform.SetParent(body.transform, false);
            SetRect(rightCol.AddComponent<RectTransform>(), 0, 0, 1, 1, 892, 0, 0, 0, 0, 0);

            var detailGo = new GameObject("DetailDynamicRoot");
            detailGo.transform.SetParent(rightCol.transform, false);
            StretchFull(detailGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _detailRoot = detailGo.transform;

            // Live Transaction Toast directly above CTA bar (bottom = 104, h = 34)
            _toastText = MakeText("ShopToast", rightCol.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, JadeUp, false);
            AddShadow(_toastText.gameObject);
            SetRect(_toastText.rectTransform, 0, 0, 1, 0, 4, -4, 0, 34, 102, 0);

            // 3. Quiet Refined Bottom Control Legend
            var legend = MakeText("ShopLegend", safeGo.transform,
                "[W/S] 挑选商品    [Q/E] 切换买卖    [回车] 确认交易    [Esc] 离开商铺",
                JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.95f, 0.93f, 0.88f, 0.92f), false);
            AddShadow(legend.gameObject);
            SetRect(legend.rectTransform, 0, 0, 0, 0, 76, 0, 900, 28, 26, 0);

            var clickHint = MakeText("ShopClickHint", safeGo.transform,
                "提示：单击选中对比，再次点击或按 [回车] 完成交易",
                JRPGUiArt.FontLabel, TextAnchor.MiddleRight, new Color(0.95f, 0.90f, 0.74f, 0.90f), false);
            AddShadow(clickHint.gameObject);
            SetRect(clickHint.rectTransform, 1, 0, 1, 0, -76, 0, 580, 28, 26, 0);

            _root.SetActive(false);
        }

        private void BuildModeTab(Transform parent, string name, float leftX, float width, string label, Action onClick,
            out Image star, out Text text, out Image underline)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var hit = go.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(hit.rectTransform, 0, 0, 0, 1, leftX, 0, width, 0, 0, 0);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            star = new GameObject("Star4").AddComponent<Image>();
            star.transform.SetParent(go.transform, false);
            star.sprite = JRPGUiArt.BattleCursorStar4;
            star.raycastTarget = false;
            SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 18, 18, 0, 0);

            text = MakeText("Lbl", go.transform, label, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryIdle, false);
            AddShadow(text.gameObject);
            SetRect(text.rectTransform, 0, 0, 1, 1, 28, 0, 0, 0, 2, 0);

            underline = new GameObject("Underline").AddComponent<Image>();
            underline.transform.SetParent(go.transform, false);
            underline.sprite = JRPGUiArt.BattleHairlineFadeRight;
            underline.raycastTarget = false;
            SetRect(underline.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.4f, 0, 0);
        }

        private void BuildHeroPortraitRaw(Transform parent, int actorId, float left, float width, float height)
        {
            var actorDef = _db?.GetActor(actorId);
            int spId = actorDef != null && actorDef.SpriteId > 0 ? actorDef.SpriteId : Mathf.Clamp(actorId, 1, 5);
            var hdPort = HD2DSpriteSource.LoadPortrait(spId);

            var rawGo = new GameObject("Bust");
            rawGo.transform.SetParent(parent, false);
            var raw = rawGo.AddComponent<RawImage>();
            raw.raycastTarget = false;
            if (hdPort != null)
            {
                raw.texture = hdPort;
                raw.uvRect = JRPGUiArt.ComputeAspectPreservingUvRect(hdPort, JRPGUiArt.DefaultBustPortraitUv, width, height);
                if (JRPGUiArt.FeatheredBustMaterial != null) raw.material = JRPGUiArt.FeatheredBustMaterial;
            }
            else
            {
                var walk = HD2DSpriteSource.LoadWalkSheet(spId);
                if (walk.Texture != null)
                {
                    raw.texture = walk.Texture;
                    int cols = Mathf.Max(1, walk.Cols);
                    int rows = Mathf.Max(1, walk.Rows);
                    int rTop = rows >= 3 ? 2 : 0;
                    raw.uvRect = new Rect(walk.IdleCol / (float)cols, 1f - (rTop + 1f) / rows, 1f / cols, 1f / rows);
                }
            }
            SetRect(raw.rectTransform, 0, 0, 0, 0, left, 0, width, height, 2, 0);
        }

        private void BuildThinStatBar(Transform parent, float left, float topY, float width, string label, string valText, float ratio, Color fillCol, bool showCap)
        {
            var row = new GameObject($"Bar_{label}");
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), 0, 1, 0, 1, left, 0, width, 44, 0, topY);

            Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            Color keyCol = label == "HP" ? new Color(0.98f, 0.89f, 0.64f, 1f) : new Color(0.72f, 0.91f, 1.00f, 1f);
            var k = MakeText("StatK", row.transform, label, JRPGUiArt.FontNumeralSmall, TextAnchor.LowerLeft, keyCol, true, fontOverride: cinzel);
            AddShadow(k.gameObject);
            SetRect(k.rectTransform, 0, 1, 0, 1, 0, 0, 42, 20, 0, 0);

            var v = MakeText("StatV", row.transform, valText, JRPGUiArt.FontNumeral, TextAnchor.LowerRight, IvoryBright, true, bestFit: true, minBestFit: 14, fontOverride: cinzel);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 0, 1, 1, 1, 42, 0, 0, 20, 0, 0);

            var track = new GameObject("Track").AddComponent<Image>();
            track.transform.SetParent(row.transform, false);
            track.color = new Color(1f, 1f, 1f, 0.20f);
            track.raycastTarget = false;
            SetRect(track.rectTransform, 0, 1, 1, 1, 0, 0, 0, 3.6f, 0, -26);

            var fill = new GameObject("Fill").AddComponent<Image>();
            fill.transform.SetParent(track.transform, false);
            fill.color = fillCol;
            fill.raycastTarget = false;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            if (showCap && ratio > 0.02f)
            {
                var cap = new GameObject("Cap").AddComponent<Image>();
                cap.transform.SetParent(track.transform, false);
                cap.sprite = JRPGUiArt.BattleHairlineDiamond;
                cap.color = IvoryBright;
                cap.raycastTarget = false;
                cap.rectTransform.anchorMin = new Vector2(Mathf.Clamp01(ratio), 0.5f);
                cap.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 0.5f);
                cap.rectTransform.sizeDelta = new Vector2(6f, 6f);
            }
        }

        private void BuildColumnHeader(Transform parent, string title, string sub, Color titleColor, int titleSize)
        {
            var go = new GameObject("ColHeader");
            go.transform.SetParent(parent, false);
            SetRect(go.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 44, 0, 0);

            var t = MakeText("Title", go.transform, title, titleSize, TextAnchor.LowerLeft, titleColor, true);
            AddShadow(t.gameObject);
            SetRect(t.rectTransform, 0, 0, 1, 1, 0, -260, 0, 0, 10, 0);

            var s = MakeText("Sub", go.transform, sub ?? "", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldSub, false);
            AddShadow(s.gameObject);
            SetRect(s.rectTransform, 1, 0, 1, 1, -240, 0, 240, 0, 12, 0);

            var rule = new GameObject("Rule").AddComponent<Image>();
            rule.transform.SetParent(go.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.8f, 2, 0);

            var pin = new GameObject("Pin").AddComponent<Image>();
            pin.transform.SetParent(go.transform, false);
            pin.sprite = JRPGUiArt.BattleHairlineDiamond;
            pin.raycastTarget = false;
            SetRect(pin.rectTransform, 0, 0, 0, 0, -3, 0, 6, 6, 0, 0);
        }

        private void BuildMicroKeycap(Transform parent, string label, float leftX, float yOff, float width)
        {
            var bg = new GameObject($"Key_{label}").AddComponent<Image>();
            bg.transform.SetParent(parent, false);
            bg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            SetRect(bg.rectTransform, 0, 0.5f, 0, 0.5f, leftX, 0, Mathf.Max(width, 28f), 25, yOff, 0);
            Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            var txt = MakeText("K", bg.transform, label, JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: cinzel);
            StretchFull(txt.rectTransform, 2, 2, 0, 0);
        }

        // =====================================================================
        // EXACT STAT COMPARISON & COPY HELPERS
        // =====================================================================
        private struct StatPreview
        {
            public int MaxHp, MaxMp, Atk, Def, Spd;
        }

        private StatPreview ComputeEquipPreview(PartyMemberState member, ItemDef candidate)
        {
            var result = new StatPreview
            {
                MaxHp = member != null ? member.MaxHp : 0,
                MaxMp = member != null ? member.MaxMp : 0,
                Atk = member != null ? member.Atk : 0,
                Def = member != null ? member.Def : 0,
                Spd = member != null ? member.Spd : 0,
            };
            if (member == null || candidate == null || _db?.Items == null) return result;

            member.EnsureBaseStatsInitialized();
            int candSlot = Mathf.Clamp(candidate.Type - 10, 0, 4);
            int fHp = 0, fMp = 0, fAtk = 0, fDef = 0, fSpd = 0;
            int pHp = 100, pMp = 100, pAtk = 100, pDef = 100, pSpd = 100;

            void Accumulate(ItemDef eq)
            {
                if (eq?.EquipBonuses == null) return;
                foreach (var b in eq.EquipBonuses)
                {
                    switch (b.StatIdx)
                    {
                        case 2: if (b.IsPercent) pHp += b.Delta; else fHp += b.Delta; break;
                        case 4: if (b.IsPercent) pMp += b.Delta; else fMp += b.Delta; break;
                        case 6: if (b.IsPercent) pAtk += b.Delta; else fAtk += b.Delta; break;
                        case 7: if (b.IsPercent) pDef += b.Delta; else fDef += b.Delta; break;
                        case 8: if (b.IsPercent) pSpd += b.Delta; else fSpd += b.Delta; break;
                    }
                }
            }

            if (member.EquippedItems != null)
            {
                foreach (var kv in member.EquippedItems)
                {
                    if (kv.Key == candSlot) continue;
                    if (_db.Items.TryGetValue(kv.Value, out var eq)) Accumulate(eq);
                }
            }
            Accumulate(candidate);

            result.MaxHp = Math.Max(1, ((member.BaseMaxHp + fHp) * Math.Max(10, pHp)) / 100);
            result.MaxMp = Math.Max(0, ((member.BaseMaxMp + fMp) * Math.Max(10, pMp)) / 100);
            result.Atk = Math.Max(1, ((member.BaseAtk + fAtk) * Math.Max(10, pAtk)) / 100);
            result.Def = Math.Max(0, ((member.BaseDef + fDef) * Math.Max(10, pDef)) / 100);
            result.Spd = Math.Max(1, ((member.BaseSpd + fSpd) * Math.Max(10, pSpd)) / 100);
            return result;
        }

        private static (string text, Color color) FormatPrimaryDelta(PartyMemberState m, StatPreview p)
        {
            var parts = new List<string>();
            int net = 0;

            void Add(string name, int cur, int next)
            {
                if (cur == next) return;
                int d = next - cur;
                net += d;
                string sign = d > 0 ? "+" : "";
                parts.Add($"{name} {cur} → {next}（{sign}{d}）");
            }

            Add("攻击", m.Atk, p.Atk);
            Add("防御", m.Def, p.Def);
            Add("速度", m.Spd, p.Spd);
            Add("生命", m.MaxHp, p.MaxHp);
            Add("魔力", m.MaxMp, p.MaxMp);

            if (parts.Count == 0) return ("属性无变化", GoldSub);
            Color c = net > 0 ? JadeUp : (net < 0 ? RoseWarn : GoldSub);
            return (string.Join("  ", parts.Take(2)), c);
        }

        private static string FormatItemBrief(ItemDef item)
        {
            if (item == null) return "";
            if (item.IsEquipment && item.EquipBonuses != null && item.EquipBonuses.Count > 0)
            {
                var b = item.EquipBonuses[0];
                string stat = b.StatIdx switch { 2 => "生命", 4 => "魔力", 6 => "攻击", 7 => "防御", 8 => "速度", _ => "属性" };
                return b.IsPercent ? $"{stat} +{b.Delta}%" : $"{stat} +{b.Delta}";
            }
            if (item.IsBattleConsumable)
            {
                if (item.EffectKind == "Revive" || item.ResolveTargetScope() == "DeadAlly")
                {
                    int hp = item.HpRestore > 0 ? item.HpRestore : Math.Abs(item.Power);
                    return hp > 0 ? $"复苏队友 {hp} HP" : "复苏倒地队友";
                }
                if (item.HpRestore > 0 && item.MpRestore > 0) return $"恢复 {item.HpRestore} HP / {item.MpRestore} MP";
                if (item.MpRestore > 0) return $"恢复 {item.MpRestore} MP";
                if (item.HpRestore > 0) return $"恢复 {item.HpRestore} HP";
                if (item.EffectKind == "RestoreMp" || item.EffectKind == "HealMp") return $"恢复 {Math.Max(1, Math.Abs(item.Power))} MP";
                return item.Power != 0 ? $"恢复 {Math.Abs(item.Power)} HP" : "恢复生命";
            }
            return "冒险补给";
        }

        private static string FormatItemDetailedBonus(ItemDef item)
        {
            if (item == null) return "";
            if (item.IsEquipment && item.EquipBonuses != null && item.EquipBonuses.Count > 0)
            {
                var parts = new List<string>();
                foreach (var b in item.EquipBonuses)
                {
                    string stat = b.StatIdx switch { 2 => "生命", 4 => "魔力", 6 => "攻击", 7 => "防御", 8 => "速度", _ => "属性" };
                    parts.Add(b.IsPercent ? $"{stat} +{b.Delta}%" : $"{stat} +{b.Delta}");
                }
                return string.Join("  ·  ", parts);
            }
            return FormatItemBrief(item);
        }

        private static string BuildItemDescription(ItemDef item)
        {
            if (item == null) return "";
            if (item.IsEquipment)
            {
                int slot = Mathf.Clamp(item.Type - 10, 0, 4);
                return slot switch
                {
                    0 => "精工锻造的冒险者兵刃，购入后可在主菜单「队伍与装备」中为契合职业的角色穿戴。",
                    1 => "贴合战阵行动的防护头盔，可有效抵御来自敌方要害打击的创伤。",
                    2 => "兼顾防护与机动性的护体铠甲，稳步提升冒险途中的前排承伤能力。",
                    3 => "沉稳厚重的随身盾牌，协助勇者在强敌猛攻之下守住防线。",
                    _ => "蕴含微弱灵力的随身饰品，佩戴后可持久增益冒险者的核心属性。",
                };
            }
            if (item.EffectKind == "Revive") return "可令战斗中倒地的同伴重返战阵，建议长途探险前常备。";
            if (item.EffectKind == "RestoreMp" || item.EffectKind == "HealMp") return "补充角色施展法术与强力战技所需的魔力值，战内与战外皆可使用。";
            return "立即恢复角色受损的生命值，在迷宫探索与强敌交锋中提供可靠续航。";
        }

        private static string FormatTransactionToast(bool ok, bool isBuy, ItemDef item, string fallbackMsg)
        {
            if (!ok) return fallbackMsg ?? "操作未能完成";
            if (item == null) return fallbackMsg ?? "交易已完成";
            if (isBuy) return $"✦ 已购入【{item.Name}】（-{item.Price:N0} 银币），可按 [Esc] 后打开主菜单穿戴。";
            return $"✦ 已出售【{item.Name}】（+{SaveSystem.GetSellPrice(item):N0} 银币）。";
        }

        private static string FormatSpacedName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length != 2) return name ?? "";
            return $"{name[0]} {name[1]}";
        }

        private void SetToast(string msg, bool ok, bool neutral = false)
        {
            if (_toastText == null) return;
            _toastText.text = msg ?? "";
            _toastText.color = neutral ? GoldSub : (ok ? JadeUp : RoseWarn);
        }

        private Text MakeText(string name, Transform parent, string text, int size, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 12, Font fontOverride = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var t = go.AddComponent<Text>();
            t.font = fontOverride != null ? fontOverride : (_font != null ? _font : JRPGUiArt.EditorialFont);
            t.text = text;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.color = color;
            t.alignment = align;
            if (bestFit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = minBestFit;
                t.resizeTextMaxSize = size;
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

        private static void AddShadow(GameObject go)
        {
            var s = go.AddComponent<Shadow>();
            s.effectColor = new Color(0.01f, 0.015f, 0.03f, 0.94f);
            s.effectDistance = new Vector2(1.4f, -1.6f);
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

        private static void ScrollSelectionIntoView(ScrollRect sr, int idx, int count)
        {
            if (sr == null || count <= 1) return;
            Canvas.ForceUpdateCanvases();
            float norm = 1f - Mathf.Clamp01((float)idx / (count - 1));
            sr.verticalNormalizedPosition = norm;
        }

        private static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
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
            else if (Mathf.Approximately(axMin, axMax))
            {
                rt.pivot = new Vector2(axMin, 0.5f);
                rt.offsetMin = new Vector2(leftOrPosX, bottom);
                rt.offsetMax = new Vector2(leftOrPosX + width, topOrPosY);
            }
            else if (Mathf.Approximately(ayMin, ayMax))
            {
                rt.pivot = new Vector2(0.5f, ayMin);
                float y = ayMin > 0.5f ? topOrPosY : bottom;
                rt.offsetMin = new Vector2(leftOrPosX, ayMin > 0.5f ? y - height : y);
                rt.offsetMax = new Vector2(right, ayMin > 0.5f ? y : y + height);
            }
            else
            {
                rt.offsetMin = new Vector2(leftOrPosX, bottom);
                rt.offsetMax = new Vector2(right, topOrPosY);
            }
        }
    }
}
