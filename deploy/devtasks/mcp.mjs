#!/usr/bin/env node
/**
 * mcp.mjs — Claude Code's door into the dev-task service (stdio MCP server).
 *
 * Runs on the developer's machine, not on the server. Speaks MCP's
 * newline-delimited JSON-RPC by hand — five methods, no SDK dependency — and
 * forwards to the HTTPS API with the API key, marked `X-Devtasks-Actor: claude`
 * so the backlog shows which changes Claude made.
 *
 * Images come back as MCP image content, so Claude sees the screenshot itself;
 * every attachment is also saved under ~/.cache/lapin-devtasks/<id>/ so PDFs,
 * logs and videos can be opened with ordinary file tools.
 *
 * The working loop this tool is built for:
 *   changes_since   what happened since the last session (sent back? approved? answered?)
 *   claim_task      take a task — the server refuses one somebody else holds
 *   update_checklist tick the acceptance criteria as they are met
 *   update_task     status blocked needs blocked_reason (what it waits for)
 *   complete_task   commit + what changed + how to verify → status done
 * Claude never sets `done` by a bare status change and never `approved`:
 * a person approves or sends back. Enforced here and on the server.
 *
 * Files Claude attaches must come from the project or a temp directory —
 * never ~/.ssh, ~/.config, a .env: an attachment is a copy of a secret in a
 * second place.
 *
 * Env:
 *   DEVTASKS_URL      e.g. https://tasks.example
 *   DEVTASKS_API_KEY  or the file ~/.config/lapin-devtasks/key
 *   DEVTASKS_AGENT_NAME  optional, the name history shows (default "Claude Code"), e.g. "Codex"
 */
import fs from 'node:fs';
import fsp from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import readline from 'node:readline';

const BASE = (process.env.DEVTASKS_URL || '').replace(/\/$/, '');
const AGENT_NAME = (process.env.DEVTASKS_AGENT_NAME || '').trim(); // shown in history, e.g. "Codex"
const KEY_FILE = path.join(os.homedir(), '.config', 'lapin-devtasks', 'key');
const CACHE = path.join(os.homedir(), '.cache', 'lapin-devtasks');
const CLAUDE_STATUSES = ['todo', 'doing', 'blocked'];
const SINCE_FILE = path.join(CACHE, 'changes-since');
const MAX_INLINE_IMAGES = 6;
const MAX_INLINE_BYTES = 4 * 1024 * 1024;

function apiKey() {
  if (process.env.DEVTASKS_API_KEY) return process.env.DEVTASKS_API_KEY.trim();
  try { return fs.readFileSync(KEY_FILE, 'utf8').trim(); } catch { return ''; }
}

async function api(p, opts = {}) {
  if (!BASE) throw new Error('DEVTASKS_URL is not set');
  const key = apiKey();
  if (!key) throw new Error(`No API key — set DEVTASKS_API_KEY or write it to ${KEY_FILE}`);
  const res = await fetch(`${BASE}${p}`, {
    ...opts,
    headers: {
      Authorization: `Bearer ${key}`,
      'X-Devtasks-Actor': 'claude',
      ...(AGENT_NAME ? { 'X-Devtasks-Agent': AGENT_NAME } : {}),
      ...(opts.body ? { 'Content-Type': 'application/json' } : {}),
    },
  });
  if (!res.ok) {
    const body = await res.json().catch(() => ({}));
    throw new Error(`${res.status} ${body.error || res.statusText}`);
  }
  return opts.raw ? res : res.json();
}

const ATTACH_ROOTS = [process.cwd(), os.tmpdir(), '/private/tmp', '/tmp', CACHE].map(r => path.resolve(r));

function assertAttachable(p) {
  const abs = path.resolve(p);
  if (!ATTACH_ROOTS.some(r => abs === r || abs.startsWith(r + path.sep))) {
    throw new Error(`refusing to attach ${abs}: only files under the project or a temp directory`);
  }
  if (/(^|\/)(\.env[^/]*|\.git|node_modules)(\/|$)/.test(abs)) {
    throw new Error(`refusing to attach ${abs}`);
  }
  return abs;
}

async function readLocalFiles(paths = []) {
  return Promise.all(paths.map(async (p) => {
    const abs = assertAttachable(p);
    return { name: path.basename(abs), dataBase64: (await fsp.readFile(abs)).toString('base64') };
  }));
}

/** Download an attachment unless the cached copy already matches size + date. */
async function cachedFile(taskId, f) {
  const dir = path.join(CACHE, taskId);
  await fsp.mkdir(dir, { recursive: true });
  const local = path.join(dir, f.name);
  const stamp = `${local}.stamp`;
  const want = `${f.size}:${f.addedAt}`;
  try {
    if ((await fsp.readFile(stamp, 'utf8')) === want) return { local, bytes: await fsp.readFile(local) };
  } catch { /* not cached */ }
  const res = await api(`/api/tasks/${taskId}/files/${encodeURIComponent(f.name)}`, { raw: true });
  const bytes = Buffer.from(await res.arrayBuffer());
  await fsp.writeFile(local, bytes);
  await fsp.writeFile(stamp, want);
  return { local, bytes };
}

const text = (v) => ({ type: 'text', text: typeof v === 'string' ? v : JSON.stringify(v, null, 2) });

// ── Whiteboards as text ─────────────────────────────────────────────────────

const oneLine = (t, max = 200) => { const s = String(t || '').replace(/\n+/g, ' ⏎ '); return s.length > max ? `${s.slice(0, max - 1)}…` : s; };
const itemLine = (i, max = 200) => i.kind === 'connector'
  ? `${i.id} connector ${i.from.item ?? `(${i.from.x},${i.from.y})`} -> ${i.to.item ?? `(${i.to.x},${i.to.y})`}${i.text ? ` "${oneLine(i.text, 60)}"` : ''}`
  : `${i.id} ${i.kind} at (${Math.round(i.x)},${Math.round(i.y)}) ${Math.round(i.w)}x${Math.round(i.h)}${i.text ? ` "${oneLine(i.text, max)}"` : ''}${i.style?.color && i.style.color !== 'none' ? ` ${i.style.color}` : ''}${i.votes?.length ? ` votes:${i.votes.length}` : ''}${i.taskId ? ` task:${i.taskId}` : ''}`;

function describeBoard(b, fullText) {
  const items = b.items;
  const line = (i) => itemLine(i, fullText ? 5000 : 200);
  const frames = items.filter(i => i.kind === 'frame');
  const inFrame = new Map();
  for (const i of items) {
    if (i.kind === 'frame' || i.kind === 'connector') continue;
    const cx = i.x + i.w / 2; const cy = i.y + i.h / 2;
    const f = frames.find(fr => cx >= fr.x && cx <= fr.x + fr.w && cy >= fr.y && cy <= fr.y + fr.h);
    if (f) inFrame.set(i.id, f.id);
  }
  const out = [`Board ${b.id} "${b.name}"${b.archived ? ' (archived)' : ''} rev ${b.rev}, ${items.length} items. Coordinates: x right, y down.`];
  for (const f of frames) {
    out.push('', `FRAME ${line(f)}`);
    for (const i of items) if (inFrame.get(i.id) === f.id) out.push(`  ${line(i)}`);
  }
  const loose = items.filter(i => i.kind !== 'frame' && i.kind !== 'connector' && !inFrame.has(i.id));
  if (loose.length) out.push('', 'OUTSIDE FRAMES', ...loose.map(i => `  ${line(i)}`));
  const links = items.filter(i => i.kind === 'connector');
  if (links.length) out.push('', 'CONNECTORS', ...links.map(i => `  ${line(i)}`));
  const tasks = Object.values(b.tasks || {}).filter(t => t.title);
  if (tasks.length) out.push('', 'LINKED TASKS', ...tasks.map(t => `  ${t.id} [${t.status}] ${t.title}`));
  return out.join('\n');
}

const TOOLS = [
  {
    name: 'list_tasks',
    description: 'List dev tasks (bugs/features for Lapin). Open tasks by default, sorted urgent first.',
    inputSchema: {
      type: 'object',
      properties: {
        status: { type: 'string', enum: ['todo', 'doing', 'blocked', 'done', 'approved'] },
        type: { type: 'string', enum: ['bug', 'feature', 'task', 'question'] },
        q: { type: 'string', description: 'Free-text search over id, title, description, tags' },
        all: { type: 'boolean', description: 'Include approved (closed) tasks' },
        tag: { type: 'string', description: 'Only tasks with this tag' },
        person: { type: 'string', description: 'Only tasks for this person id (e.g. "key:ana")' },
      },
    },
    async run(a) {
      const qs = new URLSearchParams();
      if (a.status) qs.set('status', a.status);
      if (a.type) qs.set('type', a.type);
      if (a.q) qs.set('q', a.q);
      if (a.all) qs.set('all', '1');
      if (a.tag) qs.set('tag', a.tag);
      if (a.person) qs.set('person', a.person);
      return [text(await api(`/api/tasks?${qs}`))];
    },
  },
  {
    name: 'get_task',
    description: 'Full task: description, links, comments, history, context. Images are returned inline; all attachments are saved locally and their paths listed.',
    inputSchema: {
      type: 'object',
      properties: {
        id: { type: 'string', description: 'e.g. DEV-0042' },
        images: { type: 'boolean', description: 'Return image attachments inline (default true)' },
      },
      required: ['id'],
    },
    async run(a) {
      const t = await api(`/api/tasks/${encodeURIComponent(a.id)}`);
      const out = [];
      const images = [];
      for (const f of t.files) {
        const { local, bytes } = await cachedFile(t.id, f);
        f.localPath = local;
        const inlineable = /^image\/(png|jpeg|gif|webp)$/.test(f.mime) && bytes.length <= MAX_INLINE_BYTES;
        if (a.images !== false && inlineable && images.length < MAX_INLINE_IMAGES) {
          images.push({ type: 'image', data: bytes.toString('base64'), mimeType: f.mime });
        }
      }
      out.push(text(t), ...images);
      return out;
    },
  },
  {
    name: 'create_task',
    description: 'Create a dev task (e.g. a follow-up found while fixing something).',
    inputSchema: {
      type: 'object',
      properties: {
        title: { type: 'string' },
        description: { type: 'string' },
        type: { type: 'string', enum: ['bug', 'feature', 'task', 'question'] },
        priority: { type: 'string', enum: ['low', 'normal', 'high', 'urgent'] },
        tags: { type: 'array', items: { type: 'string' } },
        links: { type: 'array', items: { type: 'object', properties: { url: { type: 'string' }, label: { type: 'string' } }, required: ['url'] } },
        people: { type: 'array', items: { type: 'string' }, description: 'Who the task concerns: person ids from /api/meta people (e.g. "key:ana")' },
        due: { type: 'object', properties: { date: { type: 'string', description: 'YYYY-MM-DD' }, time: { type: 'string', description: 'HH:MM, server time zone' } }, required: ['date'] },
        repeat: { type: 'object', description: 'When finished, the next one is created one period later', properties: { every: { type: 'integer', minimum: 1 }, unit: { type: 'string', enum: ['day', 'week', 'month', 'year'] } }, required: ['unit'] },
        reminder: { type: 'object', description: 'Notify before the due date', properties: { before: { type: 'integer', minimum: 0 }, unit: { type: 'string', enum: ['minutes', 'hours', 'days'] } }, required: ['unit'] },
        private: { type: 'boolean', description: 'Only you (the key you act with) can see it' },
        checklist: { type: 'array', items: { type: 'string' }, description: 'Acceptance criteria — each a checkable statement' },
        file_paths: { type: 'array', items: { type: 'string' }, description: 'Local files to attach' },
      },
      required: ['title'],
    },
    async run(a) {
      const { file_paths, ...rest } = a;
      const t = await api('/api/tasks', { method: 'POST', body: JSON.stringify({ ...rest, files: await readLocalFiles(file_paths) }) });
      return [text(`Created ${t.id}`)];
    },
  },
  {
    name: 'update_task',
    description: 'Change fields of a task. Status may be todo, doing or blocked. Blocked REQUIRES blocked_reason (what the task waits for). To finish a task use complete_task, never a status change; approving is a person\'s decision.',
    inputSchema: {
      type: 'object',
      properties: {
        id: { type: 'string' },
        status: { type: 'string', enum: CLAUDE_STATUSES },
        blocked_reason: {
          type: 'object',
          description: 'Required with status blocked',
          properties: {
            kind: { type: 'string', enum: ['decision', 'access', 'provisioning', 'client', 'other'] },
            text: { type: 'string', description: 'Exactly what is missing' },
            waiting_on: { type: 'string', description: 'Who can unblock it (name or email)' },
          },
          required: ['kind', 'text'],
        },
        priority: { type: 'string', enum: ['low', 'normal', 'high', 'urgent'] },
        type: { type: 'string', enum: ['bug', 'feature', 'task', 'question'] },
        title: { type: 'string' },
        description: { type: 'string' },
        tags: { type: 'array', items: { type: 'string' } },
        links: { type: 'array', items: { type: 'object', properties: { url: { type: 'string' }, label: { type: 'string' } }, required: ['url'] } },
        people: { type: 'array', items: { type: 'string' }, description: 'Who the task concerns: person ids from /api/meta people (e.g. "key:ana")' },
        due: { type: 'object', properties: { date: { type: 'string', description: 'YYYY-MM-DD' }, time: { type: 'string', description: 'HH:MM, server time zone' } }, required: ['date'] },
        repeat: { type: 'object', description: 'When finished, the next one is created one period later', properties: { every: { type: 'integer', minimum: 1 }, unit: { type: 'string', enum: ['day', 'week', 'month', 'year'] } }, required: ['unit'] },
        reminder: { type: 'object', description: 'Notify before the due date', properties: { before: { type: 'integer', minimum: 0 }, unit: { type: 'string', enum: ['minutes', 'hours', 'days'] } }, required: ['unit'] },
        private: { type: 'boolean', description: 'Only you (the key you act with) can see it' },
      },
      required: ['id'],
    },
    async run(a) {
      const { id, blocked_reason, ...patch } = a;
      if (patch.status && !CLAUDE_STATUSES.includes(patch.status)) {
        throw new Error(patch.status === 'done'
          ? 'Use complete_task to finish a task (commit, changes, verify steps)'
          : `Claude may not set status "${patch.status}" — approving is a person's decision`);
      }
      if (blocked_reason) {
        patch.blocked = { kind: blocked_reason.kind, text: blocked_reason.text, waitingOn: blocked_reason.waiting_on };
      }
      const t = await api(`/api/tasks/${encodeURIComponent(id)}`, { method: 'PATCH', body: JSON.stringify(patch) });
      return [text(`${t.id} updated — status ${t.status}`)];
    },
  },
  {
    name: 'claim_task',
    description: 'Take a task before working on it: you become its assignee and a todo task moves to doing. Refused if somebody else holds it — then pick another task or ask the person.',
    inputSchema: { type: 'object', properties: { id: { type: 'string' } }, required: ['id'] },
    async run(a) {
      const t = await api(`/api/tasks/${encodeURIComponent(a.id)}/claim`, { method: 'POST', body: '{}' });
      return [text(`${t.id} is yours — status ${t.status}`)];
    },
  },
  {
    name: 'release_task',
    description: 'Give a task back (you stop working on it and nobody holds it).',
    inputSchema: { type: 'object', properties: { id: { type: 'string' } }, required: ['id'] },
    async run(a) {
      const t = await api(`/api/tasks/${encodeURIComponent(a.id)}/release`, { method: 'POST', body: '{}' });
      return [text(`${t.id} released`)];
    },
  },
  {
    name: 'update_checklist',
    description: 'Acceptance criteria of a task: add items, tick/untick them by id (c1, c2… from get_task), remove items. Tick an item only when it is actually met.',
    inputSchema: {
      type: 'object',
      properties: {
        id: { type: 'string' },
        add: { type: 'array', items: { type: 'string' } },
        check: { type: 'array', items: { type: 'string' }, description: 'Item ids to tick' },
        uncheck: { type: 'array', items: { type: 'string' }, description: 'Item ids to untick' },
        remove: { type: 'array', items: { type: 'string' }, description: 'Item ids to remove' },
      },
      required: ['id'],
    },
    async run(a) {
      const set = [...(a.check ?? []).map(id => ({ id, done: true })), ...(a.uncheck ?? []).map(id => ({ id, done: false }))];
      const t = await api(`/api/tasks/${encodeURIComponent(a.id)}/checklist`, {
        method: 'POST', body: JSON.stringify({ add: a.add ?? [], set, remove: a.remove ?? [] }),
      });
      const done = t.checklist.filter(c => c.done).length;
      return [text(`${t.id} checklist ${done}/${t.checklist.length}\n${t.checklist.map(c => `${c.done ? '☑' : '☐'} ${c.id} ${c.text}`).join('\n')}`)];
    },
  },
  {
    name: 'complete_task',
    description: 'Finish a task: status becomes done (waiting for a person to approve or send back). Give the commit hash, what changed, and the steps a person follows to verify it. The only way Claude sets done.',
    inputSchema: {
      type: 'object',
      properties: {
        id: { type: 'string' },
        commit: { type: 'string', description: 'Git commit hash of the fix (omit only if nothing was committed)' },
        changes: { type: 'string', description: 'What was changed and why, Markdown allowed' },
        verify_steps: { type: 'array', items: { type: 'string' }, description: 'Concrete steps for a person to check it, in order' },
      },
      required: ['id', 'changes', 'verify_steps'],
    },
    async run(a) {
      const t = await api(`/api/tasks/${encodeURIComponent(a.id)}/handoff`, {
        method: 'POST', body: JSON.stringify({ commit: a.commit, changes: a.changes, verify: a.verify_steps }),
      });
      return [text(`${t.id} is done — waiting for a person to approve`)];
    },
  },
  {
    name: 'changes_since',
    description: 'What happened in the backlog since a time: new tasks, status changes, comments, approvals and send-backs (oldest first). Without `since` it continues from the last call on this machine — call it at the start of a session.',
    inputSchema: {
      type: 'object',
      properties: {
        since: { type: 'string', description: 'ISO date/time; default = last call (first call: the last 7 days)' },
      },
    },
    async run(a) {
      let since = a.since;
      if (!since) {
        try { since = (await fsp.readFile(SINCE_FILE, 'utf8')).trim(); } catch { since = new Date(Date.now() - 7 * 86400_000).toISOString(); }
      }
      const r = await api(`/api/changes?since=${encodeURIComponent(since)}`);
      await fsp.mkdir(CACHE, { recursive: true });
      await fsp.writeFile(SINCE_FILE, r.now);
      if (!r.events.length) return [text(`Nothing since ${r.since}.`)];
      const lines = r.events.map(e => `${e.at} ${e.id} [${e.status}] ${e.name || e.by} — ${e.kind === 'change' ? e.text : `${e.kind}: ${e.text}`}`);
      return [text(`${r.events.length} event(s) since ${r.since}${r.truncated ? ' (truncated to the latest)' : ''}:\n${lines.join('\n')}`)];
    },
  },
  {
    name: 'add_comment',
    description: 'Comment on a task (what was found, what was fixed, which commit).',
    inputSchema: {
      type: 'object',
      properties: { id: { type: 'string' }, text: { type: 'string' } },
      required: ['id', 'text'],
    },
    async run(a) {
      await api(`/api/tasks/${encodeURIComponent(a.id)}/comments`, { method: 'POST', body: JSON.stringify({ text: a.text }) });
      return [text('Comment added')];
    },
  },
  {
    name: 'list_boards',
    description: 'List the whiteboards (brainstorming boards): id, name, item count, last change. Boards are shared with the whole team.',
    inputSchema: { type: 'object', properties: { archived: { type: 'boolean', description: 'List archived boards instead' } } },
    async run(a) {
      const list = await api(`/api/boards${a.archived ? '?archived=1' : ''}`);
      if (!list.length) return [text('No boards.')];
      return [text(list.map(b => `${b.id}  "${b.name}"  ${b.itemCount} items  rev ${b.rev}  changed ${b.updatedAt}`).join('\n'))];
    },
  },
  {
    name: 'get_board',
    description: 'Read a whiteboard as compact text: every item with its id, kind, position (x,y), size, text, colour, votes and linked task; frames list what they contain; connectors show what they join. Read it before adding or connecting, so you build on the team\'s ideas instead of repeating them.',
    inputSchema: {
      type: 'object',
      properties: { board: { type: 'string', description: 'e.g. B-001' }, full_text: { type: 'boolean', description: 'Do not shorten long texts (default: 200 characters)' } },
      required: ['board'],
    },
    async run(a) {
      const b = await api(`/api/boards/${encodeURIComponent(a.board)}`);
      return [text(describeBoard(b, a.full_text))];
    },
  },
  {
    name: 'create_board',
    description: 'Start a new whiteboard for a brainstorm. Check list_boards first: use an existing board when one fits.',
    inputSchema: { type: 'object', properties: { name: { type: 'string' } }, required: ['name'] },
    async run(a) {
      const b = await api('/api/boards', { method: 'POST', body: JSON.stringify({ name: a.name }) });
      return [text(`Created ${b.id} "${b.name}"`)];
    },
  },
  {
    name: 'add_board_items',
    description: 'Add notes (or text, rectangles, ellipses, frames) to a board. Without x/y each item is placed automatically in free space, or inside the frame named by `frame`. Keep one idea per note, short. Returns the new ids with their positions, ready for connect_items.',
    inputSchema: {
      type: 'object',
      properties: {
        board: { type: 'string' },
        items: {
          type: 'array',
          items: {
            type: 'object',
            properties: {
              kind: { type: 'string', enum: ['note', 'text', 'rect', 'ellipse', 'frame'], description: 'default note' },
              text: { type: 'string', description: 'up to 5000 characters (a frame\'s name: 200)' },
              x: { type: 'number' }, y: { type: 'number' }, w: { type: 'number' }, h: { type: 'number' },
              color: { type: 'string', description: 'fill, #rrggbb (notes: #fde68a yellow, #fbcfe8 pink, #bbf7d0 green, #bfdbfe blue, #fed7aa orange, #ddd6fe purple)' },
              frame: { type: 'string', description: 'id of a frame to place the item in (when x/y are not given)' },
            },
          },
        },
      },
      required: ['board', 'items'],
    },
    async run(a) {
      const ops = (a.items || []).map((i) => ({
        op: 'add',
        ...(i.frame ? { in: i.frame } : {}),
        item: {
          kind: i.kind || 'note', text: i.text ?? '',
          ...['x', 'y', 'w', 'h'].reduce((o, k) => (i[k] !== undefined ? { ...o, [k]: i[k] } : o), {}),
          ...(i.color ? { style: { color: i.color } } : {}),
        },
      }));
      const r = await api(`/api/boards/${encodeURIComponent(a.board)}/patch`, { method: 'POST', body: JSON.stringify({ ops }) });
      return [text(`Added ${r.items.length} item(s), board rev ${r.rev}:\n${r.items.map(i => itemLine(i)).join('\n')}`)];
    },
  },
  {
    name: 'connect_items',
    description: 'Draw an arrow between two items of a board (by id), with an optional label. It follows the items when people move them.',
    inputSchema: {
      type: 'object',
      properties: {
        board: { type: 'string' }, from: { type: 'string', description: 'item id' }, to: { type: 'string', description: 'item id' },
        label: { type: 'string', description: 'short, e.g. "blocks", "leads to"' },
        head: { type: 'string', enum: ['end', 'both', 'none'], description: 'default end' },
        dashed: { type: 'boolean' },
      },
      required: ['board', 'from', 'to'],
    },
    async run(a) {
      const style = { ...(a.head ? { head: a.head } : {}), ...(a.dashed ? { dash: 'dashed' } : {}) };
      const r = await api(`/api/boards/${encodeURIComponent(a.board)}/patch`, {
        method: 'POST',
        body: JSON.stringify({ ops: [{ op: 'add', item: { kind: 'connector', from: { item: a.from }, to: { item: a.to }, text: a.label ?? '', ...(Object.keys(style).length ? { style } : {}) } }] }),
      });
      return [text(r.items.length ? `Connected ${a.from} -> ${a.to} (${r.items[0].id})` : `Not connected: ${a.from} or ${a.to} is not on the board`)];
    },
  },
  {
    name: 'update_board_item',
    description: 'Change one item on a board: its text, position, size or colour. Only what you name changes, so it does not overwrite what others did to the item meanwhile. You cannot delete items or vote: a person does that.',
    inputSchema: {
      type: 'object',
      properties: {
        board: { type: 'string' }, id: { type: 'string', description: 'item id' }, text: { type: 'string' },
        x: { type: 'number' }, y: { type: 'number' }, w: { type: 'number' }, h: { type: 'number' }, color: { type: 'string', description: '#rrggbb' },
      },
      required: ['board', 'id'],
    },
    async run(a) {
      const set = {};
      for (const k of ['text', 'x', 'y', 'w', 'h']) if (a[k] !== undefined) set[k] = a[k];
      if (a.color) set.style = { color: a.color };
      if (!Object.keys(set).length) throw new Error('nothing to change: give text, x, y, w, h or color');
      const r = await api(`/api/boards/${encodeURIComponent(a.board)}/patch`, { method: 'POST', body: JSON.stringify({ ops: [{ op: 'update', id: a.id, set }] }) });
      return [text(r.items.length ? `Updated ${itemLine(r.items[0])}` : `No item ${a.id} on ${a.board} (deleted meanwhile?)`)];
    },
  },
  {
    name: 'task_from_note',
    description: 'Turn a note into a dev task: the task gets the note\'s text, the note shows the task\'s status from then on, and both link to each other. Search the backlog first (list_tasks) to avoid a duplicate.',
    inputSchema: {
      type: 'object',
      properties: {
        board: { type: 'string' }, id: { type: 'string', description: 'note id' },
        type: { type: 'string', enum: ['bug', 'feature', 'task', 'question'] }, priority: { type: 'string', enum: ['low', 'normal', 'high', 'urgent'] },
      },
      required: ['board', 'id'],
    },
    async run(a) {
      const r = await api(`/api/boards/${encodeURIComponent(a.board)}/items/${encodeURIComponent(a.id)}/task`, {
        method: 'POST', body: JSON.stringify({ ...(a.type ? { type: a.type } : {}), ...(a.priority ? { priority: a.priority } : {}) }),
      });
      return [text(`Created ${r.task.id} "${r.task.title}" from note ${a.id}`)];
    },
  },
  {
    name: 'attach_files',
    description: 'Attach local files (screenshots, logs) to a task.',
    inputSchema: {
      type: 'object',
      properties: { id: { type: 'string' }, file_paths: { type: 'array', items: { type: 'string' } } },
      required: ['id', 'file_paths'],
    },
    async run(a) {
      const added = await api(`/api/tasks/${encodeURIComponent(a.id)}/files`, {
        method: 'POST', body: JSON.stringify({ files: await readLocalFiles(a.file_paths) }),
      });
      return [text(`Attached: ${added.map(f => f.name).join(', ')}`)];
    },
  },
];

// ── JSON-RPC over stdio ─────────────────────────────────────────────────────

const write = (msg) => process.stdout.write(JSON.stringify({ jsonrpc: '2.0', ...msg }) + '\n');

async function onMessage(msg) {
  const { id, method, params } = msg;
  if (id === undefined) return; // notification (e.g. notifications/initialized)
  try {
    if (method === 'initialize') {
      return write({ id, result: {
        protocolVersion: params?.protocolVersion || '2025-06-18',
        capabilities: { tools: {} },
        serverInfo: { name: 'lapin-devtasks', version: '1.0.0' },
      } });
    }
    if (method === 'ping') return write({ id, result: {} });
    if (method === 'tools/list') {
      return write({ id, result: { tools: TOOLS.map(({ run, ...t }) => t) } });
    }
    if (method === 'tools/call') {
      const tool = TOOLS.find(t => t.name === params?.name);
      if (!tool) return write({ id, error: { code: -32602, message: `unknown tool ${params?.name}` } });
      try {
        return write({ id, result: { content: await tool.run(params.arguments || {}) } });
      } catch (err) {
        return write({ id, result: { content: [text(`Error: ${err.message}`)], isError: true } });
      }
    }
    write({ id, error: { code: -32601, message: `method not found: ${method}` } });
  } catch (err) {
    write({ id, error: { code: -32603, message: err.message } });
  }
}

readline.createInterface({ input: process.stdin }).on('line', (line) => {
  if (!line.trim()) return;
  let msg;
  try { msg = JSON.parse(line); } catch { return; }
  void onMessage(msg);
});
