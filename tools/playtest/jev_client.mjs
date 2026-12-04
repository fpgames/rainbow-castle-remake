/**
 * Native TypeSafe AI System One (Jev) Client
 * Matches https://api.typesafe.ai/openapi.json (POST /v1/systemone, GET /v1/models)
 *
 * Features:
 * - Zero external npm dependencies (uses Node 24 native fetch, FormData, Blob)
 * - Typed question builders: choice(), noul(), score(), box()
 * - Automatic multipart/form-data upload + `TypeSafe-Danger-Zone-Images: true` header for images/box
 * - Automatic retry with exponential backoff + Retry-After header handling on 429 / 5xx
 * - Accurate input-token billing telemetry ($0.042 / 1M input tokens; output tokens free)
 * - Deterministic MockJevClient for offline CI / dry-run verification without an API key
 */

import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";

export const DEFAULT_BASE_URL = "https://api.typesafe.ai";
export const DEFAULT_MODEL = "jev-latest";
export const INPUT_PRICE_PER_MILLION_USD = 0.042;
export const KEYS_CONSOLE_URL = "https://console.typesafe.ai/keys";

function parseDotEnvKey(filePath, keyName) {
  if (!fs.existsSync(filePath)) return "";
  const lines = fs.readFileSync(filePath, "utf8").split(/\r?\n/);
  for (const raw of lines) {
    const line = raw.trim();
    if (!line || line.startsWith("#")) continue;
    const eq = line.indexOf("=");
    if (eq <= 0) continue;
    const k = line.slice(0, eq).trim().replace(/^export\s+/, "");
    if (k !== keyName) continue;
    let v = line.slice(eq + 1).trim();
    if ((v.startsWith('"') && v.endsWith('"')) || (v.startsWith("'") && v.endsWith("'"))) {
      v = v.slice(1, -1);
    }
    if (v) return v;
  }
  return "";
}

/**
 * Resolve TYPESAFE_API_KEY without ever printing/exposing its value:
 * 1. Explicit option or current process.env.TYPESAFE_API_KEY
 * 2. Local gitignored `.env.local` or `.env` in repoRoot
 * 3. On Windows (`win32`), fallback to User/Machine registry env vars so keys set via
 *    System Settings or `setx` work immediately without restarting existing shells.
 */
export function resolveTypeSafeApiKey({ explicitKey = "", repoRoot = process.cwd(), checkWindowsRegistry = true } = {}) {
  if (explicitKey && String(explicitKey).trim()) {
    return { apiKey: String(explicitKey).trim(), source: "explicit" };
  }
  if (process.env.TYPESAFE_API_KEY && process.env.TYPESAFE_API_KEY.trim()) {
    return { apiKey: process.env.TYPESAFE_API_KEY.trim(), source: "process.env" };
  }
  for (const fname of [".env.local", ".env"]) {
    const val = parseDotEnvKey(path.join(repoRoot, fname), "TYPESAFE_API_KEY");
    if (val) return { apiKey: val, source: fname };
  }
  if (checkWindowsRegistry && process.platform === "win32") {
    try {
      const ps = [
        '-NoProfile',
        '-Command',
        '$v = [Environment]::GetEnvironmentVariable("TYPESAFE_API_KEY","User"); if (-not $v) { $v = [Environment]::GetEnvironmentVariable("TYPESAFE_API_KEY","Machine") }; if ($v) { [Console]::Out.Write($v) }',
      ];
      const val = execFileSync("powershell.exe", ps, { encoding: "utf8", timeout: 5000, stdio: ["ignore", "pipe", "ignore"] }).trim();
      if (val) return { apiKey: val, source: "windows-registry-env" };
    } catch {
      // Ignore PowerShell unavailable
    }
  }
  return { apiKey: "", source: "none" };
}

export function getMissingApiKeyGuide() {
  return {
    envVar: "TYPESAFE_API_KEY",
    consoleUrl: KEYS_CONSOLE_URL,
    methods: {
      windows: 'setx TYPESAFE_API_KEY "<你的密钥>"',
      macosLinux: 'export TYPESAFE_API_KEY="<你的密钥>"',
      dotEnvLocal: '在仓库根目录新建 .env.local（已 gitignore），写入：TYPESAFE_API_KEY=<你的密钥>',
    },
    offlineFallback: "node tools/playtest/run_jev_playtest.mjs --provider mock --scope smoke --start title --max-steps 20",
  };
}

export function noul(instructions, criteria = undefined) {
  const q = { type: "noul", instructions };
  if (criteria !== undefined && criteria !== null) q.criteria = criteria;
  return q;
}

export function choice(instructions, criteria) {
  return { type: "choice", instructions, criteria };
}

export function score(instructions, criteria) {
  return { type: "score", instructions, criteria };
}

export function box(instructions) {
  return { type: "box", instructions };
}

export function imageAssetFromFile(filePath) {
  const ext = path.extname(filePath).toLowerCase();
  const format = ext === ".jpg" || ext === ".jpeg" ? "jpeg" : "png";
  const mime = format === "jpeg" ? "image/jpeg" : "image/png";
  const buffer = fs.readFileSync(filePath);
  return { type: "image", format, mime, buffer, filePath };
}

export function estimateCostUsd(inputTokens) {
  return (Number(inputTokens || 0) / 1_000_000) * INPUT_PRICE_PER_MILLION_USD;
}

function hasBoxQuestion(questions) {
  return Object.values(questions || {}).some((q) => q && q.type === "box");
}

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

export class TypeSafeJevClient {
  constructor(options = {}) {
    const resolved = resolveTypeSafeApiKey({
      explicitKey: options.apiKey,
      repoRoot: options.repoRoot ?? process.cwd(),
      checkWindowsRegistry: options.checkWindowsRegistry ?? true,
    });
    this.apiKey = resolved.apiKey;
    this.apiKeySource = resolved.source;
    this.baseUrl = (options.baseUrl ?? process.env.TYPESAFE_BASE_URL ?? DEFAULT_BASE_URL).replace(/\/+$/, "");
    this.model = options.model ?? process.env.TYPESAFE_MODEL ?? DEFAULT_MODEL;
    this.maxRetries = options.maxRetries ?? 3;
    this.timeoutMs = options.timeoutMs ?? 30_000;
    this.fetchImpl = options.fetch ?? globalThis.fetch;
    this.stats = {
      requests: 0,
      inputTokens: 0,
      outputTokens: 0,
      totalLatencyMs: 0,
      estimatedCostUsd: 0,
    };
  }

  get isLive() {
    return true;
  }

  async listModels() {
    if (!this.apiKey) throw new Error("Missing TYPESAFE_API_KEY");
    const res = await this.fetchImpl(`${this.baseUrl}/v1/models`, {
      method: "GET",
      headers: { Authorization: `Bearer ${this.apiKey}` },
    });
    if (!res.ok) {
      throw new Error(`TypeSafe GET /v1/models failed (${res.status}): ${await res.text()}`);
    }
    return res.json();
  }

  /**
   * Call POST /v1/systemone
   * @param {object} params
   * @param {string|object|Array} params.state
   * @param {Record<string, object>} params.questions
   * @param {Record<string, {type:"image", format:"png"|"jpeg", mime?:string, buffer?:Buffer, data_base64?:string}>} [params.assets]
   * @param {string} [params.model]
   * @param {boolean} [params.longContext]
   */
  async systemOne({ state, questions, assets = null, model = undefined, longContext = false }) {
    if (!this.apiKey) {
      throw new Error("TYPESAFE_API_KEY is not set. Export TYPESAFE_API_KEY or run with --provider mock.");
    }
    if (!questions || Object.keys(questions).length === 0) {
      throw new Error("systemOne requires at least one question.");
    }

    const useImages = (assets && Object.keys(assets).length > 0) || hasBoxQuestion(questions);
    const chosenModel = model ?? this.model;
    const url = `${this.baseUrl}/v1/systemone`;

    const headers = {
      Authorization: `Bearer ${this.apiKey}`,
    };
    if (useImages) headers["TypeSafe-Danger-Zone-Images"] = "true";
    if (longContext) headers["TypeSafe-Danger-Zone-Long-Context"] = "true";

    const buildBody = () => {
      if (assets && Object.keys(assets).length > 0) {
        const useMultipart = Object.values(assets).some((a) => a && a.buffer);
        if (useMultipart) {
          const form = new FormData();
          const assetRefs = {};
          const imageParts = [];
          let idx = 0;
          for (const [placeholder, asset] of Object.entries(assets)) {
            const partName = `img_${idx++}`;
            assetRefs[placeholder] = { type: "image", part: partName };
            const mime = asset.mime || (asset.format === "jpeg" || asset.format === "jpg" ? "image/jpeg" : "image/png");
            const ext = mime === "image/jpeg" ? "jpg" : "png";
            const bytes = asset.buffer ? asset.buffer : Buffer.from(asset.data_base64, "base64");
            imageParts.push({ partName, blob: new Blob([bytes], { type: mime }), filename: `${partName}.${ext}` });
          }
          const reqObj = { model: chosenModel, state, questions, assets: assetRefs };
          // OpenAPI spec requires `request` as the FIRST multipart field
          form.append("request", new Blob([JSON.stringify(reqObj)], { type: "application/json" }), "request.json");
          for (const p of imageParts) {
            form.append(p.partName, p.blob, p.filename);
          }
          return { body: form, contentType: null };
        }
        // Pure base64 JSON fallback
        const jsonAssets = {};
        for (const [placeholder, asset] of Object.entries(assets)) {
          jsonAssets[placeholder] = {
            type: "image",
            format: asset.format || "png",
            data_base64: asset.data_base64,
          };
        }
        return {
          body: JSON.stringify({ model: chosenModel, state, questions, assets: jsonAssets }),
          contentType: "application/json",
        };
      }
      return {
        body: JSON.stringify({ model: chosenModel, state, questions }),
        contentType: "application/json",
      };
    };

    let lastErr = null;
    for (let attempt = 0; attempt <= this.maxRetries; attempt++) {
      const t0 = Date.now();
      const { body, contentType } = buildBody();
      const reqHeaders = contentType ? { ...headers, "Content-Type": contentType } : { ...headers };
      const controller = new AbortController();
      const timer = setTimeout(() => controller.abort(), this.timeoutMs);

      try {
        const res = await this.fetchImpl(url, {
          method: "POST",
          headers: reqHeaders,
          body,
          signal: controller.signal,
        });
        clearTimeout(timer);

        if (res.ok) {
          const data = await res.json();
          const elapsed = Date.now() - t0;
          const inTok = data?.usage?.input_tokens ?? 0;
          const outTok = data?.usage?.output_tokens ?? 0;
          this.stats.requests += 1;
          this.stats.inputTokens += inTok;
          this.stats.outputTokens += outTok;
          this.stats.totalLatencyMs += elapsed;
          this.stats.estimatedCostUsd += estimateCostUsd(inTok);
          return { ...data, latencyMs: elapsed };
        }

        const errText = await res.text();
        const retryable = res.status === 429 || res.status >= 500;
        if (!retryable || attempt === this.maxRetries) {
          throw new Error(`TypeSafe /v1/systemone failed (HTTP ${res.status}): ${errText}`);
        }
        const retryAfterSec = Number(res.headers?.get?.("retry-after") || 0);
        const backoffMs = retryAfterSec > 0 ? retryAfterSec * 1000 : Math.min(8000, 400 * (2 ** attempt));
        await sleep(backoffMs);
      } catch (err) {
        clearTimeout(timer);
        lastErr = err;
        if (attempt === this.maxRetries || (err.message && err.message.includes("HTTP 400"))) {
          throw err;
        }
        await sleep(Math.min(5000, 350 * (2 ** attempt)));
      }
    }
    throw lastErr;
  }
}

/**
 * Schema-exact offline Mock Jev client for deterministic dry-runs & CI without TYPESAFE_API_KEY.
 * Returns valid SystemOneResponse objects (choice / noul / score / box + probabilities + confidence).
 */
export class MockJevClient {
  constructor(options = {}) {
    this.model = options.model ?? "jev-mock-1.14.0";
    this.stats = {
      requests: 0,
      inputTokens: 0,
      outputTokens: 0,
      totalLatencyMs: 0,
      estimatedCostUsd: 0,
    };
  }

  get isLive() {
    return false;
  }

  async systemOne({ state, questions }) {
    const t0 = Date.now();
    const answers = {};
    const stateStr = typeof state === "string" ? state : JSON.stringify(state ?? {});
    const approxTokens = Math.max(40, Math.ceil(stateStr.length / 3.2));

    for (const [qName, q] of Object.entries(questions || {})) {
      if (q.type === "choice") {
        answers[qName] = this._mockChoice(qName, q, state);
      } else if (q.type === "noul") {
        answers[qName] = this._mockNoul(qName, q, state);
      } else if (q.type === "score") {
        answers[qName] = this._mockScore(qName, q, state);
      } else if (q.type === "box") {
        answers[qName] = {
          type: "box",
          box: { top: 0.1, bottom: 0.3, left: 0.1, right: 0.3 },
          confidence: 0.72,
        };
      }
    }

    const latencyMs = Math.max(2, Date.now() - t0);
    this.stats.requests += 1;
    this.stats.inputTokens += approxTokens;
    this.stats.outputTokens += Object.keys(answers).length * 4;
    this.stats.totalLatencyMs += latencyMs;

    return {
      model: this.model,
      answers,
      usage: {
        input_tokens: approxTokens,
        output_tokens: Object.keys(answers).length * 4,
      },
      latencyMs,
    };
  }

  _mockChoice(qName, q, state) {
    const keys = Object.keys(q.criteria || {});
    if (keys.length === 0) {
      return { type: "choice", choice: "", confidence: 0, probabilities: {} };
    }

    let picked = keys[0];
    let confidence = 0.84;

    if (qName === "next_action") {
      // Prioritize: equip_upgrade -> heal_party -> unvisited story NPC -> unvisited portal -> any other
      const entries = Object.entries(q.criteria);
      const findBy = (pred) => entries.find(([k, desc]) => pred(k, String(desc || "")));
      const hit =
        findBy((k) => k === "equip_upgrade") ||
        findBy((k) => k === "heal_party") ||
        findBy((k, d) => k.startsWith("npc_") && d.includes("未对话") && (d.includes("国王") || d.includes("丽莎") || d.includes("切亚") || d.includes("雷曼") || d.includes("村长"))) ||
        findBy((k, d) => k.startsWith("npc_") && d.includes("未对话")) ||
        findBy((k, d) => k.startsWith("portal_") && d.includes("未访问")) ||
        findBy((k, d) => k.startsWith("trigger_") && d.includes("未触发")) ||
        findBy((k) => k.startsWith("portal_")) ||
        entries[0];
      picked = hit[0];
      confidence = keys.length === 1 ? 0.94 : (String(hit[1]).includes("未对话") || String(hit[1]).includes("未访问") ? 0.82 : 0.48);
    } else if (qName === "battle_action") {
      const entries = Object.entries(q.criteria);
      const lowHp = state?.partyLowestHpBand === "critical";
      const healPick = lowHp && entries.find(([k, d]) => (k.startsWith("item_") || k.startsWith("skill_")) && (String(d).includes("恢复") || String(d).includes("Heal") || String(d).includes("治疗")));
      const dmgSkill = entries.find(([k, d]) => k.startsWith("skill_") && (String(d).includes("Damage") || String(d).includes("攻击") || String(d).includes("斩") || String(d).includes("火")));
      const atkPick = entries.find(([k]) => k.startsWith("attack_"));
      const hit = healPick || dmgSkill || atkPick || entries[0];
      picked = hit[0];
      confidence = 0.86;
    } else if (qName === "shop_pick") {
      const entries = Object.entries(q.criteria);
      const upg = entries.find(([k, d]) => k.startsWith("buy_") && String(d).includes("属性提升"));
      const pot = entries.find(([k, d]) => k.startsWith("buy_") && String(d).includes("恢复"));
      const hit = upg || pot || entries.find(([k]) => k === "leave_shop") || entries[0];
      picked = hit[0];
      confidence = 0.85;
    } else if (qName === "dialogue_choice") {
      const entries = Object.entries(q.criteria);
      // Prefer affirmative / buy / accept choices in JRPGs
      const yes = entries.find(([, d]) => /是|好|买|接受|同意|进入|休息|出发|当然/.test(String(d)));
      picked = (yes || entries[0])[0];
      confidence = yes ? 0.86 : 0.62;
    }

    const probs = {};
    const rest = keys.length > 1 ? (1 - confidence) / (keys.length - 1) : 0;
    for (const k of keys) {
      probs[k] = Number((k === picked ? confidence : rest).toFixed(4));
    }
    return { type: "choice", choice: picked, confidence, probabilities: probs };
  }

  _mockNoul(qName) {
    if (qName === "visual_glitch" || qName === "ui_defect" || qName === "player_confused" || qName === "choice_ambiguity") {
      return { type: "noul", noul: 0.08 };
    }
    return { type: "noul", noul: 0.82 };
  }

  _mockScore(qName, q) {
    const levels = q.criteria || ["0", "1", "2"];
    const legend = {};
    const probs = {};
    const topIdx = levels.length - 1;
    const isDanger = qName === "battle_danger";
    const favIdx = isDanger ? 0 : topIdx;
    for (let i = 0; i < levels.length; i++) {
      legend[String(i)] = levels[i];
      probs[String(i)] = i === favIdx ? 0.86 : Number((0.14 / Math.max(1, levels.length - 1)).toFixed(4));
    }
    const expScore = Object.entries(probs).reduce((acc, [k, p]) => acc + Number(k) * p, 0);
    return {
      type: "score",
      score: Number(expScore.toFixed(2)),
      confidence: 0.84,
      legend,
      probabilities: probs,
    };
  }
}
