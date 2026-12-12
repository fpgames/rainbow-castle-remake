# 战斗特效管线、Shader 速查与实机录屏手册

本文档为 [../SKILL.md](../SKILL.md) 的配套技术参考，集中收录现有 专用 VFX Shader、核心代码与资源路径、6 大战斗场景实机录屏命令模板及剩余技能铺量分批建议。

---

## 一、专用 HD-2D 战斗 VFX Shader 速查

均位于 `unity/Assets/Resources/Shaders/`：

| Shader 文件 | 适用效果 | 关键材质属性与使用要点 |
| :--- | :--- | :--- |
| HD2DLivingFire.shader | 火柱、弧焰、熔岩、火团、烟、穹顶与余烬 | 具体模式和参数见文末 |
| HD2DAnimeFire.shader | 补光和火星 | Mode 4 柔光与 Mode 7 余烬 |
| **`OctopathVfxScroll.shader`** | **实时 3D 体积火球壳、双壁螺旋炎柱、水平/倾斜 3D 光学火环、马赫冲击环** | `_NoiseScale`/`_ScrollSpeed` 双层 FBM 60fps 滚卷镂空雕刻，`_Dissolve` 渐蚀，`_FresnelPower`/`_FresnelInvert` 控外缘或炽心亮度，`_ZTest=LEqual` 支持真 3D 景深穿插 |
| `HD2DVolumetricBeam.shader` | **FF HD-2D 3D 体积光柱、炎柱发光脊柱、圣殿七彩垂落神照光** | 高菲涅尔边缘柔化（`FresnelPower 2.3~2.5`）与克制 `_Intensity`（`0.65~0.82` 防 ACES 惨白过曝），搭配宽银幕耀斑 `_anamorphicFlareTex` 与浅景深散景光斑 `_hd2dBokehParticleMat` 营造影院级光学质感 |
| `HD2DCrispArtVfx.shader` | 刚体/符号类高精手绘主体（陨石岩块、雷云、雷柱、空间裂口、七彩星爆、地阵） | `_Dissolve`（0→1 渐蚀）、`_ParchmentBurn`（`1.0` 开启三段羊皮纸燃蚀，仅限契合终极奥义）、`_TopFeather`（顶部羽化起始 `tileV`）、`_CoreBoost` / `_EdgeColor` |
| `HD2DCinematicSlash.shader` | 近战武器弯弧刀光、血镰斜斩 | 控制弧度扫过进度、超锐手绘刀锋边缘与高饱和冰银/绯红流光拖尾 |
| `HD2DFloorLightingSeal.shader` | 3D 贴地魔法法阵、熔岩/雷击地裂 | 极细镂空符文线稿 + 动态旋转/脉动发光 + 地面柔光照明（禁用实心纯色圆盘） |
| `HD2DVfxDistortion.shader` | 斩击空气折射、次元塌缩空间扭曲、地面冲击波热浪 | **渲染队列铁律：必须置于 `Queue <= Transparent + 16`（所有透明 VFX 之前）**，因采样 `_CameraOpaqueTexture` 仅含不透明背景，若放于透明火柱之后会把背景水晶/石壁覆写到火焰前方；垂直高密炎柱严禁叠加此折射 |
| `UIAdditiveFlash.shader` | 命中全屏色温冲击闪帧 | 与 `HD2DBattleHud.cs` `_impactFlashOverlay` 联动，仅在 `HitTime` 瞬发 2–4 帧 |

### `HD2DAnimeFire` 与 Batch A 对照定稿图还原时踩过的坑

- **项目没有 Tonemapping**（Bloom 阈值 0.95）：线性值超过 1 会直接截断成黄白。配色时绿、蓝通道给最终想要的值，只让红通道超过 1 去喂 Bloom（着色器里的 `Hot()`）。
- **加色柔光叠在紫色或明亮背景上会发粉发白**：Mode 4 的 `_P0.z` 是遮盖度，大面积的火光底衬要给 0.35–0.6，先压住背景再上色。
- **垫在角色身后的柔光必须竖直放**（`AfUpright()`，只跟镜头偏航）：正对镜头的面片下半截会前倾到角色身前，把角色洗白。
- **普通面片没有 `uv.zw`**：GPU 会把 `w` 补成 1，寿命、种子一律走材质参数，不读顶点流。
- **舞台点光太强会把地面照成一片橙黄**，透过半透明的贴地熔岩环看就是“黄盘子”：环的熔壳不透明度给到 0.9 以上，地面点光强度压在 3.5 以内。
- **这 6 招自己驱动舞台点光**：`HD2DBattlePresenter` 对 `SkillOwnsStageLighting()` 返回 true 的技能不再叠通用命中强光。
- 一级火焰的四道月牙使用 LfUpdateRibbon 沿独立曲线展开。火星脱离时继承切线速度，近侧余焰在爆心退去后短暂可见。
- 一级火焰和二级爆炸共用 LfCreateWrap，同一条弧焰分远近绘制，LfSetWrap 同步两面的燃尽进度。
- **对照帧别选命中闪白那几帧**：命中后目标会被游戏本身刷白并慢慢恢复（终极技约 0.6–1 秒），选闪白褪去后的帧。
- **沙盒录屏命中是随机的**：单体招用 `python tools/vfx_hit_check.py <录制目录>` 判断是否整招 MISS；群攻招每个目标独立判定，需要看一眼命中帧，有 MISS 就重录。
- **自检工具**：`tools/vfx_ref_compare.py`（左定稿图右实机并排）、`tools/vfx_zoom_all.sh`（逐招局部放大对照）、`tools/vfx_frame_sheet.py`（6 帧演进表）、`tools/vfx_build_review_video.py`（1080p30 有声验收视频）。

---

## 二、核心代码、数据与资产路径

- **特效调度、光学组件库与施法原点跟踪**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.cs`（含 `SetActiveCasterCenter`、`_bokehOrbTex`、`_anamorphicFlareTex`、`_pinpointStarTex`、`_sparkStreakParticleMat`、`_volBeamMesh`）
- **Batch A**：HD2DBattleVfxSystem.BatchAFireExplosion.cs 管理一级火焰与通用换算，BatchALivingFire.cs 和 BatchALivingFire2.cs 提供网格、粒子和其余五招。
- **旗舰通用/元素/天象实现**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.FlagshipCore.cs`
- **主角奥义与 Boss 绝技实现**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.Ultimates.cs`
- **战斗演出、运镜与音画调度**：`unity/Assets/Scripts/Unity/HD2D/HD2DBattlePresenter.cs`（播目标特效前自动调用 `SetActiveCasterCenter`）
- **6 大舞台与双槽动态点光**：`unity/Assets/Scripts/Unity/Battle/HD2DBattleStage.cs`（支持 `SetDynamicVfxLight(0/1)` 双槽位同时照亮地面与上层建筑；魔神殿环境闪电走 `SpawnDemonSkySheetFlash` 手绘天幕云闪）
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

## 四、分批铺量规划与辅助工具（粒子优先 × 严格等级递增）

### 剩余 44+ 招技能分批打磨排期（每批先锁定同系等级预算表，全实时 3D 粒子驱动，绝不套壳）

1. **Batch A · 火焰与爆炸**：三档火焰与三档爆炸已接入 HD2DLivingFire，实现位置见下文。
2. **Batch B · 风暴 & 雷电天象系**：`一级/二级/三级风暴`、`一级/二级雷电`（实时 3D 旋风/卷叶/风刃粒子流 + 严守在 Lv3 雷云标杆之下的雷电阶梯）。
3. **Batch C · 武器技与物理重击系**：`气连斩`、`雷霆斩/天雷斩`、`暴击强击`、`愤怒/会心/致命/追魂一击`、`普攻打击精修`。
4. **Batch D · 治疗、复活与防御守护系**：`单疗 1–3 级`、`群疗 1–4 级`、`灵魂召唤复活`、`单体防御 1–3 级`、`全体守护 1–3 级`。
5. **Batch E · 暗黑与 Boss 专属绝技系**：`恶魔火焰`、`地狱烈焰`、`恶魔风暴`、`大地之光`及魔王专属招式。

> 辅助工具：仅在少数需要特殊手绘作画剪影点缀时，可用 `tools/pack_i2v_vfx.py <vfx_key> <video.mp4> --size 512 --frames 16 --mode volumetric|luminous` 抽帧，严禁拿巨型二维序列帧贴片取代 3D 粒子系统。

## 活火 Shader 与 Batch A 实现位置（v29）

- 先看怪物在特效内的前后关系。以蝎王、树精、绿蝙蝠为例，核对近侧火焰能掠过身体、上半身仍可辨认、漂浮目标与地面留有高度差。对比原画时优先保留实机的空间关系。
- 03 / 05 / 06 使用 `LfAddContactFire` 生成近侧弧面，按目标宽高和离地高度定尺寸。Mode 8 的 `_P0` 四个值依次控制流速、横向漂移、向外展开幅度、强度。炎柱的近侧火带绕过目标，二级爆炸向外翻卷，三级爆炸根据各目标到爆心的距离错开火浪抵达时刻。

- 炎柱和爆炸柱芯使用 `_UprightAxis` 校正俯视透视带来的水平偏移。炎柱螺旋、上升火舌和余烬共用柱脚坐标。看连续帧时检查柱脚上方到顶栏下方的中心线，分开观察火丝摆动与整根柱子的倾斜。
- 三级爆炸的远侧冲击环、穹顶背面、烟、柱芯、内焰、穹顶正面与近侧冲击环依次绘制。Mode 2 的冲击环用 `_P3.z` 分远近，Mode 5 用 `_Cull` 分开绘制穹顶的两面。二级爆炸的金弧按网格顶点的前后权重分两次绘制。
- 三档爆炸的地面层以角色站位高度为准，空中命中点保留飞行高度。验收时检查绿蝙蝠下方的光圈、宽体怪物身前的火团、二级爆炸的脚边轮廓和三级爆炸中轴对后半环的遮挡。

- 01 / 03 / 04 / 05 使用各自的材质参数。Mode 1 的 `_P3.x` 取 3、4、6 时依次绘制月牙、炎柱螺旋、绕身弧焰。Mode 2 的 4、5、6 分别绘制熔岩双环、一级爆炸的浅色冲击波和二级爆炸的放射状火圈。
- Mode 3 的 `_P3.y` 取 1、2、3 时依次控制卷焰、扇形火舌和柱脚喷焰。Mode 4 的 `_P3.x=2` 为二级爆炸的烟团。Mode 6 的 `_P0.z` 控制星芒强度。一级火焰用 `_P0.w=1` 绘制命中点的横向光带，用 `_P0.w=2` 绘制弹道。
- 验收一级爆炸要看角色受击闪白结束后的几帧，确保卷焰和星芒能同时看见。二级爆炸要看火弧绕到身前的高度，避免遮住脸。

- 02 火焰龙卷和 06 三级爆炸的材质在 `BatchALivingFire2.cs` 配置。每个 Mode 独立解释 `_P3.x`，默认为 0。Mode 1 的 1、2 分别绘制龙卷主带与金星轨迹。Mode 2 的 1、2、3 分别绘制断续火圈、空中冲击波与延伸至穹顶外的地裂。Mode 0 和 Mode 4 的 1 分别控制爆炸柱芯配色、火云底光。
- 06 的高处喷焰从最后一排后方向两翼展开，低处火浪从穹顶中心贴地喷出。验收时检查中间目标的轮廓和脚下亮度，并观察两道冲击波收尾时是否有残影。

- Shader：`unity/Assets/Resources/Shaders/HD2DLivingFire.shader`（`RainbowEngine/HD2DLivingFire`，预乘 Alpha，ZTest LEqual，Cull Off；Mode 0~8 见 SKILL.md 文首）。
- `python tools/vfx_gen_fire_detail.py` 生成 `Resources/VFX/LivingFire/lf_detail.png`，按线性数据导入，启用 Repeat 与 mipmap，四通道依次为火丝、涡流、裂纹和细碎噪声。火柱与火带沿不同的局部坐标流动，地裂的采样位置保持固定。
- 基础设施与三级火焰：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.BatchALivingFire.cs`（`LfMaterial` / `LfAddColumn` / `LfAddRibbon` + `LfUpdateRibbon` / `LfFlames` + `LfEmit` + `LfUpdateFlames` / `PlayLivingFirePillarRoutine`）。
- 二级火焰龙卷与一 / 二 / 三级爆炸：`HD2DBattleVfxSystem.BatchALivingFire2.cs`（`LfAddRing`、`LfDomeMesh`、`PlayLivingFireTornadoRoutine`、`PlayLivingExplosionLv1Routine`、`PlayLivingExplosionLv2Routine`、`PlayLivingMegaExplosionRoutine`）。
- 一级火焰：`HD2DBattleVfxSystem.BatchAFireExplosion.cs`（弹道使用实时金线与橙色辉光，命中时甩出四道独立月牙和一圈火星）。
- 派发：`HD2DBattleVfxSystem.FlagshipCore.cs`。
- 录制与对照：`COMPILE=1 bash tools/vfx_record_batch_a.sh <输出目录> [01 02 ...]` → `bash tools/vfx_zoom_all.sh <输出目录> <各招峰帧>`（左定稿图 / 右实机）→ `python tools/vfx_frame_sheet.py` 出连续帧表。
