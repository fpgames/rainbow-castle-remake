---
name: mivo-pixel-hd
description: 使用 Mivo Canvas 可视化画布 + pixel-hd 像素锁格引擎完成《彩虹城堡1》角色行走图与怪物战斗图的 HD-2D 高清化流水线。当用户说「用画布跑一下 XXX」「用 Mivo Canvas 生成高清角色像素」「用选中的定稿图生成12帧」「把选中的高清图锁格入库 Unity」时使用。
---

# Mivo Canvas 角色像素高清化流水线

把原版像素精灵高清化为 2 倍 HD-2D 像素资产，兼顾 **Mivo Canvas 可视化交互调画风** 与 **`pixel-hd` 精准锁格 / 锁色板 / 锁轮廓 / 写入 Unity**。

## 前提

- Mivo Canvas 面板处于打开状态（先调用 `ghost_call({ ghost_id: "xd-mivo-canvas", namespace: "xd", tool: "canvas_selection" })` 确认实时 `sceneId`）。
- 工程根目录存在 `pixel-hd.config.json` 与 `tools/mivo_pixel_hd.mjs`。

## 5 阶段标准流程（先判物 → 再出图 → 按类锁格 → 自动防抖 → 入库）

### 阶段 0：先判断「这是个啥」并制定高清策略（必做！）
在调 AI / Mivo Canvas 出图之前，**严禁直接套用通用提示词盲画**，必须先识别原图的**语义类型、物体/角色特征、材质与动画结构**：
1. 先跑预检分类（不消耗出图额度）：
   ```bash
   node tools/mivo_pixel_hd.mjs classify "<角色名或编号>"
   ```
   （若为批处理清单里的资产，也可跑 `node tools/hd_remaster_batch.mjs classify <id>`）
2. 检查返回的 `profile`：
   - **原型 (`archetype`)**：`chibi_humanoid_walk`（Q版圆脸行走动画）、`hero_battle`（主角战斗立绘）、`monster_humanoid`（人形怪/骑士）、`monster_slime_elemental`（史莱姆/元素）、`monster_beast_winged`（飞兽/魔兽/植物）、`animated_special`（多帧事件条）、`large_special`（雕像/飞艇）、`tileset`（地图瓦片）、`prop_3d`（木/石/植/水晶道具）。
   - **若原图没有明确名字（例如未命名 NPC、特殊精灵或未知怪物）**：先打开原图或底稿看一眼，用 `--subject "简短准确的中文/英文描述"` 明确告诉流水线它是什么（例如 `--subject "穿蓝衣的络腮胡大叔，Q版圆脸"` 或 `--subject "金色王冠飞艇"`），避免 AI 脑补错物体或把脸画歪。
   - **确认下发到画图与锁格的关键策略**：
     - Q 版行走小人：Prompt 强制禁止削尖瓜子脸与遮眼；锁格自动开启 `optimalAlign + sameFamilyLock` 防崩脸/去双层重影；整表锁格后自动执行帧间时间一致性防抖（静态像素锁 + 头部刚体起伏锁 + 左右镜像锁）。
     - 怪物/道具/地图：Prompt 注入对应材质关键词（金属/凝胶/羽翼/木石/无缝瓦片）；锁格按尺寸自动切换防入侵半径，保留丰富光影且杜绝双层重影。

### 阶段 1：准备底稿并上画布（① 输入底稿区）
1. 执行桥接脚本准备底稿和带语义约束的提示词：
   ```bash
   node tools/mivo_pixel_hd.mjs prepare "<角色名或编号>" [--subject "<视觉确认的物体/角色描述>"] [--note "<微调意见>"]
   ```
   拿到 `job`、`profile`、`keyRef`、`keyPrompt`、`keyAspectRatio`、`model`（默认 `gemini-3-pro-image`），多帧行走图还会给出 `sheetRef`、`sheetPrompt`、`sheetAspectRatio`。
2. 用 `canvas_place_image`（把 `keyRef` 与 `sheetRef` 传进顶层 `attachments`）把底稿放到 Mivo Canvas 的「① 输入底稿」分区，并重命名为 `<角色名> · 定稿底稿` / `<角色名> · 行走底稿`。

### 阶段 2：定稿帧画风确认（② 定稿帧区）
1. 用 `canvas_edit_image` 对「定稿底稿」节点直接连线出图：
   - `model`: 配置中的 `gemini-3-pro-image`
   - `prompt`: 使用 `prepare` 返回的 `keyPrompt`
2. 把生成格摆到「② 定稿帧 AI 重绘」分区，告诉用户可以直接在画布里：
   - 点选生成格改提示词 / 换模型（如对比 `gpt-image-2.6-flare`）
   - 点「再来一张」或用局部遮罩修细节
3. **等用户确认定稿帧画风满意后，再进入阶段 3。**

### 阶段 3：整张 12 帧行走图双参考生成（③ 12帧区）
1. 用 `canvas_selection` 或 `canvas_snapshot` 获取用户选中的定稿帧 `assetUrl`（`mivo-asset:...`）与阶段 1 的 12 帧底稿 `assetUrl`。
2. 若当前画布选中了不相关的图片格，先用 `canvas_clipboard` copy 一个文字节点取消图片选中，避免混入多余参考。
3. 调用 `canvas_generate_image`：
   - `model`: `gemini-3-pro-image`
   - `aspectRatio`: `sheetAspectRatio`（3×4 行走图一般为 `9:16`）
   - `referenceImages`: `[{ assetUrl: sheetAssetUrl, title: "<角色名>12帧底稿" }, { assetUrl: keyAssetUrl, title: "<角色名>定稿帧参考" }]`
   - `prompt`: 使用 `prepare` 返回的 `sheetPrompt`
4. 把生成结果与参考缩略图整理进「③ 全方向 12 帧行走图」分区。

### 阶段 4：像素锁格验收 & 接入 Unity（④ 入库区）
1. 拿到用户确认的高清成图 PNG（用户从画布右键保存进 `art-hd/<job>/inbox/` 或聊天附件发出）后，运行：
   ```bash
   node tools/mivo_pixel_hd.mjs lock <jobId> <key|sheet> "<PNG路径>"
   ```
   自动完成降采样对齐 2x 像素网格、锁原作色板/轮廓与 QA 质检，生成对比卡 `review/board.png` 与放大预览图 `review/*_hd.png`。
2. 把 `review/board.png` 和 `*_hd.png` 用 `canvas_place_image` 回贴到画布「④ 像素锁格验收 & 接入 Unity」分区供最终确认。
3. 用户确认入库后运行：
   ```bash
   node tools/mivo_pixel_hd.mjs publish <jobId>
   ```
   自动写入 `unity/Assets/Resources/HD/` 并更新 `actors.json`。随后按 `AGENTS.md` 规范在 Unity Play 模式截图验收。
