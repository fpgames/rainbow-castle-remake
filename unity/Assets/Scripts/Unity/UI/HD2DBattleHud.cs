using System;
using System.Collections.Generic;
using RainbowEngine.Core.Combat;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.State;
using RainbowEngine.Unity.Battle;
using UnityEngine;
using UnityEngine.UI;

namespace RainbowEngine.Unity.UI
{
    /// <summary>
    /// 1:1 Reference-Fidelity 16:9 (1920x1080) UGUI JRPG Battle HUD:
    /// - Top-Left: Flush Chevron Turn Banner ("第 1 回合") + 45-deg Rotated Diamond Portrait Badges
    /// - Top-Right: Sleek Dark-Sapphire Glass Speed Pill ("2× 倍速 ⏱")
    /// - World-Tracked Minimalist Enemy Foot HP Bar ("HP 850/1200" above 7px crimson bar) + Vertical Golden Diamond Pointer
    /// - Bottom-Left: Razor-Sharp Silver-Hairline Royal Sapphire Vertical Command Window (阿凯 + Divider + 攻击/魔法/防御/逃跑 + Gold Pointer)
    /// - Bottom-Right: Unified Royal Sapphire Party Status Panel (队伍状态 + Divider + Active Gold Glow Slot + Numbers Above 7px Bars)
    /// </summary>
    public sealed class HD2DBattleHud : MonoBehaviour
    {
        private static readonly Color GoldText = JRPGUiArt.GoldHighlight;
        private static readonly Color CyanText = JRPGUiArt.CyanLabel;
        private static readonly Color HpEnemyRed = new Color(0.92f, 0.24f, 0.26f, 1f);
        private static readonly Color DividerSilver = new Color(0.84f, 0.88f, 0.98f, 0.42f);

        public event Action OnAttackClicked;
        public event Action<int> OnSkillClicked;
        public event Action<int> OnItemClicked;
        public event Action OnRunClicked;
        public event Action<int> OnEnemyTargetSelected;
        public event Action OnToggleDoubleSpeed;
        public event Action OnContinueAfterOutcome;

        private Font _font;
        private ContentDatabase _db;
        private GameState _state;
        private BattleSession _session;
        private HD2DBattleStage _stage;

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private GameObject _root;

        // Top-Left Flush Chevron Banner + Diamond Turn-Order Portraits
        private Text _turnBadgeText;
        private Transform _turnOrderContainer;
        private RectTransform _turnOrderRect;

        // Top-Right Sleek Glass Speed & VFX Pack Pills
        private Text _speedBtnText;
        private Image _speedBtnBg;
        private Text _vfxPackBtnText;
        private Image _vfxPackBtnBg;

        // Top-Center Action Callout Banner
        private GameObject _calloutBanner;
        private Text _calloutText;
        private float _calloutTimer;

        // Octopath-Style Ultimate Cut-In Banner & Impact Screen Flash
        private GameObject _ultimateCutIn;
        private CanvasGroup _ultimateCutInCg;
        private Text _ultimateSubText;
        private Text _ultimateTitleText;
        private Image _ultimateAccentLineTop;
        private Image _ultimateAccentLineBot;
        private float _ultimateTimer;
        private float _ultimateDuration = 1.25f;

        private Image _impactFlashOverlay;
        private Color _impactFlashColor = Color.white;
        private float _impactFlashTimer;
        private float _impactFlashDuration = 0.16f;

        private Image _encounterCurtainOverlay;
        private float _curtainTimer;
        private float _curtainDuration;
        private bool _curtainFadeOut; // true = fade clear->dark, false = encounter flash->dark->clear

        // World-Tracked Enemy Bars, Vertical Golden Diamond Target Cursor, & Bouncing Popups
        private RectTransform _overlayLayer;
        private readonly List<EnemyPlate> _enemyPlates = new List<EnemyPlate>();
        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();

        // Bottom-Left Vertical Command Window (authentic 4 commands: 攻击 / 魔法 / 物品 / 逃跑)
        private GameObject _commandPanel;
        private Text _commandTitle;
        private GameObject _mainCmdList;
        private GameObject _skillDrawer;
        private Transform _skillListContainer;
        private GameObject _itemDrawer;
        private Transform _itemListContainer;
        private Button _runBtn;

        // Bottom-Right Unified Party Status Panel ("队伍状态")
        private RectTransform _partyWindowRect;
        private Transform _partyContainer;
        private readonly List<HeroCard> _heroCards = new List<HeroCard>();
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        // Manual Ally / Dead-Ally Target Picker state
        private bool _pickingAlly;
        private bool _allyDeadOnly;
        private Action<int> _onAllyPicked;
        private Action _onAllyCancelled;

        public bool IsPickingAlly => _pickingAlly;
        public bool IsSubMenuOpen => (_skillDrawer != null && _skillDrawer.activeSelf)
                                  || (_itemDrawer != null && _itemDrawer.activeSelf)
                                  || _pickingAlly;

        // Outcome Modal
        private GameObject _outcomePanel;
        private Text _outcomeTitle;
        private Text _outcomeBody;

        private int _selectedEnemyIdx;
        private int _activeHeroIdx = -1;

        private sealed class EnemyPlate
        {
            public int Index;
            public RectTransform FootRect;
            public RectTransform HeadCursorRect;
            public Text HpLabel;
            public Image HpFill;
            public int DisplayedHp;
        }

        private sealed class HeroCard
        {
            public int Index;
            public Image SlotFrame;
            public Image HpFill;
            public Text HpValueText;
            public Image MpFill;
            public Text MpValueText;
            public Text LevelText;
            public int DisplayedHp;
            public int DisplayedMp;
        }

        private sealed class FloatingPopup
        {
            public RectTransform Rect;
            public Text Label;
            public Vector3 WorldAnchor;
            public float Age;
            public float Lifetime;
            public float BaseScale;
            public Color BaseColor;
        }

        public void Initialize(Font uiFont)
        {
            _font = uiFont != null ? uiFont : JRPGUiArt.GameFont;
            BuildCanvasShell();
            Hide();
        }

        public void BindBattle(ContentDatabase db, GameState state, BattleSession session, HD2DBattleStage stage, bool doubleSpeed)
        {
            _db = db;
            _state = state;
            _session = session;
            _stage = stage;
            _selectedEnemyIdx = 0;
            _activeHeroIdx = -1;
            _pickingAlly = false;
            _onAllyPicked = null;
            _onAllyCancelled = null;

            ClearDynamicElements();
            BuildEnemyPlates();
            BuildPartyCards();
            SetDoubleSpeedVisual(doubleSpeed);
            RefreshTurnOrder();
            SetOutcomeVisible(false, "", "");

            if (_overlayLayer != null) _overlayLayer.gameObject.SetActive(true);
            if (_root != null) _root.SetActive(true);
        }

        public void Hide()
        {
            _pickingAlly = false;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            ClearDynamicElements();
            if (_overlayLayer != null) _overlayLayer.gameObject.SetActive(false);
            if (_root != null) _root.SetActive(false);
            _state = null;
            _session = null;
            _stage = null;
        }

        public void SetDoubleSpeedVisual(bool isDouble)
        {
            if (_speedBtnText != null) _speedBtnText.text = isDouble ? "2× 倍速" : "1× 原速";
            if (_speedBtnBg != null) _speedBtnBg.color = isDouble ? new Color(1.18f, 1.05f, 0.85f, 1f) : Color.white;
            RefreshVfxPackButtonVisual();
        }

        public void RefreshVfxPackButtonVisual()
        {
            if (_vfxPackBtnText == null) return;
            string p = HD2DBattleVfxSystem.ActiveVfxPackId;
            if (p == HD2DBattleVfxSystem.PackOctopath)
            {
                _vfxPackBtnText.text = "特效: 套C·Effekseer 3D";
                _vfxPackBtnText.color = new Color(1.0f, 0.88f, 0.42f);
            }
            else if (p == HD2DBattleVfxSystem.PackCodex)
            {
                _vfxPackBtnText.text = "特效: 套B·Codex";
                _vfxPackBtnText.color = new Color(0.58f, 0.94f, 1.0f);
            }
            else
            {
                _vfxPackBtnText.text = "特效: 套A·经典";
                _vfxPackBtnText.color = Color.white;
            }
        }

        public void ShowUltimateCutIn(string casterName, string skillName, Color accentColor, float duration = 1.35f)
        {
            if (_ultimateCutIn == null) return;
            _ultimateCutIn.SetActive(true);
            _ultimateDuration = Mathf.Max(0.45f, duration);
            _ultimateTimer = _ultimateDuration;
            if (_ultimateSubText != null)
            {
                _ultimateSubText.text = $"✦ 终极奥义 · {casterName} ✦";
                _ultimateSubText.color = Color.Lerp(accentColor, GoldText, 0.45f);
            }
            if (_ultimateTitleText != null)
            {
                _ultimateTitleText.text = skillName;
            }
            Color trim = Color.Lerp(accentColor, new Color(1f, 0.88f, 0.48f), 0.35f);
            if (_ultimateAccentLineTop != null) _ultimateAccentLineTop.color = trim;
            if (_ultimateAccentLineBot != null) _ultimateAccentLineBot.color = trim;
            if (_ultimateCutInCg != null) _ultimateCutInCg.alpha = 1f;
        }

        public void TriggerImpactFlash(Color tint, float duration = 0.16f)
        {
            if (_impactFlashOverlay == null) return;
            _impactFlashColor = tint;
            _impactFlashDuration = Mathf.Max(0.06f, duration);
            _impactFlashTimer = _impactFlashDuration;
            _impactFlashOverlay.gameObject.SetActive(true);
            _impactFlashOverlay.color = new Color(tint.r, tint.g, tint.b, 0.46f);
        }

        /// <summary>
        /// Crisp non-blocking JRPG encounter reveal: 0.08s bright silver-gold shutter flash -> 0.30s smooth ink curtain dissolve.
        /// </summary>
        public void PlayEncounterReveal(float duration = 0.38f)
        {
            if (_encounterCurtainOverlay == null) return;
            _curtainFadeOut = false;
            _curtainDuration = Mathf.Max(0.18f, duration);
            _curtainTimer = _curtainDuration;
            _encounterCurtainOverlay.gameObject.SetActive(true);
            _encounterCurtainOverlay.transform.SetAsLastSibling();
            _encounterCurtainOverlay.color = new Color(1.0f, 0.96f, 0.86f, 0.82f);
        }

        /// <summary>
        /// Quick dark ink fade-out curtain when leaving battle back to exploration.
        /// </summary>
        public void PlayExitFadeOut(float duration = 0.22f)
        {
            if (_encounterCurtainOverlay == null) return;
            _curtainFadeOut = true;
            _curtainDuration = Mathf.Max(0.10f, duration);
            _curtainTimer = _curtainDuration;
            _encounterCurtainOverlay.gameObject.SetActive(true);
            _encounterCurtainOverlay.transform.SetAsLastSibling();
            _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, 0f);
        }

        public void ClearEncounterCurtain()
        {
            _curtainTimer = 0f;
            if (_encounterCurtainOverlay != null) _encounterCurtainOverlay.gameObject.SetActive(false);
        }

        public void ShowCommandDeckForHero(int heroIndex, int selectedEnemyIndex, bool canRun)
        {
            _activeHeroIdx = heroIndex;
            _selectedEnemyIdx = selectedEnemyIndex;
            _pickingAlly = false;
            _onAllyPicked = null;
            _onAllyCancelled = null;

            if (_session == null || heroIndex < 0 || heroIndex >= _session.Heroes.Count)
            {
                if (_commandPanel != null) _commandPanel.SetActive(false);
                return;
            }

            var hero = _session.Heroes[heroIndex];
            if (_commandPanel != null) _commandPanel.SetActive(true);
            if (_mainCmdList != null) _mainCmdList.SetActive(true);
            if (_skillDrawer != null) _skillDrawer.SetActive(false);
            if (_itemDrawer != null) _itemDrawer.SetActive(false);
            if (_commandTitle != null) _commandTitle.text = hero.Name;
            if (_runBtn != null) _runBtn.interactable = canRun;

            PopulateSkillDrawer(hero);
            PopulateItemDrawer();
            UpdateHeroCardHighlights();
            UpdateEnemyPlateHighlights();
            RefreshTurnOrder();
        }

        public void EnterAllyTargetSelection(bool deadOnly, string promptText, Action<int> onPicked, Action onCancelled)
        {
            _pickingAlly = true;
            _allyDeadOnly = deadOnly;
            _onAllyPicked = onPicked;
            _onAllyCancelled = onCancelled;

            if (_commandPanel != null) _commandPanel.SetActive(false);
            if (_calloutBanner != null && _calloutText != null)
            {
                _calloutText.text = string.IsNullOrEmpty(promptText)
                    ? (deadOnly ? "请点击选择复活目标（右键/Esc取消）" : "请点击右侧队友角色卡选择目标（右键/Esc取消）")
                    : promptText;
                _calloutBanner.SetActive(true);
                _calloutTimer = 999f;
            }
            UpdateHeroCardHighlights();
        }

        public void CloseSubMenus()
        {
            if (_pickingAlly)
            {
                var cancel = _onAllyCancelled;
                _pickingAlly = false;
                _onAllyPicked = null;
                _onAllyCancelled = null;
                if (_calloutBanner != null) _calloutBanner.SetActive(false);
                _calloutTimer = 0f;
                if (_commandPanel != null) _commandPanel.SetActive(true);
                UpdateHeroCardHighlights();
                cancel?.Invoke();
                return;
            }

            if (_skillDrawer != null && _skillDrawer.activeSelf)
            {
                _skillDrawer.SetActive(false);
                if (_mainCmdList != null) _mainCmdList.SetActive(true);
            }
            if (_itemDrawer != null && _itemDrawer.activeSelf)
            {
                _itemDrawer.SetActive(false);
                if (_mainCmdList != null) _mainCmdList.SetActive(true);
            }
        }

        public void OpenSkillDrawer()
        {
            if (_mainCmdList != null) _mainCmdList.SetActive(false);
            if (_itemDrawer != null) _itemDrawer.SetActive(false);
            if (_skillDrawer != null)
            {
                _skillDrawer.SetActive(true);
                ResetDrawerScroll(_skillDrawer, _skillListContainer);
            }
        }

        public void OpenItemDrawer()
        {
            PopulateItemDrawer();
            if (_mainCmdList != null) _mainCmdList.SetActive(false);
            if (_skillDrawer != null) _skillDrawer.SetActive(false);
            if (_itemDrawer != null)
            {
                _itemDrawer.SetActive(true);
                ResetDrawerScroll(_itemDrawer, _itemListContainer);
            }
        }

        private static void ResetDrawerScroll(GameObject drawer, Transform content)
        {
            if (content is RectTransform crt)
                LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
            var sr = drawer.GetComponentInChildren<ScrollRect>();
            if (sr != null) sr.verticalNormalizedPosition = 1f;
        }

        public void HideCommandDeckForPlayback(int actingHeroIndex = -1)
        {
            _activeHeroIdx = actingHeroIndex;
            _pickingAlly = false;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            if (_commandPanel != null) _commandPanel.SetActive(false);
            UpdateHeroCardHighlights();
        }

        public void SetSelectedEnemy(int enemyIndex)
        {
            _selectedEnemyIdx = enemyIndex;
            UpdateEnemyPlateHighlights();
        }

        public void ShowActionCallout(string text, float duration = 1.0f)
        {
            if (_calloutBanner == null || _calloutText == null) return;
            _calloutText.text = text;
            _calloutBanner.SetActive(true);
            _calloutTimer = duration;
        }

        public void UpdateCombatantHpMp(bool isPlayer, int index, int hp, int mp = -1)
        {
            if (_session == null) return;
            if (isPlayer)
            {
                if (index < 0 || index >= _heroCards.Count || index >= _session.Heroes.Count) return;
                var hc = _heroCards[index];
                var h = _session.Heroes[index];
                if (hp >= 0) hc.DisplayedHp = Mathf.Clamp(hp, 0, h.MaxHp);
                if (mp >= 0) hc.DisplayedMp = Mathf.Clamp(mp, 0, h.MaxMp);
                RefreshHeroCardBars(hc, h);
            }
            else
            {
                if (index < 0 || index >= _enemyPlates.Count || index >= _session.Enemies.Count) return;
                var ep = _enemyPlates[index];
                var e = _session.Enemies[index];
                if (hp >= 0) ep.DisplayedHp = Mathf.Clamp(hp, 0, e.MaxHp);
                RefreshEnemyPlateBars(ep, e);
            }
        }

        public void SyncAllStatsFromSession()
        {
            if (_session == null) return;
            for (int i = 0; i < _session.Heroes.Count && i < _heroCards.Count; i++)
            {
                _heroCards[i].DisplayedHp = _session.Heroes[i].Hp;
                _heroCards[i].DisplayedMp = _session.Heroes[i].Mp;
                RefreshHeroCardBars(_heroCards[i], _session.Heroes[i]);
            }
            for (int i = 0; i < _session.Enemies.Count && i < _enemyPlates.Count; i++)
            {
                _enemyPlates[i].DisplayedHp = _session.Enemies[i].Hp;
                RefreshEnemyPlateBars(_enemyPlates[i], _session.Enemies[i]);
            }
            RefreshTurnOrder();
        }

        public void SetLogLines(IEnumerable<string> lines)
        {
            // Intentionally minimal — combat callouts appear in top-center ornate banner so center stage stays 100% open!
        }

        public void SpawnDamagePopup(Vector3 worldPos, string text, Color color, bool isBig)
        {
            if (_overlayLayer == null) return;
            var go = new GameObject("DmgPopup");
            go.transform.SetParent(_overlayLayer, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(280, 68);

            var lbl = go.AddComponent<Text>();
            lbl.font = _font;
            lbl.text = text;
            lbl.fontSize = isBig ? 46 : 34;
            lbl.fontStyle = FontStyle.Bold;
            lbl.alignment = TextAnchor.MiddleCenter;
            lbl.color = color;
            lbl.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.02f, 0.06f, 0.98f);
            outline.effectDistance = new Vector2(2.6f, -2.6f);

            _popups.Add(new FloatingPopup
            {
                Rect = rt,
                Label = lbl,
                WorldAnchor = worldPos + new Vector3((UnityEngine.Random.value - 0.5f) * 0.30f, 0.15f, 0f),
                Age = 0f,
                Lifetime = isBig ? 1.15f : 0.92f,
                BaseScale = isBig ? 1.24f : 1.0f,
                BaseColor = color,
            });
        }

        public void SetOutcomeVisible(bool visible, string title, string body)
        {
            if (_outcomePanel == null) return;
            _outcomePanel.SetActive(visible);
            if (visible)
            {
                if (_commandPanel != null) _commandPanel.SetActive(false);
                if (_outcomeTitle != null) _outcomeTitle.text = title;
                if (_outcomeBody != null) _outcomeBody.text = body;
            }
        }

        private void LateUpdate()
        {
            if (_root == null || !_root.activeSelf) return;

            if (_calloutTimer > 0f)
            {
                _calloutTimer -= Time.deltaTime;
                if (_calloutTimer <= 0f && _calloutBanner != null) _calloutBanner.SetActive(false);
            }

            if (_ultimateTimer > 0f && _ultimateCutIn != null)
            {
                _ultimateTimer -= Time.deltaTime;
                float u = 1f - Mathf.Clamp01(_ultimateTimer / Mathf.Max(0.1f, _ultimateDuration));
                if (_ultimateCutInCg != null)
                {
                    float a = u < 0.14f ? u / 0.14f : (u > 0.76f ? (1f - u) / 0.24f : 1f);
                    _ultimateCutInCg.alpha = Mathf.Clamp01(a);
                }
                if (_ultimateTimer <= 0f) _ultimateCutIn.SetActive(false);
            }

            if (_impactFlashTimer > 0f && _impactFlashOverlay != null)
            {
                _impactFlashTimer -= Time.deltaTime;
                float u = Mathf.Clamp01(_impactFlashTimer / Mathf.Max(0.04f, _impactFlashDuration));
                _impactFlashOverlay.color = new Color(_impactFlashColor.r, _impactFlashColor.g, _impactFlashColor.b, 0.46f * u * u);
                if (_impactFlashTimer <= 0f) _impactFlashOverlay.gameObject.SetActive(false);
            }

            if (_curtainTimer > 0f && _encounterCurtainOverlay != null)
            {
                _curtainTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_curtainTimer / Mathf.Max(0.05f, _curtainDuration));
                if (_curtainFadeOut)
                {
                    float a = Mathf.SmoothStep(0f, 0.92f, t);
                    _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, a);
                }
                else
                {
                    if (t < 0.22f)
                    {
                        float f = t / 0.22f;
                        Color c = Color.Lerp(new Color(1.0f, 0.96f, 0.86f, 0.80f), new Color(0.04f, 0.05f, 0.12f, 0.78f), f);
                        _encounterCurtainOverlay.color = c;
                    }
                    else
                    {
                        float f = (t - 0.22f) / 0.78f;
                        float a = 0.78f * (1f - f * f);
                        _encounterCurtainOverlay.color = new Color(0.04f, 0.05f, 0.12f, Mathf.Clamp01(a));
                    }
                    if (_curtainTimer <= 0f) _encounterCurtainOverlay.gameObject.SetActive(false);
                }
            }

            Camera cam = _stage != null ? _stage.BattleCamera : Camera.main;
            if (cam == null || _canvasRect == null) return;

            float bob = Mathf.Sin(Time.time * 6.0f) * 6f;
            bool avoidCmdPanel = false;
            float cmdMinX = 0f, cmdMaxX = 0f, cmdTopY = 0f;
            if (_commandPanel != null && _commandPanel.activeInHierarchy)
            {
                var cmdRt = _commandPanel.GetComponent<RectTransform>();
                if (cmdRt != null)
                {
                    var corners = new Vector3[4];
                    cmdRt.GetWorldCorners(corners);
                    Vector2 bl = _canvasRect.InverseTransformPoint(corners[0]);
                    Vector2 tr = _canvasRect.InverseTransformPoint(corners[2]);
                    cmdMinX = Mathf.Min(bl.x, tr.x);
                    cmdMaxX = Mathf.Max(bl.x, tr.x);
                    cmdTopY = Mathf.Max(bl.y, tr.y);
                    avoidCmdPanel = true;
                }
            }

            for (int i = 0; i < _enemyPlates.Count; i++)
            {
                var ep = _enemyPlates[i];
                if (_stage == null || i >= _stage.EnemyViews.Count) continue;
                var view = _stage.EnemyViews[i];
                bool alive = ep.DisplayedHp > 0 && view.gameObject.activeSelf;
                ep.FootRect.gameObject.SetActive(alive);
                ep.HeadCursorRect.gameObject.SetActive(alive && i == _selectedEnemyIdx);
                if (!alive) continue;

                if (WorldToCanvasPoint(cam, view.FootWorldPos + new Vector3(0f, -0.22f, 0f), out Vector2 footPt))
                {
                    if (avoidCmdPanel)
                    {
                        float halfW = ep.FootRect.sizeDelta.x * 0.5f;
                        float halfH = ep.FootRect.sizeDelta.y * 0.5f;
                        bool overlapsX = (footPt.x + halfW) > (cmdMinX - 12f) && (footPt.x - halfW) < (cmdMaxX + 12f);
                        float safeMinY = cmdTopY + halfH + 14f;
                        if (overlapsX && footPt.y < safeMinY)
                        {
                            footPt.y = safeMinY;
                        }
                    }
                    ep.FootRect.anchoredPosition = footPt;
                }
                if (i == _selectedEnemyIdx && WorldToCanvasPoint(cam, view.TopWorldPos + new Vector3(0f, 0.36f, 0f), out Vector2 headPt))
                {
                    ep.HeadCursorRect.anchoredPosition = headPt + new Vector2(0f, bob);
                }
            }

            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Age += Time.deltaTime;
                if (p.Age >= p.Lifetime)
                {
                    Destroy(p.Rect.gameObject);
                    _popups.RemoveAt(i);
                    continue;
                }

                float u = p.Age / p.Lifetime;
                float bounceY = Mathf.Sin(Mathf.Clamp01(u * 2.2f) * Mathf.PI) * 0.45f + u * 0.85f;
                if (WorldToCanvasPoint(cam, p.WorldAnchor + new Vector3(0f, bounceY, 0f), out Vector2 pt))
                {
                    p.Rect.anchoredPosition = pt;
                }

                float scale = u < 0.16f ? Mathf.Lerp(0.45f, p.BaseScale * 1.18f, u / 0.16f) : Mathf.Lerp(p.BaseScale * 1.18f, p.BaseScale, (u - 0.16f) * 2.2f);
                p.Rect.localScale = Vector3.one * scale;
                Color c = p.BaseColor;
                c.a = u > 0.68f ? Mathf.Clamp01(1f - (u - 0.68f) / 0.32f) : 1f;
                p.Label.color = c;
            }
        }

        private bool WorldToCanvasPoint(Camera cam, Vector3 worldPos, out Vector2 canvasPoint)
        {
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0f)
            {
                canvasPoint = Vector2.zero;
                return false;
            }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, sp, null, out canvasPoint);
        }

        public void RefreshTurnOrder()
        {
            if (_session == null || _turnOrderContainer == null) return;
            if (_turnBadgeText != null) _turnBadgeText.text = $"第 {Mathf.Max(1, _session.TurnNumber)} 回合";

            for (int i = _turnOrderContainer.childCount - 1; i >= 0; i--)
                Destroy(_turnOrderContainer.GetChild(i).gameObject);

            // 45-deg Diamond Portrait Badges — scales cleanly up to 7 units (4 heroes + 3 enemies)
            var order = _session.GetPredictedTurnOrder();
            float slotSize = order.Count > 5 ? 64f : 78f;
            for (int i = 0; i < order.Count; i++)
            {
                var c = order[i];
                bool isCurrent = c.IsPlayer && c.Index == _activeHeroIdx;

                var slot = new GameObject($"DiamondTurn_{i}");
                slot.transform.SetParent(_turnOrderContainer, false);
                var slotRt = slot.AddComponent<RectTransform>();
                slotRt.sizeDelta = new Vector2(slotSize, slotSize);
                var le = slot.AddComponent<LayoutElement>();
                le.minWidth = slotSize;
                le.minHeight = slotSize;
                le.preferredWidth = slotSize;
                le.preferredHeight = slotSize;

                // Diamond backdrop & mask
                var maskGo = new GameObject("DiamondMask");
                maskGo.transform.SetParent(slot.transform, false);
                StretchFull(maskGo.AddComponent<RectTransform>(), 2, 2, 2, 2);
                var maskImg = maskGo.AddComponent<Image>();
                maskImg.sprite = JRPGUiArt.DiamondMask;
                maskImg.color = c.IsPlayer ? new Color(0.14f, 0.24f, 0.56f, 0.96f) : new Color(0.32f, 0.14f, 0.24f, 0.96f);
                var mask = maskGo.AddComponent<Mask>();
                mask.showMaskGraphic = true;

                // Authentic RC1 portrait/sprite cropped inside the diamond (respects custom PortraitSprite!)
                var raw = new GameObject("Icon").AddComponent<RawImage>();
                raw.transform.SetParent(maskGo.transform, false);
                if (c.IsPlayer)
                {
                    var tex = LoadHeroAvatar(c.ActorId, out Rect uv, headCrop: true);
                    raw.texture = tex;
                    raw.uvRect = uv;
                    StretchFull(raw.rectTransform, 12, 12, 10, 12);
                }
                else
                {
                    var tex = LoadEnemyIcon(c.ActorId, out Rect enemyUv);
                    raw.texture = tex;
                    raw.uvRect = enemyUv;
                    StretchFull(raw.rectTransform, 12, 12, 10, 12);
                }

                // Crisp Diamond Rim Overlay (glowing Gold for active hero, Silver-White for others!)
                var rimGo = new GameObject("DiamondRim");
                rimGo.transform.SetParent(slot.transform, false);
                StretchFull(rimGo.AddComponent<RectTransform>(), 0, 0, 0, 0);
                var rimImg = rimGo.AddComponent<Image>();
                rimImg.sprite = isCurrent ? JRPGUiArt.DiamondFrameGold : JRPGUiArt.DiamondFrameSilver;
                rimImg.raycastTarget = false;
            }
        }

        private void BuildEnemyPlates()
        {
            if (_session == null || _overlayLayer == null) return;
            for (int i = 0; i < _session.Enemies.Count; i++)
            {
                int idx = i;
                var e = _session.Enemies[i];

                // Exact Reference Foot Bar: "HP 850/1200" cleanly above razor-thin 8px crimson HP bar!
                var footGo = new GameObject($"EnemyFootPlate_{i}");
                footGo.transform.SetParent(_overlayLayer, false);
                var footRt = footGo.AddComponent<RectTransform>();
                footRt.sizeDelta = new Vector2(168, 36);

                var hitImg = footGo.AddComponent<Image>();
                hitImg.color = new Color(0f, 0f, 0f, 0.01f);
                var btn = footGo.AddComponent<Button>();
                btn.onClick.AddListener(() => OnEnemyTargetSelected?.Invoke(idx));

                var hpLbl = MakeText("HpLbl", footGo.transform, $"HP  {e.Hp}/{e.MaxHp}", 17, TextAnchor.MiddleCenter, Color.white, false);
                AddOutline(hpLbl.gameObject);
                SetRect(hpLbl.rectTransform, 0, 1, 1, 1, 0, 0, 0, 24, 0, 0);

                var track = MakeSlicedImage("HpTrack", footGo.transform, JRPGUiArt.BarTrack, new Color(0.14f, 0.06f, 0.08f, 0.92f));
                SetRect(track.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 136, 9, 2, 0);

                var hpFill = MakeSlicedImage("HpFill", track.transform, JRPGUiArt.BarFill, HpEnemyRed);
                StretchFull(hpFill.rectTransform, 1, 1, 1, 1);

                // Overhead Vertical Golden Diamond Target Cursor (exact reference!)
                var headGo = new GameObject($"EnemyHeadCursor_{i}");
                headGo.transform.SetParent(_overlayLayer, false);
                var headRt = headGo.AddComponent<RectTransform>();
                headRt.sizeDelta = new Vector2(36, 54);
                var curImg = headGo.AddComponent<Image>();
                curImg.sprite = JRPGUiArt.TargetArrowSprite;
                curImg.preserveAspect = true;
                curImg.raycastTarget = false;

                var plate = new EnemyPlate
                {
                    Index = i,
                    FootRect = footRt,
                    HeadCursorRect = headRt,
                    HpLabel = hpLbl,
                    HpFill = hpFill,
                    DisplayedHp = e.Hp,
                };
                _enemyPlates.Add(plate);
                RefreshEnemyPlateBars(plate, e);
            }
            UpdateEnemyPlateHighlights();
        }

        private void BuildPartyCards()
        {
            if (_session == null || _partyContainer == null) return;
            int hCount = _session.Heroes.Count;
            if (_partyWindowRect != null)
            {
                float panelW = hCount <= 1 ? 370f : (hCount == 2 ? 684f : (hCount == 3 ? 880f : 1080f));
                SetRect(_partyWindowRect, 1, 0, 1, 0, -44, 0, panelW, 224, 36, 0);
            }

            float cardMinW = hCount >= 4 ? 225f : (hCount == 3 ? 245f : 250f);
            float portW = hCount >= 4 ? 58f : 74f;
            float statsLeft = hCount >= 4 ? 78f : 96f;

            for (int i = 0; i < hCount; i++)
            {
                int heroIdx = i;
                var h = _session.Heroes[i];
                var slotGo = new GameObject($"HeroSlot_{i}");
                slotGo.transform.SetParent(_partyContainer, false);

                // Luminous Golden Rounded Glow Border on Active Hero, Subtle Rim on Idle Hero!
                var slotFrame = slotGo.AddComponent<Image>();
                slotFrame.sprite = JRPGUiArt.IdleHeroFrame;
                slotFrame.type = Image.Type.Sliced;
                slotFrame.color = Color.white;

                var cardBtn = slotGo.AddComponent<Button>();
                cardBtn.transition = Selectable.Transition.None;
                cardBtn.onClick.AddListener(() => OnHeroCardClicked(heroIdx));

                var le = slotGo.AddComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = cardMinW;
                le.preferredHeight = 132f;

                // Left Portrait Box (respects PortraitSprite / BattleSprite / SpriteId!)
                var portBox = new GameObject("PortraitFrame");
                portBox.transform.SetParent(slotGo.transform, false);
                var pRt = portBox.AddComponent<RectTransform>();
                SetRect(pRt, 0, 0.5f, 0, 0.5f, 12, 0, portW, 88, 0, 0);

                var raw = new GameObject("Portrait").AddComponent<RawImage>();
                raw.transform.SetParent(portBox.transform, false);
                StretchFull(raw.rectTransform, 0, 0, 0, 0);
                var avTex = LoadHeroAvatar(h.ActorId, out Rect uvRect, headCrop: false);
                raw.texture = avTex;
                raw.uvRect = uvRect;

                // Right Stats Column — crisp unified baseline grid!
                int lv = h.SourceHero != null ? h.SourceHero.Level : 1;
                var nameTxt = MakeText("Name", slotGo.transform, h.Name, hCount >= 4 ? 19 : 21, TextAnchor.MiddleLeft, Color.white, false, bestFit: true, minBestFit: 14);
                AddShadow(nameTxt.gameObject);
                SetRect(nameTxt.rectTransform, 0, 1, 1, 1, statsLeft, -106, 0, 26, 0, -12);

                var lvTxt = MakeText("Lv", slotGo.transform, $"Lv.{lv}", 16, TextAnchor.MiddleRight, new Color(0.84f, 0.88f, 0.96f), false, bestFit: true, minBestFit: 12);
                AddShadow(lvTxt.gameObject);
                SetRect(lvTxt.rectTransform, 1, 1, 1, 1, -14, 0, 100, 26, 0, -12);

                // Row 2: HP (same vertical row box for key & value!)
                var hpKey = MakeText("HpKey", slotGo.transform, "HP", 15, TextAnchor.MiddleLeft, GoldText, false);
                SetRect(hpKey.rectTransform, 0, 1, 0, 1, statsLeft, 0, 36, 22, 0, -45);
                var hpVal = MakeText("HpVal", slotGo.transform, $"{h.Hp}/{h.MaxHp}", 17, TextAnchor.MiddleRight, Color.white, false, bestFit: true, minBestFit: 13);
                AddShadow(hpVal.gameObject);
                SetRect(hpVal.rectTransform, 0, 1, 1, 1, statsLeft + 34f, -14, 0, 22, 0, -45);

                var hpTrack = MakeSlicedImage("HpTrack", slotGo.transform, JRPGUiArt.BarTrack, JRPGUiArt.ClassicHpTrack);
                SetRect(hpTrack.rectTransform, 0, 1, 1, 1, statsLeft, -14, 0, 8, 0, -71);
                var hpFill = MakeSlicedImage("HpFill", hpTrack.transform, JRPGUiArt.BarFill, JRPGUiArt.ClassicHpFill);
                StretchFull(hpFill.rectTransform, 1, 1, 1, 1);

                // Row 3: MP (same vertical row box for key & value!)
                var mpKey = MakeText("MpKey", slotGo.transform, "MP", 15, TextAnchor.MiddleLeft, CyanText, false);
                SetRect(mpKey.rectTransform, 0, 1, 0, 1, statsLeft, 0, 36, 22, 0, -85);
                var mpVal = MakeText("MpVal", slotGo.transform, $"{h.Mp}/{h.MaxMp}", 17, TextAnchor.MiddleRight, Color.white, false, bestFit: true, minBestFit: 13);
                AddShadow(mpVal.gameObject);
                SetRect(mpVal.rectTransform, 0, 1, 1, 1, statsLeft + 34f, -14, 0, 22, 0, -85);

                var mpTrack = MakeSlicedImage("MpTrack", slotGo.transform, JRPGUiArt.BarTrack, JRPGUiArt.ClassicMpTrack);
                SetRect(mpTrack.rectTransform, 0, 1, 1, 1, statsLeft, -14, 0, 8, 0, -111);
                var mpFill = MakeSlicedImage("MpFill", mpTrack.transform, JRPGUiArt.BarFill, JRPGUiArt.ClassicMpFill);
                StretchFull(mpFill.rectTransform, 1, 1, 1, 1);

                var hc = new HeroCard
                {
                    Index = i,
                    SlotFrame = slotFrame,
                    HpFill = hpFill,
                    HpValueText = hpVal,
                    MpFill = mpFill,
                    MpValueText = mpVal,
                    LevelText = lvTxt,
                    DisplayedHp = h.Hp,
                    DisplayedMp = h.Mp,
                };
                _heroCards.Add(hc);
                RefreshHeroCardBars(hc, h);
            }
            UpdateHeroCardHighlights();
        }

        private void OnHeroCardClicked(int heroIdx)
        {
            if (!_pickingAlly || _session == null || heroIdx < 0 || heroIdx >= _session.Heroes.Count) return;
            var h = _session.Heroes[heroIdx];
            bool eligible = _allyDeadOnly ? !h.IsAlive : h.IsAlive;
            if (!eligible) return;

            var cb = _onAllyPicked;
            _pickingAlly = false;
            _onAllyPicked = null;
            _onAllyCancelled = null;
            if (_calloutBanner != null) _calloutBanner.SetActive(false);
            _calloutTimer = 0f;
            UpdateHeroCardHighlights();
            cb?.Invoke(heroIdx);
        }

        private void PopulateSkillDrawer(Combatant hero)
        {
            if (_skillListContainer == null || _db == null) return;
            for (int i = _skillListContainer.childCount - 1; i >= 0; i--)
                Destroy(_skillListContainer.GetChild(i).gameObject);

            int added = 0;
            foreach (var sid in hero.SkillsOrAi)
            {
                var sk = _db.GetItem(sid);
                if (sk == null) continue;
                int capturedId = sid;
                bool canAfford = hero.Mp >= sk.MpCost;
                bool isSupport = sk.IsSupportSkill();

                var btn = MakeCommandRow($"Skill_{sid}", _skillListContainer, $"{sk.Name}  ({sk.MpCost} MP)",
                    () => OnSkillClicked?.Invoke(capturedId), added == 0 && canAfford,
                    isSupport ? JRPGUiArt.IconPotion : JRPGUiArt.IconMagicBook, compactDrawerRow: true);
                btn.interactable = canAfford;
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 40;
                added++;
            }

            if (added == 0)
            {
                var empty = MakeText("NoSkill", _skillListContainer, "当前等级尚未习得魔法", 17, TextAnchor.MiddleCenter, new Color(0.78f, 0.84f, 0.94f), false);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            }
        }

        private void PopulateItemDrawer()
        {
            if (_itemListContainer == null || _db == null) return;
            for (int i = _itemListContainer.childCount - 1; i >= 0; i--)
                Destroy(_itemListContainer.GetChild(i).gameObject);

            int added = 0;
            if (_state != null && _state.Inventory != null)
            {
                var ids = new List<int>(_state.Inventory.Keys);
                ids.Sort();
                for (int i = 0; i < ids.Count; i++)
                {
                    int itemId = ids[i];
                    int count = _state.GetItemCount(itemId);
                    if (count <= 0) continue;
                    var item = _db.GetItem(itemId);
                    if (item == null || !item.IsBattleConsumable) continue;

                    int capturedId = itemId;
                    string tag = item.ResolveEffectKind() == "Revive" ? "复活"
                        : (item.HpRestore > 0 && item.MpRestore > 0 ? $"+{item.HpRestore}H/+{item.MpRestore}M"
                        : (item.HpRestore > 0 ? $"+{item.HpRestore}HP"
                        : (item.MpRestore > 0 ? $"+{item.MpRestore}MP" : "")));
                    string label = string.IsNullOrEmpty(tag)
                        ? $"{item.Name} ×{count}"
                        : $"{item.Name} ×{count} ({tag})";

                    var btn = MakeCommandRow($"Item_{itemId}", _itemListContainer, label,
                        () => OnItemClicked?.Invoke(capturedId), added == 0, JRPGUiArt.IconPotion, compactDrawerRow: true);
                    var le = btn.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = 40;
                    added++;
                }
            }

            if (added == 0)
            {
                var empty = MakeText("NoItem", _itemListContainer, "背包中暂无战斗消耗品", 17, TextAnchor.MiddleCenter, new Color(0.78f, 0.84f, 0.94f), false);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            }
        }

        private void RefreshHeroCardBars(HeroCard hc, Combatant h)
        {
            float hpRatio = h.MaxHp > 0 ? Mathf.Clamp01((float)hc.DisplayedHp / h.MaxHp) : 0f;
            hc.HpFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
            hc.HpFill.color = hpRatio < 0.28f ? JRPGUiArt.ClassicHpLow : JRPGUiArt.ClassicHpFill;
            hc.HpValueText.text = $"{hc.DisplayedHp}/{h.MaxHp}";

            float mpRatio = h.MaxMp > 0 ? Mathf.Clamp01((float)hc.DisplayedMp / h.MaxMp) : 0f;
            hc.MpFill.rectTransform.anchorMax = new Vector2(mpRatio, 1f);
            hc.MpValueText.text = $"{hc.DisplayedMp}/{h.MaxMp}";

            int lv = h.SourceHero != null ? h.SourceHero.Level : 1;
            if (hc.DisplayedHp <= 0)
            {
                hc.LevelText.text = "倒下";
            }
            else
            {
                string buffs = "";
                if (h.AtkBuffTurns > 0) buffs += "攻↑";
                if (h.DefBuffTurns > 0) buffs += "防↑";
                if (h.SpdBuffTurns > 0) buffs += "速↑";
                hc.LevelText.text = string.IsNullOrEmpty(buffs) ? $"Lv.{lv}" : $"{buffs} Lv.{lv}";
            }
        }

        private void RefreshEnemyPlateBars(EnemyPlate ep, Combatant e)
        {
            float hpRatio = e.MaxHp > 0 ? Mathf.Clamp01((float)ep.DisplayedHp / e.MaxHp) : 0f;
            ep.HpFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
            ep.HpLabel.text = $"HP  {ep.DisplayedHp}/{e.MaxHp}";
        }

        private void UpdateHeroCardHighlights()
        {
            for (int i = 0; i < _heroCards.Count; i++)
            {
                bool active;
                if (_pickingAlly && _session != null && i < _session.Heroes.Count)
                {
                    var h = _session.Heroes[i];
                    active = _allyDeadOnly ? !h.IsAlive : h.IsAlive;
                }
                else
                {
                    active = i == _activeHeroIdx;
                }
                _heroCards[i].SlotFrame.sprite = active ? JRPGUiArt.ActiveHeroFrame : JRPGUiArt.IdleHeroFrame;
                if (_session != null && i < _session.Heroes.Count)
                    RefreshHeroCardBars(_heroCards[i], _session.Heroes[i]);
            }
        }

        private void UpdateEnemyPlateHighlights()
        {
            for (int i = 0; i < _enemyPlates.Count; i++)
            {
                bool sel = i == _selectedEnemyIdx;
                _enemyPlates[i].HpLabel.gameObject.SetActive(sel);
            }
        }

        private Texture2D LoadTextureCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_texCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) tex.filterMode = FilterMode.Point;
            _texCache[resourcePath] = tex;
            return tex;
        }

        private Texture2D LoadHeroAvatar(int actorId, out Rect uvRect, bool headCrop)
        {
            uvRect = new Rect(0f, 0f, 1f, 1f);
            var def = _db?.GetActor(actorId);

            // 1. Designer-configured PortraitSprite takes top priority (full frame!)
            if (def != null && !string.IsNullOrEmpty(def.PortraitSprite))
            {
                var customPort = LoadTextureCached(def.PortraitSprite);
                if (customPort != null) return customPort;
            }

            // 2. HD-2D watercolor bust portrait (Resources/HD/portrait/{spriteId}) when in HD mode
            int spId = def != null && def.SpriteId > 0 ? def.SpriteId : Mathf.Clamp(actorId, 1, 5);
            var hdPortrait = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadPortrait(spId);
            if (hdPortrait != null)
            {
                uvRect = headCrop
                    ? new Rect(0.18f, 0.36f, 0.64f, 0.64f)
                    : new Rect(0.16f, 0.16f, 0.68f, 0.84f);
                return hdPortrait;
            }

            // 3. Designer-configured BattleSprite (honors SpriteGridCols/Rows or single-frame 1x1!)
            if (def != null && !string.IsNullOrEmpty(def.BattleSprite))
            {
                var customBattle = LoadTextureCached(def.BattleSprite);
                if (customBattle != null)
                {
                    int c = def.SpriteGridCols > 0 ? def.SpriteGridCols : 1;
                    int r = def.SpriteGridRows > 0 ? def.SpriteGridRows : 1;
                    if (c > 1 || r > 1)
                    {
                        float uW = 1f / c;
                        float vH = 1f / r;
                        int rowFromTop = r >= 3 ? 2 : 0;
                        float uX = RainbowEngine.Unity.HD2D.HD2DSpriteSource.GetIdleCol(c, r) * uW;
                        float hFrac = headCrop ? 0.78f : 1f;
                        uvRect = new Rect(uX, 1f - (rowFromTop + hFrac) * vH, uW, vH * hFrac);
                    }
                    return customBattle;
                }
            }

            // 4. Overworld walking sheet fallback (Retro mode or custom actor without HD portrait)
            var walk = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadWalkSheet(spId, def != null ? def.FieldSprite : null);
            var spTex = walk.Texture;
            if (spTex != null)
            {
                int cols = def != null && def.SpriteGridCols > 0 ? def.SpriteGridCols : Mathf.Max(1, walk.Cols);
                int rows = def != null && def.SpriteGridRows > 0 ? def.SpriteGridRows : Mathf.Max(1, walk.Rows);
                float uW = 1f / cols;
                float vH = 1f / rows;
                int rowFromTop = rows >= 3 ? 2 : 0;
                float uX = RainbowEngine.Unity.HD2D.HD2DSpriteSource.GetIdleCol(cols, rows) * uW;
                float hFrac = headCrop ? 0.78f : 1f;
                uvRect = new Rect(uX, 1f - (rowFromTop + hFrac) * vH, uW, vH * hFrac);
                return spTex;
            }

            // 4. Fallback to fighter portrait (honors HD/Retro toggle)
            int imgId = def != null && def.FighterImgId > 0 ? def.FighterImgId : (59 + Mathf.Clamp(actorId, 1, 5));
            return RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighterById(imgId);
        }

        private Texture2D LoadEnemyIcon(int actorId) => LoadEnemyIcon(actorId, out _);

        private Texture2D LoadEnemyIcon(int actorId, out Rect uvRect)
        {
            uvRect = new Rect(0f, 0f, 1f, 1f);
            var def = _db?.GetActor(actorId);
            if (def != null && !string.IsNullOrEmpty(def.PortraitSprite))
            {
                var p = LoadTextureCached(def.PortraitSprite);
                if (p != null) return p;
            }
            if (def != null && def.FighterImgId > 0)
            {
                var bossPort = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadBossPortrait(def.FighterImgId);
                if (bossPort != null)
                {
                    uvRect = new Rect(0.08f, 0.16f, 0.84f, 0.84f);
                    return bossPort;
                }
            }
            if (def != null)
            {
                // BattleSprite, else HD remaster, else the original fighter image.
                var fighter = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighter(def);
                if (fighter.Texture != null) return fighter.Texture;
            }
            int imgId = def != null && def.FighterImgId > 0 ? def.FighterImgId : 11;
            return RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighterById(imgId);
        }

        private void ClearDynamicElements()
        {
            for (int i = 0; i < _enemyPlates.Count; i++)
            {
                if (_enemyPlates[i].FootRect != null) Destroy(_enemyPlates[i].FootRect.gameObject);
                if (_enemyPlates[i].HeadCursorRect != null) Destroy(_enemyPlates[i].HeadCursorRect.gameObject);
            }
            _enemyPlates.Clear();

            for (int i = 0; i < _popups.Count; i++)
                if (_popups[i].Rect != null) Destroy(_popups[i].Rect.gameObject);
            _popups.Clear();

            if (_partyContainer != null)
            {
                for (int i = _partyContainer.childCount - 1; i >= 0; i--)
                    Destroy(_partyContainer.GetChild(i).gameObject);
            }
            _heroCards.Clear();
        }

        private void BuildCanvasShell()
        {
            if (_canvas != null) return;
            var cGo = new GameObject("RainbowBattleHUD_Canvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            _canvasRect = cGo.GetComponent<RectTransform>();
            // 1. World-Tracked Overlay Layer stays full-canvas so WorldToCanvasPoint matches screen space 1:1 on notched devices
            var ovGo = new GameObject("WorldOverlayLayer");
            ovGo.transform.SetParent(cGo.transform, false);
            _overlayLayer = ovGo.AddComponent<RectTransform>();
            StretchFull(_overlayLayer, 0, 0, 0, 0);

            _root = new GameObject("BattleHudRoot");
            _root.transform.SetParent(cGo.transform, false);
            StretchFull(_root.AddComponent<RectTransform>(), 0, 0, 0, 0);
            _root.AddComponent<HD2DSafeAreaFitter>();

            // 2. Top-Left Flush Chevron Turn Banner ("第 1 回合") + Rotated 45-deg Diamond Portraits (exact 1:1 reference!)
            var chevGo = new GameObject("ChevronTurnBanner");
            chevGo.transform.SetParent(_root.transform, false);
            var chevImg = chevGo.AddComponent<Image>();
            chevImg.sprite = JRPGUiArt.ChevronBanner;
            SetRect(chevImg.rectTransform, 0, 1, 0, 1, 0, 0, 276, 62, 0, -24);

            _turnBadgeText = MakeText("TurnBadge", chevGo.transform, "第 1 回合", 24, TextAnchor.MiddleCenter, Color.white, false);
            AddShadow(_turnBadgeText.gameObject);
            StretchFull(_turnBadgeText.rectTransform, 14, 38, 0, 3);

            var tlGo = new GameObject("DiamondTurnStrip");
            tlGo.transform.SetParent(_root.transform, false);
            _turnOrderRect = tlGo.AddComponent<RectTransform>();
            SetRect(_turnOrderRect, 0, 1, 0, 1, 258, 0, 560, 82, 0, -14);
            var tlLayout = tlGo.AddComponent<HorizontalLayoutGroup>();
            tlLayout.spacing = 4;
            tlLayout.childAlignment = TextAnchor.MiddleLeft;
            tlLayout.childControlWidth = true;
            tlLayout.childControlHeight = true;
            tlLayout.childForceExpandWidth = false;
            tlLayout.childForceExpandHeight = false;
            _turnOrderContainer = tlGo.transform;

            // 3. Top-Right Compact Dark-Sapphire Glass Speed Pill ("1× 原速" / "2× 倍速" + pixel stopwatch)
            var spdGo = new GameObject("BtnSpeed");
            spdGo.transform.SetParent(_root.transform, false);
            _speedBtnBg = spdGo.AddComponent<Image>();
            _speedBtnBg.sprite = JRPGUiArt.PillFrame;
            _speedBtnBg.type = Image.Type.Sliced;
            SetRect(_speedBtnBg.rectTransform, 1, 1, 1, 1, -38, 0, 212, 50, 0, -26);
            var spdBtn = spdGo.AddComponent<Button>();
            spdBtn.onClick.AddListener(() => OnToggleDoubleSpeed?.Invoke());
            _speedBtnText = MakeText("SpdLbl", spdGo.transform, "1× 原速", 20, TextAnchor.MiddleCenter, Color.white, false);
            AddShadow(_speedBtnText.gameObject);
            StretchFull(_speedBtnText.rectTransform, 18, 48, 0, 2);

            var clkImg = new GameObject("ClockIcon").AddComponent<Image>();
            clkImg.transform.SetParent(spdGo.transform, false);
            clkImg.sprite = JRPGUiArt.IconClock;
            clkImg.preserveAspect = true;
            clkImg.raycastTarget = false;
            SetRect(clkImg.rectTransform, 1, 0.5f, 1, 0.5f, -18, 0, 26, 26, 0, 0);

            // 3b. Top-Right Live VFX Pack Switcher Pill ("特效: 套B·光影" <-> "特效: 套A·经典")
            var vfxGo = new GameObject("BtnVfxPack");
            vfxGo.transform.SetParent(_root.transform, false);
            _vfxPackBtnBg = vfxGo.AddComponent<Image>();
            _vfxPackBtnBg.sprite = JRPGUiArt.PillFrame;
            _vfxPackBtnBg.type = Image.Type.Sliced;
            SetRect(_vfxPackBtnBg.rectTransform, 1, 1, 1, 1, -264, 0, 218, 50, 0, -26);
            var vfxBtn = vfxGo.AddComponent<Button>();
            _vfxPackBtnText = MakeText("VfxPackLbl", vfxGo.transform, "", 18, TextAnchor.MiddleCenter, GoldText, false, bestFit: true, minBestFit: 14);
            AddShadow(_vfxPackBtnText.gameObject);
            StretchFull(_vfxPackBtnText.rectTransform, 14, 14, 0, 2);
            RefreshVfxPackButtonVisual();
            vfxBtn.onClick.AddListener(() =>
            {
                string next = HD2DBattleVfxSystem.CycleNextPackId(HD2DBattleVfxSystem.ActiveVfxPackId);
                HD2DBattleVfxSystem.ActiveVfxPackId = next;
                RefreshVfxPackButtonVisual();
                ShowActionCallout($"已切换战斗特效 → {HD2DBattleVfxSystem.GetPackDisplayName(next)}", 1.4f);
            });

            // 3c. Octopath-Style Full-Width Ultimate Cut-In Banner (hidden until Ultimate cast)
            _ultimateCutIn = new GameObject("UltimateCutInBanner");
            _ultimateCutIn.transform.SetParent(_root.transform, false);
            _ultimateCutInCg = _ultimateCutIn.AddComponent<CanvasGroup>();
            _ultimateCutInCg.blocksRaycasts = false;
            var uBg = _ultimateCutIn.AddComponent<Image>();
            uBg.color = new Color(0.04f, 0.06f, 0.14f, 0.82f);
            uBg.raycastTarget = false;
            SetRect(uBg.rectTransform, 0, 1, 1, 1, 0, 0, 0, 108, 0, -112);

            _ultimateAccentLineTop = new GameObject("UltTrimTop").AddComponent<Image>();
            _ultimateAccentLineTop.transform.SetParent(_ultimateCutIn.transform, false);
            _ultimateAccentLineTop.color = GoldText;
            _ultimateAccentLineTop.raycastTarget = false;
            SetRect(_ultimateAccentLineTop.rectTransform, 0, 1, 1, 1, 0, 0, 0, 3, 0, 0);

            _ultimateAccentLineBot = new GameObject("UltTrimBot").AddComponent<Image>();
            _ultimateAccentLineBot.transform.SetParent(_ultimateCutIn.transform, false);
            _ultimateAccentLineBot.color = GoldText;
            _ultimateAccentLineBot.raycastTarget = false;
            SetRect(_ultimateAccentLineBot.rectTransform, 0, 0, 1, 0, 0, 0, 0, 3, 0, 0);

            _ultimateSubText = MakeText("UltSub", _ultimateCutIn.transform, "✦ 终极奥义 ✦", 20, TextAnchor.MiddleCenter, GoldText, false);
            AddShadow(_ultimateSubText.gameObject);
            SetRect(_ultimateSubText.rectTransform, 0, 1, 1, 1, 40, -40, 0, 34, 0, -8);

            _ultimateTitleText = MakeText("UltTitle", _ultimateCutIn.transform, "", 38, TextAnchor.MiddleCenter, Color.white, false, bestFit: true, minBestFit: 24);
            AddShadow(_ultimateTitleText.gameObject);
            SetRect(_ultimateTitleText.rectTransform, 0, 0, 1, 0, 40, -40, 0, 56, 12, 0);
            _ultimateCutIn.SetActive(false);

            // 3d. Full-Screen HDR Impact Flash Overlay (for Ultimate & Crit impact frames)
            var flashGo = new GameObject("ImpactFlashOverlay");
            flashGo.transform.SetParent(_root.transform, false);
            _impactFlashOverlay = flashGo.AddComponent<Image>();
            _impactFlashOverlay.color = new Color(1f, 0.95f, 0.85f, 0f);
            _impactFlashOverlay.raycastTarget = false;
            StretchFull(_impactFlashOverlay.rectTransform, 0, 0, 0, 0);
            flashGo.SetActive(false);

            // 3e. Crisp JRPG Encounter-In / Battle-Out Transition Curtain
            var curtainGo = new GameObject("EncounterCurtainOverlay");
            curtainGo.transform.SetParent(_root.transform, false);
            _encounterCurtainOverlay = curtainGo.AddComponent<Image>();
            _encounterCurtainOverlay.color = new Color(0.03f, 0.04f, 0.09f, 0f);
            _encounterCurtainOverlay.raycastTarget = false;
            StretchFull(_encounterCurtainOverlay.rectTransform, 0, 0, 0, 0);
            curtainGo.SetActive(false);

            // 4. Top-Center Action Callout Banner (transient during skill/attack execution)
            _calloutBanner = MakeRefPanel("ActionCallout", _root.transform);
            SetRect(_calloutBanner.GetComponent<RectTransform>(), 0.5f, 1, 0.5f, 1, 0, 0, 540, 54, 0, -92);
            _calloutText = MakeText("CalloutTxt", _calloutBanner.transform, "", 23, TextAnchor.MiddleCenter, GoldText, false, bestFit: true, minBestFit: 16);
            AddShadow(_calloutText.gameObject);
            StretchFull(_calloutText.rectTransform, 22, 22, 4, 4);
            _calloutBanner.SetActive(false);

            // 5. Bottom-Left Vertical Royal Sapphire Command Window (authentic 4 commands: 攻击 / 魔法 / 物品 / 逃跑)
            _commandPanel = MakeRefPanel("CommandPanel", _root.transform);
            SetRect(_commandPanel.GetComponent<RectTransform>(), 0, 0, 0, 0, 44, 0, 316, 282, 28, 0);

            _commandTitle = MakeText("CmdTitle", _commandPanel.transform, "阿凯", 23, TextAnchor.MiddleCenter, Color.white, false, bestFit: true, minBestFit: 17);
            AddShadow(_commandTitle.gameObject);
            SetRect(_commandTitle.rectTransform, 0, 1, 1, 1, 16, -16, 0, 42, 0, -4);

            // Crisp 1px silver horizontal divider under Hero Name
            var cmdDiv = new GameObject("CmdDivider").AddComponent<Image>();
            cmdDiv.transform.SetParent(_commandPanel.transform, false);
            cmdDiv.color = DividerSilver;
            SetRect(cmdDiv.rectTransform, 0, 1, 1, 1, 16, -16, 0, 1.5f, 0, -48);

            _mainCmdList = new GameObject("MainCmdList");
            _mainCmdList.transform.SetParent(_commandPanel.transform, false);
            var listCmdRt = _mainCmdList.AddComponent<RectTransform>();
            SetRect(listCmdRt, 0, 0, 1, 1, 12, -12, 0, 0, 14, -56);
            var cmdVl = _mainCmdList.AddComponent<VerticalLayoutGroup>();
            cmdVl.spacing = 6;
            cmdVl.childControlWidth = true;
            cmdVl.childControlHeight = true;
            cmdVl.childForceExpandWidth = true;
            cmdVl.childForceExpandHeight = true;

            MakeCommandRow("BtnAttack", _mainCmdList.transform, "攻击", () => OnAttackClicked?.Invoke(), true, JRPGUiArt.IconSword);
            MakeCommandRow("BtnSkill", _mainCmdList.transform, "魔法", OpenSkillDrawer, false, JRPGUiArt.IconMagicBook);
            MakeCommandRow("BtnItem", _mainCmdList.transform, "物品", OpenItemDrawer, false, JRPGUiArt.IconPotion);
            _runBtn = MakeCommandRow("BtnRun", _mainCmdList.transform, "逃跑", () => OnRunClicked?.Invoke(), false, JRPGUiArt.IconBoot);

            // Scrollable Skill & Item Sub-Drawers (RectMask2D + ScrollRect — supports 14+ skills & 10+ consumables cleanly!)
            _skillDrawer = CreateScrollableDrawer("SkillDrawer", _commandPanel.transform, out _skillListContainer, CloseSubMenus);
            _itemDrawer = CreateScrollableDrawer("ItemDrawer", _commandPanel.transform, out _itemListContainer, CloseSubMenus);

            // 6. Bottom-Right Unified Royal Sapphire Party Status Panel ("队伍状态" — dynamically scales for 1-4 heroes!)
            var partyWindow = MakeRefPanel("PartyStatusPanel", _root.transform);
            _partyWindowRect = partyWindow.GetComponent<RectTransform>();
            SetRect(_partyWindowRect, 1, 0, 1, 0, -44, 0, 684, 224, 36, 0);

            var pTitle = MakeText("PartyTitle", partyWindow.transform, "队伍状态", 21, TextAnchor.MiddleCenter, Color.white, false);
            AddShadow(pTitle.gameObject);
            SetRect(pTitle.rectTransform, 0, 1, 1, 1, 18, -18, 0, 44, 0, -4);

            var pDiv = new GameObject("PartyDivider").AddComponent<Image>();
            pDiv.transform.SetParent(partyWindow.transform, false);
            pDiv.color = DividerSilver;
            SetRect(pDiv.rectTransform, 0, 1, 1, 1, 18, -18, 0, 1.5f, 0, -52);

            var partyInner = new GameObject("PartyColumns");
            partyInner.transform.SetParent(partyWindow.transform, false);
            StretchFull(partyInner.AddComponent<RectTransform>(), 16, 16, 60, 14);
            var pLayout = partyInner.AddComponent<HorizontalLayoutGroup>();
            pLayout.spacing = 12;
            pLayout.childAlignment = TextAnchor.MiddleCenter;
            pLayout.childControlWidth = true;
            pLayout.childControlHeight = true;
            pLayout.childForceExpandWidth = true;
            pLayout.childForceExpandHeight = true;
            _partyContainer = partyInner.transform;

            // 7. Outcome Celebration Modal
            _outcomePanel = MakeRefPanel("OutcomeModal", _root.transform);
            SetRect(_outcomePanel.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 680, 320, 0, 0);

            _outcomeTitle = MakeText("OutTitle", _outcomePanel.transform, "✦ 战斗胜利 ✦", 32, TextAnchor.MiddleCenter, GoldText, false);
            AddShadow(_outcomeTitle.gameObject);
            SetRect(_outcomeTitle.rectTransform, 0, 1, 1, 1, 24, -24, 0, 58, 0, -22);

            _outcomeBody = MakeText("OutBody", _outcomePanel.transform, "", 21, TextAnchor.MiddleCenter, Color.white, false, bestFit: true, minBestFit: 16);
            _outcomeBody.lineSpacing = 1.28f;
            SetRect(_outcomeBody.rectTransform, 0, 0, 1, 1, 32, -32, 0, 0, 92, -84);

            var contGo = new GameObject("BtnContinue");
            contGo.transform.SetParent(_outcomePanel.transform, false);
            var cImg = contGo.AddComponent<Image>();
            cImg.sprite = JRPGUiArt.ButtonFrame;
            cImg.type = Image.Type.Sliced;
            cImg.color = new Color(0.20f, 0.42f, 0.85f, 0.96f);
            SetRect(cImg.rectTransform, 0.5f, 0, 0.5f, 0, 0, 0, 260, 52, 24, 0);
            contGo.AddComponent<Button>().onClick.AddListener(() => OnContinueAfterOutcome?.Invoke());
            var cTxt = MakeText("Lbl", contGo.transform, "继续冒险 ▶  [Space]", 20, TextAnchor.MiddleCenter, Color.white, false);
            AddShadow(cTxt.gameObject);
            StretchFull(cTxt.rectTransform, 8, 8, 0, 0);
            _outcomePanel.SetActive(false);
        }

        private GameObject CreateScrollableDrawer(string name, Transform parent, out Transform contentContainer, Action onBack)
        {
            var drawer = new GameObject(name);
            drawer.transform.SetParent(parent, false);
            var sdRt = drawer.AddComponent<RectTransform>();
            SetRect(sdRt, 0, 0, 1, 1, 12, -12, 0, 0, 14, -64);

            var vpGo = new GameObject("Viewport");
            vpGo.transform.SetParent(drawer.transform, false);
            var vpRt = vpGo.AddComponent<RectTransform>();
            SetRect(vpRt, 0, 0, 1, 1, 0, 0, 0, 0, 44, 0);
            vpGo.AddComponent<RectMask2D>();
            var vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.005f);

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(vpGo.transform, false);
            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var vl = contentGo.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 6;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = vpGo.AddComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;
            sr.movementType = ScrollRect.MovementType.Clamped;

            var backBtn = MakeCommandRow($"Btn{name}Back", drawer.transform, "←  返回", onBack, false, null, compactDrawerRow: true);
            var backTxt = backBtn.GetComponentInChildren<Text>();
            if (backTxt != null)
            {
                backTxt.alignment = TextAnchor.MiddleCenter;
                StretchFull(backTxt.rectTransform, 8, 8, 0, 2);
            }
            SetRect(backBtn.GetComponent<RectTransform>(), 0, 0, 0, 0, 0, 0, 136, 38, 0, 0);
            drawer.SetActive(false);

            contentContainer = contentGo.transform;
            return drawer;
        }

        private static GameObject MakeRefPanel(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.PanelFrame;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            return go;
        }

        private Button MakeCommandRow(string name, Transform parent, string label, Action onClick, bool highlighted, Sprite icon = null, bool compactDrawerRow = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = JRPGUiArt.SelectStrip;
            img.color = highlighted ? Color.white : new Color(1f, 1f, 1f, 0.01f);

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = img.color;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.95f);
            colors.pressedColor = new Color(0.85f, 0.92f, 1f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => onClick?.Invoke());

            if (highlighted && !compactDrawerRow)
            {
                var ptr = new GameObject("GoldPointer").AddComponent<Image>();
                ptr.transform.SetParent(go.transform, false);
                ptr.sprite = JRPGUiArt.GoldCursorDiamond;
                ptr.raycastTarget = false;
                SetRect(ptr.rectTransform, 0, 0.5f, 0, 0.5f, 8, 0, 20, 20, 0, 0);
            }

            float textLeft = compactDrawerRow ? 14f : 36f;
            if (icon != null)
            {
                var ic = new GameObject("Icon").AddComponent<Image>();
                ic.transform.SetParent(go.transform, false);
                ic.sprite = icon;
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                if (compactDrawerRow)
                {
                    SetRect(ic.rectTransform, 0, 0.5f, 0, 0.5f, 10, 0, 22, 22, 0, 0);
                    textLeft = 40f;
                }
                else
                {
                    SetRect(ic.rectTransform, 0, 0.5f, 0, 0.5f, 38, 0, 28, 28, 0, 0);
                    textLeft = 80f;
                }
            }

            int fs = compactDrawerRow ? 18 : 23;
            var t = MakeText("Label", go.transform, label, fs, TextAnchor.MiddleLeft, Color.white, false, bestFit: compactDrawerRow, minBestFit: 13);
            AddShadow(t.gameObject);
            StretchFull(t.rectTransform, textLeft, 10, 0, 2);
            return btn;
        }

        private static Image MakeSlicedImage(string name, Transform parent, Sprite sp, Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.color = tint;
            return img;
        }

        private Text MakeText(string name, Transform parent, string txt, int fontSize, TextAnchor align, Color color, bool bold, bool bestFit = false, int minBestFit = 12)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font != null ? _font : JRPGUiArt.GameFont;
            t.text = txt;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            // Embedded SourceHanSerifSC-SemiBold is already SemiBold — keep FontStyle.Normal unless explicitly emphasized
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            if (bestFit)
            {
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = Mathf.Max(10, minBestFit);
                t.resizeTextMaxSize = fontSize;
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
            s.effectColor = new Color(0.01f, 0.02f, 0.06f, 0.92f);
            s.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void AddOutline(GameObject go)
        {
            var o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.01f, 0.02f, 0.06f, 0.96f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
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
