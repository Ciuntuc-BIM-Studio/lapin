/** Add, Subtract, Intersect and Merge for drafted shapes (in-app report #234, decision 1194): what the interface hands the engine. */
import { beforeEach, describe, expect, it, vi } from 'vitest';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: { getState: vi.fn(), setState: vi.fn(), subscribe: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { draftedShapes, runShapeOp, shapeOpItems, shapesProblem, subtractSteps } from './shapeBooleans';
import { useUi } from '../../app/store';
import type { NodeDto } from '../../engine/protocol';

const n = (id: string, props: Record<string, unknown>, type = 'IfcAnnotation'): [string, NodeDto] => [id, { id, type, name: id, props: { viewId: 'v', ...props } } as unknown as NodeDto];
const nodes = new Map<string, NodeDto>([
  n('a', { predefinedType: 'DRAFT', shape: { type: 'polyline', pts: [[0, 0], [1, 0], [1, 1]], closed: true } }),
  n('b', { predefinedType: 'DRAFT', shape: { type: 'circle', c: [1, 1], r: 0.5 } }),
  n('h', { predefinedType: 'DRAFT', hatch: { pattern: 'SOLID', loops: [] } }),
  n('t', { predefinedType: 'TEXT', text: 'x' }),
  n('w', {}, 'IfcWall'),
]);

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockResolvedValue({ ids: ['a'] });
  engine.useSession.getState.mockReturnValue({ nodes, error: null });
  useUi.setState({ selected: [], selection: null });
});

describe('the shapes taken', () => {
  it('are the drafted shapes, in the order picked; hatches, texts and elements are left out', () => {
    expect(draftedShapes(['b', 'h', 'a', 't', 'w'], nodes)).toEqual(['b', 'a']);
  });
  it('are two or more (Merge: one or more)', () => {
    expect(shapesProblem('union', ['a'])).not.toBeNull();
    expect(shapesProblem('subtract', ['a', 'b'])).toBeNull();
    expect(shapesProblem('merge', ['a'])).toBeNull();
    expect(shapesProblem('merge', [])).not.toBeNull();
  });
});

describe('running one', () => {
  it('asks the engine once, in the order picked (Subtract cuts the first), and selects the result', async () => {
    expect(await runShapeOp('subtract', ['b', 'h', 'a'])).toBe(true);
    expect(engine.execute).toHaveBeenCalledTimes(1);
    expect(engine.execute).toHaveBeenCalledWith('drafting.subtract', { ids: ['b', 'a'] });
    expect(useUi.getState().selected).toEqual(['a']);
  });
  it('asks nothing with fewer than two shapes', async () => {
    expect(await runShapeOp('union', ['a', 't'])).toBe(false);
    expect(engine.execute).not.toHaveBeenCalled();
  });
  it('is offered by the right-click menu with two shapes selected', () => {
    expect(shapeOpItems()).toEqual([]);
    useUi.setState({ selected: ['a', 'b'] });
    expect(shapeOpItems().map((i) => i.label)).toEqual(['Add shapes', 'Subtract shapes', 'Intersect shapes', 'Merge shapes']);
  });
});

/** SUBTRACT with nothing selected in 3D (decision 4223): the click's ray takes the element under it, target first, then the cutters. */
describe('subtract picked in 3D', () => {
  it('both steps take the element under the 3D ray', () => {
    const first = subtractSteps();
    expect(first.elementsIn3d).toBe(true);
    expect(first.element).toBeTypeOf('function');
    const second = first.element!('wall') as { elementsIn3d?: boolean; element?: (id: string) => unknown };
    expect(useUi.getState().selected).toEqual(['wall']);
    expect(second.elementsIn3d).toBe(true);
    second.element!('cyl');
    expect(useUi.getState().selected).toEqual(['wall', 'cyl']);
  });
});
