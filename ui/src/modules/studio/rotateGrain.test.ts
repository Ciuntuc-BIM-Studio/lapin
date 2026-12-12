import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { grainRequest, isBoardNode, rotateGrainTool, turnedText } from './rotateGrain';

const node = (props: Record<string, unknown>) => ({ id: 'n', name: 'N', type: 'IfcFurniture', props } as unknown as NodeDto);

/** Rotate grain (decision 2880): what a click asks the engine, and what the tool is. */
describe('rotate grain', () => {
  it('turns the board clicked, at the point clicked', () => {
    expect(grainRequest({ id: 'a', point: [1, 2, 3], normal: [1, 0, 0] }, [], () => true)).toEqual({ ids: ['a'], point: [1, 2, 3], normal: [1, 0, 0] });
    // One selected (the same or another): still the board clicked only.
    expect(grainRequest({ id: 'a', point: [1, 2, 3] }, ['a'], () => true)).toEqual({ ids: ['a'], point: [1, 2, 3] });
    expect(grainRequest({ id: 'a' }, ['b', 'c'], () => true)).toEqual({ ids: ['a'] });
  });

  it('turns every selected board when the click is on one of several selected', () => {
    expect(grainRequest({ id: 'b', point: [0, 0, 0] }, ['a', 'b', 'w'], (id) => id !== 'w')).toEqual({ ids: ['a', 'b'] });
  });

  it('takes Studio solids and placed parts, not drafted shapes or plain elements', () => {
    expect(isBoardNode(node({ operation: 'part' }))).toBe(true);
    expect(isBoardNode(node({ operation: 'extrude', predefinedType: 'DRAFT' }))).toBe(false);
    expect(isBoardNode(node({}))).toBe(false);
    expect(isBoardNode(undefined)).toBe(false);
  });

  it('is a face tool that lights the board with its grain, and says what turned', () => {
    expect(rotateGrainTool.gesture).toEqual({ kind: 'face', types: ['*'], query: 'studio.grainAt' });
    expect(turnedText([{ board: 'Left side', grain: 'Horizontal' }])).toBe('Left side: grain horizontal.');
    expect(turnedText([{ board: 'A', grain: 'Vertical' }, { board: 'B', grain: 'Vertical' }])).toBe('Grain turned on 2 boards.');
  });
});
