import { describe, expect, it } from 'vitest';
import {
  addedFor, addedId, ALL_CLASSES, arrange, bumped, builtInRows, CLASS_LABELS, COMMON_CLASSES, countsFor, DEFAULT_TABLE, defaultLevel, EMPTY_SETTINGS, hiddenByLevel,
  hoverLevel, isDefaultSettings, levelOf, parentClass, parseCounts, parseSettings, quadClass, serializeSettings, SHEET_CLASS, SHEET_CLASSES, VIEWPORT_CLASS, withAdded,
  withLevel, withoutAdded, withoutClass,
} from './quadSets';

const edit = ['quad.move', 'quad.copy', 'quad.rotate', 'quad.mirror', 'quad.scale', 'quad.delete', 'menu.Edit sketch'].map((id) => ({ id }));
const ids = (l: readonly { id: string }[]) => l.map((c) => c.id);

describe('the default table', () => {
  it('shows every command when the Quad does not open in levels: today\'s output, in order', () => {
    expect(ids(arrange(edit, 'edit', 'IfcWall', EMPTY_SETTINGS, 'all'))).toEqual(ids(edit));
  });
  it('puts Move, Copy and Delete in the first level and the rest of Edit in the second; Selection\'s commands in the third', () => {
    expect(ids(arrange(edit, 'edit', 'IfcWall', EMPTY_SETTINGS, 1))).toEqual(['quad.move', 'quad.copy', 'quad.delete']);
    expect(ids(arrange(edit, 'edit', 'IfcWall', EMPTY_SETTINGS, 2))).toEqual(ids(edit));
    expect(defaultLevel('IfcWall', 'menu.Create group', 'selection')).toBe(3);
    expect(hiddenByLevel(edit, 'edit', 'IfcWall', EMPTY_SETTINGS, 1)).toBe(4);
  });
});

describe('the user\'s settings over the default', () => {
  it('moves a command to another level for one class only', () => {
    const s = withLevel(EMPTY_SETTINGS, 'IfcDoor', 'quad.rotate', 'edit', 1);
    expect(levelOf(s, 'IfcDoor', 'quad.rotate', 'edit')).toBe(1);
    expect(levelOf(s, 'IfcWall', 'quad.rotate', 'edit')).toBe(2);
    expect(ids(arrange(edit, 'edit', 'IfcDoor', s, 1))).toContain('quad.rotate');
  });
  it('hides a command, and a class\'s own setting beats the one for every class', () => {
    let s = withLevel(EMPTY_SETTINGS, ALL_CLASSES, 'quad.scale', 'edit', 0);
    expect(ids(arrange(edit, 'edit', 'IfcWall', s, 'all'))).not.toContain('quad.scale');
    s = withLevel(s, 'IfcColumn', 'quad.scale', 'edit', 1);
    expect(levelOf(s, 'IfcColumn', 'quad.scale', 'edit')).toBe(1);
    expect(levelOf(s, 'IfcWall', 'quad.scale', 'edit')).toBe(0);
  });
  it('keeps only differences: a level equal to the default removes the setting, and a reset returns to the default', () => {
    const s = withLevel(withLevel(EMPTY_SETTINGS, 'IfcWall', 'quad.move', 'edit', 2), 'IfcWall', 'quad.move', 'edit', 1);
    expect(isDefaultSettings(s)).toBe(true);
    const t = withLevel(EMPTY_SETTINGS, 'IfcWall', 'quad.move', 'edit', 0);
    expect(isDefaultSettings(withoutClass(t, 'IfcWall'))).toBe(true);
  });
  it('adds a vocabulary command to a class and to every class, and takes it away', () => {
    let s = withAdded(EMPTY_SETTINGS, 'IfcWall', { command: 'LINE', tab: 'edit', level: 2 });
    s = withAdded(s, ALL_CLASSES, { command: 'TRIM', tab: 'edit', level: 3 });
    expect(addedFor(s, 'IfcWall').map((a) => a.command)).toEqual(['LINE', 'TRIM']);
    expect(addedFor(s, 'IfcDoor').map((a) => a.command)).toEqual(['TRIM']);
    expect(addedId('LINE')).toBe('cad.LINE');
    expect(isDefaultSettings(withoutAdded(withoutAdded(s, 'IfcWall', 'LINE'), ALL_CLASSES, 'TRIM'))).toBe(true);
  });
  it('is written and read back, and bad data gives the defaults', () => {
    const s = withAdded(withLevel(EMPTY_SETTINGS, 'IfcWall', 'quad.copy', 'edit', 3), 'IfcWall', { command: 'LINE', tab: 'selection', level: 1 });
    expect(parseSettings(serializeSettings(s))).toEqual(s);
    expect(parseSettings('not json')).toEqual(EMPTY_SETTINGS);
    expect(parseSettings({ classes: { IfcWall: { levels: { a: 9, b: 1 }, added: [{ command: '', tab: 'edit', level: 1 }, { command: 'X', tab: 'nope', level: 1 }] } } }).classes).toEqual({ IfcWall: { levels: { b: 1 } } });
  });
});

describe('the order by use', () => {
  it('puts the most chosen first, equals in their order, and changes nothing without counts', () => {
    let c = {};
    c = bumped(c, 'IfcWall', 'quad.delete');
    c = bumped(c, 'IfcWall', 'quad.delete');
    c = bumped(c, 'IfcWall', 'quad.copy');
    expect(ids(arrange(edit, 'edit', 'IfcWall', EMPTY_SETTINGS, 1, countsFor(c, 'IfcWall')))).toEqual(['quad.delete', 'quad.copy', 'quad.move']);
    expect(ids(arrange(edit, 'edit', 'IfcDoor', EMPTY_SETTINGS, 1, countsFor(c, 'IfcDoor')))).toEqual(['quad.move', 'quad.copy', 'quad.delete']);
    expect(ids(arrange(edit, 'edit', 'IfcWall', EMPTY_SETTINGS, 1))).toEqual(['quad.move', 'quad.copy', 'quad.delete']);
  });
  it('counts per class and reads back only good counts', () => {
    expect(bumped({}, 'IfcWall', 'a')).toEqual({ IfcWall: { a: 1 } });
    expect(parseCounts({ IfcWall: { a: 2, b: -1, c: 'x' }, IfcDoor: 5 })).toEqual({ IfcWall: { a: 2 } });
  });
});

describe('the hover levels', () => {
  it('opens at the first level and widens as the pointer stays or hovers', () => {
    expect(hoverLevel(0, 0)).toBe(1);
    expect(hoverLevel(449, 0)).toBe(1);
    expect(hoverLevel(450, 0)).toBe(2);
    expect(hoverLevel(1300, 0)).toBe(3);
    expect(hoverLevel(200, 120)).toBe(2);
    expect(hoverLevel(200, 700)).toBe(3);
  });
});

describe('the Quad on sheets and drawings (decision 4180)', () => {
  const node = (type: string, props: Record<string, unknown> = {}) => ({ type, props });
  it('tells an annotation by its kind, a view on a sheet as such, and anything else by its type', () => {
    expect(quadClass(node('IfcAnnotation', { predefinedType: 'TEXT' }))).toBe('IfcAnnotation.TEXT');
    expect(quadClass(node('IfcAnnotation', { predefinedType: 'DIMENSION' }))).toBe('IfcAnnotation.DIMENSION');
    expect(quadClass(node('IfcAnnotation'))).toBe('IfcAnnotation');
    expect(quadClass(node('LapinSheet'))).toBe(SHEET_CLASS);
    expect(quadClass(node('LapinSheet'), { kind: 'viewport' })).toBe(VIEWPORT_CLASS);
    expect(quadClass(node('IfcWall', { predefinedType: 'STANDARD' }))).toBe('IfcWall');
    expect(parentClass('IfcAnnotation.TEXT')).toBe('IfcAnnotation');
    expect(parentClass('IfcWall')).toBeNull();
  });
  it('gives a view on a sheet and the sheet their own commands, at their levels; every one shown without the levels', () => {
    expect(builtInRows(VIEWPORT_CLASS).map((r) => r.id)).toEqual(['quad.vp.open', 'quad.vp.pin', 'quad.vp.remove']);
    expect(builtInRows(SHEET_CLASS).map((r) => r.id)).toEqual(['quad.sheet.annotate', 'quad.sheet.titleBlock', 'quad.sheet.pdf']);
    expect(builtInRows('IfcWall').map((r) => r.id)).toContain('quad.move');
    const vp = builtInRows(VIEWPORT_CLASS);
    expect(ids(arrange(vp, 'edit', VIEWPORT_CLASS, EMPTY_SETTINGS, 1))).toEqual(['quad.vp.open', 'quad.vp.remove']);
    expect(ids(arrange(vp, 'edit', VIEWPORT_CLASS, EMPTY_SETTINGS, 'all'))).toEqual(ids(vp));
    expect(ids(arrange(builtInRows(SHEET_CLASS), 'edit', SHEET_CLASS, EMPTY_SETTINGS, 1))).toEqual(['quad.sheet.annotate', 'quad.sheet.titleBlock']);
  });
  it('orders a text\'s and a dimension\'s commands by level but hides none of them by default: the Quad as it was without the levels', () => {
    expect(ids(arrange(edit, 'edit', 'IfcAnnotation.TEXT', EMPTY_SETTINGS, 'all'))).toEqual(ids(edit));
    expect(ids(arrange(edit, 'edit', 'IfcAnnotation.DIMENSION', EMPTY_SETTINGS, 'all'))).toEqual(ids(edit));
    expect(ids(arrange(edit, 'edit', 'IfcAnnotation.DIMENSION', EMPTY_SETTINGS, 1))).toEqual(['quad.move', 'quad.delete']);
    expect(ids(arrange(edit, 'edit', 'IfcAnnotation.DRAFT', EMPTY_SETTINGS, 1))).toEqual(['quad.move', 'quad.copy', 'quad.delete']);
    for (const t of SHEET_CLASSES) for (const id of Object.keys(DEFAULT_TABLE[t] ?? {})) expect(defaultLevel(t, id, 'edit')).toBeGreaterThan(0);
  });
  it('falls back from a kind to its class, then to every class, for the user\'s levels and added commands', () => {
    let s = withLevel(EMPTY_SETTINGS, 'IfcAnnotation', 'quad.rotate', 'edit', 0);
    expect(levelOf(s, 'IfcAnnotation.TEXT', 'quad.rotate', 'edit')).toBe(0);
    s = withLevel(s, 'IfcAnnotation.TEXT', 'quad.rotate', 'edit', 1);
    expect(levelOf(s, 'IfcAnnotation.TEXT', 'quad.rotate', 'edit')).toBe(1);
    expect(levelOf(s, 'IfcAnnotation.DIMENSION', 'quad.rotate', 'edit')).toBe(0);
    // A level equal to what the kind inherits is not kept.
    const t = withLevel(withLevel(EMPTY_SETTINGS, 'IfcAnnotation', 'quad.copy', 'edit', 3), 'IfcAnnotation.TEXT', 'quad.copy', 'edit', 3);
    expect(Object.keys(t.classes)).toEqual(['IfcAnnotation']);
    // The kind's default table entry is what a setting equal to it drops.
    expect(isDefaultSettings(withLevel(EMPTY_SETTINGS, 'IfcAnnotation.TEXT', 'quad.mirror', 'edit', 3))).toBe(true);
    let a = withAdded(EMPTY_SETTINGS, 'IfcAnnotation', { command: 'ALIGN', tab: 'edit', level: 2 });
    a = withAdded(a, ALL_CLASSES, { command: 'TRIM', tab: 'edit', level: 3 });
    expect(addedFor(a, 'IfcAnnotation.TEXT').map((x) => x.command)).toEqual(['ALIGN', 'TRIM']);
  });
  it('names the classes that are not an element\'s type', () => {
    expect(CLASS_LABELS[VIEWPORT_CLASS]).toBe('View on a sheet');
    expect(COMMON_CLASSES).toEqual(expect.arrayContaining([...SHEET_CLASSES]));
  });
});
