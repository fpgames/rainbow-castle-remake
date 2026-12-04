# 《彩虹城堡》HD-2D RPG 通用引擎与人机协同工具链架构规格（v1.0）

> **定位**：面向《彩虹城堡1·七彩宝石篇》HD-2D 重制版，同时从第一天起作为**跨代复用底座**设计——未来开发《彩虹城堡2·魔界双星篇》、3 代与衍生外传时，**引擎代码、渲染管线、战斗内核、脚本虚拟机与编辑器工具链 100% 复用**，只需替换或扩展独立的内容包（Content Pack）。  
> **技术栈**：Unity 6 (`6000.4.10f1`) + URP（Universal Render Pipeline）+ C# 确定性核心层 + JSON Schema 数据驱动 + Unity Pipeline CLI (`com.unity.pipeline`)。  
> **视觉路线**：经典 HD-2D 像素风（八方旅人 / DQ3 HD-2D 路线：3D 模块化场景光影 + 高清像素 Billboard 精灵 + 移轴景深/体积氛围）。  
> **平台策略**：**全系列统一横屏 16:9 为主画幅**（Android / iOS 横握 + Steam PC / Steam Deck 一套统一响应 UI，最大化 HD-2D 电影感与原作左敌右我回合制战斗演出）。

---

## 1. 核心架构原则：代码与内容彻底解耦

为了同时满足 **① 策划/制作人可视化配置** 与 **② AI Agent 自动化生成、校验、测试、截图**，整个工程严格拆成 **四层单向依赖**：

```mermaid
flowchart TD
    CP["Content Pack 内容包 (content/rc1, rc2, ...)<br/>纯 JSON + 资产索引 + JSON Schema 校验"] --> CORE["RainbowEngine.Core (纯 C# 确定性内核)<br/>零 UnityEngine 依赖：Combat / ScriptVM / WorldState / Save"]
    CORE --> UNITY["RainbowEngine.Unity (Unity 6 URP 表现层)<br/>HD-2D 渲染 / 自适应镜头 / 3D 瓦片建造器 / 音频 / 输入 / HUD"]
    CORE --> TESTS["RainbowEngine.Core.Tests (NUnit 自动化测试)<br/>1:1 原版公式校验 / 全剧情可达性回归 / AI 平衡模拟"]
    UNITY --> EDITOR["RainbowEngine.Editor (制作工具链 + CLI)<br/>59 地图一键转 3D 灰盒 / 场景检视器 / [CliCommand] AI 接口"]
    CP -.-> HUB["Cindy 重制工坊插件 (可视化驾驶舱)<br/>任务 / 演示 / 地图 / 剧本 / 战斗模拟器"]
```

### 为什么这样分层？
1. **换皮/做续作零入侵**：`content/rc1/` 是《彩虹城堡 1》，未来建 `content/rc2/` 即可立项《魔界双星篇》，完全不碰引擎源码。
2. **纯 C# 核可高速跑回归**：战斗数值、升级曲线、33 条事件脚本指令、154 开关状态机全部不依赖 `MonoBehaviour`，毫秒级就能用测试脚本跑完 10,000 场 Boss 战平衡模拟或通关路径检验。
3. **人机双友好**：
   - 人类策划通过 **Unity Editor 工具窗 + Cindy 工坊插件** 所见即所得地配地图、调数值、审剧本；
   - AI Agent 通过 **标准化 JSON Schema + Python 校验器 + Unity CLI (`com.unity.pipeline` 自定义 `[CliCommand]`)** 直接批量生成关卡灰盒、校验引用完整性、自动进 Play Mode 截 HD-2D 实机图回传到工坊陈列室。

---

## 2. 跨代内容包规范（Content Pack Schema v1）

每个作品（`rc1`、`rc2`、`spinoff_*`）对应独立目录 `content/<packId>/`，运行时同步打包至 `unity/Assets/StreamingAssets/ContentPacks/<packId>/`。

```text
content/rc1/
├── manifest.json       # 作品元信息：packId / title / version / entrySceneId / entryPos / ruleset
├── actors.json         # 角色、职业模板、怪物、Boss（含成长公式 ID、AI 循环技能、掉落表）
├── items.json          # 消耗品 / 武器 / 防具 / 饰品 / 技能魔法 / 关键道具（含七彩宝石标记）
├── learn_table.json    # 各职业/角色的升级习得技能表
├── maps.json           # 瓦片尺寸、底图/装饰层 TileID、碰撞/战斗背景字节（支持 3D 高度元数据扩展）
├── scenes.json         # 82 场景定义：绑定地图、BGM、遇敌池、NPC、触发区、传送门、入场与交互脚本 AST
├── flags.json          # 全局持久化布尔开关表（RC1 为 0..153）及初始事件说明
└── rules.json          # 可配置规则参数（命中率 93%、暴击率 7%、逃跑率 50%、卖价 70%、暗雷步数 16~21）
```

### 面向 2/3 代的扩展字段预留
- **`actors.json`**：预留 `element`（属性克制）、`passives`（被动特性）、`growthProfile`（公式标识，默认 `rc1_classic`）。
- **`maps.json`**：除原版 2D `tiles` / `collision` 外，预留 `elevation`（3D 高低差层）、`lightingPreset`（昼夜/洞窟/神殿光照预设）、`props3d`（灯笼/火把/喷泉/树木 3D 装饰物表）。
- **`scenes.json`**：脚本指令保留原版全部 33 条 Opcode，同时扩展 HD-2D 演出指令族（`cam_pan` 运镜、`cam_zoom` 推拉、`vfx` 特效、`fade` 渐变、`portrait` 立绘表情），老脚本零改动即可直接运行。
- **自动化校验器**（`tools/validate_content_pack.py`）：任何人工或 AI 修改内容包后，一键校验：
  - 所有 `scene.mapId` 指向有效地图；
  - 所有 `portal` 目标 `sceneId` 与坐标在目标地图边界内；
  - 所有 `fight` 敌人 ID、`item` 道具 ID、`aplayer` 角色 ID、`event[id]` 开关索引均存在且无悬空引用。

---

## 3. 经典 HD-2D 渲染管线与自适应镜头（Unity 6 URP）

### 3.1 经典 HD-2D 视觉配方（八方旅人 / DQ3 路线）
1. **世界比例与坐标约定**：
   - 原版 `16×16` 像素瓦片统一映射为 **1.0 × 1.0 Unity World Unit**；
   - 地面铺设在 `Y = 0`（支持 `elevation * 0.5f` 分级台阶与立体城墙挤出）；
   - 2D 角色与 NPC 使用 **Y 轴朝向相机的立牌（Cylindrical / Tilt-Matched Billboard）**，挂自定义 URP Lit Pixel-Art Shader：
     - `FilterMode.Point` + 禁用 Mipmap + 像素网格对齐，杜绝模糊与像素抖动；
     - 支持 **法线贴图（Normal Map）与双面阴影投射（Cast & Receive Shadows）**，让纸片像素人真实吃火把、窗户、神坛宝石的动态点光源和实时阴影。
2. **URP 后处理氛围栈（Mobile-First 性能预算）**：
   - **移轴景深（Tilt-Shift Bokeh / Gaussian DoF）**：模拟微缩箱庭感（移动端使用低开销 2-Pass 景深，PC 端开启高质量 Bokeh）；
   - **Bloom + ACES Tonemapping**：七彩宝石神坛、魔法技能、火把光源产生柔和辉光；
   - **高度雾 / 体积光束（Light Shafts 简化片元方案）**：神殿、森林、幻天塔营造纵深层次；
   - **SRP Batcher + GPU Instancing**：同图集 3D 模块瓦片合批，移动端稳锁 60 FPS（Draw Calls < 80）。

### 3.2 竖屏优先 + 桌面宽屏自适应镜头方案
原作是 `176×220`（`240×320`）经典竖版 RPG。得益于真 3D HD-2D 透视相机，我们采用**同一套 3D 世界 + 自适应视口策略**：

| 运行端 | 默认画幅 | 摄像机策略 | HUD 布局 |
|---|---|---|---|
| **Android / iOS（默认竖屏）** | `9:16` 竖屏单手 | 俯角 `32°~38°`，FOV `30°~35°`，角色居中偏上，保证前方探索视野充裕 | 上方 72% 为完整 HD-2D 3D 视口；下方 28% 为单手虚拟摇杆 / 经典 RPG 指令栏 / 快捷菜单 |
| **Android / iOS（可选横屏）** | `16:9` / 全面屏 | 保持垂直 FOV 一致，横向自动拓宽视野 | 左右拇指布局（左摇杆 + 右交互/菜单） |
| **Steam (PC / Steam Deck)** | `16:9` 宽屏（默认） | 垂直 FOV 锁定，水平自动展现更宽阔的 HD-2D 场景全景（设置内也支持切换「复古竖屏框」模式） | 底部经典 JRPG 浮层对话框 + 键盘/手柄全导航 |

---

## 4. 纯 C# 确定性游戏内核（`RainbowEngine.Core`）

位于 `unity/Assets/Scripts/Core/`，独立 `RainbowEngine.Core.asmdef`（**`noEngineReferences: true`**，彻底隔离 Unity 引擎 API）：

1. **`ContentDatabase` & Schema Models**：加载 `ContentPack` JSON，提供 O(1) 查询（`GetActor`, `GetItem`, `GetMap`, `GetScene`, `GetLearnSkills`）。
2. **`GameState` & `SaveSerializer`**：
   - 维护队伍成员（最多 4 人出战 + 替补）、背包、银币、当前场景与坐标朝向、全局布尔标志 `bool[] Flags`（154 位起，可动态扩容）、暗雷步数计数器；
   - 存档为纯 JSON，支持版本迁移、自动云存档与开发者快照回放。
3. **`GrowthCalculator` & `BattleEngine`**（100% 还原 `docs/01_mechanics_and_code.md` 公式，并受 `rules.json` 参数驱动）：
   - 4 大职业成长曲线（剑士 / 魔法师 / 战士 / 弓箭手，Lv 1~28，可由续作配置上限）；
   - 精确伤害公式：`phys = max(1, floor((ATK - DEF) * 13 * crit / 10))`，93% 命中、7% 奋力攻击（×2）、魔法无视 90% 防御（`max(1, |power| - floor(DEF/10))`）；
   - 速度行动条 + 敌方循环技能 AI + 1x/2x 倍速切换 + 掉宝判定；
   - 通过确定性 `IRandomSource` 接口注入随机种子，确保测试 100% 可复现。
4. **`ScriptVM`（事件脚本虚拟机）**：
   - 解析并执行结构化脚本命令（完整兼容原作 33 条指令：`if/else/end`, `say`, `black`, `choose`, `fight`, `shop`, `item`, `money`, `aplayer/rplayer`, `scene`, `trigger`, `dsprite`, `psound` 等）；
   - 异步/协程解耦设计：虚拟机遇到 `say` / `choose` / `fight` / `scene` 时挂起并产出 `ScriptYield` 指令，由 Unity 表现层执行完对话/战斗/切图后再回调 `Resume(result)`——因此无界面自动化测试也能瞬间跑通整条剧情链！

---

## 5. 制作工具链与 AI 协同工作流（`RainbowEngine.Editor`）

为了让制作人与 AI 都能高效生产 1/2/3 代内容，工具链围绕 **「一键导入 + 可视化微调 + CLI 自动化」** 搭建：

1. **原版地图 → HD-2D 3D 灰盒一键生成器**（Editor Menu & CLI）：
   - 读取 `ContentPack/maps.json` 与 `scenes.json`，根据碰撞字节自动生成 3D 地面网格 + 墙体/悬崖立体挤出 + NPC 站位点 + 传送门触发盒 + 默认灯光预设；
   - 美术只需替换模块化 3D 瓦片预制体（Prefab Palette），即可批量把 59 张地图全部升级为精致 HD-2D 场景。
2. **Unity Pipeline CLI (`com.unity.pipeline`) 自定义 `[CliCommand]`**：
   - 暴露给终端与 AI Agent 的标准化指令：
     - `rc_validate_pack`：校验内容包完整性；
     - `rc_build_scene <sceneId>`：按内容包一键生成指定场景的 HD-2D 预制体/场景；
     - `rc_run_battle_sim <heroId> <lv> <enemyId>`：调用核心战斗引擎跑平衡报告；
     - `rc_capture_preview <sceneId>`：进入场景自动截取 HD-2D 实机图，供直接推送到 Cindy 工坊「演示陈列室」。
3. **与 Cindy 工坊插件双向联动**：
   - `project-hub/tasks.json` 与 `project-hub/showcase.json` 作为进度与实机展示的唯一事实源；
   - 未来可在工坊直接编辑数值/剧情补丁并一键触发 `tools/validate_content_pack.py`。

---

## 6. Unity 工程目录与 Assembly 分层规划

```text
E:\RainbowCastleRemake\
├── content/
│   └── rc1/                        # 《彩虹城堡1》跨代标准内容包（唯一事实源）
├── docs/                           # 重制圣经（01~05）与本架构规格（06）
├── extracted/                      # 2006 原版无损逆向原始数据（只读归档）
├── tools/                          # 构建、校验、剧本编译与插件打包脚本
├── project-hub/                    # 活文档：tasks.json / showcase.json
├── cindy-plugin/                   # 《彩虹城堡重制工坊》Cindy 专属插件
└── unity/                          # Unity 6 (6000.4.10f1) URP 工程
    ├── Assets/
    │   ├── Art/                    # HD-2D 像素精灵、法线贴图、3D 模块瓦片套件、Shader
    │   ├── Audio/                  # 原版 MIDI 参考与现代重编 BGM / SFX
    │   ├── Prefabs/                # 角色立牌、HD-2D 相机机位、UI 预制体、3D 瓦片套件
    │   ├── Scenes/                 # Boot / FieldRuntime / BattleRuntime / VerticalSlice
    │   ├── Settings/               # URP Asset（Mobile / PC 两档画质）、后处理 Volume Profile
    │   ├── StreamingAssets/
    │   │   └── ContentPacks/rc1/   # 从 content/rc1/ 同步的运行时内容包
    │   └── Scripts/
    │       ├── Core/               # RainbowEngine.Core.asmdef (纯 C#，noEngineReferences: true)
    │       ├── Unity/              # RainbowEngine.Unity.asmdef (HD-2D 渲染/镜头/输入/UI 桥接)
    │       ├── Editor/             # RainbowEngine.Editor.asmdef (导入器/检视器/CLI 工具)
    │       └── Tests/
    │           └── EditMode/       # RainbowEngine.Core.Tests.asmdef (NUnit 单元测试)
    └── Packages/                   # URP / InputSystem / TextMeshPro / TestFramework / Pipeline
```

---

## 7. M2 垂直切片落地顺序（可验收里程碑）

| 阶段 | 交付物 | 验收标准 |
|---|---|---|
| **M2.1 工程建库与内容包** | `docs/06` 架构规格 + `content/rc1/` + 校验脚本 + `unity/` Unity 6 URP 工程 + 4 层 `asmdef` | 工程零报错打开，内容包 100% 校验通过，Core 内核可编译 |
| **M2.2 纯 C# 内核与单测** | `ContentDatabase` / `GameState` / `BattleEngine` / `ScriptVM` + NUnit 单测集 | 原版伤害/成长/遇敌/脚本状态机测试全绿 |
| **M2.3 HD-2D 场景建造器** | 地图 3D 灰盒一键生成器 + 像素 Billboard Shader + 移轴景深 + 自适应竖/横屏相机 | 在 Unity 里一键加载 `SC1003`（彩虹城堡）与 `SC1006/1007`（东亚大地图与亚古太村）并可自由行走交互 |
| **M2.4 首个可玩垂直切片** | 跑通「序章彩虹城堡领命 & 丽莎入队 → 东亚大地图 → 亚古太村 → 回合制实机战斗」闭环 | 可实机操作并输出首批 HD-2D 实机截图推送至工坊陈列室 |
