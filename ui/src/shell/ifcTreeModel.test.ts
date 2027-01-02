import { describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../engine/protocol';
import type { ClassInfo } from '../engine/protocol';
import { describeItem, ifcTree, lapinElementClasses, ownParameters, shapeOf } from './ifcTreeModel';

const node = (id: string, type: string, name: string, parentId: string | null = null, props: Record<string, unknown> = {}): NodeDto =>
  ({ id, type, name, parentId, px: 0, py: 0, props, editable: true }) as NodeDto;
const rel = (id: string, cls: string, relating: string, related: string[]): RelationDto => ({ id, class: cls, relating, related });

describe('the IFC tree', () => {
  const nodes = new Map<string, NodeDto>([
    ['p', node('p', 'IfcBuildingStorey', 'Parter', 'b', { elevation: 0 })],
    ['e1', node('e1', 'IfcBuildingStorey', 'Etaj 1', 'b', { elevation: 2.8 })],
    ['t1', node('t1', 'IfcWallType', 'Brick 300')],
    ['w1', node('w1', 'IfcWall', 'W1', 'p', { height: 2.8, imported: { shape: [{ type: 'IfcExtrudedAreaSolid', profile: { type: 'IfcRectangleProfileDef', x: 5, y: 0.3 }, depth: 2.8, direction: [0, 0, 1] }] } })],
    ['w2', node('w2', 'IfcWall', 'W2', 'p', { height: 3 })],
    ['o1', node('o1', 'IfcOpeningElement', 'Opening', null, { along: 2 })],
    ['d1', node('d1', 'IfcDoor', 'D1', 'p')],
    ['c1', node('c1', 'IfcColumn', 'C1', 'e1')],
    ['r1', node('r1', 'IfcRailing', 'Rail', null, { reference: true, shape: [{ type: 'IfcFacetedBrep', faces: 5 }] })],
    ['v', node('v', 'LapinView', 'Plan', null)],
  ]);
  const relations = new Map<string, RelationDto>([
    ['x1', rel('x1', 'IfcRelDefinesByType', 't1', ['w1'])],
    ['x2', rel('x2', 'IfcRelVoidsElement', 'w1', ['o1'])],
    ['x3', rel('x3', 'IfcRelFillsElement', 'o1', ['d1'])],
  ]);
  const tree = ifcTree({ nodes, relations });

  it('groups storey → class → type → element, the highest storey first, doors under their wall, views left out', () => {
    expect(tree.map((s) => s.name)).toEqual(['Etaj 1 · +2.80', 'Parter · +0.00', 'Not on a level']);
    const parter = tree[1];
    expect(parter.classes.map((c) => c.cls)).toEqual(['IfcWall']);
    expect(parter.classes[0].types.map((t) => [t.name, t.elements.length])).toEqual([['(no type)', 1], ['Brick 300', 1]]);
    const w1 = parter.classes[0].types[1].elements[0];
    expect(w1.openings).toHaveLength(1);
    expect(w1.openings[0].fill?.id).toBe('d1');
    expect(tree[2].classes[0].cls).toBe('IfcRailing');
    expect(JSON.stringify(tree)).not.toContain('"LapinView"');
  });

  it('lists Lapin\'s own elements by their class\'s name (an excavation dug for the foundations), never its views or datums', () => {
    const cls = (type: string, label: string, category = 'element'): ClassInfo => ({ type, label, category, module: 'sitework', color: '#000', placeable: false, fields: [] });
    const lapin = lapinElementClasses([cls('LapinExcavation', 'Excavation'), cls('LapinHardscape', 'Hardscape'), cls('LapinSheet', 'Sheet', 'resource'), cls('LapinCallout', 'Callout'), cls('IfcWall', 'Wall')]);
    expect([...lapin.keys()]).toEqual(['LapinExcavation', 'LapinHardscape', 'LapinCallout']);
    const site = new Map<string, NodeDto>([
      ['p', node('p', 'IfcBuildingStorey', 'Parter', 'b', { elevation: 0 })],
      ['f1', node('f1', 'IfcFooting', 'Strip 1', 'p')],
      ['x1', node('x1', 'LapinExcavation', 'Trench', 'p', { kind: 'auto' })],
      ['x2', node('x2', 'LapinExcavation', 'Topsoil strip', 'p', { kind: 'topsoil' })],
      ['c1', node('c1', 'LapinCallout', 'Callout 1', 'p')],
      ['s1', node('s1', 'LapinSheet', 'A101', null)],
    ]);
    const t = ifcTree({ nodes: site, relations: new Map() }, lapin);
    expect(t.map((s) => s.name)).toEqual(['Parter · +0.00']);
    expect(t[0].classes.map((c) => [c.cls, c.label ?? null, c.count])).toEqual([['IfcFooting', null, 1], ['LapinExcavation', 'Excavation', 2]]);
    expect(t[0].classes[1].types[0].elements.map((e) => e.node.name)).toEqual(['Topsoil strip', 'Trench']);
    // Without the session's classes (before it opens), Lapin's classes stay out as before.
    expect(ifcTree({ nodes: site, relations: new Map() })[0].classes.map((c) => c.cls)).toEqual(['IfcFooting']);
  });

  it('describes the construction of an imported element, and the parameters of a native one', () => {
    const w1 = nodes.get('w1')!;
    expect(describeItem(shapeOf(w1)[0])).toBe('IfcExtrudedAreaSolid · IfcRectangleProfileDef 5000 × 300 · depth 2800 · ↑');
    expect(describeItem(shapeOf(nodes.get('r1')!)[0])).toBe('IfcFacetedBrep · 5 faces');
    expect(shapeOf(nodes.get('w2')!)).toEqual([]);
    expect(ownParameters(nodes.get('w2')!)).toEqual([['height', '3']]);
  });

  it('builds a storey of 100,000 elements in linear time, each list in order (docs/plan-performance.md, S1.9)', () => {
    const big = new Map<string, NodeDto>([['s', node('s', 'IfcBuildingStorey', 'Ground', 'b', { elevation: 0 })]]);
    for (let i = 0; i < 100_000; i++) big.set(`e${i}`, node(`e${i}`, i % 2 ? 'IfcWall' : 'IfcColumn', `E${String(i).padStart(6, '0')}`, 's'));
    big.set('o1', node('o1', 'IfcOpeningElement', 'O1')); big.set('o2', node('o2', 'IfcOpeningElement', 'O2')); big.set('o3', node('o3', 'IfcOpeningElement', 'O3'));
    // One wall voided by two relationships: its openings in the order they come.
    const rels = new Map<string, RelationDto>([['v1', rel('v1', 'IfcRelVoidsElement', 'e1', ['o2'])], ['v2', rel('v2', 'IfcRelVoidsElement', 'e1', ['o1', 'o3'])]]);
    const t0 = performance.now();
    const t = ifcTree({ nodes: big, relations: rels });
    const ms = performance.now() - t0;
    expect(t[0].count).toBe(100_000);
    expect(t[0].classes.map((c) => [c.cls, c.count])).toEqual([['IfcColumn', 50_000], ['IfcWall', 50_000]]);
    expect(t[0].classes[1].types[0].elements[0].node.id).toBe('e1');
    expect(t[0].classes[1].types[0].elements[0].openings.map((o) => o.opening.id)).toEqual(['o2', 'o1', 'o3']);
    // Quadratic, it took tens of seconds; linear, well under one (a loaded machine given room).
    expect(ms).toBeLessThan(5000);
  });
});
