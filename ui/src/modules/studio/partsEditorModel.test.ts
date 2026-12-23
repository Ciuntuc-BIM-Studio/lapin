import { describe, expect, it } from 'vitest';
import {
  addBodyArgs, allFree, angleInput, axisChoices, blankBodyForm, blankFreeForm, bodyProblem, browserOf, fieldInput, formFromBody, freeArgs, freeBodies, freeEditOf, freeSizeArgs, freeSizeName, freeSizeText, freeSizes, freeUpdateArgs, moreHolds, plainInput, normalOffset, offsetArg, ownSketches, partOriginZ,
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

  it('keeps an axis or loft profiles written in the definition untouched', () => {
    const axis = { at: [0, 0], dir: [0, 'H'] };
    const revolve = { name: 'Turn', op: 'revolve' as const, mode: 'new' as const, angle: 360, axis };
    const rf = formFromBody(revolve, 's1', m);
    expect(rf.axis).toBe('');
    expect(updateBodyArgs('p', revolve, rf, mm)).toBeNull();
    expect(updateBodyArgs('p', revolve, { ...rf, axis: 'u' }, mm)).toEqual({ args: { partId: 'p', name: 'Turn', axis: 'u' } });
    const inline = { points: [[0, 0], [1, 0], [1, 1]], offset: [0, 0, 1] };
    const loft = { name: 'Loft', op: 'loft' as const, mode: 'new' as const, profiles: ['s2', inline, 's3'] };
    const lf = formFromBody(loft, 's1', m);
    expect(lf.profiles).toEqual(['s2', 's3']);
    expect(updateBodyArgs('p', loft, lf, mm)).toBeNull();
    expect(updateBodyArgs('p', loft, { ...lf, profiles: ['s2'] }, mm)).toEqual({ args: { partId: 'p', name: 'Loft', profiles: ['s2', inline] } });
    expect(updateBodyArgs('p', { ...loft, profiles: [inline] }, { ...formFromBody({ ...loft, profiles: [inline] }, 's1', m) }, mm)).toBeNull();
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

describe('the special shapes of a body', () => {
  const sketches = [sk('s1'), sk('s2'), sk('s3')];
  const form = (op: BodyForm['op'], over: Partial<BodyForm> = {}): BodyForm => ({ ...blankBodyForm(op, sketches), ...over });

  it('sends a taper and a twist for an extrusion only when typed', () => {
    expect(addBodyArgs('p', form('extrude', { depth: '1', taper: '5', twist: '=A' }), sketches, mm)).toMatchObject({ args: { op: 'extrude', depth: 1 / 1000, taper: 5, twist: 'A' } });
    const plain = addBodyArgs('p', form('extrude', { depth: '1' }), sketches, mm);
    expect('args' in plain && ['taper', 'twist'].some((k) => k in plain.args)).toBe(false);
    expect(bodyProblem(form('extrude', { depth: '1', taper: 'x' }), sketches, mm)).toMatch(/degrees/);
  });

  it('sends an extrusion\'s size at the end, twist centre and steps (decisions 4348-4350), and reads them back', () => {
    const r = addBodyArgs('p', form('extrude', { depth: '1', twist: '360', scaleEnd: '0,5', aboutU: '0', aboutV: '=W/2', twistSteps: '72' }), sketches, mm);
    expect(r).toMatchObject({ args: { twist: 360, scaleEnd: 0.5, twistAbout: [0, 'W/2'], twistSteps: 72 } });
    const plain = addBodyArgs('p', form('extrude', { depth: '1', twist: '90' }), sketches, mm);
    expect('args' in plain && ['scaleEnd', 'twistAbout', 'twistSteps'].some((k) => k in plain.args)).toBe(false);
    expect(bodyProblem(form('extrude', { depth: '1', aboutU: '100' }), sketches, mm)).toMatch(/u and v/);
    expect(moreHolds(form('extrude', { aboutU: '0', aboutV: '0' }))).toBe(true);
    const f = formFromBody({ name: 'Ramp', op: 'extrude', depth: 1, twist: 90, twistAbout: [0, 'W/2'], twistSteps: 12 }, 's1', m);
    expect(f).toMatchObject({ aboutU: '0 mm', aboutV: '=W/2', twistSteps: '12' });
  });

  it('sweeps through points in space, values or formulas, corners rounded or one smooth curve', () => {
    const points = [['0', '0', '0'], ['0', '0', '=H'], ['=W', '0', '=H']];
    expect(addBodyArgs('p', form('sweep', { pathKind: 'points', points, radius: '100' }), sketches, mm)).toMatchObject({
      args: { op: 'sweep', path: { points: [[0, 0, 0], [0, 0, 'H'], ['W', 0, 'H']], radius: 0.1 } },
    });
    const smooth = addBodyArgs('p', form('sweep', { pathKind: 'points', points, radius: '100', pathSmooth: true }), sketches, mm);
    expect(smooth).toMatchObject({ args: { path: { smooth: true } } });
    expect('args' in smooth && 'radius' in (smooth.args.path as object)).toBe(false);
    expect(bodyProblem(form('sweep', { pathKind: 'points', points: [['0', '0', '0']] }), sketches, mm)).toMatch(/two points/);
    expect(bodyProblem(form('sweep', { pathKind: 'points', points: [['0', '0', '0'], ['0', '', '1']] }), sketches, mm)).toMatch(/X, Y and Z/);
  });

  it('carries a sketch path on through other sketches', () => {
    expect(addBodyArgs('p', form('sweep', { pathSketch: 's2', pathMore: ['s3'] }), sketches, mm)).toMatchObject({ args: { path: { sketch: 's2', more: ['s3'] } } });
  });

  it('sends the sweep\'s twist, end size, rise and turns, a spiral being a circle that rises', () => {
    const r = addBodyArgs('p', form('sweep', { pathSketch: 's2', twist: '90', scaleEnd: '0,5', rise: '=H', turns: '3' }), sketches, mm);
    expect(r).toMatchObject({ args: { twist: 90, scaleEnd: 0.5, rise: 'H', turns: 3 } });
    expect(plainInput('=K')).toBe('K');
    expect(plainInput('x')).toBeNull();
    expect(bodyProblem(form('sweep', { pathSketch: 's2', turns: 'abc' }), sketches, mm)).toMatch(/turns/);
  });

  it('lofts smoothly', () => {
    expect(addBodyArgs('p', form('loft', { profiles: ['s2', 's3'], smooth: true }), sketches, mm)).toMatchObject({ args: { smooth: true } });
    const straight = addBodyArgs('p', form('loft', { profiles: ['s2'] }), sketches, mm);
    expect('args' in straight && 'smooth' in straight.args).toBe(false);
    expect('args' in straight && 'match' in straight.args).toBe(false);
  });

  it('lofts corner to corner, by length or as the profiles allow', () => {
    expect(addBodyArgs('p', form('loft', { profiles: ['s2'], match: 'index' }), sketches, mm)).toMatchObject({ args: { match: 'index' } });
    expect(addBodyArgs('p', form('loft', { profiles: ['s2'], match: 'length' }), sketches, mm)).toMatchObject({ args: { match: 'length' } });
    const auto = addBodyArgs('p', form('loft', { profiles: ['s2'], match: 'auto' }), sketches, mm);
    expect('args' in auto && 'match' in auto.args).toBe(false);
    const body = { name: 'L', op: 'loft' as const, profiles: ['s2'], match: 'index' as const };
    const f = formFromBody(body, 's1', m);
    expect(f.match).toBe('index');
    expect(updateBodyArgs('p', body, f, mm)).toBeNull();
    expect(updateBodyArgs('p', body, { ...f, match: 'auto' }, mm)).toMatchObject({ args: { match: null } });
    expect(updateBodyArgs('p', body, { ...f, match: 'length' }, mm)).toMatchObject({ args: { match: 'length' } });
    // An older project's loft, written by length when it opened (decision 4354), stays so.
    const old = { name: 'L', op: 'loft' as const, profiles: ['s2'], match: 'length' as const };
    expect(formFromBody(old, 's1', m).match).toBe('length');
    expect(updateBodyArgs('p', old, formFromBody(old, 's1', m), mm)).toBeNull();
    expect(formFromBody({ name: 'L', op: 'loft' as const, profiles: ['s2'] }, 's1', m).match).toBe('auto');
  });

  it('opens "More" by itself when a body has any of it', () => {
    expect(moreHolds(form('extrude'))).toBe(false);
    expect(moreHolds(form('extrude', { taper: '5' }))).toBe(true);
    expect(moreHolds(form('sweep', { turns: '2' }))).toBe(true);
    expect(moreHolds(form('loft', { smooth: true }))).toBe(false);
  });

  it('reads a body with these fields back, sends only what changed and null for what was cleared', () => {
    const body = { name: 'Rail', op: 'sweep' as const, path: { sketch: 's2', more: ['s3'] }, twist: 90, rise: 'H', turns: 3, holes: 'auto' };
    const f = formFromBody(body, 's1', m);
    expect(f).toMatchObject({ pathKind: 'sketch', pathMore: ['s3'], twist: '90', rise: '=H', turns: '3' });
    expect(updateBodyArgs('p', body, f, mm)).toBeNull();
    expect(updateBodyArgs('p', body, { ...f, twist: '', turns: '=N' }, mm)).toEqual({ args: { partId: 'p', name: 'Rail', twist: null, turns: 'N' } });
    const space = { name: 'Rail', op: 'sweep' as const, path: { points: [[0, 0, 0], [0, 0, 'H']], smooth: true }, holes: 'auto' };
    const g = formFromBody(space, 's1', m);
    expect(g).toMatchObject({ pathKind: 'points', pathSmooth: true, points: [['0 mm', '0 mm', '0 mm'], ['0 mm', '0 mm', '=H']] });
    expect(updateBodyArgs('p', space, g, mm)).toBeNull();
    expect(updateBodyArgs('p', space, { ...g, pathSmooth: false, radius: '50' }, mm)).toMatchObject({ args: { path: { points: [[0, 0, 0], [0, 0, 'H']], radius: 0.05 } } });
  });
});

describe('free-form bodies', () => {
  const params = [{ key: 'W', kind: 'length' as const }, { key: 'D', kind: 'number' as const }, { key: 'H', kind: 'length' as const }];

  it('follows the parameters W, H of a length, and not the others', () => {
    expect(blankFreeForm(params, [])).toMatchObject({ start: 'box', width: '=W', depth: '', height: '=H' });
    expect(freeSizes('plane', params).height).toBe('');
    expect(freeSizes('solid', params)).toEqual({ width: '', depth: '', height: '' });
  });

  it('sends the start, the sizes as numbers or formulas, and how it joins', () => {
    const f = { ...blankFreeForm(params, []), depth: '300', mode: 'cut' as const, of: 'Base', material: ' Oak ' };
    expect(freeArgs('p', f, mm)).toEqual({ args: { partId: 'p', shape: 'box', width: 'W', depth: 0.3, height: 'H', mode: 'cut', of: 'Base', material: 'Oak' } });
    expect(freeArgs('p', { ...f, start: 'plane', thickness: '20', mode: 'new' }, mm)).toMatchObject({ args: { shape: 'plane', thickness: 0.02 } });
    expect('args' in freeArgs('p', { ...f, start: 'plane', mode: 'new' }, mm)! && 'height' in (freeArgs('p', { ...f, start: 'plane', mode: 'new' }, mm) as { args: object }).args).toBe(false);
  });

  it('starts from a SubD solid of the model, or asks for one', () => {
    const f = { ...blankFreeForm(params, [{ id: 'solid1' }]), ...freeSizes('solid', params), start: 'solid' as const };
    expect(freeArgs('p', f, mm)).toEqual({ args: { partId: 'p', sourceId: 'solid1', mode: 'new' } });
    expect(freeArgs('p', { ...f, sourceId: '' }, mm)).toHaveProperty('problem');
  });

  it('knows the free-form bodies of a tree', () => {
    const t = tree({ steps: [{ index: 0, kind: 'extrude', label: 'Base', sketch: 's1', body: { name: 'Base', op: 'extrude' } }, { index: 1, kind: 'subd', label: 'Blob', body: { name: 'Blob', op: 'subd' } }] });
    expect(freeBodies(t)).toEqual(['Blob']);
    expect(allFree(t)).toBe(false);
    expect(allFree(tree({ steps: [t.steps[1]!] }))).toBe(true);
    expect(allFree(tree())).toBe(false);
  });

  it('shows a size as the formula it follows, else as it is now', () => {
    expect(freeSizeText([1, 2, 3], [{ by: 'W' }, null, null], 0, m)).toBe('=W');
    expect(freeSizeText([1, 2, 3], [{ by: 'W' }, null, null], 1, m)).toBe('2000 mm');
  });

  it('sends the sizes that changed: a value, a formula, null to let go of one', () => {
    expect(freeSizeArgs('p', 'B', ['=W', '2000 mm', '3000 mm'], ['=W', '2000 mm', '3000 mm'], mm)).toBeNull();
    expect(freeSizeArgs('p', 'B', ['=W', '2000 mm', '3000 mm'], ['', '=D', '4000'], mm)).toEqual({ args: { id: 'p', body: 'B', width: null, depth: 'D', height: 4 } });
    expect(freeSizeArgs('p', 'B', ['1 m', '1 m', '1 m'], ['', '1 m', '1 m'], mm)).toBeNull();
    expect(freeSizeArgs('p', 'B', ['1 m', '1 m', '1 m'], ['0', '1 m', '1 m'], mm)).toHaveProperty('problem');
  });

  it('sends a body\'s own fields that changed', () => {
    const body = { name: 'Blob', op: 'subd' as const, mode: 'new' as const, thickness: 0.02, offset: [0, 0, 0.1] };
    const was = freeEditOf(body, 'Blob', m);
    expect(freeUpdateArgs('p', body, was, { ...was }, mm)).toBeNull();
    expect(freeUpdateArgs('p', body, was, { ...was, thickness: '=T', mode: 'join', offset: ['0 mm', '0 mm', '=H'] }, mm)).toEqual({
      args: { partId: 'p', name: 'Blob', mode: 'join', of: null, thickness: 'T', offset: [0, 0, 'H'] },
    });
    expect(freeUpdateArgs('p', body, was, { ...was, thickness: '' }, mm)).toMatchObject({ args: { thickness: null } });
  });
});
