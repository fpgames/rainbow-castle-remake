/* Exact 1:1 Rainbow Castle 1 combat & level-up growth math (l.java, j.java, ac.java, t.java) */
(function (global) {
  'use strict';

  function expNeeded(lv) {
    let n3 = 10;
    let n4 = 0;
    for (let i = 1; i <= lv; i++) {
      n4 = n3;
      n3 = Math.floor(((n3 + 20) * 13) / 10);
    }
    return n3 - n4;
  }

  function simulateHeroAtLevel(heroProp, targetLv, learnTable) {
    let lv = heroProp.level || 1;
    const cls = heroProp.class_id || 1;
    let hp = heroProp.max_hp || 20;
    let mp = heroProp.max_mp || 0;
    let atk = heroProp.atk || 10;
    let def = heroProp.def || 10;
    let spd = heroProp.spd || 10;

    const skills = new Set(heroProp.skills_or_ai || []);
    const table = (learnTable && learnTable[String(cls)]) || [];
    for (const [reqLv, sid] of table) {
      if (reqLv <= lv) skills.add(sid);
    }

    const goal = Math.max(lv, Math.min(28, targetLv));
    while (lv < goal) {
      lv++;
      if (cls === 1) {
        hp = Math.floor(((hp + 3) * 11) / 10);
        mp = Math.floor((hp * 3) / 10) + 2;
        atk = Math.floor(((atk + 3) * 104) / 100);
        def = Math.floor((atk * 6) / 10) + 3;
        spd = Math.floor((atk * 55) / 100) + 1;
      } else if (cls === 2) {
        hp = Math.floor(((hp + 3) * 108) / 100);
        mp = Math.floor((hp * 110) / 100) + 2;
        atk = Math.floor(((atk + 2) * 104) / 100);
        def = Math.floor((atk * 65) / 100) + 3;
        spd = Math.floor((atk * 90) / 100) + 1;
      } else if (cls === 3) {
        hp = Math.floor(((hp + 3) * 11) / 10);
        atk = Math.floor(((atk + 3) * 104) / 100);
        def = Math.floor((atk * 6) / 10) + 3;
        spd = Math.floor((atk * 40) / 100) + 1;
      } else if (cls === 4) {
        hp = Math.floor(((hp + 3) * 11) / 10);
        mp = Math.floor((hp * 5) / 10) + 2;
        atk = Math.floor(((atk + 3) * 104) / 100);
        def = Math.floor((atk * 6) / 10) + 3;
        spd = Math.floor((atk * 55) / 100) + 1;
      }
      for (const [reqLv, sid] of table) {
        if (reqLv === lv) skills.add(sid);
      }
    }

    return {
      lv,
      nextExp: lv < 28 ? expNeeded(lv) : 0,
      hp,
      mp,
      atk,
      def,
      spd,
      skills: Array.from(skills),
    };
  }

  function applyEquipment(baseStats, equips) {
    // Mirror l.java stat matrix: ((base + flat) * pct) / 100
    const flat = { 2: 0, 4: 0, 6: 0, 7: 0, 8: 0 };
    const pct = { 2: 100, 4: 100, 6: 100, 7: 100, 8: 100 };
    for (const eq of equips) {
      if (!eq || !eq.equip_mods) continue;
      for (const m of eq.equip_mods) {
        if (m.slot_mode === 2) {
          pct[m.stat_idx] = (pct[m.stat_idx] || 100) + m.value;
        } else {
          flat[m.stat_idx] = (flat[m.stat_idx] || 0) + m.value;
        }
      }
    }
    return {
      hp: Math.floor(((baseStats.hp + flat[2]) * pct[2]) / 100),
      mp: Math.floor(((baseStats.mp + flat[4]) * pct[4]) / 100),
      atk: Math.floor(((baseStats.atk + flat[6]) * pct[6]) / 100),
      def: Math.floor(((baseStats.def + flat[7]) * pct[7]) / 100),
      spd: Math.floor(((baseStats.spd + flat[8]) * pct[8]) / 100),
    };
  }

  function calcPhysDamage(atk, def, critMult) {
    const raw = Math.floor(((atk - def) * 13 * critMult) / 10);
    return Math.max(1, raw);
  }

  function calcMagicDamage(power, targetDef) {
    const raw = Math.abs(power) - Math.floor(targetDef / 10);
    return Math.max(1, raw);
  }

  global.RCBattleSim = {
    expNeeded,
    simulateHeroAtLevel,
    applyEquipment,
    calcPhysDamage,
    calcMagicDamage,
  };
})(window);
