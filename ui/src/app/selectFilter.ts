/**
 * The selection filter (forum topic 643): the Select menu in the status bar decides what a click, a selection window or
 * crossing, Tab's cycle and Select all may take, in plans, sections, elevations, drafting views, sheets and 3D. Kept on
 * this computer. Tools never read it: a tool takes what it asks for (the Tag tool a linked element too, decision 4491);
 * Quick select and Select similar are explicit (by a rule, by what is selected) and ignore it.
 *
 * - Three kinds, each on by default: BIM elements, CAD drafting, annotations (one classifier, `pickKind`, for every
 *   kind of element). Grids, levels and reference planes are datums drawn as annotations: they count as annotations,
 *   as the engine registers them (a grid's class kind is "annotation") and as Visibility/Graphics lists them.
 * - Linked elements, off by default: the elements of a linked model (an IFC or Lapin link) and its link node are picked only
 *   when on, for reading and tagging; they stay read-only either way. A DXF link (an underlay, kind `xref`, picked to move
 *   or pin it) and a point cloud are things the user places on the project: ordinary elements, picked by default (a DXF
 *   as CAD drafting, a cloud as a BIM element), whatever the toggle says (decision 4805).
 * - Pinned elements, on by default (Revit's "select pinned"): off, a pinned element cannot be picked at all.
 * - Selection level (stage 2, Tekla-like): the top (a group or an array whole, the default, as before), a level of a
 *   chain of wholes (a group in an array, an assembly in a hall: level 1, 2, 3), the element itself (a group's member
 *   without Edit group), or a part of an element (a steel connection's plate or bolt, a roof's timber member, read-only).
 *   Alt+↓ and Alt+↑ step the selection one level down or up over what was clicked.
 */

import { create } from 'zustand';
import type { NodeDto } from '../engine/protocol';

export type PickKind = 'bim' | 'drafting' | 'annotation';
/** How deep a pick goes: the top (as before), a level of the chain of wholes, the element itself, or a part of it. */
export type SelectLevel = 'top' | 1 | 2 | 3 | 'element' | 'part';
export const SELECT_LEVELS: readonly SelectLevel[] = ['top', 1, 2, 3, 'element', 'part'];

export interface SelectFilter {
  bim: boolean;
  drafting: boolean;
  annotation: boolean;
  linked: boolean;
  pinned: boolean;
  /** A click takes a building element before a background reference (terrain, an orthophoto, a DXF underlay, a point cloud) under it; Tab still reaches the reference (forum topic 643). */
  building: boolean;
  level: SelectLevel;
}

export const SELECT_DEFAULTS: Readonly<SelectFilter> = Object.freeze({ bim: true, drafting: true, annotation: true, linked: false, pinned: true, building: true, level: 'top' });

const KEY = 'lapin.selectFilter';

/** What was kept, anything unreadable at its default. */
export function readSelectFilter(stored: unknown): SelectFilter {
  const o = (stored && typeof stored === 'object' ? stored : {}) as Partial<Record<keyof SelectFilter | 'groups', unknown>>;
  const flag = (k: 'bim' | 'drafting' | 'annotation' | 'linked' | 'pinned' | 'building') => (typeof o[k] === 'boolean' ? (o[k] as boolean) : SELECT_DEFAULTS[k]);
  return { bim: flag('bim'), drafting: flag('drafting'), annotation: flag('annotation'), linked: flag('linked'), pinned: flag('pinned'), building: flag('building'),
    // Stage 1 kept Groups: Members, the element itself.
    level: SELECT_LEVELS.includes(o.level as SelectLevel) ? (o.level as SelectLevel) : o.groups === 'members' ? 'element' : 'top' };
}

function read(): SelectFilter {
  try { return readSelectFilter(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return readSelectFilter(null); }
}

export const useSelectFilter = create<SelectFilter>(() => read());

export function setSelectFilter(patch: Partial<SelectFilter>): void {
  useSelectFilter.setState(patch);
  try { localStorage.setItem(KEY, JSON.stringify(useSelectFilter.getState())); } catch { /* kept for this session */ }
}

export const resetSelectFilter = (): void => setSelectFilter({ ...SELECT_DEFAULTS });

/** The classes drawn as annotations though they are not IfcAnnotation: datums, views' marks, sheets' own content. */
const ANNOTATION_CLASSES = new Set([
  'IfcGrid', // a grid and its axes (grid#tag)
  'LapinView', // a section's line, an elevation's mark, a callout's view, a reference plane (a view of kind plane)
  'LapinCallout', 'LapinInset', 'LapinViewBoundary', // a callout's frame, an inset view, a view's crop boundary
  'LapinSheet', 'LapinTitleBlock', 'LapinSchedule', 'LapinShopDrawing', // sheets, their title blocks and the views placed on them
  'LapinRemark', 'LapinSheetRemark', 'LapinIssue', // review remarks and issues pinned on views and sheets
  'IfcBuildingStorey', // a storey's level mark in a section or an elevation
]);

/** The classes that are drafting though they are not IfcAnnotation: pictures placed on a view. */
const DRAFTING_CLASSES = new Set(['LapinViewImage', 'LapinImage']);

/** IfcAnnotation's predefined types that are CAD drafting (lines, polylines, arcs, circles, splines, hatches, regions; symbols/blocks). */
const DRAFTING_PREDEFINED = new Set(['DRAFT', 'SYMBOL']);
/** IfcAnnotation's predefined types that are model elements (a room separator bounds rooms as a wall does). */
const BIM_PREDEFINED = new Set(['BOUNDARY']);

/**
 * What kind of thing a node is for the selection filter: an IfcAnnotation by its predefined type (DRAFT and SYMBOL
 * drafting; DIMENSION, TEXT, TAG, TABLE, legends, north arrows, plan regions and any other annotation; BOUNDARY a model
 * element), the datums and views' marks annotations, pictures drafting, everything else a BIM element.
 */
export function pickKind(node: Pick<NodeDto, 'type' | 'props'>): PickKind {
  if (node.type === 'IfcAnnotation') {
    const p = typeof node.props.predefinedType === 'string' ? node.props.predefinedType : '';
    return DRAFTING_PREDEFINED.has(p) ? 'drafting' : BIM_PREDEFINED.has(p) ? 'bim' : 'annotation';
  }
  if (node.type === 'LapinLink') return node.props.kind === 'xref' ? 'drafting' : 'bim'; // a DXF underlay is CAD, a point cloud a model element
  if (ANNOTATION_CLASSES.has(node.type)) return 'annotation';
  if (DRAFTING_CLASSES.has(node.type)) return 'drafting';
  return 'bim';
}

type Nodes = ReadonlyMap<string, NodeDto>;

/**
 * Whether a node is a linked model or belongs to one (an IFC or Lapin link: `linkId` on what came from it). A DXF link
 * (`xref`) and a point cloud are placed by the user and are not linked models: they take the ordinary filter.
 */
export const isLinkedNode = (n: Pick<NodeDto, 'type' | 'props'>): boolean =>
  (n.type === 'LapinLink' && n.props.kind !== 'xref' && n.props.kind !== 'pointcloud') || typeof n.props.linkId === 'string';

/** Whether `id` is a linked element of a link held apart (`linkId#GlobalId`, decision 4490): not a node of the project. */
function linkedKey(id: string, nodes: Nodes): boolean {
  const at = id.indexOf('#');
  if (at <= 0 || at === id.length - 1) return false;
  const link = nodes.get(id.slice(0, at));
  return link?.type === 'LapinLink' && (link.props.options as { separate?: unknown } | undefined)?.separate === true;
}

/** The node a picked id stands for: itself, or its owner (a grid's axis grid#tag, a stair's railing, a part drawn for an element owner:key). */
export function ownerOfPick(id: string, nodes: Nodes): NodeDto | undefined {
  const own = nodes.get(id);
  if (own) return own;
  const hash = id.indexOf('#');
  if (hash > 0) return nodes.get(id.slice(0, hash));
  const colon = id.indexOf(':');
  return colon > 0 ? nodes.get(id.slice(0, colon)) : undefined;
}

/** Whether the filter lets a node be picked (its kind, linked, pinned). */
export function takesNode(n: Pick<NodeDto, 'type' | 'props'>, f: SelectFilter = useSelectFilter.getState()): boolean {
  if (isLinkedNode(n)) return f.linked;
  if (!f.pinned && n.props.pinned === true) return false;
  return f[pickKind(n)];
}

/** Whether the filter lets a picked id be taken (an element, an owner's part, a linked element's key); unknown ids pass. */
export function takesPick(id: string | null | undefined, nodes: Nodes, f: SelectFilter = useSelectFilter.getState()): boolean {
  if (!id) return true;
  if (linkedKey(id, nodes)) return f.linked;
  const n = ownerOfPick(id, nodes);
  return !n || takesNode(n, f);
}

/** Whether the filter is the default one, so nothing is ever left out. */
export const isDefaultFilter = (f: SelectFilter): boolean =>
  f.bim === SELECT_DEFAULTS.bim && f.drafting === SELECT_DEFAULTS.drafting && f.annotation === SELECT_DEFAULTS.annotation
  && f.linked === SELECT_DEFAULTS.linked && f.pinned === SELECT_DEFAULTS.pinned && f.building === SELECT_DEFAULTS.building && f.level === SELECT_DEFAULTS.level;

/** Whether the filter leaves anything out that is picked by default (what a pick must check). */
export const filtersOut = (f: SelectFilter): boolean => !f.bim || !f.drafting || !f.annotation || !f.pinned;

/** What differs from the default, in words (the status bar's tooltip and its count), in a fixed order. */
export function filterChanges(f: SelectFilter): string[] {
  const out: string[] = [];
  if (!f.bim) out.push('BIM elements off');
  if (!f.drafting) out.push('CAD drafting off');
  if (!f.annotation) out.push('Annotations off');
  if (f.linked) out.push('Linked elements on');
  if (!f.pinned) out.push('Pinned elements off');
  if (!f.building) out.push('Building elements first off');
  if (f.level === 'element') out.push('Selection level: element');
  else if (f.level === 'part') out.push('Selection level: part');
  else if (f.level !== 'top') out.push(`Selection level: ${f.level}`);
  return out;
}

/** The ids of a list the filter lets be taken. */
export const filterPicks = (ids: readonly string[], nodes: Nodes, f: SelectFilter = useSelectFilter.getState()): string[] => ids.filter((id) => takesPick(id, nodes, f));

/**
 * The id a pick takes at a selection level along `chain` (the top whole first, the element last; a part's id after it when one
 * was hit): the top as before (null: the caller's own rule, groups.ts' pickTarget), level n the n-th whole below the top (the
 * element when the chain is shorter), the element, or the part (the element when no part was hit).
 */
export function levelTarget(chain: readonly string[], level: SelectLevel, part?: string | null): string | null {
  if (!chain.length || level === 'top') return null;
  const last = chain.length - 1;
  if (level === 'part') return part ?? chain[last];
  if (level === 'element') return chain[last];
  return chain[Math.min(level, last)];
}

/** One level down (+1) or up (−1) from `selected` along `levels` (the chain, then the part); null when it cannot step. */
export function stepLevel(levels: readonly string[], selected: string, dir: 1 | -1): string | null {
  const i = levels.indexOf(selected);
  if (i < 0) return null;
  const j = i + dir;
  return j >= 0 && j < levels.length ? levels[j] : null;
}

/** A part's id: its element's and its key (`owner#part:key`). */
export const partId = (owner: string, key: string): string => `${owner}#part:${key}`;
/** The element and the key of a part's id, or null for any other id. */
export function parsePartId(id: string | null | undefined): { owner: string; key: string } | null {
  const at = id ? id.indexOf('#part:') : -1;
  return at > 0 ? { owner: id!.slice(0, at), key: id!.slice(at + 6) } : null;
}

/**
 * A background reference: what lies under the building and is not the building (the terrain, an orthophoto, a DXF underlay, a
 * point cloud). A click takes a building element lying over one before it (the preference "Prefer building elements"); Tab
 * reaches it all the same.
 */
export const isBackgroundReference = (n: Pick<NodeDto, 'type' | 'props'>): boolean =>
  n.type === 'LapinOrthophoto'
  || (n.type === 'IfcGeographicElement' && n.props.predefinedType === 'TERRAIN')
  || (n.type === 'LapinLink' && (n.props.kind === 'xref' || n.props.kind === 'pointcloud'));

/**
 * What a plain click takes of the candidates under the pointer, best first (as the pick ranks them): the first, unless it is a
 * background reference and a building element lies under it too (then the first of those), when the preference is on.
 */
export function clickTarget(ids: readonly string[], nodes: Nodes, f: SelectFilter = useSelectFilter.getState()): string | null {
  const ok = ids.filter((id) => takesPick(id, nodes, f));
  if (!f.building) return ok[0] ?? null;
  const solid = ok.find((id) => { const n = ownerOfPick(id, nodes); return !n || !isBackgroundReference(n); });
  return solid ?? ok[0] ?? null;
}
