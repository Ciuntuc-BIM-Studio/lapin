import { readdirSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// The static import graph of the interface has no cycles beyond the ones listed: a cycle makes a module read an import before it is
// initialized ("Cannot access 'x' before initialization", the app stuck on "Loading modules…"), depending on which module loads first.
// Dynamic `import()` is not followed (it runs later). A new cycle fails here; break it (move the shared part into a file of its own)
// rather than adding it to KNOWN.
const KNOWN = [
  'platform/arrays.ts platform/groups.ts',
  'app/commands.ts shell/PieMenu.tsx shell/modifyMenu.ts shell/quad.ts shell/selectionMenu.ts viewport/cad/PromptHistory.tsx',
  'viewport/render3d.ts viewport/skyLayers.ts',
  'modules/core/MaterialGraphicsEditor.tsx modules/core/MaterialScaleSteps.tsx',
  'modules/civil/SiteSections.tsx modules/civil/hardscapeTools.tsx',
  'modules/studio/PartSketchEdit.tsx modules/studio/PartTree.tsx',
];

function cycles(): string[] {
  const root = resolve(__dirname);
  const files: string[] = [];
  (function walk(d: string) {
    for (const e of readdirSync(d)) {
      const p = join(d, e);
      if (statSync(p).isDirectory()) { if (e !== 'node_modules') walk(p); } else if (/\.tsx?$/.test(e) && !/\.test\./.test(e)) files.push(p);
    }
  })(root);
  const set = new Set(files);
  const resolveSpec = (from: string, spec: string): string | null => {
    if (!spec.startsWith('.')) return null;
    const b = resolve(dirname(from), spec);
    for (const c of [b, `${b}.ts`, `${b}.tsx`, join(b, 'index.ts'), join(b, 'index.tsx')]) if (set.has(c)) return c;
    return null;
  };
  const graph = new Map<string, Set<string>>();
  for (const f of files) {
    const out = new Set<string>();
    const src = readFileSync(f, 'utf8');
    for (const m of src.matchAll(/^\s*(?:import|export)\s+(?!type\b)[^'";]*?from\s+['"]([^'"]+)['"]|^\s*import\s+['"]([^'"]+)['"]/gm)) {
      const r = resolveSpec(f, (m[1] ?? m[2]) as string);
      if (r) out.add(r);
    }
    graph.set(f, out);
  }
  let idx = 0;
  const stack: string[] = [];
  const on = new Set<string>();
  const ix = new Map<string, number>();
  const low = new Map<string, number>();
  const found: string[] = [];
  const visit = (v: string) => {
    ix.set(v, idx); low.set(v, idx); idx++; stack.push(v); on.add(v);
    for (const w of graph.get(v)!) {
      if (!ix.has(w)) { visit(w); low.set(v, Math.min(low.get(v)!, low.get(w)!)); } else if (on.has(w)) low.set(v, Math.min(low.get(v)!, ix.get(w)!));
    }
    if (low.get(v) === ix.get(v)) {
      const c: string[] = [];
      let w: string;
      do { w = stack.pop()!; on.delete(w); c.push(w); } while (w !== v);
      if (c.length > 1) found.push(c.map((f) => f.slice(root.length + 1)).sort().join(' '));
    }
  };
  for (const f of files) if (!ix.has(f)) visit(f);
  return found.sort();
}

describe('the interface\'s import graph', () => {
  it('has no cycle beyond the known ones', () => {
    expect(cycles()).toEqual([...KNOWN].sort());
  });
});
