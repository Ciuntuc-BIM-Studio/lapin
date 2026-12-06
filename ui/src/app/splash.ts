/**
 * The startup splash (in-app report #239, decision 1214): the page's own HTML in index.html (Lapin's logo, name, a moving bar and a
 * status line), shown the moment the page loads and taken away once the interface has its model. This file says what the status
 * line reads at each step, and hides the splash when the engine has answered; if the engine fails, or the start takes too long,
 * the splash shows why and how to close it, instead of staying a screen that looks hung.
 *
 * The text is in the interface's language when that is already known (the language kept in the page's storage; the splash's own
 * first line, in index.html, is English), and English otherwise. The browser edition has the same splash (its engine is a worker).
 */

import { t } from '../i18n';

/** The steps of a start, in order. */
export type StartStage = 'modules' | 'engine' | 'project';

/** What the status line says at each step (English phrases; the i18n tables hold the translations). */
export const STAGE_TEXT: Record<StartStage, string> = {
  modules: 'Loading modules…',
  engine: 'Starting the engine…',
  project: 'Opening your workspace…',
};
export const SLOW_TEXT = 'Lapin is taking longer than expected to start. Wait a little, or close it and open it again; if it keeps happening, send a report from Help, with the engine log (lapin-host.log in the app\'s log folder).';
/** How long a start may take before the splash says so, and stops pretending (the shell gives the engine 60 s itself). */
export const SLOW_AFTER_MS = 90_000;

/** What the startup watches of the session (engine/session.ts's store, narrowed). */
export interface StartState { connected: boolean; info: unknown; engineProblem: string | null }
export interface StartStore { getState(): StartState; subscribe(l: (s: StartState) => void): () => void }

/** The step a state is at: none once the engine has answered (the splash goes), an error when it failed. */
export function stageOf(s: StartState): StartStage | 'done' | 'failed' {
  if (s.engineProblem) return 'failed';
  if (s.info) return 'done';
  return s.connected ? 'project' : 'engine';
}

const el = (): HTMLElement | null => (typeof document === 'undefined' ? null : document.getElementById('splash'));
const part = (cls: string): HTMLElement | null => el()?.querySelector<HTMLElement>(`.${cls}`) ?? null;
let gone = false;

/** The splash in the theme the user kept (paper or graphite; else the system's, which index.html's CSS follows). */
export function paintTheme(theme: string | undefined): void {
  const s = el();
  if (s && (theme === 'graphite' || theme === 'paper' || theme === 'classic' || theme === 'contrast')) s.dataset.theme = theme === 'graphite' ? 'graphite' : 'paper';
}

export function setSplashVersion(version: string | undefined): void {
  const v = part('splash-version');
  if (v && version) v.textContent = version.startsWith('v') ? version : `v${version}`;
}

export function setStage(stage: StartStage): void {
  const s = part('splash-status');
  if (s && !gone && !el()?.classList.contains('failed')) s.textContent = t(STAGE_TEXT[stage]);
}

/** For tests: a page that has its splash again. */
export const resetSplash = (): void => { gone = false; };

export function hideSplash(): void {
  if (gone) return;
  gone = true;
  const s = el();
  if (!s) return;
  s.style.transition = 'opacity 0.18s ease-out';
  s.style.opacity = '0';
  s.style.pointerEvents = 'none';
  setTimeout(() => s.remove(), 220);
}

/** The splash showing why the start failed, with a Close that lets the user into whatever interface there is. */
export function failSplash(why: string): void {
  const s = el();
  if (!s || gone) return;
  s.classList.add('failed');
  const status = part('splash-status');
  if (status) status.textContent = why;
  const close = part('splash-close');
  if (close) { close.textContent = t('Close'); close.onclick = hideSplash; }
}

/**
 * Follows the session from the page's start: the status line steps along, the splash goes when the model is here, and an engine
 * that failed or a start past `slowAfterMs` turns it into the error. Returns what stops the watching.
 */
export function watchStartup(store: StartStore, slowAfterMs = SLOW_AFTER_MS): () => void {
  const apply = (s: StartState) => {
    const stage = stageOf(s);
    if (stage === 'done') hideSplash();
    else if (stage === 'failed') failSplash(s.engineProblem ?? '');
    else setStage(stage);
  };
  apply(store.getState());
  const off = store.subscribe(apply);
  const slow = setTimeout(() => { if (stageOf(store.getState()) !== 'done') failSplash(t(SLOW_TEXT)); }, slowAfterMs);
  return () => { off(); clearTimeout(slow); };
}

/** The desktop app's version, for the splash (the browser edition has none to say). */
export async function showAppVersion(): Promise<void> {
  try {
    if (!(window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__) return;
    const { getVersion } = await import('@tauri-apps/api/app');
    setSplashVersion(await getVersion());
  } catch { /* no version to show */ }
}
