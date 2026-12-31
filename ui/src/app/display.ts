/**
 * What the 2D views draw for the user's eyes only (a tester's report, decision 247): the plan's background
 * grid (F7, as AutoCAD's), and thin lines (TL, as Revit's; AutoCAD's LWT off): every line one pixel, whatever
 * its pen. Kept per user; the drawings themselves, sheets, PDF and DXF keep their pens, and snapping to the
 * grid stays as it is. The grid shows in the 3D view too, on the active storey (a tester's report, decision 312),
 * and so do the shapes drafted on plans, sections and reference planes, as lines on their view's plane (Drafts in
 * 3D, on by default), and an imported DXF's drawing on its view's plane (DXF in 3D, on by default: decision 382). In 3D the wheel zooms to the point under the cursor and a drag orbits round the selection
 * (else the point under the cursor), both on by default (report #89, viewport/navigate3d.ts). Picking can drill into
 * assemblies (a whole first, then its parts click by click; platform/assemblies.ts), off by default. SketchUp's
 * one-letter shortcuts in the 3D view (L line, R rectangle, P push/pull…; viewport/Sketch3D.tsx) are off by default too.
 */

import { create } from 'zustand';

/** Where the 3D view's gizmo stands on a selection: never, in Studio (its tab, or solids selected), or on every selection. */
export type GizmoMode = 'off' | 'studio' | 'always';
export const GIZMO_MODES: readonly GizmoMode[] = ['off', 'studio', 'always'];

export interface Display { grid: boolean; thinLines: boolean; drafts3d: boolean; dxf3d: boolean; zoomToCursor: boolean; orbitSelection: boolean; drillSelect: boolean; sketchupKeys: boolean; dragMove3d: boolean; gizmoMode: GizmoMode; directInput3d: boolean; directInput2d: boolean }

const KEY = 'lapin.display';

/**
 * The gizmo's mode as stored: `gizmoMode` when it is one of the three; else the old switch `gizmo3d`: true reads 'always', false (or
 * nothing: the old default was written with every display change, so an explicit "off" cannot be told from it) the new default 'studio'.
 */
export function gizmoModeOf(o: { gizmoMode?: unknown; gizmo3d?: unknown } | null): GizmoMode {
  if (o && GIZMO_MODES.includes(o.gizmoMode as GizmoMode)) return o.gizmoMode as GizmoMode;
  return o?.gizmo3d === true ? 'always' : 'studio';
}

/** What was kept, anything unreadable left at its default (the grid shown, the pens' widths). */
export function readDisplay(stored: unknown): Display {
  const o = stored as Partial<Display> | null;
  const obj = !!o && typeof o === 'object';
  return { grid: !(obj && o.grid === false), thinLines: !!(obj && o.thinLines === true), drafts3d: !(obj && o.drafts3d === false), dxf3d: !(obj && o.dxf3d === false),
    zoomToCursor: !(obj && o.zoomToCursor === false), orbitSelection: !(obj && o.orbitSelection === false),
    drillSelect: !!(obj && o.drillSelect === true), sketchupKeys: !!(obj && o.sketchupKeys === true),
    dragMove3d: !(obj && o.dragMove3d === false), gizmoMode: gizmoModeOf(obj ? o : null),
    directInput3d: !(obj && o.directInput3d === false), directInput2d: !!(obj && o.directInput2d === true) };
}

function read(): Display {
  try { return readDisplay(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return readDisplay(null); }
}

export const useDisplay = create<Display>(() => read());

export function setDisplay(patch: Partial<Display>): void {
  useDisplay.setState(patch);
  try { localStorage.setItem(KEY, JSON.stringify(useDisplay.getState())); } catch { /* kept for this session */ }
}

export const toggleGrid = () => setDisplay({ grid: !useDisplay.getState().grid });
export const toggleThinLines = () => setDisplay({ thinLines: !useDisplay.getState().thinLines });
export const toggleDrafts3d = () => setDisplay({ drafts3d: !useDisplay.getState().drafts3d });
/** An imported DXF's drawing in the 3D view (decision 382), on by default. */
export const toggleDxf3d = () => setDisplay({ dxf3d: !useDisplay.getState().dxf3d });
export const toggleZoomToCursor = () => setDisplay({ zoomToCursor: !useDisplay.getState().zoomToCursor });
export const toggleOrbitSelection = () => setDisplay({ orbitSelection: !useDisplay.getState().orbitSelection });
export const toggleDrillSelect = () => setDisplay({ drillSelect: !useDisplay.getState().drillSelect });
/** SketchUp's one-letter shortcuts in the 3D view (decision 376), off by default: they would shadow Lapin's two-letter ones. */
export const toggleSketchupKeys = () => setDisplay({ sketchupKeys: !useDisplay.getState().sketchupKeys });

/**
 * Direct input (docs/plan-unified-modelling.md §4.1, decision 3800): SketchUp's inference and typed value on the drawing commands
 * (Line, Rectangle, Circle, Offset), a switch over the same commands, kept per computer: on by default in the 3D view (SketchUp's
 * users arrive there), off in the 2D views (where only its typed value applies).
 */
export const toggleDirectInput = (view3d: boolean) => (view3d ? setDisplay({ directInput3d: !useDisplay.getState().directInput3d }) : setDisplay({ directInput2d: !useDisplay.getState().directInput2d }));

/** Pressing on a selected element in 3D and dragging moves it (docs/plan-3d-modelling.md), on by default; off, the drag orbits. */
export const toggleDragMove3d = () => setDisplay({ dragMove3d: !useDisplay.getState().dragMove3d });

/**
 * The gizmo on the 3D view's selection (viewport/Gizmo3D.tsx; in-app idea #322, forum topic 541, docs/plan-gizmo-universal.md): shown in
 * Studio by default (its tab, or Studio solids selected), never, or on every selection. Move, Copy and Rotate show it for their own
 * handles whatever the mode.
 */
export const nextGizmoMode = (m: GizmoMode): GizmoMode => GIZMO_MODES[(GIZMO_MODES.indexOf(m) + 1) % GIZMO_MODES.length];
export const setGizmoMode = (gizmoMode: GizmoMode) => setDisplay({ gizmoMode });
export const cycleGizmoMode = () => setGizmoMode(nextGizmoMode(useDisplay.getState().gizmoMode));

/** A pen's width on screen (px): its paper width at the view's scale, within what a screen shows well; one pixel with thin lines. */
export const screenWidth = (paperMm: number, pxPerMm: number, thin: boolean): number => (thin ? 1 : Math.min(4, Math.max(0.5, paperMm * pxPerMm)));

/**
 * How a drawing's pens are drawn (issue #281): `screen`, a plan or a section on screen (screenWidth); `sheet`, a sheet on
 * screen, true to paper at every zoom (never under half a pixel) whatever thin lines says, as sheets keep their pens;
 * `paper`, printing, exactly the paper width, as the PDF has it.
 */
export type PenWidths = 'screen' | 'sheet' | 'paper';
export const penWidth = (paperMm: number, pxPerMm: number, thin: boolean, widths: PenWidths): number =>
  widths === 'paper' ? paperMm * pxPerMm : widths === 'sheet' ? Math.max(0.5, paperMm * pxPerMm) : screenWidth(paperMm, pxPerMm, thin);
