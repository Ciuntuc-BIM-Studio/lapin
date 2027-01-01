import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { BAND, bandOk, baseOf, canLieOver, overArgs, overFields, surveysOver, terrainsBut } from './surveyOver';

const terrain = (id: string, over?: string[]): NodeDto =>
  ({ id, type: 'IfcGeographicElement', name: `T ${id}`, props: { predefinedType: 'TERRAIN', ...(over ? { surveyOver: over } : {}) } } as unknown as NodeDto);

describe('a survey over an older terrain', () => {
  const [old, a, b] = [terrain('old'), terrain('a', ['old']), terrain('b', ['old', 'a', 'gone'])];
  const tree = { ...terrain('tree'), props: { predefinedType: 'VEGETATION' } } as unknown as NodeDto;

  it('is asked of the terrains alone, the oldest ground first, and on its own last', () => {
    expect(terrainsBut([b, tree, old], 'b').map((t) => t.id)).toEqual(['old']);
    const [over, band] = overFields([b, a, old]);
    expect(over!.value).toBe('old');
    expect(over!.choices!.map((c) => c.value)).toEqual(['old', 'a', 'b', '']);
    expect(over!.label).toBe('Wins over');
    expect(band!.show!({ over: '' })).toBe(false);
    expect(over!.label).toBe('Wins over');
    expect(band!.show!({ over: 'old' })).toBe(true);
  });

  it('goes to the import with its band, or not at all', () => {
    expect(overArgs({ over: '', band: 5 })).toEqual({});
    expect(overArgs({ over: 'old', band: 3 })).toEqual({ over: 'old', band: 3 });
    expect(bandOk({ over: 'old', band: BAND.min / 2 })).toBe(false);
    expect(bandOk({ over: '', band: 0 })).toBe(true);
  });

  it('shows the ground at the bottom, and who wins over whom', () => {
    expect(baseOf(b, [old, a])!.id).toBe('old');
    expect(baseOf(old, [a, b])).toBeUndefined();
    expect(surveysOver(old, [a, b]).map((t) => t.id)).toEqual(['a', 'b']);
    expect(canLieOver(a, [old, b]).map((t) => t.id)).toEqual(['old']);
  });
});
