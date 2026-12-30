import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { useUi } from './store';
import { setDisplay } from './display';
import { useScope } from '../platform/scope';
import { pickClick, pickRegion } from '../platform/assemblies';
import { selectAllIds } from '../shell/selectAll';
import {
  SELECT_DEFAULTS, clickTarget, filterChanges, isBackgroundReference, filterPicks, isDefaultFilter, pickKind, readSelectFilter, resetSelectFilter, setSelectFilter, takesPick,
} from './selectFilter';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, parentId: 's', px: 0, py: 0, props: props as NodeDto['props'], editable: true, module: null, storeyId: 's' });
const ann = (predefinedType: string) => node(`a-${predefinedType}`, 'IfcAnnotation', { predefinedType, viewId: 'v' });

describe('what kind of thing each pickable element is (one classifier)', () => {
  // Every kind a view can pick, and what the Select menu counts it as.
  const cases: [string, NodeDto, 'bim' | 'drafting' | 'annotation'][] = [
    ['a wall', node('w', 'IfcWall'), 'bim'],
    ['a door', node('d', 'IfcDoor'), 'bim'],
    ['a room', node('r', 'IfcSpace'), 'bim'],
    ['a stair', node('st', 'IfcStair'), 'bim'],
    ['a steel connection', node('sn', 'LapinSteelNode'), 'bim'],
    ['a Studio solid', node('so', 'IfcBuildingElementProxy'), 'bim'],
    ['a group', node('g', 'IfcGroup'), 'bim'],
    ['an area of an area plan', node('ar', 'LapinArea'), 'bim'],
    ['a rebar set', node('rb', 'LapinRebarSet'), 'bim'],
    ['a room separator', ann('BOUNDARY'), 'bim'],
    ['a drafted line, polyline, arc, circle, spline, hatch or region', ann('DRAFT'), 'drafting'],
    ['a symbol (a block)', ann('SYMBOL'), 'drafting'],
    ['a picture on a view', node('vi', 'LapinViewImage'), 'drafting'],
    ['a picture in the model', node('im', 'LapinImage'), 'drafting'],
    ['a DXF link (an underlay)', node('dx', 'LapinLink', { kind: 'xref' }), 'drafting'],
    ['a point cloud link', node('pc', 'LapinLink', { kind: 'pointcloud' }), 'bim'],
    ['an IFC or Lapin link', node('il', 'LapinLink', { options: { separate: true } }), 'bim'],
    ['a text', ann('TEXT'), 'annotation'],
    ['a dimension', ann('DIMENSION'), 'annotation'],
    ['a tag', ann('TAG'), 'annotation'],
    ['a table', ann('TABLE'), 'annotation'],
    ['a sheet legend', ann('SHEETLEGEND'), 'annotation'],
    ['a north arrow', ann('NORTHARROW'), 'annotation'],
    ['a plan region', ann('PLANREGION'), 'annotation'],
    ['an annotation of no known kind (from an IFC file)', node('ax', 'IfcAnnotation'), 'annotation'],
    ['a grid (datum)', node('gr', 'IfcGrid'), 'annotation'],
    ['a level mark (a storey)', node('lv', 'IfcBuildingStorey'), 'annotation'],
    ['a section or elevation mark, a reference plane (a view)', node('v', 'LapinView', { kind: 'section' }), 'annotation'],
    ['a callout', node('c', 'LapinCallout'), 'annotation'],
    ['an inset view', node('in', 'LapinInset'), 'annotation'],
    ['a view boundary', node('vb', 'LapinViewBoundary'), 'annotation'],
    ['a sheet', node('sh', 'LapinSheet'), 'annotation'],
    ['a title block', node('tb', 'LapinTitleBlock'), 'annotation'],
    ['a schedule placed on a sheet', node('sc', 'LapinSchedule'), 'annotation'],
    ['a review remark', node('rm', 'LapinRemark'), 'annotation'],
    ['an issue', node('is', 'LapinIssue'), 'annotation'],
  ];
  for (const [what, n, kind] of cases) it(`${what}: ${kind}`, () => expect(pickKind(n)).toBe(kind));
});

describe('the filter kept on this computer', () => {
  it('reads what was kept, anything unreadable at its default', () => {
    expect(readSelectFilter(null)).toEqual(SELECT_DEFAULTS);
    expect(readSelectFilter({ bim: false, linked: true, groups: 'members', pinned: 'no' })).toEqual({ ...SELECT_DEFAULTS, bim: false, linked: true, level: 'element' });
    expect(readSelectFilter({ level: 2 }).level).toBe(2);
    expect(readSelectFilter({ level: 7 }).level).toBe('top');
  });
  it('is everything but linked elements, groups whole, by default', () => {
    expect(SELECT_DEFAULTS).toEqual({ bim: true, drafting: true, annotation: true, linked: false, pinned: true, building: true, level: 'top' });
    expect(isDefaultFilter(SELECT_DEFAULTS)).toBe(true);
    expect(filterChanges(SELECT_DEFAULTS)).toEqual([]);
  });
  it('names what differs from the default', () => {
    expect(filterChanges({ ...SELECT_DEFAULTS, annotation: false, linked: true, pinned: false, level: 'element' }))
      .toEqual(['Annotations off', 'Linked elements on', 'Pinned elements off', 'Selection level: element']);
    expect(filterChanges({ ...SELECT_DEFAULTS, level: 2 })).toEqual(['Selection level: 2']);
  });
});

describe('what a pick may take', () => {
  const nodes = new Map([
    node('w', 'IfcWall'), node('pw', 'IfcWall', { pinned: true }), ann('DRAFT'), ann('TEXT'), node('gr', 'IfcGrid'),
    node('dx', 'LapinLink', { kind: 'xref' }), node('pc', 'LapinLink', { kind: 'pointcloud' }),
    node('lk', 'LapinLink', { options: { separate: true } }), node('lw', 'IfcWall', { linkId: 'lk' }), node('st', 'IfcStair'),
  ].map((n) => [n.id, n]));
  it('takes everything of the project but linked models by default, a DXF link and a point cloud included', () => {
    expect(['w', 'pw', 'a-DRAFT', 'a-TEXT', 'gr', 'gr#A', 'st#railing:left', 'dx', 'pc'].every((id) => takesPick(id, nodes, SELECT_DEFAULTS))).toBe(true);
    expect(takesPick('lk', nodes, SELECT_DEFAULTS)).toBe(false);
    expect(takesPick('lw', nodes, SELECT_DEFAULTS)).toBe(false);
    expect(takesPick('lk#2O2Fr$t4X7Zf8NOew3FLOH', nodes, SELECT_DEFAULTS)).toBe(false);
  });
  it('takes linked elements when they are on', () => {
    const f = { ...SELECT_DEFAULTS, linked: true };
    expect(['lk', 'lw', 'lk#2O2Fr$t4X7Zf8NOew3FLOH'].every((id) => takesPick(id, nodes, f))).toBe(true);
  });
  it('lets a DXF link go with CAD drafting, not with the linked toggle', () => {
    expect(takesPick('dx', nodes, { ...SELECT_DEFAULTS, linked: true, drafting: false })).toBe(false);
    expect(takesPick('dx', nodes, { ...SELECT_DEFAULTS, linked: false })).toBe(true);
  });
  it('leaves a kind out, a grid\'s axis and a stair\'s railing by their owner', () => {
    expect(filterPicks(['w', 'a-DRAFT', 'a-TEXT', 'gr#A', 'st#railing:left'], nodes, { ...SELECT_DEFAULTS, annotation: false })).toEqual(['w', 'a-DRAFT', 'st#railing:left']);
    expect(filterPicks(['w', 'a-DRAFT', 'a-TEXT', 'gr#A', 'st#railing:left'], nodes, { ...SELECT_DEFAULTS, bim: false })).toEqual(['a-DRAFT', 'a-TEXT', 'gr#A']);
    expect(filterPicks(['w', 'a-DRAFT', 'a-TEXT'], nodes, { ...SELECT_DEFAULTS, drafting: false })).toEqual(['w', 'a-TEXT']);
  });
  it('leaves pinned elements out when they are off', () => {
    expect(filterPicks(['w', 'pw'], nodes, { ...SELECT_DEFAULTS, pinned: false })).toEqual(['w']);
  });
});

describe('the selection with the filter', () => {
  const rel = (id: string, cls: string, relating: string, related: string[]): [string, RelationDto] => [id, { id, class: cls, relating, related }];
  beforeEach(() => {
    const nodes = new Map([node('w', 'IfcWall'), node('t', 'IfcAnnotation', { predefinedType: 'TEXT' }), node('g', 'IfcGroup'), node('x', 'IfcWall'), node('y', 'IfcWall')].map((n) => [n.id, n]));
    useSession.setState({ nodes, relations: new Map([rel('r', 'IfcRelAssignsToGroup', 'g', ['x', 'y'])]) });
    useScope.setState({ scope: null });
    useUi.setState({ selected: [], selection: null, view: '3d' });
    setDisplay({ drillSelect: false });
    resetSelectFilter();
  });
  const sel = () => useUi.getState().selected;
  it('a click on what is left out is a click on nothing', () => {
    pickClick('w');
    setSelectFilter({ bim: false });
    pickClick('x');
    expect(sel()).toEqual([]);
    pickClick('t');
    expect(sel()).toEqual(['t']);
  });
  it('a window takes only what the filter lets it', () => {
    setSelectFilter({ annotation: false });
    expect(pickRegion(['w', 't', 'x'])).toEqual(['w', 'g']);
  });
  it('groups whole by default, their members one by one at the element level', () => {
    pickClick('x');
    expect(sel()).toEqual(['g']);
    setSelectFilter({ level: 'element' });
    pickClick('x');
    expect(sel()).toEqual(['x']);
    expect(pickRegion(['x', 'y'])).toEqual(['x', 'y']);
  });
  it('Select all respects it', () => {
    setSelectFilter({ annotation: false });
    expect(selectAllIds().sort()).toEqual(['g', 'w']);
  });
});

describe('building elements before background references (forum topic 643)', () => {
  const nodes = new Map([['t', node('t', 'IfcGeographicElement', { predefinedType: 'TERRAIN' })], ['o', node('o', 'LapinOrthophoto')], ['w', node('w', 'IfcWall')], ['x', node('x', 'LapinLink', { kind: 'xref' })], ['r', node('r', 'IfcGeographicElement', { predefinedType: 'TREE' })]]);
  it('knows the terrain, an orthophoto, a DXF underlay and a point cloud as references, the rest as building', () => {
    expect(['t', 'o', 'x'].map((id) => isBackgroundReference(nodes.get(id)!))).toEqual([true, true, true]);
    expect(isBackgroundReference(node('p', 'LapinLink', { kind: 'pointcloud' }))).toBe(true);
    expect(['w', 'r'].map((id) => isBackgroundReference(nodes.get(id)!))).toEqual([false, false]);
  });
  it('takes the wall under a terrain the pick ranked first, and the terrain where nothing else lies', () => {
    expect(clickTarget(['t', 'w'], nodes)).toBe('w');
    expect(clickTarget(['o', 't', 'w'], nodes)).toBe('w');
    expect(clickTarget(['t', 'o'], nodes)).toBe('t');
    expect(clickTarget([], nodes)).toBeNull();
  });
  it('takes the first as ranked when the preference is off', () => {
    expect(clickTarget(['t', 'w'], nodes, { ...SELECT_DEFAULTS, building: false })).toBe('t');
    expect(filterChanges({ ...SELECT_DEFAULTS, building: false })).toEqual(['Building elements first off']);
  });
});
