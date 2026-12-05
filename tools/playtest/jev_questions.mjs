/**
 * Centralized TypeSafe Jev System One Question & State Builders
 *
 * Follows TypeSafe official craft rules:
 * 1. Keep all question wording, criteria, and thresholds in one auditable module.
 * 2. Judgments from Jev, decisions in code (zero arithmetic / exact lookups in Jev).
 * 3. Compact, noise-free `state` per request (no context rot).
 * 4. Speculative fan-out: evaluate gameplay decision + experience probes + visual QA in ONE parallel request.
 */

import { box, choice, noul, score } from "./jev_client.mjs";

export const THRESHOLDS = {
  LOW_CONFIDENCE_CONFUSION: 0.45,
  NOUL_PLAYER_LOST: 0.60,
  NOUL_CHOICE_AMBIGUOUS: 0.65,
  NOUL_VISUAL_GLITCH: 0.60,
  NOUL_UI_DEFECT: 0.60,
  NOUL_SHOP_BUY: 0.55,
  SCORE_HIGH_BATTLE_DANGER: 1.45,
};

export const CHAPTER1_SCENE_GRAPH = {
  1003: [1004, 1005],
  1004: [1003],
  1005: [1003, 1006],
  1006: [1005, 1007, 1008, 1010],
  1007: [1006],
  1008: [1006, 1009],
  1009: [1008],
  1010: [1006, 1011],
  1011: [1010, 1012, 1013, 1014, 1017],
  1012: [1011],
  1013: [1011],
  1014: [1011, 1015],
  1015: [1014, 1016],
  1016: [1015],
  1017: [1011, 1018, 1019, 1020, 1021, 1024],
  1018: [1017],
  1019: [1017],
  1020: [1017],
  1021: [1017, 1022],
  1022: [1021, 1023],
  1023: [1022],
  1024: [1017, 1025],
  1025: [1024],
};

export function findNextSceneHop(fromSceneId, goalSceneId, graph = CHAPTER1_SCENE_GRAPH) {
  if (!fromSceneId || !goalSceneId || fromSceneId === goalSceneId) return 0;
  const visited = new Set([fromSceneId]);
  const queue = [[fromSceneId, 0]];
  while (queue.length > 0) {
    const [cur, firstHop] = queue.shift();
    for (const nxt of graph[cur] || []) {
      if (visited.has(nxt)) continue;
      const hop = firstHop || nxt;
      if (nxt === goalSceneId) return hop;
      visited.add(nxt);
      queue.push([nxt, hop]);
    }
  }
  return 0;
}

export function resolveNearestTownScene(sceneId, memory = null) {
  if (sceneId >= 1017 && sceneId <= 1025) {
    // If SC1019 (Blanca Village) hasn't been reached yet (entrance guarded by SC1017 ambush), retreat north to Taihe City (SC1012)
    if (sceneId === 1017 && memory && !memory.visitedScenes?.has(1019)) return 1012;
    return 1019; // 布兰卡村
  }
  if (sceneId >= 1011 && sceneId <= 1016) return 1012; // 太和古城
  return 1007; // 亚古太村
}

export function resolveChapter1OptionalTask(obs, memory) {
  const sceneId = obs.scene?.id ?? 0;
  const inv = obs.inventory || [];
  const party = obs.party || [];
  const gold = obs.player?.gold ?? 0;
  const hasItem = (id, nameRe) =>
    inv.some((i) => (i.id === id || (nameRe && nameRe.test(i.name || ""))) && (i.count ?? 0) > 0);
  const hasLightningSword =
    hasItem(78, /闪电剑/) ||
    party.some((m) => Object.values(m.equips || {}).some((e) => /闪电剑/.test(e || "")));

  // Optional 1: Rainbow Castle Scholar Library (SC1004) once in SC1003 or inside SC1004
  const talked1004 = memory.getTalkedNpcs(1004);
  const scholarDone = memory.visitedScenes.has(1004) && talked1004.size >= 3;
  if (!scholarDone && (sceneId === 1003 || sceneId === 1004) && party.length >= 2) {
    return {
      goalSceneId: 1004,
      targetNpcNames: ["智者", "学者", "读书人"],
      note: "【可选支线1】探访彩虹城堡学者屋/图书馆(SC1004)并与智者、学者、读书人全部对话",
    };
  }

  // Optional 1b: Wilderness Inn (SC1018) quick visit once entering SC1017
  if (!memory.visitedScenes.has(1018) && sceneId === 1017) {
    return {
      goalSceneId: 1018,
      targetNpcNames: ["平民"],
      note: "【可选支线1b】顺路探访东亚南部荒野旅店小屋(SC1018)了解南部情报",
    };
  }

  // Optional 2: Flower Seed -> Flower -> Treasure Map 1 -> Treasure Cave (SC1024~SC1025)
  // Triggered once the party has reached southern continent (SC1017/1019/1020) and before Witch is beaten (or anytime until Lightning Sword obtained)
  const reachedSouth =
    memory.visitedScenes.has(1017) ||
    memory.visitedScenes.has(1019) ||
    memory.visitedScenes.has(1020) ||
    sceneId >= 1017;
  const treasureDone = hasLightningSword || Boolean(memory.optionalTreasureDone);
  if (reachedSouth && !treasureDone) {
    const hasSeed = hasItem(23, /花的种子/);
    const hasFlower = hasItem(24, /^鲜花$/);
    const hasMap1 = hasItem(18, /宝藏地图一/);
    const caveUnlocked = memory.visitedScenes.has(1024) || memory.visitedScenes.has(1025);

    if (sceneId === 1025) {
      const visibleNpcs = (obs.exploreTargets?.npcs || []).filter((n) => n.reachable);
      const nonExitChests = visibleNpcs.filter((n) => !/闪电剑/.test(n.name || ""));
      return {
        goalSceneId: 1025,
        targetNpcNames: nonExitChests.length > 0 ? nonExitChests.map((n) => n.name) : ["闪电剑宝箱"],
        note: "【可选支线2】先打开藏宝室其余3个宝箱（神圣果实/银甲/镜盾），最后开闪电剑宝箱离开",
      };
    }
    if (sceneId === 1024) {
      const chest1 = (obs.exploreTargets?.npcs || []).find((n) => n.reachable);
      if (chest1) {
        return {
          goalSceneId: 1024,
          targetNpcNames: [chest1.name || "青釭盔宝箱"],
          note: "【可选支线2】打开藏宝山洞1层的青釭盔宝箱，然后前往2层宝藏室(SC1025)",
        };
      }
      return {
        goalSceneId: 1025,
        targetNpcNames: [],
        note: "【可选支线2】前往藏宝山洞2层宝藏室(SC1025)",
      };
    }
    if (hasMap1 || caveUnlocked) {
      return {
        goalSceneId: 1024,
        targetNpcNames: [],
        note: "【可选支线2】携宝藏地图一前往东亚南部(SC1017)进入藏宝山洞(SC1024→SC1025)",
      };
    }
    if (hasFlower) {
      return {
        goalSceneId: 1013,
        targetNpcNames: ["少女"],
        note: "【可选支线2】带鲜花前往金雷克村(SC1013)送给少女换取宝藏地图一",
      };
    }
    if (hasSeed) {
      return {
        goalSceneId: 1012,
        targetNpcNames: ["花匠"],
        note: "【可选支线2】带花的种子前往太和古城(SC1012)找花匠种出鲜花",
      };
    }
    if (gold >= 100 && (obs.gemsOwned || []).includes("黄宝石")) {
      return {
        goalSceneId: 1019,
        targetNpcNames: ["卖花种老人"],
        note: "【可选支线2】在布兰卡村(SC1019)找卖花种老人花100G购买花的种子",
      };
    }
  }
  return null;
}

export function resolveChapter1GoalScene(obs, { needsTownPrep = false, memory = null } = {}) {
  const sceneId = obs.scene?.id ?? 0;
  if (needsTownPrep) return resolveNearestTownScene(sceneId, memory);
  const obj = obs.quest?.objective || "";
  if (obj.includes("丽莎") || obj.includes("彩虹城堡神坛") || obj.includes("返回彩虹城堡")) return 1003;
  if (obj.includes("将百灵树油带回") || obj.includes("拜访亚古太村")) return 1007;
  if (obj.includes("迷雾森林")) return 1009;
  if (obj.includes("强盗高塔") || obj.includes("扎鲁")) return 1016;
  if (obj.includes("国王印章") || obj.includes("归还太和古城") || obj.includes("太和古城")) return 1012;
  if (obj.includes("金雷克村") || obj.includes("招募战士雷曼")) return 1013;
  if (obj.includes("女巫森林") || obj.includes("击败女巫")) return 1023;
  if (obj.includes("精灵村") || obj.includes("招募精灵弓手艾亚")) return 1020;
  if (obj.includes("布兰卡村")) return 1019;
  return 0;
}

export const CHAPTER_MILESTONES = {
  1: [
    "序章：在彩虹城堡(SC1003)寻找魔法师丽莎并邀请入队，经东亚传送阵(SC1005)抵达东亚北部大地图(SC1006)",
    "第一章①：在SC1006拜访亚古太村(SC1007)与猎人切亚对话，得知需要迷雾森林(SC1008→SC1009)的百灵树油",
    "第一章②：在迷雾森林深处(SC1009)击败Boss森林守护者，取得百灵树油后原路返回SC1008→SC1006→SC1007交给切亚获得引路火把",
    "第一章③：从SC1006东南角经亚古山洞(SC1010)抵达东亚中部大地图(SC1011)，进入太和古城(SC1012)晋见国王拿书信",
    "第一章④：从SC1011前往金雷克村(SC1013)与战士雷曼对话招其入队",
    "第一章⑤：从SC1011进入强盗高塔(SC1014→SC1015→SC1016)击败Boss强盗头目扎鲁，开宝箱拿国王印章，回SC1012交还国王领取【黄宝石】",
    "第一章⑥：从SC1011南下东亚南部大地图(SC1017)，进入布兰卡村(SC1019)与村长对话得精灵徽章",
    "第一章⑦：从SC1017前往精灵村(SC1020)拜见精灵族长取得封魔瓶并迎精灵弓手艾亚入队",
    "第一章⑧：从SC1017进入女巫森林(SC1021→SC1022→SC1023)击败Boss女巫，回SC1019布兰卡村与村长及小孩对话领取【绿宝石】",
    "第一章⑨：拿齐黄宝石与绿宝石后，经SC1017→SC1011→SC1010→SC1006→SC1005返回彩虹城堡(SC1003)完成第一章归位",
  ],
};

export function hpBand(hpPct) {
  if (hpPct <= 35) return "critical";
  if (hpPct <= 70) return "worn";
  return "healthy";
}

export function mpBand(mpPct) {
  if (mpPct <= 20) return "low";
  if (mpPct <= 60) return "medium";
  return "full";
}

export function isHpHealItem(it) {
  if (!it) return false;
  if (it.isRevive || it.effectKind === "Revive" || it.targetScope === "DeadAlly") return false;
  if (typeof it.hpRestore === "number") return it.hpRestore > 0;
  const name = it.name || "";
  if (name.includes("魔法") || name.includes("MP")) return false;
  return it.effectKind !== "RestoreMp" && it.effectKind !== "HealMp";
}

export function isMpRestoreItem(it) {
  if (!it) return false;
  if (it.isRevive || it.effectKind === "Revive" || it.targetScope === "DeadAlly") return false;
  if (typeof it.mpRestore === "number") return it.mpRestore > 0 && !(it.hpRestore > 0);
  const name = it.name || "";
  return name.includes("魔法") || it.effectKind === "RestoreMp" || it.effectKind === "HealMp";
}

export function buildVisualQaQuestions(imageRef = "<game_frame>") {
  return {
    visual_glitch: noul(
      `Does the live JRPG game screenshot ${imageRef} contain an obvious rendering bug (magenta/pink missing shader blocks, unexpected solid black viewport, or broken sprite geometry)?`,
      {
        true: "Visible magenta/pink error blocks, broken black screen in gameplay, or severe corrupted rendering.",
        false: "Normal pixel-art HD-2D JRPG scene, title screen, shop, battle, or menu.",
      }
    ),
    ui_defect: noul(
      `Does the UI overlay in ${imageRef} have readability defects such as clipped Chinese text, overlapping buttons/panels, or HUD obscuring key gameplay elements?`,
      {
        true: "Text is cut off, overlapping unreadable labels, or UI blocks interactable content.",
        false: "UI layout is clean, readable, and properly aligned.",
      }
    ),
    visual_quality: score(
      `Rate the overall visual presentation and UI clarity of ${imageRef}.`,
      [
        "Broken or unreadable visual/UI defect",
        "Playable with noticeable layout or visual rough edges",
        "Clean, polished, readable HD-2D JRPG presentation",
      ]
    ),
    defect_box: box(
      `Locate the single most noticeable visual glitch, clipped text, or overlapping UI region in ${imageRef}.`
    ),
  };
}

/**
 * Build Explore-mode parallel fan-out request.
 * Returns { state, questions, candidateActions } where candidateActions maps choice key -> concrete Unity action descriptor.
 */
export function buildExploreRequest(obs, memory, { mode = "blind", chapter = 1, includeOptional = false, visualRef = null } = {}) {
  const candidateActions = {};
  const criteria = {};

  // 1. Pre-computed equipment upgrades in inventory (code did the stat comparison!)
  const bestUpgrade = (obs.inventory || []).find((it) => it.isEquipment && it.upgradeForHeroIdx >= 0 && it.upgradeStatDelta > 0);
  if (bestUpgrade) {
    const hero = obs.party?.[bestUpgrade.upgradeForHeroIdx];
    candidateActions.equip_upgrade = {
      action: "equip_item",
      index: bestUpgrade.upgradeForHeroIdx,
      id: bestUpgrade.id,
      label: `为 ${hero?.name || "队员"} 装备【${bestUpgrade.name}】(+${bestUpgrade.upgradeStatDelta})`,
    };
    criteria.equip_upgrade = `Equip stronger item "${bestUpgrade.name}" (+${bestUpgrade.upgradeStatDelta} stats) from inventory onto ${hero?.name || "party member"}.`;
  }

  // 2. Pre-computed field healing when a living party member is wounded and we have an actual HP heal consumable
  const woundedHero = (obs.party || []).find((m) => m.alive && m.hpPct <= 65);
  const healItem = (obs.inventory || []).find((it) => it.isConsumable && it.count > 0 && isHpHealItem(it));
  if (woundedHero && healItem) {
    candidateActions.heal_party = {
      action: "use_item",
      index: woundedHero.index,
      id: healItem.id,
      label: `对 ${woundedHero.name} 使用【${healItem.name}】回复生命`,
    };
    criteria.heal_party = `Heal wounded hero ${woundedHero.name} (${hpBand(woundedHero.hpPct)} HP) out of battle using HP item "${healItem.name}" (owned: ${healItem.count}).`;
  }

  const partyList = obs.party || [];
  const avgLevel = partyList.length > 0
    ? partyList.reduce((acc, m) => acc + (m.level ?? 1), 0) / partyList.length
    : 1;
  const lowestHp = Math.min(...partyList.map((m) => m.hpPct ?? 100), 100);
  const lowestMp = Math.min(...partyList.map((m) => m.mpPct ?? 100), 100);
  const gold = obs.player?.gold ?? 0;
  const hpPotionCount = (obs.inventory || [])
    .filter((it) => it.isConsumable && isHpHealItem(it))
    .reduce((acc, it) => acc + (it.count ?? 0), 0);
  const grindTarget = memory.grindTargetLevel ?? 0;
  const needsGrind = grindTarget > 0 && avgLevel < grindTarget;
  const emptyArmorSlots = partyList.reduce((acc, m) => {
    const eq = m.equips || {};
    let miss = 0;
    for (const s of ["0", "1", "2", "3"]) if (!eq[s]) miss++;
    return acc + miss;
  }, 0);
  const sceneId = obs.scene?.id ?? 0;
  const nearestTown = resolveNearestTownScene(sceneId, memory);
  const alreadyCheckedNearestTown = memory.shopCheckedGoldByScene?.has(nearestTown) ?? false;
  const bossMinLv = sceneId === 1009 ? 5 : sceneId === 1016 ? 9 : sceneId === 1023 ? 13 : 0;
  const hasUnguardedKeyChest =
    (obs.exploreTargets?.triggers || []).filter((t) => t.reachable && t.isBossTrigger).length === 0 &&
    (obs.exploreTargets?.npcs || []).some((n) => n.reachable && /百灵树油|国王印章|宝箱/.test(n.name || ""));
  const strongEnoughForBoss = hasUnguardedKeyChest || (bossMinLv > 0 && avgLevel >= bossMinLv);
  const needsGearShop = !alreadyCheckedNearestTown && !strongEnoughForBoss && gold >= 400 && emptyArmorSlots >= 2;
  const needsWealthUpgrade = !alreadyCheckedNearestTown && !strongEnoughForBoss && gold >= 1800 && hpPotionCount < 4;
  const needsPotions = !alreadyCheckedNearestTown && hpPotionCount < 3 && gold >= 50;
  const needsTownPrep =
    !strongEnoughForBoss && (
      Boolean(memory.needsTownResupply) ||
      needsGearShop ||
      needsWealthUpgrade ||
      (needsPotions && memory.defeatedBossScenes?.size > 0)
    );
  const inTownWithShops = (obs.exploreTargets?.npcs || []).some((n) => n.reachable && n.isShop);

  // 2b. Authentic JRPG wild-battle patrol grinding when underleveled for a Boss or preparing for early dungeons
  const patrol = obs.exploreTargets?.patrolTile;
  if (obs.exploreTargets?.hasEncounters && patrol && (needsGrind || (avgLevel < 3.5 && (sceneId === 1006 || sceneId === 1008)))) {
    const goalLv = needsGrind ? grindTarget : 4;
    candidateActions.patrol_grind = {
      action: "walk_to_tile",
      x: patrol.x,
      y: patrol.y,
      label: `野外巡逻遇敌练级 (当前均级 Lv.${avgLevel.toFixed(1)} → 目标 Lv.${goalLv})`,
    };
    criteria.patrol_grind = `Patrol safe encounter tiles (${patrol.distSteps} steps) to fight wild enemies, earn EXP/Gold, and level up from Lv.${avgLevel.toFixed(1)} toward Lv.${goalLv} before challenging the Boss.`;
  }

  const optionalTask = includeOptional && chapter === 1 && !needsTownPrep ? resolveChapter1OptionalTask(obs, memory) : null;

  // 3. Reachable NPCs (bounded to top 12 closest, always preserving optionalTask target NPCs)
  const talkedSet = memory.getTalkedNpcs(sceneId);
  const allReachableNpcs = (obs.exploreTargets?.npcs || []).filter((n) => n.reachable);
  const optNames = optionalTask?.targetNpcNames || [];
  const optNpcs = optNames.length > 0 ? allReachableNpcs.filter((n) => optNames.includes(n.name)) : [];
  const otherNpcs = allReachableNpcs.filter((n) => !optNpcs.includes(n));
  const npcs = [...optNpcs, ...otherNpcs].slice(0, 12);
  for (const npc of npcs) {
    const key = `npc_${npc.id}`;
    const talked = talkedSet.has(npc.id);
    const innHint = npc.isInn ? (lowestHp <= 70 || lowestMp <= 40 ? ", 旅店(队伍状态偏低，建议住宿恢复满血蓝)" : ", 旅店") : "";
    const shopHint = npc.isShop
      ? (needsGearShop || needsTownPrep || needsPotions
        ? `, 商铺(强烈建议！当前${gold}G，空装备槽${emptyArmorSlots}个，回血药${hpPotionCount}个，快买装备与生命药草/果实！)`
        : ", 商铺")
      : "";
    const optHint =
      optionalTask && optionalTask.goalSceneId === sceneId && optNames.includes(npc.name) && !talked
        ? `, ★当前优先支线目标(${optionalTask.note})`
        : hasUnguardedKeyChest && /百灵树油|国王印章|宝箱/.test(npc.name || "")
          ? `, ★当前房间必拿关键宝箱！立刻打开！`
          : "";
    const statusTag = talked ? "已对话过" : "未对话";
    candidateActions[key] = {
      action: "walk_to_npc",
      id: npc.id,
      label: `走向并与「${npc.name}」对话`,
    };
    criteria[key] = `Walk to and talk with NPC "${npc.name}" (${statusTag}${innHint}${shopHint}${optHint}, distance ${npc.distSteps} steps).`;
  }

  // 4. Reachable Portals (deduplicated by targetSceneId, picking closest reachable entrance)
  const goalSceneId = optionalTask
    ? optionalTask.goalSceneId
    : (mode === "regression" ? resolveChapter1GoalScene(obs, { needsTownPrep, memory }) : 0);
  const recommendedNextSceneId = goalSceneId > 0 ? findNextSceneHop(sceneId, goalSceneId) : 0;
  const seenTargets = new Set();
  const portals = (obs.exploreTargets?.portals || []).filter((p) => p.reachable);
  for (const p of portals) {
    if (seenTargets.has(p.targetSceneId)) continue;
    // While actively routing an explicit --include-optional sidequest detour OR retreating for town prep, keep portal choice focused on the recommended hop
    if ((optionalTask || needsTownPrep) && recommendedNextSceneId > 0 && p.targetSceneId !== recommendedNextSceneId) continue;
    seenTargets.add(p.targetSceneId);
    const key = `portal_${p.triggerIndex}`;
    const visited = memory.visitedScenes.has(p.targetSceneId);
    const visitTag = visited ? "已访问过" : "未访问新区域";
    const routeTag =
      recommendedNextSceneId > 0 && p.targetSceneId === recommendedNextSceneId
        ? `, ★推荐主线路线必经下一步(前往 SC${goalSceneId}${needsTownPrep ? " 回城买装备与药草" : ""})`
        : recommendedNextSceneId > 0
          ? ", 非当前目标方向(反方向/支路)"
          : "";
    candidateActions[key] = {
      action: "walk_to_portal",
      index: p.triggerIndex,
      targetSceneId: p.targetSceneId,
      label: `通过传送点前往「${p.targetSceneName} (SC${p.targetSceneId})」`,
    };
    criteria[key] = `Walk through portal to scene "${p.targetSceneName}" (SC${p.targetSceneId}, ${visitTag}${routeTag}, distance ${p.distSteps} steps).`;
    if (seenTargets.size >= 8) break;
  }

  // 5. Reachable non-portal story triggers (up to 4)
  const triggeredSet = memory.getTriggeredZones(sceneId);
  const triggers = (obs.exploreTargets?.triggers || []).filter((t) => t.reachable).slice(0, 4);
  for (const tz of triggers) {
    // Do NOT suicide into a Boss trigger while needing town gear/potions/levels!
    if (tz.isBossTrigger && (needsTownPrep || (memory.defeatedBossScenes?.has(sceneId) && needsGrind)) && portals.length > 0) {
      continue;
    }
    const key = `trigger_${tz.triggerIndex}`;
    const done = triggeredSet.has(tz.triggerIndex);
    const bossTag = tz.isBossTrigger
      ? (needsGrind || needsTownPrep ? `, BOSS触发点(当前装备/药草/等级不足，建议先回城整备！)` : ", BOSS/战斗触发点")
      : "";
    candidateActions[key] = {
      action: "walk_to_trigger",
      index: tz.triggerIndex,
      label: `走到事件触发点 #${tz.triggerIndex} (${tz.x},${tz.y})`,
    };
    criteria[key] = `Step onto map event trigger #${tz.triggerIndex} at (${tz.x},${tz.y}) (${done ? "已触发" : "未触发"}${bossTag}, distance ${tz.distSteps} steps).`;
  }

  const state = {
    playtestMode: mode,
    scene: `SC${sceneId} ${obs.scene?.name || ""}`,
    inGameQuestObjective: optionalTask ? optionalTask.note : (obs.quest?.objective || ""),
    inGameQuestHint: optionalTask ? optionalTask.note : (obs.quest?.hint || ""),
    mainStoryObjective: obs.quest?.objective || "",
    partyStatus: partyList.map((m) => `${m.name} Lv.${m.level} ATK:${m.atk} DEF:${m.def} HP:${hpBand(m.hpPct)} MP:${mpBand(m.mpPct)}`),
    partyAvgLevel: Number(avgLevel.toFixed(1)),
    emptyArmorSlots,
    partyLowestHpBand: hpBand(lowestHp),
    hpPotionCount,
    gold,
    preparationHint: optionalTask
      ? `ACTIVE OPTIONAL SIDEQUEST: ${optionalTask.note}`
      : needsTownPrep
        ? `IMPORTANT: Party needs town resupply (gold=${gold}G, emptyArmorSlots=${emptyArmorSlots}, hpPotions=${hpPotionCount})! Retreat to nearest town (SC1007/SC1012/SC1013/SC1019) to buy armor/weapons/HP potions & rest before fighting the Boss!`
        : needsGrind
          ? `Recently defeated by Boss — level up to Lv.${grindTarget} and stock HP potions before rematching!`
          : needsPotions
            ? `Low on HP potions (${hpPotionCount}) — consider stocking up at town item shop.`
            : "Ready to advance main story.",
    gemsOwned: obs.gemsOwned || [],
    keyItems: (obs.inventory || []).filter((i) => i.isKeyItem || i.isGem).map((i) => i.name),
    recentDialogues: (obs.recentDialogues || []).slice(-4).map((d) => `${d.speaker ? d.speaker + ": " : ""}${d.text}`),
    recentStepsSummary: memory.recentActions.slice(-4),
  };

  if (mode === "regression") {
    state.chapterMilestoneGuide = CHAPTER_MILESTONES[chapter] || CHAPTER_MILESTONES[1];
  }
  if (visualRef) {
    state.screenshot = visualRef;
  }

  const questions = {};
  if (Object.keys(criteria).length > 0) {
    questions.next_action = choice(
      "Choose the single best next exploration action for a real JRPG player trying to progress the story without repeating pointless actions.",
      criteria
    );
  }
  questions.player_confused = noul(
    "Based solely on the current scene, recent dialogues, and in-game quest objective/hint, would a first-time player feel lost or unsure where to go next?",
    {
      true: "The player lacks clear clues on where to go or all obvious options seem dead-end/repetitive.",
      false: "The player has a clear, logical next NPC, area, or objective to pursue.",
    }
  );
  questions.guidance_clarity = score(
    "How clear is the in-game guidance for the player's next step?",
    ["Confusing or unclear", "Somewhat vague", "Clear and intuitive"]
  );

  if (visualRef) {
    Object.assign(questions, buildVisualQaQuestions(visualRef));
  }

  return { state, questions, candidateActions };
}

/**
 * Build Dialogue Choice parallel fan-out request.
 */
export function buildDialogueChoiceRequest(obs, memory, { mode = "blind", visualRef = null } = {}) {
  const choices = obs.dialogue?.choices || [];
  const criteria = {};
  const candidateActions = {};

  const partyList = obs.party || [];
  const lowestHp = Math.min(...partyList.map((m) => m.hpPct ?? 100), 100);
  const lowestMp = Math.min(...partyList.map((m) => m.mpPct ?? 100), 100);
  const gold = obs.player?.gold ?? 0;

  for (const c of choices) {
    const key = `opt_${c.index}`;
    let extra = "";
    const txt = `${obs.dialogue?.text || ""} ${(obs.recentDialogues || []).slice(-2).map((d) => d.text).join(" ")}`;
    if (c.label === "是" && (txt.includes("种子") || txt.includes("离开") || txt.includes("买"))) {
      extra = " (★推荐：推进支线/获取隐藏宝藏图或离开宝藏室)";
    } else if ((c.label === "买" || c.label === "购买") && gold >= 50) {
      extra = " (★推荐：进店选购升级装备或生命药草)";
    } else if (c.label === "住宿" && (lowestHp <= 75 || lowestMp <= 45) && gold >= 20) {
      extra = " (★推荐：队伍状态偏低，住宿恢复满血满蓝)";
    }
    criteria[key] = `Select option "${c.label}"${extra}`;
    candidateActions[key] = { action: "choose", index: c.index, label: `选择「${c.label}」` };
  }

  const state = {
    scene: `SC${obs.scene?.id} ${obs.scene?.name}`,
    speaker: obs.dialogue?.speaker || "",
    promptText: obs.dialogue?.text || "",
    inGameQuestObjective: obs.quest?.objective || "",
    gold: obs.player?.gold ?? 0,
    partyHpStatus: (obs.party || []).map((m) => `${m.name}:${hpBand(m.hpPct)}`),
    recentDialogues: (obs.recentDialogues || []).slice(-3).map((d) => `${d.speaker}: ${d.text}`),
  };
  if (visualRef) state.screenshot = visualRef;

  const questions = {
    dialogue_choice: choice(
      "Choose the dialogue option a player aiming to advance the main story or use helpful town services (inn/shop when needed) should pick.",
      criteria
    ),
    choice_ambiguity: noul(
      "Are these dialogue choices confusing, poorly phrased, or unclear about their consequences?",
      {
        true: "Options are vague, truncated, or contradict the prompt.",
        false: "Options are clear and easy for a player to understand.",
      }
    ),
  };
  if (visualRef) Object.assign(questions, buildVisualQaQuestions(visualRef));

  return { state, questions, candidateActions };
}

/**
 * Build Shop decision request.
 * Code pre-filters ONLY affordable upgrades and low-stock healing consumables (zero arithmetic for Jev!).
 */
export function buildShopRequest(obs, { visualRef = null } = {}) {
  const shop = obs.shop || { mode: "buy", items: [] };
  const candidateActions = {};
  const criteria = {};

  if (shop.mode === "buy") {
    for (const it of shop.items || []) {
      if (!it.canAfford) continue;
      if (it.isEquipment && it.upgradeForHeroIdx >= 0 && it.upgradeStatDelta > 0) {
        const hero = obs.party?.[it.upgradeForHeroIdx];
        const key = `buy_${it.id}`;
        candidateActions[key] = {
          action: "shop_buy",
          id: it.id,
          autoEquipHeroIdx: it.upgradeForHeroIdx,
          label: `购买升级装备【${it.name}】(${it.price}G, 属性提升+${it.upgradeStatDelta})`,
        };
        criteria[key] = `Buy equipment "${it.name}" for ${hero?.name || "party"} (affordable, 属性提升 +${it.upgradeStatDelta} over current gear).`;
      } else if (it.isConsumable && isHpHealItem(it) && it.owned < 10) {
        const key = `buy_${it.id}`;
        candidateActions[key] = {
          action: "shop_buy",
          id: it.id,
          label: `补给回血药【${it.name}】(${it.price}G, 已有${it.owned})`,
        };
        criteria[key] = `Buy HP healing consumable "${it.name}" (+${it.hpRestore ?? 0} HP, affordable, currently own ${it.owned}/10).`;
      } else if (it.isConsumable && (it.isRevive || it.effectKind === "Revive") && it.owned < 2) {
        const key = `buy_${it.id}`;
        candidateActions[key] = {
          action: "shop_buy",
          id: it.id,
          label: `补给复活道具【${it.name}】(${it.price}G, 已有${it.owned})`,
        };
        criteria[key] = `Buy revive consumable "${it.name}" (affordable, currently own ${it.owned}/2).`;
      }
    }
  }

  candidateActions.leave_shop = { action: "shop_close", label: "离开商店" };
  criteria.leave_shop = "Leave the shop without buying anything else right now.";

  const state = {
    scene: `SC${obs.scene?.id} ${obs.scene?.name}`,
    shopMode: shop.mode,
    gold: shop.gold ?? obs.player?.gold ?? 0,
    questObjective: obs.quest?.objective || "",
    party: (obs.party || []).map((m) => `${m.name} Lv.${m.level} ATK:${m.atk} DEF:${m.def}`),
  };
  if (visualRef) state.screenshot = visualRef;

  const questions = {
    shop_pick: choice(
      "Choose whether to purchase one of the pre-vetted affordable upgrades/consumables or leave the shop.",
      criteria
    ),
  };
  if (visualRef) Object.assign(questions, buildVisualQaQuestions(visualRef));

  return { state, questions, candidateActions };
}

/**
 * Build Battle Turn parallel fan-out request.
 */
export function buildBattleRequest(obs, { visualRef = null } = {}) {
  const b = obs.battle || {};
  const candidateActions = {};
  const criteria = {};

  const aliveEnemies = (b.enemies || []).filter((e) => e.alive);
  const aliveHeroes = (b.heroes || []).filter((h) => h.alive);
  const deadHeroes = (b.heroes || []).filter((h) => !h.alive);
  const lowestHero = aliveHeroes.reduce((min, h) => (!min || h.hpPct < min.hpPct ? h : min), null);
  const activeHero = (b.heroes || []).find((h) => h.index === b.waitingHeroIdx) || aliveHeroes[0] || null;
  const isBossBattle = aliveEnemies.some((e) => e.isBoss);
  const isMage = activeHero?.actorId === 2 || (activeHero?.name || "").includes("丽莎");
  // Focus-fire target priority: in multi-enemy / Boss+adds fights, clear the lowest-HP non-boss add first to cut incoming enemy turns; otherwise focus lowest-HP enemy!
  const nonBossAdds = aliveEnemies.filter((e) => !e.isBoss);
  const focusPool = nonBossAdds.length > 0 ? nonBossAdds : aliveEnemies;
  const lowestEnemy = focusPool.reduce((min, e) => (!min || e.hp < min.hp ? e : min), null) || aliveEnemies[0];
  const healUrgent = Boolean(lowestHero && lowestHero.hpPct <= (isBossBattle ? 62 : 52));
  const needsAnyHeal = Boolean(lowestHero && lowestHero.hpPct <= (isBossBattle ? 78 : 68));

  // Classify and rank usable skills (already MP-filtered by C# bridge!)
  const allSkills = b.usableSkills || [];
  const damageSkills = allSkills
    .filter((sk) => !sk.effectKind || sk.effectKind === "Damage")
    .sort((a, c) => Math.abs(c.power ?? 0) - Math.abs(a.power ?? 0));
  const healSkills = allSkills
    .filter((sk) => sk.effectKind === "Heal")
    .sort((a, c) => Math.abs(c.power ?? 0) - Math.abs(a.power ?? 0));
  const reviveSkills = allSkills.filter((sk) => sk.effectKind === "Revive" || sk.targetScope === "DeadAlly");
  const buffSkills = allSkills.filter((sk) => (sk.effectKind || "").startsWith("Buff"));
  const hasGoodMagic = damageSkills.length > 0;

  // 1. Revive skills (only when an ally is KO)
  if (deadHeroes.length > 0) {
    for (const sk of reviveSkills.slice(0, 2)) {
      const key = `skill_${sk.id}`;
      candidateActions[key] = {
        action: "battle_skill",
        id: sk.id,
        target: deadHeroes[0].index,
        label: `施放复活魔法【${sk.name}】`,
      };
      criteria[key] = `★紧急复活！Cast revive spell "${sk.name}" (${sk.mpCost} MP) to revive KO ally ${deadHeroes[0].name}.`;
    }
  }

  // 2. Healing skills (only when at least one ally is actually hurt — never waste MP at 100% HP!)
  if (needsAnyHeal) {
    const woundedCount = aliveHeroes.filter((h) => h.hpPct <= 75).length;
    for (const sk of healSkills.slice(0, 2)) {
      const isAoeHeal = sk.targetScope === "AllAllies";
      const healAmt = Math.abs(sk.power ?? 0);
      const priorityTag =
        healUrgent
          ? (isAoeHeal && woundedCount >= 2 ? "★极高优先级全体救命！" : "★高优先级救命治疗！")
          : "治疗伤员";
      const key = `skill_${sk.id}`;
      candidateActions[key] = {
        action: "battle_skill",
        id: sk.id,
        target: lowestHero.index,
        label: `施放治疗魔法【${sk.name}】`,
      };
      criteria[key] = `${priorityTag} Cast heal spell "${sk.name}" (+${healAmt} HP, ${isAoeHeal ? "全体回复" : `单体回复 ${lowestHero.name}`}, ${sk.mpCost} MP).`;
    }
  }

  // 3. Offensive magic skills (pick top 3 by power so strong spells like 二级火焰/一级雷电/一级爆炸/一级风暴 are always visible!)
  const bestSingleDmg = damageSkills.find((sk) => sk.targetScope !== "AllEnemies");
  const bestAoeDmg = damageSkills.find((sk) => sk.targetScope === "AllEnemies");
  const pickedDamageSkills = [];
  for (const sk of [bestSingleDmg, bestAoeDmg, ...damageSkills]) {
    if (!sk || pickedDamageSkills.some((x) => x.id === sk.id)) continue;
    pickedDamageSkills.push(sk);
    if (pickedDamageSkills.length >= 3) break;
  }
  for (const sk of pickedDamageSkills) {
    const isAoe = sk.targetScope === "AllEnemies";
    const pwr = Math.abs(sk.power ?? 0);
    const recommendTag =
      isAoe && aliveEnemies.length >= 2
        ? "★强烈推荐全体AOE魔法！清场效率极高！"
        : isBossBattle
          ? "★Boss战强力输出魔法(无视物理高防，伤害远高于普攻)！"
          : isMage
            ? "★法师主力输出魔法(伤害远高于低攻普攻)！"
            : "高威力伤害技能";
    const key = `skill_${sk.id}`;
    candidateActions[key] = {
      action: "battle_skill",
      id: sk.id,
      target: lowestEnemy?.index ?? 0,
      label: `施放魔法【${sk.name}】`,
    };
    criteria[key] = `${recommendTag} Cast "${sk.name}" (威力 ${pwr}, ${isAoe ? `攻击全体 ${aliveEnemies.length} 名敌人` : `单体攻击 ${lowestEnemy?.name || "目标"}`}, 耗蓝 ${sk.mpCost} MP).`;
  }

  // 4. Buff skills (BuffAtk / BuffDef in Boss fights or early turns)
  if (isBossBattle && (b.turn ?? 1) <= 3) {
    const strongestPhysical = (obs.party || []).reduce(
      (best, m) => (m.alive && (!best || (m.atk ?? 0) > (best.atk ?? 0)) ? m : best),
      null
    );
    for (const sk of buffSkills.slice(0, 2)) {
      const targetIdx = sk.effectKind === "BuffAtk"
        ? (strongestPhysical?.index ?? b.waitingHeroIdx)
        : (lowestHero?.index ?? b.waitingHeroIdx);
      const key = `skill_${sk.id}`;
      candidateActions[key] = {
        action: "battle_skill",
        id: sk.id,
        target: targetIdx,
        label: `施放增益魔法【${sk.name}】`,
      };
      criteria[key] = `★Boss战增益！Cast buff "${sk.name}" (${sk.effectKind}, ${sk.targetScope}, ${sk.mpCost} MP) to strengthen the party.`;
    }
  }

  // 5. Usable battle consumables (strictly match HP heal vs MP restore vs Revive!)
  const activeMpPct = activeHero?.mpPct ?? 100;
  for (const it of (b.usableItems || []).slice(0, 6)) {
    const isRevive = it.isRevive || it.effectKind === "Revive" || it.targetScope === "DeadAlly";
    if (isRevive) {
      if (deadHeroes.length === 0) continue;
      const key = `item_${it.id}`;
      candidateActions[key] = { action: "battle_item", id: it.id, target: deadHeroes[0].index, label: `使用复活道具【${it.name}】` };
      criteria[key] = `★紧急复活！Revive fallen ally ${deadHeroes[0].name} using "${it.name}" (remaining: ${it.count}).`;
    } else if (isHpHealItem(it)) {
      if (!needsAnyHeal) continue;
      const urgentTag = healUrgent ? "★紧急回血！" : "回复生命";
      const key = `item_${it.id}`;
      candidateActions[key] = { action: "battle_item", id: it.id, target: lowestHero.index, label: `使用回血药【${it.name}】` };
      criteria[key] = `${urgentTag} Heal HP of ${lowestHero.name} (HP ${hpBand(lowestHero.hpPct)}) using HP item "${it.name}" (+${it.hpRestore ?? 0} HP, remaining: ${it.count}).`;
    } else if (isMpRestoreItem(it)) {
      const casterLowMp = activeMpPct <= 25 && (isBossBattle || !hasGoodMagic);
      if (!casterLowMp) continue;
      const key = `item_${it.id}`;
      candidateActions[key] = { action: "battle_item", id: it.id, target: activeHero?.index ?? b.waitingHeroIdx, label: `使用回蓝药【${it.name}】` };
      criteria[key] = `★补蓝继续放魔法！Restore MP of ${activeHero?.name || "caster"} (MP low) using "${it.name}" (remaining: ${it.count}).`;
    }
  }

  // 6. Basic physical attacks on alive enemies (explicitly tag #1 focus-fire target!)
  for (const e of aliveEnemies.slice(0, 4)) {
    const key = `attack_${e.index}`;
    const isFocusTarget = lowestEnemy && e.index === lowestEnemy.index && aliveEnemies.length > 1;
    const focusTag = isFocusTarget ? "★优先集火目标(血量最低，先收掉减少敌方出手次数！) " : "";
    const attackHint =
      isMage && hasGoodMagic
        ? "（注意：法师物理普攻极弱，有MP时应优先放魔法！）"
        : isBossBattle && hasGoodMagic && activeMpPct >= 40
          ? "（Boss防御较高，MP充足时优先放魔法技能或保命！）"
          : "";
    candidateActions[key] = {
      action: "battle_attack",
      target: e.index,
      label: `普通攻击「${e.name}」`,
    };
    criteria[key] = `${focusTag}Basic physical attack on enemy "${e.name}" (${e.isBoss ? "BOSS, " : ""}HP ${e.hp}/${e.maxHp}, ${hpBand(e.hpPct)})${attackHint}.`;
  }

  if (b.canRun && !isBossBattle) {
    candidateActions.run = { action: "battle_run", label: "撤离战斗" };
    criteria.run = "Attempt to flee this non-boss battle (use only if party is in severe danger).";
  }

  const state = {
    turn: b.turn ?? 1,
    activeHero: b.waitingHeroName || "",
    activeHeroRole: isMage ? "Mage(优先强力魔法输出)" : "Fighter/Support(可用技能/治疗/普攻)",
    activeHeroMpPct: activeMpPct,
    isBossBattle,
    partyLowestHpBand: hpBand(lowestHero?.hpPct ?? 0),
    heroes: (b.heroes || []).map((h) => `${h.name}: ${h.alive ? `HP ${h.hp}/${h.maxHp}(${hpBand(h.hpPct)}), MP ${h.mp}/${h.maxMp}(${mpBand(h.mpPct)})` : "KO"}`),
    enemies: aliveEnemies.map((e) => `${e.name}${e.isBoss ? "(BOSS)" : ""}: HP ${e.hp}/${e.maxHp}(${hpBand(e.hpPct)})`),
  };
  if (visualRef) state.screenshot = visualRef;

  const questions = {
    battle_action: choice(
      "Select the smartest tactical JRPG action for the active hero: (1) Immediately revive KO allies or heal any ally under 55% HP; (2) Mages (丽莎) and casters with MP should strongly prefer high-power offensive/AOE magic skills over weak physical attacks, especially in Boss fights or vs 2+ enemies; (3) Use Buff skills early in Boss fights and MP potions if a caster runs low on MP in a Boss fight; (4) Reserve basic physical attacks mainly for physical warriors (雷曼) or conserving MP against weak single mobs.",
      criteria
    ),
    battle_danger: score(
      "How dangerous is the current battle state for the player party?",
      ["Safe / in control", "Moderate pressure", "Critical risk of defeat"]
    ),
  };
  if (visualRef) Object.assign(questions, buildVisualQaQuestions(visualRef));

  return { state, questions, candidateActions };
}
