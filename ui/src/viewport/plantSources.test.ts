import { describe, expect, it } from 'vitest';
import { addPlantSource, plantSourceOf } from './plantSources';
import { isPlanting } from './vegetation3d';

describe('the sources of the realistic view\'s plants', () => {
  it('are the plantings, plus what an extension adds and takes out again', () => {
    expect(plantSourceOf('LapinPlanting')?.query).toBe('civil.plantInstances');
    expect(isPlanting('LapinGardenBed')).toBe(false);
    const off = addPlantSource({ classes: ['LapinGardenBed'], query: 'garden.plantInstances', keepParts: (p) => p === 'soil' });
    expect(isPlanting('LapinGardenBed')).toBe(true);
    expect(plantSourceOf('LapinGardenBed')?.keepParts?.('soil')).toBe(true);
    expect(plantSourceOf('LapinGardenBed')?.keepParts?.('crop:0')).toBe(false);
    off();
    expect(isPlanting('LapinGardenBed')).toBe(false);
    expect(isPlanting(undefined)).toBe(false);
  });

  it('refuses a class another source has, and a source without classes or a query', () => {
    expect(() => addPlantSource({ classes: ['LapinPlanting'], query: 'x.plants' })).toThrow(/another source/);
    expect(() => addPlantSource({ classes: [], query: 'x.plants' })).toThrow();
    expect(() => addPlantSource({ classes: ['X'], query: 'plants' })).toThrow();
  });
});
