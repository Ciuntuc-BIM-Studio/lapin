/**
 * The Parts editor's rules apart from React and the engine (docs/plan-parts-editor.md §3 and §4): what a solid tool's form sends
 * (`studio.addPartBody`, `studio.updatePartBody`), the browser's order (bodies with their sketch under each, then the steps), the
 * numbers of a part step edited in place, a sketch's offset along its plane's normal, a step routed to the edited part, the
 * size matrix, and the small decisions the tree's controls take. Tested in partsEditorModel.test.ts.
 */

import type { PartPlane, PartTree, TreeSketch, TreeStep } from './partTreeModel';
import { depthInput } from './partTreeModel';

// ---------------------------------------------------------------- solid tools

export type SolidOp = 'extrude' | 'revolve' | 'sweep' | 'loft';
export type BodyMode = 'new' | 'join' | 'cut';

/** The solid tools in Inventor's order, as the Parts editor offers them. */
export const SOLID_OPS: { op: SolidOp; label: string }[] = [
  { op: 'extrude', label: 'Extrude' }, { op: 'revolve', label: 'Revolve' }, { op: 'sweep', label: 'Sweep' }, { op: 'loft', label: 'Loft' },
];
export const BODY_MODES: { mode: BodyMode; label: string }[] = [{ mode: 'new', label: 'New' }, { mode: 'join', label: 'Join' }, { mode: 'cut', label: 'Cut' }];

/** A body as `studio.partTree` lists it on its step (`body`). A depth or an angle is a number or a formula. */
export interface BodyInfo {
  name?: string; op?: SolidOp; mode?: BodyMode; of?: string; depth?: number | string; symmetric?: boolean; angle?: number | string; axis?: string;
  path?: { sketch: string; shape?: string }; profiles?: string[]; holes?: string | null; material?: string; when?: string;
}

/** What a solid tool's form holds, every number as the text typed (a value, or `=formula`). */
export interface BodyForm {
  op: SolidOp; sketchId: string; mode: BodyMode; of: string; depth: string; symmetric: boolean; angle: string; axis: string;
  pathSketch: string; pathShape: string; profiles: string[]; holes: boolean; material: string; name: string;
}

/** The sketches a part has of its own, the ones a body may be drawn from. */
export const ownSketches = (tree: PartTree | null | undefined): TreeSketch[] => (tree?.sketches ?? []).filter((s) => s.local);

/** A new form for a tool: the first sketch, a new body, holes automatic. */
export function blankBodyForm(op: SolidOp, sketches: readonly TreeSketch[]): BodyForm {
  return {
    op, sketchId: sketches[0]?.id ?? '', mode: 'new', of: '', depth: '', symmetric: false, angle: '360', axis: 'u',
    pathSketch: sketches.find((s) => s.id !== sketches[0]?.id)?.id ?? '', pathShape: '', profiles: [], holes: true, material: '', name: '',
  };
}

/** A number or formula as a field shows it: a number through `length` (or as it is, an angle), a formula with its `=`. */
export function cellOf(v: number | string | undefined, kind: 'length' | 'angle' | 'number', length: (m: number) => string): string {
  if (v == null) return '';
  if (typeof v === 'string') return `=${v}`;
  return kind === 'length' ? length(v) : String(Math.round(v * 1e6) / 1e6);
}

/** The form of an existing body, to edit it. */
export function formFromBody(b: BodyInfo, sketchId: string, length: (m: number) => string): BodyForm {
  return {
    op: b.op ?? 'extrude', sketchId, mode: b.mode ?? 'new', of: b.of ?? '', depth: cellOf(b.depth, 'length', length), symmetric: !!b.symmetric,
    angle: b.angle == null ? '360' : cellOf(b.angle, 'angle', length), axis: b.axis ?? 'u', pathSketch: b.path?.sketch ?? '', pathShape: b.path?.shape ?? '',
    profiles: b.profiles ?? [], holes: b.holes === 'auto', material: b.material ?? '', name: b.name ?? '',
  };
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

/** What stops a form from being sent, as a sentence (null when it can be). */
export function bodyProblem(f: BodyForm, sketches: readonly TreeSketch[], length: Length): string | null {
  if (!sketches.some((s) => s.id === f.sketchId)) return 'Draw a sketch first: a solid is made from one of the part\'s own sketches.';
  if (f.op === 'extrude' && depthInput(f.depth, length) == null) return 'Type the depth: a length, or =formula.';
  if (f.op === 'revolve' && f.angle.trim() && angleInput(f.angle) == null) return 'Type the angle in degrees, or =formula.';
  if (f.op === 'sweep' && (!f.pathSketch || f.pathSketch === f.sketchId)) return 'Pick the path: another sketch of the part.';
  if (f.op === 'loft' && !f.profiles.length) return 'Pick the sketches the loft goes through after the first.';
  return null;
}

/** The fields of a form that depend on its tool, read into the engine's names. Null for what the tool does not take. */
function toolFields(f: BodyForm, length: Length): Record<string, unknown> {
  switch (f.op) {
    case 'extrude': return { depth: depthInput(f.depth, length), symmetric: f.symmetric };
    case 'revolve': return { angle: angleInput(f.angle) ?? 360, axis: f.axis || 'u' };
    case 'sweep': return { path: { sketch: f.pathSketch, ...(f.pathShape ? { shape: f.pathShape } : {}) } };
    case 'loft': return { profiles: f.profiles };
  }
}

/** `studio.addPartBody`'s arguments for a form, or the sentence why not. */
export function addBodyArgs(partId: string, f: BodyForm, sketches: readonly TreeSketch[], length: Length): { args: Record<string, unknown> } | { problem: string } {
  const problem = bodyProblem(f, sketches, length);
  if (problem) return { problem };
  const fields = toolFields(f, length);
  if (f.op === 'extrude' && !fields.symmetric) delete fields.symmetric;
  return {
    args: {
      partId, sketchId: f.sketchId, op: f.op, mode: f.mode, ...(f.mode !== 'new' && f.of ? { of: f.of } : {}), ...fields,
      ...(f.holes ? { holes: 'auto' } : {}), ...(f.material.trim() ? { material: f.material.trim() } : {}), ...(f.name.trim() ? { name: f.name.trim() } : {}),
    },
  };
}

const same = (a: unknown, b: unknown): boolean => JSON.stringify(a ?? null) === JSON.stringify(b ?? null);

/** `studio.updatePartBody`'s arguments for what the form changed in a body (a cleared field is null), or null when nothing changed. */
export function updateBodyArgs(partId: string, original: BodyInfo, f: BodyForm, length: Length): { args: Record<string, unknown> } | { problem: string } | null {
  const name = original.name ?? '';
  const wanted: Record<string, unknown> = { mode: f.mode, of: f.mode !== 'new' && f.of ? f.of : null, holes: f.holes ? 'auto' : null, material: f.material.trim() || null, ...toolFields(f, length) };
  if (f.op === 'extrude' && wanted.depth == null) return { problem: 'Type the depth: a length, or =formula.' };
  if (f.op === 'revolve' && f.angle.trim() && angleInput(f.angle) == null) return { problem: 'Type the angle in degrees, or =formula.' };
  if (f.op === 'sweep' && !f.pathSketch) return { problem: 'Pick the path: another sketch of the part.' };
  if (f.op === 'loft' && !f.profiles.length) return { problem: 'Pick the sketches the loft goes through after the first.' };
  const had: Record<string, unknown> = {
    mode: original.mode ?? 'new', of: original.of ?? null, holes: original.holes ?? null, material: original.material ?? null,
    depth: original.depth ?? null, symmetric: !!original.symmetric, angle: original.angle ?? (f.op === 'revolve' ? 360 : null), axis: original.axis ?? 'u',
    path: original.path ?? null, profiles: original.profiles ?? [],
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
