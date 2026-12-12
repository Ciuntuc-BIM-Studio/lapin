import { describe, expect, it, vi } from 'vitest';

// In-app report #279: a schedule made from a discipline's browser set takes that set's discipline, so the set lists it.
const calls: [string, Record<string, unknown>][] = [];
vi.mock('../engine/session', () => ({
  execute: async (method: string, args: Record<string, unknown>) => { calls.push([method, args]); return { id: 's1' }; },
  query: async (method: string) => (method === 'schedule.shippedTemplates' ? [{ id: 'tpl.door', kind: 'door' }] : null),
}));
const { createScheduleOf } = await import('./fieldSchedule');
const { itemOf, matches } = await import('./browserSets');

describe('a schedule made in a discipline set', () => {
  it('sends the discipline with a plain schedule and with a shipped template', async () => {
    await createScheduleOf('lintel', undefined, 'Electrical');
    await createScheduleOf('door', undefined, 'Mechanical');
    await createScheduleOf('window');
    expect(calls).toEqual([
      ['architecture.createSchedule', { kind: 'lintel', discipline: 'Electrical' }],
      ['architecture.importSchedule', { builtin: 'tpl.door', discipline: 'Mechanical' }],
      ['architecture.createSchedule', { kind: 'window' }],
    ]);
  });

  it('is listed by the set of its discipline', () => {
    const node = { id: 's1', type: 'LapinSchedule', name: 'Cable schedule', props: { discipline: 'Electrical' } } as never;
    const item = itemOf(node)!;
    expect(item.kind).toBe('schedule');
    expect(matches({ disciplines: ['Electrical'], kinds: ['schedule'] }, item)).toBe(true);
    expect(matches({ disciplines: ['Architecture'] }, item)).toBe(false);
  });
});
