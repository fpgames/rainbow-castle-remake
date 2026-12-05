#!/usr/bin/env node
/**
 * Rainbow Castle Remake Studio — Standalone Desktop Window Launcher
 *
 * Ensures the local Open Artifact daemon is running (even when Cindy is closed),
 * resolves the live local URL for the Rainbow Castle Studio artifact, and opens it
 * in a clean standalone app window (Chrome/Edge --app mode with its own window profile).
 */

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execFileSync, spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

function resolveArtifactId() {
  const manifestPath = path.resolve(__dirname, '..', '..', 'artifacts', 'rainbow-castle-studio', '.artifact.json');
  try {
    const parsed = JSON.parse(fs.readFileSync(manifestPath, 'utf8'));
    if (parsed && typeof parsed.id === 'string' && parsed.id.trim()) {
      return parsed.id.trim();
    }
  } catch {}
  return 'art_0mx49zuqp0a3f998af7a6f6e0';
}

const ARTIFACT_ID = resolveArtifactId();
const LOG_PATH = path.join(__dirname, 'last-launch.log');
const DRY_RUN = process.argv.includes('--dry-run');
const PREFER_EDGE = process.argv.includes('--edge');

function logLine(msg) {
  const line = `[${new Date().toISOString()}] ${msg}`;
  try {
    fs.appendFileSync(LOG_PATH, line + '\n', 'utf8');
  } catch {}
  if (DRY_RUN) console.log(line);
}

function showWindowsError(message) {
  if (DRY_RUN) {
    console.error(message);
    return;
  }
  try {
    const safe = String(message).replace(/'/g, "''").slice(0, 600);
    execFileSync(
      'powershell.exe',
      [
        '-NoProfile',
        '-WindowStyle',
        'Hidden',
        '-Command',
        `Add-Type -AssemblyName PresentationFramework; [System.Windows.MessageBox]::Show('${safe}', '彩虹城堡重制工坊 - 启动失败', 'OK', 'Error') | Out-Null`,
      ],
      { windowsHide: true, stdio: 'ignore' }
    );
  } catch {}
}

function compareSemverDesc(a, b) {
  const pa = a.split('.').map((n) => parseInt(n, 10) || 0);
  const pb = b.split('.').map((n) => parseInt(n, 10) || 0);
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const diff = (pb[i] || 0) - (pa[i] || 0);
    if (diff !== 0) return diff;
  }
  return b.localeCompare(a);
}

function findCliInHome(oaHome) {
  const runtimeDir = path.join(oaHome, 'runtime');
  if (fs.existsSync(runtimeDir)) {
    const versions = fs
      .readdirSync(runtimeDir, { withFileTypes: true })
      .filter((d) => d.isDirectory())
      .map((d) => d.name)
      .sort(compareSemverDesc);
    for (const v of versions) {
      const cli = path.join(runtimeDir, v, 'scripts', 'open-artifact.mjs');
      if (fs.existsSync(cli)) return cli;
    }
  }
  if (fs.existsSync(oaHome)) {
    const entries = fs
      .readdirSync(oaHome, { withFileTypes: true })
      .filter((d) => d.isDirectory() && d.name.startsWith('runtime-'))
      .map((d) => d.name)
      .sort()
      .reverse();
    for (const name of entries) {
      const cli = path.join(oaHome, name, 'scripts', 'open-artifact.mjs');
      if (fs.existsSync(cli)) return cli;
    }
  }
  return null;
}

function hasArtifactRecord(oaHome) {
  const artDir = path.join(oaHome, 'artifacts');
  if (!fs.existsSync(artDir)) return false;
  return (
    fs.existsSync(path.join(artDir, ARTIFACT_ID)) ||
    fs.existsSync(path.join(artDir, `${ARTIFACT_ID}.json`))
  );
}

function discoverOpenArtifactHome() {
  const home = os.homedir();
  const candidates = [];

  if (process.env.OPEN_ARTIFACT_HOME && fs.existsSync(process.env.OPEN_ARTIFACT_HOME)) {
    candidates.push(process.env.OPEN_ARTIFACT_HOME);
  }

  const cindyRoot = path.join(home, '.cindy-open-artifact');
  if (fs.existsSync(cindyRoot)) {
    for (const d of fs.readdirSync(cindyRoot, { withFileTypes: true })) {
      if (d.isDirectory()) {
        candidates.push(path.join(cindyRoot, d.name));
      }
    }
  }

  const defaultHome = path.join(home, '.agents', 'open-artifact');
  if (fs.existsSync(defaultHome)) {
    candidates.push(defaultHome);
  }

  // Prefer the home that holds our artifact record and a CLI runtime
  const scored = candidates
    .map((dir) => {
      const cli = findCliInHome(dir);
      const hasArt = hasArtifactRecord(dir);
      const hasDaemon = fs.existsSync(path.join(dir, 'daemon.json'));
      const score = (hasArt ? 100 : 0) + (cli ? 20 : 0) + (hasDaemon ? 5 : 0);
      return { dir, cli, hasArt, hasDaemon, score };
    })
    .sort((a, b) => b.score - a.score);

  if (!scored.length) {
    throw new Error('未在本机找到 Open Artifact 运行目录，请先在 Cindy 中打开一次 Open Artifact。');
  }
  return scored[0];
}

function readDaemonUrl(oaHome) {
  const daemonFile = path.join(oaHome, 'daemon.json');
  if (!fs.existsSync(daemonFile)) return null;
  try {
    const data = JSON.parse(fs.readFileSync(daemonFile, 'utf8'));
    if (data && data.url) return String(data.url).replace(/\/+$/, '');
    if (data && data.port) return `http://127.0.0.1:${data.port}`;
  } catch {}
  return null;
}

async function isUrlAlive(url, timeoutMs = 1500) {
  try {
    const res = await fetch(url, { method: 'GET', signal: AbortSignal.timeout(timeoutMs) });
    return res.ok;
  } catch {
    return false;
  }
}

function runOaCli(cliPath, oaHome, args) {
  const out = execFileSync(process.execPath, [cliPath, ...args], {
    env: { ...process.env, OPEN_ARTIFACT_HOME: oaHome },
    encoding: 'utf8',
    windowsHide: true,
    timeout: 30000,
  });
  return out.trim();
}

async function ensureLiveViewUrl(oaHome, cliPath) {
  // Fast path: reuse running daemon immediately
  const existingBase = readDaemonUrl(oaHome);
  if (existingBase) {
    const fastUrl = `${existingBase}/a/${ARTIFACT_ID}`;
    if (await isUrlAlive(fastUrl, 1200)) {
      logLine(`Fast path alive: ${fastUrl}`);
      return fastUrl;
    }
  }

  // Cold start: start daemon cleanly without requiring Cindy to be open
  if (!cliPath) {
    throw new Error(`Open Artifact 守护进程未运行，且在 ${oaHome} 中未找到 open-artifact.mjs。`);
  }

  logLine(`Daemon not reachable; running "daemon ensure" with OPEN_ARTIFACT_HOME=${oaHome}`);
  runOaCli(cliPath, oaHome, ['daemon', 'ensure']);

  // Query live daemon URL
  let baseUrl = readDaemonUrl(oaHome);
  if (!baseUrl) {
    try {
      const st = JSON.parse(runOaCli(cliPath, oaHome, ['daemon', 'status']));
      if (st && st.url) baseUrl = String(st.url).replace(/\/+$/, '');
      else if (st && st.port) baseUrl = `http://127.0.0.1:${st.port}`;
    } catch {}
  }

  if (!baseUrl) {
    throw new Error('Open Artifact 本地守护进程启动后未返回监听地址。');
  }

  const viewUrl = `${baseUrl}/a/${ARTIFACT_ID}`;
  for (let i = 0; i < 8; i++) {
    if (await isUrlAlive(viewUrl, 1500)) {
      logLine(`Daemon started and ready: ${viewUrl}`);
      return viewUrl;
    }
    await new Promise((r) => setTimeout(r, 350));
  }
  return viewUrl;
}

function findBrowserExe() {
  const localApp = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local');
  const chromeCandidates = [
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe',
    path.join(localApp, 'Google', 'Chrome', 'Application', 'chrome.exe'),
  ];
  const edgeCandidates = [
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
    'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe',
    path.join(localApp, 'Microsoft', 'Edge', 'Application', 'msedge.exe'),
  ];
  const ordered = PREFER_EDGE
    ? [...edgeCandidates, ...chromeCandidates]
    : [...chromeCandidates, ...edgeCandidates];
  for (const exe of ordered) {
    if (fs.existsSync(exe)) return exe;
  }
  return null;
}

function launchStandaloneWindow(viewUrl) {
  const browserExe = findBrowserExe();
  if (!browserExe) {
    // Fallback to default OS browser
    spawn('cmd.exe', ['/c', 'start', '', viewUrl], { detached: true, stdio: 'ignore', windowsHide: true }).unref();
    return { browserExe: 'default', profileDir: null };
  }

  const localApp = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local');
  const profileDir = path.join(localApp, 'RainbowCastleStudioApp');
  const args = [
    `--app=${viewUrl}`,
    `--user-data-dir=${profileDir}`,
    '--window-size=1440,920',
    '--no-first-run',
    '--no-default-browser-check',
  ];

  if (!DRY_RUN) {
    const child = spawn(browserExe, args, {
      detached: true,
      stdio: 'ignore',
      windowsHide: false,
    });
    child.unref();
  }
  return { browserExe, profileDir, args };
}

async function main() {
  try {
    fs.writeFileSync(LOG_PATH, '', 'utf8');
  } catch {}

  try {
    const oa = discoverOpenArtifactHome();
    logLine(`Discovered Open Artifact home: ${oa.dir} (hasArt=${oa.hasArt}, cli=${oa.cli})`);

    const viewUrl = await ensureLiveViewUrl(oa.dir, oa.cli);
    const launch = launchStandaloneWindow(viewUrl);
    logLine(`Launched standalone window: ${launch.browserExe} -> ${viewUrl}`);

    if (DRY_RUN) {
      console.log(
        JSON.stringify(
          {
            ok: true,
            oaHome: oa.dir,
            cliPath: oa.cli,
            hasArtifactRecord: oa.hasArt,
            viewUrl,
            browserExe: launch.browserExe,
            profileDir: launch.profileDir,
          },
          null,
          2
        )
      );
    }
  } catch (err) {
    const msg = err && err.message ? err.message : String(err);
    logLine(`ERROR: ${msg}`);
    showWindowsError(`${msg}\n\n日志文件：${LOG_PATH}`);
    process.exitCode = 1;
  }
}

main();
