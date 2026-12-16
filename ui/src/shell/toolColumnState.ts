/**
 * The tool column's state (docs/plan-archicad-interface.md, A3): shown or hidden at any time (View → Panels, the command
 * "Tool column: show or hide", the Interface dialog), which of its groups are open and which sections of them, kept in the browser's
 * storage as a convenience for this computer.
 */

import { create } from 'zustand';
import { layoutPartOn, useLayoutStyle } from '../app/layoutStyle';
import type { ColumnGroupId } from './columnGroups';

export interface ToolColumnState {
  /** Shown (true), hidden (false), or null: as the optional layout says (its Tool column part, on by default there). */
  open: boolean | null;
  /** The groups opened (a group opens to show its tools; closed, it is one button). */
  groups: ColumnGroupId[];
  /** A section's own choice, by `ColumnSection.key`; none: the group's first, or the one with the tool that is on. */
  sections: Record<string, boolean>;
}

const KEY = 'lapin.toolColumn';
const IDS: readonly string[] = ['select', 'design', 'document', 'organise'];
/** Until the user chooses, the Design group is open: the column is never an empty strip. */
const DEFAULT: ToolColumnState = { open: null, groups: ['design'], sections: {} };

/** The state from what was kept; anything unreadable is the default. */
export function readToolColumn(raw: unknown): ToolColumnState {
  const o = raw as Partial<Record<keyof ToolColumnState, unknown>> | null;
  if (!o || typeof o !== 'object') return { ...DEFAULT, groups: [...DEFAULT.groups], sections: {} };
  const sections: Record<string, boolean> = {};
  if (o.sections && typeof o.sections === 'object') for (const [k, v] of Object.entries(o.sections as Record<string, unknown>)) if (typeof v === 'boolean') sections[k] = v;
  return {
    open: typeof o.open === 'boolean' ? o.open : null,
    groups: Array.isArray(o.groups) ? o.groups.filter((g): g is ColumnGroupId => typeof g === 'string' && IDS.includes(g)) : [...DEFAULT.groups],
    sections,
  };
}

function load(): ToolColumnState {
  try { return readToolColumn(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return readToolColumn(null); }
}

export const useToolColumn = create<ToolColumnState>(() => load());

function save(): void {
  const { open, groups, sections } = useToolColumn.getState();
  try { localStorage.setItem(KEY, JSON.stringify({ open, groups, sections })); } catch { /* a convenience only */ }
}

/** Whether the column is shown: the user's own choice, else what the optional layout's Tool column part says. */
export const columnVisible = (open: boolean | null, layoutOn: boolean): boolean => open ?? layoutOn;

export const toolColumnShown = (): boolean => columnVisible(useToolColumn.getState().open, layoutPartOn(useLayoutStyle.getState(), 'toolColumn'));

export function useToolColumnShown(): boolean {
  const open = useToolColumn((s) => s.open);
  const layout = useLayoutStyle((s) => layoutPartOn(s, 'toolColumn'));
  return columnVisible(open, layout);
}

export function setToolColumnOpen(open: boolean): void { useToolColumn.setState({ open }); save(); }
export function toggleToolColumn(): void { setToolColumnOpen(!toolColumnShown()); }

/** A group opened or closed. */
export function toggleColumnGroup(id: ColumnGroupId): void {
  const g = useToolColumn.getState().groups;
  useToolColumn.setState({ groups: g.includes(id) ? g.filter((x) => x !== id) : [...g, id] });
  save();
}

/** A section opened or closed; `now` is what it shows now (its default included). */
export function setColumnSection(key: string, open: boolean): void {
  useToolColumn.setState({ sections: { ...useToolColumn.getState().sections, [key]: open } });
  save();
}
