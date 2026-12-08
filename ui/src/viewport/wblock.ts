/**
 * WBLOCK (in-app report #238, decisions 1212–1213): the objects selected written to a file of their own, IFC (the default)
 * or DXF, the project left as it is. Two ways in, one engine export (`project.exportSelection`):
 * - the command line: select, type WBLOCK, choose the format [IFC/DXF] <IFC>, confirm or type the file's name or path, Enter;
 * - File → Export → Export selected objects… and the right-click menu: the dialog (ExportSelectionDialog) with the same choices.
 * The name suggested is `<project>_Export_001`, numbered past the exports already in the folder, the folder the project's own;
 * a project not saved yet asks for a folder first. In the browser the file is downloaded under the name chosen.
 * An IFC takes the IFC export's options (issue #197): the dialog's, and on the command line the last used in this session
 * (IfcExportOptions.tsx; owner history the project's setting).
 * A file already there is never replaced unasked (decision 1560): the engine writes over it only with `overwrite`, else says it
 * exists; the command line then asks `File exists. Overwrite? [Yes/No] <No>` (No: the name again), the dialog a confirmation.
 */

import { notify, notifyProblem } from '../app/store';
import { engine, useSession } from '../engine/session';
import { LONG_TIMEOUT_MS } from '../engine/client';
import { chooseTarget, discardTarget, fileBytes, isDesktop, projectTitle, writeTarget, type SaveTarget } from '../engine/files';
import { confirmAction, phrase } from '../shell/prompts';
import { ifcOptionArgs, startingIfcOptions } from '../modules/core/IfcExportOptions';
import { cadLog, registerCommand, withSelection, type Step } from './cad/session';

export type WblockFormat = 'ifc' | 'dxf';
export const WBLOCK_FORMATS: WblockFormat[] = ['ifc', 'dxf'];
const MIME: Record<WblockFormat, string> = { ifc: 'application/x-step', dxf: 'application/dxf' };

/** What the engine suggests: the file's name and the folder it goes in (none while the project is not saved). */
export interface Suggestion { name: string; folder: string | null }
/** Where an export goes: a path on the desktop, else only a name (the browser downloads it). */
export interface WblockTarget { path?: string; name: string }
interface Exported { notes?: string[]; elements?: number; data?: string | Uint8Array; exists?: boolean }
/** An export done (true), failed or cancelled (false), or not written because a file is already at its path ('exists'). */
export type ExportOutcome = boolean | 'exists';

/** The name with the format's extension (another of the two formats' replaced). */
export function withExtension(name: string, format: WblockFormat): string {
  const n = name.trim();
  if (n.toLowerCase().endsWith(`.${format}`)) return n;
  return `${n.replace(/\.(ifc|dxf)$/i, '')}.${format}`;
}

/** A folder and a name as one path, with the folder's own separator. */
export function joinPath(folder: string, name: string): string {
  const sep = folder.includes('\\') && !folder.includes('/') ? '\\' : '/';
  return `${folder.replace(/[\\/]+$/, '')}${sep}${name}`;
}

const baseName = (path: string) => path.split(/[\\/]/).pop() ?? path;

/** The name the export suggests (decision 1213), in `folder` or the project's own; `<project>_Export_001` where the engine cannot say. */
export async function suggest(format: WblockFormat, folder?: string | null): Promise<Suggestion> {
  try {
    const r = await engine.call<{ name: string; folder: string | null }>('project.exportSelectionName', { format, ...(folder ? { folder } : {}) });
    return { name: r.name, folder: r.folder ?? null };
  } catch {
    // A guest of a shared session, or an engine without the call: the project's name, numbered from 1.
    return { name: `${projectTitle(useSession.getState().doc?.path)}_Export_001.${format}`, folder: folder ?? null };
  }
}

/**
 * What was typed at the file prompt, as the place the file goes: nothing, the suggestion; a name, in the suggested folder;
 * a path (on the desktop), that path. The format's extension is added when missing.
 */
export function resolveTarget(typed: string, s: Suggestion, format: WblockFormat, desktop = isDesktop()): WblockTarget {
  const t = typed.trim().replace(/^"(.*)"$/, '$1').trim();
  if (!t) return desktop && s.folder ? { path: joinPath(s.folder, s.name), name: s.name } : { name: s.name };
  if (desktop && /[\\/]/.test(t)) { const path = withExtension(t, format); return { path, name: baseName(path) }; }
  const name = withExtension(baseName(t), format);
  return desktop && s.folder ? { path: joinPath(s.folder, name), name } : { name };
}

/** A folder chosen in the desktop's own dialog; null when it was closed. */
export async function pickFolder(): Promise<string | null> {
  const dialog = await import('@tauri-apps/plugin-dialog');
  const r = await dialog.open({ directory: true, multiple: false });
  return typeof r === 'string' ? r : null;
}

/** The desktop's question before a file is replaced (the dialog's); true to replace it. */
export async function confirmOverwrite(path: string): Promise<boolean> {
  const question = phrase('{file} already exists. Overwrite it?', { file: path });
  try {
    const dialog = await import('@tauri-apps/plugin-dialog');
    return await dialog.ask(question, { title: phrase('Export selected objects'), kind: 'warning' });
  } catch {
    // Not the desktop's dialog (the browser): Lapin's own box, never window.confirm (decision 1820).
    return await confirmAction(question);
  }
}

/**
 * The engine's export of the objects, written where the target says (desktop) or downloaded (browser); what it says is told.
 * A file already at the desktop's path is replaced only with `overwrite`; else nothing is written and 'exists' comes back.
 */
export async function exportSelection(ids: string[], format: WblockFormat, target: WblockTarget, overwrite = false, options?: Record<string, unknown>): Promise<ExportOutcome> {
  // The IFC export's options (issue #197): the dialog's, else the last used in this session.
  const ifc = format === 'ifc' ? options ?? ifcOptionArgs(startingIfcOptions(), true) : {};
  if (!ids.length) { notifyProblem('Nothing is selected: select the objects to export first.'); return false; }
  let picked: SaveTarget | null = null;
  try {
    let r: Exported;
    let name = target.name;
    if (isDesktop() && target.path) {
      r = await engine.call<Exported>('project.exportSelection', { ...ifc, ids, format, path: target.path, ...(overwrite ? { overwrite: true } : {}) }, { timeoutMs: LONG_TIMEOUT_MS });
      if (r?.exists) return 'exists';
    } else {
      picked = await chooseTarget(target.name, MIME[format]);
      if (!picked) return false;
      name = picked.name;
      r = await engine.call<Exported>('project.exportSelection', { ...ifc, ids, format, name, binary: true }, { timeoutMs: LONG_TIMEOUT_MS });
      const bytes = fileBytes(r?.data);
      if (!bytes) throw new Error('The engine sent back no file.');
      await writeTarget(picked, bytes, MIME[format]);
    }
    notify(`Exported ${name}.`);
    cadLog(`Exported ${name}.`);
    for (const n of r?.notes ?? []) { notify(n); cadLog(n); }
    return true;
  } catch (e) {
    if (picked?.handle) await discardTarget(picked.handle);
    notifyProblem(`Nothing was exported: ${e instanceof Error ? e.message : String(e)}`);
    return false;
  }
}

// ─── The command line ───────────────────────────────────────────────────────

/** The export; a file already there asks before it is replaced: Yes writes over it, No (Enter) asks for the name again. */
async function finish(ids: string[], format: WblockFormat, target: WblockTarget, again: () => Step): Promise<Step | null> {
  if ((await exportSelection(ids, format, target)) !== 'exists') return null;
  const yes = async () => { await exportSelection(ids, format, target, true); return null; };
  return {
    prompt: 'File exists. Overwrite? [Yes/No] <No>', want: 'none',
    keywords: { Y: yes, YES: yes, N: again, NO: again },
    enter: again,
  };
}

/** A project not saved yet: the folder typed, or chosen in the dialog (Browse, or Enter). */
function folderStep(ids: string[], format: WblockFormat): Step {
  const browse = async (): Promise<Step | null> => {
    const folder = await pickFolder();
    if (!folder) { cadLog('No folder chosen: nothing was exported.'); return null; }
    return fileStep(ids, format, folder);
  };
  return {
    prompt: 'The project is not saved: type a folder for the file [Browse] <Browse>', want: 'text',
    text: (t) => (/^b(rowse)?$/i.test(t.trim()) || !t.trim() ? browse() : fileStep(ids, format, t.trim())),
    enter: browse,
  };
}

/** The file: the suggested name (and folder, on the desktop) shown; Enter takes it, a name or a path typed replaces it. */
export async function fileStep(ids: string[], format: WblockFormat, folder?: string | null): Promise<Step> {
  const desktop = isDesktop();
  const s = await suggest(format, folder);
  if (desktop && !s.folder) return folderStep(ids, format);
  return nameStep(ids, format, s, desktop);
}

function nameStep(ids: string[], format: WblockFormat, s: Suggestion, desktop: boolean): Step {
  const shown = desktop && s.folder ? joinPath(s.folder, s.name) : s.name;
  const again = () => nameStep(ids, format, s, desktop);
  return {
    prompt: `File name or path <${shown}>`, want: 'text',
    text: (typed) => finish(ids, format, resolveTarget(typed, s, format, desktop), again),
    enter: () => finish(ids, format, resolveTarget('', s, format, desktop), again),
  };
}

/** The format: IFC (Enter) or DXF. */
export function formatStep(ids: string[]): Step {
  const go = (f: WblockFormat) => () => fileStep(ids, f);
  return {
    prompt: 'Export format [IFC/DXF] <IFC>', want: 'none',
    keywords: { IFC: go('ifc'), I: go('ifc'), DXF: go('dxf'), D: go('dxf') },
    enter: go('ifc'),
  };
}

/** AutoCAD's and BricsCAD's WBLOCK: the selection (or objects picked now), the format, the file. */
export function wblockCommand(): ReturnType<typeof withSelection> {
  return withSelection((ids) => formatStep(ids));
}

// WBLOCK only: AutoCAD's W is no alias here (W letters start Lapin's wall tools; WB is the wall sweep).
registerCommand({ names: ['WBLOCK'], label: 'Export selected objects (WBLOCK)', start: wblockCommand });
