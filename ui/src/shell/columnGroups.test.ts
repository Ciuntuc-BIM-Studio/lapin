import { describe, expect, it } from 'vitest';
import { Box } from 'lucide-react';
import type { RibbonTabDef, ToolDef } from '../platform/module';
import { COLUMN_GROUPS, columnGroups, columnToolKey, sectionOpen } from './columnGroups';

const tool = (id: string, label = id, extra: Partial<ToolDef> = {}): ToolDef => ({ id, label, icon: Box, ...extra });
const tab = (id: string, groups: RibbonTabDef['groups']): RibbonTabDef => ({ id, label: id, order: 1, groups });

const TABS: RibbonTabDef[] = [
  tab('draft', [
    { label: 'Draw', tools: [], small: [tool('cad.line'), tool('cad.circle')] },
    { label: 'Modify', tools: [], small: [tool('cad.move')] },
  ]),
  tab('architecture', [
    { label: 'Build', tools: [tool('architecture.wall'), tool('architecture.slab')] },
    { label: 'Modify', tools: [], small: [tool('modify.move'), tool('modify.copy')] },
    { label: 'Group', tools: [tool('modify.group')] },
  ]),
  tab('annotate', [{ label: 'Dimension', tools: [tool('drafting.dimension')] }]),
  tab('manage', [{ label: 'Settings', tools: [tool('manage.levels')] }]),
  tab('view', [
    { label: 'Views', tools: [tool('view.3d'), tool('view.section')] },
    { label: 'Select', tools: [tool('view.marquee')] },
    { label: 'Graphics', tools: [tool('view.vg')] },
  ]),
  tab('weird', [{ label: 'Odd', tools: [tool('odd.tool')] }]),
];

const ids = (g: ReturnType<typeof columnGroups>[number]) => g.sections.flatMap((s) => s.tools.map((t) => t.id));

describe('the tool column\'s groups', () => {
  it('has the four groups in order, each present only when it has tools', () => {
    expect(COLUMN_GROUPS.map((g) => g.id)).toEqual(['select', 'design', 'document', 'organise']);
    expect(columnGroups([tab('manage', [{ label: 'Settings', tools: [tool('a')] }])], new Set()).map((g) => g.id)).toEqual(['organise']);
    expect(columnGroups([], new Set())).toEqual([]);
  });

  it('takes every tool from the ribbon\'s own tabs, and puts each once', () => {
    const groups = columnGroups(TABS, new Set());
    const all = groups.flatMap(ids);
    const ribbon = TABS.flatMap((t) => t.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])].map((x) => x.id)));
    expect(new Set(all).size).toBe(all.length);
    expect(all.slice().sort()).toEqual(ribbon.slice().sort());
  });

  it('sorts them by function: modify and select tools, the modelling tabs, annotation and views, then the project\'s management', () => {
    const by = Object.fromEntries(columnGroups(TABS, new Set()).map((g) => [g.id, ids(g)]));
    expect(by.select).toEqual(['cad.move', 'modify.move', 'modify.copy', 'modify.group', 'view.marquee']);
    expect(by.design).toEqual(['cad.line', 'cad.circle', 'architecture.wall', 'architecture.slab', 'odd.tool']);
    expect(by.document).toEqual(['drafting.dimension', 'view.3d', 'view.section']);
    expect(by.organise).toEqual(['manage.levels', 'view.vg']);
  });

  it('leaves out the hidden tools and any group left empty', () => {
    const groups = columnGroups(TABS, new Set(['architecture.wall', 'architecture.slab']));
    const design = groups.find((g) => g.id === 'design')!;
    expect(design.sections.map((s) => s.label)).toEqual(['Draw', 'Odd']);
  });

  it('merges sections of one name across tabs, keeps commands of one name from two tabs and says where each comes from', () => {
    const tabs = [
      tab('draft', [{ label: 'Modify', tools: [], small: [tool('cad.move', 'Move'), tool('cad.erase', 'Erase')] }]),
      tab('architecture', [{ label: 'Modify', tools: [], small: [tool('modify.move', 'Move'), tool('modify.delete', 'Delete', { alsoCalled: ['Erase'] }), tool('modify.pin', 'Pin')] }]),
    ];
    const select = columnGroups(tabs, new Set())[0];
    expect(select.sections).toHaveLength(1);
    expect(select.sections[0].tools.map((t) => t.id)).toEqual(['cad.move', 'cad.erase', 'modify.move', 'modify.delete', 'modify.pin']);
    expect(select.origin['cad.move']).toBe('draft');
    expect(select.origin['modify.move']).toBe('architecture');
  });

  it('keeps a pulldown as one tool, and leaves out a group that is not shown now', () => {
    const pull = tool('p', 'Pull', { items: [tool('p1'), tool('p2')] });
    const groups = columnGroups([tab('architecture', [{ label: 'Build', tools: [pull] }, { label: 'Hidden', tools: [tool('x')], shown: () => false }])], new Set());
    expect(ids(groups[0])).toEqual(['p']);
  });

  it('names a tool\'s key from its binding, else its shortcut letters', () => {
    expect(columnToolKey(tool('a', 'A', { shortcut: 'WA' }), 'Ctrl+M, X')).toBe('Ctrl+M');
    expect(columnToolKey(tool('a', 'A', { shortcut: 'WA' }), '')).toBe('WA');
    expect(columnToolKey(tool('a'), '')).toBe('');
  });

  it('opens a section as the user chose, else the first of its group, else the one holding the tool that is on', () => {
    const g = columnGroups(TABS, new Set()).find((x) => x.id === 'design')!;
    expect(sectionOpen(g, 0, {}, null)).toBe(true);
    expect(sectionOpen(g, 1, {}, null)).toBe(false);
    expect(sectionOpen(g, 1, {}, 'architecture.slab')).toBe(true);
    expect(sectionOpen(g, 0, { [g.sections[0].key]: false }, null)).toBe(false);
    expect(sectionOpen(g, 1, { [g.sections[1].key]: true }, null)).toBe(true);
  });
});

describe('the tool column\'s kept state', () => {
  it('is the default from anything unreadable, and keeps only what is known', async () => {
    const { readToolColumn, columnVisible } = await import('./toolColumnState');
    for (const raw of [null, 'x', 4, {}]) expect(readToolColumn(raw)).toEqual({ open: null, groups: ['design'], sections: {} });
    expect(readToolColumn({ open: false, groups: ['select', 'nope', 3], sections: { 'design/Draw': false, 'a': 'yes' } })).toEqual({ open: false, groups: ['select'], sections: { 'design/Draw': false } });
    expect(columnVisible(null, true)).toBe(true);
    expect(columnVisible(null, false)).toBe(false);
    expect(columnVisible(false, true)).toBe(false);
    expect(columnVisible(true, false)).toBe(true);
  });
});

describe('the column against the product\'s real ribbon', () => {
  it('lists every ribbon tool of the workspace\'s tabs exactly once, so there is one source of truth', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const tabs = ribbonTabs().filter((t) => !t.contextual);
    const groups = columnGroups(tabs, new Set());
    const inColumn = groups.flatMap(ids);
    const inRibbon = new Set(tabs.flatMap((t) => t.groups.filter((g) => g.shown?.() ?? true).flatMap((g) => [...g.tools, ...(g.small ?? [])].map((x) => x.id))));
    expect(new Set(inColumn).size).toBe(inColumn.length);
    expect(new Set(inColumn)).toEqual(inRibbon);
    expect(groups.map((g) => g.id)).toEqual(['select', 'design', 'document', 'organise']);
  }, 60_000);

  it('draws icons for the tools that have one, and keeps the ribbon\'s for the rest', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const { COLUMN_TOOL_ICONS } = await import('../icons/column');
    const all = new Set(ribbonTabs().flatMap((t) => t.groups.flatMap((g) => [...g.tools, ...(g.small ?? []), ...g.tools.flatMap((x) => x.items ?? [])].map((x) => x.id))));
    // The plan's most used tools each have a drawn icon that a ribbon tool really reaches.
    const reached = Object.keys(COLUMN_TOOL_ICONS).filter((id) => all.has(id));
    for (const n of ['wall', 'slab', 'column', 'beam', 'roof', 'stair', 'room', 'dimension', 'text', 'line', 'polyline', 'rectangle', 'circle', 'hatch', 'section', 'elevation', 'view3d', 'move', 'copy', 'rotate', 'mirror', 'trim', 'offset', 'door']) {
      expect(reached.some((id) => COLUMN_TOOL_ICONS[id] === n), n).toBe(true);
    }
  }, 60_000);
});
