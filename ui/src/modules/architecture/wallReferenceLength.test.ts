import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { lengthRows, referenceLengthField, shownArcRise, type ReferenceLength } from './wallReferenceLength';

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

describe('one Length and the arc rise on the reference line (GitHub #233)', () => {
  it('Length is the reference line\'s for a wall that keeps one, its axis then said apart, read only', () => {
    expect(lengthRows(wall({}), null)).toEqual({ length: 'axis', axisRow: false });
    expect(lengthRows(wall({ referenceLine: { kind: 'exteriorFace' } }), null)).toEqual({ length: 'axis', axisRow: false });
    expect(lengthRows(wall({ referenceLine: { kind: 'exteriorFace' } }), along)).toEqual({ length: 'reference', axisRow: true });
  });

  it('the arc rise is the reference arc\'s for a wall that keeps a reference line, else its axis\'s', () => {
    expect(shownArcRise(wall({ arc: 3.225 }))).toBe(3.225);
    expect(shownArcRise(wall({}))).toBe(0);
    const kept = { referenceLine: { kind: 'exteriorFace' }, arc: 3.225, referenceAxis: { start: [0, 0], end: [6, 0], arc: 3, left: -0.225 } };
    expect(shownArcRise(wall(kept))).toBe(3);
    expect(shownArcRise(wall({ ...kept, arc: undefined, referenceAxis: { start: [0, 0], end: [6, 0], left: -0.225 } }))).toBe(0);
  });
});
