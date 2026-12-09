# AGENTS.md

《彩虹城堡1·七彩宝石篇》HD-2D 重制项目的 Agent 工作约定。项目概况与目录结构见 `README.md`，Unity 工程在 `unity/`，截图等成果放在 `project-hub/screenshots/`。

## 截图与录屏

- 截 Unity 画面一律用 Unity 自带命令（在工程根目录执行，前缀 `UNITY_PROJECT_PATH=./unity`），不要截桌面：
  - 编辑器窗口（如「角色与技能演出工坊」）：
    `unity command capture editor_window --window "<窗口标题>" --output-path project-hub/screenshots/<名字>.png`
  - 游戏画面（Play 模式，含 HUD）：`unity command capture game_view --output-path ...`
  - 场景视图：`unity command capture scene_view --output-path ...`
- 禁止截整块屏幕再按坐标裁剪（PIL ImageGrab、CopyFromScreen、系统截图等）：Unity 被别的程序挡住时会截到其他窗口，还可能把用户的聊天等私人内容截进来。
- 录视频或动图：用上面的命令逐帧截游戏画面再合成，不录桌面。Play 模式请用 `unity command editor playmode start` 进入，它会打开“后台继续运行”，否则 Unity 不在前台时会一直截到同一帧。
- 发给用户前，必须先打开图片或抽几帧看一遍，确认画面就是要展示的内容；不对就重截，不能按预期写说明。
- **PR 必须附实机视觉证据（不靠纯文字打钩）**：凡涉及 Unity 画面、UI、Shader、战斗演出、角色/场景美术、镜头、阵型或工坊页的 PR，提 PR 前必须用 `node tools/upload_pr_evidence.mjs` 把验收截图 / Before-After 对比图 / 演示动图或 MP4 录像上传到常驻 `pr-evidence` Release 附件（零膨胀 Git 仓库体积），并将生成的 Markdown 嵌入 PR 正文「实机验收证据」一节；`.github/workflows/pr-issue-gate.yml` 会强制校验。

## 自动化测试与实机试玩隔离策略（性能与速度最优）

不同粒度的验证按**性能开销最低、执行最快、零互相干扰**原则分层执行，禁止用重型编辑器去扛长耗时试玩：

- **L0 逻辑 / 数值 / 脚本 / 数据校验（秒级，零 PlayMode 占用）**：
  - 优先用纯脚本与 EditMode 单测覆盖：`python tools/validate_content_pack.py`、`node --test tools/playtest/playtest.test.mjs`、`UNITY_PROJECT_PATH=./unity unity command test run --mode EditMode`。
- **L1 定点短平快验图（10~30 秒，仅独占空闲主 Editor）**：
  - 修完单处 UI、Shader 或镜头问题后，可短暂借用主 Editor 截 1~4 张 `game_view` / `editor_window` 核验图；**执行前必须确认无其他并行 Agent 正在使用主 Editor**，绝不与并行任务争抢同一个 Editor。
- **L2 章节级 AI 实机试玩 & 完整过场录像（最优：独立增量构建 Standalone `.exe` 测试包 + 内置轻量 HTTP 桥）**：
  - **禁止使用 MPPM（Multiplayer Play Mode）/ ParrelSync 或双开 Unity Editor 跑长流程试玩**：它们本质仍是第二个完整 Editor 进程（吃 3~6 GB 内存且极卡），且 MPPM/ParrelSync 会在本地改代码时同步触发重编译并打断 PlayMode，无法真正隔离。
  - **标准推荐方案（性能 × 速度 × 隔离三最优）**：
    1. **轻量独立进程**：增量编译一份 Windows Standalone Development/Playtest `.exe` 到 `builds/playtest/`（Mono 后端增量仅约 15~30 秒，产物目录保持在 `.gitignore` 中不入库）。运行时仅占约 200~350 MB 内存（比双开 Editor 省 90%+），支持后台运行且与主 Editor 100% 物理隔离；你本地改代码、重编译、开关 PlayMode 均零干扰，甚至可同时多开多个 `.exe` 并行跑不同章节。
    2. **毫秒级直连桥 + 离屏直出帧**：由纯 Runtime 轻量本地 HTTP 桥（`--playtest-port <port>`、`--playtest-save-dir <dir>`）直接提供 `/observe`、`/act`、`/reset` 与 1280×720 离屏渲染帧 `/capture`（2~30ms 级响应，免去每步拉起 `unity` CLI 进程与 Python 二次缩放，整章试玩可提速 3~5 倍；且不依赖窗口前台，绝不截桌面）。
    3. **兼测真实打包产物**：同步验证了 PC 实机打包后的 `StreamingAssets`、Harken 音频 Pack 与 Shader 变体完整性。
  - **过渡期兜底**：在 Standalone HTTP 桥尚未合入 `main` 前，若确需借主 Editor 跑试玩，只允许在确认无并行任务占用主 Editor 时按短章节分段运行，并开启中断自动封包保存，避免长跑被外部重载清空进度。

## HD-2D 像素高清化与工坊微调规则

- **工坊 `⚡改` 与常规资产高清化默认走全自动直连流水线**（不绕 Mivo Canvas 画布）：
  1. **先判物定策略**：调用 `plugins/pixel-hd/src/classify.js`（或 `node tools/hd_remaster_batch.mjs classify <id>`）识别原图原型、材质与动画特征；未命名/易歧义原图先确认主体再传 `--subject`。
  2. **直连出图**：直接使用配置模型（`gemini-3-pro-image`）带语义约束 Prompt 生成高清稿，不打开也不往 Mivo Canvas 摆节点。
  3. **像素锁格与防抖**：经 `plugins/pixel-hd/src/cleanup.js` 按原型参数做等比最佳对齐 + 防崩脸/去双层重影锁格（小人/小道具启用 `optimalAlign + sameFamilyLock`）；多帧行走/动画资产必须接续跑 `stabilize.js` / `tools/stabilize_walks.mjs` 锁住静态像素、头部刚体起伏与左右镜像。
  4. **热刷新验收台**：完成后运行 `node tools/build_review_web.mjs`，自动把最新成图同步进「彩虹城堡重制工坊」HD-2D 资产验收页（`artifacts/rainbow-castle-studio/`）并回复评论线程。
- **Mivo Canvas 仅作按需精修台**：只有在用户明确提出「丢进画布调」「用 Mivo Canvas 调」时，才把目标资产推到 Mivo Canvas 画布上；画布精修定稿后仍接回上述同一套锁格、防抖与工坊热刷新流程。

## Git 协作、Issue 先行与 PR 提交流程

本仓库已启用 `main` 分支保护规则（Ruleset）与 PR 门禁（`.github/workflows/pr-issue-gate.yml`），所有 Agent 与贡献者必须严格遵守以下流程（人类贡献指南同步见 `CONTRIBUTING.md`）：

### 硬性红线
- **禁止直接推送 `main`**：任何代码、资源、工具链或文档变更都必须通过独立分支提 Pull Request，经审核并合并进 `main` 后才能生效；禁止 `git push origin main` 与 force push。
- **Bug / Feature 必须 Issue 先行**：在开展实质性 Bug 修复或新功能提交前，必须先在 GitHub 创建对应的 Issue 讨论方案；只有当该 Issue 经讨论定案、并由 `.github/CODEOWNERS` 中的维护者（`@MagicLizi`）打上 `confirmed` 标签后，关联的 PR 才能通过 `issue-gate` 门禁合并。

### 标准执行步骤
1. **查重并创建 Issue**：
   - 先运行 `gh issue list --state open` 确认是否已有对应 Issue。
   - 若无对应 Issue，参照 `.github/ISSUE_TEMPLATE/bug_report.yml`（Bug）或 `.github/ISSUE_TEMPLATE/feature_request.yml`（Feature）的结构创建 Issue：
     ```bash
     # Bug 示例
     gh issue create --title "[Bug] <简明问题标题>" --label "bug,status: discussing" --body "<影响模块 / 问题现象 / 复现步骤 / 预期行为 / 建议修复方案>"

     # Feature 示例
     gh issue create --title "[Feature] <简明需求标题>" --label "enhancement,status: discussing" --body "<涉及模块 / 需求背景与目标 / 设计方案与改动范围 / 验收标准>"
     ```
   - **确认停顿点**：创建 Issue 后先向用户提供链接并确认方案；在维护者确认并给 Issue 打上 `confirmed` 标签前，不得擅自合并 PR（若当前用户即为仓库维护者并明确拍板推进，需确保对应 Issue 已加上 `confirmed` 标签）。
2. **创建特性分支与规范提交**：
   - 始终从最新的 `origin/main` 切出独立分支，分支命名格式：`<type>/<issue编号>-<简短英文slug>`（例如 `fix/12-battle-vfx-offset`、`feat/15-town-npc-dialog`、`art/19-hero-walk-hd`、`chore/21-build-script`）。
   - Commit Message 必须遵循如下提交模板（Conventional Commits）：
     ```text
     <type>(<scope>): <简明改动标题>

     - <关键变更点 1>
     - <关键变更点 2>

     Refs #<Issue编号>
     ```
     `<type>` 取值：`feat` | `fix` | `art` | `audio` | `refactor` | `chore` | `docs`。
3. **按 PR 模板提交、附实机视觉证据并核验门禁**：
   - 若本次改动涉及 Unity 画面、UI、Shader、战斗演出、美术、镜头或阵型，先运行工具上传实机对比图 / 动图 / MP4 录像（不把临时验收截图 commit 进主分支）：
     ```bash
     node tools/upload_pr_evidence.mjs --issue <Issue编号> \
       "project-hub/screenshots/<目录>/<对比图>.png=改前 vs 改后 1080p 实机对比" \
       "project-hub/screenshots/<目录>/<录像>.mp4=24fps 实机演示录像"
     ```
     把输出的图片 Markdown 与视频链接完整贴入 PR 正文「实机验收证据」一节（确属纯内部重构且零画面变化时，须显式写 `NO_VISUAL_CHANGE: <原因（至少 8 字）>`）。
   - 推送分支后，严格按照 `.github/pull_request_template.md` 填写并创建 PR（必须包含 `Closes #<Issue编号>` 或 `Fixes #<Issue编号>` / `Refs #<Issue编号>`，且如实填写「变更摘要」「实机验收证据」「验证与测试记录」「提交前自检清单」）：
     ```bash
     git push -u origin <branch-name>
     gh pr create --base main --title "<type>(<scope>): <简明标题>" --body "$(cat <<'EOF'
     ## 关联 Issue（必填）

     Closes #<Issue编号>

     ## 变更类型

     - [x] <对应类型>

     ## 变更摘要

     - <改了什么、为什么改、涉及的核心文件>

     ## 实机验收证据（图片 / 动图 / 视频）

     ![改前 vs 改后实机对比](https://github.com/fpgames/rainbow-castle-remake/releases/download/pr-evidence/<文件名>.png)
     - 🎬 **实机演示录像**：[播放 / 下载视频](https://github.com/fpgames/rainbow-castle-remake/releases/download/pr-evidence/<文件名>.mp4)

     ## 验证与测试记录

     - [x] <编译 / 脚本 / EditMode 单测核验结果>

     ## 提交前自检清单

     - [x] 已先创建对应 Issue，完成讨论并确认其带有维护者添加的 `confirmed` 标签
     - [x] 未直接修改或推送 `main`，所有改动基于独立分支提交
     - [x] 如涉及画面/UI/演出/美术改动，已在 PR 正文嵌入真实可预览的图片或视频证据
     - [x] 新增二进制/图片/音频等大资源符合 `.gitattributes` 的 Git LFS 规则，未提交 `Library/`、日志或临时验收截图文件
     - [x] 变更范围与关联 Issue 确认的方案一致
     EOF
     )"
     ```
   - 创建 PR 后检查 `gh pr checks` 确认 `issue-gate` 通过，并将 PR 链接汇报给用户等待维护者 Review 与合并。
