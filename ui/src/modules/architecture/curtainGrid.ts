/**
 * A curtain wall's reference line and its own grid in the views (forum topic 380, decisions 1174 and 1175).
 *
 * - The line a curtain wall is drawn on (the Curtain wall tool's bar): its centre, its exterior or interior face, or an offset;
 *   the engine sets the axis off from it and the wall keeps it (CurtainReference), told back as `referenceAxis` like a wall's.
 * - "Generate, then unlock" (docs/plan-curtain-unlock.md): once its grid is unlocked (the whole wall, or one line, member or cell),
 *   each grid line has a grip: dragged along the wall in a plan (and in 3D) a line along moves; in an elevation lines along and up
 *   move; in 3D a line up moves by its height. Its right-click removes it or gives it back to the type's rule. Each drop is one
 *   engine command (architecture.moveCurtainGridLine), one undo step. The lines come from the engine as `gridLines`. Pure but for
 *   the stores it reads.
 */

import { create } from 'zustand';
import type { Grip, Grip3D, GripDim3, GripStep, GripView, Vec2, Vec3 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { num } from '../../engine/model';
import { arcLength, pointAt, project, tangentAt, type Arc } from '../../viewport/arc';

// ─── The line a curtain wall is drawn on ─────────────────────────────

export type CurtainLine = 'centre' | 'exteriorFace' | 'interiorFace' | 'offset';
export const CURTAIN_LINES: CurtainLine[] = ['centre', 'exteriorFace', 'interiorFace', 'offset'];

const LINE_KEY = 'lapin.curtainLine', OFFSET_KEY = 'lapin.curtainLineOffset';
const stored = (key: string): string | null => { try { return localStorage.getItem(key); } catch { return null; } };
const initialLine = (): CurtainLine => { const v = stored(LINE_KEY); return CURTAIN_LINES.includes(v as CurtainLine) ? (v as CurtainLine) : 'centre'; };

/** The Curtain wall tool's line (remembered in this browser). */
export const useCurtainLine = create<{ line: CurtainLine; offset: number }>(() => ({ line: initialLine(), offset: Number(stored(OFFSET_KEY)) || 0 }));

export function setCurtainLine(line: CurtainLine, offset?: number): void {
  useCurtainLine.setState((s) => ({ line, offset: offset ?? s.offset }));
  try { localStorage.setItem(LINE_KEY, line); if (offset != null) localStorage.setItem(OFFSET_KEY, String(offset)); } catch { /* the choice holds for this session */ }
}

/** What addCurtainWall is told of the line chosen: nothing on its centre. */
export function curtainLineArgs(p: { line: CurtainLine; offset: number }): Record<string, unknown> {
  if (p.line === 'centre' || (p.line === 'offset' && Math.abs(p.offset) < 1e-9)) return {};
  return { reference: p.line === 'offset' ? { kind: 'offset', offset: p.offset } : p.line };
}

/** Space while drawing: the same line on the other side (the faces swap, an offset changes sign). */
export function otherSide(p: { line: CurtainLine; offset: number }): { line: CurtainLine; offset: number } {
  if (p.line === 'exteriorFace') return { line: 'interiorFace', offset: p.offset };
  if (p.line === 'interiorFace') return { line: 'exteriorFace', offset: p.offset };
  return { line: p.line, offset: -p.offset };
}

/** The line a curtain wall keeps (its props' `referenceLine`); 'centre' when none. */
export function keptCurtainLine(props: Record<string, unknown>): { line: CurtainLine; offset: number } {
  const r = props.referenceLine as { kind?: string; offset?: number } | undefined;
  const line = CURTAIN_LINES.includes(r?.kind as CurtainLine) ? (r!.kind as CurtainLine) : 'centre';
  return { line, offset: typeof r?.offset === 'number' ? r.offset : 0 };
}

// ─── Its own grid ────────────────────────────────────────────────────

/** A line's kind: the wall's edge, the type's rule, moved or added by the user, or (under a drawn boundary) where the boundary bends, which follows it. */
export interface GridLine { at: number; label: string; kind: 'edge' | 'rule' | 'moved' | 'added' | 'bend' }
export interface GridLines { u: GridLine[]; v: GridLine[] }

/** The grid as the engine laid it (props `gridLines`: along and up, each [place, label, kind]). */
export function gridLinesOf(props: Record<string, unknown>): GridLines {
  const g = props.gridLines as { u?: unknown; v?: unknown } | undefined;
  const read = (x: unknown): GridLine[] => Array.isArray(x)
    ? x.flatMap((l) => Array.isArray(l) && typeof l[0] === 'number' && typeof l[1] === 'string' ? [{ at: l[0], label: l[1], kind: (l[2] ?? 'rule') as GridLine['kind'] }] : [])
    : [];
  return { u: read(g?.u), v: read(g?.v) };
}

/** The wall's grid lock as kept (its props' `curtainGrid`): the whole wall, and the lines, members and cells unlocked alone. */
export function gridLock(props: Record<string, unknown>): { unlocked: boolean; keys: string[]; edits: boolean } {
  const g = props.curtainGrid as { unlocked?: boolean; unlock?: unknown; u?: unknown[]; v?: unknown[]; gaps?: unknown[] } | undefined;
  return {
    unlocked: g?.unlocked === true,
    keys: Array.isArray(g?.unlock) ? (g!.unlock as unknown[]).filter((k): k is string => typeof k === 'string') : [],
    edits: !!(g?.u?.length || g?.v?.length || g?.gaps?.length),
  };
}

/** Whether a line may be dragged: the whole wall unlocked, the line, or (along) its mullion. */
export function lineUnlocked(lock: { unlocked: boolean; keys: string[] }, dir: 'u' | 'v', label: string): boolean {
  return lock.unlocked || lock.keys.includes(`${dir}:${label}`) || (dir === 'u' ? lock.keys.includes(`mullion:${label}`) : lock.keys.includes(`v:${label}`));
}

const round = (x: number) => Math.round(x * 1e6) / 1e6;
const moveStep = (id: string, dir: 'u' | 'v', label: string, at: number): GripStep => ({ command: 'architecture.moveCurtainGridLine', args: { id, dir, line: label, at: round(at) } });
const lineMenu = (id: string, dir: 'u' | 'v', l: GridLine) => [
  { label: l.kind === 'added' ? 'Remove the added line' : 'Remove grid line', run: () => ({ command: 'architecture.removeCurtainGridLine', args: { id, dir, line: l.label } }) },
  ...(l.kind === 'moved' ? [{ label: 'Back to the type\'s rule', run: () => ({ command: 'architecture.resetCurtainGrid', args: { ids: [id], dir, line: l.label } }) }] : []),
];
const title = (dir: 'u' | 'v', _l: GridLine) => (dir === 'u' ? 'Mullion line: drag it along the wall · right-click to remove it' : 'Transom line: drag it up or down · right-click to remove it');

/** The curtain wall's base: its storey's level and its base offset. */
export function curtainBase(n: NodeDto, nodes: Map<string, NodeDto>): number {
  const storey = n.storeyId ? nodes.get(n.storeyId) : undefined;
  return num(storey, 'elevation') + num(n, 'baseOffset');
}

/** A model point as an upright view draws it: (x, y) with the point origin + right·x + up·y. */
type Frame = NonNullable<GripView['frame']>;
const dot3 = (a: number[], b: number[]) => a[0] * b[0] + a[1] * b[1] + (a[2] ?? 0) * (b[2] ?? 0);
const inView = (f: Frame, p: number[]): Vec2 => { const d = [p[0] - f.origin[0], p[1] - f.origin[1], (p[2] ?? 0) - (f.origin[2] ?? 0)]; return { x: dot3(d, f.right), y: dot3(d, f.up) }; };

/**
 * The grid's grips: in a plan, a grip on the axis at each line along, kept on the axis; in an elevation or section (`view.frame`),
 * a grip on each line along (half way up) and each line up (half way along), each kept to its own way. Only lines that may move
 * (unlocked), the edges never.
 */
export function curtainGridGrips(node: NodeDto, c: Arc, base: number, view?: GripView): Grip[] {
  const lock = gridLock(node.props);
  const { u, v } = gridLinesOf(node.props);
  if ((!lock.unlocked && !lock.keys.length) || u.length < 2 || v.length < 2) return [];
  const length = arcLength(c), height = v[v.length - 1].at;
  const inner = (ls: GridLine[]) => ls.filter((l) => l.kind !== 'edge' && l.kind !== 'bend');
  const out: Grip[] = [];
  const f = view?.frame;
  if (!f) {
    for (const l of inner(u)) {
      if (!lineUnlocked(lock, 'u', l.label)) continue;
      const at = pointAt(c, l.at), t = tangentAt(c, l.at);
      out.push({
        key: `grid:u:${l.label}`, kind: 'edgeMid', at, title: title('u', l), along: { from: at, dir: t },
        constrain: (to) => pointAt(c, Math.max(0, Math.min(length, project(c, to)))),
        step: (to) => moveStep(node.id, 'u', l.label, project(c, to)),
        menu: lineMenu(node.id, 'u', l),
      });
    }
    return out;
  }
  // Upright views only: a plan-like frame (looking down) has no lines up to show.
  if (Math.abs(f.up[2] ?? 0) < 0.5) return [];
  const viewOpt = view?.view ? { view: view.view } : {};
  for (const l of inner(u)) {
    if (!lineUnlocked(lock, 'u', l.label)) continue;
    const p = pointAt(c, l.at), t = tangentAt(c, l.at);
    const at = inView(f, [p.x, p.y, base + height / 2]);
    const along = { x: dot3([t.x, t.y, 0], f.right), y: dot3([t.x, t.y, 0], f.up) };
    const per = Math.hypot(along.x, along.y);
    // Seen end on (an elevation looking along the wall): it cannot be dragged there.
    if (per < 0.2) continue;
    const dir = { x: along.x / per, y: along.y / per };
    out.push({
      key: `grid:u:${l.label}`, kind: 'edgeMid', at, title: title('u', l), ...viewOpt,
      constrain: (to) => { const k = (to.x - at.x) * dir.x + (to.y - at.y) * dir.y; return { x: at.x + dir.x * k, y: at.y + dir.y * k }; },
      step: (to) => moveStep(node.id, 'u', l.label, l.at + ((to.x - at.x) * dir.x + (to.y - at.y) * dir.y) / per),
      menu: lineMenu(node.id, 'u', l),
    });
  }
  const mid = pointAt(c, length / 2);
  for (const l of inner(v)) {
    if (!lineUnlocked(lock, 'v', l.label)) continue;
    const at = inView(f, [mid.x, mid.y, base + l.at]);
    out.push({
      key: `grid:v:${l.label}`, kind: 'edgeMid', at, title: title('v', l), ...viewOpt,
      constrain: (to) => ({ x: at.x, y: to.y }),
      step: (to) => moveStep(node.id, 'v', l.label, l.at + (to.y - at.y) / (f.up[2] ?? 1)),
      menu: lineMenu(node.id, 'v', l),
    });
  }
  return out;
}

/**
 * A line's temporary dimensions in 3D (forum topic 401): from the line before it and to the line after it (the edges too), for the
 * line moved `by`; each typed moves the line so that distance is what was typed. `point(x)` is the model point at x along the line's
 * way (along the wall, or up it), `out` the side they are drawn on.
 */
export function gridLineDims(lines: GridLine[], k: number, by: number, point: (x: number) => Vec3, out: Vec3, set: (at: number) => GripStep): GripDim3[] {
  const at = lines[k].at + by;
  const prev = lines[k - 1], next = lines[k + 1];
  const title = 'Click to type the distance: the grid line moves to match';
  return [
    ...(prev ? [{ key: 'before', a: point(prev.at), b: point(at), out, value: Math.max(0, at - prev.at), title, set: (d: number) => set(prev.at + d) }] : []),
    ...(next ? [{ key: 'after', a: point(at), b: point(next.at), out, value: Math.max(0, next.at - at), title, set: (d: number) => set(next.at - d) }] : []),
  ];
}

/**
 * The grid's grips in 3D: each line along at half the wall's height, dragged along the wall; each line up half way along, dragged up.
 * Forum topic 401: the snap step rounds a line's place from the start or the base (`measure`); a right-click removes it or gives it
 * back to its rule; while it moves (and once let go) the distances to the lines either side show, each typed to set it.
 */
export function curtainGridGrips3d(node: NodeDto, c: Arc, base: number): Grip3D[] {
  const lock = gridLock(node.props);
  const { u, v } = gridLinesOf(node.props);
  if ((!lock.unlocked && !lock.keys.length) || u.length < 2 || v.length < 2) return [];
  const length = arcLength(c), height = v[v.length - 1].at;
  const out: Grip3D[] = [];
  const mid = pointAt(c, length / 2), t0 = tangentAt(c, length / 2);
  u.forEach((l, k) => {
    if (l.kind === 'edge' || l.kind === 'bend' || !lineUnlocked(lock, 'u', l.label)) return;
    const p = pointAt(c, l.at), t = tangentAt(c, l.at);
    const z = base + height / 2;
    const at: Vec3 = { x: p.x, y: p.y, z };
    const along = (x: number): Vec3 => { const q = pointAt(c, Math.max(0, Math.min(length, x))); return { x: q.x, y: q.y, z }; };
    out.push({
      key: `grid:u:${l.label}`, kind: 'face', bothSides: true, at, dir: { x: t.x, y: t.y, z: 0 }, title: title('u', l), measure: l.at, menu: lineMenu(node.id, 'u', l),
      step: (by) => moveStep(node.id, 'u', l.label, l.at + by),
      dims: (by) => gridLineDims(u, k, by, along, { x: 0, y: 0, z: 1 }, (to) => moveStep(node.id, 'u', l.label, to)),
    });
  });
  v.forEach((l, k) => {
    if (l.kind === 'edge' || !lineUnlocked(lock, 'v', l.label)) return;
    const up = (z: number): Vec3 => ({ x: mid.x, y: mid.y, z: base + z });
    out.push({
      key: `grid:v:${l.label}`, kind: 'height', at: up(l.at), dir: { x: 0, y: 0, z: 1 }, title: title('v', l), measure: l.at, menu: lineMenu(node.id, 'v', l),
      step: (by) => moveStep(node.id, 'v', l.label, l.at + by),
      dims: (by) => gridLineDims(v, k, by, up, { x: t0.x, y: t0.y, z: 0 }, (to) => moveStep(node.id, 'v', l.label, to)),
    });
  });
  return out;
}
