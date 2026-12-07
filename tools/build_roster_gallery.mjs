#!/usr/bin/env node
/**
 * Build unified Character / NPC / Boss / Wild Monster gallery data & web assets
 * for 彩虹城堡重制工坊 (artifacts/rainbow-castle-studio/).
 *
 * Output:
 *   - artifacts/rainbow-castle-studio/data/roster_gallery.json
 *   - artifacts/rainbow-castle-studio/assets/roster/{heroes,npcs,bosses,monsters,posters}/
 */
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(__dirname, '..');
const studioDir = path.join(root, 'artifacts', 'rainbow-castle-studio');
const outAssetsDir = path.join(studioDir, 'assets', 'roster');
const outJsonPath = path.join(studioDir, 'data', 'roster_gallery.json');

function ensureDir(dir) {
  fs.mkdirSync(dir, { recursive: true });
}

function readPngSize(filePath) {
  if (!fs.existsSync(filePath)) return null;
  const fd = fs.openSync(filePath, 'r');
  try {
    const buf = Buffer.alloc(24);
    const n = fs.readSync(fd, buf, 0, 24, 0);
    if (n < 24 || buf.toString('ascii', 1, 4) !== 'PNG') return null;
    return { width: buf.readUInt32BE(16), height: buf.readUInt32BE(20) };
  } finally {
    fs.closeSync(fd);
  }
}

function syncFile(srcAbs, relUnderRoster, buildVer) {
  if (!srcAbs || !fs.existsSync(srcAbs)) return null;
  const dstAbs = path.join(outAssetsDir, relUnderRoster);
  ensureDir(path.dirname(dstAbs));
  let needCopy = !fs.existsSync(dstAbs);
  if (!needCopy) {
    const s1 = fs.statSync(srcAbs);
    const s2 = fs.statSync(dstAbs);
    if (s1.size !== s2.size || s1.mtimeMs > s2.mtimeMs) needCopy = true;
  }
  if (needCopy) {
    fs.copyFileSync(srcAbs, dstAbs);
  }
  const webRel = relUnderRoster.split(path.sep).join('/');
  return `assets/roster/${webRel}?v=${buildVer}`;
}

function loadActors() {
  const p = path.join(root, 'unity', 'Assets', 'StreamingAssets', 'ContentPacks', 'rc1', 'actors.json');
  if (!fs.existsSync(p)) return [];
  const raw = JSON.parse(fs.readFileSync(p, 'utf8'));
  return Array.isArray(raw) ? raw : (raw.actors || []);
}

const HERO_META = [
  { id: 1, name: '阿凯', en: 'Akai', role: '主角 · 剑士冒险者', badge: '序章/主线主角', note: '金发青甲少年剑士，保留原作 0.69 宽二头身与 4×4 行走序列帧，配 512×512 赛璐璐立绘。' },
  { id: 2, name: '丽莎', en: 'Lisa', role: '女主 · 宫廷法师', badge: '核心同伴', note: '铜橘侧辫与蓝紫法袍，擅长回复与元素魔法，4×4 行走序列帧含呼吸待机。' },
  { id: 3, name: '雷曼', en: 'Reiman', role: '王城圣骑士', badge: '前排守护', note: '银白羽翼盔与绯红披风，高防重甲战士，4×4 行走序列帧。' },
  { id: 4, name: '艾亚', en: 'Aya', role: '林地精灵游侠', badge: '敏捷远程', note: '翠绿短发与护目镜游侠轻甲，高敏先手输出，4×4 行走序列帧。' },
  { id: 5, name: '阿达', en: 'Ada', role: '远征骑士', badge: '序章英雄', note: '蓝银板甲传奇剑士，阿凯之父/序章可操作主角，4×4 行走序列帧。' },
];

const NPC_META = [
  { id: 11, name: '国王', role: '彩虹城堡 / 诸国君主', badge: '王宫核心', note: '金冠貂皮红袍君主，主线任务委派核心人物。' },
  { id: 12, name: '大臣 / 长老', role: '王宫重臣 · 各村村长', badge: '城镇要员', note: '红白绶带礼服与长者胡须，贯穿王宫与各大村落剧情。' },
  { id: 13, name: '卫兵队长', role: '王城守卫 · 巡逻士兵', badge: '城防军', note: '翠绿羽翼盔与银铁胸甲守城卫兵。' },
  { id: 14, name: '母亲 / 妇人', role: '阿凯之母 · 村庄妇人', badge: '亲情角色', note: '温润围裙长裙与自然发丝亮部，序章/第一章重要角色。' },
  { id: 15, name: '壮汉居民', role: '紫头巾大胡子壮汉', badge: '城镇居民', note: '紫头巾浓密胡须与敦实体型，酒馆与港口常见 NPC。' },
  { id: 16, name: '道具店少女', role: '红发宫女 · 城镇少女', badge: '商店/城镇', note: '红发辫子与轻盈裙摆，活跃于城镇商业区与王宫。' },
  { id: 17, name: '智者 / 贤者', role: '蓝袍持杖贤者', badge: '剧情导师', note: '蓝袍法杖与银白长须，揭示七彩宝石秘密的智者。' },
  { id: 19, name: '城镇孩童', role: '王城与村落小孩', badge: '城镇居民', note: '保留原版娇小孩童比例与明快服饰配色。' },
  { id: 20, name: '学者 / 旅人', role: '蓝发青年学者', badge: '城镇居民', note: '蓝发清爽轮廓与中世纪旅袍。' },
  { id: 21, name: '切亚 / 村民', role: '橘发猎人村长 · 村民', badge: '关键村长', note: '橘发大叔造型，第一章亚古太村关键指引者。' },
  { id: 22, name: '红衣女郎', role: '紫发红衣城镇女郎', badge: '城镇居民', note: '紫发绯红裙装，高光通透轮廓精致。' },
  { id: 23, name: '小白猫', role: '彩虹镇绿眼小白猫', badge: '萌宠吉祥物', note: '完整保留娇小猫咪体型、洁白毛色与灵动绿眼，4×4 四足迈步序列帧。' },
];

const BOSS_META = [
  { id: 11, name: '安多鲁将军', alias: '暗夜战士 / 卫兵队长', chapter: '中后期 / 城防', note: '翠绿盔翎与厚重双手大剑，简洁强张力钢铁轮廓。' },
  { id: 12, name: '安多鲁重斧战士', alias: '重装卫兵 / 亡灵士兵', chapter: '中前期精英', note: '黑铁牛角全甲与巨型战斧，压迫感十足的重甲先锋。' },
  { id: 13, name: '森林守护者 · 树精', alias: '树精', chapter: '第一章森林', note: '盘根错节的巨型古树妖，绯红双眼与繁茂华盖。' },
  { id: 14, name: '强盗头扎鲁', alias: '狂暴战士', chapter: '第一章山贼据点', note: '粗犷肌肉胡须狂战士，挥舞厚重弯刀。' },
  { id: 15, name: '精灵弓手', alias: '弓箭手', chapter: '森林/遗迹', note: '金发精灵女弓手，优美反曲长弓与清朗面容零遮挡。' },
  { id: 16, name: '暗夜女巫', alias: '精灵法师', chapter: '第一章核心 Boss', note: '翠绿长发紫黑短袍，标志性指向施法起手姿态。' },
  { id: 17, name: '巴拉姆', alias: '狼人猛将 / 骑匹狼', chapter: '中后期强敌', note: '烈焰橘毛狂暴狼人，肌肉张力与利爪极具野性。' },
  { id: 18, name: '迪奥斯大祭司', alias: '暗夜祭司', chapter: '后期黑魔法 Boss', note: '银白长须紫金祭袍，手持幽蓝骷髅魔杖。' },
  { id: 19, name: '黑暗骑士', alias: '重甲魔骑', chapter: '暗黑城堡前哨', note: '骑乘金鬃黑骏马的牛角暗黑骑士，利落直刃重骑大剑。' },
  { id: 20, name: '黑暗将军', alias: '魔军统帅', chapter: '暗黑城堡', note: '紫焰角盔与宽刃大剑，干脆硬朗的钢铁大剑剪影。' },
  { id: 21, name: '黑暗祭司', alias: '暗黑魔导', chapter: '暗黑城堡', note: '绯红金纹祭袍，高举简洁金环紫晶大法杖。' },
  { id: 22, name: '黑暗精灵王', alias: '魔界剑圣', chapter: '暗黑城堡', note: '银发暗精灵王者，斜握修长锋利的银色精灵长剑。' },
  { id: 23, name: '黑暗魔神 · 索蒙', alias: '最终魔王', chapter: '最终决战', note: '紫黑帝袍、骨蛇灵触与巨型黑金紫晶镰刀，全作最终 Boss。' },
  { id: 24, name: '亚辛守护神', alias: '圣域守望者', chapter: '隐藏/圣域强敌', note: '红发背负圣金日轮光环，掌托翡翠圣珠的神秘守护者。' },
];

const WILD_META = [
  { id: 31, name: '毒黄蜂', area: '草原 / 森林', flipRight: true, note: '半透明冰蓝蜂翼、金褐条纹胸甲与弯紫毒针。' },
  { id: 32, name: '飞蛾', area: '森林 / 夜间野外', flipRight: false, note: '明黄内翅配深钴蓝翼缘，标志性几何翅纹。' },
  { id: 33, name: '食虫蚯蚓', area: '洞穴 / 荒原', flipRight: true, note: '珊瑚粉环纹巨蚓，青绿鳞环利齿圆口。' },
  { id: 34, name: '绿蝙蝠', area: '矿洞 / 洞窟', flipRight: false, note: '锯齿翡翠翼膜配深紫毛躯与赤红双目。' },
  { id: 35, name: '食人花', area: '森林 / 沼泽', flipRight: false, note: '金黄向日葵花瓣包裹猩红利齿大口与棘藤茎叶。' },
  { id: 36, name: '血蜈蚣', area: '密林 / 洞穴', flipRight: true, note: 'S 型蜿蜒青褐背甲配密排绯红尖足与紫红毒螯。' },
  { id: 37, name: '绿斑毒蛇', area: '密林 / 遗迹', flipRight: false, note: '高昂展开蛇兜的翡翠斑纹眼镜王蛇与金黄腹甲。' },
  { id: 38, name: '巫狼', area: '荒野 / 遗迹', flipRight: true, note: '银灰瘦削狼人战士，皮甲束腰手持锋利银弯刀。' },
  { id: 39, name: '巨型蜘蛛', area: '幽暗洞窟', flipRight: false, note: '深紫巨蛛，背甲带双枚发亮淡紫卵斑与八条节足。' },
  { id: 40, name: '炎灵', area: '火山 / 遗迹精英', flipRight: false, note: '玫红锯齿火焰幽魂，碧绿鬼眼与浮空利爪。' },
  { id: 41, name: '绿袍巫师', area: '幽林 / 遗迹精英', flipRight: true, note: '破旧墨绿兜帽蛇尾怨灵法师，兜帽暗影下赤红双目。' },
  { id: 42, name: '蝎子王', area: '荒漠 / 洞窟精英', flipRight: false, note: '深靛紫重甲巨蝎，巨螯前探、尾钩高扬带洋红毒刺。' },
  { id: 43, name: '火焰鸟', area: '熔岩 / 高地精英', flipRight: true, note: '乌黑长颈配炽烈赤金烈焰羽翼，金喙喷吐火星。' },
  { id: 44, name: '复古兽', area: '古遗迹精英', flipRight: true, note: '青蓝短发、品红巨蝶翼与锐利鸟爪的魔幻妖姬魔物。' },
  { id: 45, name: '恶魔使者', area: '魔域 / 城堡外围', flipRight: true, note: '淡紫晶石质感带角石像鬼魔使，展翼蜷尾凶相毕露。' },
  { id: 46, name: '地灵', area: '古树迷宫精英', flipRight: true, note: '淡粉长耳小魔怪盘踞在狂舞的翠绿荆棘藤环中。' },
  { id: 47, name: '财 / 猛', area: '秘境 / 高阶精英', flipRight: true, note: '绯红巨型野猪魔兽，粗壮荧光绿弯角与电光蓝眼。' },
  { id: 48, name: '金属 / 黑暗蚯蚓', area: '暗黑领域精英', flipRight: true, eliteOf: 33, note: '基于 #33 食虫蚯蚓强化的黑铁铆钉装甲巨蚓。' },
  { id: 49, name: '金属 / 黑暗蜈蚣', area: '暗黑领域精英', flipRight: true, eliteOf: 36, note: '基于 #36 血蜈蚣强化的枪灰钢甲暗紫尖足蜈蚣。' },
  { id: 50, name: '暗夜幽灵王', area: '暗黑城堡精英', flipRight: false, eliteOf: 40, note: '基于 #40 炎灵强化的灰蓝幽焰王者，赤瞳冠冕。' },
  { id: 51, name: '黑暗 / 暗夜法王', area: '暗黑城堡精英', flipRight: true, eliteOf: 41, note: '基于 #41 绿袍巫师强化的炭黑兜帽暗影法王。' },
  { id: 52, name: '黑暗 / 暗夜蝎子王', area: '暗黑城堡精英', flipRight: false, eliteOf: 42, note: '基于 #42 蝎子王强化的黑钢重甲毒绿眼巨蝎。' },
  { id: 53, name: '暗夜野猪王', area: '暗黑城堡精英', flipRight: false, eliteOf: 47, note: '基于 #47 猛强化的灰铁重皮钢角冰蓝眼魔猪王。' },
  { id: 54, name: '蟾蜍精', area: '沼泽 / 洞窟精英', flipRight: false, note: '厚重赤褐瘤背巨蟾，半眯薄荷绿眼与宽厚下颌。' },
  { id: 55, name: '风月魔', area: '暗黑裂隙精英', flipRight: false, note: '狂暴紫红暗能漩涡魔球，环绕浮晶与诡笑裂口。' },
];

function buildRosterGallery() {
  if (!fs.existsSync(studioDir)) {
    console.warn('Studio dir not found, skipping roster gallery:', studioDir);
    return;
  }
  ensureDir(outAssetsDir);
  ensureDir(path.dirname(outJsonPath));

  const buildVer = Date.now().toString(36);
  const actors = loadActors();
  const bySprite = new Map();
  const byFighter = new Map();
  for (const a of actors) {
    if (a.isPlayable && a.spriteId > 0 && !bySprite.has(a.spriteId)) {
      bySprite.set(a.spriteId, a);
    }
    if (a.fighterImgId > 0) {
      const prev = byFighter.get(a.fighterImgId);
      if (!prev || (a.maxHp || 0) > (prev.maxHp || 0)) {
        byFighter.set(a.fighterImgId, a);
      }
    }
  }

  const hdSpriteDir = path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'sprite');
  const retroSpriteDir = path.join(root, 'unity', 'Assets', 'Resources', 'Retro', 'sprite');
  const hdFighterDir = path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'fighter');
  const retroFighterDir = path.join(root, 'unity', 'Assets', 'Resources', 'Retro', 'fighter');
  const hdPortraitDir = path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'portrait');
  const nrmSpriteDir = path.join(root, 'unity', 'Assets', 'Resources', 'NeoPixelNormals', 'HD', 'sprite');
  const nrmFighterDir = path.join(root, 'unity', 'Assets', 'Resources', 'NeoPixelNormals', 'HD', 'fighter');

  const items = [];

  // 1) Heroes (5)
  for (const h of HERO_META) {
    const hdSpAbs = path.join(hdSpriteDir, `${h.id}.png`);
    const retroSpAbs = path.join(retroSpriteDir, `${h.id}.png`);
    const hdSz = readPngSize(hdSpAbs) || { width: 128, height: 192 };
    const rtSz = readPngSize(retroSpAbs) || { width: 32, height: 96 };
    const a = bySprite.get(h.id);

    items.push({
      uid: `hero_${h.id}`,
      category: 'heroes',
      code: `#${h.id}`,
      id: h.id,
      name: h.name,
      subName: h.en,
      role: h.role,
      badge: h.badge,
      note: h.note,
      portrait: syncFile(path.join(hdPortraitDir, `${h.id}.png`), `heroes/portrait_${h.id}.png`, buildVer),
      celFull: syncFile(path.join(root, 'art-hd', 'full', 'portraits', `portrait_${h.id}.png`), `heroes/cel_${h.id}.png`, buildVer),
      hdSprite: syncFile(hdSpAbs, `heroes/walk_hd_${h.id}.png`, buildVer),
      retroSprite: syncFile(retroSpAbs, `heroes/walk_retro_${h.id}.png`, buildVer),
      normalMap: syncFile(path.join(nrmSpriteDir, `${h.id}_nrm.png`), `heroes/nrm_${h.id}.png`, buildVer),
      anim: {
        kind: 'walk_sheet',
        hdCols: Math.max(1, Math.round(hdSz.width / 32)),
        hdRows: Math.max(1, Math.round(hdSz.height / 48)),
        hdW: hdSz.width,
        hdH: hdSz.height,
        frameW: 32,
        frameH: 48,
        retroCols: Math.max(1, Math.round(rtSz.width / 16)),
        retroRows: Math.max(1, Math.round(rtSz.height / 24)),
        retroW: rtSz.width,
        retroH: rtSz.height,
        retroFrameW: 16,
        retroFrameH: 24,
      },
      stats: a ? { className: a.className, hp: a.maxHp, mp: a.maxMp, atk: a.atk, def: a.def, spd: a.spd } : null,
    });
  }

  // 2) NPCs (12)
  for (const n of NPC_META) {
    const hdSpAbs = path.join(hdSpriteDir, `${n.id}.png`);
    const retroSpAbs = path.join(retroSpriteDir, `${n.id}.png`);
    const hdSz = readPngSize(hdSpAbs) || { width: 128, height: 192 };
    const rtSz = readPngSize(retroSpAbs) || { width: 32, height: 96 };

    items.push({
      uid: `npc_${n.id}`,
      category: 'npcs',
      code: `NPC #${n.id}`,
      id: n.id,
      name: n.name,
      subName: n.role,
      role: n.role,
      badge: n.badge,
      note: n.note,
      portrait: syncFile(path.join(hdPortraitDir, `${n.id}.png`), `npcs/portrait_${n.id}.png`, buildVer),
      celFull: syncFile(path.join(root, 'art-hd', 'full', 'portraits', `portrait_${n.id}.png`), `npcs/cel_${n.id}.png`, buildVer),
      hdSprite: syncFile(hdSpAbs, `npcs/walk_hd_${n.id}.png`, buildVer),
      retroSprite: syncFile(retroSpAbs, `npcs/walk_retro_${n.id}.png`, buildVer),
      normalMap: syncFile(path.join(nrmSpriteDir, `${n.id}_nrm.png`), `npcs/nrm_${n.id}.png`, buildVer),
      anim: {
        kind: 'walk_sheet',
        hdCols: Math.max(1, Math.round(hdSz.width / 32)),
        hdRows: Math.max(1, Math.round(hdSz.height / 48)),
        hdW: hdSz.width,
        hdH: hdSz.height,
        frameW: 32,
        frameH: 48,
        retroCols: Math.max(1, Math.round(rtSz.width / 16)),
        retroRows: Math.max(1, Math.round(rtSz.height / 24)),
        retroW: rtSz.width,
        retroH: rtSz.height,
        retroFrameW: 16,
        retroFrameH: 24,
      },
      stats: null,
    });
  }

  // 3) Bosses & Final Demon Lord (14)
  for (const b of BOSS_META) {
    const hdFAbs = path.join(hdFighterDir, `${b.id}.png`);
    const rtFAbs = path.join(retroFighterDir, `${b.id}.png`);
    const hdSz = readPngSize(hdFAbs) || { width: 80, height: 96 };
    const rtSz = readPngSize(rtFAbs) || { width: 40, height: 48 };
    const a = byFighter.get(b.id);

    items.push({
      uid: `boss_${b.id}`,
      category: 'bosses',
      code: `BOSS #${b.id}`,
      id: b.id,
      name: b.name,
      subName: b.alias,
      role: b.chapter,
      badge: b.id === 23 ? '最终魔王' : 'Boss',
      note: b.note,
      portrait: syncFile(path.join(hdPortraitDir, `boss_${b.id}.png`), `bosses/portrait_${b.id}.png`, buildVer),
      celFull: syncFile(path.join(root, 'art-hd', 'full', 'boss_portraits', `boss_${b.id}.png`), `bosses/cel_${b.id}.png`, buildVer),
      hdSprite: syncFile(hdFAbs, `bosses/fighter_hd_${b.id}.png`, buildVer),
      retroSprite: syncFile(rtFAbs, `bosses/fighter_retro_${b.id}.png`, buildVer),
      normalMap: syncFile(path.join(nrmFighterDir, `${b.id}_nrm.png`), `bosses/nrm_${b.id}.png`, buildVer),
      anim: {
        kind: 'battle_sprite',
        hdW: hdSz.width,
        hdH: hdSz.height,
        retroW: rtSz.width,
        retroH: rtSz.height,
      },
      stats: a ? { hp: a.maxHp, atk: a.atk, def: a.def, spd: a.spd, exp: a.expReward, gold: a.goldReward } : null,
    });
  }

  // 4) Wild Monsters & Elites (25)
  for (const m of WILD_META) {
    const hdFAbs = path.join(hdFighterDir, `${m.id}.png`);
    const rtFAbs = path.join(retroFighterDir, `${m.id}.png`);
    const hdSz = readPngSize(hdFAbs) || { width: 64, height: 64 };
    const rtSz = readPngSize(rtFAbs) || { width: 32, height: 32 };
    const a = byFighter.get(m.id);

    items.push({
      uid: `monster_${m.id}`,
      category: 'monsters',
      code: `#${m.id}`,
      id: m.id,
      name: m.name,
      subName: m.area,
      role: m.area,
      badge: m.eliteOf ? `暗夜变体 · 源自 #${m.eliteOf}` : (a?.isBoss ? '精英魔物' : '野外怪物'),
      isElite: Boolean(m.eliteOf),
      eliteOf: m.eliteOf || null,
      flipCelRight: Boolean(m.flipRight),
      note: m.note,
      portrait: syncFile(path.join(hdPortraitDir, `boss_${m.id}.png`), `monsters/portrait_${m.id}.png`, buildVer),
      celFull: syncFile(path.join(root, 'art-hd', 'full', 'wild_portraits', `monster_${m.id}.png`), `monsters/cel_${m.id}.png`, buildVer),
      hdSprite: syncFile(hdFAbs, `monsters/fighter_hd_${m.id}.png`, buildVer),
      retroSprite: syncFile(rtFAbs, `monsters/fighter_retro_${m.id}.png`, buildVer),
      normalMap: syncFile(path.join(nrmFighterDir, `${m.id}_nrm.png`), `monsters/nrm_${m.id}.png`, buildVer),
      anim: {
        kind: 'battle_sprite',
        hdW: hdSz.width,
        hdH: hdSz.height,
        retroW: rtSz.width,
        retroH: rtSz.height,
      },
      stats: a ? { hp: a.maxHp, atk: a.atk, def: a.def, spd: a.spd, exp: a.expReward, gold: a.goldReward } : null,
    });
  }

  // Posters showcase
  const posters = [
    {
      id: 'poster_heroes',
      title: '主角团与王城 NPC · 天空城堡全家福',
      desc: '5 位主角 + 12 位王城与城镇 NPC 赛璐璐群像 + 底部 17 人像素巡游队列（2400×1500 无边框定稿）',
      image: syncFile(path.join(root, 'project-hub', 'screenshots', 'portrait_audit', 'rainbow_castle_family_portrait.png'), 'posters/rainbow_castle_family_portrait.png', buildVer),
    },
    {
      id: 'poster_bosses',
      title: '暗黑魔军与最终魔王索蒙 · 日蚀城堡全家福',
      desc: '幕后黑影魔神索蒙（手绘自然红眼与流动细丝）+ 仰视巨型暗黑浮空城堡 + 13 位 Boss 群像与底部 14 像素队列（2400×1500 定稿）',
      image: syncFile(path.join(root, 'project-hub', 'screenshots', 'portrait_audit', 'rainbow_castle_bosses_poster.png'), 'posters/rainbow_castle_bosses_poster.png', buildVer),
    },
    {
      id: 'poster_monsters',
      title: 'Batch 2 · 全部 25 只野外怪物与精英魔物总览对照',
      desc: '#31 毒黄蜂至 #55 风月魔（含 #48–#53 暗夜/金属精英变体）：原版像素 → 赛璐璐立绘 → 2× 锁格战斗像素全检表',
      image: syncFile(path.join(root, 'project-hub', 'screenshots', 'portrait_audit', 'rainbow_castle_wild_monsters_showcase.png'), 'posters/rainbow_castle_wild_monsters_showcase.png', buildVer),
    },
  ].filter((p) => p.image);

  // Also sync Hero #1 Akai sprite as battle scale ruler reference
  const heroScaleRef = syncFile(path.join(hdSpriteDir, '1.png'), 'heroes/walk_hd_1.png', buildVer);

  const payload = {
    generatedAt: new Date().toISOString(),
    buildVer,
    counts: {
      all: items.length,
      heroes: HERO_META.length,
      npcs: NPC_META.length,
      bosses: BOSS_META.length,
      monsters: WILD_META.length,
      posters: posters.length,
    },
    heroScaleRef,
    posters,
    items,
  };

  fs.writeFileSync(outJsonPath, JSON.stringify(payload, null, 2), 'utf8');
  console.log(`[build_roster_gallery] wrote ${outJsonPath} (heroes=${HERO_META.length}, npcs=${NPC_META.length}, bosses=${BOSS_META.length}, monsters=${WILD_META.length}, posters=${posters.length}, ver=${buildVer})`);
}

buildRosterGallery();
