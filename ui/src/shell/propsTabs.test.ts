/** Which tab of the Properties panel a module's section goes on (forum topic 296). */

import { describe, expect, it } from 'vitest';
import { propsTabOf } from './propsTabs';

describe('propsTabOf', () => {
  it('puts a column\'s Structure section (its type, size and material) on Model (3D), the analysis on Data / Info', () => {
    // Report 241: the type of a column was only under Data / Info.
    expect(propsTabOf('structure')).toBe('model');
    expect(propsTabOf('structural')).toBe('data');
    expect(propsTabOf('analysis')).toBe('data');
    expect(propsTabOf('hatchOrigin')).toBe('view');
    expect(propsTabOf('phases')).toBe('plan');
  });
});
