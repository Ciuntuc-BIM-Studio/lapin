/**
 * A drafted polyline's measures written on the drawing (forum topic 490, decisions 3170–3173): `measures` holds which of the
 * inspector's rows are written (its length or perimeter, a closed one's area, each side's length), the dimension style they
 * take and the user's words around them. The engine writes them, live, on the view, sheets, the PDF and DXF; each box ticked
 * is one `drafting.updateDraft`, one undo step. Off by default.
 */

import { fromJson, sideCount } from '../../viewport/cad/shapes';

export const MEASURES = 'measures';

export interface Measures {
  length: boolean;
  area: boolean;
  sides: number[];
  dimStyle: string | null;
  lengthText: string | null;
  areaText: string | null;
}

const text = (v: unknown) => (typeof v === 'string' && v.trim() ? v : null);

/** What a drafted polyline writes of itself (sides within its sides, sorted; the area only when closed); all off for any other shape. */
export function measuresOf(props: Record<string, unknown>): Measures {
  const s = props.shape && typeof props.shape === 'object' ? fromJson(props.shape as Record<string, unknown>) : null;
  const m = props[MEASURES] && typeof props[MEASURES] === 'object' ? (props[MEASURES] as Record<string, unknown>) : {};
  if (!s || s.type !== 'polyline') return { length: false, area: false, sides: [], dimStyle: null, lengthText: null, areaText: null };
  const n = sideCount(s);
  const sides = Array.isArray(m.sides) ? [...new Set((m.sides as unknown[]).filter((x): x is number => typeof x === 'number' && Number.isInteger(x) && x >= 0 && x < n))].sort((a, b) => a - b) : [];
  return { length: m.length === true, area: s.closed && m.area === true, sides, dimStyle: text(m.dimStyle), lengthText: text(m.lengthText), areaText: text(m.areaText) };
}

/** Whether it writes anything. */
export const writesAny = (m: Measures) => m.length || m.area || m.sides.length > 0;

/** The sides written with side `i` written if it was not, left off if it was. */
export function toggledSide(sides: readonly number[], i: number): number[] {
  return sides.includes(i) ? sides.filter((x) => x !== i) : [...sides, i].sort((a, b) => a - b);
}

/** `drafting.updateDraft`'s arguments for a change to what these polylines write (merged by the engine into what each has). */
export function measuresArgs(ids: string[], patch: Partial<Record<'length' | 'area', boolean | null>> & { sides?: number[] | null; dimStyle?: string | null; lengthText?: string | null; areaText?: string | null }) {
  const p: Record<string, unknown> = { ...patch };
  if (Array.isArray(p.sides) && (p.sides as number[]).length === 0) p.sides = null;
  return { ids, [MEASURES]: p };
}

/** The words the engine writes a length with when none are given: a closed outline's perimeter, an open one's length. */
export const defaultLengthWords = (closed: boolean) => (closed ? 'P = {value}' : 'L = {value}');
export const DEFAULT_AREA_WORDS = 'A = {value}';
