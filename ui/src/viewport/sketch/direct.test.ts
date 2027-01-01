import { describe, expect, it } from 'vitest';
import { click, escapeAction, finishOpen, lockHints, missedNear, preview, remapOutcome, takenNear, takesFace, typed, upKey, uprightFrame } from './direct';
import { axesInPlane } from './inference';
import { toPlane, toWorld } from '../workPlane';

describe('the direct sketch tools (decision 374)', () => {
  it('a line goes on point by point and closes on its first point', () => {
    let o = click('line', [], { x: 0, y: 0 });
    expect(o).toEqual({ kind: 'more', pts: [{ x: 0, y: 0 }] });
    o = click('line', [{ x: 0, y: 0 }], { x: 0, y: 0 });
    expect(o.kind).toBe('none');
    const three = [{ x: 0, y: 0 }, { x: 2, y: 0 }, { x: 2, y: 1 }];
    expect(click('line', three, { x: 0, y: 0 })).toEqual({ kind: 'closed', outline: three });
    // Two points closing on the first: not a shape yet.
    expect(click('line', three.slice(0, 2), { x: 0, y: 0 }).kind).toBe('more');
    expect(finishOpen('line', three.slice(0, 2))).toEqual({ kind: 'open', pts: three.slice(0, 2) });
    expect(finishOpen('line', three.slice(0, 1)).kind).toBe('none');
    expect(finishOpen('rect', three).kind).toBe('none');
  });

  it('a typed length goes the way the cursor points, a length<angle at its angle', () => {
    const o = typed('line', [{ x: 1, y: 1 }], { kind: 'length', value: 2 }, { x: 1, y: 5 });
    expect(o).toEqual({ kind: 'more', pts: [{ x: 1, y: 1 }, { x: 1, y: 3 }] });
    const a = typed('line', [{ x: 0, y: 0 }], { kind: 'lengthAngle', value: 2, deg: 90 }, null);
    expect(a.kind === 'more' && a.pts[1].x).toBeCloseTo(0, 9);
    expect(a.kind === 'more' && a.pts[1].y).toBeCloseTo(2, 9);
  });

  it('a rectangle by its corners or its typed size toward the cursor', () => {
    expect(click('rect', [{ x: 0, y: 0 }], { x: 2, y: 1 })).toEqual({ kind: 'closed', outline: [{ x: 0, y: 0 }, { x: 2, y: 0 }, { x: 2, y: 1 }, { x: 0, y: 1 }] });
    expect(click('rect', [{ x: 0, y: 0 }], { x: 2, y: 0 }).kind).toBe('none');
    const t = typed('rect', [{ x: 1, y: 1 }], { kind: 'pair', a: 1.2, b: 0.6 }, { x: 0, y: 0 });
    expect(t.kind === 'closed' && t.outline[2]).toEqual({ x: 1 - 1.2, y: 1 - 0.6 });
    expect(typed('rect', [{ x: 1, y: 1 }], { kind: 'length', value: 1 }, null).kind).toBe('none');
  });

  it('a circle by its radius, clicked or typed (300 or r300)', () => {
    const c = click('circle', [{ x: 0, y: 0 }], { x: 3, y: 4 });
    expect(c.kind === 'closed' && c.circle).toEqual({ c: { x: 0, y: 0 }, r: 5 });
    const r = typed('circle', [{ x: 0, y: 0 }], { kind: 'radius', value: 0.3 }, null);
    expect(r.kind === 'closed' && r.circle?.r).toBe(0.3);
    expect(typed('circle', [{ x: 0, y: 0 }], { kind: 'length', value: 0.3 }, null).kind).toBe('closed');
    expect(preview('circle', [{ x: 0, y: 0 }], { x: 1, y: 0 }).closed).toBe(true);
    expect(preview('line', [{ x: 0, y: 0 }], { x: 1, y: 0 })).toEqual({ pts: [{ x: 0, y: 0 }, { x: 1, y: 0 }], closed: false });
  });

  it('Esc drops a rectangle, a circle or an arc begun, then lets the tool go (forum topic 583)', () => {
    const one = [{ x: 0, y: 0 }];
    for (const tool of ['rect', 'circle', 'arc', 'tape'] as const) expect(escapeAction(tool, one, null)).toEqual({ kind: 'reset' });
    expect(escapeAction('rect', [], null)).toEqual({ kind: 'end' });
    expect(escapeAction('offset', [], [{ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 1, y: 1 }]).kind).toBe('reset');
    expect(escapeAction('line', one, null)).toEqual({ kind: 'reset' });
    const two = [{ x: 0, y: 0 }, { x: 1, y: 0 }];
    expect(escapeAction('line', two, null)).toEqual({ kind: 'finish', outcome: { kind: 'open', pts: two } });
  });
});

/** In-app report #359: ↑ or Z offered on the level did nothing; it stands the plane up at the first point now. */
describe('↑ or Z off a plane holding no blue', () => {
  const at = { blueInPlane: false, tool: 'rect' as const, pts: 1, stood: false, owned: false, fixed: false, tapeEdge: false };
  it('stands the plane up for every drawing tool at its first point, locks blue where the plane holds it, and goes back', () => {
    for (const tool of ['line', 'rect', 'circle', 'arc', 'tape'] as const) expect(upKey({ ...at, tool })).toBe('stand');
    expect(upKey({ ...at, blueInPlane: true })).toBe('lock');
    expect(upKey({ ...at, stood: true, blueInPlane: true })).toBe('back');
    // A second point down: blue is the plane's own (a stood plane) or nothing (the level: the points would leave it).
    expect(upKey({ ...at, stood: true, blueInPlane: true, pts: 2 })).toBe('lock');
    expect(upKey({ ...at, tool: 'line', pts: 2 })).toBe('none');
    expect(upKey({ ...at, owned: true })).toBe('none');
    expect(upKey({ ...at, fixed: true })).toBe('none');
    expect(upKey({ ...at, tool: 'offset' })).toBe('none');
    expect(upKey({ ...at, tool: 'tape', tapeEdge: true })).toBe('none');
  });

  it('stands upright through the point, across the view, facing the camera, blue its y', () => {
    // Looking north (+y): the plane runs along red and faces south, toward the camera.
    let f = uprightFrame({ x: 2, y: 3, z: 1 }, { x: 0.2, y: 0.9, z: -0.4 });
    expect(f.origin).toEqual({ x: 2, y: 3, z: 1 });
    expect(f.up).toEqual({ x: 0, y: 0, z: 1 });
    expect(Math.abs(f.right.x)).toBe(1);
    expect(f.normal.y).toBeCloseTo(-1);
    // Looking west (-x): along green, facing east.
    f = uprightFrame({ x: 0, y: 0, z: 0 }, { x: -0.9, y: 0.1, z: -0.3 });
    expect(Math.abs(f.right.y)).toBe(1);
    expect(f.normal.x).toBeCloseTo(1);
    const axes = axesInPlane(f.right, f.up).map((a) => a.name);
    expect(axes).toEqual(['green', 'blue']);
    // A rectangle drawn there stands: its corners go up blue.
    const o = click('rect', [{ x: 0, y: 0 }], { x: 2, y: 3 });
    const outline = o.kind === 'closed' ? o.outline.map((q) => toWorld(f, q)) : [];
    expect(Math.max(...outline.map((q) => q.z))).toBeCloseTo(3);
    expect(new Set(outline.map((q) => q.x.toFixed(6))).size).toBe(1);
  });

  it('carries a shape over to the reference plane made there, the same points in the model', () => {
    const from = uprightFrame({ x: 1, y: 1, z: 0 }, { x: 0, y: 1, z: 0 });
    const to = { origin: { x: 5, y: 1, z: 0 }, right: { x: 1, y: 0, z: 0 }, up: { x: 0, y: 0, z: 1 }, normal: { x: 0, y: -1, z: 0 } };
    const map = (q: { x: number; y: number }) => toPlane(to, toWorld(from, q));
    const circle = typed('circle', [{ x: 0, y: 0 }], { kind: 'radius', value: 0.5 }, null);
    const moved = remapOutcome(circle, map);
    expect(moved.kind === 'closed' && moved.circle).toBeTruthy();
    if (moved.kind === 'closed' && moved.circle && circle.kind === 'closed') {
      expect(toWorld(to, moved.circle.c)).toEqual(toWorld(from, circle.circle!.c));
      expect(moved.circle.r).toBe(0.5);
      moved.outline.forEach((q, i) => { const a = toWorld(to, q), b = toWorld(from, circle.outline[i]); expect(a.x).toBeCloseTo(b.x); expect(a.z).toBeCloseTo(b.z); });
    }
  });

  it('offers only what the plane and the tool can do', () => {
    expect(lockHints({ axes: ['red', 'green'], up: 'stand' })).toEqual(['→ or X red', '← or Y green', '↑ or Z stands the plane up', '↓ along the edge', 'Shift holds']);
    expect(lockHints({ axes: ['red', 'green'], up: 'none' })).toEqual(['→ or X red', '← or Y green', '↓ along the edge', 'Shift holds']);
    expect(lockHints({ axes: ['red', 'blue'], up: 'lock' })).toEqual(['→ or X red', '↑ or Z blue', '↓ along the edge', 'Shift holds']);
    expect(lockHints({ axes: ['green', 'blue'], up: 'back' })).toEqual(['← or Y green', '↑ or Z lays it back down', '↓ along the edge', 'Shift holds']);
  });
});

describe('a line begun on the edge of a face it takes (a tutorial film, 01.01.2027)', () => {
  const takes = (n: { x: number; y: number; z: number }) => takesFace(n, 'line', false);
  const side = { point: { x: 4, y: 0, z: 2.99 }, normal: { x: 0, y: -1, z: 0 } };
  it('the top a few pixels off is taken when the pointer hits the side by a pixel', () => {
    const top = { point: { x: 4, y: 0.02, z: 3 }, normal: { x: 0, y: 0, z: 1 } };
    expect(takenNear(side, [side, null, top], takes, 0.3)).toBe(top);
  });
  it('a top far behind, or only sides round it, leave it to the level', () => {
    const far = { point: { x: 4, y: 9, z: 3 }, normal: { x: 0, y: 0, z: 1 } };
    expect(takenNear(side, [side, far], takes, 0.3)).toBeNull();
    expect(takenNear(side, [side, side], takes, 0.3)).toBeNull();
  });
});

describe('a line begun on a top corner, the ray passing beside the body (a tutorial film, 01.01.2027)', () => {
  const takes = (n: { x: number; y: number; z: number }) => takesFace(n, 'line', false);
  it('takes the top a few pixels in, and the level when nothing the tool takes is near', () => {
    const side = { point: { x: 0, y: 0.01, z: 2.99 }, normal: { x: -1, y: 0, z: 0 } };
    const top = { point: { x: 0.01, y: 0.01, z: 3 }, normal: { x: 0, y: 0, z: 1 } };
    expect(missedNear([null, side, top], takes)).toBe(top);
    expect(missedNear([null, side, null], takes)).toBeNull();
    expect(missedNear([null, side], () => true)).toBe(side);
  });
});
