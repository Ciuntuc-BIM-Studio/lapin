/** The door and window dialog in the new frame: its summaries, its groups, and what differs from a style (T2, first stage). */

import { describe, expect, it } from 'vitest';
import { joinerySummaries, type SummarySpec } from './joineryFrameSummary';
import { groupsDiffering, JOINERY_TABS, PREVIEW_PARTS } from './joineryFrameTabs';

const words = { operation: (o: string) => `op:${o}`, style: (k: string) => `style:${k}`, profileSystem: (k: string) => k.toUpperCase() };
const spec: SummarySpec = {
  kind: 'window', name: 'Window 1200×1400', width: 1.2, height: 1.4, sillHeight: 0.9, style: 'georgian',
  frame: { depth: 0.07, width: 0.06, mullion: 0.08, transom: 0.08 }, sash: { glazing: '4-16-4', glassThickness: 0.024, offset: null },
  columns: [1, 1], rows: [1], panels: [{ operation: 'side-left' }, { operation: 'side-left' }, { operation: 'fixed' }],
  colors: { frame: '#fff', glass: '#9cf', leaf: '#ccc' }, materials: { frame: 'Aluminium', glass: 'Clear glass' },
  hardware: { handle: 'auto', height: 1.05 }, details: { architrave: { inside: true, outside: false }, surround: { on: true, width: 0.12 }, sillOutside: { on: true, projection: 0.05 }, shutters: { on: true } },
};

describe('the group summaries', () => {
  const s = joinerySummaries(spec, words);
  it('say sizes in millimetres and the user\'s names', () => {
    expect(s.type).toEqual(['Window 1200×1400', '1200 × 1400', '900', 'style:georgian']);
    expect(s.frame).toEqual(['70 × 60', '80 / 80']);
    expect(s.glass).toEqual(['4-16-4']);
    expect(s.materials).toEqual(['Aluminium', 'Clear glass']);
  });
  it('say the panels as columns by rows, then each operation once', () => {
    expect(s.panels).toEqual(['2 × 1', 'op:side-left', 'op:fixed']);
  });
  it('name only what is switched on, by the labels the dialog shows, and say nothing for the rest', () => {
    expect(s.architrave).toEqual(['Architrave inside']);
    expect(s.wings).toEqual([]);
    expect(s.surround).toEqual(['120']);
    expect(s.sills).toEqual(['50']);
    expect(s.dressings).toEqual(['Shutters']);
    expect(s.threshold).toEqual([]);
  });
  it('never run past four parts', () => {
    expect(Object.values(s).every((p) => p.length <= 4)).toBe(true);
  });
});

describe('the layout', () => {
  it('has a group id once, and every part of the preview leads to a group that exists', () => {
    const ids = JOINERY_TABS.flatMap((t) => t.groups.map((g) => g.id));
    expect(new Set(ids).size).toBe(ids.length);
    for (const target of Object.values(PREVIEW_PARTS)) expect(JOINERY_TABS.find((t) => t.id === target.tab)?.groups.some((g) => g.id === target.group)).toBe(true);
  });
  it('puts the dot on the groups whose style keys differ', () => {
    expect([...groupsDiffering(['muntins', 'details.surround'])].sort()).toEqual(['shape', 'surround']);
    expect(groupsDiffering([]).size).toBe(0);
  });
});

describe('what differs from the dialog\'s style', async () => {
  const { styleDifferences, styleResetPatch, styleModified } = await import('./JoineryDialog');
  const base = { kind: 'window', name: 'W', mark: '', width: 1.2, height: 1.4, sillHeight: 0.9, columns: [1], rows: [1], panels: [{ col: 0, row: 0, operation: 'fixed' }], details: {} } as never;
  it('is empty without a style, and for a type exactly as its style makes it', () => {
    expect(styleDifferences(base)).toEqual([]);
    const gothic = { ...(base as object), style: 'gothic' } as never;
    const reset = { ...(gothic as object), ...styleResetPatch(gothic, styleDifferences(gothic)) } as never;
    expect(styleDifferences(reset)).toEqual([]);
    expect(styleModified(reset)).toBe(false);
  });
  it('names a key changed since the style was applied, and resetting it brings the style\'s value back', () => {
    const gothic = { ...(base as object), style: 'gothic' } as never;
    const fresh = { ...(gothic as object), ...styleResetPatch(gothic, styleDifferences(gothic)) } as { shape?: { kind: string } };
    const edited = { ...fresh, shape: { ...(fresh.shape as object), kind: 'round' } } as never;
    expect(styleDifferences(edited)).toContain('shape');
    expect(styleModified(edited)).toBe(true);
    const back = { ...(edited as object), ...styleResetPatch(edited, ['shape']) } as { shape?: { kind: string } };
    expect(back.shape?.kind).toBe('pointed');
    expect(styleDifferences(back as never)).toEqual([]);
  });
  it('resets a detail of the style by its key', () => {
    const georgian = { ...(base as object), style: 'georgian' } as never;
    const fresh = { ...(georgian as object), ...styleResetPatch(georgian, styleDifferences(georgian)) } as { details?: { surround?: { width: number } } };
    expect(fresh.details?.surround?.width).toBeCloseTo(0.12);
    const edited = { ...fresh, details: { ...fresh.details, surround: { ...fresh.details!.surround!, width: 0.3 } } } as never;
    expect(styleDifferences(edited)).toEqual(['details.surround']);
    const back = { ...(edited as object), ...styleResetPatch(edited, ['details.surround']) } as { details?: { surround?: { width: number } } };
    expect(back.details?.surround?.width).toBeCloseTo(0.12);
  });
});
