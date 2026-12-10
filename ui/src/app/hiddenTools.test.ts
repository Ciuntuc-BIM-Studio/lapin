import { describe, expect, it } from 'vitest';
import { hiddenCount, readHiddenTools, tabToolIds, visibleGroups, visibleTool, withHidden } from './hiddenTools';
import { readHotbars } from './hotbar';
import { PRESETS } from './interface';
import type { RibbonTabDef, ToolDef } from '../platform/module';

const icon = (() => null) as unknown as ToolDef['icon'];
const t = (id: string, extra: Partial<ToolDef> = {}): ToolDef => ({ id, label: id, icon, ...extra });
const wall = t('wall', { split: true, items: [t('wall.line'), t('wall.arc')] });
const view = t('view', { items: [t('view.plan'), t('view.3d')] });
const tab: RibbonTabDef = {
  id: 'arch', label: 'Arch', order: 0,
  groups: [
    { label: 'Build', tools: [wall, t('door')], small: [t('window')] },
    { label: 'Views', tools: [view] },
    { label: 'Modify', tools: [t('modify.move')] },
  ],
};
const set = (...ids: string[]) => new Set(ids);

describe('the ribbon\'s hidden tools', () => {
  it('start empty, so everything shows, and a tool added later shows too', () => {
    expect(readHiddenTools(null)).toEqual([]);
    expect(visibleGroups(tab.groups, set())).toEqual(tab.groups);
    expect(visibleGroups(tab.groups, set('door'))[0].tools.map((x) => x.id)).toEqual(['wall']);
    const later = [...tab.groups, { label: 'New', tools: [t('brandNew')] }];
    expect(visibleGroups(later, set('door')).at(-1)!.tools[0].id).toBe('brandNew');
  });

  it('reads what was kept, leaving out what it cannot read and repeats', () => {
    expect(readHiddenTools(['a', 'a', 3, '', 'b'])).toEqual(['a', 'b']);
    expect(readHiddenTools({ a: 1 })).toEqual([]);
  });

  it('hides and shows ids, and a reset of a tab shows its tools again, the others\' left hidden', () => {
    let ids = withHidden([], ['door', 'window'], true);
    expect(ids).toEqual(['door', 'window']);
    expect(withHidden(ids, ['door'], true)).toEqual(['door', 'window']);
    ids = withHidden(ids, ['door'], false);
    expect(ids).toEqual(['window']);
    expect(withHidden(['x.elsewhere', 'door', 'wall.arc'], tabToolIds(tab), false)).toEqual(['x.elsewhere']);
  });

  it('drops a group left with no visible tool, small tools counting', () => {
    expect(visibleGroups(tab.groups, set('wall', 'door')).map((g) => g.label)).toEqual(['Build', 'Views', 'Modify']);
    expect(visibleGroups(tab.groups, set('wall', 'door', 'window')).map((g) => g.label)).toEqual(['Views', 'Modify']);
    expect(visibleGroups(tab.groups, set('modify.move')).map((g) => g.label)).toEqual(['Build', 'Views']);
  });

  it('hides a pulldown whole or by variant, and a pulldown with every variant hidden goes whole', () => {
    expect(visibleTool(view, set('view'))).toBeNull();
    expect(visibleTool(view, set('view.plan'))!.items!.map((x) => x.id)).toEqual(['view.3d']);
    expect(visibleTool(view, set('view.plan', 'view.3d'))).toBeNull();
    expect(visibleTool(view, set('other'))).toBe(view);
  });

  it('keeps a split button split, its first variant now the one left', () => {
    const left = visibleTool(wall, set('wall.line'))!;
    expect(left.split).toBe(true);
    expect(left.items!.map((x) => x.id)).toEqual(['wall.arc']);
    expect(visibleTool(wall, set('wall.line', 'wall.arc'))).toBeNull();
  });

  it('counts the hidden tools of a tab, a pulldown by its variants', () => {
    expect(hiddenCount(tab, set())).toBe(0);
    expect(hiddenCount(tab, set('door', 'view.plan', 'elsewhere'))).toBe(2);
    expect(hiddenCount(tab, set('view', 'view.plan'))).toBe(1);
  });

  it('hides a tool by its id wherever the ribbon repeats it', () => {
    const other: RibbonTabDef = { id: 'struct', label: 'Struct', order: 1, groups: [{ label: 'Modify', tools: [t('modify.move'), t('modify.copy')] }] };
    expect(visibleGroups(other.groups, set('modify.move'))[0].tools.map((x) => x.id)).toEqual(['modify.copy']);
    expect(visibleGroups(tab.groups, set('modify.move')).some((g) => g.label === 'Modify')).toBe(false);
  });

  it('is its own list: the rails\' lists and the interface presets are separate', () => {
    expect(readHotbars({ architecture: ['modify.move'] })).not.toHaveProperty('hidden');
    for (const p of Object.values(PRESETS)) expect(Object.keys(p)).not.toContain('hiddenTools');
  });
});
