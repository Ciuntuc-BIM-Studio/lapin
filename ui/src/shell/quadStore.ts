/**
 * The Quad's user state (decision 3950), kept on this computer in localStorage: the editor's settings (the user preference file,
 * which can be exported, imported and reset), how often each command was chosen per class, and the commands each class's Quad has
 * shown (so the editor can list them). The logic is in quadSets.ts.
 */

import { create } from 'zustand';
import { bumped, EMPTY_SETTINGS, parseCounts, parseSettings, serializeSettings, type Counts, type QuadSettings, type QuadTab } from './quadSets';

const SETTINGS_KEY = 'lapin.quad.settings';
const USE_KEY = 'lapin.quad.use';
const SEEN_KEY = 'lapin.quad.seen';

export interface Seen { id: string; label: string; tab: QuadTab }

function read(key: string): unknown { try { const t = localStorage.getItem(key); return t ? JSON.parse(t) : null; } catch { return null; } }
function write(key: string, v: unknown): void { try { localStorage.setItem(key, JSON.stringify(v)); } catch { /* this session only */ } }

function parseSeen(raw: unknown): Record<string, Seen[]> {
  const out: Record<string, Seen[]> = {};
  if (!raw || typeof raw !== 'object') return out;
  for (const [type, list] of Object.entries(raw as Record<string, unknown>)) {
    if (!Array.isArray(list)) continue;
    const ok = list.filter((s): s is Seen => !!s && typeof s.id === 'string' && typeof s.label === 'string' && (s.tab === 'edit' || s.tab === 'selection'));
    if (ok.length) out[type] = ok;
  }
  return out;
}

interface QuadUser { settings: QuadSettings; counts: Counts; seen: Record<string, Seen[]> }
export const useQuadUser = create<QuadUser>(() => ({ settings: parseSettings(read(SETTINGS_KEY)), counts: parseCounts(read(USE_KEY)), seen: parseSeen(read(SEEN_KEY)) }));

export function saveQuadSettings(s: QuadSettings): void { useQuadUser.setState({ settings: s }); write(SETTINGS_KEY, s); }
export const resetQuadSettings = (): void => saveQuadSettings(EMPTY_SETTINGS);

/** Import a settings file's text; false when it is not one. */
export function importQuadSettings(text: string): boolean {
  let o: unknown;
  try { o = JSON.parse(text); } catch { return false; }
  if (!o || typeof o !== 'object' || !('classes' in o)) return false;
  saveQuadSettings(parseSettings(o));
  return true;
}
export const exportQuadSettings = (): string => serializeSettings(useQuadUser.getState().settings);

/** A command was chosen from the Quad of a class. */
export function noteQuadUse(type: string, id: string): void {
  const counts = bumped(useQuadUser.getState().counts, type, id);
  useQuadUser.setState({ counts });
  write(USE_KEY, counts);
}
export function resetQuadUse(): void { useQuadUser.setState({ counts: {} }); write(USE_KEY, {}); }

/** The commands a Quad showed for a class, kept for the editor's list. */
export function noteQuadSeen(type: string, list: readonly Seen[]): void {
  const old = useQuadUser.getState().seen[type] ?? [];
  const merged = [...old.map((o) => list.find((l) => l.id === o.id) ?? o), ...list.filter((l) => !old.some((o) => o.id === l.id))];
  if (merged.length === old.length && merged.every((m, i) => old[i]?.id === m.id && old[i]?.label === m.label)) return;
  const seen = { ...useQuadUser.getState().seen, [type]: merged };
  useQuadUser.setState({ seen });
  write(SEEN_KEY, seen);
}
