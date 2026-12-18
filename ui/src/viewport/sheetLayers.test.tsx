/** GitHub issue #237: dragging a view on a sheet redrew every pen of the sheet at each pointer move. */

import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { DrawingLayer } from './DrawingLayer';
import type { PenDto } from './drawing';
import { sheetDrawing, sheetLayers } from './sheetLayers';

/** A sheet with a view in material colours: many small filled faces, and the frame's lines. */
function sheet(fills: number): PenDto[] {
  const pens: PenDto[] = [];
  for (let i = 0; i < fills; i++) {
    const x = (i % 60) * 2, y = Math.floor(i / 60) * 2;
    pens.push({ layer: '3D-COLOUR', stroke: null, width: 0, fill: `#c9ced${i % 10}`, loops: [[x, y, x + 2, y, x + 2, y + 2, x, y + 2]], viewport: 'vp1' });
  }
  pens.push({ layer: 'FRAME', stroke: '#000000', width: 0.5, fill: null, segments: [0, 0, 420, 0, 420, 297, 0, 297] });
  return pens;
}

describe('a view dragged on a sheet', () => {
  it('hands the drawing layers the same drawings at every move, so the memoised layers draw nothing again', () => {
    const pens = sheet(3000);
    const a = sheetLayers(pens, 'vp1');
    const b = sheetLayers(pens, 'vp1');
    expect(b).toBe(a);
    expect(a.own.pens).toHaveLength(3000);
    expect(a.rest.pens).toHaveLength(1);
    expect(sheetDrawing(pens)).toBe(sheetDrawing(pens));
    // A new drawing from the engine (the move let go): split anew.
    expect(sheetLayers([...pens], 'vp1')).not.toBe(a);
  });

  it('measured: what a move used to cost, both layers drawn again; now none', () => {
    const pens = sheet(3000);
    const toScreen = (p: { x: number; y: number }) => p;
    const draw = (d: { pens: PenDto[]; scale: number }) => renderToStaticMarkup(<DrawingLayer drawing={d} toScreen={toScreen} pxPerMetre={3} minText={1} />);
    const t0 = performance.now();
    for (let i = 0; i < 5; i++) {
      draw({ pens: pens.filter((p) => p.viewport !== 'vp1'), scale: 1000 });
      draw({ pens: pens.filter((p) => p.viewport === 'vp1'), scale: 1000 });
    }
    const before = (performance.now() - t0) / 5;
    const t1 = performance.now();
    for (let i = 0; i < 5; i++) sheetLayers(pens, 'vp1');
    const after = (performance.now() - t1) / 5;
    console.info(`sheet drag, per move: before ${before.toFixed(2)} ms (both layers drawn), after ${after.toFixed(3)} ms (same drawings, memo hit)`);
    expect(after).toBeLessThan(before);
  });
});
