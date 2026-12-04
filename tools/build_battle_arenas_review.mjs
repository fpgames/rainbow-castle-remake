#!/usr/bin/env node
/**
 * Sync all 4 HD-2D Battle Arenas (original 2006 bgId = 1, 2, 3, 6) into
 * 彩虹城堡重制工坊 (artifacts/rainbow-castle-studio):
 *   - assets/battle-arenas/ (4 original 2006 bgs + 4 live Unity 6 3D shots + 15 HD-2D textures)
 *   - data/battle_arenas.json (metadata, lighting swatches, exact scenes.json coverage)
 */
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const ROOT = path.resolve(__dirname, '..');

const STUDIO_DIR = path.join(ROOT, 'artifacts', 'rainbow-castle-studio');
const ASSETS_OUT = path.join(STUDIO_DIR, 'assets', 'battle-arenas');
const DATA_OUT = path.join(STUDIO_DIR, 'data', 'battle_arenas.json');

const PACK_DIR = path.join(ROOT, 'unity', 'Assets', 'StreamingAssets', 'ContentPacks', 'rc1');
const RESOURCES_DIR = path.join(ROOT, 'unity', 'Assets', 'Resources');
const ORIG_EFFECT_DIR = path.join(ROOT, 'extracted', 'raw', 'effect');
const VERIFY_SHOT_DIR = path.join(ROOT, 'project-hub', 'screenshots', 'issue19_verify');

function ensureDir(dir) {
  fs.mkdirSync(dir, { recursive: true });
}

function readPngInfo(filePath) {
  const buf = fs.readFileSync(filePath);
  const sig = buf.subarray(0, 8);
  const isPng = sig[0] === 0x89 && sig[1] === 0x50 && sig[2] === 0x4e && sig[3] === 0x47;
  if (!isPng || buf.length < 26) {
    return { width: 0, height: 0, colorType: null, bytes: buf.length };
  }
  const width = buf.readUInt32BE(16);
  const height = buf.readUInt32BE(20);
  const colorType = buf[25];
  return { width, height, colorType, bytes: buf.length };
}

function copyAsset(srcAbs, destRelName, buildVer, allowKeepExisting = false) {
  const destAbs = path.join(ASSETS_OUT, destRelName);
  if (fs.existsSync(srcAbs)) {
    ensureDir(path.dirname(destAbs));
    fs.copyFileSync(srcAbs, destAbs);
  } else if (!allowKeepExisting || !fs.existsSync(destAbs)) {
    throw new Error(`Missing battle arena asset: ${srcAbs}`);
  }
  const info = readPngInfo(destAbs);
  return {
    path: `assets/battle-arenas/${destRelName}?v=${buildVer}`,
    width: info.width,
    height: info.height,
    bytes: info.bytes,
    hasAlpha: info.colorType === 6 || info.colorType === 4,
  };
}

function rgbArrayToHex(arr) {
  if (!Array.isArray(arr) || arr.length < 3) return '#888888';
  const toByte = (v) => Math.max(0, Math.min(255, Math.round(Number(v) * 255)));
  return (
    '#' +
    [arr[0], arr[1], arr[2]]
      .map((v) => toByte(v).toString(16).padStart(2, '0'))
      .join('')
  );
}

const ARENA_SPECS = [
  {
    id: 1,
    code: 'bg_1',
    themeKey: 'MeadowField',
    subtitle: '阳光草地 · 林地野道 · 远山蓝天',
    accentColor: '#34c77b',
    liveFile: 'arena_1_meadow.png',
    originalNote: '2006 原版 effect/1.png（176×40）：蓝天白云、左侧青翠树林、右侧浅紫远山与明快草原。',
    dioramaHighlights: [
      '林荫深绿高清像素草坪 + 44%~54% 明度林间土路战道（告别刺眼荧光绿，让血条与技能特效跃然屏上）',
      '原木牧场矮栅栏 + 6 棵错落手绘阳光橡树 + 后景灌木自然过渡至像素化远山森林天幕',
      '全单位脚下平贴深色接地阴影 + 魔法/必杀动态舞台聚光压暗（Battle Dim）',
    ],
    textures: [
      { role: 'floor', label: '草地地表', resourcePath: 'BattleArt/MeadowField/arena_floor_meadow', alphaCutout: false },
      { role: 'sky', label: '远山林地天幕', resourcePath: 'BattleArt/MeadowField/arena_sky_meadow', alphaCutout: false },
      { role: 'prop', label: '3D 手绘阳光橡树', resourcePath: 'BattleArt/MeadowField/arena_prop_meadow_tree', alphaCutout: true },
    ],
  },
  {
    id: 2,
    code: 'bg_2',
    themeKey: 'CavernDepths',
    subtitle: '地下岩窟 · 悬垂钟乳 · 幽蓝晶簇',
    accentColor: '#38bdf8',
    liveFile: 'arena_2_cavern.png',
    originalNote: '2006 原版 effect/2.png（176×40）：幽暗地下溶洞、嶙峋钟乳岩壁与冷蓝微光深窟。',
    dioramaHighlights: [
      '裂纹灰岩溶洞地坪 + 前后景层次岩台与双侧天然石柱（清理顶边穿帮几何块，保留有机手绘钟乳穹顶）',
      '4 组青蓝荧光水晶簇（平衡外扩站位与柔光强度，不抢左排怪物与菜单重心）',
      '冷调地下幽光 + 角色暖色补光 + 技能施放全舞台联动压暗',
    ],
    textures: [
      { role: 'floor', label: '溶洞裂岩地表', resourcePath: 'BattleArt/CavernDepths/arena_floor_cavern', alphaCutout: false },
      { role: 'wall', label: '层状洞窟岩壁', resourcePath: 'BattleArt/CavernDepths/arena_rock_cavern', alphaCutout: false },
      { role: 'sky', label: '钟乳溶洞天幕', resourcePath: 'BattleArt/CavernDepths/arena_sky_cavern', alphaCutout: false },
      { role: 'prop', label: '3D 荧光晶簇立牌', resourcePath: 'BattleArt/CavernDepths/arena_prop_crystal', alphaCutout: true },
    ],
  },
  {
    id: 3,
    code: 'bg_3',
    themeKey: 'CastleCourtyard',
    subtitle: '彩虹古堡 · 高塔露台 · 暮色火盆',
    accentColor: '#f59e0b',
    liveFile: 'arena_3_castle.png',
    originalNote: '2006 原版 effect/3.png（176×40）：古堡与各章魔塔内部石砖回廊，全作覆盖最广（23 遇敌场景）。',
    dioramaHighlights: [
      '皇家暖砂岩石砖高塔露台 + 深绛红丝绒金边红毯（彻底解决红血条与火系大招同色融化问题）',
      '4 根古典石柱 + 修复白块 Bug 后的 4 座熊熊燃烧 3D 石火盆与平衡暖光',
      '暮色紫金霞光天幕 + 魔法/奥义全舞台与天幕同步压暗聚光',
    ],
    textures: [
      { role: 'floor', label: '古堡石砖地表', resourcePath: 'BattleArt/CastleCourtyard/arena_floor_castle', alphaCutout: false },
      { role: 'wall', label: '砂岩城墙石柱', resourcePath: 'BattleArt/CastleCourtyard/arena_wall_castle', alphaCutout: false },
      { role: 'sky', label: '暮色古堡天幕', resourcePath: 'BattleArt/CastleCourtyard/arena_sky_twilight', alphaCutout: false },
      { role: 'prop', label: '3D 圣焰石火盆', resourcePath: 'BattleArt/CastleCourtyard/arena_prop_brazier', alphaCutout: true },
    ],
  },
  {
    id: 6,
    code: 'bg_6',
    themeKey: 'AncientTemple',
    subtitle: '白色大理石 · 希腊柱廊 · 圣坛遗迹',
    accentColor: '#a78bfa',
    liveFile: 'arena_6_temple.png',
    originalNote: '2006 原版 effect/6.png（176×40）：晴朗湛蓝天空、洁白古希腊神殿柱廊与断柱遗迹，专用于七彩祭坛与核心 Boss 战。',
    dioramaHighlights: [
      '月白青岩高清像素圣殿地砖（45%~56% 托戏明度）+ 皇家青金石镶金七彩天球圣印，白/金/冰系特效与血条清晰锐利',
      '与古堡同源的手绘像素雕石柱廊 + 云海悬浮神殿天幕（彻底消除写实油画跳戏感，回归童话奇幻圣坛）',
      '4 座白大理石镶金圣火铜鼎 + 角色接地影 + 技能演出全舞台瞬时压暗聚光',
    ],
    textures: [
      { role: 'floor', label: '大理石金纹地表', resourcePath: 'BattleArt/AncientTemple/arena_floor_temple', alphaCutout: false },
      { role: 'wall', label: '古典柱廊檐壁', resourcePath: 'BattleArt/AncientTemple/arena_marble_temple', alphaCutout: false },
      { role: 'sky', label: '晴空神殿天幕', resourcePath: 'BattleArt/AncientTemple/arena_sky_temple', alphaCutout: false },
      { role: 'prop', label: '3D 圣殿金火鼎', resourcePath: 'BattleArt/AncientTemple/arena_prop_temple_brazier', alphaCutout: true },
    ],
  },
];

export function buildBattleArenasReview() {
  if (!fs.existsSync(STUDIO_DIR)) {
    console.warn(`Studio dir not found: ${STUDIO_DIR}`);
    return null;
  }

  const buildVer = Date.now().toString(36);
  ensureDir(ASSETS_OUT);
  ensureDir(path.dirname(DATA_OUT));

  const battleConfig = JSON.parse(fs.readFileSync(path.join(PACK_DIR, 'battle_config.json'), 'utf8'));
  const scenesRaw = JSON.parse(fs.readFileSync(path.join(PACK_DIR, 'scenes.json'), 'utf8'));
  const actorsRaw = JSON.parse(fs.readFileSync(path.join(PACK_DIR, 'actors.json'), 'utf8'));

  const scenes = Array.isArray(scenesRaw) ? scenesRaw : scenesRaw.scenes || [];
  const actors = Array.isArray(actorsRaw) ? actorsRaw : actorsRaw.actors || [];
  const actorMap = new Map(actors.map((a) => [Number(a.id), a]));
  const cfgArenaMap = new Map((battleConfig.arenas || []).map((a) => [Number(a.id), a]));

  // Extract 100% real encounter scenes & scripted fights from untouched scenes.json
  const encByBg = new Map();
  const fightsByBg = new Map();

  function scanFightCmds(cmds, scene, source) {
    if (!Array.isArray(cmds)) return;
    for (const cmd of cmds) {
      if (!Array.isArray(cmd) || cmd[0] !== 'fight') continue;
      const canRun = cmd[1] === '1';
      const loseGo = cmd[2] === '1';
      const bgId = parseInt(cmd[3], 10);
      const count = parseInt(cmd[4], 10) || 0;
      const enemyIds = [];
      for (let i = 0; i < count && 5 + i < cmd.length; i++) {
        const eid = parseInt(cmd[5 + i], 10);
        if (!Number.isNaN(eid)) enemyIds.push(eid);
      }
      const uniqueEnemies = [...new Set(enemyIds)].map((eid) => {
        const act = actorMap.get(eid);
        return {
          id: eid,
          name: act?.name || `敌人#${eid}`,
          isBoss: Boolean(act?.isBoss),
        };
      });
      if (!fightsByBg.has(bgId)) fightsByBg.set(bgId, []);
      fightsByBg.get(bgId).push({
        sceneId: scene.id,
        sceneName: scene.name,
        source,
        canRun,
        loseGo,
        enemyCount: count,
        enemies: uniqueEnemies,
      });
    }
  }

  for (const s of scenes) {
    const bg = s?.encounterTable?.defaultBgEffectId;
    if (typeof bg === 'number' && bg > 0) {
      if (!encByBg.has(bg)) encByBg.set(bg, []);
      encByBg.get(bg).push({
        id: s.id,
        name: s.name,
        enemyTypes: (s.encounterTable.entries || []).length,
      });
    }
    scanFightCmds(s.enterCommands, s, '进场剧情');
    for (const z of s.triggerZones || []) scanFightCmds(z.commands, s, '触发事件');
    for (const n of s.npcs || []) scanFightCmds(n.interactCommands, s, `NPC:${n.name || n.id}`);
  }

  let totalTextures = 0;
  let totalEncounterScenes = 0;
  let totalScriptedFights = 0;

  const arenas = ARENA_SPECS.map((spec) => {
    const cfg = cfgArenaMap.get(spec.id);
    if (!cfg) {
      throw new Error(`Arena id=${spec.id} missing in battle_config.json`);
    }

    const orig = copyAsset(
      path.join(ORIG_EFFECT_DIR, `${spec.id}.png`),
      `orig_${spec.id}.png`,
      buildVer
    );
    const live = copyAsset(
      path.join(VERIFY_SHOT_DIR, spec.liveFile),
      `live_${spec.id}.png`,
      buildVer,
      true
    );

    const textures = spec.textures.map((t) => {
      const srcPng = path.join(RESOURCES_DIR, `${t.resourcePath}.png`);
      const fileBase = path.basename(srcPng);
      const copied = copyAsset(srcPng, `${spec.themeKey}/${fileBase}`, buildVer);
      totalTextures++;
      return {
        role: t.role,
        label: t.label,
        resourcePath: t.resourcePath,
        alphaCutout: t.alphaCutout,
        ...copied,
      };
    });

    const encounterScenes = (encByBg.get(spec.id) || []).sort((a, b) => a.id - b.id);
    const scriptedFights = (fightsByBg.get(spec.id) || []).sort((a, b) => a.sceneId - b.sceneId);
    totalEncounterScenes += encounterScenes.length;
    totalScriptedFights += scriptedFights.length;

    return {
      id: spec.id,
      code: spec.code,
      name: cfg.name,
      subtitle: spec.subtitle,
      themeKey: spec.themeKey,
      accentColor: spec.accentColor,
      originalRef: `extracted/raw/effect/${spec.id}.png`,
      originalNote: spec.originalNote,
      dioramaHighlights: spec.dioramaHighlights,
      verifyCommand: `UNITY_PROJECT_PATH=./unity unity command rc preview_battle_arena --id ${spec.id}`,
      orig,
      live,
      textures,
      lighting: {
        stoneTint: { rgb: cfg.stoneTint, hex: rgbArrayToHex(cfg.stoneTint), label: '建筑材质染色' },
        ambientSky: { rgb: cfg.ambientSky, hex: rgbArrayToHex(cfg.ambientSky), label: '天空环境光' },
        ambientEquator: { rgb: cfg.ambientEquator, hex: rgbArrayToHex(cfg.ambientEquator), label: '赤道反弹光' },
        ambientGround: { rgb: cfg.ambientGround, hex: rgbArrayToHex(cfg.ambientGround), label: '地面暗部光' },
        sunColor: { rgb: cfg.sunColor, hex: rgbArrayToHex(cfg.sunColor), label: '主光方向色' },
        skyTint: { rgb: cfg.skyTint, hex: rgbArrayToHex(cfg.skyTint), label: '天幕色调' },
      },
      encounterScenes,
      scriptedFights,
    };
  });

  const payload = {
    generatedAt: new Date().toISOString(),
    buildVer,
    summary: {
      arenaCount: arenas.length,
      totalTextures,
      totalEncounterScenes,
      totalScriptedFights,
      scenesConfigUntouched: true,
    },
    arenas,
  };

  fs.writeFileSync(DATA_OUT, JSON.stringify(payload, null, 2), 'utf8');
  console.log(
    `Synced Battle Arenas Studio data -> ${DATA_OUT} (${arenas.length} arenas, ${totalTextures} textures, ${totalEncounterScenes} encounter maps, ${totalScriptedFights} scripted fights, ver=${buildVer})`
  );
  return payload;
}

if (process.argv[1] && path.resolve(process.argv[1]) === __filename) {
  buildBattleArenasReview();
}
