/**
 * boards.mjs — the whiteboards of the dev-task service, kept as plain files.
 *
 * ── Storage ─────────────────────────────────────────────────────────────────
 *
 * One file per board: `boards/B-001.json` (items, a revision number, a short
 * history, the ids of recently deleted items). Same approach as the tasks:
 * every mutation runs through one promise chain, and each file is written to a
 * temp name and renamed, so a crash leaves the old version, never half a JSON
 * document.
 *
 * ── Concurrency: last writer per item, not per board ────────────────────────
 *
 * A client never sends the board. It sends small operations — add, update
 * (only the fields it changed), delete, vote, front/back — and the server
 * applies them to the current file, so two people moving different items (or
 * different fields of one item) never overwrite each other. Every committed
 * patch raises the board's `rev` by one and stamps the items it touched with
 * it; a client asks for what changed after the revision it holds
 * (`changes(id, since)`) and gets the items with a higher `rev`, plus the ids
 * deleted since. Deleted ids are remembered (the last 1000); a client older
 * than that gets the whole board (`full: true`).
 *
 * Presence (who is editing what, where the cursors are) is not stored: it lives
 * in memory for a few seconds.
 *
 * Lives apart from the HTTP server so it can be tested without a socket.
 */
import fsp from 'node:fs/promises';
import path from 'node:path';
import crypto from 'node:crypto';
import { StoreError, cleanText, writeAtomic, readJson } from './store.mjs';

export const KINDS = ['note', 'text', 'rect', 'ellipse', 'connector', 'pen', 'frame', 'card'];
export const BOARD_ID_RE = /^B-\d{3,6}$/;
const ITEM_ID_RE = /^[a-z0-9]{6,20}$/;
const TASK_ID_RE = /^DEV-\d{4,6}$/;
export const MAX_BOARDS = 200;
export const MAX_ITEMS = 5000;
export const MAX_OPS = 200;
export const MAX_PEN_NUMBERS = 4000;
export const MAX_NAME = 100;
export const MAX_ITEM_TEXT = 5000;
export const MAX_SHORT_TEXT = 200;
export const MAX_PATCH_BYTES = 4 * 1024 * 1024;
const MAX_TOMBSTONES = 1000;
const MAX_HISTORY = 300;
const COORD = 1_000_000;
const PRESENCE_MS = 12_000;

const bad = (msg) => new StoreError(400, msg);
const HEX = /^#[0-9a-fA-F]{6}$/;
const ALIGNS = ['left', 'center', 'right'];
const HEADS = ['none', 'end', 'both'];
const DASHES = ['solid', 'dashed'];

const DEFAULTS = {
  note: { w: 200, h: 200, style: { color: '#fde68a', fontSize: 18 } },
  text: { w: 240, h: 40, style: { fontSize: 20 } },
  rect: { w: 200, h: 120, style: { color: 'none', stroke: '#374151', strokeWidth: 2 } },
  ellipse: { w: 200, h: 120, style: { color: 'none', stroke: '#374151', strokeWidth: 2 } },
  connector: { w: 0, h: 0, style: { stroke: '#374151', strokeWidth: 2, head: 'end' } },
  pen: { w: 1, h: 1, style: { stroke: '#2563eb', strokeWidth: 3 } },
  frame: { w: 600, h: 400, style: { color: 'none', stroke: '#9ca3af', strokeWidth: 2 } },
  card: { w: 260, h: 84, style: {} },
};

function num(v, field, lo = -COORD, hi = COORD) {
  if (typeof v !== 'number' || !Number.isFinite(v)) throw bad(`${field} must be a number`);
  if (v < lo || v > hi) throw bad(`${field} must be between ${lo} and ${hi}`);
  return Math.round(v * 100) / 100;
}

/** The style keys a client may set; `null` removes a key. Colours are #rrggbb or "none". */
export function cleanStyle(v, field = 'style') {
  if (v == null) return {};
  if (typeof v !== 'object' || Array.isArray(v)) throw bad(`${field} must be an object`);
  const out = {};
  for (const [k, val] of Object.entries(v)) {
    if (val === null) { out[k] = null; continue; }
    switch (k) {
      case 'color': case 'stroke': case 'textColor':
        if (val !== 'none' && !(typeof val === 'string' && HEX.test(val))) throw bad(`${field}.${k} must be #rrggbb or "none"`);
        out[k] = val === 'none' ? 'none' : val.toLowerCase();
        break;
      case 'strokeWidth': out[k] = num(val, `${field}.strokeWidth`, 1, 24); break;
      case 'fontSize': out[k] = num(val, `${field}.fontSize`, 8, 160); break;
      case 'align': if (!ALIGNS.includes(val)) throw bad(`${field}.align must be one of ${ALIGNS.join(', ')}`); out[k] = val; break;
      case 'head': if (!HEADS.includes(val)) throw bad(`${field}.head must be one of ${HEADS.join(', ')}`); out[k] = val; break;
      case 'dash': if (!DASHES.includes(val)) throw bad(`${field}.dash must be one of ${DASHES.join(', ')}`); out[k] = val; break;
      case 'bold': if (typeof val !== 'boolean') throw bad(`${field}.bold must be true or false`); out[k] = val; break;
      default: throw bad(`${field}.${k} is not a known style`);
    }
  }
  return out;
}

function cleanEnd(v, field) {
  if (!v || typeof v !== 'object') throw bad(`${field} must be { item } or { x, y }`);
  if (typeof v.item === 'string') {
    if (!ITEM_ID_RE.test(v.item)) throw bad(`${field}.item is not an item id`);
    return { item: v.item };
  }
  return { x: num(v.x, `${field}.x`), y: num(v.y, `${field}.y`) };
}

function cleanPts(v) {
  if (!Array.isArray(v)) throw bad('pts must be an array of numbers');
  if (v.length > MAX_PEN_NUMBERS || v.length % 2) throw bad(`pts must hold an even count of at most ${MAX_PEN_NUMBERS} numbers`);
  return v.map((n, i) => num(n, `pts[${i}]`, -1, 2)).map((n) => Math.round(n * 1000) / 1000);
}

const textMax = (kind) => (kind === 'frame' || kind === 'connector' ? MAX_SHORT_TEXT : MAX_ITEM_TEXT);

/** Text keeps its inner spacing (a note is written, not trimmed line by line). */
function cleanBody(v, kind) {
  if (v == null) return '';
  if (typeof v !== 'string') throw bad('text must be a string');
  const s = v.replace(/\r\n/g, '\n').replace(/\s+$/, '');
  if (s.length > textMax(kind)) throw bad(`text is longer than ${textMax(kind)} characters`);
  return s;
}

/** Applies validated fields from `src` (an add's item or an update's `set`) to `item`. */
function assign(item, src, { adding }) {
  const geometry = ['x', 'y', 'w', 'h'];
  for (const k of geometry) {
    if (src[k] === undefined) continue;
    if (item.kind === 'connector') continue; // a connector's geometry is its two ends
    item[k] = k === 'w' || k === 'h' ? num(src[k], k, 1, 100_000) : num(src[k], k);
  }
  if (src.z !== undefined) item.z = num(src.z, 'z', -1e9, 1e9);
  if (src.text !== undefined) item.text = cleanBody(src.text, item.kind);
  if (src.style !== undefined) {
    const s = cleanStyle(src.style);
    const merged = { ...item.style };
    for (const [k, v] of Object.entries(s)) { if (v === null) delete merged[k]; else merged[k] = v; }
    item.style = merged;
  }
  if (src.from !== undefined) { if (item.kind !== 'connector') throw bad('only a connector has from'); item.from = cleanEnd(src.from, 'from'); }
  if (src.to !== undefined) { if (item.kind !== 'connector') throw bad('only a connector has to'); item.to = cleanEnd(src.to, 'to'); }
  if (src.pts !== undefined) { if (item.kind !== 'pen') throw bad('only a pen stroke has pts'); item.pts = cleanPts(src.pts); }
  if (src.taskId !== undefined) {
    if (src.taskId === null) delete item.taskId;
    else if (typeof src.taskId === 'string' && TASK_ID_RE.test(src.taskId)) item.taskId = src.taskId;
    else throw bad('taskId must look like DEV-0042 or be null');
  }
  if (adding && item.kind === 'card' && !item.taskId) throw bad('a card needs a taskId');
}

const boxOf = (it) => ({ x: it.x, y: it.y, w: it.w, h: it.h });
const overlaps = (a, b, gap) => a.x < b.x + b.w + gap && b.x < a.x + a.w + gap && a.y < b.y + b.h + gap && b.y < a.y + a.h + gap;
const SOLID = new Set(['note', 'text', 'rect', 'ellipse', 'card']);

/**
 * A free place for a w×h item: inside a frame when one is named, else beside
 * the existing content. Scans a coarse grid for a spot that touches nothing;
 * when the area is full the item goes below it (and the frame grows).
 */
export function autoPlace(items, w, h, frame) {
  const gap = 24;
  const all = Object.values(items);
  let area;
  if (frame) area = { x: frame.x + gap, y: frame.y + 56, w: Math.max(frame.w - 2 * gap, w), h: Math.max(frame.h - 56 - gap, h) };
  else {
    const boxes = all.filter((i) => i.kind !== 'connector').map(boxOf);
    if (!boxes.length) area = { x: 0, y: 0, w: 1400, h: 1000 };
    else {
      const x0 = Math.min(...boxes.map((b) => b.x)); const y0 = Math.min(...boxes.map((b) => b.y));
      const x1 = Math.max(...boxes.map((b) => b.x + b.w)); const y1 = Math.max(...boxes.map((b) => b.y + b.h));
      area = { x: x0, y: y0, w: Math.max(1400, x1 - x0), h: y1 - y0 };
    }
  }
  // Outside a frame, other frames are obstacles too: a new note must not land in the middle of one.
  const obstacles = all.filter((i) => (SOLID.has(i.kind) || (!frame && i.kind === 'frame')) && overlaps(boxOf(i), area, gap));
  let tries = 0;
  for (let y = area.y; y + h <= area.y + area.h; y += 40) {
    for (let x = area.x; x + w <= area.x + area.w; x += 40) {
      if (++tries > 8000) break;
      const c = { x, y, w, h };
      if (!obstacles.some((o) => overlaps(c, o, gap))) return { x, y };
    }
  }
  const bottom = Math.max(area.y - gap, ...obstacles.map((o) => o.y + o.h));
  const y = bottom + gap;
  return { x: area.x, y, growFrameTo: frame ? y + h + gap - frame.y : undefined };
}

function summarizePatch(counts) {
  const parts = [];
  if (counts.add) parts.push(`+${counts.add} ${Object.entries(counts.kinds).map(([k, n]) => `${n} ${k}`).join(', ')}`);
  if (counts.update) parts.push(`~${counts.update} edited`);
  if (counts.delete) parts.push(`−${counts.delete} deleted`);
  if (counts.vote) parts.push(`${counts.vote} vote${counts.vote > 1 ? 's' : ''}`);
  return parts.join('; ') || 'no change';
}

/**
 * @param {string} dir  root data directory
 * @param {{ now?: () => Date }} [opts]
 */
export function createBoards(dir, opts = {}) {
  const now = () => (opts.now ? opts.now() : new Date()).toISOString();
  const boardsDir = path.join(dir, 'boards');
  let chain = Promise.resolve();
  const exclusive = (fn) => {
    const run = chain.then(fn, fn);
    chain = run.catch(() => {});
    return run;
  };
  /** boardId → personId → { name, editing, cx, cy, at } — never written to disk. */
  const presence = new Map();

  const file = (id) => {
    if (!BOARD_ID_RE.test(id)) throw new StoreError(404, 'no such board');
    return path.join(boardsDir, `${id}.json`);
  };
  async function load(id) {
    const b = await readJson(file(id), null);
    if (!b) throw new StoreError(404, 'no such board');
    return b;
  }
  const save = (b) => writeAtomic(file(b.id), JSON.stringify(b) + '\n');

  async function ids() {
    try { return (await fsp.readdir(boardsDir)).filter((n) => n.endsWith('.json')).map((n) => n.slice(0, -5)).filter((n) => BOARD_ID_RE.test(n)); }
    catch (err) { if (err.code === 'ENOENT') return []; throw err; }
  }

  const meta = (b) => ({
    id: b.id, name: b.name, archived: !!b.archived, rev: b.rev, itemCount: Object.keys(b.items).length,
    createdAt: b.createdAt, createdBy: b.createdBy, updatedAt: b.updatedAt,
  });
  const sorted = (list) => list.sort((a, b) => (a.z - b.z) || a.createdAt.localeCompare(b.createdAt));

  /** Validates and builds a new item from a client's description. */
  function buildItem(raw, by, at, rev) {
    if (!raw || typeof raw !== 'object') throw bad('add needs an item');
    if (!KINDS.includes(raw.kind)) throw bad(`kind must be one of ${KINDS.join(', ')}`);
    const d = DEFAULTS[raw.kind];
    let id = raw.id;
    if (id == null) id = crypto.randomBytes(5).toString('hex');
    else if (typeof id !== 'string' || !ITEM_ID_RE.test(id)) throw bad('item id must be 6–20 lower-case letters and digits');
    const item = {
      id, kind: raw.kind, x: 0, y: 0, w: d.w, h: d.h, z: 0, text: '', style: { ...d.style },
      author: { email: by.email, name: by.name ?? by.email }, createdAt: at, updatedAt: at, rev, editedBy: by.name ?? by.email,
    };
    if (raw.kind === 'connector') {
      item.from = cleanEnd(raw.from, 'from');
      item.to = cleanEnd(raw.to, 'to');
    }
    if (raw.kind === 'pen') {
      if (raw.pts === undefined) throw bad('a pen stroke needs pts');
      item.pts = [];
    }
    assign(item, raw, { adding: true });
    return item;
  }

  function votersOf(item) { return Array.isArray(item.votes) ? item.votes : []; }

  /**
   * Applies `ops` to the loaded board in memory. Throws before anything is
   * saved when one is invalid, so a patch is all or nothing.
   * @returns {{ changed: Set<string>, removed: Set<string>, counts: object }}
   */
  function applyOps(b, ops, by, at, rights) {
    const rev = b.rev + 1;
    const items = b.items;
    const changed = new Set();
    const removed = new Set();
    const counts = { add: 0, update: 0, delete: 0, vote: 0, kinds: {} };
    let maxZ = Math.max(0, ...Object.values(items).map((i) => i.z));
    let minZ = Math.min(0, ...Object.values(items).map((i) => i.z));
    let size = Object.keys(items).length;
    const growFrames = new Map();

    const remove = (id) => {
      delete items[id];
      changed.delete(id);
      removed.add(id);
      b.deleted.push({ id, rev });
    };

    for (const [n, op] of ops.entries()) {
      const at_ = `ops[${n}]`;
      if (!op || typeof op !== 'object') throw bad(`${at_} must be an object`);
      switch (op.op) {
        case 'add': {
          const item = buildItem(op.item, by, at, rev);
          const old = items[item.id];
          if (old) {
            // A retried add (the answer was lost) from the same author is an update; anyone else's id is taken.
            if (old.author.email !== by.email || old.kind !== item.kind) throw bad(`${at_}: item id ${item.id} exists`);
            const { id, kind, author, createdAt, ...rest } = item;
            Object.assign(old, rest, { updatedAt: at, rev });
            changed.add(id);
            counts.update++;
            break;
          }
          if (size >= MAX_ITEMS) throw bad(`a board holds at most ${MAX_ITEMS} items`);
          const raw = op.item;
          if (raw.x === undefined && raw.y === undefined && item.kind !== 'connector' && item.kind !== 'pen') {
            const frame = typeof op.in === 'string' ? items[op.in] : null;
            if (op.in && (!frame || frame.kind !== 'frame')) throw bad(`${at_}: "in" must be the id of a frame on this board`);
            const spot = autoPlace(items, item.w, item.h, frame);
            item.x = spot.x; item.y = spot.y;
            if (frame && spot.growFrameTo) growFrames.set(frame.id, Math.max(growFrames.get(frame.id) ?? 0, spot.growFrameTo));
          }
          if (raw.z === undefined) item.z = item.kind === 'frame' ? --minZ : ++maxZ;
          items[item.id] = item;
          size++;
          changed.add(item.id);
          counts.add++;
          counts.kinds[item.kind] = (counts.kinds[item.kind] ?? 0) + 1;
          break;
        }
        case 'update': {
          const item = typeof op.id === 'string' ? items[op.id] : null;
          if (!item) break; // deleted meanwhile by someone else: nothing to update, not an error
          if (!op.set || typeof op.set !== 'object') throw bad(`${at_}: update needs set`);
          assign(item, op.set, { adding: false });
          item.updatedAt = at; item.rev = rev; item.editedBy = by.name ?? by.email;
          changed.add(item.id);
          counts.update++;
          break;
        }
        case 'delete': {
          if (!rights.delete) throw new StoreError(403, 'this key may not delete board items');
          if (typeof op.id !== 'string') throw bad(`${at_}: delete needs id`);
          if (!items[op.id]) break;
          remove(op.id);
          size--;
          counts.delete++;
          break;
        }
        case 'vote': {
          if (!rights.vote) throw new StoreError(403, 'only a person votes, not an agent');
          const item = typeof op.id === 'string' ? items[op.id] : null;
          if (!item) break;
          if (item.kind !== 'note' && item.kind !== 'card' && item.kind !== 'text') throw bad(`${at_}: only notes, text and cards take votes`);
          const set = new Set(votersOf(item));
          if (op.on === false) set.delete(rights.person); else set.add(rights.person);
          item.votes = [...set];
          if (!item.votes.length) delete item.votes;
          item.rev = rev; item.updatedAt = at;
          changed.add(item.id);
          counts.vote++;
          break;
        }
        case 'front': case 'back': {
          if (!Array.isArray(op.ids) || op.ids.length > MAX_OPS) throw bad(`${at_}: ids must be an array`);
          for (const id of op.ids) {
            const item = items[id];
            if (!item) continue;
            item.z = op.op === 'front' ? ++maxZ : --minZ;
            item.rev = rev; item.updatedAt = at;
            changed.add(id);
          }
          break;
        }
        default: throw bad(`${at_}: op must be add, update, delete, vote, front or back`);
      }
    }
    for (const [id, to] of growFrames) {
      const f = items[id];
      if (f && f.h < to) { f.h = to; f.rev = rev; changed.add(id); }
    }
    // A connector whose item is gone goes with it.
    for (const it of Object.values(items)) {
      if (it.kind !== 'connector') continue;
      const gone = [it.from, it.to].some((e) => e.item && !items[e.item]);
      if (gone) { remove(it.id); size--; counts.delete++; }
    }
    return { changed, removed, counts, rev };
  }

  return {
    async init() { await fsp.mkdir(boardsDir, { recursive: true }); },

    /** @param {{ archived?: boolean }} [filter] */
    async list(filter = {}) {
      const all = (await Promise.all((await ids()).map((id) => readJson(file(id), null)))).filter(Boolean);
      return all.filter((b) => !!b.archived === !!filter.archived).map(meta)
        .sort((a, b) => b.updatedAt.localeCompare(a.updatedAt));
    },

    create(input, by) {
      const name = cleanText(input?.name, MAX_NAME, 'name');
      if (!name) throw bad('name is required');
      return exclusive(async () => {
        const existing = await ids();
        if (existing.length >= MAX_BOARDS) throw bad(`at most ${MAX_BOARDS} boards`);
        const n = existing.reduce((m, id) => Math.max(m, Number(id.slice(2))), 0) + 1;
        const id = `B-${String(n).padStart(3, '0')}`;
        const at = now();
        const b = {
          id, name, archived: false, rev: 0, items: {}, deleted: [], floor: 0,
          createdAt: at, updatedAt: at, createdBy: { email: by.email, name: by.name ?? by.email },
          history: [{ at, by: by.email, name: by.name ?? by.email, rev: 0, change: 'created' }],
        };
        await save(b);
        return meta(b);
      });
    },

    /** The whole board for a client that has nothing yet. */
    async get(id) {
      const b = await load(id);
      return { ...meta(b), items: sorted(Object.values(b.items)) };
    },

    /** Rename or archive. `patch.archived` is only honoured when `rights.archive`. */
    updateMeta(id, patch, by, rights = {}) {
      return exclusive(async () => {
        const b = await load(id);
        const at = now();
        const note = [];
        if (patch.name !== undefined) {
          const name = cleanText(patch.name, MAX_NAME, 'name');
          if (!name) throw bad('name cannot be empty');
          if (name !== b.name) { note.push(`renamed: ${b.name} → ${name}`); b.name = name; }
        }
        if (patch.archived !== undefined) {
          if (!rights.archive) throw new StoreError(403, 'this key may not archive boards');
          if (typeof patch.archived !== 'boolean') throw bad('archived must be true or false');
          if (patch.archived !== !!b.archived) { b.archived = patch.archived; note.push(patch.archived ? 'archived' : 'restored'); }
        }
        if (note.length) {
          b.updatedAt = at;
          b.history.push({ at, by: by.email, name: by.name ?? by.email, rev: b.rev, change: note.join('; ') });
          b.history = b.history.slice(-MAX_HISTORY);
          await save(b);
        }
        return meta(b);
      });
    },

    remove(id) {
      return exclusive(async () => {
        await load(id);
        await fsp.rm(file(id), { force: true });
        presence.delete(id);
      });
    },

    /**
     * Applies a batch of operations atomically.
     * @param {{ delete?: boolean, vote?: boolean, person?: string }} rights
     * @returns {{ rev: number, items: object[], deleted: string[] }} what the patch changed
     */
    patch(id, ops, by, rights = {}) {
      if (!Array.isArray(ops)) throw bad('ops must be an array');
      if (ops.length > MAX_OPS) throw bad(`at most ${MAX_OPS} operations per patch`);
      return exclusive(async () => {
        const b = await load(id);
        if (b.archived) throw new StoreError(409, 'this board is archived: restore it to edit');
        const at = now();
        const r = applyOps(b, ops, by, at, rights);
        if (!r.changed.size && !r.removed.size) return { rev: b.rev, items: [], deleted: [] };
        b.rev = r.rev;
        b.updatedAt = at;
        if (b.deleted.length > MAX_TOMBSTONES) {
          // What falls off the list can no longer be told by diff: clients older than it get the whole board.
          const dropped = b.deleted.slice(0, b.deleted.length - MAX_TOMBSTONES);
          b.floor = Math.max(b.floor, dropped[dropped.length - 1].rev);
          b.deleted = b.deleted.slice(-MAX_TOMBSTONES);
        }
        b.history.push({ at, by: by.email, name: by.name ?? by.email, rev: b.rev, change: summarizePatch(r.counts) });
        b.history = b.history.slice(-MAX_HISTORY);
        await save(b);
        return {
          rev: b.rev,
          items: sorted([...r.changed].map((i) => b.items[i]).filter(Boolean)),
          deleted: [...r.removed],
        };
      });
    },

    /** What changed after revision `since`; `full` when the client is too old to be told by diff. */
    async changes(id, since) {
      const b = await load(id);
      const from = Number(since);
      if (!Number.isInteger(from) || from < 0) throw bad('since must be a revision number (0 for everything)');
      const head = { id: b.id, name: b.name, archived: !!b.archived, rev: b.rev, updatedAt: b.updatedAt };
      if (from < b.floor) return { ...head, full: true, items: sorted(Object.values(b.items)), deleted: [] };
      return {
        ...head, full: false,
        items: sorted(Object.values(b.items).filter((i) => i.rev > from)),
        deleted: [...new Set(b.deleted.filter((d) => d.rev > from).map((d) => d.id))].filter((d) => !b.items[d]),
      };
    },

    async history(id, limit = 100) {
      const b = await load(id);
      return b.history.slice(-limit).reverse();
    },

    /** Records an id of a task made from a note: sets taskId and says so in the history. */
    linkTask(id, itemId, taskId, by) {
      return exclusive(async () => {
        const b = await load(id);
        const item = b.items[itemId];
        if (!item) throw new StoreError(404, 'no such item');
        if (item.taskId) throw new StoreError(409, `already linked to ${item.taskId}`);
        const at = now();
        b.rev += 1;
        item.taskId = taskId; item.rev = b.rev; item.updatedAt = at; item.editedBy = by.name ?? by.email;
        b.updatedAt = at;
        b.history.push({ at, by: by.email, name: by.name ?? by.email, rev: b.rev, change: `task ${taskId} made from ${item.kind} ${itemId}` });
        b.history = b.history.slice(-MAX_HISTORY);
        await save(b);
        return item;
      });
    },

    /** Reads one item (for "create task from note"). */
    async item(id, itemId) {
      const b = await load(id);
      const item = b.items[itemId];
      if (!item) throw new StoreError(404, 'no such item');
      return { board: meta(b), item };
    },

    /** Every task id the board refers to (for the live task status on notes and cards). */
    async taskIds(id) {
      const b = await load(id);
      return [...new Set(Object.values(b.items).map((i) => i.taskId).filter(Boolean))].slice(0, 200);
    },

    /** Records who is editing what; returns the others' presence still fresh. */
    touch(id, personId, name, state = {}) {
      const at = Date.now();
      let m = presence.get(id);
      if (!m) presence.set(id, m = new Map());
      const editing = typeof state.editing === 'string' && ITEM_ID_RE.test(state.editing) ? state.editing : null;
      const cx = Number.isFinite(state.cx) ? state.cx : null;
      const cy = Number.isFinite(state.cy) ? state.cy : null;
      if (state.touch !== false) m.set(personId, { id: personId, name, editing, cx, cy, at });
      for (const [k, v] of m) if (at - v.at > PRESENCE_MS) m.delete(k);
      return [...m.values()].filter((v) => v.id !== personId).map(({ id: pid, name: n, editing: e, cx: x, cy: y }) => ({ id: pid, name: n, editing: e, cx: x, cy: y }));
    },
  };
}
