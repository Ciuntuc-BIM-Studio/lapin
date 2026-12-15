/**
 * Install from a file (docs/plan-extension-sideload.md, stage E2; decision 3512): a .lapinext or .zip package, or a folder,
 * read by the desktop's engine (`extensions.inspectLocal`) and installed only after the user accepts what the dialog says
 * (`extensions.installLocal {accepted: true}`). The package is never signed by Lapin Extensions, so it is shown as Not verified.
 * Here: the pure parts (what the dialog says, the Python tools' rows for My tools) and the calls; the dialog is
 * shell/SideloadDialog.tsx. The browser's engine installs nothing from a file.
 */

import { create } from 'zustand';
import { engine, engineInBrowser } from '../../engine/session';
import { isDesktop, pickPath } from '../../engine/files';
import { toBase64 } from '../../engine/files';
import { notify, useUi } from '../../app/store';
import { PERMISSION_LABELS, type Manifest, type Permission } from './manifest';
import { scriptRows, useExtensions, type ScriptRow } from './runtime';
import { refreshEngineModules, sideloadOff, useEngineModules } from './moduleKind';

export const BROWSER_NOTE = 'Extensions are installed from a file in the desktop app only.';
/** The edition's product says `"sideload": false` (a company's or a classroom's build; decision 3580). */
export const OFF_NOTE = 'This edition of Lapin does not install extensions from a file.';

/** Why Install from file… cannot run here; null when it can (the engine's list read first, for the edition's word). */
async function refusal(): Promise<string | null> {
  if (engineInBrowser || !isDesktop()) return BROWSER_NOTE;
  if (!useEngineModules.getState().read) await refreshEngineModules();
  return sideloadOff() ? OFF_NOTE : null;
}

/** A Python tool a package declares (manifest `python`). */
export interface PythonPart { file: string; label: string; icon?: string; group?: string }

/** What `extensions.inspectLocal` answers (the fields the dialog reads). */
export interface LocalSummary {
  id?: string | null; name?: string | null; version?: string | null; author?: string | null; license?: string | null; licenseText?: string | null;
  parts?: { python?: PythonPart[]; ui?: boolean; engine?: boolean };
  permissions?: string[];
  requires?: Record<string, string>;
  module?: string; contract?: string; sdk?: string;
  sha256?: string; size?: number | null; folder?: boolean; path?: string;
  restart?: boolean; problems?: string[]; installable?: boolean;
}

/** What `extensions.installLocal` answers once installed. */
export interface LocalInstalled { installed: boolean; id: string; version: string; name: string; folder: boolean; sha256?: string; python: PythonPart[]; restart: boolean }

/** A file the install takes: a .lapinext or a .zip. */
export const isPackageName = (name: string): boolean => /\.(lapinext|zip)$/i.test(name.trim());

/** The ids of the store's catalogue, handed over so the engine can refuse a side-loaded package that takes a store id. */
export const catalogueIds = (list: readonly Pick<Manifest, 'id'>[]): string[] => list.map((m) => m.id);

const idsNow = (): string[] => catalogueIds(useExtensions.getState().list);

export const inspectLocal = (path: string): Promise<LocalSummary> => engine.call<LocalSummary>('extensions.inspectLocal', { path, catalogueIds: idsNow() });
export const installLocal = (path: string): Promise<LocalInstalled> => engine.call<LocalInstalled>('extensions.installLocal', { path, accepted: true, catalogueIds: idsNow() });

/** One line of "what it contains" for the dialog, from the parts the engine found. */
export function partsText(parts: LocalSummary['parts']): string[] {
  const out: string[] = [];
  const n = parts?.python?.length ?? 0;
  if (n) out.push(n === 1 ? 'A Python tool' : 'Python tools');
  if (parts?.ui) out.push('An interface part');
  if (parts?.engine) out.push('An engine part (C# code)');
  return out;
}

/** The permissions as words: the known ones in the store's wording, any other as the package wrote it. */
export const permissionText = (p: string): string => PERMISSION_LABELS[p as Permission] ?? p;

/** The dialog's verdict: what blocks Install, and what the user is asked to accept. */
export function consent(s: LocalSummary): { canInstall: boolean; runsCode: boolean } {
  const runsCode = !!(s.parts?.engine || s.parts?.ui || s.parts?.python?.length);
  return { canInstall: s.installable === true && (s.problems?.length ?? 0) === 0, runsCode };
}

// ------------------------------------------------------------ the dialog's state

export interface SideloadState {
  /** The package read, waiting for the user's answer. */
  asking: { path: string; summary: LocalSummary; again: boolean } | null;
  busy: boolean;
  error: string | null;
  /** Counts the changes to the package Python tools kept for My tools (the scripts' store reads them again). */
  scripts: number;
}
export const useSideload = create<SideloadState>(() => ({ asking: null, busy: false, error: null, scripts: 0 }));

/** Read a package at `path` and open the dialog on what it holds. `update`: it replaces an installed one (the id must match). */
export async function askAboutPackage(path: string, update?: string): Promise<void> {
  if (engineInBrowser) { notify(BROWSER_NOTE); return; }
  if (sideloadOff()) { notify(OFF_NOTE); return; }
  try {
    const summary = await inspectLocal(path);
    if (update && summary.id && summary.id !== update) {
      summary.problems = [...(summary.problems ?? []), `This is „${summary.id}”, not „${update}”.`];
      summary.installable = false;
    }
    useSideload.setState({ asking: { path, summary, again: !!update }, busy: false, error: null });
    useUi.setState({ dialog: 'sideload' });
  } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
}

/** Install from file…: the user picks a .lapinext/.zip (or a folder), then the dialog. */
export async function installFromFile(opts: { folder?: boolean; update?: string } = {}): Promise<void> {
  const no = await refusal();
  if (no) { notify(no); return; }
  const path = await pickPackage(!!opts.folder);
  if (path) await askAboutPackage(path, opts.update);
}

/** The file or folder the user picks with the system dialog; null when none. */
export async function pickPackage(folder: boolean): Promise<string | null> {
  if (folder) {
    const dialog = await import('@tauri-apps/plugin-dialog');
    const r = await dialog.open({ multiple: false, directory: true });
    return typeof r === 'string' ? r : null;
  }
  return pickPath('open', undefined, [{ name: 'Lapin extension', extensions: ['lapinext', 'zip'] }]);
}

/** A package dropped on the window: written to the computer's temporary folder (the webview gives bytes, not a path), then read as any other. */
export async function dropPackage(file: File): Promise<void> {
  const no = await refusal();
  if (no) { notify(no); return; }
  try {
    const { tempDir, join } = await import('@tauri-apps/api/path');
    const path = await join(await tempDir(), `lapin-sideload-${Date.now()}-${file.name.replace(/[\\/:*?"<>|]+/g, '_')}`);
    await engine.call('file.write', { path, data: toBase64(new Uint8Array(await file.arrayBuffer())) });
    await askAboutPackage(path);
  } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
}

/** The first dropped file that is a package, if any. */
export const packageOf = (files: ArrayLike<File> | undefined | null): File | null => Array.from(files ?? []).find((f) => isPackageName(f.name)) ?? null;

// ------------------------------------------------------------ Python tools into My tools

/** What the engine gives of an installed package's Python tools: each tool's file, its text and the manifest's words for it. */
export interface PythonSource extends PythonPart { code: string }

const quote = (s: string) => `"${s.replace(/\\/g, '\\\\').replace(/"/g, '\\"')}"`;

/**
 * The rows `scriptRows` keeps for a package's Python tools (tools.ts reads each row's `# lapin:` header): a file that has no
 * `tool=` header of its own gets one from the manifest's label, icon and group, put on a line of its own at the top.
 */
export function pythonRows(extId: string, extName: string, sources: readonly PythonSource[], at = new Date().toISOString()): ScriptRow[] {
  return sources.map((s) => {
    const own = /^\s*#\s*lapin:.*\btool\s*=/im.test(s.code.split('\n').slice(0, 40).join('\n'));
    const pairs = [`tool=${quote(s.label)}`, ...(s.icon ? [`icon=${quote(s.icon)}`] : []), ...(s.group ? [`panel=${quote(s.group)}`] : [])];
    return { id: `${extId}/${s.file}`, name: extName, file: s.file.split('/').pop() ?? s.file, text: own ? s.code : `# lapin: ${pairs.join(', ')}\n${s.code}`, at };
  });
}

/** An extension's rows are the ones whose id starts with `<id>/`. */
export const rowsOf = (rows: readonly ScriptRow[], extId: string): ScriptRow[] => rows.filter((r) => r.id.startsWith(`${extId}/`));

/**
 * A package's Python tools kept for My tools, read from the installed copy by the engine (`extensions.pythonSources {id}`:
 * `{id, version, sources: [{file, label, icon?, group?, code}]}`, decision 3580: only the files its manifest lists, inside its folder,
 * while its pinned SHA-256 holds; a refusal keeps nothing and answers -1). The old rows of the id are replaced; a script's first
 * click asks trust, as for the store's scripts.
 */
export async function syncPythonTools(id: string, name: string): Promise<number> {
  let sources: PythonSource[];
  try { sources = (await engine.call<{ sources?: PythonSource[] }>('extensions.pythonSources', { id })).sources ?? []; } catch { return -1; }
  for (const r of rowsOf(await scriptRows.all(), id)) await scriptRows.remove(r.id);
  const rows = pythonRows(id, name, sources);
  for (const r of rows) await scriptRows.put(r);
  useSideload.setState((s) => ({ scripts: s.scripts + 1 }));
  return rows.length;
}

/** A package's Python tools taken out of My tools (uninstalled). */
export async function removePythonTools(id: string): Promise<void> {
  for (const r of rowsOf(await scriptRows.all().catch(() => []), id)) await scriptRows.remove(r.id);
  useSideload.setState((s) => ({ scripts: s.scripts + 1 }));
}

/** Install what the dialog showed, then keep its Python tools; the answer says whether a restart is waiting. */
export async function acceptPackage(path: string): Promise<{ done: LocalInstalled; tools: number }> {
  const done = await installLocal(path);
  const tools = done.python.length ? await syncPythonTools(done.id, done.name) : 0;
  return { done, tools };
}

/** Open folder: the engine says where an installed extension lives (`extensions.reveal {id}`), the desktop shell shows it. */
export async function revealExtension(id: string): Promise<void> {
  if (engineInBrowser || !isDesktop()) { notify('Opening a folder needs the desktop app.'); return; }
  try {
    const { path } = await engine.call<{ path: string }>('extensions.reveal', { id });
    const { invoke } = await import('@tauri-apps/api/core');
    await invoke('open_path', { path });
  } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
}
