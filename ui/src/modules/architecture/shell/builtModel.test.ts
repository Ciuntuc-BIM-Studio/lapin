import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../../../engine/protocol';
import { useSession } from '../../../engine/session';
import { useLooks } from '../../../platform/looks';
import { enterScope, exitScope } from '../../../platform/scope';
import { refreshScopeHidden, useScopeHidden } from '../../../platform/scopeHidden';
import { withScopeHidden } from '../../../viewport/viewTemporary';
import { builtIds, useBuiltModel } from './builtModel';
import { setBuiltModel } from './tool';

const node = (id: string, type: string, props: Record<string, unknown> = {}): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);
const rel = (id: string, relating: string, related: string[]): RelationDto => ({ id, class: 'IfcRelAssignsToGroup', relating, related } as unknown as RelationDto);

function model() {
  const nodes = new Map<string, NodeDto>([
    ['g', node('g', 'IfcGroup', { shell: 's1' })], ['g2', node('g2', 'IfcGroup', { shell: 's2' })],
    ['w1', node('w1', 'IfcWall')], ['w2', node('w2', 'IfcWall')], ['other', node('other', 'IfcWall')], ['old', node('old', 'IfcSlab', { spaceLayout: { layout: 'shell:s1' } })],
    ['w3', node('w3', 'IfcWall')],
  ]);
  const relations = new Map<string, RelationDto>([['r1', rel('r1', 'g', ['w1', 'w2'])], ['r2', rel('r2', 'g2', ['w3'])]]);
  return { nodes, relations };
}

describe('the shell\'s built model while editing (decision 3815)', () => {
  beforeEach(async () => {
    await exitScope(false);
    useBuiltModel.setState({ mode: 'hidden' });
    useSession.setState(model() as never);
  });

  it('is its group\'s members and the elements marked with its layout, not another shell\'s', () => {
    const { nodes, relations } = model();
    expect(builtIds('s1', nodes, relations).sort()).toEqual(['old', 'w1', 'w2']);
    expect(builtIds('s2', nodes, relations)).toEqual(['w3']);
  });

  it('is hidden in 3D and in plans while the scope is on, apart from the user\'s own hide, and given back on leaving', async () => {
    enterScope({ id: 'shell:s1', label: 'S', includes: () => false, hides: (n, r) => (useBuiltModel.getState().mode === 'hidden' ? builtIds('s1', n, r) : []) });
    expect(useScopeHidden.getState().ids).toEqual(['old', 'w1', 'w2']);
    expect(useLooks.getState().looks.w1?.hidden).toBe(true);
    expect(useLooks.getState().looks.other).toBeUndefined();
    // The plan's drawing is asked with them added to the view's own temporary hide.
    expect(withScopeHidden({ hidden: ['x', 'w1'], isolated: null, reveal: false }, useScopeHidden.getState().ids)?.hidden).toEqual(['x', 'w1', 'old', 'w2']);
    expect(withScopeHidden(undefined, [])).toBeUndefined();
    await exitScope(false);
    expect(useScopeHidden.getState().ids).toEqual([]);
    expect(useLooks.getState().looks.w1).toBeUndefined();
  });

  it('shows the built model faded when the ribbon\'s choice says so, and hides it again', () => {
    enterScope({ id: 'shell:s1', label: 'S', includes: () => false, hides: (n, r) => (useBuiltModel.getState().mode === 'hidden' ? builtIds('s1', n, r) : []) });
    setBuiltModel('faded');
    expect(useScopeHidden.getState().ids).toEqual([]);
    expect(useLooks.getState().looks.w1).toBeUndefined();
    setBuiltModel('hidden');
    expect(useScopeHidden.getState().ids).toEqual(['old', 'w1', 'w2']);
    refreshScopeHidden();
  });

  it('follows the model while it is on: an element built meanwhile is hidden too', () => {
    enterScope({ id: 'shell:s1', label: 'S', includes: () => false, hides: (n, r) => builtIds('s1', n, r) });
    const { nodes, relations } = model();
    nodes.set('w9', node('w9', 'IfcWall'));
    useSession.setState({ nodes, relations: new Map([...relations, ['r3', rel('r3', 'g', ['w1', 'w2', 'w9'])]]) } as never);
    expect(useScopeHidden.getState().ids).toContain('w9');
  });
});
