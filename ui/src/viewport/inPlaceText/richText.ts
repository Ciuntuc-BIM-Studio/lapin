/**
 * A text's formatting as the engine keeps it (`rich`, docs/plan-rich-text.md): paragraphs, each with its alignment, its list
 * (bullets or numbers) and level, of runs of words each with its own formatting; and the in-place editor's document (TipTap's
 * JSON) both ways, pure. `text` stays the plain words (paragraphs joined by newlines), so search, tokens, schedules and older
 * builds read it; a text with no formatting keeps no `rich` (as before).
 */

/** A run of words and its formatting: bold, italic, underline, overline, strikethrough, sub- or superscript, colour, height (paper mm). */
export interface RichRun { t: string; b?: boolean; i?: boolean; u?: boolean; o?: boolean; s?: boolean; sub?: boolean; sup?: boolean; color?: string; height?: number }

/** A paragraph: its runs, its alignment (none: the text's), its list and its level (an indent step each). */
export interface RichPara { runs: RichRun[]; align?: 'left' | 'center' | 'right'; list?: 'bullet' | 'number'; level?: number }

/** TipTap's JSON of a node. */
export interface PmNode { type: string; attrs?: Record<string, unknown>; content?: PmNode[]; text?: string; marks?: { type: string; attrs?: Record<string, unknown> }[] }

/** The flags a run may carry, each a mark of the editor's of the same name. */
export const RUN_FLAGS = ['b', 'i', 'u', 'o', 's', 'sub', 'sup'] as const;
type Flag = (typeof RUN_FLAGS)[number];
const MARK_OF: Record<Flag, string> = { b: 'bold', i: 'italic', u: 'underline', o: 'overline', s: 'strike', sub: 'subscript', sup: 'superscript' };
const FLAG_OF: Record<string, Flag> = Object.fromEntries(Object.entries(MARK_OF).map(([k, v]) => [v, k as Flag]));

/** The deepest a list or an indent goes. */
export const MAX_LEVEL = 8;

/** Whether two runs are formatted alike (their words aside). */
export function sameFormat(a: RichRun, b: RichRun): boolean {
  return RUN_FLAGS.every((f) => !!a[f] === !!b[f]) && (a.color ?? null) === (b.color ?? null) && (a.height ?? null) === (b.height ?? null);
}

/** Runs of the same formatting joined, empty ones dropped (an empty paragraph keeps one empty run). */
export function mergeRuns(runs: RichRun[]): RichRun[] {
  const o: RichRun[] = [];
  for (const r of runs) {
    if (!r.t) continue;
    const last = o[o.length - 1];
    if (last && sameFormat(last, r)) last.t += r.t;
    else o.push({ ...r });
  }
  return o.length ? o : [{ t: '' }];
}

/** The plain words: each paragraph's runs, paragraphs on their own lines. */
export function plainOf(paras: RichPara[]): string {
  return paras.map((p) => p.runs.map((r) => r.t).join('')).join('\n');
}

/** Whether the paragraphs carry nothing but words: then the text keeps no `rich`. */
export function isPlain(paras: RichPara[]): boolean {
  return paras.every((p) => !p.list && !p.level && !p.align && p.runs.every((r) => RUN_FLAGS.every((f) => !r[f]) && !r.color && r.height == null));
}

/** Plain words as paragraphs. */
export function parasOfText(text: string): RichPara[] {
  return text.replace(/\r\n/g, '\n').split('\n').map((t) => ({ runs: [{ t }] }));
}

// ─── The editor's document ────────────────────────────────────────────────

function runOf(n: PmNode): RichRun {
  const r: RichRun = { t: n.text ?? '' };
  for (const m of n.marks ?? []) {
    const f = FLAG_OF[m.type];
    if (f) r[f] = true;
    else if (m.type === 'textColor' && typeof m.attrs?.color === 'string') r.color = m.attrs.color;
    else if (m.type === 'textHeight' && typeof m.attrs?.height === 'number') r.height = m.attrs.height;
  }
  // Sub- and superscript are one or the other.
  if (r.sub && r.sup) delete r.sub;
  return r;
}

function paraOf(n: PmNode, list?: 'bullet' | 'number', level = 0): RichPara {
  const p: RichPara = { runs: mergeRuns((n.content ?? []).filter((c) => c.type === 'text').map(runOf)) };
  const align = n.attrs?.textAlign;
  if (align === 'center' || align === 'right') p.align = align;
  if (list) p.list = list;
  const indent = typeof n.attrs?.indent === 'number' ? n.attrs.indent : 0;
  const lv = Math.min(MAX_LEVEL, level + (list ? 0 : indent));
  if (lv > 0) p.level = lv;
  return p;
}

/** The editor's document as paragraphs of runs. */
export function parasOfDoc(doc: PmNode): RichPara[] {
  const o: RichPara[] = [];
  const walk = (nodes: PmNode[], level: number) => {
    for (const n of nodes) {
      if (n.type === 'paragraph') o.push(paraOf(n, undefined, 0));
      else if (n.type === 'bulletList' || n.type === 'orderedList') {
        const list = n.type === 'orderedList' ? 'number' : 'bullet';
        for (const li of n.content ?? []) {
          for (const c of li.content ?? []) {
            if (c.type === 'paragraph') o.push(paraOf(c, list, level));
            else if (c.type === 'bulletList' || c.type === 'orderedList') walk([c], level + 1);
          }
        }
      }
    }
  };
  walk(doc.content ?? [], 0);
  return o.length ? o : [{ runs: [{ t: '' }] }];
}

function textNode(r: RichRun): PmNode | null {
  if (!r.t) return null;
  const marks: { type: string; attrs?: Record<string, unknown> }[] = [];
  for (const f of RUN_FLAGS) if (r[f]) marks.push({ type: MARK_OF[f] });
  if (r.color) marks.push({ type: 'textColor', attrs: { color: r.color } });
  if (r.height != null) marks.push({ type: 'textHeight', attrs: { height: r.height } });
  return { type: 'text', text: r.t, ...(marks.length ? { marks } : {}) };
}

function paragraph(p: RichPara, indent: number): PmNode {
  const content = p.runs.map(textNode).filter((x): x is PmNode => !!x);
  const attrs: Record<string, unknown> = {};
  if (p.align && p.align !== 'left') attrs.textAlign = p.align;
  if (indent > 0) attrs.indent = indent;
  return { type: 'paragraph', ...(Object.keys(attrs).length ? { attrs } : {}), ...(content.length ? { content } : {}) };
}

/** Paragraphs as the editor's document: lists nested by their levels, a plain paragraph's level its indent. */
export function docOfParas(paras: RichPara[]): PmNode {
  const out: PmNode[] = [];
  type Open = { type: string; level: number; list: PmNode; item: PmNode | null };
  let stack: Open[] = [];
  for (const p of paras) {
    if (!p.list) { stack = []; out.push(paragraph(p, Math.min(MAX_LEVEL, p.level ?? 0))); continue; }
    const type = p.list === 'number' ? 'orderedList' : 'bulletList';
    const lv = Math.max(0, Math.min(MAX_LEVEL, p.level ?? 0));
    while (stack.length && (stack[stack.length - 1].level > lv || (stack[stack.length - 1].level === lv && stack[stack.length - 1].type !== type))) stack.pop();
    let top = stack[stack.length - 1];
    if (!top || top.level < lv) {
      const list: PmNode = { type, content: [] };
      if (top?.item) top.item.content!.push(list); else out.push(list);
      top = { type, level: lv, list, item: null };
      stack.push(top);
    }
    const item: PmNode = { type: 'listItem', content: [paragraph({ ...p, list: undefined, level: 0 }, 0)] };
    top.list.content!.push(item);
    top.item = item;
  }
  return { type: 'doc', content: out.length ? out : [{ type: 'paragraph' }] };
}

/** What the editor keeps of a document: the plain words, and the paragraphs when they carry formatting (else null). */
export function resultOfDoc(doc: PmNode): { text: string; rich: RichPara[] | null } {
  const paras = parasOfDoc(doc);
  // Empty lines at the end are no part of the text.
  while (paras.length > 1 && !plainOf([paras[paras.length - 1]]).trim() && !paras[paras.length - 1].list) paras.pop();
  return { text: plainOf(paras), rich: isPlain(paras) ? null : paras };
}
