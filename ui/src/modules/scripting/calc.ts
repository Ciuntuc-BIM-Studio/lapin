/**
 * Calculation cells (docs/plan-python-notebook-2.md §5.1, stage 7, decision 3506): `# %% [calc]`, one assignment per line in
 * Lapin's formula language with units, evaluated by the engine (`calc.evaluate`, `CalcLines.cs`), so a calc cell works
 * without Python. In the `.py` its lines are commented like Markdown (`# L = 6.0 m`), so the file stays Python; a Run all
 * runs it in the kernel as `lapin.calc.run(id, source)` (lapinbim `_calc.py`), which puts its names into the namespace as
 * floats in SI and sends back what its lines gave.
 */

import type { NotebookCell } from './notebook';

/** One piece of a line as the engine lays it out: a name, number, unit, operator, function, bracket, exponent (`sup`) or text. */
export interface CalcPart { t: 'name' | 'num' | 'unit' | 'op' | 'fn' | 'paren' | 'sup' | 'text'; s: string }

/** One line evaluated: a formula with its values put in, a note, a blank, or an error with where it is. */
export interface CalcLine {
  line: number;
  kind: 'assign' | 'expr' | 'text' | 'blank' | 'error';
  text: string;
  name?: string;
  si?: number | null;
  value?: number | null;
  unit?: string;
  display?: string;
  parts?: CalcPart[];
  comment?: string;
  error?: { message: string; column: number };
}

/** A value a calculation cell defined: in SI, its unit, its value in that unit, as shown. */
export interface CalcValue { si: number | null; unit: string; value: number | null; display: string }

/** What `calc.evaluate` gives for a cell. */
export interface CalcResult { lines: CalcLine[]; values: Record<string, CalcValue>; errors: number }

/** The values a cell is given (`calc.evaluate`'s inputs): a plain number (Python's, SI), or a value in SI with its unit. */
export type CalcInputs = Record<string, number | { si: number; unit: string }>;

const SUPERS: Record<string, string> = { '0': '⁰', '1': '¹', '2': '²', '3': '³', '4': '⁴', '5': '⁵', '6': '⁶', '7': '⁷', '8': '⁸', '9': '⁹', '-': '⁻', '+': '⁺', '(': '⁽', ')': '⁾' };

/** An exponent as text: superscripts when it has them (`²`), else after a caret (`^(n+1)`), as the engine writes it. */
export function supText(s: string): string {
  if (s && [...s].every((c) => c in SUPERS)) return [...s].map((c) => SUPERS[c]).join('');
  return `^${s.length > 1 ? `(${s})` : s}`;
}

/** A line's parts as plain text (the engine's `text` for the same parts). */
export function partsText(parts: readonly CalcPart[]): string {
  return parts.map((p) => (p.t === 'sup' ? supText(p.s) : p.s)).join('');
}

/** A name split at its first `_` into its letter and its subscript (`M_Ed` → M, Ed), as calculations write it. */
export function nameParts(name: string): { base: string; sub: string | null } {
  const at = name.indexOf('_');
  return at > 0 && at < name.length - 1 ? { base: name.slice(0, at), sub: name.slice(at + 1) } : { base: name, sub: null };
}

/** The Python a Run all runs for a calc cell: its lines evaluated by the engine, its names put into the namespace. */
export function calcPython(cell: Pick<NotebookCell, 'id' | 'source'>): string {
  return `lapin.calc.run(${JSON.stringify(cell.id)}, ${JSON.stringify(cell.source)})`;
}

/**
 * The values the calc cells above `index` defined (their last evaluation), as inputs for the cell at `index` when Python
 * is not there to carry them: a later cell's name overrides an earlier one's.
 */
export function calcInputsAbove(cells: readonly NotebookCell[], index: number): CalcInputs {
  const o: CalcInputs = {};
  for (let i = 0; i < index && i < cells.length; i++) {
    const r = cells[i].kind === 'calc' ? cells[i].calc : undefined;
    if (!r) continue;
    for (const [k, v] of Object.entries(r.values)) if (v.si != null) o[k] = { si: v.si, unit: v.unit };
  }
  return o;
}

/** The numbers of the Python namespace (`script.inspect`'s previews) a calc cell may read: ints and floats, by name. */
export function kernelNumbers(vars: readonly { name: string; type: string; preview?: string }[]): Record<string, number> {
  const o: Record<string, number> = {};
  for (const v of vars) {
    if (v.type !== 'int' && v.type !== 'float') continue;
    const n = Number(v.preview);
    if (Number.isFinite(n)) o[v.name] = n;
  }
  return o;
}

/**
 * What a prompt below a calc cell sees of it (decision 3501): its lines as evaluated (`M = q·L²/8 = … = 54.0 kNm`), else its
 * source; the names it defines are Python floats in SI.
 */
export function calcSummary(cell: Pick<NotebookCell, 'source' | 'calc'>): string {
  const lines = cell.calc?.lines.filter((l) => l.kind !== 'blank').map((l) => (l.kind === 'error' ? `${l.text}  (error: ${l.error?.message ?? ''})` : l.kind === 'text' ? `# ${l.text}` : l.text));
  return (lines?.length ? lines : cell.source.split('\n').filter((l) => l.trim())).join('\n');
}

/** The names a calc cell defines, from its source (`name = …` lines). */
export function calcNames(source: string): string[] {
  const o: string[] = [];
  for (const raw of source.split('\n')) {
    const m = /^\s*([\p{L}_][\p{L}\p{N}_]*)\s*=(?!=)/u.exec(raw);
    if (m && !raw.trim().startsWith('#') && !o.includes(m[1])) o.push(m[1]);
  }
  return o;
}
