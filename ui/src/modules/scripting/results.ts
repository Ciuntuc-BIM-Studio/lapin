/**
 * A notebook's result cells (docs/plan-python-notebook-2.md §1.4, decision 3503): what a code cell wrote with
 * `lapin.out` (values with units, tables, Markdown, charts, pictures of views drawn by the engine), kept by the engine
 * as `LapinNotebookResult` entities (one per notebook and result id) with their provenance; they reach the window as
 * any entity does (the session's nodes), and whether one is stale is asked of the engine (`scripting.results`).
 * Here: reading them, their summary for prompts, where a new result cell goes, and the numbers a panel draws.
 */

import type { NodeDto } from '../../engine/protocol';
import { createCell, type NotebookCell } from './notebook';

export const RESULT_CLASS = 'LapinNotebookResult';

export interface ValueItem { kind: 'value'; name: string; value: number; unit: string; label?: string }
export type TableCell = string | number | boolean | null;
export interface TableItem { kind: 'table'; rows: TableCell[][]; columns?: string[]; total?: boolean }
export interface MdItem { kind: 'md'; text: string }
export interface ChartItem { kind: 'chart'; chartKind: 'line' | 'bar'; x: (number | string | null)[]; y: (number | null)[][]; title?: string; series?: string[]; xLabel?: string; yLabel?: string }
export interface ViewItem { kind: 'view'; view: string; name: string; scale: number; svg: string; w: number; h: number }
export type ResultItem = ValueItem | TableItem | MdItem | ChartItem | ViewItem;

/** A result as the engine keeps it. */
export interface NotebookResult {
  id: string;
  entity: string;
  source: string;
  cell: string;
  at?: string;
  sha256?: string;
  lapin?: string;
  sessionOnly?: boolean;
  items: ResultItem[];
}

/** Whether a result is stale, as the engine works it out when asked: its cell's code, the cell gone, or the model changed since. */
export interface ResultState { stale: boolean; why: ('code' | 'cell' | 'model')[] }

/** The results of the notebook `source` among the session's entities, by result id. */
export function resultsFromNodes(nodes: ReadonlyMap<string, NodeDto>, source: string): Map<string, NotebookResult> {
  const o = new Map<string, NotebookResult>();
  for (const n of nodes.values()) {
    if (n.type !== RESULT_CLASS || n.props.source !== source || typeof n.props.result !== 'string') continue;
    const p = n.props;
    o.set(p.result as string, {
      id: p.result as string,
      entity: n.id,
      source,
      cell: String(p.cell ?? ''),
      at: typeof p.at === 'string' ? p.at : undefined,
      sha256: typeof p.sha256 === 'string' ? p.sha256 : undefined,
      lapin: typeof p.lapin === 'string' ? p.lapin : undefined,
      sessionOnly: p.sessionOnly === true,
      items: Array.isArray(p.items) ? (p.items as unknown as ResultItem[]) : [],
    });
  }
  return o;
}

// ------------------------------------------------------------ numbers

/** A number as a result shows it: at most `digits` decimals, trailing zeros dropped, never "-0", thousands not grouped. */
export function formatNumber(v: number, digits = 3): string {
  if (!Number.isFinite(v)) return '';
  const s = Math.abs(v) >= 1e15 || (v !== 0 && Math.abs(v) < 1e-6) ? v.toExponential(3) : v.toFixed(digits).replace(/\.?0+$/, '');
  return s === '-0' ? '0' : s;
}

/**
 * A value's number and unit as the panel shows them: a length in metres (`unit` "m") in the project's units through
 * `length` (formatLength and its label), anything else as written, with its unit.
 */
export function valueText(item: ValueItem, length?: (m: number) => { text: string; unit: string }): { text: string; unit: string } {
  if (item.unit === 'm' && length) return length(item.value);
  return { text: formatNumber(item.value), unit: item.unit };
}

/** A table's width: its columns, else its widest row. */
export const tableWidth = (t: TableItem): number => Math.max(t.columns?.length ?? 0, ...t.rows.map((r) => r.length), 0);

/** The total row of a table (`total=True`): each column's sum when every value in it is a number (or empty), else null. */
export function tableTotals(t: TableItem): (number | null)[] {
  const w = tableWidth(t);
  const o: (number | null)[] = [];
  for (let c = 0; c < w; c++) {
    let sum = 0;
    let any = false;
    let numeric = true;
    for (const r of t.rows) {
      const v = r[c];
      if (v === null || v === undefined || v === '') continue;
      if (typeof v !== 'number') { numeric = false; break; }
      sum += v;
      any = true;
    }
    o.push(numeric && any ? sum : null);
  }
  return o;
}

/** A table cell as text. */
export const cellText = (v: TableCell | undefined): string => (v === null || v === undefined ? '' : typeof v === 'number' ? formatNumber(v) : String(v));

// ------------------------------------------------------------ the summary prompts see

const firstLine = (text: string): string => (text.split('\n').find((l) => l.trim()) ?? '').trim();

/**
 * What a prompt below a result cell sees of it (decision 3501): its first line of text, its values with their units,
 * each table's size and columns, each chart's and picture's name; never a table's rows. At most `max` characters.
 */
export function summarize(result: NotebookResult | undefined, max = 600): string {
  if (!result || !result.items.length) return '(empty: its cell has not written it yet)';
  const lines: string[] = [];
  const md = result.items.find((i): i is MdItem => i.kind === 'md' && !!i.text.trim());
  if (md) lines.push(firstLine(md.text));
  for (const i of result.items) {
    if (i.kind === 'value') lines.push(`${i.name} = ${formatNumber(i.value)}${i.unit ? ` ${i.unit}` : ''}${i.label ? ` (${i.label})` : ''}`);
    else if (i.kind === 'table') lines.push(`table: ${i.rows.length} rows × ${tableWidth(i)} columns${i.columns?.length ? ` (${i.columns.join(', ')})` : ''}`);
    else if (i.kind === 'chart') lines.push(`chart (${i.chartKind}): ${i.title ?? ''} ${i.x.length} points`.replace(/\s+/g, ' ').trim());
    else if (i.kind === 'view') lines.push(`picture of the view ${i.name} at 1:${formatNumber(i.scale)}`);
  }
  const text = lines.join('\n');
  return text.length > max ? `${text.slice(0, max - 1)}…` : text;
}

/** The cells with each result cell's summary, for the prompt's context (`promptContext`). */
export function withResultSummaries(cells: readonly NotebookCell[], results: ReadonlyMap<string, NotebookResult>): NotebookCell[] {
  return cells.map((c) => (c.kind === 'result' ? { ...c, summary: summarize(results.get(c.id)) } : c));
}

// ------------------------------------------------------------ where results go

/**
 * Where a code cell's `lapin.out` writes by default: the result cell right below it; else `<cell>-out` (made under it
 * once the run writes it), a free id when another cell has that one.
 */
export function defaultResultId(cells: readonly NotebookCell[], index: number): string {
  const next = cells[index + 1];
  if (next?.kind === 'result') return next.id;
  const base = `${cells[index]?.id ?? 'cell'}-out`;
  const taken = new Set(cells.map((c) => c.id));
  const own = cells.find((c) => c.id === base);
  if (!own || own.kind === 'result') return base;
  for (let n = 2; ; n++) if (!taken.has(`${base}${n}`)) return `${base}${n}`;
}

/**
 * The cells with a result cell for each result a run wrote that the notebook has none for (`madeBy`: result id → the
 * cell that wrote it): right under that cell, after the result cells already there. Unchanged when nothing is missing.
 */
export function insertResultCells(cells: readonly NotebookCell[], madeBy: Readonly<Record<string, string>>): NotebookCell[] {
  let next = [...cells];
  for (const [resultId, cellId] of Object.entries(madeBy)) {
    if (next.some((c) => c.id === resultId)) continue;
    const at = next.findIndex((c) => c.id === cellId);
    let to = at < 0 ? next.length : at + 1;
    while (to < next.length && next[to].kind === 'result') to++;
    const cell = { ...createCell('result', '', next.map((c) => c.id)), id: resultId, marked: true };
    next = [...next.slice(0, to), cell, ...next.slice(to)];
  }
  return next;
}

/** The notebook's code cells by id, as the engine compares a result's code (`scripting.results {codes}`). */
export function codeCells(cells: readonly NotebookCell[]): Record<string, string> {
  const o: Record<string, string> = {};
  for (const c of cells) if (c.kind === 'code' && !(c.id in o)) o[c.id] = c.source;
  return o;
}

// ------------------------------------------------------------ a chart's drawing

export interface ChartDrawing {
  w: number;
  h: number;
  /** The plot's box. */
  box: { x0: number; y0: number; x1: number; y1: number };
  /** Per series: a line's points (`M…L…`), or its bars. */
  lines: string[];
  bars: { x: number; y: number; w: number; h: number; series: number }[];
  yTicks: { y: number; label: string }[];
  xTicks: { x: number; label: string }[];
}

/** Round numbers for an axis from `lo` to `hi`: about `count` of them, at 1, 2 or 5 × 10ⁿ. */
export function niceTicks(lo: number, hi: number, count = 4): number[] {
  if (!Number.isFinite(lo) || !Number.isFinite(hi)) return [];
  if (hi === lo) { hi = lo + 1; }
  const raw = (hi - lo) / Math.max(1, count);
  const p = 10 ** Math.floor(Math.log10(raw));
  const f = raw / p;
  const step = (f < 1.5 ? 1 : f < 3 ? 2 : f < 7 ? 5 : 10) * p;
  const o: number[] = [];
  for (let v = Math.ceil(lo / step - 1e-9) * step; v <= hi + step * 1e-9; v += step) o.push(Math.abs(v) < step * 1e-9 ? 0 : Number(v.toPrecision(12)));
  return o;
}

/** A chart laid out in a `w` × `h` box: the axes' ranges (y from 0 for bars), its lines or bars, and the ticks. */
export function chartDrawing(c: ChartItem, w = 360, h = 180): ChartDrawing {
  const box = { x0: 44, y0: 10, x1: w - 10, y1: h - 24 };
  const numericX = c.x.length > 0 && c.x.every((v) => typeof v === 'number');
  const ys = c.y.flat().filter((v): v is number => typeof v === 'number' && Number.isFinite(v));
  let lo = ys.length ? Math.min(...ys) : 0;
  let hi = ys.length ? Math.max(...ys) : 1;
  if (c.chartKind === 'bar' || lo > 0 && lo < hi * 0.5) lo = Math.min(0, lo);
  if (c.chartKind === 'bar') hi = Math.max(0, hi);
  const yt = niceTicks(lo, hi);
  if (yt.length) { lo = Math.min(lo, yt[0]); hi = Math.max(hi, yt[yt.length - 1]); }
  if (hi === lo) hi = lo + 1;
  const Y = (v: number) => box.y1 - ((v - lo) / (hi - lo)) * (box.y1 - box.y0);
  const n = c.x.length;
  const xs = numericX ? (c.x as number[]) : c.x.map((_, i) => i);
  const xlo = numericX ? Math.min(...xs) : 0;
  const xhi = numericX ? Math.max(...xs) : Math.max(1, n - 1);
  const band = (box.x1 - box.x0) / Math.max(1, n);
  const X = (i: number) => (c.chartKind === 'bar' || !numericX
    ? box.x0 + band * (i + 0.5)
    : box.x0 + (xhi === xlo ? 0.5 : (xs[i] - xlo) / (xhi - xlo)) * (box.x1 - box.x0));
  const r = (v: number) => Math.round(v * 10) / 10;
  const lines: string[] = [];
  const bars: ChartDrawing['bars'] = [];
  if (c.chartKind === 'line') {
    for (const s of c.y) {
      let d = '';
      let pen = false;
      s.forEach((v, i) => {
        if (typeof v !== 'number' || !Number.isFinite(v)) { pen = false; return; }
        d += `${pen ? 'L' : 'M'}${r(X(i))},${r(Y(v))}`;
        pen = true;
      });
      lines.push(d);
    }
  } else {
    const k = Math.max(1, c.y.length);
    const bw = (band * 0.8) / k;
    c.y.forEach((s, si) => s.forEach((v, i) => {
      if (typeof v !== 'number' || !Number.isFinite(v)) return;
      const x = box.x0 + band * i + band * 0.1 + bw * si;
      const top = Y(Math.max(0, v));
      const bottom = Y(Math.min(0, v));
      bars.push({ x: r(x), y: r(top), w: r(Math.max(1, bw - 1)), h: r(Math.max(0.5, bottom - top)), series: si });
    }));
  }
  const every = Math.max(1, Math.ceil(n / 8));
  const xTicks = c.x.map((v, i) => ({ x: r(X(i)), label: typeof v === 'number' ? formatNumber(v, 2) : String(v ?? '') })).filter((_, i) => i % every === 0);
  return { w, h, box, lines, bars, yTicks: yt.map((v) => ({ y: r(Y(v)), label: formatNumber(v, 2) })), xTicks };
}

/** A view's picture as an image's address (an SVG the engine wrote: no script in it, shown as an image). */
export const pictureUrl = (svg: string): string => `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
