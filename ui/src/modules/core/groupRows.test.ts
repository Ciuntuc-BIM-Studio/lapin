import { describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../../engine/protocol';
import { groupRows, isNamed, linkMode, linkPatch, viewRows } from './groupRows';

const node = (id: string, type: string, name: string, props: Record<string, unknown> = {}): NodeDto =>
  ({ id, type, name, parentId: null, px: 0, py: 0, props, editable: true, module: null, storeyId: null }) as NodeDto;
const rel = (id: string, relating: string, related: string[]): RelationDto => ({ id, class: 'IfcRelAssignsToGroup', relating, related });

describe('the Group Manager (in-app report #269)', () => {
  it('tells a named group from a numbered one', () => {
    expect(isNamed('Trees')).toBe(true);
    expect(isNamed('Group 12')).toBe(false);
    expect(isNamed('Group 12b')).toBe(true);
  });

  it('lists named groups first by name, then the numbered ones by number, the view\'s own display over the project\'s', () => {
    const nodes = new Map([
      ['g10', node('g10', 'IfcGroup', 'Group 10')], ['g2', node('g2', 'IfcGroup', 'Group 2', { display: 'grey' })],
      ['t', node('t', 'IfcGroup', 'trees', { display: 'hidden' })], ['b', node('b', 'IfcGroup', 'Bushes')],
      ['v', node('v', 'LapinView', 'Plan', { groupDisplay: { t: 'visible', g10: 'pink' } })],
    ]);
    const relations = new Map([['r1', rel('r1', 't', ['w1', 'w2'])], ['r2', rel('r2', 'b', ['w3'])]]);
    const rows = groupRows(nodes, relations, 'v');
    expect(rows.map((r) => r.name)).toEqual(['Bushes', 'trees', 'Group 2', 'Group 10']);
    const t = rows.find((r) => r.id === 't')!;
    expect(t).toMatchObject({ named: true, members: 2, display: 'hidden', viewDisplay: 'visible', shown: 'visible' });
    // A value it cannot read is the project's.
    expect(rows.find((r) => r.id === 'g10')).toMatchObject({ viewDisplay: null, shown: 'visible' });
    expect(rows.find((r) => r.id === 'g2')).toMatchObject({ display: 'grey', shown: 'grey' });
    // Without a view, the project's alone.
    expect(groupRows(nodes, relations, null).find((r) => r.id === 't')!.shown).toBe('hidden');
  });

  it('reads the project 3D view\'s own displays from the project', () => {
    const nodes = new Map([['p', node('p', 'IfcProject', 'P', { view3d: { groupDisplay: { g: 'grey' } } })]]);
    expect(viewRows(nodes, '3d')).toEqual({ g: 'grey' });
    expect(viewRows(nodes, null)).toEqual({});
  });

  it('maps a link\'s Shown and Halftone to Visible, Grey and Invisible, and back', () => {
    expect(linkMode(node('l', 'LapinLink', 'a', { visible: true, halftone: false }))).toBe('visible');
    expect(linkMode(node('l', 'LapinLink', 'a', { visible: true, halftone: true }))).toBe('grey');
    expect(linkMode(node('l', 'LapinLink', 'a', { visible: false, halftone: true }))).toBe('hidden');
    expect(linkPatch('hidden')).toEqual({ visible: false });
    expect(linkPatch('grey')).toEqual({ visible: true, halftone: true });
    expect(linkPatch('visible')).toEqual({ visible: true, halftone: false });
  });
});
