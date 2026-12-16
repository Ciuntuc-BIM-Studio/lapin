import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { currentItemId, filterMap, mapTree, type MapNode } from './mapTree';

const node = (id: string, type: string, name: string, props: Record<string, unknown> = {}): NodeDto =>
  ({ id, type, name, parentId: null, px: 0, py: 0, props, editable: true }) as unknown as NodeDto;

const st1 = node('st1', 'IfcBuildingStorey', 'Ground floor', { elevation: 0 });
const st2 = node('st2', 'IfcBuildingStorey', 'First floor', { elevation: 3 });
const views = [
  node('v1', 'LapinView', 'Ground plan', { kind: 'plan', storeyId: 'st1' }),
  node('v2', 'LapinView', 'A-A', { kind: 'section' }),
  node('v3', 'LapinView', 'South', { kind: 'elevation', direction: 'south' }),
  node('v4', 'LapinView', 'Front 3D', { kind: '3d' }),
  node('v5', 'LapinView', 'Site plan', { kind: 'plan', site: 'situation', storeyId: 'st1' }),
  node('q1', 'LapinSchedule', 'Doors'),
  node('s1', 'LapinSheet', 'Plans', { number: 'A-101', viewports: [{ viewId: 'v1' }, { viewId: 'v2' }, { viewId: 'gone' }, { text: 'note' }] }),
];
const nodes = new Map([st1, st2, ...views].map((n) => [n.id, n] as const));
const levels = [st2, st1]; // the browser lists the top level first
const ids = (list: MapNode[]) => list.map((n) => n.key);
const group = (tree: MapNode[], key: string) => tree.find((g) => g.key === key)!;

describe('the project map', () => {
  const tree = mapTree(nodes, levels);

  it('lists levels with their plans, the default plan standing in only until the level has its own', () => {
    const lv = group(tree, 'levels');
    expect(ids(lv.children)).toEqual(['level:st2', 'level:st1']);
    expect(lv.children[0].children.map((c) => c.item?.id)).toEqual(['plan:st2']);
    expect(lv.children[1].children.map((c) => c.item?.id)).toEqual(['v1']);
    expect(lv.count).toBe(2);
  });

  it('groups sections, elevations, 3D views (the built-in one first), schedules, sheets and the site, leaving out empty groups', () => {
    expect(tree.map((g) => g.key)).toEqual(['levels', 'section', 'elevation', '3d', 'schedule', 'sheet', 'site']);
    expect(group(tree, '3d').children.map((c) => c.item?.id)).toEqual(['3d', 'v4']);
    expect(group(tree, 'site').children.map((c) => c.item?.id)).toEqual(['v5']);
  });

  it('lists the views placed on a sheet under it, each once, none that is gone', () => {
    const sheet = group(tree, 'sheet').children[0];
    expect(sheet.label).toBe('A-101 · Plans');
    expect(sheet.children.map((c) => [c.item?.id, c.placed])).toEqual([['v1', true], ['v2', true]]);
  });

  it('filters by name keeping what leads to a match, and a level whose name matches keeps its plans', () => {
    expect(filterMap(tree, '').length).toBe(tree.length);
    const f = filterMap(tree, 'south');
    expect(f.map((g) => g.key)).toEqual(['elevation']);
    const lvl = filterMap(tree, 'FIRST');
    expect(lvl[0].children.map((c) => c.key)).toEqual(['level:st2']);
    expect(lvl[0].children[0].children.length).toBe(1);
    const plan = filterMap(tree, 'ground plan');
    expect(plan.map((g) => g.key)).toEqual(['levels', 'sheet']);
    expect(filterMap(tree, 'zzz')).toEqual([]);
  });

  it('marks the view that is open', () => {
    const base = { view: 'plan', planViewId: null, drawingViewId: null, view3dId: null, sheetId: null, scheduleId: null };
    expect(currentItemId({ ...base, view: 'plan', planViewId: 'v1' }, 'st1', nodes)).toBe('v1');
    expect(currentItemId({ ...base, view: 'plan' }, 'st2', nodes)).toBe('plan:st2');
    expect(currentItemId({ ...base, view: 'drawing', drawingViewId: 'v3' }, 'st1', nodes)).toBe('v3');
    expect(currentItemId({ ...base, view: '3d' }, 'st1', nodes)).toBe('3d');
    expect(currentItemId({ ...base, view: '3d', view3dId: 'v4' }, 'st1', nodes)).toBe('v4');
    expect(currentItemId({ ...base, view: 'sheet', sheetId: 's1' }, 'st1', nodes)).toBe('s1');
    expect(currentItemId({ ...base, view: 'schedule', scheduleId: 'q1' }, 'st1', nodes)).toBe('q1');
  });
});
