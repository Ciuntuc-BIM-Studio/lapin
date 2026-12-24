/**
 * The rules of the Parts editor's round bodies (a sphere, a torus; the Christmas model's gap 3): the form's answers made the
 * arguments of `studio.addPartPrimitive`, and a round body's form read from its definition and sent back as what changed
 * (`studio.updatePartBody`). Lengths typed in the project's unit or `=formula` of the part's parameters.
 */
import type { BodyInfo, BodyMode } from './partsEditorModel';
import { depthInput } from './partTreeModel';

export type RoundShape = 'sphere' | 'torus';

export interface RoundForm {
  shape: RoundShape;
  radius: string; tube: string; axis: 'x' | 'y' | 'z';
  x: string; y: string; z: string;
  mode: BodyMode; of: string; material: string;
}

type Length = (t: string) => number | null;
type Cell = number | string;

/** Whether a body is a round one (no sketch, its radius). */
export const isRoundBody = (b: { op?: string } | null | undefined): boolean => b?.op === 'sphere' || b?.op === 'torus';

/** The Sphere or Torus tool's form as it opens: a bulb's 20 mm, a ring of 200 mm with a 50 mm tube. */
export function blankRound(shape: RoundShape, text: (m: number) => string): RoundForm {
  return { shape, radius: text(shape === 'sphere' ? 0.02 : 0.2), tube: text(0.05), axis: 'z', x: '0', y: '0', z: '0', mode: 'new', of: '', material: '' };
}

const cell = (c: Cell | undefined, text: (m: number) => string): string => (c == null ? '' : typeof c === 'number' ? text(c) : `=${c}`);

/** A round body's form from its definition. */
export function roundEditOf(b: BodyInfo, text: (m: number) => string): RoundForm {
  const off = (b.offset ?? []) as Cell[];
  return {
    shape: b.op === 'torus' ? 'torus' : 'sphere',
    radius: cell(b.radius, text), tube: cell(b.tube, text), axis: (typeof b.axis === 'string' && ['x', 'y', 'z'].includes(b.axis) ? b.axis : 'z') as RoundForm['axis'],
    x: off[0] != null ? cell(off[0], text) : '0', y: off[1] != null ? cell(off[1], text) : '0', z: off[2] != null ? cell(off[2], text) : '0',
    mode: b.mode ?? 'new', of: b.of ?? '', material: b.material ?? '',
  };
}

function read(f: RoundForm, length: Length): { radius: Cell; tube?: Cell; offset: Cell[] } | { problem: string } {
  const radius = depthInput(f.radius, length);
  if (radius == null || (typeof radius === 'number' && !(radius > 0))) return { problem: 'Type the radius as a length of more than nothing, or =formula.' };
  let tube: Cell | undefined;
  if (f.shape === 'torus') {
    const t = depthInput(f.tube, length);
    if (t == null || (typeof t === 'number' && !(t > 0))) return { problem: 'Type the tube radius as a length of more than nothing, or =formula.' };
    if (typeof t === 'number' && typeof radius === 'number' && t >= radius) return { problem: 'The tube radius is smaller than the ring radius.' };
    tube = t;
  }
  const offset: Cell[] = [];
  for (const v of [f.x, f.y, f.z]) {
    const c = v.trim() ? depthInput(v, length) : 0;
    if (c == null) return { problem: 'Type the centre as lengths, or =formula.' };
    offset.push(c);
  }
  return { radius, ...(tube != null ? { tube } : {}), offset };
}

/** `studio.addPartPrimitive`'s arguments, or what is wrong. */
export function roundAddArgs(partId: string, f: RoundForm, length: Length): { args: Record<string, unknown> } | { problem: string } {
  const r = read(f, length);
  if ('problem' in r) return r;
  const takes = f.mode === 'join' || f.mode === 'cut' || f.mode === 'intersect';
  return {
    args: {
      partId, shape: f.shape, radius: r.radius, ...(r.tube != null ? { tube: r.tube, axis: f.axis } : {}),
      ...(r.offset.some((c) => c !== 0) ? { offset: r.offset } : {}), mode: f.mode, ...(takes && f.of ? { of: f.of } : {}),
      ...(f.material.trim() ? { material: f.material.trim() } : {}),
    },
  };
}

/** `studio.updatePartBody`'s arguments for what changed; null when nothing did. */
export function roundUpdateArgs(partId: string, name: string, was: RoundForm, f: RoundForm, length: Length): { args: Record<string, unknown> } | { problem: string } | null {
  const r = read(f, length);
  if ('problem' in r) return r;
  const args: Record<string, unknown> = { partId, name };
  if (f.radius !== was.radius) args.radius = r.radius;
  if (f.shape === 'torus' && f.tube !== was.tube) args.tube = r.tube;
  if (f.shape === 'torus' && f.axis !== was.axis) args.axis = f.axis;
  if (f.x !== was.x || f.y !== was.y || f.z !== was.z) args.offset = r.offset;
  if (f.mode !== was.mode) args.mode = f.mode;
  if (f.of !== was.of) args.of = f.of || null;
  if (f.material !== was.material) args.material = f.material.trim() || null;
  return Object.keys(args).length > 2 ? { args } : null;
}
