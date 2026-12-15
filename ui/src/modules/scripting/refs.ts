/**
 * References picked in the model (docs/plan-python-notebook-2.md §1.5, decision 3504), the pure part: the lines of
 * `lapin.ref` a notebook's reference cell (`# %% [refs]`) holds, read back as chips and written when a pick ends; the
 * name proposed from what was picked; and the references as the prompt's context sees them (name, class, count, part,
 * the elements' key fields).
 *
 *   north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")
 *   ridge = lapin.ref.edge("3Bx…", "ridge")
 *   roof_top = lapin.ref.face("0Kq…", "top")
 *   p1 = lapin.ref.point(12.400, 3.050, 0.000, storey="Ground floor")
 */

export type RefKind = 'elements' | 'edge' | 'face' | 'point';

export interface RefEntry {
  name: string;
  kind: RefKind;
  /** The GlobalIds it names (one for an edge or a face, none for a point). */
  ids: string[];
  /** An edge's or a face's part (`axis`, `top`, `face:3`). */
  part?: string;
  /** A point: x, y, z (m; z over its storey when it names one). */
  point?: [number, number, number];
  storey?: string;
}

/** A reference with its line (0-based) in the cell's source. */
export interface RefLine extends RefEntry { line: number }

const REF_RE = /^\s*([A-Za-z_][A-Za-z0-9_]*)\s*=\s*lapin\.ref\.(elements|edge|face|point)\((.*)\)\s*(?:#.*)?$/;
const TOKEN_RE = /\s*(?:([A-Za-z_]\w*)\s*=\s*)?(?:"((?:[^"\\]|\\.)*)"|'((?:[^'\\]|\\.)*)'|(-?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?))\s*(?:,|$)/y;

interface Arg { key?: string; text?: string; num?: number }

function args(inner: string): Arg[] | null {
  const out: Arg[] = [];
  TOKEN_RE.lastIndex = 0;
  const s = inner.trim();
  let at = 0;
  while (at < s.length) {
    TOKEN_RE.lastIndex = at;
    const m = TOKEN_RE.exec(s);
    if (!m || m[0].length === 0) return null;
    at = TOKEN_RE.lastIndex;
    const text = m[2] ?? m[3];
    out.push({ key: m[1], ...(text !== undefined ? { text: text.replace(/\\(.)/g, '$1') } : { num: Number(m[4]) }) });
  }
  return out;
}

/** One line of Python read as a reference, or null when it is not one Lapin writes. */
export function parseRefLine(line: string): RefEntry | null {
  const m = REF_RE.exec(line);
  if (!m) return null;
  const [, name, kind, inner] = m;
  const a = args(inner);
  if (!a) return null;
  const plain = a.filter((x) => !x.key);
  const kw = (k: string) => a.find((x) => x.key === k);
  if (kind === 'elements') {
    if (!plain.length || plain.some((x) => x.text === undefined)) return null;
    return { name, kind, ids: plain.map((x) => x.text!) };
  }
  if (kind === 'edge' || kind === 'face') {
    const id = plain[0]?.text ?? kw('id')?.text;
    const part = plain[1]?.text ?? kw('part')?.text;
    return id && part ? { name, kind, ids: [id], part } : null;
  }
  const nums = plain.map((x) => x.num);
  if (nums.length < 2 || nums.some((n) => n === undefined || !Number.isFinite(n))) return null;
  const storey = kw('storey')?.text;
  return { name, kind: 'point', ids: [], point: [nums[0]!, nums[1]!, nums[2] ?? 0], ...(storey ? { storey } : {}) };
}

/** The references a cell's source holds, in order, with their lines. */
export function parseRefs(source: string): RefLine[] {
  const out: RefLine[] = [];
  source.split('\n').forEach((l, line) => { const r = parseRefLine(l); if (r) out.push({ ...r, line }); });
  return out;
}

const q = (s: string) => `"${s.replace(/\\/g, '\\\\').replace(/"/g, '\\"')}"`;
const num = (n: number) => (Math.abs(n) < 5e-7 ? 0 : n).toFixed(3);

/** A reference as the line of Python that makes it. */
export function refLine(r: RefEntry): string {
  switch (r.kind) {
    case 'elements': return `${r.name} = lapin.ref.elements(${r.ids.map(q).join(', ')})`;
    case 'edge': case 'face': return `${r.name} = lapin.ref.${r.kind}(${q(r.ids[0] ?? '')}, ${q(r.part ?? '')})`;
    case 'point': {
      const [x, y, z] = r.point ?? [0, 0, 0];
      return `${r.name} = lapin.ref.point(${num(x)}, ${num(y)}, ${num(z)}${r.storey ? `, storey=${q(r.storey)}` : ''})`;
    }
  }
}

/** What a new reference cell starts with: the import, so it runs from a terminal too. */
export const REFS_HEAD = 'import lapinbim as lapin';

/** A reference written into a reference cell's source: in place of the one of its name, else after the last line. */
export function upsertRef(source: string, r: RefEntry): string {
  const lines = source ? source.split('\n') : [];
  const at = parseRefs(source).find((x) => x.name === r.name);
  if (at) { lines[at.line] = refLine(r); return lines.join('\n'); }
  while (lines.length && !lines[lines.length - 1].trim()) lines.pop();
  if (!lines.some((l) => /^\s*import\s+lapinbim\b/.test(l))) lines.unshift(REFS_HEAD);
  lines.push(refLine(r));
  return lines.join('\n');
}

/** A reference taken out of the cell (its line). */
export function removeRef(source: string, name: string): string {
  const at = parseRefs(source).find((x) => x.name === name);
  if (!at) return source;
  const lines = source.split('\n');
  lines.splice(at.line, 1);
  return lines.join('\n');
}

/**
 * A line put into code at the cursor (`pos`, a character offset): on a line of its own, with the indentation of the line
 * the cursor is on; where the cursor stands inside a line, after that line. Returns the code and the cursor after it.
 */
export function insertAtCursor(code: string, pos: number | null | undefined, line: string): { code: string; cursor: number } {
  const at = pos == null ? code.length : Math.max(0, Math.min(code.length, pos));
  const start = code.lastIndexOf('\n', at - 1) + 1;
  let end = code.indexOf('\n', at);
  if (end < 0) end = code.length;
  const current = code.slice(start, end);
  const indent = /^\s*/.exec(current)?.[0] ?? '';
  if (!current.trim()) {
    const text = indent + line;
    return { code: code.slice(0, start) + text + code.slice(end), cursor: start + text.length };
  }
  const text = `\n${indent}${line}`;
  return { code: code.slice(0, end) + text + code.slice(end), cursor: end + text.length };
}

/** An IFC class as a word of Python: `IfcWall` → `wall`, `IfcBuildingElementProxy` → `building_element_proxy`. */
export function classWord(cls: string): string {
  const w = cls.replace(/^Ifc/, '').replace(/Type$/, '_type').replace(/([a-z0-9])([A-Z])/g, '$1_$2').toLowerCase().replace(/[^a-z0-9_]/g, '');
  return w || 'element';
}

export function plural(word: string): string {
  if (/(s|x|ch|sh)$/.test(word)) return `${word}es`;
  if (/[^aeiou]y$/.test(word)) return `${word.slice(0, -1)}ies`;
  return `${word}s`;
}

/** A name not among `taken`: the word itself, else with `_2`, `_3`… (`numbered`: `beam_1`, `p1` from the start). */
function free(base: string, taken: ReadonlySet<string>, numbered: 'underscore' | 'plain' | null): string {
  if (!numbered && !taken.has(base)) return base;
  for (let i = numbered ? 1 : 2; ; i++) {
    const n = numbered === 'plain' ? `${base}${i}` : `${base}_${i}`;
    if (!taken.has(n)) return n;
  }
}

/**
 * The name proposed for what was picked (decision 3504): several elements of one class its plural (`walls`), of several
 * classes `elements`; one element its class numbered (`beam_1`); a part the element's word and the part (`roof_ridge`,
 * `wall_1_axis` when several); a point `p1`, `p2`…
 */
export function proposeName(r: Pick<RefEntry, 'kind' | 'part'>, classes: readonly string[], taken: Iterable<string> = []): string {
  const used = new Set(taken);
  if (r.kind === 'point') return free('p', used, 'plain');
  const kinds = [...new Set(classes)];
  const word = kinds.length === 1 ? classWord(kinds[0]) : 'element';
  if (r.kind === 'elements') return classes.length > 1 ? free(kinds.length === 1 ? plural(word) : 'elements', used, null) : free(word, used, 'underscore');
  const part = (r.part ?? 'part').replace(/[^A-Za-z0-9_]+/g, '_').replace(/^_+|_+$/g, '') || 'part';
  return free(`${word}_${part}`, used, null);
}

/** Whether a name can be a reference's: a Python identifier, not a keyword, not `lapin`. */
const KEYWORDS = new Set(['False', 'None', 'True', 'and', 'as', 'assert', 'async', 'await', 'break', 'class', 'continue', 'def', 'del', 'elif', 'else', 'except',
  'finally', 'for', 'from', 'global', 'if', 'import', 'in', 'is', 'lambda', 'nonlocal', 'not', 'or', 'pass', 'raise', 'return', 'try', 'while', 'with', 'yield', 'lapin']);
export const isRefName = (name: string): boolean => /^[A-Za-z_][A-Za-z0-9_]*$/.test(name) && !KEYWORDS.has(name);

/** What the prompt's context knows of an element: its class, name, storey and a few of its fields. */
export interface RefNode { type: string; name?: string | null; props?: Record<string, unknown> }
export type RefLookup = (id: string) => RefNode | undefined;

function fields(n: RefNode): string {
  const keep: string[] = [];
  for (const [k, v] of Object.entries(n.props ?? {})) {
    if (keep.length >= 6) break;
    if (typeof v === 'number') keep.push(`${k}=${Math.round(v * 1000) / 1000}`);
    else if (typeof v === 'string' && v.length <= 40) keep.push(`${k}=${JSON.stringify(v)}`);
    else if (typeof v === 'boolean') keep.push(`${k}=${v}`);
  }
  return keep.join(', ');
}

/**
 * The references of a reference cell for a prompt (decision 3501's transcript): one line each, what the name holds, so a
 * prompt can say "a lintel over each opening of `north_walls`". Elements gone from the model are said to be gone.
 */
export function describeRefs(source: string, lookup?: RefLookup, perRef = 4): string {
  const lines: string[] = [];
  for (const r of parseRefs(source)) {
    if (r.kind === 'point') {
      const [x, y, z] = r.point!;
      lines.push(`- \`${r.name}\`: a point (${num(x)}, ${num(y)}, ${num(z)}) m${r.storey ? ` on storey "${r.storey}"` : ''}; a tuple, .world adds the storey's elevation`);
      continue;
    }
    const nodes = r.ids.map((id) => ({ id, n: lookup?.(id) }));
    const gone = nodes.filter((x) => lookup && !x.n).length;
    const classes = [...new Set(nodes.filter((x) => x.n).map((x) => x.n!.type))];
    if (r.kind === 'elements') {
      const head = `- \`${r.name}\`: ${r.ids.length} element${r.ids.length === 1 ? '' : 's'}${classes.length ? ` (${classes.join(', ')})` : ''}, a list of lapin Elements`;
      const each = nodes.filter((x) => x.n).slice(0, perRef).map((x) => `  - ${x.id} ${x.n!.type}${x.n!.name ? ` "${x.n!.name}"` : ''}${fields(x.n!) ? `: ${fields(x.n!)}` : ''}`);
      const more = r.ids.length - gone > perRef ? [`  - … ${r.ids.length - gone - perRef} more`] : [];
      lines.push([head, ...each, ...more, ...(gone ? [`  - ${gone} no longer in the model`] : [])].join('\n'));
    } else {
      const n = nodes[0]?.n;
      const what = r.kind === 'edge' ? 'an edge (.points, .start, .end, .length)' : 'a face (.outline, .normal, .plane, .area)';
      lines.push(`- \`${r.name}\`: ${what}, the part "${r.part}" of ${n ? `${n.type}${n.name ? ` "${n.name}"` : ''}` : 'an element'} ${r.ids[0]}${lookup && !n ? ' (no longer in the model)' : ''}`);
    }
  }
  return lines.join('\n');
}

/** The ids of the elements a reference names that the model no longer has. */
export function missingIds(r: RefEntry, has: (id: string) => boolean): string[] {
  return r.ids.filter((id) => !has(id));
}
