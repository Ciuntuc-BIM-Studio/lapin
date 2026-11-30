/**
 * A module's own File-menu entries (`LapinModule.fileActions`, decision 944): an extension's connector puts File → Collaborate →
 * Converge IFC: Send… there, after the menu's own entries, without the shell naming it.
 */

import { describe, expect, it } from 'vitest';
import type { LapinModule, ModuleFileAction } from '../platform/module';

const run = () => undefined;
const entry = (id: string, section: ModuleFileAction['section'], label = id): ModuleFileAction => ({ id, label, section, run, menu: id });
const mod = (id: string, fileActions: unknown): LapinModule => ({ id, name: id, summary: '', fileActions: fileActions as ModuleFileAction[] });

describe("a module's File-menu entries", () => {
  it('go at the end of their submenu, in load order', async () => {
    const { moduleFileActions, hostSections, HOST_SECTIONS } = await import('./fileActions');
    const added = moduleFileActions([
      mod('conn', [entry('conn.send', 'collaborate'), entry('conn.get', 'collaborate')]),
      mod('other', [entry('other.import', 'import'), entry('other.export', 'export')]),
    ]);
    expect(added.map((a) => a.id)).toEqual(['conn.send', 'conn.get', 'other.import', 'other.export']);
    const sections = hostSections(added);
    const sub = (name: string) => sections.flatMap((s) => s.ids).find((e) => typeof e !== 'string' && e.sub === name) as { ids: string[] };
    const was = (name: string) => HOST_SECTIONS.flatMap((s) => s.ids).find((e) => typeof e !== 'string' && e.sub === name) as { ids: string[] };
    expect(sub('Collaborate').ids).toEqual([...was('Collaborate').ids, 'conn.send', 'conn.get']);
    expect(sub('Import').ids).toEqual([...was('Import').ids, 'other.import']);
    expect(sub('Export').ids).toEqual([...was('Export').ids, 'other.export']);
    // The shell's own sections are left as they were.
    expect(was('Collaborate').ids).not.toContain('conn.send');
    // None added: the menu itself.
    expect(hostSections([])).toBe(HOST_SECTIONS);
  }, 120_000);

  it('leave out one whose id is taken, whose section is no submenu, or that is not an action', async () => {
    const { moduleFileActions } = await import('./fileActions');
    const added = moduleFileActions([
      mod('a', [entry('file.save', 'collaborate'), entry('a.one', 'collaborate'), { ...entry('a.two', 'collaborate'), section: 'help' }, { id: 'a.three', label: 'x', section: 'import' }, null]),
      mod('b', [entry('a.one', 'import'), entry('b.one', 'import')]),
      mod('c', 'not a list'),
    ]);
    expect(added.map((a) => `${a.id}:${a.section}`)).toEqual(['a.one:collaborate', 'b.one:import']);
  }, 120_000);
});
