import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

/** The depth of a stylesheet's braces at its end, its comments and strings left out; -1 when one closes what was never opened. */
export function braceDepth(css: string): number {
  const text = css.replace(/\/\*[\s\S]*?\*\//g, '').replace(/"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'/g, '""');
  let depth = 0;
  for (const ch of text) {
    if (ch === '{') depth++;
    else if (ch === '}' && --depth < 0) return -1;
  }
  return depth;
}

const root = fileURLToPath(new URL('..', import.meta.url));
const sheets = (dir: string): string[] => readdirSync(dir).flatMap((n) => {
  const p = join(dir, n);
  return statSync(p).isDirectory() ? sheets(p) : n.endsWith('.css') ? [p] : [];
});

describe('stylesheets', () => {
  it('reads an unclosed block', () => {
    expect(braceDepth('@media (max-width: 900px) {\n  .a { b: c; }\n.d { e: f; }')).toBe(1);
    expect(braceDepth('.a { content: "}"; } /* { */')).toBe(0);
    expect(braceDepth('.a { } }')).toBe(-1);
  });

  // Report 205: a @media block left open in theme.css put every rule after it (the ribbon's tooltip, the precision pill…)
  // under max-width 900px, so on a wide screen the tooltip was laid in the ribbon's row and the ribbon grew under the pointer.
  it.each(sheets(root).map((p) => [p.slice(root.length)]))('%s closes every block it opens', (rel) => {
    expect(braceDepth(readFileSync(join(root, rel), 'utf8'))).toBe(0);
  });
});
