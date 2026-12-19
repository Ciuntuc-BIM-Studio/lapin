import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { useScope } from './scope';
import { addGroupKind, groupKindOf, groupOf, membersOf, openGroup, openGroupOf, pickTarget, pickTargets, shownSelection } from './groups';

const node = (id: string, type: string): NodeDto => ({ id, type, name: id, parentId: null, px: 0, py: 0, props: {}, editable: true, module: null, storeyId: null });

beforeEach(() => {
  const nodes = new Map([['g', node('g', 'IfcGroup')], ['a', node('a', 'IfcWall')], ['b', node('b', 'IfcWall')], ['c', node('c', 'IfcWall')]]);
  const relations = new Map<string, RelationDto>([['r', { id: 'r', class: 'IfcRelAssignsToGroup', relating: 'g', related: ['a', 'b'] }]]);
  useSession.setState({ nodes, relations });
  useScope.setState({ scope: null });
});

describe('groups in the interface', () => {
  it('a member picks its group; an element on its own picks itself', () => {
    expect(groupOf('a')).toBe('g');
    expect(membersOf('g')).toEqual(['a', 'b']);
    expect(pickTarget('a')).toBe('g');
    expect(pickTarget('c')).toBe('c');
    expect(pickTargets(['a', 'b', 'c'])).toEqual(['g', 'c']);
    expect([...shownSelection(['g'])].sort()).toEqual(['a', 'b', 'g']);
  });

  it('a group\'s members follow the relationships each diff brings, and a caller may change the list it gets (in-app report #265)', () => {
    const got = membersOf('g');
    got.push('x');
    expect(membersOf('g')).toEqual(['a', 'b']);
    expect(membersOf('a')).toEqual([]);
    // Two assignments to one group, in the relationships' order; a new map (a diff) is read again.
    const relations = new Map<string, RelationDto>([
      ['r', { id: 'r', class: 'IfcRelAssignsToGroup', relating: 'g', related: ['a'] }],
      ['s', { id: 's', class: 'IfcRelAggregates', relating: 'g', related: ['z'] }],
      ['t', { id: 't', class: 'IfcRelAssignsToGroup', relating: 'g', related: ['c', 'b'] }],
    ]);
    useSession.setState({ relations });
    expect(membersOf('g')).toEqual(['a', 'c', 'b']);
  });

  it('opened, its members are picked one by one and nothing outside it is', () => {
    openGroup('g');
    const scope = useScope.getState().scope!;
    expect(scope.label).toBe('g');
    expect(pickTarget('a')).toBe('a');
    expect(scope.includes(node('a', 'IfcWall'))).toBe(true);
    expect(scope.includes(node('c', 'IfcWall'))).toBe(false);
  });

  it('a module\'s kind of group (a shell\'s, decision 3811) picks as a group and opens in the module\'s own edit mode', () => {
    const shellGroup = { ...node('s', 'IfcGroup'), props: { shell: 'sh1' } };
    const nodes = new Map(useSession.getState().nodes);
    nodes.set('s', shellGroup);
    nodes.set('w', node('w', 'IfcWall'));
    const relations = new Map(useSession.getState().relations);
    relations.set('rs', { id: 'rs', class: 'IfcRelAssignsToGroup', relating: 's', related: ['w'] });
    useSession.setState({ nodes, relations });
    const opened: string[] = [];
    addGroupKind({ is: (n) => n.props.shell === 'sh1', open: (n) => opened.push(String(n.props.shell)), openLabel: 'Edit shell', ungroupLabel: 'Explode', classless: true });
    // A pick of its member selects the group, as any group's.
    expect(pickTarget('w')).toBe('s');
    expect(groupKindOf(shellGroup)?.openLabel).toBe('Edit shell');
    expect(groupKindOf(nodes.get('g'))).toBeUndefined();
    // A double-click on a member (or on the group) opens the shell, not the group's scope.
    expect(openGroupOf('w')).toBe(true);
    expect(openGroupOf('s')).toBe(true);
    expect(opened).toEqual(['sh1', 'sh1']);
    expect(useScope.getState().scope).toBeNull();
    // A plain group still opens its own scope.
    expect(openGroupOf('a')).toBe(true);
    expect(useScope.getState().scope?.id).toBe('g');
    // Nothing opens while a scope is open.
    expect(openGroupOf('w')).toBe(false);
  });
});
