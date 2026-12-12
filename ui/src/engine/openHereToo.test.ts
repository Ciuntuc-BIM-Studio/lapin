import { beforeEach, describe, expect, it, vi } from 'vitest';

// In-app report #282 (Windows): one project opened in two Lapin windows with no word about it, and one's save wrote over the
// other's work. Opening a file another Lapin on this computer has open asks first.
const asked = vi.hoisted(() => ({ answer: null as Record<string, unknown> | null, messages: [] as string[] }));
vi.mock('../shell/AskBox', () => ({ ask: vi.fn(async (_title: string, _fields: unknown, o?: { message?: string }) => { asked.messages.push(o?.message ?? ''); return asked.answer; }) }));

const { engine } = await import('./session');
const { openProject } = await import('./files');

let held: { since: string } | null = null;
const calls: string[] = [];
beforeEach(() => {
  calls.length = 0;
  asked.messages.length = 0;
  vi.spyOn(engine, 'call').mockImplementation((async (method: string) => {
    calls.push(method);
    return method === 'project.openElsewhere' ? held : null;
  }) as typeof engine.call);
});

describe('opening a project another Lapin has open (report #282)', () => {
  it('opens at once when no other Lapin has it', async () => {
    held = null;
    await openProject('/projects/house.lapin');
    expect(calls).toEqual(['project.openElsewhere', 'project.open']);
    expect(asked.messages).toEqual([]);
  });

  it('asks first, naming the file, and keeps away when the answer is Cancel', async () => {
    held = { since: '2026-12-12T08:00:00Z' };
    asked.answer = null;
    await openProject('/projects/house.lapin');
    expect(asked.messages).toHaveLength(1);
    expect(asked.messages[0]).toMatch(/house\.lapin is already open in another Lapin window/);
    expect(calls).toEqual(['project.openElsewhere']);
  });

  it('opens it when the user chooses to', async () => {
    held = { since: '2026-12-12T08:00:00Z' };
    asked.answer = {};
    await openProject('C:\\projects\\house.lapin');
    expect(asked.messages[0]).toMatch(/^house\.lapin is already open/);
    expect(calls).toEqual(['project.openElsewhere', 'project.open']);
  });

  it('opens with an engine that does not know the question (an older one)', async () => {
    vi.spyOn(engine, 'call').mockImplementation((async (method: string) => {
      calls.push(method);
      if (method === 'project.openElsewhere') throw new Error('Unknown method project.openElsewhere');
      return null;
    }) as typeof engine.call);
    await openProject('/projects/house.lapin');
    expect(calls).toEqual(['project.openElsewhere', 'project.open']);
  });
});
