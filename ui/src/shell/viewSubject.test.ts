import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
vi.mock('../engine/session', async (orig) => ({ ...(await orig<typeof import('../engine/session')>()), execute: async (c: string, a: unknown) => { sent.push([c, a]); return {}; } }));

import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import { useViewTemporary } from '../viewport/viewTemporary';
import { keepIsolate, sketchPlaneItems, viewSubjectItems } from './viewHideMenu';

const view = (id: string, props: Record<string, unknown>): NodeDto => ({ id, type: 'LapinView', name: id, storeyId: null, props, editable: true } as unknown as NodeDto);

describe("a view's kept isolate and an elevation's sketch plane (command triage, WIRE)", () => {
  beforeEach(() => { sent.length = 0; useViewTemporary.setState({ byView: {} }); });

  it('keeps the isolate as the subject in one view.setSubject and resets it for now; shows the whole model again', async () => {
    useSession.setState({ nodes: new Map([['v', view('v', { kind: 'section' })]]) });
    expect(viewSubjectItems('v')).toEqual([]);
    useViewTemporary.setState({ byView: { v: { hidden: [], isolated: ['a', 'b'], reveal: false } } });
    expect(viewSubjectItems('v').map((i) => i.label)).toEqual(['Keep the isolate in this view']);
    await keepIsolate('v', ['a', 'b']);
    expect(sent).toEqual([['view.setSubject', { viewId: 'v', subject: ['a', 'b'] }]]);
    expect(useViewTemporary.getState().byView.v).toBeUndefined();
    useSession.setState({ nodes: new Map([['v', view('v', { kind: 'section', subject: ['a'], context: 'faded' })]]) });
    const items = viewSubjectItems('v');
    expect(items.map((i) => [i.label, i.checked])).toEqual([['Rest of the model faded', true], ['Show the whole model again', undefined]]);
    items[0].onSelect();
    items[1].onSelect();
    expect(sent.slice(1)).toEqual([['view.setSubject', { viewId: 'v', context: 'none' }], ['view.setSubject', { viewId: 'v', subject: [] }]]);
    // A level's default plan is no view of its own: nothing kept there.
    expect(viewSubjectItems('plan:s1')).toEqual([]);
  });

  it("offers to fix an elevation's sketch plane only while it has none", () => {
    useSession.setState({ nodes: new Map([['e', view('e', { kind: 'elevation' })], ['f', view('f', { kind: 'elevation', originX: 2 })], ['s', view('s', { kind: 'section' })]]) });
    const [fix] = sketchPlaneItems('e');
    fix.onSelect();
    expect(sent).toEqual([['view.fixPlane', { id: 'e' }]]);
    expect(sketchPlaneItems('f')).toEqual([]);
    expect(sketchPlaneItems('s')).toEqual([]);
  });
});
