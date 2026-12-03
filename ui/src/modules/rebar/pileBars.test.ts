import { describe, expect, it } from 'vitest';
import { PILE_BARS, cageRule, codeAnchorage, phi, pileBarsOf, ribbed } from './pileBars';

describe('a pile type\'s cage (decision 1035)', () => {
  it('reads the stored bars with the engine\'s defaults for what they leave out', () => {
    expect(pileBarsOf(undefined)).toEqual(PILE_BARS);
    expect(PILE_BARS).toMatchObject({ count: 8, diameter: 0.016, cover: 0.075, anchorage: null, spiral: { enabled: true, diameter: 0.008, pitch: 0.2 } });
    const b = pileBarsOf({ enabled: true, count: 10, diameter: 0.02, steel: 'OB37', anchorage: 0.6, mark: 3, spiral: { enabled: false, pitch: 0.15, mark: 4 } });
    expect(b).toEqual({ enabled: true, count: 10, diameter: 0.02, cover: 0.075, steel: 'OB37', anchorage: 0.6, mark: 3, spiral: { enabled: false, diameter: 0.008, pitch: 0.15, mark: 4 } });
    expect(pileBarsOf({ anchorage: null }).anchorage).toBeNull();
  });

  it('leaves the anchorage to NP 123 9.4.4: 25 cm pinned, by calculation but at least 20 Ø ribbed or 40 Ø plain fixed', () => {
    expect(codeAnchorage(undefined, PILE_BARS)).toEqual({ kind: 'pinned', least: 0.25, clause: 'NP 123 9.4.4.1' });
    expect(codeAnchorage('fixed', PILE_BARS)).toEqual({ kind: 'fixed', times: 20, least: 0.32, clause: 'NP 123 9.4.4.2' });
    expect(codeAnchorage('fixed', { diameter: 0.016, steel: 'OB37' })).toMatchObject({ times: 40, least: 0.64 });
    expect(ribbed('PC52')).toBe(true);
    expect(ribbed('OB37')).toBe(false);
  });

  it('reads the engine\'s rule into parts, keeping its numbers', () => {
    expect(cageRule("the type's own")).toEqual({ kind: 'own' });
    expect(cageRule('NP 123 9.4.4.1: at least 25 cm (a pinned head)')).toEqual({ kind: 'pinned', clause: 'NP 123 9.4.4.1' });
    expect(cageRule('NP 123 9.4.4.2: by calculation, lbd = 652 mm (SR EN 1992-1-1 8.4.4, fck 25 MPa), at least 20 Ø = 320 mm'))
      .toEqual({ kind: 'fixed', lbd: 652, fck: 25, times: 20, least: 320, clause: 'NP 123 9.4.4.2' });
    expect(cageRule('something new')).toEqual({ kind: 'other', text: 'something new' });
  });

  it('writes a diameter as a mark does', () => {
    expect(phi(0.016)).toBe('Ø16');
    expect(phi(0.0125)).toBe('Ø12.5');
  });
});
