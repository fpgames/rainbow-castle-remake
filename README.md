# 《彩虹城堡1·七彩宝石篇》HD-2D 重制项目

> **Rainbow Castle 1: Seven-Color Gems — HD-2D Remake & Cross-Generation JRPG Engine**

保留 2006 年经典手机 JRPG《彩虹城堡1·七彩宝石篇》原版玩法、数值、剧情与隐藏要素原汁原味，在 **Unity 6 (`6000.4.10f1`) URP** 上全量升级为 **16:9 横屏 HD-2D**，并同步沉淀一套可复用于 2/3 代与衍生作的 **跨代 HD-2D RPG 通用引擎底座 + 人机协同（策划 + AI）制作工具链**。

- **引擎与渲染**：Unity `6000.4.10f1` · URP 3D (`17.4.0`) · 移轴景深 / ACES / Bloom / Contact AO / 动态水面与场景氛围粒子
- **目标平台**：移动端横屏（iOS / Android，内置虚拟摇杆）+ PC / Steam Deck（统一 16:9 响应式 UGUI）
- **音频引擎**：[Harken for Unity (`com.harken.core` 0.10.0)](https://harkenstudio.xd.com/)（XD 开源游戏音频引擎）
- **特效系统**：双轨特效管线 —— 高精像素 Flipbook（`pixelfx` / `pixel-vfx-codex` 离线烘焙）+ [Effekseer](https://effekseer.github.io/) 3D 实时粒子

---

## 实机画面预览

| HD-2D 探索实机（水体焦散 / Contact AO / 氛围微粒） | 2× 高清重绘 vs 原版复古（游戏内一键无损切换） |
| :---: | :---: |
| ![HD-2D 探索实机](project-hub/screenshots/overworld_atmos_final.png) | ![高清与复古对比](project-hub/screenshots/overworld_hd_vs_retro_v3.png) |

| 16:9 HD-2D 3D 战斗舞台与正式 UGUI | Effekseer 3D 魔法与必杀技演出 |
| :---: | :---: |
| ![HD-2D 战斗舞台](project-hub/screenshots/battle_hd.png) | ![Effekseer 技能演出](project-hub/screenshots/effekseer_setC_18_showcase.jpg) |

---

## 七彩宝石里程碑进度

| 宝石 | 阶段 | 进度 | 核心成果 |
| :---: | :--- | :---: | :--- |
| 🟡 黄宝石 | **M0 原版全量拆解与重制圣经** | **100%** | 36 个 `.class` 反编译、144 二进制文件 0 字节残留导出、`docs/01~06` 全套设计/剧本/架构圣经 |
| 🟢 绿宝石 | **M1 可视化项目工坊插件** | **100%** | `rainbow-castle-studio` v1.5.0（任务看板 / 59 图 60fps 漫游 / 1:1 战斗模拟器 / AVG 分章剧本 / MIDI 试听） |
| 🟠 橙宝石 | **M2 跨游戏内核与 HD-2D 探索切片** | **100%** | 跨代 `ContentPack v1`、`RainbowEngine.Core` 纯 C# 内核（5/5 NUnit 全绿）、`VerticalSlice_SC1003` 可玩闭环 |
| 🔴 红宝石 | **M3 3D 战斗舞台、美术音乐与工具链** | **95%** | 3D 战斗舞台 + 双轨特效管线、97/97 精灵 2× 高清锁格入库、Harken 0.10.0 全 16 BGM + 15 SFX、角色与技能演出工坊 |
| 🟣 紫宝石 | **M4 第一章：内乱的东亚大陆** | 0% | 萨班帝都 → 彩虹城堡 → 亚古太村 → 艾格拉 → 古城堡主线与存档闭环 |
| 🔵 靛 / 蓝宝石 | **M4 第二～四章与幻天塔决战** | 0% | 全 82 场景、3 张藏宝图支线、幻天塔策划者彩蛋与双端打包验收 |

---

## 引擎分层架构

采用严格的四层单向依赖，保证**核心逻辑与引擎渲染完全解耦**、**内容包跨代复用**：

```text
content/<packId>/                   ← 跨代标准内容包（JSON Schema v1，切换 rc1/rc2/rc3 无需改引擎代码）
        │
        ▼
RainbowEngine.Core                  ← 纯 C# 内核（noEngineReferences: true）
  ├─ ScriptVM (33 条原版脚本指令)       ├─ BattleEngine (1:1 伤害/暴击/AI/掉宝/成长)
  ├─ ContentDatabase                  └─ GameState (154 全局开关 / 队伍 / 背包 / 七彩宝石)
        │
        ▼
RainbowEngine.Unity                 ← Unity 6 URP HD-2D 表现层
  ├─ HD2DMapBuilder / 28° 立体建筑与抠图物件 / HD2DWater & HD2DTilemapLit Contact AO
  ├─ HD2DBattleStage / 4 层双轨特效 (PixelFX Flipbook + Effekseer 3D) / 动态运镜
  ├─ HD2DAudioManager (Harken 0.10.0 驱动 82 场景 BGM + 战斗切歌 + SFX)
  └─ 16:9 正式 UGUI（地名条 / 队伍卡 / 小地图 / AVG 对话框 / 战斗 HUD / 移动端虚拟摇杆）
        │
        ▼
RainbowEngine.Editor                ← Unity 编辑器工具链与 CLI 桥接
  ├─ RainbowActorSkillStudioWindow（角色与技能演出工坊：68 单位 / 53 套技能时间轴）
  ├─ RainbowSceneTools / EffekseerSetCTools / HarkenAudioSetupMenu / RetroPixelAssetImporter
  └─ com.unity.pipeline 自定义命令行接口（支持 AI 自动化验收与截帧）
```

详细架构规格见 [`docs/06_hd2d_engine_architecture.md`](docs/06_hd2d_engine_architecture.md)。

---

## 使用到的插件、应用与工具链总览

本仓库不仅包含 Unity 游戏工程本体，还整合了完整的 **Unity 插件、自研 Cindy 插件、独立桌面/Web 工作台与离线生产管线**。

### 1. Unity 端插件与官方包

| 名称 | 版本 | 仓库位置 / 来源 | 协议 | 用途说明 |
| :--- | :---: | :--- | :---: | :--- |
| **Harken for Unity** (`com.harken.core`) | `0.10.0` | `unity/Packages/com.harken.core/` | Apache-2.0 | XD 开源游戏音频中间件；加载 Vorbis Pack 驱动全 82 场景自动 BGM、Boss 战切歌、技能与 UI SFX（原生库由 Git LFS 管理） |
| **Effekseer for Unity** | `1.80.8` | `unity/Assets/Effekseer/` | MIT | 开源 3D 粒子特效插件，搭配 `unity/Assets/Resources/Effekseer/` 中 CC0 特效包演出华丽魔法与必杀技 |
| **Universal RP (URP)** | `17.4.0` | UPM (`com.unity.render-pipelines.universal`) | Unity | HD-2D 3D 光照、实时点光源、ACES 色调映射、HDR Bloom 与移轴景深 |
| **Cinemachine** | `3.1.8` | UPM (`com.unity.cinemachine`) | Unity | 探索跟随镜头、战斗区域化机位切换与受击震屏 |
| **Unity Input System** | `1.19.0` | UPM (`com.unity.inputsystem`) | Unity | 键鼠 / 手柄 / 移动端虚拟摇杆统一输入抽象 |
| **Newtonsoft.Json** | `3.2.1` | UPM (`com.unity.nuget.newtonsoft-json`) | MIT | `ContentPack` JSON 运行时与编辑器序列化 |
| **Unity Pipeline CLI** | `1.0.1` | UPM (`com.unity.pipeline`) | Unity | Unity 编辑器 CLI 桥接，支撑自动化建景、PlayMode 实机截图与回归验收 |
| **UGUI / Timeline / Test Framework / AI Navigation** | 内置最新 | `unity/Packages/manifest.json` | Unity | 16:9 正式 UI、演出时间轴、EditMode NUnit 单元测试与导航 |

### 2. 仓库内自研插件与 Agent 技能

| 名称 | 版本 | 路径 | 用途说明 |
| :--- | :---: | :--- | :--- |
| **彩虹城堡重制工坊** (`rainbow-castle-studio`) | `1.5.0` | `cindy-plugin/` | 专属 Cindy 插件：七彩宝石任务看板、实机陈列室、59 张地图 60fps 实时漫游器、1:1 战斗公式模拟器、AVG 双模式分章剧本阅读器、101 张像素素材与 16 首 MIDI 试听 |
| **Pixel-HD 像素高清化插件** (`pixel-hd`) | `1.0.0` | `plugins/pixel-hd/` | 独立 Cindy 插件：基于 MMPX 2× 放大底稿 + AI 语义精绘 + 等比精准锁格/色系锁定/轮廓防抖 + 自动验收 + 一键入库 Unity（配置见 `pixel-hd.config.json`） |
| **Mivo Pixel-HD Skill** | — | `.agents/skills/mivo-pixel-hd/` | 按需使用 Mivo Canvas 可视化画布精修角色/怪物后再接回 `pixel-hd` 锁格入库的 Agent 技能规范 |

### 3. 独立可视化工作台与应用

| 应用 | 路径 | 启动方式与说明 |
| :--- | :--- | :--- |
| **彩虹城堡重制工坊（Web / Open Artifact 应用）** | `artifacts/rainbow-castle-studio/` | 融合项目看板、地图漫游、剧情阅读与 **97 项 HD-2D 像素资产逐帧验收台**（支持在线评论与热刷新） |
| **HD-2D 全资产验收工作台（独立页）** | `artifacts/彩虹城堡1-hd-2d-全资产验收工作台/` | 独立 HD-2D 像素资产总览与对比验收页 |
| **Windows 独立桌面窗口启动器** | `tools/studio-app/` + `安装彩虹城堡重制工坊快捷方式.bat` | 自动拉起本地 Open Artifact 服务并以 Chrome/Edge `--app` 独立桌面窗口运行工坊；双击 `.bat` 可一键安装桌面与开始菜单快捷方式 |
| **Unity 内置「角色与技能演出工坊」** | `unity/Assets/Scripts/Editor/RainbowActorSkillStudioWindow.cs` | Unity Editor 菜单内可视化编排 68 个单位与 53 套技能时间轴/特效锚点 |

### 4. 外部配套应用与离线生产管线（`tools/`）

| 管线 / 工具 | 依赖外部软件或开源库 | 仓库脚本 | 说明 |
| :--- | :--- | :--- | :--- |
| **音频合成与 Harken 打包** | [Harken Studio 0.10.0](https://harkenstudio.xd.com/) | `tools/audio/synth_rainbow_audio.mjs`<br>`tools/audio/build_harken_project.mjs` | 从 16 首原版 MIDI 合成 44.1kHz 交响化 WAV + 15 套 SFX，并驱动 Harken CLI 编译为 Windows / macOS 双平台 Vorbis Pack |
| **高精像素特效烘焙** | [`patch-gg/pixelfx`](https://github.com/patch-gg/pixelfx) (MIT)<br>[`888wing/pixel-vfx-codex`](https://github.com/888wing/pixel-vfx-codex) (MIT) | `tools/bake_pixelfx_vfx.mjs`<br>`tools/bake_codex_vfx.mjs` | 离线烘焙 16 套双通（主体色 + HDR Bloom 加色）高精像素 Flipbook 特效序列图至 `unity/Assets/Resources/VFX/` |
| **HD-2D 像素批量重绘与防抖** | Node.js + `plugins/pixel-hd/` | `tools/hd_remaster_batch.mjs`<br>`tools/stabilize_walks.mjs`<br>`tools/relock_walks_clean.mjs`<br>`tools/publish_hd_to_unity.mjs`<br>`tools/build_review_web.mjs` | 判物定策略 → 直连生成 → 像素锁格与多帧行走刚体防抖 → 同步进 Unity 与验收工作台 |
| **原版拆解与内容包编译** | Python 3 + `tools/cfr.jar` (MIT) | `tools/extract_all.py`<br>`tools/build_bible_docs.py`<br>`tools/build_story_chapters.py`<br>`tools/build_content_pack.py`<br>`tools/validate_content_pack.py` | 反编译 2006 `.jar`、导出设计圣经与全量分章剧本、编译并 0 错误校验 `content/rc1/` |
| **3D 粒子特效编辑（可选）** | [Effekseer 1.80.8](https://effekseer.github.io/) | `unity/Assets/Scripts/Editor/EffekseerSetCTools.cs` | 编辑或新增 `.efkproj` / `.efkefc` 特效时使用；已有特效成品已直接入库 Unity |

---

## 目录结构

```text
rainbow-castle-remake/
├── unity/                         # Unity 6 (6000.4.10f1) URP HD-2D 游戏工程
│   ├── Assets/
│   │   ├── Scripts/
│   │   │   ├── Core/              #   纯 C# 内核 (RainbowEngine.Core)
│   │   │   ├── Unity/             #   HD-2D 渲染 / 战斗舞台 / 音频 / 正式 UGUI
│   │   │   ├── Editor/            #   角色与技能演出工坊 / 建景与音频编辑器工具
│   │   │   └── Tests/EditMode/    #   CoreRuntimeTests (NUnit)
│   │   ├── Scenes/                #   Main.unity 独立启动场景 + BattleSandbox.unity 战斗沙盒
│   │   ├── Resources/             #   HD(97) & Retro(97) 精灵 / VFX / Effekseer / Shaders / 思源宋体
│   │   ├── StreamingAssets/       #   ContentPacks/rc1 + Harken 双平台 GeneratedPacks
│   │   └── Effekseer/             #   Effekseer for Unity 1.80.8 插件
│   └── Packages/
│       ├── manifest.json          #   Unity 6 UPM 依赖清单
│       └── com.harken.core/       #   Harken for Unity 0.10.0 嵌入式包 (Apache-2.0)
├── content/rc1/                   # 跨代标准内容包 (actors / items / maps / scenes / flags / rules)
├── audio/RainbowCastleAudio/      # Harken Studio 0.10.0 音频工程 (.hsp + AudioSources + Busses)
├── docs/                          # 6 份重制圣经 (01 机制与代码 ~ 06 HD-2D 通用引擎架构)
├── original/                      # 2006 原版 rainbow_castle_1.jar (v1.5.0) 与攻略参考
├── extracted/                     # 原版解包、UTF-8 反编译源码与结构化 JSON/CSV 数据
├── cindy-plugin/                  # 《彩虹城堡重制工坊》Cindy 插件源码 (v1.5.0)
├── plugins/pixel-hd/              # Pixel-HD 像素高清化 Cindy 插件源码 (v1.0.0)
├── artifacts/                     # 重制工坊与 HD-2D 资产验收台 Open Artifact 交互应用
├── art-hd/                        # HD-2D 97 项资产高清化原始/锁格工作区与清单
├── project-hub/                   # 项目任务进度 (tasks.json)、陈列室 (showcase.json) 与精选实机截图
├── mivo-canvas-export/            # HD-2D 角色像素高清化前后对比导出图
├── tools/                         # Python / Node.js 全套拆解、内容编译、音频、VFX 烘焙与桌面启动器
├── .agents/skills/                # 项目专属 Agent 工作流技能 (mivo-pixel-hd)
├── pixel-hd.config.json           # Pixel-HD 项目级配置（2× 倍数、质检阈值、入库规则）
├── .lfsconfig                     # Git LFS 阿里云 OSS 加速端点配置（基于 fp-super-lfs，拉取免登录）
├── .gitignore                     # Unity / Node / Python / 临时抓帧 / 离线 vendor 忽略规则
└── .gitattributes                 # Unity Smart Merge 与 Git LFS 二进制资产追踪规则
```

---

## 快速开始

### 1. 克隆仓库（必须安装 Git LFS）

本仓库使用 **Git LFS** 管理 Harken / Effekseer 原生动态库（`.so` / `.dll` / `.dylib` / `.a`）、音频工程 `.wav`、编译后音频 Pack、字体、特效及图片资源：

```bash
git lfs install
git clone https://github.com/fpgames/rainbow-castle-remake.git
cd rainbow-castle-remake
git lfs pull
```

### 2. 在 Unity 6 中运行可玩垂直切片

1. 使用 **Unity Hub** 安装 **Unity `6000.4.10f1`** 并打开 `unity/` 目录。
2. 等待 UPM 解析完成并导入资产。
3. 打开独立启动场景 `unity/Assets/Scenes/Main.unity`，点击 **Play** 即可进入 16:9 HD-2D 彩虹城堡标题页与完整实机体验：
   - **移动 / 冲刺**：`WASD` 或方向键（按住 `Shift` 疾跑）
   - **交互 / 对话**：`Space` / `Enter` / `E`
   - **菜单 / 背包 / 七彩宝石**：`Esc`
   - **静音切换**：`F9`
   - **高清 / 复古画风切换**：支持游戏内与编辑器实时切换 2× HD 与原版 Retro 像素
4. **运行核心单测**：在 Unity 中打开 `Window → General → Test Runner → EditMode`，运行 `RainbowEngine.Core.Tests` 验证 `ScriptVM` 与 `BattleEngine`。

### 3. 安装并启动独立桌面版《彩虹城堡重制工坊》（Windows）

双击仓库根目录的 `安装彩虹城堡重制工坊快捷方式.bat`，即可在桌面和开始菜单生成独立窗口快捷方式（需要 Node.js 与 Open Artifact 运行时）。

### 4. 可选：复现离线管线（仅在需要重新编译内容/音频/特效时）

```bash
# 重新编译并校验跨代内容包 content/rc1/
python tools/build_content_pack.py
python tools/validate_content_pack.py

# 重新安装 Pixel-HD 插件依赖
cd plugins/pixel-hd && npm ci

# 如需重新离线烘焙像素战斗特效，手动拉取 MIT 开源烘焙依赖到 tools/vendor/（已被 .gitignore 忽略）
git clone https://github.com/patch-gg/pixelfx.git tools/vendor/pixelfx
git clone https://github.com/888wing/pixel-vfx-codex.git tools/vendor/pixel-vfx-codex
node tools/bake_pixelfx_vfx.mjs
node tools/bake_codex_vfx.mjs

# 如需重新合成 WAV 并用 Harken Studio 0.10.0 CLI 编译双平台音频 Pack
node tools/audio/synth_rainbow_audio.mjs
node tools/audio/build_harken_project.mjs
```

---

## Git LFS 与仓库瘦身策略

为保证开源克隆速度与 GitHub 仓库健康度，本仓库已做好完整的 `.gitignore`、`.gitattributes` 分层，并通过 [`.lfsconfig`](.lfsconfig) 接入开源的 [`fpgames/fp-super-lfs`](https://github.com/fpgames/fp-super-lfs) 阿里云 OSS 直连加速：

- **零配置免登录拉取 & 外部 Fork 安全提交 LFS**：公开克隆与 `git lfs pull` 自动通过 `.lfsconfig` 匿名直连 OSS 预签名下载，无需额外配置或登录；外部 Fork 贡献者提交包含新增 LFS 资源的 PR 时，只需在首次推送时输入 GitHub 用户名和只读 PAT 核验 Fork 身份，资源会自动上传到隔离暂存区，待维护者 Approve / 打标 `lfs-approved` / 合并 PR 后由 GitHub Actions 自动校验 SHA-256 并转正入正式库（详见 [`CONTRIBUTING.md`](CONTRIBUTING.md)）。
- **纳入 Git LFS 追踪**：原生库（`*.so`、`*.dll`、`*.dylib`、`*.a`、`*.bc`）、音频（`*.wav`、`*.ogg`、`*.mid` 及 `GeneratedPacks/**/*.bytes`）、图片与动图（`*.png`、`*.jpg`、`*.webp`）、字体（`*.otf`）、Effekseer 二进制资源（`*.efkefc`、`*.efkmodel`）与归档（`*.jar`）。
- **README 展示图直存 Git**：`README.md` 首页展示的 4 张封面图及 `docs/assets/**` 在 `.gitattributes` 中排除出 LFS，直接存为普通 Git 对象，确保 GitHub 网页版原生渲染不裂图。
- **已排除在仓库之外（`.gitignore`）**：
  - Unity 自动生成目录：`unity/Library/`、`Temp/`、`Obj/`、`Logs/`、`Builds/`、`UserSettings/` 及 IDE 工程文件
  - 构建缓存与依赖：`**/node_modules/`、`**/__pycache__/`、`**/*.cindy`、`audio/RainbowCastleAudio/.cache/`、`audio/raw_wav/`（与 `AudioSources/` 重复且可脚本一键重建）
  - 外部离线工具下载目录：`tools/vendor/`（含 Effekseer 安装包与第三方上游仓库，烘焙成品已直接提交在 `unity/Assets/Resources/` 中）
  - 开发期逐帧录屏与批量审计临时图：`project-hub/screenshots/{battle_frames_v8,effekseer_audit,audit_abc,...}/` 与本地运行日志/快捷方式（`*.log`、`*.lnk`、`.artifact-server.*`）

---

## 开源协议与第三方鸣谢

本项目集成或使用了以下优秀的开源项目与资源，特此鸣谢并保留其原始许可声明：

- **[Harken for Unity](https://harkenstudio.xd.com/)** (`com.harken.core` 0.10.0, XD) — Apache License 2.0（详见 `unity/Packages/com.harken.core/LICENSE.md` 与 `NOTICE.md`）
- **[Effekseer for Unity](https://effekseer.github.io/)** (1.80.8) — MIT License；内置 CC0 特效素材包
- **[Source Han Serif SC](https://github.com/adobe-fonts/source-han-serif)** (`SourceHanSerifSC-SemiBold.otf`) — SIL Open Font License 1.1
- **[MMPX](https://casual-effects.com/research/McGuire2021PixelArt/index.html)** (Morgan McGuire & Mara Gagiu, 2021) — MIT License（用于 `plugins/pixel-hd`）
- **[patch-gg/pixelfx](https://github.com/patch-gg/pixelfx)** & **[888wing/pixel-vfx-codex](https://github.com/888wing/pixel-vfx-codex)** — MIT License（用于离线像素战斗特效烘焙）
- **[CFR Java Decompiler](https://www.benf.org/other/cfr/)** — MIT License
