/**
 * The Group Manager (in-app report #269, after Vectorworks' design layers): the project's groups, named ones first, then the
 * numbered ones ("Group 1", "Group 2"…), each shown, grey or hidden for the whole project (`display` on the group) and, over it,
 * in the view in front (`groupDisplay` on the view; the project's 3D view keeps it in the project's `view3d`). Beside them the
 * linked files (underlays and references), whose Visible / Grey / Invisible are the link's own Shown and Halftone, the same
 * switches as Manage → Links. The engine draws it (GroupDisplay.cs); this file only reads the session's nodes.
 */

import { create } from 'zustand';
import type { NodeDto, RelationDto } from '../../engine/protocol';
import { membersOf } from '../../platform/groups';

export type GroupMode = 'visible' | 'grey' | 'hidden';
export const GROUP_MODES: readonly GroupMode[] = ['visible', 'grey', 'hidden'];
export const MODE_LABEL: Record<GroupMode, string> = { visible: 'Visible', grey: 'Grey', hidden: 'Invisible' };

const AUTO = /^Group \d+$/;

/** Whether a group has a name of its own (not the "Group N" each new group gets). */
export const isNamed = (name: string): boolean => !AUTO.test(name);

const modeOf = (v: unknown): GroupMode | null => (v === 'visible' || v === 'grey' || v === 'hidden' ? v : null);

/** A group's display in the project (absent: visible). */
export const projectMode = (group: NodeDto): GroupMode => modeOf(group.props.display) ?? 'visible';

/** A view's own display of each group, as its node keeps it (the project's 3D view: the project's `view3d`). */
export function viewRows(nodes: ReadonlyMap<string, NodeDto>, viewId: string | null): Record<string, GroupMode> {
  if (!viewId) return {};
  let raw: unknown;
  if (viewId === '3d') {
    for (const n of nodes.values()) if (n.type === 'IfcProject') { raw = (n.props.view3d as { groupDisplay?: unknown } | undefined)?.groupDisplay; break; }
  } else raw = nodes.get(viewId)?.props.groupDisplay;
  const o: Record<string, GroupMode> = {};
  if (raw && typeof raw === 'object') for (const [k, v] of Object.entries(raw as Record<string, unknown>)) { const m = modeOf(v); if (m) o[k] = m; }
  return o;
}

export interface GroupRow {
  id: string; name: string; named: boolean; members: number;
  /** The project's display. */ display: GroupMode;
  /** The view's own, null when it follows the project's. */ viewDisplay: GroupMode | null;
  /** What it shows as in the view: its own, else the project's. */ shown: GroupMode;
  component: boolean;
}

const numberOf = (name: string) => Number(/\d+$/.exec(name)?.[0] ?? 0);

/** The groups as the manager lists them: named first by name, then the numbered ones by their number. */
export function groupRows(nodes: ReadonlyMap<string, NodeDto>, relations: ReadonlyMap<string, RelationDto>, viewId: string | null): GroupRow[] {
  const rows = viewRows(nodes, viewId);
  const out: GroupRow[] = [];
  for (const n of nodes.values()) {
    if (n.type !== 'IfcGroup') continue;
    const display = projectMode(n);
    const own = rows[n.id] ?? null;
    out.push({ id: n.id, name: n.name, named: isNamed(n.name), members: membersOf(n.id, relations).length, display, viewDisplay: own, shown: own ?? display, component: typeof n.props.component === 'string' });
  }
  return out.sort((a, b) => (a.named !== b.named ? (a.named ? -1 : 1) : a.named ? a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }) : numberOf(a.name) - numberOf(b.name)));
}

/** A link's Visible / Grey / Invisible: its Shown and Halftone (Manage → Links). */
export function linkMode(link: NodeDto): GroupMode {
  if (link.props.visible === false) return 'hidden';
  return link.props.halftone === true ? 'grey' : 'visible';
}

/** What link.update is sent for a mode. */
export const linkPatch = (mode: GroupMode): { visible: boolean; halftone?: boolean } =>
  mode === 'hidden' ? { visible: false } : { visible: true, halftone: mode === 'grey' };

/** The words a link's kind is shown by. */
export function linkKindLabel(link: NodeDto): string {
  const k = String(link.props.kind ?? '');
  switch (k) {
    case 'xref': return 'Linked DXF';
    case 'dxf': return 'DXF';
    case 'ifc': return 'IFC';
    case 'lapin': return 'Lapin project';
    case 'pointcloud': return 'Point cloud';
    default: return k.toUpperCase();
  }
}

/** Opening the Group Manager from elsewhere (Manage, a group's properties): the project browser shows its Groups tab. */
export const useGroupManagerOpen = create<{ n: number }>(() => ({ n: 0 }));
export const openGroupManager = (): void => useGroupManagerOpen.setState((s) => ({ n: s.n + 1 }));
