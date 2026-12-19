#!/usr/bin/env node
/**
 * `lapinbim.easy`'s element creators (docs/plan-python-notebook-2.md §5.2, decision 3507), written from the command
 * catalogue: each short name (`wall`, `slab`, `column`, `beam`, `door`, `window`, `room`) is a row of SPEC below naming
 * the engine command it runs, how its usual arguments are placed (a segment, a polygon, a point, a host wall) and the
 * short names of a few others (`h` → `height`); everything else the command reads in the catalogue becomes a keyword.
 * The script fails when a command or an argument the spec names is gone from the catalogue, so the short API never
 * promises what the engine no longer has, and writes:
 *
 *   python/lapinbim/_easy_gen.py                        the table `easy.py` builds its functions from
 *   python/lapinbim/easy.pyi                            the signatures, for editor completion
 *   ui/src/modules/scripting/easyApi.generated.ts       the names and keywords, for the notebook's validator and context pack
 *
 *   node scripts/python-easy.mjs            write the files (only when they changed)
 *   node scripts/python-easy.mjs --check    fail when a file is not what the catalogue makes
 *
 * The queries (`walls()`, `selected()`, `storey()`…) and the units are hand-written in python/lapinbim/easy.py: they
 * are not commands.
 */

import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const catalogueFile = join(root, 'engine/src/Platform/Lapin.Protocol/catalogue.json');

/**
 * geometry: segment (start, end → x1 y1 x2 y2), polygon (points), point (at → x y), host (wall → wallId, at → along).
 * extra: the positional arguments after the geometry, `py` → the engine's name (or `virtual`: done by easy.py).
 * alias: keyword-only short names → the engine's. typeClass: the IFC class `type=` is looked up in. storey: the
 * creator builds on a storey (default: the current one).
 */
const SPEC = [
  { name: 'wall', command: 'architecture.addWall', geometry: 'segment', typeClass: 'IfcWallType', storey: true,
    extra: [{ py: 'h', engine: 'height', also: ['height'] }], alias: { base: 'baseOffset', top: 'topOffset' },
    doc: 'A wall from `start` to `end` ((x, y) in metres), `h` high.' },
  { name: 'slab', command: 'architecture.addSlab', geometry: 'polygon', typeClass: 'IfcSlabType', storey: true,
    extra: [{ py: 't', virtual: 'slabThickness', also: ['thickness'] }], alias: {},
    doc: 'A slab over the polygon `points`; `t` its thickness (a slab type of that thickness is found or made).' },
  { name: 'column', command: 'structure.addColumn', geometry: 'point', typeClass: 'IfcColumnType', storey: true,
    extra: [{ py: 'h', virtual: 'columnHeight', also: ['height'] }], alias: { base: 'baseOffset' },
    doc: 'A column at `at` ((x, y)), `h` high; `lean` its degrees from vertical towards `lean_toward` (a leaning column).' },
  { name: 'beam', command: 'structure.addBeam', geometry: 'segment', typeClass: 'IfcBeamType', storey: true,
    extra: [], alias: { top: 'topOffset', top_end: 'topOffsetEnd' },
    doc: 'A beam from `start` to `end` ((x, y)); `top_end` its end\'s top offset (a sloped beam), `insertion` the line the heights give (top, center, bottom).' },
  { name: 'door', command: 'architecture.addDoor', geometry: 'host', typeClass: 'IfcDoorType', storey: false,
    extra: [], alias: { flip_hand: 'flipHand', flip_side: 'flipSide' },
    doc: 'A door in `wall`, `at` metres along it.' },
  { name: 'window', command: 'architecture.addWindow', geometry: 'host', typeClass: 'IfcWindowType', storey: false,
    extra: [], alias: { flip_hand: 'flipHand', flip_side: 'flipSide' },
    doc: 'A window in `wall`, `at` metres along it, `sill` above the floor.' },
  { name: 'room', command: 'architecture.addRoom', geometry: 'polygon', typeClass: null, storey: true,
    extra: [], alias: {},
    doc: 'A room over the polygon `points`.' },
];

const GEOMETRY = {
  segment: { params: [['start', 'point'], ['end', 'point']], uses: ['x1', 'y1', 'x2', 'y2'] },
  polygon: { params: [['points', 'points']], uses: ['points'], hide: ['x', 'y', 'x1', 'y1', 'x2', 'y2'] }, // the engine's older one-rectangle form
  point: { params: [['at', 'point']], uses: ['x', 'y'] },
  host: { params: [['wall', 'wall'], ['at', 'float']], uses: ['wallId', 'along'] },
};

const PY_TYPE = { str: 'str', float: 'float', int: 'int', bool: 'bool', list: 'list', dict: 'dict' };
const snake = (s) => s.replace(/([a-z0-9])([A-Z])/g, '$1_$2').toLowerCase();
const keyword = new Set(['from', 'in', 'is', 'as', 'if', 'or', 'and', 'not', 'class', 'def', 'for', 'with', 'type']);

function build(catalogue) {
  const byName = new Map(catalogue.commands.map((c) => [c.name, c]));
  const out = [];
  for (const s of SPEC) {
    const cmd = byName.get(s.command);
    if (!cmd) throw new Error(`python-easy: the catalogue has no command ${s.command} (for ${s.name}).`);
    const args = new Map((cmd.args ?? []).map((a) => [a.name, a.type ?? null]));
    const need = (...names) => { for (const n of names) if (!args.has(n)) throw new Error(`python-easy: ${s.command} has no argument ${n} (for ${s.name}).`); };
    const g = GEOMETRY[s.geometry];
    need(...g.uses);
    if (s.storey) need('storeyId');
    if (s.typeClass) need('typeId');
    for (const e of s.extra) if (e.engine) need(e.engine);
    for (const e of Object.values(s.alias)) need(e);
    const consumed = new Set([...g.uses, ...(g.hide ?? []), 'storeyId', ...(s.typeClass ? ['typeId'] : []), ...s.extra.map((e) => e.engine).filter(Boolean), ...Object.values(s.alias)]);
    // Every other argument the command reads is a keyword, under its snake_case name.
    const kw = {};
    for (const [a, type] of args) if (!consumed.has(a)) kw[snake(a)] = { engine: a, type: PY_TYPE[type] ?? null };
    for (const [py, a] of Object.entries(s.alias)) kw[py] = { engine: a, type: PY_TYPE[args.get(a)] ?? null };
    for (const k of Object.keys(kw)) if (keyword.has(k) || g.params.some(([p]) => p === k) || s.extra.some((e) => e.py === k)) delete kw[k];
    // Longer spellings that mean a short one: `height=3` for `h=3`, `base_offset=` for `base=`.
    const synonyms = {};
    for (const e of s.extra) for (const w of e.also ?? []) synonyms[w] = e.py;
    for (const [py, a] of Object.entries(s.alias)) if (snake(a) !== py && !(snake(a) in kw)) synonyms[snake(a)] = py;
    for (const w of Object.keys(synonyms)) if (w in kw) delete synonyms[w];
    out.push({
      name: s.name, synonyms, command: s.command, geometry: s.geometry, typeClass: s.typeClass, storey: s.storey, doc: s.doc, label: cmd.label ?? null,
      positional: [...g.params.map(([p, kind]) => ({ py: p, kind })), ...s.extra.map((e) => ({ py: e.py, kind: 'float', ...(e.engine ? { engine: e.engine } : { virtual: e.virtual }) }))],
      keywords: kw,
    });
  }
  return out;
}

const pyAnn = (kind) => ({ point: 'Sequence[float]', points: 'Sequence[Sequence[float]]', wall: 'Any', float: 'float' }[kind] ?? 'Any');
const kwAnn = (t) => (t ? `${t} | None` : 'Any');

function pyGen(items) {
  const lines = [
    '"""Written by scripts/python-easy.mjs from the command catalogue: do not edit (node scripts/python-easy.mjs)."""',
    '',
    'import json',
    '',
    `SPECS = json.loads(${JSON.stringify(JSON.stringify(items, null, 1))})`,
    '',
  ];
  return lines.join('\n');
}

function pyStub(items) {
  const L = [
    '# Written by scripts/python-easy.mjs from the command catalogue: do not edit.',
    'from typing import Any, Sequence',
    '',
    'from ._frame import Obj',
    'from ._model import Element',
    '',
    'Storey = str | float | Element | None',
    '',
  ];
  for (const it of items) {
    const pos = it.positional.map((p) => {
      const optional = p.engine || p.virtual || (it.geometry === 'host' && p.py === 'at');
      return `${p.py}: ${optional ? 'float | None = None' : pyAnn(p.kind)}`;
    });
    const kws = [];
    if (it.storey) kws.push('storey: Storey = None');
    if (it.typeClass) kws.push('type: Any = None');
    for (const [k, v] of Object.entries(it.keywords)) kws.push(`${k}: ${kwAnn(v.type)} = None`);
    for (const k of Object.keys(it.synonyms)) kws.push(`${k}: float | None = None`);
    // Positional parameters without a default come first (Python's rule): the geometry; the rest default to None.
    L.push(`def ${it.name}(${pos.join(', ')}, *, ${kws.join(', ')}) -> Element | Obj:`);
    L.push(`    """${it.doc}"""`);
    L.push('');
  }
  return L.join('\n');
}

function tsGen(items) {
  const data = {};
  for (const it of items) data[it.name] = { positional: it.positional.map((p) => p.py), required: GEOMETRY[it.geometry].params.length - (it.geometry === 'host' ? 1 : 0), keywords: [...(it.storey ? ['storey'] : []), ...(it.typeClass ? ['type'] : []), ...Object.keys(it.keywords), ...Object.keys(it.synonyms)] };
  return [
    '// Written by scripts/python-easy.mjs from the command catalogue: do not edit (node scripts/python-easy.mjs).',
    '',
    'export interface EasyCreator { positional: string[]; required: number; keywords: string[] }',
    '',
    `export const EASY_CREATORS: Record<string, EasyCreator> = ${JSON.stringify(data, null, 2)};`,
    '',
  ].join('\n');
}

const targets = (items) => [
  [join(root, 'python/lapinbim/_easy_gen.py'), pyGen(items)],
  [join(root, 'python/lapinbim/easy.pyi'), pyStub(items)],
  [join(root, 'ui/src/modules/scripting/easyApi.generated.ts'), tsGen(items)],
];

export { SPEC, build };

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const items = build(JSON.parse(readFileSync(catalogueFile, 'utf8')));
  const check = process.argv.includes('--check');
  let stale = 0;
  for (const [file, text] of targets(items)) {
    const was = existsSync(file) ? readFileSync(file, 'utf8') : null;
    if (was === text) continue;
    if (check) { console.error(`python-easy: ${file.slice(root.length + 1)} is not what the catalogue makes; run node scripts/python-easy.mjs`); stale++; }
    else { writeFileSync(file, text); console.log(`wrote ${file.slice(root.length + 1)}`); }
  }
  if (stale) process.exit(1);
}
