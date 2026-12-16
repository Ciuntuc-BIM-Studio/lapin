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
import { createBoards, MAX_ITEMS } from './boards.mjs';
import { createDevtasksHandler, parseApiKeys } from './app.mjs';
import { importReports, readReports, taskFromReport, reportTag } from './import-reports.mjs';

const OWNER = `dtk_${'a'.repeat(32)}`;
const ANA = `dtk_${'b'.repeat(32)}`;

async function boot() {
  const dir = await fsp.mkdtemp(path.join(os.tmpdir(), 'devtasks-test-'));
  const store = createStore(dir);
  await store.init();
  const boards = createBoards(dir);
  await boards.init();
  const handler = createDevtasksHandler({
    store, boards, apiKey: OWNER, apiKeys: parseApiKeys('', `ana:${ANA}`), uiHtml: '<title>Lapin Dev Tasks</title>',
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

// ── Whiteboards ─────────────────────────────────────────────────────────────

const note = (text, extra = {}) => ({ op: 'add', item: { kind: 'note', text, ...extra } });

async function newBoard(b, name = 'Brainstorm', opts = {}) {
  const r = await b.call('POST', '/api/boards', { body: { name }, ...opts });
  assert.equal(r.status, 201);
  return r.json.id;
}

test('boards: create, list, rename, archive; an agent may not archive or delete', async () => {
  const b = await boot();
  try {
    assert.equal((await b.call('GET', '/api/boards', { key: null })).status, 401);
    assert.equal((await b.call('POST', '/api/boards', { body: { name: '  ' } })).status, 400);
    const id = await newBoard(b);
    assert.match(id, /^B-\d{3}$/);
    assert.equal(await newBoard(b, 'Second'), 'B-002');
    assert.equal((await b.call('PATCH', `/api/boards/${id}`, { body: { name: 'Roadmap' } })).json.name, 'Roadmap');
    assert.equal((await b.call('PATCH', `/api/boards/${id}`, { body: { archived: true }, agent: true })).status, 403);
    assert.equal((await b.call('DELETE', `/api/boards/${id}`, { agent: true })).status, 403);
    assert.equal((await b.call('PATCH', `/api/boards/${id}`, { body: { archived: true } })).json.archived, true);
    assert.deepEqual((await b.call('GET', '/api/boards')).json.map((x) => x.id), ['B-002']);
    assert.deepEqual((await b.call('GET', '/api/boards?archived=1')).json.map((x) => x.id), [id]);
    // an archived board is read-only until restored
    assert.equal((await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [note('x')] } })).status, 409);
    await b.call('PATCH', `/api/boards/${id}`, { body: { archived: false } });
    assert.equal((await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [note('x')] } })).status, 200);
    assert.equal((await b.call('GET', '/api/boards/B-999')).status, 404);
    assert.equal((await b.call('DELETE', `/api/boards/${id}`)).status, 204);
    assert.equal((await b.call('GET', `/api/boards/${id}`)).status, 404);
    assert.ok(fs.existsSync(path.join(b.dir, 'boards', 'B-002.json')));
  } finally { await b.close(); }
});

test('boards: patch adds, updates only the named fields, deletes, and raises the revision', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const r1 = await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [note('one', { x: 10, y: 20 }), note('two', { x: 300, y: 20, style: { color: '#fbcfe8' } })] } });
    assert.equal(r1.json.rev, 1);
    const [one, two] = r1.json.items;
    assert.equal(one.x, 10);
    assert.equal(one.author.name, 'Owner');
    assert.equal(two.style.color, '#fbcfe8');
    assert.equal(two.style.fontSize, 18, 'the defaults stay under a given colour');
    assert.ok(two.z > one.z);
    // an update changes what it names and nothing else
    const r2 = await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [{ op: 'update', id: one.id, set: { x: 50, style: { fontSize: 24 } } }] } });
    assert.equal(r2.json.rev, 2);
    const u = r2.json.items[0];
    assert.deepEqual([u.x, u.y, u.text, u.style.color, u.style.fontSize], [50, 20, 'one', '#fde68a', 24]);
    const r3 = await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [{ op: 'update', id: one.id, set: { style: { fontSize: null } } }] } });
    assert.equal(r3.json.items[0].style.fontSize, undefined);
    const r4 = await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [{ op: 'delete', id: two.id }] } });
    assert.deepEqual(r4.json.deleted, [two.id]);
    const full = (await b.call('GET', `/api/boards/${id}`)).json;
    assert.equal(full.rev, 4);
    assert.deepEqual(full.items.map((i) => i.id), [one.id]);
    // an empty patch changes nothing and keeps the revision
    assert.equal((await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [] } })).json.rev, 4);
    const hist = (await b.call('GET', `/api/boards/${id}/history`)).json;
    assert.equal(hist[0].change, '−1 deleted');
    assert.ok(hist.some((h) => /\+2 2 note/.test(h.change)));
    assert.equal(hist[0].name, 'Owner');
  } finally { await b.close(); }
});

test('boards: two writers on different items, and on different fields of one item, both survive', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const made = (await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [note('a', { x: 0, y: 0 }), note('b', { x: 400, y: 0 })] } })).json.items;
    const [a, c] = made;
    // Ana and the owner each patch from the same starting point, at once.
    const [r1, r2] = await Promise.all([
      b.call('POST', `/api/boards/${id}/patch`, { key: ANA, body: { ops: [{ op: 'update', id: a.id, set: { x: 111 } }, { op: 'update', id: c.id, set: { text: 'ana text' } }] } }),
      b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [{ op: 'update', id: a.id, set: { y: 222 } }, { op: 'update', id: c.id, set: { x: 999 } }] } }),
    ]);
    assert.equal(r1.status, 200); assert.equal(r2.status, 200);
    const items = Object.fromEntries((await b.call('GET', `/api/boards/${id}`)).json.items.map((i) => [i.id, i]));
    assert.deepEqual([items[a.id].x, items[a.id].y], [111, 222]);
    assert.deepEqual([items[c.id].text, items[c.id].x], ['ana text', 999]);
    // the same field written twice: the later write wins, per item
    await b.call('POST', `/api/boards/${id}/patch`, { key: ANA, body: { ops: [{ op: 'update', id: a.id, set: { text: 'first' } }] } });
    await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [{ op: 'update', id: a.id, set: { text: 'second' } }] } });
    assert.equal((await b.call('GET', `/api/boards/${id}`)).json.items.find((i) => i.id === a.id).text, 'second');
    // an update to an item someone deleted meanwhile is dropped, not an error
    await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [{ op: 'delete', id: c.id }] } });
    const late = await b.call('POST', `/api/boards/${id}/patch`, { key: ANA, body: { ops: [{ op: 'update', id: c.id, set: { x: 1 } }] } });
    assert.equal(late.status, 200);
    assert.deepEqual(late.json.items, []);
    // the item's editor is recorded
    assert.equal((await b.call('GET', `/api/boards/${id}`)).json.items.find((i) => i.id === a.id).editedBy, 'Owner');
  } finally { await b.close(); }
});

test('boards: changes since a revision: what changed, what was deleted, the whole board for an old client', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const patch = (ops, o = {}) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops }, ...o });
    const [n1, n2] = (await patch([note('1', { x: 0, y: 0 }), note('2', { x: 300, y: 0 })])).json.items; // rev 1
    await patch([{ op: 'update', id: n1.id, set: { text: 'one' } }]);                                    // rev 2
    await patch([{ op: 'delete', id: n2.id }]);                                                          // rev 3
    const since1 = (await b.call('GET', `/api/boards/${id}/changes?since=1`)).json;
    assert.equal(since1.rev, 3);
    assert.deepEqual(since1.items.map((i) => i.text), ['one']);
    assert.deepEqual(since1.deleted, [n2.id]);
    assert.equal(since1.full, false);
    const none = (await b.call('GET', `/api/boards/${id}/changes?since=3`)).json;
    assert.deepEqual([none.items, none.deleted], [[], []]);
    assert.equal((await b.call('GET', `/api/boards/${id}/changes?since=zero`)).status, 400);
    assert.equal((await b.call('GET', `/api/boards/${id}/changes?since=-1`)).status, 400);
    // re-adding a deleted id is a plain add and is no longer "deleted"
    await patch([note('back', { id: n2.id, x: 5, y: 5 })]);
    const again = (await b.call('GET', `/api/boards/${id}/changes?since=3`)).json;
    assert.deepEqual([again.items.map((i) => i.id), again.deleted], [[n2.id], []]);
  } finally { await b.close(); }
});

test('boards: a client older than the remembered deletions is sent the whole board', async () => {
  const dir = await fsp.mkdtemp(path.join(os.tmpdir(), 'devtasks-boards-'));
  try {
    const boards = createBoards(dir);
    await boards.init();
    const by = { email: 'key:owner', name: 'Owner' };
    const { id } = await boards.create({ name: 'Big' }, by);
    const rights = { delete: true };
    const ids = [];
    for (let i = 0; i < 6; i++) {
      const r = await boards.patch(id, Array.from({ length: 200 }, (_, k) => ({ op: 'add', item: { kind: 'text', text: `t${i}-${k}`, x: k, y: i } })), by, rights);
      ids.push(...r.items.map((x) => x.id));
    }
    for (let i = 0; i < 6; i++) await boards.patch(id, ids.slice(i * 200, i * 200 + 200).map((x) => ({ op: 'delete', id: x })), by, rights);
    // 1200 deletions are more than the 1000 remembered: revision 1 is too old for a diff
    assert.equal((await boards.changes(id, 1)).full, true);
    assert.equal((await boards.changes(id, 11)).full, false);
  } finally { await fsp.rm(dir, { recursive: true, force: true }); }
});

test('boards: validation and limits', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const patch = (ops, o = {}) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops }, ...o });
    const rejects = async (ops, re) => { const r = await patch(ops); assert.equal(r.status, 400, JSON.stringify(ops)); assert.match(r.json.error, re); };
    await rejects([{ op: 'add', item: { kind: 'sticker' } }], /kind must be one of/);
    await rejects([{ op: 'add', item: { kind: 'note', x: 'left' } }], /x must be a number/);
    await rejects([{ op: 'add', item: { kind: 'note', x: 1e9, y: 0 } }], /between/);
    await rejects([{ op: 'add', item: { kind: 'note', w: 0, x: 0, y: 0 } }], /w must be between/);
    await rejects([{ op: 'add', item: { kind: 'note', text: 'x'.repeat(5001) } }], /longer than 5000/);
    await rejects([{ op: 'add', item: { kind: 'frame', text: 'x'.repeat(201) } }], /longer than 200/);
    await rejects([{ op: 'add', item: { kind: 'note', style: { color: 'red' } } }], /#rrggbb/);
    await rejects([{ op: 'add', item: { kind: 'note', style: { onclick: 'x' } } }], /not a known style/);
    await rejects([{ op: 'add', item: { kind: 'note', id: 'BAD ID!' } }], /item id must be/);
    await rejects([{ op: 'add', item: { kind: 'card' } }], /needs a taskId/);
    await rejects([{ op: 'add', item: { kind: 'card', taskId: 'x' } }], /taskId must look like/);
    await rejects([{ op: 'add', item: { kind: 'connector', from: { item: 'abcdef1' } } }], /to must be/);
    await rejects([{ op: 'add', item: { kind: 'pen', pts: [0, 0, 1] } }], /even count/);
    await rejects([{ op: 'add', item: { kind: 'pen', pts: Array(4002).fill(0.5) } }], /even count/);
    await rejects([{ op: 'frobnicate' }], /op must be/);
    await rejects(Array.from({ length: 201 }, () => note('x')), /at most 200/);
    assert.equal((await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: 'nope' } })).status, 400);
    // all or nothing: a bad second op leaves no first note behind
    await rejects([note('good'), { op: 'add', item: { kind: 'nope' } }], /kind/);
    assert.equal((await b.call('GET', `/api/boards/${id}`)).json.items.length, 0);
    assert.equal((await b.call('GET', `/api/boards/${id}`)).json.rev, 0);
    // the body limit
    const big = await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [note('x'.repeat(4 * 1024 * 1024))] } });
    assert.equal(big.status, 413);
    // a duplicate id by another person is refused, a retry by the same author is an update
    const first = (await patch([note('mine', { id: 'abc123xyz', x: 1, y: 1 })])).json;
    assert.equal(first.items[0].id, 'abc123xyz');
    assert.equal((await patch([note('theirs', { id: 'abc123xyz', x: 1, y: 1 })], { key: ANA })).status, 400);
    assert.equal((await patch([note('mine again', { id: 'abc123xyz', x: 2, y: 1 })])).status, 200);
    assert.equal((await b.call('GET', `/api/boards/${id}`)).json.items.length, 1);
    assert.ok(MAX_ITEMS >= 1000);
  } finally { await b.close(); }
});

test('boards: connectors follow their items and go when an end is deleted; pen strokes and cards', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const patch = (ops, o = {}) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops }, ...o });
    const [a, c] = (await patch([note('a', { x: 0, y: 0 }), note('b', { x: 400, y: 0 })])).json.items;
    const link = (await patch([{ op: 'add', item: { kind: 'connector', from: { item: a.id }, to: { item: c.id }, text: 'leads to' } }])).json.items[0];
    assert.equal(link.text, 'leads to');
    assert.equal(link.style.head, 'end');
    const free = (await patch([{ op: 'add', item: { kind: 'connector', from: { item: a.id }, to: { x: 700, y: 50 } } }])).json.items[0];
    const pen = (await patch([{ op: 'add', item: { kind: 'pen', x: 5, y: 5, w: 100, h: 40, pts: [0, 0, 0.5, 1, 1, 0] } }])).json.items[0];
    assert.deepEqual(pen.pts, [0, 0, 0.5, 1, 1, 0]);
    const card = (await patch([{ op: 'add', item: { kind: 'card', taskId: 'DEV-0001', x: 0, y: 300 } }])).json.items[0];
    assert.equal(card.w, 260);
    // deleting b takes the connector between a and b, not the one that ends in free space
    const del = (await patch([{ op: 'delete', id: c.id }])).json;
    assert.deepEqual(new Set(del.deleted), new Set([c.id, link.id]));
    const left = (await b.call('GET', `/api/boards/${id}`)).json.items.map((i) => i.id);
    assert.ok(left.includes(free.id) && left.includes(pen.id) && !left.includes(link.id));
    // a connector to an item that does not exist is dropped in the same patch
    const ghost = (await patch([{ op: 'add', item: { kind: 'connector', from: { item: a.id }, to: { item: 'nosuchitem' } } }])).json;
    assert.deepEqual([ghost.items, ghost.deleted.length], [[], 1]);
  } finally { await b.close(); }
});

test('boards: items placed without a position land in a free area, or inside a frame', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const patch = (ops) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops } });
    const first = (await patch([note('1'), note('2'), note('3')])).json.items;
    const boxes = first.map((n) => ({ x: n.x, y: n.y, w: n.w, h: n.h }));
    for (let i = 0; i < boxes.length; i++) for (let j = i + 1; j < boxes.length; j++) {
      const p = boxes[i]; const q = boxes[j];
      assert.ok(p.x + p.w <= q.x || q.x + q.w <= p.x || p.y + p.h <= q.y || q.y + q.h <= p.y, `notes ${i} and ${j} overlap`);
    }
    const frame = (await patch([{ op: 'add', item: { kind: 'frame', text: 'Ideas', x: 2000, y: 2000, w: 800, h: 500 } }])).json.items[0];
    const inside = (await patch(Array.from({ length: 3 }, (_, i) => ({ op: 'add', in: frame.id, item: { kind: 'note', text: `f${i}` } })))).json.items;
    for (const n of inside) {
      assert.ok(n.x >= frame.x && n.x + n.w <= frame.x + frame.w, 'inside the frame across');
      assert.ok(n.y >= frame.y + 56 && n.y + n.h <= frame.y + frame.h, 'inside the frame down');
    }
    // a full frame grows downwards to hold what does not fit
    const more = (await patch(Array.from({ length: 4 }, (_, i) => ({ op: 'add', in: frame.id, item: { kind: 'note', text: `g${i}` } })))).json;
    const grown = (await b.call('GET', `/api/boards/${id}`)).json.items.find((i) => i.id === frame.id);
    assert.ok(grown.h > frame.h);
    for (const n of more.items.filter((i) => i.kind === 'note')) assert.ok(n.y + n.h <= grown.y + grown.h);
    // outside a frame, a new note keeps clear of the frames too
    const loose = (await patch([note('loose')])).json.items[0];
    const frames = (await b.call('GET', `/api/boards/${id}`)).json.items.filter((i) => i.kind === 'frame');
    for (const f of frames) assert.ok(loose.x >= f.x + f.w || f.x >= loose.x + loose.w || loose.y >= f.y + f.h || f.y >= loose.y + loose.h, 'loose note lands inside a frame');
    const wrong = await patch([{ op: 'add', in: first[0].id, item: { kind: 'note' } }]);
    assert.equal(wrong.status, 400);
  } finally { await b.close(); }
});

test('boards: votes are one per person, undone by on:false, and an agent may not vote or delete', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const patch = (ops, o = {}) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops }, ...o });
    const n = (await patch([note('vote on me', { x: 0, y: 0 })])).json.items[0];
    await patch([{ op: 'vote', id: n.id }, { op: 'vote', id: n.id }]);
    await patch([{ op: 'vote', id: n.id }], { key: ANA });
    const get = async () => (await b.call('GET', `/api/boards/${id}`)).json.items[0];
    assert.deepEqual((await get()).votes, ['key:owner', 'key:ana']);
    await patch([{ op: 'vote', id: n.id, on: false }]);
    assert.deepEqual((await get()).votes, ['key:ana']);
    assert.equal((await patch([{ op: 'vote', id: n.id }], { agent: true })).status, 403);
    assert.equal((await patch([{ op: 'delete', id: n.id }], { agent: true })).status, 403);
    // an agent adds and edits
    const a = await patch([note('agent idea')], { agent: true });
    assert.equal(a.status, 200);
    assert.match(a.json.items[0].author.email, /^claude-code:/);
    assert.equal((await patch([{ op: 'update', id: a.json.items[0].id, set: { text: 'refined' } }], { agent: true })).status, 200);
    // votes are not on a rectangle
    const r = (await patch([{ op: 'add', item: { kind: 'rect', x: 500, y: 0 } }])).json.items[0];
    assert.equal((await patch([{ op: 'vote', id: r.id }])).status, 400);
  } finally { await b.close(); }
});

test('boards: front and back reorder, frames stay below', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const patch = (ops) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops } });
    const [n1, n2, n3] = (await patch([note('1', { x: 0, y: 0 }), note('2', { x: 300, y: 0 }), note('3', { x: 600, y: 0 })])).json.items;
    const fr = (await patch([{ op: 'add', item: { kind: 'frame', x: -50, y: -50, w: 1000, h: 400 } }])).json.items[0];
    assert.ok(fr.z < n1.z);
    await patch([{ op: 'front', ids: [n1.id] }]);
    const order = (await b.call('GET', `/api/boards/${id}`)).json.items.map((i) => i.id);
    assert.equal(order[order.length - 1], n1.id);
    await patch([{ op: 'back', ids: [n3.id] }]);
    assert.equal((await b.call('GET', `/api/boards/${id}`)).json.items[0].id, n3.id);
    assert.ok(n2);
  } finally { await b.close(); }
});

test('boards: a task made from a note links both ways, and the task status shows on the board', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b, 'Ideas');
    const patch = (ops, o = {}) => b.call('POST', `/api/boards/${id}/patch`, { body: { ops }, ...o });
    const n = (await patch([note('Add a ruler tool\nwith snapping and a readout', { x: 0, y: 0 })])).json.items[0];
    const made = await b.call('POST', `/api/boards/${id}/items/${n.id}/task`, { body: { type: 'feature' } });
    assert.equal(made.status, 201);
    const task = made.json.task;
    assert.equal(task.title, 'Add a ruler tool');
    assert.equal(task.type, 'feature');
    assert.match(task.description, /with snapping/);
    assert.deepEqual(task.context, { board: id, item: n.id });
    assert.ok(task.tags.includes('whiteboard'));
    assert.equal(made.json.item.taskId, task.id);
    assert.equal((await b.call('POST', `/api/boards/${id}/items/${n.id}/task`, { body: {} })).status, 409);
    // the board reports the task's live status
    let board = (await b.call('GET', `/api/boards/${id}`)).json;
    assert.deepEqual(board.tasks[task.id], { id: task.id, title: 'Add a ruler tool', status: 'todo', priority: 'normal' });
    await b.call('PATCH', `/api/tasks/${task.id}`, { body: { status: 'doing' } });
    const ch = (await b.call('GET', `/api/boards/${id}/changes?since=99`)).json;
    assert.equal(ch.tasks[task.id].status, 'doing');
    // a card shows a task too, and an unknown id says so
    await patch([{ op: 'add', item: { kind: 'card', taskId: task.id, x: 400, y: 0 } }, { op: 'add', item: { kind: 'card', taskId: 'DEV-9999', x: 700, y: 0 } }]);
    board = (await b.call('GET', `/api/boards/${id}`)).json;
    assert.equal(board.tasks['DEV-9999'].missing, true);
    // a private task of someone else is hidden from this viewer
    const priv = (await b.call('POST', '/api/tasks', { key: ANA, body: { title: 'secret', private: true } })).json;
    await patch([{ op: 'add', item: { kind: 'card', taskId: priv.id, x: 0, y: 400 } }]);
    assert.deepEqual((await b.call('GET', `/api/boards/${id}`)).json.tasks[priv.id], { id: priv.id, hidden: true });
    // an empty item gives no task; the history says where the task came from
    const e = (await patch([{ op: 'add', item: { kind: 'rect', x: 0, y: 800 } }])).json.items[0];
    assert.equal((await b.call('POST', `/api/boards/${id}/items/${e.id}/task`, { body: {} })).status, 400);
    assert.ok((await b.call('GET', `/api/boards/${id}/history`)).json.some((x) => x.change.includes(task.id)));
    // an agent may make the task too (it creates tasks anyway)
    const n2 = (await patch([note('agent follow-up')])).json.items[0];
    const byAgent = await b.call('POST', `/api/boards/${id}/items/${n2.id}/task`, { agent: true, body: {} });
    assert.equal(byAgent.status, 201);
    assert.equal(byAgent.json.task.source, 'claude');
  } finally { await b.close(); }
});

test('boards: presence shows who is editing what, for a few seconds, and never to oneself', async () => {
  const b = await boot();
  try {
    const id = await newBoard(b);
    const n = (await b.call('POST', `/api/boards/${id}/patch`, { body: { ops: [note('x', { x: 0, y: 0 })] } })).json.items[0];
    await b.call('GET', `/api/boards/${id}/changes?since=1&editing=${n.id}&cx=10&cy=20`, { key: ANA });
    const seen = (await b.call('GET', `/api/boards/${id}/changes?since=1`)).json.presence;
    assert.deepEqual(seen, [{ id: 'key:ana', name: 'ana', editing: n.id, cx: 10, cy: 20 }]);
    const mine = (await b.call('GET', `/api/boards/${id}/changes?since=1`, { key: ANA })).json.presence;
    assert.deepEqual(mine.map((p) => p.id), ['key:owner']);
  } finally { await b.close(); }
});
