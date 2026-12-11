using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RainbowEngine.Core.Database;
using RainbowEngine.Core.Models;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.HD2D;
using RainbowEngine.Unity.UI;
using UnityEditor;
using UnityEngine;

namespace RainbowEngine.Editor
{
    /// <summary>
    /// Rainbow Castle Studio — Unified Actor / Monster & Skill Presentation Timeline Workbench.
    /// Edits the exact same ContentPack JSONs (actors.json, items.json, skill_presentations.json)
    /// consumed by BattleEngine, HD2DBattleStage, HD2DBattlePresenter, and HD2DBattleVfxSystem!
    /// </summary>
    public sealed class RainbowActorSkillStudioWindow : EditorWindow
    {
        private const string PendingTestHeroKey = "RainbowStudio_PendingHeroId";
        private const string PendingTestEnemyKey = "RainbowStudio_PendingEnemyId";

        private static readonly string[] ActionStyles = { "MeleeLunge", "JumpSlam", "StepCast", "SelfAura" };
        private static readonly string[] CameraCues = { "None", "SubtleBreath", "CritBreath", "Ultimate" };
        private static readonly string[] ActorFilters = { "全部", "可操控主角", "普通怪物", "Boss" };
        private static readonly string[] EffectKinds = { "Damage", "Heal", "BuffAtk", "BuffDef", "BuffSpd", "Revive" };
        private static readonly string[] EffectKindLabels = { "伤害 (Damage)", "治疗回复 (Heal)", "提升攻击 (BuffAtk)", "提升防御 (BuffDef)", "提升速度 (BuffSpd)", "复活阵亡 (Revive)" };
        private static readonly string[] TargetScopes = { "SingleEnemy", "AllEnemies", "SingleAlly", "AllAllies", "Self", "DeadAlly" };
        private static readonly string[] TargetScopeLabels = { "敌方单体 (SingleEnemy)", "敌方全体 (AllEnemies)", "友方单体 (SingleAlly)", "友方全体 (AllAllies)", "自身 (Self)", "阵亡友方 (DeadAlly)" };

        private ContentDatabase _db;
        private string _streamingPackDir;
        private string _repoContentDir;
        private bool _dirty;
        private string _statusMessage = "";

        private int _activeTab; // 0 = Actors/Monsters, 1 = Skills & Presentation, 2 = Consumables & Equipment
        private int _actorFilterIdx;
        private int _itemFilterIdx;
        private string _actorSearch = "";
        private string _skillSearch = "";
        private string _itemSearch = "";

        private int _selectedActorId = 1;
        private int _selectedSkillId = 40;
        private int _selectedItemId = 30;
        private int _addSkillPopupIdx;

        private Vector2 _leftScroll;
        private Vector2 _rightScroll;

        private string[] _availableVfxKeys = { "slash", "fire", "hit_spark" };
        private readonly Dictionary<string, float> _vfxDurations = new Dictionary<string, float>();
        private readonly Dictionary<string, PreviewVfxAsset> _previewVfxCache = new Dictionary<string, PreviewVfxAsset>(StringComparer.OrdinalIgnoreCase);

        // Live EditMode Skill & VFX Timeline Previewer state
        private bool _previewPlaying = true;
        private bool _previewLoop = true;
        private bool _previewCompareMode = true; // Default ON so user immediately sees Set A vs Set B side by side!
        private float _previewTime;
        private float _previewSpeed = 1.0f;
        private double _lastEditorTick;
        private int _previewCasterId = 2; // Default Lisa (magic) / switchable to any ActorDef!
        private int _previewTargetId = 13; // Default Forest Guardian / switchable to any ActorDef!
        private int _draggingTimelineTarget; // 0=none, 1=playhead, 2=hitTime, 3=releaseTime
        private static readonly float[] PreviewSpeeds = { 0.25f, 0.5f, 1.0f, 2.0f };
        private static readonly string[] PreviewSpeedLabels = { "0.25× 慢放", "0.5× 半速", "1× 原速", "2× 倍速" };

        [Serializable]
        private sealed class PreviewVfxMeta
        {
            public string key;
            public float fps = 24f;
            public int frames = 6;
            public int columns = 6;
            public int rows = 1;
            public int frameW = 64;
            public int frameH = 64;
            public float pivotX = 0.5f;
            public float pivotY = 0.5f;
            public bool hasBack;
            public bool hasGlow;
            public bool hasBackGlow;
            public float worldHeight = 2.0f;
            public float targetRefHeight = 1.0f;
            public float targetFitStrength = 0.60f;
            public float minFitScale = 0.75f;
            public float maxFitScale = 1.65f;
            public string anchorMode = "feet";
            public bool defaultFlipX;
            public float[] lightColor;
        }

        private sealed class PreviewVfxAsset
        {
            public string Key;
            public Texture2D FrontColor;
            public Texture2D FrontGlow;
            public Texture2D BackColor;
            public Texture2D BackGlow;
            public int Frames = 6;
            public int Columns = 6;
            public int Rows = 1;
            public int FrameW = 64;
            public int FrameH = 64;
            public float Fps = 20f;
            public float PivotX = 0.5f;
            public float PivotY = 0.5f;
            public float WorldHeight = 2.0f;
            public float TargetRefHeight = 1.0f;
            public float TargetFitStrength = 0.60f;
            public float MinFitScale = 0.75f;
            public float MaxFitScale = 1.65f;
            public bool AnchorAtCenter;
            public bool DefaultFlipX;
            public Color LightColor = new Color(1f, 0.85f, 0.45f, 1f);
            public float Duration => Frames / Mathf.Max(6f, Fps);
        }

        [MenuItem("Rainbow Castle/角色与技能演出工坊 (Actor & Skill Studio)", false, 20)]
        public static void OpenWindow()
        {
            var win = GetWindow<RainbowActorSkillStudioWindow>("角色与技能演出工坊");
            win.minSize = new Vector2(1060, 680);
            win.Show();
        }

        [MenuItem("Rainbow Castle/⚡ 50套战斗特效实验室 (50 VFX Lab)", false, 21)]
        public static void Open50VfxLabWindow()
        {
            var win = GetWindow<RainbowActorSkillStudioWindow>("角色与技能演出工坊");
            win.minSize = new Vector2(1180, 740);
            win.position = new Rect(60, 50, 1440, 880);
            win._activeTab = 2;
            win.Show();
            win.Focus();
            win.Repaint();
        }

        [MenuItem("RainbowEngine/Effekseer/5. Open Studio ABC Compare (Peak Frame)")]
        public static void OpenComparePeakPreview()
        {
            var win = GetWindow<RainbowActorSkillStudioWindow>("角色与技能演出工坊");
            win.minSize = new Vector2(1260, 780);
            win.position = new Rect(80, 60, 1440, 860);
            win._previewVfxCache.Clear();
            win._activeTab = 1;
            win._selectedSkillId = 170; // 雷霆斩 (thunder_slash) — dramatic A/B/C showcase
            win._previewCompareMode = true;
            win._previewPlaying = false;
            win._previewTime = 0.56f;
            HD2DBattleVfxSystem.ActiveVfxPackId = HD2DBattleVfxSystem.PackOctopath;
            win.Show();
            win.Focus();
            win.Repaint();
        }

        [InitializeOnLoadMethod]
        private static void RegisterPlayModeTestHook()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool("RainbowStudio_LaunchPending", false)) return;
            SessionState.SetBool("RainbowStudio_LaunchPending", false);

            int heroId = SessionState.GetInt(PendingTestHeroKey, 1);
            int enemyId = SessionState.GetInt(PendingTestEnemyKey, 19);

            EditorApplication.delayCall += () =>
            {
                var boot = FindAnyObjectByType<HD2DVerticalSliceBootstrap>();
                if (boot != null)
                {
                    int[] heroes = heroId > 0 ? new[] { heroId, heroId == 2 ? 1 : 2 } : new[] { 1, 2 };
                    int[] enemies = enemyId > 0 ? new[] { enemyId } : new[] { 19, 15 };
                    boot.LaunchCustomTestBattle(heroes, enemies);
                }
            };
        }

        private void OnEnable()
        {
            _streamingPackDir = Path.Combine(Application.streamingAssetsPath, "ContentPacks", "rc1");
            _repoContentDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content", "rc1"));
            _lastEditorTick = EditorApplication.timeSinceStartup;
            EditorApplication.update -= OnEditorPreviewTick;
            EditorApplication.update += OnEditorPreviewTick;
            ReloadAll();
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorPreviewTick;
        }

        private void OnEditorPreviewTick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastEditorTick), 0f, 0.05f);
            _lastEditorTick = now;

            if (_activeTab != 1 || _db == null) return;
            var pres = _db.GetSkillPresentation(_selectedSkillId);
            if (pres == null) return;

            if (_previewPlaying && _draggingTimelineTarget == 0)
            {
                var vfx = GetPreviewVfx(pres.VfxKey);
                float total = ComputePreviewTotalDuration(pres, vfx);
                _previewTime += dt * _previewSpeed;
                if (_previewTime >= total)
                {
                    if (_previewLoop)
                        _previewTime = 0f;
                    else
                    {
                        _previewTime = total;
                        _previewPlaying = false;
                    }
                }
                Repaint();
            }
        }

        private void ReloadAll()
        {
            try
            {
                _db = ContentDatabase.LoadFromDirectory(_streamingPackDir);
                _previewVfxCache.Clear();
                ScanAvailableVfxKeys();
                _dirty = false;
                _statusMessage = $"已加载 {_db.Actors.Count} 个角色/怪物、{_db.SkillPresentations.Count} 套技能演出、{_availableVfxKeys.Length} 套 pixelfx 特效。";
            }
            catch (Exception ex)
            {
                _statusMessage = $"加载失败: {ex.Message}";
            }
        }

        private void ScanAvailableVfxKeys()
        {
            var keys = new List<string>();
            _vfxDurations.Clear();
            string vfxDir = Path.Combine(Application.dataPath, "Resources", "VFX", "Flipbooks");
            if (Directory.Exists(vfxDir))
            {
                foreach (var jf in Directory.GetFiles(vfxDir, "*.json").OrderBy(x => x))
                {
                    string key = Path.GetFileNameWithoutExtension(jf);
                    keys.Add(key);
                    try
                    {
                        var meta = JsonUtility.FromJson<VfxDurationProbe>(File.ReadAllText(jf));
                        if (meta != null && meta.frames > 0 && meta.fps > 0)
                            _vfxDurations[key] = meta.frames / meta.fps;
                    }
                    catch { }
                }
            }
            if (keys.Count == 0) keys.Add("slash");
            _availableVfxKeys = keys.ToArray();
        }

        [Serializable]
        private sealed class VfxDurationProbe
        {
            public int frames;
            public float fps;
        }

        private void SaveAll()
        {
            if (_db == null) return;
            _db.SaveMutableTables(_streamingPackDir, _repoContentDir);
            AssetDatabase.Refresh();
            _dirty = false;
            _statusMessage = $"已保存至 StreamingAssets/ContentPacks/rc1 与 content/rc1（{DateTime.Now:HH:mm:ss}）";

            if (Application.isPlaying)
            {
                var boot = FindAnyObjectByType<HD2DVerticalSliceBootstrap>();
                boot?.ReloadContentDatabaseFromDisk();
            }
        }

        private void OnGUI()
        {
            if (_db == null)
            {
                EditorGUILayout.HelpBox(_statusMessage, MessageType.Warning);
                if (GUILayout.Button("重试加载 ContentPack", GUILayout.Height(30))) ReloadAll();
                return;
            }

            DrawTopToolbar();

            if (_activeTab == 0)
                DrawActorsTab();
            else if (_activeTab == 1)
                DrawSkillsTab();
            else if (_activeTab == 2)
                Draw50VfxLabTab();
            else
                DrawItemsTab();

            DrawStatusBar();
        }

        private void DrawTopToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _activeTab = GUILayout.Toolbar(_activeTab, new[] { "🎭 角色 / 怪物库", "✨ 技能与演出时间轴", "⚡ 50套特效实验室", "🧪 消耗品与装备" }, EditorStyles.toolbarButton, GUILayout.Width(580));
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("🔄 重新加载", EditorStyles.toolbarButton, GUILayout.Width(84)))
            {
                ReloadAll();
            }

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = _dirty ? new Color(1f, 0.78f, 0.30f) : new Color(0.55f, 0.92f, 0.65f);
            if (GUILayout.Button(_dirty ? "💾 保存配置 *" : "💾 保存配置", EditorStyles.toolbarButton, GUILayout.Width(104)))
            {
                SaveAll();
            }
            GUI.backgroundColor = prevBg;
            EditorGUILayout.EndHorizontal();
        }

        private void DrawStatusBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField(_statusMessage, EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        // ==================== TAB 1: UNIFIED ACTORS & MONSTERS ====================
        private void DrawActorsTab()
        {
            EditorGUILayout.BeginHorizontal();

            // Left List Pane
            EditorGUILayout.BeginVertical(GUILayout.Width(285));
            _actorFilterIdx = GUILayout.Toolbar(_actorFilterIdx, ActorFilters);
            _actorSearch = EditorGUILayout.TextField(_actorSearch, EditorStyles.toolbarSearchField);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ 新建主角")) CreateNewActor(true, false);
            if (GUILayout.Button("+ 新建怪物")) CreateNewActor(false, false);
            if (GUILayout.Button("+ Boss")) CreateNewActor(false, true);
            EditorGUILayout.EndHorizontal();

            var filtered = _db.Actors.Values
                .Where(a =>
                {
                    if (_actorFilterIdx == 1 && !a.IsPlayable) return false;
                    if (_actorFilterIdx == 2 && (a.IsPlayable || a.IsBoss)) return false;
                    if (_actorFilterIdx == 3 && !a.IsBoss) return false;
                    if (!string.IsNullOrWhiteSpace(_actorSearch))
                    {
                        string q = _actorSearch.Trim();
                        bool match = (a.Name != null && a.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                                  || a.Id.ToString().Contains(q);
                        if (!match) return false;
                    }
                    return true;
                })
                .OrderBy(a => a.IsPlayable ? 0 : (a.IsBoss ? 1 : 2))
                .ThenBy(a => a.Id)
                .ToList();

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll, EditorStyles.helpBox);
            foreach (var a in filtered)
            {
                bool sel = a.Id == _selectedActorId;
                Color oldBg = GUI.backgroundColor;
                if (sel) GUI.backgroundColor = new Color(0.35f, 0.65f, 1f);
                string tag = a.IsPlayable ? "[主角]" : (a.IsBoss ? "[Boss]" : "[怪物]");
                if (GUILayout.Button($"{tag} #{a.Id}  {a.Name}  (HP {a.MaxHp})", EditorStyles.miniButtonLeft, GUILayout.Height(24)))
                {
                    _selectedActorId = a.Id;
                    GUI.FocusControl(null);
                }
                GUI.backgroundColor = oldBg;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            // Right Inspector Pane
            EditorGUILayout.BeginVertical();
            var actor = _db.GetActor(_selectedActorId);
            if (actor == null)
            {
                EditorGUILayout.HelpBox("请在左侧选择一个角色或怪物，或点击上方新建。", MessageType.Info);
            }
            else
            {
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
                DrawActorInspector(actor);
                EditorGUILayout.EndScrollView();
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawActorInspector(ActorDef actor)
        {
            EditorGUI.BeginChangeCheck();

            // Header + Live Pixel Art Preview
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            DrawActorSpritePreview(actor);

            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField($"#{actor.Id}  {actor.Name}", EditorStyles.boldLabel);
            actor.Name = EditorGUILayout.TextField("名称", actor.Name);
            actor.IsPlayable = EditorGUILayout.Toggle("玩家可操控 (Playable)", actor.IsPlayable);
            actor.IsBoss = EditorGUILayout.Toggle("Boss / 精英体型", actor.IsBoss);
            actor.ClassName = EditorGUILayout.TextField("职业 / 种族标签", actor.ClassName);
            actor.Element = EditorGUILayout.TextField("元素属性", actor.Element);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("📋 复制为新单位", GUILayout.Height(24))) DuplicateActor(actor);
            GUI.backgroundColor = new Color(0.95f, 0.45f, 0.45f);
            if (GUILayout.Button("🗑 删除", GUILayout.Width(72), GUILayout.Height(24)))
            {
                if (EditorUtility.DisplayDialog("确认删除", $"确定删除 #{actor.Id} {actor.Name}？", "删除", "取消"))
                {
                    _db.RemoveActor(actor.Id);
                    _dirty = true;
                    GUI.backgroundColor = Color.white;
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    EditorGUILayout.EndHorizontal();
                    return;
                }
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            // Visual & Presentation Settings
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("外观与战斗舞台配置", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            actor.SpriteId = EditorGUILayout.IntField("行走/主角图集 ID (Retro/sprite)", actor.SpriteId);
            actor.FighterImgId = EditorGUILayout.IntField("战斗立绘 ID (Retro/fighter)", actor.FighterImgId);
            actor.BattleSprite = EditorGUILayout.TextField("自定义战斗贴图路径 (可选)", actor.BattleSprite ?? "");
            actor.PortraitSprite = EditorGUILayout.TextField("自定义头像路径 (可选)", actor.PortraitSprite ?? "");
            actor.FieldSprite = EditorGUILayout.TextField("高清行走图路径 (像素高清化流水线写入)", actor.FieldSprite ?? "");
            actor.SpritePixelScale = EditorGUILayout.FloatField("高清贴图倍数 (0/1=原版)", actor.SpritePixelScale);
            EditorGUILayout.BeginHorizontal();
            actor.SpriteGridCols = EditorGUILayout.IntField("贴图列数 (0=自动)", actor.SpriteGridCols);
            actor.SpriteGridRows = EditorGUILayout.IntField("贴图行数 (0=自动)", actor.SpriteGridRows);
            EditorGUILayout.EndHorizontal();
            actor.BattleWorldHeight = EditorGUILayout.Slider("3D 战斗身高 (0=自动校准)", actor.BattleWorldHeight, 0f, 3.2f);
            actor.BasicAttackPresentationId = EditorGUILayout.IntField("普攻演出 ID (0=默认, -10=怪普攻)", actor.BasicAttackPresentationId);
            EditorGUILayout.EndVertical();

            // Core Combat Stats
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("基础战斗数值（由 BattleEngine 统一规则运算）", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            actor.Level = EditorGUILayout.IntField("等级 Level", actor.Level);
            actor.ClassId = EditorGUILayout.IntField("成长职业 ID", actor.ClassId);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            actor.MaxHp = EditorGUILayout.IntField("最大 HP", actor.MaxHp);
            actor.MaxMp = EditorGUILayout.IntField("最大 MP", actor.MaxMp);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            actor.Atk = EditorGUILayout.IntField("攻击 ATK", actor.Atk);
            actor.Def = EditorGUILayout.IntField("防御 DEF", actor.Def);
            actor.Spd = EditorGUILayout.IntField("速度 SPD", actor.Spd);
            EditorGUILayout.EndHorizontal();
            if (!actor.IsPlayable)
            {
                EditorGUILayout.BeginHorizontal();
                actor.ExpReward = EditorGUILayout.IntField("击败经验 EXP", actor.ExpReward);
                actor.GoldReward = EditorGUILayout.IntField("击败金币 Gold", actor.GoldReward);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();

            // Unified Skills / AI Sequence Table
            EditorGUILayout.Space(6);
            string skillTitle = actor.IsPlayable ? "角色掌握的招式 / 魔法列表" : "怪物 AI 回合出招循环序列 (0 = 普攻)";
            EditorGUILayout.LabelField(skillTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            if (actor.SkillsOrAi == null) actor.SkillsOrAi = new List<int>();

            int removeAt = -1;
            for (int i = 0; i < actor.SkillsOrAi.Count; i++)
            {
                int sid = actor.SkillsOrAi[i];
                var item = sid > 0 ? _db.GetItem(sid) : null;
                var pres = _db.ResolveSkillPresentation(sid, actor.IsPlayable, false, item != null && item.IsSupportSkill(), actor.BasicAttackPresentationId);

                EditorGUILayout.BeginHorizontal();
                string label = sid == 0
                    ? $"[{i + 1}] #0 普通攻击"
                    : $"[{i + 1}] #{sid} {(item != null ? item.Name : "未知技能")} (MP:{item?.MpCost ?? 0} 威力:{item?.Power ?? 0})";
                EditorGUILayout.LabelField(label, GUILayout.MinWidth(240));
                EditorGUILayout.LabelField($"动作:{pres.ActionStyle} | 特效:{pres.VfxKey} | 命中:{pres.HitTime:F2}s", EditorStyles.miniLabel);
                if (GUILayout.Button("调演出", GUILayout.Width(58)))
                {
                    _selectedSkillId = sid == 0 ? (actor.IsPlayable ? 0 : -10) : sid;
                    _activeTab = 1;
                }
                if (GUILayout.Button("×", GUILayout.Width(24))) removeAt = i;
                EditorGUILayout.EndHorizontal();
            }
            if (removeAt >= 0)
            {
                actor.SkillsOrAi.RemoveAt(removeAt);
                _dirty = true;
            }

            // Add Skill Bar (uses ItemDef.IsSkill so 0-MP skills are selectable too!)
            var allSkills = _db.Items.Values.Where(x => x.IsSkill).OrderBy(x => x.Id).ToList();
            var skillOptions = new List<string> { "#0 普通攻击 (AI 占位)" };
            skillOptions.AddRange(allSkills.Select(s => $"#{s.Id} {s.Name} (MP:{s.MpCost}, 威力:{s.Power})"));
            _addSkillPopupIdx = Mathf.Clamp(_addSkillPopupIdx, 0, skillOptions.Count - 1);

            EditorGUILayout.BeginHorizontal();
            _addSkillPopupIdx = EditorGUILayout.Popup("添加招式", _addSkillPopupIdx, skillOptions.ToArray());
            if (GUILayout.Button("+ 添加", GUILayout.Width(72)))
            {
                int newSid = _addSkillPopupIdx == 0 ? 0 : allSkills[_addSkillPopupIdx - 1].Id;
                actor.SkillsOrAi.Add(newSid);
                _dirty = true;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            // Hero 8-Pose Battle Sheet Strip (battle_1..5.png)
            if (actor.IsPlayable && actor.SpriteId >= 1 && actor.SpriteId <= 5)
            {
                var poseSheet = Resources.Load<Texture2D>($"HD/sprite/battle_{actor.SpriteId}");
                if (poseSheet != null)
                {
                    EditorGUILayout.Space(6);
                    EditorGUILayout.LabelField("⚔️ 主角专属 8 姿势战斗动作表 (HD/sprite/battle_" + actor.SpriteId + ".png · 768×88 1:1像素锁格)", EditorStyles.boldLabel);
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    string[] poseNames = { "0:蓄力", "1:挥击", "2:咏唱", "3:释放", "4:格挡", "5:受击", "6:胜利", "7:备战" };
                    Rect stripR = GUILayoutUtility.GetRect(10f, 108f, GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(stripR, new Color(0.08f, 0.11f, 0.17f, 1f));
                    float cw = stripR.width / 8f;
                    for (int pIdx = 0; pIdx < 8; pIdx++)
                    {
                        Rect cell = new Rect(stripR.x + pIdx * cw + 2f, stripR.y + 4f, cw - 4f, stripR.height - 22f);
                        float aspect = 96f / 88f;
                        float dh = Mathf.Min(cell.height, cell.width / aspect);
                        float dw = dh * aspect;
                        Rect drawR = new Rect(cell.x + (cell.width - dw) * 0.5f, cell.y + (cell.height - dh) * 0.5f, dw, dh);
                        GUI.DrawTextureWithTexCoords(drawR, poseSheet, new Rect(pIdx / 8f, 0f, 1f / 8f, 1f));
                        GUI.Label(new Rect(stripR.x + pIdx * cw, stripR.yMax - 18f, cw, 16f), poseNames[pIdx], EditorStyles.centeredGreyMiniLabel);
                    }
                    EditorGUILayout.EndVertical();
                }
            }

            // Monster Drops Table
            if (!actor.IsPlayable)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("战利品掉落表 (Drops)", EditorStyles.boldLabel);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                if (actor.Drops == null) actor.Drops = new List<DropEntry>();
                int dropRemove = -1;
                for (int i = 0; i < actor.Drops.Count; i++)
                {
                    var d = actor.Drops[i];
                    var di = _db.GetItem(d.ItemId);
                    EditorGUILayout.BeginHorizontal();
                    d.ItemId = EditorGUILayout.IntField($"物品 ID ({di?.Name ?? "?"})", d.ItemId);
                    d.ChancePercent = EditorGUILayout.IntSlider("掉率%", d.ChancePercent, 1, 100);
                    if (GUILayout.Button("×", GUILayout.Width(24))) dropRemove = i;
                    EditorGUILayout.EndHorizontal();
                }
                if (dropRemove >= 0) { actor.Drops.RemoveAt(dropRemove); _dirty = true; }
                if (GUILayout.Button("+ 添加掉落项", GUILayout.Width(110)))
                {
                    actor.Drops.Add(new DropEntry { ItemId = 30, ChancePercent = 25 });
                    _dirty = true;
                }
                EditorGUILayout.EndVertical();
            }

            if (EditorGUI.EndChangeCheck()) _dirty = true;

            // Live 3D Battle Stage Debug Launch!
            EditorGUILayout.Space(10);
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.32f, 0.78f, 1.0f);
            if (GUILayout.Button($"⚔️ 保存并在 3D 战斗舞台实机测试「{actor.Name}」", GUILayout.Height(34)))
            {
                SaveAll();
                LaunchLiveBattleTest(actor);
            }
            GUI.backgroundColor = oldBg;
        }

        private void DrawActorSpritePreview(ActorDef actor)
        {
            Rect box = GUILayoutUtility.GetRect(96, 116, GUILayout.Width(96), GUILayout.Height(116));
            EditorGUI.DrawRect(box, new Color(0.11f, 0.14f, 0.24f, 1f));

            Texture2D tex = null;
            Rect uv = new Rect(0, 0, 1, 1);
            if (!string.IsNullOrEmpty(actor.BattleSprite))
            {
                tex = Resources.Load<Texture2D>(actor.BattleSprite);
            }
            else if (actor.IsPlayable && actor.SpriteId > 0)
            {
                var walk = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadWalkSheet(actor.SpriteId, actor.FieldSprite);
                tex = walk.Texture;
                if (tex != null)
                {
                    int cols = Mathf.Max(1, walk.Cols);
                    int rows = Mathf.Max(1, walk.Rows);
                    // Preview facing-left idle frame (row 3 from top -> bottom row in UV)
                    uv = new Rect(walk.IdleCol * (1f / cols), 0f, 1f / cols, 1f / rows);
                }
            }
            else if (actor.FighterImgId > 0)
            {
                tex = Resources.Load<Texture2D>($"Retro/fighter/{actor.FighterImgId}");
            }

            if (tex != null)
            {
                float srcW = tex.width * uv.width;
                float srcH = tex.height * uv.height;
                float aspect = srcH > 0 ? srcW / srcH : 1f;
                float drawH = box.height - 12f;
                float drawW = drawH * aspect;
                if (drawW > box.width - 12f)
                {
                    drawW = box.width - 12f;
                    drawH = drawW / Mathf.Max(0.1f, aspect);
                }
                Rect drawRect = new Rect(
                    box.x + (box.width - drawW) * 0.5f,
                    box.y + (box.height - drawH) * 0.5f,
                    drawW, drawH);
                GUI.DrawTextureWithTexCoords(drawRect, tex, uv, true);
            }
            else
            {
                GUI.Label(box, "无预览图", EditorStyles.centeredGreyMiniLabel);
            }
        }

        private void CreateNewActor(bool playable, bool isBoss)
        {
            int nextId = _db.Actors.Count > 0 ? _db.Actors.Keys.Max() + 1 : 100;
            if (nextId < 100) nextId = 100;
            var actor = new ActorDef
            {
                Id = nextId,
                Name = playable ? $"新英雄_{nextId}" : (isBoss ? $"新Boss_{nextId}" : $"新怪物_{nextId}"),
                IsPlayable = playable,
                IsBoss = isBoss,
                ClassId = playable ? 1 : 0,
                ClassName = playable ? "冒险者" : (isBoss ? "首领" : "魔物"),
                SpriteId = playable ? 1 : 0,
                FighterImgId = playable ? 60 : 19,
                Level = playable ? 5 : 1,
                MaxHp = playable ? 120 : (isBoss ? 600 : 80),
                MaxMp = playable ? 40 : 30,
                Atk = playable ? 32 : (isBoss ? 48 : 22),
                Def = playable ? 18 : (isBoss ? 24 : 10),
                Spd = playable ? 20 : 14,
                ExpReward = playable ? 0 : (isBoss ? 300 : 35),
                GoldReward = playable ? 0 : (isBoss ? 500 : 40),
                SkillsOrAi = playable ? new List<int> { 40, 57 } : new List<int> { 0, 40, 0 },
                BattleWorldHeight = playable ? 0.86f : (isBoss ? 1.82f : 0.85f),
            };
            _db.UpsertActor(actor);
            _selectedActorId = actor.Id;
            _dirty = true;
            _statusMessage = $"已创建新单位 #{actor.Id} {actor.Name}（记得点击右上角保存）";
        }

        private void DuplicateActor(ActorDef src)
        {
            int nextId = Math.Max(100, _db.Actors.Keys.Max() + 1);
            var copy = new ActorDef
            {
                Id = nextId,
                Name = src.Name + "_副本",
                IsPlayable = src.IsPlayable,
                IsBoss = src.IsBoss,
                ClassId = src.ClassId,
                ClassName = src.ClassName,
                GrowthProfile = src.GrowthProfile,
                FighterImgId = src.FighterImgId,
                SpriteId = src.SpriteId,
                Level = src.Level,
                MaxHp = src.MaxHp,
                MaxMp = src.MaxMp,
                Atk = src.Atk,
                Def = src.Def,
                Spd = src.Spd,
                ExpReward = src.ExpReward,
                GoldReward = src.GoldReward,
                SkillsOrAi = new List<int>(src.SkillsOrAi ?? new List<int>()),
                Element = src.Element,
                PortraitSprite = src.PortraitSprite,
                BattleSprite = src.BattleSprite,
                FieldSprite = src.FieldSprite,
                SpritePixelScale = src.SpritePixelScale,
                BattleWorldHeight = src.BattleWorldHeight,
                BasicAttackPresentationId = src.BasicAttackPresentationId,
            };
            _db.UpsertActor(copy);
            _selectedActorId = copy.Id;
            _dirty = true;
            _statusMessage = $"已复制为 #{copy.Id} {copy.Name}";
        }

        private void LaunchLiveBattleTest(ActorDef actor)
        {
            int defaultHeroId = (_db.BattleConfig?.DemoHeroIds != null && _db.BattleConfig.DemoHeroIds.Count > 0)
                ? _db.BattleConfig.DemoHeroIds[0]
                : (_db.Actors.Values.FirstOrDefault(a => a.IsPlayable)?.Id ?? 1);
            int defaultEnemyId = (_db.BattleConfig?.DemoEnemyIds != null && _db.BattleConfig.DemoEnemyIds.Count > 0)
                ? _db.BattleConfig.DemoEnemyIds[0]
                : (_db.Actors.Values.FirstOrDefault(a => !a.IsPlayable)?.Id ?? 11);

            int heroId = actor.IsPlayable ? actor.Id : defaultHeroId;
            int enemyId = actor.IsPlayable ? defaultEnemyId : actor.Id;

            if (Application.isPlaying)
            {
                var boot = FindAnyObjectByType<HD2DVerticalSliceBootstrap>();
                if (boot != null)
                {
                    var heroIds = new List<int> { heroId };
                    var partner = _db.Actors.Values.FirstOrDefault(a => a.IsPlayable && a.Id != heroId);
                    if (partner != null) heroIds.Add(partner.Id);
                    boot.LaunchCustomTestBattle(heroIds.ToArray(), new[] { enemyId });
                    _statusMessage = $"已在实机战斗舞台启动测试：Hero #{heroId} vs Enemy #{enemyId}";
                }
                else
                {
                    _statusMessage = "当前场景未找到 HD2DVerticalSliceBootstrap，请先打开主探索场景。";
                }
            }
            else
            {
                SessionState.SetInt(PendingTestHeroKey, heroId);
                SessionState.SetInt(PendingTestEnemyKey, enemyId);
                SessionState.SetBool("RainbowStudio_LaunchPending", true);
                EditorApplication.isPlaying = true;
            }
        }

        // ==================== TAB 3: CONSUMABLES & EQUIPMENT ====================
        private void DrawItemsTab()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical(GUILayout.Width(295));
            _itemFilterIdx = GUILayout.Toolbar(_itemFilterIdx, new[] { "战斗消耗品", "武器与装备" });
            _itemSearch = EditorGUILayout.TextField(_itemSearch, EditorStyles.toolbarSearchField);

            var items = _db.Items.Values
                .Where(x => _itemFilterIdx == 0 ? x.IsBattleConsumable : x.IsEquipment)
                .Where(x => string.IsNullOrWhiteSpace(_itemSearch)
                    || (x.Name != null && x.Name.IndexOf(_itemSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                    || x.Id.ToString().Contains(_itemSearch.Trim()))
                .OrderBy(x => x.Id)
                .ToList();

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll, EditorStyles.helpBox);
            foreach (var it in items)
            {
                bool sel = it.Id == _selectedItemId;
                Color oldBg = GUI.backgroundColor;
                if (sel) GUI.backgroundColor = new Color(0.35f, 0.85f, 0.55f);
                if (GUILayout.Button($"#{it.Id}  {it.Name}", EditorStyles.miniButtonLeft, GUILayout.Height(24)))
                {
                    _selectedItemId = it.Id;
                    GUI.FocusControl(null);
                }
                GUI.backgroundColor = oldBg;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            EditorGUILayout.BeginVertical();
            var item = _db.GetItem(_selectedItemId);
            if (item == null)
            {
                EditorGUILayout.HelpBox("请在左侧选择消耗品或装备。", MessageType.Info);
            }
            else
            {
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.LabelField($"#{item.Id}  {item.Name}", EditorStyles.boldLabel);
                item.Name = EditorGUILayout.TextField("名称", item.Name);
                item.Price = EditorGUILayout.IntField("价格 (Gold)", item.Price);
                item.Desc = EditorGUILayout.TextField("描述", item.Desc ?? "");

                if (item.IsBattleConsumable)
                {
                    EditorGUILayout.Space(6);
                    EditorGUILayout.LabelField("战斗消耗品效果", EditorStyles.boldLabel);
                    item.HpRestore = EditorGUILayout.IntField("回复 HP", item.HpRestore);
                    item.MpRestore = EditorGUILayout.IntField("回复 MP", item.MpRestore);
                    int kindIdx = Math.Max(0, Array.IndexOf(EffectKinds, item.ResolveEffectKind()));
                    kindIdx = EditorGUILayout.Popup("效果类型", kindIdx, EffectKindLabels);
                    item.EffectKind = EffectKinds[kindIdx];
                    int scopeIdx = Math.Max(0, Array.IndexOf(TargetScopes, item.ResolveTargetScope()));
                    scopeIdx = EditorGUILayout.Popup("目标范围", scopeIdx, TargetScopeLabels);
                    item.TargetScope = TargetScopes[scopeIdx];
                }
                else if (item.IsEquipment)
                {
                    EditorGUILayout.Space(6);
                    EditorGUILayout.LabelField("装备属性加成（公式：((基础+固定)*百分比)/100）", EditorStyles.boldLabel);
                    item.ClassMask = EditorGUILayout.IntField("职业限制 (0=全职业)", item.ClassMask);
                    if (item.EquipBonuses == null) item.EquipBonuses = new List<EquipBonusEntry>();
                    int rm = -1;
                    for (int i = 0; i < item.EquipBonuses.Count; i++)
                    {
                        var b = item.EquipBonuses[i];
                        EditorGUILayout.BeginHorizontal();
                        b.StatIdx = EditorGUILayout.IntField("属性(2H/4M/6攻/7防/8速)", b.StatIdx);
                        b.Delta = EditorGUILayout.IntField("数值", b.Delta);
                        b.IsPercent = EditorGUILayout.Toggle("百分比", b.IsPercent, GUILayout.Width(90));
                        if (GUILayout.Button("×", GUILayout.Width(24))) rm = i;
                        EditorGUILayout.EndHorizontal();
                    }
                    if (rm >= 0) { item.EquipBonuses.RemoveAt(rm); _dirty = true; }
                    if (GUILayout.Button("+ 添加属性词条", GUILayout.Width(120)))
                    {
                        item.EquipBonuses.Add(new EquipBonusEntry { StatIdx = 6, Delta = 10, IsPercent = false });
                        _dirty = true;
                    }
                }
                if (EditorGUI.EndChangeCheck()) _dirty = true;
                EditorGUILayout.EndScrollView();
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        // ==================== TAB 2: SKILLS & PRESENTATION TIMELINE ====================
        private void DrawSkillsTab()
        {
            EditorGUILayout.BeginHorizontal();

            // Left Skill List
            EditorGUILayout.BeginVertical(GUILayout.Width(295));
            _skillSearch = EditorGUILayout.TextField(_skillSearch, EditorStyles.toolbarSearchField);
            if (GUILayout.Button("+ 新建自定义技能 & 演出时间轴")) CreateNewSkillAndPresentation();

            var list = _db.SkillPresentations.Values
                .Where(p => string.IsNullOrWhiteSpace(_skillSearch)
                    || (p.Label != null && p.Label.IndexOf(_skillSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                    || p.SkillId.ToString().Contains(_skillSearch.Trim())
                    || (p.VfxKey != null && p.VfxKey.IndexOf(_skillSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderBy(p => p.SkillId)
                .ToList();

            _leftScroll = EditorGUILayout.BeginScrollView(_leftScroll, EditorStyles.helpBox);
            foreach (var p in list)
            {
                bool sel = p.SkillId == _selectedSkillId;
                Color oldBg = GUI.backgroundColor;
                if (sel) GUI.backgroundColor = new Color(0.96f, 0.72f, 0.28f);
                if (GUILayout.Button($"#{p.SkillId}  {p.Label}  [{p.VfxKey}]", EditorStyles.miniButtonLeft, GUILayout.Height(24)))
                {
                    _selectedSkillId = p.SkillId;
                    _previewTime = 0f;
                    _previewPlaying = true;
                    GUI.FocusControl(null);
                }
                GUI.backgroundColor = oldBg;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            // Right Presentation Inspector
            EditorGUILayout.BeginVertical();
            var pres = _db.GetSkillPresentation(_selectedSkillId);
            if (pres == null)
            {
                EditorGUILayout.HelpBox("请在左侧选择一个技能或演出模板。", MessageType.Info);
            }
            else
            {
                _rightScroll = EditorGUILayout.BeginScrollView(_rightScroll);
                DrawSkillPresentationInspector(pres);
                EditorGUILayout.EndScrollView();
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawSkillPresentationInspector(SkillPresentationDef pres)
        {
            var item = pres.SkillId > 0 ? _db.GetItem(pres.SkillId) : null;
            var vfx = GetPreviewVfx(pres.VfxKey);

            // ========== LIVE INTERACTIVE PREVIEW STAGE & SCRUBBING TIMELINE (TOP OF INSPECTOR!) ==========
            DrawLiveSkillPreviewAndTimeline(pres, item, vfx);

            EditorGUILayout.Space(8);
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField($"技能演出配置  #{pres.SkillId} — {pres.Label}", EditorStyles.boldLabel);

            // If linked to an actual ItemDef skill in items.json, edit its semantic combat config right here too!
            if (item != null)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("关联技能规则与数值（items.json — 100% 配置驱动，零硬编码）", EditorStyles.miniBoldLabel);
                item.Name = EditorGUILayout.TextField("技能名称", item.Name);
                pres.Label = item.Name;

                string curKind = item.ResolveEffectKind();
                int kindIdx = Math.Max(0, Array.IndexOf(EffectKinds, curKind));
                kindIdx = EditorGUILayout.Popup("效果类型 (EffectKind)", kindIdx, EffectKindLabels);
                item.EffectKind = EffectKinds[kindIdx];

                string curScope = item.ResolveTargetScope();
                int scopeIdx = Math.Max(0, Array.IndexOf(TargetScopes, curScope));
                scopeIdx = EditorGUILayout.Popup("目标范围 (TargetScope)", scopeIdx, TargetScopeLabels);
                item.TargetScope = TargetScopes[scopeIdx];

                EditorGUILayout.BeginHorizontal();
                item.MpCost = EditorGUILayout.IntField("耗蓝 MP", item.MpCost);
                if (item.EffectKind == "Damage" || item.EffectKind == "Heal" || item.EffectKind == "Revive")
                {
                    item.Power = EditorGUILayout.IntField(item.EffectKind == "Damage" ? "威力 (负值=伤害)" : "回复量 (正值)", item.Power);
                }
                else
                {
                    item.BuffFlatBonus = EditorGUILayout.IntField("固定属性加成 (+)", item.BuffFlatBonus);
                    item.BuffTurns = EditorGUILayout.IntField("持续回合", Math.Max(1, item.BuffTurns));
                }
                EditorGUILayout.EndHorizontal();

                // Guardrail warning if a support skill has an offensive melee style!
                if (item.IsSupportSkill() && (pres.ActionStyle == "MeleeLunge" || pres.ActionStyle == "JumpSlam"))
                {
                    EditorGUILayout.HelpBox("提示：这是一个友方辅助/治疗/增益技能，当前动作模板为近战扑击（运行时会自动保护为原地结印 SelfAura，建议直接改为 SelfAura）。", MessageType.Warning);
                }
                EditorGUILayout.EndVertical();
            }
            else
            {
                pres.Label = EditorGUILayout.TextField("演出预设名称", pres.Label);
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("动作模板 & pixelfx 特效绑定", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            int styleIdx = Math.Max(0, Array.IndexOf(ActionStyles, pres.ActionStyle));
            int nextStyleIdx = EditorGUILayout.Popup("起手动作模板 (ActionStyle)", styleIdx, ActionStyles);
            if (nextStyleIdx != styleIdx)
            {
                pres.ActionStyle = ActionStyles[nextStyleIdx];
                _previewTime = 0f;
                _previewPlaying = true;
            }

            int vfxIdx = Math.Max(0, Array.IndexOf(_availableVfxKeys, pres.VfxKey));
            int nextVfxIdx = EditorGUILayout.Popup("pixelfx 特效 (VfxKey)", vfxIdx, _availableVfxKeys);
            if (nextVfxIdx != vfxIdx)
            {
                pres.VfxKey = _availableVfxKeys[nextVfxIdx];
                _previewTime = 0f;
                _previewPlaying = true;
            }

            float clipDur = vfx != null ? vfx.Duration : 1.0f;
            EditorGUILayout.LabelField($"该特效原生规格：{vfx.Frames} 帧 @ {vfx.Fps:F0}fps（时长 {clipDur:F2} 秒，{vfx.FrameW}×{vfx.FrameH}px）", EditorStyles.miniLabel);

            pres.VfxScale = EditorGUILayout.Slider("特效缩放倍率 (VfxScale)", pres.VfxScale <= 0 ? 1f : pres.VfxScale, 0.5f, 2.2f);

            int camIdx = Math.Max(0, Array.IndexOf(CameraCues, pres.CameraCue));
            camIdx = EditorGUILayout.Popup("运镜呼吸 (CameraCue)", camIdx, CameraCues);
            pres.CameraCue = CameraCues[camIdx];
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("节拍同步时间轴数值（也可在上方时间轴直接拖拽红/绿竖线！）", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            pres.HitTime = EditorGUILayout.Slider("命中起爆帧 HitTime (秒)", pres.HitTime, 0f, Mathf.Max(1.5f, clipDur));
            pres.Hitstop = EditorGUILayout.Slider("命中顿帧 Hitstop (秒)", pres.Hitstop, 0f, 0.14f);
            pres.ReleaseTime = EditorGUILayout.Slider("回合放行点 ReleaseTime (秒)", pres.ReleaseTime, Mathf.Max(0.25f, pres.HitTime + 0.15f), Mathf.Max(2.2f, clipDur + 0.4f));

            EditorGUILayout.BeginHorizontal();
            pres.ShakeAmp = EditorGUILayout.Slider("受击微震幅", pres.ShakeAmp, 0f, 0.12f);
            pres.ShakeDur = EditorGUILayout.Slider("微震时长", pres.ShakeDur, 0f, 0.25f);
            EditorGUILayout.EndHorizontal();
            pres.Notes = EditorGUILayout.TextField("策划备注", pres.Notes ?? "");
            EditorGUILayout.EndVertical();

            if (EditorGUI.EndChangeCheck())
            {
                _dirty = true;
                Repaint();
            }
        }

        private PreviewVfxAsset GetPreviewVfx(string vfxKey, string packIdOverride = null)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            string packId = string.IsNullOrWhiteSpace(packIdOverride) ? HD2DBattleVfxSystem.ActiveVfxPackId : packIdOverride;
            string cacheKey = $"{packId}:{key}";
            if (_previewVfxCache.TryGetValue(cacheKey, out var cached)) return cached;

            string folder = HD2DBattleVfxSystem.GetPackResourceFolder(packId);
            var asset = new PreviewVfxAsset { Key = key };
            var front = Resources.Load<Texture2D>($"{folder}/{key}");
            var metaTxt = Resources.Load<TextAsset>($"{folder}/{key}");
            if ((front == null || metaTxt == null) && !string.Equals(packId, HD2DBattleVfxSystem.PackPixelFx, StringComparison.OrdinalIgnoreCase))
            {
                folder = HD2DBattleVfxSystem.GetPackResourceFolder(HD2DBattleVfxSystem.PackPixelFx);
                front = Resources.Load<Texture2D>($"{folder}/{key}");
                metaTxt = Resources.Load<TextAsset>($"{folder}/{key}");
            }
            if (front != null)
            {
                front.filterMode = string.Equals(packId, HD2DBattleVfxSystem.PackOctopath, StringComparison.OrdinalIgnoreCase)
                    ? FilterMode.Bilinear
                    : FilterMode.Point;
            }
            asset.FrontColor = front;

            if (metaTxt != null)
            {
                var meta = JsonUtility.FromJson<PreviewVfxMeta>(metaTxt.text);
                if (meta != null && meta.frames > 0)
                {
                    asset.Frames = meta.frames;
                    asset.Columns = Mathf.Max(1, meta.columns);
                    asset.Rows = Mathf.Max(1, meta.rows);
                    asset.FrameW = Mathf.Max(1, meta.frameW);
                    asset.FrameH = Mathf.Max(1, meta.frameH);
                    asset.Fps = Mathf.Max(6f, meta.fps);
                    asset.PivotX = meta.pivotX;
                    asset.PivotY = meta.pivotY;
                    asset.WorldHeight = Mathf.Max(0.8f, meta.worldHeight);
                    asset.TargetRefHeight = meta.targetRefHeight > 0.1f ? meta.targetRefHeight : 1.0f;
                    asset.TargetFitStrength = Mathf.Clamp01(meta.targetFitStrength);
                    asset.MinFitScale = meta.minFitScale > 0.1f ? meta.minFitScale : 0.75f;
                    asset.MaxFitScale = meta.maxFitScale > 0.1f ? meta.maxFitScale : 1.65f;
                    asset.AnchorAtCenter = string.Equals(meta.anchorMode, "center", StringComparison.OrdinalIgnoreCase);
                    asset.DefaultFlipX = meta.defaultFlipX;
                    if (meta.lightColor != null && meta.lightColor.Length >= 3)
                        asset.LightColor = new Color(meta.lightColor[0], meta.lightColor[1], meta.lightColor[2], 1f);
                    if (meta.hasGlow)
                    {
                        asset.FrontGlow = Resources.Load<Texture2D>($"{folder}/{key}_glow");
                        if (asset.FrontGlow != null) asset.FrontGlow.filterMode = FilterMode.Point;
                    }
                    if (meta.hasBack)
                    {
                        asset.BackColor = Resources.Load<Texture2D>($"{folder}/{key}_back");
                        if (asset.BackColor != null) asset.BackColor.filterMode = FilterMode.Point;
                    }
                    if (meta.hasBackGlow)
                    {
                        asset.BackGlow = Resources.Load<Texture2D>($"{folder}/{key}_back_glow");
                        if (asset.BackGlow != null) asset.BackGlow.filterMode = FilterMode.Point;
                    }
                }
            }

            _previewVfxCache[cacheKey] = asset;
            return asset;
        }

        private static float GetWindupDuration(string actionStyle)
        {
            if (string.Equals(actionStyle, "MeleeLunge", StringComparison.OrdinalIgnoreCase)) return 0.22f;
            if (string.Equals(actionStyle, "JumpSlam", StringComparison.OrdinalIgnoreCase)) return 0.30f;
            if (string.Equals(actionStyle, "StepCast", StringComparison.OrdinalIgnoreCase)) return 0.16f;
            return 0.06f;
        }

        private static float ComputePreviewTotalDuration(SkillPresentationDef pres, PreviewVfxAsset vfx)
        {
            float windup = GetWindupDuration(pres.ActionStyle);
            float vfxDur = vfx != null ? vfx.Duration : 0.8f;
            float releaseEnd = windup + Mathf.Max(pres.ReleaseTime, pres.HitTime + 0.25f);
            return Mathf.Max(releaseEnd + 0.25f, windup + vfxDur + 0.22f, 0.9f);
        }

        private void DrawLiveSkillPreviewAndTimeline(SkillPresentationDef pres, ItemDef item, PreviewVfxAsset vfx)
        {
            bool isSupport = item != null && item.IsSupportSkill();
            string effectiveStyle = pres.ActionStyle ?? "StepCast";
            if (isSupport && (effectiveStyle == "MeleeLunge" || effectiveStyle == "JumpSlam"))
                effectiveStyle = "SelfAura";

            float windup = GetWindupDuration(effectiveStyle);
            float vfxDur = vfx != null ? vfx.Duration : 0.8f;
            float totalDur = ComputePreviewTotalDuration(pres, vfx);
            _previewTime = Mathf.Clamp(_previewTime, 0f, totalDur);

            float vfxElapsed = _previewTime - windup;
            float hitAt = Mathf.Max(0f, pres.HitTime);
            float hitstop = Mathf.Max(0f, pres.Hitstop);
            float releaseAt = Mathf.Max(hitAt + 0.15f, pres.ReleaseTime);

            // Effective VFX playback time with authentic Hitstop freeze on impact!
            float vfxAnimTime = vfxElapsed;
            bool inHitstop = vfxElapsed >= hitAt && vfxElapsed < hitAt + hitstop && hitstop > 0.004f;
            if (inHitstop) vfxAnimTime = hitAt;
            else if (vfxElapsed >= hitAt + hitstop) vfxAnimTime = vfxElapsed - hitstop * 0.65f;

            // --- Header & VFX Pack A/B/C Switcher ---
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal(GUILayout.Height(24));
            EditorGUILayout.LabelField("🎬 实时演出预览舞台（支持 A / B / C 三套切换与同屏对比）", EditorStyles.boldLabel, GUILayout.MinWidth(260));
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.32f, 0.78f, 1f);
            if (GUILayout.Button("⚔️ 进 3D 舞台实机看", GUILayout.Width(142), GUILayout.Height(22)))
            {
                SaveAll();
                var caster = _db.GetActor(_previewCasterId) ?? _db.Actors.Values.FirstOrDefault(a => a.IsPlayable);
                if (caster != null) LaunchLiveBattleTest(caster);
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(2);

            // VFX Pack Switcher Row: Set A (PixelFX) | Set B (Codex) | Set C (Octopath 3D) | A/B/C 3-Way Compare
            EditorGUILayout.BeginHorizontal();
            string activePack = HD2DBattleVfxSystem.ActiveVfxPackId;
            bool isPackA = activePack == HD2DBattleVfxSystem.PackPixelFx;
            bool isPackB = activePack == HD2DBattleVfxSystem.PackCodex;
            bool isPackC = activePack == HD2DBattleVfxSystem.PackOctopath;

            GUI.backgroundColor = (!_previewCompareMode && isPackA) ? new Color(1f, 0.80f, 0.30f) : Color.white;
            if (GUILayout.Button(isPackA ? "● 套A：PixelFX [启用]" : "套A：PixelFX", GUILayout.Height(24)))
            {
                HD2DBattleVfxSystem.ActiveVfxPackId = HD2DBattleVfxSystem.PackPixelFx;
                _previewCompareMode = false;
                Repaint();
            }

            GUI.backgroundColor = (!_previewCompareMode && isPackB) ? new Color(0.36f, 0.88f, 1f) : Color.white;
            if (GUILayout.Button(isPackB ? "● 套B：Codex [启用]" : "套B：Codex", GUILayout.Height(24)))
            {
                HD2DBattleVfxSystem.ActiveVfxPackId = HD2DBattleVfxSystem.PackCodex;
                _previewCompareMode = false;
                Repaint();
            }

            GUI.backgroundColor = (!_previewCompareMode && isPackC) ? new Color(1f, 0.65f, 0.25f) : Color.white;
            if (GUILayout.Button(isPackC ? "★ 套C：Effekseer 3D [启用]" : "★ 套C：Effekseer 3D", GUILayout.Height(24)))
            {
                HD2DBattleVfxSystem.ActiveVfxPackId = HD2DBattleVfxSystem.PackOctopath;
                _previewCompareMode = false;
                Repaint();
            }

            GUI.backgroundColor = _previewCompareMode ? new Color(0.45f, 0.96f, 0.56f) : Color.white;
            if (GUILayout.Button("⚖️ A/B/C 三套对比", GUILayout.Width(134), GUILayout.Height(24)))
            {
                _previewCompareMode = !_previewCompareMode;
                Repaint();
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();

            // Select preview caster & target
            var allActors = _db.Actors.Values.OrderBy(a => a.IsPlayable ? 0 : 1).ThenBy(a => a.Id).ToList();
            if (allActors.Count > 0)
            {
                string[] actorNames = allActors.Select(a => $"{(a.IsPlayable ? "[主]" : "[怪]")} #{a.Id} {a.Name}").ToArray();
                int casterIdx = allActors.FindIndex(a => a.Id == _previewCasterId);
                if (casterIdx < 0) casterIdx = 0;
                int targetIdx = allActors.FindIndex(a => a.Id == _previewTargetId);
                if (targetIdx < 0) targetIdx = Math.Min(allActors.Count - 1, 1);

                EditorGUILayout.BeginHorizontal();
                casterIdx = EditorGUILayout.Popup("预览施法者", casterIdx, actorNames);
                _previewCasterId = allActors[casterIdx].Id;
                targetIdx = EditorGUILayout.Popup(isSupport ? "预览受术友方" : "预览受击目标", targetIdx, actorNames);
                _previewTargetId = allActors[targetIdx].Id;
                EditorGUILayout.EndHorizontal();
            }

            // --- 1. LIVE IN-EDITOR STAGE VIEWPORT (Single or True 3-Column A/B/C Compare!) ---
            Rect stageRect = GUILayoutUtility.GetRect(100, 286, GUILayout.ExpandWidth(true));
            if (_previewCompareMode)
            {
                const float gap = 5f;
                float thirdW = Mathf.Floor((stageRect.width - gap * 2f) / 3f);
                var rectA = new Rect(stageRect.x, stageRect.y, thirdW, stageRect.height);
                var rectB = new Rect(stageRect.x + thirdW + gap, stageRect.y, thirdW, stageRect.height);
                var rectC = new Rect(stageRect.x + (thirdW + gap) * 2f, stageRect.y, stageRect.width - (thirdW + gap) * 2f, stageRect.height);

                var vfxA = GetPreviewVfx(pres.VfxKey, HD2DBattleVfxSystem.PackPixelFx);
                var vfxB = GetPreviewVfx(pres.VfxKey, HD2DBattleVfxSystem.PackCodex);
                var vfxC = GetPreviewVfx(pres.VfxKey, HD2DBattleVfxSystem.PackOctopath);

                RenderPreviewStageCanvas(rectA, pres, item, vfxA,
                    isPackA ? "套A · PixelFX [启用]" : "套A · PixelFX",
                    new Color(0.92f, 0.92f, 0.96f),
                    windup, hitAt, hitstop, releaseAt, vfxElapsed, vfxAnimTime, inHitstop, isSupport, effectiveStyle, compact: true);

                EditorGUI.DrawRect(new Rect(stageRect.x + thirdW, stageRect.y, gap, stageRect.height), new Color(0.08f, 0.09f, 0.14f, 1f));

                RenderPreviewStageCanvas(rectB, pres, item, vfxB,
                    isPackB ? "套B · Codex [启用]" : "套B · Codex",
                    new Color(0.42f, 0.92f, 1f),
                    windup, hitAt, hitstop, releaseAt, vfxElapsed, vfxAnimTime, inHitstop, isSupport, effectiveStyle, compact: true);

                EditorGUI.DrawRect(new Rect(stageRect.x + thirdW * 2f + gap, stageRect.y, gap, stageRect.height), new Color(0.08f, 0.09f, 0.14f, 1f));

                RenderPreviewStageCanvas(rectC, pres, item, vfxC,
                    isPackC ? "★套C · Effekseer 3D [启用]" : "★套C · Effekseer 3D",
                    new Color(1f, 0.80f, 0.30f),
                    windup, hitAt, hitstop, releaseAt, vfxElapsed, vfxAnimTime, inHitstop, isSupport, effectiveStyle, compact: true);
            }
            else
            {
                string badge = isPackC ? "★ 套C · Effekseer 3D 专业特效管线" : (isPackB ? "套B · Codex 3D光影大招" : "套A · PixelFX 经典像素");
                Color badgeCol = isPackC ? new Color(1f, 0.80f, 0.30f) : (isPackB ? new Color(0.42f, 0.92f, 1f) : new Color(0.92f, 0.92f, 0.96f));
                RenderPreviewStageCanvas(stageRect, pres, item, vfx, badge, badgeCol,
                    windup, hitAt, hitstop, releaseAt, vfxElapsed, vfxAnimTime, inHitstop, isSupport, effectiveStyle, compact: false);
            }

            // --- 2. TRANSPORT CONTROLS + QUICK-SNAP BUTTONS ---
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(_previewPlaying ? "⏸ 暂停" : "▶ 播放", GUILayout.Width(68), GUILayout.Height(24)))
            {
                if (!_previewPlaying && _previewTime >= totalDur - 0.01f) _previewTime = 0f;
                _previewPlaying = !_previewPlaying;
            }
            if (GUILayout.Button("⏮ 重播", GUILayout.Width(62), GUILayout.Height(24)))
            {
                _previewTime = 0f;
                _previewPlaying = true;
            }
            if (GUILayout.Button("◀ 退1帧", GUILayout.Width(62), GUILayout.Height(24)))
            {
                _previewPlaying = false;
                _previewTime = Mathf.Max(0f, _previewTime - 1f / 30f);
            }
            if (GUILayout.Button("进1帧 ▶", GUILayout.Width(62), GUILayout.Height(24)))
            {
                _previewPlaying = false;
                _previewTime = Mathf.Min(totalDur, _previewTime + 1f / 30f);
            }
            _previewLoop = GUILayout.Toggle(_previewLoop, "循环", "Button", GUILayout.Width(44), GUILayout.Height(24));

            int spdIdx = Array.IndexOf(PreviewSpeeds, _previewSpeed);
            if (spdIdx < 0) spdIdx = 2;
            spdIdx = EditorGUILayout.Popup(spdIdx, PreviewSpeedLabels, GUILayout.Width(86));
            _previewSpeed = PreviewSpeeds[spdIdx];

            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(1f, 0.78f, 0.30f);
            if (GUILayout.Button("📌 设当前帧为 HitTime", GUILayout.Height(24)))
            {
                pres.HitTime = Mathf.Clamp(Mathf.Max(0f, _previewTime - windup), 0f, Mathf.Max(1.5f, vfxDur));
                if (pres.ReleaseTime < pres.HitTime + 0.18f) pres.ReleaseTime = pres.HitTime + 0.25f;
                _dirty = true;
            }
            GUI.backgroundColor = new Color(0.45f, 0.92f, 0.58f);
            if (GUILayout.Button("📌 设当前帧为 ReleaseTime", GUILayout.Height(24)))
            {
                pres.ReleaseTime = Mathf.Max(pres.HitTime + 0.15f, Mathf.Max(0.25f, _previewTime - windup));
                _dirty = true;
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();

            // --- 3. INTERACTIVE MULTI-TRACK SCRUBBING TIMELINE ---
            DrawInteractiveScrubTimeline(pres, windup, vfxDur, totalDur, vfx != null ? vfx.Frames : 6);
            EditorGUILayout.EndVertical();
        }

        private void RenderPreviewStageCanvas(
            Rect stageRect, SkillPresentationDef pres, ItemDef item, PreviewVfxAsset vfx,
            string packLabel, Color badgeColor,
            float windup, float hitAt, float hitstop, float releaseAt,
            float vfxElapsed, float vfxAnimTime, bool inHitstop, bool isSupport, string effectiveStyle, bool compact)
        {
            GUI.BeginClip(stageRect);
            Rect localStage = new Rect(0, 0, stageRect.width, stageRect.height);

            // Viewport micro-shake during impact beat
            Vector2 shakeOff = Vector2.zero;
            if (!isSupport && vfxElapsed >= hitAt && vfxElapsed < hitAt + Mathf.Max(0.05f, pres.ShakeDur) && pres.ShakeAmp > 0.001f)
            {
                float u = 1f - Mathf.Clamp01((vfxElapsed - hitAt) / Mathf.Max(0.05f, pres.ShakeDur));
                float ampPx = pres.ShakeAmp * (compact ? 140f : 180f) * u * u;
                shakeOff = new Vector2(Mathf.Sin(vfxElapsed * 75f) * ampPx, Mathf.Cos(vfxElapsed * 105f) * ampPx * 0.45f);
            }

            // Stage Sky + Castle Wall + Sandstone Deck + Royal Carpet
            EditorGUI.DrawRect(localStage, new Color(0.11f, 0.14f, 0.26f, 1f));
            EditorGUI.DrawRect(new Rect(0, 0, localStage.width, localStage.height * 0.44f), new Color(0.22f, 0.20f, 0.34f, 1f));
            EditorGUI.DrawRect(new Rect(0, localStage.height * 0.44f, localStage.width, 10f), new Color(0.32f, 0.28f, 0.26f, 1f));
            EditorGUI.DrawRect(new Rect(0, localStage.height * 0.48f, localStage.width, localStage.height * 0.52f), new Color(0.30f, 0.25f, 0.22f, 1f));

            float pxPerWorldUnit = compact ? 48f : 66f;
            float floorY = localStage.height - 42f + shakeOff.y;

            // Subtle 1m / 2m real-world height reference lines
            var guideStyle = new GUIStyle(EditorStyles.miniLabel) { fontSize = 9 };
            guideStyle.normal.textColor = new Color(1f, 1f, 1f, 0.32f);
            for (int m = 1; m <= 2; m++)
            {
                float gy = floorY - m * pxPerWorldUnit;
                EditorGUI.DrawRect(new Rect(0, gy, localStage.width, 1f), new Color(1f, 1f, 1f, 0.08f));
                GUI.Label(new Rect(6, gy - 12, 48, 14), $"{m}.0m", guideStyle);
            }

            // Crimson-gold carpet lane
            EditorGUI.DrawRect(new Rect(0, floorY - 24f, localStage.width, 38f), new Color(0.56f, 0.14f, 0.15f, 0.92f));
            EditorGUI.DrawRect(new Rect(0, floorY - 22f, localStage.width, 2f), new Color(0.95f, 0.78f, 0.32f, 0.85f));
            EditorGUI.DrawRect(new Rect(0, floorY + 10f, localStage.width, 2f), new Color(0.95f, 0.78f, 0.32f, 0.85f));

            float vfxDur = vfx != null ? vfx.Duration : 0.8f;

            // Soft Radial VFX Light Pool on floor (uses BokehOrbTexture — zero hard rectangular edges)
            if (vfxElapsed >= 0f && vfxElapsed < vfxDur && vfx != null && JRPGUiArt.BokehOrbTexture != null)
            {
                float env = Mathf.Sin(Mathf.Pow(Mathf.Clamp01(vfxAnimTime / Mathf.Max(0.05f, vfxDur)), 0.7f) * Mathf.PI);
                Color glow = vfx.LightColor;
                glow.a = 0.28f * env;
                float gx = (isSupport ? localStage.width * (compact ? 0.70f : 0.74f) : localStage.width * (compact ? 0.32f : 0.28f)) + shakeOff.x;
                Color prevCol = GUI.color;
                GUI.color = glow;
                GUI.DrawTexture(new Rect(gx - 78f, floorY - 19f, 156f, 38f), JRPGUiArt.BokehOrbTexture, ScaleMode.StretchToFill, true);
                GUI.color = prevCol;
            }

            var casterDef = _db.GetActor(_previewCasterId);
            var targetDef = _db.GetActor(_previewTargetId);

            float casterWorldH = casterDef != null && casterDef.BattleWorldHeight > 0.1f ? casterDef.BattleWorldHeight : 0.86f;
            float targetWorldH = targetDef != null && targetDef.BattleWorldHeight > 0.1f
                ? targetDef.BattleWorldHeight
                : (targetDef != null && targetDef.IsBoss ? 1.82f : 0.82f);
            float casterPixelH = casterWorldH * pxPerWorldUnit;
            float targetPixelH = targetWorldH * pxPerWorldUnit;

            Vector2 targetHome = new Vector2(localStage.width * (compact ? 0.32f : 0.28f), floorY) + shakeOff;
            Vector2 casterHome = new Vector2(localStage.width * (compact ? 0.72f : 0.74f), floorY) + shakeOff;
            Vector2 strikeSpot = new Vector2(targetHome.x + (compact ? 54f : 76f), floorY);

            Vector2 casterPos = casterHome;
            float returnStart = windup + Mathf.Max(hitAt + 0.14f, 0.22f);
            float returnDur = 0.22f;
            if (effectiveStyle == "MeleeLunge" || effectiveStyle == "JumpSlam")
            {
                bool isJump = effectiveStyle == "JumpSlam";
                if (_previewTime < windup)
                {
                    float u = Mathf.Clamp01(_previewTime / Mathf.Max(0.01f, windup));
                    float ease = 1f - (1f - u) * (1f - u);
                    casterPos = Vector2.Lerp(casterHome, strikeSpot, ease);
                    if (isJump) casterPos.y -= Mathf.Sin(u * Mathf.PI) * 62f;
                }
                else if (_previewTime < returnStart)
                {
                    casterPos = strikeSpot;
                }
                else if (_previewTime < returnStart + returnDur)
                {
                    float u = Mathf.Clamp01((_previewTime - returnStart) / returnDur);
                    casterPos = Vector2.Lerp(strikeSpot, casterHome, u * u);
                    if (isJump) casterPos.y -= Mathf.Sin(u * Mathf.PI) * 28f;
                }
            }
            else if (effectiveStyle == "StepCast")
            {
                Vector2 castSpot = casterHome + new Vector2(compact ? -28f : -46f, 0f);
                if (_previewTime < windup)
                {
                    float u = Mathf.Clamp01(_previewTime / Mathf.Max(0.01f, windup));
                    casterPos = Vector2.Lerp(casterHome, castSpot, u);
                }
                else if (_previewTime < returnStart)
                {
                    casterPos = castSpot;
                }
                else if (_previewTime < returnStart + returnDur)
                {
                    float u = Mathf.Clamp01((_previewTime - returnStart) / returnDur);
                    casterPos = Vector2.Lerp(castSpot, casterHome, u);
                }
            }

            Vector2 targetPos = targetHome;
            Color targetTint = Color.white;
            if (!isSupport && vfxElapsed >= hitAt && vfxElapsed < hitAt + hitstop + 0.24f)
            {
                float postHit = vfxElapsed - hitAt;
                if (postHit < hitstop)
                {
                    targetPos.x -= 12f;
                    targetTint = new Color(2.6f, 2.6f, 2.6f, 1f);
                }
                else
                {
                    float u = Mathf.Clamp01((postHit - hitstop) / 0.24f);
                    float shake = Mathf.Sin(u * Mathf.PI * 5f) * (1f - u) * 12f;
                    targetPos.x -= (1f - u) * 14f + shake * 0.4f;
                    targetTint = u < 0.35f
                        ? new Color(2.2f, 2.2f, 2.2f, 1f)
                        : Color.Lerp(new Color(1.4f, 0.6f, 0.6f, 1f), Color.white, (u - 0.35f) / 0.65f);
                }
            }

            Vector2 vfxAnchorFoot = isSupport ? casterPos : targetHome;
            Vector2 vfxAnchorCenter = vfxAnchorFoot - new Vector2(0f, (isSupport ? casterPixelH : targetPixelH) * 0.52f);

            int vfxFrame = -1;
            if (vfx != null && vfxElapsed >= 0f && vfxAnimTime < vfxDur)
            {
                vfxFrame = Mathf.Clamp(Mathf.FloorToInt((vfxAnimTime / Mathf.Max(0.01f, vfxDur)) * vfx.Frames), 0, vfx.Frames - 1);
            }
            float baseVfxScale = pres.VfxScale > 0.05f ? pres.VfxScale : 1.0f;
            float adaptTargetH = isSupport ? casterWorldH : targetWorldH;
            float targetFitMul = vfx != null
                ? HD2DBattleVfxSystem.ComputeTargetFitMultiplier(
                    adaptTargetH, vfx.TargetRefHeight, vfx.TargetFitStrength, vfx.MinFitScale, vfx.MaxFitScale)
                : 1.0f;
            float vfxScale = baseVfxScale * targetFitMul;

            // Strict physical layering:
            // - Support skill: Target dummy -> Caster Back VFX -> Caster -> Caster Front VFX
            // - Offensive skill: Target Back VFX -> Target -> Caster -> Target Front VFX
            if (isSupport)
            {
                DrawPreviewActorAtFoot(targetDef, targetPos, targetPixelH, targetTint, faceLeft: false);
                if (vfxFrame >= 0 && vfx.BackColor != null)
                    DrawFlipbookFrameInPreview(vfx.BackColor, vfx, vfxFrame, vfxAnchorFoot, vfxAnchorCenter, vfxScale, pxPerWorldUnit, Color.white);
                DrawPreviewActorAtFoot(casterDef, casterPos, casterPixelH, Color.white, faceLeft: true);
                if (vfxFrame >= 0 && vfx.FrontColor != null)
                    DrawFlipbookFrameInPreview(vfx.FrontColor, vfx, vfxFrame, vfxAnchorFoot, vfxAnchorCenter, vfxScale, pxPerWorldUnit, Color.white);
            }
            else
            {
                if (vfxFrame >= 0 && vfx.BackColor != null)
                    DrawFlipbookFrameInPreview(vfx.BackColor, vfx, vfxFrame, vfxAnchorFoot, vfxAnchorCenter, vfxScale, pxPerWorldUnit, Color.white);
                DrawPreviewActorAtFoot(targetDef, targetPos, targetPixelH, targetTint, faceLeft: false);
                DrawPreviewActorAtFoot(casterDef, casterPos, casterPixelH, Color.white, faceLeft: true);
                if (vfxFrame >= 0 && vfx.FrontColor != null)
                    DrawFlipbookFrameInPreview(vfx.FrontColor, vfx, vfxFrame, vfxAnchorFoot, vfxAnchorCenter, vfxScale, pxPerWorldUnit, Color.white);
            }

            // Bouncing Damage / Heal / Buff Popup at exact HitTime
            if (vfxElapsed >= hitAt && vfxElapsed < hitAt + 0.85f)
            {
                float u = Mathf.Clamp01((vfxElapsed - hitAt) / 0.85f);
                float bounce = Mathf.Sin(Mathf.Clamp01(u * 2.2f) * Mathf.PI) * 24f + u * 22f;
                string popTxt = isSupport
                    ? (item != null && item.ResolveEffectKind().StartsWith("Buff") ? $"✦ {item.ResolveEffectKind()} +{item.BuffFlatBonus}" : $"+{Mathf.Max(60, Math.Abs(item?.Power ?? 80))} HP")
                    : $"-{Mathf.Max(48, Math.Abs(item?.Power ?? 120))}";
                Color popCol = isSupport ? new Color(0.38f, 1f, 0.58f) : new Color(1f, 0.90f, 0.30f);
                popCol.a = u > 0.7f ? 1f - (u - 0.7f) / 0.3f : 1f;

                var popStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = compact ? 15 : 18,
                    alignment = TextAnchor.MiddleCenter,
                };
                popStyle.normal.textColor = new Color(0f, 0f, 0f, popCol.a);
                Vector2 popCenter = vfxAnchorFoot - new Vector2(0f, (isSupport ? casterPixelH : targetPixelH) + 16f + bounce);
                GUI.Label(new Rect(popCenter.x - 80 + 1.5f, popCenter.y - 12 + 1.5f, 160, 26), popTxt, popStyle);
                popStyle.normal.textColor = popCol;
                GUI.Label(new Rect(popCenter.x - 80, popCenter.y - 12, 160, 26), popTxt, popStyle);
            }

            // Top-Left Pack Badge (sized cleanly for 3-column A/B/C compare)
            float badgeW = compact ? Mathf.Min(156f, localStage.width * 0.56f) : 258f;
            EditorGUI.DrawRect(new Rect(5, 6, badgeW, 20), new Color(0.05f, 0.08f, 0.16f, 0.90f));
            var hudStyle = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleLeft };
            hudStyle.normal.textColor = badgeColor;
            GUI.Label(new Rect(10, 6, badgeW - 8f, 20), packLabel, hudStyle);

            // Top-Right Telemetry HUD
            string frameInfo = vfxFrame >= 0
                ? (compact ? $"f{vfxFrame + 1}/{vfx.Frames}" : $"目标 {adaptTargetH:F2}m → 适配 ×{targetFitMul:F2} | 帧 {vfxFrame + 1}/{vfx.Frames}")
                : (compact ? $"{vfxElapsed:F2}s" : $"目标 {adaptTargetH:F2}m → 适配 ×{targetFitMul:F2} | t={_previewTime:F2}s");
            float rightW = compact ? 62f : 270f;
            EditorGUI.DrawRect(new Rect(localStage.width - rightW - 5f, 6, rightW, 20), new Color(0.05f, 0.08f, 0.16f, 0.86f));
            var rightHudStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            rightHudStyle.normal.textColor = new Color(0.88f, 0.92f, 1f);
            GUI.Label(new Rect(localStage.width - rightW - 2f, 6, rightW - 6f, 20), frameInfo, rightHudStyle);

            // Subtle Phase Strip at Bottom-Left when not compact
            if (!compact)
            {
                string phaseTxt;
                Color phaseCol;
                if (_previewTime < windup) { phaseTxt = "① 起手动作"; phaseCol = new Color(0.45f, 0.78f, 1f); }
                else if (inHitstop) { phaseTxt = "★ 命中顿帧!"; phaseCol = new Color(1f, 0.38f, 0.32f); }
                else if (vfxElapsed < hitAt) { phaseTxt = "② 特效展开"; phaseCol = new Color(1f, 0.82f, 0.34f); }
                else if (vfxElapsed < releaseAt) { phaseTxt = "③ 命中结算"; phaseCol = new Color(1f, 0.62f, 0.24f); }
                else { phaseTxt = "④ 放行下一角色"; phaseCol = new Color(0.36f, 0.95f, 0.58f); }
                EditorGUI.DrawRect(new Rect(6, localStage.height - 24f, 134f, 18f), new Color(0.05f, 0.08f, 0.16f, 0.82f));
                hudStyle.normal.textColor = phaseCol;
                GUI.Label(new Rect(12, localStage.height - 24f, 124f, 18f), phaseTxt, hudStyle);
            }

            GUI.EndClip();
        }

        private void DrawFlipbookFrameInPreview(
            Texture2D sheet, PreviewVfxAsset vfx, int frame,
            Vector2 anchorFoot, Vector2 anchorCenter, float scaleMul, float pxPerUnit, Color tint)
        {
            if (sheet == null || vfx == null || vfx.Columns <= 0 || vfx.Rows <= 0) return;
            int col = frame % vfx.Columns;
            int row = frame / vfx.Columns;
            float uW = 1f / vfx.Columns;
            float vH = 1f / vfx.Rows;
            float u0 = col * uW;
            float v0 = 1f - (row + 1) * vH;
            Rect uv = vfx.DefaultFlipX
                ? new Rect(u0 + uW, v0, -uW, vH)
                : new Rect(u0, v0, uW, vH);

            float aspect = (float)vfx.FrameW / Mathf.Max(1, vfx.FrameH);
            float drawH = vfx.WorldHeight * scaleMul * pxPerUnit;
            float drawW = drawH * aspect;

            Vector2 anchor = vfx.AnchorAtCenter ? anchorCenter : anchorFoot;
            float px = vfx.DefaultFlipX ? (1f - vfx.PivotX) : vfx.PivotX;
            float drawX = anchor.x - px * drawW;
            float drawY = anchor.y - vfx.PivotY * drawH;

            Color prev = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(new Rect(drawX, drawY, drawW, drawH), sheet, uv, true);
            GUI.color = prev;
        }

        private void DrawPreviewActorAtFoot(ActorDef actor, Vector2 footPos, float drawH, Color tint, bool faceLeft)
        {
            // Soft radial floor contact shadow (uses ShadowDiscTexture — ZERO hard rectangle!)
            float shadowW = Mathf.Clamp(drawH * 0.72f, 34f, 108f);
            float shadowH = Mathf.Clamp(shadowW * 0.25f, 10f, 24f);
            if (JRPGUiArt.ContactShadowTexture != null)
            {
                Color prevS = GUI.color;
                GUI.color = new Color(0.02f, 0.02f, 0.05f, 0.58f);
                GUI.DrawTexture(new Rect(footPos.x - shadowW * 0.5f, footPos.y - shadowH * 0.5f, shadowW, shadowH), JRPGUiArt.ContactShadowTexture, ScaleMode.StretchToFill, true);
                GUI.color = prevS;
            }

            Texture2D tex = null;
            Rect uv = new Rect(0f, 0f, 1f, 1f);
            if (actor != null)
            {
                if (!string.IsNullOrEmpty(actor.BattleSprite))
                {
                    tex = Resources.Load<Texture2D>(actor.BattleSprite);
                }
                else if (actor.IsPlayable && actor.SpriteId > 0)
                {
                    var walk = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadWalkSheet(actor.SpriteId, actor.FieldSprite);
                    tex = walk.Texture;
                    if (tex != null)
                    {
                        int cols = actor.SpriteGridCols > 0 ? actor.SpriteGridCols : Mathf.Max(1, walk.Cols);
                        int rows = actor.SpriteGridRows > 0 ? actor.SpriteGridRows : Mathf.Max(1, walk.Rows);
                        int rowFromTop = faceLeft ? (rows >= 4 ? 3 : 0) : (rows >= 2 ? 1 : 0);
                        int idleCol = RainbowEngine.Unity.HD2D.HD2DSpriteSource.GetIdleCol(cols, rows);
                        uv = new Rect(idleCol * (1f / cols), 1f - (rowFromTop + 1f) / rows, 1f / cols, 1f / rows);
                    }
                }
                else if (actor.FighterImgId > 0)
                {
                    tex = RainbowEngine.Unity.HD2D.HD2DSpriteSource.LoadFighter(actor).Texture;
                }
            }

            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                float srcW = tex.width * Mathf.Abs(uv.width);
                float srcH = tex.height * Mathf.Abs(uv.height);
                float aspect = srcH > 0 ? srcW / srcH : 0.7f;
                float drawW = drawH * aspect;
                Color prev = GUI.color;
                GUI.color = tint;
                GUI.DrawTextureWithTexCoords(new Rect(footPos.x - drawW * 0.5f, footPos.y - drawH, drawW, drawH), tex, uv, true);
                GUI.color = prev;
            }
            else
            {
                EditorGUI.DrawRect(new Rect(footPos.x - 20f, footPos.y - drawH, 40f, drawH), tint * new Color(0.4f, 0.6f, 0.9f, 0.85f));
            }
        }

        private void DrawInteractiveScrubTimeline(SkillPresentationDef pres, float windup, float vfxDur, float totalDur, int vfxFrames)
        {
            EditorGUILayout.Space(4);
            Rect box = GUILayoutUtility.GetRect(100, 68, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(box, new Color(0.11f, 0.13f, 0.19f, 1f));

            const float labelW = 62f;
            Rect trackArea = new Rect(box.x + labelW, box.y + 4, box.width - labelW - 8, box.height - 8);
            EditorGUI.DrawRect(trackArea, new Color(0.15f, 0.17f, 0.24f, 1f));

            float TimeToX(float t) => trackArea.x + Mathf.Clamp01(t / Mathf.Max(0.1f, totalDur)) * trackArea.width;
            float XToTime(float x) => Mathf.Clamp01((x - trackArea.x) / Mathf.Max(1f, trackArea.width)) * totalDur;

            // Track labels on left
            GUI.Label(new Rect(box.x + 6, trackArea.y + 4, labelW - 8, 22), "角色动作", EditorStyles.miniLabel);
            GUI.Label(new Rect(box.x + 6, trackArea.y + 32, labelW - 8, 22), "像素特效", EditorStyles.miniLabel);

            // Track 1: Actor Windup (Blue) + Follow-through/Return (Teal)
            float x0 = TimeToX(0f);
            float xWind = TimeToX(windup);
            float xRet = TimeToX(windup + Mathf.Max(pres.HitTime + 0.36f, 0.44f));
            EditorGUI.DrawRect(new Rect(x0, trackArea.y + 5, Mathf.Max(4f, xWind - x0), 20), new Color(0.24f, 0.56f, 0.94f, 0.92f));
            EditorGUI.DrawRect(new Rect(xWind, trackArea.y + 5, Mathf.Max(4f, xRet - xWind), 20), new Color(0.20f, 0.40f, 0.64f, 0.72f));

            // Track 2: VFX Flipbook Span (Orange + Frame Ticks!)
            float xVfxEnd = TimeToX(windup + vfxDur);
            float xHit = TimeToX(windup + pres.HitTime);
            float xRel = TimeToX(windup + pres.ReleaseTime);
            EditorGUI.DrawRect(new Rect(xWind, trackArea.y + 33, Mathf.Max(4f, xVfxEnd - xWind), 20), new Color(0.92f, 0.48f, 0.18f, 0.85f));
            if (xVfxEnd > xRel)
                EditorGUI.DrawRect(new Rect(xRel, trackArea.y + 37, xVfxEnd - xRel, 12), new Color(0.45f, 0.48f, 0.56f, 0.78f));

            // Subtle frame tick lines inside VFX track
            int tickStep = Mathf.Max(1, vfxFrames / 24);
            for (int f = 0; f <= vfxFrames; f += tickStep)
            {
                float fx = TimeToX(windup + (f / (float)Mathf.Max(1, vfxFrames)) * vfxDur);
                EditorGUI.DrawRect(new Rect(fx, trackArea.y + 46, 1f, 7f), new Color(1f, 1f, 1f, 0.35f));
            }

            // Draggable Marker 1: Red HitTime Line
            EditorGUI.DrawRect(new Rect(xHit - 1.5f, trackArea.y, 3f, trackArea.height), new Color(1f, 0.30f, 0.25f, 1f));
            EditorGUI.DrawRect(new Rect(xHit - 18f, trackArea.y - 2, 36f, 13f), new Color(0.92f, 0.22f, 0.18f, 0.95f));
            var tagStyle = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 9 };
            tagStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(xHit - 18f, trackArea.y - 3, 36f, 14f), "HIT", tagStyle);

            // Draggable Marker 2: Green ReleaseTime Line
            EditorGUI.DrawRect(new Rect(xRel - 1.5f, trackArea.y, 3f, trackArea.height), new Color(0.24f, 0.94f, 0.52f, 1f));
            EditorGUI.DrawRect(new Rect(xRel - 18f, trackArea.y + trackArea.height - 11, 36f, 13f), new Color(0.16f, 0.72f, 0.38f, 0.95f));
            GUI.Label(new Rect(xRel - 18f, trackArea.y + trackArea.height - 12, 36f, 14f), "NEXT", tagStyle);

            // Playhead (Bright Gold vertical scrubber)
            float xPlay = TimeToX(_previewTime);
            EditorGUI.DrawRect(new Rect(xPlay - 1f, trackArea.y, 2f, trackArea.height), new Color(1f, 0.94f, 0.30f, 1f));

            // Mouse Interaction: Drag HIT, Drag NEXT, or Scrub Playhead!
            Event e = Event.current;
            if (e != null)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && trackArea.Contains(e.mousePosition))
                {
                    if (Mathf.Abs(e.mousePosition.x - xHit) <= 10f)
                        _draggingTimelineTarget = 2;
                    else if (Mathf.Abs(e.mousePosition.x - xRel) <= 10f)
                        _draggingTimelineTarget = 3;
                    else
                    {
                        _draggingTimelineTarget = 1;
                        _previewPlaying = false;
                        _previewTime = XToTime(e.mousePosition.x);
                    }
                    e.Use();
                    Repaint();
                }
                else if (e.type == EventType.MouseDrag && _draggingTimelineTarget != 0)
                {
                    float t = XToTime(e.mousePosition.x);
                    if (_draggingTimelineTarget == 1)
                    {
                        _previewTime = t;
                    }
                    else if (_draggingTimelineTarget == 2)
                    {
                        pres.HitTime = Mathf.Clamp(t - windup, 0f, Mathf.Max(1.5f, vfxDur));
                        if (pres.ReleaseTime < pres.HitTime + 0.15f) pres.ReleaseTime = pres.HitTime + 0.18f;
                        _previewTime = windup + pres.HitTime;
                        _previewPlaying = false;
                        _dirty = true;
                    }
                    else if (_draggingTimelineTarget == 3)
                    {
                        pres.ReleaseTime = Mathf.Clamp(t - windup, Mathf.Max(0.25f, pres.HitTime + 0.15f), Mathf.Max(2.2f, vfxDur + 0.4f));
                        _previewTime = windup + pres.ReleaseTime;
                        _previewPlaying = false;
                        _dirty = true;
                    }
                    e.Use();
                    Repaint();
                }
                else if (e.type == EventType.MouseUp && _draggingTimelineTarget != 0)
                {
                    _draggingTimelineTarget = 0;
                    e.Use();
                    Repaint();
                }
            }

            EditorGUILayout.LabelField(
                $"拖拽黄线可逐帧擦洗预览  |  红线 HIT ({pres.HitTime:F2}s): 扣血+闪白+震屏  |  绿线 NEXT ({pres.ReleaseTime:F2}s): 放行下一人出手",
                EditorStyles.miniLabel);
        }

        private void CreateNewSkillAndPresentation()
        {
            int nextId = Math.Max(200, _db.Items.Keys.DefaultIfEmpty(200).Max() + 1);
            var item = new ItemDef
            {
                Id = nextId,
                Type = 24,
                TypeName = "魔法-敌单体攻击",
                Name = $"七彩星爆_{nextId}",
                Desc = "自定义高精像素技能",
                MpCost = 10,
                Power = -180,
                EffectKind = "Damage",
                TargetScope = "SingleEnemy",
            };
            var pres = new SkillPresentationDef
            {
                SkillId = nextId,
                Label = item.Name,
                ActionStyle = "StepCast",
                VfxKey = "holy",
                HitTime = 0.36f,
                Hitstop = 0.055f,
                ReleaseTime = 1.25f,
                ShakeAmp = 0.05f,
                ShakeDur = 0.12f,
                CameraCue = "CritBreath",
                VfxScale = 1.05f,
                Notes = "在角色与技能演出工坊新建",
            };
            _db.UpsertItem(item);
            _db.UpsertSkillPresentation(pres);
            _selectedSkillId = nextId;
            _dirty = true;
            _statusMessage = $"已创建新技能 #{nextId} {item.Name}（可直接挂给任意角色或怪物使用）";
        }

        // =========================================================================
        // TAB 3: ⚡ 50套战斗特效实验室 (Click-to-Inspect + Side-by-Side Concept + Live Tuning)
        // =========================================================================
        private static readonly string[] VfxLabGroupKeys =
        {
            "", "Ultimates", "A_Melee", "B_FireExplosion", "C_WindThunder",
            "D_Support", "E_HeroMonsterAttacks", "F_TieredAndSpecials", "G_LifecycleDeathStates",
        };
        private static readonly string[] VfxLabGroupLabels =
        {
            "全50", "5大招", "近战", "火爆", "风雷", "辅助", "普攻", "分阶", "生命周期",
        };
        private static readonly string[] FloorDecalOptions =
        {
            "", "floor_rune_celestial", "floor_rune_arcane", "floor_rune_abyss",
            "floor_rune_nature", "floor_cracks_magma", "floor_cracks_shock",
        };
        private static readonly string[] LightCurveOptions =
        {
            "Bell", "ImpactSpike", "TripleStrobe", "MeteorDescent", "SustainedAura", "RainbowCycle",
        };
        private static readonly string[] ParticleStyleOptions =
        {
            "star4", "crystal", "feather", "smoke", "wind", "ember", "prism7", "lightning", "dust", "soul",
        };

        private int _vfxLabGroupIdx;
        private string _vfxLabSearch = "";
        private int _vfxLabSelectedIdx;
        private Vector2 _vfxLabLeftScroll;
        private Vector2 _vfxLabRightScroll;
        private bool _vfxLabPlaying = true;
        private float _vfxLabTime;
        private float _vfxLabSpeed = 1f;
        private bool _vfxLabShowFloor = true;
        private bool _vfxLabShowBack = true;
        private bool _vfxLabShowFront = true;
        private bool _vfxLabShowGlow = true;
        private string _vfxLabLoadedMetaKey = "";
        private JObject _vfxLabMetaJson;
        private bool _vfxLabMetaDirty;
        private readonly Dictionary<string, Texture2D> _conceptTexCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private string GetBlenderVfxJsonPath(string key)
        {
            return Path.Combine(Application.dataPath, "Resources", "VFX", "Flipbooks_Blender", $"{key}.json");
        }

        private Texture2D GetConceptTextureForEntry(HD2DBattleVfxSystem.VfxCatalogEntry entry)
        {
            if (_conceptTexCache.TryGetValue(entry.Key, out var cached)) return cached;
            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string imgPath = Path.Combine(repoRoot, "artifacts", "彩虹城堡1-50套战斗特效概念验收画廊", "images", $"{entry.Id:00}_{entry.Key}.jpg");
            if (!File.Exists(imgPath))
            {
                _conceptTexCache[entry.Key] = null;
                return null;
            }
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(imgPath));
                _conceptTexCache[entry.Key] = tex;
                return tex;
            }
            catch
            {
                _conceptTexCache[entry.Key] = null;
                return null;
            }
        }

        private void EnsureVfxLabMetaLoaded(string key, bool force = false)
        {
            if (!force && string.Equals(_vfxLabLoadedMetaKey, key, StringComparison.OrdinalIgnoreCase) && _vfxLabMetaJson != null)
                return;
            _vfxLabLoadedMetaKey = key;
            _vfxLabMetaDirty = false;
            string p = GetBlenderVfxJsonPath(key);
            if (File.Exists(p))
            {
                try { _vfxLabMetaJson = JObject.Parse(File.ReadAllText(p)); return; }
                catch { }
            }
            _vfxLabMetaJson = new JObject { ["key"] = key };
        }

        private static float JFloat(JObject o, string prop, float def) =>
            o != null && o[prop] != null && o[prop].Type != JTokenType.Null ? o[prop].Value<float>() : def;
        private static int JInt(JObject o, string prop, int def) =>
            o != null && o[prop] != null && o[prop].Type != JTokenType.Null ? o[prop].Value<int>() : def;
        private static string JStr(JObject o, string prop, string def) =>
            o != null && o[prop] != null && o[prop].Type != JTokenType.Null ? o[prop].Value<string>() : def;
        private static Color JColor(JObject o, string prop, Color def)
        {
            if (o != null && o[prop] is JArray arr && arr.Count >= 3)
                return new Color(arr[0].Value<float>(), arr[1].Value<float>(), arr[2].Value<float>(), 1f);
            return def;
        }
        private static void SetJColor(JObject o, string prop, Color c)
        {
            o[prop] = new JArray(Math.Round(c.r, 3), Math.Round(c.g, 3), Math.Round(c.b, 3));
        }

        private void Draw50VfxLabTab()
        {
            // Advance live flipbook clock
            double now = EditorApplication.timeSinceStartup;
            float dt = _lastEditorTick > 0.001 ? Mathf.Clamp((float)(now - _lastEditorTick), 0f, 0.05f) : 0.016f;
            _lastEditorTick = now;

            var catalog = HD2DBattleVfxSystem.All50Catalog;
            _vfxLabSelectedIdx = Mathf.Clamp(_vfxLabSelectedIdx, 0, catalog.Length - 1);
            var selected = catalog[_vfxLabSelectedIdx];
            EnsureVfxLabMetaLoaded(selected.Key);

            EditorGUILayout.BeginHorizontal();

            // ---- Left Pane: Group Filter + Search + All 50 Clickable VFX ----
            EditorGUILayout.BeginVertical(GUILayout.Width(315));
            _vfxLabSearch = EditorGUILayout.TextField(_vfxLabSearch, EditorStyles.toolbarSearchField);
            EditorGUILayout.BeginHorizontal();
            for (int g = 0; g < 5; g++)
            {
                Color prev = GUI.backgroundColor;
                if (_vfxLabGroupIdx == g) GUI.backgroundColor = new Color(0.38f, 0.72f, 1f);
                if (GUILayout.Button(VfxLabGroupLabels[g], EditorStyles.miniButton)) _vfxLabGroupIdx = g;
                GUI.backgroundColor = prev;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            for (int g = 5; g < VfxLabGroupLabels.Length; g++)
            {
                Color prev = GUI.backgroundColor;
                if (_vfxLabGroupIdx == g) GUI.backgroundColor = new Color(0.38f, 0.72f, 1f);
                if (GUILayout.Button(VfxLabGroupLabels[g], EditorStyles.miniButton)) _vfxLabGroupIdx = g;
                GUI.backgroundColor = prev;
            }
            EditorGUILayout.EndHorizontal();

            string groupFilter = VfxLabGroupKeys[Mathf.Clamp(_vfxLabGroupIdx, 0, VfxLabGroupKeys.Length - 1)];
            _vfxLabLeftScroll = EditorGUILayout.BeginScrollView(_vfxLabLeftScroll, EditorStyles.helpBox);
            for (int i = 0; i < catalog.Length; i++)
            {
                var e = catalog[i];
                if (!string.IsNullOrEmpty(groupFilter) && !string.Equals(e.Group, groupFilter, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.IsNullOrWhiteSpace(_vfxLabSearch))
                {
                    string q = _vfxLabSearch.Trim();
                    if (e.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && e.LabelCn.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && !e.Id.ToString().Contains(q))
                        continue;
                }
                bool sel = i == _vfxLabSelectedIdx;
                Color oldBg = GUI.backgroundColor;
                if (sel) GUI.backgroundColor = new Color(0.98f, 0.74f, 0.28f);
                if (GUILayout.Button($"#{e.Id:00}  {e.LabelCn}  [{e.Key}]", EditorStyles.miniButtonLeft, GUILayout.Height(24)))
                {
                    _vfxLabSelectedIdx = i;
                    _vfxLabTime = 0f;
                    _vfxLabPlaying = true;
                    EnsureVfxLabMetaLoaded(e.Key, force: true);
                    GUI.FocusControl(null);
                }
                GUI.backgroundColor = oldBg;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            // ---- Right Pane: Side-by-Side Concept vs Live 5-Pass Preview + Parameter Inspector ----
            EditorGUILayout.BeginVertical();
            _vfxLabRightScroll = EditorGUILayout.BeginScrollView(_vfxLabRightScroll);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"#{selected.Id:00}  {selected.LabelCn}   ({selected.Key} · {selected.Tier})", EditorStyles.boldLabel, GUILayout.MinWidth(260), GUILayout.ExpandWidth(true));
            Color prevPlayBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.32f, 0.84f, 0.56f);
            if (GUILayout.Button("▶ 在 BattleSandbox 实机 3D 播放", GUILayout.Width(215), GUILayout.Height(26)))
            {
                if (Application.isPlaying)
                {
                    HD2DBattleSandboxService.Tweak(
                        vfxKey: selected.Key,
                        onHero: selected.TargetSelfOrAlly,
                        heroPose: selected.SuggestedHeroPose.ToString(),
                        heroIndex: 0);
                    _statusMessage = $"已在 BattleSandbox 实机播放 #{selected.Id:00} {selected.LabelCn} [{selected.Key}] + 动作 {selected.SuggestedHeroPose}";
                }
                else
                {
                    _statusMessage = "请先进入 BattleSandbox.unity 的 PlayMode（或点菜单 Rainbow Castle → Battle Sandbox），即可一键实机 3D 播放！";
                }
            }
            GUI.backgroundColor = _vfxLabMetaDirty ? new Color(1f, 0.78f, 0.30f) : new Color(0.55f, 0.85f, 1f);
            if (GUILayout.Button(_vfxLabMetaDirty ? "💾 保存参数 & 热刷新 *" : "💾 保存参数", GUILayout.Width(140), GUILayout.Height(26)))
            {
                SaveVfxLabMeta(selected.Key);
            }
            GUI.backgroundColor = prevPlayBg;
            EditorGUILayout.EndHorizontal();

            // Side-by-Side Stage: Left = Nano Banana 3 Concept, Right = Live Multi-Layer 5-Pass Playback
            var asset = GetPreviewVfx(selected.Key, HD2DBattleVfxSystem.PackBlender);
            float dur = asset != null ? asset.Duration : 1f;
            if (_vfxLabPlaying && dur > 0.01f)
            {
                _vfxLabTime = (_vfxLabTime + dt * _vfxLabSpeed) % dur;
                Repaint();
            }

            Rect dualR = GUILayoutUtility.GetRect(10f, 300f, GUILayout.ExpandWidth(true));
            float halfW = (dualR.width - 10f) * 0.5f;
            Rect leftR = new Rect(dualR.x, dualR.y, halfW, dualR.height);
            Rect rightR = new Rect(dualR.x + halfW + 10f, dualR.y, halfW, dualR.height);

            // Left: Concept Art Reference
            EditorGUI.DrawRect(leftR, new Color(0.06f, 0.08f, 0.13f, 1f));
            var conceptTex = GetConceptTextureForEntry(selected);
            if (conceptTex != null)
            {
                GUI.DrawTexture(new Rect(leftR.x + 4, leftR.y + 22, leftR.width - 8, leftR.height - 26), conceptTex, ScaleMode.ScaleToFit);
            }
            GUI.Label(new Rect(leftR.x + 8, leftR.y + 4, leftR.width - 16, 18), "定稿概念图 (Nano Banana 3 1:1 验收基准)", EditorStyles.whiteMiniLabel);

            // Right: Live 5-Layer Playback Preview
            EditorGUI.DrawRect(rightR, new Color(0.06f, 0.10f, 0.14f, 1f));
            int frames = asset != null ? Mathf.Max(1, asset.Frames) : 1;
            int curFrame = Mathf.Clamp(Mathf.FloorToInt((_vfxLabTime / Mathf.Max(0.01f, dur)) * frames), 0, frames - 1);
            Rect stageR = new Rect(rightR.x + 8, rightR.y + 24, rightR.width - 16, rightR.height - 32);
            float sq = Mathf.Min(stageR.width, stageR.height);
            Rect vfxDrawR = new Rect(stageR.x + (stageR.width - sq) * 0.5f, stageR.y + (stageR.height - sq) * 0.5f, sq, sq);

            // Layer 1: FloorPass Decal preview (perspectively squashed ellipse at bottom!)
            string fDecalName = JStr(_vfxLabMetaJson, "floorDecal", "");
            if (_vfxLabShowFloor && !string.IsNullOrEmpty(fDecalName))
            {
                var fTex = Resources.Load<Texture2D>($"VFX/FloorDecals/{fDecalName}");
                if (fTex != null)
                {
                    Color fc = JColor(_vfxLabMetaJson, "floorColor", Color.white);
                    Color prevC = GUI.color;
                    GUI.color = new Color(fc.r, fc.g, fc.b, 0.85f);
                    Rect flR = new Rect(vfxDrawR.x + sq * 0.08f, vfxDrawR.y + sq * 0.68f, sq * 0.84f, sq * 0.28f);
                    GUI.DrawTexture(flR, fTex, ScaleMode.StretchToFill);
                    GUI.color = prevC;
                }
            }
            if (asset != null && asset.FrontColor != null)
            {
                int cols = Mathf.Max(1, asset.Columns);
                int rows = Mathf.Max(1, asset.Rows);
                int col = curFrame % cols;
                int rowFromTop = curFrame / cols;
                int rowFromBot = (rows - 1) - rowFromTop;
                Rect uvR = new Rect((float)col / cols, (float)rowFromBot / rows, 1f / cols, 1f / rows);
                if (_vfxLabShowBack && asset.BackColor != null)
                    GUI.DrawTextureWithTexCoords(vfxDrawR, asset.BackColor, uvR);
                if (_vfxLabShowFront)
                    GUI.DrawTextureWithTexCoords(vfxDrawR, asset.FrontColor, uvR);
                if (_vfxLabShowGlow && asset.FrontGlow != null)
                {
                    Color prevC = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.65f);
                    GUI.DrawTextureWithTexCoords(vfxDrawR, asset.FrontGlow, uvR);
                    GUI.color = prevC;
                }
            }
            GUI.Label(new Rect(rightR.x + 8, rightR.y + 4, rightR.width - 16, 18),
                $"实机 5 层组合预览  |  帧 {curFrame + 1}/{frames}  ({asset?.FrameW}×{asset?.FrameH} @ {asset?.Fps:F0}fps)", EditorStyles.whiteMiniLabel);

            // Playback controls & Layer Toggles
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            if (GUILayout.Button(_vfxLabPlaying ? "⏸ 暂停" : "▶ 播放", GUILayout.Width(68))) _vfxLabPlaying = !_vfxLabPlaying;
            _vfxLabTime = EditorGUILayout.Slider(_vfxLabTime, 0f, Mathf.Max(0.05f, dur));
            _vfxLabSpeed = EditorGUILayout.Slider(_vfxLabSpeed, 0.25f, 2.0f, GUILayout.Width(130));
            _vfxLabShowFloor = GUILayout.Toggle(_vfxLabShowFloor, "地阵", "Button", GUILayout.Width(42));
            _vfxLabShowBack = GUILayout.Toggle(_vfxLabShowBack, "后层", "Button", GUILayout.Width(42));
            _vfxLabShowFront = GUILayout.Toggle(_vfxLabShowFront, "前层", "Button", GUILayout.Width(42));
            _vfxLabShowGlow = GUILayout.Toggle(_vfxLabShowGlow, "辉光", "Button", GUILayout.Width(42));
            EditorGUILayout.EndHorizontal();

            // Live Editable JSON Parameters Inspector
            float prevLabelW = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 250f;
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("1. 节奏、尺度与辉光 (Flipbooks_Blender/" + selected.Key + ".json)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            _vfxLabMetaJson["fps"] = Math.Round(EditorGUILayout.Slider("帧率 FPS", JFloat(_vfxLabMetaJson, "fps", 18f), 8f, 36f), 1);
            _vfxLabMetaJson["worldHeight"] = Math.Round(EditorGUILayout.Slider("3D 世界高度 (worldHeight)", JFloat(_vfxLabMetaJson, "worldHeight", 2.8f), 1.0f, 5.5f), 2);
            _vfxLabMetaJson["hdrGlowBoost"] = Math.Round(EditorGUILayout.Slider("HDR 辉光倍率 (hdrGlowBoost)", JFloat(_vfxLabMetaJson, "hdrGlowBoost", 2.2f), 1.0f, 4.0f), 2);
            _vfxLabMetaJson["hitTime"] = Math.Round(EditorGUILayout.Slider("爆发峰值时间 (hitTime)", JFloat(_vfxLabMetaJson, "hitTime", 0.16f), 0.04f, 1.2f), 2);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("2. Layer 1 水平贴地法阵 / 裂地纹 (FloorPass · 严格踩在脚下不遮脚)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            int fdIdx = Math.Max(0, Array.IndexOf(FloorDecalOptions, JStr(_vfxLabMetaJson, "floorDecal", "")));
            fdIdx = EditorGUILayout.Popup("地面贴花纹理 (floorDecal)", fdIdx, FloorDecalOptions);
            _vfxLabMetaJson["floorDecal"] = FloorDecalOptions[fdIdx];
            _vfxLabMetaJson["floorScale"] = Math.Round(EditorGUILayout.Slider("地面法阵尺寸 (floorScale)", JFloat(_vfxLabMetaJson, "floorScale", 2.2f), 0.8f, 4.5f), 2);
            _vfxLabMetaJson["floorSpinSpeed"] = Math.Round(EditorGUILayout.Slider("旋转角速度 deg/s (floorSpinSpeed)", JFloat(_vfxLabMetaJson, "floorSpinSpeed", 0f), -90f, 90f), 1);
            _vfxLabMetaJson["floorIntensity"] = Math.Round(EditorGUILayout.Slider("自发光强度 (floorIntensity)", JFloat(_vfxLabMetaJson, "floorIntensity", 1.55f), 0.3f, 3.0f), 2);
            SetJColor(_vfxLabMetaJson, "floorColor", EditorGUILayout.ColorField("地面法阵染色 (floorColor)", JColor(_vfxLabMetaJson, "floorColor", Color.white)));
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("3. 实时 URP 点光源、边缘反光与舞台压暗 (4项氛围引擎)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            int lcIdx = Math.Max(0, Array.IndexOf(LightCurveOptions, JStr(_vfxLabMetaJson, "lightCurve", "Bell")));
            lcIdx = EditorGUILayout.Popup("光强时间包络 (lightCurve)", lcIdx, LightCurveOptions);
            _vfxLabMetaJson["lightCurve"] = LightCurveOptions[lcIdx];
            SetJColor(_vfxLabMetaJson, "lightColor", EditorGUILayout.ColorField("主光源颜色 (lightColor)", JColor(_vfxLabMetaJson, "lightColor", Color.white)));
            _vfxLabMetaJson["lightIntensity"] = Math.Round(EditorGUILayout.Slider("实时点光强度 (lightIntensity)", JFloat(_vfxLabMetaJson, "lightIntensity", 10f), 0f, 24f), 2);
            _vfxLabMetaJson["lightRange"] = Math.Round(EditorGUILayout.Slider("点光辐射半径 (lightRange)", JFloat(_vfxLabMetaJson, "lightRange", 8f), 3f, 16f), 2);
            _vfxLabMetaJson["arenaDimAmount"] = Math.Round(EditorGUILayout.Slider("大招舞台压暗 (arenaDimAmount)", JFloat(_vfxLabMetaJson, "arenaDimAmount", 0f), 0f, 0.78f), 2);
            _vfxLabMetaJson["targetRimIntensity"] = Math.Round(EditorGUILayout.Slider("角色边缘反光强度 (targetRimIntensity)", JFloat(_vfxLabMetaJson, "targetRimIntensity", 1.4f), 0f, 2.8f), 2);
            _vfxLabMetaJson["skyFlashIntensity"] = Math.Round(EditorGUILayout.Slider("雷电/爆裂天光频闪 (skyFlashIntensity)", JFloat(_vfxLabMetaJson, "skyFlashIntensity", 0f), 0f, 2.5f), 2);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("4. 60fps 手绘 3D HDR 粒子伴随群 (Particle Ensemble)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            int psIdx = Math.Max(0, Array.IndexOf(ParticleStyleOptions, JStr(_vfxLabMetaJson, "particleStyle", "star4")));
            psIdx = EditorGUILayout.Popup("手绘粒子形态 (particleStyle)", psIdx, ParticleStyleOptions);
            _vfxLabMetaJson["particleStyle"] = ParticleStyleOptions[psIdx];
            _vfxLabMetaJson["sparkCount"] = EditorGUILayout.IntSlider("粒子爆发数量 (sparkCount)", JInt(_vfxLabMetaJson, "sparkCount", 20), 0, 60);
            EditorGUILayout.EndVertical();

            if (EditorGUI.EndChangeCheck())
            {
                _vfxLabMetaDirty = true;
            }
            EditorGUIUtility.labelWidth = prevLabelW;

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        private void SaveVfxLabMeta(string key)
        {
            if (_vfxLabMetaJson == null) return;
            string path = GetBlenderVfxJsonPath(key);
            File.WriteAllText(path, _vfxLabMetaJson.ToString(Formatting.Indented) + "\n");
            AssetDatabase.Refresh();
            _previewVfxCache.Clear();
            var liveVfx = FindAnyObjectByType<HD2DBattleVfxSystem>();
            liveVfx?.InvalidateCache(key);
            _vfxLabMetaDirty = false;
            _statusMessage = $"已保存并热刷新特效参数：Flipbooks_Blender/{key}.json";
        }
    }
}
