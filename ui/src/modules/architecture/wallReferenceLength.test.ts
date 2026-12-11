import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { referenceLengthField, type ReferenceLength } from './wallReferenceLength';

const wall = (props: Record<string, unknown>, editable = true): NodeDto =>
  ({ id: 'w', type: 'IfcWall', name: 'Wall', editable, props: { start: [0, 0.225], end: [9.775, 0.225], ...props } }) as unknown as NodeDto;
const along: ReferenceLength = { length: 10, axis: 9.775, kind: 'exteriorFace', arc: false };

describe('a wall\'s length along its reference line in Properties (GitHub #207)', () => {
  it('shows beside Length only for a wall that keeps a reference line other than its core\'s centre', () => {
    expect(referenceLengthField(wall({}), along)).toBe('none');
    expect(referenceLengthField(wall({ referenceLine: { kind: 'coreCentre' } }), along)).toBe('none');
    expect(referenceLengthField(wall({ referenceLine: { kind: 'exteriorFace' } }), null)).toBe('none');
    expect(referenceLengthField(wall({ referenceLine: { kind: 'exteriorFace' } }), along)).toBe('edit');
  });

  it('is read only on a curved wall (its grips change it) and on one that cannot be edited', () => {
    expect(referenceLengthField(wall({ referenceLine: { kind: 'exteriorFace' }, arc: 0.5 }), { ...along, arc: true })).toBe('read');
    expect(referenceLengthField(wall({ referenceLine: { kind: 'interiorFace' } }, false), along)).toBe('read');
  });
});
