import test from 'node:test';
import assert from 'node:assert/strict';
import {
  buildAssetName,
  parseMediaArg,
  parseCliArgs,
  formatMarkdownSnippet,
  isVisualChangeFile,
  evaluateVisualEvidenceBody,
} from './upload_pr_evidence.mjs';

test('buildAssetName sanitizes non-ASCII/spaces and avoids duplicate prefix', () => {
  assert.equal(
    buildAssetName('pr91', 'project-hub/screenshots/改前 vs 改后.png'),
    'pr91_vs.png'
  );
  assert.equal(
    buildAssetName('pr91', 'project-hub/screenshots/pr91_before_after.PNG'),
    'pr91_before_after.png'
  );
  assert.equal(
    buildAssetName('issue50', 'project-hub/screenshots/demo 24fps.mp4'),
    'issue50_demo_24fps.mp4'
  );
});

test('parseMediaArg and parseCliArgs extract captions and flags cleanly', () => {
  assert.deepEqual(parseMediaArg('foo/bar.png=实机 1080p 对比'), {
    filePath: 'foo/bar.png',
    caption: '实机 1080p 对比',
  });
  const opts = parseCliArgs(['--pr', '#91', '--json', 'a.png=图A', 'clip.mp4=演示视频']);
  assert.equal(opts.prefix, 'pr91');
  assert.equal(opts.json, true);
  assert.equal(opts.files.length, 2);
  assert.equal(opts.files[1].caption, '演示视频');
});

test('formatMarkdownSnippet emits inline images and playable video links', () => {
  const md = formatMarkdownSnippet([
    {
      assetName: 'pr91_compare.png',
      caption: '改前 vs 改后',
      sizeLabel: '1.20 MB',
      url: 'https://github.com/fpgames/rainbow-castle-remake/releases/download/pr-evidence/pr91_compare.png',
    },
    {
      assetName: 'pr91_demo.mp4',
      caption: '24fps 实机演示',
      sizeLabel: '11.30 MB',
      url: 'https://github.com/fpgames/rainbow-castle-remake/releases/download/pr-evidence/pr91_demo.mp4',
    },
  ]);
  assert.match(md, /!\[改前 vs 改后\]\(https:\/\/github\.com\/.*pr91_compare\.png\)/);
  assert.match(md, /24fps 实机演示.*pr91_demo\.mp4/);
});

test('isVisualChangeFile classifies visual runtime files vs tests, meta, and docs', () => {
  assert.equal(isVisualChangeFile('unity/Assets/Scripts/Unity/UI/HD2DBattleHud.cs'), true);
  assert.equal(isVisualChangeFile('unity/Assets/Resources/Shaders/NeoPixelSpriteLit.shader'), true);
  assert.equal(isVisualChangeFile('content/rc1/battle_config.json'), true);
  assert.equal(isVisualChangeFile('unity/Assets/Scripts/Tests/EditMode/BattleUiPolishTests.cs'), false);
  assert.equal(isVisualChangeFile('unity/Assets/Scripts/Unity/UI/HD2DBattleHud.cs.meta'), false);
  assert.equal(isVisualChangeFile('AGENTS.md'), false);
  assert.equal(isVisualChangeFile('tools/upload_pr_evidence.mjs'), false);
});

test('evaluateVisualEvidenceBody enforces media evidence on visual PRs and allows explicit NO_VISUAL_CHANGE', () => {
  const visualFiles = ['unity/Assets/Scripts/Unity/UI/HD2DBattleHud.cs'];
  const nonVisualFiles = ['AGENTS.md', '.github/workflows/pr-issue-gate.yml'];

  // Non-visual PR passes without images
  assert.equal(evaluateVisualEvidenceBody('Updated workflow docs.', nonVisualFiles).passed, true);

  // Visual PR with text-only body MUST fail
  const textOnly = evaluateVisualEvidenceBody('## 实机验收证据\n- [x] 已截图看过了', visualFiles);
  assert.equal(textOnly.required, true);
  assert.equal(textOnly.passed, false);

  // Visual PR with release image passes
  const withImg = evaluateVisualEvidenceBody(
    '## 实机验收证据\n![实机图](https://github.com/fpgames/rainbow-castle-remake/releases/download/pr-evidence/pr91.png)',
    visualFiles
  );
  assert.equal(withImg.passed, true);
  assert.equal(withImg.evidenceCount, 1);

  // Visual PR with GitHub user-attachments URL passes
  const withGhAttach = evaluateVisualEvidenceBody(
    'https://github.com/user-attachments/assets/12345678-abcd-ef01-2345-6789abcdef01',
    visualFiles
  );
  assert.equal(withGhAttach.passed, true);

  // Visual PR with too-short NO_VISUAL_CHANGE fails, explicit detailed reason passes
  assert.equal(evaluateVisualEvidenceBody('NO_VISUAL_CHANGE: 无', visualFiles).passed, false);
  const exempt = evaluateVisualEvidenceBody('NO_VISUAL_CHANGE: 仅重命名内部私有字段，零像素与布局变化', visualFiles);
  assert.equal(exempt.passed, true);
  assert.ok(exempt.exemptReason.includes('重命名'));
});
