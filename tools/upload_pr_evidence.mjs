#!/usr/bin/env node
/**
 * Upload local Unity verification screenshots / GIFs / MP4 recordings to the repository's
 * permanent `pr-evidence` GitHub prerelease (zero git repository bloat) and print
 * ready-to-paste GitHub Markdown for Pull Request descriptions.
 *
 * Usage:
 *   node tools/upload_pr_evidence.mjs --pr 91 "project-hub/screenshots/a.png=改前 vs 改后" project-hub/screenshots/demo.mp4
 *   node tools/upload_pr_evidence.mjs --issue 50 --json project-hub/screenshots/vfx.gif
 */

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

export const DEFAULT_RELEASE_TAG = 'pr-evidence';
export const IMAGE_EXTS = new Set(['.png', '.jpg', '.jpeg', '.webp', '.gif']);
export const VIDEO_EXTS = new Set(['.mp4', '.mov', '.webm']);
export const ALLOWED_EXTS = new Set([...IMAGE_EXTS, ...VIDEO_EXTS]);

export function sanitizeAssetPart(raw) {
  return String(raw || '')
    .trim()
    .replace(/[^A-Za-z0-9._-]+/g, '_')
    .replace(/_+/g, '_')
    .replace(/^_+|_+$/g, '');
}

export function buildAssetName(prefix, filePath) {
  const ext = path.extname(filePath).toLowerCase();
  const base = path.basename(filePath, path.extname(filePath));
  const cleanPrefix = sanitizeAssetPart(prefix || 'evidence') || 'evidence';
  const cleanBase = sanitizeAssetPart(base) || 'capture';
  const combined = cleanBase.toLowerCase().startsWith(`${cleanPrefix.toLowerCase()}_`)
    ? cleanBase
    : `${cleanPrefix}_${cleanBase}`;
  return `${combined}${ext}`;
}

export function parseMediaArg(arg) {
  const idx = arg.indexOf('=');
  if (idx > 0) {
    const candidatePath = arg.slice(0, idx).trim();
    const caption = arg.slice(idx + 1).trim();
    const ext = path.extname(candidatePath).toLowerCase();
    if (ALLOWED_EXTS.has(ext)) {
      return { filePath: candidatePath, caption };
    }
  }
  const base = path.basename(arg, path.extname(arg));
  return { filePath: arg.trim(), caption: base };
}

export function parseCliArgs(argv) {
  const opts = {
    tag: DEFAULT_RELEASE_TAG,
    prefix: '',
    repo: '',
    json: false,
    clobber: true,
    files: [],
  };

  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--pr' && argv[i + 1]) {
      opts.prefix = `pr${String(argv[++i]).replace(/^#/, '')}`;
    } else if (a === '--issue' && argv[i + 1]) {
      opts.prefix = `issue${String(argv[++i]).replace(/^#/, '')}`;
    } else if (a === '--prefix' && argv[i + 1]) {
      opts.prefix = argv[++i];
    } else if (a === '--tag' && argv[i + 1]) {
      opts.tag = argv[++i];
    } else if (a === '--repo' && argv[i + 1]) {
      opts.repo = argv[++i];
    } else if (a === '--json') {
      opts.json = true;
    } else if (a === '--no-clobber') {
      opts.clobber = false;
    } else if (a === '--clobber') {
      opts.clobber = true;
    } else if (a === '-h' || a === '--help') {
      opts.help = true;
    } else if (a.startsWith('-')) {
      throw new Error(`Unknown option: ${a}`);
    } else {
      opts.files.push(parseMediaArg(a));
    }
  }

  if (!opts.prefix) {
    const stamp = new Date().toISOString().slice(0, 10).replace(/-/g, '');
    opts.prefix = `ev_${stamp}`;
  }
  return opts;
}

export function formatMarkdownSnippet(uploadedItems) {
  const lines = [];
  for (const item of uploadedItems) {
    const ext = path.extname(item.assetName).toLowerCase();
    const caption = (item.caption || item.assetName).replace(/[\[\]]/g, '');
    if (IMAGE_EXTS.has(ext)) {
      lines.push(`#### ${caption}`);
      lines.push(`![${caption}](${item.url})`);
      lines.push('');
    } else if (VIDEO_EXTS.has(ext)) {
      lines.push(`- 🎬 **${caption}**（实机录像）：[播放 / 下载视频 (${item.sizeLabel})](${item.url})`);
      lines.push('');
    }
  }
  return lines.join('\n').trim();
}

export function formatBytes(bytes) {
  if (!Number.isFinite(bytes) || bytes < 1024) return `${bytes || 0} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

// Mirror of .github/workflows/pr-issue-gate.yml visual-evidence check (kept in lockstep via unit tests)
export const VISUAL_FILE_PATTERNS = [
  /^unity\/Assets\/Scripts\/Unity\//i,
  /^unity\/Assets\/Resources\//i,
  /^unity\/Assets\/Scenes\//i,
  /^content\/rc1\/battle_config\.json$/i,
  /^content\/rc1\/battle_sandbox_presets\.json$/i,
  /^unity\/Assets\/StreamingAssets\/ContentPacks\/rc1\/battle_config\.json$/i,
  /^unity\/Assets\/StreamingAssets\/ContentPacks\/rc1\/battle_sandbox_presets\.json$/i,
  /^artifacts\/rainbow-castle-studio\//i,
];

export const VISUAL_EXCLUDE_PATTERNS = [
  /\.meta$/i,
  /^unity\/Assets\/Scripts\/Tests\//i,
];

export function isVisualChangeFile(filePath) {
  const normalized = String(filePath || '').replace(/\\/g, '/');
  if (VISUAL_EXCLUDE_PATTERNS.some((re) => re.test(normalized))) return false;
  return VISUAL_FILE_PATTERNS.some((re) => re.test(normalized));
}

export function evaluateVisualEvidenceBody(rawBody, changedFiles) {
  const visualFiles = (changedFiles || []).filter(isVisualChangeFile);
  if (visualFiles.length === 0) {
    return { required: false, passed: true, visualFiles, evidenceCount: 0, exemptReason: null };
  }

  const stripped = String(rawBody || '').replace(/<!--[\s\S]*?-->/g, '').trim();
  const evidenceMatches = new Set();

  for (const m of stripped.matchAll(/!\[[^\]]*\]\((https:\/\/[^\s)]+)\)/gi)) {
    evidenceMatches.add(m[1]);
  }
  for (const m of stripped.matchAll(/<(?:img|video)\b[^>]*\bsrc=["'](https:\/\/[^"']+)["']/gi)) {
    evidenceMatches.add(m[1]);
  }
  for (const m of stripped.matchAll(/https:\/\/[^\s)<>"']+\.(?:png|jpe?g|webp|gif|mp4|webm|mov)(?:\?[^\s)<>"']*)?/gi)) {
    evidenceMatches.add(m[0]);
  }
  for (const m of stripped.matchAll(/https:\/\/github\.com\/user-attachments\/assets\/[A-Za-z0-9-]+/gi)) {
    evidenceMatches.add(m[0]);
  }

  const exemptMatch = stripped.match(/NO_VISUAL_CHANGE\s*[:：]\s*(.+)/i);
  const exemptReason = exemptMatch ? exemptMatch[1].trim() : null;
  const hasValidExempt = Boolean(exemptReason && exemptReason.length >= 8);

  return {
    required: true,
    passed: evidenceMatches.size > 0 || hasValidExempt,
    visualFiles,
    evidenceCount: evidenceMatches.size,
    evidenceUrls: [...evidenceMatches],
    exemptReason: hasValidExempt ? exemptReason : null,
  };
}

function runGh(args, opts = {}) {
  const fullArgs = opts.repo ? [...args, '--repo', opts.repo] : args;
  return execFileSync('gh', fullArgs, { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'] }).trim();
}

function ensureEvidenceRelease(tag, repo) {
  try {
    runGh(['release', 'view', tag, '--json', 'tagName'], { repo });
    return;
  } catch {
    // Release does not exist yet — create permanent prerelease so Latest Release is never hijacked
  }
  runGh(
    [
      'release',
      'create',
      tag,
      '--target',
      'main',
      '--prerelease',
      '--title',
      'PR Visual Evidence Assets',
      '--notes',
      'Permanent attachment host for Pull Request screenshots, GIFs, and MP4 verification recordings (keeps Git repository history lightweight).',
    ],
    { repo }
  );
}

function main() {
  const opts = parseCliArgs(process.argv.slice(2));
  if (opts.help || opts.files.length === 0) {
    console.log(
      [
        'Usage:',
        '  node tools/upload_pr_evidence.mjs --pr <PR_NUM> ["<path>=<caption>" ...]',
        '  node tools/upload_pr_evidence.mjs --issue <ISSUE_NUM> [--tag pr-evidence] [--json] <path> ...',
        '',
        'Supported formats: .png, .jpg, .jpeg, .webp, .gif, .mp4, .mov, .webm',
      ].join('\n')
    );
    process.exit(opts.help ? 0 : 1);
  }

  const prepared = [];
  const tempDir = fs.mkdtempSync(path.join(os.tmpdir(), 'rc-pr-evidence-'));
  try {
    for (const item of opts.files) {
      const absPath = path.resolve(item.filePath);
      if (!fs.existsSync(absPath)) {
        throw new Error(`File not found: ${item.filePath}`);
      }
      const ext = path.extname(absPath).toLowerCase();
      if (!ALLOWED_EXTS.has(ext)) {
        throw new Error(`Unsupported media format (${ext}): ${item.filePath}`);
      }
      const stat = fs.statSync(absPath);
      const assetName = buildAssetName(opts.prefix, absPath);
      const stagedPath = path.join(tempDir, assetName);
      fs.copyFileSync(absPath, stagedPath);
      prepared.push({
        sourcePath: absPath,
        stagedPath,
        assetName,
        caption: item.caption,
        sizeBytes: stat.size,
        sizeLabel: formatBytes(stat.size),
      });
    }

    ensureEvidenceRelease(opts.tag, opts.repo);

    const uploadArgs = ['release', 'upload', opts.tag, ...prepared.map((p) => p.stagedPath)];
    if (opts.clobber) uploadArgs.push('--clobber');
    runGh(uploadArgs, { repo: opts.repo });

    const releaseJson = JSON.parse(runGh(['release', 'view', opts.tag, '--json', 'assets'], { repo: opts.repo }));
    const urlByName = new Map((releaseJson.assets || []).map((a) => [a.name, a.url]));

    const uploaded = prepared.map((p) => {
      const url = urlByName.get(p.assetName);
      if (!url) {
        throw new Error(`Uploaded asset "${p.assetName}" not found on release "${opts.tag}"`);
      }
      return {
        assetName: p.assetName,
        caption: p.caption,
        sizeBytes: p.sizeBytes,
        sizeLabel: p.sizeLabel,
        url,
      };
    });

    const markdown = formatMarkdownSnippet(uploaded);
    if (opts.json) {
      console.log(JSON.stringify({ tag: opts.tag, uploaded, markdown }, null, 2));
    } else {
      console.log(markdown);
    }
  } finally {
    fs.rmSync(tempDir, { recursive: true, force: true });
  }
}

const isDirectRun = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (isDirectRun) {
  main();
}
