---
name: pixel-hd
description: 按像素高清化流水线处理一个角色或怪物：建任务、AI 出定稿帧、看板确认画风、生成其余帧、自动验收、看板验收、接入游戏。用法：/pixel-hd <角色名或编号>
---

# 像素高清化流水线

目标：把原版像素角色高清化（缺省 2 倍），**长相、轮廓、配色必须和原作一致**。细节来自 AI 或画师，颜色和轮廓由流水线锁回原作。所有步骤都通过本插件（ghost_id `pixel-hd`）的工具完成，用 `ghost_call` 调用。

## 前提

- 工程根目录要有 `pixel-hd.config.json`（原图位置、切帧方式、接入规则、出图模型）。没有就告诉用户，并参照已有工程的配置帮他写一份。
- 工具不可用时如实报告缺失，不要自己用脚本绕过。

## 每个角色的流程

0. **先判断「这是个啥」（语义与结构预检）**：
   - `start {target}` 会自动调用预检分类器 (`classify.js`)，根据原图像素特征、尺寸、帧间运动（静态区/头部起伏/左右镜像）和角色表判断原型（Q 版圆脸行走、主角战斗、人形/软体/飞兽怪物、多帧事件、地图瓦片、木石植光道具），生成专属 `profile`。
   - **如果原图名字模糊（如未命名 NPC / 特殊精灵）**：先看一眼原图，明确它是「什么角色/生物/物件」，必要时把补充描述传给 `prepare_ai` 的 `note` / `subject`。
   - 后续的 **Prompt 约束（护圆脸、护眼、材质纹理、防双层描边）**、**像素锁格参数（`optimalAlign + sameFamilyLock` vs 大画幅 `regionLock`）** 与 **多帧防抖后处理** 都会自动读取该 `profile` 执行。
1. **建任务**：`start {target}`。返回任务编号（如 `walk_1`、`battle_13`）及自动识别出的 `profile`（原型、材质、锁格与防抖策略）。同一张原图被多个角色共用时只建一个任务，接入时一起更新。
2. **定稿帧**（只做一帧，用来定画风）：
   1. `prepare_ai {job, scope:"key"}` → 拿到 `references`（相对工程根目录）、`prompt`、`model`、`inbox`。
   2. 用媒体工具 `import_image` 逐张导入参考图，按 `references` 的顺序传给改图模型。模型用配置里的 `model.model` / `model.provider`（用户已选定），配置没写时用出图插件设置的模型，都没有就问用户。提示词原样使用，用户在看板上的意见通过 `prepare_ai` 的 `note` 传入，不要自己改写提示词。
   3. 生成成功后用 `resolve_local_path` 取得文件，**复制到 `inbox` 目录**，再 `ingest {job, scope:"key", file:"<inbox 下的相对路径>"}`。
   4. 看 `ingest` 结果：自动验收不通过时，先试 `reprocess`（不花额度）；仍不行就带上具体问题作为 `note` 重新生成，最多 3 次。每次结果都要自己打开 `art-hd/<任务>/review/` 下的 hd 和 diff 图看一眼。
3. **更新看板**（见下文），请用户确认定稿帧的画风。**用户没有明确说通过之前，不要生成其余帧。**
4. 用户在看板上说通过 → `decide {job, verdict:"approve", frames:[定稿帧]}`；说退回 → `decide {verdict:"reject", note:"原话"}`，然后回到第 2 步，并把原话作为 `note`。
5. **其余帧**：`prepare_ai {job, scope:"sheet"}`（参考图 1 是全部帧的底稿排版，参考图 2 是已通过的定稿帧），生成、复制进 inbox、`ingest {scope:"sheet"}`。只重做个别帧时传 `frames`。
6. 更新看板，请用户逐帧验收；按评论调用 `decide`，退回的帧带 `note` 重做。
7. **接入游戏**：全部通过后 `publish {job}`。然后按工程自己的说明（例如工程 AGENTS.md）刷新引擎、进 Play 模式截战斗和探索画面，确认高清图显示正确、大小正常，再把截图给用户。不要截桌面。

## 验收看板（Open Artifact 设计画布）

- 画布目录约定为 `art-hd/board`。先 `Artifact {action:"list", query:"像素高清化"}` 找已有看板；没有再用 design 类型新建（`folder:"art-hd/board"`），不要重复建。
- `board_assets {jobs}` → 得到每个任务的 `board.png`；用 `Artifact {action:"call", url, name:"upload", args:{file}}` 逐个上传，拿到 `/_blob/<id>`。
- `board_write {artifactRoot:"art-hd/board", blobs:{任务编号: "/_blob/<id>"}}` → `Artifact {action:"call", url, name:"check"}` → 打开看板，并在回复里给出 `view_url`。
- 用户的评论会以 `[Artifact comment sent to agent]` 发来：读评论，调用 `decide`（或重做），更新看板，再在评论里回复处理结果。

## 规则

- 不改原图，不跳过自动验收，不替用户点通过。
- 验收指标：轮廓重合、颜色吻合、色系占比、色板合规必须达标；「新增细节」只用来参考 AI 加了多少细节。
- 生成前告诉用户大概要出几次图（定稿帧 1 次，整张 1 次，加上重做）。
