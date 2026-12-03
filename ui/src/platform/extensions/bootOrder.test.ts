import { describe, expect, it } from 'vitest';
import { existsSync, readFileSync, statSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';

/**
 * The extensions' loader runs before boot (main.tsx): what it imports must not reach the module list (platform/modules.ts) or
 * the product's modules (`virtual:lapin-modules`). Reaching them made the list before the plug-ins were in, and entered the
 * import cycle of the modules and platform/modules.ts the wrong way round: "Cannot access 'builtIn' before initialization",
 * and no extension's interface at all (found running the garden extension with LAPIN_DEV_EXTENSIONS, 03.12.2026).
 */
const src = resolve(__dirname, '../..');
const IMPORT = /^\s*(?:import|export)\s+(?!type\b)(?:[^'"]*?\sfrom\s+)?['"]([^'"]+)['"]/gm;

function resolveImport(from: string, spec: string): string | null {
  if (spec === 'virtual:lapin-modules') return spec;
  if (!spec.startsWith('.')) return null;
  const base = join(dirname(from), spec);
  for (const ext of ['', '.ts', '.tsx', '/index.ts', '/index.tsx']) if (existsSync(base + ext) && statSync(base + ext).isFile()) return base + ext;
  return null;
}

/** The chain of static imports from `start` to `target`, or null when it is not reached. */
function chain(start: string, target: string): string[] | null {
  const prev = new Map<string, string | null>([[start, null]]);
  const queue = [start];
  while (queue.length) {
    const f = queue.shift()!;
    if (f === target) {
      const out: string[] = [];
      for (let x: string | null = f; x; x = prev.get(x) ?? null) out.unshift(x.startsWith('/') ? relative(src, x) : x);
      return out;
    }
    if (f.startsWith('virtual:')) continue;
    for (const m of readFileSync(f, 'utf8').matchAll(IMPORT)) {
      const d = resolveImport(f, m[1]);
      if (d && !prev.has(d)) { prev.set(d, f); queue.push(d); }
    }
  }
  return null;
}

describe('the extensions\' loader before boot', () => {
  for (const entry of ['platform/extensions/host.ts', 'platform/extensions/hostLibs.ts', 'platform/sdk.ts']) {
    it(`${entry} reaches neither the module list nor the product's modules`, () => {
      expect(chain(join(src, entry), join(src, 'platform/modules.ts'))).toBeNull();
      expect(chain(join(src, entry), 'virtual:lapin-modules')).toBeNull();
    });
  }
  it('finds such a chain when there is one', () => {
    expect(chain(join(src, 'platform/modules.ts'), 'virtual:lapin-modules')).toEqual(['platform/modules.ts', 'virtual:lapin-modules']);
  });
});
