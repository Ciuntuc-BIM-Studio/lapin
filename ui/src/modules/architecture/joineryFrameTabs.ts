/**
 * The new dialog frame's layout of the door and window type dialog: its tabs, the groups in each, which of the type's keys a
 * group's "differs from its style" dot reads, and where a part picked in the preview goes (T2 of docs/plan-ui-consolidation.md).
 * Data only; JoineryDialog.tsx puts each of its fields in a group by the keys written here.
 */

import type { PartTarget } from '../../shell/dialogFrameState';

export interface FrameGroupDef {
  id: string; title: string;
  /** Collapsed when the dialog is first opened (the user's own choice is remembered after). */
  collapsed?: boolean;
  /** The type's keys a style sets that this group shows ("details.x" for a key of the details). */
  styleKeys?: readonly string[];
  /** Whether the group has anything to show for this type. */
  when?: (s: GroupContext) => boolean;
}
export interface FrameTabDef { id: string; label: string; groups: readonly FrameGroupDef[] }
export interface GroupContext { kind: 'door' | 'window'; frameless: boolean; garage: boolean; parapet: boolean }

export const JOINERY_TABS: readonly FrameTabDef[] = [
  { id: 'geometry', label: 'Geometry', groups: [
    { id: 'type', title: 'Type', styleKeys: ['height'] },
    { id: 'shape', title: 'Shape', styleKeys: ['shape', 'muntins', 'frameless', 'bay', 'profile'] },
    { id: 'frame', title: 'Frame', styleKeys: ['frameSection', 'sashSection'] },
    { id: 'sash', title: 'Sash', collapsed: true, when: (s) => !s.frameless },
    { id: 'panels', title: 'Panels', styleKeys: ['columns', 'rows', 'panels'] },
    { id: 'glass', title: 'Glass', collapsed: true, when: (s) => !s.frameless && !s.garage },
  ] },
  { id: 'look', label: 'Look', groups: [
    { id: 'materials', title: 'Materials' },
    { id: 'colours', title: 'Colours', collapsed: true },
    { id: 'hardware', title: 'Hardware', collapsed: true },
  ] },
  { id: 'facade', label: 'Facade items', groups: [
    { id: 'lintel', title: 'Lintel', collapsed: true },
    { id: 'reveal', title: 'Reveal and linings', collapsed: true },
    { id: 'sills', title: 'Sills', collapsed: true, styleKeys: ['details.sillOutside'], when: (s) => s.kind === 'window' || s.parapet },
    { id: 'architrave', title: 'Architraves', collapsed: true },
    { id: 'wings', title: 'Wings', collapsed: true },
    { id: 'surround', title: 'Surround', collapsed: true, styleKeys: ['details.surround'] },
    { id: 'threshold', title: 'Threshold', collapsed: true, when: (s) => s.kind === 'door' },
    { id: 'dressings', title: 'On the facade', collapsed: true, styleKeys: ['details.keystone', 'details.head', 'details.apron'] },
  ] },
  { id: '2d', label: '2D', groups: [{ id: 'plan', title: 'Plan drawing' }] },
  { id: 'data', label: 'Data', groups: [{ id: 'data', title: 'Data' }] },
];

/** A part of the elevation the engine draws (its role) and the group that holds its settings. */
export const PREVIEW_PARTS: Readonly<Record<string, PartTarget>> = {
  frame: { tab: 'geometry', group: 'frame' }, carrier: { tab: 'geometry', group: 'frame' },
  sash: { tab: 'geometry', group: 'sash' }, leaf: { tab: 'geometry', group: 'panels' }, pane: { tab: 'geometry', group: 'panels' },
  glass: { tab: 'geometry', group: 'glass' }, blade: { tab: 'geometry', group: 'glass' }, muntin: { tab: 'geometry', group: 'shape' },
  board: { tab: 'facade', group: 'sills' }, hardware: { tab: 'look', group: 'hardware' }, handle: { tab: 'look', group: 'hardware' },
};

/** The groups whose style keys are among the differing ones. */
export function groupsDiffering(differing: readonly string[]): Set<string> {
  const out = new Set<string>();
  for (const tab of JOINERY_TABS) for (const g of tab.groups) if (g.styleKeys?.some((k) => differing.includes(k))) out.add(g.id);
  return out;
}
