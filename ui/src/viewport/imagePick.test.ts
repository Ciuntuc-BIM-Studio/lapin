/** A placed picture (LapinViewImage): its mark is a hairline round its corners, so a click inside must take it too, last. */

import { describe, expect, it } from 'vitest';
import type { NodeDto, RenderItem } from '../engine/protocol';
import { pickDrawing, pickDrawingAll } from './drawingPick';
import { pickAllAt, pickAt, type Mark } from './planPick';

const node = (id: string, type: string): NodeDto => ({ id, type, name: id, props: {} } as unknown as NodeDto);
const nodes = new Map([['img', node('img', 'LapinViewImage')], ['line', node('line', 'IfcAnnotation')], ['w', node('w', 'IfcWall')]]);
// The picture 0..4 × 0..3 as the engine draws its hairline: four segments.
const picture: Mark = { id: 'img', segments: [0, 0, 4, 0, 4, 0, 4, 3, 4, 3, 0, 3, 0, 3, 0, 0] };
const line: Mark = { id: 'line', segments: [1, 1, 3, 1] };
const P = (x: number, y: number) => ({ x, y });

describe('a click inside a placed picture', () => {
  it('takes it in a plan, and on its edge', () => {
    expect(pickAt(P(2, 1.5), 0.05, [], nodes, [picture])?.id).toBe('img');
    expect(pickAt(P(4, 1.5), 0.05, [], nodes, [picture])?.id).toBe('img');
    expect(pickAt(P(5, 1.5), 0.05, [], nodes, [picture])).toBeNull();
  });
  it('gives way to a line or an element over it in a plan', () => {
    expect(pickAt(P(2, 1), 0.05, [], nodes, [picture, line])?.id).toBe('line');
    const wall = { nodeId: 'w', plan: [{ kind: 'cut', closed: true, points: [1, 1, 3, 1, 3, 2, 1, 2] }] } as unknown as RenderItem;
    expect(pickAt(P(2, 1.5), 0.05, [wall], nodes, [picture])?.id).toBe('w');
  });
  it('is listed last by Tab in a plan', () => {
    expect(pickAllAt(P(2, 1), 0.05, [], nodes, [picture, line])).toEqual(['line', 'img']);
  });
  it('takes it in a drafting view or a section, after lines', () => {
    expect(pickDrawing(P(2, 1.5), 0.05, [picture], nodes)).toBe('img');
    expect(pickDrawing(P(2, 1), 0.05, [picture, line], nodes)).toBe('line');
    expect(pickDrawing(P(5, 1.5), 0.05, [picture], nodes)).toBeNull();
    expect(pickDrawingAll(P(2, 1), 0.05, [picture, line], nodes)).toEqual(['line', 'img']);
  });
});
