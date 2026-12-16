import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { neighbourStorey, nextTraceReference, storeysByHeight, toggleTrace, traceShown, useTraceRef } from './traceReference';

const storey = (id: string, elevation: number): NodeDto => ({ id, type: 'IfcBuildingStorey', name: id, parentId: null, px: 0, py: 0, props: { elevation }, editable: true, module: null, storeyId: null }) as NodeDto;

describe('Trace (forum topics 436 and 270)', () => {
  beforeEach(() => useTraceRef.setState({ off: {}, toggleN: 0, cycleN: 0 }));

  it('hides and shows a plan\'s reference for the session, plan by plan', () => {
    expect(traceShown('p1')).toBe(true);
    toggleTrace('p1');
    expect(traceShown('p1')).toBe(false);
    expect(traceShown('p2')).toBe(true);
    toggleTrace('p1');
    expect(traceShown('p1')).toBe(true);
  });

  it('steps the reference below, above, none, skipping what a level lacks', () => {
    const nodes = new Map([['g', storey('g', 0)], ['f1', storey('f1', 3)], ['f2', storey('f2', 6)], ['b', storey('b', -3)]]);
    const levels = storeysByHeight(nodes);
    expect(levels.map((s) => s.id)).toEqual(['b', 'g', 'f1', 'f2']);
    expect(neighbourStorey(levels, 'g', 'below')).toBe('b');
    expect(neighbourStorey(levels, 'g', 'above')).toBe('f1');
    expect(neighbourStorey(levels, 'f2', 'above')).toBeNull();
    expect(nextTraceReference(levels, 'g', null)).toBe('b');
    expect(nextTraceReference(levels, 'g', 'b')).toBe('f1');
    expect(nextTraceReference(levels, 'g', 'f1')).toBeNull();
    // A level that is neither neighbour, or a view: back to the start, the level below.
    expect(nextTraceReference(levels, 'g', 'f2')).toBe('b');
    expect(nextTraceReference(levels, 'g', 'view-1')).toBe('b');
    // The top level has nothing above: below, none.
    expect(nextTraceReference(levels, 'f2', null)).toBe('f1');
    expect(nextTraceReference(levels, 'f2', 'f1')).toBeNull();
    // The lowest has nothing below: above, none.
    expect(nextTraceReference(levels, 'b', null)).toBe('g');
  });
});
