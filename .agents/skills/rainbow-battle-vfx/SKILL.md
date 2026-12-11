---
name: rainbow-battle-vfx
description: 《彩虹城堡1·七彩宝石篇》HD-2D 战斗技能特效标准制作流水线（普攻/武器技/1–4级元素法术/治疗复活/Boss 绝技与主角奥义）。固化「概念先行 → 1024px+ 高精手绘分层原画 → 6 套专用 URP Shader（含羊皮纸三段燃蚀/空气折射/圣殿神照光/地阵打光）→ 实时 3D 物理粒子与 NeoPixel 动态光照 → 音画三拍同步 → 1080p 30fps 实机逐帧目检」全流程与 10 条避坑铁律。当用户说「做/重制/铺量 XX 技能特效」「新增魔法/奥义/Boss 技能特效」「按标杆风格升级剩余技能」「调 XX 特效打击感/清晰度/粒子」时使用。
---

# 《彩虹城堡》HD-2D 战斗技能特效统一制作与铺量规范

本 Skill 沉淀自《彩虹城堡1·七彩宝石篇》**6 招旗舰标杆技能**（历经 27 轮实机打磨、覆盖全部 6 大游戏内 HD-2D 战斗场景验收通过）的完整制作方法论，用于后续剩余 40+ 招主角技能、治疗增益与 Boss 绝技的稳定铺量，确保全游戏战斗特效在**手绘锐度、打击感、粒子体积感、场景融合度与性能表现**上 100% 保持标杆水准。

> 6 套专用 Shader 参数表、核心 C# 入口、6 大战斗场景实机录屏命令模板及铺量排期，见 [references/pipeline-and-shaders.md](references/pipeline-and-shaders.md)。

---

## 一、核心制作范式（三位一体混合管线）

实机反复验证得出唯一 100 分架构：**高精手绘赛璐璐主形体（1024px+） × Unity 6 实时 3D HDR 物理粒子（60fps） × NeoPixel 舞台实时动态光照**。

- **彻底淘汰**：纯低帧模糊序列帧（帧率感低、缺乏体积）、纯代码手搓低清图形（如 `64×64`/`96×128` 折线或梯形，与手绘背景画风严重割裂）、无细节纯色地板圆盘/实体粗光柱。
- **6 招标杆模板（铺量时先对号入座选模板）**：

| 模板类别 | 定稿标杆 | 关键视觉结构与节奏特征 |
| :--- | :--- | :--- |
| **坠落/重击系** | `01 丽莎 · 四级火焰` | 独立高空手绘熔岩巨石清晰斜坠 → 触地瞬间引爆双层插帧火浪 + 熔岩地裂 + `275` 枚真实重力碰撞弹跳火星 |
| **近战斩击系** | `02 阿凯 · 寒光斩` | 超锐手绘弯弧刀光（`HD2DCinematicSlash`）+ 碎晶飞溅 + 空气热浪折射（`HD2DVfxDistortion`）+ 实时地面扫光 |
| **高速弹道系** | `03 艾亚 · 穿心箭` | 专属 `1024×384` 手绘光箭平直破空（`0.105s` 高爆发弹道）→ 触敌零延迟瞬爆锐利八芒星 |
| **天象群攻系** | `04 丽莎 · 三级雷电` | 暗紫雷云 `2:1` 无拉伸高空顶部淡入（`y=2.80–3.04`）→ 云腹紫电蓄闪 → 统一云腹高度 + 3D 闪电引导桥无缝直劈全敌阵 |
| **暗黑次元系** | `05 丽莎 · 死亡召唤` | 死神暗影升起 → 血镰斜斩撕裂空间裂口 → 短暂真空塌缩蓄压 → 纯净高饱和绯紫碎裂射线与 `512px` 虚空碎星爆破 |
| **终极奥义系** | `06 阿凯 · 七彩星爆` | 高饱和零方底棱钻宝石汇聚 → 7 色圣殿垂落神照光（`HD2DVolumetricBeam`）→ 主星爆与七星地阵同步 `_ParchmentBurn`「羊皮纸三段火边燃蚀消融」+ `340+` 枚旋转灰烬薄片与地阵金尘升空 |

---

## 二、10 条硬性美术与工程铁律（血泪避坑清单）

1. **高精手绘主形体 + 严禁模糊/低清程序化图形**
   - 陨石、斩击、光箭、雷云、法阵、空间裂口、星爆等主形体统一采用 `1024×1024`（或 `1024×384` / `512×512`）高精手绘赛璐璐透明 PNG，导入时关闭 Mipmap 防止糊边。
   - **禁止**在代码里用 `64×64`/`96×128` 临时生成粗糙折线、圆盘或梯形碎石叠加到高清舞台（例如历史教训：魔神殿旧版 `DemonSkyLightningFork` 与 `DemonFloatingRock`）。
2. **主形体 + 60fps 实时 3D 物理粒子双层驱动**
   - 任何高阶法术与奥义都不能只靠单层贴图/序列帧硬顶；必须叠合 Unity 实时 3D `ParticleSystem`（重力弹跳火星、碎冰飞晶、星尘、旋转燃灰薄片）与实时点光源脉冲，照亮角色/地面 `NeoPixel` 体积法线。
3. **三段式打击感铁律（清晰轨迹 → 零延迟瞬爆 → 有机余韵）**
   - **起手/轨迹**：投射物与陨石必须给出清晰可读的完整飞行/坠落轨迹，**严禁未触地/未触敌就提前起爆**；天象云层在目标正上方原地淡入酝酿，**严禁从画面侧边滑入**。
   - **命中爆点**：与 `skill_presentations.json` 的 `hitTime` 严格对齐，同步触发 `hitstop` 顿帧、定向震屏、高对比白金/补色瞬闪与爆裂扩散波。
   - **史诗收尾**：大招/高阶星爆优先启用 `HD2DCrispArtVfx.shader` 的 `_ParchmentBurn`（焦暗炭边 → 炽金橙红火线 → 白金热炭唇三段古卷燃蚀）配合升腾灰烬粒子收尾，避免廉价整体淡出。
4. **C# 严禁误用 `Mathf.SmoothStep` 替代 HLSL `smoothstep`（致命工程坑）**
   - Unity `Mathf.SmoothStep(from, to, t)` 是插值函数，不会把 `[edge0, edge1]` 外的输入归零；传入 `(0f, 16f, y)` 会把 Alpha 放大 16 倍炸出粗糊紫条，传入 `(0.75f, 0.98f, r)` 会把整张 Quad 染出半透明方形底！
   - 代码生成任意径向/边缘遮罩贴图时，**必须统一使用 `SmoothStep01(edge0, edge1, x)`**（先 `Mathf.Clamp01((x - edge0) / (edge1 - edge0))` 再 `u * u * (3f - 2f * u)`）。
5. **高饱和保色防死白（预乘/半透分层）**
   - 严禁大面积叠加高强度纯白 Additive 导致七彩/绯紫/翠绿全部泛白失真。主色光形与法阵走 AlphaBlend / 预乘保色，仅在刃锋、雷芯、燃蚀热唇与星芒核心点缀高光。
6. **高空构图与无缝衔接铁律**
   - 雷云/天象云层固定在高空黄金位（`y = 2.80–3.04`）、严格保持 `2:1` 原生比例不拉伸，为敌人头顶与伤害跳字留出充裕天际呼吸感。
   - 垂直雷柱/神照光统一以云腹目标高度（如 `_sharedThunderCloudBellyY`）为顶端，通过 `_TopFeather = 0.68`、暗云前置渲染队列（`+34/+36` 压在雷柱/3D 引导桥 `+32/+33` 之上）实现无缝直劈，**严禁**留空隙、穿出云顶或塞廉价圆形蓝光斑遮羞。
   - 敌阵群攻严格约束在敌方阵型区间，**严禁**闪电/火浪蔓延劈到友军站位。
7. **地面特效禁用平涂纯色圆盘与粗纯色圆环**
   - 地面一律使用极细镂空星纹魔法阵（`FloorDecals/floor_rune_*.png`）或发光裂地纹（`floor_cracks_*.png`），配 `HD2DFloorLightingSeal.shader` 叠合柔光晕，绝不画实心纯色大圆盘。
8. **拒绝密集恐惧与杂乱具象小贴图**
   - 爆点与消融粒子统一采用干净的几何星芒、棱晶碎片、流光丝缕或燃烧薄片，**禁止**高频刷出大量丑陋具象小图标（如密集小骷髅）。
9. **技能阶梯克制感与 HUD 统一**
   - 建立清晰强弱阶梯：`Lv1` 利落单点（`0.6–0.9s`）→ `Lv2` 清晰元素扩散（`1.0–1.3s`）→ `Lv3` 强场控/天象（`1.4–1.7s`）→ `Lv4 / Boss / 奥义` 全场史诗奇观（`2.0–3.0s`）。
   - 战斗技能横条统一走居中横条（`26px` 金色施法者标 + `40px` 粗体象牙白主技能名，约 `1:1.54` 比例，横条高 `124px`），与顶部动作播报互斥不重影；开篇/片尾宣传标题统一 1:1 复刻主界面 `LXGWNeoZhiSong.ttf` 粗体排版。
10. **双端数据同步 + 30fps 实机逐帧目检门禁**
    - 修改 `skill_presentations.json` 时必须同时保持 `content/rc1/` 与 `unity/Assets/StreamingAssets/ContentPacks/rc1/` 字节级一致，并通过 `python tools/validate_content_pack.py`（0 Errors / 0 Warnings）。
    - 任何技能完工前必须经 `BattleSandbox.unity` 确定性 30fps 录屏，抽 8 帧接触表亲自打开目检无误，再上传实机视觉证据（`node tools/upload_pr_evidence.mjs`）提 PR。

---

## 三、6 阶段铺量标准工作流

### 阶段 0：技能判型与模板对齐
1. 查询 `content/rc1/skill_presentations.json` 与 `HD2DBattleVfxSystem.cs` 的 `VfxCatalog`，确认 `skillId`、`vfxKey`、目标范围（单体/群体/友方）、阶梯等级与所属 6 大模板类别。
2. 确定配色主辅色（确保在草原/幽林/洞窟/古堡/神殿/魔神殿 6 种亮度场景下都具备清晰剪影与色相辨识度）。

### 阶段 1：概念先行（Concept-First）
1. 选取对应场景纯净实机战斗截图作为底图，调用 `cindy-art`（主模型 `google/gemini-nano-banana-3` 或手绘赛璐璐 `openai/gpt-image-2.6-sunburst`）绘制 1 张**峰值打击瞬间概念图**，锁定：
   - 主体剪影大小与构图重心（不挡英雄、不切 UI 顶栏）；
   - 色彩阶层（核心白金高光 → 主色赛璐璐饱和带 → 暗部轮廓/烟尘）；
   - 地面法阵/裂地纹与飞散粒子密度。
2. 概念图未获目检通过前，不进 Unity 写编排代码。

### 阶段 2：高精分层透明资产生产
1. 按需要拆层生成/精修 `1024px+` 透明底 PNG（主爆发体 / 飞行弹道或陨石 / 高空云层 / 镂空地阵），严禁把多个需要独立运动的元素画死在同一张图里。
2. 导出时校验透明通道干净无黑边、无残余半透方底，落盘至：
   - 主形体与粒子贴图：`unity/Assets/Resources/VFX/Particles/`
   - 地面法阵与裂地贴图：`unity/Assets/Resources/VFX/FloorDecals/`
3. 核对 `.meta` 导入配置（`mipmapEnabled: 0`，`alphaIsTransparency: 1`，压缩不糊锐边）。

### 阶段 3：Unity 演出编排、Shader 接入与粒子光照
1. 按类别接入：
   - 通用/元素/武器/天象招式：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.FlagshipCore.cs`
   - 主角终极奥义与 Boss 压轴大招：`unity/Assets/Scripts/Unity/Battle/HD2DBattleVfxSystem.Ultimates.cs`
2. 依据视觉需求挂载对应专用 Shader（详见 [references/pipeline-and-shaders.md](references/pipeline-and-shaders.md)），并配齐：
   - 命中同步的实时 3D `ParticleSystem`（火花/碎晶/星尘/燃灰）；
   - 实时 URP 动态点光源（照亮周围角色与地面 `NeoPixel` 法线）；
   - 相机推镜、顿帧与震屏联动。

### 阶段 4：音画三拍同步与数据校验
1. 在 `unity/Assets/Resources/Audio/BattleVfxSfx/` 配齐对应独立音效（起手蓄力 / 释放飞行 / 命中爆裂无廉价“叮”声），接入 `HD2DAudioManager.cs` 与 `HD2DBattlePresenter.cs`。
2. 同步更新 `content/rc1/skill_presentations.json` 与 `unity/Assets/StreamingAssets/ContentPacks/rc1/skill_presentations.json` 的 `hitTime`、`hitstop`、`releaseTime`、`shakeAmp`、`cameraCue`、`vfxScale`。
3. 运行 L0 与 EditMode 校验：
   ```bash
   python tools/validate_content_pack.py
   UNITY_PROJECT_PATH=./unity unity command test run --mode EditMode
   ```

### 阶段 5：30fps 实机录屏、8 帧逐帧目检与 PR 交付
1. 使用 `BattleSandbox.unity` 确定性录屏命令在目标场景（覆盖亮景如草原/神殿与暗景如洞窟/魔神殿）录制 1080p 30fps 序列帧（命令模板见参考文档）。
2. 生成 8 帧关键拍接触表（起手 → 蓄势 → 轨迹 → 命中前 1 帧 → 命中峰帧 → 扩散 → 消融 → 收尾），**逐项打开目检**：
   - [ ] 轨迹清晰可见，未触目标绝不提前爆炸
   - [ ] 主形体锐利有日系手绘感，无糊块/无方形半透底
   - [ ] 高空云/雷柱/光束无缝衔接，无穿顶/无廉价光斑/不劈友军
   - [ ] 实时粒子与地阵层次丰富，消融自然收尾
   - [ ] Unity Console 0 Errors / 0 Warnings
3. 验收通过后，用 `node tools/upload_pr_evidence.mjs --issue <编号> ...` 上传 1080p 对比图与实机 MP4 录像至 `pr-evidence` Release，按 `AGENTS.md` 走独立分支提交 PR（绝不把临时原始帧提交进 Git）。
