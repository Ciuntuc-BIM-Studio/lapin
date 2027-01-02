import { describe, expect, it } from 'vitest';
import { BAND_COLOUR, bandBySource, bandColour, bandTotals, groupByBand, ratioText, whyParts, type OptimisationDto, type OptimisationMemberDto } from './optimisation';

const row = (sourceId: string, band: string, extra: Partial<OptimisationMemberDto> = {}): OptimisationMemberDto => ({
  id: `${sourceId}#1`, sourceId, name: sourceId, material: 'steel', kind: 'beam', storeyId: 's1', band, utilisation: 0.5,
  reason: 'low', why: 'Bending at η 0.50, under 0.60: a lighter section could carry it.', locked: false, limits: { low: 0.6, high: 0.95 }, ...extra,
});

describe('the optimisation bands', () => {
  it('colours each band as the plan says, grey for what is not classed', () => {
    expect(bandColour('undersized')).toBe(BAND_COLOUR.undersized);
    expect(bandColour('oversized')).toBe('#2f6fd6');
    expect(bandColour('something new')).toBe(BAND_COLOUR.unverified);
    expect(bandColour(null)).toBe(BAND_COLOUR.unverified);
  });

  it('groups the rows by band, undersized first, empty bands left out, filtered by material and storey', () => {
    const rows = [row('a', 'oversized'), row('b', 'undersized'), row('c', 'economic', { material: 'concrete' }), row('d', 'undersized', { storeyId: 's2' }), row('e', 'odd')];
    expect(groupByBand(rows).map((g) => [g.band, g.rows.map((r) => r.sourceId)])).toEqual([
      ['undersized', ['b', 'd']], ['economic', ['c']], ['oversized', ['a']], ['unverified', ['e']],
    ]);
    expect(groupByBand(rows, 'steel', 's1').map((g) => g.band)).toEqual(['undersized', 'oversized', 'unverified']);
    expect(bandTotals(rows)).toEqual({ count: 5, undersized: 2, tight: 0, economic: 1, oversized: 1, unverified: 1 });
  });

  it('maps each element to its band for the colours', () => {
    const o = { members: [row('a', 'tight'), row('b', 'nonsense')] } as unknown as OptimisationDto;
    expect([...bandBySource(o)]).toEqual([['a', 'tight'], ['b', 'unverified']]);
  });

  it('writes the ratio against its band in per cent', () => {
    expect(ratioText({ value: 0.1334, min: 0.8, max: 1.5, minimum: true })).toBe('0.13 % (0.8–1.5 %)');
    expect(ratioText({ value: 0.42, minimum: false })).toBe('0.42 %');
    expect(ratioText(null)).toBe('');
  });

  it('says why as a fixed phrase and its numbers apart, the engine\'s words for a reason it does not know', () => {
    expect(whyParts(row('a', 'oversized'))).toEqual({ phrase: 'Under the oversized limit: a lighter section could carry it', detail: 'η 0.50 · 0.60–0.95' });
    expect(whyParts(row('a', 'oversized', { reason: 'minimumSteel', ratio: { value: 0.1334, min: 0.8, max: 1.5, minimum: true } })))
      .toEqual({ phrase: 'The minimum reinforcement governs: larger than its forces need', detail: 'ρ 0.13 % (0.8–1.5 %)' });
    expect(whyParts(row('a', 'economic', { reason: 'governedOther', utilisation: 0.85, ratio: { value: 0.13, minimum: true } })).detail).toBe('η 0.85 · ρ 0.13 %');
    expect(whyParts(row('a', 'unverified', { reason: 'unverified' }))).toEqual({ phrase: 'Its governing check is not verified', detail: '' });
    expect(whyParts(row('a', 'tight', { reason: 'brandNew', why: 'Something new.' }))).toEqual({ phrase: '', detail: 'Something new.' });
  });
});
