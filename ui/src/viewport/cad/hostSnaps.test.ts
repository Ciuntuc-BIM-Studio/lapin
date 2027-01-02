import { describe, expect, it } from 'vitest';
import type { OpeningRefs } from '../../modules/architecture/openingDims';
import { alongToPlan, centreOnHost, clearSpans, hostLine, hostPointsFor, hostSnapPoints, nearestHostSnap, planToAlong } from './hostSnaps';
import { findSnap, SnapIndex, type SnapMode } from './snaps';

/** A wall 8 m long on the x axis, 0.3 m thick, a wall meeting it from the left at x 3 (0.2 m thick), a door 0.9 m wide at 5.5. */
const refs: OpeningRefs = {
  wallId: 'w', length: 8, start: [0, 0], end: [8, 0], dir: [1, 0],
  faces: { left: 0.15, right: -0.15 },
  ends: { left: [0, 8], right: [0, 8] },
  walls: [{ id: 't', name: 'T', sides: ['left'], left: { faces: [2.9, 3.1], axis: 3 }, right: { faces: [], axis: 3 } }],
  openings: [{ id: 'd', name: 'D1', along: 5.5, width: 0.9 }],
};

describe('host snaps (docs/plan-hosting.md H1)', () => {
  it('a T-junction splits the clear span of its face only', () => {
    expect(clearSpans(refs, 'left')).toEqual([[0, 2.9], [3.1, 8]]);
    expect(clearSpans(refs, 'right')).toEqual([[0, 8]]);
  });

  it('offers the host middle, the span middle and ends, divisions, a distance, neighbours and equal gaps, each with its reason', () => {
    const line = hostLine(refs, 'left');
    const pts = hostSnapPoints(line, 0.6, { divisions: [3], distance: 0.1 });
    const at = (s: number) => pts.find((p) => Math.abs(p.s - s) < 1e-9)?.reason;
    expect(at(4)).toBe('host: midpoint');
    expect(at(1.45)).toBe('host: clear span');
    expect(at(0.3)).toBe('host: end');
    expect(at(7.7)).toBe('host: end');
    expect(at(0.4)).toBe('host: distance');
    expect(at(3.1 + 4.9 / 3)).toBe('host: division');
    // Against the door's edges (5.05 and 5.95), the piece's edge on them.
    expect(at(5.05 - 0.3)).toBe('host: neighbour');
    expect(at(5.95 + 0.3)).toBe('host: neighbour');
    // Equal gaps between the T-wall's face (3.1) and the door's edge (5.05), and between the door and the wall's end.
    expect(at((3.1 + 5.05) / 2)).toBe('host: equal gaps');
    expect(at((5.95 + 8) / 2)).toBe('host: equal gaps');
    // Nothing that would put the piece across the T-junction.
    expect(pts.some((p) => p.s - 0.3 < 3.1 - 1e-6 && p.s + 0.3 > 2.9 + 1e-6)).toBe(false);
  });

  it('a free element has no host, so no host snaps; the element moved leaves itself out', () => {
    expect(hostPointsFor({ x: 0, y: 0 }, true, { placing: null, moving: null })).toBeUndefined();
    const line = hostLine({ ...refs, opening: { id: 'd', along: 5.5, width: 0.9 } }, 'left');
    expect(line.neighbours).toEqual([]);
  });

  it('centres on the clear span it is in, or on the whole host', () => {
    const line = hostLine(refs, 'left');
    expect(centreOnHost(line, 5.5)).toBeCloseTo(5.55);
    expect(centreOnHost(line, 1)).toBeCloseTo(1.45);
    expect(centreOnHost(line, 5.5, true)).toBeCloseTo(4);
  });

  it('the nearest place within the tolerance', () => {
    const pts = hostSnapPoints(hostLine(refs, 'right'), 0.9);
    expect(nearestHostSnap(pts, 4.02, 0.05)?.reason).toBe('host: midpoint');
    expect(nearestHostSnap(pts, 2.2, 0.05)).toBeNull();
  });

  it('a move takes the places from its base point, and the Host snap wins with its reason', () => {
    const f = { start: { x: 0, y: 0 }, dir: { x: 0, y: 1 } };
    expect(alongToPlan(f, 2, 0.5)).toEqual({ x: -0.5, y: 2 });
    expect(planToAlong(f, { x: -0.5, y: 2 })).toBeCloseTo(2);
    const live = { placing: null, moving: { ids: ['x'], centre: { x: 1, y: 0 }, points: [{ point: { x: 4, y: 0 }, reason: 'host: midpoint' as const }] } };
    // Picked 0.2 m right of its middle: the cursor's place is the midpoint moved by as much.
    const pts = hostPointsFor({ x: 1.2, y: 0 }, true, live)!;
    expect(pts[0].point).toEqual({ x: 4.2, y: 0 });
    expect(hostPointsFor({ x: 1.2, y: 0 }, false, live)).toBeUndefined();
    const s = findSnap({ x: 4.21, y: 0.01 }, [], new SnapIndex([]), { tolerance: 0.1, modes: new Set<SnapMode>(['host', 'endpoint', 'midpoint']), hostPoints: pts });
    expect(s?.mode).toBe('host');
    expect(s?.reason).toBe('host: midpoint');
  });
});
