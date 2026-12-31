/**
 * The user's own arrangement of a class's Properties (forum topic 571, step 3; decision 5181): only what differs from the layout
 * file, so updates to the defaults still arrive. A star puts a row in **My properties** above Basic (the row stays in its place),
 * **Arrange** moves a row to another sub-category, hides it, or gives it a drag step. A name the layout no longer knows, a
 * sub-category that is gone or a file that is not one is skipped with a message and never leaves the panel empty; **Back to the
 * default** (an empty arrangement) is always there. Pure: no React, no store.
 */

import type { LayoutGroup, LayoutItem, ResolvedLayout, ResolvedTab } from './descriptors';

export interface UserLayout {
  /** The properties starred, in the user's order. */
  myProperties?: string[];
  /** Property → the id of the sub-category it was moved to (`model.basic.Geometry`). */
  move?: Record<string, string>;
  /** Properties left out of the panel. */
  hide?: string[];
  /** Property → its drag step, in its unit (mm, degrees, a count). */
  step?: Record<string, number>;
}

const names = (v: unknown): string[] => (Array.isArray(v) ? [...new Set(v.filter((x): x is string => typeof x === 'string' && x.length > 0))] : []);

/** One class's arrangement read from what was stored: anything that is not a name or a finite positive step is dropped. */
export function readUserLayout(v: unknown): UserLayout {
  const o = v && typeof v === 'object' ? (v as Record<string, unknown>) : {};
  const out: UserLayout = {};
  const mine = names(o.myProperties);
  if (mine.length) out.myProperties = mine;
  const hide = names(o.hide);
  if (hide.length) out.hide = hide;
  for (const key of ['move', 'step'] as const) {
    const m = o[key];
    if (!m || typeof m !== 'object' || Array.isArray(m)) continue;
    const kept: Record<string, never> = {};
    for (const [k, val] of Object.entries(m as Record<string, unknown>)) {
      if (key === 'move' ? typeof val === 'string' && val : typeof val === 'number' && Number.isFinite(val) && val > 0) (kept as Record<string, unknown>)[k] = val;
    }
    if (Object.keys(kept).length) (out as Record<string, unknown>)[key] = kept;
  }
  return out;
}

/** Every class's arrangement, as stored (a stored value that is not an object of objects is no arrangement). */
export function readUserLayouts(v: unknown): Record<string, UserLayout> {
  const out: Record<string, UserLayout> = {};
  if (!v || typeof v !== 'object' || Array.isArray(v)) return out;
  for (const [cls, u] of Object.entries(v as Record<string, unknown>)) {
    const r = readUserLayout(u);
    if (Object.keys(r).length) out[cls] = r;
  }
  return out;
}

export const isEmptyUserLayout = (u: UserLayout | undefined): boolean => !u || Object.keys(readUserLayout(u)).length === 0;

export interface Arranged {
  layout: ResolvedLayout;
  /** The starred rows that apply to this element, in the user's order. */
  mine: LayoutItem[];
}

const itemName = (i: LayoutItem): string | null => (i.kind === 'section' ? null : i.name);

/** The groups of a resolved tab, the Model tab's main categories included, in one list. */
function groupsOf(tab: ResolvedTab): LayoutGroup[] {
  return [...(tab.main.basic ?? []), ...(tab.main.advanced ?? []), ...tab.groups];
}

/**
 * The layout with the user's arrangement over it: starred rows collected (their places unchanged), moved rows taken out of their
 * sub-category and put at the end of the one named, hidden rows removed. A sub-category left without rows is left out, as the
 * resolver leaves one out. Names or sub-categories that are not there are skipped with a message to `warn`.
 */
export function applyUserLayout(resolved: ResolvedLayout, user: UserLayout | undefined, warn?: (m: string) => void): Arranged {
  const u = readUserLayout(user);
  const all = new Map<string, LayoutItem>();
  const groupById = new Map<string, LayoutGroup>();
  for (const tab of Object.values(resolved.tabs)) {
    if (!tab) continue;
    for (const g of groupsOf(tab)) {
      groupById.set(g.id, g);
      for (const i of g.items) { const n = itemName(i); if (n) all.set(n, i); }
    }
  }
  const mine: LayoutItem[] = [];
  for (const n of u.myProperties ?? []) {
    const i = all.get(n);
    if (i) mine.push(i); else warn?.(`My properties: “${n}” is not in this panel now, skipped.`);
  }
  if (!u.move && !u.hide) return { layout: resolved, mine };
  const hidden = new Set(u.hide ?? []);
  const moves = new Map<string, LayoutItem[]>();
  const moved = new Set<string>();
  for (const [n, to] of Object.entries(u.move ?? {})) {
    const i = all.get(n);
    if (!i) { warn?.(`Moved rows: “${n}” is not in this panel now, skipped.`); continue; }
    if (!groupById.has(to)) { warn?.(`Moved rows: “${to}” is not a sub-category of this panel now, “${n}” stays where it was.`); continue; }
    if (hidden.has(n)) continue;
    moved.add(n);
    moves.set(to, [...(moves.get(to) ?? []), i]);
  }
  const cut = (g: LayoutGroup): LayoutGroup | null => {
    const items = [...g.items.filter((i) => { const n = itemName(i); return !n || (!hidden.has(n) && !moved.has(n)); }), ...(moves.get(g.id) ?? [])];
    return items.length ? { ...g, items } : null;
  };
  const tabs: ResolvedLayout['tabs'] = {};
  for (const [k, tab] of Object.entries(resolved.tabs)) {
    if (!tab) continue;
    const main: ResolvedTab['main'] = {};
    for (const m of ['basic', 'advanced'] as const) {
      const list = (tab.main[m] ?? []).map(cut).filter((g): g is LayoutGroup => !!g);
      if (list.length) main[m] = list;
    }
    (tabs as Record<string, ResolvedTab>)[k] = { ...tab, main, groups: tab.groups.map(cut).filter((g): g is LayoutGroup => !!g) };
  }
  return { layout: { ...resolved, tabs }, mine };
}

/** An arrangement with a row starred or unstarred. */
export function toggleStar(u: UserLayout | undefined, name: string): UserLayout {
  const cur = readUserLayout(u);
  const mine = cur.myProperties ?? [];
  const next = mine.includes(name) ? mine.filter((n) => n !== name) : [...mine, name];
  return tidy({ ...cur, myProperties: next });
}

/** …with a row moved to a sub-category (back to where it was when `to` is its own: pass null). */
export function moveRow(u: UserLayout | undefined, name: string, to: string | null): UserLayout {
  const cur = readUserLayout(u);
  const move = { ...(cur.move ?? {}) };
  if (to) move[name] = to; else delete move[name];
  return tidy({ ...cur, move });
}

/** …with a row hidden or shown again. */
export function setHidden(u: UserLayout | undefined, name: string, hidden: boolean): UserLayout {
  const cur = readUserLayout(u);
  const rest = (cur.hide ?? []).filter((n) => n !== name);
  return tidy({ ...cur, hide: hidden ? [...rest, name] : rest });
}

/** …with a row's drag step set (null or 0: the default one). */
export function setStep(u: UserLayout | undefined, name: string, step: number | null): UserLayout {
  const cur = readUserLayout(u);
  const s = { ...(cur.step ?? {}) };
  if (step != null && Number.isFinite(step) && step > 0) s[name] = step; else delete s[name];
  return tidy({ ...cur, step: s });
}

function tidy(u: UserLayout): UserLayout { return readUserLayout(u); }

/** The names of the rows an arrangement hides, for the list that brings them back. */
export const hiddenNames = (u: UserLayout | undefined): string[] => readUserLayout(u).hide ?? [];
