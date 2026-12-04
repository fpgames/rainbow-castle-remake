'use strict';
// Node worker: JSON-RPC over stdio for the Cindy plugin, plus a CLI for local debugging:
//   node node/worker.cjs cli <method> '<json params>'
const readline = require('node:readline');
const path = require('node:path');
const fs = require('node:fs');
const pipeline = require('./pipeline');

const METHODS = {
  'pipeline/start': (p) => pipeline.start(p.root, p.query, p),
  'pipeline/prepare_ai': (p) => pipeline.prepareAi(p.root, p),
  'pipeline/ingest': (p) => pipeline.ingest(p.root, p),
  'pipeline/reprocess': (p) => pipeline.reprocess(p.root, p),
  'pipeline/decide': (p) => pipeline.decide(p.root, p),
  'pipeline/publish': (p) => pipeline.publish(p.root, p),
  'pipeline/status': (p) => pipeline.status(p.root, p),
  'pipeline/board_assets': (p) => pipeline.boardAssets(p.root, p),
  'pipeline/board_write': (p) => pipeline.boardWrite(p.root, p),
};

function checkRoot(params) {
  if (!params || typeof params.root !== 'string' || !params.root) {
    throw new pipeline.PipelineError('ROOT_REQUIRED', '缺少工程根目录 root');
  }
  const root = path.resolve(params.root);
  if (!fs.existsSync(root)) throw new pipeline.PipelineError('ROOT_NOT_FOUND', `工程目录不存在：${root}`);
  return { ...params, root };
}

function run(method, params) {
  const fn = METHODS[method];
  if (!fn) {
    const err = new Error(`Method not found: ${method}`);
    err.rpc = -32601;
    throw err;
  }
  return fn(checkRoot(params));
}

function reply(message) {
  process.stdout.write(JSON.stringify(message) + '\n');
}

if (process.argv[2] === 'cli') {
  try {
    const params = JSON.parse(process.argv[4] || '{}');
    if (!params.root) params.root = process.cwd();
    const out = run(process.argv[3], params);
    process.stdout.write(JSON.stringify(out, null, 2) + '\n');
  } catch (e) {
    process.stderr.write(`[${e.code || 'ERROR'}] ${e.message}\n`);
    if (!e.code) process.stderr.write(String(e.stack) + '\n');
    process.exit(1);
  }
} else {
  readline.createInterface({ input: process.stdin }).on('line', (line) => {
    let request;
    try { request = JSON.parse(line); } catch {
      reply({ jsonrpc: '2.0', id: null, error: { code: -32700, message: 'Parse error' } });
      return;
    }
    if (request.id === undefined) return; // notifications are ignored
    try {
      const result = run(request.method, request.params || {});
      reply({ jsonrpc: '2.0', id: request.id, result });
    } catch (e) {
      process.stderr.write(`${request.method} failed: ${e.stack || e.message}\n`);
      reply({ jsonrpc: '2.0', id: request.id, error: { code: e.rpc || -32000, message: e.message, data: { code: e.code || 'INTERNAL' } } });
    }
  });
}
