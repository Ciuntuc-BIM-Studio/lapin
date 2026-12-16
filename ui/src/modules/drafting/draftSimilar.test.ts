/** Create similar for drafting (in-app report #235, decision 1196): each drafted shape's own command, set up like it. */
import { describe, expect, it } from 'vitest';
import { draftSimilar } from './draftSimilar';
import type { NodeDto } from '../../engine/protocol';

const node = (props: Record<string, unknown>): NodeDto => ({ id: 'd', type: 'IfcAnnotation', name: 'x', props: { predefinedType: 'DRAFT', viewId: 'v', ...props } } as unknown as NodeDto);

describe('Create similar on a drafted shape', () => {
  it('starts the command that draws it', () => {
    expect(draftSimilar(node({ shape: { type: 'line', a: [0, 0], b: [1, 0] } }))?.command).toBe('LINE');
    expect(draftSimilar(node({ shape: { type: 'spline', pts: [[0, 0], [1, 1], [2, 0]] } }))?.command).toBe('SPLINE');
    expect(draftSimilar(node({ shape: { type: 'circle', c: [0, 0], r: 1 } }))?.command).toBe('CIRCLE');
    expect(draftSimilar(node({ shape: { type: 'arc', c: [0, 0], r: 1, start: 0, end: 1 } }))?.command).toBe('ARC');
    expect(draftSimilar(node({ shape: { type: 'ellipse', c: [0, 0], m: [1, 0], ratio: 0.5 } }))?.command).toBe('ELLIPSE');
    expect(draftSimilar(node({ shape: { type: 'polyline', pts: [[0, 0], [1, 0], [1, 1]], closed: false } }))?.command).toBe('PLINE');
  });

  it('tells a rectangle (square to the axes or turned) from a polygon', () => {
    expect(draftSimilar(node({ shape: { type: 'polyline', pts: [[0, 0], [2, 0], [2, 1], [0, 1]], closed: true } }))).toMatchObject({ command: 'RECTANGLE', rectRotated: false });
    expect(draftSimilar(node({ shape: { type: 'polyline', pts: [[0, 0], [1, 1], [0, 2], [-1, 1]], closed: true } }))).toMatchObject({ command: 'RECTANGLE', rectRotated: true });
    expect(draftSimilar(node({ shape: { type: 'polyline', pts: [[0, 0], [2, 0], [3, 1], [0, 1]], closed: true } }))?.command).toBe('PLINE');
    expect(draftSimilar(node({ shape: { type: 'polyline', pts: [[0, 0], [2, 0], [2, 1], [0, 1]], closed: true, bulges: [0, 0.5, 0, 0] } }))?.command).toBe('PLINE');
  });

  it('takes its layer, role, fill and own pen; a hatch its pattern and scale', () => {
    const s = draftSimilar(node({ shape: { type: 'spline', pts: [[0, 0], [1, 1], [2, 0]], closed: true }, layer: 'A-DET', role: 'profile', color: '#ff0000', weight: 0.35, lineType: 'dashed', infill: { pattern: 'ANSI31', scale: 2, angle: 45, background: '#eeeeee' } }));
    expect(s).toEqual({ command: 'SPLINE', layer: 'A-DET', role: 'profile', fill: { pattern: 'ANSI31', scale: 2, angle: 45, background: '#eeeeee' }, pen: { color: '#ff0000', weight: 0.35, lineType: 'dashed' } });
    // A see-through fill keeps its opacity (in-app report #257, decision 2180).
    expect(draftSimilar(node({ shape: { type: 'circle', c: [0, 0], r: 1 }, infill: { pattern: 'SOLID', background: '#3366cc', fillOpacity: 50 } }))?.fill).toEqual({ pattern: 'SOLID', background: '#3366cc', fillOpacity: 50 });
    // A wipeout stays one, with its own frame (in-app report #310).
    expect(draftSimilar(node({ shape: { type: 'polyline', pts: [[0, 0], [1, 0], [1, 1]], closed: true }, infill: { pattern: 'SOLID', wipeout: true, frame: 'on' } }))?.fill).toEqual({ pattern: 'SOLID', background: null, wipeout: true, frame: 'on' });
    expect(draftSimilar(node({ shape: { type: 'line', a: [0, 0], b: [1, 0] } }))).toEqual({ command: 'LINE', layer: '0', role: '', fill: null });
    expect(draftSimilar(node({ hatch: { pattern: 'CROSS', scale: 3, loops: [] }, layer: 'H' }))).toEqual({ command: 'HATCH', layer: 'H', pattern: 'CROSS', hatchScale: 3 });
  });

  it('leaves texts, dimensions and other classes to their own tools', () => {
    expect(draftSimilar({ ...node({}), props: { predefinedType: 'TEXT', text: 'a' } } as unknown as NodeDto)).toBeNull();
    expect(draftSimilar({ id: 'w', type: 'IfcWall', name: 'w', props: {} } as unknown as NodeDto)).toBeNull();
  });
});
