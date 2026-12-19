/**
 * Navigation providers (SDK 1.6, docs/plan-3d-mouse.md option C as a hook): an extension that moves the 3D view from a
 * device Lapin does not read itself (a 3D mouse through its maker's driver, a game pad, a tracker) is given the view as
 * plain numbers and sets it back. Nothing here knows any device or any maker's library: the extension brings that, under
 * its own licence, and Lapin stays MIT.
 *
 * The view in the active pane offers its navigator, as it lends its zoom to the zoom commands (zoom.ts): the 3D view a
 * `ViewNavigator` (kind '3d'), a plan, section, elevation, drafting view or sheet a `FlatNavigator` (kind '2d'). Each
 * provider's `attach` is called with it (at once when a view is already offered, else when one is), and what `attach`
 * returns is called when another pane becomes the active one, the view goes, or the provider is taken out. A provider that
 * has the device says so with `claimNavigation(id, true)`: while one does, Lapin's own 3D mouse reading (spaceNav.ts,
 * WebHID) leaves the motion and the buttons to it, so nothing moves twice.
 *
 * The 3D numbers are three.js's: metres, Z up, matrices column-major (Matrix4.toArray()). The 2D ones are the view's own,
 * turned as the screen shows them: x to the right, y up.
 */

import type { ComponentType } from 'react';

export type Vec3 = [number, number, number];
/** A box: [minX, minY, minZ, maxX, maxY, maxZ]. */
export type Box6 = [number, number, number, number, number, number];

/** The 3D view's camera as it is now. */
export interface NavView {
  /** Camera to world, column-major 4×4 (the camera looks down its −Z, its +Y up on the screen). */
  matrix: number[];
  /** True for the perspective camera, false for the orthographic one. */
  perspective: boolean;
  /** The perspective camera's vertical field of view, radians. */
  fov: number;
  /** Width over height of the view. */
  aspect: number;
  /** The perspective camera's frustum: [left, right, bottom, top, near, far] at the near plane. */
  frustum: [number, number, number, number, number, number];
  /** The orthographic camera's visible box in its own space: [left, bottom, −far, right, top, −near] (the zoom applied). */
  extents: Box6;
  /** The point the view turns about when the mouse orbits (the orbit's target). */
  target: Vec3;
}

/** A change to the camera: any of its parts. A matrix's roll is not kept (Lapin's views keep Z up). */
export interface NavViewChange {
  matrix?: number[];
  /** Vertical, radians (the perspective camera). */
  fov?: number;
  /** As NavView.extents: the orthographic zoom is taken from its height. */
  extents?: Box6;
}

/** What the 3D view gives a provider while its pane is the active one. */
export interface ViewNavigator {
  readonly kind: '3d';
  /** The canvas the view draws on. */
  readonly element: HTMLElement;
  view(): NavView;
  /** Moves the camera; ignored while walking or while a tool holds the view still. */
  setView(change: NavViewChange): void;
  /** The model's main body (what Fit frames); null when the view shows nothing. */
  modelBox(): Box6 | null;
  /** The selection's box; null when nothing selected is shown. */
  selectionBox(): Box6 | null;
  /** The first shown element a ray meets (only the selection's with `selectionOnly`): the point, or null. */
  hit(origin: Vec3, direction: Vec3, selectionOnly?: boolean): Vec3 | null;
  /** The mouse pointer on the view's near plane, in the world; null when it is not over the view. */
  pointer(): Vec3 | null;
  /** Where Lapin would turn now: the selection's middle (Orbit around selection), else the model under the pointer, else the target. */
  pivot(): Vec3;
}

/** A 2D view's frame as the screen shows it: its centre (x right, y up, in the view's units), pixels per unit, its size in pixels. */
export interface FlatView { cx: number; cy: number; scale: number; w: number; h: number }

/** What a 2D view (a plan, a section, an elevation, a drafting view, a sheet) gives a provider while its pane is the active one. */
export interface FlatNavigator {
  readonly kind: '2d';
  /** The element the view draws in. */
  readonly element: HTMLElement | SVGElement;
  /** Metres a unit of the view (1 for the model's views, 0.001 for a sheet's millimetres). */
  readonly unitsToMeters: number;
  /** What the view shows; null while it has no size yet. */
  view(): FlatView | null;
  /** Pans or zooms (the scale kept within the view's limits); not a step of the zoom history (ZP). */
  setView(change: { cx?: number; cy?: number; scale?: number }): void;
  /** The box of what the view draws, [minX, minY, maxX, maxY] as the screen shows it; null when it draws nothing. */
  bounds(): [number, number, number, number] | null;
  /** The mouse pointer over the view, in its units; null when it is not over it. */
  pointer(): [number, number] | null;
}

/** Either kind of view. */
export type AnyNavigator = ViewNavigator | FlatNavigator;

export interface NavigationProvider {
  /** Unique, the extension's module id first (`my-device.driver`). */
  id: string;
  /** Given the active pane's view; may return what to do when it stops being that. */
  attach(view: AnyNavigator): void | (() => void);
}

const providers = new Map<string, { p: NavigationProvider; detach: (() => void) | null }>();
const claims = new Set<string>();
let current: AnyNavigator | null = null;

function attachOne(entry: { p: NavigationProvider; detach: (() => void) | null }, view: AnyNavigator) {
  try {
    const d = entry.p.attach(view);
    const cleanup = typeof d === 'function' ? d : null;
    // Taken out (its remover called) while it attached: what it set up is undone now, as nothing will later.
    if (providers.get(entry.p.id) !== entry) { entry.detach = cleanup; detachOne(entry); return; }
    entry.detach = cleanup;
  } catch (e) {
    entry.detach = null;
    console.warn(`Navigation provider ${entry.p.id}: attach failed:`, e);
  }
}

function detachOne(entry: { detach: (() => void) | null; p: NavigationProvider }) {
  const d = entry.detach;
  entry.detach = null;
  if (d) { try { d(); } catch (e) { console.warn(`Navigation provider ${entry.p.id}: detach failed:`, e); } }
}

/** SDK 1.6: adds a navigation provider; gives what takes it out again (detached, its claim dropped). */
export function addNavigationProvider(p: NavigationProvider): () => void {
  if (!p || typeof p.id !== 'string' || !p.id || typeof p.attach !== 'function') throw new Error('A navigation provider needs an id and attach(view).');
  if (providers.has(p.id)) throw new Error(`A navigation provider ${p.id} is already added.`);
  const entry = { p, detach: null as (() => void) | null };
  providers.set(p.id, entry);
  if (current) attachOne(entry, current);
  return () => {
    if (providers.get(p.id) !== entry) return;
    providers.delete(p.id);
    claims.delete(p.id);
    detachOne(entry);
  };
}

/** SDK 1.6: a provider says it has the device (true) or has lost it (false); while any has, Lapin's own 3D mouse reading waits. */
export function claimNavigation(id: string, on: boolean): void {
  if (!providers.has(id)) return;
  if (on) claims.add(id); else claims.delete(id);
}

/** Whether a provider has the navigation (spaceNav's reading leaves it then). */
export const navigationClaimed = (): boolean => claims.size > 0;

/** The view offered now (the active pane's), replacing any other; null: none. */
export function setViewNavigator(view: AnyNavigator | null): void {
  if (current === view) return;
  if (current) for (const e of providers.values()) detachOne(e);
  current = view;
  if (view) for (const e of providers.values()) attachOne(e, view);
}

/** A view's offer while its pane is the active one (useViewNavigator.ts): what withdraws it, if it is still the one offered. */
export function offerNavigator(view: AnyNavigator): () => void {
  setViewNavigator(view);
  return () => { if (current === view) setViewNavigator(null); };
}

/**
 * One action a device's buttons can do (SDK 1.6). `icon`, when the action is one of the tools: the ribbon's icon, a React
 * component drawing an SVG in `currentColor` (lucide's props: `size`, `strokeWidth`), for a device that shows pictures.
 */
export interface NavigationAction { id: string; label: string; group: string; icon?: ComponentType<{ size?: number | string; strokeWidth?: number | string }> }

/**
 * The actions come from spaceNavButtons.ts, which tells them here when it loads (with the views): the SDK reaches the
 * command list only through this, never by importing it, as the extensions' loader runs before the module list is made
 * (bootOrder.test.ts).
 */
let actionSource: { list: () => NavigationAction[]; run: (id: string) => void } | null = null;
export function setNavigationActions(source: { list: () => NavigationAction[]; run: (id: string) => void }): void { actionSource = source; }

/**
 * SDK 1.6: what a device's buttons can do, for a navigation provider to list in its driver (a 3D mouse's button panel): the 3D
 * mouse's view actions, then every command (the keyboard shortcuts' ids) by its category, labels in the interface's language.
 * Empty until the first view has loaded.
 */
export const navigationActions = (): NavigationAction[] => actionSource?.list() ?? [];

/** SDK 1.6: runs one of navigationActions() by its id. */
export const runNavigationAction = (id: string): void => { if (typeof id === 'string' && id) actionSource?.run(id); };

/** For tests: everything taken out. */
export function resetNavigationProviders(): void {
  for (const e of providers.values()) detachOne(e);
  providers.clear();
  claims.clear();
  current = null;
  actionSource = null;
}
