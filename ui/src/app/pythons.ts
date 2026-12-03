/**
 * Preferences → Python: the Pythons on this computer, as the engine's host finds them (`script.pythons`,
 * engine/src/Host/Lapin.Host/PythonFinder.cs): the usual places, conda's, mamba's and micromamba's environments, pyenv's
 * versions, virtual environments, and the Pythons used before, each with its version (3.11 or newer usable). Read once
 * when the page opens; Refresh asks again. The pure parts (labels, what is chosen) are tested apart.
 */

import { create } from 'zustand';
import { engine } from '../engine/session';

/** One Python the host found. `path`: what Preferences keeps (`pythonPath`); `executable`: what it says it is. */
export interface PythonRow { path: string; executable: string; version: string; usable: boolean; source: string; env?: string | null }

export interface PythonsState { list: PythonRow[] | null; loading: boolean; error: string | null; minimum: string }

export const usePythons = create<PythonsState>(() => ({ list: null, loading: false, error: null, minimum: '3.11' }));

/** Ask the host for the Pythons (again with `refresh`); what it says, or why not, kept for the page. */
export async function loadPythons(refresh = false): Promise<void> {
  usePythons.setState({ loading: true, error: null });
  try {
    const r = await engine.call<{ pythons: PythonRow[]; minimum?: string }>('script.pythons', { refresh });
    usePythons.setState({ list: r.pythons ?? [], minimum: r.minimum ?? '3.11', loading: false });
  } catch (e) {
    usePythons.setState({ loading: false, error: e instanceof Error ? e.message : String(e) });
  }
}

/** A path with the user's home folder written as ~ (shorter, and the same on every computer in a picture of the page). */
export function shortPath(path: string): string {
  return path.replace(/^\/(?:Users|home)\/[^/]+(?=\/)/, '~').replace(/^[A-Za-z]:\\Users\\[^\\]+(?=\\)/, '~');
}

/** Where a Python was found, as the list says it: its environment's name with conda's, pyenv's or a venv's. */
export function sourceLabel(row: PythonRow): string {
  if (row.env && row.source === 'conda') return row.env === 'base' ? 'conda (base)' : `conda: ${row.env}`;
  if (row.env) return `${row.source}: ${row.env}`;
  return row.source;
}

/** Which row the preference names (by its path or its executable); null for "found automatically" or one not listed. */
export function chosenRow(list: readonly PythonRow[], pythonPath: string | null): PythonRow | null {
  if (!pythonPath) return null;
  return list.find((r) => r.path === pythonPath || r.executable === pythonPath) ?? null;
}
