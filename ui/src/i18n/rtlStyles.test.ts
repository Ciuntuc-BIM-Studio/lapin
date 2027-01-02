/**
 * Right-to-left languages (Hebrew): a style written with a physical side (`paddingLeft`) does not turn round with the page, so a tree's
 * indent stood on the wrong side and a checkbox's gap on the wrong one (found by driving the app in Hebrew, 02.01.2027). The inline
 * styles use the logical sides (`paddingInlineStart`); the style sheets' own are a larger job (docs/audit-2027-01-02-ui.md).
 */
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

const SRC = join(__dirname, '..');
const walk = (d: string): string[] => readdirSync(d).flatMap((n) => {
  const p = join(d, n);
  if (statSync(p).isDirectory()) return n === 'node_modules' ? [] : walk(p);
  return /\.(ts|tsx)$/.test(n) && !/\.test\./.test(n) ? [p] : [];
});

describe('inline styles', () => {
  it('name the logical side of a margin or a padding, never the left or the right', () => {
    const found: string[] = [];
    for (const f of walk(SRC)) {
      readFileSync(f, 'utf8').split('\n').forEach((line, i) => { if (/\b(margin|padding)(Left|Right): /.test(line)) found.push(`${f.slice(SRC.length + 1)}:${i + 1}`); });
    }
    expect(found).toEqual([]);
  });
});
