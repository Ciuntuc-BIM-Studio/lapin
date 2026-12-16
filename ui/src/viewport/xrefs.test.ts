import { beforeEach, describe, expect, it } from 'vitest';
import { clearXrefTiles, decodeTile, drawXrefs, inkOf, lodFor, MAX_LOD, putXrefTile, threshold, tilesIn, xrefAt, xrefBounds, xrefShapesNear, type XrefIndex } from './xrefs';
import { screenMap, shownBox } from './XrefCanvas';

/** Little-endian float32s as base64, as the engine sends a run. */
function b64(v: number[]): string {
  const f = new Float32Array(v);
  const bytes = new Uint8Array(f.buffer);
  let s = '';
  for (const x of bytes) s += String.fromCharCode(x);
  return btoa(s);
}

const link = (over: Partial<XrefIndex> = {}): XrefIndex => ({
  id: 'L1', name: 'survey', storeyId: 'S1', visible: true, halftone: false, print: true, layersOff: [], state: 'ready', version: 'v1', cell: 10,
  layers: [{ name: 'WALLS', color: '#ff0000', count: 2 }, { name: 'TEXT', color: '#ffffff', count: 1 }], colors: ['#ff0000', '#ffffff'],
  tiles: [{ k: '0,0', b: [100, 200, 110, 210], n: 3 }], bounds: [100, 200, 110, 210], ...over,
});

/** A tile at (100, 200): a 10 m wall, a 1 mm tick, both on WALLS; a text on TEXT. */
const tile = () => decodeTile({
  k: '0,0', lod: MAX_LOD, o: [100, 200],
  runs: [{ l: 0, c: 0, s: b64([0, 0, 10, 0, 5, 0, 5, 0.001]) }],
  texts: [[1, 1, 1, 1, 0.25, 0, 'Living']],
  fills: [{ l: 0, c: 0, n: [3], s: b64([0, 0, 1, 0, 0, 1]) }],
});

/** A canvas context that counts what is drawn. */
function counting() {
  const calls = { lines: 0, strokes: 0, fills: 0, texts: 0 };
  const ctx = {
    save() {}, restore() {}, beginPath() {}, moveTo() {}, lineTo() { calls.lines++; }, stroke() { calls.strokes++; }, fill() { calls.fills++; },
    fillText() { calls.texts++; }, setTransform() {}, rotate() {}, scale() {},
    globalAlpha: 1, lineWidth: 1, strokeStyle: '', fillStyle: '', font: '',
  } as unknown as CanvasRenderingContext2D;
  return { ctx, calls };
}

describe('linked DXFs in the plan (decision 2400)', () => {
  beforeEach(() => clearXrefTiles());

  it('asks for the detail whose threshold is under a pixel, as the engine works it out', () => {
    for (const ppm of [0.5, 5, 60, 600, 6000]) {
      const lod = lodFor(9.5, ppm);
      expect(lod === MAX_LOD || threshold(9.5, lod) <= 1 / ppm + 1e-12).toBe(true);
    }
    expect(lodFor(9.5, 0)).toBe(MAX_LOD);
    expect(threshold(16, 0)).toBe(1);
    expect(threshold(16, MAX_LOD)).toBe(0);
  });

  it('decodes a tile into the plan’s metres, its fills’ loops split', () => {
    const t = tile();
    expect([...t.runs[0].s]).toEqual([100, 200, 110, 200, 105, 200, 105, expect.closeTo(200.001, 6)]);
    expect(t.texts[0]).toMatchObject({ x: 101, y: 201, h: 0.25, t: 'Living' });
    expect(t.fills[0].loops).toHaveLength(1);
    expect(t.fills[0].loops[0]).toHaveLength(6);
    expect(tilesIn(link().tiles!, [0, 0, 50, 50])).toEqual([]);
    expect(tilesIn(link().tiles!, [105, 205, 300, 300])).toHaveLength(1);
  });

  it('snaps to the segments near the cursor, never to a layer turned off or a hidden link', () => {
    const x = link();
    putXrefTile(x, tile());
    const near = xrefShapesNear([x], { x: 103, y: 200.02 }, 0.05);
    expect(near).toEqual([{ type: 'line', a: { x: 100, y: 200 }, b: { x: 110, y: 200 } }]);
    expect(xrefShapesNear([link({ layersOff: ['walls'] })], { x: 103, y: 200 }, 0.05)).toEqual([]);
    expect(xrefShapesNear([link({ visible: false })], { x: 103, y: 200 }, 0.05)).toEqual([]);
    expect(xrefShapesNear([x], { x: 103, y: 205 }, 0.05)).toEqual([]);
  });

  it('picks the link whose line is under the cursor as one object (in-app report #274), never a layer off or a hidden link', () => {
    const x = link();
    putXrefTile(x, tile());
    expect(xrefAt([x], { x: 103, y: 200.02 }, 0.05)).toBe('L1');
    expect(xrefAt([x], { x: 103, y: 200.2 }, 0.05)).toBeNull();
    expect(xrefAt([link({ layersOff: ['WALLS'] })], { x: 103, y: 200 }, 0.05)).toBeNull();
    expect(xrefAt([link({ visible: false })], { x: 103, y: 200 }, 0.05)).toBeNull();
  });

  it('draws the longest segments and stops at the first under half a pixel; texts only when they can be read', () => {
    const x = link();
    putXrefTile(x, tile());
    const box: [number, number, number, number] = [90, 190, 120, 220];
    const zoomedOut = counting();
    const d1 = drawXrefs(zoomedOut.ctx, [x], box, screenMap({ cx: 105, cy: 205, scale: 20 }, { w: 800, h: 600 }, 0), 20, false);
    expect(d1.segments).toBe(1);
    expect(d1.texts).toBe(1);
    expect(d1.fills).toBe(1);
    const zoomedIn = counting();
    expect(drawXrefs(zoomedIn.ctx, [x], box, screenMap({ cx: 105, cy: 205, scale: 2000 }, { w: 800, h: 600 }, 0), 2000, false).segments).toBe(2);
    const far = counting();
    expect(drawXrefs(far.ctx, [x], box, screenMap({ cx: 105, cy: 205, scale: 2 }, { w: 800, h: 600 }, 0), 2, false).texts).toBe(0);
    const hidden = counting();
    expect(drawXrefs(hidden.ctx, [link({ layersOff: ['WALLS', 'TEXT'] })], box, screenMap({ cx: 105, cy: 205, scale: 20 }, { w: 800, h: 600 }, 0), 20, false)).toMatchObject({ segments: 0, texts: 0, fills: 0 });
  });

  it('maps the plan to the screen as the plan does, turned or not, and finds the box it shows', () => {
    const view = { cx: 4, cy: 2, scale: 50 }, size = { w: 800, h: 600 };
    const m = screenMap(view, size, 0);
    expect(m.a * 5 + m.c * 3 + m.e).toBeCloseTo((5 - 4) * 50 + 400);
    expect(m.b * 5 + m.d * 3 + m.f).toBeCloseTo(300 - (3 - 2) * 50);
    const r = Math.PI / 2, t = screenMap(view, size, r);
    // Turned a quarter: (5, 2) is one metre along x, which the screen shows one metre up.
    expect(t.a * 5 + t.c * 2 + t.e).toBeCloseTo(400);
    expect(t.b * 5 + t.d * 2 + t.f).toBeCloseTo(250);
    const box = shownBox(view, size, 0);
    expect(box[0]).toBeCloseTo(-4); expect(box[2]).toBeCloseTo(12); expect(box[1]).toBeCloseTo(-4); expect(box[3]).toBeCloseTo(8);
    expect(xrefBounds([link(), link({ bounds: [0, 0, 1, 1] })])).toEqual([0, 0, 110, 210]);
  });

  it('reads a CAD drawing’s white dark on a light plan and its black light on a dark one', () => {
    expect(inkOf('#ffffff', false)).toBe('#272727');
    expect(inkOf('#000000', true)).toBe('#d4d4d4');
    expect(inkOf('#ff0000', false)).toBe('#ff0000');
  });
});
