/**
 * Tests of the dev-task service: the store and the HTTP routes, on a real
 * server bound to an ephemeral port with a temporary data folder, plus the
 * report import. Run: node --test deploy/devtasks/devtasks.test.mjs
 */
import test from 'node:test';
import assert from 'node:assert/strict';
import http from 'node:http';
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import { createStore, safeFileName } from './store.mjs';
import { createDevtasksHandler, parseApiKeys } from './app.mjs';
import { importReports, readReports, taskFromReport, reportTag } from './import-reports.mjs';

const OWNER = `dtk_${'a'.repeat(32)}`;
const ANA = `dtk_${'b'.repeat(32)}`;

async function boot() {
  const dir = await fsp.mkdtemp(path.join(os.tmpdir(), 'devtasks-test-'));
  const store = createStore(dir);
  await store.init();
  const handler = createDevtasksHandler({
    store, apiKey: OWNER, apiKeys: parseApiKeys('', `ana:${ANA}`), uiHtml: '<title>Lapin Dev Tasks</title>',
  });
  const server = http.createServer(handler);
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  const base = `http://127.0.0.1:${server.address().port}`;
  const call = async (method, p, { key = OWNER, agent = false, body } = {}) => {
    const res = await fetch(base + p, {
      method,
      headers: {
        ...(key ? { Authorization: `Bearer ${key}` } : {}),
        ...(agent ? { 'X-Devtasks-Actor': 'claude' } : {}),
        ...(body ? { 'Content-Type': 'application/json' } : {}),
      },
      body: body ? JSON.stringify(body) : undefined,
    });
    const text = await res.text();
    return { status: res.status, json: text ? JSON.parse(text) : null };
  };
  const close = async () => { server.close(); await fsp.rm(dir, { recursive: true, force: true }); };
  return { dir, base, call, close };
}

test('serves the UI and the health check without a key, everything else needs one', async () => {
  const b = await boot();
  try {
    assert.match(await (await fetch(b.base + '/')).text(), /Lapin Dev Tasks/);
    assert.equal((await b.call('GET', '/api/health', { key: null })).status, 200);
    assert.equal((await b.call('GET', '/api/tasks', { key: null })).status, 401);
    assert.equal((await b.call('GET', '/api/tasks', { key: `dtk_${'z'.repeat(32)}` })).status, 401);
    assert.equal((await b.call('GET', '/api/tasks', { key: 'not-a-dev-key' })).status, 401);
    assert.equal((await b.call('GET', '/api/tasks', { key: ANA })).status, 200);
  } finally { await b.close(); }
});

test('create, claim (409 when taken), checklist, complete → done, never approved', async () => {
  const b = await boot();
  try {
    const made = await b.call('POST', '/api/tasks', { body: { title: 'Wall joins flicker', type: 'bug', checklist: ['reproduce', 'fix'] } });
    assert.equal(made.status, 201);
    const id = made.json.id;
    assert.equal(id, 'DEV-0001');
    assert.equal(made.json.status, 'todo');

    // The owner's agent claims it; another person's agent is refused.
    const claim = await b.call('POST', `/api/tasks/${id}/claim`, { agent: true, body: {} });
    assert.equal(claim.status, 200);
    assert.equal(claim.json.status, 'doing');
    const second = await b.call('POST', `/api/tasks/${id}/claim`, { key: ANA, agent: true, body: {} });
    assert.equal(second.status, 409);

    const cl = await b.call('POST', `/api/tasks/${id}/checklist`, { agent: true, body: { set: [{ id: 'c1', done: true }] } });
    assert.equal(cl.json.checklist.filter((c) => c.done).length, 1);

    // done only through the handoff, and it needs changes + verify steps.
    assert.equal((await b.call('PATCH', `/api/tasks/${id}`, { agent: true, body: { status: 'done' } })).status, 403);
    assert.equal((await b.call('POST', `/api/tasks/${id}/handoff`, { agent: true, body: { changes: 'x' } })).status, 400);
    const done = await b.call('POST', `/api/tasks/${id}/handoff`, {
      agent: true, body: { commit: 'abc1234', changes: 'Fixed the join', verify: ['Open the model', 'Look at the join'] },
    });
    assert.equal(done.status, 200);
    assert.equal(done.json.status, 'done');
    assert.notEqual(done.json.status, 'approved');
    assert.equal(done.json.handoff.commit, 'abc1234');
  } finally { await b.close(); }
});

test('an agent cannot approve, send back or delete; a person can', async () => {
  const b = await boot();
  try {
    const id = (await b.call('POST', '/api/tasks', { body: { title: 'A task' } })).json.id;
    await b.call('POST', `/api/tasks/${id}/handoff`, { agent: true, body: { changes: 'c', verify: ['v'] } });
    assert.equal((await b.call('PATCH', `/api/tasks/${id}`, { agent: true, body: { status: 'approved' } })).status, 403);
    assert.equal((await b.call('POST', `/api/tasks/${id}/review`, { agent: true, body: { decision: 'approve' } })).status, 403);
    assert.equal((await b.call('DELETE', `/api/tasks/${id}`, { agent: true })).status, 403);
    assert.equal((await b.call('GET', `/api/tasks/${id}`)).json.status, 'done');

    assert.equal((await b.call('POST', `/api/tasks/${id}/review`, { body: { decision: 'send_back' } })).status, 400); // needs a comment
    const approved = await b.call('POST', `/api/tasks/${id}/review`, { body: { decision: 'approve' } });
    assert.equal(approved.json.status, 'approved');
    assert.equal((await b.call('DELETE', `/api/tasks/${id}`)).status, 204);
    assert.equal((await b.call('GET', `/api/tasks/${id}`)).status, 404);
  } finally { await b.close(); }
});

test('blocked needs a reason', async () => {
  const b = await boot();
  try {
    const id = (await b.call('POST', '/api/tasks', { body: { title: 'Waits' } })).json.id;
    assert.equal((await b.call('PATCH', `/api/tasks/${id}`, { body: { status: 'blocked' } })).status, 400);
    assert.equal((await b.call('PATCH', `/api/tasks/${id}`, { body: { status: 'blocked', blocked: { kind: 'decision', text: '' } } })).status, 400);
    assert.equal((await b.call('PATCH', `/api/tasks/${id}`, { body: { status: 'blocked', blocked: { kind: 'bogus', text: 'x' } } })).status, 400);
    const ok = await b.call('PATCH', `/api/tasks/${id}`, { body: { status: 'blocked', blocked: { kind: 'decision', text: 'which format?', waitingOn: 'Ionut' } } });
    assert.equal(ok.status, 200);
    assert.equal(ok.json.blocked.kind, 'decision');
    // Leaving blocked clears the reason.
    const back = await b.call('PATCH', `/api/tasks/${id}`, { body: { status: 'doing' } });
    assert.equal(back.json.blocked, null);
  } finally { await b.close(); }
});

test('file names cannot leave the task folder', async () => {
  assert.equal(safeFileName('../../etc/passwd'), 'passwd');
  assert.equal(safeFileName('..\\..\\evil.png').includes('/'), false);
  assert.equal(safeFileName('.hidden'), 'hidden');
  assert.equal(safeFileName(''), 'file');
  const b = await boot();
  try {
    const id = (await b.call('POST', '/api/tasks', { body: { title: 'With files' } })).json.id;
    const b64 = Buffer.from('hello').toString('base64');
    const up = await b.call('POST', `/api/tasks/${id}/files`, { body: { files: [{ name: '../../../escape.txt', dataBase64: b64 }, { name: 'a/b/c.txt', dataBase64: b64 }] } });
    assert.equal(up.status, 201);
    assert.deepEqual(up.json.map((f) => f.name), ['escape.txt', 'c.txt']);
    assert.equal(fs.existsSync(path.join(b.dir, 'escape.txt')), false);
    assert.equal(fs.existsSync(path.join(b.dir, 'tasks', id, 'files', 'escape.txt')), true);
    // Reading and deleting a name the task does not list, or an id that is not an id, is a 404.
    assert.equal((await b.call('GET', `/api/tasks/${id}/files/${encodeURIComponent('../task.json')}`)).status, 404);
    assert.equal((await b.call('DELETE', `/api/tasks/${id}/files/${encodeURIComponent('../task.json')}`)).status, 404);
    assert.equal((await b.call('GET', '/api/tasks/DEV-0001%2F..%2F..')).status, 404);
    const res = await fetch(`${b.base}/api/tasks/${id}/files/c.txt`, { headers: { Authorization: `Bearer ${OWNER}` } });
    assert.equal(res.headers.get('content-security-policy'), 'sandbox');
    assert.equal(res.headers.get('x-content-type-options'), 'nosniff');
  } finally { await b.close(); }
});

test('a private task is invisible to other keys', async () => {
  const b = await boot();
  try {
    const id = (await b.call('POST', '/api/tasks', { body: { title: 'Mine', private: true } })).json.id;
    assert.equal((await b.call('GET', '/api/tasks')).json.length, 1);
    assert.equal((await b.call('GET', '/api/tasks', { key: ANA })).json.length, 0);
    assert.equal((await b.call('GET', `/api/tasks/${id}`, { key: ANA })).status, 404);
  } finally { await b.close(); }
});

// ── import-reports ──────────────────────────────────────────────────────────

async function reportsFixture() {
  const dir = await fsp.mkdtemp(path.join(os.tmpdir(), 'devtasks-reports-'));
  await fsp.mkdir(path.join(dir, 'open'));
  const write = (n, extra = {}) => fsp.writeFile(path.join(dir, 'open', `${n}.json`), JSON.stringify({
    number: n, receivedAt: '2026-12-01T10:00:00.000Z', app: 'lapin', kind: 'bug', title: `Report title ${n}`,
    description: `It breaks when I do thing ${n}.`, email: 'someone@example.com', visitor: 'hash',
    context: { version: '0.1.3000', errors: ['TypeError: x'] }, ...extra,
  }));
  await write(7, { screenshot: '7.png' });
  await fsp.writeFile(path.join(dir, 'open', '7.png'), Buffer.from([137, 80, 78, 71]));
  await write(8, { kind: 'idea' });
  return dir;
}

test('import-reports creates one task per report, with the screenshot, and is idempotent', async () => {
  const b = await boot();
  const dir = await reportsFixture();
  try {
    const api = async (p, opts = {}) => {
      const res = await fetch(b.base + p, { ...opts, headers: { Authorization: `Bearer ${OWNER}`, ...(opts.body ? { 'Content-Type': 'application/json' } : {}) } });
      if (!res.ok) throw new Error(`${res.status}`);
      return res.json();
    };
    const entries = await readReports(dir);
    assert.equal(entries.length, 2);
    const first = await importReports(entries, api, { dryRun: true });
    assert.equal(first.created.length, 2);
    assert.equal((await api('/api/tasks?all=1')).length, 0, 'a dry run creates nothing');

    const run1 = await importReports(entries, api);
    assert.deepEqual(run1.created.map((c) => c.report), [7, 8]);
    assert.deepEqual(run1.skipped, []);
    const tasks = await api('/api/tasks?all=1');
    assert.equal(tasks.length, 2);
    const t7 = await api(`/api/tasks/${run1.created[0].id}`);
    assert.equal(t7.source, 'app');
    assert.equal(t7.type, 'bug');
    assert.ok(t7.tags.includes('report-7'));
    assert.equal(t7.files.length, 1);
    assert.equal(t7.files[0].name, '7.png');
    assert.match(t7.description, /Report #7/);
    assert.equal(JSON.stringify(t7).includes('someone@example.com'), false, 'the sender\'s e-mail is not copied');
    assert.equal((await api(`/api/tasks/${run1.created[1].id}`)).type, 'feature');

    const run2 = await importReports(entries, api);
    assert.deepEqual(run2.created, []);
    assert.deepEqual(run2.skipped, [7, 8]);
    assert.equal((await api('/api/tasks?all=1')).length, 2, 'running it again adds nothing');

    // A new report later: only that one.
    await fsp.writeFile(path.join(dir, 'open', '9.json'), JSON.stringify({ number: 9, kind: 'question', title: 'A question', description: 'How do I do this?' }));
    const run3 = await importReports(await readReports(dir), api);
    assert.deepEqual(run3.created.map((c) => c.report), [9]);
  } finally { await b.close(); await fsp.rm(dir, { recursive: true, force: true }); }
});

test('taskFromReport maps the kind and keeps the tag', () => {
  const t = taskFromReport({ report: { number: 3, kind: 'idea', title: 'T', description: 'long enough text' }, shot: null });
  assert.equal(t.type, 'feature');
  assert.deepEqual(t.tags, ['app-report', reportTag(3)]);
  assert.equal(t.files, undefined);
});
