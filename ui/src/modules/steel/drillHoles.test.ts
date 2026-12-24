import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer: { v: Record<string, unknown> | null } = { v: null };
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), execute: async (c: string, a: unknown) => { sent.push([c, a]); return {}; } }));
vi.mock('../../shell/AskBox', async (orig) => ({ ...(await orig<typeof import('../../shell/AskBox')>()), ask: async () => answer.v }));

import { drillHoles } from './SteelSection';

describe("a steel member's Holes…", () => {
  beforeEach(() => { sent.length = 0; });
  it('drills the run asked for in one steel.addHoles, and nothing when the ask is cancelled', async () => {
    answer.v = { station: 0.3, count: 5, pitch: 0.08, diameter: 0.022, face: 'top', across: 0.03 };
    await drillHoles('m1');
    expect(sent).toEqual([['steel.addHoles', { id: 'm1', station: 0.3, count: 5, pitch: 0.08, diameter: 0.022, face: 'top', across: 0.03 }]]);
    answer.v = null;
    await drillHoles('m1');
    expect(sent.length).toBe(1);
  });
});
