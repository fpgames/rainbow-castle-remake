'use strict';
/**
 * Pre-HD Asset Classifier & Profile Planner (先判断是个啥，再定高清策略)
 *
 * Inspects an original sprite's pixels, dimensions, frame structure, colors, and
 * project metadata BEFORE AI redrawing and pixel-locking, producing a structured
 * `profile` that drives:
 *   1. Archetype- & material-aware AI/Mivo Canvas prompts (protecting round chibi faces,
 *      crisp eyes, material textures, seamless tiles, etc.)
 *   2. Tailored pixel-lock parameters (`optimalAlign`, `sameFamilyLock`, `familyDist`,
 *      `shadeColors`, double-outline de-ghosting)
 *   3. Post-processing switches (`temporalStabilize`, `headBobLock`, `lrMirrorLock`)
 */

const { rgbToOklab, dist } = require('./color');

const ARCHETYPE_LABELS = {
  chibi_humanoid_walk: 'Q版人形行走动画（圆脸护眼 + 帧间防抖）',
  hero_battle: '主角战斗立绘（保持人设 + 武器甲胄）',
  monster_humanoid: '人形怪物 / 骑士 / 祭司（护脸护甲）',
  monster_slime_elemental: '软体 / 史莱姆 / 元素魔法体（通透高光）',
  monster_beast_winged: '飞兽 / 魔兽 / 植物系怪物（羽鳞植纹）',
  monster_general: '经典 JRPG 怪物战斗图（材质光影增强）',
  animated_special: '多帧特殊事件动画条（逐帧锁格 + 防抖）',
  large_special: '大型雕像 / 载具 / 巨型 Boss（大画幅精细结构）',
  tileset: '地图瓦片集（严格网格 + 无缝拼接）',
  prop_3d: '3D 场景立体道具（材质定向 + 单层净边）',
};

const PROP_MATERIALS = {
  wood: {
    keys: ['barrel', 'crate', 'fence', 'bridge', 'signpost', 'bookshelf', 'chest', '木', '箱', '桶', '栏', '牌', '书架'],
    label: '木质纹理与金属包边',
    en: 'warm wood grain planks, beveled edges, subtle iron brackets/nails',
  },
  stone: {
    keys: ['rock', 'wall', 'pillar', 'statue', 'well', 'arch', 'fountain', '石', '岩', '柱', '墙', '井', '雕', '喷泉', '拱门'],
    label: '石雕砖纹与风化质感',
    en: 'chiseled stone blocks, subtle moss/weathering cracks, crisp architectural highlights',
  },
  foliage: {
    keys: ['tree', 'bush', 'flower', '树', '松', '灌木', '花'],
    label: '植物叶片簇与自然光斑',
    en: 'layered leaf clusters, dappled sunlit highlights and deep foliage shadows',
  },
  crystal_light: {
    keys: ['crystal', 'torch', 'lamp', 'gem', '水晶', '宝石', '火把', '路灯'],
    label: '晶面折射 / 暖光光源',
    en: 'faceted crystal specular shine or crisp warm flame core with metallic bracket (no soft outer halo)',
  },
  roof: {
    keys: ['roof', 'house', '屋顶', '民居'],
    label: '瓦片排列与屋檐立体阴影',
    en: 'crisp overlapping roof shingles and clean eaves shadow',
  },
};

function pxEq(a, ax, ay, b, bx, by) {
  if (ax < 0 || ay < 0 || ax >= a.w || ay >= a.h) return false;
  if (bx < 0 || by < 0 || bx >= b.w || by >= b.h) return false;
  const ia = (ay * a.w + ax) * 4;
  const ib = (by * b.w + bx) * 4;
  const aa = a.data[ia + 3] >= 128 ? 255 : 0;
  const ab = b.data[ib + 3] >= 128 ? 255 : 0;
  if (aa !== ab) return false;
  if (aa === 0) return true;
  return a.data[ia] === b.data[ib] && a.data[ia + 1] === b.data[ib + 1] && a.data[ia + 2] === b.data[ib + 2];
}

function analyzePixelSignals(img) {
  let opaque = 0;
  let skinTop = 0;
  let eyeContrastTop = 0;
  let metallicPx = 0;
  let foliagePx = 0;
  let brightHighSat = 0;
  let darkOutlinePx = 0;
  const colors = new Set();

  const topLimit = Math.floor(img.h * 0.55);
  for (let y = 0; y < img.h; y++) {
    for (let x = 0; x < img.w; x++) {
      const i = (y * img.w + x) * 4;
      if (img.data[i + 3] < 128) continue;
      opaque++;
      const r = img.data[i], g = img.data[i + 1], b = img.data[i + 2];
      colors.add((r << 16) | (g << 8) | b);
      const [L, a, bb] = rgbToOklab(r, g, b);
      const chroma = Math.hypot(a, bb);
      if (L < 0.32) darkOutlinePx++;
      if (y < topLimit) {
        // Warm peach / cream / tan skin tones
        if (L > 0.58 && L < 0.94 && r > g && g >= b - 10 && a > 0.01 && bb > 0.02 && bb < 0.16) {
          skinTop++;
        }
        // High-contrast crisp eye white / pupil pixels inside head area
        if (L > 0.88 && chroma < 0.05) eyeContrastTop++;
      }
      if (chroma < 0.05 && L > 0.35 && L < 0.85) metallicPx++;
      if (g > r + 15 && g > b + 10) foliagePx++;
      if (chroma > 0.14 && L > 0.55) brightHighSat++;
    }
  }

  const denom = Math.max(1, opaque);
  return {
    opaque,
    uniqueColors: colors.size,
    skinTopRatio: +(skinTop / denom).toFixed(3),
    eyeWhitePx: eyeContrastTop,
    metallicRatio: +(metallicPx / denom).toFixed(3),
    foliageRatio: +(foliagePx / denom).toFixed(3),
    vibrantRatio: +(brightHighSat / denom).toFixed(3),
    darkOutlineRatio: +(darkOutlinePx / denom).toFixed(3),
    fillRatio: +(opaque / Math.max(1, img.w * img.h)).toFixed(3),
  };
}

function analyzeWalkMotion(frames, cols, rows) {
  if (!frames || frames.length <= 1 || cols <= 1) {
    return { isAnimated: false, staticRatio: 0, bobRatio: 0, hasHeadBob: false, lrMirrorRatio: 0 };
  }
  const byRC = new Map(frames.map((f) => [`${f.row}:${f.col}`, f.img]));
  let opaqueTot = 0, staticCnt = 0, bobCnt = 0;

  for (let r = 0; r < rows; r++) {
    const refCol = cols === 3 ? 1 : 0;
    const oRef = byRC.get(`${r}:${refCol}`);
    if (!oRef) continue;
    const fw = oRef.w, fh = oRef.h;
    for (let c = 0; c < cols; c++) {
      if (c === refCol) continue;
      const oCur = byRC.get(`${r}:${c}`);
      if (!oCur) continue;
      let m0 = 0, mp = 0, mm = 0;
      for (let y = 0; y < Math.floor(fh * 0.65); y++) {
        for (let x = 0; x < fw; x++) {
          if (oCur.data[(y * fw + x) * 4 + 3] < 128) continue;
          if (pxEq(oCur, x, y, oRef, x, y)) m0++;
          if (pxEq(oCur, x, y, oRef, x, y - 1)) mp++;
          if (pxEq(oCur, x, y, oRef, x, y + 1)) mm++;
        }
      }
      const bestBob = (mp > m0 && mp >= mm) ? 1 : (mm > m0 && mm > mp) ? -1 : 0;
      for (let y = 0; y < fh; y++) {
        for (let x = 0; x < fw; x++) {
          if (oCur.data[(y * fw + x) * 4 + 3] < 128) continue;
          opaqueTot++;
          if (pxEq(oCur, x, y, oRef, x, y)) staticCnt++;
          else if (bestBob !== 0 && pxEq(oCur, x, y, oRef, x, y - bestBob)) bobCnt++;
        }
      }
    }
  }

  let lrTot = 0, lrDirect = 0, lrRev = 0;
  if (rows >= 4) {
    for (let c = 0; c < cols; c++) {
      const r1 = byRC.get(`1:${c}`);
      const r3d = byRC.get(`3:${c}`);
      const r3r = byRC.get(`3:${cols - 1 - c}`);
      if (!r1) continue;
      for (let y = 0; y < r1.h; y++) {
        for (let x = 0; x < r1.w; x++) {
          lrTot++;
          if (r3d && pxEq(r1, x, y, r3d, r1.w - 1 - x, y)) lrDirect++;
          if (r3r && pxEq(r1, x, y, r3r, r1.w - 1 - x, y)) lrRev++;
        }
      }
    }
  }

  const staticRatio = +(staticCnt / Math.max(1, opaqueTot)).toFixed(3);
  const bobRatio = +(bobCnt / Math.max(1, opaqueTot)).toFixed(3);
  const lrMirrorRatio = +(Math.max(lrDirect, lrRev) / Math.max(1, lrTot)).toFixed(3);
  return {
    isAnimated: true,
    staticRatio,
    bobRatio,
    hasHeadBob: bobRatio >= 0.2,
    lrMirrorRatio,
  };
}

function detectPropMaterial(name, sourceFile, signals) {
  const hay = `${name || ''} ${sourceFile || ''}`.toLowerCase();
  for (const [k, def] of Object.entries(PROP_MATERIALS)) {
    if (def.keys.some((kw) => hay.includes(kw))) return { key: k, ...def };
  }
  if (signals.foliageRatio > 0.25) return { key: 'foliage', ...PROP_MATERIALS.foliage };
  if (signals.metallicRatio > 0.3) return { key: 'stone', ...PROP_MATERIALS.stone };
  return { key: 'wood', ...PROP_MATERIALS.wood };
}

function detectMonsterSubtype(name, signals) {
  const s = (name || '').toLowerCase();
  if (/史莱姆|粘液|水怪|幽灵|鬼|灵|元素|火球|魔球|电|云|雾|slime|ghost|wisp|elemental/.test(s)) {
    return 'monster_slime_elemental';
  }
  if (/战士|卫兵|骑士|祭司|将军|盗贼|法师|忍者|弓手|国王|魔女|魔王|迪奥斯|安多鲁|士兵|knight|guard|mage|soldier|priest/.test(s)) {
    return 'monster_humanoid';
  }
  if (/蛾|鸟|蝙蝠|龙|鹰|狼|熊|蛇|虎|狮|虫|蜂|蛛|花|树|藤|守护神|兽|dragon|bat|moth|beast|wolf|plant|flower/.test(s)) {
    return 'monster_beast_winged';
  }
  if (signals.skinTopRatio > 0.06 && signals.eyeWhitePx >= 2) {
    return 'monster_humanoid';
  }
  if (signals.foliageRatio > 0.28) {
    return 'monster_beast_winged';
  }
  return 'monster_general';
}

function classifyAsset(input = {}) {
  const {
    id = '',
    name = '',
    kind = 'single',
    category = '',
    sourceFile = '',
    cols = 1,
    rows = 1,
    frameW = 0,
    frameH = 0,
    image = null,
    frames = null,
    subjectOverride = '',
  } = input;

  const repImg = image || (frames && frames.length ? frames[Math.floor(frames.length / 2)].img : null);
  const fw = frameW || (repImg ? repImg.w : 32);
  const fh = frameH || (repImg ? repImg.h : 32);
  const maxSide = Math.max(fw, fh);
  const sizeClass = maxSide <= 24 ? 'tiny' : maxSide <= 40 ? 'small' : maxSide <= 72 ? 'medium' : 'large';

  const signals = repImg ? analyzePixelSignals(repImg) : {
    opaque: 0, uniqueColors: 0, skinTopRatio: 0, eyeWhitePx: 0,
    metallicRatio: 0, foliageRatio: 0, vibrantRatio: 0, darkOutlineRatio: 0, fillRatio: 0,
  };
  const motion = analyzeWalkMotion(frames, cols, rows);

  // 1. Determine archetype
  let archetype = 'monster_general';
  const hay = `${id} ${name} ${sourceFile} ${category}`.toLowerCase();

  if (kind === 'tileset' || category === 'maps' || /mappic/.test(hay)) {
    archetype = 'tileset';
  } else if (kind === 'prop' || kind === 'props_atlas' || category === 'props') {
    archetype = 'prop_3d';
  } else if (kind === 'walk' || category === 'heroes' || category === 'npcs') {
    archetype = 'chibi_humanoid_walk';
  } else if (category === 'hero_fighters' || (kind === 'fighter' && /fighter_6[0-4]/.test(hay))) {
    archetype = 'hero_battle';
  } else if (category === 'specials' || /special_/.test(hay)) {
    const aspect = fw / Math.max(1, fh);
    const looksStrip = /横条|竖条|双帧|四帧|动画/.test(name) || aspect >= 2.4 || aspect <= 0.55;
    archetype = looksStrip ? 'animated_special' : 'large_special';
  } else {
    archetype = detectMonsterSubtype(name, signals);
  }

  // 2. Derive materials, face/eye flags, prompt directives, lockConfig & postProcess
  const materials = [];
  let hasFace = false;
  let isChibi = false;
  const mustKeep = [];
  const enhance = [];
  const forbid = [
    'no text, no frame, no ground shadow, no outer glow, no blur, no soft anti-aliased fringes',
    'never draw double outlines or shifted ghost edges inside the silhouette',
  ];

  let lockConfig = {
    lockSilhouette: true,
    lockOutline: true,
    optimalAlign: true,
    sameFamilyLock: false,
    regionLock: true,
    regionRadius: 1,
    familyDist: 0.24,
    neighborSwapDist: 0.16,
    shadeColors: 48,
  };

  let postProcess = {
    temporalStabilize: false,
    headBobLock: false,
    lrMirrorLock: false,
  };

  let subjectEn = subjectOverride || name || id || 'retro JRPG sprite';

  if (archetype === 'chibi_humanoid_walk') {
    hasFace = true;
    isChibi = true;
    materials.push('skin_face', 'eyes', 'hair', 'cloth_armor');
    subjectEn = subjectOverride || `${name || id} (classic 2.5-head chibi JRPG character walk sprite)`;
    mustKeep.push(
      'exact round chibi head & plump cheek silhouette from the original sprite — NEVER sharpen or narrow the jaw into a pointy anime V-chin',
      'crisp, unobstructed pixel eyes at the exact original eye coordinates — never let bangs or dark shadow bleed over the eyes',
      'exact chibi head-to-body ratio, hairstyle volume, outfit colors, and single clean outer dark outline',
      'keep non-moving torso/head/face pixels identical across frames (walk animation only moves limbs and subtle 1px head-bob)'
    );
    enhance.push(
      'layered hair highlights with 2-3 warm tone ramps',
      'soft peach cheek shading without dark outlines inside the face',
      'crisp cloth folds, armor bevels, and boot speculars inside each original color region'
    );
    forbid.push(
      'NO pointy V-shaped chin or narrower head',
      'NO shifting arms or drawing an extra inner dark outline next to sleeves'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: true,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.24,
      neighborSwapDist: 0.16,
      shadeColors: 48,
    };
    postProcess = {
      temporalStabilize: true,
      headBobLock: motion.hasHeadBob || cols === 3,
      lrMirrorLock: motion.lrMirrorRatio >= 0.85 || rows >= 4,
    };
  } else if (archetype === 'hero_battle') {
    hasFace = true;
    isChibi = sizeClass !== 'large';
    materials.push('skin_face', 'eyes', 'hair', 'weapon_armor');
    subjectEn = subjectOverride || `${name || id} (playable hero battle portrait sprite)`;
    mustKeep.push(
      'same character face, hairstyle, outfit palette, and signature weapon as the original hero',
      'round classic JRPG facial proportions — do NOT distort into a narrow pointy chin',
      'crisp readable eyes and clean single outer dark outline'
    );
    enhance.push(
      'metallic weapon glint, layered armor plates, crisp cape/dress folds, expressive pixel eyes'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: sizeClass === 'tiny' || sizeClass === 'small',
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.26,
      neighborSwapDist: 0.17,
      shadeColors: 48,
    };
  } else if (archetype === 'monster_humanoid') {
    hasFace = signals.skinTopRatio > 0.04;
    materials.push('armor_metal', 'cloth', ...(hasFace ? ['skin_face'] : []));
    subjectEn = subjectOverride || `${name || id} (humanoid RPG enemy/boss battle sprite)`;
    mustKeep.push(
      'exact stance, weapon/shield geometry, helmet/face proportions, and original color zones',
      'clean readable face/visor and single outer dark outline without double-edge ghosting'
    );
    enhance.push(
      'brushed armor speculars, cloth cloak folds, ornate trim highlights using 2-3 tone ramps of existing colors'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: maxSide <= 40,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.26,
      neighborSwapDist: 0.18,
      shadeColors: 48,
    };
  } else if (archetype === 'monster_slime_elemental') {
    materials.push('translucent_gel', 'specular_core');
    subjectEn = subjectOverride || `${name || id} (gelatinous/elemental RPG monster sprite)`;
    mustKeep.push(
      'exact silhouette, playful eye/core placement, and original color family'
    );
    enhance.push(
      'glossy translucent gel specular highlights, inner volume depth, crisp pixel-art rim shine (no soft airbrush blur)'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: maxSide <= 36,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.28,
      neighborSwapDist: 0.18,
      shadeColors: 48,
    };
  } else if (archetype === 'monster_beast_winged') {
    materials.push(signals.foliageRatio > 0.25 ? 'botanical_leaves' : 'fur_scales_wings');
    subjectEn = subjectOverride || `${name || id} (fantasy beast/winged/botanical RPG monster sprite)`;
    mustKeep.push(
      'exact wing/limb silhouette, eye placement, and original color zones'
    );
    enhance.push(
      'crisp feather/wing-vein or scale/fur/leaf pixel clusters, distinct claws/fangs highlights, clean tonal depth'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: maxSide <= 36,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.28,
      neighborSwapDist: 0.18,
      shadeColors: 48,
    };
  } else if (archetype === 'prop_3d') {
    const mat = detectPropMaterial(name, sourceFile, signals);
    materials.push(mat.key);
    subjectEn = subjectOverride || `${name || id} (HD-2D 3D scene prop: ${mat.label})`;
    mustKeep.push(
      'exact 3D perspective footprint, silhouette contour, and transparent outer bounds',
      'clean single outer dark outline — never double-outline small props'
    );
    enhance.push(mat.en);
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: true,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.26,
      neighborSwapDist: 0.17,
      shadeColors: 48,
    };
  } else if (archetype === 'tileset') {
    materials.push('terrain_stone_grass_wood');
    subjectEn = subjectOverride || `${name || id} (16x16 grid RPG map tileset)`;
    mustKeep.push(
      'STRICT 16x16 tile cell boundaries — zero bleed across cell borders and zero fill into empty transparent cells',
      'seamless tiling edge continuity on grass, dirt, stone floors, water, and walls'
    );
    enhance.push(
      'natural HD-2D terrain texture (cobblestone bevels, subtle grass blades, wood plank seams, crisp water ripples) strictly within each tile'
    );
    forbid.push('NEVER merge adjacent unrelated tiles across grid lines');
    lockConfig = {
      lockSilhouette: true,
      lockOutline: false,
      optimalAlign: false,
      sameFamilyLock: false,
      regionLock: true,
      regionRadius: 0,
      shadeColors: 48,
    };
  } else if (archetype === 'animated_special') {
    materials.push('event_sprite_animation');
    subjectEn = subjectOverride || `${name || id} (multi-frame event/effect sprite strip)`;
    mustKeep.push(
      'exact frame strip order, per-frame spacing, shared object scale, and consistent base alignment across all frames'
    );
    enhance.push(
      'consistent pixel-art shading and surface detail shared across every frame without frame-to-frame flicker'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: maxSide <= 48,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.25,
      neighborSwapDist: 0.16,
      shadeColors: 48,
    };
    postProcess = { temporalStabilize: true, headBobLock: false, lrMirrorLock: false };
  } else if (archetype === 'large_special') {
    materials.push('architecture_vehicle_boss');
    subjectEn = subjectOverride || `${name || id} (large HD-2D statue/airship/giant boss sprite)`;
    mustKeep.push(
      'exact architectural/mechanical/boss geometry, symmetry, and silhouette outline'
    );
    enhance.push(
      'fine carved stonework, wood/metal hull rivets, sail weave, or dramatic boss shading in crisp pixel clusters'
    );
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: false,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.26,
      neighborSwapDist: 0.16,
      shadeColors: 48,
    };
  } else {
    materials.push('classic_jrpg_shading');
    subjectEn = subjectOverride || `${name || id} (classic JRPG monster sprite)`;
    mustKeep.push('exact pose, silhouette, facial features, and original palette zones');
    enhance.push('crisp 2-3 tone pixel shading, highlights, and clean surface texture');
    lockConfig = {
      lockSilhouette: true,
      lockOutline: true,
      optimalAlign: true,
      sameFamilyLock: maxSide <= 40,
      regionLock: true,
      regionRadius: 1,
      familyDist: 0.26,
      neighborSwapDist: 0.18,
      shadeColors: 48,
    };
  }

  return {
    archetype,
    label: ARCHETYPE_LABELS[archetype] || archetype,
    subject: subjectEn,
    materials,
    features: {
      frameW: fw,
      frameH: fh,
      cols,
      rows,
      sizeClass,
      hasFace,
      isChibi,
      ...motion,
      signals,
    },
    promptDirectives: {
      identity: subjectEn,
      mustKeep,
      enhance,
      forbid,
    },
    lockConfig,
    postProcess,
  };
}

/** Format a profile's semantic directives into crisp prompt lines. */
function formatPromptDirectives(profile) {
  if (!profile || !profile.promptDirectives) return '';
  const d = profile.promptDirectives;
  const lines = [
    `Identified subject: ${d.identity} [${profile.archetype}].`,
  ];
  if (d.mustKeep && d.mustKeep.length) lines.push(`Must preserve: ${d.mustKeep.join('; ')}.`);
  if (d.enhance && d.enhance.length) lines.push(`Target HD-2D detail: ${d.enhance.join('; ')}.`);
  if (d.forbid && d.forbid.length) lines.push(`Strictly avoid: ${d.forbid.join('; ')}.`);
  return lines.join('\n');
}

module.exports = {
  ARCHETYPE_LABELS,
  classifyAsset,
  formatPromptDirectives,
};
