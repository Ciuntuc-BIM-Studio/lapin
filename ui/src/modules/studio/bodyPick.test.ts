import { describe, expect, it } from 'vitest';
import { bodyId, bodyKeyOf, bodyNameOfKey, isBodyKey, pickBodySelection, selectedBodyKey } from './bodyPick';

describe('picking one body of a part in 3D (in-app idea #327)', () => {
  it('knows a body\'s key, its name and its selection id', () => {
    expect(isBodyKey('part:Leg')).toBe(true);
    expect(isBodyKey('cutter:Hole')).toBe(true);
    expect(isBodyKey('driving:Top')).toBe(true);
    expect(isBodyKey('part:')).toBe(false);
    expect(isBodyKey('railing:1')).toBe(false);
    expect(isBodyKey(undefined)).toBe(false);
    expect(bodyNameOfKey('part:Body 1')).toBe('Body 1');
    expect(bodyId('p1', 'part:Leg')).toBe('p1#part:Leg');
  });

  it('names a body\'s mesh key by its mode', () => {
    expect(bodyKeyOf(undefined, 'Leg')).toBe('part:Leg');
    expect(bodyKeyOf('join', 'Leg')).toBe('part:Leg');
    expect(bodyKeyOf('cutter', 'Hole')).toBe('cutter:Hole');
    expect(bodyKeyOf('driving', 'Top')).toBe('driving:Top');
  });

  it('finds the body selected on its part', () => {
    expect(selectedBodyKey(['p1#part:Leg'], 'p1')).toBe('part:Leg');
    expect(selectedBodyKey(['p2#part:Leg'], 'p1')).toBeNull();
    expect(selectedBodyKey(['p1'], 'p1')).toBeNull();
    expect(selectedBodyKey(['p1#part:Leg'], null)).toBeNull();
  });

  it('selects the body clicked, and the part again on a second click', () => {
    expect(pickBodySelection('p1', 'p1', 'part:Leg', ['p1'])).toEqual(['p1#part:Leg']);
    expect(pickBodySelection('p1', 'p1', 'part:Top', ['p1#part:Leg'])).toEqual(['p1#part:Top']);
    expect(pickBodySelection('p1', 'p1', 'part:Top', ['p1#part:Top'])).toEqual(['p1']);
  });

  it('leaves every other click to the ordinary pick', () => {
    expect(pickBodySelection(null, 'p1', 'part:Leg', [])).toBeNull();
    expect(pickBodySelection('p1', 'wall', 'part:Leg', [])).toBeNull();
    expect(pickBodySelection('p1', 'p1', undefined, [])).toBeNull();
    expect(pickBodySelection('p1', null, 'part:Leg', [])).toBeNull();
    expect(pickBodySelection('p1', 'p1', 'railing:2', [])).toBeNull();
  });
});
