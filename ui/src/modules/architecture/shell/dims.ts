/**
 * The shell's temporary dimensions (docs/plan-shell-simple.md item 4, decision 3848; the knife engine's S2): a line selected in
 * Rooms (a knife) or a façade selected in Shape is measured across to the nearest parallel line on each side that runs beside it
 * (a grid axis, another line, a side of the storey), with the walls' own measuring (`viewport/lineDims.ts`) fed with the shell's
 * lines. The reference is the nearest, chosen for the user; a knife's own reference is always among them (pinned on its side),
 * its padlock closed when the padlock keeps it. A value typed is `setDim` (exact); the padlock is `lock` / `unlock`.
 * Pure: `ShellDims.tsx` draws them with `viewport/TempDimMarks.tsx`.
 */

import { frameOf, lineDims, type AxisLine, type DimLineInfo, type DimPick, type Host, type LineDim } from '../../../viewport/lineDims';
import type { ShellKnife, ShellRead, ShellSegment, ShellStorey, XY } from './read';

const P = (p: XY) => ({ x: p[0], y: p[1] });
const NONE: [number, number] = [0, 0];

/** A side's id as a dimension names it: `side:l0s2`. */
export const sideLine = (seg: { id: string }) => `side:${seg.id}`;

/**
 * The lines a storey's dimensions measure to, the host's own left out: its knives across x or y (not the grid's own, which are
 * axes), its footprint's sides, and the grid's axes drawn across the footprint (ids `ax.B`, as the engine names them).
 */
export function shellLines(storey: ShellStorey, read: ShellRead, self: string): { lines: DimLineInfo[]; axes: AxisLine[] } {
  const lines: DimLineInfo[] = [];
  for (const k of storey.knives ?? [])
    if (!k.auto && k.dir !== 'd' && k.id !== self) lines.push({ id: k.id, name: k.id, kind: 'knife', a: P(k.a), b: P(k.b), faces: NONE });
  for (const s of storey.segments)
    if (sideLine(s) !== self) lines.push({ id: sideLine(s), name: s.facing ? `${s.facing} face` : s.id, kind: 'side', a: P(s.a), b: P(s.b), faces: NONE });
  const pts = storey.rings.flatMap((r) => r.points);
  const xs = pts.map((p) => p[0]), ys = pts.map((p) => p[1]);
  const [x0, x1, y0, y1] = [Math.min(...xs) - 1, Math.max(...xs) + 1, Math.min(...ys) - 1, Math.max(...ys) + 1];
  const axes: AxisLine[] = [
    ...read.axes.x.map((a) => ({ id: `ax.${a.name}`, name: a.name, a: { x: a.at, y: y0 }, b: { x: a.at, y: y1 } })),
    ...read.axes.y.map((a) => ({ id: `ax.${a.name}`, name: a.name, a: { x: x0, y: a.at }, b: { x: x1, y: a.at } })),
  ];
  return { lines, axes };
}

/** A knife or a side as the host measured: its line, no thickness. */
export const lineHost = (id: string, a: XY, b: XY): Host => ({ id, a: P(a), b: P(b), ref: 0, faces: NONE });

/** The line a knife's reference is on this storey: an axis (`ax.B`), a knife, the side a face or a side names. */
export function parentLine(k: ShellKnife, storey: ShellStorey): string | null {
  const p = k.parent;
  if (!p) return null;
  if (p.startsWith('side:')) return p;
  if (p.startsWith('face:')) {
    const face = p.slice(5);
    const at = k.parentAt;
    const on = storey.segments.filter((s) => s.facing === face && at != null && Math.abs((k.dir === 'x' ? s.a[0] : s.a[1]) - at) < 1e-6);
    return on[0] ? sideLine(on[0]) : null;
  }
  return p;
}

/** One dimension of the shell: lineDims' with what it measures to, whether it is the line's own reference, kept by the padlock. */
export interface ShellDim extends LineDim { to: string; parent: boolean; locked: boolean }

/**
 * A knife's temporary dimensions: across to the nearest line on each side; its own reference pinned on its side, so the padlock
 * that holds it is always there.
 */
export function knifeDims(k: ShellKnife, storey: ShellStorey, read: ShellRead): ShellDim[] {
  if (k.dir === 'd' || k.auto) return [];
  const host = lineHost(k.id, k.a, k.b);
  const { lines, axes } = shellLines(storey, read, k.id);
  const parent = parentLine(k, storey);
  const picks: Record<string, DimPick> = {};
  const line = parent ? [...lines, ...axes].find((l) => l.id === parent) : null;
  if (line) {
    const f = frameOf(host);
    const across = (line.a.x - f.o.x) * f.n.x + (line.a.y - f.o.y) * f.n.y;
    picks[across > 0 ? 'x:left' : 'x:right'] = { target: line.id };
  }
  return lineDims(host, lines, axes, picks, { mode: 'axis', along: false }).map((d) => {
    const isParent = d.target.id === parent;
    return { ...d, to: d.target.id, parent: isParent, locked: isParent && !!k.locked };
  });
}

/** A façade's temporary dimensions: to the nearest axis, line or other side on each side (no padlock: the body is the source). */
export function sideDims(seg: ShellSegment, storey: ShellStorey, read: ShellRead): ShellDim[] {
  if (!seg.facing) return [];
  const host = lineHost(sideLine(seg), seg.a, seg.b);
  const { lines, axes } = shellLines(storey, read, sideLine(seg));
  return lineDims(host, lines, axes, {}, { mode: 'axis', along: false }).map((d) => ({ ...d, to: d.target.id, parent: false, locked: false }));
}

/** The op a value typed into a dimension makes: the line moved so that it is `value` m from what it measures to, exactly. */
export function setDimOp(line: { knife: string } | { side: string }, d: ShellDim, value: number, storeyId: string): Record<string, unknown> | null {
  if (!(value >= 0) || Math.abs(value - d.value) < 1e-9) return null;
  return { op: 'setDim', ...('knife' in line ? { id: line.knife } : { side: line.side }), to: d.to, value, storeyId };
}

/** The padlock clicked: opened when it keeps this dimension, else the dimension made the knife's reference. */
export function lockOp(k: ShellKnife, d: ShellDim, storeyId: string): Record<string, unknown> {
  return d.locked ? { op: 'unlock', id: k.id, storeyId } : { op: 'lock', id: k.id, to: d.to, storeyId };
}
