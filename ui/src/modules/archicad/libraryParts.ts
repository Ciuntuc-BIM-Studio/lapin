/**
 * File → Import → Archicad library part… (docs/plan-bim-bridge.md §8, stage AC4, decision 1061): one or more Archicad library parts
 * (.gsm) read by the engine without Archicad, the report of what each becomes (a door, window, column or beam type, or why not, with
 * its parameters and the formulas of its scripts in Lapin's language), and Load into the project's types, one undo step. The pure parts
 * (labels, counts, merging the parts picked) are here and tested.
 */

import { create } from 'zustand';
import { engine } from '../../engine/session';
import { LONG_TIMEOUT_MS } from '../../engine/client';
import { isDesktop, pickFile, toBase64 } from '../../engine/files';
import { notify, notifyProblem, useUi } from '../../app/store';
import { t } from '../../i18n';

/** A library part given to the engine: its file's name and its path (the desktop app) or its bytes (base64). */
export interface PartSource { name: string; path?: string; data?: string }

export type PartKind = 'door' | 'window' | 'column' | 'beam' | 'object' | 'macro' | 'annotation' | 'skylight' | 'component' | 'other' | 'unread';

export interface PartFormula { parameter: string; gdl: string; lapin: string | null; why: string | null; script: string }
export interface PartParam { name: string; description: string | null; type: string | null; kind: string; value: unknown; formula: string | null }

/** What one library part is and becomes in Lapin. */
export interface PartReport {
  file: string; name: string; kind: PartKind; subtype: string | null; makes: boolean; why: string | null; size: string | null;
  guid?: string; version?: number; placeable?: boolean; parameters?: number; carried?: number;
  leftOut?: { hidden: number; attributes: number; arrays: number; dictionaries: number; refused: number };
  formulas?: PartFormula[]; translated?: number; scripts?: Record<string, number>; params?: PartParam[];
  author?: string; license?: string; comment?: string; preview?: string; notes?: string[];
}
export interface PartsReport { parts: PartReport[]; files: number; makes: number }
export interface PartMade { name: string; kind: string; id: string }

export const PART_KIND_LABELS: Partial<Record<PartKind, string>> = { door: 'Door type', window: 'Window type', column: 'Column type', beam: 'Beam type' };

const MAP_KEY = 'lapin.archicad.nameMap';
const read = (k: string) => { try { return localStorage.getItem(k); } catch { return null; } };
const write = (k: string, v: string | null) => { try { if (v) localStorage.setItem(k, v); else localStorage.removeItem(k); } catch { /* private window */ } };

interface PartsState {
  sources: PartSource[]; report: PartsReport | null; selected: string | null; made: PartMade[] | null; skipped: { name: string; why: string }[];
  /** The user's own name map (a lapin-archicad-name-map file), read before the built-in one; kept on this computer. */
  nameMap: string | null;
}

export const useLibraryParts = create<PartsState>(() => ({ sources: [], report: null, selected: null, made: null, skipped: [], nameMap: read(MAP_KEY) }));

/** The parts picked before and those picked now, each once (by its path, else its name). */
export function mergeSources(had: PartSource[], picked: PartSource[]): PartSource[] {
  const key = (s: PartSource) => s.path ?? `name:${s.name}`;
  const seen = new Set(had.map(key));
  return [...had, ...picked.filter((s) => !seen.has(key(s)) && (seen.add(key(s)), true))];
}

/** A part's formulas as "translated of all" ("3 / 5"); empty when it has none. */
export const formulaCount = (p: PartReport): string => (p.formulas?.length ? `${p.translated ?? 0} / ${p.formulas.length}` : '');

/** What a part becomes, as the table says it: its Lapin type, else why not. */
export const partOutcome = (p: PartReport): string => (p.makes ? PART_KIND_LABELS[p.kind] ?? p.kind : p.why ?? '');

/** The parts the user picks: several .gsm on the desktop, one in the browser (its bytes). Null when cancelled. */
async function pickSources(): Promise<PartSource[] | null> {
  if (isDesktop()) {
    const dialog = await import('@tauri-apps/plugin-dialog');
    const r = await dialog.open({ multiple: true, directory: false, filters: [{ name: 'Archicad library parts', extensions: ['gsm'] }] });
    const paths = Array.isArray(r) ? r : typeof r === 'string' ? [r] : [];
    return paths.length ? paths.map((path) => ({ name: path.split(/[\\/]/).pop() ?? path, path })) : null;
  }
  const f = await pickFile('Archicad library parts', 'gsm');
  return f ? [{ name: f.name, data: toBase64(f.bytes) }] : null;
}

const nameMaps = () => { const m = useLibraryParts.getState().nameMap; return m ? [m] : []; };

/** The parts given read again with those picked before: the report shown. False when it failed (said). */
export async function openLibraryParts(sources: PartSource[], add = true): Promise<boolean> {
  const all = add ? mergeSources(useLibraryParts.getState().sources, sources) : sources;
  try {
    const report = await engine.call<PartsReport>('doc.query', { name: 'archicad.libraryParts', args: { sources: all, nameMaps: nameMaps() } }, { timeoutMs: LONG_TIMEOUT_MS });
    useLibraryParts.setState({ sources: all, report, made: null, skipped: [], selected: report.parts.find((p) => p.makes)?.name ?? report.parts[0]?.name ?? null });
    useUi.setState({ dialog: 'archicadLibraryParts' });
    return true;
  } catch (e) {
    notifyProblem(e instanceof Error ? e.message : String(e));
    return false;
  }
}

/** File → Import → Archicad library part…: the parts picked, added to those shown. */
export async function pickLibraryParts(add = false): Promise<boolean> {
  const picked = await pickSources();
  return picked ? openLibraryParts(picked, add) : false;
}

/** A name map of the user's (a JSON file), read before Lapin's; null forgets it. The report is read again with it. */
export async function setNameMap(path: string | null): Promise<void> {
  write(MAP_KEY, path);
  useLibraryParts.setState({ nameMap: path });
  const { sources } = useLibraryParts.getState();
  if (sources.length) await openLibraryParts(sources, false);
}

/** Picks the user's name map (desktop: its path; the engine reads it). */
export async function pickNameMap(): Promise<void> {
  if (!isDesktop()) {
    const f = await pickFile('Name map', 'json');
    if (f) await setNameMap(new TextDecoder().decode(f.bytes));
    return;
  }
  const dialog = await import('@tauri-apps/plugin-dialog');
  const r = await dialog.open({ multiple: false, directory: false, filters: [{ name: 'Name map', extensions: ['json'] }] });
  if (typeof r === 'string') await setNameMap(r);
}

/** The parts Lapin can make made the project's types (those named, else all), one undo step; false when it failed (said). */
export async function loadLibraryParts(only?: string[]): Promise<boolean> {
  const { sources } = useLibraryParts.getState();
  if (!sources.length) return false;
  try {
    const r = await engine.call<{ made?: PartMade[]; skipped?: { name: string; why: string }[] }>('doc.execute',
      { command: 'archicad.loadLibraryParts', args: { sources, nameMaps: nameMaps(), ...(only ? { only } : {}) } }, { timeoutMs: LONG_TIMEOUT_MS });
    const made = r?.made ?? [];
    useLibraryParts.setState({ made, skipped: r?.skipped ?? [] });
    notify(`${t('Types made')}: ${made.length}`);
    return true;
  } catch (e) {
    notifyProblem(e instanceof Error ? e.message : String(e));
    return false;
  }
}
