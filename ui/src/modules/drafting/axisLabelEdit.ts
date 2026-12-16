/**
 * A double click on a grid axis, in a plan, asks for its label again (forum topic 540): the text the bubble shows, as the
 * name field of the axis's properties edits it, so a region's own marks (Z, a name, 1/A) are typed in place.
 * The pick of an axis is `gridId#tag`.
 */

import { execute, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { promptText } from '../../shell/prompts';
import { doubleClickHandlers } from '../../platform/scope';
import { doubleClickEditsOn } from '../../viewport/doubleClickEdit';
import type { NodeDto } from '../../engine/protocol';

/** The grid and tag an axis pick names, when the grid is in the model and holds that axis; null otherwise. */
export function axisOfPick(id: string | null, nodes: ReadonlyMap<string, NodeDto>): { gridId: string; tag: string } | null {
  const i = id ? id.indexOf('#') : -1;
  if (!id || i <= 0) return null;
  const gridId = id.slice(0, i), tag = id.slice(i + 1);
  const grid = nodes.get(gridId);
  if (grid?.type !== 'IfcGrid' || !grid.editable) return null;
  const axes = (grid.props.axes as { tag: string }[] | undefined) ?? [];
  return axes.some((a) => a.tag === tag) ? { gridId, tag } : null;
}

/** The label typed, trimmed; null when nothing changes (cancelled, empty or the same). */
export function newAxisLabel(answer: string | null, tag: string): string | null {
  const t = answer?.trim();
  return t && t !== tag ? t : null;
}

export async function editAxisLabel(gridId: string, tag: string): Promise<void> {
  const t = newAxisLabel(await promptText('Axis label', tag), tag);
  if (t == null) return;
  const r = await execute('drafting.updateAxis', { gridId, tag, newTag: t });
  if (r !== null) useUi.setState({ selection: `${gridId}#${t}`, selected: [`${gridId}#${t}`] });
}

doubleClickHandlers.add((id, view) => {
  if (view === '3d' || useUi.getState().tool || !doubleClickEditsOn()) return false;
  const axis = axisOfPick(id, useSession.getState().nodes);
  if (!axis) return false;
  void editAxisLabel(axis.gridId, axis.tag);
  return true;
});
