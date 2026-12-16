/**
 * store.mjs — the dev-task backlog, kept as plain files.
 *
 * Lapin's own development backlog: bugs from the in-app reports, things we
 * decide to do, notes for the developer and for AI agents (Claude Code, Codex).
 *
 * ── Why files and not a database ────────────────────────────────────────────
 *
 * One directory per task — `tasks/DEV-0042/task.json` plus `files/` beside it.
 * The point of the whole tool is that a task can be read straight off the
 * server: `ssh … cat /data/tasks/DEV-0042/task.json`, and
 * the screenshot sits next to it. A backlog this size (hundreds, not millions)
 * loses nothing by being files, and gains a backup that is just `tar`.
 *
 * ── Writes ──────────────────────────────────────────────────────────────────
 *
 * Every mutation runs through one promise chain, so two requests can never
 * interleave a read-modify-write on the same task.json (no lost updates). Each file is
 * written to a temp name and renamed, so a crash mid-write leaves the old
 * version, never half a JSON document.
 *
 * Lives apart from the HTTP server so it can be tested without a socket.
 */
import fsp from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import {
  cleanDue, cleanRepeat, cleanReminder, cleanPeople, canSee, personOf, nextDue, reminderAt, dueKey, zonedToday,
} from './schedule.mjs';

/**
 * The board's columns, in order. `done` = the work is finished and waiting for
 * a person to check it; `approved` = a person checked it. Claude may move a
 * task up to `done`, never to `approved`.
 */
export const STATUSES = ['todo', 'doing', 'blocked', 'done', 'approved'];
/** Statuses that mean "nothing left to do" — hidden from the default list, and a person's call. */
export const CLOSED_STATUSES = ['approved'];
/**
 * The first vocabulary (until 2026-10-27), still accepted on input so an old
 * copy of mcp.mjs on a colleague's machine keeps working. `done` is NOT in
 * here: it exists in both vocabularies and on input it means the new `done`.
 */
export const LEGACY_STATUS = { new: 'todo', testing: 'done', rejected: 'approved' };
/** What the old vocabulary meant on disk — used once, by the migration in init(). */
const MIGRATE_STATUS = { new: 'todo', testing: 'done', done: 'approved', rejected: 'approved' };
export const normalizeStatus = (s) => (typeof s === 'string' && LEGACY_STATUS[s]) || s;
export const TYPES = ['bug', 'feature', 'task', 'question'];
/** What a blocked task waits for — shown on the card, so it can be chased. */
export const BLOCK_KINDS = ['decision', 'access', 'provisioning', 'client', 'other'];
export const MAX_CHECKLIST = 50;
export const MAX_VERIFY_STEPS = 20;
export const PRIORITIES = ['low', 'normal', 'high', 'urgent'];
export const SOURCES = ['app', 'manual', 'claude'];

export const ID_RE = /^DEV-\d{4,6}$/;
export const MAX_TITLE = 200;
export const MAX_TEXT = 50_000;
export const MAX_FILE_BYTES = 15 * 1024 * 1024;
export const MAX_FILES_PER_REQUEST = 10;
export const MAX_LINKS = 50;
export const MAX_TAGS = 20;

export class StoreError extends Error {
  /** @param {number} status HTTP status the server should answer with. */
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

const bad = (msg) => new StoreError(400, msg);

export function cleanText(v, max, field) {
  if (v == null) return '';
  if (typeof v !== 'string') throw bad(`${field} must be a string`);
  const s = v.replace(/\r\n/g, '\n').trim();
  if (s.length > max) throw bad(`${field} is longer than ${max} characters`);
  return s;
}

function pick(v, allowed, fallback, field) {
  if (v == null || v === '') return fallback;
  if (!allowed.includes(v)) throw bad(`${field} must be one of ${allowed.join(', ')}`);
  return v;
}

/** For updates: the field was named, so it must carry a real value. */
function pickRequired(v, allowed, field) {
  if (v == null || v === '') throw bad(`${field} cannot be empty`);
  return pick(v, allowed, undefined, field);
}

/** http(s) only — a `javascript:` link rendered in the UI would be an XSS. */
export function cleanLinks(v) {
  if (v == null) return [];
  if (!Array.isArray(v)) throw bad('links must be an array');
  if (v.length > MAX_LINKS) throw bad(`at most ${MAX_LINKS} links`);
  return v.map((l, i) => {
    const url = typeof l === 'string' ? l : l?.url;
    const label = typeof l === 'string' ? '' : (l?.label ?? '');
    let parsed;
    try { parsed = new URL(String(url)); } catch { throw bad(`links[${i}] is not a URL`); }
    if (parsed.protocol !== 'https:' && parsed.protocol !== 'http:') throw bad(`links[${i}] must be http(s)`);
    return { label: cleanText(label, 200, `links[${i}].label`), url: parsed.toString() };
  });
}

/** `{ kind, text, waitingOn }` — a blocked task must say what it waits for. */
function cleanBlocked(v) {
  if (!v || typeof v !== 'object') throw bad('blocked needs a reason: { kind, text, waitingOn? }');
  const kind = pickRequired(v.kind, BLOCK_KINDS, 'blocked.kind');
  const text = cleanText(v.text, 1000, 'blocked.text');
  if (!text) throw bad('blocked.text is required — say what the task waits for');
  return { kind, text, waitingOn: cleanText(v.waitingOn, 200, 'blocked.waitingOn') };
}

function cleanChecklistTexts(v, field) {
  if (v == null) return [];
  if (!Array.isArray(v)) throw bad(`${field} must be an array of strings`);
  return v.map((x, i) => cleanText(typeof x === 'string' ? x : x?.text, 300, `${field}[${i}]`)).filter(Boolean);
}

function cleanTags(v) {
  if (v == null) return [];
  if (!Array.isArray(v)) throw bad('tags must be an array');
  if (v.length > MAX_TAGS) throw bad(`at most ${MAX_TAGS} tags`);
  return [...new Set(v.map((t, i) => cleanText(t, 40, `tags[${i}]`).toLowerCase()).filter(Boolean))];
}

/**
 * A file name that is safe as a path segment on the server and still readable.
 * Keeps letters (any script), digits, dot, dash, underscore, space.
 */
export function safeFileName(name) {
  const base = path.basename(String(name || 'file'))
    .normalize('NFC')
    .replace(/[^\p{L}\p{N}._ -]+/gu, '_')
    .replace(/^\.+/, '')
    .slice(0, 120)
    .trim();
  return base || 'file';
}

const MIME_BY_EXT = {
  png: 'image/png', jpg: 'image/jpeg', jpeg: 'image/jpeg', gif: 'image/gif', webp: 'image/webp',
  heic: 'image/heic', pdf: 'application/pdf', txt: 'text/plain', log: 'text/plain', json: 'application/json',
  csv: 'text/csv', md: 'text/markdown', zip: 'application/zip', mp4: 'video/mp4', mov: 'video/quicktime',
  eml: 'message/rfc822', xlsx: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
  docx: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
};

export function mimeFor(name) {
  const ext = String(name).split('.').pop()?.toLowerCase() ?? '';
  return MIME_BY_EXT[ext] ?? 'application/octet-stream';
}

/** `{ name, dataBase64 }[]` → decoded, size-checked uploads. */
export function decodeUploads(v) {
  if (v == null) return [];
  if (!Array.isArray(v)) throw bad('files must be an array');
  if (v.length > MAX_FILES_PER_REQUEST) throw bad(`at most ${MAX_FILES_PER_REQUEST} files per request`);
  return v.map((f, i) => {
    if (!f || typeof f.dataBase64 !== 'string') throw bad(`files[${i}].dataBase64 is required`);
    const raw = f.dataBase64.replace(/^data:[^;,]+;base64,/, '');
    const bytes = Buffer.from(raw, 'base64');
    if (bytes.length === 0) throw bad(`files[${i}] is empty`);
    if (bytes.length > MAX_FILE_BYTES) throw bad(`files[${i}] is larger than ${MAX_FILE_BYTES / 1024 / 1024} MB`);
    return { name: safeFileName(f.name), bytes };
  });
}

export async function writeAtomic(file, data) {
  const tmp = `${file}.${crypto.randomBytes(4).toString('hex')}.tmp`;
  await fsp.writeFile(tmp, data);
  await fsp.rename(tmp, file);
}

export async function readJson(file, fallback) {
  try {
    return JSON.parse(await fsp.readFile(file, 'utf8'));
  } catch (err) {
    if (err.code === 'ENOENT') return fallback;
    throw err;
  }
}

/** Short list-view shape: everything but the long text and the history. */
export function summarize(task) {
  const list = task.checklist ?? [];
  return {
    id: task.id,
    title: task.title,
    type: task.type,
    status: task.status,
    priority: task.priority,
    source: task.source,
    tags: task.tags,
    reporter: task.reporter,
    fileCount: task.files.length,
    linkCount: task.links.length,
    commentCount: task.comments.length,
    assignee: task.assignee ?? null,
    people: task.people ?? [],
    due: task.due ?? null,
    repeat: task.repeat ?? null,
    reminder: task.reminder ?? null,
    private: !!task.private,
    owner: task.owner ?? null,
    checklist: list.length ? { done: list.filter(c => c.done).length, total: list.length } : null,
    blocked: task.status === 'blocked' ? (task.blocked ?? null) : null,
    handoff: task.handoff ? { by: task.handoff.by, name: task.handoff.name, at: task.handoff.at } : null,
    review: task.review ?? null,
    createdAt: task.createdAt,
    updatedAt: task.updatedAt,
  };
}

const PRIORITY_RANK = { urgent: 0, high: 1, normal: 2, low: 3 };

/**
 * @param {string} dir  root data directory (created if missing)
 * @param {{ now?: () => Date }} [opts]  injectable clock for tests
 */
export function createStore(dir, opts = {}) {
  const now = () => (opts.now ? opts.now() : new Date()).toISOString();
  const tasksDir = path.join(dir, 'tasks');
  const counterFile = path.join(dir, 'counter.json');
  const schemaFile = path.join(dir, 'schema.json');
  let chain = Promise.resolve();

  /** Serialize every mutation — see the header. */
  const exclusive = (fn) => {
    const run = chain.then(fn, fn);
    chain = run.catch(() => {});
    return run;
  };

  const taskDir = (id) => {
    if (!ID_RE.test(id)) throw new StoreError(404, 'no such task');
    return path.join(tasksDir, id);
  };
  const taskFile = (id) => path.join(taskDir(id), 'task.json');

  async function load(id) {
    const t = await readJson(taskFile(id), null);
    if (!t) throw new StoreError(404, 'no such task');
    t.status = normalizeStatus(t.status);
    return t;
  }

  const save = (t) => writeAtomic(taskFile(t.id), JSON.stringify(t, null, 2) + '\n');

  async function existingIds() {
    try {
      return (await fsp.readdir(tasksDir)).filter(n => ID_RE.test(n));
    } catch (err) {
      if (err.code === 'ENOENT') return [];
      throw err;
    }
  }

  /**
   * The counter is a hint, the directory is the truth. A counter.json restored
   * from an older backup (or lost) must never hand out an id that already has
   * a folder — that would overwrite someone's task. So the next id is the max
   * of the counter and what is on disk, and create() refuses an existing dir.
   */
  async function nextId() {
    const c = await readJson(counterFile, { next: 1 });
    const onDisk = (await existingIds()).reduce((m, n) => Math.max(m, Number(n.slice(4))), 0);
    const n = Math.max(Number(c.next) || 1, onDisk + 1);
    await writeAtomic(counterFile, JSON.stringify({ next: n + 1 }) + '\n');
    return `DEV-${String(n).padStart(4, '0')}`;
  }

  /** Writes uploads into the task's files/, never overwriting an existing name. */
  async function storeFiles(t, uploads, by) {
    const filesDir = path.join(taskDir(t.id), 'files');
    await fsp.mkdir(filesDir, { recursive: true });
    const taken = new Set(t.files.map(f => f.name.toLowerCase()));
    const added = [];
    for (const u of uploads) {
      let name = u.name;
      const dot = name.lastIndexOf('.');
      const stem = dot > 0 ? name.slice(0, dot) : name;
      const ext = dot > 0 ? name.slice(dot) : '';
      for (let n = 2; taken.has(name.toLowerCase()); n++) name = `${stem}-${n}${ext}`;
      taken.add(name.toLowerCase());
      await writeAtomic(path.join(filesDir, name), u.bytes);
      const meta = { name, size: u.bytes.length, mime: mimeFor(name), addedAt: now(), addedBy: by };
      t.files.push(meta);
      added.push(meta);
    }
    return added;
  }

  /**
   * A repeating task that reaches done or approved brings its next one into
   * the To do column, due one period later. Once per task: `nextId` records
   * it, so approving after done, or a second done, does not spawn twice.
   * Runs inside the caller's exclusive section.
   */
  async function repeatIfFinished(t, at, by) {
    if (!t.repeat || t.nextId || !['done', 'approved'].includes(t.status)) return;
    const id = await nextId();
    const due = nextDue(t.due, t.repeat, zonedToday(new Date(at)));
    const n = {
      id, title: t.title, description: t.description, type: t.type, status: 'todo', priority: t.priority,
      source: t.source, tags: [...t.tags], links: [...t.links], context: { ...t.context },
      reporter: t.reporter, assignee: null, people: [...(t.people ?? [])], due, repeat: t.repeat,
      reminder: t.reminder, private: !!t.private, owner: t.owner, remindedFor: '', previousId: t.id,
      checklist: (t.checklist ?? []).map(c => ({ ...c, done: false })),
      blocked: null, handoff: null, review: null, files: [], comments: [], history: [],
      createdAt: at, updatedAt: at,
    };
    n.history.push({ at, by: by.email, change: `created — repeats ${t.id} (every ${t.repeat.every} ${t.repeat.unit})` });
    await fsp.mkdir(taskDir(id));
    await save(n);
    t.nextId = id;
    t.history.push({ at, by: by.email, change: `next repeat: ${id}, due ${due.date}` });
  }

  return {
    dir,

    /**
     * Reminders that are due: open tasks with a reminder whose moment has
     * come and that were not reminded about for this due date yet. Each one is
     * marked as reminded before it is returned, so a crash between marking
     * and sending loses a reminder rather than sending it twice every tick.
     */
    dueReminders(at = new Date()) {
      return exclusive(async () => {
        const out = [];
        for (const id of await existingIds()) {
          const t = await readJson(taskFile(id), null);
          if (!t || !t.reminder || !t.due?.date) continue;
          if (['done', 'approved'].includes(normalizeStatus(t.status))) continue;
          const key = dueKey(t.due);
          if (t.remindedFor === key) continue;
          const when = reminderAt(t.due, t.reminder);
          if (!when || when > at) continue;
          t.remindedFor = key;
          await save(t);
          out.push(t);
        }
        return out;
      });
    },

    async init() {
      await fsp.mkdir(tasksDir, { recursive: true });
      // One-time move to the board's statuses. Must run exactly once: the old
      // `done` (closed) becomes `approved`, and a second pass would turn every
      // new `done` into `approved` too. schema.json records that it ran.
      const schema = await readJson(schemaFile, { statuses: 1 });
      if (schema.statuses >= 2) return;
      await exclusive(async () => {
        const at = now();
        for (const id of await existingIds()) {
          const t = await readJson(taskFile(id), null);
          const to = t && MIGRATE_STATUS[t.status];
          if (!to || to === t.status) continue;
          t.history.push({ at, by: 'system', change: `status: ${t.status} → ${to} (board columns)` });
          t.status = to;
          await save(t);
        }
        await writeAtomic(schemaFile, JSON.stringify({ ...schema, statuses: 2 }) + '\n');
      });
    },

    /**
     * @param {{ status?: string, type?: string, q?: string, includeClosed?: boolean }} [filter]
     */
    /** `filter.viewer` (personOf) hides other people's private tasks; `filter.person`/`tag` narrow the list. */
    async list(filter = {}) {
      const tasks = (await Promise.all(
        (await existingIds()).map(n => readJson(path.join(tasksDir, n, 'task.json'), null)),
      )).filter(Boolean).map(t => ({ ...t, status: normalizeStatus(t.status) }));
      const status = filter.status ? normalizeStatus(filter.status) : undefined;
      const q = (filter.q ?? '').trim().toLowerCase();
      return tasks
        .filter(t => (status ? t.status === status
          : filter.includeClosed || !CLOSED_STATUSES.includes(t.status)))
        .filter(t => !filter.type || t.type === filter.type)
        .filter(t => canSee(t, filter.viewer))
        .filter(t => !filter.tag || (t.tags ?? []).includes(String(filter.tag).toLowerCase()))
        .filter(t => !filter.person || (t.people ?? []).some(p => p.id === String(filter.person).toLowerCase())
          || t.owner === String(filter.person).toLowerCase())
        .filter(t => !q || `${t.id} ${t.title} ${t.description} ${t.tags.join(' ')}`.toLowerCase().includes(q))
        .sort((a, b) => (PRIORITY_RANK[a.priority] - PRIORITY_RANK[b.priority])
          || b.createdAt.localeCompare(a.createdAt))
        .map(summarize);
    },

    get: (id) => load(id),

    /** Every tag in use on tasks this viewer can see — the suggestions in the UI. */
    async allTags(viewer) {
      const tasks = (await Promise.all(
        (await existingIds()).map(n => readJson(path.join(tasksDir, n, 'task.json'), null)),
      )).filter(Boolean).filter(t => canSee(t, viewer));
      return [...new Set(tasks.flatMap(t => t.tags ?? []))].sort();
    },

    /**
     * @param {object} input  { title, description, type, priority, tags, links, context, files }
     * @param {{ email: string, name?: string }} by
     * @param {string} source one of SOURCES
     */
    create(input, by, source = 'manual') {
      const title = cleanText(input.title, MAX_TITLE, 'title');
      if (!title) throw bad('title is required');
      const task = {
        title,
        description: cleanText(input.description, MAX_TEXT, 'description'),
        type: pick(input.type, TYPES, 'task', 'type'),
        status: 'todo',
        priority: pick(input.priority, PRIORITIES, 'normal', 'priority'),
        source: pick(source, SOURCES, 'manual', 'source'),
        tags: cleanTags(input.tags),
        links: cleanLinks(input.links),
        context: input.context && typeof input.context === 'object'
          ? Object.fromEntries(Object.entries(input.context)
            .filter(([, v]) => typeof v === 'string' && v.length <= 500)
            .slice(0, 20))
          : {},
        reporter: { email: by.email, name: by.name ?? by.email },
        assignee: null,
        people: cleanPeople(input.people),
        due: cleanDue(input.due),
        repeat: cleanRepeat(input.repeat),
        reminder: cleanReminder(input.reminder),
        // A private task has an owner; it is that person's alone (see schedule.mjs).
        private: input.private === true,
        owner: personOf(by),
        remindedFor: '',
        checklist: cleanChecklistTexts(input.checklist, 'checklist').slice(0, MAX_CHECKLIST)
          .map((text, i) => ({ id: `c${i + 1}`, text, done: false })),
        blocked: null,
        handoff: null,
        review: null,
        files: [],
        comments: [],
        history: [],
      };
      const uploads = decodeUploads(input.files);
      return exclusive(async () => {
        const id = await nextId();
        const at = now();
        const t = { id, ...task, createdAt: at, updatedAt: at };
        t.history.push({ at, by: by.email, change: 'created' });
        await fsp.mkdir(taskDir(id)); // not recursive: EEXIST here means a bug, never overwrite
        await storeFiles(t, uploads, by.email);
        if (t.files.length) {
          t.history.push({ at, by: by.email, change: `files: +${t.files.map(f => f.name).join(', ')}` });
        }
        await save(t);
        return t;
      });
    },

    /** Partial update of the editable fields; every change lands in history. */
    update(id, patch, by) {
      const next = {};
      if (patch.title !== undefined) {
        next.title = cleanText(patch.title, MAX_TITLE, 'title');
        if (!next.title) throw bad('title cannot be empty');
      }
      if (patch.description !== undefined) next.description = cleanText(patch.description, MAX_TEXT, 'description');
      if (patch.status !== undefined) next.status = pickRequired(normalizeStatus(patch.status), STATUSES, 'status');
      if (patch.type !== undefined) next.type = pickRequired(patch.type, TYPES, 'type');
      if (patch.priority !== undefined) next.priority = pickRequired(patch.priority, PRIORITIES, 'priority');
      if (patch.tags !== undefined) next.tags = cleanTags(patch.tags);
      if (patch.links !== undefined) next.links = cleanLinks(patch.links);
      if (patch.people !== undefined) next.people = cleanPeople(patch.people);
      if (patch.due !== undefined) next.due = cleanDue(patch.due);
      if (patch.repeat !== undefined) next.repeat = cleanRepeat(patch.repeat);
      if (patch.reminder !== undefined) next.reminder = cleanReminder(patch.reminder);
      if (patch.private !== undefined) next.private = patch.private === true;
      const blocked = patch.blocked != null ? cleanBlocked(patch.blocked) : null;
      return exclusive(async () => {
        const t = await load(id);
        const at = now();
        const willBe = next.status ?? t.status;
        // Blocked without a reason is a card nobody can act on.
        if (willBe === 'blocked' && !blocked && !(t.status === 'blocked' && t.blocked)) {
          throw bad('blocked needs a reason: { kind, text, waitingOn? }');
        }
        if (blocked && willBe === 'blocked' && JSON.stringify(blocked) !== JSON.stringify(t.blocked)) {
          t.blocked = blocked;
          t.history.push({ at, by: by.email, change: `blocked (${blocked.kind}): ${blocked.text}${blocked.waitingOn ? ` — waiting on ${blocked.waitingOn}` : ''}` });
        }
        if (willBe !== 'blocked' && t.blocked) t.blocked = null;
        if (next.status === 'approved' && t.status !== 'approved') {
          t.review = { decision: 'approve', comment: '', by: by.email, name: by.name ?? by.email, at };
        }
        for (const [k, v] of Object.entries(next)) {
          if (JSON.stringify(t[k]) === JSON.stringify(v)) continue;
          const shown = (k === 'description') ? '(edited)'
            : Array.isArray(v) ? `${v.length} item(s)`
              : (v && typeof v === 'object') || (t[k] && typeof t[k] === 'object')
                ? `${JSON.stringify(t[k] ?? null)} → ${JSON.stringify(v)}` : `${t[k]} → ${v}`;
          t.history.push({ at, by: by.email, change: `${k}: ${shown}` });
          t[k] = v;
        }
        t.updatedAt = at;
        await repeatIfFinished(t, at, by);
        await save(t);
        return t;
      });
    },

    /**
     * Who is working on the task. Claude must claim before working, so two
     * agents never fix the same thing; a person may take a task over (force).
     */
    claim(id, by, { force = false } = {}) {
      return exclusive(async () => {
        const t = await load(id);
        const at = now();
        if (t.assignee && t.assignee.email !== by.email && !force) {
          throw new StoreError(409, `${t.id} is already taken by ${t.assignee.name}`);
        }
        if (t.assignee?.email !== by.email) {
          t.history.push({ at, by: by.email, change: `assignee: ${t.assignee?.name ?? '—'} → ${by.name ?? by.email}` });
          t.assignee = { email: by.email, name: by.name ?? by.email };
        }
        if (t.status === 'todo') {
          t.history.push({ at, by: by.email, change: 'status: todo → doing' });
          t.status = 'doing';
        }
        t.updatedAt = at;
        await save(t);
        return t;
      });
    },

    release(id, by) {
      return exclusive(async () => {
        const t = await load(id);
        if (t.assignee) {
          t.updatedAt = now();
          t.history.push({ at: t.updatedAt, by: by.email, change: `assignee: ${t.assignee.name} → —` });
          t.assignee = null;
          await save(t);
        }
        return t;
      });
    },

    /** Acceptance criteria: add items, tick/untick, edit, remove — one atomic write. */
    checklist(id, op, by) {
      const add = cleanChecklistTexts(op.add, 'add');
      const set = Array.isArray(op.set) ? op.set : [];
      const removeIds = Array.isArray(op.remove) ? op.remove.map(String) : [];
      return exclusive(async () => {
        const t = await load(id);
        const list = t.checklist ?? [];
        const at = now();
        const changes = [];
        for (const s of set) {
          const item = list.find(c => c.id === String(s?.id));
          if (!item) throw new StoreError(404, `no checklist item ${s?.id}`);
          if (typeof s.done === 'boolean' && s.done !== item.done) {
            item.done = s.done;
            item.by = by.email; item.at = at;
            changes.push(`${s.done ? '☑' : '☐'} ${item.text}`);
          }
          if (typeof s.text === 'string') {
            const text = cleanText(s.text, 300, 'text');
            if (text && text !== item.text) { changes.push(`✎ ${item.text} → ${text}`); item.text = text; }
          }
        }
        for (const rid of removeIds) {
          const item = list.find(c => c.id === rid);
          if (!item) continue;
          list.splice(list.indexOf(item), 1);
          changes.push(`− ${item.text}`);
        }
        let n = list.reduce((m, c) => Math.max(m, Number(String(c.id).slice(1)) || 0), 0);
        for (const text of add) {
          if (list.length >= MAX_CHECKLIST) throw bad(`at most ${MAX_CHECKLIST} checklist items`);
          list.push({ id: `c${++n}`, text, done: false });
          changes.push(`+ ${text}`);
        }
        t.checklist = list;
        if (changes.length) {
          t.history.push({ at, by: by.email, change: `checklist: ${changes.join('; ')}` });
          t.updatedAt = at;
          await save(t);
        }
        return t;
      });
    },

    /**
     * Work finished → `done` with a structured handoff: which commit, what
     * changed, how to check it. The person approving reads this, not prose.
     */
    handoff(id, input, by) {
      const changes = cleanText(input.changes, 5000, 'changes');
      if (!changes) throw bad('changes is required — what was changed');
      const verify = cleanChecklistTexts(input.verify, 'verify');
      if (!verify.length) throw bad('verify is required — at least one step a person follows to check the work');
      if (verify.length > MAX_VERIFY_STEPS) throw bad(`at most ${MAX_VERIFY_STEPS} verify steps`);
      const commit = cleanText(input.commit, 80, 'commit');
      if (commit && !/^[0-9a-f]{7,40}$/i.test(commit)) throw bad('commit must be a git hash (7–40 hex characters)');
      return exclusive(async () => {
        const t = await load(id);
        const at = now();
        t.handoff = { commit, changes, verify, by: by.email, name: by.name ?? by.email, at };
        t.history.push({ at, by: by.email, change: `handoff${commit ? ` (${commit.slice(0, 7)})` : ''}: status ${t.status} → done` });
        t.status = 'done';
        t.blocked = null;
        t.review = null;
        t.updatedAt = at;
        await repeatIfFinished(t, at, by);
        await save(t);
        return t;
      });
    },

    /** A person's verdict on a `done` task: approve, or send back with the reason. */
    review(id, input, by) {
      const decision = pickRequired(input.decision, ['approve', 'send_back'], 'decision');
      const comment = cleanText(input.comment, MAX_TEXT, 'comment');
      if (decision === 'send_back' && !comment) throw bad('a send-back needs a comment saying what is wrong');
      return exclusive(async () => {
        const t = await load(id);
        const at = now();
        const to = decision === 'approve' ? 'approved' : 'todo';
        t.review = { decision, comment, by: by.email, name: by.name ?? by.email, at };
        t.history.push({ at, by: by.email, change: `${decision === 'approve' ? 'approved' : 'sent back'}: status ${t.status} → ${to}` });
        t.status = to;
        t.blocked = null;
        if (comment) {
          t.comments.push({ id: crypto.randomUUID(), at, by: by.email, name: by.name ?? by.email, text: comment,
            kind: decision === 'approve' ? 'approve' : 'send_back' });
        }
        t.updatedAt = at;
        await repeatIfFinished(t, at, by);
        await save(t);
        return t;
      });
    },

    /**
     * Everything that happened after `since`, oldest first: history entries
     * and comments across all tasks. An agent starting a session reads this
     * instead of the whole backlog.
     */
    async changes(since, limit = 500, viewer) {
      const from = since ? new Date(since) : new Date(0);
      if (Number.isNaN(from.getTime())) throw bad('since must be an ISO date');
      const iso = from.toISOString();
      const tasks = (await Promise.all(
        (await existingIds()).map(n => readJson(path.join(tasksDir, n, 'task.json'), null)),
      )).filter(Boolean).filter(t => canSee(t, viewer));
      const events = [];
      for (const t of tasks) {
        const head = { id: t.id, title: t.title, status: normalizeStatus(t.status) };
        for (const h of t.history) if (h.at > iso) events.push({ ...head, at: h.at, by: h.by, kind: 'change', text: h.change });
        for (const c of t.comments) if (c.at > iso) events.push({ ...head, at: c.at, by: c.by, name: c.name, kind: c.kind ?? 'comment', text: c.text });
      }
      events.sort((a, b) => a.at.localeCompare(b.at));
      return { since: iso, now: now(), truncated: events.length > limit, events: events.slice(-limit) };
    },

    addComment(id, text, by) {
      const body = cleanText(text, MAX_TEXT, 'text');
      if (!body) throw bad('text is required');
      return exclusive(async () => {
        const t = await load(id);
        const at = now();
        const c = { id: crypto.randomUUID(), at, by: by.email, name: by.name ?? by.email, text: body };
        t.comments.push(c);
        t.updatedAt = at;
        await save(t);
        return c;
      });
    },

    addFiles(id, files, by) {
      const uploads = decodeUploads(files);
      if (uploads.length === 0) throw bad('no files');
      return exclusive(async () => {
        const t = await load(id);
        const added = await storeFiles(t, uploads, by.email);
        t.updatedAt = now();
        t.history.push({ at: t.updatedAt, by: by.email, change: `files: +${added.map(f => f.name).join(', ')}` });
        await save(t);
        return added;
      });
    },

    /**
     * Hard delete — the whole folder, files included. Exists for one reason:
     * a screenshot that shows personal data must be removable without SSH.
     * Deliberately not offered as a button in the UI; API and nothing else.
     */
    remove(id) {
      return exclusive(async () => {
        await load(id);
        await fsp.rm(taskDir(id), { recursive: true, force: true });
      });
    },

    removeFile(id, name, by) {
      return exclusive(async () => {
        const t = await load(id);
        const meta = t.files.find(f => f.name === name);
        if (!meta) throw new StoreError(404, 'no such file');
        await fsp.rm(path.join(taskDir(id), 'files', meta.name), { force: true });
        t.files = t.files.filter(f => f !== meta);
        t.updatedAt = now();
        t.history.push({ at: t.updatedAt, by: by.email, change: `files: -${meta.name}` });
        await save(t);
      });
    },

    removeComment(id, commentId, by) {
      return exclusive(async () => {
        const t = await load(id);
        const c = t.comments.find(x => x.id === commentId);
        if (!c) throw new StoreError(404, 'no such comment');
        t.comments = t.comments.filter(x => x !== c);
        t.updatedAt = now();
        t.history.push({ at: t.updatedAt, by: by.email, change: `comment removed (${c.name})` });
        await save(t);
      });
    },

    /** Bytes + metadata of one attachment. The name must be one the task lists. */
    async readFile(id, name) {
      const t = await load(id);
      const meta = t.files.find(f => f.name === name);
      if (!meta) throw new StoreError(404, 'no such file');
      const bytes = await fsp.readFile(path.join(taskDir(id), 'files', meta.name));
      return { meta, bytes };
    },
  };
}
