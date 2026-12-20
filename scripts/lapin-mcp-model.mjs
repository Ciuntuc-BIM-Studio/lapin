/**
 * The model graph of the MCP bridge (docs/plan-mcp-small-models.md, S2): the open project as short questions. Pure
 * functions over the engine's snapshot (`doc.snapshot`: nodes and relations) and its quantities (`quantities.many`),
 * so an agent never has to read the whole model. The rules (a class asked for in words, a storey by name, a field that
 * is a quantity, an attribute or a parameter of the element or its type, filters, count/sum/avg/min/max by code) are
 * those of the in-app assistant (ui/src/assistant/tools.ts), written again here because the bridge has no
 * dependencies; both stay in step through the same cases in the tests (`lapin-mcp-model.test.mjs`).
 */

export const MAX_CHARS = 6000;
const round = (v) => Math.round(v * 1000) / 1000;
const lc = (s) => String(s).toLowerCase();
export class AskError extends Error {}

/** The snapshot as lookups: nodes by id, relations by member, the type of an element, the storeys in elevation order. */
export function modelOf(snapshot) {
  const nodes = new Map((snapshot.nodes ?? []).map((n) => [n.id, n]));
  const relations = snapshot.relations ?? [];
  const typeIds = new Map();
  const touching = new Map();
  for (const r of relations) {
    if (r.class === 'IfcRelDefinesByType') for (const id of r.related ?? []) typeIds.set(id, r.relating);
    for (const id of [r.relating, ...(r.related ?? [])]) (touching.get(id) ?? touching.set(id, []).get(id)).push(r);
  }
  // The class each node counts as (ClassedGroups.ElementClass): one of an IFC class is the class it is written as in IFC
  // (IfcReclass.WrittenClass: its type's or its own chosen class, else a Studio solid's exportAs, a placed part classed as a
  // window: report #355); one of Lapin's own class (LapinSkirting) keeps it. The lists, filters and counts use it.
  const chosen = (n) => { const c = n?.props?.ifcExport?.class; return typeof c === 'string' && c.trim() ? c.trim() : null; };
  const written = new Map();
  const classOf = (n) => {
    let c = written.get(n.id);
    if (c === undefined) {
      const ea = n.props?.exportAs;
      c = !String(n.type).startsWith('Ifc') ? n.type : chosen(nodes.get(typeIds.get(n.id))) ?? chosen(n) ?? (typeof ea === 'string' && ea.length > 3 && ea.startsWith('Ifc') ? ea : n.type);
      written.set(n.id, c);
    }
    return c;
  };
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props?.elevation ?? 0) - Number(b.props?.elevation ?? 0));
  return { nodes, relations, typeIds, touching, storeys, classOf, typeOf: (id) => nodes.get(typeIds.get(id)) ?? null };
}

/** An element: contained in a storey (walls, doors, slabs, rooms…), not a view, a type or a material. */
const isElement = (n) => n.storeyId != null && n.type !== 'IfcBuildingStorey';
const classesPresent = (m) => [...new Set([...m.nodes.values()].filter(isElement).map(m.classOf))].sort();

/** The classes asked for (several comma-separated, plurals, with or without Ifc), as the model has them; null: every element. */
export function resolveClasses(m, q) {
  if (q == null || q === '') return null;
  const asked = (Array.isArray(q) ? q.map(String) : String(q).split(',')).map((s) => s.trim()).filter(Boolean);
  if (!asked.length) return null;
  const present = [...new Set([...m.nodes.values()].map(m.classOf))];
  const bare = (c) => lc(c).replace(/^(ifc|lapin)/, '');
  const out = [];
  for (const a of asked) {
    const want = [lc(a), bare(a), bare(a).replace(/ies$/, 'y'), bare(a).replace(/e?s$/, '')];
    const hit = present.filter((c) => want.includes(lc(c)) || want.includes(bare(c)));
    if (!hit.length) throw new AskError(`No class "${a}" in the model. Classes present: ${classesPresent(m).join(', ')}.`);
    out.push(...hit);
  }
  return [...new Set(out)];
}

function resolveStorey(m, q) {
  if (q == null || q === '') return null;
  const s = lc(String(q).trim());
  const hit = m.storeys.find((n) => n.id === q) ?? m.storeys.find((n) => lc(n.name) === s) ?? m.storeys.find((n) => lc(n.name).includes(s));
  if (!hit) throw new AskError(`No storey "${q}". Storeys: ${m.storeys.map((n) => n.name).join(', ')}.`);
  return hit;
}

const storeyName = (m, n) => (n.storeyId ? m.nodes.get(n.storeyId)?.name ?? null : null);
const paramsOf = (n) => (n && Array.isArray(n.props?.params) ? n.props.params : []);
const BUILTIN = ['id', 'class', 'name', 'storey', 'type'];
const isBuiltin = (f) => BUILTIN.includes(lc(f));
const rank = (set) => (/^Qto_.*BaseQuantities$/.test(set) ? 0 : /^Qto_/.test(set) ? 1 : 2);

/** A field of an element: a built-in, a Set.Name parameter or quantity, a quantity, an attribute, or a parameter of its own or its type's. */
export function fieldValue(m, n, field, q) {
  const f = field.trim();
  switch (lc(f)) {
    case 'id': return n.id;
    case 'class': return m.classOf(n);
    case 'name': return n.name;
    case 'storey': return storeyName(m, n);
    case 'type': return m.typeOf(n.id)?.name ?? null;
  }
  const type = m.typeOf(n.id);
  const whole = (q ?? []).filter((s) => !s.part); // the element's own sets, not its lintels' or layers'
  const dot = f.indexOf('.');
  if (dot > 0) {
    const [set, name] = [f.slice(0, dot), f.slice(dot + 1)];
    const own = set === 'Lapin_Parameters' ? '' : set;
    for (const holder of [n, type]) {
      const p = paramsOf(holder).find((x) => lc(x.pset ?? '') === lc(own) && lc(x.name) === lc(name));
      if (p && p.value != null && typeof p.value !== 'object') return p.value;
    }
    const qty = whole.find((s) => lc(s.name) === lc(set))?.quantities.find((x) => lc(x.name) === lc(name));
    return qty ? round(qty.value) : undefined;
  }
  for (const s of [...whole].sort((a, b) => rank(a.name) - rank(b.name))) {
    const x = s.quantities.find((y) => lc(y.name) === lc(f));
    if (x) return round(x.value);
  }
  const key = Object.keys(n.props ?? {}).find((k) => lc(k) === lc(f));
  if (key) { const v = n.props[key]; if (v === null || typeof v !== 'object') return typeof v === 'number' ? round(v) : v; }
  for (const holder of [n, type]) {
    const p = paramsOf(holder).find((x) => lc(x.name) === lc(f));
    if (p && p.value != null && typeof p.value !== 'object') return p.value;
  }
  return undefined;
}

/** A number, or a measure as a model may write it ("1 m", "1,2", "900 mm"), in metres; null for anything else. */
export function measure(x) {
  if (typeof x === 'number') return Number.isFinite(x) ? x : null;
  if (typeof x !== 'string') return null;
  const m = /^\s*(-?\d+(?:[.,]\d+)?)\s*(mm|cm|m|m2|m²|m3|m³)?\s*$/i.exec(x);
  if (!m) return null;
  const n = Number(m[1].replace(',', '.'));
  return m[2]?.toLowerCase() === 'mm' ? n / 1000 : m[2]?.toLowerCase() === 'cm' ? n / 100 : n;
}

const OPS = { gt: '>', greater_than: '>', gte: '>=', ge: '>=', lt: '<', less_than: '<', lte: '<=', le: '<=', eq: '=', '==': '=', equals: '=', is: '=', ne: '!=', '<>': '!=', not_equals: '!=', neq: '!=', has: 'exists', not_null: 'exists', is_null: 'missing', not_exists: 'missing', like: 'contains' };
const normOp = (op) => OPS[String(op).trim().toLowerCase()] ?? String(op).trim();

function holds(v, w) {
  if (w.op === 'exists') return v !== undefined && v !== null && v !== '';
  if (w.op === 'missing') return v === undefined || v === null || v === '';
  if (v === undefined || v === null) return w.op === '!=';
  const [a, b] = [measure(v), measure(w.value)];
  if (a !== null && b !== null && w.op !== 'contains') {
    switch (w.op) {
      case '=': return Math.abs(a - b) < 1e-9;
      case '!=': return Math.abs(a - b) >= 1e-9;
      case '>': return a > b;
      case '>=': return a >= b - 1e-9;
      case '<': return a < b;
      case '<=': return a <= b + 1e-9;
    }
  }
  const [s, t] = [lc(v), lc(w.value ?? '')];
  switch (w.op) {
    case '=': return s === t;
    case '!=': return s !== t;
    case 'contains': return s.includes(t);
    case '>': return s > t;
    case '>=': return s >= t;
    case '<': return s < t;
    case '<=': return s <= t;
    default: throw new AskError(`"${w.op}" is not a comparison (=, !=, >, >=, <, <=, contains, exists, missing).`);
  }
}

const compare = (x, y) => {
  if (x === y) return 0;
  if (x === undefined || x === null) return 1;
  if (y === undefined || y === null) return -1;
  return typeof x === 'number' && typeof y === 'number' ? x - y : String(x).localeCompare(String(y));
};

/** The elements a filter picks (class, storey, type, name_contains, where[{field, op, value}]), measured when a field asks for it. */
export async function select(m, a, quantitiesOf, fields = []) {
  const classes = resolveClasses(m, a.class);
  const storey = resolveStorey(m, a.storey);
  const type = typeof a.type === 'string' && a.type.trim() ? lc(a.type.trim()) : null;
  const name = typeof a.name_contains === 'string' && a.name_contains.trim() ? lc(a.name_contains.trim()) : null;
  const raw = Array.isArray(a.where) ? a.where : a.where && typeof a.where === 'object' ? [a.where] : [];
  for (const w of raw) if (!w || typeof w.field !== 'string' || typeof w.op !== 'string') throw new AskError('Each condition needs a field and an op.');
  const where = raw.map((w) => ({ ...w, op: normOp(w.op) }));
  let nodes = [...m.nodes.values()].filter((n) => (classes ? classes.includes(m.classOf(n)) : isElement(n)));
  if (storey) nodes = nodes.filter((n) => n.storeyId === storey.id);
  if (name) nodes = nodes.filter((n) => lc(n.name).includes(name));
  if (type) nodes = nodes.filter((n) => { const t = m.typeOf(n.id); return !!t && (t.id === a.type || lc(t.name).includes(type)); });
  const needQ = [...fields, ...where.map((w) => w.field)].some((f) => !isBuiltin(f));
  const q = needQ && nodes.length ? await quantitiesOf(nodes.map((n) => n.id)) : {};
  const unknown = where.filter((w) => w.op !== 'missing' && nodes.length && nodes.every((n) => fieldValue(m, n, w.field, q[n.id]) === undefined)).map((w) => w.field);
  const hint = unknown.length ? `No element here has ${unknown.join(', ')}. Fields they have: ${knownFields(m, nodes[0], q[nodes[0].id]).join(', ')}.` : undefined;
  if (where.length) nodes = nodes.filter((n) => where.every((w) => holds(fieldValue(m, n, w.field, q[n.id]), w)));
  return { nodes, q, hint };
}

function knownFields(m, n, q) {
  const names = new Set();
  for (const s of (q ?? []).filter((x) => !x.part)) for (const x of s.quantities) names.add(x.name);
  for (const [k, v] of Object.entries(n.props ?? {})) if (v === null || typeof v !== 'object') names.add(k);
  for (const p of paramsOf(n)) names.add(p.pset ? `${p.pset}.${p.name}` : p.name);
  return [...names].slice(0, 30);
}

/** JSON within MAX_CHARS that still parses: the rows are cut (never a string) and `truncated` said. */
function capped(result, rowsKey) {
  let out = result;
  while (JSON.stringify(out).length > MAX_CHARS && Array.isArray(out[rowsKey]) && out[rowsKey].length > 1) out = { ...out, [rowsKey]: out[rowsKey].slice(0, Math.floor(out[rowsKey].length * 0.7)), truncated: true };
  return out;
}

const pageOf = (a) => ({ offset: Math.max(0, Number.isInteger(a.offset) ? a.offset : 0), limit: Math.min(50, Math.max(1, Number.isInteger(a.limit) ? a.limit : 20)) });
const byStorey = (m) => { const order = new Map(m.storeys.map((s, i) => [s.id, i])); return (x, y) => (order.get(x.storeyId) ?? 1e9) - (order.get(y.storeyId) ?? 1e9) || compare(x.type, y.type) || compare(x.name, y.name); };

/** The project in a kilobyte: storeys with counts, elements by class, types with their use, materials, schedules. */
export function overview(m) {
  const elements = [...m.nodes.values()].filter(isElement);
  const byClass = {};
  for (const n of elements) byClass[m.classOf(n)] = (byClass[m.classOf(n)] ?? 0) + 1;
  const use = new Map();
  for (const [id, t] of m.typeIds) if (m.nodes.has(id)) use.set(t, (use.get(t) ?? 0) + 1);
  const types = [...m.nodes.values()].filter((n) => /Type$/.test(n.type) && n.type.startsWith('Ifc'))
    .map((t) => ({ id: t.id, class: t.type, name: t.name, elements: use.get(t.id) ?? 0 })).sort((a, b) => compare(a.class, b.class) || b.elements - a.elements).slice(0, 60);
  return capped({
    project: [...m.nodes.values()].find((n) => n.type === 'IfcProject')?.name ?? null,
    storeys: m.storeys.map((s) => ({ id: s.id, name: s.name, elevation: round(Number(s.props?.elevation ?? 0)), elements: elements.filter((n) => n.storeyId === s.id).length })),
    elements_by_class: byClass, total_elements: elements.length, types,
    materials: [...m.nodes.values()].filter((n) => n.type === 'IfcMaterial').map((x) => x.name).slice(0, 40),
    units: 'lengths m, areas m², volumes m³',
  }, 'types');
}

/** A page of elements: id, class, name, storey, type and the fields asked for (quantities, attributes, parameters). */
export async function elements(m, a, quantitiesOf) {
  const asked = (Array.isArray(a.fields) ? a.fields.map(String) : []).filter((f) => !isBuiltin(f)).slice(0, 8);
  const sortBy = typeof a.sort_by === 'string' && a.sort_by.trim() ? a.sort_by.trim() : null;
  let { nodes, q, hint } = await select(m, a, quantitiesOf, sortBy ? [...asked, sortBy] : asked);
  const sorted = [...nodes].sort(byStorey(m));
  if (sortBy) { const val = (n) => fieldValue(m, n, sortBy, q[n.id]); sorted.sort((x, y) => compare(val(x), val(y)) * (a.descending === true ? -1 : 1)); }
  const { offset, limit } = pageOf(a);
  const page = sorted.slice(offset, offset + limit);
  if (!asked.length && page.length && !Object.keys(q).length && resolveClasses(m, a.class)?.length === 1) q = await quantitiesOf(page.map((n) => n.id));
  // With no field asked, the first quantities of the base set (Length, Width, Height, Area…).
  const fields = asked.length ? asked : (() => { const s = (q[page[0]?.id] ?? []).filter((x) => !x.part).sort((x, y) => rank(x.name) - rank(y.name))[0]; return (s?.quantities ?? []).slice(0, 4).map((x) => x.name); })();
  const rows = page.map((n) => Object.fromEntries([['id', n.id], ['class', m.classOf(n)], ['name', n.name], ['storey', storeyName(m, n)], ['type', m.typeOf(n.id)?.name ?? null], ...fields.map((f) => [f, fieldValue(m, n, f, q[n.id]) ?? null])].filter(([, v]) => v !== null)));
  const more = offset + page.length < sorted.length;
  return capped({ ...(hint ? { note: hint } : {}), total: sorted.length, offset, rows, ...(more ? { next_offset: offset + page.length } : {}) }, 'rows');
}

/** Counts, sums, averages, minima and maxima, by code, in groups: the model never adds numbers in its head. */
export async function aggregate(m, a, quantitiesOf) {
  const groupBy = (Array.isArray(a.group_by) ? a.group_by.map(String) : typeof a.group_by === 'string' ? [a.group_by] : []).slice(0, 3);
  const metrics = (Array.isArray(a.metrics) && a.metrics.length ? a.metrics : [{ op: 'count' }]).slice(0, 6);
  for (const x of metrics) {
    if (!['count', 'sum', 'avg', 'min', 'max'].includes(x?.op)) throw new AskError(`"${x?.op}" is not count, sum, avg, min or max.`);
    if (x.op !== 'count' && !x.field) throw new AskError(`${x.op} needs a field.`);
  }
  const { nodes, q, hint } = await select(m, a, quantitiesOf, [...groupBy, ...metrics.flatMap((x) => (x.field ? [x.field] : []))]);
  const groups = new Map();
  for (const n of nodes) {
    const keys = groupBy.map((g) => fieldValue(m, n, g, q[n.id]) ?? null);
    const k = JSON.stringify(keys);
    (groups.get(k) ?? groups.set(k, { keys, members: [] }).get(k)).members.push(n);
  }
  const order = new Map(m.storeys.map((s, i) => [s.name, i]));
  const rankOf = (g, v) => (lc(g) === 'storey' ? order.get(String(v)) ?? 1e9 : 0);
  const list = [...groups.values()].sort((x, y) => { for (let i = 0; i < groupBy.length; i++) { const d = rankOf(groupBy[i], x.keys[i]) - rankOf(groupBy[i], y.keys[i]) || compare(x.keys[i], y.keys[i]); if (d) return d; } return 0; });
  const label = (x) => (x.op === 'count' ? 'count' : `${x.op}(${x.field})`);
  const compute = (members, x) => {
    if (x.op === 'count') return { value: members.length, missing: 0 };
    const vals = []; let missing = 0;
    for (const n of members) {
      const v = fieldValue(m, n, x.field, q[n.id]);
      const num = typeof v === 'number' ? v : typeof v === 'string' && v.trim() !== '' && Number.isFinite(Number(v)) ? Number(v) : null;
      if (num === null) missing++; else vals.push(num);
    }
    if (!vals.length) return { value: null, missing };
    const sum = vals.reduce((s, y) => s + y, 0);
    return { value: round(x.op === 'sum' ? sum : x.op === 'avg' ? sum / vals.length : x.op === 'min' ? Math.min(...vals) : Math.max(...vals)), missing };
  };
  const totals = metrics.map((x) => compute(nodes, x));
  const missing = Object.fromEntries(metrics.map((x, i) => [label(x), totals[i].missing]).filter(([, v]) => v));
  return capped({
    elements: nodes.length, ...(hint ? { note: hint } : {}),
    groups: list.slice(0, 200).map((g) => Object.fromEntries([...groupBy.map((c, i) => [c, g.keys[i]]), ...metrics.map((x) => [label(x), compute(g.members, x).value])])),
    total: Object.fromEntries(metrics.map((x, i) => [label(x), totals[i].value])),
    ...(Object.keys(missing).length ? { elements_without_the_field: missing } : {}),
    units: 'lengths m, areas m², volumes m³',
  }, 'groups');
}

const brief = (n, m) => ({ id: n.id, class: m.classOf(n), name: n.name });

/** What an element is tied to, by relation class: its storey, its type, what hosts or fills it, its materials, its parts. */
export function neighbors(m, id, relation) {
  const n = m.nodes.get(id);
  if (!n) throw new AskError(`No element ${id}: lapin_elements or lapin_pick finds ids.`);
  const out = {};
  for (const r of m.touching.get(id) ?? []) {
    if (relation && !lc(r.class).includes(lc(relation))) continue;
    const role = r.relating === id ? 'relating' : 'related';
    const others = (role === 'relating' ? r.related ?? [] : [r.relating, ...(r.related ?? []).filter((x) => x !== id)]).map((x) => m.nodes.get(x)).filter(Boolean).map((x) => brief(x, m));
    if (!others.length) continue;
    const key = `${r.class} (${role === 'relating' ? 'it is the one that…' : 'it is among…'})`;
    (out[key] ??= []).push(...others);
  }
  for (const k of Object.keys(out)) if (out[k].length > 12) out[k] = [...out[k].slice(0, 12), { more: out[k].length - 12 }];
  return { element: brief(n, m), storey: storeyName(m, n), type: m.typeOf(id)?.name ?? null, relations: out };
}

/** How two elements are tied: the shortest chain through the relations (at most 6 steps). */
export function path(m, from, to) {
  for (const id of [from, to]) if (!m.nodes.has(id)) throw new AskError(`No element ${id}.`);
  const prev = new Map([[from, null]]);
  let level = [from];
  for (let d = 0; d < 6 && level.length && !prev.has(to); d++) {
    const next = [];
    for (const id of level) for (const r of m.touching.get(id) ?? []) {
      for (const o of [r.relating, ...(r.related ?? [])]) if (o !== id && m.nodes.has(o) && !prev.has(o) && (r.related?.length ?? 0) < 400) { prev.set(o, { id, rel: r.class }); next.push(o); }
    }
    level = next;
  }
  if (!prev.has(to)) return { connected: false, note: 'No chain of up to 6 relations joins them.' };
  const steps = [];
  for (let id = to; id; id = prev.get(id)?.id) steps.unshift({ ...brief(m.nodes.get(id), m), via: prev.get(id)?.rel });
  return { connected: true, steps };
}

const WORD = (s) => lc(s).replace(/([a-z])([A-Z])/g, '$1 $2').split(/[^a-z0-9]+/).filter(Boolean).map((w) => (w.length > 3 && w.endsWith('s') ? w.slice(0, -1) : w));
const PICK_STOP = new Set(['the', 'a', 'an', 'in', 'on', 'of', 'at', 'to', 'with', 'ifc']);

/** "the wall in the kitchen": elements whose class, name, type or storey carry the words (the best 8, with why). */
export function pick(m, text) {
  const words = WORD(text).filter((w) => !PICK_STOP.has(w));
  if (!words.length) throw new AskError('Say what to look for, e.g. "door ground floor".');
  const scored = [];
  for (const n of m.nodes.values()) {
    if (!isElement(n)) continue;
    const hay = { class: new Set(WORD(m.classOf(n))), name: new Set(WORD(n.name)), type: new Set(WORD(m.typeOf(n.id)?.name ?? '')), storey: new Set(WORD(storeyName(m, n) ?? '')) };
    const why = [];
    let s = 0;
    for (const w of words) for (const [k, set] of Object.entries(hay)) if (set.has(w)) { s += k === 'class' ? 3 : 2; why.push(`${k}: ${w}`); break; }
    if (s) scored.push([s, n, why]);
  }
  scored.sort((a, b) => b[0] - a[0] || compare(a[1].name, b[1].name));
  return { matches: scored.slice(0, 8).map(([, n, why]) => ({ ...brief(n, m), storey: storeyName(m, n), because: why.join(', ') })), total: scored.length, note: 'Check the match (lapin_neighbors) before changing it.' };
}

const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);
const SHOWN = 10;

/**
 * What `doc.preview` said (the engine tried the command on a copy and gave it back: nothing changed) as a short answer for
 * a model: what would be created (by class, with the first ids), what would change (the properties that differ, from → to),
 * what would be removed. `m` is the model as it is now; `problem` is the engine's refusal, unchanged.
 */
export function previewSummary(preview, m) {
  if (preview?.problem) return { dryRun: true, ok: false, problem: preview.problem, note: 'Nothing was changed.' };
  const created = [], changed = [];
  for (const c of preview?.changed ?? []) {
    if (c.created) { created.push(c); continue; }
    const now = m.nodes.get(c.id);
    const diff = {};
    for (const [k, v] of Object.entries(c.props ?? {})) if (!same(v, now?.props?.[k])) diff[k] = [now?.props?.[k] ?? null, v];
    changed.push({ id: c.id, class: c.type, name: now?.name ?? null, ...(Object.keys(diff).length ? { changes: diff } : { changes: 'no property shown differs (a name or a relation, not a property)' }) });
  }
  const byClass = {};
  for (const c of created) byClass[c.type] = (byClass[c.type] ?? 0) + 1;
  const removed = (preview?.removed ?? []).map((id) => ({ id, class: m.nodes.get(id)?.type ?? null, name: m.nodes.get(id)?.name ?? null }));
  const cut = (xs) => (xs.length > SHOWN ? [...xs.slice(0, SHOWN), { more: xs.length - SHOWN }] : xs);
  return {
    dryRun: true, ok: true,
    wouldCreate: { total: created.length, byClass, first: created.filter((c) => !/Type$|Material|Layer/.test(c.type)).slice(0, 5).map((c) => ({ id: c.id, class: c.type })) },
    wouldChange: cut(changed), wouldRemove: cut(removed),
    note: 'Nothing was changed. Run it again without dryRun to do it.',
  };
}

