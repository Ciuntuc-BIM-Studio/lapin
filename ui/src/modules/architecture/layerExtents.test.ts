import { describe, expect, it } from 'vitest';
import { changeSteps, clearExtentIds, extentsOf, newExtent, outermostLayer, setArgs, toEdge } from './layerExtents';

const layers = [{ material: 'm1', thickness: 0.015 }, { material: 'm2', thickness: 0 }, { material: 'm3', thickness: 0.25, core: true }];

describe('layer extents (forum topic 89)', () => {
  it('reads what the element holds, and nothing from one without them', () => {
    expect(extentsOf({})).toEqual([]);
    expect(extentsOf({ layerExtents: [{ layer: 0, edge: 'bottom', offset: 0.02 }, { layer: 1, edge: 'edge', index: 2, offset: -0.1, cuts: true }, { edge: 'x' }] }))
      .toEqual([{ layer: 0, edge: 'bottom', offset: 0.02 }, { layer: 1, edge: 'edge', index: 2, offset: -0.1, cuts: true }]);
  });

  it('sets one, an edge of a floor with its index', () => {
    expect(setArgs('w', { layer: 0, edge: 'top', offset: 0.03 })).toEqual({ id: 'w', layer: 0, edge: 'top', offset: 0.03, cuts: false });
    expect(setArgs('s', { layer: 0, edge: 'edge', offset: 0.03, cuts: true })).toEqual({ id: 's', layer: 0, edge: 'edge', offset: 0.03, cuts: true, index: 0 });
  });

  it('changes an offset in one step, a layer or an edge in two (the old one taken away), never onto another', () => {
    const was = { layer: 0, edge: 'bottom', offset: 0.02 };
    expect(changeSteps('w', [was], was, { ...was, offset: 0.05 })).toHaveLength(1);
    const moved = changeSteps('w', [was], was, { ...was, edge: 'top' });
    expect(moved.map((s) => s.args.offset)).toEqual([0, 0.02]);
    expect(changeSteps('w', [was, { layer: 0, edge: 'top', offset: 0.01 }], was, { ...was, edge: 'top' })).toEqual([]);
  });

  it('starts a new one on the first free place of a layer with a thickness', () => {
    expect(newExtent(true, layers, [])).toEqual({ layer: 0, edge: 'bottom', offset: 0.02 });
    expect(newExtent(true, layers, [{ layer: 0, edge: 'bottom', offset: 0.02 }])).toEqual({ layer: 0, edge: 'top', offset: 0.02 });
    expect(newExtent(false, layers, [{ layer: 0, edge: 'outline', offset: 0.02 }])).toEqual({ layer: 2, edge: 'outline', offset: 0.02 });
    expect(newExtent(false, [layers[1]], [])).toBeNull();
  });

  it('moves an extent to a face on the outermost layer there, past it (forum topic 508)', () => {
    const three = [...layers, { material: 'm1', thickness: 0.015 }];
    expect(outermostLayer(three, 'exterior')).toBe(0);
    expect(outermostLayer(three, 'interior')).toBe(3);
    expect(outermostLayer([layers[1]], 'exterior')).toBeNull();
    expect(toEdge({ layer: 2, edge: 'bottom', offset: -0.05, cuts: true }, 'interior', three)).toEqual({ layer: 3, edge: 'interior', offset: 0.02 });
    expect(toEdge({ layer: 2, edge: 'top', offset: 0.04 }, 'exterior', three)).toEqual({ layer: 0, edge: 'exterior', offset: 0.04 });
    expect(toEdge({ layer: 0, edge: 'exterior', offset: 0.04 }, 'top', three)).toEqual({ layer: 0, edge: 'top', offset: 0.04 });
  });
});

describe('Clear all (architecture.clearLayerExtents)', () => {
  const props: Record<string, Record<string, unknown>> = {
    w1: { layerExtents: [{ layer: 0, edge: 'top', offset: 0.1 }] },
    w2: {},
    s1: { layerExtents: [{ layer: 1, edge: 'outline', offset: 0.02 }] },
    c1: { layerExtents: [{ layer: 0, edge: 'top', offset: 0.1 }] },
  };
  const types: Record<string, string> = { w1: 'IfcWall', w2: 'IfcWall', s1: 'IfcSlab', c1: 'IfcColumn' };
  it('takes the element shown and the walls and floors selected with it that have extents of their own', () => {
    expect(clearExtentIds('w1', ['w1', 'w2', 's1', 'c1'], (id) => props[id], (id) => types[id])).toEqual(['w1', 's1']);
  });
  it('takes the element shown alone when it is not in the selection, and nothing when it has none', () => {
    expect(clearExtentIds('s1', ['w1'], (id) => props[id], (id) => types[id])).toEqual(['s1']);
    expect(clearExtentIds('w2', ['w2'], (id) => props[id], (id) => types[id])).toEqual([]);
  });
});
