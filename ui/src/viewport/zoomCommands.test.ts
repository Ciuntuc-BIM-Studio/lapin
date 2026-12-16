/** ZOOM's other options on the command line (in-app report #277): Scale, Left, Right, Dynamic, Entity, All. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../platform/module';

vi.mock('../engine/session', () => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));

import { cancel, feedPoint, startCommand, submit, useCad } from './cad/session';
import { boxFromCorner, dynamicBox, parseZoomScale, useZoom, viewOfBox, type View2, type ZoomHost } from './zoom';

const P = (x: number, y: number): Vec2 => ({ x, y });

describe('ZOOM helpers', () => {
  it('reads a scale factor: 2 of the drawing, 2X of the view, a comma for the decimal mark', () => {
    expect(parseZoomScale('2')).toEqual({ factor: 2, relative: false });
    expect(parseZoomScale(' 0,5x ')).toEqual({ factor: 0.5, relative: true });
    expect(parseZoomScale('.25X')).toEqual({ factor: 0.25, relative: true });
    for (const bad of ['', '0', 'abc', '-2', '2xx', '1:100']) expect(parseZoomScale(bad), bad).toBeNull();
  });
  it('builds the box from a lower corner and a height', () => {
    expect(boxFromCorner(P(1, 2), 4, 2, 'left')).toEqual([1, 2, 9, 6]);
    expect(boxFromCorner(P(10, 2), 4, 2, 'right')).toEqual([2, 2, 10, 6]);
  });
  it('sizes Dynamic\'s box about its centre in the view\'s shape', () => {
    expect(dynamicBox(P(0, 0), P(4, 1), 2)).toEqual([-4, -2, 4, 2]);
    expect(dynamicBox(P(0, 0), P(1, 3), 2)).toEqual([-6, -3, 6, 3]);
  });
  it('frames a box exactly', () => {
    expect(viewOfBox([0, 0, 8, 4], 800, 400)).toEqual({ cx: 4, cy: 2, scale: 100 });
  });
});

describe('ZOOM on the command line', () => {
  const calls: string[] = [];
  let set: View2[] = [];
  const view: View2 = { cx: 5, cy: 5, scale: 50 };
  const host = (visible = true): ZoomHost => ({
    fitAll: () => calls.push('all'), fitSelection: () => true, zoomWindow: (a, b) => calls.push(`window ${a.x},${a.y} ${b.x},${b.y}`), actual: () => calls.push('actual'),
    zoomBy: (f) => calls.push(`by ${f}`), previous: () => true,
    visible: visible ? () => ({ view, w: 1000, h: 500 }) : undefined, setView: (v) => { set.push(v); },
  });
  beforeEach(() => {
    calls.length = 0; set = [];
    cancel(true);
    useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [] });
    useZoom.setState({ host: host() });
  });

  it('All frames everything', async () => {
    await startCommand('ZOOM');
    await submit('ALL');
    expect(calls).toEqual(['all']);
  });

  it('Scale: 2 is twice the whole drawing, 2X twice the view as it is', async () => {
    await startCommand('ZOOM');
    await submit('SC');
    await submit('2');
    expect(calls).toEqual(['all', 'by 2']);
    calls.length = 0;
    await startCommand('Z');
    await submit('SCALE');
    await submit('0.5x');
    expect(calls).toEqual(['by 0.5']);
    expect(useCad.getState().command).toBeNull();
  });

  it('Scale asks again for what is no factor', async () => {
    await startCommand('ZOOM');
    await submit('SC');
    await submit('big');
    expect(calls).toEqual([]);
    expect(useCad.getState().step?.prompt).toContain('Scale factor');
  });

  it('Left: the corner, then the height typed, the view\'s shape kept', async () => {
    await startCommand('ZOOM');
    await submit('L');
    await feedPoint(P(2, 3));
    await submit('4m');
    // 4 m high at 2:1 shape: 8 m wide, shown in 1000 × 500 px.
    expect(set).toEqual([{ cx: 6, cy: 5, scale: 125 }]);
  });

  it('Right: the lower-right corner, the height from a point', async () => {
    await startCommand('ZOOM');
    await submit('RIGHT');
    await feedPoint(P(10, 0));
    await feedPoint(P(10, 2));
    expect(set).toEqual([{ cx: 8, cy: 1, scale: 250 }]);
  });

  it('Left with Enter keeps the height the view has (10 m here)', async () => {
    await startCommand('ZOOM');
    await submit('L');
    await feedPoint(P(0, 0));
    await submit('');
    expect(set).toEqual([{ cx: 10, cy: 5, scale: 50 }]);
  });

  it('Dynamic: a centre, then a size from a point; Enter keeps the size', async () => {
    await startCommand('ZOOM');
    await submit('D');
    await feedPoint(P(0, 0));
    await feedPoint(P(4, 1));
    expect(set).toEqual([{ cx: 0, cy: 0, scale: 125 }]);
    await startCommand('ZOOM');
    await submit('DYNAMIC');
    await feedPoint(P(1, 1));
    await submit('');
    expect(set[1]).toEqual({ cx: 1, cy: 1, scale: 50 });
  });

  it('Left says so where the view cannot place its box', async () => {
    useZoom.setState({ host: host(false) });
    await startCommand('ZOOM');
    await submit('L');
    expect(useCad.getState().history.join('\n')).toContain('cannot be zoomed that way');
    expect(set).toEqual([]);
  });

  it('Entity zooms to the drafted shape picked', async () => {
    const shape = { type: 'circle' as const, c: P(2, 2), r: 1 };
    useCad.setState({ host: { viewId: 'v', pickDraft: () => ({ id: 's', shape }), pickDrafts: () => [{ id: 's', shape, d: 0 }], pickAny: () => 's', shapeOf: () => shape } });
    await startCommand('ZOOM');
    await submit('EN');
    expect(useCad.getState().step?.want).toBe('pick');
    await useCad.getState().step!.pick!({ id: 's', shape }, P(2, 2));
    expect(calls).toEqual(['window 1,1 3,3']);
  });
});
