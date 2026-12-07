---
name: rainbow-playtest
description: 使用 TypeSafe AI 的 System One 决策模型 Jev（jev-1.14.0 / jev-latest）与 Unity 6 实机桥（rc playtest_observe/act/reset）对《彩虹城堡》HD-2D 重制版执行真机 AI 玩法通关测试、盲测引导体检、商店/战斗/存档专项验证与视觉 UI 质检。当用户说「测一下 XX」「盲测第一章」「用 Jev 跑通第 N 章」「跑一遍玩法测试」「测一下商店/战斗/引导/UI有没有遮挡」时使用。
---

# 《彩虹城堡》Jev System One 真机玩法测试手册

让 **TypeSafe AI · Jev** 作为真实玩家在 Unity 6 PlayMode 中通过真实碰撞层 A* 行走、NPC 交互、商铺买卖、装备穿脱、CTB 战斗与存读档完成玩法测试，并利用 Jev 的**校准置信度（`confidence`）**与**图像质检（`Noul + Score + Box`）**自动捕捉引导迷路、软锁卡死、数值异常与 UI 视觉缺陷。

## 核心设计原则（遵循 TypeSafe System One 规范）

- **Jev 做判断，代码做决策与算数**：所有血蓝百分比、金币差额、装备属性提升值、A* 碰撞寻路与防原地打转回退都在 C# / Node 代码中精确完成；只把封闭候选集的语义判断（`choice`）、体验探针（`noul`）、质量打分（`score`）与画面异常定位（`box`）交给 Jev 并行求值（`POST https://api.typesafe.ai/v1/systemone`）。
- **零作弊真实游玩**：所有移动均通过 `HD2DPlaytestAgent` 驱动 `HD2DPlayerController.ExternalMoveInput` 走真实碰撞层，真实触发门洞、触发区与暗雷遇敌。
- **严禁桌面截屏**：视觉质检图片严格经 `unity command capture game_view --output-path <abs-path>` 采集并缩放到 `280~1568px`（符合 `AGENTS.md` 与 TypeSafe 图像规范）。

## 阶段 0：强制前置密钥检查与未配置引导（必做！）

在运行任何真机 Jev 玩法测试前，**必须**先执行前置检查，确认本机是否已配置 TypeSafe AI API Key（程序会自动按顺序探测 `process.env.TYPESAFE_API_KEY` → 仓库根目录已 gitignore 的 `.env.local` / `.env` → Windows 用户/系统环境变量注册表）：

```bash
node tools/playtest/run_jev_playtest.mjs --check-api
```

### 分支处理规则（严禁静默降级！）
- **情况 A：返回 `ok: true`**（密钥就绪且 `/v1/models` 连通正常）→ 进入阶段 1 执行真实 Jev 实机测试。
- **情况 B：返回 `ok: false` / `reason: "missing_api_key"`（退出码 2）**：
  1. **立即停下，绝不能偷偷改用 `--provider mock` 冒充真机 Jev 测试！**
  2. 向用户清晰提示当前环境未配置 `TYPESAFE_API_KEY`，并给出 3 种开箱配置方式：
     - 申请密钥：`https://console.typesafe.ai/keys`
     - **Windows**：`setx TYPESAFE_API_KEY "<你的密钥>"`（或在系统环境变量里添加用户变量 `TYPESAFE_API_KEY`，无需重启当前终端即可被脚本自动读取）
     - **macOS / Linux**：`export TYPESAFE_API_KEY="<你的密钥>"`
     - **本机配置文件**：在仓库根目录创建 `.env.local`（已在 `.gitignore` 中排除），写入 `TYPESAFE_API_KEY=<你的密钥>`
  3. 明确询问用户：**「配好 `TYPESAFE_API_KEY` 后告诉我继续跑真实 Jev 实机测试，或者回复『先用 mock 跑离线流程冒烟』」**。
  4. **安全红线**：绝不打印、记录或提交密钥原文到任何日志、战报或 Git 文件中。
- **情况 C：返回 401/403 鉴权失败或网络超时**：提示用户核查 Key 是否过期或网络能否访问 `https://api.typesafe.ai`，不要盲目重试。

### 底层单测预检（推荐同步跑）
```bash
UNITY_PROJECT_PATH=./unity unity command test run --mode EditMode
node --test tools/playtest/playtest.test.mjs
```

## 阶段 1：按测试意图选择模式并执行

| 用户需求 | 推荐模式与命令 | 测试目标 |
| :--- | :--- | :--- |
| **盲测引导 / 新手体验**（「盲测第一章」「看看玩家会不会迷路」） | `node tools/playtest/run_jev_playtest.mjs --mode blind --chapter 1 --start castle --max-steps 120 --visual` | 不给攻略，仅看游戏内对话与指引；用 `confidence < 0.45` 与 `player_confused` 抓引导盲区 |
| **整章主线通关回归**（「用 Jev 打通第一章」「完整回归验收」） | `node tools/playtest/run_jev_playtest.mjs --mode regression --chapter 1 --start title --max-steps 260 --visual --stop-playmode` | 带章节里程碑跑通全链路、商店、装备、Boss 与存读档，验证 0 软锁 / 0 Console Error |
| **快速冒烟验证**（「快速测一下」「离线跑个冒烟」） | `node tools/playtest/run_jev_playtest.mjs --provider auto --scope smoke --start title --max-steps 20 --visual --stop-playmode` | 1~2 分钟验证标题页 → 城内 A* 寻路 → NPC 对话 → 跨图传送 → 截图质检全链路 |
| **专项定向点测**（「只测一下商店 / 战斗 / 某张图」） | 见下方阶段 2 交互式 CLI 点测命令 | 精准验证单个功能点与 UI 画面 |

### 常用参数
- `--mode blind|regression|smoke`
- `--chapter 1`（后续第 2~4 章在 `tools/playtest/jev_questions.mjs` 的 `CHAPTER_MILESTONES` 扩展）
- `--start title|prologue|castle`
- `--provider auto|jev|mock`（`auto` 在有 `TYPESAFE_API_KEY` 时自动走实时 Jev）
- `--model jev-latest`（默认 `jev-1.14.0`，支持 `choice/noul/score/box`）
- `--visual` / `--no-visual`（默认开启；每次界面/场景切换自动抓 `GameView` 截图跑并行视觉质检）
- `--stop-playmode`（跑完自动退出 PlayMode）

## 阶段 2：专项交互式点测（Unity Pipeline CLI）

当需要精准复现某个场景/商店/战斗/存档 Bug 时，可直接组合调用三条 `rc` 实机命令：

```bash
# 1. 启动 PlayMode 并重置起点
UNITY_PROJECT_PATH=./unity unity command editor.playmode start
UNITY_PROJECT_PATH=./unity unity command rc playtest_reset --start-mode castle --json

# 2. 观测当前实时状态（含 A* 可达 NPC / 传送门 / 商店货架 / 战况 / Console 报错数）
UNITY_PROJECT_PATH=./unity unity command rc playtest_observe --json

# 3. 执行真实玩家动作
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action walk_to_npc --id 11 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action walk_to_portal --index 0 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action advance --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action choose --index 0 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action shop_buy --id 76 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action equip_item --index 0 --id 76 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action save_slot --slot 1 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action load_slot --slot 1 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action battle_attack --target 0 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action battle_skill --id 201 --target 0 --json
UNITY_PROJECT_PATH=./unity unity command rc playtest_act --action battle_dismiss --json
```

## 阶段 3：视频回放、工坊自动同步与问题闭环

每次运行都会自动完成两件事：
1. 在 `project-hub/playtest-reports/` 输出 `<runId>.mp4`（基于 `unity command capture game_view` 逐帧合成的 H.264 实机录像，绝不录桌面）、`<runId>.md`、`<runId>.json` 与带红框标注的截图；
2. 自动调用 `tools/playtest/publish_to_studio.mjs` 将**录像、按场景折叠的游玩故事线、去重归类的问题卡**热同步到「彩虹城堡重制工坊」（`artifacts/rainbow-castle-studio/` → `🎮 实机测试` 标签页）。也可对历史运行手动补推：`node tools/playtest/publish_to_studio.mjs project-hub/playtest-reports/<runId>.json`。

汇报给用户前必须完成：
1. **亲眼核对截图**：若产出截图或视觉告警框选图，先用读图工具打开核实画面内容，不凭日志猜测。
2. **按严重级分类汇报**：
   - **P0 阻断**：软锁 / 碰撞卡死（`stuck_timeout`）、Unity Console Error、主线断链；
   - **P1 体验/视觉**：Jev 视觉质检告警（`visual_glitch` / `ui_defect` + 标框截图）、Boss 数值失衡（团灭率高或最低血量异常）；
   - **P2 引导优化**：盲测模式下的玩家困惑度热点（`confidence < 0.45` 或 `player_confused >= 0.60`）。
3. **缺陷转 Issue**：确认属实的 P0/P1 缺陷按 `AGENTS.md` 规范提 GitHub Issue（带复现步数、场景 ID、坐标与截图证据），切分支修复后再用本 Skill 回归验证。

## 阶段 4：Jev 实战策略与战斗智能铁律（硬性规范）

所有 Jev 自动游玩与回归通关配置（`tools/playtest/jev_questions.mjs`、`playtest_engine.mjs`）必须内置以下 JRPG 实战策略，严禁「只会平 A」或「硬撞 Boss 送头」：

1. **该魔法魔法（职业分工与高威输出）**：
   - 代码层按真实威力 `|power|` 降序排列可用技能并明示威力/范围/耗蓝；
   - 法师角色（如丽莎）有 MP 时优先施放高威力单体/全体魔法（多敌用 AOE 清场，高防 Boss 用无视物防的高威力魔法），严禁满蓝平 A；
   - 物理主力（如雷曼、阿凯）结合战况衔接爆发技能与物理普攻。
2. **该加血加血（保命优先级与道具纪律）**：
   - 有队友倒地时**第一优先级**施放复活技能或使用复活道具（`isRevive`）；
   - 有队友低血线（普通战 ≤52%、Boss 战 ≤62%）时立即施放治疗魔法或回血药（严格按 `hpRestore > 0` 判定，绝不误喝回蓝药救命）；
   - 全队健康/满血时屏蔽治疗技能，防止空放耗蓝；
   - Boss 战前 3 回合优先施放攻/防增益（如愤怒一击、一级防御/守护）；Boss 战法师/治疗蓝量 ≤25% 时允许喝回蓝药（`mpRestore > 0`）续火力。
3. **先攻击谁（集火优先级）**：
   - 多目标或 Boss+小怪战斗中，单体攻击与单体魔法必须**优先集火剩余 HP 最低的非 Boss 小怪/残血目标**，最快削减敌方每回合出手次数，禁止把伤害平均分散到多只满血怪上。
4. **战前整备与目标驱动通关**：
   - 战败后禁止原地反复送头：检测到空装备槽、回血药不足或等级偏低时，按场景连通图 BFS 自动撤回最近城镇买装备/补满生命药草/住旅店，并在安全遇敌区巡逻练级达标后再挑战 Boss；
   - 章节回归验收默认**不设人为步数上限**（`--mode regression` 默认 `--max-steps 0`，配合 `--stagnation-limit` 停滞看门狗），以真正打通本章主线里程碑（如第一章 `chapter_1_completed` 黄+绿双宝石归位）为唯一验收终点。
