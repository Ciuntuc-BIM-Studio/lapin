/**
 * Every icon-only button has a name (audit P33): an `aria-label` (or `aria-labelledby`) or at least a `title`. A `<button>`
 * whose content is only an icon (a self-closing component, an `<svg>`) and that carries none fails here, so none is added
 * again. (A `title` alone is not read everywhere nor on the keyboard: turning the titles into labels is a later step.)
 */

import { describe, expect, it } from 'vitest';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

const walk = (dir: string, out: string[] = []): string[] => {
  for (const f of readdirSync(dir)) {
    const p = join(dir, f);
    if (statSync(p).isDirectory()) { if (f !== 'node_modules') walk(p, out); } else if (p.endsWith('.tsx') && !p.endsWith('.test.tsx')) out.push(p);
  }
  return out;
};

/** The index just past the `>` that ends the opening tag starting at `from` (braces and quotes skipped), or -1. */
function tagEnd(s: string, from: number): number {
  let depth = 0; let q = '';
  for (let i = from; i < s.length; i++) {
    const c = s[i];
    if (q) { if (c === q && s[i - 1] !== '\\') q = ''; continue; }
    if (depth === 0 && (c === '"' || c === "'")) { q = c; continue; }
    if (c === '{') depth++;
    else if (c === '}') depth--;
    else if (c === '`') { q = '`'; }
    else if (c === '>' && depth === 0 && s[i - 1] !== '=') return i + 1;
  }
  return -1;
}

export function unnamedIconButtons(src: string): number[] {
  const bad: number[] = [];
  for (const m of src.matchAll(/<button\b/g)) {
    const start = m.index!;
    const end = tagEnd(src, start + 7);
    if (end < 0 || src[end - 2] === '/') continue;
    const open = src.slice(start, end);
    if (/(aria-label(ledby)?|title)=/.test(open) || /\{\.\.\./.test(open)) continue;
    const close = src.indexOf('</button>', end);
    if (close < 0) continue;
    const body = src.slice(end, close).trim();
    const iconOnly = body !== '' && /^(<[A-Z][A-Za-z0-9.]*\b[^<>]*\/>|<svg[\s\S]*<\/svg>|\s)+$/.test(body.replace(/\{[^{}]*\}/g, (x) => (/^\{\s*\/\*/.test(x) ? '' : x)));
    if (iconOnly) bad.push(src.slice(0, start).split('\n').length);
  }
  return bad;
}

describe('icon-only buttons are named (audit P33)', () => {
  it('finds one with no name, and leaves a labelled one', () => {
    expect(unnamedIconButtons('<button type="button" onClick={f}><X size={1} /></button>')).toEqual([1]);
    expect(unnamedIconButtons('<button type="button" title="x"><X size={1} /></button>')).toEqual([]);
    expect(unnamedIconButtons('<button type="button" aria-label="x"><X size={1} /></button>')).toEqual([]);
    expect(unnamedIconButtons('<button type="button"><X size={1} /> Close</button>')).toEqual([]);
  });
  it('no button of the interface is icon-only without a name', () => {
    const found: string[] = [];
    for (const f of walk(join(__dirname))) for (const line of unnamedIconButtons(readFileSync(f, 'utf8'))) found.push(`${f.slice(__dirname.length + 1)}:${line}`);
    expect(found).toEqual([]);
  });
});
