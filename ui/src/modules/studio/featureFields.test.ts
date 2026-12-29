import { describe, expect, it } from 'vitest';
import { featureFieldKeys } from './FeatureCard';
import type { NodeDto } from '../../engine/protocol';

const solid = (operation: string, props: Record<string, unknown> = {}) => ({ id: 's', type: 'IfcBuildingElementProxy', name: 'Solid', props: { operation, ...props } } as unknown as NodeDto);

describe('a Studio solid\'s fields', () => {
  it('show its material whatever made it (forum topic 259)', () => {
    for (const op of ['extrude', 'sweep', 'revolve', 'loft', 'primitive', 'subd', 'prism']) expect(featureFieldKeys(solid(op, { shape: 'box' }))).toContain('material');
  });
  it('still keep each operation\'s own', () => {
    expect(featureFieldKeys(solid('extrude'))).toEqual(['depth', 'offset', 'symmetric', 'taper', 'twist', 'scaleEnd', 'material', 'cutPriority', 'exportAs']);
    expect(featureFieldKeys(solid('loft'))).toEqual(['offset', 'smooth', 'match', 'material', 'cutPriority', 'exportAs']);
  });
  it('show a Follow Me profile\'s place on its path, turn, mirror and move once it was put there (forum topic 613)', () => {
    expect(featureFieldKeys(solid('followMe'))).toEqual(['upright', 'material', 'cutPriority', 'exportAs']);
    expect(featureFieldKeys(solid('followMe', { profileAt: 'slid' }))).toEqual(['upright', 'profileAt', 'profileTurn', 'profileMirror', 'profileShiftX', 'profileShiftY', 'material', 'cutPriority', 'exportAs']);
    expect(featureFieldKeys(solid('followMe', { libraryProfile: { name: 'IPE 200' } }))).toEqual(['upright', 'profileTurn', 'profileMirror', 'profileShiftX', 'profileShiftY', 'material', 'cutPriority', 'exportAs']);
  });
});
