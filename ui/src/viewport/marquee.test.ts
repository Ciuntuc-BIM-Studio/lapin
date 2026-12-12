import { describe, expect, it } from 'vitest';
import { hasArea, idsInMarquee, movedCorner, rectPoly, type Marquee } from './marquee';
import type { RegionTest } from './selectBox';

/** The Marquee (forum topic 488, decision 3131): its rectangle, its corners dragged, what it takes inside or crossing. */
describe('marquee', () => {
  const rect: Marquee = { viewId: 'plan:s1', poly: rectPoly({ x: 4, y: 3 }, { x: 0, y: 0 }), rect: true };
  // Three things in the view, as their segments: one wholly inside, one across its right side, one outside.
  const things: Record<string, [{ x: number; y: number }, { x: number; y: number }][]> = {
    inside: [[{ x: 1, y: 1 }, { x: 3, y: 1 }]],
    across: [[{ x: 3, y: 2 }, { x: 6, y: 2 }]],
    outside: [[{ x: 7, y: 7 }, { x: 9, y: 7 }]],
  };
  const inRegion = (takes: RegionTest) => Object.keys(things).filter((id) => takes(things[id]));

  it('is a rectangle anticlockwise from its lowest corner, whichever corners were clicked', () => {
    expect(rect.poly).toEqual([{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 4, y: 3 }, { x: 0, y: 3 }]);
  });

  it('takes what lies wholly inside it, or what touches it when crossing', () => {
    expect(idsInMarquee(rect, false, inRegion)).toEqual(['inside']);
    expect(idsInMarquee(rect, true, inRegion)).toEqual(['inside', 'across']);
  });

  it('keeps a rectangle square to the axes when a corner is dragged, and moves a polygon\'s corner alone', () => {
    const dragged = movedCorner(rect, 2, { x: 7, y: 5 });
    expect(dragged.poly).toEqual([{ x: 0, y: 0 }, { x: 7, y: 0 }, { x: 7, y: 5 }, { x: 0, y: 5 }]);
    // Dragged wider, the one across is now wholly inside.
    expect(idsInMarquee(dragged, false, inRegion)).toEqual(['inside', 'across']);
    const corner0 = movedCorner(rect, 0, { x: -1, y: -2 });
    expect(corner0.poly).toEqual([{ x: -1, y: -2 }, { x: 4, y: -2 }, { x: 4, y: 3 }, { x: -1, y: 3 }]);
    const poly: Marquee = { viewId: 'v', poly: [{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 2, y: 3 }], rect: false };
    expect(movedCorner(poly, 2, { x: 2, y: 5 }).poly).toEqual([{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 2, y: 5 }]);
    // The marquee given is left as it was.
    expect(rect.poly[2]).toEqual({ x: 4, y: 3 });
  });

  it('takes nothing without an area', () => {
    const flat: Marquee = { viewId: 'v', poly: [{ x: 0, y: 0 }, { x: 1, y: 1 }, { x: 2, y: 2 }], rect: false };
    expect(hasArea(flat.poly)).toBe(false);
    expect(idsInMarquee(flat, true, inRegion)).toEqual([]);
    expect(hasArea(rect.poly)).toBe(true);
  });
});
