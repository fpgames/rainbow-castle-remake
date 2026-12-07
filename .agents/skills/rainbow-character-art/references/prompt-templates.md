# 《彩虹城堡》角色 / Boss / 怪物 Prompt 模板库

所有模板统一调用 `openai/gpt-image-2.6-sunburst`（`provider_id: "xd"`），固定参数：
`background: "transparent"`、`output_format: "png"`、`quality: "high"`、`size: "1024x1024"`。

---

## 模板 1：主角 / 城镇 NPC 赛璐璐半身立绘（对标《铃兰之剑》）

```text
Redraw this 2006 retro RPG character sprite as a crisp hand-drawn Japanese tactical RPG upper-body cel-shaded character portrait on a completely transparent background (waist-up / thigh-up framing, head and hair cleanly inside top margin, lower torso cleanly anchored near bottom edge, no background, no text, no frame).
Subject: <角色中文名与英文身份>, facing slight 3/4 view with a vivid concrete expression and natural posture, faithfully preserving the exact retro hairstyle, hair color, outfit colors, accessories, and age/build proportions: <具体发型、眼睛、服饰材质、配饰与动作>.
Style: classic Japanese tactical RPG hand-drawn cel-shading (Sword of Convallaria / Fire Emblem character portrait aesthetic), variable-weight dark ink lineart with subtle pencil-sketch graphite texture, only 1-2 clean hard-edged cel shadow layers, slight cinematic angle with upper-left warm backlighting and crisp rim highlights, expressive hand-drawn anime eyes, zero muddy airbrush gradients, zero 3D render look.
```

---

## 模板 7：HD-2D 战斗舞台天空远景 / 地面石板 / 透明舞台道具（场景与角色同源画风）

> 同样使用 `openai/gpt-image-2.6-sunburst`（`provider_id: "xd"`），远景天空 `1536x1024`（`background: "opaque"`），无缝地砖/墙体 `1024x1024`（`background: "opaque"`），舞台道具 `1024x1024`（`background: "transparent"`）。

```text
# 远景天空（严格纯远景无近景柱/地板）
Wide slight low-angle panoramic JRPG battle sky backdrop of <远景地貌与地标>. Strictly open sky and distant vista edge-to-edge with ZERO foreground pillars, ZERO railings, and ZERO floor platform. Japanese hand-painted anime cel-shading with only 1-2 crisp hard-edged shadow layers, variable-weight dark ink lineart carrying subtle pencil-sketch graphite texture, upper-left backlighting with luminous rim light on cloud/ridge edges, gentle soft-focus atmospheric depth-of-field blur on the farthest peaks so foreground 3D pillars, pixel heroes, and skill VFX pop cleanly. Zero characters, zero text.

# 无缝地砖 / 墙柱（正交平铺 + VFX 可读性明度纪律）
Top-down/flat orthographic seamless tileable JRPG surface texture of <材质与纹理>. Strictly continuous uniform surface edge-to-edge with ZERO central medallion or borders. Japanese hand-painted cel-shading with only 1-2 crisp hard-edged shadow layers, variable-weight hand-drawn dark ink lineart carrying subtle pencil-sketch tooth, subtle directional rim highlights on stone bevels, disciplined mid-dark value (25-52% luminance depending on biome) so pixel combatants and bright skill VFX read with high contrast. Flat orthographic seamless tile, zero perspective, zero text.
```

---

## 模板 2：常规 Boss 赛璐璐全身立绘（高张力简洁武器原则）

```text
Redraw this 2006 retro RPG boss sprite as a crisp hand-drawn Japanese fantasy anime cel-shaded full-body character illustration on a completely transparent background (full character head to boots centered with clean margin, zero clipped limbs or weapons, no background, no text, no frame).
Subject: <Boss 名称与身份> in a commanding battle-ready stance facing 3/4 right, faithfully preserving the exact 2006 retro silhouette, armor/robe colors, hair/helmet details, and iconic weapon: <具体铠甲/法袍配色、头盔/五官与动作>.
Weapon constraint: keep the weapon silhouette bold, large, and clean with strong visual tension (plain steel bevels, simple crossguard / smooth bow / clean orb staff), strictly avoiding meaningless baroque filigree, jagged notches, thorny guards, neon runes, or tangled vines; ensure weapon shafts never clip into boots or body.
Style: classic Japanese tactical RPG hand-drawn cel-shading (Sword of Convallaria / Fire Emblem feel), variable-weight crisp dark ink lineart, 1-2 clean hard cel shadow layers with directional upper-left light and sharp rim highlights, zero painterly blur, zero 3D look.
```

---

## 模板 3：野外怪物 / 魔兽 赛璐璐全身立绘

```text
Redraw this 2006 retro RPG monster sprite as a crisp hand-drawn Japanese fantasy anime cel-shaded game illustration on a completely transparent background (full creature centered with clean margin, no background, no text, no frame).
Subject: <怪物名称与物种原型> in a dynamic battle-ready pose facing 3/4 right, faithfully preserving the exact retro colors, species anatomy, and readable silhouette: <具体体型、翼/足/鳞甲/毛发/眼瞳/口器与特征配色>.
Style: classic Japanese tactical RPG hand-drawn cel-shading, variable-weight crisp dark ink lineart, 1-2 clean hard cel shadow layers with directional upper-left light and crisp material rim highlights (chitin / scales / fur / cel-shaded flames), zero photorealistic gore, zero blurry airbrush fog, zero 3D render look.
```

---

## 模板 4：暗夜 / 金属 精英变体双参考立绘（`image: [变体原版参考图, 基础物种新版HD立绘]`）

```text
Create the elite <变体名称，如 Dark-Iron / Night King> variant based on image 1 (its 2006 dark-realm retro sprite) and matching the exact art style, proportions, and species design of image 2 (its base HD cel illustration), on a completely transparent background (full creature centered with clean margin, no background, no text, no frame).
Transform the creature into an upgraded elite tier with <金属铆钉装甲 / 炭黑残破法袍 / 幽蓝冷焰冠冕 / 暗钢弯角与发光毒绿或冰蓝双眸>, faithfully matching image 1's dark color palette while elevating material polish, sharp armor/horn silhouettes, and boss presence.
Classic Japanese tactical RPG hand-drawn cel-shading, variable-weight crisp dark ink lineart, 1-2 hard cel shadow layers with cold metallic rim highlights, zero 3D look.
```

---

## 模板 5：HD-2D 战斗像素原稿（基于定稿立绘转换，`image: [定稿HD立绘]`）

```text
Convert this cel-shaded <角色/怪物名> illustration into a crisp, authentic 32-bit HD-2D RPG battle pixel-art sprite (Octopath Traveler / Sword of Convallaria battle sprite style) on a completely transparent background, full creature centered with clean margin, no background, no ground shadow, no text, no frame.
Faithfully preserve the exact pose, silhouette, proportions, and vibrant color palette of the reference artwork: <列出 3~5 个最关键不可丢失的视觉特征>.
Use bold readable hand-placed pixel clusters tailored to a ~<目标2x宽>x<目标2x高> pixel sprite grid, crisp 1-pixel dark tinted outline, 2-3 clean solid pixel shading bands per surface with crisp specular pixel dots, zero blurry anti-aliasing, zero smooth gradients, zero glow fog.
```

---

## 模板 6：局部手绘精修（例如暗影魔王自然红眼与流动细丝）

```text
Keep the entire image outside the target detail 100% identical pixel-for-pixel.
ONLY refine <目标局部，如 his two glowing crimson eyes inside the shadowed face>: paint natural, sharp, narrow, wickedly slanted Japanese cel-anime crimson eyes with a very subtle, restrained, delicate hand-drawn flowing wispy crimson flame-ribbon trail drifting gently upward-left with a soft organic S-curve (only 2 to 3 eye-widths long, fading softly into shadow).
Pure blood-crimson and scarlet red only: zero yellow, zero orange, zero straight laser beams, zero stiff neon spikes, authentic restrained Japanese cel-animation brushwork.
```
