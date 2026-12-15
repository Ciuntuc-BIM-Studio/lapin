/**
 * The notebook as a calculation note (docs/plan-python-notebook-2.md §2 and stage 6, decision 3513): what the Note view shows a
 * reviewer, and the cells Make a document sends the engine (`document.fromNotebook`, which makes the document's blocks with the
 * same Markdown rule as a result's text and keeps what the user added when it is made again). Calc cells (decision 3506) show
 * their lines with their values in both.
 */

import type { NotebookCell } from './notebook';
import { parseRefs } from './refs';
import type { CalcInputs } from './calc';

/** One piece of the Note view: Markdown rendered, a code cell folded (its first line), references as a short list, a result whole. */
export type NoteItem =
  | { kind: 'markdown'; id: string; text: string }
  | { kind: 'code'; id: string; code: string; first: string; lines: number }
  | { kind: 'refs'; id: string; refs: { name: string; kind: string; count: number; part?: string }[] }
  | { kind: 'result'; id: string }
  | { kind: 'calc'; id: string };

/**
 * The cells as the Note view shows them: prompts left out, empty Markdown and code left out, a reference cell as its
 * references (name, kind, how many elements, the part), a result cell kept even when empty (it says it has no result yet).
 */
export function noteItems(cells: readonly NotebookCell[]): NoteItem[] {
  const o: NoteItem[] = [];
  for (const c of cells) {
    if (c.kind === 'prompt') continue;
    if (c.kind === 'result') { o.push({ kind: 'result', id: c.id }); continue; }
    // A calculation (decision 3506): its lines as computed, each with its values put in.
    if (c.kind === 'calc') { if (c.source.trim()) o.push({ kind: 'calc', id: c.id }); continue; }
    if (c.kind === 'markdown') { if (c.source.trim()) o.push({ kind: 'markdown', id: c.id, text: c.source }); continue; }
    if (c.kind === 'refs') {
      const refs = parseRefs(c.source).map((r) => ({ name: r.name, kind: r.kind, count: r.kind === 'elements' ? r.ids.length : 1, ...(r.part ? { part: r.part } : {}) }));
      if (refs.length) o.push({ kind: 'refs', id: c.id, refs });
      continue;
    }
    const code = c.source.replace(/^\s*\n|\n\s*$/g, '');
    if (!code.trim()) continue;
    const lines = code.split('\n');
    o.push({ kind: 'code', id: c.id, code, first: lines.find((l) => l.trim())?.trim() ?? '', lines: lines.length });
  }
  return o;
}

/**
 * The cells `document.fromNotebook` takes: kind, id and text, prompts left out (a document never shows them); a calc cell
 * with the Python values it read at its last run (the engine computes it again, reading the calc cells above it too).
 */
export function noteCells(cells: readonly NotebookCell[]): { kind: string; id: string; source: string; inputs?: CalcInputs }[] {
  return cells.filter((c) => c.kind !== 'prompt').map((c) => ({
    kind: c.kind, id: c.id, source: c.source,
    ...(c.kind === 'calc' && c.calcInputs && Object.keys(c.calcInputs).length ? { inputs: c.calcInputs } : {}),
  }));
}

/**
 * What Make a document says when it made the document again: the blocks added by hand kept, the cells edited by hand kept;
 * its phrases through `tr` (the interface's language), the numbers and cell ids after them.
 */
export function remadeMessage(r: { created: boolean; added: number; kept: string[] }, tr: (s: string) => string = (s) => s): string | null {
  if (r.created) return null;
  const parts = [tr('The calculation note was made again from the notebook.')];
  if (r.added) parts.push(`${tr('Blocks you added, kept:')} ${r.added}.`);
  if (r.kept.length) parts.push(`${tr('Cells whose text you edited in the document, kept as you wrote them:')} ${r.kept.join(', ')}.`);
  return parts.join(' ');
}
