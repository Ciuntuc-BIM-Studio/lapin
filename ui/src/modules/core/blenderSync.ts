/**
 * Send to Blender (forum topic 319, docs/plan-render-bridge.md, `project.blenderSync {folder}`): the model written as an
 * instanced `lapin-live.glb` with a `manifest.json` beside it, into a folder the Lapin Live Sync add-on
 * (scripts/blender-livesync/) watches in Blender. The folder is remembered for each project on this computer; "Keep syncing"
 * writes it again after each change to the model, once the changes have stopped for a moment. What decides when and where is
 * here, testable without a window.
 */

import { create } from 'zustand';
import { engine, useSession } from '../../engine/session';

export type BlenderState = 'idle' | 'writing' | 'written' | 'failed';

export interface BlenderSyncState {
  folder: string | null;
  keeping: boolean;
  state: BlenderState;
  at: Date | null;
  elements: number | null;
  message: string | null;
}

export const useBlenderSync = create<BlenderSyncState>(() => ({ folder: null, keeping: false, state: 'idle', at: null, elements: null, message: null }));

/** How long the model stays unchanged before "Keep syncing" writes it again. */
export const SYNC_DEBOUNCE_MS = 1500;

const KEY_PREFIX = 'lapin.blenderSync:';
const keyOf = (projectPath: string | null): string => `${KEY_PREFIX}${projectPath ?? ''}`;

/** The folder last used for this project on this computer (none: never sent, or the storage is not there). */
export function rememberedFolder(projectPath: string | null): string | null {
  try { return localStorage.getItem(keyOf(projectPath)) || null; } catch { return null; }
}

export function rememberFolder(projectPath: string | null, folder: string): void {
  try { localStorage.setItem(keyOf(projectPath), folder); } catch { /* kept for this session */ }
}

/** Where a project's sync goes when none was chosen: a `blender-sync` folder beside the project file (none for a project not saved yet). */
export function defaultFolder(projectPath: string | null): string | null {
  if (!projectPath) return null;
  const dir = projectPath.replace(/[\\/][^\\/]*$/, '');
  if (dir === projectPath) return null;
  return `${dir}${projectPath.includes('\\') && !projectPath.includes('/') ? '\\' : '/'}blender-sync`;
}

/** A folder as the engine takes it: trimmed; none when empty. */
export const cleanFolder = (text: string): string | null => text.trim() || null;

interface SyncResult { elements?: number; triangles?: number }

/** Writes the model into the folder now; the state follows (written with its element count, or failed with the engine's message). */
export async function sendToBlender(folder: string): Promise<boolean> {
  useBlenderSync.setState({ folder, state: 'writing', message: null });
  try {
    const r = await engine.call<SyncResult>('project.blenderSync', { folder });
    useBlenderSync.setState({ state: 'written', at: new Date(), elements: r?.elements ?? null, message: null });
    return true;
  } catch (e) {
    useBlenderSync.setState({ state: 'failed', message: e instanceof Error ? e.message : String(e) });
    return false;
  }
}

let unsubscribe: (() => void) | null = null;
let timer: ReturnType<typeof setTimeout> | null = null;

/** Starts writing again after each change to the model (debounced); the model as it is now is written first. */
export function keepSyncing(folder: string): void {
  stopSyncing();
  useBlenderSync.setState({ keeping: true, folder });
  let writing = false;
  let again = false;
  const write = async () => {
    if (writing) { again = true; return; }
    writing = true;
    await sendToBlender(folder);
    writing = false;
    if (again) { again = false; schedule(); }
  };
  const schedule = () => {
    if (timer) clearTimeout(timer);
    timer = setTimeout(() => { timer = null; void write(); }, SYNC_DEBOUNCE_MS);
  };
  // Another project opened (or this one saved under another name) ends it: the folder belongs to the project it was chosen for.
  const path = useSession.getState().doc?.path ?? null;
  unsubscribe = useSession.subscribe((s, was) => {
    if ((s.doc?.path ?? null) !== path && s.doc !== was.doc) { stopSyncing(); return; }
    if (s.nodes !== was.nodes || s.relations !== was.relations) schedule();
  });
  void write();
}

export function stopSyncing(): void {
  unsubscribe?.();
  unsubscribe = null;
  if (timer) { clearTimeout(timer); timer = null; }
  useBlenderSync.setState({ keeping: false });
}
