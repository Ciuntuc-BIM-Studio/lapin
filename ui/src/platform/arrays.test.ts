import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { useUi } from '../app/store';
import { useScope } from './scope';
import { pickTarget, shownSelection } from './groups';
import { assemblyPath } from './assemblies';
import { arrayItemOf, openArrayOf, sourceEdit } from './arrays';
import { doubleClickEdit } from '../viewport/doubleClickEdit';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, parentId: null, px: 0, py: 0, props: props as NodeDto['props'], editable: true, module: null, storeyId: null });

/** An array of walls (w0 the source, w1, w2) and an array of groups (g0 of a0 + b0, g1 of a1 + b1), and a wall on its own. */
function model(overrides: string[][] = [[], [], []]) {
  const walls = node('arr', 'LapinArray', { items: [{ ids: ['w0'] }, { ids: ['w1'], overrides: overrides[1] }, { ids: ['w2'], overrides: overrides[2] }] });
  const groups = node('garr', 'LapinArray', { items: [{ ids: ['g0'] }, { ids: ['g1'], overrides: [] }] });
  const nodes = new Map<string, NodeDto>([['arr', walls], ['garr', groups], ['lone', node('lone', 'IfcWall')]]);
  for (const id of ['w0', 'w1', 'w2', 'a0', 'b0', 'a1', 'b1']) nodes.set(id, node(id, 'IfcWall'));
  for (const id of ['g0', 'g1']) nodes.set(id, node(id, 'IfcGroup'));
  const relations = new Map<string, RelationDto>([
    ['r0', { id: 'r0', class: 'IfcRelAssignsToGroup', relating: 'g0', related: ['a0', 'b0'] }],
    ['r1', { id: 'r1', class: 'IfcRelAssignsToGroup', relating: 'g1', related: ['a1', 'b1'] }],
  ]);
  useSession.setState({ nodes, relations });
}

beforeEach(() => {
  model();
  useScope.setState({ scope: null });
  useUi.setState({ selected: [], selection: null, notice: null });
});

describe('an array is picked as one (decision 1183)', () => {
  it('a click on any item, or on a member of an item that is a group, picks the array; an element on its own picks itself', () => {
    expect(pickTarget('w2')).toBe('arr');
    expect(pickTarget('w0')).toBe('arr');
    expect(pickTarget('b1')).toBe('garr');
    expect(pickTarget('lone')).toBe('lone');
    expect([...shownSelection(['garr'])].sort()).toEqual(['a0', 'a1', 'b0', 'b1', 'g0', 'g1', 'garr']);
    expect(arrayItemOf('a1')).toEqual({ array: 'garr', index: 1, root: 'g1' });
  });

  it('drilled, the array is the top of its items\' chain', () => {
    expect(assemblyPath('w1')).toEqual(['arr', 'w1']);
    expect(assemblyPath('b0')).toEqual(['garr', 'g0', 'b0']);
  });
});

describe('the array\'s edit mode', () => {
  it('a double click opens it with the item clicked; inside, items are picked one by one, a group item whole', () => {
    expect(doubleClickEdit('w1', 'plan')).toBe(true);
    const scope = useScope.getState().scope!;
    expect(scope.id).toBe('arr');
    expect(scope.kind).toBe('Array');
    expect(useUi.getState().selection).toBe('w1');
    expect(pickTarget('w2')).toBe('w2');
    expect(scope.includes(node('w0', 'IfcWall'))).toBe(true);
    expect(scope.includes(node('lone', 'IfcWall'))).toBe(false);
    useScope.setState({ scope: null });
    expect(openArrayOf('a1')).toBe(true);
    expect(useUi.getState().selection).toBe('g1');
    expect(pickTarget('b0')).toBe('g0');
  });

  it('a command on the source alone is sent as an edit of the source; one on a copy, a deletion or the array\'s own are not', () => {
    const args = { id: 'w0', thickness: 0.3 };
    expect(sourceEdit('architecture.updateWall', args)).toBeNull();
    openArrayOf('w0');
    expect(sourceEdit('architecture.updateWall', args)).toEqual({ command: 'array.editSource', args: { id: 'arr', command: 'architecture.updateWall', args } });
    expect(sourceEdit('architecture.updateWall', { id: 'w1' })).toBeNull();
    expect(sourceEdit('element.transform', { ids: ['w0', 'w1'], op: 'move' })).toBeNull();
    expect(sourceEdit('element.delete', { ids: ['w0'] })).toBeNull();
    expect(sourceEdit('array.update', { id: 'w0', count: 4 })).toBeNull();
    const batch = { steps: [{ command: 'architecture.updateWall', args: { id: 'w0', x2: 4 } }, { command: 'element.update', args: { ids: ['w0'], attrs: {} } }] };
    expect(sourceEdit('edit.batch', batch)?.command).toBe('array.editSource');
    expect(sourceEdit('edit.batch', { steps: [...batch.steps, { command: 'element.update', args: { ids: ['lone'] } }] })).toBeNull();
  });

  it('a copy that comes to differ from the array is said in the status bar', () => {
    openArrayOf('w2');
    model([[], [], ['thickness']]);
    expect(useUi.getState().notice).toBe('Item 3 now differs from the array');
  });
});
