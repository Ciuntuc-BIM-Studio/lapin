/**
 * An edit scope, as Blender's edit mode: a module isolates what it works on
 * (an MEP system, a sketch). While it is on, what lies outside it is drawn
 * faded (the plan's drawing and the 3D) and cannot be picked or box-selected,
 * but stays to snap to. Done (or Esc with nothing else to cancel) leaves it;
 * the module may finish its work then (resolve fittings, check).
 */

import type { ComponentType } from 'react';
import { create } from 'zustand';
import type { NodeDto, RelationDto } from '../engine/protocol';
import type { RibbonTabDef } from './module';
import { useUi } from '../app/store';

export interface Scope {
  /** What the scope is on (a system's id). */
  id: string;
  /** Shown in the bar: "Heating". */
  label: string;
  /** The module's word for it: "System". */
  kind?: string;
  /** Whether an element belongs to the scope (read again as the model changes). */
  includes: (node: NodeDto) => boolean;
  /**
   * The ids the scope hides while it is on, in plans, sections, elevations and 3D (decision 3815: the model a shell built, to show
   * its schema alone); read again as the model changes and when the module calls `refreshScopeHidden`. Not saved, not undone,
   * apart from the user's own temporary hide (scopeHidden.ts).
   */
  hides?: (nodes: ReadonlyMap<string, NodeDto>, relations: ReadonlyMap<string, RelationDto>) => string[];
  /** True while the module takes Esc itself (a sketch edited inside the scope): the shell's Esc does not leave the scope then. */
  holdsEsc?: () => boolean;
  /** The module's own part of the scope's bar, before Done (an MEP system's open ends). */
  bar?: ComponentType;
  /** The module's own panels while the scope is on, in place of the project browser and (with nothing outside `keeps` selected) the properties. */
  browser?: ComponentType;
  properties?: ComponentType;
  /** Whether a selected element keeps its ordinary properties. */
  keeps?: (id: string) => boolean;
  /** The whole bar over the view, in place of the shell's. */
  head?: ComponentType;
  /** Called on Done, before the scope closes. */
  onDone?: () => void | Promise<void>;
  /**
   * Undo and Redo while the scope is on (decision 3844: the shell's edit mode steps through its draft): true when the scope took
   * the key, false to let the project's own undo or redo go on.
   */
  undo?: () => boolean;
  redo?: () => boolean;
  /**
   * The view whose drawing the engine already draws for the scope (a sketch board's: the rest halftone, the board's own lines at
   * full ink, `Halftones.MarkSketchBoard`). Shown there, the plan does not fade its drawing again (forum topic 430).
   */
  ownView?: string;
  /**
   * The scope's contextual ribbon tab (decision 3676, as Revit's *Modify | …* tabs): shown after the others only while the scope
   * is on, and made the current tab when it opens; the tab that was current comes back when it closes.
   */
  tab?: RibbonTabDef;
}

/** Whether a view's drawing is faded for the scope: always, but on the scope's own view, which the engine draws faded itself. */
export function fadesDrawing(scope: Scope | null, viewId: string | null | undefined): boolean {
  return !!scope && !(scope.ownView && scope.ownView === viewId);
}

/**
 * The drawing's marks a click or a box may take: all of them outside a scope; inside one, those of what it includes (a sketch
 * board's own lines, forum topic 430), never none.
 */
export function pickableMarks<M extends { id: string }>(marks: M[] | undefined, nodes: ReadonlyMap<string, NodeDto>): M[] | undefined {
  if (!marks || !useScope.getState().scope) return marks;
  return marks.filter((m) => inScope(m.id, nodes));
}

export const useScope = create<{ scope: Scope | null }>(() => ({ scope: null }));

/** The tab that was current before a scope's contextual tab took its place. */
let tabBefore: string | null | undefined;

export function enterScope(scope: Scope): void {
  const was = useScope.getState().scope;
  useScope.setState({ scope });
  if (scope.tab) {
    if (!was?.tab) tabBefore = useUi.getState().tab;
    useUi.setState({ tab: scope.tab.id });
  } else if (was?.tab) restoreTab(was.tab.id);
  // What was selected outside the scope is let go.
  const { selected } = useUi.getState();
  if (selected.length) useUi.setState({ selected: [], selection: null });
}

export async function exitScope(finish = true): Promise<void> {
  const s = useScope.getState().scope;
  if (!s) return;
  if (finish) await s.onDone?.();
  useScope.setState({ scope: null });
  if (s.tab) restoreTab(s.tab.id);
}

function restoreTab(id: string): void {
  if (useUi.getState().tab === id) useUi.setState({ tab: tabBefore ?? null });
  tabBefore = undefined;
}

/** Whether a node may be picked now: every node outside a scope, only the scope's inside one. */
export function pickable(node: NodeDto | null | undefined): boolean {
  const s = useScope.getState().scope;
  return !!node && (!s || s.includes(node));
}

/** Whether a picked id (an element, or `owner#part`) may be taken now: anything outside a scope; inside one, only what it includes. */
export function inScope(id: string, nodes: ReadonlyMap<string, NodeDto>): boolean {
  if (!useScope.getState().scope) return true;
  const hash = id.indexOf('#');
  return pickable(nodes.get(hash > 0 ? id.slice(0, hash) : id));
}

/**
 * Keys and clicks a module takes before the shell does: Tab (a handler returns true when it took the press; otherwise Tab
 * folds the panels as before) and a double click on an element in 3D (after the reference planes and groups).
 */
export const tabHandlers = new Set<() => boolean>();
export type DoubleClickView = 'plan' | 'drawing' | '3d';
/**
 * A double click on an element (or on nothing: null) in a plan, a section or elevation, or the 3D view (forum topic 383,
 * decision 1167: each module opens its elements' edit modes; viewport/doubleClickEdit.ts asks them in turn).
 */
export const doubleClickHandlers = new Set<(id: string | null, view: DoubleClickView) => boolean>();

/** A plain click on the 3D view, before it picks (`part`: the key of the element's mesh part under the cursor, when it has one): a handler returns true when it took the click (an edit mode that owns the picking, as the SubD cage's). */
export const pickHandlers = new Set<(nodeId: string | null, part?: string) => boolean>();
