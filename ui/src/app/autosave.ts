/**
 * Autosave (forum chat, Akani 06.12.2026; decision 1304): with File → Preferences → General → Autosave set to a number of
 * minutes, a project with unsaved changes is saved to its own file that often, on the desktop, once it has a file (a new
 * project is saved the first time by hand: Save as asks where). Off by default. Nothing is saved while a long call runs (an
 * import) or a save is on its way; the recovery journal keeps the work between saves as before, and the start screen offers
 * Recover after a crash.
 */

import { usePrefs } from './prefs';

/** What the timer reads of the app, given so it is tested without one. */
export interface AutosaveState {
  minutes: number;
  desktop: boolean;
  path: string | null;
  dirty: boolean;
  busy: boolean;
  /** When the project was last saved or found clean (ms). */
  since: number;
  now: number;
}

/** Whether to save now: on, on the desktop, a file, changes, nothing long running, and the interval gone by since the last save. */
export function autosaveDue(s: AutosaveState): boolean {
  return s.minutes > 0 && s.desktop && !!s.path && s.dirty && !s.busy && s.now - s.since >= s.minutes * 60_000;
}

let timer: ReturnType<typeof setInterval> | null = null;

/** Starts the autosave's clock (once): every half minute it looks whether a save is due. */
export function startAutosave(): void {
  if (timer) return;
  let since = Date.now();
  let running = false;
  timer = setInterval(() => {
    void (async () => {
      if (running) return;
      const [{ useSession }, { useIfcImport }, files] = await Promise.all([import('../engine/session'), import('../engine/ifcImport'), import('../engine/files')]);
      const doc = useSession.getState().doc;
      const now = Date.now();
      // A clean project starts the interval again: the first change after a save waits a whole interval.
      if (!doc?.dirty) { since = now; return; }
      const state: AutosaveState = {
        minutes: usePrefs.getState().autosaveMinutes, desktop: files.isDesktop(), path: doc.path ?? null, dirty: !!doc.dirty,
        busy: !!useIfcImport.getState().busy, since, now,
      };
      if (!autosaveDue(state)) return;
      running = true;
      try {
        await files.saveDone();
        if (await files.saveProject(false, true)) since = Date.now();
        else since = now;
      } finally { running = false; }
    })();
  }, 30_000);
}
