/** Which tab of the Properties panel a module's section goes on (forum topic 296). */

import { describe, expect, it } from 'vitest';
import { initialPropsTab, propsTabOf, rememberPropsTab, type PropsTabMemory } from './propsTabs';

describe('propsTabOf', () => {
  it('puts a column\'s Structure section (its type, size and material) on Model (3D), the analysis on Data / Info', () => {
    // Report 241: the type of a column was only under Data / Info.
    expect(propsTabOf('structure')).toBe('model');
    // A plan region's cut height and range open with it (forum topic 635).
    expect(propsTabOf('planRegion')).toBe('model');
    expect(propsTabOf('structural')).toBe('data');
    expect(propsTabOf('analysis')).toBe('data');
    expect(propsTabOf('hatchOrigin')).toBe('view');
    expect(propsTabOf('phases')).toBe('plan');
  });
});

describe('the remembered Properties tab (forum topic 480)', () => {
  it('starts on each kind\'s default and then keeps the tab last chosen across selections', () => {
    const mem: PropsTabMemory = {};
    expect(initialPropsTab('IfcWall', mem)).toBe('model');
    expect(initialPropsTab('LapinView', mem)).toBe('view');
    rememberPropsTab('IfcWall', 'data', mem);
    expect(initialPropsTab('IfcDoor', mem)).toBe('data');
    expect(initialPropsTab('LapinView', mem)).toBe('view');
    rememberPropsTab('LapinView', 'model', mem);
    expect(initialPropsTab('LapinView', mem)).toBe('model');
    expect(initialPropsTab('IfcWall', mem)).toBe('data');
  });
});
