import { describe, expect, it } from 'vitest';
const store = new Map<string, string>();
(globalThis as { localStorage?: unknown }).localStorage = { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v), removeItem: (k: string) => void store.delete(k), clear: () => store.clear() };
import { renderToStaticMarkup } from 'react-dom/server';
import { BeamToolProperties, ColumnToolProperties } from './toolProps';
import { setBeamTopOffset, setColumnBaseOffset } from './beamOptions';
import { readFileSync } from 'node:fs';

describe('The Column and Beam tools\' Tool Properties (docs/plan-3d-tab-362.md stage C)', () => {
  it('are the tools\' own properties, so the tab shows something for them', () => {
    // The module itself cannot be imported here (its platform cycle); its tool definitions are read as text.
    const src = readFileSync(new URL('./index.tsx', import.meta.url), 'utf8');
    expect(src).toMatch(/id: 'structure\.column'[\s\S]*?properties: ColumnToolProperties/);
    expect(src).toMatch(/id: 'structure\.beam'[^\n]*properties: BeamToolProperties/);
  });
  it('show the column\'s base offset, top and top offset and the beam\'s top offset, end top and slope as set in the bar', () => {
    setColumnBaseOffset(-0.15);
    const col = renderToStaticMarkup(<ColumnToolProperties />);
    expect(col).toContain('Base offset');
    expect(col).toContain('Type');
    // Its Top (the storey it goes up to) and Top offset, as Properties' (report #391, decisions 4931, 4980).
    expect(col).toContain('data-field="column-top-level"');
    expect(col).toContain('Top offset');
    setBeamTopOffset(0.1);
    const beam = renderToStaticMarkup(<BeamToolProperties />);
    for (const t of ['Top offset', 'End top', 'Slope']) expect(beam).toContain(t);
    expect(beam).not.toContain('Base offset');
  });
});
