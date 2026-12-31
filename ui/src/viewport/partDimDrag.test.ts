import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto } from '../engine/protocol';

const execute = vi.fn(async () => null);
vi.mock('../engine/session', () => ({ execute: (...a: unknown[]) => execute(...(a as [])) }));

const { movePartDim, partDimAt, partDimItems, partDimKey, partDimMoved } = await import('./partDimDrag');

const view = (props: Record<string, unknown>): NodeDto => ({ id: 'v', type: 'LapinView', name: 'Part · Front', props } as unknown as NodeDto);
const marks = [
  { id: 'beam1', segments: [0, 0, 2, 0] },
  { id: 'v:partdim:overall:x', segments: [0, -0.2, 2, -0.2] },
  { id: 'v:partdim:holes:chain', segments: [0, 0.5, 2, 0.5] },
  { id: 'v:partdim:holes:tags', segments: [0.3, 0.1, 0.4, 0.1] },
  { id: 'other:partdim:overall:x', segments: [0, -0.21, 2, -0.21] },
];

describe("a part's dimension strings dragged on its element view (decision 582)", () => {
  beforeEach(() => execute.mockClear());

  it('reads the key of the view\'s own strings, not the runs\' labels nor another view\'s', () => {
    expect(partDimKey('v', 'v:partdim:holes:chain')).toBe('holes:chain');
    expect(partDimKey('v', 'v:partdim:holes:tags')).toBeNull();
    expect(partDimKey('v', 'other:partdim:overall:x')).toBeNull();
    expect(partDimKey('v', 'beam1')).toBeNull();
  });

  it('takes the string whose line is nearest under the cursor', () => {
    expect(partDimAt('v', { x: 1, y: -0.19 }, 0.05, marks)?.key).toBe('overall:x');
    expect(partDimAt('v', { x: 1, y: 0.48 }, 0.05, marks)?.key).toBe('holes:chain');
    expect(partDimAt('v', { x: 1, y: 0.2 }, 0.05, marks)).toBeNull();
  });

  it('moves it by the drag, one command, and nothing when it did not move', () => {
    void movePartDim('v', 'holes:chain', { x: 0, y: 0.25 });
    expect(execute).toHaveBeenCalledWith('drawing.moveDimension', { viewId: 'v', key: 'holes:chain', by: [0, 0.25] });
    execute.mockClear();
    expect(movePartDim('v', 'holes:chain', { x: 0, y: 0 })).toBeNull();
    expect(execute).not.toHaveBeenCalled();
  });

  it('offers to put a moved string back, only when it was moved', () => {
    const moved = view({ of: { element: 'e', role: 'front' }, partDimMoves: { 'holes:chain': [0, 0.25] } });
    expect(partDimMoved(moved, 'holes:chain')).toBe(true);
    expect(partDimItems('v', 'overall:x', moved)).toEqual([]);
    const items = partDimItems('v', 'holes:chain', moved);
    expect(items.map((i) => i.label)).toEqual(['Dimension back in its place']);
    items[0].onSelect?.();
    expect(execute).toHaveBeenCalledWith('drawing.moveDimension', { viewId: 'v', key: 'holes:chain', reset: true });
  });
});
