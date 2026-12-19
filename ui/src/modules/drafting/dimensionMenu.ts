/**
 * What a right-click offers for the dimension strings selected (forum topic 74): split each into single dimensions, join
 * several that go on from one another, and align several on one dimension line. Split and join are the engine's commands;
 * aligning moves each parallel string's line (`moveDimension`) onto the first one's, as one undo step. An angle held on two
 * elements locks or unlocks (decision 739). Strings are grouped, taken out of their group, or their group selected (forum topic 415).
 */

import type { NodeDto } from '../../engine/protocol';
import { execute, useSession } from '../../engine/session';
import { notify, select, useUi } from '../../app/store';
import type { MenuItem } from '../../shell/ContextMenu';
import { pt } from '../../viewport/gripKit';
import { runSteps } from '../../viewport/grips';
import type { GripStep } from '../../platform/module';
import { hasModule } from '../../platform/brand';

/** A linear or aligned dimension string (not an angle, a radius…). */
export const isDimensionString = (n: NodeDto | undefined): n is NodeDto => n?.props.predefinedType === 'DIMENSION' && !n.props.dimKind;

function directionOf(n: NodeDto): { x: number; y: number } | null {
  const dir = pt(n.props.dir);
  const pts = (Array.isArray(n.props.pts) ? n.props.pts : [n.props.a, n.props.b]).map(pt).filter((p): p is { x: number; y: number } => !!p);
  const v = dir ?? (pts.length >= 2 ? { x: pts[pts.length - 1].x - pts[0].x, y: pts[pts.length - 1].y - pts[0].y } : null);
  if (!v) return null;
  const l = Math.hypot(v.x, v.y);
  return l > 1e-12 ? { x: v.x / l, y: v.y / l } : null;
}

/**
 * The moves that put the strings on the first one's dimension line, and how many could not go (not parallel to it).
 * A string already on the line is left alone.
 */
export function alignSteps(dims: NodeDto[]): { steps: GripStep[]; skipped: number } {
  const [first, ...rest] = dims;
  const at0 = pt(first?.props.at);
  const u0 = first ? directionOf(first) : null;
  if (!first || !at0 || !u0) return { steps: [], skipped: Math.max(0, dims.length - 1) };
  const steps: GripStep[] = [];
  let skipped = 0;
  for (const d of rest) {
    const u = directionOf(d), at = pt(d.props.at);
    if (!u || !at || Math.abs(u.x * u0.y - u.y * u0.x) > 1e-6) { skipped++; continue; }
    // How far this line stands from the first's, across the direction.
    const across = (at.x - at0.x) * -u0.y + (at.y - at0.y) * u0.x;
    if (Math.abs(across) < 1e-6) continue;
    steps.push({ command: 'drafting.moveDimension', args: { id: d.id, at: [at0.x, at0.y] } });
  }
  return { steps, skipped };
}

/** An angle held on two elements (decision 738), which its padlock locks (decision 739). */
export const isHeldAngle = (n: NodeDto | undefined): n is NodeDto =>
  n?.props.predefinedType === 'DIMENSION' && n.props.dimKind === 'angular' && Array.isArray(n.props.holds) && n.editable !== false;

/** The command that locks or unlocks the angle (one undo step). */
export function lockCommand(id: string, locked: boolean): [string, { id: string; attrs: { locked: boolean } }] {
  return ['element.update', { id, attrs: { locked } }];
}

/** Lock the angle / Unlock the angle, for one held angle selected. */
export function angleLockItems(selected: string[], nodes: Map<string, NodeDto>): MenuItem[] {
  const n = selected.length === 1 ? nodes.get(selected[0]) : undefined;
  if (!isHeldAngle(n)) return [];
  const locked = n.props.locked === true;
  return [{ label: locked ? 'Unlock the angle' : 'Lock the angle', checked: locked, onSelect: () => void execute(...lockCommand(n.id, !locked)) }];
}

/** A string's group (forum topic 415, D3): the strings sharing its `dimGroup`. */
export const groupOf = (n: NodeDto | undefined): string | null => (typeof n?.props.dimGroup === 'string' ? n.props.dimGroup : null);

/**
 * Group selected dimensions, Take out of group, Select the group (forum topic 415, D3): those that apply to the strings
 * selected. Grouping takes two strings or more; one in a group is taken out, or its group selected whole.
 */
export function groupItems(dims: NodeDto[], nodes: Map<string, NodeDto>): MenuItem[] {
  const items: MenuItem[] = [];
  const groups = [...new Set(dims.map(groupOf).filter((g): g is string => !!g))];
  if (dims.length > 1 && !(groups.length === 1 && dims.every((d) => groupOf(d) === groups[0]))) {
    items.push({ label: 'Group selected dimensions', onSelect: () => void execute('drafting.groupDimensions', { ids: dims.map((d) => d.id) }) });
  }
  const grouped = dims.filter((d) => groupOf(d));
  if (grouped.length) {
    items.push({ label: 'Take out of group', onSelect: () => void execute('drafting.ungroupDimensions', { ids: grouped.map((d) => d.id) }) });
    if (groups.length === 1) {
      const members = [...nodes.values()].filter((n) => isDimensionString(n) && groupOf(n) === groups[0] && n.props.viewId === grouped[0].props.viewId).map((n) => n.id);
      if (members.length > dims.length) items.push({ label: 'Select the group', onSelect: () => useUi.setState({ selected: members, selection: members[members.length - 1] }) });
    }
  }
  return items;
}

/**
 * EQ (in-app report #321, Revit's equality): for one string of three points or more, its middle elements spaced equally and each
 * segment written "EQ" (drafting.setDimensionEq, one undo step); checked, it turns the values back on, nothing moving.
 */
export function eqItems(dims: NodeDto[], studio = hasModule('studio')): MenuItem[] {
  const d = dims.length === 1 ? dims[0] : undefined;
  if (!d || !Array.isArray(d.props.pts) || d.props.pts.length < 3 || d.editable === false) return [];
  const on = d.props.eq === true;
  // On a sketch's points (every point on a drafted line's or polyline's), EQ is kept by the sketch's solver (decision 3804).
  const kept = studio && holdsOnDrafts(d);
  return [{ label: on ? 'EQ: show the values' : 'EQ: space equally', checked: on, onSelect: () => void execute(kept ? 'studio.dimensionEq' : 'drafting.setDimensionEq', { id: d.id, on: !on }) }];
}

/** Whether each point of a string holds on a drafted line's or polyline's point: a sketch's dimension (decision 3804). */
export function holdsOnDrafts(n: NodeDto): boolean {
  const pts = Array.isArray(n.props.pts) ? n.props.pts : [];
  const refs = Array.isArray(n.props.refs) ? n.props.refs as ({ kind?: string } | null)[] : [];
  return pts.length >= 2 && refs.length === pts.length && refs.every((r) => r?.kind === 'vertex');
}

/** Make driving (decision 3804): one dimension of two points on drafted points becomes the sketch's driving dimension. */
export function drivingItems(dims: NodeDto[], studio = hasModule('studio')): MenuItem[] {
  const d = dims.length === 1 ? dims[0] : undefined;
  if (!studio || !d || d.editable === false || !holdsOnDrafts(d) || (d.props.pts as unknown[]).length !== 2) return [];
  return [{ label: 'Make driving', onSelect: () => void execute('studio.makeDriving', { id: d.id }).then((r) => { if (r !== undefined && !useSession.getState().error) notify('Driving dimension: double-click its value to change it; Make driven turns it back into a measuring one.'); }) }];
}

/** Split into single dimensions, Join selected dimensions, Align selected dimensions: those that apply to the selection. */
export function dimensionItems(): MenuItem[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  const angle = angleLockItems(selected, nodes);
  if (angle.length) return angle;
  const dims = selected.map((id) => nodes.get(id)).filter(isDimensionString);
  if (!dims.length || dims.length !== selected.length) return [];
  const items: MenuItem[] = [];
  const strings = dims.filter((d) => Array.isArray(d.props.pts) && d.props.pts.length > 2);
  if (strings.length) {
    items.push({
      label: 'Split into single dimensions',
      onSelect: () => void runSteps(strings.map((d): GripStep => ({ command: 'drafting.splitDimension', args: { id: d.id } }))).then((r) => {
        const first = strings[0].id;
        if (r !== undefined) select(first);
      }),
    });
  }
  if (dims.length > 1) {
    items.push({
      label: 'Join selected dimensions',
      onSelect: () => void runSteps([{ command: 'drafting.joinDimensions', args: { ids: dims.map((d) => d.id) } }]).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) select(id); }),
    });
    items.push({
      label: 'Align selected dimensions',
      onSelect: () => {
        const { steps, skipped } = alignSteps(dims);
        if (skipped) notify('Only dimensions parallel to the first one are aligned.');
        if (steps.length) void runSteps(steps);
      },
    });
  }
  items.push(...drivingItems(dims));
  items.push(...eqItems(dims));
  items.push(...groupItems(dims, nodes));
  return items;
}
