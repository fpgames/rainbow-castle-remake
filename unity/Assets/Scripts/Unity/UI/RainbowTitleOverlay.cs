using System;
using System.Collections.Generic;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Audio;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// 16:9 HD-2D Title Screen overlay rendered directly over the live sunlit Rainbow Castle diorama.
    /// Supports New Game (Prologue SC100), Quick Start (SC1003), and Continue (Auto/Manual Save Slots).
    /// </summary>
    public sealed class RainbowTitleOverlay : MonoBehaviour
    {
        public bool IsVisible => _root != null && _root.activeSelf;

        public event Action OnNewGamePrologue;
        public event Action OnQuickStartCastle;
        public event Action<int> OnContinueSlot;

        private GameObject _root;
        private GameObject _slotDrawer;
        private Transform _slotContainer;
        private Button _continueBtn;
        private Text _continueLabel;
        private Font _font;
        private string _saveDir;

        public void Initialize(Transform parentCanvas, Font uiFont, string saveRootDir)
        {
            _font = uiFont != null ? uiFont : JRPGUiArt.GameFont;
            _saveDir = saveRootDir;
            BuildUi(parentCanvas);
        }

        public void Show()
        {
            if (_root == null) return;
            _root.SetActive(true);
            if (_slotDrawer != null) _slotDrawer.SetActive(false);
            RefreshContinueAvailability();
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        public void RefreshContinueAvailability()
        {
            bool hasSave = SaveSystem.HasAnySave(_saveDir);
            if (_continueBtn != null) _continueBtn.interactable = hasSave;
            if (_continueLabel != null)
                _continueLabel.text = hasSave ? "◈ 继续冒险（读取存档）" : "◈ 继续冒险（暂无存档）";
        }

        private void Update()
        {
            if (!IsVisible) return;
            var kb = Keyboard.current;
            var pad = Gamepad.current;

            if (_slotDrawer != null && _slotDrawer.activeSelf)
            {
                if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame))
                {
                    HD2DAudioManager.Instance?.PlayUiCancel();
                    _slotDrawer.SetActive(false);
                }
                return;
            }

            if ((kb != null && kb.enterKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame))
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnQuickStartCastle?.Invoke();
            }
        }

        private void BuildUi(Transform parentCanvas)
        {
            _root = new GameObject("RainbowTitleOverlay");
            _root.transform.SetParent(parentCanvas, false);
            var rootRt = _root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Soft vignette backdrop so the live 3D Rainbow Castle courtyard shines through
            var bg = _root.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.05f, 0.14f, 0.62f);

            var safeGo = new GameObject("TitleSafeRoot");
            safeGo.transform.SetParent(_root.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<HD2DSafeAreaFitter>();

            // Crest + Title Hero Header
            var header = new GameObject("TitleHeader");
            header.transform.SetParent(safeGo.transform, false);
            var hRt = header.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0.72f);
            hRt.anchorMax = new Vector2(0.5f, 0.72f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.sizeDelta = new Vector2(960, 260);

            if (JRPGUiArt.RainbowCrest != null)
            {
                var crestGo = new GameObject("TitleCrest");
                crestGo.transform.SetParent(header.transform, false);
                var crestRt = crestGo.AddComponent<RectTransform>();
                crestRt.anchorMin = new Vector2(0.5f, 1f);
                crestRt.anchorMax = new Vector2(0.5f, 1f);
                crestRt.pivot = new Vector2(0.5f, 1f);
                crestRt.anchoredPosition = new Vector2(0, 12);
                crestRt.sizeDelta = new Vector2(92, 92);
                var cImg = crestGo.AddComponent<Image>();
                cImg.sprite = JRPGUiArt.RainbowCrest;
                cImg.preserveAspect = true;
            }

            var mainTitle = MakeText("MainTitle", header.transform, "彩 虹 城 堡", 76, FontStyle.Bold, new Color(1f, 0.92f, 0.52f), TextAnchor.MiddleCenter);
            var mtRt = mainTitle.rectTransform;
            mtRt.anchorMin = new Vector2(0.5f, 0.5f);
            mtRt.anchorMax = new Vector2(0.5f, 0.5f);
            mtRt.anchoredPosition = new Vector2(0, -18);
            mtRt.sizeDelta = new Vector2(880, 100);

            var subTitle = MakeText("SubTitle", header.transform, "— 七 彩 宝 石 篇 · HD-2D REMAKE —", 28, FontStyle.Bold, new Color(0.88f, 0.94f, 1f), TextAnchor.MiddleCenter);
            var stRt = subTitle.rectTransform;
            stRt.anchorMin = new Vector2(0.5f, 0.5f);
            stRt.anchorMax = new Vector2(0.5f, 0.5f);
            stRt.anchoredPosition = new Vector2(0, -82);
            stRt.sizeDelta = new Vector2(880, 44);

            // Command Deck Card
            var deck = MakePanel("TitleDeck", safeGo.transform, new Vector2(0.5f, 0.32f), new Vector2(480, 266));
            var vlg = deck.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(26, 26, 22, 22);
            vlg.spacing = 14;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            MakeButton("BtnNewPrologue", deck, "✦ 新的冒险（完整序章）", () =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnNewGamePrologue?.Invoke();
            }, new Color(0.18f, 0.44f, 0.78f, 0.96f));

            MakeButton("BtnQuickCastle", deck, "◆ 直接启程（彩虹城堡）", () =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OnQuickStartCastle?.Invoke();
            }, new Color(0.14f, 0.34f, 0.58f, 0.96f));

            _continueBtn = MakeButton("BtnContinue", deck, "◈ 继续冒险（读取存档）", () =>
            {
                HD2DAudioManager.Instance?.PlayUiConfirm();
                OpenSaveSlotDrawer();
            }, new Color(0.24f, 0.28f, 0.54f, 0.96f));
            _continueLabel = _continueBtn.GetComponentInChildren<Text>();

            var footer = MakeText("FooterHint", safeGo.transform, "PC 键鼠 · 手机触屏 · 手柄/Steam Deck 全端适配  |  F8 高清/复古  ·  F9 静音", 18, FontStyle.Normal, new Color(0.76f, 0.84f, 0.96f, 0.88f), TextAnchor.MiddleCenter);
            var fRt = footer.rectTransform;
            fRt.anchorMin = new Vector2(0.5f, 0f);
            fRt.anchorMax = new Vector2(0.5f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0, 26);
            fRt.sizeDelta = new Vector2(1100, 36);

            // Save Slot Picker Drawer (centered modal)
            var drawerRt = MakePanel("ContinueSlotDrawer", safeGo.transform, new Vector2(0.5f, 0.48f), new Vector2(760, 440));
            _slotDrawer = drawerRt.gameObject;
            var dTitle = MakeText("SlotTitle", drawerRt, "◈ 选择存档继续冒险", 28, FontStyle.Bold, new Color(1f, 0.90f, 0.46f), TextAnchor.MiddleLeft);
            dTitle.rectTransform.anchorMin = new Vector2(0, 1);
            dTitle.rectTransform.anchorMax = new Vector2(1, 1);
            dTitle.rectTransform.pivot = new Vector2(0, 1);
            dTitle.rectTransform.anchoredPosition = new Vector2(26, -18);
            dTitle.rectTransform.sizeDelta = new Vector2(-180, 44);

            var closeBtn = MakeButton("BtnCloseSlots", drawerRt, "✕ 返回", () =>
            {
                HD2DAudioManager.Instance?.PlayUiCancel();
                _slotDrawer.SetActive(false);
            }, new Color(0.52f, 0.16f, 0.24f, 0.95f));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1, 1);
            cRt.anchorMax = new Vector2(1, 1);
            cRt.pivot = new Vector2(1, 1);
            cRt.anchoredPosition = new Vector2(-22, -18);
            cRt.sizeDelta = new Vector2(120, 42);

            var listGo = new GameObject("SlotList");
            listGo.transform.SetParent(drawerRt, false);
            var lRt = listGo.AddComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(24, 24);
            lRt.offsetMax = new Vector2(-24, -76);
            var lVlg = listGo.AddComponent<VerticalLayoutGroup>();
            lVlg.spacing = 12;
            lVlg.childControlWidth = true;
            lVlg.childControlHeight = true;
            lVlg.childForceExpandWidth = true;
            lVlg.childForceExpandHeight = true;
            _slotContainer = listGo.transform;

            _slotDrawer.SetActive(false);
            RefreshContinueAvailability();
        }

        private void OpenSaveSlotDrawer()
        {
            if (_slotDrawer == null || _slotContainer == null) return;
            for (int i = _slotContainer.childCount - 1; i >= 0; i--)
                Destroy(_slotContainer.GetChild(i).gameObject);

            List<SaveSlotSummary> slots = SaveSystem.ListSlots(_saveDir);
            foreach (var s in slots)
            {
                int slotIdx = s.SlotIndex;
                string tag = slotIdx == SaveSystem.AutoSaveSlot ? "【自动存档】" : $"【存档 {slotIdx}】";
                string label = s.Exists
                    ? $"{tag} {s.SceneName}  |  {s.LeadName} Lv.{s.LeadLevel} ({s.PartyCount}人)  |  {s.Gold}G  ({s.SavedAtUtc})"
                    : $"{tag} — 空存档槽 —";
                var btn = MakeButton($"Slot_{slotIdx}", _slotContainer, label, () =>
                {
                    if (!s.Exists) return;
                    HD2DAudioManager.Instance?.PlayUiConfirm();
                    _slotDrawer.SetActive(false);
                    OnContinueSlot?.Invoke(slotIdx);
                }, s.Exists ? new Color(0.12f, 0.26f, 0.56f, 0.95f) : new Color(0.10f, 0.12f, 0.20f, 0.72f));
                btn.interactable = s.Exists;
                var txt = btn.GetComponentInChildren<Text>();
                if (txt != null) { txt.fontSize = 19; txt.alignment = TextAnchor.MiddleLeft; }
            }

            _slotDrawer.SetActive(true);
        }

        private RectTransform MakePanel(string name, Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.PanelFrame != null)
            {
                img.sprite = JRPGUiArt.PanelFrame;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = new Color(0.05f, 0.09f, 0.36f, 0.94f);
            }
            return rt;
        }

        private Button MakeButton(string name, Transform parent, string label, Action onClick, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var img = go.AddComponent<Image>();
            if (JRPGUiArt.ButtonFrame != null)
            {
                img.sprite = JRPGUiArt.ButtonFrame;
                img.type = Image.Type.Sliced;
            }
            img.color = bgColor;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = MakeText("Label", go.transform, label, 23, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(18, 4);
            txt.rectTransform.offsetMax = new Vector2(-18, -4);
            return btn;
        }

        private Text MakeText(string name, Transform parent, string content, int size, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.78f);
            sh.effectDistance = new Vector2(2f, -2f);
            return txt;
        }
    }
}
