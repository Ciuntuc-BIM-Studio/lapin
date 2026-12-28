import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { useUi } from './store';
import { setDisplay } from './display';
import { useScope } from '../platform/scope';
import { levelsOf, noteHitPart, pickClick, pickRegion, stepSelectionLevel, useDrill } from '../platform/assemblies';
import { levelTarget, parsePartId, partId, resetSelectFilter, setSelectFilter, stepLevel } from './selectFilter';

const node = (id: string, type: string): NodeDto => ({ id, type, name: id, parentId: 's', px: 0, py: 0, props: {}, editable: true, module: null, storeyId: 's' });
const rel = (id: string, cls: string, relating: string, related: string[]): [string, RelationDto] => [id, { id, class: cls, relating, related }];

describe('the target at a selection level (pure)', () => {
  const chain = ['hall', 'frame', 'rafter'];
  it('top: the caller\'s own rule (groups.ts\' pickTarget, as before)', () => expect(levelTarget(chain, 'top')).toBeNull());
  it('a level of the chain, the element when the chain is shorter', () => {
    expect(levelTarget(chain, 1)).toBe('frame');
    expect(levelTarget(chain, 2)).toBe('rafter');
    expect(levelTarget(chain, 3)).toBe('rafter');
  });
  it('the element, and the part when one was hit', () => {
    expect(levelTarget(chain, 'element', 'rafter#part:plate:1')).toBe('rafter');
    expect(levelTarget(chain, 'part', 'rafter#part:plate:1')).toBe('rafter#part:plate:1');
    expect(levelTarget(chain, 'part')).toBe('rafter');
  });
  it('steps one level down and up, never past the ends', () => {
    const levels = [...chain, 'rafter#part:plate:1'];
    expect(stepLevel(levels, 'frame', 1)).toBe('rafter');
    expect(stepLevel(levels, 'rafter', 1)).toBe('rafter#part:plate:1');
    expect(stepLevel(levels, 'rafter#part:plate:1', 1)).toBeNull();
    expect(stepLevel(levels, 'hall', -1)).toBeNull();
    expect(stepLevel(levels, 'other', 1)).toBeNull();
  });
  it('a part\'s id is its element\'s and its key', () => {
    expect(partId('sn', 'steel-bolt:3')).toBe('sn#part:steel-bolt:3');
    expect(parsePartId('sn#part:steel-bolt:3')).toEqual({ owner: 'sn', key: 'steel-bolt:3' });
    expect(parsePartId('grid#A')).toBeNull();
  });
});

/**
 * Lapin's groups do not nest (Assemblies.cs): a chain is a group (or an array) over wholes over the element, the hall `h` over its frame `f` over its column `c` and rafter `r` (IfcRelAggregates), all in the group `g`;
 * and a steel connection `sn`, one element whose plates and bolts are parts of its body.
 */
beforeEach(() => {
  const nodes = new Map([node('h', 'LapinSteelHall'), node('f', 'IfcElementAssembly'), node('c', 'IfcColumn'), node('r', 'LapinSteelMember'), node('g', 'IfcGroup'), node('sn', 'LapinSteelNode')].map((n) => [n.id, n]));
  useSession.setState({ nodes, relations: new Map([rel('a1', 'IfcRelAggregates', 'h', ['f']), rel('a2', 'IfcRelAggregates', 'f', ['c', 'r']), rel('gr', 'IfcRelAssignsToGroup', 'g', ['h'])]) });
  useScope.setState({ scope: null });
  useUi.setState({ selected: [], selection: null });
  useDrill.setState({ path: null, levels: false });
  setDisplay({ drillSelect: false });
  resetSelectFilter();
  noteHitPart(null, null);
});
const sel = () => useUi.getState().selected;

describe('picking at a selection level', () => {
  it('the chain from the group to the element, the part last hit after it', () => {
    expect(levelsOf('r')).toEqual(['g', 'h', 'f', 'r']);
    noteHitPart('sn', 'steel-bolt:2');
    expect(levelsOf('sn')).toEqual(['sn', 'sn#part:steel-bolt:2']);
  });
  it('top as before: a group\'s member picks its group, a part of an assembly itself', () => {
    pickClick('h');
    expect(sel()).toEqual(['g']);
    pickClick('r');
    expect(sel()).toEqual(['r']);
    expect(useDrill.getState().path).toBeNull();
  });
  it('level 1, 2, 3 and the element along the chain', () => {
    setSelectFilter({ level: 1 }); pickClick('r'); expect(sel()).toEqual(['h']);
    setSelectFilter({ level: 2 }); pickClick('r'); expect(sel()).toEqual(['f']);
    setSelectFilter({ level: 3 }); pickClick('r'); expect(sel()).toEqual(['r']);
    setSelectFilter({ level: 'element' }); pickClick('c'); expect(sel()).toEqual(['c']);
    expect(useDrill.getState()).toMatchObject({ path: ['g', 'h', 'f', 'c'], levels: true });
  });
  it('a window takes each at the level', () => {
    setSelectFilter({ level: 2 });
    expect(pickRegion(['c', 'r', 'sn'])).toEqual(['f', 'sn']);
  });
  it('the part level takes a bolt of a connection, read-only by its id', () => {
    setSelectFilter({ level: 'part' });
    pickClick('sn#part:steel-bolt:2');
    expect(sel()).toEqual(['sn#part:steel-bolt:2']);
  });
  it('Alt+↓ and Alt+↑ step over what was clicked, down to the part', () => {
    pickClick('h');
    expect(sel()).toEqual(['g']);
    expect(stepSelectionLevel(1)).toBe(true); expect(sel()).toEqual(['h']);
    expect(stepSelectionLevel(1)).toBe(false);
    setSelectFilter({ level: 1 });
    pickClick('r');
    expect(sel()).toEqual(['h']);
    expect(stepSelectionLevel(1)).toBe(true); expect(sel()).toEqual(['f']);
    expect(stepSelectionLevel(1)).toBe(true); expect(sel()).toEqual(['r']);
    expect(stepSelectionLevel(1)).toBe(false);
    expect(stepSelectionLevel(-1)).toBe(true); expect(sel()).toEqual(['f']);
    expect(stepSelectionLevel(-1)).toBe(true); expect(sel()).toEqual(['h']);
    expect(stepSelectionLevel(-1)).toBe(true); expect(sel()).toEqual(['g']);
    expect(stepSelectionLevel(-1)).toBe(false);
    setSelectFilter({ level: 'top' });
    noteHitPart('sn', 'steel-plate:1');
    pickClick('sn');
    expect(stepSelectionLevel(1)).toBe(true); expect(sel()).toEqual(['sn#part:steel-plate:1']);
    expect(stepSelectionLevel(-1)).toBe(true); expect(sel()).toEqual(['sn']);
  });
});
