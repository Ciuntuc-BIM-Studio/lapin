/**
 * The ribbon's hidden tools (docs/plan-ui-consolidation.md, T1b, decision 2440): the ⚙ at the end of each tab's band lists the
 * tab's tools, each with a checkbox. One list for the whole app (not per workspace), kept for this user in the browser's storage
 * (the desktop window's and the web build's alike), and it holds the HIDDEN tool ids, so a tool an update adds shows by default.
 * A tool is hidden by its id wherever the ribbon repeats it (Modify stands on many tabs). Hiding is only visual: the tool stays
 * in Commands…, the command line, its keys, My tools and the rails. The rails keep lists of their own (app/hotbar.ts) and the
 * interface presets never touch this one.
 */

import { create } from 'zustand';
import type { RibbonGroupDef, RibbonTabDef, ToolDef } from '../platform/module';

const KEY = 'lapin.ribbon.hidden';

/** What was kept: the ids, anything unreadable or repeated left out. */
export function readHiddenTools(stored: unknown): string[] {
  if (!Array.isArray(stored)) return [];
  return [...new Set(stored.filter((x): x is string => typeof x === 'string' && x !== ''))];
}

function readStored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useHiddenTools = create<{ ids: string[] }>(() => ({ ids: readHiddenTools(readStored()) }));

function keep(ids: string[]): void {
  useHiddenTools.setState({ ids });
  try { localStorage.setItem(KEY, JSON.stringify(ids)); } catch { /* kept for this session */ }
}

/** Ids hidden (`hide`) or shown again. */
export const withHidden = (ids: readonly string[], these: readonly string[], hide: boolean): string[] =>
  hide ? [...new Set([...ids, ...these])] : ids.filter((id) => !these.includes(id));

export const setToolsHidden = (these: readonly string[], hide: boolean): void => keep(withHidden(useHiddenTools.getState().ids, these, hide));

/** Every tool shown again (no ids), or only these. */
export const resetHiddenTools = (these?: readonly string[]): void => keep(these ? withHidden(useHiddenTools.getState().ids, these, false) : []);

/**
 * A tool as the ribbon draws it, null when it is hidden. A pulldown whose own id is hidden, or whose variants all are, goes
 * whole; with some variants hidden it keeps the rest (a split button then presses the first that is left).
 */
export function visibleTool(tl: ToolDef, hidden: ReadonlySet<string>): ToolDef | null {
  if (hidden.has(tl.id)) return null;
  if (!tl.items?.length) return tl;
  const items = tl.items.filter((x) => !hidden.has(x.id));
  if (items.length === 0) return null;
  return items.length === tl.items.length ? tl : { ...tl, items };
}

/** A tab's groups as the ribbon draws them: the hidden tools left out, a group with none left gone. */
export function visibleGroups(groups: readonly RibbonGroupDef[], hidden: ReadonlySet<string>): RibbonGroupDef[] {
  if (hidden.size === 0) return [...groups];
  const some = (tools: readonly ToolDef[]) => tools.map((t) => visibleTool(t, hidden)).filter((t): t is ToolDef => t !== null);
  return groups.flatMap((g) => {
    const tools = some(g.tools);
    const small = g.small ? some(g.small) : undefined;
    return tools.length || small?.length ? [{ ...g, tools, small }] : [];
  });
}

/** How many of a tab's tools are hidden (a pulldown counts its hidden variants, or itself when its own id is hidden). */
export function hiddenCount(tab: RibbonTabDef, hidden: ReadonlySet<string>): number {
  if (hidden.size === 0) return 0;
  let n = 0;
  for (const g of tab.groups) for (const t of [...g.tools, ...(g.small ?? [])]) {
    if (t.items?.length) n += hidden.has(t.id) ? 1 : t.items.filter((x) => hidden.has(x.id)).length;
    else if (hidden.has(t.id)) n++;
  }
  return n;
}

/** Every id a tab lists (tools and variants): what Reset on the tab shows again. */
export const tabToolIds = (tab: RibbonTabDef): string[] =>
  tab.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])].flatMap((t) => [t.id, ...(t.items ?? []).map((x) => x.id)]));

/** The tab whose tools the ⚙ dialog lists first. */
export const useToolsDialogTab = create<{ tab: string | null }>(() => ({ tab: null }));
