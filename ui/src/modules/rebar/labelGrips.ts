/**
 * The grips of one rebar label as the engine drew it (decisions 221, 222): its point (the balloon's), its leader's elbow
 * when it has one or, without one, the leader's middle, which dragged makes the elbow, and a distribution's string middle,
 * which dragged across the bars changes the string's offset. Each drag is one patch of the label's place; the caller says
 * which command carries it (update, updateRun or placeLabel) and how the points map through an inset.
 *
 * Kept per view (GitHub #334, #337; decisions 4750, 4751): a handle past the text turns it in this view only (snapping to horizontal
 * and to the bars' direction; Ctrl/⌘-click gives it back the bar's own), and a string's text slides along its string, or, dragged
 * clear of it, stands beside it on a shoulder with a leader to the string.
 */

import type { Grip, GripMods, GripStep, Vec2 } from '../../platform/module';
import { pt } from '../../viewport/gripKit';
import { xy } from '../../platform/vec';

/** What the engine tells of a label in a mark's data (`label`, or an entry of `labels`). */
export interface LabelData {
  at?: number[];
  elbow?: number[];
  /** The leader's middle, when there is no elbow yet. */
  leader?: number[];
  /** A distribution's string: its middle, the outward direction across the bars, its offset (paper mm) and a paper mm in the view's units. */
  string?: { mid: number[]; dir: number[]; offset: number; mm: number; along?: number[]; slide?: number };
  /** A string's text: where it stands (centred on the string, or its start beside it). */
  text?: number[];
  /** The text's angle as it reads, the bars' direction as seen (degrees), the handle that turns it, what it turns about, and its own direction in this view. */
  angle?: number;
  along?: number;
  turn?: number[];
  pivot?: number[];
  direction?: string;
}

/** A label's place patched: each field set, or null to take it away. */
export interface LabelPatch { at?: number[] | null; elbow?: number[] | null; offset?: number | null; direction?: string | null; slide?: number | null; text?: number[] | null }

/** How far (degrees) a turned text snaps to horizontal or to the bars' direction. */
export const TURN_SNAP = 5;

/**
 * The direction a text turned towards a point reads in: `horizontal` or `along` (the bars' direction as seen) within a few degrees
 * of them, else `angle:<degrees>`, a whole degree, kept as it reads (-90..90).
 */
export function turnDirection(pivot: Vec2, to: Vec2, along?: number): string | null {
  const dx = to.x - pivot.x, dy = to.y - pivot.y;
  if (Math.hypot(dx, dy) < 1e-9) return null;
  const reads = (a: number) => { let r = ((a % 180) + 180) % 180; if (r > 90) r -= 180; return r; };
  const a = reads(Math.atan2(dy, dx) * 180 / Math.PI);
  const near = (b: number) => Math.abs(reads(a - b)) < TURN_SNAP;
  if (near(0)) return 'horizontal';
  if (along != null && near(along)) return 'along';
  return `angle:${Math.round(a) === -90 ? 90 : Math.round(a)}`;
}

/**
 * Where a string's text dropped at a point goes: slid along the string (paper mm from its middle, to the half) while it stays on the
 * string's band (from 3 mm under it to 6 mm over it), else beside it at the point.
 */
export function stringTextPatch(s: { mid: number[]; mm: number; along?: number[] }, p: Vec2): LabelPatch {
  const u = s.along ?? [1, 0];
  const rx = p.x - s.mid[0], ry = p.y - s.mid[1];
  const along = (rx * u[0] + ry * u[1]) / s.mm;
  const across = (-rx * u[1] + ry * u[0]) / s.mm;
  return across >= -3 && across <= 6 ? { slide: Math.round(along * 2) / 2, text: null } : { text: [p.x, p.y], slide: null };
}

const r6 = (v: number) => Math.round(v * 1e6) / 1e6;
export interface LabelMapping { show: (p: Vec2) => Vec2; back: (p: Vec2) => Vec2 }
const same: LabelMapping = { show: (p) => p, back: (p) => p };

/** The grips of a label; `key` prefixes theirs (`label`, `label:stirrups`), `step` makes the command of a patch. */
export function labelPlaceGrips(label: LabelData | undefined, key: string, step: (patch: LabelPatch) => GripStep | null, map: LabelMapping = same): Grip[] {
  if (!label) return [];
  const grips: Grip[] = [];
  const { show, back } = map;
  const at = pt(label.at);
  if (at) grips.push({ key, kind: 'move', at: show(at), title: 'Drag: move the label', step: (to) => step({ at: xy(back(to)) }) });
  // The leader's own grips carry the balloon (GitHub #384, decision 5120): dragged, the leader moves with its balloon by the same
  // step, the way a note carries its leader (decision 4953); Alt: the bend alone, the balloon staying where it is.
  const carry = (from: Vec2, to: Vec2, mods?: GripMods): GripStep | null => {
    const p = back(to);
    if (mods?.alt || !at) return step({ elbow: xy(p) });
    return step({ elbow: xy(p), at: xy({ x: r6(at.x + p.x - from.x), y: r6(at.y + p.y - from.y) }) });
  };
  const elbow = pt(label.elbow);
  if (elbow) grips.push({ key: `${key}:elbow`, kind: 'vertex', at: show(elbow), title: 'Drag: move the leader with its balloon · Alt: the elbow alone · Ctrl/⌘-click takes it away', step: (to, mods) => carry(elbow, to, mods), remove: () => step({ elbow: null }) });
  else {
    const mid = pt(label.leader);
    if (mid) grips.push({ key: `${key}:elbow`, kind: 'edgeMid', at: show(mid), title: 'Drag: move the leader with its balloon · Alt: bend the leader here', step: (to, mods) => carry(mid, to, mods) });
  }
  const s = label.string;
  const mid = pt(s?.mid), dir = pt(s?.dir);
  if (s && mid && dir && s.mm > 0) {
    grips.push({
      key: `${key}:string`, kind: 'edgeMid', at: show(mid), title: 'Drag: move the string off the bars',
      step: (to) => { const p = back(to); return step({ offset: Math.round((s.offset + ((p.x - mid.x) * dir.x + (p.y - mid.y) * dir.y) / s.mm) * 2) / 2 }); },
    });
  }
  // A string's text slid along it or put beside it (not when it is the label's own point: a string without a balloon).
  const text = pt(label.text);
  if (s && text && s.mm > 0 && !(at && Math.hypot(at.x - text.x, at.y - text.y) < 1e-9)) {
    grips.push({ key: `${key}:text`, kind: 'move', at: show(text), title: 'Drag: slide the text along the string, or put it beside it', step: (to) => step(stringTextPatch(s, back(to))) });
  }
  // The handle that turns the text in this view.
  const turn = pt(label.turn), pivot = pt(label.pivot);
  if (turn && pivot) {
    grips.push({
      key: `${key}:turn`, kind: 'rotate', at: show(turn), center: show(pivot), title: 'Drag: turn the text in this view · Ctrl/⌘-click: the bar\'s own direction again',
      step: (to) => { const d = turnDirection(pivot, back(to), label.along); return d ? step({ direction: d }) : null; },
      remove: () => step({ direction: null }),
    });
  }
  return grips;
}
