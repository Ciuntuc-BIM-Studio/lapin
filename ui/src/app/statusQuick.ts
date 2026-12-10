/**
 * The quick controls in the status bar (forum topic 439, docs/plan-ui-consolidation.md T6): which are shown, kept per user in
 * the browser's storage, and what they say. The values and the lists in their popovers are pure functions of what the
 * engine reports, so they are tested without a window.
 */

import { create } from 'zustand';

export type QuickControl = 'layers' | 'graphics';
export const QUICK_CONTROLS: readonly QuickControl[] = ['layers', 'graphics'];

export type QuickSettings = Record<QuickControl, boolean>;

const KEY = 'lapin.statusQuick';

/** The settings from what was kept: a control is shown unless the user hid it (anything unreadable is the default). */
export function readQuick(stored: unknown): QuickSettings {
  const o = stored && typeof stored === 'object' ? stored as Record<string, unknown> : {};
  return { layers: o.layers !== false, graphics: o.graphics !== false };
}

function stored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useStatusQuick = create<QuickSettings>(() => readQuick(stored()));

export function setQuickShown(control: QuickControl, shown: boolean): void {
  useStatusQuick.setState({ [control]: shown } as Partial<QuickSettings>);
  const { layers, graphics } = useStatusQuick.getState();
  try { localStorage.setItem(KEY, JSON.stringify({ layers, graphics })); } catch { /* kept for this session */ }
}

// ---- Layers ----

export interface QuickLayer { name: string; visible: boolean; locked: boolean }

/** What the Layers pill says: "All" while every layer is shown, else how many are ("3/5"). */
export function layersValue(layers: readonly QuickLayer[]): { text: string; hidden: number } {
  const hidden = layers.filter((l) => !l.visible).length;
  return { text: hidden === 0 ? 'All' : `${layers.length - hidden}/${layers.length}`, hidden };
}

export interface LayerItem { name: string; visible: boolean; locked: boolean; current: boolean }

/** The layers the popover lists, in the project's order, the current one marked (a layer that is gone is not marked). */
export const layerItems = (layers: readonly QuickLayer[], current: string): LayerItem[] =>
  layers.map((l) => ({ name: l.name, visible: l.visible, locked: l.locked, current: l.name === current }));

// ---- Graphic overrides of the view in front ----

export interface ViewGraphicsInfo {
  /** The graphics set the view draws from (its own choice, or its style's), if any. */
  graphicsSet?: string | null;
  fromStyle?: boolean;
  /** The view has graphics of its own (categories, classes, filters…). */
  ownCount: number;
  sets: { id: string; name: string }[];
}

/** What the pill says: the shared set's name, else "Own" when the view overrides things itself, else "None". */
export function graphicsValue(v: ViewGraphicsInfo | null): string {
  if (!v) return 'None';
  if (v.graphicsSet) return v.sets.find((s) => s.id === v.graphicsSet)?.name ?? 'None';
  return v.ownCount > 0 ? 'Own' : 'None';
}

/** One entry of the popover: what it says, whether it is the current choice, and the command that picks it (one undo step). */
export interface QuickChoice { id: string; label: string; raw?: boolean; checked: boolean; command: string; args: Record<string, unknown> }
export interface QuickGroup { heading: string; choices: QuickChoice[] }

/**
 * The popover's groups for the view `viewId`: its view style (named by the user, or by the discipline) and its graphics set
 * (the view's own, or a set the project shares). `style`: the view's own choice (null: by the discipline).
 */
export function graphicsGroups(viewId: string, v: ViewGraphicsInfo, styles: { id: string; name: string }[], style: { id: string | null; byDiscipline: string }): QuickGroup[] {
  const groups: QuickGroup[] = [];
  if (styles.length) groups.push({
    heading: 'View style',
    choices: [
      { id: '', label: style.byDiscipline, raw: true, checked: style.id == null, command: 'view.setStyle', args: { id: viewId, style: null } },
      ...styles.map((s) => ({ id: s.id, label: s.name, raw: true, checked: style.id === s.id, command: 'view.setStyle', args: { id: viewId, style: s.id } })),
    ],
  });
  // As the Visibility / Graphics dialog's choice: with the style's set in force the first entry is "the style's set" and is the current one.
  const first = !v.graphicsSet || Boolean(v.fromStyle);
  groups.push({
    heading: 'Graphics set',
    choices: [
      { id: '', label: v.fromStyle ? 'The style’s set' : 'This view’s own', checked: first, command: 'view.useGraphicsSet', args: { id: viewId, setId: null } },
      ...v.sets.map((s) => ({ id: s.id, label: s.name, raw: true, checked: !v.fromStyle && v.graphicsSet === s.id, command: 'view.useGraphicsSet', args: { id: viewId, setId: s.id } })),
    ],
  });
  return groups;
}

/** The keyboard's way around a popover's rows: Down and Up step (and wrap), Home and End jump; any other key stays. */
export function stepIndex(key: string, at: number, count: number): number {
  if (count <= 0) return -1;
  if (key === 'ArrowDown') return at < 0 ? 0 : (at + 1) % count;
  if (key === 'ArrowUp') return at < 0 ? count - 1 : (at - 1 + count) % count;
  if (key === 'Home') return 0;
  if (key === 'End') return count - 1;
  return at;
}

/** Whether a view's graphics say anything of their own (a category, a class, a filter, a link…): empty objects and lists do not count. */
export function ownGraphicsCount(graphics: unknown): number {
  if (!graphics || typeof graphics !== 'object') return 0;
  return Object.values(graphics as Record<string, unknown>).filter((x) => x != null && x !== false && (typeof x !== 'object' || Object.keys(x as object).length > 0)).length;
}

/**
 * The view in front, read without making one: the 3D, the drawing or the plan in front when it is an entity already, else null
 * (a storey's plan view is made only when the user opens the popover: frontView() does that).
 */
export function peekFrontView(ui: { view: string; view3dId: string | null; drawingViewId: string | null; planViewId: string | null }, plan: string | null): string | null {
  if (ui.view === '3d') return ui.view3dId ?? '3d';
  if (ui.view === 'drawing') return ui.drawingViewId;
  if (ui.view !== 'plan') return null;
  return plan ?? ui.planViewId;
}
