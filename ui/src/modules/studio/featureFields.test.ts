import { describe, expect, it } from 'vitest';
import { featureFieldKeys } from './FeatureCard';
import type { NodeDto } from '../../engine/protocol';

const solid = (operation: string, props: Record<string, unknown> = {}) => ({ id: 's', type: 'IfcBuildingElementProxy', name: 'Solid', props: { operation, ...props } } as unknown as NodeDto);

describe('a Studio solid\'s fields', () => {
  it('show its material whatever made it (forum topic 259)', () => {
    for (const op of ['extrude', 'sweep', 'revolve', 'loft', 'primitive', 'subd', 'prism']) expect(featureFieldKeys(solid(op, { shape: 'box' }))).toContain('material');
  });
  it('still keep each operation\'s own (an extrusion\'s twist and scale at the end since decision 4349)', () => {
    expect(featureFieldKeys(solid('extrude'))).toEqual(['depth', 'offset', 'symmetric', 'taper', 'twist', 'scaleEnd', 'material', 'cutPriority', 'exportAs']);
  });
});
