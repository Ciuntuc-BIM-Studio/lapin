import { describe, expect, it } from 'vitest';
import { SURFACES_3D, surfacesForStyle, surfacesOf } from './view3dSurfaces';

describe('a 3D view on a sheet in colour (in-app question #236, decision 1197)', () => {
  it('offers lines, material colours and shaded colours, lines when the view says none', () => {
    expect(SURFACES_3D.map(([k]) => k)).toEqual(['lines', 'colours', 'shaded']);
    expect(surfacesOf(undefined)).toBe('lines');
    expect(surfacesOf({ surfaces: 'colours' })).toBe('colours');
    expect(surfacesOf({ surfaces: 'rainbow' })).toBe('lines');
  });

  it('saves a view from the 3D as it is shown: shaded in colour, X-ray and wireframe as lines', () => {
    expect(surfacesForStyle('shaded')).toBe('shaded');
    expect(surfacesForStyle('edges')).toBe('shaded');
    expect(surfacesForStyle('xray')).toBe('lines');
    expect(surfacesForStyle('wireframe')).toBe('lines');
  });
});
