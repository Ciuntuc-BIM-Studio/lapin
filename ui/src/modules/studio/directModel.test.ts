import { describe, expect, it } from 'vitest';
import { extrudeFaceArgs, extrudeRegionArgs, phaseChoices, rememberPhase, rememberedPhase } from './directModel';

/** Ctrl + Push/Pull and DME's new solids (in-app idea #297, decision 3220). */
describe('direct modelling: new solids', () => {
  const phases = [{ id: 'existing', name: 'Existing' }, { id: 'new-construction', name: 'New construction' }];

  it('offers no phase first, then the project\'s phases', () => {
    expect(phaseChoices(phases)).toEqual([{ value: '', label: 'No phase' }, { value: 'existing', label: 'Existing' }, { value: 'new-construction', label: 'New construction' }]);
    expect(phaseChoices(null)).toEqual([{ value: '', label: 'No phase' }]);
  });

  it('keeps the phase last chosen while the project still has it', () => {
    expect(rememberedPhase(phases)).toBe('');
    rememberPhase('existing');
    expect(rememberedPhase(phases)).toBe('existing');
    // Another project without it: none.
    expect(rememberedPhase([{ id: 'phase-1', name: 'Phase 1' }])).toBe('');
    rememberPhase(undefined);
    expect(rememberedPhase(phases)).toBe('');
  });

  it('asks studio.extrudeNew for the face picked, with a phase only when one is chosen', () => {
    const pick = { id: 'slab', point: [1, 2, 0.2], normal: [0, 0, 1] };
    expect(extrudeFaceArgs(pick, 0.3)).toEqual({ id: 'slab', point: [1, 2, 0.2], normal: [0, 0, 1], distance: 0.3 });
    expect(extrudeFaceArgs(pick, -0.1, 'new-construction')).toEqual({ id: 'slab', point: [1, 2, 0.2], normal: [0, 0, 1], distance: -0.1, phase: 'new-construction' });
  });

  it('asks for a closed region of outlines with its holes, its storey and a phase when chosen (decision 3221)', () => {
    const region = { outline: [[1, 0, 0], [4, 0, 0], [4, 2, 0], [1, 2, 0]], holes: [], normal: [0, 0, 1], viewId: 'plan:s1', storeyId: 's1', area: 6 };
    expect(extrudeRegionArgs(region, 0.3)).toEqual({ outline: region.outline, holes: [], normal: [0, 0, 1], distance: 0.3, storeyId: 's1' });
    expect(extrudeRegionArgs({ ...region, storeyId: null }, 0.3, 'existing')).toEqual({ outline: region.outline, holes: [], normal: [0, 0, 1], distance: 0.3, phase: 'existing' });
  });
});
