---
name: rainbow-character-art
description: 《彩虹城堡1·七彩宝石篇》HD-2D 全角色美术标准流水线（主角团 / NPC / Boss 与最终魔王 / 野外怪物与暗夜精英 / 宣传海报）。固化统一模型（openai/gpt-image-2.6-sunburst）、日系手绘赛璐璐 4 条反 AI 规范、武器张力与剪影原则、2× 锁格战斗像素与 512×512 透明头像导出、NeoPixel 法线烘焙、工坊热刷新与强制目检门禁。当用户说「新增角色/NPC/Boss/怪物」「按统一画风重画 XX」「做新怪物立绘和像素」「出全家福海报」「新建角色美术资产」时使用。
---

# 《彩虹城堡》HD-2D 角色 / NPC / Boss / 怪物 统一风格制作规范

本 Skill 沉淀自《彩虹城堡1·七彩宝石篇》全部 **56 位角色与魔物**（5 主角 + 12 NPC + 14 Boss/魔王 + 25 野外怪物）及两张定稿全家福海报的实机制作与打磨标准，确保未来新增任何角色、怪物、精英变体或宣传海报时，画风、线条、光影、像素密度、朝向与入库流程 **100% 保持一致**。

> 所有可直接复用的提示词模板集中存放在 [references/prompt-templates.md](references/prompt-templates.md)。

---

## 一、硬性风格铁律（绝对不可偏离）

### 1. 锁定生图模型与参数
- **唯一主模型**：`openai/gpt-image-2.6-sunburst`（`provider_id: "xd"`）。
  - 透明资产标准参数：`background: "transparent"`、`output_format: "png"`、`quality: "high"`、`size: "1024x1024"`。
  - **禁止**用 Gemini 替代生成主角立绘、Boss/怪物赛璐璐原画或核心浮空城堡主视觉（风格会漂移成光滑水彩/泛 AI 3D 质感）。
- **并发与过期注意**：调用 `media` `prepare` 后须在约 60 秒内发起 `request`；批量制作建议每波 **6 路并行**（`prepare` 仅提前准备下一波，避免 `INVOCATION_NOT_FOUND` 过期）。

### 2. 日系手绘赛璐璐 4 条反 AI 准则（角色 & 战斗舞台/场景全适用）
对标《铃兰之剑》《火焰纹章》《歧路旅人》高端战术 JRPG 手绘质感，**角色与战斗舞台/场景素材必须统一遵守**：
1. **画法**：赛璐璐上色，硬边阴影只留 **1–2 层**；手绘深色线稿要有**粗细变化，并带点铅笔草稿感**（subtle hand-drawn pencil-sketch graphite texture/tooth），严禁泥泞喷枪渐变、油腻 3D 光泽或光滑塑料矢量味。
2. **表情动作 / 空间叙事**：角色/魔物必须写**具体可表演的动作细节**（如咬嘴唇、眼神躲开、缩着肩膀、单手持剑蓄势）并写清**当下情绪**，拒绝僵硬立正证件照；战斗舞台/远景则写具体空间叙事元素与空气感细节。
3. **镜头和光**：明确写清**俯拍或仰拍机位、逆光、边缘光（rim light）与背景虚化（soft-focus atmospheric depth-of-field blur）**层次（主光统一左上方向光 + 利落边缘高光）。
4. **词禁**：彻底删掉 `8k`、`超精细`、`完美`、`masterpiece`、`ultra detailed`、`perfect`、`photorealistic` 等 AI 废词，AI 味会显著降低。

### 3. 武器张力、五官与特效红线（来自多轮实机评审）
- **常规角色与普通 Boss 武器**：追求**干脆、厚重、高张力的简洁大剪影**（宽刃直剑/重剑、简洁护手、修长流畅反曲弓、简练金环宝石法杖）；**严禁**堆砌无意义的巴洛克镂空花纹、锯齿缺口、发光符文、荆棘缠绕或杂乱藤蔓。
- **最终魔王 / 顶级神话级 Boss**：保留有叙事焦点的克制精工（如黑金镶嵌紫晶刃托、阶梯金脊），可配**干脆的日系赛璐璐动漫能量特效**，并**强制检查武器长柄/刃部绝对不能穿插进脚踝、靴子或身体**。
- **有机眼神光与暗影气丝**：**严禁**用程序代码（如 `PIL.ImageDraw.line`）硬拉直刺激光眼或糊暖黄眼圈；需要阴森眼神光或流动气丝时，截取头部暗影局部用 `openai/gpt-image-2.6-sunburst` 局部 `image.edit` 手绘克制的纯红双眸 + 短 S 型自然流动细丝，再以柔和椭圆羽化无缝融回。

---

## 二、5 阶段标准制作流水线

### 阶段 0：参考底稿准备与档案判型
1. 核对 `unity/Assets/StreamingAssets/ContentPacks/rc1/actors.json` 中的 `id`、`name`、`fighterImgId` / `spriteId`、属性与所属章节。
2. 若基于 2006 原版像素重制（`unity/Assets/Resources/Retro/fighter/{id}.png` 或 `Retro/sprite/{id}.png`）：
   - 用 `Image.NEAREST` 整数倍放大居中铺在 **`512×512` 深岩蓝底 `(24, 28, 42)`** 参考卡上，保证模型看清每一颗像素与配色关系。
3. 明确**朝向与物种类型**：
   - **敌方（Boss / 野外怪物）**：战斗中站左侧，入库像素与 512×512 回合头像必须**统一面朝右（对阵主角团）**。
   - **主角 / NPC 行走表**：Unity `HD/sprite/{id}.png` 为 **`128×192`（4 列 × 4 行，单帧 `32×48`）**；
     - **行序固定为**：`Row 0 = ↑背面`、`Row 1 = →朝右`、`Row 2 = ↓正面`、`Row 3 = ←朝左`（切勿误按 RPG Maker 行序！）。
     - **列序固定为**：`[0=待机A, 1=呼吸B, 2=左步C, 3=右步D]`（行走循环 `[2, 0, 3, 0]`，待机呼吸 `[0, 1]`）。
   - **同种暗夜/金属精英变体**（如 `#48–#53` 对应 `#33/#36/#40/#41/#42/#47`）：**先做基础物种 HD 立绘**，再将 **`[变体原版参考图, 基础物种新版 HD 立绘]` 双图**同时传入 `image.edit`，确保物种家族造型 100% 承袭且装甲/材质/压迫感全面进阶。

### 阶段 1：生成 1024×1024 透明底赛璐璐原画（Cel Art）
1. 选用 [references/prompt-templates.md](references/prompt-templates.md) 中对应原型模板（主角/NPC、Boss、野外怪物、精英变体）。
2. 落盘目录规范：
   - 主角与 NPC：`art-hd/full/portraits/portrait_{spriteId}.png`
   - Boss（`#11–#24`）：`art-hd/full/boss_portraits/boss_{fighterId}.png`
   - 野外怪物（`#31–#55` 及新增编号）：`art-hd/full/wild_portraits/monster_{fighterId}.png`
3. **强制门禁 A（立绘目检）**：将本批立绘合成总览表并亲自打开肉眼核验：
   - 四角透明值 `corner_alpha <= 1`（纯透明无残留底板）；
   - 头部、武器、羽翼、尾部完整留白无切边、无穿模（特别检查长柄武器与脚部）；
   - 原作核心配色与特征一眼可辨；不合格立即返工，**绝不把有缺陷的立绘送入像素阶段**。

### 阶段 2：基于定稿立绘生成 1024×1024 HD-2D 战斗像素原稿
1. **以阶段 1 定稿的赛璐璐立绘作为唯一参考图**调用 `openai/gpt-image-2.6-sunburst`（`image.edit`），采用模板 5（HD-2D 像素转换 Prompt），**务必在 Prompt 中写明该角色的目标 2× 像素网格尺寸**（例如 `~48x58`、`~80x66`、`~100x78`），避免小体格怪物画出过碎噪点。
2. 落盘目录规范：
   - Boss：`art-hd/full/boss_pixels_raw/pixraw_{fighterId}.png`
   - 野外怪物：`art-hd/full/wild_pixels_raw/pixraw_{fighterId}.png`
3. **强制门禁 B（像素原稿目检）**：合成总览表检查：
   - 1px 深色着色描边干脆利落，2–3 层纯色像素明暗分明，无平滑羽化/柔焦光雾；
   - 逐一登记实际朝向，凡原稿朝左的敌方编号加入对应发布脚本的 `FLIP_PIXEL_RIGHT` 集合。

### 阶段 3：2× 精准锁格、512×512 透明头像发布与 NeoPixel 法线烘焙
1. **像素锁格算法标准**（见 `tools/publish_hd_bosses.py` 与 `tools/publish_hd_wild_monsters.py`）：
   - 目标高度严格锁定为 `retro_im.height * 2`（保持真实宽高比）；
   - 格心 `3/5` 中位数采样 + `alpha >= 128` 占比阈值 `0.45` 保留锐利实色边缘；
   - 清理 4 邻域孤立 1px 杂点；
   - `36 色 MEDIANCUT` 量化且 `dither=NONE`（零抖动噪点）。
2. **512×512 透明头像规范**（`premul_resize_rgba` 预乘 Alpha 缩放杜绝暗边，仅贴边时左右 8px 柔化）：
   - **主角 / NPC**：脚底/胸下边缘紧贴 `y=512`（零底部浮空缝隙），执行 `python tools/publish_hd_portraits.py` → `unity/Assets/Resources/HD/portrait/{spriteId}.png`。
   - **Boss（`#11–#24`）**：按 `BUST_CROP_FRAC`（`0.56–0.88`）裁取上半身特写，方框边长上限 `min(max(bust_h, bw*0.88), bust_h*1.15)` 避免宽武器/大披风把人物缩太小，执行 `python tools/publish_hd_bosses.py` → `HD/fighter/{id}.png` + `HD/portrait/boss_{id}.png`。
   - **野外怪物（`#31–#55`）**：紧凑魔兽（`crop_frac >= 0.90`）采用居中留白 4% 全身框，直立人形怪（`0.62–0.78`）采用贴底半身框，执行 `python tools/publish_hd_wild_monsters.py` → `HD/fighter/{id}.png` + `HD/portrait/boss_{id}.png`（`HD2DBattleHud.cs` 回合菱形格会自动加载 `boss_{FighterImgId}`）。
   - 若为**行走图多帧资产（主角 / NPC）**：锁格后必须接续防抖（`tools/lock_hd_walks.py` / `tools/stabilize_walks.mjs`），锁静态像素、头部刚体起伏与左右镜像。
3. **工坊资产同步与 NeoPixel 法线烘焙**：
   - 同步写入 `art-hd/full/monsters/fighter_{id}/{hd.png, ai_full.png}`；
   - 运行 `node tools/bake_neopixel_maps.mjs` 重新烘焙全工程体积法线与微高光贴图（`unity/Assets/Resources/NeoPixelNormals/`）。

### 阶段 4：L0 校验、工坊热刷新与终检展示
1. 执行全套 L0 自动化验证与工坊构建（零 PlayMode 占用）：
   ```bash
   python tools/validate_content_pack.py
   node --test tools/playtest/playtest.test.mjs
   node tools/build_review_web.mjs
   ```
   `build_review_web.mjs` 会自动联动刷新：
   - `hd2d_review.json`（HD-2D 资产验收）
   - `style_compare.json`（NeoPixel 美术升级对比）
   - `roster_gallery.json`（**新版「🎭 全角色与魔物预览」分 Tab 序列帧演播台**）
2. 合成「2006 原版 → 新版赛璐璐立绘 → 2× 锁格像素」对照总览图及 512×512 头像总览表，**亲自打开核验无误后**再交付用户验收。

---

## 三、群像全家福与宣传海报构图守则

制作角色/魔军全家福海报（如 `2400×1500`）时严格遵循以下定案规则：
1. **纯净无框无字**：不要加外圈金色线框、四角菱形装饰或大号标题文字；也不要在人物与背景之间叠加生硬的高斯虚化或液态玻璃层。
2. **远景浮空城堡与前景零撞线**：
   - 保持经典童话多尖塔修长剪影（拒绝臃肿扁平堡墙），采用微仰视巨型尺度；
   - 城堡主尖塔顶部留出 ~10px 呼吸空间不切旗尖，同时将**城堡横向城墙与绿植悬崖台面完全抬至前景角色头顶与武器之上**，下方留出暗色岩壁/瀑布作视觉缓冲带。
3. **幕后巨型黑影魔神（双层压迫构图）**：
   - 黑影轮廓逆光只打在朝向光源（如右上日蚀）的上半边缘，下半身自然隐入雷云（禁止在腰胯和下缘拉均匀亮边）；
   - 双眸用局部手绘自然红眼与克制流动细丝，禁止程序直线激光眼。
4. **强制 1:1 局部放大人脸与层级复检**：交付海报前，必须把左右两半角色群裁成 1:1 局部放大图逐人核对——确保**没有任何一只爪子、斧刃、剑身或法杖挡住任何角色的脸**，并按从后到前的正确遮挡层级排列（例如树妖画在重斧骑士之后、精灵弓手之前；亚辛守护者画在巴拉姆之前）。
