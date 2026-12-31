/**
 * Part marks (docs/plan-shop-drawings.md, decision 583): identical parts share a mark kept in the project's register. A part with
 * one shows it in its Properties with how many parts share it, and how its drawings see it: turned a quarter about its height
 * (which side is the front) or upside down, for every part of the mark (`marks.setFrame`, one undo step, kept in the register,
 * never on the part). Annotate → Renumber parts numbers every mark from 1 again, the frozen ones kept (`marks.renumber`, the
 * host's alone in a shared session).
 */

import { notify } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { confirmAction } from '../../shell/prompts';

export interface MarkEntryDto { mark: string; prefix: string; number: number; ids: string[]; turn?: number; flip?: boolean }

/** The register's entries, from the project's node (its `marks` attribute). */
export function markEntries(nodes: Map<string, NodeDto>): MarkEntryDto[] {
  for (const n of nodes.values()) {
    if (n.type !== 'IfcProject') continue;
    const entries = (n.props.marks as { entries?: unknown } | undefined)?.entries;
    return Array.isArray(entries) ? (entries.filter((e) => e && typeof e === 'object' && Array.isArray((e as MarkEntryDto).ids)) as MarkEntryDto[]) : [];
  }
  return [];
}

/** The mark an element was given, or null; `count`: its parts still in the model. */
export function markOf(nodes: Map<string, NodeDto>, id: string): (MarkEntryDto & { count: number }) | null {
  const e = markEntries(nodes).find((x) => x.ids.includes(id));
  return e ? { ...e, count: e.ids.filter((i) => nodes.has(i)).length } : null;
}

/** The mark's parts turned (quarter turns about their height, 0–3) and/or upside down, for their drawings. */
export const setMarkFrame = (id: string, frame: { turn?: number; flip?: boolean }) => execute('marks.setFrame', { id, ...frame });

/** Annotate → Renumber parts: asked first, as it changes marks sheets already show (the frozen ones stay). */
export async function renumberParts(): Promise<void> {
  if (!(await confirmAction('Number every part mark again from 1? Marks of parts whose sheets went out in an issue stay as they are; marks with no part left are dropped.'))) return;
  await execute('marks.renumber', {});
  notify('The part marks are numbered again.');
}

const TURNS: [number, string][] = [[0, 'As worked out'], [1, 'Turned 90°'], [2, 'Turned 180°'], [3, 'Turned 270°']];

/** Properties of a part with a mark: the mark, how many share it, and which way its drawings see it. */
export function PartMarkSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const m = markOf(nodes, node.id);
  if (!m) return null;
  const ro = !node.editable;
  return (
    <dl className="fields" data-field="part-mark">
      <dt>Mark</dt>
      <dd><span data-no-i18n>{m.mark}</span> <span className="muted small">× {m.count}</span></dd>
      <dt title="Which side of the part its drawings take as the front: a quarter turn about its height, for every part of its mark">Turn part</dt>
      <dd><select className="cell" data-field="part-mark-turn" value={m.turn ?? 0} disabled={ro} onChange={(e) => void setMarkFrame(node.id, { turn: Number(e.target.value) })}>
        {TURNS.map(([t, label]) => <option key={t} value={t}>{label}</option>)}
      </select></dd>
      <dt title="Its drawings see the part upside down, for every part of its mark">Upside down</dt>
      <dd><input type="checkbox" data-field="part-mark-flip" checked={!!m.flip} disabled={ro} onChange={(e) => void setMarkFrame(node.id, { flip: e.target.checked })} /></dd>
    </dl>
  );
}

/** Whether a node's Properties show its mark: it was numbered. */
export const partMarkShows = (node: NodeDto): boolean => !!markOf(useSession.getState().nodes, node.id);
