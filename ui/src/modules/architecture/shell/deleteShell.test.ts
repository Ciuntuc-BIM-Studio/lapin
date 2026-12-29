import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer = { yes: true };
vi.mock('../../../engine/session', async (orig) => ({
  ...(await orig<typeof import('../../../engine/session')>()),
  execute: async (c: string, a: unknown) => { sent.push([c, a]); return null; },
}));
vi.mock('../../../shell/prompts', async (orig) => ({ ...(await orig<typeof import('../../../shell/prompts')>()), confirmAction: async () => answer.yes }));

import { useSession } from '../../../engine/session';
import type { NodeDto } from '../../../engine/protocol';
import { groupKindOf } from '../../../platform/groups';
import { deleteShellOf, registerShellKeys } from './tool';

const node = (id: string, type: string, props: Record<string, unknown> = {}) => ({ id, type, name: id === 's1' ? 'House' : id, props, editable: true } as unknown as NodeDto);

describe('Delete shell, keep what it built (architecture.deleteShell)', () => {
  const group = node('g1', 'IfcGroup', { shell: 's1' });
  beforeEach(() => {
    sent.length = 0;
    useSession.setState({ nodes: new Map([['s1', node('s1', 'LapinShell')], ['g1', group]]) });
  });
  it("is offered on the shell's group, beside Explode, and deletes the shell the group was built by, asked first", async () => {
    registerShellKeys();
    expect(groupKindOf(group)?.remove?.label).toBe('Delete shell, keep what it built');
    await deleteShellOf(group);
    expect(sent).toEqual([['architecture.deleteShell', { id: 's1' }]]);
  });
  it('sends nothing when cancelled, or for a group no shell built', async () => {
    answer.yes = false;
    await deleteShellOf(group);
    answer.yes = true;
    await deleteShellOf(node('g2', 'IfcGroup'));
    expect(sent).toEqual([]);
  });
});
