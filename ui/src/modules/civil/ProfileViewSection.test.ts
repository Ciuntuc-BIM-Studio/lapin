import { describe, expect, it } from 'vitest';
import { parseStations } from './ProfileViewSection';

describe("a profile drawing's stations typed in Properties", () => {
  it('reads numbers separated by spaces or semicolons, a comma as the decimal mark', () => {
    expect(parseStations('5; 12,5 40')).toEqual([5, 12.5, 40]);
    expect(parseStations('  ')).toEqual([]);
    expect(parseStations('8; x; -3')).toEqual([8]);
  });
});
