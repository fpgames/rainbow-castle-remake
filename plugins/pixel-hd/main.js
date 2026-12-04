// Pixel HD pipeline — sandbox brain. Every tool is forwarded to the bundled Node worker,
// which reads and writes the project folder (art-hd/, engine resources, actor JSON).
const WRITE_TOOLS = new Set(['start', 'prepare_ai', 'ingest', 'reprocess', 'board_assets', 'board_write', 'decide', 'publish']);
const TOOLS = new Set([...WRITE_TOOLS, 'status']);
const LONG_TOOLS = new Set(['ingest', 'reprocess', 'board_assets', 'start']);

function fail(callId, errorCode, message) {
  return cindy.send({ type: 'tool-result', callId, ok: false, errorCode, message });
}

function resolveRoot(msg) {
  const args = msg.args || {};
  if (typeof args.projectRoot === 'string' && args.projectRoot.trim()) return { root: args.projectRoot.trim() };
  const ctx = args.session_context;
  if (!ctx || !ctx.workdir) {
    return { error: ['NO_PROJECT', '当前任务没有工作目录。请在工程目录下的任务里使用，或传 projectRoot（工程根目录绝对路径）。'] };
  }
  if (!ctx.workdir_is_local) {
    return { error: ['REMOTE_WORKDIR', '当前任务的工作目录不在这台电脑上，插件无法直接处理。请传 projectRoot 指向本机工程目录。'] };
  }
  if (WRITE_TOOLS.has(msg.tool) && ctx.workdir_is_read_only) {
    return { error: ['READ_ONLY', '当前任务处于只读状态（例如计划模式），这一步会写入工程文件，请退出只读后再试。'] };
  }
  return { root: ctx.workdir };
}

cindy.onHostMessage(async function (msg) {
  if (msg.type !== 'tool-call' || !TOOLS.has(msg.tool)) return;
  const where = resolveRoot(msg);
  if (where.error) return fail(msg.callId, where.error[0], where.error[1]);
  const params = { ...(msg.args || {}), root: where.root };
  delete params.session_context;
  delete params.projectRoot;
  const request = {
    method: 'pipeline/' + msg.tool,
    params,
    callId: msg.callId,
    timeoutMs: 120000,
  };
  if (LONG_TOOLS.has(msg.tool)) request.maxTotalMs = 600000;
  const response = await cindy.node.request(request);
  if (!response.ok) {
    const code = (response.error && response.error.data && response.error.data.code) || response.errorCode || 'PIPELINE_FAILED';
    const message = response.message || (response.error && response.error.message) || '流水线执行失败';
    return fail(msg.callId, String(code).replace(/[^A-Z0-9_]/gi, '_').toUpperCase(), message);
  }
  return cindy.send({ type: 'tool-result', callId: msg.callId, ok: true, result: response.result });
});
