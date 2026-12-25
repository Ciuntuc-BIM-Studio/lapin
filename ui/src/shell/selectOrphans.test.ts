import { beforeEach, describe, expect, it, vi } from 'vitest';

const asked: [string, unknown][] = [];
const answer: { ids: string[] | null } = { ids: null };
vi.mock('../engine/session', async (orig) => ({ ...(await orig<typeof import('../engine/session')>()), query: async (q: string, a: unknown) => { asked.push([q, a]); return answer.ids; } }));

import { useUi } from '../app/store';
import { selectOrphans, viewHideItems } from './viewHideMenu';

describe('Select orphan dimensions (drafting.orphans)', () => {
  beforeEach(() => { asked.length = 0; useUi.setState({ selected: [], selection: null }); });
  it("is in every 2D view's right-click menu", () => {
    expect(viewHideItems('plan:s1').map((i) => i.label)).toContain('Select orphan dimensions');
    expect(viewHideItems(null)).toEqual([]);
  });
  it("selects the view's dimensions that lost their references, and leaves the selection when there are none", async () => {
    answer.ids = ['d1', 'd2'];
    await selectOrphans('plan:s1');
    expect(asked).toEqual([['drafting.orphans', { viewId: 'plan:s1' }]]);
    expect(useUi.getState().selected).toEqual(['d1', 'd2']);
    useUi.setState({ selected: ['w1'] });
    answer.ids = [];
    await selectOrphans('plan:s1');
    expect(useUi.getState().selected).toEqual(['w1']);
  });
});
