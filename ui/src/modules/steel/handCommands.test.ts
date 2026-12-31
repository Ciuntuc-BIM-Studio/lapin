import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer: { v: Record<string, unknown> | null } = { v: null };
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), execute: async (c: string, a: unknown) => { sent.push([c, a]); return { id: 'n1' }; } }));
vi.mock('../../shell/AskBox', async (orig) => ({ ...(await orig<typeof import('../../shell/AskBox')>()), ask: async () => answer.v }));

import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { addConnection, addNodeArgs } from './addNode';
import { flipMembers } from './SteelSection';
import { formOf, updateTypeArgs } from './SteelTypesDialog';

const m = (id: string, type = 'LapinSteelMember') => ({ id, type, name: id, props: {} } as unknown as NodeDto);

describe('steel by hand: Connection…, Flip section, a member type changed', () => {
  beforeEach(() => { sent.length = 0; });
  it('makes one connection of the kind asked on the members picked, in their order, the ends left to the engine', async () => {
    expect(addNodeArgs('eaves', ['c', 'r'])).toEqual({ kind: 'eaves', members: [{ id: 'c', end: 'auto' }, { id: 'r', end: 'auto' }] });
    useSession.setState({ nodes: new Map([['c', m('c', 'IfcColumn')], ['r', m('r')], ['w', m('w', 'IfcWall')]]) });
    useUi.setState({ selected: ['c', 'w', 'r'] });
    answer.v = { kind: 'cleat' };
    await addConnection();
    expect(sent).toEqual([['steel.addNode', addNodeArgs('cleat', ['c', 'r'])]]);
    expect(useUi.getState().selected).toEqual(['n1']);
    answer.v = null;
    await addConnection();
    expect(sent.length).toBe(1);
  });
  it('flips the members in one steel.flip', async () => {
    await flipMembers(['a', 'b']);
    expect(sent).toEqual([['steel.flip', { ids: ['a', 'b'] }]]);
  });
  it("sends a type's new section, and its name only when typed anew", () => {
    expect(updateTypeArgs('t', 'Member IPE 200', 'Member IPE 200', 'IPE 300')).toEqual({ id: 't', section: 'IPE 300' });
    expect(updateTypeArgs('t', 'Member IPE 200', ' Purlins ', 'IPE 300')).toEqual({ id: 't', section: 'IPE 300', name: 'Purlins' });
    const catalogue = [{ name: 'IPE 300', kind: 'I' }];
    expect(formOf({ name: 'IPE 300', kind: 'I' }, catalogue)).toEqual({ profile: 'IPE 300' });
    expect(formOf({ kind: 'RHS', depth: 0.2, width: 0.1, web: 0.006 }, catalogue)).toEqual({ kind: 'RHS', d: 0.2, w: 0.1, t: 0.006, lip: 0 });
    expect(formOf({ kind: 'outline' }, catalogue)).toBeNull();
  });
});
