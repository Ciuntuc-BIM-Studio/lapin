/**
 * The state and the pure rules of the dialog frame (T2 of docs/plan-ui-consolidation.md): what a collapsed group says in one
 * line, which values differ from their style, which tab key goes where, and what the user left hidden, collapsed or picked,
 * kept per dialog in this browser's storage (nothing is sent anywhere). Everything here is plain data in, plain data out;
 * `DialogFrame.tsx` draws it.
 */

import { create } from 'zustand';

/** The longest a collapsed group's summary runs before it is cut with an ellipsis. */
export const SUMMARY_MAX = 64;

/** A one-line summary from the parts that are worth saying: empty ones are left out, the rest joined by a middle dot; "—" when nothing is left. */
export function summaryLine(parts: readonly (string | number | null | undefined | false)[], max = SUMMARY_MAX): string {
  const text = parts.filter((p): p is string | number => p !== null && p !== undefined && p !== false && String(p).trim() !== '').map((p) => String(p).trim()).join(' · ');
  if (!text) return '—';
  return text.length > max ? `${text.slice(0, Math.max(1, max - 1)).trimEnd()}…` : text;
}

/** Millimetres as the summaries write them: whole numbers, one decimal under 10 mm; metres in. */
export function mmText(metres: number | null | undefined): string | null {
  if (typeof metres !== 'number' || !Number.isFinite(metres)) return null;
  const mm = metres * 1000;
  return Math.abs(mm) >= 10 ? String(Math.round(mm)) : String(Math.round(mm * 10) / 10);
}

/**
 * The keys of a style's values that the current values no longer have. `same` compares one key's two values (a style says what
 * it sets, so a key it does not name is never reported); an empty list: the type is what its style makes of it.
 */
export function differingKeys<T extends Record<string, unknown>>(style: T, current: Record<string, unknown>, same: (expected: unknown, actual: unknown) => boolean): string[] {
  return Object.keys(style).filter((k) => !same(style[k], current[k]));
}

/** Whether any of a row's or group's keys is among the differing ones. */
export const anyDiffers = (differing: readonly string[], keys: readonly string[]): boolean => keys.some((k) => differing.includes(k));

/** What a user left of one dialog: the browser hidden, the groups collapsed or opened against their default, the tab shown. */
export interface FrameState {
  hidden: boolean;
  rail: string | null;
  tab: string | null;
  view: string | null;
  /** Group id → collapsed (true) or open (false); a group not named has its default. */
  collapsed: Record<string, boolean>;
}
export const EMPTY_FRAME: FrameState = { hidden: false, rail: null, tab: null, view: null, collapsed: {} };

export const isCollapsed = (s: FrameState, group: string, fallback = false): boolean => s.collapsed[group] ?? fallback;
export const toggleGroup = (s: FrameState, group: string, fallback = false): FrameState => ({ ...s, collapsed: { ...s.collapsed, [group]: !isCollapsed(s, group, fallback) } });
export const withTab = (s: FrameState, tab: string): FrameState => (s.tab === tab ? s : { ...s, tab });
export const withHidden = (s: FrameState, hidden: boolean): FrameState => (s.hidden === hidden ? s : { ...s, hidden });

/** Where a part of the preview lives in the settings: its tab and its group. */
export interface PartTarget { tab: string; group: string }

/**
 * Picking a part in the preview (a pane, the frame, the glass): its tab comes up and its group opens, so the settings are in
 * view; a part nobody knows leaves the state as it is.
 */
export function revealPart(s: FrameState, parts: Readonly<Record<string, PartTarget>>, part: string): FrameState {
  const target = parts[part];
  if (!target) return s;
  return { ...s, tab: target.tab, collapsed: { ...s.collapsed, [target.group]: false } };
}

/** The tab a key moves to in a tab list (arrows wrap, Home and End go to the ends); null for any other key. */
export function tabKeyTarget(ids: readonly string[], current: string | null, key: string): string | null {
  if (ids.length === 0) return null;
  const i = Math.max(0, ids.indexOf(current ?? ids[0]));
  if (key === 'ArrowRight' || key === 'ArrowDown') return ids[(i + 1) % ids.length];
  if (key === 'ArrowLeft' || key === 'ArrowUp') return ids[(i - 1 + ids.length) % ids.length];
  if (key === 'Home') return ids[0];
  if (key === 'End') return ids[ids.length - 1];
  return null;
}

/** The tab to show: the remembered one if the dialog still has it, else the first. */
export const shownTab = (ids: readonly string[], wanted: string | null): string | null => (wanted && ids.includes(wanted) ? wanted : ids[0] ?? null);

// ─── Kept per dialog ────────────────────────────────────────────────────────

const KEY = 'lapin.dialogFrame';

interface Stored { newFrame?: boolean; /** The user ticked or unticked it: only then is `newFrame` theirs (otherwise the default, on, applies: audit P3). */ chosen?: boolean; dialogs?: Record<string, Partial<FrameState>> }

/** Reads what was kept; anything unreadable is left out. */
export function parseStored(raw: string | null): Stored {
  if (!raw) return {};
  try {
    const o = JSON.parse(raw) as Stored;
    if (!o || typeof o !== 'object') return {};
    const dialogs: Record<string, Partial<FrameState>> = {};
    for (const [id, d] of Object.entries(o.dialogs ?? {})) {
      if (!d || typeof d !== 'object') continue;
      const collapsed: Record<string, boolean> = {};
      for (const [g, v] of Object.entries(d.collapsed ?? {})) if (typeof v === 'boolean') collapsed[g] = v;
      dialogs[id] = {
        hidden: d.hidden === true, collapsed,
        rail: typeof d.rail === 'string' ? d.rail : null, tab: typeof d.tab === 'string' ? d.tab : null, view: typeof d.view === 'string' ? d.view : null,
      };
    }
    return { newFrame: o.chosen === true ? o.newFrame === true : true, chosen: o.chosen === true, dialogs };
  } catch { return {}; }
}

const read = (): Stored => { try { return parseStored(localStorage.getItem(KEY)); } catch { return {}; } };
const write = (s: Stored) => { try { localStorage.setItem(KEY, JSON.stringify(s)); } catch { /* storage may be blocked: the frame works without */ } };

interface FrameStore {
  /** "Use the new dialog frame" (View → Interface…): on by default (audit P3), off only where the user unticked it. */
  newFrame: boolean;
  /** Whether the user has set it themselves. */
  chosen: boolean;
  dialogs: Record<string, FrameState>;
  setNewFrame: (on: boolean) => void;
  setState: (dialog: string, next: FrameState) => void;
}

const initial = read();
export const useDialogFrames = create<FrameStore>((set, get) => ({
  newFrame: initial.newFrame ?? true,
  chosen: initial.chosen ?? false,
  dialogs: Object.fromEntries(Object.entries(initial.dialogs ?? {}).map(([id, d]) => [id, { ...EMPTY_FRAME, ...d }])),
  setNewFrame: (on) => { set({ newFrame: on, chosen: true }); persist(get()); },
  setState: (dialog, next) => { set({ dialogs: { ...get().dialogs, [dialog]: next } }); persist(get()); },
}));

function persist(s: FrameStore) {
  write({ newFrame: s.newFrame, chosen: s.chosen, dialogs: s.dialogs });
}

/** One dialog's state and its setter. */
export function useFrameState(dialog: string): [FrameState, (f: (s: FrameState) => FrameState) => void] {
  const state = useDialogFrames((s) => s.dialogs[dialog]) ?? EMPTY_FRAME;
  const set = (f: (s: FrameState) => FrameState) => { const cur = useDialogFrames.getState().dialogs[dialog] ?? EMPTY_FRAME; useDialogFrames.getState().setState(dialog, f(cur)); };
  return [state, set];
}
