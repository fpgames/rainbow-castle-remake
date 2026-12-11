# 战斗特效管线、Shader 速查与实机录屏手册

本文档为 [../SKILL.md](../SKILL.md) 的配套技术参考，集中收录现有 6 套专用 VFX Shader、核心代码与资源路径、6 大战斗场景实机录屏命令模板及剩余技能铺量分批建议。

---

## 一、6 套专用 HD-2D 战斗 VFX Shader 速查

均位于 `unity/Assets/Resources/Shaders/`：

| Shader 文件 | 适用效果 | 关键材质属性与使用要点 |
| :--- | :--- | :--- |
| `HD2DCrispArtVfx.shader` | 高精手绘主体（陨石、雷云、雷柱、空间裂口、七彩星爆、地阵） | `_Dissolve`（0→1 渐蚀）、`_ParchmentBurn`（`1.0` 开启焦暗炭边→炽金橙红火线→白金热炭唇三段羊皮纸燃蚀）、`_TopFeather`（顶部羽化起始 `tileV`，雷柱接云腹推荐 `0.68`）、`_CoreBoost` / `_EdgeColor` |
| `HD2DCinematicSlash.shader` | 近战武器弯弧刀光、血镰斜斩 | 控制弧度扫过进度、超锐手绘刀锋边缘与高饱和冰银/绯红流光拖尾 |
| `HD2DVolumetricBeam.shader` | 圣殿七彩垂落神照光、光柱、圣光复活柱 | 柔边体积丁达尔光束，配合多色分束营造教堂神照光层次，避免生硬直筒色块 |
| `HD2DFloorLightingSeal.shader` | 3D 贴地魔法法阵、熔岩/雷击地裂 | 极细镂空符文线稿 + 动态旋转/脉动发光 + 地面柔光照明（禁用实心纯色圆盘） |
| `HD2DVfxDistortion.shader` | 斩击空气折射、次元塌缩空间扭曲、陨石冲击热浪 | 轻量屏幕扰动折射，增强命中瞬间空气撕裂感 |
| `UIAdditiveFlash.shader` | 命中全屏色温冲击闪帧 | 与 `HD2DBattleHud.cs` `_impactFlashOverlay` 联动，仅在 `HitTime` 瞬发 2–4 帧 |

---

## 二、核心代码、数据与资产路径

- **特效调度与目录**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.cs`
- **旗舰通用/元素/天象实现**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.FlagshipCore.cs`
- **主角奥义与 Boss 绝技实现**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.Ultimates.cs`
- **战斗演出、运镜与音画调度**：`unity/Assets/Scripts/Unity/HD2D/HD2DBattlePresenter.cs`
- **6 大舞台与环境动效**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleStage.cs`（注意：魔神殿环境闪电走 `SpawnDemonSkySheetFlash` 手绘天幕云闪，勿叠加低清程序化折线）
- **居中技能横条 HUD**：`unity/Assets/Scripts/Unity/UI/HD2DBattleHud.cs`（`26px : 40px`，高 `124px`）
- **技能演出节拍表（必须双端保持一致）**：
  - `content/rc1/skill_presentations.json`
  - `unity/Assets/StreamingAssets/ContentPacks/rc1/skill_presentations.json`
- **高精贴图与粒子素材**：
  - `unity/Assets/Resources/VFX/Particles/`（`1024px` 主体与粒子贴图）
  - `unity/Assets/Resources/VFX/FloorDecals/`（镂空法阵与裂地贴图）
  - `unity/Assets/Resources/Audio/BattleVfxSfx/`（独立战斗技能 `.ogg` 音效）
- **素材批量精修/纹理生成工具**：`tools/build_hires_vfx_textures.py`、`tools/audio/build_v21_sfx.py`

---

## 三、6 大游戏内战斗场景实机录屏命令模板

在工程根目录执行（前提：主 Unity Editor 已打开且无并行任务占用）：

| 主线顺序 | 场景名称 | `bg` | 推荐实机测试敌阵（不提前秒杀主角） | 亮度/对比度验收用途 |
| :---: | :--- | :---: | :--- | :--- |
| 1 | 野外草原（东亚大陆） | `1` | `35,38,31,42` | 强日光亮底验火/金/冰技能饱和度 |
| 2 | 迷雾幽林（迷雾森林） | `8` | `34,38,48,42` | 冷青夜雾验刀光/冰晶/绿光对比度 |
| 3 | 幽暗钟乳洞窟 | `2` | `40,41,43` | 深蓝暗穴验弹道/光箭/点光照明 |
| 4 | 古堡高塔露台 | `3` | `15,14,12` | 暮色紫金验高空雷云高度与城垛构图 |
| 5 | 古代神殿遗迹 | `6` | `22`（迪奥斯；注：`#24` 守护神 999 速会先手秒人，`#27–#30` 会自动升格为 `bg=7`） | 亮白大理石验暗黑/紫红技能反差 |
| 6 | 暗黑魔神殿 | `7` | `27`（黑暗骑士）或 `10`（索蒙） | 终局暗底验圣光/七彩奥义与羊皮纸燃蚀 |

### 确定性 1080p 30fps 录屏标准命令
```bash
# 1. 打开 BattleSandbox 并进入 PlayMode
UNITY_PROJECT_PATH=./unity unity command rc battle_sandbox_open
UNITY_PROJECT_PATH=./unity unity command editor.playmode start

# 2. 启动指定场景与满级全技能测试队列（注意 --output-dir 相对 unity/ 目录）
UNITY_PROJECT_PATH=./unity unity command rc battle_sandbox_start \
  --preset qa_ultimate_showcase --bg 3 --enemies 15,14,12 \
  --enemy-hp-override 4500 --hide-ui true

# 3. 确定性 30fps 录制（Lv.28 默认先手顺位：丽莎 → 阿凯 → 艾亚 → 雷曼）
UNITY_PROJECT_PATH=./unity unity command rc battle_sandbox_record \
  --output-dir "../project-hub/screenshots/vfx_verify/clip_name" \
  --fps 30 --max-frames 125 --script "skill:49:0"

# 4. 等待 DONE.txt 生成后退出 PlayMode
UNITY_PROJECT_PATH=./unity unity command editor.playmode stop
```

---

## 四、后续 44+ 招技能铺量分批建议

沿用已验证的 6 招标杆直接复用 Shader 与粒子组件，按同家族批量推进（每批做完统一 30fps 录屏目检并提独立 PR）：

1. **Batch A · 火焰 & 爆炸阶梯系**：`一级/二级/三级火焰`、`一级/二级/三级爆炸`、`恶魔火焰`、`地狱烈焰`（复用 `01 四级火焰` 熔岩材质、热浪折射与弹跳火星，严格拉开 Lv1→Lv4 规模阶梯）。
2. **Batch B · 风暴 & 雷电天象系**：`一级/二级/三级风暴`、`一级/二级雷电`、`雷霆斩`、`天雷斩`（复用 `04 三级雷电` 高空不拉伸云层、`SmoothStep01` 羽化与 3D 闪电引导桥）。
3. **Batch C · 武器技与物理重击系**：`气连斩`、重斧/拳击/暴击斩、各类远程弓箭与敌人投射物（复用 `02 寒光斩` `HD2DCinematicSlash` + `03 穿心箭` 高清平直弹道）。
4. **Batch D · 治疗、复活与攻防增益系**：`一/二/三级治疗`、`群疗`、`灵魂召唤复活`、`愤怒/会心/致命/追魂一击`、`守护祝福`（复用 `HD2DVolumetricBeam` 柔边圣光柱 + `floor_rune_nature/celestial` 镂空法阵 + 上升光羽粒子）。
5. **Batch E · 暗黑与 Boss 专属绝技系**：`暗黑波动`、`暗黑风暴`、`大地之光`、四天王与最终魔王索蒙专属大招（复用 `05 死亡召唤` 次元裂口 + `06 七彩星爆` 羊皮纸燃蚀消融与 3D 升腾灰烬）。
