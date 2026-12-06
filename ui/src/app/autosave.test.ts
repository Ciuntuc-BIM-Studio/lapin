import { describe, expect, it } from 'vitest';
import { autosaveDue, type AutosaveState } from './autosave';
import { DEFAULT_PREFS, readPrefs } from './prefs';

/** Autosave (forum chat, Akani 06.12.2026; decision 1304). */
describe('autosave', () => {
  const due: AutosaveState = { minutes: 10, desktop: true, path: '/p/house.lapin', dirty: true, busy: false, since: 0, now: 10 * 60_000 };

  it('saves a project with changes to its file once the interval has gone by', () => {
    expect(autosaveDue(due)).toBe(true);
    expect(autosaveDue({ ...due, now: 10 * 60_000 - 1 })).toBe(false);
  });

  it('never when off, in the browser, with no file yet, with nothing to save, or while a long call runs', () => {
    expect(autosaveDue({ ...due, minutes: 0 })).toBe(false);
    expect(autosaveDue({ ...due, desktop: false })).toBe(false);
    expect(autosaveDue({ ...due, path: null })).toBe(false);
    expect(autosaveDue({ ...due, dirty: false })).toBe(false);
    expect(autosaveDue({ ...due, busy: true })).toBe(false);
  });

  it('is off by default and keeps only the intervals it offers', () => {
    expect(DEFAULT_PREFS.autosaveMinutes).toBe(0);
    expect(readPrefs({ autosaveMinutes: 15 }).autosaveMinutes).toBe(15);
    expect(readPrefs({ autosaveMinutes: 7 }).autosaveMinutes).toBe(0);
    expect(readPrefs({}).autosaveMinutes).toBe(0);
  });
});
