using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using RainbowEngine.Unity.HD2D;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// Interactive 4-Tab JRPG Pause Menu:
    /// Tab 0: 队伍与装备 (Equip / Unequip 5 slots with live stat recalc)
    /// Tab 1: 背包与道具 (Use field consumables on selected party member + Key Items)
    /// Tab 2: 宝石与指引 (Seven Rainbow Gems tracker + live QuestGuideResolver hint)
    /// Tab 3: 存档与系统 (3 Manual Slots + Auto-Save Save/Load + HD/Retro & Audio Mute toggles)
    /// </summary>
    public sealed class RainbowPauseMenuOverlay : MonoBehaviour
    {
        public bool IsOpen => _root != null && _root.activeSelf;

        public event Action<int> OnSaveSlotRequested;
        public event Action<int> OnLoadSlotRequested;
        public event Action OnReturnToTitleRequested;
        public event Action OnStateChanged;

        private static readonly string[] SlotNames = { "武器", "铠甲", "盾牌", "头盔", "饰品" };
        private static readonly (int id, string name)[] SevenGems =
        {
            (5, "黄宝石"), (8, "绿宝石"), (11, "紫宝石"), (13, "红宝石"),
            (15, "橙宝石"), (16, "靛宝石"), (17, "蓝宝石"),
        };

        private GameObject _root;
        private Transform _tabBar;
        private Transform _bodyLeft;
        private Transform _bodyRight;
        private Text _toastText;
        private Font _font;

        private ContentDatabase _db;
        private GameState _state;
        private SceneDef _scene;
        private string _saveDir;

        private int _activeTab;
        private int _selectedHeroIdx;
        private readonly List<Button> _tabButtons = new List<Button>();

        public void Initialize(Transform parentCanvas, Font uiFont, string saveRootDir)
        {
            _font = uiFont != null ? uiFont : JRPGUiArt.GameFont;
            _saveDir = saveRootDir;
            BuildUi(parentCanvas);
        }

        public void BindContext(ContentDatabase db, GameState state, SceneDef scene)
        {
            _db = db;
            _state = state;
            _scene = scene;
        }

        public void Open(int initialTab = -1)
        {
            if (_root == null) return;
            if (initialTab >= 0) _activeTab = Mathf.Clamp(initialTab, 0, 3);
            _root.SetActive(true);
            SetToast("");
            Refresh();
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Refresh()
        {
            if (!IsOpen || _state == null || _db == null) return;
            if (_selectedHeroIdx >= _state.Party.Count) _selectedHeroIdx = Math.Max(0, _state.Party.Count - 1);

            for (int i = 0; i < _tabButtons.Count; i++)
            {
                var img = _tabButtons[i].GetComponent<Image>();
                if (img != null)
                    img.color = i == _activeTab ? new Color(0.20f, 0.46f, 0.82f, 0.98f) : new Color(0.08f, 0.14f, 0.36f, 0.90f);
            }

            ClearChildren(_bodyLeft);
            ClearChildren(_bodyRight);

            switch (_activeTab)
            {
                case 0: RenderEquipTab(); break;
                case 1: RenderInventoryTab(); break;
                case 2: RenderGemsAndGuideTab(); break;
                case 3: RenderSaveAndSystemTab(); break;
            }
        }

        private void RenderEquipTab()
        {
            AddSectionHeader(_bodyLeft, "选择角色与当前装备（点击已穿装备可卸下）");
            for (int i = 0; i < _state.Party.Count; i++)
            {
                int idx = i;
                var m = _state.Party[i];
                m.RecalculateEffectiveStats(_db.Items);
                string lbl = $"{(idx == _selectedHeroIdx ? "▶ " : "")}{m.Name} Lv.{m.Level}  HP {m.CurrentHp}/{m.MaxHp}  MP {m.CurrentMp}/{m.MaxMp}  攻{m.Atk} 防{m.Def} 速{m.Spd}";
                AddRowButton(_bodyLeft, lbl, () =>
                {
                    _selectedHeroIdx = idx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    Refresh();
                }, idx == _selectedHeroIdx ? new Color(0.18f, 0.42f, 0.76f, 0.95f) : new Color(0.08f, 0.14f, 0.34f, 0.90f), 48);
            }

            if (_state.Party.Count > 0)
            {
                var cur = _state.Party[_selectedHeroIdx];
                AddSectionHeader(_bodyLeft, $"【{cur.Name}】已装备槽位");
                for (int slot = 0; slot < 5; slot++)
                {
                    int capturedSlot = slot;
                    int eqId = cur.EquippedItems != null && cur.EquippedItems.TryGetValue(slot, out int id) ? id : 0;
                    var eq = eqId > 0 ? _db.GetItem(eqId) : null;
                    string sText = eq != null ? $"{SlotNames[slot]}：【{eq.Name}】  (点击卸下)" : $"{SlotNames[slot]}：— 空 —";
                    AddRowButton(_bodyLeft, sText, () =>
                    {
                        if (eq == null) return;
                        bool ok = SaveSystem.TryUnequipToInventory(_state, _db, _selectedHeroIdx, capturedSlot, out string msg);
                        SetToast(msg, ok);
                        if (ok) { HD2DAudioManager.Instance?.PlayUiConfirm(); OnStateChanged?.Invoke(); }
                        Refresh();
                    }, eq != null ? new Color(0.14f, 0.24f, 0.46f, 0.92f) : new Color(0.07f, 0.10f, 0.22f, 0.75f), 44);
                }
            }

            AddSectionHeader(_bodyRight, "背包可穿戴装备（点击直接装备）");
            var equips = _state.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                .Where(x => x.item != null && x.item.IsEquipment)
                .OrderBy(x => x.item.Type).ThenBy(x => x.item.Id)
                .ToList();

            if (equips.Count == 0)
            {
                AddInfoText(_bodyRight, "背包中暂无空闲装备，可前往城镇武器/防具店购入。");
                return;
            }

            var selectedHero = _state.Party.Count > 0 ? _state.Party[_selectedHeroIdx] : null;
            foreach (var e in equips)
            {
                bool canWear = selectedHero != null && selectedHero.CanEquip(e.item);
                int slot = Mathf.Clamp(e.item.Type - 10, 0, 4);
                string statStr = FormatEquipBonus(e.item);
                string txt = $"[{SlotNames[slot]}] {e.item.Name} ×{e.count}  |  {statStr}{(canWear ? "" : "  (职业不符)")}";
                int capturedId = e.item.Id;
                AddRowButton(_bodyRight, txt, () =>
                {
                    bool ok = SaveSystem.TryEquipFromInventory(_state, _db, _selectedHeroIdx, capturedId, out string msg);
                    SetToast(msg, ok);
                    if (ok) { HD2DAudioManager.Instance?.PlayUiConfirm(); OnStateChanged?.Invoke(); }
                    else HD2DAudioManager.Instance?.PlayUiCancel();
                    Refresh();
                }, canWear ? new Color(0.14f, 0.36f, 0.46f, 0.95f) : new Color(0.16f, 0.12f, 0.20f, 0.75f), 48);
            }
        }

        private void RenderInventoryTab()
        {
            AddSectionHeader(_bodyLeft, "选择使用目标角色");
            for (int i = 0; i < _state.Party.Count; i++)
            {
                int idx = i;
                var m = _state.Party[i];
                string lbl = $"{(idx == _selectedHeroIdx ? "▶ " : "")}{m.Name}  HP {m.CurrentHp}/{m.MaxHp}  MP {m.CurrentMp}/{m.MaxMp}";
                AddRowButton(_bodyLeft, lbl, () =>
                {
                    _selectedHeroIdx = idx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    Refresh();
                }, idx == _selectedHeroIdx ? new Color(0.18f, 0.42f, 0.76f, 0.95f) : new Color(0.08f, 0.14f, 0.34f, 0.90f), 46);
            }

            AddSectionHeader(_bodyLeft, "剧情关键物品");
            var keyItems = _state.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                .Where(x => x.item != null && !x.item.IsEquipment && !x.item.IsBattleConsumable)
                .ToList();
            if (keyItems.Count == 0) AddInfoText(_bodyLeft, "（暂无剧情关键物品）");
            else
            {
                foreach (var k in keyItems)
                    AddInfoText(_bodyLeft, $"◆ {k.item.Name} ×{k.count}");
            }

            AddSectionHeader(_bodyRight, "回复与消耗道具（点击对选中角色使用）");
            var consumables = _state.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                .Where(x => x.item != null && x.item.IsBattleConsumable)
                .ToList();

            if (consumables.Count == 0)
            {
                AddInfoText(_bodyRight, "背包中没有可用的回复道具。");
                return;
            }

            foreach (var c in consumables)
            {
                int capturedId = c.item.Id;
                string lbl = $"✦ {c.item.Name} ×{c.count}  |  点击使用";
                AddRowButton(_bodyRight, lbl, () =>
                {
                    bool ok = SaveSystem.TryUseFieldConsumable(_state, _db, capturedId, _selectedHeroIdx, out string msg);
                    SetToast(msg, ok);
                    if (ok) { HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal"); OnStateChanged?.Invoke(); }
                    else HD2DAudioManager.Instance?.PlayUiCancel();
                    Refresh();
                }, new Color(0.14f, 0.38f, 0.34f, 0.94f), 48);
            }
        }

        private void RenderGemsAndGuideTab()
        {
            var guide = QuestGuideResolver.Resolve(_state, _db);
            AddSectionHeader(_bodyLeft, "✦ 当前冒险指引");
            AddInfoText(_bodyLeft, $"章节：{guide.ChapterTitle}");
            AddInfoText(_bodyLeft, $"当前目标：{guide.Objective}");
            AddInfoText(_bodyLeft, $"线索提示：{guide.Hint}");
            AddInfoText(_bodyLeft, $"当前位置：{(_scene != null ? $"SC{_scene.Id} · {_scene.Name}" : $"SC{_state.CurrentSceneId}")}  |  银币：{_state.Gold} G");

            AddSectionHeader(_bodyRight, "◈ 七彩宝石收集进度");
            int got = 0;
            foreach (var g in SevenGems)
            {
                bool has = _state.GetItemCount(g.id) > 0;
                if (has) got++;
                AddInfoText(_bodyRight, has ? $"★ {g.name} — 已持有" : $"☆ {g.name} — 尚未找回");
            }
            AddInfoText(_bodyRight, $"已持有：{got} / 7 颗七彩宝石");
        }

        private void RenderSaveAndSystemTab()
        {
            bool canSaveHere = _scene == null || _scene.CanSave;
            AddSectionHeader(_bodyLeft, canSaveHere ? "✦ 冒险存档（3 手动槽 + 自动存档）" : "✕ 当前过场/特殊场景不可存档");

            var slots = SaveSystem.ListSlots(_saveDir);
            foreach (var s in slots)
            {
                int slotIdx = s.SlotIndex;
                string tag = slotIdx == SaveSystem.AutoSaveSlot ? "【自动档】" : $"【存档 {slotIdx}】";
                string desc = s.Exists
                    ? $"{tag} {s.SceneName} · {s.LeadName} Lv.{s.LeadLevel} ({s.Gold}G)"
                    : $"{tag} — 空 —";

                var rowGo = new GameObject($"SaveRow_{slotIdx}");
                rowGo.transform.SetParent(_bodyLeft, false);
                rowGo.AddComponent<LayoutElement>().preferredHeight = 56;
                var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 8;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;

                var infoTxt = MakeText("Desc", rowGo.transform, desc, 18, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
                infoTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                if (slotIdx > 0)
                {
                    var saveBtn = MakeSmallBtn(rowGo.transform, "保存", () =>
                    {
                        if (!canSaveHere) { SetToast("当前场景不允许存档", false); return; }
                        HD2DAudioManager.Instance?.PlayUiConfirm();
                        OnSaveSlotRequested?.Invoke(slotIdx);
                        SetToast($"已保存到【存档 {slotIdx}】", true);
                        Refresh();
                    }, canSaveHere ? new Color(0.16f, 0.44f, 0.72f, 0.95f) : new Color(0.18f, 0.18f, 0.24f, 0.75f), 84);
                    saveBtn.interactable = canSaveHere;
                }

                var loadBtn = MakeSmallBtn(rowGo.transform, "读取", () =>
                {
                    if (!s.Exists) return;
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    Close();
                    OnLoadSlotRequested?.Invoke(slotIdx);
                }, s.Exists ? new Color(0.20f, 0.46f, 0.34f, 0.95f) : new Color(0.16f, 0.16f, 0.22f, 0.65f), 84);
                loadBtn.interactable = s.Exists;
            }

            AddSectionHeader(_bodyRight, "◆ 系统与画面设置");
            bool hd = HD2DSpriteSource.UseHDAssets;
            AddRowButton(_bodyRight, hd ? "✦ 画质：HD-2D 高清模式 (F8)" : "▣ 画质：2006 原汁原味复古 (F8)", () =>
            {
                HD2DSpriteSource.ToggleAssetMode();
                HD2DAudioManager.Instance?.PlayUiConfirm();
                Refresh();
            }, new Color(0.16f, 0.42f, 0.48f, 0.95f), 52);

            bool muted = HD2DAudioManager.Instance != null && HD2DAudioManager.Instance.IsMuted;
            AddRowButton(_bodyRight, muted ? "✕ Harken 音频：已静音 (F9)" : "♪ Harken 音频：开启中 (F9)", () =>
            {
                HD2DAudioManager.Instance?.ToggleMute();
                OnStateChanged?.Invoke();
                Refresh();
            }, new Color(0.18f, 0.34f, 0.56f, 0.95f), 52);

            AddRowButton(_bodyRight, "◈ 返回标题界面", () =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                Close();
                OnReturnToTitleRequested?.Invoke();
            }, new Color(0.50f, 0.20f, 0.28f, 0.95f), 52);
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowPauseMenuOverlay");
            _root.transform.SetParent(parentCanvas, false);
            var rootRt = _root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero; rootRt.offsetMax = Vector2.zero;
            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.03f, 0.08f, 0.78f);

            var card = new GameObject("PauseCard");
            card.transform.SetParent(_root.transform, false);
            var cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1280, 760);
            var cardImg = card.AddComponent<Image>();
            if (JRPGUiArt.PanelFrame != null) { cardImg.sprite = JRPGUiArt.PanelFrame; cardImg.type = Image.Type.Sliced; }
            else cardImg.color = new Color(0.06f, 0.11f, 0.46f, 0.96f);

            // Top Tab Bar + Close Button
            var tabBarGo = new GameObject("TabBar");
            tabBarGo.transform.SetParent(card.transform, false);
            var tbRt = tabBarGo.AddComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0, 1); tbRt.anchorMax = new Vector2(1, 1);
            tbRt.pivot = new Vector2(0, 1);
            tbRt.anchoredPosition = new Vector2(26, -20);
            tbRt.sizeDelta = new Vector2(-210, 50);
            var hlg = tabBarGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10; hlg.childControlWidth = true; hlg.childControlHeight = true;
            _tabBar = tabBarGo.transform;

            string[] tabTitles = { "◆ 队伍与装备", "✦ 背包与道具", "◈ 宝石与指引", "▣ 存档与系统" };
            for (int i = 0; i < tabTitles.Length; i++)
            {
                int tabIdx = i;
                var btn = MakeSmallBtn(_tabBar, tabTitles[i], () =>
                {
                    _activeTab = tabIdx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    Refresh();
                }, new Color(0.10f, 0.18f, 0.44f, 0.94f), 0);
                _tabButtons.Add(btn);
            }

            var closeBtn = MakeSmallBtn(card.transform, "✕ 关闭 (Esc)", () =>
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                Close();
            }, new Color(0.54f, 0.16f, 0.24f, 0.95f), 0);
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1, 1); cRt.anchorMax = new Vector2(1, 1);
            cRt.pivot = new Vector2(1, 1);
            cRt.anchoredPosition = new Vector2(-24, -20);
            cRt.sizeDelta = new Vector2(154, 50);

            _bodyLeft = CreateScrollColumn("LeftCol", card.transform, new Vector2(0, 0), new Vector2(0.49f, 1), new Vector2(26, 68), new Vector2(-8, -86));
            _bodyRight = CreateScrollColumn("RightCol", card.transform, new Vector2(0.51f, 0), new Vector2(1, 1), new Vector2(8, 68), new Vector2(-26, -86));

            _toastText = MakeText("PauseToast", card.transform, "", 20, FontStyle.Bold, new Color(0.76f, 0.94f, 1f), TextAnchor.MiddleLeft);
            var tRt = _toastText.rectTransform;
            tRt.anchorMin = new Vector2(0, 0); tRt.anchorMax = new Vector2(1, 0);
            tRt.pivot = new Vector2(0, 0);
            tRt.anchoredPosition = new Vector2(28, 18);
            tRt.sizeDelta = new Vector2(-56, 38);

            _root.SetActive(false);
        }

        private Transform CreateScrollColumn(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var svGo = new GameObject(name);
            svGo.transform.SetParent(parent, false);
            var svRt = svGo.AddComponent<RectTransform>();
            svRt.anchorMin = aMin; svRt.anchorMax = aMax;
            svRt.offsetMin = oMin; svRt.offsetMax = oMax;
            svGo.AddComponent<RectMask2D>();
            svGo.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.14f, 0.50f);

            var cGo = new GameObject("Content");
            cGo.transform.SetParent(svGo.transform, false);
            var cRt = cGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0, 1); cRt.anchorMax = new Vector2(1, 1);
            cRt.pivot = new Vector2(0.5f, 1);
            cRt.offsetMin = Vector2.zero; cRt.offsetMax = Vector2.zero;
            var vlg = cGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.spacing = 8;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            cGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = svGo.AddComponent<ScrollRect>();
            sr.viewport = svRt; sr.content = cRt;
            sr.horizontal = false; sr.vertical = true;
            sr.scrollSensitivity = 32f;
            return cGo.transform;
        }

        private void AddSectionHeader(Transform parent, string title)
        {
            var t = MakeText("Hdr", parent, title, 21, FontStyle.Bold, new Color(1f, 0.90f, 0.46f), TextAnchor.MiddleLeft);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
        }

        private void AddInfoText(Transform parent, string line)
        {
            var t = MakeText("Info", parent, line, 19, FontStyle.Normal, new Color(0.88f, 0.92f, 1f), TextAnchor.MiddleLeft);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
        }

        private void AddRowButton(Transform parent, string text, Action onClick, Color bg, float height)
        {
            var go = new GameObject("RowBtn");
            go.transform.SetParent(parent, false);
            go.AddComponent<LayoutElement>().preferredHeight = height;
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.ButtonFrame != null) { img.sprite = JRPGUiArt.ButtonFrame; img.type = Image.Type.Sliced; }
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Lbl", go.transform, text, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(14, 2); txt.rectTransform.offsetMax = new Vector2(-14, -2);
        }

        private Button MakeSmallBtn(Transform parent, string label, Action onClick, Color bg, float fixedWidth)
        {
            var go = new GameObject("Btn");
            go.transform.SetParent(parent, false);
            if (fixedWidth > 0)
            {
                var le = go.AddComponent<LayoutElement>();
                le.preferredWidth = fixedWidth;
                le.minWidth = fixedWidth;
            }
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.ButtonFrame != null) { img.sprite = JRPGUiArt.ButtonFrame; img.type = Image.Type.Sliced; }
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Lbl", go.transform, label, 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            txt.rectTransform.anchorMin = Vector2.zero; txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero; txt.rectTransform.offsetMax = Vector2.zero;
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

        private void SetToast(string msg, bool ok = true)
        {
            if (_toastText == null) return;
            _toastText.text = msg ?? "";
            _toastText.color = ok ? new Color(0.55f, 1f, 0.68f) : new Color(1f, 0.52f, 0.48f);
        }

        private static string FormatEquipBonus(ItemDef item)
        {
            if (item?.EquipBonuses == null || item.EquipBonuses.Count == 0) return "装备";
            var parts = new List<string>();
            foreach (var b in item.EquipBonuses)
            {
                string n = b.StatIdx switch { 2 => "HP", 4 => "MP", 6 => "攻", 7 => "防", 8 => "速", _ => "属" };
                parts.Add(b.IsPercent ? $"{n}+{b.Delta}%" : $"{n}+{b.Delta}");
            }
            return string.Join(" ", parts);
        }

        private static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }
    }
}
