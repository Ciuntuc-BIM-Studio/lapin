/**
 * References (forum topic 270; docs/plan-trace-reference.md, Design B): drawings kept apart from every view, a drafting view
 * made as a reference (`reference: true`: a PDF, an image, a DXF or lines imported or drawn into it, in the plan's x and y) or a
 * linked DXF (an XREF). Each plan remembers which it shows and how (`references` on the plan's view: {id: {visible, opacity,
 * over, print}}, ViewReferences.cs): a reference view with no row is not shown in that plan; a linked DXF with no row is shown
 * on its level's plans, under, fully opaque, as before. The plan draws them from their own drawings, under its drawing or over
 * it, and snaps to them; sheets print them only where the row says `print`.
 */

import { useEffect, useMemo, useState } from 'react';
import { query, useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import type { DrawingDto } from './drawing';

export interface ReferenceUse { visible: boolean; opacity: number; over: boolean; print: boolean }

const DEFAULT_VIEW_USE: ReferenceUse = { visible: true, opacity: 0.6, over: false, print: false };
const DEFAULT_XREF_USE: ReferenceUse = { visible: true, opacity: 1, over: false, print: true };

/** Whether a node is a reference view (a drafting view made as a reference). */
export const isReferenceView = (n: NodeDto | undefined): boolean => !!n && n.type === 'LapinView' && n.props.kind === 'drafting' && n.props.reference === true;

/** Whether a node is a linked DXF (a reference too). */
export const isXref = (n: NodeDto | undefined): boolean => !!n && n.type === 'LapinLink' && n.props.kind === 'xref';

function readUse(raw: unknown, base: ReferenceUse): ReferenceUse {
  if (!raw || typeof raw !== 'object') return base;
  const o = raw as Record<string, unknown>;
  const op = typeof o.opacity === 'number' && Number.isFinite(o.opacity) ? Math.min(1, Math.max(0.05, o.opacity)) : base.opacity;
  return {
    visible: typeof o.visible === 'boolean' ? o.visible : base.visible, opacity: op,
    over: typeof o.over === 'boolean' ? o.over : base.over, print: typeof o.print === 'boolean' ? o.print : base.print,
  };
}

/** A plan's row for a reference, or null: a reference view with none is not shown there. */
export function referenceUseIn(plan: NodeDto | undefined, ref: NodeDto): ReferenceUse | null {
  const raw = (plan?.props.references as Record<string, unknown> | undefined)?.[ref.id];
  if (isXref(ref)) return readUse(raw, { ...DEFAULT_XREF_USE, print: ref.props.print !== false });
  return raw ? readUse(raw, DEFAULT_VIEW_USE) : null;
}

/** Every reference of the project, the reference views first by name, then the linked DXFs by name. */
export function projectReferences(nodes: ReadonlyMap<string, NodeDto>): NodeDto[] {
  const all = [...nodes.values()];
  const by = (a: NodeDto, b: NodeDto) => a.name.localeCompare(b.name);
  return [...all.filter(isReferenceView).sort(by), ...all.filter(isXref).sort(by)];
}

/** The reference views a plan shows, with their rows, in the project's order. */
export function shownReferenceViews(nodes: ReadonlyMap<string, NodeDto>, plan: NodeDto | undefined): { id: string; use: ReferenceUse }[] {
  if (!plan) return [];
  const o: { id: string; use: ReferenceUse }[] = [];
  for (const r of projectReferences(nodes)) {
    if (!isReferenceView(r)) continue;
    const use = referenceUseIn(plan, r);
    if (use?.visible) o.push({ id: r.id, use });
  }
  return o;
}

/** The drawings of several views, asked again as the model changes (a reference edited elsewhere comes back changed). */
export function useDrawings(ids: readonly string[]): Record<string, DrawingDto> {
  const nodes = useSession((s) => s.nodes);
  const key = ids.join('|');
  const [drawings, setDrawings] = useState<Record<string, DrawingDto>>({});
  useEffect(() => {
    if (!key) { setDrawings({}); return; }
    let live = true;
    const t = setTimeout(() => {
      void Promise.all(key.split('|').map((id) => query<DrawingDto>('view.drawing', { id }).then((d) => [id, d] as const).catch(() => [id, null] as const)))
        .then((rows) => { if (live) setDrawings(Object.fromEntries(rows.filter((r): r is readonly [string, DrawingDto] => !!r[1]))); });
    }, 150);
    return () => { live = false; clearTimeout(t); };
  }, [key, nodes]);
  return useMemo(() => {
    const o: Record<string, DrawingDto> = {};
    for (const id of ids) if (drawings[id]) o[id] = drawings[id];
    return o;
  }, [drawings, key]); // eslint-disable-line react-hooks/exhaustive-deps
}
