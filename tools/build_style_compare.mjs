#!/usr/bin/env node
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';

const root = process.cwd();
const studioDir = path.join(root, 'artifacts', 'rainbow-castle-studio');
const compareDir = path.join(studioDir, 'assets', 'style-compare');
const beforeDir = path.join(compareDir, 'before');
const afterDir = path.join(compareDir, 'after');
const beforePropsDir = path.join(beforeDir, 'props');
const afterPropsDir = path.join(afterDir, 'props');
const beforeSpritesDir = path.join(beforeDir, 'sprites');
const afterSpritesDir = path.join(afterDir, 'sprites');

fs.mkdirSync(beforePropsDir, { recursive: true });
fs.mkdirSync(afterPropsDir, { recursive: true });
fs.mkdirSync(beforeSpritesDir, { recursive: true });
fs.mkdirSync(afterSpritesDir, { recursive: true });

function copyIfChanged(src, dst) {
  if (!fs.existsSync(src)) return false;
  const srcBuf = fs.readFileSync(src);
  if (fs.existsSync(dst)) {
    const dstBuf = fs.readFileSync(dst);
    if (srcBuf.equals(dstBuf)) return true;
  }
  fs.mkdirSync(path.dirname(dst), { recursive: true });
  fs.writeFileSync(dst, srcBuf);
  return true;
}

function syncJpgPairs(pairs) {
  const active = pairs.filter(([src]) => fs.existsSync(src));
  if (active.length === 0) return { synced: 0, updated: 0 };
  const py = `
import io, json, os, sys
from PIL import Image
pairs = json.loads(sys.argv[1])
updated = 0
for src, dst in pairs:
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    im = Image.open(src).convert('RGB')
    buf = io.BytesIO()
    im.save(buf, 'JPEG', quality=90, optimize=True)
    data = buf.getvalue()
    if os.path.exists(dst):
        with open(dst, 'rb') as f:
            if f.read() == data:
                continue
    with open(dst, 'wb') as f:
        f.write(data)
    updated += 1
print(updated)
`;
  const out = execFileSync('python', ['-c', py, JSON.stringify(active)], { encoding: 'utf8' }).trim();
  return { synced: active.length, updated: Number(out) || 0 };
}

// 1. Sync all 3 core HD tilesets (mappic 1/2/3) from Unity -> style-compare/after
for (const idx of [1, 2, 3]) {
  copyIfChanged(
    path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'mappic', `${idx}.png`),
    path.join(afterDir, `mappic_${idx}.png`),
  );
}

// 1b. Sync all 4 core hero sprites (1..4) from Unity -> style-compare/after/hero_1..4.png
for (const idx of [1, 2, 3, 4]) {
  copyIfChanged(
    path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'sprite', `${idx}.png`),
    path.join(afterDir, `hero_${idx}.png`),
  );
}

// 1c. Sync ALL 12 scene comparison screenshots & 5 character-in-scene showcases (zero stale JPGs!)
const ALL_SCENE_IDS = [1003, 1002, 1007, 1012, 1018, 1020, 1008, 1014, 1024, 1025, 1010, 1011];
const jpgSyncJobs = [
  [
    path.join(root, 'project-hub', 'screenshots', 'full_audit_after', 'sc_1025.png'),
    path.join(beforeDir, 'sc_1025.jpg'),
  ],
  ...ALL_SCENE_IDS.map((id) => [
    path.join(root, 'project-hub', 'screenshots', 'style_after', `sc_${id}.png`),
    path.join(afterDir, `sc_${id}.jpg`),
  ]),
  // 5 Character-in-Scene live Unity renders (hero_castle syncs both before & after for unobstructed Throne Hall 1:1 alignment)
  [
    path.join(root, 'project-hub', 'screenshots', 'char_style_after', 'after_town_4heroes.png'),
    path.join(afterDir, 'hero_town.jpg'),
  ],
  [
    path.join(root, 'project-hub', 'screenshots', 'char_style_before', 'before_castle_4heroes.png'),
    path.join(beforeDir, 'hero_castle.jpg'),
  ],
  [
    path.join(root, 'project-hub', 'screenshots', 'char_style_after', 'after_castle_4heroes.png'),
    path.join(afterDir, 'hero_castle.jpg'),
  ],
  [
    path.join(root, 'project-hub', 'screenshots', 'char_style_after', 'after_cave_4heroes.png'),
    path.join(afterDir, 'hero_cave.jpg'),
  ],
  [
    path.join(root, 'project-hub', 'screenshots', 'stage_b_work', 'unity_after_town_npcs.png'),
    path.join(afterDir, 'npc_town_npcs.jpg'),
  ],
  [
    path.join(root, 'project-hub', 'screenshots', 'stage_b_work', 'unity_after_royal_npcs.png'),
    path.join(afterDir, 'npc_royal_npcs.jpg'),
  ],
];
const jpgStats = syncJpgPairs(jpgSyncJobs);
const hasSc1025 =
  fs.existsSync(path.join(beforeDir, 'sc_1025.jpg')) &&
  fs.existsSync(path.join(afterDir, 'sc_1025.jpg'));

// 2. Sync all 26 upgraded scene props (old HD vs NeoPixel HD)
const PROP_META = [
  { file: 'm2_t30.png', name: '灌木树篱', group: 'outdoor', spec: '32×32 · 户外植被' },
  { file: 'm2_t31.png', name: '深色灌木', group: 'outdoor', spec: '32×32 · 户外植被' },
  { file: 'm2_t39.png', name: '紫花草丛', group: 'outdoor', spec: '32×32 · 户外植被' },
  { file: 'm2_t47.png', name: '红花草丛', group: 'outdoor', spec: '32×32 · 户外植被' },
  { file: 'm2_t54.png', name: '圆蓬灌木', group: 'outdoor', spec: '32×32 · 户外植被' },
  { file: 'm2_t55.png', name: '高丛灌木', group: 'outdoor', spec: '32×32 · 户外植被' },
  { file: 'm2_t58.png', name: '旅店木招牌', group: 'outdoor', spec: '32×32 · 城镇商业' },
  { file: 'm2_t59.png', name: '防具店招牌', group: 'outdoor', spec: '32×32 · 城镇商业' },
  { file: 'm2_t60.png', name: '武器店招牌', group: 'outdoor', spec: '32×32 · 城镇商业' },
  { file: 'm2_t61.png', name: '道具店招牌', group: 'outdoor', spec: '32×32 · 城镇商业' },
  { file: 'm2_t75.png', name: '苔藓石井', group: 'outdoor', spec: '32×32 · 城镇地标' },
  { file: 'm2_tall_86_87.png', name: '王宫石立柱', group: 'indoor', spec: '32×64 · 王宫建筑' },
  { file: 'm2_wide_80_81.png', name: '胡桃木双人床 A', group: 'indoor', spec: '64×32 · 室内家具' },
  { file: 'm2_wide_82_83.png', name: '亚麻大床 B', group: 'indoor', spec: '64×32 · 室内家具' },
  { file: 'm2_t63.png', name: '壁炉木柴堆', group: 'indoor', spec: '32×32 · 室内摆件' },
  { file: 'm2_t66.png', name: '橡木酒桶', group: 'indoor', spec: '32×32 · 室内摆件' },
  { file: 'm2_t68.png', name: '橡木圆桌', group: 'indoor', spec: '32×32 · 室内家具' },
  { file: 'm2_t69.png', name: '胡桃方桌', group: 'indoor', spec: '32×32 · 室内家具' },
  { file: 'm2_t70.png', name: '朝左木椅', group: 'indoor', spec: '32×32 · 室内家具' },
  { file: 'm2_t71.png', name: '朝右木椅', group: 'indoor', spec: '32×32 · 室内家具' },
  { file: 'm2_t91.png', name: '朝上木椅', group: 'indoor', spec: '32×32 · 室内家具' },
  { file: 'm2_t92.png', name: '朝下木椅', group: 'indoor', spec: '32×32 · 室内家具' },
  { file: 'm2_t77.png', name: '粗布粮袋', group: 'indoor', spec: '32×32 · 室内摆件' },
  { file: 'm2_t79.png', name: '水晶祭坛', group: 'indoor', spec: '32×32 · 神殿/王宫' },
  { file: 'm2_t85.png', name: '铁箍宝箱', group: 'indoor', spec: '32×32 · 探索奖励' },
  { file: 'm2_t125.png', name: '炼金药水桌', group: 'indoor', spec: '32×32 · 室内摆件' },
];

const propsList = [];
for (const pm of PROP_META) {
  const srcBefore = path.join(root, 'project-hub', 'screenshots', 'style_before', 'props', pm.file);
  const srcAfter = path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'props', pm.file);
  const dstBefore = path.join(beforePropsDir, pm.file);
  const dstAfter = path.join(afterPropsDir, pm.file);
  if (fs.existsSync(srcBefore) && fs.existsSync(srcAfter)) {
    copyIfChanged(srcBefore, dstBefore);
    copyIfChanged(srcAfter, dstAfter);
    propsList.push({
      id: pm.file.replace(/\.png$/i, ''),
      name: pm.name,
      group: pm.group,
      spec: pm.spec,
      status: 'done',
      before: `assets/style-compare/before/props/${pm.file}`,
      after: `assets/style-compare/after/props/${pm.file}`,
    });
  }
}

// 3. Load hd2d_review.json to inventory ALL characters in the game
const hdReviewPath = path.join(studioDir, 'data', 'hd2d_review.json');
const hdReview = JSON.parse(fs.readFileSync(hdReviewPath, 'utf8'));
const hdItems = hdReview.items || [];
const stripQuery = (p) => String(p || '').split('?')[0];

function syncStageBSprite(numId) {
  const srcBefore = path.join(root, 'project-hub', 'screenshots', 'stage_b_before', `${numId}.png`);
  const srcAfter = path.join(root, 'unity', 'Assets', 'Resources', 'HD', 'sprite', `${numId}.png`);
  if (fs.existsSync(srcBefore) && fs.existsSync(srcAfter)) {
    copyIfChanged(srcBefore, path.join(beforeSpritesDir, `${numId}.png`));
    copyIfChanged(srcAfter, path.join(afterSpritesDir, `${numId}.png`));
    return {
      before: `assets/style-compare/before/sprites/${numId}.png`,
      after: `assets/style-compare/after/sprites/${numId}.png`,
    };
  }
  return null;
}

const CHAR_META = {
  walk_1: {
    title: '#1 阿凯 Akai',
    role: '主角 · 剑士冒险者',
    note: '找回发丝/肩甲高光亮部（p90=201~236），保留原作 0.69 宽二头身与金发青甲配色，1px 选择性暗描边',
    before: 'assets/style-compare/before/hero_1.png',
    after: 'assets/style-compare/after/hero_1.png',
  },
  walk_2: {
    title: '#2 丽莎 Lisa',
    role: '女主 · 宫廷法师',
    note: '保留标志铜橘侧辫与天蓝紫罗兰法袍，补回发丝与丝绸褶皱亮部层次',
    before: 'assets/style-compare/before/hero_2.png',
    after: 'assets/style-compare/after/hero_2.png',
  },
  walk_3: {
    title: '#3 雷曼 Reiman',
    role: '圣骑士',
    note: '露脸银白羽翼盔 + 克制金属微高光与清晰五官，绯红披风与铠甲体块饱满',
    before: 'assets/style-compare/before/hero_3.png',
    after: 'assets/style-compare/after/hero_3.png',
  },
  walk_4: {
    title: '#4 艾雅 Aya',
    role: '林地游侠',
    note: '保留经典翠绿短发、白框青镜护目镜与游侠轻甲，边缘干净无毛刺',
    before: 'assets/style-compare/before/hero_4.png',
    after: 'assets/style-compare/after/hero_4.png',
  },
  walk_5: {
    title: '#5 阿达 Ada',
    role: '序章主角 · 蓝银远征骑士',
    note: 'Stage B 油画像素定稿：蓝银板甲、标志发型与 0.69 宽二头身 1:1 承接原作辨识度',
  },
  walk_11: {
    title: '#11 国王',
    role: '彩虹城堡 / 诸国君主',
    note: 'Stage B 油画像素定稿：金冠、貂皮滚边红袍与稳重帝王轮廓，细腻明暗塑形',
  },
  walk_12: {
    title: '#12 大臣 / 村长',
    role: '王宫重臣 · 各村长老',
    note: 'Stage B 油画像素定稿：红白绶带官服与长老胡须细节清晰不糊块',
  },
  walk_13: {
    title: '#13 卫兵 / 卫兵队长',
    role: '王城守卫 · 巡逻士兵',
    note: 'Stage B 油画像素定稿：翠绿羽翼盔与金属胸甲微高光，队形站立质感立显',
  },
  walk_14: {
    title: '#14 母亲 / 妇人',
    role: '阿凯之母 · 村庄妇人',
    note: 'Stage B 油画像素定稿：温润围裙长裙与自然发丝亮部，亲和度拉满',
  },
  walk_15: {
    title: '#15 城镇居民 A（壮汉）',
    role: '紫头巾大胡子壮汉',
    note: 'Stage B 油画像素定稿：保留紫头巾、浓密胡须与敦实体型，线条利落',
  },
  walk_16: {
    title: '#16 少女 / 道具店老板',
    role: '红发宫女 · 城镇少女',
    note: 'Stage B 油画像素定稿：红发辫子与轻盈裙摆层次分明',
  },
  walk_17: {
    title: '#17 智者 / 贤者',
    role: '蓝袍持杖智者',
    note: 'Stage B 油画像素定稿：蓝袍法杖与银白长须，光影层次清晰',
  },
  walk_19: {
    title: '#19 城镇孩童',
    role: '王城与村落小孩',
    note: 'Stage B 油画像素定稿：严格保留原版娇小孩童体型比例与明快服饰配色',
  },
  walk_20: {
    title: '#20 学者 / 旅人',
    role: '蓝发青年 · 学者',
    note: 'Stage B 油画像素定稿：蓝发清爽轮廓与中世纪旅袍质感',
  },
  walk_21: {
    title: '#21 冒险者 / 村民',
    role: '橘发大叔 · 村民',
    note: 'Stage B 油画像素定稿：橘发造型与朴实棉麻服饰纹理',
  },
  walk_22: {
    title: '#22 城镇居民 B（女郎）',
    role: '紫发红衣女郎',
    note: 'Stage B 油画像素定稿：紫发与绯红衣裙高光通透、轮廓精致',
  },
  walk_23: {
    title: '#23 小白猫 / 懒猫',
    role: '彩虹镇绿眼小白猫',
    note: 'Stage B 油画像素定稿：完整保留小猫娇小体型、洁白毛色与灵动绿眼',
  },
  special_24: {
    title: '#24 武器店老板 / 地图事件',
    role: '剧情特殊精灵',
    note: 'Stage B 油画像素定稿：细像素笔触与体积法线同步更新',
  },
  special_30: {
    title: '#30 彩虹城堡徽章 / 大型雕像',
    role: '大型剧情特殊图',
    note: 'Stage B 油画像素定稿：石雕与高光层次显著提升，去毛糙糊块',
  },
  special_31: {
    title: '#31 大型 Boss / 神像',
    role: '大型剧情特殊图',
    note: 'Stage B 油画像素定稿：威严轮廓与金属/石质高光统一 NeoPixel 色调',
  },
  special_39: {
    title: '#39 特殊横条动画',
    role: '剧情演出动画帧',
    note: 'Stage B 油画像素定稿：全帧笔触统一、边缘干净',
  },
  special_41: {
    title: '#41 巨型 Boss / 飞艇',
    role: '巨型剧情特殊图',
    note: 'Stage B 油画像素定稿：中世纪机械/羽翼质感全面精细化',
  },
  special_43: {
    title: '#43 四帧竖条动画',
    role: '剧情演出动画帧',
    note: 'Stage B 油画像素定稿：4 帧色阶与轮廓连贯稳定',
  },
  special_44: {
    title: '#44 双帧特殊精灵',
    role: '剧情演出动画帧',
    note: 'Stage B 油画像素定稿：双帧动作自然清晰、亮部保真',
  },
};

const walkCharacters = [];
for (const it of hdItems) {
  if (it.category !== 'heroes' && it.category !== 'npcs') continue;
  const numId = it.id.replace(/^walk_/, '');
  const meta = CHAR_META[it.id] || {};
  const group = it.category === 'heroes' ? 'hero' : 'npc';
  let beforeUrl = meta.before || null;
  let afterUrl = meta.after || null;
  if (!beforeUrl || !afterUrl) {
    const synced = syncStageBSprite(numId);
    if (synced) {
      beforeUrl = synced.before;
      afterUrl = synced.after;
    }
  }
  const isDone = Boolean(beforeUrl && afterUrl);
  walkCharacters.push({
    id: it.id,
    group,
    status: isDone ? 'done' : 'pending',
    title: meta.title || it.name,
    role: meta.role || (group === 'hero' ? '主角' : '城镇 NPC'),
    spec: `${it.hdW}×${it.hdH} · ${it.cols}×${it.rows} 帧 · ${Math.round(it.hdW / it.cols)}×${Math.round(it.hdH / it.rows)}/帧`,
    note: meta.note || '已完成首轮 AI 高清锁格，待按 NeoPixel 规范重绘',
    cols: it.cols || 2,
    rows: it.rows || 4,
    hdW: it.hdW,
    hdH: it.hdH,
    retro: stripQuery(it.orig),
    before: beforeUrl || stripQuery(it.hd),
    after: afterUrl,
  });
}

const battleAndSpecialCharacters = [];
for (const it of hdItems) {
  if (!['hero_fighters', 'specials', 'monsters'].includes(it.category)) continue;
  const groupMap = {
    hero_fighters: 'hero_fighter',
    specials: 'special',
    monsters: 'monster',
  };
  const meta = CHAR_META[it.id] || {};
  let beforeUrl = stripQuery(it.hd);
  let afterUrl = null;
  if (it.category === 'specials') {
    const numId = it.id.replace(/^special_/, '');
    const synced = syncStageBSprite(numId);
    if (synced) {
      beforeUrl = synced.before;
      afterUrl = synced.after;
    }
  }
  const isDone = Boolean(afterUrl);
  battleAndSpecialCharacters.push({
    id: it.id,
    group: groupMap[it.category],
    status: isDone ? 'done' : 'pending',
    title: meta.title || it.name,
    role: meta.role || '',
    spec: `${it.w}×${it.h} → ${it.hdW}×${it.hdH}`,
    note: meta.note || it.note || '已完成首轮 2× 高清锁格，待后续按 NeoPixel 美术规范统一风格化',
    retro: stripQuery(it.orig),
    before: beforeUrl,
    after: afterUrl,
  });
}

// 4. Scene before/after pairs (pure scenes, separated from character-in-scene shots!)
const sceneComparisons = [
  {
    sceneId: 1003,
    code: 'SC1003',
    name: '彩虹城堡·主城与王宫',
    biome: 'town',
    tileset: 'mappic 2 + props',
    note: '荧光绿草与蓝灰塑料砖 → 橄榄苔藓草地、暖石灰岩城墙、雕木招牌与苔藓石井，主角与 NPC 瞬间跳出',
    before: 'assets/style-compare/before/sc_1003.jpg',
    after: 'assets/style-compare/after/sc_1003.jpg',
  },
  {
    sceneId: 1002,
    code: 'SC1002',
    name: '彩虹城堡·阿凯的家',
    biome: 'interior',
    tileset: 'mappic 2 + props',
    note: '亮红格与偏暗蓝影 → 暖烛火酒馆光、勃艮第酒红织锦地毯、深胡桃橡木书架与亚麻大床',
    before: 'assets/style-compare/before/sc_1002.jpg',
    after: 'assets/style-compare/after/sc_1002.jpg',
  },
  {
    sceneId: 1007,
    code: 'SC1007',
    name: '第一章·猎人切亚村（亚古太村）',
    biome: 'town',
    tileset: 'mappic 2 + props',
    note: '荧光绿篱与断层栅栏 → 连续深胡桃木栅栏、低饱和橄榄草坡与风化欧式石砌民居',
    before: 'assets/style-compare/before/sc_1007.jpg',
    after: 'assets/style-compare/after/sc_1007.jpg',
  },
  {
    sceneId: 1012,
    code: 'SC1012',
    name: '第一章·太和古城',
    biome: 'town',
    tileset: 'mappic 2 + props',
    note: '黄昏金辉洒在暖石灰岩王宫、暗金酒红御毯与雕石兽像上，呈现油画史诗城邦质感',
    before: 'assets/style-compare/before/sc_1012.jpg',
    after: 'assets/style-compare/after/sc_1012.jpg',
  },
  {
    sceneId: 1018,
    code: 'SC1018',
    name: '第一章·荒野旅店小屋',
    biome: 'interior',
    tileset: 'mappic 2 + props',
    note: '中世纪酒馆深胡桃木作、暖烛光池与修复后的完整三面高墙围合',
    before: 'assets/style-compare/before/sc_1018.jpg',
    after: 'assets/style-compare/after/sc_1018.jpg',
  },
  {
    sceneId: 1020,
    code: 'SC1020',
    name: '第一章·精灵村',
    biome: 'town',
    tileset: 'mappic 2 + props',
    note: '告别亮绿塑料林，转为深沉松针橄榄油画密林环抱、深胡桃花园木栅栏与蓝宝石湖面',
    before: 'assets/style-compare/before/sc_1020.jpg',
    after: 'assets/style-compare/after/sc_1020.jpg',
  },
  {
    sceneId: 1008,
    code: 'SC1008',
    name: '第一章·迷雾森林 1 层',
    biome: 'dungeon',
    tileset: 'mappic 3',
    note: '暖阳翠绿林间小径与深沉橄榄松针树冠截然分明（修复林路泛绿粘连），配合纵纹树干与丁达尔林间光束',
    before: 'assets/style-compare/before/sc_1008.jpg',
    after: 'assets/style-compare/after/sc_1008.jpg',
  },
  {
    sceneId: 1014,
    code: 'SC1014',
    name: '第一章·强盗高塔 1 层',
    biome: 'dungeon',
    tileset: 'mappic 3',
    note: '深暗蓝灰剖切墙顶压暗 + 提亮暖火把石砖地面 + 铁箍胡桃木宝箱，塔内路线一眼清晰',
    before: 'assets/style-compare/before/sc_1014.jpg',
    after: 'assets/style-compare/after/sc_1014.jpg',
  },
  {
    sceneId: 1024,
    code: 'SC1024',
    name: '第一章·藏宝山洞 1 层',
    biome: 'cave',
    tileset: 'mappic 3',
    note: '三档明度层级：调和浅青灰石板通路 + 雕刻岩崖立面 + 深暗剖切岩顶，迷宫动线清晰自然',
    before: 'assets/style-compare/before/sc_1024.jpg',
    after: 'assets/style-compare/after/sc_1024.jpg',
  },
  ...(hasSc1025
    ? [
        {
          sceneId: 1025,
          code: 'SC1025',
          name: '第一章·藏宝山洞 2 层（宝藏室）',
          biome: 'cave',
          tileset: 'mappic 3',
          note: '深邃剖切岩顶围墙与调和浅青灰石板走道对比分明，宝箱与冷暖双色照明层次立显',
          before: 'assets/style-compare/before/sc_1025.jpg',
          after: 'assets/style-compare/after/sc_1025.jpg',
        },
      ]
    : []),
  {
    sceneId: 1010,
    code: 'SC1010',
    name: '第一章·亚古山洞',
    biome: 'cave',
    tileset: 'mappic 3',
    note: '调和浅青灰洞穴石板路 + 深暗岩顶剖切 + 暖火把光池，复杂岔路一眼辨识不迷路',
    before: 'assets/style-compare/before/sc_1010.jpg',
    after: 'assets/style-compare/after/sc_1010.jpg',
  },
  {
    sceneId: 1011,
    code: 'SC1011',
    name: '第一章·东亚大陆（中部大地图）',
    biome: 'overworld',
    tileset: 'mappic 1',
    note: '中世纪油画深松林、3D 阿尔卑斯岩基雪峰、暖羊皮纸古道与微缩中世纪村镇',
    before: 'assets/style-compare/before/sc_1011.jpg',
    after: 'assets/style-compare/after/sc_1011.jpg',
  },
];

// 5. Character in-scene live comparisons (4 heroes + Stage B all NPCs!)
const characterScenes = [
  {
    sceneId: 2001,
    code: 'HERO·TOWN',
    name: '四主角实机入景 · 彩虹镇石板广场',
    biome: 'heroes',
    tileset: 'HD/sprite 1~4 + NeoPixel',
    note: '同倾角同 2.0 头身比实机直比：完整保留阿凯/丽莎/雷曼/艾雅标志发色与服饰配色，告别旧版毛糙糊块 → NeoPixel 1px 选择性暗描边 + 饱满像素体块 + 金属微高光与竖向接地光影',
    before: 'assets/style-compare/before/hero_town.jpg',
    after: 'assets/style-compare/after/hero_town.jpg',
  },
  {
    sceneId: 2002,
    code: 'HERO·CASTLE',
    name: '四主角实机入景 · 王宫正殿绯红御毯',
    biome: 'heroes',
    tileset: 'HD/sprite 1~4 + 国王/大臣同框',
    note: '四主角无遮挡并肩立于暖阳斜照的王宫正殿绯红御毯中央，后方国王与大臣同步换装油画像素重绘，金属微高光与清晰五官一目了然',
    before: 'assets/style-compare/before/hero_castle.jpg',
    after: 'assets/style-compare/after/hero_castle.jpg',
  },
  {
    sceneId: 2003,
    code: 'HERO·CAVE',
    name: '四主角实机入景 · 藏宝山洞暗洞火把光',
    biome: 'heroes',
    tileset: 'HD/sprite 1~4 + 体积法线',
    note: '重烘焙体积法线 + 方向受光轮廓边 + 宝石色明暗塑形，让四主角在暗洞暖火把与冷岩影中层次立显、辨识度拉满',
    before: 'assets/style-compare/before/hero_cave.jpg',
    after: 'assets/style-compare/after/hero_cave.jpg',
  },
  ...(fs.existsSync(path.join(afterDir, 'npc_town_npcs.jpg'))
    ? [
        {
          sceneId: 2004,
          code: 'NPC·TOWN',
          name: '全员实机入景 · 城镇 NPC 与小白猫',
          biome: 'heroes',
          tileset: 'HD/sprite #5/#14/#15/#16/#19/#23',
          note: '蓝银骑士阿达、母亲、紫头巾大胡子壮汉、红发宫女、顽皮小孩与绿眼小白猫：严格保留原版成人/小孩/小猫三档真实体型与鲜明服饰配色，全面升级 NeoPixel 精细像素与体积光影',
          before: 'assets/style-compare/before/npc_town_npcs.jpg',
          after: 'assets/style-compare/after/npc_town_npcs.jpg',
        },
      ]
    : []),
  ...(fs.existsSync(path.join(afterDir, 'npc_royal_npcs.jpg'))
    ? [
        {
          sceneId: 2005,
          code: 'NPC·ROYAL',
          name: '全员实机入景 · 王室重臣、卫兵与镇民',
          biome: 'heroes',
          tileset: 'HD/sprite #11/#12/#13/#17/#20/#21/#22',
          note: '国王金冠貂皮红袍、大臣红白绶带、翠绿羽翼盔卫兵、蓝袍持杖智者、蓝发青年、橘发大叔与紫发红衣女郎：1:1 承接原作辨识度与 2.0 宽二头身',
          before: 'assets/style-compare/before/npc_royal_npcs.jpg',
          after: 'assets/style-compare/after/npc_royal_npcs.jpg',
        },
      ]
    : []),
];

const tilesets = [
  {
    id: 'mappic_1',
    title: '大地图瓦片表（野外/雪山/松林/微缩城镇）',
    spec: '256×288 · 32px/格',
    before: 'assets/style-compare/before/mappic_1.png',
    after: 'assets/style-compare/after/mappic_1.png',
  },
  {
    id: 'mappic_2',
    title: '城镇/王宫/室内瓦片表（草地/城墙/地毯/家具/栅栏）',
    spec: '256×512 · 32px/格',
    before: 'assets/style-compare/before/mappic_2.png',
    after: 'assets/style-compare/after/mappic_2.png',
  },
  {
    id: 'mappic_3',
    title: '山洞/森林/高塔/古遗迹瓦片表（页岩/树干/石砖/宝箱）',
    spec: '256×256 · 32px/格',
    before: 'assets/style-compare/before/mappic_3.png',
    after: 'assets/style-compare/after/mappic_3.png',
  },
];

const heroesCompat = walkCharacters
  .filter((c) => c.status === 'done')
  .map((c) => ({
    id: c.id.replace('walk_', 'hero_'),
    title: `${c.title}（${c.role}）`,
    spec: c.spec,
    before: c.before,
    after: c.after,
  }));

const specialDoneCount = battleAndSpecialCharacters.filter((c) => c.group === 'special' && c.status === 'done').length;
const specialTotalCount = battleAndSpecialCharacters.filter((c) => c.group === 'special').length;
const walkDoneCount = walkCharacters.filter((c) => c.status === 'done').length;

const payload = {
  version: String(Math.floor(Date.now() / 1000)),
  issue: 35,
  title: 'NeoPixel 美术风格升级中心',
  summary:
    `彻底拆分为「场景对比（老版 vs 新版）」与「角色对比（老版 vs 新版）」两大独立频道：场景侧覆盖 ${sceneComparisons.length} 组最新实景（已同步 PR #32 光影大改与 PR #34 迷宫可读性优化）、${tilesets.length} 套最新核心瓦片原表与 ${propsList.length} 件场景道具（全部完工 ✅）；角色侧覆盖全员 ${walkDoneCount}/${walkCharacters.length} 位主角/NPC 实时步态+原表对照、${specialDoneCount}/${specialTotalCount} 件剧情特殊精灵、${characterScenes.length} 组最新场景同框实机入景对比以及全部战斗/怪物图鉴。`,
  stats: {
    scenesCaptured: sceneComparisons.length,
    totalGameMaps: 82,
    tilesetsDone: tilesets.length,
    tilesetsTotal: tilesets.length,
    propsDone: propsList.length,
    propsTotal: propsList.length,
    walkDone: walkDoneCount,
    walkTotal: walkCharacters.length,
    specialDone: specialDoneCount,
    specialTotal: specialTotalCount,
    heroScenesCaptured: characterScenes.length,
    battleSpecialDone: battleAndSpecialCharacters.filter((c) => c.status === 'done').length,
    battleSpecialTotal: battleAndSpecialCharacters.length,
  },
  scenes: sceneComparisons,
  tilesets,
  props: propsList,
  characterScenes,
  walkCharacters,
  battleCharacters: battleAndSpecialCharacters,
  heroes: heroesCompat,
};

const outPath = path.join(studioDir, 'data', 'style_compare.json');
fs.writeFileSync(outPath, JSON.stringify(payload, null, 2) + '\n', 'utf8');
console.log(
  `[build_style_compare] wrote ${outPath}:`,
  `scenes=${sceneComparisons.length}`,
  `tilesets=${tilesets.length}`,
  `props=${propsList.length}`,
  `heroScenes=${characterScenes.length}`,
  `walkChars=${walkCharacters.length} (done=${walkDoneCount})`,
  `specials=${specialTotalCount} (done=${specialDoneCount})`,
  `battleSpecial=${battleAndSpecialCharacters.length}`,
  `jpgSynced=${jpgStats.synced} (updated=${jpgStats.updated})`,
);
