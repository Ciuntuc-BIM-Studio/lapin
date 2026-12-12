import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

// MA (Match properties) must run at once: a command name that starts with "MA" makes it wait for a longer one
// (the guide scene match-properties found MANAGELEVELS doing that).
describe('command names starting with MA', () => {
  it('belong to Match properties only', () => {
    const walk = (d: string): string[] => readdirSync(d, { withFileTypes: true }).flatMap((e) => e.isDirectory() ? walk(join(d, e.name)) : /\.tsx?$/.test(e.name) && !/\.test\./.test(e.name) ? [join(d, e.name)] : []);
    const files = walk(join(__dirname, '..')).map((f) => readFileSync(f, 'utf8'));
    const names = files.flatMap((src) => [...src.matchAll(/registerCommand\(\{ names: \[([^\]]*)\]/g)].flatMap((m) => [...m[1].matchAll(/'([A-Z0-9]+)'/g)].map((x) => x[1])));
    const ma = names.filter((n) => n.startsWith('MA') && n.length > 2);
    expect(ma.sort()).toEqual(['MATCHPROP', 'MATCHTYPE']);
  });
});
