import { describe, expect, it } from 'vitest';
import {
  addBodyArgs, angleInput, axisChoices, blankBodyForm, bodyProblem, browserOf, fieldInput, formFromBody, freeSizeName, normalOffset, offsetArg, ownSketches, partOriginZ,
  partStepRows, pushPullFeature, renameDecision, sizeMatrix, sizeValue, sketchAfterConstrain, sketchRemovable, stepCall, stepFields, stepSet, updateBodyArgs, type BodyForm,
} from './partsEditorModel';
import { paramEditable, type PartTree, type TreeSketch } from './partTreeModel';

const mm = (t: string): number | null => { const n = Number(t.replace(/\s*mm$/, '').replace(',', '.')); return Number.isFinite(n) ? n / 1000 : null; };
const m = (v: number): string => `${Math.round(v * 1000)} mm`;
const sk = (id: string, over: Partial<TreeSketch> = {}): TreeSketch => ({ id, plane: 'xy', shapeIds: [], local: true, frame: { origin: [0, 0, 0], right: [1, 0, 0], up: [0, 1, 0], normal: [0, 0, 1] }, ...over });
const tree = (over: Partial<PartTree> = {}): PartTree => ({ id: 'p', name: 'Part', kind: 'formula', planes: ['xy', 'xz', 'yz'], sketches: [sk('s1'), sk('s2')], steps: [], params: [], ...over });

describe('a solid tool\'s form', () => {
  const sketches = [sk('s1'), sk('s2')];
  const form = (over: Partial<BodyForm> = {}): BodyForm => ({ ...blankBodyForm('extrude', sketches), ...over });

  it('starts on the first sketch, a new body, holes automatic', () => {
    const f = blankBodyForm('extrude', sketches);
    expect(f).toMatchObject({ sketchId: 's1', mode: 'new', holes: true, op: 'extrude' });
  });

  it('sends an extrusion with its depth, holes automatic by default', () => {
    const r = addBodyArgs('p', form({ depth: '400' }), sketches, mm);
    expect(r).toEqual({ args: { partId: 'p', sketchId: 's1', op: 'extrude', mode: 'new', depth: 0.4, holes: 'auto' } });
  });

  it('takes a formula for the depth, both ways, a cut of a named body, the material and a name', () => {
    const r = addBodyArgs('p', form({ depth: '=H - 0.04', symmetric: true, mode: 'cut', of: 'Base', material: ' Oak ', name: 'Slot', holes: false }), sketches, mm);
    expect(r).toEqual({ args: { partId: 'p', sketchId: 's1', op: 'extrude', mode: 'cut', of: 'Base', depth: 'H - 0.04', symmetric: true, material: 'Oak', name: 'Slot' } });
  });

  it('does not name a target for a new body', () => {
    const r = addBodyArgs('p', form({ depth: '1', of: 'Base' }), sketches, mm);
    expect('args' in r && 'of' in r.args).toBe(false);
  });

  it('asks for the depth of an extrusion, and a sketch to draw from', () => {
    expect(bodyProblem(form({ depth: '' }), sketches, mm)).toMatch(/depth/);
    expect(bodyProblem(form({ depth: '1', sketchId: 'gone' }), sketches, mm)).toMatch(/sketch/);
    expect(addBodyArgs('p', form({ depth: '' }), sketches, mm)).toHaveProperty('problem');
  });

  it('revolves through 360 degrees about the sketch\'s own axis unless told otherwise', () => {
    expect(addBodyArgs('p', form({ op: 'revolve', angle: '' }), sketches, mm)).toEqual({ args: { partId: 'p', sketchId: 's1', op: 'revolve', mode: 'new', angle: 360, axis: 'u', holes: 'auto' } });
    expect(addBodyArgs('p', form({ op: 'revolve', angle: '=A', axis: 'line3' }), sketches, mm)).toMatchObject({ args: { angle: 'A', axis: 'line3' } });
    expect(bodyProblem(form({ op: 'revolve', angle: 'abc' }), sketches, mm)).toMatch(/angle/);
  });

  it('sweeps along another sketch and lofts through more', () => {
    expect(addBodyArgs('p', form({ op: 'sweep', pathSketch: 's2', pathShape: 'l1' }), sketches, mm)).toMatchObject({ args: { op: 'sweep', path: { sketch: 's2', shape: 'l1' } } });
    expect(addBodyArgs('p', form({ op: 'sweep', pathSketch: 's2' }), sketches, mm)).toMatchObject({ args: { path: { sketch: 's2' } } });
    expect(bodyProblem(form({ op: 'sweep', pathSketch: 's1' }), sketches, mm)).toMatch(/path/);
    expect(addBodyArgs('p', form({ op: 'loft', profiles: ['s2'] }), sketches, mm)).toMatchObject({ args: { op: 'loft', profiles: ['s2'] } });
    expect(bodyProblem(form({ op: 'loft', profiles: [] }), sketches, mm)).toMatch(/through/);
  });

  it('offers the sketch\'s axes and the lines in it for a revolve', () => {
    const s = sk('s1', { shapes: [{ id: 'a', type: 'line' }, { id: 'b', type: 'circle' }] });
    expect(axisChoices(s).map((a) => a.value)).toEqual(['u', 'v', 'a']);
    expect(axisChoices(undefined).map((a) => a.value)).toEqual(['u', 'v']);
  });

  it('knows the sketches a part has of its own', () => {
    expect(ownSketches(tree({ sketches: [sk('a'), sk('b', { local: false })] })).map((s) => s.id)).toEqual(['a']);
  });
});

describe('an existing body\'s form', () => {
  const body = { name: 'Base', op: 'extrude' as const, mode: 'new' as const, depth: 0.4, holes: 'auto', material: 'Oak' };
  const form = (over: Partial<BodyForm> = {}): BodyForm => ({ ...formFromBody(body, 's1', m), ...over });

  it('reads the body into its fields, a formula with its =', () => {
    expect(formFromBody({ ...body, depth: 'H' }, 's1', m)).toMatchObject({ depth: '=H', holes: true, material: 'Oak', mode: 'new' });
    expect(formFromBody(body, 's1', m).depth).toBe('400 mm');
  });

  it('sends nothing when nothing changed', () => {
    expect(updateBodyArgs('p', body, form(), mm)).toBeNull();
  });

  it('sends only what changed, a cleared field as null', () => {
    expect(updateBodyArgs('p', body, form({ depth: '=H' }), mm)).toEqual({ args: { partId: 'p', name: 'Base', depth: 'H' } });
    expect(updateBodyArgs('p', body, form({ mode: 'cut', material: '', holes: false }), mm)).toEqual({ args: { partId: 'p', name: 'Base', mode: 'cut', holes: null, material: null } });
    expect(updateBodyArgs('p', body, form({ name: 'Slab' }), mm)).toEqual({ args: { partId: 'p', name: 'Base', newName: 'Slab' } });
  });

  it('refuses an extrusion with no depth', () => {
    expect(updateBodyArgs('p', body, form({ depth: '' }), mm)).toHaveProperty('problem');
  });

  it('reads an angle as degrees or a formula', () => {
    expect(angleInput('90')).toBe(90);
    expect(angleInput('45,5°')).toBe(45.5);
    expect(angleInput('=A / 2')).toBe('A / 2');
    expect(angleInput('x')).toBeNull();
    expect(angleInput('')).toBeNull();
  });
});

describe('the browser', () => {
  it('lists the bodies in order, each with its sketch, then the sketches no body uses, then the other steps', () => {
    const t = tree({
      sketches: [sk('s1'), sk('s2'), sk('s3')],
      steps: [
        { index: 0, kind: 'extrude', label: 'Base', sketch: 's1', body: { name: 'Base' } },
        { index: 1, kind: 'extrude', label: 'Hole', sketch: 's2' },
        { index: 2, kind: 'feature', label: 'Fillet 20 mm', partFeature: 0 },
      ],
    });
    const b = browserOf(t);
    expect(b.bodies.map((x) => [x.step.label, x.sketch?.id])).toEqual([['Base', 's1'], ['Hole', 's2']]);
    expect(b.loose.map((s) => s.id)).toEqual(['s3']);
    expect(b.steps.map((s) => s.label)).toEqual(['Fillet 20 mm']);
  });

  it('keeps a body with no sketch of its own among the bodies', () => {
    const b = browserOf(tree({ sketches: [], steps: [{ index: 0, kind: 'box', label: 'Box', body: { name: 'Box', depth: 1 } }] }));
    expect(b.bodies).toHaveLength(1);
    expect(b.bodies[0]!.sketch).toBeNull();
  });
});

describe('the small bugs', () => {
  it('does not offer to remove a sketch a body is drawn from', () => {
    expect(sketchRemovable({ bodies: ['Base'] })).toBe(false);
    expect(sketchRemovable({ bodies: [] })).toBe(true);
    expect(sketchRemovable({})).toBe(true);
  });

  it('leaves a sketch\'s name as it was on Esc, or unchanged, or empty; keeps a new one on Enter or blur', () => {
    expect(renameDecision('A', 'B', 'Escape')).toBe('cancel');
    expect(renameDecision('A', 'A', 'blur')).toBe('cancel');
    expect(renameDecision('A', '  ', 'Enter')).toBe('cancel');
    expect(renameDecision('A', ' B ', 'Enter')).toBe('commit');
    expect(renameDecision('A', 'B', 'blur')).toBe('commit');
  });

  it('edits no type parameter in the tree, nor a formula', () => {
    expect(paramEditable({ instance: true })).toBe(true);
    expect(paramEditable({ instance: false })).toBe(false);
    expect(paramEditable({ instance: true, formula: 'W / 2' })).toBe(false);
    expect(paramEditable({ instance: true, derived: true })).toBe(false);
  });

  it('opens the sketch that was clicked after Constrain part, not the first', () => {
    const before = [sk('c1', { local: false, name: 'Leg', bodies: ['Leg'] }), sk('c2', { local: false, name: 'Top', bodies: ['Top'] })];
    const after = [sk('k1', { name: 'Sketch 1', bodies: ['Leg'] }), sk('k2', { name: 'Sketch 2', bodies: ['Top'] })];
    expect(sketchAfterConstrain(before, 'c2', after)?.id).toBe('k2');
    expect(sketchAfterConstrain(before, 'c1', after)?.id).toBe('k1');
    // No body names: the same place among the new sketches.
    const bare = [sk('c1', { local: false }), sk('c2', { local: false })];
    expect(sketchAfterConstrain(bare, 'c2', [sk('k1'), sk('k2')])?.id).toBe('k2');
    // Kept id wins; nothing to open gives null.
    expect(sketchAfterConstrain(bare, 'c2', [sk('c2'), sk('k2')])?.id).toBe('c2');
    expect(sketchAfterConstrain(bare, 'c2', [])).toBeNull();
  });

  it('puts the origin planes at the storey\'s elevation plus the part\'s own height', () => {
    expect(partOriginZ([1, 2], 0.5, 3, 9)).toBe(3.5);
    expect(partOriginZ([1, 2], undefined, 3, 3.2)).toBe(3.2);
    expect(partOriginZ([1, 2], undefined, 3, null)).toBe(3);
    expect(partOriginZ([1, 2, 7], 0.5, 3, null)).toBe(7);
  });
});

describe('a sketch\'s offset', () => {
  it('is a height on a lying plane and a distance on a standing one, the other components kept', () => {
    expect(offsetArg('xy', '500', undefined, mm)).toEqual([0, 0, 0.5]);
    expect(offsetArg('xz', '=D', [0, 0, 0], mm)).toEqual([0, 'D', 0]);
    expect(offsetArg('yz', '200', [0, 0.1, 0.3], mm)).toEqual([0.2, 0.1, 0.3]);
  });

  it('clears when emptied, if nothing else is left', () => {
    expect(offsetArg('xy', '', [0, 0, 0.5], mm)).toBeNull();
    expect(offsetArg('xy', '', [0.1, 0, 0.5], mm)).toEqual([0.1, 0, 0]);
    expect(offsetArg('zz', '5', undefined, mm)).toBe('bad');
  });

  it('reads the normal component back', () => {
    expect(normalOffset('xy', [0, 0, 0.5])).toBe(0.5);
    expect(normalOffset('xz', [0, 'D', 0])).toBe('D');
    expect(normalOffset('xy', undefined)).toBeNull();
    expect(normalOffset('xy', [1, 1, 0])).toBeNull();
  });
});

describe('the part\'s steps', () => {
  it('reads each op\'s numbers', () => {
    expect(stepFields({ op: 'fillet', radius: 0.02 }).map((f) => [f.key, f.kind, f.value])).toEqual([['radius', 'length', 0.02]]);
    expect(stepFields({ op: 'pushPull', distance: 'T' })[0]).toMatchObject({ key: 'distance', value: 'T' });
    expect(stepFields({ op: 'move', by: [1, 'Y', 0] }).map((f) => [f.index, f.value])).toEqual([[0, 1], [1, 'Y'], [2, 0]]);
    expect(stepFields({ op: 'array', count: 3, step: [0.5, 0, 0] }).map((f) => f.key)).toEqual(['count', 'step', 'step', 'step']);
    expect(stepFields({ op: 'array', kind: 'polar', count: 6, angle: 360 }).map((f) => f.key)).toEqual(['count', 'angle']);
    expect(stepFields({ op: 'slice' })).toEqual([]);
    expect(stepFields(undefined)).toEqual([]);
  });

  it('reads a number typed as a value or a formula', () => {
    expect(fieldInput('25', 'length', mm)).toBe(0.025);
    expect(fieldInput('=R / 2', 'length', mm)).toBe('R / 2');
    expect(fieldInput('90', 'angle', mm)).toBe(90);
    expect(fieldInput('4', 'number', mm)).toBe(4);
    expect(fieldInput('x', 'number', mm)).toBeNull();
    expect(fieldInput('', 'length', mm)).toBeNull();
  });

  it('sets one number, a vector\'s whole array with the others kept', () => {
    expect(stepSet({ op: 'fillet', radius: 0.02 }, { key: 'radius', label: 'Radius', kind: 'length', value: 0.02 }, 0.05)).toEqual({ radius: 0.05 });
    expect(stepSet({ op: 'move', by: [1, 2, 3] }, { key: 'by', index: 1, label: 'Move y', kind: 'length', value: 2 }, 'Y')).toEqual({ by: [1, 'Y', 3] });
  });

  it('keeps the part\'s own steps apart from the object\'s, each moving among its own', () => {
    const rows = partStepRows([
      { index: 0, kind: 'f', label: 'A', partFeature: 0, data: { op: 'fillet', radius: 0.01 } },
      { index: 1, kind: 'f', label: 'B', partFeature: 1, data: { op: 'shell', thickness: 0.02 } },
      { index: 2, kind: 'f', label: 'C', feature: 0 },
      { index: 3, kind: 'f', label: 'D', feature: 1 },
      { index: 4, kind: 'box', label: 'Base' },
    ]);
    expect(rows.map((r) => r.origin)).toEqual(['part', 'part', 'object', 'object', 'base']);
    expect(rows.map((r) => [r.canUp, r.canDown])).toEqual([[false, true], [true, false], [false, true], [true, false], [false, false]]);
    expect(rows[0]!.fields).toHaveLength(1);
    expect(rows[2]!.fields).toEqual([]);
  });
});

describe('a step made while a part is edited', () => {
  const feature = { op: 'fillet', radius: 0.02, point: [0, 0, 0], normal: [0, 0, 1] };

  it('belongs to the part being edited', () => {
    expect(stepCall('part1', { id: 'part1', feature })).toEqual({ command: 'studio.addPartStep', args: { partId: 'part1', feature } });
    expect(stepCall('part1', { ids: ['part1'], feature })).toEqual({ command: 'studio.addPartStep', args: { partId: 'part1', feature } });
  });

  it('stays the object\'s own outside the editor', () => {
    expect(stepCall(null, { id: 'a', feature })).toEqual({ command: 'studio.addFeature', args: { id: 'a', feature } });
    expect(stepCall(null, { ids: ['a', 'b'], feature })).toEqual({ command: 'studio.addFeature', args: { ids: ['a', 'b'], feature } });
  });

  it('makes a push/pull of the face\'s plane', () => {
    const f = pushPullFeature({ point: [0.5, 0.5, 1.2], normal: [0, 0, 1] }, { x: 0, y: 0, z: 1 }, 0.1);
    expect(f.op).toBe('pushPull');
    expect(f.distance).toBe(0.1);
    expect((f.point as number[])[2]).toBeCloseTo(1, 9);
    expect(f.normal).toEqual([0, 0, 1]);
  });
});

describe('sizes', () => {
  it('names a free one', () => {
    expect(freeSizeName([])).toBe('Size 1');
    expect(freeSizeName([{ name: 'Size 1', values: {} }])).toBe('Size 2');
    expect(freeSizeName([{ name: 'Size 2', values: {} }])).toBe('Size 1');
  });

  it('is a matrix of the instance parameters that are not formulas', () => {
    const mx = sizeMatrix({
      params: [
        { key: 'W', label: 'Width', kind: 'length', default: 1, value: 1, instance: true, published: true },
        { key: 'H', label: 'Height', kind: 'length', default: 1, value: 1, instance: false, published: true },
        { key: 'D', label: 'Depth', kind: 'length', default: 1, value: 1, instance: true, published: true, formula: 'W' },
        { key: 'N', label: 'Name', kind: 'text', default: '', value: '', instance: true, published: true },
      ],
      sizes: [{ name: 'S', values: { W: 0.6 } }, { name: 'L', values: {} }],
    });
    expect(mx).toEqual([{ key: 'W', label: 'Width', kind: 'length', cells: [0.6, null] }]);
  });

  it('reads a cell: empty goes back to the default', () => {
    expect(sizeValue('', 'length', mm)).toBeNull();
    expect(sizeValue('600', 'length', mm)).toBe(0.6);
    expect(sizeValue('2,6', 'integer', mm)).toBe(3);
    expect(sizeValue('yes', 'bool', mm)).toBe(1);
    expect(sizeValue('x', 'number', mm)).toBe('bad');
  });
});
