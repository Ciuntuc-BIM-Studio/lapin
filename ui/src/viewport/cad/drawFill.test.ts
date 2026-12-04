import { describe, expect, it } from 'vitest';
import { drawFillArgs, fillKind, withFillKind } from './drawFill';

describe('the fill chosen before drawing (in-app report #226, decision 1124)', () => {
  it('goes with the shapes of PLINE, RECTANGLE, CIRCLE, ELLIPSE and SPLINE, never with LINE or ARC', () => {
    const fill = { pattern: 'lines45', scale: 2, angle: 30, background: '#ffeecc' };
    for (const c of ['PLINE', 'RECTANGLE', 'CIRCLE', 'ELLIPSE', 'SPLINE']) expect(drawFillArgs(c, fill)).toEqual({ pattern: 'LINES45', scale: 2, angle: 30, background: '#ffeecc' });
    expect(drawFillArgs('LINE', fill)).toBeNull();
    expect(drawFillArgs('ARC', fill)).toBeNull();
    expect(drawFillArgs(null, fill)).toBeNull();
    expect(drawFillArgs('PLINE', null)).toBeNull();
  });

  it('sends a solid fill as its pattern and its colour alone', () => {
    expect(drawFillArgs('RECTANGLE', { pattern: 'SOLID', scale: 3, angle: 10 })).toEqual({ pattern: 'SOLID' });
    expect(drawFillArgs('RECTANGLE', { pattern: 'SOLID', background: '#336699' })).toEqual({ pattern: 'SOLID', background: '#336699' });
  });

  it('switches between none, solid and hatch, a hatch keeping its pattern and a solid its colour', () => {
    expect(withFillKind(null, 'none')).toBeNull();
    const solid = withFillKind(null, 'solid');
    expect(solid).toEqual({ pattern: 'SOLID', background: null });
    expect(fillKind(solid)).toBe('solid');
    const hatch = withFillKind(solid, 'hatch');
    expect(hatch).toEqual({ pattern: 'LINES45', scale: 1, angle: 0, background: null });
    expect(fillKind(hatch)).toBe('hatch');
    expect(withFillKind({ pattern: 'ANSI31', scale: 2, angle: 0 }, 'hatch')?.pattern).toBe('ANSI31');
    expect(withFillKind({ pattern: 'SOLID', background: '#336699' }, 'solid')).toEqual({ pattern: 'SOLID', background: '#336699' });
    expect(fillKind(null)).toBe('none');
  });
});
