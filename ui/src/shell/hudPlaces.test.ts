import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { DOCK_SLOTS } from './OverlayDock';
import { HUD_DOCKS, HUD_PLACES, placeKey } from './hudPlaces';

const SRC = join(__dirname, '..');
const walk = (d: string): string[] => readdirSync(d).flatMap((n) => {
  const p = join(d, n);
  if (statSync(p).isDirectory()) return n === 'node_modules' ? [] : walk(p);
  return /\.tsx$/.test(n) && !/\.test\./.test(n) ? [p] : [];
});

/** Every (dock, order) a source file claims with `<Docked at order>` or a `medium` place, with the files that claim it. */
function claims(): Map<string, Set<string>> {
  const out = new Map<string, Set<string>>();
  const add = (k: string, f: string) => { (out.get(k) ?? out.set(k, new Set()).get(k)!).add(f); };
  for (const f of walk(SRC)) {
    const rel = f.slice(SRC.length + 1);
    if (rel === 'shell/OverlayDock.tsx') continue;
    const s = readFileSync(f, 'utf8');
    for (const m of s.matchAll(/<Docked ([^>]*?)>/g)) {
      const at = /at="(\w+)"/.exec(m[1]); const order = /order=\{(\d+)\}/.exec(m[1]);
      if (at && order) add(placeKey(at[1], Number(order[1])), rel);
    }
    for (const m of s.matchAll(/medium=\{\{ at: '(\w+)', order: (\d+)/g)) add(placeKey(m[1], Number(m[2])), rel);
  }
  return out;
}

describe('the viewport\'s named places (U4)', () => {
  it('stand at the edges only: no dock over the middle of a view', () => {
    expect([...DOCK_SLOTS]).toEqual([...HUD_DOCKS]);
  });
  it('are all named: a control claiming a place the table does not list fails', () => {
    const unlisted = [...claims().keys()].filter((k) => !HUD_PLACES[k]);
    expect(unlisted).toEqual([]);
  });
  it('are shared only where the table says why: two controls never claim one place by accident', () => {
    const clash = [...claims()].filter(([k, files]) => files.size > 1 && !HUD_PLACES[k]?.shared).map(([k, files]) => `${k}: ${[...files].join(', ')}`);
    expect(clash).toEqual([]);
  });
  it('have no entry nothing claims (the table is kept as the places are)', () => {
    const c = claims();
    expect(Object.keys(HUD_PLACES).filter((k) => !c.has(k))).toEqual([]);
  });
});
