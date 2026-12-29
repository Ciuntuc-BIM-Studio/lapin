import { describe, expect, it } from 'vitest';
import { flagsJson, flagsOf, newWallFlags } from './layerFlags';

describe('a layer\'s category and extensions (topic #30)', () => {
  it('reads what the layer stores, nothing as its material\'s and off', () => {
    expect(flagsOf({ material: 'm', thickness: 0.02 })).toEqual({ category: null, down: false, up: false, wraps: false });
    expect(flagsOf({ material: 'm', thickness: 0.25, category: 'Finish', extendDown: true })).toEqual({ category: 'Finish', down: true, up: false, wraps: false });
  });

  it('sends only what is set, the extensions only for a wall', () => {
    expect(flagsJson({ category: null, down: false, up: false, wraps: false }, true)).toEqual({});
    expect(flagsJson({ category: 'Finish', down: true, up: true, wraps: true }, true)).toEqual({ category: 'Finish', extendDown: true, extendUp: true, wraps: true });
    expect(flagsJson({ category: 'Finish', down: true, up: true, wraps: true }, false)).toEqual({ category: 'Finish' });
  });

  it('reads and sends a wall layer\'s Wraps mark (GitHub #333)', () => {
    expect(flagsOf({ material: 'm', thickness: 0.01, wraps: true }).wraps).toBe(true);
    expect(flagsJson({ category: null, down: false, up: false, wraps: true }, true)).toEqual({ wraps: true });
  });

  it('gives a new wall type\'s core the way down onto the floor\'s structure', () => {
    expect(newWallFlags(true)).toEqual({ category: null, down: true, up: false, wraps: false });
    expect(newWallFlags(false).down).toBe(false);
  });
});
