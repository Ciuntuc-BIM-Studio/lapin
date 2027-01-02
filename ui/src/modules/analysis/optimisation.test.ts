import { describe, expect, it } from 'vitest';
import {
  costText, defaultTicked, effectiveChanges, formatSize, isEditable, itemsFor, massText, parseSize, profilesByFamily, tickedIds, totalsOver, undersizedIds, valueOf, withEdit, type CheckItemDto,
  BAND_COLOUR, bandBySource, bandColour, bandTotals, groupByBand, ratioText, whyParts, type OptimisationDto, type OptimisationMemberDto } from './optimisation';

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

const proposed = (id: string, band = 'undersized', extra: Partial<OptimisationMemberDto> = {}): OptimisationMemberDto => row(id, band, {
  id, current: { section: 'IPE 200', material: 'steel', grade: 'S235', family: 'IPE', set: 'steel', mass: 100, cost: 200 },
  proposal: { changes: [{ parameter: 'section', from: 'IPE 200', to: 'IPE 240' }, { parameter: 'material', from: 'S235', to: 'S355' }], utilisation: 0.8, estimate: 0.8, rechecked: true, band: 'economic', mass: 130, cost: 260, reason: 'passes', why: '' },
  ...extra,
});

describe('the proposals (O2)', () => {
  it('ticks the rows with a proposal by default, never a locked or a no-proposal row; the user\'s tick wins', () => {
    const rows = [proposed('a'), proposed('b', 'undersized', { locked: true }), proposed('c', 'undersized', { proposal: null, noProposal: { reason: 'nothingFound', why: 'x' } }), proposed('d', 'oversized')];
    expect(rows.map(defaultTicked)).toEqual([true, false, false, true]);
    expect([...tickedIds(rows, { d: false, c: true, b: true })].sort()).toEqual(['a', 'c']);
  });

  it('puts the edits over the proposal, and drops a parameter set back to its current value', () => {
    const m = proposed('a');
    expect(effectiveChanges(m)).toEqual([{ parameter: 'section', to: 'IPE 240' }, { parameter: 'material', to: 'S355' }]);
    expect(effectiveChanges(m, { section: 'HEB 200' })).toEqual([{ parameter: 'section', to: 'HEB 200' }, { parameter: 'material', to: 'S355' }]);
    expect(effectiveChanges(m, { section: 'IPE 200', material: 'S235' })).toEqual([]);
    expect(valueOf(m, 'section', { section: 'HEB 200' })).toBe('HEB 200');
  });

  it('records an edit equal to the proposal as no edit', () => {
    const m = proposed('a');
    expect(withEdit(m, undefined, 'section', 'HEB 200')).toEqual({ section: 'HEB 200' });
    expect(withEdit(m, { section: 'HEB 200' }, 'section', 'IPE 240')).toEqual({});
    const none = proposed('n', 'undersized', { proposal: null, noProposal: { reason: 'noLighter', why: 'x' } });
    expect(effectiveChanges(none)).toEqual([]);
    expect(effectiveChanges(none, withEdit(none, undefined, 'section', 'IPE 300'))).toEqual([{ parameter: 'section', to: 'IPE 300' }]);
    expect(isEditable(none)).toBe(true);
    expect(isEditable(proposed('l', 'undersized', { locked: true }))).toBe(false);
    expect(isEditable(proposed('c', 'undersized', { noProposal: { reason: 'notChecked', why: '' } }))).toBe(false);
  });

  it('sends the ticked rows with changes left, and every undersized row with a proposal for Apply all undersized', () => {
    const rows = [proposed('a'), proposed('b', 'oversized'), proposed('c', 'undersized', { proposal: null, noProposal: { reason: 'nothingFound', why: '' } }), proposed('d')];
    const edits = { d: { section: 'IPE 200', material: 'S235' } };
    expect(itemsFor(rows, tickedIds(rows, {}), edits).map((i) => i.id)).toEqual(['a', 'b']);
    expect(itemsFor(rows, new Set(['b']), {})).toEqual([{ id: 'b', changes: [{ parameter: 'section', to: 'IPE 240' }, { parameter: 'material', to: 'S355' }] }]);
    expect([...undersizedIds(rows, {})]).toEqual(['a', 'd']);
    expect(itemsFor(rows, undersizedIds(rows, edits), edits).map((i) => i.id)).toEqual(['a']);
  });

  it('totals the ticked rows: the recheck of an edited row, else the proposal, else what it has now', () => {
    const rows = [proposed('a'), proposed('b'), proposed('c', 'undersized', { proposal: null, noProposal: { reason: 'nothingFound', why: '' } })];
    const chosen = new Set(['a', 'b', 'c']);
    const one = totalsOver(rows, chosen, {}, {});
    expect(one.count).toBe(2);
    expect(one.before).toEqual({ mass: 300, cost: 600 });
    expect(one.after).toEqual({ mass: 130 + 130 + 100, cost: 260 + 260 + 200 });
    const check: CheckItemDto = { id: 'b', utilisation: 0.7, band: 'economic', reason: 'passes', why: '', mass: 150, cost: 300 };
    const two = totalsOver(rows, chosen, { b: { section: 'IPE 270' } }, { b: check });
    expect(two.after).toEqual({ mass: 130 + 150 + 100, cost: 260 + 300 + 200 });
    expect(totalsOver(rows, new Set(['a']), {}, {}).before.mass).toBe(100);
  });

  it('leaves the cost out when the project is not priced', () => {
    const m = proposed('a', 'undersized', { current: { section: 'IPE 200', material: 'steel', grade: 'S235', family: 'IPE', set: 'steel', mass: 100, cost: null } });
    expect(totalsOver([m], new Set(['a']), {}, {}).before.cost).toBeNull();
  });

  it('reads and writes a timber section as b×h in millimetres', () => {
    expect(parseSize('200×280')).toEqual({ b: 200, h: 280 });
    expect(parseSize(' 60 x 120.5 ')).toEqual({ b: 60, h: 120.5 });
    expect(parseSize('IPE 200')).toBeNull();
    expect(parseSize('0×100')).toBeNull();
    expect(formatSize(200, 280)).toBe('200×280');
  });

  it('groups profiles by family and writes mass and cost', () => {
    expect(profilesByFamily([{ name: 'IPE 200', family: 'IPE', mass: 22 }, { name: 'HEA 200', family: 'HEA', mass: 42 }, { name: 'IPE 220', family: 'IPE', mass: 26 }]).map((g) => [g.family, g.profiles.length])).toEqual([['IPE', 2], ['HEA', 1]]);
    expect(massText(950.4)).toBe('950 kg');
    expect(massText(12500)).toBe('12.5 t');
    expect(massText(null)).toBe('–');
    expect(costText(12500, 'EUR')).toBe('12 500 EUR');
    expect(costText(12500, null)).toBe('–');
  });
});
