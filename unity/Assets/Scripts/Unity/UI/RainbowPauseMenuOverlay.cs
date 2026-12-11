using System;
using System.Collections.Generic;
using System.Linq;
using RainbowEngine.Core.Combat;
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
    /// Issue #63 Full-Screen Borderless Editorial 4-Tab Pause Menu (1920x1080):
    /// - Tab 0: 队伍与装备 (3-column architectural layout: floating-bust party | big hero showcase + 5 slots | equipable bag + live stat delta)
    /// - Tab 1: 背包与道具 (target hero floating-bust list | field consumables with high-clarity Use CTA | key items)
    /// - Tab 2: 宝石与指引 (live QuestGuideResolver chapter/objective/hint | 7 color-coded Rainbow Gems tracker)
    /// - Tab 3: 存档与系统 (Auto-Save + 3 manual slots with clear Save/Load editorial CTAs | HD/Retro + Audio + Return to Title)
    /// Full Keyboard (W/S, A/D, Q/E, Enter, Esc) + Gamepad (D-pad, LB/RB, A, B) + Mouse/Touch support, SourceHanSerifSC-SemiBold unified font.
    /// </summary>
    public sealed class RainbowPauseMenuOverlay : MonoBehaviour
    {
        public bool IsOpen => _root != null && _root.activeSelf;

        public event Action<int> OnSaveSlotRequested;
        public event Action<int> OnLoadSlotRequested;
        public event Action OnReturnToTitleRequested;
        public event Action OnStateChanged;
        public event Action<bool> OnVisibilityChanged;

        private static readonly string[] TabNames = { "队伍与装备", "魔法与技能", "背包与道具", "宝石与指引", "存档与系统" };
        private static readonly string[] SlotNames = { "武器", "头盔", "铠甲", "盾牌", "饰品" };
        private static readonly (int id, string name, Color gemColor)[] SevenGems =
        {
            (13, "红宝石", new Color(0.95f, 0.38f, 0.34f, 1f)),
            (15, "橙宝石", new Color(0.96f, 0.62f, 0.30f, 1f)),
            (5,  "黄宝石", new Color(0.96f, 0.86f, 0.38f, 1f)),
            (8,  "绿宝石", new Color(0.34f, 0.86f, 0.60f, 1f)),
            (17, "蓝宝石", new Color(0.36f, 0.78f, 0.98f, 1f)),
            (16, "靛宝石", new Color(0.46f, 0.56f, 0.96f, 1f)),
            (11, "紫宝石", new Color(0.74f, 0.48f, 0.95f, 1f)),
        };

        private static readonly Color IvoryBright = new Color(0.99f, 0.98f, 0.94f, 1.00f);
        private static readonly Color IvoryIdle   = new Color(0.93f, 0.90f, 0.85f, 0.82f);
        private static readonly Color IvoryMuted  = new Color(0.84f, 0.81f, 0.75f, 0.72f);
        private static readonly Color GoldFocus   = new Color(0.97f, 0.87f, 0.61f, 1.00f);
        private static readonly Color GoldSub     = new Color(0.92f, 0.83f, 0.64f, 0.82f);
        private static readonly Color JadeUp      = new Color(0.42f, 0.92f, 0.71f, 1.00f);
        private static readonly Color RoseDown    = new Color(0.96f, 0.48f, 0.46f, 1.00f);
        private static readonly Color HpAmber     = new Color(0.95f, 0.83f, 0.44f, 1.00f);
        private static readonly Color HpLowRed    = new Color(0.94f, 0.36f, 0.34f, 1.00f);
        private static readonly Color MpCerulean  = new Color(0.40f, 0.77f, 0.98f, 1.00f);

        private sealed class TabHeaderUi
        {
            public Image Star;
            public Text Label;
            public Image Underline;
        }

        private GameObject _root;
        private Text _metaLocationText;
        private Text _metaGemsText;
        private Text _metaGoldText;
        private Transform _bodyRoot;
        private Text _toastText;
        private Font _font;

        private ContentDatabase _db;
        private GameState _state;
        private SceneDef _scene;
        private string _saveDir;

        private int _activeTab;
        private int _selectedHeroIdx;
        private int _selectedEquipBagIdx;
        private int _selectedSkillIdx;
        private int _selectedConsumableIdx;
        private bool _showControlsGuideInSystem;
        private int _controlsGuidePlatform;
        private float _navCooldown;
        private bool _pendingScrollIntoView;

        private readonly List<TabHeaderUi> _tabHeaders = new List<TabHeaderUi>();
        private readonly List<Action> _currentRightActions = new List<Action>();

        public void Initialize(Transform parentCanvas, Font uiFont, string saveRootDir)
        {
            var editorial = JRPGUiArt.EditorialFont;
            _font = editorial != null ? editorial : (uiFont != null ? uiFont : JRPGUiArt.GameFont);
            _saveDir = saveRootDir;
            BuildUi(parentCanvas);
        }

        public void BindContext(ContentDatabase db, GameState state, SceneDef scene)
        {
            _db = db;
            _state = state;
            _scene = scene;
        }

        public void Open(int initialTab = -1, int heroIndex = -1)
        {
            if (_root == null) return;
            if (initialTab >= 0) _activeTab = Mathf.Clamp(initialTab, 0, TabNames.Length - 1);
            if (heroIndex >= 0 && _state?.Party != null && _state.Party.Count > 0)
            {
                _selectedHeroIdx = Mathf.Clamp(heroIndex, 0, _state.Party.Count - 1);
                _selectedSkillIdx = 0;
            }
            _showControlsGuideInSystem = false;
            _root.SetActive(true);
            OnVisibilityChanged?.Invoke(true);
            SetToast("");
            Refresh();
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
            OnVisibilityChanged?.Invoke(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_navCooldown > 0f) _navCooldown -= Time.unscaledDeltaTime;

            var kb = Keyboard.current;
            var pad = Gamepad.current;

            bool prevTab = (kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
            bool nextTab = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
            if (prevTab)
            {
                _activeTab = (_activeTab - 1 + TabNames.Length) % TabNames.Length;
                _showControlsGuideInSystem = false;
                HD2DAudioManager.Instance?.PlayUiCursor();
                Refresh();
                return;
            }
            if (nextTab)
            {
                _activeTab = (_activeTab + 1) % TabNames.Length;
                _showControlsGuideInSystem = false;
                HD2DAudioManager.Instance?.PlayUiCursor();
                Refresh();
                return;
            }

            if (_activeTab == 0 || _activeTab == 1 || _activeTab == 2)
            {
                bool prevHero = (kb != null && (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame))
                    || (pad != null && pad.dpad.left.wasPressedThisFrame);
                bool nextHero = (kb != null && (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
                    || (pad != null && pad.dpad.right.wasPressedThisFrame);

                if ((prevHero || nextHero) && _state != null && _state.Party.Count > 1)
                {
                    int delta = nextHero ? 1 : -1;
                    _selectedHeroIdx = (_selectedHeroIdx + delta + _state.Party.Count) % _state.Party.Count;
                    if (_activeTab == 1) _selectedSkillIdx = 0;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    Refresh();
                    return;
                }

                bool up = (kb != null && (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame))
                    || (pad != null && (pad.dpad.up.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() > 0.65f)));
                bool down = (kb != null && (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame))
                    || (pad != null && (pad.dpad.down.wasPressedThisFrame || (_navCooldown <= 0f && pad.leftStick.y.ReadValue() < -0.65f)));
                bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                    || (pad != null && pad.buttonSouth.wasPressedThisFrame);

                if (up || down) _navCooldown = 0.16f;

                if (_currentRightActions.Count > 0)
                {
                    if (up || down)
                    {
                        int delta = down ? 1 : -1;
                        if (_activeTab == 0)
                            _selectedEquipBagIdx = (_selectedEquipBagIdx + delta + _currentRightActions.Count) % _currentRightActions.Count;
                        else if (_activeTab == 1)
                            _selectedSkillIdx = (_selectedSkillIdx + delta + _currentRightActions.Count) % _currentRightActions.Count;
                        else
                            _selectedConsumableIdx = (_selectedConsumableIdx + delta + _currentRightActions.Count) % _currentRightActions.Count;
                        _pendingScrollIntoView = true;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        Refresh();
                    }
                    else if (confirm)
                    {
                        int idx = _activeTab == 0 ? _selectedEquipBagIdx : (_activeTab == 1 ? _selectedSkillIdx : _selectedConsumableIdx);
                        if (idx >= 0 && idx < _currentRightActions.Count) _currentRightActions[idx]?.Invoke();
                    }
                }
            }
        }

        public void Refresh()
        {
            if (!IsOpen || _state == null || _db == null) return;
            if (_selectedHeroIdx >= _state.Party.Count) _selectedHeroIdx = Math.Max(0, _state.Party.Count - 1);

            for (int i = 0; i < _tabHeaders.Count; i++)
            {
                bool active = i == _activeTab;
                if (_tabHeaders[i].Star != null) _tabHeaders[i].Star.gameObject.SetActive(active);
                if (_tabHeaders[i].Underline != null) _tabHeaders[i].Underline.gameObject.SetActive(active);
                if (_tabHeaders[i].Label != null)
                {
                    _tabHeaders[i].Label.color = active ? IvoryBright : IvoryIdle;
                    _tabHeaders[i].Label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                }
            }

            if (_metaLocationText != null)
                _metaLocationText.text = _scene != null ? RainbowUIManager.SanitizeDisplayLocation(_scene.Name) : "彩虹城堡";
            if (_metaGemsText != null)
            {
                int gemCount = CountRecoveredGems();
                _metaGemsText.text = $"七彩宝石 {gemCount} / 7";
            }
            if (_metaGoldText != null)
                _metaGoldText.text = $"银币 {_state.Gold:N0}";

            ClearChildren(_bodyRoot);
            _currentRightActions.Clear();

            switch (_activeTab)
            {
                case 0: RenderEquipTab(); break;
                case 1: RenderMagicTab(); break;
                case 2: RenderInventoryTab(); break;
                case 3: RenderGemsAndGuideTab(); break;
                case 4: RenderSaveAndSystemTab(); break;
            }
        }

        private bool IsGemPlacedAtAltar(int gemId)
        {
            if (_state == null) return false;
            // Chapter 1 Yellow(5) & Green(8) placed at Rainbow Altar via event[47] (before Ch4 heist)
            if ((gemId == 5 || gemId == 8) && _state.GetFlag(47) && !_state.GetFlag(100)) return true;
            return false;
        }

        private int CountRecoveredGems()
        {
            if (_state == null) return 0;
            int gemCount = 0;
            foreach (var g in SevenGems)
            {
                if (_state.GetItemCount(g.id) > 0 || IsGemPlacedAtAltar(g.id)) gemCount++;
            }
            return gemCount;
        }

        // =====================================================================
        // TAB 0: 队伍与装备 (3-Column Architectural Editorial Layout)
        // =====================================================================
        private void RenderEquipTab()
        {
            var equips = _state.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                .Where(x => x.item != null && x.item.IsEquipment)
                .OrderBy(x => x.item.Type).ThenBy(x => x.item.Id)
                .ToList();

            if (_selectedEquipBagIdx >= equips.Count) _selectedEquipBagIdx = Math.Max(0, equips.Count - 1);
            var selectedHero = _state.Party.Count > 0 ? _state.Party[_selectedHeroIdx] : null;
            selectedHero?.RecalculateEffectiveStats(_db.Items);
            ItemDef previewItem = equips.Count > 0 ? equips[_selectedEquipBagIdx].item : null;
            bool previewCanWear = selectedHero != null && previewItem != null && selectedHero.CanEquip(previewItem);
            var statPreview = previewCanWear ? ComputeEquipPreview(selectedHero, previewItem) : default;

            // --- Column 1: Party Members (x = 0, w = 392) ---
            var col1 = CreateColumn(_bodyRoot, "ColParty", 0f, 392f);
            BuildColumnHeader(col1, "队伍成员", $"{_state.Party.Count} 名同伴");
            BuildPartyMemberList(col1, 56f);

            CreateVerticalRule(_bodyRoot, 424f);

            // --- Column 2: Hero Showcase + Live Stats + 5 Equipment Slots (x = 456, w = 636) ---
            var col2 = CreateColumn(_bodyRoot, "ColHeroEquip", 456f, 636f);
            BuildColumnHeader(col2, "角色属性与装备", "点击已穿装备可卸下");

            if (selectedHero != null)
            {
                // Big floating GPU-feathered bust + Core stats
                var showcase = new GameObject("HeroShowcase");
                showcase.transform.SetParent(col2, false);
                SetRect(showcase.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 224, 0, -56);

                BuildHeroPortraitRaw(showcase.transform, selectedHero.ActorId, 0f, 214f, 214f);

                var coreGo = new GameObject("CoreStats");
                coreGo.transform.SetParent(showcase.transform, false);
                SetRect(coreGo.AddComponent<RectTransform>(), 0, 0, 1, 1, 224f, 0, 0, 0, 8, -6);

                var hName = MakeText("HeroName", coreGo.transform, FormatSpacedName(selectedHero.Name), JRPGUiArt.FontTitle, TextAnchor.LowerLeft, IvoryBright, true);
                AddShadow(hName.gameObject);
                SetRect(hName.rectTransform, 0, 1, 1, 1, 0, -140, 0, 38, 0, 0);

                var hJob = MakeText("HeroLv", coreGo.transform, $"Lv.{selectedHero.Level}", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldFocus, false);
                AddShadow(hJob.gameObject);
                SetRect(hJob.rectTransform, 1, 1, 1, 1, 0, 0, 130, 32, 0, -4);

                int maxLv = _db?.Rules != null ? _db.Rules.MaxLevel : 28;
                int expNeed = selectedHero.Level < maxLv
                    ? Mathf.Max(1, BattleCalculator.ExpNeededForNextLevel(selectedHero.Level, _db?.GrowthProfiles))
                    : 1;
                float expRatio = selectedHero.Level >= maxLv ? 1f : Mathf.Clamp01((float)selectedHero.Exp / expNeed);
                string expValStr = selectedHero.Level >= maxLv ? "已满级" : $"{selectedHero.Exp} / {expNeed}";

                BuildThinStatBar(coreGo.transform, 0, -48, "经验值", expValStr, expRatio, JadeUp, showCap: false);

                // 2x3 core stats grid with live emerald/rose delta preview when hovering equipable gear
                BuildStatPair(coreGo.transform, 0, -96, 194, "生命", selectedHero.MaxHp, previewCanWear ? statPreview.MaxHp : selectedHero.MaxHp);
                BuildStatPair(coreGo.transform, 218, -96, 194, "魔力", selectedHero.MaxMp, previewCanWear ? statPreview.MaxMp : selectedHero.MaxMp);
                BuildStatPair(coreGo.transform, 0, -132, 194, "攻击", selectedHero.Atk, previewCanWear ? statPreview.Atk : selectedHero.Atk);
                BuildStatPair(coreGo.transform, 218, -132, 194, "防御", selectedHero.Def, previewCanWear ? statPreview.Def : selectedHero.Def);
                BuildStatPair(coreGo.transform, 0, -168, 194, "速度", selectedHero.Spd, previewCanWear ? statPreview.Spd : selectedHero.Spd);

                int expLeft = selectedHero.Level >= maxLv ? 0 : Mathf.Max(0, expNeed - selectedHero.Exp);
                var nextRow = new GameObject("NextLvStat");
                nextRow.transform.SetParent(coreGo.transform, false);
                SetRect(nextRow.AddComponent<RectTransform>(), 0, 1, 0, 1, 218, 0, 194, 28, 0, -168);
                var nk = MakeText("K", nextRow.transform, "升级还需", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
                SetRect(nk.rectTransform, 0, 0, 0, 1, 0, 0, 86, 0, 0, 0);
                var nv = MakeText("V", nextRow.transform, selectedHero.Level >= maxLv ? "—" : expLeft.ToString(), JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldFocus, true);
                AddShadow(nv.gameObject);
                SetRect(nv.rectTransform, 0, 0, 1, 1, 86, 0, 0, 0, 0, 0);

                // Subtle separator above 5 equipment slots
                var midRule = new GameObject("SlotsRule").AddComponent<Image>();
                midRule.transform.SetParent(col2, false);
                midRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
                midRule.color = new Color(1f, 1f, 1f, 0.44f);
                midRule.raycastTarget = false;
                SetRect(midRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.4f, 0, -296);

                var slotSec = MakeText("SlotSec", col2, "当前穿戴（五部位 · 点击卸下）", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
                SetRect(slotSec.rectTransform, 0, 1, 1, 1, 0, 0, 0, 26, 0, -310);

                int previewSlot = previewCanWear && previewItem != null ? Mathf.Clamp(previewItem.Type - 10, 0, 4) : -1;
                for (int slot = 0; slot < 5; slot++)
                {
                    int capturedSlot = slot;
                    int eqId = selectedHero.EquippedItems != null && selectedHero.EquippedItems.TryGetValue(slot, out int id) ? id : 0;
                    var eq = eqId > 0 ? _db.GetItem(eqId) : null;
                    bool isTargetSlot = slot == previewSlot;

                    var rowGo = new GameObject($"EquipSlot_{slot}");
                    rowGo.transform.SetParent(col2, false);
                    var hit = rowGo.AddComponent<Image>();
                    hit.color = isTargetSlot ? new Color(0.16f, 0.13f, 0.06f, 0.50f) : new Color(0f, 0f, 0f, 0.004f);
                    SetRect(hit.rectTransform, 0, 1, 1, 1, 0, 0, 0, 56, 0, -(348 + slot * 62));

                    var btn = rowGo.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() =>
                    {
                        if (eq == null) return;
                        bool ok = SaveSystem.TryUnequipToInventory(_state, _db, _selectedHeroIdx, capturedSlot, out string msg);
                        SetToast(msg, ok);
                        if (ok) { HD2DAudioManager.Instance?.PlayEquipClink(); OnStateChanged?.Invoke(); }
                        else HD2DAudioManager.Instance?.PlayUiCancel();
                        Refresh();
                    });

                    if (isTargetSlot)
                    {
                        var st = new GameObject("Star4").AddComponent<Image>();
                        st.transform.SetParent(rowGo.transform, false);
                        st.sprite = JRPGUiArt.BattleCursorStar4;
                        st.raycastTarget = false;
                        SetRect(st.rectTransform, 0, 0.5f, 0, 0.5f, 2, 0, 15, 15, 0, 0);

                        var aRule = new GameObject("Rule").AddComponent<Image>();
                        aRule.transform.SetParent(rowGo.transform, false);
                        aRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
                        aRule.raycastTarget = false;
                        SetRect(aRule.rectTransform, 0, 0, 1, 0, 26, -8, 0, 1.4f, 2, 0);
                    }

                    var kTxt = MakeText("SlotK", rowGo.transform, SlotNames[slot], JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
                    SetRect(kTxt.rectTransform, 0, 0, 0, 1, 28, 0, 74, 0, 0, 0);

                    var vTxt = MakeText("SlotV", rowGo.transform, eq != null ? eq.Name : "— 未装备 —", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft,
                        eq != null ? (isTargetSlot ? IvoryBright : IvoryIdle) : IvoryMuted, false, bestFit: true, minBestFit: 13);
                    AddShadow(vTxt.gameObject);
                    SetRect(vTxt.rectTransform, 0, 0, 1, 1, 108, -192, 0, 0, 0, 0);

                    string rightTag = eq != null ? $"{FormatEquipBonus(eq)}  · 卸下" : "";
                    var sTxt = MakeText("SlotS", rowGo.transform, rightTag, JRPGUiArt.FontLabel, TextAnchor.MiddleRight,
                        isTargetSlot ? GoldFocus : IvoryMuted, false);
                    AddShadow(sTxt.gameObject);
                    SetRect(sTxt.rectTransform, 1, 0, 1, 1, -200, 0, 200, 0, 0, 0);
                }
            }

            CreateVerticalRule(_bodyRoot, 1124f);

            // --- Column 3: Available Equipment Inventory + Live Comparison + High-Clarity CTA (x = 1156, w = 612) ---
            var col3 = CreateColumn(_bodyRoot, "ColBagEquip", 1156f, 612f);
            int wearCount = selectedHero != null ? equips.Count(e => selectedHero.CanEquip(e.item)) : 0;
            BuildColumnHeader(col3, "背包装备", $"可穿戴 {wearCount} 件");

            if (equips.Count == 0)
            {
                var empty = MakeText("Empty", col3, "背包中暂无空闲装备。\n可前往城镇武器铺或防具铺购置更强装备。", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryMuted, false);
                empty.horizontalOverflow = HorizontalWrapMode.Wrap;
                empty.lineSpacing = 1.6f;
                SetRect(empty.rectTransform, 0, 1, 1, 1, 0, 0, 0, 100, 0, -76);
                return;
            }

            var listContent = CreateBorderlessScroll(col3, "EquipBagScroll", 58f, 344f, out var eqScroll);
            for (int i = 0; i < equips.Count; i++)
            {
                int rowIdx = i;
                var e = equips[i];
                bool canWear = selectedHero != null && selectedHero.CanEquip(e.item);
                bool sel = i == _selectedEquipBagIdx;
                int capturedId = e.item.Id;
                int slotIdx = Mathf.Clamp(e.item.Type - 10, 0, 4);

                Action doEquip = () =>
                {
                    bool ok = SaveSystem.TryEquipFromInventory(_state, _db, _selectedHeroIdx, capturedId, out string msg);
                    SetToast(msg, ok);
                    if (ok) { HD2DAudioManager.Instance?.PlayEquipClink(); OnStateChanged?.Invoke(); }
                    else HD2DAudioManager.Instance?.PlayUiCancel();
                    Refresh();
                };
                _currentRightActions.Add(doEquip);

                var rowGo = new GameObject($"BagEq_{i}");
                rowGo.transform.SetParent(listContent, false);
                var le = rowGo.AddComponent<LayoutElement>();
                le.preferredHeight = 54f;
                var hit = rowGo.AddComponent<Image>();
                hit.color = sel ? new Color(0.16f, 0.13f, 0.06f, 0.58f) : new Color(0f, 0f, 0f, 0.004f);

                var btn = rowGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (_selectedEquipBagIdx != rowIdx)
                    {
                        _selectedEquipBagIdx = rowIdx;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        Refresh();
                    }
                    else
                    {
                        doEquip();
                    }
                });
                AttachHover(rowGo, () =>
                {
                    if (_selectedEquipBagIdx != rowIdx)
                    {
                        _selectedEquipBagIdx = rowIdx;
                        Refresh();
                    }
                });

                if (sel)
                {
                    var st = new GameObject("Star4").AddComponent<Image>();
                    st.transform.SetParent(rowGo.transform, false);
                    st.sprite = JRPGUiArt.BattleCursorStar4;
                    st.raycastTarget = false;
                    SetRect(st.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 16, 16, 0, 0);

                    var aRule = new GameObject("Rule").AddComponent<Image>();
                    aRule.transform.SetParent(rowGo.transform, false);
                    aRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    aRule.raycastTarget = false;
                    SetRect(aRule.rectTransform, 0, 0, 1, 0, 28, -8, 0, 1.5f, 2, 0);
                }

                var tagTxt = MakeText("SlotTag", rowGo.transform, SlotNames[slotIdx], JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, canWear ? GoldSub : IvoryMuted, false);
                SetRect(tagTxt.rectTransform, 0, 0, 0, 1, 30, 0, 52, 0, 0, 0);

                var nameTxt = MakeText("Name", rowGo.transform, e.item.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft,
                    !canWear ? IvoryMuted : (sel ? IvoryBright : IvoryIdle), sel, bestFit: true, minBestFit: 14);
                AddShadow(nameTxt.gameObject);
                SetRect(nameTxt.rectTransform, 0, 0, 1, 1, 86, -210, 0, 0, 0, 0);

                var qtyTxt = MakeText("Qty", rowGo.transform, $"×{e.count}", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, IvoryMuted, false);
                SetRect(qtyTxt.rectTransform, 1, 0, 1, 1, -196, 0, 52, 0, 0, 0);

                var bTxt = MakeText("Bonus", rowGo.transform, canWear ? FormatEquipBonus(e.item) : "职业不符", JRPGUiArt.FontLabel, TextAnchor.MiddleRight,
                    canWear ? JadeUp : RoseDown, false);
                AddShadow(bTxt.gameObject);
                SetRect(bTxt.rectTransform, 1, 0, 1, 1, -138, 0, 134, 0, 0, 0);
            }
            ApplyPendingScroll(eqScroll, _selectedEquipBagIdx, equips.Count);

            // Bottom Detail + High-Clarity Luminous Double-Hairline CTA
            if (previewItem != null)
            {
                var detGo = new GameObject("EquipDetailBlock");
                detGo.transform.SetParent(col3, false);
                SetRect(detGo.AddComponent<RectTransform>(), 0, 0, 1, 0, 0, 0, 0, 318, 0, 0);

                int pSlot = Mathf.Clamp(previewItem.Type - 10, 0, 4);
                BuildColumnHeader(detGo.transform, FormatSpacedName(previewItem.Name), SlotNames[pSlot]);

                var line1 = MakeText("DetStat", detGo.transform, $"装备加成：{FormatEquipBonus(previewItem)}", JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldFocus, false);
                AddShadow(line1.gameObject);
                SetRect(line1.rectTransform, 0, 1, 1, 1, 0, 0, 0, 28, 0, -58);

                string cmpStr = previewCanWear
                    ? FormatDeltaComparison(selectedHero, statPreview)
                    : $"{selectedHero?.Name ?? "当前角色"} 无法穿戴此类型装备";
                var line2 = MakeText("DetCmp", detGo.transform, cmpStr, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, previewCanWear ? JadeUp : RoseDown, false);
                AddShadow(line2.gameObject);
                SetRect(line2.rectTransform, 0, 1, 1, 1, 0, 0, 0, 28, 0, -92);

                var lore = MakeText("DetLore", detGo.transform, BuildEquipmentLore(previewItem), JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryIdle, false);
                lore.horizontalOverflow = HorizontalWrapMode.Wrap;
                lore.lineSpacing = 1.55f;
                AddShadow(lore.gameObject);
                SetRect(lore.rectTransform, 0, 1, 1, 1, 0, 0, 0, 74, 0, -134);

                string ctaLabel = previewCanWear
                    ? $"为【{selectedHero.Name}】装备 {previewItem.Name}"
                    : "当前角色职业不符，无法装备";
                BuildEditorialPrimaryCta(detGo.transform, ctaLabel, previewCanWear ? "回车" : "", previewCanWear, () =>
                {
                    if (_selectedEquipBagIdx >= 0 && _selectedEquipBagIdx < _currentRightActions.Count)
                        _currentRightActions[_selectedEquipBagIdx]?.Invoke();
                }, 14f);
            }
        }

        // =====================================================================
        // TAB 1: 魔法与技能 (Authentic ag.java Field Magic + Full Skill Codex)
        // =====================================================================
        private void RenderMagicTab()
        {
            var col1 = CreateColumn(_bodyRoot, "ColMagicCaster", 0f, 392f);
            BuildColumnHeader(col1, "选择施法角色", $"{_state.Party.Count} 名同伴");
            BuildPartyMemberList(col1, 56f);

            CreateVerticalRule(_bodyRoot, 424f);

            var caster = _state.Party.Count > 0 ? _state.Party[_selectedHeroIdx] : null;
            caster?.RecalculateEffectiveStats(_db.Items);

            var skills = new List<ItemDef>();
            if (caster?.KnownSkills != null)
            {
                var seen = new HashSet<int>();
                foreach (int sid in caster.KnownSkills)
                {
                    if (!seen.Add(sid)) continue;
                    var def = _db.GetItem(sid);
                    if (def != null && def.IsSkill) skills.Add(def);
                }
                skills = skills
                    .OrderByDescending(SaveSystem.CanCastFieldMagic)
                    .ThenBy(s => s.Id)
                    .ToList();
            }

            if (_selectedSkillIdx >= skills.Count) _selectedSkillIdx = Math.Max(0, skills.Count - 1);
            int fieldUsableCount = skills.Count(SaveSystem.CanCastFieldMagic);

            var col2 = CreateColumn(_bodyRoot, "ColSkillList", 456f, 692f);
            BuildColumnHeader(col2, "已学魔法与特技", fieldUsableCount > 0 ? $"战外可施展 {fieldUsableCount} 项" : $"共 {skills.Count} 项技能");

            if (skills.Count == 0)
            {
                var empty = MakeText("EmptySkills", col2, "该角色尚未习得任何魔法与特技。\n提升等级后将自动领悟职业专属技能。", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryMuted, false);
                empty.horizontalOverflow = HorizontalWrapMode.Wrap;
                empty.lineSpacing = 1.6f;
                SetRect(empty.rectTransform, 0, 1, 1, 1, 0, 0, 0, 100, 0, -76);
                return;
            }

            Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            var listContent = CreateBorderlessScroll(col2, "SkillScroll", 58f, 24f, out var skillScroll);
            for (int i = 0; i < skills.Count; i++)
            {
                int rowIdx = i;
                var sk = skills[i];
                bool sel = i == _selectedSkillIdx;
                bool fieldUsable = SaveSystem.CanCastFieldMagic(sk);
                bool enoughMp = caster != null && caster.CurrentHp > 0 && caster.CurrentMp >= Math.Max(0, sk.MpCost);
                int capturedSkillId = sk.Id;

                Action quickCast = () =>
                {
                    if (!fieldUsable)
                    {
                        SetToast($"【{sk.Name}】仅可在战斗中施展", false);
                        HD2DAudioManager.Instance?.PlayUiCancel();
                        return;
                    }
                    int autoTarget = FindBestFieldMagicTargetIndex(sk);
                    CastFieldMagicAndRefresh(capturedSkillId, autoTarget);
                };
                _currentRightActions.Add(quickCast);

                var rowGo = new GameObject($"Skill_{sk.Id}");
                rowGo.transform.SetParent(listContent, false);
                rowGo.AddComponent<LayoutElement>().preferredHeight = 58f;
                var hit = rowGo.AddComponent<Image>();
                hit.color = sel ? new Color(0.16f, 0.13f, 0.06f, 0.58f) : new Color(0f, 0f, 0f, 0.004f);

                var btn = rowGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (_selectedSkillIdx != rowIdx)
                    {
                        _selectedSkillIdx = rowIdx;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        Refresh();
                    }
                    else if (fieldUsable && sk.ResolveTargetScope() == "AllAllies")
                    {
                        quickCast();
                    }
                });
                AttachHover(rowGo, () =>
                {
                    if (_selectedSkillIdx != rowIdx) { _selectedSkillIdx = rowIdx; Refresh(); }
                });

                if (sel)
                {
                    var st = new GameObject("Star4").AddComponent<Image>();
                    st.transform.SetParent(rowGo.transform, false);
                    st.sprite = JRPGUiArt.BattleCursorStar4;
                    st.raycastTarget = false;
                    SetRect(st.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 16, 16, 0, 0);

                    var ul = new GameObject("Rule").AddComponent<Image>();
                    ul.transform.SetParent(rowGo.transform, false);
                    ul.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    ul.raycastTarget = false;
                    SetRect(ul.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.5f, 0, 0);
                }

                Color nameCol = !fieldUsable
                    ? (sel ? IvoryIdle : IvoryMuted)
                    : (enoughMp ? (sel ? IvoryBright : IvoryIdle) : IvoryMuted);
                var nm = MakeText("Nm", rowGo.transform, sk.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, nameCol, sel, bestFit: true, minBestFit: 19);
                AddShadow(nm.gameObject);
                SetRect(nm.rectTransform, 0, 0, 1, 1, 28, -320, 0, 0, 0, 0);

                string badgeStr = FormatSkillScopeBadge(sk, fieldUsable);
                Color badgeCol = fieldUsable
                    ? (sk.ResolveEffectKind() == "Revive" ? GoldFocus : JadeUp)
                    : IvoryMuted;
                var badge = MakeText("Tag", rowGo.transform, badgeStr, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, badgeCol, false);
                AddShadow(badge.gameObject);
                SetRect(badge.rectTransform, 1, 0, 1, 1, -306, 0, 186, 0, 0, 0);

                var mpTxt = MakeText("MPV", rowGo.transform, $"MP {Math.Max(0, sk.MpCost)}", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleRight,
                    enoughMp ? MpCerulean : RoseDown, true, fontOverride: cinzel);
                AddShadow(mpTxt.gameObject);
                SetRect(mpTxt.rectTransform, 1, 0, 1, 1, -110, 0, 96, 0, 0, 0);
            }

            ApplyPendingScroll(skillScroll, _selectedSkillIdx, skills.Count);

            CreateVerticalRule(_bodyRoot, 1180f);

            // Column 3: Skill Details + Interactive Target Picker / Cast CTA
            var col3 = CreateColumn(_bodyRoot, "ColSkillCast", 1212f, 556f);
            var selectedSkill = skills[_selectedSkillIdx];
            bool canFieldCast = SaveSystem.CanCastFieldMagic(selectedSkill);
            string skKind = selectedSkill.ResolveEffectKind();
            string skScope = selectedSkill.ResolveTargetScope();
            bool isAllAllies = skScope == "AllAllies";
            bool isRevive = skKind == "Revive" || skScope == "DeadAlly";
            int mpNeed = Math.Max(0, selectedSkill.MpCost);
            bool casterReady = caster != null && caster.CurrentHp > 0 && caster.CurrentMp >= mpNeed;

            BuildColumnHeader(col3, canFieldCast ? "战外施放魔法" : "技能详情",
                caster != null ? $"{caster.Name} 魔力 {caster.CurrentMp} / {caster.MaxMp}" : "");

            // Detail Header
            var detailTitle = MakeText("SkTitle", col3, selectedSkill.Name, JRPGUiArt.FontTitle, TextAnchor.MiddleLeft,
                canFieldCast ? GoldFocus : IvoryBright, true);
            AddShadow(detailTitle.gameObject);
            SetRect(detailTitle.rectTransform, 0, 1, 1, 1, 0, -140, 0, 40, 0, -68);

            var detailMp = MakeText("MPV", col3, $"MP {mpNeed}", JRPGUiArt.FontNumeral, TextAnchor.MiddleRight,
                casterReady ? MpCerulean : RoseDown, true, fontOverride: cinzel);
            AddShadow(detailMp.gameObject);
            SetRect(detailMp.rectTransform, 1, 1, 1, 1, -132, 0, 132, 36, 0, -70);

            var detailDesc = MakeText("SkDesc", col3, DescribeSkillEffect(selectedSkill, canFieldCast), JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryBright, false);
            detailDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            detailDesc.lineSpacing = 1.55f;
            AddShadow(detailDesc.gameObject);
            SetRect(detailDesc.rectTransform, 0, 1, 1, 1, 0, 0, 0, 96, 0, -118);

            var midRule = new GameObject("MidRule").AddComponent<Image>();
            midRule.transform.SetParent(col3, false);
            midRule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            midRule.color = new Color(1f, 1f, 1f, 0.34f);
            midRule.raycastTarget = false;
            SetRect(midRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.4f, 0, -220);

            if (!canFieldCast)
            {
                var notice = MakeText("BattleOnlyNote", col3, "◆  仅限战斗中使用",
                    JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryMuted, false);
                SetRect(notice.rectTransform, 0, 1, 1, 1, 0, 0, 0, 36, 0, -242);
                return;
            }

            string targetHdrText = isAllAllies ? "作用对象" : "选择施放目标";
            var tHdr = MakeText("TargetHdr", col3, targetHdrText, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
            SetRect(tHdr.rectTransform, 0, 1, 1, 1, 0, 0, 0, 28, 0, -238);

            int capturedIdForTarget = selectedSkill.Id;
            for (int ti = 0; ti < _state.Party.Count; ti++)
            {
                int targetIdx = ti;
                var m = _state.Party[ti];
                m.RecalculateEffectiveStats(_db.Items);
                bool dead = m.CurrentHp <= 0;
                bool fullHp = m.CurrentHp >= m.MaxHp;
                bool eligible = casterReady && (isRevive ? dead : (!dead && !fullHp));
                float rowY = -(278f + ti * 102f);

                var tRow = new GameObject($"MagicTarget_{ti}");
                tRow.transform.SetParent(col3, false);
                var tBg = tRow.AddComponent<Image>();
                tBg.color = eligible ? new Color(0.10f, 0.16f, 0.14f, 0.56f) : new Color(0.08f, 0.09f, 0.13f, 0.34f);
                SetRect(tBg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 88, 0, rowY);

                if (!isAllAllies)
                {
                    var tBtn = tRow.AddComponent<Button>();
                    tBtn.transition = Selectable.Transition.None;
                    tBtn.onClick.AddListener(() => CastFieldMagicAndRefresh(capturedIdForTarget, targetIdx));
                }

                var tSep = new GameObject("Sep").AddComponent<Image>();
                tSep.transform.SetParent(tRow.transform, false);
                tSep.sprite = JRPGUiArt.BattleHairlineFadeRight;
                tSep.color = eligible ? new Color(0.45f, 0.92f, 0.72f, 0.50f) : new Color(1f, 1f, 1f, 0.18f);
                tSep.raycastTarget = false;
                SetRect(tSep.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.3f, 0, 0);

                var tNm = MakeText("TNm", tRow.transform, m.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft,
                    dead ? RoseDown : (eligible ? IvoryBright : IvoryIdle), true);
                AddShadow(tNm.gameObject);
                SetRect(tNm.rectTransform, 0, 1, 0, 1, 16, 0, 170, 34, 0, -10);

                string statusLabel;
                Color statusCol;
                if (isRevive)
                {
                    statusLabel = dead ? (casterReady ? "◆ 点击复活" : "法力不足") : "状态正常";
                    statusCol = dead ? (casterReady ? GoldFocus : RoseDown) : IvoryMuted;
                }
                else
                {
                    statusLabel = dead ? "已倒下" : (fullHp ? "体力已满" : (isAllAllies ? "可回复" : (casterReady ? "◆ 点击治疗" : "法力不足")));
                    statusCol = dead ? RoseDown : (fullHp ? IvoryMuted : (casterReady ? JadeUp : RoseDown));
                }
                var tSt = MakeText("TSt", tRow.transform, statusLabel, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, statusCol, false);
                AddShadow(tSt.gameObject);
                SetRect(tSt.rectTransform, 1, 1, 1, 1, -210, 0, 196, 32, 0, -11);

                float hpR = m.MaxHp > 0 ? Mathf.Clamp01((float)m.CurrentHp / m.MaxHp) : 0f;
                BuildThinStatBar(tRow.transform, 16f, -50f, "HP", $"{m.CurrentHp} / {m.MaxHp}", hpR, dead || hpR < 0.28f ? HpLowRed : HpAmber, showCap: true, rightMargin: -16f);
            }

            if (isAllAllies)
            {
                bool anyNeed = _state.Party.Any(p => p.CurrentHp > 0 && p.CurrentHp < p.MaxHp);
                bool canCastNow = casterReady && anyNeed;
                string ctaTxt = !casterReady
                    ? (caster != null && caster.CurrentHp <= 0 ? "施法者已倒下" : $"法力不足（需 {mpNeed} MP）")
                    : (anyNeed ? $"对全体施放【{selectedSkill.Name}】" : "全体存活队友体力均已满");
                BuildEditorialPrimaryCta(col3, ctaTxt, "回车", canCastNow, () => CastFieldMagicAndRefresh(capturedIdForTarget, 0), 48f);
            }
        }

        private int FindBestFieldMagicTargetIndex(ItemDef skill)
        {
            if (_state?.Party == null || _state.Party.Count == 0) return 0;
            bool isRevive = skill.ResolveEffectKind() == "Revive" || skill.ResolveTargetScope() == "DeadAlly";
            if (isRevive)
            {
                for (int i = 0; i < _state.Party.Count; i++)
                    if (_state.Party[i].CurrentHp <= 0) return i;
                return 0;
            }
            int bestIdx = 0;
            float lowestRatio = 2f;
            for (int i = 0; i < _state.Party.Count; i++)
            {
                var p = _state.Party[i];
                if (p.CurrentHp <= 0 || p.CurrentHp >= p.MaxHp) continue;
                float r = p.MaxHp > 0 ? (float)p.CurrentHp / p.MaxHp : 1f;
                if (r < lowestRatio)
                {
                    lowestRatio = r;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void CastFieldMagicAndRefresh(int skillId, int targetIndex)
        {
            bool ok = SaveSystem.TryCastFieldMagic(_state, _db, _selectedHeroIdx, skillId, targetIndex, out string msg);
            SetToast(msg, ok);
            if (ok)
            {
                HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal");
                OnStateChanged?.Invoke();
            }
            else
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
            }
            Refresh();
        }

        private static string FormatSkillScopeBadge(ItemDef sk, bool fieldUsable)
        {
            if (!fieldUsable) return "仅限战斗";
            string kind = sk.ResolveEffectKind();
            string scope = sk.ResolveTargetScope();
            if (kind == "Revive" || scope == "DeadAlly") return "战外 · 单体复活";
            return scope == "AllAllies" ? "战外 · 全体回复" : "战外 · 单体治疗";
        }

        private static string DescribeSkillEffect(ItemDef sk, bool fieldUsable)
        {
            if (sk == null) return "";
            string kind = sk.ResolveEffectKind();
            string scope = sk.ResolveTargetScope();
            int pow = Math.Abs(sk.Power);
            if (kind == "Revive" || scope == "DeadAlly")
                return $"单体复活  ·  恢复 {Math.Max(1, pow)} HP";
            if (kind == "Heal")
                return scope == "AllAllies"
                    ? $"全体回复  ·  约 {Math.Max(1, pow)} HP"
                    : $"单体回复  ·  约 {Math.Max(1, pow)} HP";
            if (kind == "BuffAtk")
                return $"攻击 +{Math.Max(1, sk.BuffFlatBonus)}  ·  {Math.Max(1, sk.BuffTurns)} 回合";
            if (kind == "BuffDef")
                return scope == "AllAllies"
                    ? $"全队防御 +{Math.Max(1, sk.BuffFlatBonus)}  ·  {Math.Max(1, sk.BuffTurns)} 回合"
                    : $"单体防御 +{Math.Max(1, sk.BuffFlatBonus)}  ·  {Math.Max(1, sk.BuffTurns)} 回合";
            string area = scope == "AllEnemies" ? "敌方全体" : "敌方单体";
            return $"{area}  ·  威力 {pow}";
        }

        // =====================================================================
        // TAB 2: 背包与道具
        // =====================================================================
        private void RenderInventoryTab()
        {
            var col1 = CreateColumn(_bodyRoot, "ColTargetParty", 0f, 392f);
            BuildColumnHeader(col1, "选择使用目标", $"{_state.Party.Count} 名同伴");
            BuildPartyMemberList(col1, 56f);

            CreateVerticalRule(_bodyRoot, 424f);

            // Column 2: Consumables
            var col2 = CreateColumn(_bodyRoot, "ColConsumables", 456f, 700f);
            var consumables = _state.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                .Where(x => x.item != null && x.item.IsBattleConsumable)
                .OrderBy(x => x.item.Id)
                .ToList();
            if (_selectedConsumableIdx >= consumables.Count) _selectedConsumableIdx = Math.Max(0, consumables.Count - 1);

            BuildColumnHeader(col2, "回复与消耗道具", $"共 {consumables.Count} 种");
            var targetHero = _state.Party.Count > 0 ? _state.Party[_selectedHeroIdx] : null;

            if (consumables.Count == 0)
            {
                var empty = MakeText("EmptyCons", col2, "背包中暂无可用的回复道具，可前往城镇道具铺购置。", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryMuted, false);
                empty.horizontalOverflow = HorizontalWrapMode.Wrap;
                SetRect(empty.rectTransform, 0, 1, 1, 1, 0, 0, 0, 80, 0, -76);
            }
            else
            {
                var listContent = CreateBorderlessScroll(col2, "ConsScroll", 58f, 118f, out var consScroll);
                for (int i = 0; i < consumables.Count; i++)
                {
                    int rowIdx = i;
                    var c = consumables[i];
                    bool sel = i == _selectedConsumableIdx;
                    int capturedId = c.item.Id;

                    Action doUse = () =>
                    {
                        bool ok = SaveSystem.TryUseFieldConsumable(_state, _db, capturedId, _selectedHeroIdx, out string msg);
                        SetToast(msg, ok);
                        if (ok) { HD2DAudioManager.Instance?.PlaySfx("Play_SFX_Magic_Heal"); OnStateChanged?.Invoke(); }
                        else HD2DAudioManager.Instance?.PlayUiCancel();
                        Refresh();
                    };
                    _currentRightActions.Add(doUse);

                    var rowGo = new GameObject($"Cons_{i}");
                    rowGo.transform.SetParent(listContent, false);
                    rowGo.AddComponent<LayoutElement>().preferredHeight = 58f;
                    var hit = rowGo.AddComponent<Image>();
                    hit.color = sel ? new Color(0.16f, 0.13f, 0.06f, 0.58f) : new Color(0f, 0f, 0f, 0.004f);

                    var btn = rowGo.AddComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() =>
                    {
                        if (_selectedConsumableIdx != rowIdx)
                        {
                            _selectedConsumableIdx = rowIdx;
                            HD2DAudioManager.Instance?.PlayUiCursor();
                            Refresh();
                        }
                        else
                        {
                            doUse();
                        }
                    });
                    AttachHover(rowGo, () =>
                    {
                        if (_selectedConsumableIdx != rowIdx) { _selectedConsumableIdx = rowIdx; Refresh(); }
                    });

                    if (sel)
                    {
                        var st = new GameObject("Star4").AddComponent<Image>();
                        st.transform.SetParent(rowGo.transform, false);
                        st.sprite = JRPGUiArt.BattleCursorStar4;
                        st.raycastTarget = false;
                        SetRect(st.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 16, 16, 0, 0);

                        var r = new GameObject("Rule").AddComponent<Image>();
                        r.transform.SetParent(rowGo.transform, false);
                        r.sprite = JRPGUiArt.BattleHairlineFadeRight;
                        r.raycastTarget = false;
                        SetRect(r.rectTransform, 0, 0, 1, 0, 28, -8, 0, 1.5f, 2, 0);
                    }

                    var nm = MakeText("Nm", rowGo.transform, c.item.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, sel ? IvoryBright : IvoryIdle, sel);
                    AddShadow(nm.gameObject);
                    SetRect(nm.rectTransform, 0, 0, 1, 1, 30, -290, 0, 0, 0, 0);

                    var eff = MakeText("Eff", rowGo.transform, DescribeConsumable(c.item), JRPGUiArt.FontLabel, TextAnchor.MiddleRight, JadeUp, false);
                    AddShadow(eff.gameObject);
                    SetRect(eff.rectTransform, 1, 0, 1, 1, -280, 0, 190, 0, 0, 0);

                    var qt = MakeText("Qt", rowGo.transform, $"×{c.count}", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldFocus, false);
                    AddShadow(qt.gameObject);
                    SetRect(qt.rectTransform, 1, 0, 1, 1, -82, 0, 74, 0, 0, 0);
                }
                ApplyPendingScroll(consScroll, _selectedConsumableIdx, consumables.Count);

                var selItem = consumables[_selectedConsumableIdx].item;
                BuildEditorialPrimaryCta(col2, $"对【{targetHero?.Name ?? "队友"}】使用 {selItem.Name}", "回车", true, () =>
                {
                    if (_selectedConsumableIdx >= 0 && _selectedConsumableIdx < _currentRightActions.Count)
                        _currentRightActions[_selectedConsumableIdx]?.Invoke();
                }, 14f);
            }

            CreateVerticalRule(_bodyRoot, 1188f);

            // Column 3: Key Items
            var col3 = CreateColumn(_bodyRoot, "ColKeyItems", 1220f, 548f);
            var keyItems = _state.Inventory
                .Where(kv => kv.Value > 0)
                .Select(kv => (item: _db.GetItem(kv.Key), count: kv.Value))
                .Where(x => x.item != null && !x.item.IsEquipment && !x.item.IsBattleConsumable)
                .OrderBy(x => x.item.Id)
                .ToList();
            BuildColumnHeader(col3, "剧情关键物品", $"持有 {keyItems.Count} 件");

            if (keyItems.Count == 0)
            {
                var emptyK = MakeText("EmptyKey", col3, "尚未获得剧情关键物品。", JRPGUiArt.FontLabel, TextAnchor.UpperLeft, IvoryMuted, false);
                SetRect(emptyK.rectTransform, 0, 1, 1, 1, 0, 0, 0, 48, 0, -76);
            }
            else
            {
                var kContent = CreateBorderlessScroll(col3, "KeyScroll", 58f, 20f);
                foreach (var k in keyItems)
                {
                    var row = new GameObject($"Key_{k.item.Id}");
                    row.transform.SetParent(kContent, false);
                    row.AddComponent<LayoutElement>().preferredHeight = 48f;

                    var dia = new GameObject("Dia").AddComponent<Image>();
                    dia.transform.SetParent(row.transform, false);
                    dia.sprite = JRPGUiArt.BattleHairlineDiamond;
                    dia.color = GoldFocus;
                    dia.raycastTarget = false;
                    SetRect(dia.rectTransform, 0, 0.5f, 0, 0.5f, 4, 0, 7, 7, 0, 0);

                    var nm = MakeText("Nm", row.transform, k.item.Name, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryBright, false);
                    AddShadow(nm.gameObject);
                    SetRect(nm.rectTransform, 0, 0, 1, 1, 22, -70, 0, 0, 0, 0);

                    var qt = MakeText("Qt", row.transform, $"×{k.count}", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldSub, false);
                    SetRect(qt.rectTransform, 1, 0, 1, 1, -66, 0, 62, 0, 0, 0);
                }
            }
        }

        // =====================================================================
        // TAB 2: 宝石与指引
        // =====================================================================
        private void RenderGemsAndGuideTab()
        {
            var guide = QuestGuideResolver.Resolve(_state, _db);

            var col1 = CreateColumn(_bodyRoot, "ColGuide", 0f, 840f);
            BuildColumnHeader(col1, "当前冒险指引", guide.ChapterTitle);

            BuildGuideBlock(col1, -76f, "当前主线目标", guide.Objective, GoldFocus, JRPGUiArt.FontBody);
            BuildGuideBlock(col1, -182f, "冒险线索提示", guide.Hint, IvoryBright, JRPGUiArt.FontLabel);

            string locStr = _scene != null ? RainbowUIManager.SanitizeDisplayLocation(_scene.Name) : "彩虹城堡";
            BuildGuideBlock(col1, -338f, "当前所在地域", $"{locStr}   ·   持有银币 {_state.Gold:N0}", IvoryIdle, JRPGUiArt.FontLabel);

            CreateVerticalRule(_bodyRoot, 884f);

            var col2 = CreateColumn(_bodyRoot, "ColGems", 928f, 840f);
            int got = CountRecoveredGems();
            BuildColumnHeader(col2, "七彩宝石收集进度", $"已找回 {got} / 7 颗");

            for (int i = 0; i < SevenGems.Length; i++)
            {
                var g = SevenGems[i];
                bool inBag = _state.GetItemCount(g.id) > 0;
                bool placed = IsGemPlacedAtAltar(g.id);
                bool has = inBag || placed;
                float y = -(74f + i * 74f);

                var row = new GameObject($"Gem_{g.id}");
                row.transform.SetParent(col2, false);
                var bg = row.AddComponent<Image>();
                bg.color = has ? new Color(g.gemColor.r * 0.22f, g.gemColor.g * 0.22f, g.gemColor.b * 0.22f, 0.52f) : new Color(0f, 0f, 0f, 0.004f);
                SetRect(bg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 60, 0, y);

                var dia = new GameObject("GemDia").AddComponent<Image>();
                dia.transform.SetParent(row.transform, false);
                dia.sprite = JRPGUiArt.BattleHairlineDiamond;
                dia.color = has ? g.gemColor : new Color(0.55f, 0.56f, 0.62f, 0.36f);
                dia.raycastTarget = false;
                SetRect(dia.rectTransform, 0, 0.5f, 0, 0.5f, 12, 0, 16, 16, 0, 0);

                var nm = MakeText("GemNm", row.transform, g.name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, has ? IvoryBright : IvoryMuted, has);
                AddShadow(nm.gameObject);
                SetRect(nm.rectTransform, 0, 0, 1, 1, 46, -180, 0, 0, 0, 0);

                string gemStatus = placed ? "◆ 已归位神坛" : (inBag ? "◆ 已找回" : "尚未寻得");
                var st = MakeText("GemSt", row.transform, gemStatus, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, has ? g.gemColor : IvoryMuted, false);
                AddShadow(st.gameObject);
                SetRect(st.rectTransform, 1, 0, 1, 1, -196, 0, 184, 0, 0, 0);

                var sep = new GameObject("Sep").AddComponent<Image>();
                sep.transform.SetParent(row.transform, false);
                sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
                sep.color = new Color(1f, 1f, 1f, has ? 0.42f : 0.16f);
                sep.raycastTarget = false;
                SetRect(sep.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.2f, 0, 0);
            }
        }

        // =====================================================================
        // TAB 4: 存档与系统 (Save Slots + Independent Harken Volumes + Display + Controls Guide)
        // =====================================================================
        private void RenderSaveAndSystemTab()
        {
            bool canSaveHere = _scene == null || _scene.CanSave;

            var col1 = CreateColumn(_bodyRoot, "ColSaveSlots", 0f, 880f);
            BuildColumnHeader(col1, "冒险存档", canSaveHere ? "" : "过场暂不可存档");

            var slots = SaveSystem.ListSlots(_saveDir);
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                int slotIdx = s.SlotIndex;
                float y = -(74f + i * 116f);

                var row = new GameObject($"SaveSlot_{slotIdx}");
                row.transform.SetParent(col1, false);
                var bg = row.AddComponent<Image>();
                bg.color = s.Exists ? new Color(0.11f, 0.10f, 0.07f, 0.34f) : new Color(0f, 0f, 0f, 0.004f);
                SetRect(bg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 98, 0, y);

                string tag = slotIdx == SaveSystem.AutoSaveSlot ? "自动存档" : $"存档 {slotIdx}";
                var tagTxt = MakeText("Tag", row.transform, tag, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldFocus, s.Exists);
                AddShadow(tagTxt.gameObject);
                SetRect(tagTxt.rectTransform, 0, 1, 0, 1, 8, 0, 118, 32, 0, s.Exists ? -14 : -33);

                string mainLine = s.Exists
                    ? $"{RainbowUIManager.SanitizeDisplayLocation(s.SceneName)}  ·  {s.LeadName} Lv.{s.LeadLevel}（{s.PartyCount}人）"
                    : "空";
                var mainTxt = MakeText("Info", row.transform, mainLine, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, s.Exists ? IvoryBright : IvoryMuted, s.Exists, bestFit: true, minBestFit: 19);
                AddShadow(mainTxt.gameObject);
                SetRect(mainTxt.rectTransform, 0, 1, 1, 1, 134, -270, 0, 34, 0, s.Exists ? -14 : -32);

                if (s.Exists)
                {
                    string subLine = $"银币 {s.Gold:N0}   ·   {RainbowTitleOverlay.FormatCompactSaveTime(s.SavedAtUtc)}";
                    var subTxt = MakeText("Sub", row.transform, subLine, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.93f, 0.91f, 0.86f, 0.92f), false);
                    AddShadow(subTxt.gameObject);
                    SetRect(subTxt.rectTransform, 0, 0, 1, 0, 134, -270, 0, 28, 14, 0);
                }

                if (slotIdx > 0)
                {
                    BuildInlineEditorialBtn(row.transform, "保存", -138f, 112f, canSaveHere, isAccent: true, () =>
                    {
                        if (!canSaveHere) { SetToast("当前场景不允许存档", false); return; }
                        HD2DAudioManager.Instance?.PlaySaveChime();
                        OnSaveSlotRequested?.Invoke(slotIdx);
                        SetToast($"已保存到【存档 {slotIdx}】", true);
                        Refresh();
                    });
                }

                BuildInlineEditorialBtn(row.transform, "读取", -12f, 112f, s.Exists, isAccent: false, () =>
                {
                    if (!s.Exists) return;
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    Close();
                    OnLoadSlotRequested?.Invoke(slotIdx);
                });

                var sep = new GameObject("Sep").AddComponent<Image>();
                sep.transform.SetParent(row.transform, false);
                sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
                sep.color = new Color(1f, 1f, 1f, 0.28f);
                sep.raycastTarget = false;
                SetRect(sep.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.2f, 0, 0);
            }

            CreateVerticalRule(_bodyRoot, 916f);

            var col2 = CreateColumn(_bodyRoot, "ColSystem", 952f, 816f);
            if (_showControlsGuideInSystem)
            {
                RenderSystemControlsGuide(col2);
                return;
            }

            BuildColumnHeader(col2, "系统与画面设置", "");

            float yRow = -70f;
            const float rowStep = 74f;

            bool hd = HD2DSpriteSource.UseHDAssets;
            BuildSystemActionRow(col2, yRow, "画面风格", hd ? "高清重制" : "经典复古像素", "F8", () =>
            {
                HD2DSpriteSource.ToggleAssetMode();
                HD2DAudioManager.Instance?.PlayUiConfirm();
                Refresh();
            });
            yRow -= rowStep;

            var audio = HD2DAudioManager.Instance;
            bool muted = audio != null && audio.IsMuted;
            float masterVol = audio != null ? audio.MasterVolume : 0.85f;
            float bgmVol = audio != null ? audio.BgmVolume : 0.85f;
            float sfxVol = audio != null ? audio.SfxVolume : 0.90f;

            BuildVolumeStepperRow(col2, yRow, "总音量", muted ? 0f : masterVol, muted ? "已静音" : null, "F9",
                onSetVolume: v => { if (audio != null) { if (audio.IsMuted && v > 0f) audio.SetMuted(false); audio.SetMasterVolume(v); audio.PlayUiCursor(); OnStateChanged?.Invoke(); Refresh(); } },
                onToggleKey: () => { audio?.ToggleMute(); OnStateChanged?.Invoke(); Refresh(); });
            yRow -= rowStep;

            BuildVolumeStepperRow(col2, yRow, "背景音乐", bgmVol, null, null,
                onSetVolume: v => { if (audio != null) { audio.SetBgmVolume(v); audio.PlayUiCursor(); Refresh(); } });
            yRow -= rowStep;

            BuildVolumeStepperRow(col2, yRow, "游戏音效", sfxVol, null, null,
                onSetVolume: v => { if (audio != null) { audio.SetSfxVolume(v); audio.PlayUiCursor(); Refresh(); } });
            yRow -= rowStep;

            if (RainbowDisplaySettings.IsDesktopDisplaySupported)
            {
                BuildSystemActionRow(col2, yRow, "显示模式", RainbowDisplaySettings.CurrentDisplayLabel, null, () =>
                {
                    string next = RainbowDisplaySettings.CycleDisplayPreset(1);
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    SetToast($"显示模式已切换为【{next}】", true);
                    Refresh();
                });
                yRow -= rowStep;
            }

            BuildSystemActionRow(col2, yRow, "操作指南", "键鼠 · 手柄 · 触屏", null, () =>
            {
                _showControlsGuideInSystem = true;
                HD2DAudioManager.Instance?.PlayUiConfirm();
                Refresh();
            });

            BuildEditorialPrimaryCta(col2, "返回标题画面", "", true, () =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                Close();
                OnReturnToTitleRequested?.Invoke();
            }, 240f, dangerTint: true);
        }

        private void RenderSystemControlsGuide(Transform col)
        {
            BuildColumnHeader(col, "操作指南", "");

            string[] platforms = { "键鼠", "手柄", "触屏" };
            for (int i = 0; i < platforms.Length; i++)
            {
                int capIdx = i;
                bool active = _controlsGuidePlatform == i;
                var pill = new GameObject($"SysPlat_{i}");
                pill.transform.SetParent(col, false);
                var bg = pill.AddComponent<Image>();
                bg.color = active ? new Color(0.24f, 0.19f, 0.09f, 0.72f) : new Color(0.08f, 0.10f, 0.15f, 0.44f);
                SetRect(bg.rectTransform, 0, 1, 0, 1, i * 116f, 0, 104, 36, 0, -68f);

                var btn = pill.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (_controlsGuidePlatform != capIdx)
                    {
                        _controlsGuidePlatform = capIdx;
                        HD2DAudioManager.Instance?.PlayUiCursor();
                        Refresh();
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
            if (_controlsGuidePlatform == 0)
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
            else if (_controlsGuidePlatform == 1)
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

            var cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            const float startY = -126f;
            const float rowH = 66f;
            const float colW = 396f;
            for (int i = 0; i < bindings.Length; i++)
            {
                int c = i % 2;
                int r = i / 2;
                var b = bindings[i];

                var cell = new GameObject($"SysBind_{i}");
                cell.transform.SetParent(col, false);
                var bg = cell.AddComponent<Image>();
                bg.color = new Color(0.10f, 0.11f, 0.16f, 0.46f);
                bg.raycastTarget = false;
                SetRect(bg.rectTransform, 0, 1, 0, 1, c * (colW + 20f), 0, colW, 54, 0, startY - r * rowH);

                var capGo = new GameObject("KeyCap");
                capGo.transform.SetParent(cell.transform, false);
                var capImg = capGo.AddComponent<Image>();
                capImg.sprite = JRPGUiArt.BattleKeyMicroOutline;
                capImg.type = Image.Type.Sliced;
                capImg.color = new Color(0.95f, 0.86f, 0.62f, 0.90f);
                capImg.raycastTarget = false;
                SetRect(capImg.rectTransform, 0, 0.5f, 0, 0.5f, 14, 0, 98, 30, 0, 0);

                var capTxt = MakeText("CapTxt", capGo.transform, b.keycap,
                    b.ascii ? JRPGUiArt.FontNumeralSmall : JRPGUiArt.FontLabel,
                    TextAnchor.MiddleCenter, GoldFocus, b.ascii,
                    fontOverride: b.ascii ? cinzel : null);
                StretchFull(capTxt.rectTransform, 2, 2, 0, 0);

                var actTxt = MakeText("Act", cell.transform, b.action, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, false);
                AddShadow(actTxt.gameObject);
                SetRect(actTxt.rectTransform, 0, 0, 1, 1, 126, -12, 0, 0, 0, 0);
            }

            BuildEditorialPrimaryCta(col, "返回设置", "", true, () =>
            {
                _showControlsGuideInSystem = false;
                HD2DAudioManager.Instance?.PlayUiCancel();
                Refresh();
            }, 180f);
        }

        private void BuildVolumeStepperRow(
            Transform parent,
            float topY,
            string title,
            float volume01,
            string overrideBadge,
            string keyHint,
            Action<float> onSetVolume,
            Action onToggleKey = null)
        {
            var go = new GameObject($"VolRow_{title}");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.10f, 0.06f, 0.36f);
            SetRect(bg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 62, 0, topY);

            var rule = new GameObject("Rule").AddComponent<Image>();
            rule.transform.SetParent(go.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.color = new Color(1f, 1f, 1f, 0.42f);
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.3f, 0, 0);

            var t = MakeText("T", go.transform, title, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, false);
            AddShadow(t.gameObject);
            SetRect(t.rectTransform, 0, 0, 0, 1, 16, 0, 176, 0, 0, 0);

            // Interactive scrub track: click anywhere on the gold bar to jump straight to that volume
            var trackHit = new GameObject("VolTrackHit").AddComponent<Image>();
            trackHit.transform.SetParent(go.transform, false);
            trackHit.color = new Color(0f, 0f, 0f, 0.004f);
            SetRect(trackHit.rectTransform, 0, 0.5f, 1, 0.5f, 206, -292, 0, 30, -15f, 0);

            var trackBg = new GameObject("VolTrack").AddComponent<Image>();
            trackBg.transform.SetParent(trackHit.transform, false);
            trackBg.color = new Color(0.08f, 0.10f, 0.15f, 0.90f);
            trackBg.raycastTarget = false;
            SetRect(trackBg.rectTransform, 0, 0.5f, 1, 0.5f, 0, 0, 0, 7, -3.5f, 0);

            var fill = new GameObject("VolFill").AddComponent<Image>();
            fill.transform.SetParent(trackBg.transform, false);
            fill.color = string.IsNullOrEmpty(overrideBadge) ? GoldFocus : RoseDown;
            fill.raycastTarget = false;
            float clamped = Mathf.Clamp01(volume01);
            var fillRt = fill.rectTransform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(clamped, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;

            var thumb = new GameObject("VolThumb").AddComponent<Image>();
            thumb.transform.SetParent(trackBg.transform, false);
            thumb.sprite = JRPGUiArt.BattleHairlineDiamond;
            thumb.color = string.IsNullOrEmpty(overrideBadge) ? IvoryBright : RoseDown;
            thumb.raycastTarget = false;
            SetRect(thumb.rectTransform, clamped, 0.5f, clamped, 0.5f, 0, 0, 13, 13, 0, 0);
            thumb.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            var trackRt = trackHit.rectTransform;
            var trigger = trackHit.gameObject.AddComponent<EventTrigger>();
            var pd = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            pd.callback.AddListener(bed =>
            {
                if (onSetVolume == null || !(bed is PointerEventData ped)) return;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(trackRt, ped.position, ped.pressEventCamera, out Vector2 lp))
                {
                    float w = Mathf.Max(1f, trackRt.rect.width);
                    float u = Mathf.Clamp01((lp.x - trackRt.rect.xMin) / w);
                    onSetVolume(Mathf.Round(u * 20f) / 20f);
                }
            });
            trigger.triggers.Add(pd);

            // Interactive Minus / Value / Plus cluster
            BuildInlineEditorialBtn(go.transform, "－", -222f, 52f, true, isAccent: false,
                () => onSetVolume?.Invoke(Mathf.Clamp01(Mathf.Round((clamped - 0.1f) * 10f) / 10f)));

            bool isMutedBadge = !string.IsNullOrEmpty(overrideBadge);
            string pctLabel = isMutedBadge ? overrideBadge : $"{Mathf.RoundToInt(clamped * 100f)}%";
            var valTxt = MakeText("VolPct", go.transform, pctLabel, isMutedBadge ? JRPGUiArt.FontLabel : JRPGUiArt.FontNumeral, TextAnchor.MiddleCenter,
                isMutedBadge ? RoseDown : GoldFocus, !isMutedBadge, fontOverride: isMutedBadge ? null : JRPGUiArt.CinzelFont);
            AddShadow(valTxt.gameObject);
            SetRect(valTxt.rectTransform, 1, 0, 1, 1, -214, 0, 82, 0, 0, 0);

            BuildInlineEditorialBtn(go.transform, "＋", -74f, 52f, true, isAccent: true,
                () => onSetVolume?.Invoke(Mathf.Clamp01(Mathf.Round((clamped + 0.1f) * 10f) / 10f)));

            if (!string.IsNullOrEmpty(keyHint))
            {
                var kBg = new GameObject("Key").AddComponent<Image>();
                kBg.transform.SetParent(go.transform, false);
                kBg.sprite = JRPGUiArt.BattleKeyMicroOutline;
                kBg.type = Image.Type.Sliced;
                SetRect(kBg.rectTransform, 1, 0.5f, 1, 0.5f, -14, 0, 44, 24, 0, 0);
                if (onToggleKey != null)
                {
                    var kBtn = kBg.gameObject.AddComponent<Button>();
                    kBtn.transition = Selectable.Transition.None;
                    kBtn.onClick.AddListener(() => onToggleKey());
                }
                else
                {
                    kBg.raycastTarget = false;
                }
                Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
                var kTxt = MakeText("K", kBg.transform, keyHint, JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: cinzel);
                StretchFull(kTxt.rectTransform, 0, 0, 0, 0);
            }
        }

        // =====================================================================
        // SHARED ARCHITECTURAL BUILDERS
        // =====================================================================
        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowPauseMenuOverlay");
            _root.transform.SetParent(parentCanvas, false);
            StretchFull(_root.AddComponent<RectTransform>(), 0, 0, 0, 0);

            // Full-screen obsidian cinema ink veil (calibrated for Linear URP: deep gallery ink even over bright daylight towns)
            var bg = _root.AddComponent<Image>();
            bg.color = new Color(0.012f, 0.018f, 0.032f, 0.986f);

            var safeGo = new GameObject("MenuSafeRoot");
            safeGo.transform.SetParent(_root.transform, false);
            StretchFull(safeGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // 1. Top Editorial Tab Navigation Bar (x = 76 .. 1844)
            var topNav = new GameObject("TopEditorialNav");
            topNav.transform.SetParent(safeGo.transform, false);
            SetRect(topNav.AddComponent<RectTransform>(), 0, 1, 1, 1, 76, -76, 0, 56, 0, -40);

            // Q keycap hint
            BuildMicroKeycap(topNav.transform, "Q", 0f, 0f, 28f);

            var tabsRow = new GameObject("TabsRow");
            tabsRow.transform.SetParent(topNav.transform, false);
            SetRect(tabsRow.AddComponent<RectTransform>(), 0, 0, 0, 1, 38, 0, 830, 0, 0, 0);
            var tHl = tabsRow.AddComponent<HorizontalLayoutGroup>();
            tHl.spacing = 18;
            tHl.childAlignment = TextAnchor.MiddleLeft;
            tHl.childControlWidth = false;
            tHl.childControlHeight = false;
            tHl.childForceExpandWidth = false;
            tHl.childForceExpandHeight = false;

            _tabHeaders.Clear();
            for (int i = 0; i < TabNames.Length; i++)
            {
                int idx = i;
                var tabGo = new GameObject($"Tab_{i}");
                tabGo.transform.SetParent(tabsRow.transform, false);
                var rt = tabGo.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(150, 52);
                var hit = tabGo.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0.004f);
                var btn = tabGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    _activeTab = idx;
                    _showControlsGuideInSystem = false;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    Refresh();
                });

                var star = new GameObject("Star4").AddComponent<Image>();
                star.transform.SetParent(tabGo.transform, false);
                star.sprite = JRPGUiArt.BattleCursorStar4;
                star.raycastTarget = false;
                SetRect(star.rectTransform, 0, 0.5f, 0, 0.5f, 0, 0, 16, 16, 0, 0);

                var lbl = MakeText("Lbl", tabGo.transform, TabNames[i], JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryIdle, false);
                AddShadow(lbl.gameObject);
                SetRect(lbl.rectTransform, 0, 0, 1, 1, 22, 0, 0, 0, 2, 0);

                var ul = new GameObject("ActiveLine").AddComponent<Image>();
                ul.transform.SetParent(tabGo.transform, false);
                ul.sprite = JRPGUiArt.BattleHairlineFadeRight;
                ul.raycastTarget = false;
                SetRect(ul.rectTransform, 0, 0, 1, 0, 0, 0, 0, 2.2f, 0, 0);

                _tabHeaders.Add(new TabHeaderUi { Star = star, Label = lbl, Underline = ul });
            }

            BuildMicroKeycap(topNav.transform, "E", 872f, 0f, 26f);

            // Top-Right World Context + Explicit High-Clarity Exit Button ("返回游戏 [Esc]")
            var rightMeta = new GameObject("TopRightMeta");
            rightMeta.transform.SetParent(topNav.transform, false);
            SetRect(rightMeta.AddComponent<RectTransform>(), 1, 0, 1, 1, -780, 0, 780, 0, 0, 0);
            var rHl = rightMeta.AddComponent<HorizontalLayoutGroup>();
            rHl.spacing = 18;
            rHl.childAlignment = TextAnchor.MiddleRight;
            rHl.childControlWidth = false;
            rHl.childControlHeight = false;
            rHl.childForceExpandWidth = false;
            rHl.childForceExpandHeight = false;

            _metaLocationText = MakeText("MetaLoc", rightMeta.transform, "彩虹城堡", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, IvoryIdle, false);
            _metaLocationText.rectTransform.sizeDelta = new Vector2(180, 32);
            AddDiamondSep(rightMeta.transform);
            _metaGemsText = MakeText("MetaGems", rightMeta.transform, "七彩宝石 0 / 7", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, IvoryIdle, false);
            _metaGemsText.rectTransform.sizeDelta = new Vector2(138, 32);
            AddDiamondSep(rightMeta.transform);
            _metaGoldText = MakeText("MetaGold", rightMeta.transform, "银币 0", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldFocus, true);
            AddShadow(_metaGoldText.gameObject);
            _metaGoldText.rectTransform.sizeDelta = new Vector2(136, 32);
            AddDiamondSep(rightMeta.transform);

            // Explicit clickable Exit CTA
            var closeGo = new GameObject("BtnCloseMenu");
            closeGo.transform.SetParent(rightMeta.transform, false);
            var cHit = closeGo.AddComponent<Image>();
            cHit.color = new Color(0.16f, 0.13f, 0.06f, 0.64f);
            cHit.rectTransform.sizeDelta = new Vector2(158, 40);
            var cBtn = closeGo.AddComponent<Button>();
            cBtn.transition = Selectable.Transition.None;
            cBtn.onClick.AddListener(() => { HD2DAudioManager.Instance?.PlayUiCancel(); Close(); });
            var cTopRule = new GameObject("TopRule").AddComponent<Image>();
            cTopRule.transform.SetParent(closeGo.transform, false);
            cTopRule.sprite = JRPGUiArt.BattleHairlineCenter;
            cTopRule.color = new Color(1f, 0.92f, 0.68f, 0.80f);
            cTopRule.raycastTarget = false;
            SetRect(cTopRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.4f, 0, 0);
            var cRule = new GameObject("Rule").AddComponent<Image>();
            cRule.transform.SetParent(closeGo.transform, false);
            cRule.sprite = JRPGUiArt.BattleHairlineCenter;
            cRule.color = cTopRule.color;
            cRule.raycastTarget = false;
            SetRect(cRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.4f, 0, 0);
            var cTxt = MakeText("Lbl", closeGo.transform, "返回游戏 [Esc]", JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, false);
            AddShadow(cTxt.gameObject);
            StretchFull(cTxt.rectTransform, 4, 4, 0, 0);

            var topRule = new GameObject("NavFullRule").AddComponent<Image>();
            topRule.transform.SetParent(safeGo.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineCenter;
            topRule.color = new Color(1f, 1f, 1f, 0.62f);
            topRule.raycastTarget = false;
            SetRect(topRule.rectTransform, 0, 1, 1, 1, 76, -76, 0, 1.5f, 0, -100);

            // 2. Dynamic Architectural Column Body (y = 82 .. 952) — Add RectTransform BEFORE caching _bodyRoot!
            var bodyGo = new GameObject("MenuBodyRoot");
            bodyGo.transform.SetParent(safeGo.transform, false);
            var bodyRt = bodyGo.AddComponent<RectTransform>();
            SetRect(bodyRt, 0, 0, 1, 1, 76, -76, 0, 0, 82, -128);
            _bodyRoot = bodyRt;

            // 3. Feedback Toast + Refined Bottom Control Legend (14pt!)
            _toastText = MakeText("MenuToast", safeGo.transform, "", JRPGUiArt.FontLabel, TextAnchor.MiddleRight, JadeUp, false);
            AddShadow(_toastText.gameObject);
            SetRect(_toastText.rectTransform, 1, 0, 1, 0, -76, 0, 740, 28, 26, 0);

            var legend = MakeText("MenuLegend", safeGo.transform,
                "[W/S] 选择条目    [A/D] 切换角色    [Q/E] 切换页签    [回车] 确认操作    [Esc] 返回游戏",
                JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, new Color(0.95f, 0.93f, 0.88f, 0.92f), false);
            AddShadow(legend.gameObject);
            SetRect(legend.rectTransform, 0, 0, 0, 0, 76, 0, 1020, 28, 26, 0);

            _root.SetActive(false);
        }

        private void BuildPartyMemberList(Transform parent, float topOffset)
        {
            for (int i = 0; i < _state.Party.Count; i++)
            {
                int idx = i;
                var m = _state.Party[i];
                m.RecalculateEffectiveStats(_db.Items);
                bool sel = i == _selectedHeroIdx;

                var cardGo = new GameObject($"MenuHero_{i}");
                cardGo.transform.SetParent(parent, false);
                var hit = cardGo.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0.004f);
                SetRect(hit.rectTransform, 0, 1, 1, 1, 0, 0, 0, 148, 0, -(topOffset + i * 164f));

                var btn = cardGo.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    _selectedHeroIdx = idx;
                    HD2DAudioManager.Instance?.PlayUiCursor();
                    Refresh();
                });

                if (sel)
                {
                    var aura = new GameObject("Aura").AddComponent<Image>();
                    aura.transform.SetParent(cardGo.transform, false);
                    aura.sprite = JRPGUiArt.BattleHeroAuraGold;
                    aura.color = new Color(1f, 0.94f, 0.78f, 0.40f);
                    aura.raycastTarget = false;
                    StretchFull(aura.rectTransform, 0, 0, 0, 0);

                    var beam = new GameObject("TopBeam").AddComponent<Image>();
                    beam.transform.SetParent(cardGo.transform, false);
                    beam.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    beam.raycastTarget = false;
                    SetRect(beam.rectTransform, 0, 1, 1, 1, 0, -16, 0, 1.6f, 0, 0);
                }

                BuildHeroPortraitRaw(cardGo.transform, m.ActorId, 4f, 132f, 132f);

                float sx = 142f;
                if (sel)
                {
                    var st = new GameObject("Star4").AddComponent<Image>();
                    st.transform.SetParent(cardGo.transform, false);
                    st.sprite = JRPGUiArt.BattleCursorStar4;
                    st.raycastTarget = false;
                    SetRect(st.rectTransform, 0, 1, 0, 1, sx, 0, 14, 14, 0, -25);
                }

                var nm = MakeText("Nm", cardGo.transform, m.Name, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, sel ? IvoryBright : IvoryIdle, true);
                AddShadow(nm.gameObject);
                SetRect(nm.rectTransform, 0, 1, 1, 1, sel ? sx + 20f : sx, -64, 0, 28, 0, -18);

                Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
                var lv = MakeText("Lv", cardGo.transform, $"Lv.{m.Level}", JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleRight, GoldSub, true, fontOverride: cinzel);
                AddShadow(lv.gameObject);
                SetRect(lv.rectTransform, 1, 1, 1, 1, -14, 0, 56, 22, 0, -21);

                float hpR = m.MaxHp > 0 ? Mathf.Clamp01((float)m.CurrentHp / m.MaxHp) : 0f;
                float mpR = m.MaxMp > 0 ? Mathf.Clamp01((float)m.CurrentMp / m.MaxMp) : 0f;
                BuildThinStatBar(cardGo.transform, sx, -56, "HP", $"{m.CurrentHp} / {m.MaxHp}", hpR, hpR < 0.28f ? HpLowRed : HpAmber, showCap: true, rightMargin: -14);
                BuildThinStatBar(cardGo.transform, sx, -96, "MP", $"{m.CurrentMp} / {m.MaxMp}", mpR, MpCerulean, showCap: false, rightMargin: -14);

                if (i < _state.Party.Count - 1)
                {
                    var sep = new GameObject("Sep").AddComponent<Image>();
                    sep.transform.SetParent(parent, false);
                    sep.sprite = JRPGUiArt.BattleHairlineFadeRight;
                    sep.color = new Color(1f, 1f, 1f, 0.20f);
                    sep.raycastTarget = false;
                    SetRect(sep.rectTransform, 0, 1, 1, 1, 12, -12, 0, 1.2f, 0, -(topOffset + i * 164f + 154f));
                }
            }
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
            SetRect(raw.rectTransform, 0, 0, 0, 0, left, 0, width, height, 6, 0);
        }

        private void BuildThinStatBar(Transform parent, float left, float topY, string key, string value, float ratio, Color fillCol, bool showCap, float rightMargin = 0f)
        {
            Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            bool isHpMp = key == "HP" || key == "MP";
            Color keyCol = key == "HP" ? new Color(0.98f, 0.89f, 0.64f, 1f) : (key == "MP" ? new Color(0.72f, 0.91f, 1.00f, 1f) : GoldSub);
            var k = MakeText($"{key}K", parent, key, isHpMp ? JRPGUiArt.FontNumeralSmall : JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, keyCol, isHpMp, fontOverride: isHpMp ? cinzel : null);
            AddShadow(k.gameObject);
            SetRect(k.rectTransform, 0, 1, 0, 1, left, 0, 52, 18, 0, topY);

            var v = MakeText($"{key}V", parent, value, JRPGUiArt.FontNumeral, TextAnchor.MiddleRight, IvoryBright, true, bestFit: true, minBestFit: 14, fontOverride: cinzel);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 0, 1, 1, 1, left + 50f, rightMargin, 0, 20, 0, topY + 1);

            var track = new GameObject($"{key}Track").AddComponent<Image>();
            track.transform.SetParent(parent, false);
            track.color = new Color(0.96f, 0.94f, 0.89f, 0.20f);
            track.raycastTarget = false;
            SetRect(track.rectTransform, 0, 1, 1, 1, left, rightMargin, 0, 3.5f, 0, topY - 22f);

            var fill = new GameObject($"{key}Fill").AddComponent<Image>();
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

        private void BuildStatPair(Transform parent, float left, float topY, float width, string label, int curVal, int newVal)
        {
            var row = new GameObject($"Stat_{label}");
            row.transform.SetParent(parent, false);
            SetRect(row.AddComponent<RectTransform>(), 0, 1, 0, 1, left, 0, width, 28, 0, topY);

            var k = MakeText("K", row.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, IvoryMuted, false);
            SetRect(k.rectTransform, 0, 0, 0, 1, 0, 0, 56, 0, 0, 0);

            string vStr = newVal != curVal ? $"{curVal} → {newVal}" : curVal.ToString();
            Color vCol = newVal > curVal ? JadeUp : (newVal < curVal ? RoseDown : IvoryBright);
            var v = MakeText("V", row.transform, vStr, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, vCol, true);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 0, 0, 1, 1, 56, 0, 0, 0, 0, 0);
        }

        private void BuildEditorialPrimaryCta(Transform parent, string text, string keyHint, bool enabled, Action onClick, float bottomY, bool dangerTint = false)
        {
            var go = new GameObject("EditorialPrimaryCta");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            Color wash = !enabled
                ? new Color(0.20f, 0.08f, 0.09f, 0.56f)
                : (dangerTint ? new Color(0.28f, 0.09f, 0.10f, 0.78f) : new Color(0.22f, 0.17f, 0.08f, 0.80f));
            bg.color = wash;
            SetRect(bg.rectTransform, 0, 0, 1, 0, 0, 0, 0, 56, bottomY, 0);

            var topRule = new GameObject("TopRule").AddComponent<Image>();
            topRule.transform.SetParent(go.transform, false);
            topRule.sprite = JRPGUiArt.BattleHairlineCenter;
            topRule.color = !enabled || dangerTint ? new Color(0.95f, 0.52f, 0.48f, 0.78f) : new Color(1f, 0.92f, 0.70f, 0.92f);
            topRule.raycastTarget = false;
            SetRect(topRule.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.6f, 0, 0);

            var botRule = new GameObject("BotRule").AddComponent<Image>();
            botRule.transform.SetParent(go.transform, false);
            botRule.sprite = JRPGUiArt.BattleHairlineCenter;
            botRule.color = topRule.color;
            botRule.raycastTarget = false;
            SetRect(botRule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.6f, 0, 0);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.interactable = enabled;
            btn.onClick.AddListener(() => onClick?.Invoke());

            if (enabled)
            {
                var st = new GameObject("Star4").AddComponent<Image>();
                st.transform.SetParent(go.transform, false);
                st.sprite = JRPGUiArt.BattleCursorStar4;
                st.raycastTarget = false;
                SetRect(st.rectTransform, 0, 0.5f, 0, 0.5f, 18, 0, 18, 18, 0, 0);
            }

            var lbl = MakeText("Lbl", go.transform, text, JRPGUiArt.FontBody, TextAnchor.MiddleLeft,
                !enabled ? RoseDown : (dangerTint ? new Color(1f, 0.84f, 0.82f, 1f) : IvoryBright), enabled, bestFit: true, minBestFit: 15);
            AddShadow(lbl.gameObject);
            SetRect(lbl.rectTransform, 0, 0, 1, 1, enabled ? 46 : 20, string.IsNullOrEmpty(keyHint) ? -18 : -86, 0, 0, 0, 0);

            if (!string.IsNullOrEmpty(keyHint))
            {
                var kBg = new GameObject("Key").AddComponent<Image>();
                kBg.transform.SetParent(go.transform, false);
                kBg.sprite = JRPGUiArt.BattleKeyMicroOutline;
                kBg.type = Image.Type.Sliced;
                kBg.raycastTarget = false;
                SetRect(kBg.rectTransform, 1, 0.5f, 1, 0.5f, -18, 0, 56, 26, 0, 0);
                var kTxt = MakeText("KTxt", kBg.transform, keyHint, JRPGUiArt.FontLabel, TextAnchor.MiddleCenter, GoldFocus, false);
                StretchFull(kTxt.rectTransform, 2, 2, 0, 0);
            }
        }

        private void BuildInlineEditorialBtn(Transform parent, string label, float rightX, float width, bool enabled, bool isAccent, Action onClick)
        {
            var go = new GameObject($"Btn_{label}");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = !enabled
                ? new Color(0.10f, 0.11f, 0.15f, 0.45f)
                : (isAccent ? new Color(0.22f, 0.17f, 0.08f, 0.76f) : new Color(0.08f, 0.21f, 0.16f, 0.76f));
            SetRect(bg.rectTransform, 1, 0.5f, 1, 0.5f, rightX, 0, width, 40, 0, 0);

            var top = new GameObject("T").AddComponent<Image>();
            top.transform.SetParent(go.transform, false);
            top.color = !enabled ? new Color(0.6f, 0.6f, 0.65f, 0.25f) : (isAccent ? GoldFocus : JadeUp);
            top.raycastTarget = false;
            SetRect(top.rectTransform, 0, 1, 1, 1, 0, 0, 0, 1.3f, 0, 0);

            var bot = new GameObject("B").AddComponent<Image>();
            bot.transform.SetParent(go.transform, false);
            bot.color = top.color;
            bot.raycastTarget = false;
            SetRect(bot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.3f, 0, 0);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.interactable = enabled;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = MakeText("Lbl", go.transform, label, JRPGUiArt.FontLabel, TextAnchor.MiddleCenter,
                !enabled ? new Color(0.65f, 0.65f, 0.68f, 0.45f) : IvoryBright, enabled);
            AddShadow(txt.gameObject);
            StretchFull(txt.rectTransform, 4, 4, 0, 0);
        }

        private void BuildSystemActionRow(Transform parent, float topY, string title, string stateVal, string keyHint, Action onClick)
        {
            var go = new GameObject($"SysRow_{title}");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.10f, 0.06f, 0.38f);
            SetRect(bg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 62, 0, topY);

            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var rule = new GameObject("Rule").AddComponent<Image>();
            rule.transform.SetParent(go.transform, false);
            rule.sprite = JRPGUiArt.BattleHairlineFadeRight;
            rule.color = new Color(1f, 1f, 1f, 0.48f);
            rule.raycastTarget = false;
            SetRect(rule.rectTransform, 0, 0, 1, 0, 0, 0, 0, 1.3f, 0, 0);

            var t = MakeText("T", go.transform, title, JRPGUiArt.FontBody, TextAnchor.MiddleLeft, IvoryBright, false);
            AddShadow(t.gameObject);
            SetRect(t.rectTransform, 0, 0, 1, 1, 16, -320, 0, 0, 0, 0);

            bool hasKey = !string.IsNullOrEmpty(keyHint);
            var v = MakeText("V", go.transform, stateVal, JRPGUiArt.FontLabel, TextAnchor.MiddleRight, GoldFocus, false);
            AddShadow(v.gameObject);
            SetRect(v.rectTransform, 1, 0, 1, 1, hasKey ? -316 : -266, 0, 246, 0, 0, 0);

            if (hasKey)
            {
                var kBg = new GameObject("Key").AddComponent<Image>();
                kBg.transform.SetParent(go.transform, false);
                kBg.sprite = JRPGUiArt.BattleKeyMicroOutline;
                kBg.type = Image.Type.Sliced;
                kBg.raycastTarget = false;
                SetRect(kBg.rectTransform, 1, 0.5f, 1, 0.5f, -14, 0, 44, 24, 0, 0);
                Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
                var kTxt = MakeText("K", kBg.transform, keyHint, JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: cinzel);
                StretchFull(kTxt.rectTransform, 2, 2, 0, 0);
            }
        }

        private void BuildGuideBlock(Transform parent, float topY, string heading, string content, Color bodyCol, int bodySize)
        {
            var h = MakeText($"H_{heading}", parent, heading, JRPGUiArt.FontLabel, TextAnchor.MiddleLeft, GoldSub, false);
            SetRect(h.rectTransform, 0, 1, 1, 1, 0, 0, 0, 24, 0, topY);

            var b = MakeText($"B_{heading}", parent, content ?? "", bodySize, TextAnchor.UpperLeft, bodyCol, false);
            b.horizontalOverflow = HorizontalWrapMode.Wrap;
            b.lineSpacing = 1.55f;
            AddShadow(b.gameObject);
            SetRect(b.rectTransform, 0, 1, 1, 1, 0, 0, 0, 110, 0, topY - 30f);
        }

        private Transform CreateColumn(Transform parent, string name, float leftX, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SetRect(go.AddComponent<RectTransform>(), 0, 0, 0, 1, leftX, 0, width, 0, 0, 0);
            return go.transform;
        }

        private void CreateVerticalRule(Transform parent, float x)
        {
            var img = new GameObject("ColVertRule").AddComponent<Image>();
            img.transform.SetParent(parent, false);
            img.sprite = JRPGUiArt.BattleHairlineVertical;
            img.color = new Color(1f, 1f, 1f, 0.55f);
            img.raycastTarget = false;
            SetRect(img.rectTransform, 0, 0, 0, 1, x, 0, 1.5f, 0, 16, -8);
        }

        private void BuildColumnHeader(Transform parent, string title, string sub)
        {
            var go = new GameObject("ColHeader");
            go.transform.SetParent(parent, false);
            SetRect(go.AddComponent<RectTransform>(), 0, 1, 1, 1, 0, 0, 0, 42, 0, 0);

            var t = MakeText("Title", go.transform, title, JRPGUiArt.FontBody, TextAnchor.LowerLeft, IvoryBright, true);
            AddShadow(t.gameObject);
            SetRect(t.rectTransform, 0, 0, 1, 1, 0, -180, 0, 0, 10, 0);

            var s = MakeText("Sub", go.transform, sub ?? "", JRPGUiArt.FontLabel, TextAnchor.LowerRight, GoldSub, false);
            AddShadow(s.gameObject);
            SetRect(s.rectTransform, 1, 0, 1, 1, -220, 0, 220, 0, 12, 0);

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

        private Transform CreateBorderlessScroll(Transform parent, string name, float topInset, float bottomInset)
            => CreateBorderlessScroll(parent, name, topInset, bottomInset, out _);

        private Transform CreateBorderlessScroll(Transform parent, string name, float topInset, float bottomInset, out ScrollRect scrollRect)
        {
            var svGo = new GameObject(name);
            svGo.transform.SetParent(parent, false);
            var svRt = svGo.AddComponent<RectTransform>();
            StretchFull(svRt, 0, 0, topInset, bottomInset);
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
            var vl = cGo.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 6;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            cGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = svGo.AddComponent<ScrollRect>();
            sr.viewport = svRt;
            sr.content = cRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;
            scrollRect = sr;
            return cGo.transform;
        }

        private void ApplyPendingScroll(ScrollRect sr, int idx, int count)
        {
            if (!_pendingScrollIntoView) return;
            _pendingScrollIntoView = false;
            if (sr == null || count <= 1) return;
            Canvas.ForceUpdateCanvases();
            sr.verticalNormalizedPosition = 1f - Mathf.Clamp01((float)idx / (count - 1));
        }

        private void BuildMicroKeycap(Transform parent, string label, float leftX, float yOff, float width)
        {
            var bg = new GameObject($"Key_{label}").AddComponent<Image>();
            bg.transform.SetParent(parent, false);
            bg.sprite = JRPGUiArt.BattleKeyMicroOutline;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            SetRect(bg.rectTransform, 0, 0.5f, 0, 0.5f, leftX, 0, width, 22, yOff, 0);
            Font cinzel = JRPGUiArt.CinzelFont != null ? JRPGUiArt.CinzelFont : _font;
            var txt = MakeText("K", bg.transform, label, JRPGUiArt.FontNumeralSmall, TextAnchor.MiddleCenter, GoldFocus, true, fontOverride: cinzel);
            StretchFull(txt.rectTransform, 2, 2, 0, 0);
        }

        private static void AddDiamondSep(Transform parent)
        {
            var go = new GameObject("Sep");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.BattleHairlineDiamond;
            img.color = new Color(0.92f, 0.82f, 0.58f, 0.65f);
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(5, 5);
        }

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

        private static string FormatDeltaComparison(PartyMemberState m, StatPreview p)
        {
            var parts = new List<string>();
            if (p.Atk != m.Atk) parts.Add($"攻击 {m.Atk} → {p.Atk}（{(p.Atk > m.Atk ? "+" : "")}{p.Atk - m.Atk}）");
            if (p.Def != m.Def) parts.Add($"防御 {m.Def} → {p.Def}（{(p.Def > m.Def ? "+" : "")}{p.Def - m.Def}）");
            if (p.Spd != m.Spd) parts.Add($"速度 {m.Spd} → {p.Spd}（{(p.Spd > m.Spd ? "+" : "")}{p.Spd - m.Spd}）");
            if (p.MaxHp != m.MaxHp) parts.Add($"生命 {m.MaxHp} → {p.MaxHp}（{(p.MaxHp > m.MaxHp ? "+" : "")}{p.MaxHp - m.MaxHp}）");
            if (p.MaxMp != m.MaxMp) parts.Add($"魔力 {m.MaxMp} → {p.MaxMp}（{(p.MaxMp > m.MaxMp ? "+" : "")}{p.MaxMp - m.MaxMp}）");
            return parts.Count > 0 ? "更换对比：" + string.Join("  ·  ", parts) : "更换对比：各项属性保持不变";
        }

        private static string FormatSpacedName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length != 2) return name ?? "";
            return $"{name[0]} {name[1]}";
        }

        private static string FormatEquipBonus(ItemDef item)
        {
            if (item?.EquipBonuses == null || item.EquipBonuses.Count == 0) return "装备";
            var parts = new List<string>();
            foreach (var b in item.EquipBonuses)
            {
                string n = b.StatIdx switch { 2 => "生命", 4 => "魔力", 6 => "攻击", 7 => "防御", 8 => "速度", _ => "属性" };
                parts.Add(b.IsPercent ? $"{n} +{b.Delta}%" : $"{n} +{b.Delta}");
            }
            return string.Join(" ", parts);
        }

        private static string DescribeConsumable(ItemDef item)
        {
            if (item == null) return "回复道具";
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

        private static string BuildEquipmentLore(ItemDef item)
        {
            if (item == null) return "";
            int slot = Mathf.Clamp(item.Type - 10, 0, 4);
            return slot switch
            {
                0 => $"锻造精良的随身兵刃，装备后可显著强化战斗中的主动进攻威力。",
                1 => $"贴合战阵行动的头盔防具，可有效抵御来自敌方要害打击的创伤。",
                2 => $"兼顾防护与机动性的制式护甲，稳步提升冒险途中的生存能力。",
                3 => $"坚固沉稳的格挡盾牌，助勇者在强敌猛攻下稳住防线。",
                _ => $"蕴含微弱灵力的随身饰品，佩戴后可持久增益冒险者的核心素养。",
            };
        }

        private void SetToast(string msg, bool ok = true)
        {
            if (_toastText == null) return;
            _toastText.text = msg ?? "";
            _toastText.color = ok ? JadeUp : RoseDown;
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
