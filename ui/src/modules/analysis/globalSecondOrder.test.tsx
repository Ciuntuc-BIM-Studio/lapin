import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { GlobalSecondOrder } from './ChecksSection';
import { swayRows, type SwayDto } from './checks';

/**
 * Issue #120, EN 1992-1-1 5.8.3.3 in the design checks panel: the rows below are what the engine returned for two two-storey
 * buildings, the ids of their combinations left out.
 */
const CAVEAT = 'Eq. (5.18) also asks for a reasonably symmetrical plan, walls without large openings rigidly fixed at the base and a vertical load that grows about equally by storey: not checked here (Annex H covers other cases).';

const row = (direction: 'X' | 'Y', load: number, limit: number, uncracked: number, stiffness: number, utilisation: number, ok: boolean): SwayDto => ({
  key: `concrete.sway.${direction.toLowerCase()}`, name: 'Global second-order effects', clause: 'SR EN 1992-1-1 5.8.3.3', utilisation, ok, done: true, direction, note: CAVEAT,
  values: [
    { name: 'FV,Ed', value: load, unit: 'kN' }, { name: 'FV,lim', value: limit, unit: 'kN' }, { name: 'FV,lim uncracked', value: uncracked, unit: 'kN' },
    { name: 'ns', value: 2, unit: '' }, { name: 'L', value: 6, unit: 'm' }, { name: 'ΣEcdIc', value: stiffness, unit: 'MN·m²' },
  ],
});

/** Walls 4 m long along X and Y. */
const within = [row('X', 810, 352193.4478, 704386.8956, 73619.7917, 0.0023, true), row('Y', 810, 352193.4478, 704386.8956, 73619.7917, 0.0023, true)];

/** Walls 0.8 m long along X only, under 15 kN/m² of imposed load. */
const overAndOpen: SwayDto[] = [
  row('X', 4410, 2806.5844, 5613.1687, 586.6667, 1.5713, false),
  {
    key: 'concrete.sway.y', name: 'Global second-order effects', clause: 'SR EN 1992-1-1 5.8.3.3', utilisation: 0, ok: false, done: false, direction: 'Y',
    values: [{ name: 'FV,Ed', value: 4410, unit: 'kN' }, { name: 'ns', value: 2, unit: '' }, { name: 'L', value: 6, unit: 'm' }],
    note: 'No concrete wall runs along Y from 0 m to 3 m: eq. (5.18) covers bracing by walls, not by frames (Annex H).',
  },
];

describe('global second-order effects in the design checks (5.8.3.3)', () => {
  it('says along each direction whether they may be ignored, and gives a direction not verified no limit and no utilisation', () => {
    expect(swayRows(overAndOpen)).toEqual([
      { direction: 'X', load: '4410', limit: '2807', limitUncracked: '5613', storeys: '2', height: '6.00', stiffness: '587', utilisation: 1.5713, verdict: 'May not be ignored' },
      { direction: 'Y', load: '4410', limit: '–', limitUncracked: '–', storeys: '2', height: '6.00', stiffness: '–', utilisation: null, verdict: 'Not verified' },
    ]);
    expect(swayRows(within).map((r) => r.verdict)).toEqual(['May be ignored', 'May be ignored']);
  });

  it('writes the clause, a row for each direction and each note once', () => {
    const html = renderToStaticMarkup(<GlobalSecondOrder rows={within} />);
    expect(html).toContain('SR EN 1992-1-1 5.8.3.3');
    expect(html.match(/data-testid="checks-sway-row"/g)).toHaveLength(2);
    expect(html.match(/also asks for a reasonably symmetrical plan/g)).toHaveLength(1);
    expect(renderToStaticMarkup(<GlobalSecondOrder rows={overAndOpen} />)).toContain('No concrete wall runs along Y from 0 m to 3 m');
  });

  it('shows nothing for a building the engine gives no rows, one without concrete walls', () => {
    expect(renderToStaticMarkup(<GlobalSecondOrder rows={[]} />)).toBe('');
  });
});
