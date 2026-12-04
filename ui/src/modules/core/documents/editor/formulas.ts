/**
 * A document's formulas `{= …}` (decision 1064), the pure side: what fits where the caret is while one is typed (the names the
 * engine reads: the fields of the project, the items' fields of the repeats around the cursor, a collection and its items' fields
 * among a function's values, and the functions with how each is called), and the value or the error a filled formula gives.
 * The engine works them out (DocumentFill, with Lapin's one formula language); the editor only offers what it reads.
 */

import type { SuggestItem, SuggestResult } from '../../../../shell/suggest';
import type { DocBlock, DocRun } from '../docModel';
import type { DocFieldsInfo, ScopeInfo } from './fields';

/** The most suggestions shown. */
const MAX = 200;

/** Whether a formula can read a key: letters, digits, `_` and dots, from a letter (a parameter named with spaces cannot be). */
export const readable = (key: string) => /^[A-Za-z_][A-Za-z0-9_.]*$/.test(key);

/** The collections' fields a formula adds up: those whose values are not identifiers or texts by their name. */
const NOT_SUMMED = new Set(['id', 'storeyId', 'index']);

/**
 * What fits where the caret is in a formula's body (`text`, without its braces): nothing inside a quoted text, after the format's
 * bar, or in a number; else the names and functions the word typed before the caret starts (case aside), then those holding it.
 */
export function formulaSuggest(info: DocFieldsInfo | null, scopes: ScopeInfo[], text: string, caret: number, scopeValues: Record<string, string> = {}): SuggestResult {
  const at = Math.max(0, Math.min(caret, text.length));
  const before = text.slice(0, at);
  const none: SuggestResult = { from: at, to: at, items: [] };
  if ((before.split('"').length - 1) % 2 === 1 || (before.split("'").length - 1) % 2 === 1 || before.includes('|')) return none;
  let start = at;
  while (start > 0 && /[A-Za-z0-9_.]/.test(before[start - 1])) start--;
  const word = before.slice(start);
  if (/^[0-9.]/.test(word)) return none;
  const items: SuggestItem[] = [];
  for (const s of [...scopes].reverse()) {
    const c = info?.collections.find((x) => x.key === s.collection);
    if (!c) continue;
    for (const k of ['index', ...c.fields.filter((f) => f !== 'index')]) {
      const key = `${s.prefix}.${k}`;
      if (readable(key)) items.push({ insert: key, label: key, detail: scopeValues[key] ?? c.label, kind: 'item' });
    }
  }
  for (const f of info?.fields ?? []) if (readable(f.key)) items.push({ insert: f.key, label: f.key, detail: f.value || f.label, kind: 'field' });
  for (const c of info?.collections ?? []) {
    items.push({ insert: c.key, label: c.key, detail: `${c.label}: count(${c.key})`, kind: 'collection' });
    for (const k of c.fields) {
      if (NOT_SUMMED.has(k) || !readable(`${c.key}.${k}`)) continue;
      items.push({ insert: `${c.key}.${k}`, label: `${c.key}.${k}`, detail: `sum(${c.key}.${k}), average, min, max`, kind: 'list' });
    }
  }
  for (const fn of info?.functions ?? []) items.push({ insert: `${fn.name}(`, label: fn.name, detail: fn.signature, kind: 'function' });
  const w = word.toLowerCase();
  const seen = new Set<string>();
  const first = items.filter((x) => x.insert.toLowerCase().startsWith(w) && !seen.has(x.insert) && seen.add(x.insert));
  const then = w ? items.filter((x) => x.insert.toLowerCase().includes(w) && !seen.has(x.insert) && seen.add(x.insert)) : [];
  return { from: start, to: at, word, items: [...first, ...then].slice(0, MAX) };
}

/** A formula's value as the engine filled it (`document.block` of a paragraph holding it alone): its text, else why it does not read. */
export function formulaResult(blocks: DocBlock[] | undefined): { value: string | null; error: string | null } {
  const b = blocks?.[0];
  const runs: DocRun[] = b && b.kind === 'paragraph' ? b.runs : [];
  const bad = runs.find((r) => r.missing);
  if (bad) return { value: null, error: bad.note ?? bad.text };
  return { value: runs.map((r) => r.text).join(''), error: null };
}
