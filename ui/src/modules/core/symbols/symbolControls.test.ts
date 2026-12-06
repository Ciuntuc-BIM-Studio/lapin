import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../../engine/protocol';
import { controlStep, placedPoint, symbolControlGrips } from './symbolControls';
import { holds, layerTree, newLayer } from './symbolLayers';

const node = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

describe('symbol controls (GitHub #69, decision 1373)', () => {
  it('lands a control where the copy is placed, turned, flipped and scaled', () => {
    const p = placedPoint([10, 0], { at: { x: 1, y: 2 }, angle: 90, unit: 0.05, flipX: true, flipY: false });
    expect(p.x).toBeCloseTo(1);
    expect(p.y).toBeCloseTo(1.5);
  });

  it('cycles an attribute, toggles one, turns and flips the copy, each one command', () => {
    expect(controlStep({ id: 'a', at: [0, 0], action: 'cycle', attr: 'size', values: ['S', 'M', 'L'] }, 'i', { size: 'L' }, 0)).toEqual({ command: 'drafting.setSymbol', args: { id: 'i', values: { size: 'S' } } });
    expect(controlStep({ id: 'a', at: [0, 0], action: 'cycle', attr: 'size', values: ['S', 'M'] }, 'i', { size: '?' }, 0)?.args.values).toEqual({ size: 'S' });
    expect(controlStep({ id: 'b', at: [0, 0], action: 'toggle', attr: 'open' }, 'i', { open: 'yes' }, 0)?.args.values).toEqual({ open: 'no' });
    expect(controlStep({ id: 'c', at: [0, 0], action: 'rotate', angle: 90 }, 'i', {}, 300)?.args.angle).toBe(30);
    expect(controlStep({ id: 'd', at: [0, 0], action: 'flipY' }, 'i', {}, 0)).toEqual({ command: 'drafting.flipSymbol', args: { ids: ['i'], axis: 'y' } });
  });

  it("gives a placed copy's controls as click grips, reading its own values over the defaults", () => {
    const nodes = new Map<string, NodeDto>([
      ['s', node('s', 'LapinSymbol', { def: { scale: 'annotation', category: 'other', items: [], attributes: [{ key: 'open', label: 'Open', default: 'no' }], controls: [{ id: 'c1', at: [10, 0], action: 'toggle', attr: 'open', label: 'Open' }] } })],
      ['v', node('v', 'LapinView', { scale: 50 })],
    ]);
    const inst = node('i', 'IfcAnnotation', { predefinedType: 'SYMBOL', symbolId: 's', viewId: 'v', at: [0, 0], values: { open: 'yes' } });
    const g = symbolControlGrips(inst, nodes);
    expect(g).toHaveLength(1);
    expect(g[0].kind).toBe('control');
    expect(g[0].at.x).toBeCloseTo(0.5);
    expect(g[0].click?.()?.args).toEqual({ id: 'i', values: { open: 'no' } });
    expect(symbolControlGrips(node('x', 'IfcAnnotation', { predefinedType: 'DRAFT' }), nodes)).toEqual([]);
  });
});

describe('symbol layer folders (GitHub #69, decision 1372)', () => {
  it('lists each folder followed by what it holds, and never puts a folder inside what it holds', () => {
    const layers = [{ id: 'a', name: 'A', parent: 'f' }, newLayer([], true), { id: 'b', name: 'B' }];
    layers[1] = { ...layers[1], id: 'f' };
    expect(layerTree(layers).map((x) => `${x.layer.id}:${x.depth}`)).toEqual(['f:0', 'a:1', 'b:0']);
    expect(holds([{ id: 'f', name: 'F', folder: true }, { id: 'g', name: 'G', folder: true, parent: 'f' }], 'f', 'g')).toBe(true);
    expect(holds([{ id: 'f', name: 'F', folder: true }, { id: 'g', name: 'G', folder: true, parent: 'f' }], 'g', 'f')).toBe(false);
  });
});

import { solidOpArgs } from '../solidOps';

describe('Modify → Solid operations (GitHub #130, decision 1371)', () => {
  it('takes the first selected as the target, the others as operators, an extrusion for the upward and downward subtractions', () => {
    expect(solidOpArgs('subtractUp', ['w', 'r1', 'r2'])).toEqual({ target: 'w', tools: ['r1', 'r2'], op: 'subtract', extrude: 'up' });
    expect(solidOpArgs('union', ['a', 'b'])).toEqual({ target: 'a', tools: ['b'], op: 'union' });
    expect(solidOpArgs('subtract', ['a'])).toBeNull();
  });
});
