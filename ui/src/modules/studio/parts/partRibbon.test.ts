/**
 * One editor, no templates (docs/plan-parts-editor-window.md §4.4, stage P5): the Parts editor shows every tool whatever the part's
 * class (no group of the ribbon is kept to a class), New part… is on Studio → Parts, and New part goes to the window where one can open.
 */
import { afterEach, describe, expect, it } from 'vitest';
import { useSession } from '../../../engine/session';
import { useScope } from '../../../platform/scope';
import type { NodeDto } from '../../../engine/protocol';
import { newPartRequest, newPartWhere } from './partWindow';
import { blankFamily } from '../families/familyModel';
import { classChoices, hostNote, predefinedChoices, setClassArgs } from '../partClassModel';

const placed = (cls: string): NodeDto => ({ id: 'P', type: 'IfcBuildingElementProxy', name: 'Part', parentId: 'S', px: 0, py: 0, editable: true,
  props: { operation: 'part', ...(cls === 'IfcBuildingElementProxy' ? {} : { exportAs: cls }) } } as unknown as NodeDto);

afterEach(() => { useScope.setState({ scope: null }); useSession.setState({ nodes: new Map() }); });

describe('the Parts editor has every tool whatever the part is (P5)', () => {
  it('shows the same ribbon for a furniture, a generic, a column and a door part', async () => {
    const { ribbonTabs } = await import('../../../platform/modules');
    const { partScope } = await import('../editMode');
    const shown = (cls: string): string[] => {
      const node = placed(cls);
      useSession.setState({ nodes: new Map([[node.id, node]]) });
      useScope.setState({ scope: partScope(node) });
      return ribbonTabs().flatMap((t) => t.groups.filter((g) => g.shown?.() ?? true)
        .flatMap((g) => [...g.tools, ...(g.small ?? [])].flatMap((x) => [x, ...(x.items ?? [])]).map((x) => `${t.id}:${x.id}`)));
    };
    const generic = shown('IfcBuildingElementProxy');
    for (const id of ['studio:studio.newPart', 'studio:studio.extrude', 'studio:studio.sweep', 'studio:studio.loft', 'studio:studio.revolve', 'studio:studio.subtract', 'studio:studio.more.panels', 'studio:studio.finishPart'])
      expect(generic, id).toContain(id);
    for (const cls of ['IfcFurnishingElement', 'IfcColumn', 'IfcDoor', 'IfcWindow']) expect(shown(cls), cls).toEqual(generic);
  }, 120_000);
});

describe('New part (P5)', () => {
  it('opens the window on the desktop and a local engine; in place in the web edition and for a guest', () => {
    expect(newPartWhere({ inBrowser: false, guest: false })).toBe('window');
    expect(newPartWhere({ inBrowser: true, guest: false })).toBe('inPlace');
    expect(newPartWhere({ inBrowser: false, guest: true })).toBe('inPlace');
  });
  it('asks part.open for a part document on New part’s box, the project untouched', () => {
    const def = blankFamily();
    expect(newPartRequest('Part 2', def)).toEqual({ new: { name: 'Part 2', def } });
    expect(def.bodies).toHaveLength(1);
  });
});

describe('the part’s class in Properties (P5)', () => {
  it('offers every class, the part’s own first when the list lacks it, doors and windows among them', () => {
    expect(classChoices('IfcColumn')[0]).toBe('IfcColumn');
    expect(classChoices('IfcChimney')[0]).toBe('IfcChimney');
    expect(classChoices('IfcColumn')).toEqual(expect.arrayContaining(['IfcDoor', 'IfcWindow', 'IfcFurnishingElement']));
  });
  it('says a door or a window needs a host later, a basin or a lamp may, a table does not', () => {
    expect(hostNote('IfcDoor')).toBe('needs');
    expect(hostNote('IfcWindow')).toBe('needs');
    expect(hostNote('IfcSanitaryTerminal')).toBe('may');
    expect(hostNote('IfcFurnishingElement')).toBeNull();
    expect(hostNote('IfcColumn')).toBeNull();
  });
  it('keeps a predefined type the class’s list lacks, and sends none as null', () => {
    expect(predefinedChoices({ predefinedType: 'X', predefinedTypes: ['A'] })).toEqual(['X', 'A']);
    expect(predefinedChoices({ predefinedType: null, predefinedTypes: [] })).toEqual([]);
    expect(setClassArgs('T', { predefinedType: '' })).toEqual({ id: 'T', predefinedType: null });
    expect(setClassArgs('T', { ifcClass: 'IfcColumn' })).toEqual({ id: 'T', ifcClass: 'IfcColumn' });
  });
});
