import { describe, expect, it } from 'vitest';
import { drawFillArgs, fillKind, withFillKind, withFillUnits } from './drawFill';

describe('the fill chosen before drawing (in-app report #226, decision 1124)', () => {
  it('goes with the shapes of PLINE, RECTANGLE, CIRCLE, ELLIPSE and SPLINE, never with LINE or ARC', () => {
    const fill = { pattern: 'lines45', scale: 2, angle: 30, background: '#ffeecc' };
    for (const c of ['PLINE', 'RECTANGLE', 'CIRCLE', 'ELLIPSE', 'POLYGON', 'SPLINE']) expect(drawFillArgs(c, fill)).toEqual({ pattern: 'LINES45', scale: 2, angle: 30, background: '#ffeecc' });
    expect(drawFillArgs('LINE', fill)).toBeNull();
    expect(drawFillArgs('ARC', fill)).toBeNull();
    expect(drawFillArgs(null, fill)).toBeNull();
    expect(drawFillArgs('PLINE', null)).toBeNull();
  });

  it('sends a solid fill as its pattern and its colour alone', () => {
    expect(drawFillArgs('RECTANGLE', { pattern: 'SOLID', scale: 3, angle: 10 })).toEqual({ pattern: 'SOLID' });
    expect(drawFillArgs('RECTANGLE', { pattern: 'SOLID', background: '#336699' })).toEqual({ pattern: 'SOLID', background: '#336699' });
  });

  it('carries the fill’s opacity below 100 % (in-app report #257, decision 2180); 100 or none sends nothing', () => {
    expect(drawFillArgs('CIRCLE', { pattern: 'SOLID', background: '#336699', fillOpacity: 40 })).toEqual({ pattern: 'SOLID', background: '#336699', fillOpacity: 40 });
    expect(drawFillArgs('CIRCLE', { pattern: 'SOLID', fillOpacity: 100 })).toEqual({ pattern: 'SOLID' });
    expect(drawFillArgs('CIRCLE', { pattern: 'SOLID', fillOpacity: null })).toEqual({ pattern: 'SOLID' });
  });

  it('carries a wipeout and its own frame (in-app report #310)', () => {
    expect(drawFillArgs('PLINE', { pattern: 'SOLID', wipeout: true })).toEqual({ pattern: 'SOLID', wipeout: true });
    expect(drawFillArgs('RECTANGLE', { pattern: 'SOLID', wipeout: true, frame: 'on' })).toEqual({ pattern: 'SOLID', wipeout: true, frame: 'on' });
    expect(drawFillArgs('LINE', { pattern: 'SOLID', wipeout: true })).toBeNull();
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

describe('the fill bar\'s units (report #157, decision 1263)', () => {
  it('sends its units with the hatch, none for a solid fill', () => {
    expect(drawFillArgs('PLINE', { pattern: 'LINES45', scale: 50, units: 'model' })).toEqual({ pattern: 'LINES45', scale: 50, units: 'model' });
    expect(drawFillArgs('PLINE', { pattern: 'SOLID', units: 'model' })).toEqual({ pattern: 'SOLID' });
  });

  it('turns the scale by the view\'s so the hatch looks the same now: 1 on paper at 1:50 is 50 real, and back', () => {
    const real = withFillUnits({ pattern: 'LINES45', scale: 1 }, 'model', 'paper', 'model', 50);
    expect(real).toEqual({ pattern: 'LINES45', scale: 50, units: 'model' });
    expect(withFillUnits(real, 'paper', 'model', 'paper', 50)).toEqual({ pattern: 'LINES45', scale: 1, units: 'paper' });
    // The pattern's own units, which it already was in: the scale stays.
    expect(withFillUnits({ pattern: 'LINES45', scale: 2, units: 'paper' }, null, 'paper', 'paper', 100)).toEqual({ pattern: 'LINES45', scale: 2, units: null });
  });
});
