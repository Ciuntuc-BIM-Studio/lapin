import { describe, expect, it } from 'vitest';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { readPrefs } from '../app/prefs';
import type { NodeDto } from '../engine/protocol';
import { MODIFY_TAB_ID, modifyGroups, modifyTab, modifyTabShown } from './modifyTab';
import type { SelectionCommand } from './selectionCommands';

const cmd = (provider: string, group: SelectionCommand['group'], label: string, submenu?: string[]): SelectionCommand => ({
  id: `${provider}:${label}`, group, provider, menu: true,
  item: { label, onSelect: () => undefined, ...(submenu ? { submenu: submenu.map((l) => ({ label: l, onSelect: () => undefined })) } : {}) },
});
const node = (id: string, type: string, editable = true): NodeDto => ({ id, type, name: id, parentId: 's', px: 0, py: 0, props: {}, editable, module: null, storeyId: 's' } as NodeDto);

describe('the Modify tab (U2)', () => {
  it('is there with a selection, unless turned off or inside an edit scope with a tab of its own', () => {
    expect(modifyTabShown(1, true, false)).toBe(true);
    expect(modifyTabShown(0, true, false)).toBe(false);
    expect(modifyTabShown(3, false, false)).toBe(false);
    expect(modifyTabShown(3, true, true)).toBe(false);
  });
  it('puts the commands in the groups in order, a submenu as a pulldown, the empty groups left out', () => {
    const groups = modifyGroups([cmd('a', 'delete', 'Delete'), cmd('b', 'move', 'Move'), cmd('c', 'type', 'Select all', ['Same class', 'Same type'])]);
    expect(groups.map((g) => g.label)).toEqual(['Move and copy', 'Properties and type', 'Delete']);
    const pull = groups[1].tools[0];
    expect(pull.items?.map((t) => t.label)).toEqual(['Same class', 'Same type']);
  });
  it('is a contextual tab, after the others, whose groups are asked for only while it is current', () => {
    const t = modifyTab(false);
    expect(t).toMatchObject({ id: MODIFY_TAB_ID, label: 'Modify', contextual: true, groups: [] });
    expect(t.order).toBeGreaterThan(1000);
  });
  it('has the commands that apply to the selection once current, and a note when part of it cannot be edited', () => {
    useSession.setState({ nodes: new Map([node('w1', 'IfcWall'), node('l1', 'IfcWall', false)].map((n) => [n.id, n])), relations: new Map(), info: null });
    useUi.setState({ view: 'plan', selected: ['w1'], selection: 'w1' });
    const labels = modifyTab(true).groups.flatMap((g) => g.tools.map((x) => x.label));
    expect(labels).toContain('Move');
    expect(labels).toContain('Delete');
    expect(modifyTab(true).groups.some((g) => g.label === 'Not offered')).toBe(false);
    useUi.setState({ selected: ['w1', 'l1'], selection: 'w1' });
    expect(modifyTab(true).groups.some((g) => g.label === 'Not offered')).toBe(true);
    expect(modifyTab(true).groups.flatMap((g) => g.tools.map((x) => x.label))).not.toContain('Delete');
  });
  it('is on by default, and never goes to Modify unasked', () => {
    expect(readPrefs({})).toMatchObject({ modifyTab: true, modifyTabGo: false });
    expect(readPrefs({ modifyTab: false, modifyTabGo: true })).toMatchObject({ modifyTab: false, modifyTabGo: true });
  });
});
