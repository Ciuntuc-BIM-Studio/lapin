import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer = { yes: true };
vi.mock('../../../engine/session', async (orig) => ({
  ...(await orig<typeof import('../../../engine/session')>()),
  execute: async (c: string, a: unknown) => { sent.push([c, a]); return null; },
  query: async () => null,
}));
vi.mock('../../../shell/prompts', async (orig) => ({ ...(await orig<typeof import('../../../shell/prompts')>()), confirmAction: async () => answer.yes }));

import { useSession } from '../../../engine/session';
import type { NodeDto } from '../../../engine/protocol';
import { deleteLayout, LAYOUT_CLASS, useSpaceLayout } from './tool';

const layout = (id: string, name: string) => ({ id, type: LAYOUT_CLASS, name, props: { text: '' }, editable: true } as unknown as NodeDto);

describe('Delete layout (architecture.deleteLayout)', () => {
  beforeEach(() => {
    sent.length = 0;
    useSession.setState({ error: null, nodes: new Map([['l1', layout('l1', 'Layout 1')], ['l2', layout('l2', 'Layout 2')]]) });
    useSpaceLayout.setState({ layoutId: 'l1' });
  });
  it('takes the layout shown away in one command, asked first, and goes on with the next one', async () => {
    await deleteLayout();
    expect(sent).toEqual([['architecture.deleteLayout', { id: 'l1' }]]);
    expect(useSpaceLayout.getState().layoutId).toBe('l2');
  });
  it('sends nothing when the question is cancelled', async () => {
    answer.yes = false;
    await deleteLayout();
    answer.yes = true;
    expect(sent).toEqual([]);
    expect(useSpaceLayout.getState().layoutId).toBe('l1');
  });
});
