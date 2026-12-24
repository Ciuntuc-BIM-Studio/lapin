import { describe, expect, it } from 'vitest';
import { classWords, humanizeError } from './humanizeError';

const nodes = new Map([['2O2Fr$t4X7Zf8NOew3FNr2', { name: 'Brick 285', type: 'IfcWall' }]]);

describe('humanizeError (audit P16a)', () => {
  it('puts the name where a known id stood and the class in words', () => {
    const r = humanizeError('The wall 2O2Fr$t4X7Zf8NOew3FNr2 cannot join an IfcBuildingStorey.', nodes);
    expect(r.text).toBe('The wall “Brick 285” cannot join an building storey.');
    expect(r.details).toBe('The wall 2O2Fr$t4X7Zf8NOew3FNr2 cannot join an IfcBuildingStorey.');
  });
  it('says an unknown id is not in the model any more, class and id together', () => {
    expect(humanizeError('There is no IfcBuildingStorey 0Trw1b4$5Cq9lKq2u0mPaA.', nodes).text).toBe('There is no building storey that is not in the model any more.');
    expect(humanizeError('There is no 0Trw1b4$5Cq9lKq2u0mPaA.', nodes).text).toBe('There is no such element.');
  });
  it('leaves plain messages alone, and a long word is not an id', () => {
    const r = humanizeError('Type a length of more than nothing, internationalizations.', nodes);
    expect(r).toEqual({ text: 'Type a length of more than nothing, internationalizations.', details: null });
  });
  it('spells classes', () => {
    expect(classWords('IfcBuildingStorey')).toBe('building storey');
    expect(classWords('IfcWallStandardCase')).toBe('wall standard case');
    expect(classWords('IfcMEPSegment')).toBe('mep segment');
  });
});
