import { describe, expect, it } from 'vitest';
import { classLabel, fromMenuItems, levelName, MAX_RECENT, quadFields, recentCommands, registerQuadProvider, builtInEdits, preferredFields, withRecent, type QuadCommand } from './quad';
import type { FieldDescriptor, NodeDto } from '../engine/protocol';
import { current } from '../app/commands';
import { conflicts } from '../app/shortcuts';

const f = (key: string, kind: FieldDescriptor['kind'] = 'length', more: Partial<FieldDescriptor> = {}): FieldDescriptor => ({ key, label: key, kind, ...more });
const node = (over: Partial<NodeDto> = {}): NodeDto => ({ id: 'w1', type: 'IfcWall', name: 'Wall 1', parentId: null, px: 0, py: 0, props: {}, editable: true, module: 'architecture', storeyId: 's1', ...over });

describe('the Quad\'s properties quadrant', () => {
  it('names the class as people read it', () => {
    expect(classLabel('IfcWall')).toBe('Wall');
    expect(classLabel('LapinCeiling')).toBe('Ceiling');
    expect(classLabel('IfcBuildingElementProxy')).toBe('Building element proxy');
    expect(classLabel('IfcWall', [{ type: 'IfcWall', label: 'Wall (layered)' }])).toBe('Wall (layered)');
  });

  it('shows at most four editable fields, the providers\' first, never a read-only, hidden or table one', () => {
    const fields = [f('height'), f('length', 'length', { readOnly: true }), f('thickness'), f('layers', 'table'), f('base'), f('mark', 'text'), f('top'),
      f('deck', 'bool', { showIf: [{ framing: ['yes'] }] })];
    expect(quadFields(fields, { props: {} }).map((x) => x.key)).toEqual(['height', 'thickness', 'base', 'mark']);
    expect(quadFields(fields, { props: {} }, ['top', 'mark']).map((x) => x.key)).toEqual(['top', 'mark', 'height', 'thickness']);
    expect(quadFields(fields, { props: { framing: 'yes' } }, ['deck']).map((x) => x.key)[0]).toBe('deck');
    expect(quadFields(fields, { props: {} }, [], 2)).toHaveLength(2);
  });

  it('reads the level from the storey the element stands on', () => {
    const nodes = new Map<string, NodeDto>([['s1', node({ id: 's1', type: 'IfcBuildingStorey', name: 'Level 1', storeyId: null })]]);
    expect(levelName(node(), nodes)).toBe('Level 1');
    expect(levelName(node({ storeyId: null }), nodes)).toBe('');
    expect(levelName(node({ storeyId: 'gone' }), nodes)).toBe('');
  });
});

describe('the Quad\'s commands', () => {
  it('offers the CAD edits and Delete, disabled when something in the selection cannot be edited', () => {
    const n = node();
    const ok = builtInEdits({ node: n, selected: [n], nodes: new Map() });
    expect(ok.map((c) => c.label)).toEqual(['Move', 'Copy', 'Rotate', 'Mirror', 'Scale', 'Delete']);
    expect(ok.every((c) => !c.disabled)).toBe(true);
    const ro = node({ editable: false });
    expect(builtInEdits({ node: ro, selected: [ro], nodes: new Map() }).every((c) => c.disabled)).toBe(true);
  });

  it('is extended by a module\'s provider, which a failing one cannot break', () => {
    const n = node();
    const ctx = { node: n, selected: [n], nodes: new Map<string, NodeDto>() };
    const run = () => undefined;
    const off = [
      registerQuadProvider((c) => (c.node.type === 'IfcWall' ? { edit: [{ id: 'arch.join', label: 'Join walls', run }], fields: ['thickness'] } : null)),
      registerQuadProvider(() => { throw new Error('broken'); }),
    ];
    expect(builtInEdits(ctx).map((c) => c.id)).toContain('arch.join');
    expect(preferredFields(ctx)).toEqual(['thickness']);
    off.forEach((x) => x());
    expect(builtInEdits(ctx).map((c) => c.id)).not.toContain('arch.join');
  });

  it('turns the context menu\'s entries into commands, headings left out, submenus kept', () => {
    const sub = [{ label: 'Same class', onSelect: () => undefined }];
    const out = fromMenuItems([{ label: 'Heading', heading: true, onSelect: () => undefined }, { label: 'Create group', shortcut: 'GR', onSelect: () => undefined }, { label: 'Select all with the same…', submenu: sub, onSelect: () => undefined }]);
    expect(out.map((c) => c.label)).toEqual(['Create group', 'Select all with the same…']);
    expect(out[0].shortcut).toBe('GR');
    expect(out[1].submenu).toBe(sub);
  });

  it('keeps the newest commands first, once each, six at most, and drops those no longer offered', () => {
    let list: string[] = [];
    for (const id of ['a', 'b', 'c', 'd', 'e', 'f', 'g', 'c']) list = withRecent(list, id);
    expect(list).toEqual(['c', 'g', 'f', 'e', 'd', 'b']);
    expect(list).toHaveLength(MAX_RECENT);
    const have: QuadCommand[] = [{ id: 'g', label: 'G', run: () => undefined }, { id: 'c', label: 'C', run: () => undefined }];
    expect(recentCommands(list, have).map((c) => c.id)).toEqual(['c', 'g']);
  });
});

describe('the function keys (in-app idea #295)', () => {
  const bound = (key: string) => Object.entries(current().bindings).filter(([, b]) => b.includes(key)).map(([id]) => id);

  it('give F1 Help, F2 the history, F3 snaps, F4 the anchor, F6 the datum, F7 the grid, F8 ortho, F9 the grid snap, F10 polar, F12 dynamic input', () => {
    expect(bound('F1')).toEqual(['app.askLapin']);
    expect(bound('F2')).toEqual(['app.promptHistory']);
    expect(bound('F3')).toEqual(['app.osnap']);
    expect(bound('F4')).toEqual(['app.anchorNext']);
    expect(bound('F6')).toEqual(['app.datum']);
    expect(bound('F7')).toEqual(['app.grid']);
    expect(bound('F8')).toEqual(['app.ortho']);
    expect(bound('F9')).toEqual(['app.gridOnly']);
    expect(bound('F10')).toEqual(['app.polar']);
    expect(bound('F12')).toEqual(['app.dynamicInput']);
    expect(bound('Shift+F12')).toEqual(['app.quad']);
  });

  it('clash with nothing: no key is bound to two commands', () => {
    const clashes = conflicts(current().bindings);
    for (const id of ['app.askLapin', 'app.gridOnly', 'app.quad']) for (const b of current().bindings[id] ?? []) expect(clashes[b]).toBeUndefined();
  });
});
