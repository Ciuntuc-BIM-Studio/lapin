/**
 * A wall opening's outline for its configurator's picture (a tester's report #114, decision 392), as the engine's
 * JoineryShapes.Outline draws it: counter-clockwise from the bottom right, taken `inset` in (the reveal's finish), its
 * bottom at `bottom`. Metres, x from the opening's middle, y up from its sill.
 */

export type HeadKind = 'rect' | 'segmental' | 'elliptical' | 'pointed' | 'round' | 'radiused' | 'circle';
/** Every head a bare opening takes, in the engine's order (Openings.BareKinds). */
export const HEADS: readonly HeadKind[] = ['rect', 'segmental', 'elliptical', 'pointed', 'round', 'radiused', 'circle'];
/** A stored head kind read back: one a bare opening takes, else the rectangle. */
export const headKind = (k: unknown): HeadKind => (HEADS as readonly unknown[]).includes(k) ? (k as HeadKind) : 'rect';
export interface Pt { x: number; y: number }

/** The rise a head takes when none is given (the engine's JoineryShapes.Rise). */
export function riseOf(kind: HeadKind, width: number, height: number, rise: number | null): number {
  if (kind === 'round') return Math.min(width / 2, height);
  const r = rise ?? (kind === 'segmental' ? width / 6 : kind === 'elliptical' ? width / 4 : kind === 'pointed' ? width * Math.sqrt(3) / 2 : kind === 'radiused' ? 0.15 : 0);
  return Math.max(0, Math.min(r, kind === 'radiused' ? width / 2 : height));
}

const STEPS = 24;

export function outline(kind: HeadKind, width: number, height: number, rise: number | null, inset = 0, bottom = inset): Pt[] {
  const half = width / 2 - inset;
  if (kind === 'circle') {
    const [a, b] = [width / 2 - inset, height / 2 - inset];
    return Array.from({ length: 48 }, (_, i) => ({ x: a * Math.cos((2 * Math.PI * i) / 48), y: height / 2 + b * Math.sin((2 * Math.PI * i) / 48) }));
  }
  const f = riseOf(kind, width, height, rise);
  const spring = height - f;
  let head: Pt[];
  switch (kind) {
    case 'round':
    case 'elliptical': {
      const [a, b] = [half, Math.max(f - inset, 1e-6)];
      head = Array.from({ length: STEPS + 1 }, (_, i) => ({ x: a * Math.cos((Math.PI * i) / STEPS), y: spring + b * Math.sin((Math.PI * i) / STEPS) }));
      break;
    }
    case 'segmental': {
      if (!(f > 0)) { head = [{ x: half, y: height - inset }, { x: -half, y: height - inset }]; break; }
      const R = (width * width / 4 + f * f) / (2 * f);
      const cy = height - R;
      const rho = R - inset;
      const a0 = Math.acos(Math.min(1, half / rho));
      head = Array.from({ length: STEPS + 1 }, (_, i) => { const a = a0 + ((Math.PI - 2 * a0) * i) / STEPS; return { x: rho * Math.cos(a), y: cy + rho * Math.sin(a) }; });
      break;
    }
    case 'pointed': {
      // Two arcs meeting at the apex (the engine's JoineryShapes.Head): each about a centre on the spring line, on the far side of
      // the axis for a pointed arch (its radius (f² + w²/4) / w), its radius less the inset.
      if (!(f > 0)) { head = [{ x: half, y: height - inset }, { x: -half, y: height - inset }]; break; }
      const R = (f * f + width * width / 4) / width;
      const cx = width / 2 - R;
      const rho = R - inset;
      if (rho <= 1e-9) { head = [{ x: half, y: spring }, { x: 0, y: height - inset }, { x: -half, y: spring }]; break; }
      const [a0, a1] = [Math.acos(Math.max(-1, Math.min(1, (half - cx) / rho))), Math.acos(Math.max(-1, Math.min(1, -cx / rho)))];
      const right = Array.from({ length: STEPS / 2 + 1 }, (_, i) => { const a = a0 + ((a1 - a0) * i) / (STEPS / 2); return { x: cx + rho * Math.cos(a), y: spring + rho * Math.sin(a) }; });
      right[right.length - 1]!.x = 0;
      head = [...right, ...right.slice(0, -1).reverse().map((p) => ({ x: -p.x, y: p.y }))];
      break;
    }
    case 'radiused': {
      const rc = f - inset;
      const cx = width / 2 - f;
      const cy = height - f;
      if (rc <= 1e-9) { head = [{ x: half, y: height - inset }, { x: -half, y: height - inset }]; break; }
      const right = Array.from({ length: STEPS / 2 + 1 }, (_, i) => { const a = (Math.PI / 2 * i) / (STEPS / 2); return { x: cx + rc * Math.cos(a), y: cy + rc * Math.sin(a) }; });
      head = [...right, ...right.slice().reverse().map((p) => ({ x: -p.x, y: p.y }))];
      break;
    }
    default:
      head = [{ x: half, y: height - inset }, { x: -half, y: height - inset }];
  }
  return [{ x: half, y: bottom }, ...head, { x: -half, y: bottom }];
}

/** A polygon's area (shoelace), positive counter-clockwise. */
export const area = (pts: Pt[]): number => pts.reduce((s, p, i) => { const q = pts[(i + 1) % pts.length]!; return s + p.x * q.y - q.x * p.y; }, 0) / 2;
