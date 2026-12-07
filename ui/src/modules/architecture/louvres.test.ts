import { describe, expect, it } from 'vitest';
import { bladeThickness, hasLouvres, isLouvre, LOUVRE_LABELS, withLouvre } from './louvres';
import { kindOf, operationGroups } from './joineryGrid';

describe('louvred windows in the configurator (forum topic 408)', () => {
  it('knows a louvre bank by its pane, fixed or turning', () => {
    expect(isLouvre('louvre')).toBe(true);
    expect(isLouvre('louvre-fixed')).toBe(true);
    expect(isLouvre('tilt-turn-left')).toBe(false);
    expect(hasLouvres({ panels: [{ operation: 'fixed' }, { operation: 'louvre' }] })).toBe(true);
    expect(hasLouvres({ panels: [{ operation: 'fixed' }] })).toBe(false);
    expect(LOUVRE_LABELS.louvre).toBe('Louvre (jalousie)');
  });

  it('makes a type with a bank a window, and lists the banks in a group of their own', () => {
    const spec = { kind: 'door' as const, columns: [1], rows: [1], frame: { mullion: 0.06, transom: 0.06 }, panels: [{ col: 0, row: 0, operation: 'louvre' }] };
    expect(kindOf(spec)).toBe('window');
    const g = operationGroups(['fixed', 'side-left', 'louvre', 'louvre-fixed']);
    expect(g.map((x) => x.label)).toEqual([null, 'Window sashes', 'Louvres']);
    expect(g[2].ops).toEqual(['louvre', 'louvre-fixed']);
  });

  it('keeps the settings within what the engine builds', () => {
    // An angle past the largest comes back to it; a largest angle within 90°; an overlap within half the blade; a count 1 or more, or none.
    expect(withLouvre({ maxAngle: 80 }, { angle: 95 }).angle).toBe(80);
    expect(withLouvre(null, { maxAngle: 120 }).maxAngle).toBe(90);
    expect(withLouvre({ angle: 70 }, { maxAngle: 60 }).angle).toBe(60);
    expect(withLouvre({ width: 0.1 }, { overlap: 0.08 }).overlap).toBe(0.05);
    expect(withLouvre(null, { count: 0 }).count).toBeNull();
    expect(withLouvre(null, { count: 9.6 }).count).toBe(10);
    expect(withLouvre({ blade: 'aluminium', angle: 45 }, { width: 0.127 })).toEqual({ blade: 'aluminium', angle: 45, width: 0.127 });
  });

  it('takes the blade\'s thickness when the type gives none', () => {
    expect(bladeThickness(null)).toBe(0.006);
    expect(bladeThickness({ blade: 'aluminium' })).toBe(0.012);
    expect(bladeThickness({ blade: 'timber' })).toBe(0.018);
    expect(bladeThickness({ blade: 'glass', thickness: 0.008 })).toBe(0.008);
  });
});
