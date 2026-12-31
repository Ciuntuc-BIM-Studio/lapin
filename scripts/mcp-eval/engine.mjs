/**
 * A throwaway engine for the evaluation (docs/plan-mcp-small-models.md §6): started on its own port with its own user
 * folder, so the user's open Lapin is never touched, and an RPC client with the few calls the tasks need.
 */
import { spawn } from 'node:child_process';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { createRouter } from '../lapin-rpc.mjs';

const decode = (buf) => {
  const b = Buffer.from(buf);
  return b.toString('latin1', 0, 4) === 'LPF1' ? JSON.parse(b.toString('utf8', 8, 8 + b.readUInt32LE(4))) : JSON.parse(b.toString('utf8'));
};

/** Start Lapin.Host (hostDll, product manifest, modules folder) on `port`; resolves once it says it is ready. */
export async function startEngine({ hostDll, product, modules, port }) {
  const userDir = mkdtempSync(join(tmpdir(), 'lapin-eval-'));
  const child = spawn('dotnet', [hostDll, '--product', product, '--modules-dir', modules, '--user-dir', userDir, '--port', String(port), '--parent-pid', String(process.pid)], { stdio: ['ignore', 'pipe', 'inherit'] });
  await new Promise((resolve, reject) => {
    child.on('error', reject);
    child.on('exit', (c) => reject(new Error(`the engine stopped (${c}) before it was ready`)));
    child.stdout.on('data', (d) => { if (String(d).includes('LAPIN_HOST_READY')) resolve(); });
    setTimeout(() => reject(new Error('the engine did not start in 60 s')), 60000);
  });
  return { port, stop: () => child.kill('SIGTERM') };
}

/** An RPC client: call(method, params) → result, throwing the engine's error. */
export async function connect(port) {
  const ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
  ws.binaryType = 'arraybuffer';
  await new Promise((res, rej) => { ws.onopen = res; ws.onerror = () => rej(new Error('no engine')); });
  // A snapshot of a big model comes in parts, joined by the router (forum topic 666).
  const router = createRouter((id, method, params) => ws.send(JSON.stringify({ id, method, params })));
  ws.onmessage = (e) => router.onMessage(decode(e.data));
  const call = (method, params = {}) => router.call(method, params);
  return {
    call,
    execute: (command, args = {}) => call('doc.execute', { command, args }),
    nodes: async () => (await call('doc.snapshot')).nodes ?? [],
    close: () => ws.close(),
  };
}
