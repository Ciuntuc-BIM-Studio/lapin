/**
 * The Parts editor's rules apart from React and the engine (docs/plan-parts-editor.md §3 and §4): what a solid tool's form sends
 * (`studio.addPartBody`, `studio.updatePartBody`), the browser's order (bodies with their sketch under each, then the steps), the
 * numbers of a part step edited in place, a sketch's offset along its plane's normal, a step routed to the edited part, the
 * size matrix, and the small decisions the tree's controls take. Tested in partsEditorModel.test.ts.
 */

import type { PartPlane, PartTree, TreeParam, TreeSketch, TreeStep } from './partTreeModel';
import { depthInput } from './partTreeModel';

// ---------------------------------------------------------------- solid tools

export type SolidOp = 'extrude' | 'revolve' | 'sweep' | 'loft';
/** `cutter` (decision 1233): a negative body the other parts of its assembly lose where it reaches them, drawn as a ghost. */
export type BodyMode = 'new' | 'join' | 'cut' | 'intersect' | 'cutter' | 'driving';

/** The solid tools in Inventor's order, as the Parts editor offers them. */
export const SOLID_OPS: { op: SolidOp; label: string }[] = [
  { op: 'extrude', label: 'Extrude' }, { op: 'revolve', label: 'Revolve' }, { op: 'sweep', label: 'Sweep' }, { op: 'loft', label: 'Loft' },
];
export const BODY_MODES: { mode: BodyMode; label: string }[] = [{ mode: 'new', label: 'New' }, { mode: 'join', label: 'Join' }, { mode: 'cut', label: 'Cut' }, { mode: 'intersect', label: 'Intersect' }, { mode: 'cutter', label: 'Cutter (cuts the assembly)' },
  // A reference volume the part is built round (decision 3180): its faces make panels, it is no body of the part.
  { mode: 'driving', label: 'Driving body (reference)' }];

/** Whether a body's mode names a body it works on (a join, a cut); a new body and a cutter name none. */
export const modeTakesBody = (mode: BodyMode): boolean => mode === 'join' || mode === 'cut' || mode === 'intersect';

/** A body as `studio.partTree` lists it on its step (`body`). A depth or an angle is a number or a formula. */
/** How a loft lines up its profiles (decision 4354): Auto, Corner to corner, By length. */
export type LoftMatch = 'auto' | 'index' | 'length';

export interface BodyInfo {
  name?: string; op?: SolidOp | 'subd' | 'panel' | 'sphere' | 'torus'; mode?: BodyMode; of?: string; depth?: number | string; symmetric?: boolean; angle?: number | string;
  /** A revolve's axis: u, v, a line of its sketch, or a point and a direction on the sketch written in the definition. */
  axis?: string | { at: Cell[]; dir: Cell[] };
  /** A loft's further profiles: sketches by id, or outlines written in the definition ({points, plane?, offset?}). */
  path?: PathInfo; profiles?: (string | InlineProfile)[]; holes?: string | null; material?: string; when?: string;
  /** A board's grain (a word, or [x, y, z] drawn) and part type (decision 1573). */
  grain?: string | number[]; partType?: string;
  taper?: Cell; twist?: Cell; scaleEnd?: Cell; rise?: Cell; turns?: Cell; smooth?: boolean;
  /** A loft's profiles lined up corner to corner as given (`index`), not by their length (decision 4352). */
  match?: 'auto' | 'index' | 'length';
  /** An extrusion's twist centre on its sketch ([u, v]) and its own count of stations (decision 4348). */
  twistAbout?: Cell[]; twistSteps?: Cell;
  /** A free-form body's (`op: 'subd'`) own fields. */
  thickness?: Cell; offset?: Cell[]; side?: string; levels?: number; stretch?: ({ by: string; from: number } | null)[];
  /** A round body's (`op: 'sphere' | 'torus'`) radius and a torus' tube radius. */
  radius?: Cell; tube?: Cell;
}
type Cell = number | string;
/** An outline a loft goes through, written in the definition rather than drawn in a sketch. */
export interface InlineProfile { points: Cell[][]; plane?: string; offset?: Cell[] }
/** A sweep's path: a sketch (carried on through `more`), or points in space (corners rounded by `radius`, or one `smooth` curve). */
export interface PathInfo { sketch?: string; shape?: string; more?: string[]; points?: Cell[][]; radius?: Cell; smooth?: boolean }

/** What a solid tool's form holds, every number as the text typed (a value, or `=formula`). */
export interface BodyForm {
  op: SolidOp; sketchId: string; mode: BodyMode; of: string; depth: string; symmetric: boolean; angle: string; axis: string;
  pathSketch: string; pathShape: string; profiles: string[]; holes: boolean; material: string; name: string;
  /** The special shapes: taper and twist in degrees, the sweep's end size (a factor), rise and turns, a smooth loft; every number a value or `=formula`, empty for none. */
  taper: string; twist: string; scaleEnd: string; rise: string; turns: string; smooth: boolean;
  /**
   * How a loft's profiles are lined up (decisions 4352, 4354): `auto` (the default, nothing sent) corner to corner when every
   * profile has as many corners, else by length; `index` corner i to corner i as drawn; `length` at the same share of each outline.
   */
  match?: LoftMatch;
  /** An extrusion's twist centre (u, v lengths on its sketch, both empty: the outline's middle) and its stations (empty: by the chord rule). */
  aboutU?: string; aboutV?: string; twistSteps?: string;
  /** A sweep's path: a sketch (and the sketches it goes on through), or rows of x, y, z in the part's space. */
  pathKind: 'sketch' | 'points'; pathMore: string[]; points: string[][]; radius: string; pathSmooth: boolean;
  /** A board's grain ('' none: along the longest side; 'direction': a drawn one, kept as it is) and part type (decision 1573). */
  grain?: string; partType?: string;
  /** What the form does not edit and keeps as the definition has it: an axis written as a point and a direction ('' in `axis`), a loft's inline profiles. */
  keptAxis?: { at: Cell[]; dir: Cell[] }; keptProfiles?: (string | InlineProfile)[];
}

/** The sketches a part has of its own, the ones a body may be drawn from. */
export const ownSketches = (tree: PartTree | null | undefined): TreeSketch[] => (tree?.sketches ?? []).filter((s) => s.local);

/** A new form for a tool: the first sketch, a new body, holes automatic. */
export function blankBodyForm(op: SolidOp, sketches: readonly TreeSketch[]): BodyForm {
  return {
    op, sketchId: sketches[0]?.id ?? '', mode: 'new', of: '', depth: '', symmetric: false, angle: '360', axis: 'u',
    pathSketch: sketches.find((s) => s.id !== sketches[0]?.id)?.id ?? '', pathShape: '', profiles: [], holes: true, material: '', name: '',
    taper: '', twist: '', scaleEnd: '', rise: '', turns: '', smooth: false, pathKind: 'sketch', pathMore: [], points: [], radius: '', pathSmooth: false,
  };
}

/** The points a sweep's path starts with when "Points in space" is picked: up from the origin. */
export const NEW_PATH_POINTS: string[][] = [['0', '0', '0'], ['0', '0', '1 m']];

/** A number or formula as a field shows it: a number through `length` (or as it is, an angle), a formula with its `=`. */
export function cellOf(v: number | string | undefined, kind: 'length' | 'angle' | 'number', length: (m: number) => string): string {
  if (v == null) return '';
  if (typeof v === 'string') return `=${v}`;
  return kind === 'length' ? length(v) : String(Math.round(v * 1e6) / 1e6);
}

/** The form of an existing body, to edit it. */
export function formFromBody(b: BodyInfo, sketchId: string, length: (m: number) => string): BodyForm {
  return {
    op: b.op === 'subd' || b.op === 'panel' || b.op === 'sphere' || b.op === 'torus' ? 'extrude' : b.op ?? 'extrude', sketchId, mode: b.mode ?? 'new', of: b.of ?? '', depth: cellOf(b.depth, 'length', length), symmetric: !!b.symmetric,
    angle: b.angle == null ? '360' : cellOf(b.angle, 'angle', length), axis: typeof b.axis === 'object' ? '' : b.axis ?? 'u', pathSketch: b.path?.sketch ?? '', pathShape: b.path?.shape ?? '',
    profiles: (b.profiles ?? []).filter((p): p is string => typeof p === 'string'), holes: b.holes === 'auto', material: b.material ?? '', name: b.name ?? '',
    taper: cellOf(b.taper, 'angle', length), twist: cellOf(b.twist, 'angle', length), scaleEnd: cellOf(b.scaleEnd, 'number', length),
    aboutU: cellOf(b.twistAbout?.[0], 'length', length), aboutV: cellOf(b.twistAbout?.[1], 'length', length), twistSteps: cellOf(b.twistSteps, 'number', length),
    rise: cellOf(b.rise, 'length', length), turns: cellOf(b.turns, 'number', length), smooth: !!b.smooth, match: b.match === 'index' || b.match === 'length' ? b.match : 'auto',
    pathKind: b.path?.points ? 'points' : 'sketch', pathMore: b.path?.more ?? [], points: (b.path?.points ?? []).map((r) => [0, 1, 2].map((i) => cellOf(r[i], 'length', length))),
    radius: cellOf(b.path?.radius, 'length', length), pathSmooth: !!b.path?.smooth,
    grain: Array.isArray(b.grain) ? 'direction' : b.grain ?? '', partType: b.partType ?? '',
    ...(typeof b.axis === 'object' ? { keptAxis: b.axis } : {}),
    ...(b.profiles?.some((p) => typeof p !== 'string') ? { keptProfiles: b.profiles } : {}),
  };
}

/** Whether the fields kept folded under "More" hold something (then they open by themselves). */
export function moreHolds(f: BodyForm): boolean {
  if (f.op === 'extrude') return !!(f.taper.trim() || f.twist.trim() || f.scaleEnd.trim() || f.aboutU?.trim() || f.aboutV?.trim() || f.twistSteps?.trim());
  if (f.op === 'sweep') return !!(f.twist.trim() || f.scaleEnd.trim() || f.rise.trim() || f.turns.trim());
  return false;
}

/** An angle typed: `=formula`, or degrees (a comma is a decimal point). Null when empty or not a number. */
export function angleInput(text: string): number | string | null {
  const t = text.trim();
  if (!t) return null;
  if (t.startsWith('=')) return t.slice(1).trim() || null;
  const n = Number(t.replace(/\s*°$/, '').replace(',', '.'));
  return Number.isFinite(n) ? n : null;
}

/** The axis choices of a revolve: the sketch's own two axes, then each line drawn in it (by its id). */
export function axisChoices(sketch: TreeSketch | undefined): { value: string; label: string; plain: boolean }[] {
  const lines = (sketch?.shapes ?? []).filter((s) => s.type === 'line' && typeof s.id === 'string').map((s) => String(s.id));
  return [{ value: 'u', label: 'Horizontal axis of the sketch', plain: false }, { value: 'v', label: 'Vertical axis of the sketch', plain: false }, ...lines.map((id) => ({ value: id, label: id, plain: true }))];
}

/** The shapes a path or a sketch holds, by id. */
export const shapeIds = (sketch: TreeSketch | undefined): string[] => (sketch?.shapes ?? []).map((s) => (typeof s.id === 'string' ? s.id : '')).filter(Boolean);

type Length = (t: string) => number | null;

/** A plain number typed (a factor, a count): `=formula`, or a number with a comma allowed. Null when empty or not a number. */
export function plainInput(text: string): number | string | null {
  const t = text.trim();
  if (!t) return null;
  if (t.startsWith('=')) return t.slice(1).trim() || null;
  const n = Number(t.replace(',', '.'));
  return Number.isFinite(n) ? n : null;
}

/** A path point's cell: a length or `=formula` (or a bare formula). */
const cellInput = (text: string, length: Length): number | string | null => depthInput(text, length);

/** The path of a sweep as the form holds it. */
export function pathOf(f: BodyForm, length: Length): PathInfo {
  if (f.pathKind === 'points') {
    return { points: f.points.map((r) => r.map((c) => cellInput(c, length) ?? 0)), ...(f.pathSmooth ? { smooth: true } : f.radius.trim() ? { radius: cellInput(f.radius, length) ?? 0 } : {}) };
  }
  return { sketch: f.pathSketch, ...(f.pathShape ? { shape: f.pathShape } : {}), ...(f.pathMore.length ? { more: f.pathMore } : {}) };
}

/** A path as stored, with its keys in the order `pathOf` writes them (to compare). */
const canonPath = (p: PathInfo | undefined): PathInfo | null => (p ? (p.points ? { points: p.points, ...(p.smooth ? { smooth: true } : p.radius != null ? { radius: p.radius } : {}) } : { sketch: p.sketch, ...(p.shape ? { shape: p.shape } : {}), ...(p.more?.length ? { more: p.more } : {}) }) : null);

/** What stops a path in space (null when it can be). */
function pointsProblem(f: BodyForm, length: Length): string | null {
  if (f.points.length < 2) return 'A path in space needs two points at least.';
  if (f.points.some((r) => r.some((c) => cellInput(c, length) == null))) return 'Give every point its X, Y and Z: a length, or =formula.';
  if (!f.pathSmooth && f.radius.trim() && cellInput(f.radius, length) == null) return 'Type the corner radius as a length, or =formula.';
  return null;
}

/** What an angle, a factor or a length typed in a "More" field needs, as a sentence (null when it is fine or empty). */
function moreProblem(f: BodyForm, length: Length): string | null {
  const bad = (text: string, read: (t: string) => unknown) => !!text.trim() && read(text) == null;
  if ((f.op === 'extrude' || f.op === 'sweep') && (bad(f.taper, angleInput) || bad(f.twist, angleInput))) return 'Type the taper and the twist in degrees, or =formula.';
  if (f.op === 'sweep' && (bad(f.scaleEnd, plainInput) || bad(f.turns, plainInput))) return 'Type the size at the end and the turns as numbers, or =formula.';
  if (f.op === 'extrude' && (bad(f.scaleEnd, plainInput) || bad(f.twistSteps ?? '', plainInput))) return 'Type the size at the end and the twist\'s steps as numbers, or =formula.';
  if (f.op === 'extrude' && (bad(f.aboutU ?? '', (t) => depthInput(t, length)) || bad(f.aboutV ?? '', (t) => depthInput(t, length)) || !(f.aboutU ?? '').trim() !== !(f.aboutV ?? '').trim()))
    return 'Type the point the section turns about as two lengths (u and v), or leave both empty for its middle.';
  if (f.op === 'sweep' && bad(f.rise, (t) => depthInput(t, length))) return 'Type the rise as a length, or =formula.';
  return null;
}

/** What stops a form from being sent, as a sentence (null when it can be). */
export function bodyProblem(f: BodyForm, sketches: readonly TreeSketch[], length: Length): string | null {
  if (!sketches.some((s) => s.id === f.sketchId)) return 'Draw a sketch first: a solid is made from one of the part\'s own sketches.';
  if (f.op === 'extrude' && depthInput(f.depth, length) == null) return 'Type the depth: a length, or =formula.';
  if (f.op === 'revolve' && f.angle.trim() && angleInput(f.angle) == null) return 'Type the angle in degrees, or =formula.';
  if (f.op === 'sweep' && f.pathKind === 'points') { const p = pointsProblem(f, length); if (p) return p; }
  else if (f.op === 'sweep' && (!f.pathSketch || f.pathSketch === f.sketchId)) return 'Pick the path: another sketch of the part.';
  if (f.op === 'loft' && !profilesOf(f).length) return 'Pick the sketches the loft goes through after the first.';
  return moreProblem(f, length);
}

const same = (a: unknown, b: unknown): boolean => JSON.stringify(a ?? null) === JSON.stringify(b ?? null);

/** A loft's profiles as sent: the sketches ticked, and the inline ones the definition has kept where they were (at the end when the ticks changed). */
export function profilesOf(f: BodyForm): (string | InlineProfile)[] {
  const kept = f.keptProfiles;
  if (!kept) return f.profiles;
  const ids = kept.filter((p): p is string => typeof p === 'string');
  if (same(ids, f.profiles)) return kept;
  return [...f.profiles, ...kept.filter((p) => typeof p !== 'string')];
}

/** The fields of a form that depend on its tool, read into the engine's names. Null for what the tool does not take. */
function toolFields(f: BodyForm, length: Length): Record<string, unknown> {
  switch (f.op) {
    case 'extrude': {
      const [u, v] = [depthInput(f.aboutU ?? '', length), depthInput(f.aboutV ?? '', length)];
      return {
        depth: depthInput(f.depth, length), symmetric: f.symmetric, taper: angleInput(f.taper), twist: angleInput(f.twist), scaleEnd: plainInput(f.scaleEnd),
        twistAbout: u != null && v != null ? [u, v] : null, twistSteps: plainInput(f.twistSteps ?? ''),
      };
    }
    case 'revolve': return { angle: angleInput(f.angle) ?? 360, axis: f.axis || f.keptAxis || 'u' };
    case 'sweep': return { path: pathOf(f, length), twist: angleInput(f.twist), scaleEnd: plainInput(f.scaleEnd), rise: depthInput(f.rise, length), turns: plainInput(f.turns) };
    case 'loft': return { profiles: profilesOf(f), smooth: f.smooth || null, match: f.match === 'index' || f.match === 'length' ? f.match : null };
  }
}

/** The numbers a body may leave out: sent only when given, and cleared with null on an existing body. */
const OPTIONAL = ['taper', 'twist', 'scaleEnd', 'twistAbout', 'twistSteps', 'rise', 'turns', 'smooth', 'match'];

/** `studio.addPartBody`'s arguments for a form, or the sentence why not. */
export function addBodyArgs(partId: string, f: BodyForm, sketches: readonly TreeSketch[], length: Length): { args: Record<string, unknown> } | { problem: string } {
  const problem = bodyProblem(f, sketches, length);
  if (problem) return { problem };
  const fields = toolFields(f, length);
  if (f.op === 'extrude' && !fields.symmetric) delete fields.symmetric;
  for (const k of OPTIONAL) if (fields[k] == null) delete fields[k];
  return {
    args: {
      partId, sketchId: f.sketchId, op: f.op, mode: f.mode, ...(modeTakesBody(f.mode) && f.of ? { of: f.of } : {}), ...fields,
      ...(f.holes ? { holes: 'auto' } : {}), ...(f.material.trim() ? { material: f.material.trim() } : {}), ...(f.name.trim() ? { name: f.name.trim() } : {}),
      ...(f.grain && f.grain !== 'direction' ? { grain: f.grain } : {}), ...(f.partType?.trim() ? { partType: f.partType.trim() } : {}),
    },
  };
}

/** `studio.updatePartBody`'s arguments for what the form changed in a body (a cleared field is null), or null when nothing changed. */
export function updateBodyArgs(partId: string, original: BodyInfo, f: BodyForm, length: Length): { args: Record<string, unknown> } | { problem: string } | null {
  const name = original.name ?? '';
  const wanted: Record<string, unknown> = {
    mode: f.mode, of: modeTakesBody(f.mode) && f.of ? f.of : null, holes: f.holes ? 'auto' : null, material: f.material.trim() || null, ...toolFields(f, length),
    grain: f.grain === 'direction' ? original.grain ?? null : f.grain || null, partType: f.partType?.trim() || null,
  };
  if (f.op === 'extrude' && wanted.depth == null) return { problem: 'Type the depth: a length, or =formula.' };
  if (f.op === 'revolve' && f.angle.trim() && angleInput(f.angle) == null) return { problem: 'Type the angle in degrees, or =formula.' };
  if (f.op === 'sweep' && f.pathKind === 'sketch' && !f.pathSketch) return { problem: 'Pick the path: another sketch of the part.' };
  if (f.op === 'loft' && !profilesOf(f).length) return { problem: 'Pick the sketches the loft goes through after the first.' };
  const other = (f.op === 'sweep' && f.pathKind === 'points' ? pointsProblem(f, length) : null) ?? moreProblem(f, length);
  if (other) return { problem: other };
  const had: Record<string, unknown> = {
    mode: original.mode ?? 'new', of: original.of ?? null, holes: original.holes ?? null, material: original.material ?? null,
    grain: original.grain ?? null, partType: original.partType ?? null,
    depth: original.depth ?? null, symmetric: !!original.symmetric, angle: original.angle ?? (f.op === 'revolve' ? 360 : null), axis: original.axis ?? 'u',
    path: canonPath(original.path), profiles: original.profiles ?? [],
    taper: original.taper ?? null, twist: original.twist ?? null, scaleEnd: original.scaleEnd ?? null, rise: original.rise ?? null, turns: original.turns ?? null, smooth: original.smooth ? true : null,
    match: original.match === 'index' || original.match === 'length' ? original.match : null,
    twistAbout: original.twistAbout ?? null, twistSteps: original.twistSteps ?? null,
  };
  const changes: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(wanted)) if (!same(v, had[k])) changes[k] = v;
  const rename = f.name.trim() && f.name.trim() !== name ? { newName: f.name.trim() } : {};
  if (!Object.keys(changes).length && !Object.keys(rename).length) return null;
  return { args: { partId, name, ...changes, ...rename } };
}

// ---------------------------------------------------------------- the browser

export interface BodyEntry { step: TreeStep; sketch: TreeSketch | null; body: BodyInfo | null }

/** Bodies, in order, each with the sketch it is drawn from; the sketches no body uses; the steps that are not bodies. */
export function browserOf(tree: PartTree): { bodies: BodyEntry[]; loose: TreeSketch[]; steps: TreeStep[] } {
  const used = new Set<string>();
  const bodies: BodyEntry[] = [];
  const steps: TreeStep[] = [];
  for (const step of tree.steps) {
    const sketch = step.sketch ? tree.sketches.find((s) => s.id === step.sketch) ?? null : null;
    const body = step.body ?? null;
    if (sketch || body) { bodies.push({ step, sketch, body }); if (sketch) used.add(sketch.id); } else steps.push(step);
  }
  const loose = tree.sketches.filter((s) => !used.has(s.id));
  return { bodies, loose, steps };
}

/** Whether a sketch may be removed: not while a body is drawn from it (the engine refuses). */
export const sketchRemovable = (s: Pick<TreeSketch, 'bodies'>): boolean => !(s.bodies?.length);

/** Rename field: Esc leaves the name as it was, Enter or leaving the field keeps a changed, non-empty one. */
export function renameDecision(original: string, typed: string, key: 'Enter' | 'Escape' | 'blur'): 'cancel' | 'commit' {
  if (key === 'Escape') return 'cancel';
  const t = typed.trim();
  return t && t !== original ? 'commit' : 'cancel';
}

/**
 * The part's own sketch a formula body's row opened, once Constrain part made them: the sketch carrying the same body, else the one
 * of its name, else the one in the same place among the new ones, else the first.
 */
export function sketchAfterConstrain(before: readonly TreeSketch[], clickedId: string, after: readonly TreeSketch[]): TreeSketch | null {
  const own = after.filter((s) => s.local && s.frame);
  if (!own.length) return null;
  const clicked = before.find((s) => s.id === clickedId);
  const byId = own.find((s) => s.id === clickedId);
  if (byId) return byId;
  const bodies = clicked?.bodies ?? [];
  const byBody = bodies.length ? own.find((s) => (s.bodies ?? []).some((b) => bodies.includes(b))) : undefined;
  if (byBody) return byBody;
  const byName = clicked?.name ? own.find((s) => s.name === clicked.name) : undefined;
  if (byName) return byName;
  const fresh = own.filter((s) => !before.some((b) => b.local && b.id === s.id));
  const index = before.filter((s) => !s.local).findIndex((s) => s.id === clickedId);
  return (index >= 0 ? fresh[index] : undefined) ?? fresh[0] ?? own[0] ?? null;
}

/** The z of the origin planes: the placed part's own height above its storey (`z`, relative), the storey's elevation added; the box's bottom when it has none. */
export function partOriginZ(at: readonly number[] | null, z: unknown, storeyElevation: number, boxMinZ: number | null): number {
  if (at && at.length > 2 && Number.isFinite(at[2])) return at[2]!;
  if (typeof z === 'number' && Number.isFinite(z)) return storeyElevation + z;
  return boxMinZ ?? storeyElevation;
}

// ---------------------------------------------------------------- a sketch's offset

/** The axis a plane's normal runs along, as an index of an offset [x, y, z]. */
export const NORMAL_AXIS: Record<PartPlane, 0 | 1 | 2> = { xy: 2, xz: 1, yz: 0 };

export type OffsetCell = number | string;

/** A plane's offset, along its normal, as it stands in the offset the sketch has (a number or a formula; empty is none). */
export function normalOffset(plane: string, offset: readonly OffsetCell[] | undefined): OffsetCell | null {
  const axis = NORMAL_AXIS[plane as PartPlane];
  if (axis == null || !offset) return null;
  const v = offset[axis];
  return v == null || v === 0 ? null : v;
}

/** The `offset` for a plane and a typed height or distance (value or `=formula`); the other two components kept. Null clears; 'bad' for text that is neither. */
export function offsetArg(plane: string, text: string, current: readonly OffsetCell[] | undefined, length: Length): OffsetCell[] | null | 'bad' {
  const axis = NORMAL_AXIS[plane as PartPlane];
  if (axis == null) return 'bad';
  const v = depthInput(text, length);
  const base: OffsetCell[] = [current?.[0] ?? 0, current?.[1] ?? 0, current?.[2] ?? 0];
  if (v == null) {
    base[axis] = 0;
    return base.every((c) => c === 0) ? null : base;
  }
  base[axis] = v;
  return base;
}

// ---------------------------------------------------------------- steps

/** A step's number a user can edit in place. */
export interface StepField { key: string; index?: number; label: string; kind: 'length' | 'angle' | 'number'; value: number | string }

/** The numbers of a stored part step (`data`), by what each op takes. */
export function stepFields(data: Record<string, unknown> | undefined): StepField[] {
  if (!data) return [];
  const out: StepField[] = [];
  const num = (key: string, label: string, kind: StepField['kind']) => { const v = data[key]; if (typeof v === 'number' || typeof v === 'string') out.push({ key, label, kind, value: v }); };
  const vec = (key: string, label: string) => {
    const v = data[key];
    if (Array.isArray(v)) ['x', 'y', 'z'].forEach((axis, i) => { const c = v[i]; if (typeof c === 'number' || typeof c === 'string') out.push({ key, index: i, label: `${label} ${axis}`, kind: 'length', value: c }); });
  };
  switch (data.op) {
    case 'pushPull': case 'chamfer': num('distance', 'Distance', 'length'); break;
    case 'fillet': num('radius', 'Radius', 'length'); break;
    case 'shell': num('thickness', 'Thickness', 'length'); break;
    case 'rotate': num('angle', 'Angle', 'angle'); break;
    case 'array': num('count', 'Copies', 'number'); if (data.kind === 'polar') num('angle', 'Angle', 'angle'); else vec('step', 'Step'); break;
    case 'move': vec('by', 'Move'); break;
  }
  return out;
}

/** What a step's number typed means: `=formula` as a string, else a number (a length through `length`). Null when it is neither. */
export function fieldInput(text: string, kind: StepField['kind'], length: Length): number | string | null {
  const t = text.trim();
  if (!t) return null;
  if (t.startsWith('=')) return t.slice(1).trim() || null;
  if (kind === 'length') return length(t);
  const n = Number(t.replace(/\s*°$/, '').replace(',', '.'));
  return Number.isFinite(n) ? n : null;
}

/** The `set` of `studio.updatePartStep` for one number changed (a vector's whole array, the other components kept). */
export function stepSet(data: Record<string, unknown>, field: StepField, value: number | string): Record<string, unknown> {
  if (field.index == null) return { [field.key]: value };
  const current = Array.isArray(data[field.key]) ? [...(data[field.key] as (number | string)[])] : [0, 0, 0];
  current[field.index] = value;
  return { [field.key]: current };
}

/** The part's own steps (`partFeature`) in order, with how each may move; the object's own (`feature`) kept apart. */
export interface PartStepRow {
  index: number; label: string; suppressed: boolean; when: string | null;
  partFeature: number | null; feature: number | null; origin: 'part' | 'object' | 'base';
  fields: StepField[]; canUp: boolean; canDown: boolean;
}

export function partStepRows(steps: readonly TreeStep[]): PartStepRow[] {
  const part = steps.filter((s) => s.partFeature != null).map((s) => s.partFeature!);
  const feat = steps.filter((s) => s.partFeature == null && s.feature != null).map((s) => s.feature!);
  const range = (list: number[]) => [Math.min(...list), Math.max(...list)];
  const [pFirst, pLast] = part.length ? range(part) : [0, 0];
  const [fFirst, fLast] = feat.length ? range(feat) : [0, 0];
  return steps.map((s) => {
    const pf = s.partFeature ?? null, f = pf == null ? s.feature ?? null : null;
    return {
      index: s.index, label: s.label, suppressed: !!s.suppressed, when: s.when == null || s.when === '' ? null : String(s.when),
      partFeature: pf, feature: f, origin: pf != null ? 'part' : f != null ? 'object' : 'base',
      fields: pf != null ? stepFields(s.data) : [],
      canUp: pf != null ? pf > pFirst : f != null && f > fFirst, canDown: pf != null ? pf < pLast : f != null && f < fLast,
    };
  });
}

// ---------------------------------------------------------------- steps done while a part is edited

/** The command a 3D tool's step goes by: the edited placed part's own step while a part is edited, else the object's. */
export function stepCall(editedPart: string | null, args: { id?: string; ids?: string[]; feature: Record<string, unknown> }): { command: string; args: Record<string, unknown> } {
  if (editedPart) return { command: 'studio.addPartStep', args: { partId: editedPart, feature: args.feature } };
  const { feature, ...target } = args;
  return { command: 'studio.addFeature', args: { ...target, feature } };
}

/** A push/pull as the part's step: the face's point put on its plane, the normal, the distance. */
export function pushPullFeature(pick: { point: number[]; normal: number[] }, planePoint: { x: number; y: number; z: number }, distance: number): Record<string, unknown> {
  const n = pick.normal;
  const d = (pick.point[0]! - planePoint.x) * n[0]! + (pick.point[1]! - planePoint.y) * n[1]! + (pick.point[2]! - planePoint.z) * n[2]!;
  return { op: 'pushPull', point: [pick.point[0]! - n[0]! * d, pick.point[1]! - n[1]! * d, pick.point[2]! - n[2]! * d], normal: n, distance };
}

// ---------------------------------------------------------------- sizes

export interface SizeDto { name: string; values: Record<string, number | string> }

/** A free size name: Size 1, Size 2… */
export function freeSizeName(sizes: readonly SizeDto[], base = 'Size'): string {
  const taken = new Set(sizes.map((s) => s.name));
  for (let i = 1; ; i++) if (!taken.has(`${base} ${i}`)) return `${base} ${i}`;
}

/** The matrix of sizes: a row for each instance parameter that is not a formula, a column for each size, the cell holding what the size sets (or null). */
export function sizeMatrix(tree: Pick<PartTree, 'params'> & { sizes?: SizeDto[] }): { key: string; label: string; kind: string; cells: (number | string | null)[] }[] {
  const sizes = tree.sizes ?? [];
  return tree.params.filter((p) => p.instance && !p.derived && !p.formula && p.kind !== 'text').map((p) => ({
    key: p.key, label: p.label, kind: p.kind, cells: sizes.map((s) => (p.key in s.values ? s.values[p.key]! : null)),
  }));
}

/** The `values` of `studio.updatePartSize` for a cell typed: a number, or null (empty) to go back to the default. */
export function sizeValue(text: string, kind: string, length: Length): number | null | 'bad' {
  const t = text.trim();
  if (!t) return null;
  if (kind === 'bool') return /^(1|yes|true|da)$/i.test(t) ? 1 : /^(0|no|false|nu)$/i.test(t) ? 0 : 'bad';
  if (kind === 'length') { const v = length(t); return v == null || !Number.isFinite(v) ? 'bad' : v; }
  const n = Number(t.replace(',', '.'));
  return Number.isFinite(n) ? (kind === 'integer' ? Math.round(n) : n) : 'bad';
}

// ---------------------------------------------------------------- free-form bodies

export type FreeStart = 'box' | 'cylinder' | 'plane' | 'solid';
export const FREE_STARTS: { start: FreeStart; label: string }[] = [
  { start: 'box', label: 'Box' }, { start: 'cylinder', label: 'Cylinder' }, { start: 'plane', label: 'Plane' }, { start: 'solid', label: 'A solid of the model' },
];

/** What the Free form tool's form holds: sizes as typed (a value or `=formula`, empty for the shape's own). */
export interface FreeForm {
  start: FreeStart; sourceId: string; width: string; depth: string; height: string; thickness: string; mode: BodyMode; of: string; name: string; material: string;
}

/** The parameter a size follows by default: W, D and H, when the part has one of that name and of a length. */
export function sizeParam(params: readonly Pick<TreeParam, 'key' | 'kind'>[], key: 'W' | 'D' | 'H'): string {
  return params.some((p) => p.key === key && p.kind === 'length') ? `=${key}` : '';
}

/** The sizes a start takes: a plane has no height; a solid of the model keeps its own size. */
export function freeSizes(start: FreeStart, params: readonly Pick<TreeParam, 'key' | 'kind'>[]): Pick<FreeForm, 'width' | 'depth' | 'height'> {
  if (start === 'solid') return { width: '', depth: '', height: '' };
  return { width: sizeParam(params, 'W'), depth: sizeParam(params, 'D'), height: start === 'plane' ? '' : sizeParam(params, 'H') };
}

export function blankFreeForm(params: readonly Pick<TreeParam, 'key' | 'kind'>[], solids: readonly { id: string }[]): FreeForm {
  return { start: 'box', sourceId: solids[0]?.id ?? '', ...freeSizes('box', params), thickness: '', mode: 'new', of: '', name: '', material: '' };
}

/** `studio.addPartSubD`'s arguments, or the sentence why not. A size left empty is the shape's own (half a metre; a solid's, its own). */
export function freeArgs(partId: string, f: FreeForm, length: Length): { args: Record<string, unknown> } | { problem: string } {
  if (f.start === 'solid' && !f.sourceId) return { problem: 'Choose a free-form (SubD) solid of the model to start from.' };
  const sizes: Record<string, unknown> = {};
  for (const [key, text] of [['width', f.width], ['depth', f.depth], ['height', f.height]] as const) {
    if (f.start === 'plane' && key === 'height') continue;
    if (text.trim() && depthInput(text, length) == null) return { problem: 'Type the sizes as lengths, or =formula.' };
    const v = depthInput(text, length);
    if (v != null) sizes[key] = v;
  }
  const thickness = f.start === 'plane' && f.thickness.trim() ? depthInput(f.thickness, length) : null;
  return {
    args: {
      partId, ...(f.start === 'solid' ? { sourceId: f.sourceId } : { shape: f.start }), ...sizes, ...(thickness != null ? { thickness } : {}),
      mode: f.mode, ...(f.mode !== 'new' && f.of ? { of: f.of } : {}), ...(f.material.trim() ? { material: f.material.trim() } : {}), ...(f.name.trim() ? { name: f.name.trim() } : {}),
    },
  };
}

/** A free-form body's step as the browser lists it: no sketch, `op: 'subd'`. */
export const isFreeBody = (b: BodyInfo | null | undefined): boolean => b?.op === 'subd';

/** The names of a part's free-form bodies, in order. */
export const freeBodies = (tree: PartTree | null | undefined): string[] => (tree?.steps ?? []).filter((s) => isFreeBody(s.body)).map((s) => s.body?.name ?? s.label);

/** Whether the part is only free-form bodies (a double click then shapes the cage rather than opening a sketch). */
export function allFree(tree: PartTree | null | undefined): boolean {
  const bodies = (tree?.steps ?? []).filter((s) => s.body);
  return bodies.length > 0 && bodies.every((s) => isFreeBody(s.body));
}

/** A free-form body's own fields, as typed. */
export interface FreeEdit { name: string; mode: BodyMode; of: string; material: string; thickness: string; offset: string[] }

export function freeEditOf(b: BodyInfo, name: string, length: (m: number) => string): FreeEdit {
  return {
    name, mode: b.mode ?? 'new', of: b.of ?? '', material: b.material ?? '', thickness: cellOf(b.thickness, 'length', length),
    offset: [0, 1, 2].map((i) => cellOf(b.offset?.[i], 'length', length)),
  };
}

/** `studio.updatePartBody` for what a free-form body's form changed (a cleared field null), or null when nothing did. */
export function freeUpdateArgs(partId: string, original: BodyInfo, was: FreeEdit, f: FreeEdit, length: Length): { args: Record<string, unknown> } | { problem: string } | null {
  const changes: Record<string, unknown> = {};
  if (f.mode !== was.mode || (f.mode !== 'new' ? f.of : '') !== (was.mode !== 'new' ? was.of : '')) { changes.mode = f.mode; changes.of = f.mode !== 'new' && f.of ? f.of : null; }
  if (f.material.trim() !== was.material.trim()) changes.material = f.material.trim() || null;
  if (f.thickness.trim() !== was.thickness.trim()) changes.thickness = f.thickness.trim() ? depthInput(f.thickness, length) : null;
  if (f.offset.some((c, i) => c.trim() !== was.offset[i]!.trim())) {
    if (f.offset.some((c) => c.trim() && depthInput(c, length) == null)) return { problem: 'Type the offset as lengths, or =formula.' };
    changes.offset = f.offset.every((c) => !c.trim()) ? null : f.offset.map((c) => depthInput(c, length) ?? 0);
  }
  const rename = f.name.trim() && f.name.trim() !== was.name ? { newName: f.name.trim() } : {};
  if (!Object.keys(changes).length && !Object.keys(rename).length) return null;
  return { args: { partId, name: original.name ?? was.name, ...changes, ...rename } };
}

/** What a free-form body's size field shows: the formula it follows (`=W`), else its size now. */
export function freeSizeText(size: readonly number[] | null | undefined, stretch: readonly ({ by: string } | null)[] | null | undefined, axis: number, length: (m: number) => string): string {
  const by = stretch?.[axis]?.by;
  if (by) return `=${by}`;
  const v = size?.[axis];
  return v == null ? '' : length(v);
}

/** `studio.partSubDSize` for the sizes changed (a value is its size now, a formula its size for good; emptied after a formula: null lets go of it), or null. */
export function freeSizeArgs(id: string, body: string, was: readonly string[], typed: readonly string[], length: Length): { args: Record<string, unknown> } | { problem: string } | null {
  const args: Record<string, unknown> = { id, body };
  ['width', 'depth', 'height'].forEach((key, i) => {
    const text = typed[i]!.trim();
    if (text === was[i]!.trim()) return;
    if (!text) { if (was[i]!.trim().startsWith('=')) args[key] = null; return; }
    const v = depthInput(text, length);
    if (v != null) args[key] = v;
  });
  if (Object.keys(args).length === 2) return null;
  if (['width', 'depth', 'height'].some((k) => typeof args[k] === 'number' && !(args[k] as number > 0))) return { problem: 'A size is more than 0.' };
  return { args };
}
