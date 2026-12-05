import { describe, expect, it } from 'vitest';
import { ctrlPick, letterArrow, letterAxis, path3dArgs, toggleEdge, withEdge } from './path3dModel';

const P = (x: number, y: number, z: number) => ({ x, y, z });

/** Forum topic 381 (decisions 1177–1178): X, Y, Z locks, edges taken whole, the 3D path's arguments. */
describe('drawing in space', () => {
  it('X, Y and Z lock red, green and blue only while nothing is typed', () => {
    expect(letterAxis('x', '')).toBe('red');
    expect(letterAxis('Y', '')).toBe('green');
    expect(letterAxis('z', ' ')).toBe('blue');
    expect(letterAxis('x', '5')).toBeNull();
    expect(letterAxis('z', '', { ctrlKey: true })).toBeNull();
    expect(letterAxis('a', '')).toBeNull();
    expect(letterArrow('z', '')).toBe('ArrowUp');
    expect(letterArrow('x', '')).toBe('ArrowRight');
  });

  it('adds an edge whole, from its end nearer the last point', () => {
    expect(withEdge([], P(0, 0, 0), P(1, 0, 0))).toEqual([P(0, 0, 0), P(1, 0, 0)]);
    // The edge's far end given first: it is joined by its near end, not repeated.
    expect(withEdge([P(0, 0, 0), P(1, 0, 0)], P(1, 0, 3), P(1, 0, 0))).toEqual([P(0, 0, 0), P(1, 0, 0), P(1, 0, 3)]);
    expect(withEdge([P(0, 0, 0)], P(5, 0, 0), P(6, 0, 0))).toEqual([P(0, 0, 0), P(5, 0, 0), P(6, 0, 0)]);
  });

  it('picks an edge once, either way round, and a second click unpicks it', () => {
    const one = toggleEdge([], P(0, 0, 0), P(1, 0, 0));
    expect(one).toHaveLength(1);
    expect(toggleEdge(one, P(1, 0, 0), P(0, 0, 0))).toEqual([]);
  });

  it('gives the 3D path its points, closed when back on the first, or the edges', () => {
    expect(path3dArgs({ pts: [P(0, 0, 0)] })).toBeNull();
    expect(path3dArgs({ pts: [P(0, 0, 0), P(1, 0, 0)], smooth: true })).toEqual({ points: [[0, 0, 0], [1, 0, 0]], smooth: true });
    expect(path3dArgs({ pts: [P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 0, 0)] })).toEqual({ points: [[0, 0, 0], [1, 0, 0], [1, 1, 0]], closed: true });
    expect(path3dArgs({ edges: [[P(0, 0, 0), P(1, 0, 0)]] })).toEqual({ edges: [[[0, 0, 0], [1, 0, 0]]] });
  });

  it('Ctrl+click takes the edge under the cursor whole, else the face\'s boundary', () => {
    const edge = { a: { x: 0, y: 0 }, b: { x: 2, y: 0 } };
    expect(ctrlPick({ kind: 'On edge', edge }, null)).toEqual({ kind: 'edge', a: edge.a, b: edge.b });
    const square = [{ x: 0, y: 0 }, { x: 1, y: 0 }, { x: 1, y: 1 }];
    expect(ctrlPick({ kind: 'On face' }, square)).toEqual({ kind: 'face', pts: square });
    expect(ctrlPick({ kind: 'On face' }, null)).toBeNull();
  });
});
