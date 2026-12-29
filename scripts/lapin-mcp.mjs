#!/usr/bin/env node
/**
 * Lapin's MCP bridge: lets an AI agent drive an open Lapin (desktop or
 * `pnpm dev`) through the Model Context Protocol, on stdio. Every Lapin tool
 * is an engine command with JSON parameters; the agent's edits go through
 * the same engine as the user's, show at once in the open window, and undo
 * one step each.
 *
 * It finds the engine as lapinbim does (docs/python.md, How a program finds
 * Lapin): LAPIN_PORT, else the host files the engines write
 * (<user-dir>/hosts/host-<pid>.json, <user-dir>/host.json), else the ports
 * 14912-15011 and 47810-47819 probed, each confirmed by its /health ("engine":
 * "lapin"). Several open: LAPIN_PROJECT or LAPIN_PRODUCT says which. No
 * dependencies (Node 22).
 *
 *   claude mcp add lapin -- node /path/to/lapin-pro/scripts/lapin-mcp.mjs
 */

import { readFileSync, readdirSync, existsSync, mkdirSync, writeFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { basename, dirname, isAbsolute, join, resolve } from 'node:path';
import { createInterface } from 'node:readline';
import { modelOf, previewSummary, overview, elements, aggregate, neighbors, path as modelPath, pick } from './lapin-mcp-model.mjs';
import { embedSettings, ollamaEmbedder, buildIndex, hybridFind } from './lapin-mcp-embed.mjs';
import { typedTools, profileOf, SMALL_KEEPS, SMALL_INSTRUCTIONS, SHORT, compact } from './lapin-mcp-tools.mjs';
import { buildGraph, find, line, signature, describeNode, related, closest } from './lapin-mcp-graph.mjs';

const VERSION = '0.1.0';

const processAlive = (pid) => { try { process.kill(pid, 0); return true; } catch (e) { return e.code === 'EPERM'; } };

/** The first port of an engine without one of its own (L A P I N), how many it tries, and pnpm dev's. */
const FIRST_PORT = 14912, PORT_COUNT = 100, DEV_PORT = 47810, DEV_COUNT = 10;

/** The live engines' host files (each engine's, then host.json), one per port; a file whose process is gone is skipped. */
function hostFiles(dirs) {
  const out = [], seen = new Set();
  for (const d of dirs) {
    const own = existsSync(join(d, 'hosts')) ? readdirSync(join(d, 'hosts')).filter((f) => /^host-.*\.json$/.test(f)).sort().map((f) => join(d, 'hosts', f)) : [];
    for (const f of [...own, join(d, 'host.json')]) {
      try {
        const h = JSON.parse(readFileSync(f, 'utf8'));
        if (!Number.isInteger(h.port) || seen.has(h.port)) continue;
        // A file left by an engine that is gone (killed, or its image ejected) names a dead port.
        if (h.pid && !processAlive(h.pid)) continue;
        seen.add(h.port);
        out.push(h);
      } catch { /* missing or unreadable: next */ }
    }
  }
  return out;
}

/** What the engine on a port says it is (GET /health); null when nothing answers there or it is not Lapin. */
async function identify(port, ms = 500) {
  try {
    const r = await fetch(`http://127.0.0.1:${port}/health`, { signal: AbortSignal.timeout(ms) });
    if (!r.ok) return null;
    const b = await r.json();
    if (b?.engine === 'lapin') return { ...b, port };
    // An engine from before engine.hello.
    if (b?.ok === true && typeof b.product === 'string' && Array.isArray(b.modules)) return { engine: 'lapin', product: b.product, port, project: null };
  } catch { /* closed, slow or not HTTP */ }
  return null;
}

/** Every live Lapin engine: the host files' and the probed ports', each confirmed (LAPIN_USER_DIR: that folder's only). */
async function findEngines() {
  const named = process.env.LAPIN_USER_DIR;
  const dirs = named ? [named] : [
    join(homedir(), 'Library', 'Application Support', 'ro.ciuntucbimstudio.lapin'),
    join(homedir(), '.local', 'share', 'Lapin'),
    join(homedir(), 'AppData', 'Local', 'Lapin'),
    process.env.LOCALAPPDATA && join(process.env.LOCALAPPDATA, 'Lapin'),
  ].filter(Boolean);
  const ports = hostFiles(dirs).map((h) => h.port);
  if (!named) for (let p = FIRST_PORT; p < FIRST_PORT + PORT_COUNT; p++) if (!ports.includes(p)) ports.push(p);
  // pnpm dev takes 47810; a second dev run (the Tauri window beside the browser's) takes the next free one.
  if (!named) for (let p = DEV_PORT; p < DEV_PORT + DEV_COUNT; p++) if (!ports.includes(p)) ports.push(p);
  return (await Promise.all(ports.map((p) => identify(p)))).filter(Boolean).sort((a, b) => a.port - b.port);
}

const describe = (e) => `port ${e.port}: ${e.product ?? '?'}, ${e.project || 'no project saved'}`;

/** LAPIN_PORT, else the one open engine's port, or the one LAPIN_PROJECT / LAPIN_PRODUCT names. */
async function enginePort() {
  if (process.env.LAPIN_PORT) return Number(process.env.LAPIN_PORT);
  const engines = await findEngines();
  if (!engines.length) return null;
  const project = process.env.LAPIN_PROJECT?.toLowerCase(), product = process.env.LAPIN_PRODUCT;
  const left = engines.filter((e) => (!product || e.product === product)
    && (!project || (e.project && (e.project.toLowerCase().includes(project) || basename(e.project).toLowerCase() === project))));
  if (left.length === 1) return left[0].port;
  if (!left.length) throw new Error(`No open Lapin matches LAPIN_PROJECT/LAPIN_PRODUCT. Open: ${engines.map(describe).join('; ')}.`);
  throw new Error(`${left.length} Lapins are open (${left.map(describe).join('; ')}): set LAPIN_PORT, LAPIN_PROJECT or LAPIN_PRODUCT in the bridge's environment.`);
}

/** The engine's binary frame: "LPF1", a uint32 header length, the JSON header (arrays left as references). */
function decode(buf) {
  const b = Buffer.from(buf);
  if (b.toString('latin1', 0, 4) !== 'LPF1') return JSON.parse(b.toString('utf8'));
  const n = b.readUInt32LE(4);
  return JSON.parse(b.toString('utf8', 8, 8 + n));
}

/**
 * The arguments each command and query reads (decision 489): the command catalogue made from the engine's source when
 * Lapin is built (scripts/command-catalogue.mjs), served by the engine itself as `session.catalogue`, so an installed
 * app, with no source beside it, has them too. An engine from before the catalogue: the repo's catalogue.json, when
 * this script is in a checkout. Keys read by helpers further than the catalogue looks are not listed; the command's
 * error then names what is missing. The same catalogue as the Python package's (docs/python.md).
 */
let catalogue = null, graph = null, embedIndex = null;
async function argsOf() {
  if (catalogue) return catalogue;
  let c = null;
  try { c = await call('session.catalogue'); }
  catch {
    try { c = (await import('./command-catalogue.mjs')).readCatalogue(); } catch { /* no checkout beside the script */ }
  }
  // The command graph (lapin_find, lapin_describe, lapin_related): the catalogue with the labels the engine gives its commands.
  if (c) {
    const labels = new Map();
    try { for (const x of (await call('session.info')).commands ?? []) labels.set(x.name, x.label); } catch { /* no labels: names and arguments are enough */ }
    graph = buildGraph({ commands: (c.commands ?? []).map((e) => ({ ...e, label: e.label ?? labels.get(e.name) })), queries: c.queries ?? [] });
  }
  const map = new Map();
  for (const [kind, list] of [['Command', c?.commands], ['Query', c?.queries]])
    for (const e of list ?? []) map.set(e.name, { kind, keys: (e.args ?? []).map((x) => x.name), docs: Object.fromEntries((e.args ?? []).filter((x) => x.doc).map((x) => [x.name, x.doc])), ...(e.returns ? { returns: e.returns } : {}) });
  return (catalogue = map);
}
/** What the catalogue says of the arguments whose name and type are not enough (a roof's attrs.layers): {command: {arg: note}}. */
const argNotes = (args) => Object.fromEntries([...args].filter(([, d]) => Object.keys(d.docs).length).map(([n, d]) => [n, d.docs]));
/** What the catalogue says a command or query gives back, where its source says (the scan module's, for one): {name: text}. */
const returnNotes = (args) => Object.fromEntries([...args].filter(([, d]) => d.returns).map(([n, d]) => [n, d.returns]));
const withArgs = (args, name) => (args.get(name)?.keys.length ? `(${args.get(name).keys.join(', ')})` : '');

let ws = null;
let next = 1;
const pending = new Map();

async function connect() {
  if (ws && ws.readyState === WebSocket.OPEN) return ws;
  const port = await enginePort();
  if (!port) throw new Error('No open Lapin found: start the app (or pnpm dev), or set LAPIN_PORT.');
  ws = new WebSocket(`ws://127.0.0.1:${port}/ws`);
  ws.binaryType = 'arraybuffer';
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = () => reject(new Error(`Lapin's engine did not answer on port ${port}.`)); });
  ws.onmessage = (ev) => {
    const msg = decode(ev.data);
    if (msg.event) return; // diffs are for the window
    const p = pending.get(msg.id);
    if (!p) return;
    pending.delete(msg.id);
    // The engine's error contract (audit P16b): its stable code beside the text, which stays the message.
    if (msg.error) p.reject(Object.assign(new Error(msg.error), msg.code ? { code: msg.code, focusIds: msg.focusIds ?? [] } : {}));
    // A reply's warnings (a save that could not carry something over from the file it was read from, the recovery journal
    // not written) to whoever asked for them; the result alone otherwise.
    else p.resolve(p.full ? { result: msg.result, warnings: msg.warnings ?? [] } : msg.result);
  };
  ws.onclose = () => { ws = null; catalogue = null; graph = null; embedIndex = null; for (const p of pending.values()) p.reject(new Error('The engine closed.')); pending.clear(); };
  return ws;
}

/** One call; with `full`, its result and the reply's warnings: {result, warnings}. */
async function call(method, params = {}, full = false) {
  const sock = await connect();
  const id = next++;
  return new Promise((resolve, reject) => {
    pending.set(id, { resolve, reject, full });
    sock.send(JSON.stringify({ id, method, params }));
  });
}

// ─── A document's pictures as SVG (as ui/src/modules/core/documents/docModel.ts pensToSvg makes them) ──

const SVG_U = 10; // SVG units a paper mm
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const num = (v) => (Math.round(v * SVG_U * 10) / 10).toString();

/**
 * A picture's pens (`document.images`) as a standalone SVG at its paper size, on white: the same drawing the interface
 * makes for a DOCX or ODT. The bridge has no rasteriser, so a document exported here carries its pictures as SVG only
 * (the engine puts a blank PNG beside each, which Word needs; Word 2016+ and LibreOffice show the SVG).
 */
function pensToSvg(img, image) {
  const out = [`<svg xmlns="http://www.w3.org/2000/svg" width="${img.w}mm" height="${img.h}mm" viewBox="0 0 ${num(img.w)} ${num(img.h)}">`,
    `<rect x="0" y="0" width="${num(img.w)}" height="${num(img.h)}" fill="#ffffff"/>`];
  for (const p of img.pens ?? []) {
    if (p.images?.length) {
      for (const im of p.images) {
        const href = image(im.id), c = im.corners;
        if (!href || c.length < 8) continue;
        out.push(`<image href="${esc(href)}" x="0" y="0" width="1" height="1" preserveAspectRatio="none" opacity="${im.opacity}" transform="matrix(${num(c[2] - c[0])} ${num(c[3] - c[1])} ${num(c[6] - c[0])} ${num(c[7] - c[1])} ${num(c[0])} ${num(c[1])})"/>`);
      }
      continue;
    }
    if (p.texts?.length) {
      out.push(`<g fill="${esc(p.stroke ?? '#000000')}">`);
      for (const t of p.texts) {
        const family = t.font === 'serif' ? 'Georgia, serif' : t.font === 'mono' ? 'Menlo, monospace' : 'Arial, Helvetica, sans-serif';
        const anchor = t.anchor === 'start' ? 'start' : t.anchor === 'end' ? 'end' : 'middle';
        const base = t.baseline === 'middle' ? 'central' : 'alphabetic';
        const rot = t.angle ? ` transform="rotate(${-t.angle} ${num(t.x)} ${num(t.y)})"` : '';
        out.push(`<text x="${num(t.x)}" y="${num(t.y)}" font-size="${num(t.height)}" font-family="${family}" font-weight="${t.bold ? 700 : 400}"${t.italic ? ' font-style="italic"' : ''} text-anchor="${anchor}" dominant-baseline="${base}"${rot}>${esc(t.text)}</text>`);
      }
      out.push('</g>');
      continue;
    }
    let d = '';
    for (const loop of p.loops ?? []) {
      for (let k = 0; k + 1 < loop.length; k += 2) d += `${k === 0 ? 'M' : 'L'}${num(loop[k])} ${num(loop[k + 1])}`;
      if (loop.length >= 2) d += 'Z';
    }
    const s = p.segments ?? [];
    for (let k = 0; k + 3 < s.length; k += 4) d += `M${num(s[k])} ${num(s[k + 1])}L${num(s[k + 2])} ${num(s[k + 3])}`;
    if (!d) continue;
    const stroke = p.stroke ? ` stroke="${esc(p.stroke)}" stroke-width="${num(Math.max(p.width, 0.05))}" stroke-linecap="round" stroke-linejoin="round"` : ' stroke="none"';
    const dash = p.stroke && p.dash?.length ? ` stroke-dasharray="${p.dash.map(num).join(' ')}"` : '';
    out.push(`<path d="${d}" fill="${p.fill ? esc(p.fill) : 'none'}" fill-rule="evenodd"${stroke}${dash}/>`);
  }
  out.push('</svg>');
  return out.join('');
}

/** A document's pictures for a DOCX or ODT: {key: {svg}}; an orthophoto's data read from the model when a picture has one. */
async function documentPictures(id) {
  const images = (await call('doc.query', { name: 'document.images', args: { id } })) ?? [];
  let nodes = null;
  if (images.some((i) => i.pens?.some((p) => p.images?.length))) nodes = new Map(((await call('doc.snapshot')).nodes ?? []).map((n) => [n.id, n]));
  const data = (imageId) => {
    const p = nodes?.get(imageId)?.props;
    return typeof p?.data === 'string' && typeof p?.mime === 'string' ? `data:${p.mime};base64,${p.data}` : null;
  };
  return Object.fromEntries(images.map((img) => [img.key, { svg: pensToSvg(img, data) }]));
}

/** A document written by the engine (`document.export`) to an absolute path on this computer. */
async function exportDocument({ id, format, path }) {
  const fmt = String(format ?? '').toLowerCase();
  if (!['docx', 'odt', 'pdf'].includes(fmt)) throw new Error('format is docx, odt or pdf.');
  if (typeof path !== 'string' || !path || !isAbsolute(path)) throw new Error('path must be an absolute file path, e.g. /Users/me/Desktop/memoriu.docx.');
  const images = fmt === 'pdf' ? undefined : await documentPictures(id);
  const r = await call('doc.query', { name: 'document.export', args: { id, format: fmt, ...(images ? { images } : {}) } });
  const bytes = Buffer.from(r.data, 'base64');
  const file = resolve(path);
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, bytes);
  return { path: file, bytes: bytes.length, name: r.name, missing: r.missing ?? [] };
}

async function exportJg({ path, units, storeys, kinds, allWalls, footings }) {
  if (typeof path !== 'string' || !path || !isAbsolute(path)) throw new Error('path must be an absolute file path, e.g. /Users/me/Desktop/house.jg.json.');
  const args = { units: units === 'si' ? 'si' : 'contract', ...(Array.isArray(storeys) ? { storeys } : {}), ...(Array.isArray(kinds) ? { kinds } : {}), ...(allWalls ? { allWalls: true } : {}), ...(footings === 'pinned' ? { footings: 'pinned' } : {}) };
  const r = await call('doc.query', { name: 'jg.export', args });
  const bytes = Buffer.from(r.data, 'base64');
  const file = resolve(path);
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, bytes);
  return { path: file, bytes: bytes.length, report: r.report };
}

/** The project as IFC (report #384): the engine writes it to the path itself (project.exportIfc), with the export's options and its notes. */
async function exportIfc({ path, schema, detail, geometry, phase, storeys }) {
  if (typeof path !== 'string' || !path || !isAbsolute(path)) throw new Error('path must be an absolute file path, e.g. /Users/me/Desktop/house.ifc.');
  const file = resolve(path);
  mkdirSync(dirname(file), { recursive: true });
  const args = { path: file, ...(schema ? { schema: String(schema).toUpperCase() } : {}), ...(detail ? { detail } : {}), ...(geometry ? { geometry } : {}), ...(phase ? { phase } : {}), ...(Array.isArray(storeys) ? { storeys } : {}) };
  return { path: file, ...(await call('project.exportIfc', args)) };
}

/** A sheet or view as DXF (report #384): the engine's drawing (export.dxf), written to the path. */
async function exportDxf({ id, path, profile, coords }) {
  if (typeof id !== 'string' || !id) throw new Error('id is the sheet or view to write (lapin_query views.list or sheets.list).');
  if (typeof path !== 'string' || !path || !isAbsolute(path)) throw new Error('path must be an absolute file path, e.g. /Users/me/Desktop/plan.dxf.');
  const r = await call('export.dxf', { id, ...(profile ? { profile } : {}), ...(coords ? { coords } : {}) });
  const bytes = Buffer.from(r.data, 'base64');
  const file = resolve(path);
  mkdirSync(dirname(file), { recursive: true });
  writeFileSync(file, bytes);
  return { path: file, bytes: bytes.length };
}

/** The open project as lookups (docs/plan-mcp-small-models.md, S2): the snapshot read now, so an answer sees the last edit. */
const modelNow = async () => modelOf(await call('doc.snapshot'));
/** The quantity sets of the elements asked for, by id, 2,000 at a time. */
async function quantitiesOf(ids) {
  const out = {};
  for (let i = 0; i < ids.length; i += 2000) Object.assign(out, await call('quantities.many', { ids: ids.slice(i, i + 2000) }));
  return out;
}
const FILTER = {
  class: { type: 'string', description: 'IFC class, in words or plural: "IfcWall", "walls", "doors, windows"' },
  storey: { type: 'string', description: 'Storey name (or part of it) or id' },
  type: { type: 'string', description: 'Part of the element type name' },
  name_contains: { type: 'string' },
  where: { type: 'array', items: { type: 'object', properties: { field: { type: 'string' }, op: { type: 'string', description: '=, !=, >, >=, <, <=, contains, exists, missing' }, value: {} }, required: ['field', 'op'] }, description: 'Conditions on a field: a quantity (Length, Width, Height, NetVolume…), an attribute or a parameter; metres' },
};

/** The command graph (docs/plan-mcp-small-models.md): built from the catalogue on the first ask. */
async function graphOf() {
  await argsOf();
  if (!graph) throw new Error('No command catalogue: this engine is from before it, and no checkout is beside the bridge.');
  return graph;
}

/**
 * Semantic search for lapin_find (docs/plan-mcp-small-models.md, S6), when `--embed` or LAPIN_MCP_EMBED asks for it: a local
 * Ollama's embedding model, loopback only, built on the first find and cached in a file. Not available: null, and find is lexical.
 */
const EMBED = embedSettings();
if (EMBED?.error) process.stderr.write(`lapin-mcp: ${EMBED.error}\n`);
function semanticIndex(g) {
  if (!EMBED || EMBED.error) return Promise.resolve(null);
  return embedIndex ??= buildIndex(g, ollamaEmbedder(EMBED), { model: EMBED.model }).catch(() => { embedIndex = null; return null; });
}

/** The curated calls known to work, by command (scripts/lapin-mcp-examples.json); none when the file is not beside the script. */
let examples = null;
const examplesOf = () => examples ??= (() => { try { return JSON.parse(readFileSync(join(dirname(new URL(import.meta.url).pathname), 'lapin-mcp-examples.json'), 'utf8')); } catch { return {}; } })();

/** An argument a model fills in with nothing ("typeId": "", null) is one it has no value for: left out, the engine's default stands. */
const withoutEmpty = (a) => (a && typeof a === 'object' && !Array.isArray(a) ? Object.fromEntries(Object.entries(a).filter(([, v]) => v !== '' && v !== null).map(([k, v]) => [k, POINT_LISTS.has(k) ? pairs(v) : v])) : a ?? {});
/** Arguments that are lists of points, which the engine reads as [x, y] pairs. */
const POINT_LISTS = new Set(['points', 'contour', 'polygon', 'vertices']);
/** A list of {x, y} objects, as a model often writes points, as the [x, y] pairs the engine reads; anything else as it came. */
const pairs = (v) => (Array.isArray(v) && v.length && v.every((p) => p && typeof p === 'object' && !Array.isArray(p) && Number.isFinite(p.x) && Number.isFinite(p.y)) ? v.map((p) => (Number.isFinite(p.z) ? [p.x, p.y, p.z] : [p.x, p.y])) : v);

/** What an error should carry for a model that guessed: the command's arguments, or the nearest commands when there is no such one. */
async function hintFor(command, message) {
  try {
    // "There is no IfcBuildingStorey G1.": a guessed id; the ones there are, so the next call can be right.
    const missing = /^There is no (Ifc\w+)\b/.exec(message);
    if (missing) {
      const have = ((await call('doc.snapshot')).nodes ?? []).filter((n) => n.type === missing[1]).slice(0, 8).map((n) => `${n.name} (id ${n.id})`);
      if (have.length) message = `${message}\nThe ${missing[1]} there are: ${have.join('; ')}.`;
    }
    const g = await graphOf();
    const n = g.byName.get(command);
    if (n) {
      const ex = examplesOf()[command];
      return `${message}\nHint: ${signature(n, 40)}.${ex ? ` A call that works: ${JSON.stringify(ex)}.` : ''} lapin_describe "${command}" says what each argument is.`;
    }
    const near = closest(g, command);
    return `${message}\nHint: there is no command "${command}"${near.length ? `; nearest: ${near.map((x) => signature(x)).join('; ')}` : ''}. lapin_find "<what you want to do>" searches them.`;
  } catch { return message; }
}

/** One engine command (one undo step), with what a failed one should carry for a model that guessed. */
async function runCommand(command, args) {
  try {
    // dryRun: the engine tries the command on a copy of the model (doc.preview) and says what it would do; nothing changes, no undo step.
    if (args?.dryRun === true) {
      const { dryRun: _, ...rest } = args;
      return previewSummary(await call('doc.preview', { command, args: withoutEmpty(rest) }), await modelNow());
    }
    const { dryRun: _off, ...real } = args ?? {};
    const r = await call('doc.execute', { command, args: withoutEmpty(real) });
    return r;
  } catch (e) {
    const code = e?.code ? ` [${e.code}]` : '';
    throw new Error(await hintFor(command, (e instanceof Error ? e.message : String(e))) + code);
  }
}

const TOOLS = [
  {
    name: 'lapin_find',
    description: 'Search the commands and queries by what you want to do, in words ("add a door to a wall", "delete an element"): at most 8, each as name(arguments) — label. Then lapin_describe one of them. Use this instead of reading the whole list in lapin_info.',
    inputSchema: { type: 'object', properties: { query: { type: 'string' }, kind: { type: 'string', enum: ['command', 'query'] }, module: { type: 'string', description: 'Only this module, e.g. architecture' }, limit: { type: 'integer', description: '1-20, 8 by default' } }, required: ['query'] },
    run: async ({ query, kind, module, limit }) => {
      const g = await graphOf();
      const r = await hybridFind(g, await semanticIndex(g), String(query ?? ''), { kind, module, limit: Number.isInteger(limit) ? limit : 8 });
      return r.length ? r.map(line).join('\n') : `Nothing fits "${query}": try other words, or lapin_info for the whole list.`;
    },
  },
  {
    name: 'lapin_describe',
    description: 'One command or query: its arguments with types and notes, what it returns, an example when there is one, and which commands make what its arguments name (wallId ← architecture.addWall).',
    inputSchema: { type: 'object', properties: { name: { type: 'string', description: 'e.g. architecture.addDoor' } }, required: ['name'] },
    run: async ({ name }) => {
      const g = await graphOf();
      const d = describeNode(g, String(name ?? ''), examplesOf());
      if (d) return d;
      const near = closest(g, String(name ?? ''));
      throw new Error(`No command or query "${name}"${near.length ? `; nearest: ${near.map((x) => signature(x)).join('; ')}` : ''}.`);
    },
  },
  {
    name: 'lapin_related',
    description: 'What goes with a command: the commands that make what it needs, the same thing done another way (other verbs on its noun), its family, and the edits every element has (move, copy, delete, rename).',
    inputSchema: { type: 'object', properties: { name: { type: 'string' } }, required: ['name'] },
    run: async ({ name }) => {
      const g = await graphOf();
      const r = related(g, String(name ?? ''));
      if (!r) throw new Error(`No command or query "${name}": lapin_find searches them.`);
      return { needs: r.needs.map((x) => `${x.arg} ← ${line(x.command)}`), sameThing: r.siblings.map(line), family: r.family.map(line), everyElement: r.generic.map(line) };
    },
  },
  {
    name: 'lapin_overview',
    description: 'The project in one short answer: storeys (id, name, elevation, how many elements), the elements by class, the wall, door, window… TYPES and how many elements each has, the materials. Read this first: it holds the storey ids the commands need, and the answer to "which types are there".',
    inputSchema: { type: 'object', properties: {} },
    run: async () => overview(await modelNow()),
  },
  {
    name: 'lapin_elements',
    description: 'A page of elements (id, class, name, storey, type) picked by class, storey, type, name or conditions, with the fields asked for (a quantity such as Length, Width, NetVolume, an attribute or a parameter). Gives the total and next_offset. For counts and sums use lapin_aggregate.',
    inputSchema: { type: 'object', properties: { ...FILTER, fields: { type: 'array', items: { type: 'string' }, description: 'At most 8, e.g. ["Length", "Width"]' }, sort_by: { type: 'string' }, descending: { type: 'boolean' }, offset: { type: 'integer' }, limit: { type: 'integer', description: '1-50, 20 by default' } } },
    run: async (a) => elements(await modelNow(), a, quantitiesOf),
  },
  {
    name: 'lapin_aggregate',
    description: 'Counts, sums, averages, minima and maxima worked out by the engine, never by you, over the elements a filter picks, optionally grouped (group_by: "storey", "class", "type", or a field). Use it for every number: "how many doors per storey", "total wall length".',
    inputSchema: { type: 'object', properties: { ...FILTER, group_by: { type: 'array', items: { type: 'string' }, description: 'At most 3: storey, class, type, or a field' }, metrics: { type: 'array', items: { type: 'object', properties: { op: { type: 'string', enum: ['count', 'sum', 'avg', 'min', 'max'] }, field: { type: 'string' } }, required: ['op'] }, description: 'e.g. [{"op":"sum","field":"Length"}]; count by default' } } },
    run: async (a) => aggregate(await modelNow(), a, quantitiesOf),
  },
  {
    name: 'lapin_neighbors',
    description: "What an element is tied to, by relation: its storey, its type, what hosts or fills it, its materials, its parts. Optionally only the relations whose class contains `relation` (e.g. \"Voids\", \"Fills\", \"Material\").",
    inputSchema: { type: 'object', properties: { id: { type: 'string' }, relation: { type: 'string' } }, required: ['id'] },
    run: async ({ id, relation }) => neighbors(await modelNow(), String(id ?? ''), relation),
  },
  {
    name: 'lapin_path',
    description: 'How two elements are tied: the shortest chain of relations between them (storey, host, type…), at most 6 steps.',
    inputSchema: { type: 'object', properties: { from: { type: 'string' }, to: { type: 'string' } }, required: ['from', 'to'] },
    run: async ({ from, to }) => modelPath(await modelNow(), String(from ?? ''), String(to ?? '')),
  },
  {
    name: 'lapin_pick',
    description: 'Find elements from words: "the door on the first floor", "wall brick": matches class, name, type and storey, best 8 with the reason. Check the match before changing it.',
    inputSchema: { type: 'object', properties: { text: { type: 'string' } }, required: ['text'] },
    run: async ({ text }) => pick(await modelNow(), String(text ?? '')),
  },
  {
    name: 'lapin_info',
    description: "What the open Lapin has: its product and modules, every command (name, the arguments it reads, label), the queries, notes on the arguments that hold more than a value (argumentNotes), what some commands and queries return (returns), and every class it builds with the fields each takes. Read this first.",
    inputSchema: { type: 'object', properties: {} },
    run: async () => {
      const i = await call('session.info');
      const args = await argsOf();
      return {
        product: i.product, modules: i.modules?.map((m) => m.id),
        commands: i.commands?.map((c) => `${c.name}${withArgs(args, c.name)} — ${c.label}`),
        queries: [...args].filter(([, d]) => d.kind === 'Query').map(([n]) => `${n}${withArgs(args, n)}`),
        argumentNotes: argNotes(args),
        returns: returnNotes(args),
        classes: i.nodeTypes?.map((t) => ({ class: t.type, label: t.label, module: t.module, fields: t.fields?.map((f) => `${f.key} (${f.kind})`) })),
      };
    },
  },
  {
    name: 'lapin_model',
    description: 'The model as it is: every entity (id, IFC class, name, storey, attributes), optionally only some classes. Large models: ask for classes.',
    inputSchema: { type: 'object', properties: { classes: { type: 'array', items: { type: 'string' }, description: 'IFC classes to list, e.g. ["IfcWall", "IfcBuildingStorey"]' } } },
    run: async ({ classes }) => {
      const s = await call('doc.snapshot');
      const nodes = (s.nodes ?? []).filter((n) => !classes?.length || classes.includes(n.type));
      return nodes.map((n) => ({ id: n.id, class: n.type, name: n.name, storey: n.storeyId, attrs: n.props }));
    },
  },
  {
    name: 'lapin_execute',
    description: 'Run one engine command — or several in `steps` as one undo step (`edit.batch`) — e.g. command "architecture.addWall" with args {"x1":0,"y1":0,"x2":5,"y2":0} (metres), or steps [{"command":"architecture.addWall","args":{...}}, ...] with optional label. Commands and their classes come from lapin_info. Returns what the command returns (or an array of results for steps).',
    inputSchema: {
      type: 'object',
      properties: {
        command: { type: 'string', description: 'Single command name (omit when using steps)' },
        args: { type: 'object', description: 'Arguments for a single command' },
        steps: {
          type: 'array',
          description: 'Multiple commands to run together as one undo step (edit.batch)',
          items: {
            type: 'object',
            properties: {
              command: { type: 'string' },
              args: { type: 'object' },
            },
            required: ['command'],
          },
        },
        label: { type: 'string', description: 'Optional undo step label when using steps' },
        dryRun: { type: 'boolean', description: 'Only say what it would create, change or remove; nothing changes' },
      },
    },
    run: ({ command, args, steps, label, dryRun }) => {
      if (Array.isArray(steps) && steps.length > 0) {
        const cleaned = steps.map((s) => ({ command: s.command, args: withoutEmpty(s.args) }));
        const batchArgs = { steps: cleaned, ...(label ? { label } : {}), ...(dryRun === true ? { dryRun: true } : {}) };
        return runCommand('edit.batch', batchArgs);
      }
      if (!command) throw new Error('lapin_execute needs either "command" or a non-empty "steps" array.');
      return runCommand(command, dryRun === true ? { ...(args ?? {}), dryRun: true } : args);
    },
  },
  {
    name: 'lapin_query',
    description: 'Ask the engine without changing anything, e.g. "view.drawing" {"id": viewId}, "schedule.csv" {"id"}, "civil.elevationAt" {"x","y"}.',
    inputSchema: { type: 'object', properties: { name: { type: 'string' }, args: { type: 'object' } }, required: ['name'] },
    run: async ({ name, args }) => {
      try { return await call('doc.query', { name, args: withoutEmpty(args) }); }
      catch (e) { throw new Error(await hintFor(name, e instanceof Error ? e.message : String(e))); }
    },
  },
  {
    name: 'lapin_quantities',
    description: "An element's quantity sets (lengths, areas, volumes; its layers').",
    inputSchema: { type: 'object', properties: { id: { type: 'string' } }, required: ['id'] },
    run: async ({ id }) => call('quantities.of', { id }),
  },
  { name: 'lapin_undo', description: 'Undo the last step.', inputSchema: { type: 'object', properties: {} }, run: async () => { await call('doc.undo'); return 'undone'; } },
  { name: 'lapin_redo', description: 'Redo the step undone.', inputSchema: { type: 'object', properties: {} }, run: async () => { await call('doc.redo'); return 'redone'; } },
  {
    name: 'lapin_documents',
    description: "The project's written documents (id, name, template, language, revision, status) and the templates a new one starts from (id, title, description). Make one with lapin_execute \"document.create\" {template, name?}; see docs/mcp.md, Documents.",
    inputSchema: { type: 'object', properties: {} },
    run: async () => ({
      documents: await call('doc.query', { name: 'document.list', args: {} }),
      templates: await call('doc.query', { name: 'document.templates', args: {} }),
    }),
  },
  {
    name: 'lapin_document_export',
    description: 'Write a document (from lapin_documents) as DOCX, ODT or PDF to an absolute path on this computer (folders made). Returns {path, bytes, name, missing}: missing lists the fields the project does not fill yet (written empty). DOCX and ODT carry their pictures as SVG.',
    inputSchema: {
      type: 'object',
      properties: {
        id: { type: 'string', description: 'The document id' },
        format: { type: 'string', enum: ['docx', 'odt', 'pdf'] },
        path: { type: 'string', description: 'Absolute path of the file to write, e.g. /Users/me/Desktop/memoriu.pdf' },
      },
      required: ['id', 'format', 'path'],
    },
    run: exportDocument,
  },
  {
    name: 'lapin_export_jg',
    description: "Write the project's analytical model (frames, shells, nodes, supports, materials, sections) as JG Structures' exchange JSON (contract JG_Structures_v2_exchange 1.0.0; docs/jg-structures.md) to an absolute path on this computer. units: 'contract' (cm, kgf; the default) or 'si' (m, kN). Returns {path, bytes, report}: the report's counts, errors (the contract's checks), warnings, missing values for analysis and what was left out.",
    inputSchema: {
      type: 'object',
      properties: {
        path: { type: 'string', description: 'Absolute path of the file to write, e.g. /Users/me/Desktop/house.jg.json' },
        units: { type: 'string', enum: ['contract', 'si'] },
        storeys: { type: 'array', items: { type: 'string' }, description: 'Storey ids to export (all when absent)' },
        kinds: { type: 'array', items: { type: 'string', enum: ['columns', 'beams', 'members', 'walls', 'slabs', 'roofs', 'supports'] } },
        allWalls: { type: 'boolean', description: 'Every wall, not only the load-bearing ones' },
        footings: { type: 'string', enum: ['fixed', 'pinned'], description: 'How column and wall feet on footings are held (fixed by default)' },
      },
      required: ['path'],
    },
    run: exportJg,
  },
  {
    name: 'lapin_convert_to_native',
    description: "Make imported references native elements, as Modify → Convert to native does (one undo step): a wall with the doors and windows in its openings, a slab, a column recognised from its triangles where a module takes it, the rest made Studio solids unless editable is false. Returns what was recognised and what was made editable.",
    inputSchema: {
      type: 'object',
      properties: {
        ids: { type: 'array', items: { type: 'string' }, description: 'The references to convert (with their doors and windows)' },
        editable: { type: 'boolean', description: 'What no module recognises made a Studio solid (true by default)' },
      },
      required: ['ids'],
    },
    run: async ({ ids, editable }) => call('project.convertToNative', { ids, ...(editable === false ? { editable: false } : {}) }),
  },
  {
    name: 'lapin_export_ifc',
    description: "Write the project as IFC (IFC4 by default, or IFC4X3) to an absolute path on this computer, as File → Export → IFC does. Returns the export's counts and notes (what was left out or written differently).",
    inputSchema: {
      type: 'object',
      properties: {
        path: { type: 'string', description: 'Absolute path of the .ifc file to write, e.g. /Users/me/Desktop/house.ifc' },
        schema: { type: 'string', enum: ['IFC4', 'IFC4X3'] },
        detail: { type: 'string', enum: ['group', 'simple'], description: "group (the default): a wall's layers and parts under it; simple: one body each" },
        geometry: { type: 'string', enum: ['brep', 'faceset'] },
        phase: { type: 'string', description: 'A phase id: only what stands in it (everything when absent)' },
        storeys: { type: 'array', items: { type: 'string' }, description: 'Storey ids to write (all when absent)' },
      },
      required: ['path'],
    },
    run: exportIfc,
  },
  {
    name: 'lapin_export_dxf',
    description: 'Write a sheet or a view (a plan, section, elevation or drafting view) as DXF, the drawing the engine makes of it, to an absolute path on this computer.',
    inputSchema: {
      type: 'object',
      properties: {
        id: { type: 'string', description: 'The sheet or view id' },
        path: { type: 'string', description: 'Absolute path of the .dxf file to write, e.g. /Users/me/Desktop/plan.dxf' },
        profile: { type: 'string', description: "A DXF export profile's name (its layer map, colours, hatches); the classic DXF when absent" },
        coords: { type: 'string', enum: ['internal', 'map'], description: "A view's coordinates: the project's in millimetres (internal, the default) or the map's in metres, by the survey point (map)" },
      },
      required: ['id', 'path'],
    },
    run: exportDxf,
  },
  {
    name: 'lapin_save',
    description: 'Save the project (to its own file, or to a .lapin path given). Says what the save could not carry over (a damaged version part or issued file left out), when anything.',
    inputSchema: { type: 'object', properties: { path: { type: 'string' } } },
    run: async ({ path }) => {
      const { warnings } = await call('project.save', path ? { path } : {}, true);
      return warnings.length ? `saved, with warnings:\n${warnings.map((w) => `- ${w}`).join('\n')}` : 'saved';
    },
  },
];

/** The typed tools (scripts/lapin-mcp-tools.json), each one engine command. */
const typed = (() => {
  try { return typedTools(JSON.parse(readFileSync(join(dirname(new URL(import.meta.url).pathname), 'lapin-mcp-tools.json'), 'utf8'))).map((t) => ({ ...t, run: (a) => runCommand(t.command, { ...(a ?? {}), ...t.fixed }) })); } catch { return []; }
})();
const PROFILE = profileOf();
/** The tools this run offers: all of them in `full`, in `small` the questions, the typed tools, execute, undo and save, in one line each. */
const OFFERED = PROFILE === 'small'
  ? [...TOOLS.filter((t) => SMALL_KEEPS.includes(t.name)).map((t) => ({ ...t, description: SHORT[t.name] ?? t.description, inputSchema: compact(t.inputSchema) })), ...typed]
  : TOOLS;
const offered = () => OFFERED;

function reply(id, result) { process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', id, result })}\n`); }
function fail(id, code, message) { process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', id, error: { code, message } })}\n`); }

async function handle(msg) {
  const { id, method, params } = msg;
  switch (method) {
    case 'initialize':
      return reply(id, {
        protocolVersion: params?.protocolVersion ?? '2025-06-18',
        capabilities: { tools: {} },
        serverInfo: { name: 'lapin', version: VERSION },
        instructions: PROFILE === 'small' ? SMALL_INSTRUCTIONS : 'Drive the open Lapin (a BIM modeller on IFC). Call lapin_info first; lengths are metres; every lapin_execute is one undo step the user sees at once.',
      });
    case 'ping': return reply(id, {});
    case 'tools/list': return reply(id, { tools: offered().map(({ run: _, command: _c, fixed: _f, ...t }) => t) });
    case 'tools/call': {
      const tool = offered().find((t) => t.name === params?.name);
      if (!tool) return fail(id, -32602, `Unknown tool ${params?.name}`);
      try {
        const result = await tool.run(params.arguments ?? {});
        return reply(id, { content: [{ type: 'text', text: typeof result === 'string' ? result : JSON.stringify(result ?? null, null, 1) }] });
      } catch (e) {
        return reply(id, { content: [{ type: 'text', text: e instanceof Error ? e.message : String(e) }], isError: true });
      }
    }
    default:
      if (id !== undefined && !method?.startsWith('notifications/')) fail(id, -32601, `Unknown method ${method}`);
  }
}

// One message at a time, in order: an agent's query sees the edit it sent before.
let queue = Promise.resolve();
createInterface({ input: process.stdin }).on('line', (line) => {
  if (!line.trim()) return;
  let msg;
  try { msg = JSON.parse(line); } catch { return; }
  queue = queue.then(() => handle(msg)).catch(() => undefined);
});
