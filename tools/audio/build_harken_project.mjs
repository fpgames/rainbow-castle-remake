#!/usr/bin/env node
/**
 * Builds the official Harken Studio 0.10.0 audio project (audio/RainbowCastleAudio/RainbowCastleAudio.hsp)
 * and compiles Vorbis Harken Packs into unity/Assets/StreamingAssets/Audio/GeneratedPacks/.
 */
import fs from "fs";
import path from "path";
import { execFileSync } from "child_process";

const HARKEN_CLI = "C:\\Program Files\\HarkenSound\\HarkenStudio\\Versions\\0.10.0-stable-windows-x64\\HarkenStudioCLI.exe";
const ROOT = process.cwd();
const PROJ_DIR = path.join(ROOT, "audio", "RainbowCastleAudio");
const PROJ_FILE = path.join(PROJ_DIR, "RainbowCastleAudio.hsp");
const WAV_DIR = path.join(ROOT, "audio", "raw_wav");
const PACK_OUT_DIR = path.join(ROOT, "unity", "Assets", "StreamingAssets", "Audio", "GeneratedPacks");

function runCli(args) {
  const out = execFileSync(HARKEN_CLI, args, {
    encoding: "utf8",
    maxBuffer: 50 * 1024 * 1024,
  });
  // Parse last JSON line (CLI sometimes prints progress lines before final JSON)
  const lines = out.trim().split(/\r?\n/);
  for (let i = lines.length - 1; i >= 0; i--) {
    const line = lines[i].trim();
    if (line.startsWith("{") && line.endsWith("}")) {
      const parsed = JSON.parse(line);
      if (parsed.status === "error") {
        throw new Error(`HarkenStudioCLI error: ${JSON.stringify(parsed)}`);
      }
      return parsed;
    }
  }
  throw new Error(`Unexpected HarkenStudioCLI output:\n${out}`);
}

const BGM_IDS = [0, 1, 2, 3, 4, 5, 7, 8, 10, 11, 12, 13, 15, 16, 17, 18, 20, 21, 22, 23, 24];
const NON_LOOP_BGM = new Set([3]); // 3.mid = Battle Victory Fanfare (one-shot)

const SFX_MAP = [
  { wav: "sfx_ui_cursor", action: "Play_SFX_UI_Cursor", bus: "UI" },
  { wav: "sfx_ui_confirm", action: "Play_SFX_UI_Confirm", bus: "UI" },
  { wav: "sfx_ui_cancel", action: "Play_SFX_UI_Cancel", bus: "UI" },
  { wav: "sfx_dialog_blip", action: "Play_SFX_Dialog_Blip", bus: "UI" },
  { wav: "sfx_shop_coin", action: "Play_SFX_Shop_Coin", bus: "UI" },
  { wav: "sfx_equip_clink", action: "Play_SFX_Equip_Clink", bus: "UI" },
  { wav: "sfx_save_chime", action: "Play_SFX_Save_Chime", bus: "UI" },
  { wav: "sfx_footstep", action: "Play_SFX_Footstep", bus: "SFX" },
  { wav: "sfx_chest_open", action: "Play_SFX_Chest_Open", bus: "SFX" },
  { wav: "sfx_portal_warp", action: "Play_SFX_Portal_Warp", bus: "SFX" },
  { wav: "sfx_level_up", action: "Play_SFX_Level_Up", bus: "SFX" },
  { wav: "sfx_revive_awaken", action: "Play_SFX_Revive_Awaken", bus: "SFX" },
  { wav: "sfx_battle_encounter", action: "Play_SFX_Battle_Encounter", bus: "SFX" },
  { wav: "sfx_battle_slash", action: "Play_SFX_Battle_Slash", bus: "SFX" },
  { wav: "sfx_battle_crit", action: "Play_SFX_Battle_Crit", bus: "SFX" },
  { wav: "sfx_battle_hit", action: "Play_SFX_Battle_Hit", bus: "SFX" },
  { wav: "sfx_magic_fire", action: "Play_SFX_Magic_Fire", bus: "SFX" },
  { wav: "sfx_magic_wind", action: "Play_SFX_Magic_Wind", bus: "SFX" },
  { wav: "sfx_magic_thunder", action: "Play_SFX_Magic_Thunder", bus: "SFX" },
  { wav: "sfx_magic_explode", action: "Play_SFX_Magic_Explode", bus: "SFX" },
  { wav: "sfx_magic_heal", action: "Play_SFX_Magic_Heal", bus: "SFX" },
  { wav: "sfx_sky_waterfall", action: "Play_SFX_Sky_Waterfall", bus: "SFX", optional: true },
];

const REBUILD_PACKS_ONLY = process.argv.includes("--rebuild-packs");

if (REBUILD_PACKS_ONLY) {
  if (!fs.existsSync(PROJ_FILE)) {
    throw new Error(`Missing existing Harken project: ${PROJ_FILE}`);
  }
  const cacheDir = path.join(PROJ_DIR, ".cache");
  if (fs.existsSync(cacheDir)) {
    fs.rmSync(cacheDir, { recursive: true, force: true });
    console.log("[1/4] Cleared stale Harken .cache/ to force clean re-encode.");
  }

  // Register any newly added BGM or SFX tracks in-place while preserving all existing Bus GUIDs!
  const existingItems = runCli(["exec", "list_items", "--project", PROJ_FILE, "--json"]).result.items;
  const existingSounds = new Set(existingItems.filter((it) => it.type === "Sound").map((it) => it.name));
  const missingBgmIds = BGM_IDS.filter((id) => !existingSounds.has(`bgm_${id}`));
  const missingSfx = SFX_MAP.filter((s) => {
    if (existingSounds.has(s.wav)) return false;
    const rawWav = path.join(WAV_DIR, `${s.wav}.wav`);
    if (!fs.existsSync(rawWav)) {
      if (s.optional) return false;
      throw new Error(`Missing WAV for new SFX: ${rawWav}`);
    }
    return true;
  });

  if (missingBgmIds.length > 0 || missingSfx.length > 0) {
    const addBatch = [];
    for (const id of missingBgmIds) {
      const soundName = `bgm_${id}`;
      const actionName = `Play_BGM_${id}`;
      const rawWav = path.join(WAV_DIR, `${soundName}.wav`);
      const projAudioSrc = path.join(PROJ_DIR, "AudioSources", `${soundName}.wav`);
      if (!fs.existsSync(rawWav)) throw new Error(`Missing WAV for new track: ${rawWav}`);
      if (fs.existsSync(projAudioSrc)) fs.unlinkSync(projAudioSrc);
      addBatch.push({ cmd: "import_audio", args: { path: rawWav } });
      if (!NON_LOOP_BGM.has(id)) {
        addBatch.push({
          cmd: "set_item_property",
          args: { path: `Layers/${soundName}`, property: "loopCount", value: 0 },
        });
      }
      addBatch.push({ cmd: "create_action", args: { name: actionName } });
      addBatch.push({
        cmd: "set_item_property",
        args: {
          path: `Actions/${actionName}`,
          property: "steps",
          value: [{ type: "Play", targetName: soundName }],
        },
      });
    }
    for (const sfx of missingSfx) {
      const rawWav = path.join(WAV_DIR, `${sfx.wav}.wav`);
      const projAudioSrc = path.join(PROJ_DIR, "AudioSources", `${sfx.wav}.wav`);
      if (fs.existsSync(projAudioSrc)) fs.unlinkSync(projAudioSrc);
      addBatch.push({ cmd: "import_audio", args: { path: rawWav } });
      addBatch.push({ cmd: "create_action", args: { name: sfx.action } });
      addBatch.push({
        cmd: "set_item_property",
        args: {
          path: `Actions/${sfx.action}`,
          property: "steps",
          value: [{ type: "Play", targetName: sfx.wav }],
        },
      });
    }
    const tmpAdd = path.join(ROOT, "audio", "_harken_add.json");
    fs.writeFileSync(tmpAdd, JSON.stringify(addBatch, null, 2));
    console.log(
      `[2/4] Registering ${missingBgmIds.length} new BGM + ${missingSfx.length} new SFX in-place (${[
        ...missingBgmIds.map((i) => "bgm_" + i),
        ...missingSfx.map((s) => s.wav),
      ].join(", ")})...`
    );
    runCli(["run", "--project", PROJ_FILE, "--input", tmpAdd, "--save", "--json"]);
    fs.unlinkSync(tmpAdd);

    // Route newly added sounds to their preserved BGM / SFX / UI bus GUIDs
    const updatedItems = runCli(["exec", "list_items", "--project", PROJ_FILE, "--json"]).result.items;
    const buses = runCli(["exec", "list_buses", "--project", PROJ_FILE, "--json"]).result.buses;
    const busByName = Object.fromEntries(buses.map((b) => [b.name, b.bus_id]));
    const routeBatch = [];
    for (const id of missingBgmIds) {
      const it = updatedItems.find((x) => x.type === "Sound" && x.name === `bgm_${id}`);
      if (it && busByName.BGM) {
        routeBatch.push({
          cmd: "set_field_group_field",
          args: { definition_guid: it.runtime_stable_id, group: "output", scope: "Shared", field: "outputBusRef", value: busByName.BGM },
        });
      }
    }
    for (const sfx of missingSfx) {
      const it = updatedItems.find((x) => x.type === "Sound" && x.name === sfx.wav);
      const busGuid = busByName[sfx.bus];
      if (it && busGuid) {
        routeBatch.push({
          cmd: "set_field_group_field",
          args: { definition_guid: it.runtime_stable_id, group: "output", scope: "Shared", field: "outputBusRef", value: busGuid },
        });
      }
    }
    if (routeBatch.length > 0) {
      const tmpRoute = path.join(ROOT, "audio", "_harken_route_add.json");
      fs.writeFileSync(tmpRoute, JSON.stringify(routeBatch, null, 2));
      runCli(["run", "--project", PROJ_FILE, "--input", tmpRoute, "--save", "--json"]);
      fs.unlinkSync(tmpRoute);
      console.log(`  Routed ${routeBatch.length} new sounds to preserved Harken bus GUIDs.`);
    }
  }

  const targets = runCli(["list-targets", "--project", PROJ_FILE, "--json"]).result;
  const winPlat = targets.platforms.find((p) => p.basePlatform === "Windows");
  const macPlat = targets.platforms.find((p) => p.basePlatform === "macOS");
  const androidPlat = targets.platforms.find((p) => p.basePlatform === "Android");
  const iosPlat = targets.platforms.find((p) => p.basePlatform === "iOS");
  console.log(`[3/4] Preserving existing Harken Bus GUIDs; building 4-platform Vorbis Packs into ${PACK_OUT_DIR}...`);
  fs.mkdirSync(PACK_OUT_DIR, { recursive: true });
  const buildRes = runCli([
    "build",
    "--project", PROJ_FILE,
    "--all",
    "--platform-id", winPlat.id,
    "--platform-id", macPlat.id,
    "--platform-id", androidPlat.id,
    "--platform-id", iosPlat.id,
    "--self-clean", "on",
    "--output", PACK_OUT_DIR,
    "--json",
  ]);
  console.log("[4/4] In-place Pack Build Summary:");
  for (const p of buildRes.result.platforms) {
    const totalBytes = p.records.reduce((s, r) => s + (r.file_size || 0), 0);
    console.log(`  Platform=${p.platform_name}: ${p.built_pack_count} packs built, ${(totalBytes / (1024 * 1024)).toFixed(2)} MB total, success=${p.success}`);
  }
  process.exit(0);
}

// 1. Re-init clean Harken Studio project
if (fs.existsSync(PROJ_DIR)) {
  fs.rmSync(PROJ_DIR, { recursive: true, force: true });
}
fs.mkdirSync(path.dirname(PROJ_DIR), { recursive: true });
console.log("[1/5] Initializing Harken Studio project...");
runCli(["init", PROJ_DIR, "--json"]);

// 2. Discover platforms & initial items
const targets = runCli(["list-targets", "--project", PROJ_FILE, "--json"]).result;
const winPlat = targets.platforms.find((p) => p.basePlatform === "Windows");
const macPlat = targets.platforms.find((p) => p.basePlatform === "macOS");
const androidPlat = targets.platforms.find((p) => p.basePlatform === "Android");
const iosPlat = targets.platforms.find((p) => p.basePlatform === "iOS");
console.log(`  Platforms: Windows=${winPlat.id}, macOS=${macPlat.id}, Android=${androidPlat.id}, iOS=${iosPlat.id}`);

// 3. Prepare asset manifest (BGM_IDS / NON_LOOP_BGM / SFX_MAP declared above)

// Batch 1: Set Vorbis default conversion, create buses, import all WAVs, set loop counts, create & bind Actions
const batch1 = [
  { cmd: "set_default_conversion", args: { platform_id: winPlat.id, conversion: "Medium Quality" } },
  { cmd: "set_default_conversion", args: { platform_id: macPlat.id, conversion: "Medium Quality" } },
  { cmd: "set_default_conversion", args: { platform_id: androidPlat.id, conversion: "Medium Quality" } },
  { cmd: "set_default_conversion", args: { platform_id: iosPlat.id, conversion: "Medium Quality" } },
  { cmd: "create_bus", args: { name: "BGM" } },
  { cmd: "create_bus", args: { name: "SFX" } },
  { cmd: "create_bus", args: { name: "UI" } },
  { cmd: "set_bus_volume_db", args: { bus_name: "BGM", db: -2.2 } },
  { cmd: "set_bus_volume_db", args: { bus_name: "SFX", db: 0.0 } },
  { cmd: "set_bus_volume_db", args: { bus_name: "UI", db: -1.5 } },
];

for (const id of BGM_IDS) {
  const soundName = `bgm_${id}`;
  const actionName = `Play_BGM_${id}`;
  const wavPath = path.join(WAV_DIR, `${soundName}.wav`);
  if (!fs.existsSync(wavPath)) throw new Error(`Missing WAV: ${wavPath}`);
  batch1.push({ cmd: "import_audio", args: { path: wavPath } });
  if (!NON_LOOP_BGM.has(id)) {
    batch1.push({
      cmd: "set_item_property",
      args: { path: `Layers/${soundName}`, property: "loopCount", value: 0 },
    });
  }
  batch1.push({ cmd: "create_action", args: { name: actionName } });
  batch1.push({
    cmd: "set_item_property",
    args: {
      path: `Actions/${actionName}`,
      property: "steps",
      value: [{ type: "Play", targetName: soundName }],
    },
  });
}

const activeSfx = [];
for (const sfx of SFX_MAP) {
  const wavPath = path.join(WAV_DIR, `${sfx.wav}.wav`);
  if (!fs.existsSync(wavPath)) {
    if (sfx.optional) continue;
    throw new Error(`Missing WAV: ${wavPath}`);
  }
  activeSfx.push(sfx);
  batch1.push({ cmd: "import_audio", args: { path: wavPath } });
  batch1.push({ cmd: "create_action", args: { name: sfx.action } });
  batch1.push({
    cmd: "set_item_property",
    args: {
      path: `Actions/${sfx.action}`,
      property: "steps",
      value: [{ type: "Play", targetName: sfx.wav }],
    },
  });
}

const totalSounds = BGM_IDS.length + activeSfx.length;
const tmpBatch1 = path.join(ROOT, "audio", "_harken_batch1.json");
fs.writeFileSync(tmpBatch1, JSON.stringify(batch1, null, 2));
console.log(`[2/5] Running Harken batch 1 (${batch1.length} commands: 3 buses + ${totalSounds} sounds + ${totalSounds} actions)...`);
runCli(["run", "--project", PROJ_FILE, "--input", tmpBatch1, "--save", "--json"]);
fs.unlinkSync(tmpBatch1);

// 4. Route each Sound's outputBusRef to BGM / SFX / UI bus
const items = runCli(["exec", "list_items", "--project", PROJ_FILE, "--json"]).result.items;
const buses = runCli(["exec", "list_buses", "--project", PROJ_FILE, "--json"]).result.buses;
const busGuid = {};
const soundGuid = {};
for (const b of buses) busGuid[b.name] = b.bus_id;
for (const it of items) {
  if (it.type === "Sound") soundGuid[it.name] = it.runtime_stable_id;
}
console.log("  Buses:", busGuid);

const batch2 = [];
for (const id of BGM_IDS) {
  const g = soundGuid[`bgm_${id}`];
  if (g && busGuid["BGM"]) {
    batch2.push({
      cmd: "set_field_group_field",
      args: { definition_guid: g, group: "output", scope: "Shared", field: "outputBusRef", value: busGuid["BGM"] },
    });
  }
}
for (const sfx of activeSfx) {
  const g = soundGuid[sfx.wav];
  const bg = busGuid[sfx.bus];
  if (g && bg) {
    batch2.push({
      cmd: "set_field_group_field",
      args: { definition_guid: g, group: "output", scope: "Shared", field: "outputBusRef", value: bg },
    });
  }
}

const tmpBatch2 = path.join(ROOT, "audio", "_harken_batch2.json");
fs.writeFileSync(tmpBatch2, JSON.stringify(batch2, null, 2));
console.log(`[3/5] Routing ${totalSounds} sounds to BGM / SFX / UI buses (${batch2.length} commands)...`);
try {
  runCli(["run", "--project", PROJ_FILE, "--input", tmpBatch2, "--save", "--json"]);
} catch (err) {
  console.warn("  Note: set_field_group_mode/field warning:", err.message.slice(0, 300));
} finally {
  if (fs.existsSync(tmpBatch2)) fs.unlinkSync(tmpBatch2);
}

// 5. Build Harken Packs for Windows and macOS
console.log(`[4/5] Building Harken Packs into ${PACK_OUT_DIR}...`);
fs.mkdirSync(PACK_OUT_DIR, { recursive: true });
const buildRes = runCli([
  "build",
  "--project", PROJ_FILE,
  "--all",
  "--platform-id", winPlat.id,
  "--platform-id", macPlat.id,
  "--platform-id", androidPlat.id,
  "--platform-id", iosPlat.id,
  "--self-clean", "on",
  "--output", PACK_OUT_DIR,
  "--json",
]);

console.log("[5/5] Build Summary:");
for (const p of buildRes.result.platforms) {
  const totalBytes = p.records.reduce((s, r) => s + (r.file_size || 0), 0);
  console.log(`  Platform=${p.platform_name}: ${p.built_pack_count} packs built, ${(totalBytes / (1024 * 1024)).toFixed(2)} MB total, success=${p.success}`);
}
