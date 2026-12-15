import { describe, expect, it } from 'vitest';
import { classWord, describeRefs, insertAtCursor, isRefName, parseRefLine, parseRefs, proposeName, refLine, removeRef, upsertRef, type RefEntry } from './refs';
import { parseNotebook, promptContext, serializeNotebook, combineCodeCells, isRunnable } from './notebook';

const walls: RefEntry = { name: 'north_walls', kind: 'elements', ids: ['2O2Fr$t4X7Zf8NOew3FLOH', '1hOSvn6df7F8_7GcBWlRGQ'] };

describe('reference lines (decision 3504)', () => {
  it('writes and reads back every kind', () => {
    const all: RefEntry[] = [
      walls,
      { name: 'ridge', kind: 'edge', ids: ['3Bx'], part: 'ridge' },
      { name: 'roof_face', kind: 'face', ids: ['0Kq'], part: 'face:3' },
      { name: 'p_entry', kind: 'point', ids: [], point: [12.4, 3.05, 0], storey: 'Ground floor' },
      { name: 'p2', kind: 'point', ids: [], point: [-1, 2.5, 3] },
    ];
    for (const r of all) expect(parseRefLine(refLine(r))).toEqual(r);
    expect(refLine(walls)).toBe('north_walls = lapin.ref.elements("2O2Fr$t4X7Zf8NOew3FLOH", "1hOSvn6df7F8_7GcBWlRGQ")');
    expect(refLine(all[3])).toBe('p_entry = lapin.ref.point(12.400, 3.050, 0.000, storey="Ground floor")');
  });

  it('reads lines written by hand: spaces, single quotes, keywords, a comment; leaves other code', () => {
    expect(parseRefLine("ridge   = lapin.ref.edge( '3Bx' , part='ridge' )  # the main one")).toEqual({ name: 'ridge', kind: 'edge', ids: ['3Bx'], part: 'ridge' });
    expect(parseRefLine('p = lapin.ref.point(1, 2)')).toEqual({ name: 'p', kind: 'point', ids: [], point: [1, 2, 0] });
    expect(parseRefLine('import lapinbim as lapin')).toBeNull();
    expect(parseRefLine('x = lapin.ref.elements(ids)')).toBeNull();
    expect(parseRefLine('walls = lapin.model.walls')).toBeNull();
    const src = 'import lapinbim as lapin\nnorth_walls = lapin.ref.elements("a", "b")\n\np1 = lapin.ref.point(0, 0, 0)';
    expect(parseRefs(src).map((r) => [r.name, r.line])).toEqual([['north_walls', 1], ['p1', 3]]);
  });

  it('adds a reference to the cell, or replaces the one of its name; a new cell starts with the import', () => {
    const one = upsertRef('', walls);
    expect(one).toBe(`import lapinbim as lapin\n${refLine(walls)}`);
    const two = upsertRef(one, { name: 'p1', kind: 'point', ids: [], point: [1, 2, 0] });
    expect(two.split('\n')).toHaveLength(3);
    const again = upsertRef(two, { ...walls, ids: ['c'] });
    expect(again.split('\n')[1]).toBe('north_walls = lapin.ref.elements("c")');
    expect(again.split('\n')).toHaveLength(3);
    expect(removeRef(again, 'north_walls')).toBe(`import lapinbim as lapin\n${refLine({ name: 'p1', kind: 'point', ids: [], point: [1, 2, 0] })}`);
  });

  it('inserts at the cursor on a line of its own, with the indentation there', () => {
    expect(insertAtCursor('a = 1\n\nb = 2', 6, 'w = X')).toEqual({ code: 'a = 1\nw = X\nb = 2', cursor: 11 });
    expect(insertAtCursor('for e in x:\n    print(e)', 15, 'w = X').code).toBe('for e in x:\n    print(e)\n    w = X');
    expect(insertAtCursor('', null, 'w = X').code).toBe('w = X');
    expect(insertAtCursor('a = 1', null, 'w = X').code).toBe('a = 1\nw = X');
  });

  it('proposes a name from the class: walls, beam_1, a part, p1, never one taken', () => {
    expect(proposeName({ kind: 'elements' }, ['IfcWall', 'IfcWall'])).toBe('walls');
    expect(proposeName({ kind: 'elements' }, ['IfcWall', 'IfcWall'], ['walls'])).toBe('walls_2');
    expect(proposeName({ kind: 'elements' }, ['IfcWall', 'IfcSlab'])).toBe('elements');
    expect(proposeName({ kind: 'elements' }, ['IfcBeam'])).toBe('beam_1');
    expect(proposeName({ kind: 'elements' }, ['IfcBeam'], ['beam_1'])).toBe('beam_2');
    expect(proposeName({ kind: 'edge', part: 'ridge' }, ['IfcRoof'])).toBe('roof_ridge');
    expect(proposeName({ kind: 'face', part: 'face:3' }, ['IfcSlab'])).toBe('slab_face_3');
    expect(proposeName({ kind: 'point' }, [], ['p1'])).toBe('p2');
    expect(classWord('IfcBuildingElementProxy')).toBe('building_element_proxy');
    expect(proposeName({ kind: 'elements' }, ['IfcBuildingStorey', 'IfcBuildingStorey'])).toBe('building_storeys');
    expect(isRefName('walls')).toBe(true);
    expect(isRefName('2walls')).toBe(false);
    expect(isRefName('for')).toBe(false);
    expect(isRefName('lapin')).toBe(false);
  });

  it('describes the references for a prompt: class, count, key fields, a part, a gone element', () => {
    const nodes: Record<string, { type: string; name: string; props: Record<string, unknown> }> = {
      a: { type: 'IfcWall', name: 'N1', props: { height: 3, thickness: 0.3, typeId: 't1' } },
      r: { type: 'IfcRoof', name: 'Roof', props: {} },
    };
    const src = 'w = lapin.ref.elements("a", "gone")\nridge = lapin.ref.edge("r", "ridge")\np1 = lapin.ref.point(1, 2, 0, storey="Ground floor")';
    const text = describeRefs(src, (id) => nodes[id]);
    expect(text).toContain('`w`: 2 elements (IfcWall), a list of lapin Elements');
    expect(text).toContain('a IfcWall "N1": height=3, thickness=0.3, typeId="t1"');
    expect(text).toContain('1 no longer in the model');
    expect(text).toContain('`ridge`: an edge');
    expect(text).toContain('the part "ridge" of IfcRoof "Roof" r');
    expect(text).toContain('`p1`: a point (1.000, 2.000, 0.000) m on storey "Ground floor"');
  });
});

describe('the reference cell in the notebook', () => {
  const file = [
    '# %% [refs] id="refs"',
    'import lapinbim as lapin',
    'north_walls = lapin.ref.elements("a", "b")',
    '',
    '# %% [prompt] id="p1"',
    '# a lintel over each opening of north_walls',
    '',
  ].join('\n');

  it('parses as runnable Python and writes back byte for byte', () => {
    const cells = parseNotebook(file);
    expect(cells[0]).toMatchObject({ id: 'refs', kind: 'refs', source: 'import lapinbim as lapin\nnorth_walls = lapin.ref.elements("a", "b")' });
    expect(isRunnable(cells[0])).toBe(true);
    expect(isRunnable(cells[1])).toBe(false);
    expect(serializeNotebook(cells)).toBe(file);
    expect(combineCodeCells(cells)).toBe('import lapinbim as lapin\nnorth_walls = lapin.ref.elements("a", "b")');
  });

  it('goes into the prompt context as what each name holds', () => {
    const cells = parseNotebook(file);
    const ctx = promptContext(cells, 'p1', 12_000, (id) => (id === 'a' || id === 'b' ? { type: 'IfcWall', name: id.toUpperCase(), props: {} } : undefined));
    expect(ctx).toContain('References picked in the model');
    expect(ctx).toContain('`north_walls`: 2 elements (IfcWall)');
    // Shrunk to its names when the budget is tight.
    const tight = promptContext(cells, 'p1', 40, () => undefined);
    expect(tight).toBe('References: north_walls');
  });
});
