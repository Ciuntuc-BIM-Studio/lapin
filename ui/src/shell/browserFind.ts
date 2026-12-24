/**
 * Find in project browser and Place on sheet… (forum topic 207): the view or sheet a pane or tab shows, found in the browser
 * (its set and kind unfolded, the browser unfolded, its row scrolled into sight and lit, the view selected), and where a view
 * sits on the sheets (the browser's marker before it, Place on sheet…'s answer). The pure parts are here for the tests; the
 * browser reveals the row (ProjectBrowser), PlaceOnSheetDialog places the view.
 */

import { createElement } from 'react';
import { create } from 'zustand';
import { Crop, FolderSearch, FileInput } from 'lucide-react';
import type { NodeDto } from '../engine/protocol';
import type { Pane } from '../app/store';
import { planViewIdOf } from '../viewport/storeyPlan';
import { sheetOfPaper } from '../viewport/paperView';
import type { BrowserItem, SetGroup } from './browserSets';
import type { MenuItem } from './ContextMenu';
import { toolDefaultsOf } from '../app/toolDefaults';

/** The view, sheet or schedule a pane or a tab shows (a level's default plan as `plan:<storey>`, {3D} as `3d`); null for a module's own view. */
export function viewIdOfTab(t: Pane & { storeyId?: string | null }, nodes: ReadonlyMap<string, NodeDto>): string | null {
  switch (t.view) {
    case 'plan': return t.storeyId ? planViewIdOf(nodes, t.storeyId, t.planViewId) : t.planViewId;
    // A sheet's paper drawn on (Annotate) is its sheet's.
    case 'drawing': return sheetOfPaper(t.drawingViewId) ?? t.drawingViewId;
    case '3d': return t.view3dId ?? '3d';
    case 'sheet': return t.sheetId;
    case 'schedule': return t.scheduleId;
    default: return null;
  }
}

/** The browser's fold under a set for each kind of item (ProjectBrowser's `Kind` ids). */
const KIND_FOLD: Record<BrowserItem['kind'], string> = { plan: 'plans', section: 'sections', elevation: 'elevations', plane: 'planes', drafting: 'drafting', '3d': '3d', sheet: 'sheets', schedule: 'schedules', profile: 'profiles', site: 'site' };

/**
 * The folds to open so the item `id` shows: the Site's, or the first set holding it and its kind there (a callout's
 * detail view under Details); null when the browser lists it nowhere.
 */
export function foldsFor(groups: SetGroup[], siteItems: BrowserItem[], id: string): string[] | null {
  if (siteItems.some((i) => i.id === id)) return ['site'];
  for (const g of groups) {
    const item = g.items.find((i) => i.id === id);
    if (!item) continue;
    const set = g.set?.id ?? 'other';
    const kind = item.node?.props.calloutOf ? 'details' : KIND_FOLD[item.kind];
    return ['set:' + set, `${set}:${kind}`];
  }
  return null;
}

/** The collapsed folds with those given opened (the same set when none of them was closed). */
export function unfold(collapsed: ReadonlySet<string>, folds: string[]): Set<string> | null {
  if (!folds.some((f) => collapsed.has(f))) return null;
  const next = new Set(collapsed);
  for (const f of folds) next.delete(f);
  return next;
}

/** The sheets each view or schedule is on, in the sheets' number order (a view on two pages or boundaries counts its sheets once). */
export function placedOn(nodes: ReadonlyMap<string, NodeDto>): Map<string, NodeDto[]> {
  const on = new Map<string, NodeDto[]>();
  const sheets = [...nodes.values()].filter((n) => n.type === 'LapinSheet').sort((a, b) => sheetNumber(a).localeCompare(sheetNumber(b), undefined, { numeric: true }));
  for (const s of sheets) {
    const vps = Array.isArray(s.props.viewports) ? (s.props.viewports as { viewId?: unknown }[]) : [];
    for (const v of new Set(vps.map((x) => x?.viewId).filter((x): x is string => typeof x === 'string'))) {
      const list = on.get(v);
      if (list) list.push(s); else on.set(v, [s]);
    }
  }
  return on;
}

/**
 * The views and schedules placed on a sheet, each once, in the order they were placed (GitHub issue 234): what the browser lists
 * under the sheet. A viewport with content of its own (a legend, a note) has no view and is not listed; a view that is no longer
 * there (`nameOf` gives null) is left out.
 */
export function viewsOnSheet(sheet: NodeDto, nameOf: (viewId: string) => string | null): { id: string; name: string }[] {
  const vps = Array.isArray(sheet.props.viewports) ? (sheet.props.viewports as { viewId?: unknown }[]) : [];
  const out: { id: string; name: string }[] = [];
  for (const v of vps) {
    const id = v?.viewId;
    if (typeof id !== 'string' || out.some((o) => o.id === id)) continue;
    const name = nameOf(id);
    if (name != null) out.push({ id, name });
  }
  return out;
}

const sheetNumber = (s: NodeDto): string => String(s.props.number ?? '');

/** A sheet as the interface names it: A-101 · Plans. */
export const sheetLabel = (s: NodeDto): string => (sheetNumber(s) ? `${sheetNumber(s)} · ${s.name}` : s.name);

/** The marker's tooltip: On sheet A-101 · Plans, or On sheets A-101 · Plans, A-102 · Sections. */
export const onSheetTitle = (sheets: NodeDto[]): string => (sheets.length === 1 ? `On sheet ${sheetLabel(sheets[0])}` : `On sheets ${sheets.map(sheetLabel).join(', ')}`);

/** Whether a view can go on a sheet: a saved view (a LapinView), a level's default plan or a schedule; not {3D}, a sheet or a module's view. */
export function canPlace(id: string | null, nodes: ReadonlyMap<string, NodeDto>): boolean {
  if (!id) return false;
  if (id.startsWith('plan:')) return nodes.get(id.slice(5))?.type === 'IfcBuildingStorey';
  const n = nodes.get(id);
  return n?.type === 'LapinView' || n?.type === 'LapinSchedule' || n?.type === 'LapinProfileView';
}

/** The sheets that match what is typed (in the number or the name, any case), in number order. */
export function matchingSheets(nodes: ReadonlyMap<string, NodeDto>, typed: string): NodeDto[] {
  const q = typed.trim().toLowerCase();
  return [...nodes.values()].filter((n) => n.type === 'LapinSheet' && (!q || sheetLabel(n).toLowerCase().includes(q)))
    .sort((a, b) => sheetNumber(a).localeCompare(sheetNumber(b), undefined, { numeric: true }));
}

/** The paper a new sheet takes: the last sheet's (its size and orientation), else A3 landscape. */
/** The paper the project keeps for new sheets (★ Use for new, audit P13), or null. */
export function keptPaper(nodes: ReadonlyMap<string, NodeDto>): Record<string, unknown> | null {
  const d = toolDefaultsOf(nodes);
  return d.sheetPaper ? { paper: d.sheetPaper, orientation: d.sheetOrientation ?? 'landscape' } : null;
}

/** A new sheet's paper from a button that makes one: the project's for new sheets, else A3 as before. */
export const newSheetPaper = (nodes: ReadonlyMap<string, NodeDto>): Record<string, unknown> => keptPaper(nodes) ?? { paper: 'A3' };

export function paperForNew(nodes: ReadonlyMap<string, NodeDto>): Record<string, unknown> {
  // The project's paper for new sheets (★ Use for new, audit P13) first.
  const kept = keptPaper(nodes);
  if (kept) return kept;
  const last = matchingSheets(nodes, '').at(-1);
  if (!last) return { paper: 'A3' };
  const p: Record<string, unknown> = { paper: last.props.paper ?? 'A3', orientation: last.props.orientation ?? 'landscape' };
  if (last.props.paper === 'custom') { p.paperWidth = last.props.paperWidth; p.paperHeight = last.props.paperHeight; }
  return p;
}

/** A request to the browser: the id to show, counted so the same one asked again shows again. */
export const useBrowserFind = create<{ id: string | null; n: number }>(() => ({ id: null, n: 0 }));

/** A part of a view (two corners in its coordinates): what the screen shows of it, to place cropped to it (decision 1305). */
export interface ViewRegion { a: { x: number; y: number }; b: { x: number; y: number } }

/** The hooks the app gives (kept out of this file so its tests need no panels or session). */
let hooks: { find?: (id: string) => void; place?: (id: string, region?: ViewRegion) => void } = {};
export function setBrowserFindHooks(h: typeof hooks): void { hooks = h; }

export const findInBrowser = (id: string): void => hooks.find?.(id);
export const placeOnSheet = (id: string, region?: ViewRegion): void => hooks.place?.(id, region);

/** The box round the screen's corners in the view (a turned plan's screen is a turned box in it), or null when it is not a box. */
export function regionOf(corners: { x: number; y: number }[]): ViewRegion | null {
  if (corners.length < 2 || corners.some((p) => !Number.isFinite(p.x) || !Number.isFinite(p.y))) return null;
  const xs = corners.map((p) => p.x), ys = corners.map((p) => p.y);
  const a = { x: Math.min(...xs), y: Math.min(...ys) }, b = { x: Math.max(...xs), y: Math.max(...ys) };
  return b.x - a.x > 1e-9 && b.y - a.y > 1e-9 ? { a, b } : null;
}

/**
 * A view's right-click (a plan, a section, an elevation, a 3D view): Find in project browser, and Place on sheet… for one that goes on
 * sheets; given what the screen shows of it (`shown`), Place the part shown on sheet… too.
 */
export function viewSheetItems(viewId: string | null, nodes: ReadonlyMap<string, NodeDto>, shown?: () => ViewRegion | null): MenuItem[] {
  if (!viewId) return [];
  const items: MenuItem[] = [{ label: 'Find in project browser', icon: createElement(FolderSearch, { size: 13 }), onSelect: () => findInBrowser(viewId) }];
  if (canPlace(viewId, nodes)) items.push({ label: 'Place on sheet…', icon: createElement(FileInput, { size: 13 }), onSelect: () => placeOnSheet(viewId) });
  // What the screen shows of a plan, a section or an elevation, cropped to it (forum chat, Akani 06.12.2026; decision 1305).
  if (shown && canPlace(viewId, nodes) && nodes.get(viewId)?.type !== 'LapinSchedule' && nodes.get(viewId)?.props.kind !== '3d')
    items.push({ label: 'Place the part shown on sheet…', icon: createElement(Crop, { size: 13 }), onSelect: () => { const r = shown(); if (r) placeOnSheet(viewId, r); } });
  return items;
}
