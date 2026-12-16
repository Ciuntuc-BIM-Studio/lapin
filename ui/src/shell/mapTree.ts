/**
 * The project map: the same model the project browser reads (levels, views, schedules, sheets, as `browserSets` items), arranged
 * as one tree by kind instead of by set: the levels with their plans, the sections, elevations, 3D views, schedules, sheets (each
 * with the views placed on it) and the Site. This builds the tree and filters it; the panel is `ProjectMap.tsx`. Nothing here is
 * kept: the tree is derived from the entities on every ask.
 */

import type { NodeDto } from '../engine/protocol';
import { ownPlanOf, storeyPlanView } from '../viewport/storeyPlan';
import { implicitPlan, itemOf, THREE_D, type BrowserItem } from './browserSets';
import { sheetLabel, viewsOnSheet } from './browserFind';

export type MapGroupKey = 'levels' | 'section' | 'elevation' | 'plane' | '3d' | 'schedule' | 'sheet' | 'site' | 'plan';

export interface MapNode {
  /** Unique in the tree; a view under a sheet is `sheet:<id>/<view>`. */
  key: string;
  /** What the row says: a sheet is `number · name`. */
  label: string;
  /** A group (Levels, Sections…), a level, or a view/sheet/schedule. */
  type: 'group' | 'level' | 'item';
  /** The view, sheet or schedule; for a level, none. */
  item?: BrowserItem;
  /** The level's entity. */
  level?: NodeDto;
  /** A view listed under a sheet it is placed on. */
  placed?: boolean;
  /** For a group: how many it holds (levels, views…), not counting what is under a sheet. */
  count?: number;
  children: MapNode[];
}

/** The groups in the order the map shows them, with the kind of each. */
export const MAP_GROUPS: { key: MapGroupKey; kind: BrowserItem['kind'] | null }[] = [
  { key: 'levels', kind: null }, { key: 'section', kind: 'section' }, { key: 'elevation', kind: 'elevation' }, { key: 'plane', kind: 'plane' },
  { key: '3d', kind: '3d' }, { key: 'schedule', kind: 'schedule' }, { key: 'sheet', kind: 'sheet' }, { key: 'site', kind: 'site' },
];

const itemLabel = (i: BrowserItem): string => (i.kind === 'sheet' ? sheetLabel(i.node!) : i.name);
const itemNode = (i: BrowserItem, over: Partial<MapNode> = {}): MapNode => ({ key: i.id, label: itemLabel(i), type: 'item', item: i, children: [], ...over });

/**
 * The tree. `levels` are the storeys, top level first (as the browser lists them). A level's plans are its floor plans (its own
 * view, else its default plan); a plan whose level is gone is listed under a group of its own, so nothing is lost.
 */
export function mapTree(nodes: ReadonlyMap<string, NodeDto>, levels: NodeDto[]): MapNode[] {
  const all = [...nodes.values()].map(itemOf).filter((i): i is BrowserItem => i !== null);
  const ownPlan = new Set(levels.filter((s) => storeyPlanView(nodes, s.id)).map((s) => s.id));
  const plans = [...levels.filter((s) => !ownPlan.has(s.id)).map(implicitPlan), ...all.filter((i) => i.kind === 'plan')];
  const known = new Set(levels.map((s) => s.id));
  const levelNodes: MapNode[] = levels.map((s) => ({
    key: `level:${s.id}`, label: s.name, type: 'level', level: s,
    children: plans.filter((p) => p.storeyId === s.id).map((p) => itemNode(p)),
  }));
  const orphans = plans.filter((p) => !p.storeyId || !known.has(p.storeyId));
  const byId = new Map<string, BrowserItem>([THREE_D, ...all].map((i) => [i.id, i]));
  const tree: MapNode[] = [{ key: 'levels', label: 'Levels', type: 'group', count: levels.length, children: levelNodes }];
  for (const g of MAP_GROUPS) {
    if (!g.kind) continue;
    const list = [...(g.kind === '3d' ? [THREE_D] : []), ...all.filter((i) => i.kind === g.kind)];
    if (!list.length) continue;
    const children = list.map((i) => {
      if (i.kind !== 'sheet' || !i.node) return itemNode(i);
      const placed = viewsOnSheet(i.node, (id) => byId.get(id)?.name ?? null);
      return itemNode(i, { children: placed.map((p) => itemNode(byId.get(p.id)!, { key: `sheet:${i.id}/${p.id}`, placed: true })) });
    });
    tree.push({ key: g.key, label: GROUP_LABEL[g.key], type: 'group', count: children.length, children });
  }
  if (orphans.length) tree.splice(1, 0, { key: 'plan', label: GROUP_LABEL.plan, type: 'group', count: orphans.length, children: orphans.map((p) => itemNode(p)) });
  return tree;
}

const GROUP_LABEL: Record<MapGroupKey, string> = {
  levels: 'Levels', section: 'Sections', elevation: 'Elevations', plane: 'Reference planes', '3d': '3D views', schedule: 'Schedules', sheet: 'Sheets', site: 'Site', plan: 'Floor plans',
};

/** The tree with only what matches `typed` (a part of a name, case free) and what leads to it; a node that matches keeps everything under it. */
export function filterMap(tree: MapNode[], typed: string): MapNode[] {
  const q = typed.trim().toLowerCase();
  if (!q) return tree;
  const walk = (n: MapNode): MapNode | null => {
    if (n.type !== 'group' && n.label.toLowerCase().includes(q)) return n;
    const kids = n.children.map(walk).filter((c): c is MapNode => c !== null);
    return kids.length ? { ...n, children: kids } : null;
  };
  return tree.map(walk).filter((g): g is MapNode => g !== null);
}

/** The id of the item that is on the screen, as the browser marks it: the active level's plan, the drawing, the 3D view, the sheet or the schedule. */
export function currentItemId(
  ui: { view: string; planViewId: string | null; drawingViewId: string | null; view3dId: string | null; sheetId: string | null; scheduleId: string | null },
  activeStoreyId: string | null,
  nodes: ReadonlyMap<string, NodeDto>,
): string | null {
  switch (ui.view) {
    case 'plan': return activeStoreyId ? (ownPlanOf(nodes, activeStoreyId, ui.planViewId) ?? `plan:${activeStoreyId}`) : null;
    case 'drawing': return ui.drawingViewId;
    case '3d': return ui.view3dId ?? '3d';
    case 'sheet': return ui.sheetId;
    case 'schedule': return ui.scheduleId;
    default: return null;
  }
}
