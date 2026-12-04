// Bundle src/worker.js and its dependencies into the single shipped file node/worker.cjs.
import { build } from 'esbuild';

await build({
  entryPoints: ['src/worker.js'],
  outfile: 'node/worker.cjs',
  bundle: true,
  platform: 'node',
  format: 'cjs',
  target: 'node20',
  legalComments: 'inline',
  logLevel: 'info',
});
