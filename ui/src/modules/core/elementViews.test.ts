import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer: { v: Record<string, unknown> | null } = { v: null };
vi.mock('../../engine/session', async (orig) => ({
  ...(await orig<typeof import('../../engine/session')>()),
  execute: async (c: string, a: unknown) => { sent.push([c, a]); return { id: 'new' }; },
  query: async () => ({ roles: [{ role: 'front', title: 'Front' }, { role: 'iso', title: 'Iso' }], views: [{ id: 'v1', role: 'front', name: 'Beam · Front' }] }),
}));
vi.mock('../../shell/AskBox', async (orig) => ({ ...(await orig<typeof import('../../shell/AskBox')>()), ask: async () => answer.v }));

import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { elementViewChoices, openElementViews } from './elementViews';

describe("an element's views (elementView.roles)", () => {
  beforeEach(() => { sent.length = 0; });
  it('lists the views it has, then the roles it has none of, by their titles', () => {
    expect(elementViewChoices({ roles: [{ role: 'front', title: 'Front' }, { role: 'top', title: 'Top' }], views: [{ id: 'v1', role: 'front', name: 'B · Front' }] }))
      .toEqual([{ value: 'view:v1', label: 'B · Front' }, { value: 'role:top', label: 'Top' }]);
  });
  it('opens a view it has, and makes a new one first (elementView.create), an iso in 3D', async () => {
    answer.v = { pick: 'view:v1' };
    useSession.setState({ nodes: new Map([['v1', { id: 'v1', type: 'LapinView', name: 'v1', props: { kind: 'section' } } as unknown as NodeDto], ['new', { id: 'new', type: 'LapinView', name: 'n', props: { kind: '3d' } } as unknown as NodeDto]]) });
    await openElementViews('b');
    expect(sent).toEqual([]);
    expect(useUi.getState()).toMatchObject({ view: 'drawing', drawingViewId: 'v1' });
    answer.v = { pick: 'role:iso' };
    await openElementViews('b');
    expect(sent).toEqual([['elementView.create', { element: 'b', role: 'iso' }]]);
    expect(useUi.getState()).toMatchObject({ view: '3d', view3dId: 'new' });
  });
});
