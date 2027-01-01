import { beforeEach, describe, expect, it } from 'vitest';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { classSet, groupedCommands, registerSelectionProvider, selectionCommandList, selectionProviders, menuItems } from './selectionCommands';
import { selectionItems } from './selectionMenu';
import { pieSectors } from './PieMenu';

const node = (id: string, type: string, editable = true): NodeDto => ({ id, type, name: id, parentId: 's', px: 0, py: 0, props: {}, editable, module: null, storeyId: 's' } as NodeDto);

describe('the one command list for a selection (U1)', () => {
  it('lists commands in the order the providers were registered, and sorts them into the groups', () => {
    const list = selectionCommandList(['modify', 'delete']);
    expect(list.every((c) => ['move', 'delete'].includes(c.group))).toBe(true);
    const groups = groupedCommands([
      { id: 'a:x', group: 'delete', provider: 'a', item: { label: 'x', onSelect: () => undefined }, menu: true },
      { id: 'b:y', group: 'move', provider: 'b', item: { label: 'y', onSelect: () => undefined }, menu: true },
    ]);
    expect(groups.map((g) => g.id)).toEqual(['move', 'delete']);
  });

  it('drops a provider that fails, and replaces one registered again', () => {
    registerSelectionProvider({ id: 'test.bad', group: 'shape', items: () => { throw new Error('x'); } });
    expect(() => selectionCommandList(['test.bad'])).not.toThrow();
    expect(selectionCommandList(['test.bad'])).toEqual([]);
    const n = selectionProviders().length;
    registerSelectionProvider({ id: 'test.bad', group: 'shape', items: () => [{ label: 'Ok', onSelect: () => undefined }] });
    expect(selectionProviders().length).toBe(n);
    expect(selectionCommandList(['test.bad']).map((c) => c.item.label)).toEqual(['Ok']);
    registerSelectionProvider({ id: 'test.bad', group: 'shape', items: () => [] });
  });

  it('works out the selection\'s classes once', () => {
    const t: Record<string, string> = { a: 'IfcWall', b: 'IfcWall', c: 'IfcDoor' };
    expect(classSet(['a', 'b', 'c'], (id) => t[id])).toEqual({ classes: ['IfcDoor', 'IfcWall'], count: 3 });
  });
});

describe('what applies: the commands follow the class, the view and the mix', () => {
  beforeEach(() => {
    const nodes = new Map([node('w1', 'IfcWall'), node('w2', 'IfcWall'), node('c1', 'IfcColumn'), node('l1', 'IfcWall', false)].map((n) => [n.id, n]));
    useSession.setState({ nodes, relations: new Map(), info: null });
    useUi.setState({ view: 'plan', selected: [], selection: null });
  });
  const labels = (ids: string[], view = 'plan') => { useUi.setState({ view, selected: ids, selection: ids[0] ?? null }); return selectionCommandList().map((c) => c.item.label); };

  it('offers nothing with nothing selected', () => {
    expect(labels([])).toEqual([]);
  });
  it('offers Delete for what can be edited, and the editing tools only there', () => {
    const l = labels(['w1']);
    expect(l).toContain('Delete');
    expect(l).toContain('Zoom selection');
  });
  it('leaves out Delete and the Modify tools for a selection that cannot be edited, and says nothing of them', () => {
    const l = labels(['l1']);
    expect(l).not.toContain('Delete');
    expect(l).not.toContain('Move');
    expect(l).toContain('Zoom selection');
  });
  it('offers Flip and Reverse direction only when every element is a wall drawn along an axis', () => {
    expect(labels(['w1', 'c1'])).not.toContain('Flip');
  });
  it('is the right-click menu\'s list, the Modify tools as one submenu, and without Delete', () => {
    useUi.setState({ view: 'plan', selected: ['w1'], selection: 'w1' });
    const menu = selectionItems();
    expect(menu.map((i) => i.label)).toEqual(menuItems().map((i) => i.label));
    expect(menu.find((i) => i.label === 'Modify')?.submenu).toBeTruthy();
    expect(menu.some((i) => i.label === 'Delete')).toBe(false);
  });
  it('has the Modify tools in the tab as many as the menu\'s submenu has', () => {
    useUi.setState({ view: 'plan', selected: ['w1'], selection: 'w1' });
    const tab = selectionCommandList(['modify']).map((c) => c.item.label);
    const sub = selectionItems().find((i) => i.label === 'Modify')?.submenu?.map((i) => i.label) ?? [];
    expect(tab).toEqual(sub);
  });
});

describe('Pin and Unpin in the one list (the Modify tab, the right-click menu)', () => {
  beforeEach(() => {
    const g = { ...node('g1', 'IfcGrid'), props: { axes: [{ tag: 'A' }, { tag: '1' }] } } as NodeDto;
    const p = { ...node('w2', 'IfcWall'), props: { pinned: true } } as NodeDto;
    useSession.setState({ nodes: new Map([node('w1', 'IfcWall'), p, g, node('l1', 'IfcWall', false)].map((n) => [n.id, n])), relations: new Map(), info: null });
  });
  const pin = (ids: string[]) => { useUi.setState({ view: 'plan', selected: ids, selection: ids[0] ?? null }); return selectionCommandList(['pin']).map((c) => c.item.label); };
  it('offers Pin for an element not pinned, Unpin for one pinned, both for a mix', () => {
    expect(pin(['w1'])).toEqual(['Pin']);
    expect(pin(['w2'])).toEqual(['Unpin']);
    expect(pin(['w1', 'w2'])).toEqual(['Pin', 'Unpin']);
    expect(pin(['l1'])).toEqual([]);
  });
  it('offers them for a grid\'s axes selected on their own (grid#tag), read from the grid', () => {
    expect(pin(['g1#A', 'g1#1'])).toEqual(['Pin']);
    const nodes = new Map(useSession.getState().nodes);
    nodes.set('g1', { ...nodes.get('g1')!, props: { ...nodes.get('g1')!.props, pinned: true } });
    useSession.setState({ nodes });
    expect(pin(['g1#A'])).toEqual(['Unpin']);
    expect(selectionItems().map((i) => i.label)).toContain('Unpin');
  });
});

describe('the pie menu reads the same list', () => {
  it('shows only the sectors that apply', () => {
    expect(pieSectors(true).map((s) => s.id)).toContain('delete');
    expect(pieSectors(true, (id) => id !== 'delete' && id !== 'move').map((s) => s.id)).not.toContain('move');
  });
});
