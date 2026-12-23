import { describe, expect, it } from 'vitest';
import { MODE_KEYWORDS, bodySelection, edgeSweepArgs, modePrompt, partBooleanArgs, placeArgs, selectedBodies, sketchKeywords, sketchList, sketchWord, solidPlace } from './solidPlace';

describe('the place decides what a 3D command makes (decision 3803)', () => {
  it('is the model with no part edited, the part (and its open sketch) in the Parts editor', () => {
    expect(solidPlace(null, 'v1')).toEqual({ kind: 'model' });
    expect(solidPlace('p1', null)).toEqual({ kind: 'part', partId: 'p1', boardViewId: null });
    expect(solidPlace('p1', 'v9')).toEqual({ kind: 'part', partId: 'p1', boardViewId: 'v9' });
  });

  it('sends the model its arguments as they are', () => {
    const base = { profileId: 'd1', depth: 0.4, class: 'SLAB', cut: ['w1'] };
    expect(placeArgs({ kind: 'model' }, base, { mode: 'cut' })).toBe(base);
  });

  it('sends the part the same arguments with its mode, never the model\'s class or cut', () => {
    const part = solidPlace('p1', 'v9');
    expect(placeArgs(part, { profileId: 'd1', depth: 0.4, class: 'SLAB', cut: ['w1'] }, { mode: 'new' })).toEqual({ profileId: 'd1', depth: 0.4 });
    expect(placeArgs(part, { profileId: 'd1', depth: 0.4 }, { mode: 'intersect' })).toEqual({ profileId: 'd1', depth: 0.4, mode: 'intersect' });
    // With no sketch open, the part and its sketch named instead of a profile.
    expect(placeArgs(solidPlace('p1', null), { profileId: undefined, angle: 360, axis: 'v' }, { mode: 'join', sketchId: 's2' }))
      .toEqual({ angle: 360, axis: 'v', mode: 'join', partId: 'p1', sketchId: 's2' });
  });

  it('has New, Join, Cut and Intersect as keywords, the prompt naming the one on', () => {
    expect(MODE_KEYWORDS).toEqual({ NEW: 'new', J: 'join', CUT: 'cut', INT: 'intersect' });
    expect(modePrompt('cut')).toBe('New/Join/Cut/INTersect: Cut');
  });

  it('names the part\'s sketches by keywords made of their ids, a mode word or a clash keeping the first', () => {
    expect(sketchWord('s2')).toBe('S2');
    expect(sketchWord('base')).toBe('BASE');
    expect(sketchWord('front-1')).toBe('FRONT1');
    const sketches = [{ id: 'base', name: 'Base' }, { id: 's1', name: 'Front' }, { id: 'S1' }, { id: 'cut' }];
    const words = sketchKeywords(sketches, ['base']);
    expect(words).toEqual({ S1: 's1' });
    expect(sketchList(sketches, words)).toBe('S1: Front');
    expect(sketchKeywords(sketches)).toEqual({ BASE: 'base', S1: 's1' });
  });
});

describe('SWEEP along edges of another element', () => {
  it('is live by default and a copy with Copy, each edge its element, point and normal', () => {
    const e = { id: 'slab', point: { x: 3, y: 0.01, z: 0 }, normal: { x: 0, y: 0, z: 1 } };
    expect(edgeSweepArgs('d1', [e], false)).toEqual({ profileId: 'd1', pathRef: [{ id: 'slab', point: [3, 0.01, 0], normal: [0, 0, 1] }] });
    expect(edgeSweepArgs('d1', [e, { ...e, point: { x: 5.99, y: 2, z: 0 } }], true)).toEqual({
      profileId: 'd1', pathRef: [{ id: 'slab', point: [3, 0.01, 0], normal: [0, 0, 1] }, { id: 'slab', point: [5.99, 2, 0], normal: [0, 0, 1] }], copy: true,
    });
  });

  it('puts a library profile, or a drafted one turned, mirrored and moved, on the edges (forum topic 613)', () => {
    const e = { id: 'slab', point: { x: 3, y: 0.01, z: 0 }, normal: { x: 0, y: 0, z: 1 } };
    expect(edgeSweepArgs(null, [e], false, { library: { section: 'IPE 200' }, at: 'slid', turn: 90 })).toEqual({
      profile: { section: 'IPE 200' }, pathRef: [{ id: 'slab', point: [3, 0.01, 0], normal: [0, 0, 1] }], profileTurn: 90,
    });
    expect(edgeSweepArgs('d1', [e], false, { at: 'square', mirror: true, across: 0.05, up: -0.02 })).toEqual({
      profileId: 'd1', pathRef: [{ id: 'slab', point: [3, 0.01, 0], normal: [0, 0, 1] }], profileAt: 'square', profileMirror: true, profileShiftX: 0.05, profileShiftY: -0.02,
    });
  });
});

describe('the boolean words on the bodies of the part edited', () => {
  const names = ['Base', 'Body 2', 'Body 3'];
  it('takes the bodies selected, the first the target', () => {
    const sel = ['p1', bodySelection('p1', 'Body 2'), bodySelection('p1', 'Body 3'), bodySelection('p2', 'Base')];
    expect(selectedBodies(sel, 'p1')).toEqual(['Body 2', 'Body 3']);
    expect(partBooleanArgs('p1', ['Body 2', 'Body 3'], names, 'subtract')).toEqual({ target: 'p1#part:Body 2', tools: ['p1#part:Body 3'], op: 'subtract' });
  });
  it('combines one body with the one before it, and none before the first', () => {
    expect(partBooleanArgs('p1', ['Body 3'], names, 'union')).toEqual({ target: 'p1#part:Body 2', tools: ['p1#part:Body 3'], op: 'union' });
    expect(partBooleanArgs('p1', ['base'], names, 'intersect')).toBeNull();
    expect(partBooleanArgs('p1', [], names, 'intersect')).toBeNull();
  });
});
