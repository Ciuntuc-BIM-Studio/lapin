#!/usr/bin/env node
/**
 * import-reports.mjs — Lapin's in-app reports as dev tasks (optional bridge).
 *
 * Reads the OPEN reports of the feedback service and creates one DEV task per
 * report that has none yet: source `app`, the report's title and text, its
 * screenshot attached, the tag `report-<n>`. A report whose tag already exists
 * on the board is skipped, so running it again changes nothing. Neither the
 * app nor the feedback service is touched; the e-mail and the visitor hash of a
 * report, and its reply thread, are never copied to the board.
 *
 *   node import-reports.mjs --from <dir>      a copy of the feedback data (a folder with open/<n>.json
 *                                             and the screenshots beside them, or the JSON files directly)
 *   node import-reports.mjs                   the same, fetched over ssh from the server's
 *                                             <DEPLOY_DIR>/feedback-data/open (DEPLOY_SERVER, from the
 *                                             environment or deploy/devtasks/.env, as reports.sh does)
 *   --dry-run                                 say what would be created, create nothing
 *
 * Env: DEVTASKS_URL, and DEVTASKS_API_KEY or the file ~/.config/lapin-devtasks/key
 * (the owner's or a person's key; a human key, so the source `app` is accepted).
 */
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const KIND_TYPE = { bug: 'bug', idea: 'feature', feature: 'feature', question: 'question' };
export const reportTag = (n) => `report-${n}`;

/** The reports in a folder (`open/` inside it, or the files themselves), with their screenshots read. */
export async function readReports(dir) {
  const open = fs.existsSync(path.join(dir, 'open')) ? path.join(dir, 'open') : dir;
  const out = [];
  for (const name of await fsp.readdir(open)) {
    if (!/^\d+\.json$/.test(name)) continue;
    const r = JSON.parse(await fsp.readFile(path.join(open, name), 'utf8'));
    let shot = null;
    if (r.screenshot) {
      try { shot = { name: path.basename(r.screenshot), bytes: await fsp.readFile(path.join(open, path.basename(r.screenshot))) }; } catch { /* the report stays, without it */ }
    }
    out.push({ report: r, shot });
  }
  return out.sort((a, b) => a.report.number - b.report.number);
}

/** One report → the body of POST /api/tasks. */
export function taskFromReport({ report: r, shot }) {
  const c = r.context ?? {};
  const lines = [
    `Report #${r.number} from the app (${r.app ?? 'lapin'}${c.version ? ` ${c.version}` : ''}), received ${String(r.receivedAt ?? '').slice(0, 16).replace('T', ' ')}.`,
    '',
    String(r.description ?? '').trim(),
  ];
  if (r.expected) lines.push('', 'Expected:', String(r.expected).trim());
  if (c.errors?.length) lines.push('', 'Errors seen:', ...c.errors.map((e) => `- ${e}`));
  const ctx = Object.fromEntries(Object.entries({
    report: String(r.number), app: r.app, version: c.version, url: c.url, userAgent: c.userAgent, screen: c.screen,
  }).filter(([, v]) => typeof v === 'string' && v).map(([k, v]) => [k, v.slice(0, 500)]));
  return {
    title: String(r.title ?? `Report ${r.number}`).slice(0, 200),
    description: lines.join('\n').slice(0, 50_000),
    type: KIND_TYPE[r.kind] ?? 'task',
    priority: 'normal',
    tags: ['app-report', reportTag(r.number)],
    context: ctx,
    source: 'app',
    ...(shot ? { files: [{ name: shot.name, dataBase64: shot.bytes.toString('base64') }] } : {}),
  };
}

/**
 * Creates the tasks that are missing. `api(path, opts)` is the board's HTTP client
 * (injected so a test can use a real handler without a socket). Returns { created, skipped }.
 */
export async function importReports(entries, api, { dryRun = false, log = () => {} } = {}) {
  const have = new Set((await api('/api/tasks?all=1')).flatMap((t) => t.tags ?? []));
  const created = [];
  const skipped = [];
  for (const e of entries) {
    const n = e.report.number;
    if (have.has(reportTag(n))) { skipped.push(n); continue; }
    if (dryRun) { created.push({ report: n, id: null }); log(`would create a task for report #${n}: ${e.report.title}`); continue; }
    const t = await api('/api/tasks', { method: 'POST', body: JSON.stringify(taskFromReport(e)) });
    have.add(reportTag(n));
    created.push({ report: n, id: t.id });
    log(`report #${n} → ${t.id}`);
  }
  return { created, skipped };
}

// ── The command line ────────────────────────────────────────────────────────

function loadEnvFile(file) {
  try {
    for (const line of fs.readFileSync(file, 'utf8').split('\n')) {
      const m = /^\s*([A-Z_]+)=(.*)$/.exec(line);
      if (m && process.env[m[1]] === undefined) process.env[m[1]] = m[2].trim().replace(/^["']|["']$/g, '');
    }
  } catch { /* no file */ }
}

function fetchOverSsh() {
  const here = path.dirname(fileURLToPath(import.meta.url));
  loadEnvFile(path.join(here, '.env'));
  loadEnvFile(path.join(here, '..', 'feedback', '.env'));
  const server = process.env.DEPLOY_SERVER;
  if (!server) throw new Error('Set DEPLOY_SERVER (user@host) in deploy/devtasks/.env, or give --from <dir>');
  const remote = process.env.DEPLOY_DIR || '/opt/lapin';
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'lapin-reports-'));
  // Plain files copied out of the feedback folder: nothing in the service is run or changed.
  const tarball = execFileSync('ssh', [server, `tar -cf - -C '${remote}/feedback-data' open`], { maxBuffer: 512 * 1024 * 1024 });
  execFileSync('tar', ['-xf', '-', '-C', tmp], { input: tarball });
  return tmp;
}

async function main(argv) {
  const dryRun = argv.includes('--dry-run');
  const i = argv.indexOf('--from');
  const dir = i >= 0 ? argv[i + 1] : fetchOverSsh();
  if (!dir) throw new Error('--from needs a folder');
  const base = (process.env.DEVTASKS_URL || '').replace(/\/$/, '');
  if (!base) throw new Error('DEVTASKS_URL is not set');
  let key = process.env.DEVTASKS_API_KEY?.trim();
  if (!key) { try { key = fs.readFileSync(path.join(os.homedir(), '.config', 'lapin-devtasks', 'key'), 'utf8').trim(); } catch { /* none */ } }
  if (!key) throw new Error('No API key: set DEVTASKS_API_KEY or write ~/.config/lapin-devtasks/key');
  const api = async (p, opts = {}) => {
    const res = await fetch(`${base}${p}`, { ...opts, headers: { Authorization: `Bearer ${key}`, ...(opts.body ? { 'Content-Type': 'application/json' } : {}) } });
    if (!res.ok) throw new Error(`${res.status} ${(await res.json().catch(() => ({}))).error || res.statusText}`);
    return res.json();
  };
  const entries = await readReports(dir);
  const { created, skipped } = await importReports(entries, api, { dryRun, log: console.log });
  console.log(`${created.length} ${dryRun ? 'to create' : 'created'}, ${skipped.length} already on the board (of ${entries.length} open report(s)).`);
}

if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) {
  main(process.argv.slice(2)).catch((e) => { console.error(e.message || e); process.exitCode = 1; });
}
