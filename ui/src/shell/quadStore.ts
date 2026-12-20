/**
 * The Quad's user state (decision 3950), kept on this computer in localStorage: the editor's settings (the user preference file,
 * which can be exported, imported and reset), how often each command was chosen per class, and the commands each class's Quad has
 * shown (so the editor can list them). The logic is in quadSets.ts.
 *
 * The editor's sets may instead be kept in the project (decision 4181): the project's `quadSettings` (on IfcProject, set by
 * `project.setQuadSettings`, one undo step), which then apply to everyone who opens it. A project without it keeps each person's
 * own sets, as before. The counts and the seen commands stay on this computer either way.
 */

import { useMemo } from 'react';
import { create } from 'zustand';
import { execute, useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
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

// ─── Where the sets are kept ───────────────────────────────────────────────

export type QuadWhere = 'user' | 'project';

function projectOf(nodes: ReadonlyMap<string, NodeDto>): NodeDto | undefined { for (const n of nodes.values()) if (n.type === 'IfcProject') return n; return undefined; }

/** The project's sets; null when the project keeps none (each person's own apply, as before). */
export function projectQuadSettings(nodes: ReadonlyMap<string, NodeDto>): QuadSettings | null {
  const raw = projectOf(nodes)?.props.quadSettings;
  return raw && typeof raw === 'object' ? parseSettings(raw) : null;
}

/** The sets the Quad uses: the project's when it keeps them, else the user's. */
export function effectiveQuadSettings(project: QuadSettings | null, user: QuadSettings): { settings: QuadSettings; where: QuadWhere } {
  return project ? { settings: project, where: 'project' } : { settings: user, where: 'user' };
}

/** The Quad's sets and where they are kept, live. */
export function useQuadSettings(): { settings: QuadSettings; where: QuadWhere } {
  const user = useQuadUser((u) => u.settings);
  const raw = useSession((s) => projectOf(s.nodes)?.props.quadSettings);
  const project = useMemo(() => (raw && typeof raw === 'object' ? parseSettings(raw) : null), [raw]);
  return useMemo(() => effectiveQuadSettings(project, user), [project, user]);
}

/** The project's sets changed (one undo step); null takes them out of the project. */
export const setProjectQuadSettings = (s: QuadSettings | null): Promise<unknown> => execute('project.setQuadSettings', { settings: s });

function where(): QuadWhere { return projectQuadSettings(useSession.getState().nodes) ? 'project' : 'user'; }
function current(): QuadSettings { return projectQuadSettings(useSession.getState().nodes) ?? useQuadUser.getState().settings; }

/** The sets saved where they are kept: in the project when it keeps them, else on this computer. */
export function saveQuadSettings(s: QuadSettings): void {
  if (where() === 'project') { void setProjectQuadSettings(s); return; }
  saveUserQuadSettings(s);
}
export function saveUserQuadSettings(s: QuadSettings): void { useQuadUser.setState({ settings: s }); write(SETTINGS_KEY, s); }
export const resetQuadSettings = (): void => saveQuadSettings(EMPTY_SETTINGS);

/**
 * Keep the sets in the project (the user's own copied into it, so nothing changes on screen) or each person's own again (the
 * project's taken out; the user's own, untouched meanwhile, apply again).
 */
export function keepQuadSettings(to: QuadWhere): Promise<unknown> | void {
  if (to === where()) return;
  return setProjectQuadSettings(to === 'project' ? useQuadUser.getState().settings : null);
}

/** Import a settings file's text; false when it is not one. */
export function importQuadSettings(text: string): boolean {
  let o: unknown;
  try { o = JSON.parse(text); } catch { return false; }
  if (!o || typeof o !== 'object' || !('classes' in o)) return false;
  saveQuadSettings(parseSettings(o));
  return true;
}
export const exportQuadSettings = (): string => serializeSettings(current());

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
