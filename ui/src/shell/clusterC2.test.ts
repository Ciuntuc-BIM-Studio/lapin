import { describe, expect, it } from 'vitest';
import { mergeRegistries, propertyCatalogue, registryOf, resolveLayout } from './props/descriptors';
import { getPrePlacement, resetPrePlacement, setPrePlacement } from './props/prePlacement';
import { applyWorkspacePack, exportWorkspacePack, parseWorkspacePack } from './workspacePack';
import shellProps from './props/properties.json';
import archProps from '../modules/architecture/props/properties.json';
import wallLayout from '../modules/architecture/props/wall.json';
import slabLayout from '../modules/architecture/props/slab.json';
import doorLayout from '../modules/architecture/props/door.json';
import roofLayout from '../modules/architecture/props/roof.json';

describe('Cluster C2 (descriptors catalogue, pre-placement, workspace pack)', () => {
  it('resolves slab, door/window, and roof descriptor layouts with zero warnings and builds unified propertyId catalogue', () => {
    const reg = mergeRegistries(registryOf(shellProps), registryOf(archProps));
    const emptyRows = new Set<string>();
    const slabRes = resolveLayout(slabLayout, reg, { rows: emptyRows, sections: ['slab', 'floorSlopes', 'layerExtents', 'edgeFinish', 'paintedFinishes', 'areaRole'], fields: ['thickness'] });
    const doorRes = resolveLayout(doorLayout, reg, { rows: emptyRows, sections: ['joinery', 'wallOpening'], fields: ['width', 'height', 'sillHeight'] });
    const roofRes = resolveLayout(roofLayout, reg, { rows: emptyRows, sections: ['roof', 'paintedFinishes'], fields: ['thickness', 'pitch', 'overhang'] });

    expect(slabRes.warnings).toEqual([]);
    expect(doorRes.warnings).toEqual([]);
    expect(roofRes.warnings).toEqual([]);

    const cat = propertyCatalogue(reg, [
      { classes: ['IfcWall'], layout: wallLayout },
      { classes: ['IfcSlab'], layout: slabLayout },
      { classes: ['IfcDoor', 'IfcWindow'], layout: doorLayout },
      { classes: ['IfcRoof'], layout: roofLayout },
    ]);
    const thickness = cat.find((e) => e.propertyId === 'thickness');
    expect(thickness?.classes).toContain('IfcWall');
    expect(thickness?.classes).toContain('IfcSlab');
    expect(thickness?.classes).toContain('IfcRoof');
  });

  it('stores and resets pre-placement defaults per class', () => {
    resetPrePlacement();
    setPrePlacement('IfcWall', { height: 3.2, thickness: 0.25, typeId: 'wt-1' });
    expect(getPrePlacement('IfcWall')).toEqual({ height: 3.2, thickness: 0.25, typeId: 'wt-1' });
    setPrePlacement('IfcWall', { thickness: 0.30 });
    expect(getPrePlacement('IfcWall').thickness).toBe(0.30);
    expect(getPrePlacement('IfcWall').height).toBe(3.2);
    resetPrePlacement('IfcWall');
    expect(getPrePlacement('IfcWall')).toEqual({});
  });

  it('exports, validates, and imports a Workspace UI Pack JSON', () => {
    const map = new Map<string, string>([
      ['lapin.prefs.theme', 'dark'],
      ['lapin.workspace.layout', '{"panels":2}'],
      ['unrelated.key', 'ignored'],
    ]);
    const mockStorage = {
      get length() { return map.size; },
      key: (i: number) => [...map.keys()][i] ?? null,
      getItem: (k: string) => map.get(k) ?? null,
      setItem: (k: string, v: string) => { map.set(k, v); },
    };

    const pack = exportWorkspacePack('Studio Dark', mockStorage);
    expect(pack.format).toBe('lapin-workspace-pack');
    expect(Object.keys(pack.entries)).toEqual(['lapin.prefs.theme', 'lapin.workspace.layout']);

    const roundtrip = parseWorkspacePack(JSON.stringify(pack));
    const target = new Map<string, string>();
    const res = applyWorkspacePack(roundtrip, { setItem: (k, v) => { target.set(k, v); } });
    expect(res.applied).toBe(2);
    expect(target.get('lapin.prefs.theme')).toBe('dark');

    expect(() => parseWorkspacePack('{"format":"wrong"}')).toThrow();
  });
});
