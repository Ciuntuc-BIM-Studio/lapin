#!/usr/bin/env node
/**
 * Runs a local model through the MCP bridge on the evaluation's tasks (docs/plan-mcp-small-models.md §6) and prints,
 * per task: solved or not, the calls it made, the tokens it read and wrote, the time and the first wrong call.
 *
 *   node scripts/mcp-eval/run.mjs --model qwen3-coder:30b [--hide lapin_find,lapin_describe,lapin_related] [--tasks door,wall]
 *        [--set main|extra] [--repeat 3] [--trace] [--ctx 16384] [--max-calls 12] [--out results.json] [--host-dll …] [--ollama http://127.0.0.1:11434]
 *
 * It starts its own engine (port 47830 by default, a fresh user folder), never the user's open Lapin. The loop is ours:
 * Ollama's /api/chat with the bridge's tools (temperature 0.1, no thinking), so a result is repeatable.
 */
import { spawn } from 'node:child_process';
import { existsSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { connect, startEngine } from './engine.mjs';
import { TASKS } from './tasks.mjs';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '..', '..');
const arg = (k, d) => { const i = process.argv.indexOf(`--${k}`); return i < 0 ? d : process.argv[i + 1]; };
const model = arg('model');
if (!model) { console.error('--model is required (an Ollama model, e.g. qwen3-coder:30b)'); process.exit(1); }
const ollama = arg('ollama', 'http://127.0.0.1:11434');
const port = Number(arg('port', 47830));
const ctx = Number(arg('ctx', 16384));
const maxCalls = Number(arg('max-calls', 12));
const hide = new Set((arg('hide', '') || '').split(',').filter(Boolean));
const repeat = Math.max(1, Number(arg('repeat', 1)));
const only = (arg('tasks', '') || '').split(',').filter(Boolean);
const bridge = resolve(arg('bridge', join(root, 'scripts', 'lapin-mcp.mjs')));
// The engine: a built Lapin.Host (a checkout's, or LAPIN_HOST_DLL / --host-dll), the dev product manifest and modules.
const hostDll = resolve(arg('host-dll', process.env.LAPIN_HOST_DLL ?? join(root, 'engine/src/Host/Lapin.Host/bin/Debug/net10.0/Lapin.Host.dll')));
const engineRoot = resolve(arg('engine-root', root));
const product = resolve(arg('product', join(engineRoot, '.artifacts/product.json')));
for (const [what, p] of [['the host', hostDll], ['the product manifest', product]]) if (!existsSync(p)) { console.error(`${what} is not at ${p}: build with pnpm setup, or pass --host-dll/--engine-root`); process.exit(1); }

const SYSTEM = 'You drive Lapin, a BIM modeller, through the tools you are given. Lengths are in metres. Do the task with the tools, then reply with one short sentence (or exactly the answer asked for). Do not explain.';

/** The bridge as an MCP client: initialize, list tools, call. */
function bridgeClient(port) {
  const p = spawn('node', [bridge], { env: { ...process.env, LAPIN_PORT: String(port) }, stdio: ['pipe', 'pipe', 'inherit'] });
  let buf = '', n = 0;
  const pend = new Map();
  p.stdout.on('data', (d) => { buf += d; let i; while ((i = buf.indexOf('\n')) >= 0) { const m = JSON.parse(buf.slice(0, i)); buf = buf.slice(i + 1); pend.get(m.id)?.(m); pend.delete(m.id); } });
  const rpc = (method, params) => new Promise((res) => { const id = ++n; pend.set(id, res); p.stdin.write(`${JSON.stringify({ jsonrpc: '2.0', id, method, params })}\n`); });
  return {
    init: () => rpc('initialize', {}),
    tools: async () => (await rpc('tools/list', {})).result.tools,
    call: async (name, args) => { const r = (await rpc('tools/call', { name, arguments: args })).result; return { text: r.content?.[0]?.text ?? '', isError: !!r.isError }; },
    stop: () => p.kill(),
  };
}

async function chat(messages, tools) {
  const r = await fetch(`${ollama}/api/chat`, { method: 'POST', headers: { 'content-type': 'application/json' },
    body: JSON.stringify({ model, messages, tools, stream: false, think: false, options: { temperature: 0.1, num_ctx: ctx } }) });
  if (!r.ok) throw new Error(`Ollama ${r.status}: ${(await r.text()).slice(0, 200)}`);
  return r.json();
}

async function runTask(task, engine, mcp, tools, instructions) {
  const e = await connect(port);
  await e.call('project.new');
  const nodes = await e.nodes();
  const c = { e, nodes: () => e.nodes(), ground: nodes.find((n) => n.name === 'Ground floor').id };
  await task.setup?.(c);
  const messages = [{ role: 'system', content: instructions ? `${SYSTEM}\n\n${instructions}` : SYSTEM }, { role: 'user', content: task.prompt }];
  const t0 = Date.now();
  const r = { id: task.id, calls: 0, tokensIn: 0, tokensOut: 0, errors: 0, firstError: null, answer: '', note: '' };
  try {
    for (let round = 0; round < maxCalls + 1; round++) {
      const res = await chat(messages, tools);
      r.tokensIn += res.prompt_eval_count ?? 0; r.tokensOut += res.eval_count ?? 0;
      r.maxPrompt = Math.max(r.maxPrompt ?? 0, res.prompt_eval_count ?? 0);
      const m = res.message;
      messages.push(m);
      if (!m.tool_calls?.length) { r.answer = m.content ?? ''; if (process.argv.includes('--trace')) console.log(`   answer: ${r.answer.slice(0, 200)}`); break; }
      if (r.calls >= maxCalls) { r.note = 'out of calls'; break; }
      for (const tc of m.tool_calls) {
        r.calls++;
        const name = tc.function.name;
        let out;
        try { out = await mcp.call(name, tc.function.arguments ?? {}); } catch (err) { out = { text: String(err), isError: true }; }
        if (out.isError) { r.errors++; r.firstError ??= `${name} ${JSON.stringify(tc.function.arguments).slice(0, 160)} → ${out.text.slice(0, 160)}`; }
        if (process.argv.includes('--trace')) console.log(`   · ${name} ${JSON.stringify(tc.function.arguments).slice(0, 200)}\n     → ${out.text.replace(/\s+/g, ' ').slice(0, 260)}`);
        messages.push({ role: 'tool', tool_name: name, content: out.text });
      }
    }
  } catch (err) { r.note = String(err).slice(0, 200); }
  r.ms = Date.now() - t0;
  try { r.solved = !!(await task.check(c, r.answer)); } catch (err) { r.solved = false; r.note ||= `check: ${err.message}`; }
  e.close();
  return r;
}

const engine = await startEngine({ hostDll, product, modules: join(engineRoot, 'engine/artifacts/modules'), port });
const mcp = bridgeClient(port);
const results = [];
try {
  // A client puts the server's instructions in the model's system prompt; so does this one.
  const instructions = (await mcp.init()).result?.instructions;
  const all = await mcp.tools();
  const shown = all.filter((t) => !hide.has(t.name));
  const tools = shown.map((t) => ({ type: 'function', function: { name: t.name, description: t.description, parameters: t.inputSchema } }));
  console.log(`model ${model}, ${shown.length} tools (${shown.map((t) => t.name).join(', ')}), ctx ${ctx}`);
  // The held-out tasks (--set extra) are run apart: the main set is what the typed tools were made for.
  const chosen = TASKS.filter((t) => (only.length ? only.includes(t.id) : (t.set ?? 'main') === arg('set', 'main')));
  for (const task of chosen.flatMap((t) => Array(repeat).fill(t))) {
    const r = await runTask(task, engine, mcp, tools, instructions);
    results.push(r);
    console.log(`${r.solved ? 'ok  ' : 'FAIL'} ${r.id.padEnd(14)} calls ${String(r.calls).padStart(2)}  in ${String(r.tokensIn).padStart(6)}  out ${String(r.tokensOut).padStart(5)}  ${(r.ms / 1000).toFixed(0).padStart(3)} s${r.firstError ? `   first error: ${r.firstError}` : ''}${r.note ? `   ${r.note}` : ''}`);
  }
} finally { mcp.stop(); engine.stop(); }
const solved = results.filter((r) => r.solved).length;
if (repeat > 1) {
  const per = new Map();
  for (const r of results) per.set(r.id, (per.get(r.id) ?? 0) + (r.solved ? 1 : 0));
  console.log(`per task (of ${repeat}): ${[...per].map(([id, n]) => `${id} ${n}`).join(', ')}`);
}
console.log(`solved ${solved}/${results.length}${repeat > 1 ? ` (${(100 * solved / results.length).toFixed(0)} %)` : ''}; calls ${results.reduce((s, r) => s + r.calls, 0)}; tokens in ${results.reduce((s, r) => s + r.tokensIn, 0)}, out ${results.reduce((s, r) => s + r.tokensOut, 0)}`);
if (arg('out')) writeFileSync(arg('out'), JSON.stringify({ model, hidden: [...hide], ctx, results }, null, 1));
process.exit(0);
