/**
 * Align and distribute (ARRANGE, AD; Modify → Align and distribute; forum topic 395, decision 1270), as drawing programs
 * and Blender's add-ons line objects up: the selected elements and drafted shapes, each by its box in the view, brought to
 * the left, right, top or bottom of the selection's box, or their middles onto one line across or down; or spread so the
 * gaps between neighbours are even (the outer two stay), or a typed gap apart from the first. Every element moves by
 * element.transform's move, all in one edit (edit.batch): one undo step. In a section or an elevation the view's up is the
 * model's (decision 453's frame).
 */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import { execute } from '../../engine/session';
import { ellipsePoints, type Shape } from './shapes';
import { cadLog, frameArg, registerCommand, shapesOf, submit, useCad, withSelection, type Step } from './session';

export type ArrangeMode = 'left' | 'right' | 'top' | 'bottom' | 'centreX' | 'centreY' | 'distributeX' | 'distributeY';

/** An element's box in the view. */
export interface ArrangeBox { id: string; x0: number; y0: number; x1: number; y1: number }
export interface ArrangeMove { id: string; dx: number; dy: number }

/** The gap a distribution keeps, once a typed gap is remembered (for the next run). */
export const useArrange = create<{ gap: number | null }>(() => ({ gap: null }));

/** The points a shape covers, enough for its box (arcs and ellipses sampled). */
function pointsOf(s: Shape): Vec2[] {
  switch (s.type) {
    case 'line': return [s.a, s.b];
    case 'polyline': case 'spline': return s.pts;
    case 'circle': return [{ x: s.c.x - s.r, y: s.c.y - s.r }, { x: s.c.x + s.r, y: s.c.y + s.r }];
    case 'arc': {
      let sweep = (s.end - s.start) % (2 * Math.PI);
      if (sweep <= 0) sweep += 2 * Math.PI;
      return Array.from({ length: 33 }, (_, i) => { const a = s.start + (sweep * i) / 32; return { x: s.c.x + s.r * Math.cos(a), y: s.c.y + s.r * Math.sin(a) }; });
    }
    case 'ellipse': return ellipsePoints(s);
  }
}

/** The box round shapes, or null when they have no point. */
export function boxOfShapes(id: string, shapes: Shape[]): ArrangeBox | null {
  const pts = shapes.flatMap(pointsOf).filter((p) => Number.isFinite(p.x) && Number.isFinite(p.y));
  if (!pts.length) return null;
  return { id, x0: Math.min(...pts.map((p) => p.x)), y0: Math.min(...pts.map((p) => p.y)), x1: Math.max(...pts.map((p) => p.x)), y1: Math.max(...pts.map((p) => p.y)) };
}

/** How many a mode needs: two to align, three to spread evenly (two with a gap typed). */
export const fewest = (mode: ArrangeMode, gap?: number | null): number => (mode.startsWith('distribute') && gap == null ? 3 : 2);

/**
 * Where each box goes: aligned to the selection's box (its left, right, top or bottom edge, or its middle across or down),
 * or spread along x or y in the order of their middles: even gaps between the first and the last (which stay), or `gap`
 * apart from the first. Only those that move are returned.
 */
export function arrangeMoves(boxes: readonly ArrangeBox[], mode: ArrangeMode, gap?: number | null): ArrangeMove[] {
  if (boxes.length < fewest(mode, gap)) return [];
  const X0 = Math.min(...boxes.map((b) => b.x0)), X1 = Math.max(...boxes.map((b) => b.x1));
  const Y0 = Math.min(...boxes.map((b) => b.y0)), Y1 = Math.max(...boxes.map((b) => b.y1));
  const raw: ArrangeMove[] = [];
  if (mode === 'distributeX' || mode === 'distributeY') {
    const alongX = mode === 'distributeX';
    const lo = (b: ArrangeBox) => (alongX ? b.x0 : b.y0), hi = (b: ArrangeBox) => (alongX ? b.x1 : b.y1);
    const sorted = [...boxes].sort((a, b) => (lo(a) + hi(a)) - (lo(b) + hi(b)));
    const sizes = sorted.reduce((t, b) => t + hi(b) - lo(b), 0);
    const first = sorted[0], last = sorted[sorted.length - 1];
    const step = gap ?? ((hi(last) - lo(first)) - sizes) / (sorted.length - 1);
    let at = lo(first);
    for (const b of sorted) {
      const d = at - lo(b);
      raw.push(alongX ? { id: b.id, dx: d, dy: 0 } : { id: b.id, dx: 0, dy: d });
      at += hi(b) - lo(b) + step;
    }
  } else {
    for (const b of boxes) {
      switch (mode) {
        case 'left': raw.push({ id: b.id, dx: X0 - b.x0, dy: 0 }); break;
        case 'right': raw.push({ id: b.id, dx: X1 - b.x1, dy: 0 }); break;
        case 'bottom': raw.push({ id: b.id, dx: 0, dy: Y0 - b.y0 }); break;
        case 'top': raw.push({ id: b.id, dx: 0, dy: Y1 - b.y1 }); break;
        case 'centreX': raw.push({ id: b.id, dx: (X0 + X1) / 2 - (b.x0 + b.x1) / 2, dy: 0 }); break;
        case 'centreY': raw.push({ id: b.id, dx: 0, dy: (Y0 + Y1) / 2 - (b.y0 + b.y1) / 2 }); break;
      }
    }
  }
  const round = (v: number) => Math.round(v * 1e9) / 1e9;
  return raw.map((m) => ({ id: m.id, dx: round(m.dx), dy: round(m.dy) })).filter((m) => Math.abs(m.dx) > 1e-9 || Math.abs(m.dy) > 1e-9);
}

const LABEL: Record<ArrangeMode, string> = {
  left: 'Align to the left', right: 'Align to the right', top: 'Align to the top', bottom: 'Align to the bottom',
  centreX: 'Align centres (across)', centreY: 'Align centres (up and down)', distributeX: 'Distribute across', distributeY: 'Distribute up and down',
};

/** The selection arranged: one edit, one undo step. */
export async function arrange(ids: readonly string[], mode: ArrangeMode, gap?: number | null): Promise<number> {
  if (!useCad.getState().host) { cadLog('Align and distribute works in a plan, a section or an elevation.'); return 0; }
  const boxes = ids.map((id) => boxOfShapes(id, shapesOf([id]))).filter((b): b is ArrangeBox => !!b);
  if (boxes.length < ids.length) cadLog(`${ids.length - boxes.length} of the selection not shown in this view: left where it is.`);
  if (boxes.length < fewest(mode, gap)) {
    cadLog(fewest(mode, gap) === 3 ? 'Select three or more to distribute evenly (two with a gap typed).' : 'Select two or more to align.');
    return 0;
  }
  const moves = arrangeMoves(boxes, mode, gap);
  if (!moves.length) { cadLog('Already in place.'); return 0; }
  const byId = new Map(boxes.map((b) => [b.id, b]));
  const steps = moves.map((m) => {
    const b = byId.get(m.id)!;
    return { command: 'element.transform', args: { ids: [m.id], op: 'move', by: [m.dx, m.dy], ...frameArg({ x: (b.x0 + b.x1) / 2, y: (b.y0 + b.y1) / 2 }) } };
  });
  await execute('edit.batch', { steps, label: LABEL[mode] });
  return moves.length;
}

/** The keywords and the modes they choose. */
const KEYS: Record<string, ArrangeMode> = {
  L: 'left', LEFT: 'left', R: 'right', RIGHT: 'right', T: 'top', TOP: 'top', B: 'bottom', BOTTOM: 'bottom',
  CX: 'centreX', CY: 'centreY', DX: 'distributeX', DY: 'distributeY',
};

export function arrangeCommand(): Step | null | void | Promise<Step | null | void> {
  return withSelection((ids) => {
    const run = (mode: ArrangeMode, gap?: number | null) => async (): Promise<null> => { await arrange(ids, mode, gap); return null; };
    const askGap = (mode: ArrangeMode) => (): Step => ({
      prompt: `${LABEL[mode]}: the gap between them${useArrange.getState().gap != null ? ` <${useArrange.getState().gap}>` : ''} (Enter: even gaps)`,
      want: 'none',
      value: async (v) => { if (!(v >= 0)) { cadLog('A gap is zero or more.'); return askGap(mode)(); } useArrange.setState({ gap: v }); await arrange(ids, mode, v); return null; },
      enter: run(mode),
    });
    const keywords: Record<string, () => Step | null | Promise<null>> = Object.fromEntries(Object.entries(KEYS).map(([k, m]) => [k, run(m)]));
    keywords.GX = askGap('distributeX');
    keywords.GY = askGap('distributeY');
    return {
      prompt: `Align and distribute ${ids.length} [Left/Right/Top/Bottom/CX centres across/CY centres up/DX distribute across/DY distribute up/GX gap across/GY gap up]`,
      want: 'none',
      hint: 'Align and distribute: pick a button in the command bar, or type L, R, T, B, CX, CY, DX, DY · Esc cancels',
      keywords,
      enter: () => null,
    };
  });
}

/** The command bar's buttons while ARRANGE waits: each sends its keyword. */
export function ArrangeOptions() {
  const step = useCad((s) => s.step);
  if (!step?.keywords?.CX) return null;
  const b = (k: string, label: string, title: string) => (
    <button key={k} type="button" className="cad-toggle" data-action={`arrange-${k.toLowerCase()}`} title={title} onClick={() => void submit(k)}>{label}</button>
  );
  return (
    <span className="align-bar" data-testid="arrange-bar">
      {b('L', 'Left', 'Their left edges onto the selection\'s left')}
      {b('CX', 'Centre', 'Their middles onto one line up and down, through the middle of the selection')}
      {b('R', 'Right', 'Their right edges onto the selection\'s right')}
      {b('T', 'Top', 'Their tops onto the selection\'s top')}
      {b('CY', 'Middle', 'Their middles onto one line across, through the middle of the selection')}
      {b('B', 'Bottom', 'Their bottoms onto the selection\'s bottom')}
      {b('DX', 'Distribute across', 'Even gaps between them across; the outer two stay')}
      {b('DY', 'Distribute up and down', 'Even gaps between them up and down; the outer two stay')}
      {b('GX', 'Gap across…', 'A gap you type between them across, from the first')}
      {b('GY', 'Gap up and down…', 'A gap you type between them up and down, from the first')}
    </span>
  );
}

registerCommand({ names: ['ARRANGE', 'AD', 'DISTRIBUTE'], label: 'Align and distribute', start: arrangeCommand, options: ArrangeOptions });
