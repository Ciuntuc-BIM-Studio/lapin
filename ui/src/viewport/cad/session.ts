/**
 * The CAD command line (the old Lapin's drafting session): a command is a
 * chain of steps, each asking for a point, a picked shape, a selection, a
 * value or a text, with keywords. Clicks in a 2D view and typed input feed the
 * running step; Enter or Space ends it (or repeats the last command), Escape
 * cancels. Each finished edit is one engine command, so one undo step.
 */

import { drawFillArgs, type DrawFill } from './drawFill';
import type { ComponentType } from 'react';
import type { DrawMethods } from '../../platform/drawMethods';
import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import { notify, select, useUi } from '../../app/store';
import { execute, query, undo, useSession } from '../../engine/session';
import { beginMove3d } from '../moveIn3d';
import { GIZMO_PROMPT } from '../gizmoModel';
import { movable, setFilter as setSubFilter, subMoveHook, useSubPick } from '../subPick';
import { sketchPlaneOpen } from '../sketch/sketch3d';
import { deleteElements } from '../../engine/dependents';
import { ucsOf, useLocation } from '../../app/location';
import { directionFrom, directionOf, normalizeTurn, rotatedShape, rotationFromReference } from './rotate';
import { applyOrtho, parseCoordinateInput, parseScalar, pointAlong } from './input';
import { lengthText, parseLength } from '../../engine/unitsStore';
import { splinePoints } from './smoothCurve';
import { arcThrough, arcTangent, bounds, bulgeAboutCentre, bulgeOfRadius, bulgeThrough, dist, ellipseAt, ellipseOf, ellipsePoints, fromJson, nearestLine, normAngle, sideHeading, tangentBulge, toJson, type Shape } from './shapes';
import { mapShape } from '../insetMap';
import { keywordIn, localPrompt, tp } from './prompts';
import { SNAP_CODES, type SnapOverride } from './snaps';
import { COMPOUND_CODES, type Compound } from './snapCompoundTypes';
import { liveBegin, liveEnd } from '../liveInput';
import { setDatum, useDatum } from '../datumState';
import { previousRef } from '../angleDims';
import { traceBegin, traceEnd } from '../moveTrace';
import { lassoTest, type RegionTest } from '../selectBox';
import { clearMarquee, hasArea, idsInMarquee, rectPoly, setMarquee, useMarquee, type Marquee } from '../marquee';
import { pt, xy } from '../../platform/vec';
import { isPathElement } from '../../modules/core/autoJoin';
import type { Aimed } from './aim';
import type { Outcome } from './commandPreview';
import { drawConstrainedArgs, inferConstraints, newShapeId, newShapeIndex, type ConstraintSpec, type DrawHints, type Drawn, type PlacedPoint } from './recorded';
import { recordsConstraints } from './recordSwitch';
import { TOOL_ALIASES, entryOfWord, helpLines, helpOverview } from './vocabulary';
import type { ViewFrame } from '../viewFrame';

/** What a 2D view lends the command line: its view, and what lies under a point. */
export interface CadHost {
  viewId: string;
  /** A plan (typed coordinates are in the UCS), not a section or an elevation (in its own frame). */
  isPlan?(): boolean;
  /** Pixels per metre of the view, so a step can tell a click on the same spot from one near it. */
  pxPerMetre?(): number;
  /** How far the view is turned on screen (radians, as PlanView's `rot`: orientation, true north up); 0 when it is not. The arrow keys' nudge reads it. */
  screenTurn?(): number;
  /** The drafted shape under a point, with its exact geometry. */
  pickDraft(p: Vec2): { id: string; shape: Shape } | null;
  /** Every drafted shape within a click's reach of a point, nearest first (a corner two shapes share has both). */
  pickDrafts?(p: Vec2): { id: string; shape: Shape; d: number }[];
  /** A level's line under a point in a section or an elevation (a storey's): the storey and the line's height in the view. */
  pickLevel?(p: Vec2): { id: string; y: number } | null;
  /** Anything selectable under a point (a drafted shape, an annotation, an element); `linked`: a linked element too (the tag tool's only, decision 4491). */
  pickAny(p: Vec2, o?: { linked?: boolean }): string | null;
  /** A model element under a point, drafting and annotations left out (the one Tab chose first). */
  pickModel?(p: Vec2, accepts?: (id: string) => boolean): string | null;
  /** A drafted shape's geometry, for previews. */
  shapeOf(id: string): Shape | null;
  /** What anything selectable looks like in this view (a drafted shape, an annotation's lines, an element's outline in plan), for previews and the move's ghost. */
  outlinesOf?(id: string): Shape[];
  /** Everything selectable a region takes (a window or crossing polygon). */
  inRegion?(takes: RegionTest): string[];
  /** Where a section's or an elevation's point lies in the model (decision 453: element.transform carries the model's elements by it); none in a plan. */
  frameAt?(at: Vec2): ViewFrame | null;
  /** The inset view all these points fall in (decision 576): its source, and the host → source mapping; what is drawn there goes on the source. */
  insetUnder?(points: Vec2[]): { source: string; map: (p: Vec2) => Vec2 } | null;
  /** A constraint put on this host's shapes by its own command (a part's own sketch in the edit mode: `studio.partSketchAddConstraint`), instead of `studio.addConstraint` on the view. */
  addConstraint?(kind: string, refs: { shape: string; part: string }[], extra: { value?: number; formula?: string; driving?: boolean }): Promise<boolean>;
}

type Next = Step | null | void | Promise<Step | null | void>;
export interface Step {
  prompt: string;
  /** In the 3D view, this step is Rotate's first (the gizmo's rings stand on the selection, docs/plan-gizmo-universal.md): its copy form says whether it turns a copy. */
  gizmo?: 'rotate' | 'rotate-copy';
  want: 'point' | 'pick' | 'select' | 'text' | 'none';
  /** The point typed coordinates and distances are relative to, and ortho squares to. */
  base?: Vec2 | null;
  preview?: (cursor: Vec2) => Shape[];
  /** Texts the preview carries (a dimension's values), standing at their points. */
  labels?: (cursor: Vec2) => { at: Vec2; text: string }[];
  /** The step moves these shapes from its base (MOVE, COPY): the base marker, the line to the cursor and this ghost where they were show until the step ends. */
  trace?: Shape[];
  point?: (p: Vec2) => Next;
  pick?: (hit: { id: string; shape: Shape }, at: Vec2) => Next;
  /** In a plan, an element clicked where no drafted shape is (FILLET's walls and railings): its id and the point clicked. */
  pickElement?: (id: string, at: Vec2) => Next;
  /** What a pick on nothing says, instead of "Nothing drafted there." (a constraint's: what it takes; in-app report #372). */
  nothing?: string;
  /** A typed length, read in the project's unit unless it carries its own (2000 in a project in millimetres is 2 m); metres. */
  value?: (v: number) => Next;
  /**
   * A length typed alone in the box at the cursor (dynamic input, no angle) is this step's `value`, not a distance along the cursor
   * from the base: an ellipse's other semi-axis is measured across the first one, not along the cursor (filming, decision 1154).
   */
  lengthIsValue?: boolean;
  /** A typed plain number (an angle in degrees, a factor, a count, a pen), never converted by the project's unit. */
  scalar?: (n: number) => Next;
  text?: (s: string) => Next;
  /** Keywords (upper case) and what they do. */
  keywords?: Record<string, () => Next>;
  /** Enter with nothing typed (and a right-click in the view). */
  enter?: () => Next;
  /** Space with nothing typed, when it means something other than Enter (a symbol's quarter turn); without it Space is Enter. */
  space?: () => Next;
  /** What the viewport's banner says while this step waits (a repeating tool: how to go on and how to finish). */
  hint?: string;
  /** Escape (or another command starting): what the step keeps of the work so far, as a dimension string keeps its points. */
  escape?: () => void | Promise<void>;
  /** An element clicked in the 3D view (where a click has no point on a drawing): the step takes it, rather than the selection. */
  element?: (id: string) => Next;
  /**
   * A point of the model clicked in the 3D view (CPLANE's Face and 3Point, decision 3801): the element and the face's way when
   * the click met one, else the point on the work plane (no element, no normal).
   */
  model?: (hit: { id: string | null; point: { x: number; y: number; z: number }; normal: { x: number; y: number; z: number } | null }) => Next;
  /** The previous point of the line or polyline being drawn (decision 738): the live box measures the angle to that segment too. */
  angleFrom?: Vec2;
  /** A line's or polyline's segment (decision 738): its angle at its start is drawn (to `angleFrom`, the element it starts on, or X). */
  angles?: boolean;
  /** The step is a rectangle's other corner: the box at the cursor offers width and height as well as length and angle (the mode remembered by this key). */
  rect?: string;
  /** The element under the cursor is lit while the step waits for one (Match properties' targets, decision 490). */
  hover?: boolean;
  /** A step that takes the elements of links held apart (the tag tool's, decision 4491): its view offers and lights them; no other step does. */
  linked?: boolean;
  /** A pick step that takes elements in a section or an elevation too, by their drawn lines (ALIGN), not in a plan only. */
  pickInViews?: boolean;
  /** A pick step that takes the element under the click in the 3D view by the ray (SUBTRACT's target and cutters), through `element`; with none under it, the click is a pick on the work plane as before. */
  elementsIn3d?: boolean;
  /**
   * A pick step that takes a drafted shape clicked in the 3D view on whatever plane it was drawn (a section's, a reference plane's,
   * a plan's), lit under the cursor first, not only one on the work plane (SWEEP's path and profile, REVOLVE's; forum topic 613).
   */
  draftsIn3d?: boolean;
  /** A pick step whose point matters (SPLITELEMENT's cut): the cursor snaps as for a point, the marker shows, and `pickElement` / `pick` get the snapped point; the element is still the one under the raw cursor. */
  snap?: boolean;
  /**
   * The cursor is the pointer's own, no snap moves it: a pick step on the drafted shapes' own curves (the constraint tools), where
   * no snap takes it to a centre far off the curve it is on; or a point step whose point only says where (HATCH's click inside an
   * area, forum topic 608: a Nearest snap took it onto the outline), which a click in any view gives as the pointer's own point.
   */
  raw?: boolean;
  /**
   * A pick step that takes an element it wants before a drafted line under the point (Split element): a wall traced over an
   * imported DXF is split, not refused for the drawing's line on its face (forum topic 248). Says which elements it wants.
   */
  elementsFirst?: (id: string) => boolean;
  /**
   * The command a click at this point of a pick step would send (Trim, Extend, Fillet; forum topic 421, decision 1792): the engine
   * runs it on a copy and its result shows in halftone before the click (commandPreview.ts). Null: nothing to show there.
   */
  outcome?: (at: Vec2) => Outcome | null;
  /**
   * What a click at this point takes, lit before it, and what it is (ALIGN's face, axis or line; decision 1791). A step with it
   * does not light whole elements under the cursor.
   */
  highlight?: (at: Vec2) => { shapes: Shape[]; label?: string; /** The element's other candidate lines, lit lightly (ALIGN, report 390). */ others?: Shape[] } | null;
}

/**
 * What a pick step's click at `p` takes (decision 498's pick, the one the click uses): an element (`element`), or a drafted shape
 * (`hit`); null when nothing. The halftone of the click's outcome asks the same (decision 1792).
 */
export function pickUnder(step: Step, host: CadHost, p: Vec2): { element: string } | { hit: { id: string; shape: Shape } } | null {
  const canElement = !!step.pickElement && (host.isPlan?.() !== false || !!step.pickInViews);
  const model = canElement && step.elementsFirst ? host.pickModel?.(p, step.elementsFirst) ?? null : null;
  const wanted = model && step.elementsFirst!(model) ? model : null;
  const hit = wanted ? null : host.pickDraft(p);
  const element = wanted ?? (!hit && canElement ? host.pickAny(p, { linked: step.linked }) : null);
  if (element) return { element };
  return hit ? { hit } : null;
}

/** What the running pick step's click at `p` takes. */
export function pickedAt(p: Vec2): ReturnType<typeof pickUnder> {
  const s = useCad.getState();
  return s.step && s.host ? pickUnder(s.step, s.host, p) : null;
}

interface CadState {
  buffer: string;
  /** The command line takes all typing (the ` key, decision 473): no letter shortcuts, no quick tools, until Enter has run it or Esc. */
  takeAll: boolean;
  history: string[];
  command: string | null;
  step: Step | null;
  last: string | null;
  cursor: Vec2 | null;
  /** What the view's aim made of the cursor (the snap, the guides, the lock): how a clicked point was found. */
  aim: Aimed | null;
  lastPoint: Vec2 | null;
  osnap: boolean;
  /** Object Snap Override (forum topic 154): the one snap (or none) the next point uses; Ctrl + right click or a typed code (MID, END…) arms it, the point taken or Esc lets it go. */
  snapOverride: SnapOverride | null;
  /** A snap of the override menu that takes more than one point (forum topics 154, 538): temporary track point, From, Mid between 2 points, .X and .Y filters. */
  snapCompound: Compound | null;
  /** "Grid only": a lasting mode where only the grid's axes, their crossings and ends snap. */
  gridOnly: boolean;
  ortho: boolean;
  polar: boolean;
  layer: string;
  /** The role new shapes take (profile, path…; empty: none). */
  role: string;
  host: CadHost | null;
  /** Remembered values: offset distance, fillet radius, chamfer distances, hatch pattern and scale. */
  offset: number;
  radius: number;
  /** The line of a wall a fillet's radius is measured on: its axis, or the inside or outside face of the bend. */
  filletLine: 'axis' | 'inside' | 'outside';
  chamfer: number;
  pattern: string;
  hatchScale: number;
  /** HATCH's size: on paper or real; null: as its pattern is (report #157, decision 1263). */
  hatchUnits: 'paper' | 'model' | null;
  /** OFFSET through a point picked rather than by the distance. */
  offsetThrough: boolean;
  /** An element's offset measured from its axis, or between its faces (a wall's copy standing the distance off its face). */
  offsetFrom: 'axis' | 'face';
  /** Where Trim/Extend elements brings an end on an element boundary: its axis, or its face nearer (or farther from) the part kept. */
  trimFace: 'axis' | 'near' | 'far';
  /** PLINE draws its next side as an arc going on tangent to the side before (A), or straight (L) (decision 998, stage 2). */
  plineArc: boolean;
  /** RECTANGLE draws by three clicks, turned by its first side (R), or by two opposite corners (C) (forum topic 353); kept for the next one. */
  rectRotated: boolean;
  /** POLYGON's number of sides, kept for the next one (forum topic 497, decision 3679). */
  polySides: number;
  /** POLYGON's radius runs to the middle of a side (circumscribed about the circle) rather than to a vertex (inscribed in it); kept for the next one. */
  polyCircum: boolean;
  /** The fill new polylines, rectangles, circles, ellipses and splines take (in-app report #226, decision 1124); null: none. */
  fill: DrawFill | null;
  /**
   * Create similar's own colour, pen and line type (in-app report #235, decision 1196): the shapes the command `for` draws take
   * them, over their layer's, while it runs and is repeated; another command lets them go.
   */
  pen: { color?: string; weight?: number; lineType?: string; for: string } | null;
  /** The line type new shapes take over their layer's (audit P13); null: their layer's, as before. Follows the project's for new lines. */
  lineType: string | null;
}

export const useCad = create<CadState>(() => ({
  buffer: '', takeAll: false, history: [], command: null, step: null, last: null, cursor: null, aim: null, lastPoint: null,
  osnap: true, snapOverride: null, snapCompound: null, gridOnly: false, ortho: false, polar: true, layer: '0', role: '', host: null,
  offset: 0.5, offsetThrough: false, offsetFrom: 'axis', trimFace: 'axis', radius: 0, filletLine: 'axis', chamfer: 0.1, pattern: 'LINES45', hatchScale: 1, hatchUnits: null, plineArc: false, rectRotated: false, polySides: 6, polyCircum: false, fill: null, pen: null, lineType: null,
}));

/** The lines the command line keeps: its last two under a view, all of them in the Prompt history (F2, in-app report #248). */
export const HISTORY_LINES = 2000;
const log = (line: string) => useCad.setState((s) => ({ history: [...s.history, line].slice(-HISTORY_LINES) }));
/** A step's answer as the history keeps it, after its prompt as AutoCAD writes it ("LINE: Next point: @3,0"; a click: the prompt alone). */
const answered = (s: { command: string | null; step: Step | null }, input = ''): string =>
  s.step ? `${s.command ? `${s.command}: ` : ''}${localPrompt(s.step.prompt)}${input ? ` ${input}` : ''}` : input;
const fmt = (v: number) => String(Math.round(v * 1000) / 1000);
/** A length as the prompt shows it, in the project's unit with its label ("500 mm"). */
const len = (m: number) => lengthText(m);

/** Bumped when a command is cancelled or another starts: a step that answers after that is dropped. */
let generation = 0;

async function advance(next: Next): Promise<void> {
  const g = generation;
  const step = await next;
  if (g !== generation) return;
  if (step) useCad.setState({ step });
  else useCad.setState({ step: null, command: null });
  // The step is answered: a From's temporary reference point (viewport/datum.ts) was for that point.
  if (useDatum.getState().pt) setDatum(null);
  resumeLive(step ?? null);
}

/** A point asked for from a base: its length and angle can be typed at the cursor. Nothing asked from a base: the box is put away. */
export function resumeLive(step: Step | null = useCad.getState().step): void {
  if (step && step.want === 'point' && step.base) {
    const ref = step.trace || step.rect ? null : previousRef(step.base, step.angleFrom);
    liveBegin('cad', step.base, (p, typed, angle) => void feedPoint(p, { length: typed, angle }), { delta: !!step.trace, ...(step.rect ? { rect: step.rect } : {}), ...(ref ? { ref } : {}), ...(step.angles ? { angles: true } : {}) });
  }
  else liveEnd('cad');
  if (step?.trace && step.base) traceBegin('cad', step.base, step.trace);
  else traceEnd('cad');
}

/** Esc while a command holds From's reference point (forum topic 538, viewport/datum.ts): it is dropped, the command goes on asking. False when none is held. */
export function dropCommandDatum(): boolean {
  if (useCad.getState().step?.want !== 'point' || !useDatum.getState().pt) return false;
  setDatum(null);
  resumeLive();
  return true;
}

function host(): CadHost | null {
  const h = useCad.getState().host;
  if (!h) log('Open a plan, section or elevation to draft on.');
  return h;
}

/**
 * Shapes drawn on the host's view. In a sketch, with the constraints recorded while drawing them, as one command and so one undo
 * step (`studio.drawConstrained`); else, or where that cannot run (no Studio), as `drafting.draw`.
 */
async function draw(shapes: Shape[], hints?: DrawHints): Promise<string[]> {
  const h = host();
  if (!h || !shapes.length) return [];
  const { layer, role, command, fill, pen, lineType } = useCad.getState();
  // The fill chosen before drawing goes with the shapes, in the same step (decision 1124).
  const infill = role ? null : drawFillArgs(command, fill);
  // The bar's line type (audit P13) under Create similar's own; shapes drawn for a role keep their layer's.
  const own = penArgs(pen, command);
  const filled = { ...(infill ? { infill } : {}), ...(lineType && !role && !own.lineType ? { lineType } : {}), ...own };
  // Drawn over an inset view: on its source, in its own coordinates, so it shows here through the inset at the inset's scale.
  const into = h.insetUnder?.(shapes.flatMap((s) => { const b = bounds(s); return [b.min, b.max]; }));
  if (into) {
    const r = await execute('drafting.draw', { viewId: into.source, layer, shapes: shapes.map((s) => toJson(mapShape(s, into.map))), ...(role ? { role } : {}), ...filled }) as { ids?: string[] } | null;
    prevDrawn = null;
    return r?.ids ?? [];
  }
  const body = { viewId: h.viewId, layer, shapes: shapes.map(toJson), ...(role ? { role } : {}), ...filled };
  const specs = recordWhileDrawing(h.viewId, role, shapes, hints);
  let r: { ids?: string[]; refused?: { kind?: string; reason?: string }[] } | null = null;
  if (specs.length) {
    r = await execute('studio.drawConstrained', drawConstrainedArgs(body, specs)) as { ids?: string[]; refused?: { kind?: string; reason?: string }[] } | null;
    reportRefused(r);
  }
  if (!r) r = await execute('drafting.draw', body) as { ids?: string[] } | null;
  const ids = r?.ids ?? [];
  if (ids.length) lastDrawn = { id: ids[ids.length - 1], cw: !!hints?.cw };
  // The shape drawn last is named now: the next one of a chain is joined to it by its id.
  const i = prevDrawn ? newShapeIndex(prevDrawn.id) : null;
  if (prevDrawn && i != null) prevDrawn = ids[i] ? { id: ids[i], shape: prevDrawn.shape } : null;
  return ids;
}

// ─── Constraints recorded while drawing (decision 520, C2) ─────────────────

/** The points put down in the running command, how each was found: what `draw` turns into constraints. */
let trail: PlacedPoint[] = [];
/** The shape drawn just before in the same command: a chain of lines is joined as it is drawn. */
let prevDrawn: Drawn | null = null;
const resetRecording = () => { trail = []; prevDrawn = null; };

/** What the last command drew, for a tangent arc to continue from: the shape's id, and whether it is an arc travelled clockwise (its far end is then its `start`). Kept across commands. */
let lastDrawn: { id: string; cw: boolean } | null = null;

/** Constraints the solver refused while drawing (`refused`): left out of the drawing, and said so with why. */
function reportRefused(result: { refused?: { kind?: string; reason?: string }[] } | null): void {
  const refused = result?.refused;
  if (!Array.isArray(refused) || !refused.length) return;
  const why = `${refused[0].kind ?? 'constraint'} — ${refused[0].reason ?? 'it conflicts with the others'}`;
  notify(refused.length === 1 ? `Constraint left out: ${why}` : `${refused.length} constraints left out: ${why}`);
}

/** Where a tangent arc continues from: the last drawn line's, polyline's or arc's end, the direction it arrives there, and the part that ends it. */
function continuation(viewId: string): { p: Vec2; dir: Vec2; ref: { shape: string; part: string } } | null {
  if (!lastDrawn) return null;
  const s = draftsOf(viewId).get(lastDrawn.id);
  if (!s) return null;
  const ref = (part: string) => ({ shape: lastDrawn!.id, part });
  if (s.type === 'line') return dist(s.a, s.b) < 1e-9 ? null : { p: s.b, dir: { x: s.b.x - s.a.x, y: s.b.y - s.a.y }, ref: ref('end') };
  if (s.type === 'polyline' && !s.closed && s.pts.length >= 2) {
    const n = s.pts.length, a = s.pts[n - 2], b = s.pts[n - 1];
    return dist(a, b) < 1e-9 ? null : { p: b, dir: { x: b.x - a.x, y: b.y - a.y }, ref: ref(`vertex:${n - 1}`) };
  }
  if (s.type === 'arc') {
    // Counter-clockwise it ends at `end` heading along the perpendicular; clockwise it ends at `start` heading the other way.
    const a = lastDrawn.cw ? s.start : s.end, k = lastDrawn.cw ? -1 : 1;
    return { p: { x: s.c.x + s.r * Math.cos(a), y: s.c.y + s.r * Math.sin(a) }, dir: { x: -k * Math.sin(a), y: k * Math.cos(a) }, ref: ref(lastDrawn.cw ? 'start' : 'end') };
  }
  return null;
}

/** Ctrl (or ⌘) held at the press: the click places its point without constraints. Read when the click is fed, not when it is run. */
let ctrlHeld = false;
if (typeof window !== 'undefined') window.addEventListener('pointerdown', (e) => { ctrlHeld = e.ctrlKey || e.metaKey; }, true);
/** Whether Ctrl (⌘) was held on the last click in a view (ALIGN's several elements, as Revit's Ctrl). */
export const ctrlWasHeld = (): boolean => ctrlHeld;

/** What was typed for a point put down (a length in metres, an angle in degrees), as `draw` will want it. */
export const typedAt = (p: Vec2): { length?: number; angle?: number } | undefined => trail.find((x) => dist(x.p, p) < 1e-7)?.typed;

function noteFed(p: Vec2, o: { typed?: PlacedPoint['typed']; free?: boolean; aim?: Aimed | null } = {}): void {
  const a = o.aim;
  const typed = o.typed && (o.typed.length != null || o.typed.angle != null || o.typed.size) ? o.typed : undefined;
  // A typed point lies where the typing put it, off the aim's own; the line that held the direction still holds it.
  const inference = !a ? null : typed ? (a.lock ? { lock: a.lock, ...(a.to ? { to: a.to } : {}) } : null) : dist(a.point, p) < 1e-9 && (a.mode || a.lock) ? { mode: a.mode, shapeId: a.shapeId, lock: a.lock, ...(a.to ? { to: a.to } : {}) } : null;
  trail = [...trail, { p, inference, free: !!o.free, ...(typed ? { typed } : {}) }].slice(-64);
}

/** The drafted shapes of a view as the model has them now. */
function draftsOf(viewId: string): Map<string, Shape> {
  const out = new Map<string, Shape>();
  for (const n of useSession.getState().nodes.values()) {
    if (n.props.predefinedType !== 'DRAFT' || n.props.viewId !== viewId || !n.props.shape) continue;
    const sh = fromJson(n.props.shape as Record<string, unknown>);
    if (sh) out.set(n.id, sh);
  }
  return out;
}

/**
 * What shapes about to be drawn in a sketch (a view whose shapes build a Studio solid, one that has constraints, or drawing with
 * a role) keep of how their points were placed: constraints whose refs name the new shapes by `newShapeId`, sent with them. The
 * engine adds and solves them with the drawing; a batch the solver refuses is tried one by one there, so what holds stays.
 */
function recordWhileDrawing(viewId: string, role: string, shapes: Shape[], hints?: DrawHints): ConstraintSpec[] {
  // Record constraints (decision 3804): a sketch as before; plain Draft only with its own switch on (off by default).
  if (!recordsConstraints(viewId, role)) { prevDrawn = null; return []; }
  const world = draftsOf(viewId);
  if (prevDrawn) world.set(prevDrawn.id, prevDrawn.shape);
  return shapes.flatMap((shape, i) => {
    const drawn = { id: newShapeId(i), shape };
    const list = inferConstraints(drawn, trail, world, { prev: prevDrawn, hints });
    prevDrawn = drawn;
    return list;
  });
}

// ─── Commands ──────────────────────────────────────────────────────────────

function line(): Step {
  const pts: Vec2[] = [];
  const from = (a: Vec2): Step => ({
    prompt: pts.length >= 2 ? 'Next point [Close/Undo]' : 'Next point [Undo]', want: 'point', base: a,
    angles: true, ...(pts.length >= 2 ? { angleFrom: pts[pts.length - 2] } : {}),
    preview: (c) => [{ type: 'line', a, b: c }],
    // A segment refused (a locked layer, no view) is not one: the line goes on from where it was, and U never undoes an edit of before.
    point: async (b) => { if (dist(a, b) < 1e-12) return from(a); if (!(await draw([{ type: 'line', a, b }])).length) return from(a); pts.push(b); return from(b); },
    keywords: {
      C: async () => { if (pts.length >= 3) await draw([{ type: 'line', a, b: pts[0] }]); return null; },
      U: async () => { if (pts.length < 2) return from(a); await undo(); pts.pop(); return from(pts[pts.length - 1]); },
    },
    enter: () => null,
  });
  return { prompt: 'First point', want: 'point', point: (a) => { pts.push(a); return from(a); } };
}

/**
 * SPLINE (decision 1104): points one after another into one smooth curve through them (the natural cubic spline, ./smoothCurve),
 * its preview live as the next point moves. Close (C) joins it back to the first point (three or more), Undo (U) takes back the
 * last point, Enter finishes it open.
 */
function spline(): Step {
  const pts: Vec2[] = [];
  const shape = (closed: boolean, more: Vec2[] = []): Shape => ({ type: 'spline', pts: [...pts, ...more], closed });
  const finish = async (closed: boolean) => {
    if (closed ? pts.length >= 3 : pts.length >= 2) await draw([shape(closed)]);
    return null;
  };
  const next = (): Step => ({
    prompt: 'Next point [Close/Undo], Enter to finish', want: 'point', base: pts[pts.length - 1],
    hint: 'The curve goes through every point · C closes (three or more) · U takes back the last point · Enter finishes',
    angles: true,
    preview: (c) => [shape(false, [c])],
    point: (p) => { if (dist(p, pts[pts.length - 1]) >= 1e-12) pts.push(p); return next(); },
    keywords: {
      C: () => (pts.length >= 3 ? finish(true) : next()), CLOSE: () => (pts.length >= 3 ? finish(true) : next()),
      U: () => { pts.pop(); return pts.length ? next() : spline(); }, UNDO: () => { pts.pop(); return pts.length ? next() : spline(); },
    },
    enter: () => finish(false),
  });
  return { prompt: 'First point', want: 'point', point: (p) => { pts.push(p); return next(); } };
}

/**
 * PLINE: points one after another into one polyline. Its sides are straight, or, in arc mode (A, as CAD's PLINE; L back to
 * lines), arcs going on tangent to the side before (forum topic 344, decision 998, stage 2): each arc only its end point is
 * picked, and it is stored as the side's bulge; in arc mode A (Angle) and D (Direction) take an included angle or a start
 * direction first (stage 4). Close (C) closes it (with a tangent arc in arc mode), Undo (U) takes back the
 * last point, Enter finishes it open.
 */
function pline(): Step {
  const pts: Vec2[] = [];
  const bulges: number[] = [];
  useCad.setState({ plineArc: false });
  const arcMode = () => useCad.getState().plineArc;
  // The way the polyline runs at its last point: its last side's (an arc's tangent there); with one point, the last line or arc
  // drawn when the polyline starts at its end, else along x.
  const heading = (): Vec2 => {
    const n = pts.length;
    if (n >= 2) return sideHeading(pts[n - 2], pts[n - 1], bulges[n - 2] ?? 0);
    const h = useCad.getState().host;
    const k = h ? continuation(h.viewId) : null;
    return k && dist(k.p, pts[0]) < 1e-9 ? k.dir : { x: 1, y: 0 };
  };
  // The bulge of a side from the last point to `to`: a tangent arc's in arc mode, else none.
  const bend = (to: Vec2): number | null => (arcMode() ? tangentBulge(pts[pts.length - 1], heading(), to) : 0);
  const shape = (closed: boolean, more: Vec2[] = [], moreBulges: number[] = []): Shape => {
    const all = [...bulges, ...moreBulges];
    return { type: 'polyline', pts: [...pts, ...more], closed, ...(all.some((b) => Math.abs(b) > 1e-12) ? { bulges: [...all, 0].slice(0, pts.length + more.length) } : {}) };
  };
  const finish = async (closed: boolean) => {
    if (closed) {
      const b = pts.length >= 2 ? bend(pts[0]) : null;
      const bent = b != null && Math.abs(b) > 1e-12;
      if (pts.length >= 3 || (pts.length === 2 && (bent || bulges.some((x) => Math.abs(x) > 1e-12)))) {
        const closing = [...bulges, b ?? 0];
        await draw([{ type: 'polyline', pts: [...pts], closed: true, ...(closing.some((x) => Math.abs(x) > 1e-12) ? { bulges: closing } : {}) }]);
      }
      return null;
    }
    if (pts.length >= 2) await draw([shape(false)]);
    return null;
  };
  const mode = (arc: boolean) => () => { useCad.setState({ plineArc: arc }); return next(); };
  // An arc side ending at `to` with bulge `b` (or refused with why), then on as before.
  const add = (to: Vec2, b: number | null, why: string): Step => {
    if (b == null || dist(to, pts[pts.length - 1]) < 1e-12) { log(why); return next(); }
    bulges[pts.length - 1] = b;
    pts.push(to);
    return next();
  };
  const last = () => pts[pts.length - 1];
  // PLINE's other arc options (decision 998, stage 3): through a second point (S), of a radius (R), about a centre (CE).
  const second = (): Step => ({
    prompt: 'Second point of the arc', want: 'point', base: last(),
    preview: (c) => [shape(false, [c], [0])],
    point: (s) => ({
      prompt: 'End point of the arc', want: 'point', base: s,
      preview: (c) => [shape(false, [c], [bulgeThrough(last(), s, c) ?? 0])],
      point: (e) => add(e, bulgeThrough(last(), s, e), 'The three points lie on one line: no arc goes through them.'),
    }),
  });
  const radius = (): Step => ({
    prompt: 'Radius of the arc', want: 'point', base: last(),
    point: (p) => (dist(p, last()) > 1e-9 ? byRadius(dist(p, last())) : radius()),
    value: (r) => (r > 0 ? byRadius(r) : radius()),
  });
  const byRadius = (r: number): Step => ({
    prompt: tp('End point of the arc (radius {0})', len(r)), want: 'point', base: last(),
    preview: (c) => [shape(false, [c], [bulgeOfRadius(last(), heading(), c, r) ?? 0])],
    point: (e) => add(e, bulgeOfRadius(last(), heading(), e, r), 'The end point is farther than a diameter of that radius.'),
  });
  const centre = (): Step => ({
    prompt: 'Centre of the arc', want: 'point', base: last(),
    point: (c) => ({
      prompt: 'End of the arc (a point on the ray from the centre)', want: 'point', base: c,
      preview: (q) => { const k = bulgeAboutCentre(last(), heading(), c, q); return k ? [shape(false, [k.end], [k.bulge]), { type: 'line', a: c, b: q }] : [{ type: 'line', a: c, b: q }]; },
      point: (q) => { const k = bulgeAboutCentre(last(), heading(), c, q); return add(k?.end ?? q, k?.bulge ?? null, 'Pick the centre away from the last point, and the end away from the centre.'); },
    }),
  });
  // PLINE's Angle and Direction arc options (decision 998, stage 4), as CAD's: an included angle (degrees, anticlockwise when
  // positive), then the end; a start direction (a point, or degrees from X), then the end of the arc tangent to it.
  const angle = (): Step => ({
    prompt: 'Included angle of the arc (degrees, anticlockwise when positive)', want: 'point', base: last(),
    scalar: (deg) => (Math.abs(deg) > 1e-9 && Math.abs(deg) < 360 - 1e-9 ? byAngle(deg) : (log('The included angle lies between 0° and 360°, not either.'), angle())),
  });
  const byAngle = (deg: number): Step => {
    const b = Math.tan((deg * Math.PI) / 180 / 4);
    return {
      prompt: tp('End point of the arc (included angle {0}°)', String(deg)), want: 'point', base: last(),
      preview: (c) => [shape(false, [c], [b])],
      point: (e) => add(e, b, 'Pick the end away from the last point.'),
    };
  };
  const direction = (): Step => ({
    prompt: 'Direction of the arc at its start (a point, or degrees from X)', want: 'point', base: last(),
    preview: (c) => [{ type: 'line', a: last(), b: c }],
    point: (p) => (dist(p, last()) > 1e-12 ? byDirection({ x: p.x - last().x, y: p.y - last().y }) : direction()),
    scalar: (deg) => { const a = ((deg + ucsDegrees()) * Math.PI) / 180; return byDirection({ x: Math.cos(a), y: Math.sin(a) }); },
  });
  const byDirection = (dir: Vec2): Step => ({
    prompt: 'End point of the arc', want: 'point', base: last(),
    preview: (c) => [shape(false, [c], [tangentBulge(last(), dir, c) ?? 0])],
    point: (e) => add(e, tangentBulge(last(), dir, e), 'The end point lies behind the direction given: pick it ahead.'),
  });
  const next = (): Step => ({
    prompt: arcMode() ? 'Arc end point [Angle/Direction/Line/Second point/Radius/CEntre/Close/Undo], Enter to finish' : 'Next point [Arc/Close/Undo], Enter to finish', want: 'point', base: pts[pts.length - 1],
    hint: arcMode() ? 'Arc mode: each point ends an arc tangent to the side before · A angle · D direction · L back to lines' : 'A: arc sides · C closes · Enter finishes',
    angles: true, ...(pts.length >= 2 ? { angleFrom: pts[pts.length - 2] } : {}),
    preview: (c) => { const b = bend(c); return [shape(false, [c], [b ?? 0])]; },
    point: (p) => {
      if (dist(p, pts[pts.length - 1]) < 1e-12) return next();
      const b = bend(p);
      if (b == null) { log('The end point lies behind the arc\'s tangent: pick it ahead, or go on with a line (L).'); return next(); }
      bulges[pts.length - 1] = b;
      pts.push(p);
      return next();
    },
    keywords: {
      A: mode(true), ARC: mode(true), L: mode(false), LINE: mode(false),
      C: () => finish(true), CLOSE: () => finish(true),
      // In arc mode A is Angle, as in CAD's PLINE (arc mode is already on; ARC still says so).
      ...(arcMode() ? { A: angle, ANGLE: angle, D: direction, DIRECTION: direction, S: second, SECOND: second, R: radius, RADIUS: radius, CE: centre, CENTRE: centre, CENTER: centre } : {}),
      U: () => { pts.pop(); bulges.length = Math.max(0, pts.length - 1); return pts.length ? next() : pline(); },
    },
    enter: () => finish(false),
  });
  return { prompt: 'First point', want: 'point', point: (p) => { pts.push(p); return next(); } };
}

const rectOf = (a: Vec2, b: Vec2): Shape => ({ type: 'polyline', pts: [a, { x: b.x, y: a.y }, b, { x: a.x, y: b.y }], closed: true });
/**
 * A rectangle turned by its first side (forum topic 353, decision 1055): the side from a to b, the opposite one at `w` (signed:
 * positive to the left of a → b); null when a side has no length.
 */
export function rotatedRectOf(a: Vec2, b: Vec2, w: number): Shape | null {
  const l = dist(a, b);
  if (!(l > 1e-9) || !(Math.abs(w) > 1e-9)) return null;
  const n = { x: (-(b.y - a.y) / l) * w, y: ((b.x - a.x) / l) * w };
  return { type: 'polyline', pts: [a, b, { x: b.x + n.x, y: b.y + n.y }, { x: a.x + n.x, y: a.y + n.y }], closed: true };
}
/** The signed distance of c from the line a → b (positive to its left). */
const sideOf = (a: Vec2, b: Vec2, c: Vec2) => { const l = dist(a, b); return l > 1e-12 ? ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) / l : 0; };

/** RECTANGLE: two opposite corners, or Rotated (R): three clicks, the way chosen kept for the next one (forum topic 353). */
function rectangle(): Step {
  return useCad.getState().rectRotated ? rotatedRectangle() : cornerRectangle();
}
const rectMode = (rotated: boolean) => (): Next => { useCad.setState({ rectRotated: rotated }); return rotated ? rotatedRectangle() : cornerRectangle(); };
function cornerRectangle(): Step {
  return {
    prompt: 'First corner [Rotated]', want: 'point',
    keywords: { R: rectMode(true), ROTATED: rectMode(true) },
    point: (a) => ({ prompt: 'Other corner (or @width,height)', want: 'point', base: a, rect: 'RECTANGLE', preview: (c) => [rectOf(a, c)], point: async (b) => { await draw([rectOf(a, b)], { rect: true }); return null; } }),
  };
}
/** The rotated rectangle: its start, the direction and the first side's length (a point, or typed), then the width (a point, or typed; the cursor gives the side). */
function rotatedRectangle(): Step {
  return {
    prompt: 'Start of the first side [Corners]', want: 'point',
    keywords: { C: rectMode(false), CORNERS: rectMode(false) },
    point: (a) => {
      const second = (): Step => ({
        prompt: 'End of the first side (its direction and length)', want: 'point', base: a, angles: true,
        preview: (c) => [{ type: 'polyline', pts: [a, c], closed: false }],
        point: (b) => (dist(a, b) < 1e-9 ? second() : width(b)),
      });
      const width = (b: Vec2): Step => {
        const done = async (w: number): Promise<Step | null> => {
          const r = rotatedRectOf(a, b, w);
          if (!r) { log('The width is nought: pick a point off the first side, or type the width.'); return width(b); }
          await draw([r]);
          return null;
        };
        return {
          prompt: 'Width (a point, or a value; the cursor gives the side)', want: 'point', base: b,
          preview: (c) => { const r = rotatedRectOf(a, b, sideOf(a, b, c)); return r ? [r] : [{ type: 'polyline', pts: [a, b], closed: false }]; },
          point: (c) => { const typed = typedAt(c)?.length; const d = sideOf(a, b, c); return done(typed != null && typed > 0 ? (d < 0 ? -typed : typed) : d); },
          value: (w) => { const c = useCad.getState().cursor; return done((c && sideOf(a, b, c) < 0 ? -1 : 1) * Math.abs(w)); },
        };
      };
      return second();
    },
  };
}

function circle(): Step {
  return {
    prompt: 'Centre', want: 'point',
    point: (c) => ({
      prompt: 'Radius (a point or a value)', want: 'point', base: c,
      preview: (p) => [{ type: 'circle', c, r: Math.max(dist(c, p), 1e-6) }],
      point: async (p) => { if (dist(c, p) > 1e-9) await draw([{ type: 'circle', c, r: dist(c, p) }], { radius: typedAt(p)?.length }); return null; },
      value: async (r) => { if (r > 0) await draw([{ type: 'circle', c, r }], { radius: r }); return null; },
    }),
  };
}

/**
 * ELLIPSE (audit S4): its centre, the end of one semi-axis, then the other semi-axis's length (a point, or a value typed); the longer
 * one becomes the major axis. Arc (A) at the last step draws an elliptical arc: then its start and its end, anticlockwise.
 */
function ellipse(): Step {
  return {
    prompt: 'Centre', want: 'point',
    point: (c) => ({
      prompt: 'End of one semi-axis', want: 'point', base: c,
      preview: (p) => [{ type: 'line', a: c, b: p }],
      point: (a) => {
        const la = dist(c, a);
        if (!(la > 1e-6)) return null;
        const n = { x: -(a.y - c.y) / la, y: (a.x - c.x) / la };
        const other = (p: Vec2) => Math.abs((p.x - c.x) * n.x + (p.y - c.y) * n.y);
        const whole = (b: number) => ellipseOf(c, a, b);
        const arcFrom = (e: Extract<Shape, { type: 'ellipse' }>): Step => {
          const param = (p: Vec2) => {
            const m = e.m, nn = { x: -m.y * e.ratio, y: m.x * e.ratio };
            const d = { x: p.x - e.c.x, y: p.y - e.c.y };
            return normAngle(Math.atan2((d.x * nn.x + d.y * nn.y) / (nn.x * nn.x + nn.y * nn.y), (d.x * m.x + d.y * m.y) / (m.x * m.x + m.y * m.y)));
          };
          return {
            prompt: 'Start of the arc', want: 'point', base: e.c, preview: () => [e],
            point: (p0) => {
              const start = param(p0);
              return {
                prompt: 'End of the arc (anticlockwise)', want: 'point', base: e.c,
                preview: (q) => [{ ...e, start, end: param(q) }, { type: 'line', a: e.c, b: ellipseAt(e, start) }],
                point: async (q) => { const end = param(q); if (Math.abs(normAngle(end - start)) > 1e-9) await draw([{ ...e, start, end }]); return null; },
              };
            },
          };
        };
        return {
          prompt: 'Other semi-axis (a point or a value) · Arc (A)', want: 'point', base: c, lengthIsValue: true,
          preview: (p) => { const e = whole(Math.max(other(p), 1e-6)); return e ? [e] : []; },
          point: async (p) => { const e = whole(other(p)); if (e) await draw([e]); return null; },
          value: async (b) => { const e = whole(b); if (e) await draw([e]); return null; },
          keywords: {
            A: () => ({
              prompt: 'Other semi-axis (a point or a value)', want: 'point', base: c, lengthIsValue: true,
              preview: (p) => { const e = whole(Math.max(other(p), 1e-6)); return e ? [e] : []; },
              point: (p) => { const e = whole(other(p)); return e && e.type === 'ellipse' ? arcFrom(e) : null; },
              value: (b) => { const e = whole(b); return e && e.type === 'ellipse' ? arcFrom(e) : null; },
            }),
          },
        };
      },
    }),
  };
}

/** The most sides POLYGON takes. */
export const POLYGON_MAX_SIDES = 1000;
/**
 * A regular polygon about `c`: `n` sides, `r` the radius to a vertex (inscribed) or to the middle of a side (circumscribed). A vertex
 * (inscribed) or a side's middle (circumscribed) lies at `angle`, so the cursor gives size and turn together (forum topic 497).
 * A closed polyline, anticlockwise.
 */
export function regularPolygon(c: Vec2, n: number, r: number, angle: number, circumscribed: boolean): Shape {
  const R = circumscribed ? r / Math.cos(Math.PI / n) : r;
  const a0 = circumscribed ? angle - Math.PI / n : angle;
  const pts: Vec2[] = [];
  for (let k = 0; k < n; k++) pts.push({ x: c.x + R * Math.cos(a0 + (2 * Math.PI * k) / n), y: c.y + R * Math.sin(a0 + (2 * Math.PI * k) / n) });
  return { type: 'polyline', pts, closed: true };
}
/** The regular polygon of `n` sides built on the edge a → b, anticlockwise: it lies to the left of the edge. */
export function edgePolygon(a: Vec2, b: Vec2, n: number): Shape {
  const pts: Vec2[] = [a, b];
  let e = { x: b.x - a.x, y: b.y - a.y };
  const t = (2 * Math.PI) / n, cos = Math.cos(t), sin = Math.sin(t);
  for (let k = 2; k < n; k++) {
    e = { x: e.x * cos - e.y * sin, y: e.x * sin + e.y * cos };
    const q = pts[k - 1];
    pts.push({ x: q.x + e.x, y: q.y + e.y });
  }
  return { type: 'polyline', pts, closed: true };
}

/**
 * POLYGON (forum topic 497, decision 3679): the number of sides (typed; kept for the next polygon), then the centre and the radius,
 * inscribed in the circle (to a vertex) or circumscribed about it (to the middle of a side), the cursor setting size and turn
 * together; or Edge (E): the two ends of one side, the polygon standing to its left. A plain closed polyline, so grips, offset, trim,
 * fillet and the DXF export take it as any other; the Fill of the bar goes with it.
 */
function polygon(): Step {
  const sides = () => useCad.getState().polySides;
  const bad = () => log(tp('The number of sides is a whole number from 3 to {0}.', String(POLYGON_MAX_SIDES)));
  const setSides = (n: number): boolean => {
    if (!Number.isInteger(n) || n < 3 || n > POLYGON_MAX_SIDES) { bad(); return false; }
    useCad.setState({ polySides: n });
    return true;
  };
  const start = (asked: boolean): Step => ({
    prompt: asked ? 'Centre of the polygon [Edge]' : tp('Number of sides <{0}>, or the centre of the polygon [Edge]', String(sides())), want: 'point',
    scalar: (n) => (setSides(n) ? start(true) : start(asked)),
    keywords: { E: edge, EDGE: edge },
    point: (c) => radius(c),
  });
  const radius = (c: Vec2): Step => {
    const circ = useCad.getState().polyCircum;
    const turn = (p: Vec2) => Math.atan2(p.y - c.y, p.x - c.x);
    const mode = (v: boolean) => (): Step => { useCad.setState({ polyCircum: v }); return radius(c); };
    const make = (r: number, a: number) => regularPolygon(c, sides(), r, a, circ);
    return {
      prompt: circ ? 'Circumscribed: radius to the middle of a side (a point or a value) [Inscribed]' : 'Inscribed: radius to a vertex (a point or a value) [Circumscribed]', want: 'point', base: c, lengthIsValue: true,
      keywords: { I: mode(false), INSCRIBED: mode(false), C: mode(true), CIRCUMSCRIBED: mode(true) },
      // Enter takes the way already chosen (as CAD's, where it answers the Inscribed / Circumscribed question): the step waits on.
      enter: () => radius(c),
      preview: (p) => (dist(c, p) > 1e-9 ? [make(dist(c, p), turn(p)), { type: 'line', a: c, b: p }] : []),
      point: async (p) => { if (dist(c, p) < 1e-9) return radius(c); await draw([make(dist(c, p), turn(p))]); return null; },
      value: async (r) => {
        if (!(r > 0)) return radius(c);
        const cur = useCad.getState().cursor;
        await draw([make(r, cur ? turn(cur) : 0)]);
        return null;
      },
    };
  };
  const edge = (): Step => ({
    prompt: 'First end of the edge', want: 'point',
    point: (a) => ({
      prompt: 'Second end of the edge (the polygon lies to its left)', want: 'point', base: a,
      preview: (b) => (dist(a, b) > 1e-9 ? [edgePolygon(a, b, sides())] : []),
      point: async (b) => { if (dist(a, b) < 1e-9) return null; await draw([edgePolygon(a, b, sides())]); return null; },
    }),
  });
  return start(false);
}

/** The arc that goes on from the last line's or arc's end, tangent to it: only its end point is picked. */
function arcContinued(): Step | null {
  const h = host();
  const k = h ? continuation(h.viewId) : null;
  if (!h || !k) { log('There is no line or arc to continue from.'); return null; }
  const unit = Math.hypot(k.dir.x, k.dir.y);
  return {
    prompt: 'End point (tangent to the last line or arc)', want: 'point', base: k.p,
    // The arc, with the tangent it leaves along drawn as a line, as the hint of what holds it.
    preview: (c) => {
      const hint: Shape = { type: 'line', a: k.p, b: { x: k.p.x + (k.dir.x / unit) * Math.max(dist(k.p, c) * 0.5, 0.05), y: k.p.y + (k.dir.y / unit) * Math.max(dist(k.p, c) * 0.5, 0.05) } };
      const t = arcTangent(k.p, k.dir, c);
      return t ? [{ type: 'arc', c: t.c, r: t.r, start: t.start, end: t.end }, hint] : [hint, { type: 'line', a: k.p, b: c }];
    },
    point: async (e) => {
      const t = arcTangent(k.p, k.dir, e);
      if (!t) { log('The end point lies on the tangent line.'); return null; }
      await draw([{ type: 'arc', c: t.c, r: t.r, start: t.start, end: t.end }], { tangentFrom: { ref: k.ref, p: k.p }, cw: t.cw });
      return null;
    },
  };
}

function arc(): Step {
  return {
    prompt: 'Start point [Tangent]', want: 'point',
    keywords: { T: () => arcContinued() },
    enter: () => arcContinued(),
    point: (a) => ({
      prompt: 'Point on the arc', want: 'point', base: a, preview: (c) => [{ type: 'line', a, b: c }],
      point: (m) => ({
        prompt: 'End point', want: 'point', base: m,
        preview: (c) => { const s = arcThrough(a, m, c); return s ? [s] : [{ type: 'line', a, b: c }]; },
        point: async (b) => { const s = arcThrough(a, m, b); if (s) await draw([s]); else log('The three points lie on a line.'); return null; },
      }),
    }),
  };
}

/** The selection a modify command works on: what is selected, else picked now (Enter when done). */
/** The selection, or the objects clicked one by one until Enter; then what to do with them. */
export function withSelection(then: (ids: string[]) => Next, extra?: () => Partial<Step>): Step | Promise<Step | null | void> | null | void {
  const sel = useUi.getState().selected;
  if (sel.length) return then(sel);
  // What a command adds while it selects (JOIN's tolerance typed, decision 998 stage 3): its prompt and a typed value.
  const more = (): Partial<Step> => { const x = extra?.() ?? {}; return { ...x, ...(x.value ? { value: (v: number) => { const r = x.value!(v); return r ?? collect(); } } : {}) }; };
  const collect = (): Step => ({
    prompt: `Select objects (${useUi.getState().selected.length} selected) [WPolygon/CPolygon], Enter when done`, want: 'select', ...more(),
    point: (p) => { const id = useCad.getState().host?.pickAny(p); if (id) select(id, true); return collect(); },
    keywords: { WP: () => selectPolygon(true, collect), CP: () => selectPolygon(false, collect) },
    enter: () => { const ids = useUi.getState().selected; if (!ids.length) return null; return then(ids); },
  });
  return collect();
}

/**
 * AutoCAD's WP and CP: the corners of a polygon clicked one by one, Enter
 * closes it and adds what it takes to the selection: wholly inside (window)
 * or touching it (crossing); then back to selecting.
 */
function selectPolygon(windowMode: boolean, back: () => Step): Step {
  const pts: Vec2[] = [];
  const name = windowMode ? 'Window polygon' : 'Crossing polygon';
  const next = (): Step => ({
    prompt: `${name}: next corner [Undo], Enter to close`, want: 'point', base: pts[pts.length - 1],
    preview: (c) => [{ type: 'polyline', pts: [...pts, c], closed: pts.length >= 2 }],
    point: (p) => { pts.push(p); return next(); },
    keywords: { U: () => { pts.pop(); return pts.length ? next() : back(); } },
    enter: () => {
      if (pts.length < 3) { log('A polygon needs three corners.'); return back(); }
      const ids = useCad.getState().host?.inRegion?.(lassoTest(pts, windowMode)) ?? [];
      const before = useUi.getState().selected;
      const all = [...new Set([...before, ...ids])];
      useUi.setState({ selected: all, selection: all[all.length - 1] ?? null });
      log(`${all.length - before.length} added.`);
      return back();
    },
  });
  return { prompt: `${name}: first corner`, want: 'point', point: (p) => { pts.push(p); return next(); } };
}

/** The marquee's contents selected in the host's view (it replaces the selection); how many. */
export function selectMarquee(m: Marquee, inRegion?: (takes: RegionTest) => string[]): number {
  const take = inRegion ?? useCad.getState().host?.inRegion;
  if (!take) return 0;
  const ids = idsInMarquee(m, useMarquee.getState().crossing, take);
  useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
  return ids.length;
}

/**
 * MARQUEE (forum topic 488, decision 3131): a rectangle by two corners, or a polygon (P) closed with Enter or a click on its first
 * corner, that stays on the view and selects what is in it: wholly inside (I), or touching it (C); Clear (X) takes it away.
 */
function marquee(): Step {
  const crossing = () => useMarquee.getState().crossing;
  const done = (poly: Vec2[], rect: boolean): Next => {
    const h = host();
    if (!h) return null;
    if (!hasArea(poly)) { log('A marquee needs an area.'); return null; }
    const m = { viewId: h.viewId, poly, rect };
    setMarquee(m);
    log(`Marquee: ${selectMarquee(m, h.inRegion?.bind(h))} selected.`);
    return null;
  };
  const mode = (on: boolean) => (): Next => { useMarquee.setState({ crossing: on }); log(on ? 'Marquee: what touches it.' : 'Marquee: what lies wholly inside it.'); return marquee(); };
  const keywords: Record<string, () => Next> = {
    P: () => polygon(), POLYGON: () => polygon(),
    C: mode(true), CROSSING: mode(true), I: mode(false), INSIDE: mode(false),
    X: () => { clearMarquee(); log('Marquee cleared.'); return null; }, CLEAR: () => { clearMarquee(); log('Marquee cleared.'); return null; },
  };
  const polygon = (): Step => {
    const pts: Vec2[] = [];
    const next = (): Step => ({
      prompt: 'Marquee: next corner [Undo], Enter to close', want: 'point', base: pts[pts.length - 1],
      preview: (c) => [{ type: 'polyline', pts: [...pts, c], closed: pts.length >= 2 }],
      point: (p) => {
        // A click on the first corner closes it.
        const px = useCad.getState().host?.pxPerMetre?.() ?? 0;
        if (pts.length >= 3 && px > 0 && dist(p, pts[0]) * px < 6) return done(pts, false);
        pts.push(p);
        return next();
      },
      keywords: { U: () => { pts.pop(); return pts.length ? next() : polygon(); }, UNDO: () => { pts.pop(); return pts.length ? next() : polygon(); } },
      enter: () => (pts.length >= 3 ? done(pts, false) : (log('A polygon needs three corners.'), next())),
    });
    return { prompt: 'Marquee: first corner of the polygon', want: 'point', point: (p) => { pts.push(p); return next(); } };
  };
  return {
    prompt: `Marquee: first corner [Polygon/${crossing() ? 'Inside' : 'Crossing'}/Clear]`, want: 'point', keywords,
    hint: crossing() ? 'Marquee: takes what touches it · P polygon · I inside · X clears it' : 'Marquee: takes what lies wholly inside it · P polygon · C crossing · X clears it',
    point: (a) => ({ prompt: 'Marquee: other corner', want: 'point', base: a, rect: 'MARQUEE', preview: (c) => [{ type: 'polyline', pts: rectPoly(a, c), closed: true }], point: (b) => done(rectPoly(a, b), true) }),
  };
}

/** What the ids look like in the view: every shape of each (an element's outline in plan), else a drafted shape's first. */
export const shapesOf = (ids: string[]): Shape[] => {
  const h = useCad.getState().host;
  if (!h) return [];
  return ids.flatMap((id) => { const o = h.outlinesOf?.(id); if (o?.length) return o; const s = h.shapeOf(id); return s ? [s] : []; });
};
export const moved = (s: Shape, d: Vec2): Shape => {
  const m = (p: Vec2) => ({ x: p.x + d.x, y: p.y + d.y });
  switch (s.type) {
    case 'line': return { ...s, a: m(s.a), b: m(s.b) };
    case 'polyline': case 'spline': return { ...s, pts: s.pts.map(m) };
    default: return { ...s, c: m(s.c) };
  }
};

/** In a section or an elevation, the view's frame for element.transform: its points are the view's, the model's elements move in the model (decision 453). */
export function frameArg(at: Vec2): { frame?: ViewFrame } {
  const f = useCad.getState().host?.frameAt?.(at);
  return f ? { frame: f } : {};
}

function moveOrCopy(copy: boolean): Step | null | void | Promise<Step | null | void> {
  // An edge, a corner or a line across a face picked in 3D: MOVE moves it, the faces round it following (docs/plan-studio-move-edges.md S3).
  const sub = useSubPick.getState().picked;
  if (!copy && in3dModel() && movable(sub) && subMoveHook.start) { void subMoveHook.start(sub); return null; }
  // In the 3D view, a move in 3D snapped to the bodies (docs/plan-3d-modelling.md, report #104): Move3D.tsx takes it.
  // A sketch's work plane open, or only drafted shapes selected: the plane's own move (decision 375).
  if (in3dModel()) return withSelection((ids) => { if (!draftsOnly(ids)) { beginMove3d(ids, copy); return null; } return moveOnPlane(copy, ids); });
  return withSelection((ids) => moveOnPlane(copy, ids));
}

/**
 * MOVEEDGE / MOVEVERTEX (Rhino's MoveEdge, decision 4436): what is picked moved at once; else the selection filter opened with Edges
 * and Vertices on, and the move begun as soon as one is picked.
 */
function moveSub(): null {
  const sub = useSubPick.getState().picked;
  if (movable(sub) && subMoveHook.start) { void subMoveHook.start(sub); return null; }
  useUi.setState({ view: '3d', tool: null });
  const f = useSubPick.getState().filter;
  setSubFilter({ open: true, edges: true, vertices: true, faces: f.faces, boundaries: f.boundaries });
  useSubPick.setState({ moveNext: true });
  notify('Pick an edge, a vertex or a line across a face: it moves at once.');
  return null;
}

/** Whether a move is the 3D view's own: in 3D, no sketch's work plane open. */
const in3dModel = () => useUi.getState().view === '3d' && !sketchPlaneOpen();
/** Drafted shapes and annotations only: they lie on their view's plane. */
const draftsOnly = (ids: readonly string[]) => { const nodes = useSession.getState().nodes; return ids.every((id) => nodes.get(id)?.type === 'IfcAnnotation'); };

/** Whether every id is a linear or aligned dimension string (not an angle, a level…). */
const onlyDimensionStrings = (ids: readonly string[]) => {
  const nodes = useSession.getState().nodes;
  return ids.length > 0 && ids.every((id) => { const n = nodes.get(id); return n?.type === 'IfcAnnotation' && n.props.predefinedType === 'DIMENSION' && !n.props.dimKind; });
};

/** What the banner says while MOVE or COPY waits: how to switch to the other (forum topic 435: Ctrl+D moves, Ctrl+Shift+D copies). */
export const moveHint = (copy: boolean): string => copy
  ? 'Copy: click where each copy goes · C, Enter moves instead · Enter or Esc ends'
  : 'Move: click where it goes · C, Enter copies instead (Ctrl+Shift+D starts Copy) · Esc cancels';

function moveOnPlane(copyFirst: boolean, ids: string[]): Step {
  // C switches between moving and copying at either step, as ROTATE's [Copy] does (forum topic 435, decision 2290).
  let copy = copyFirst;
  const flag = () => `[Copy] (Copy: ${copy ? 'yes' : 'no'})`;
  // Only dimension strings selected (forum topic 415, D3): a distance typed moves their lines off what they measure, square to
  // them, the measured points staying (a chain of a group with the chains beyond it).
  const dims = onlyDimensionStrings(ids);
  const first = (): Step => {
    const toggle = () => { copy = !copy; return first(); };
    return {
      prompt: dims ? `Base point, or a distance off what they measure ${flag()}` : `Base point ${flag()}`, want: 'point', hint: moveHint(copy),
      keywords: { C: toggle, COPY: toggle },
      ...(dims && !copy ? { value: async (n: number) => { await execute('drafting.offsetDimensions', { ids, distance: n }); return null; } } : {}),
      point: (base) => {
        // What is moved, where it is now: the ghost left at the start, and what the preview carries.
        const ghost = shapesOf(ids);
        const again = () => { copy = !copy; return second(); };
        const second = (): Step => ({
          prompt: `${copy ? 'Second point (Enter to finish)' : 'Second point'} ${flag()}`, want: 'point', base, trace: ghost, hint: moveHint(copy),
          preview: (c) => ghost.map((s) => moved(s, { x: c.x - base.x, y: c.y - base.y })),
          point: async (p) => {
            await execute('element.transform', { ids, op: copy ? 'copy' : 'move', by: [p.x - base.x, p.y - base.y], at: [p.x, p.y], ...frameArg(base) });
            return copy ? second() : null;
          },
          keywords: { C: again, COPY: again },
          enter: () => null,
        });
        return second();
      },
    };
  };
  return first();
}

/** The UCS's X axis in the plan (degrees), for a typed direction; 0 outside a plan. */
const ucsDegrees = (): number => (useCad.getState().host?.isPlan?.() ? ucsOf(useLocation.getState().loc)?.angle ?? 0 : 0);

/**
 * ROTATE: the base point (the hinge), then the angle (typed, or a point: measured from X), with the keywords
 * [Reference/Copy] as AutoCAD's. Reference: the hinge, a point (or a typed angle) giving the reference direction,
 * then a point (or a typed angle) giving the new one; the turn is the difference. Copy turns a copy and leaves the
 * originals. Either way the selection turns in the preview and the angle shows at the cursor.
 */
function rotate(startWith: 'angle' | 'reference' = 'angle', copyFirst = false): Step | null | void | Promise<Step | null | void> {
  let copy = copyFirst;
  return withSelection((ids) => ({
    // In the 3D view the gizmo's rings stand on the selection too: a ring chosen (a click, or X, Y, Z) turns it (Gizmo3D.tsx).
    ...(in3dModel() && !draftsOnly(ids) ? { prompt: GIZMO_PROMPT, gizmo: copyFirst ? 'rotate-copy' as const : 'rotate' as const } : { prompt: 'Base point' }),
    want: 'point',
    point: (c) => {
      const ghost = shapesOf(ids);
      const go = async (deg: number) => {
        await execute('element.transform', { ids, op: 'rotate', center: xy(c), angle: deg, ...(copy ? { copy: true } : {}), ...frameArg(c) });
        return null;
      };
      const turnPreview = (deg: number): Shape[] => ghost.map((g) => rotatedShape(g, c, deg));
      const readout = (deg: number) => (cursor: Vec2) => [{ at: cursor, text: `∠ ${fmt(normalizeTurn(deg))}°` }];
      const flag = () => `Copy: ${copy ? 'yes' : 'no'}`;
      const keywords = (): Record<string, () => Next> => ({ R: () => reference(), C: () => { copy = !copy; return angle(); } });
      // The new direction, after a reference direction (an angle in degrees from +X in the plan).
      const target = (ref: number): Step => ({
        prompt: 'New direction (a point or an angle)', want: 'point', base: c,
        preview: (p) => [{ type: 'line', a: c, b: p }, ...turnPreview(rotationFromReference(c, ref, p))],
        labels: (p) => readout(rotationFromReference(c, ref, p))(p),
        scalar: (n) => go(rotationFromReference(c, ref, n, ucsDegrees())),
        point: (p) => go(rotationFromReference(c, ref, p)),
      });
      const reference = (): Step => ({
        prompt: 'Reference direction (a point, or an angle)', want: 'point', base: c,
        preview: (p) => [{ type: 'line', a: c, b: p }],
        scalar: (n) => target(directionFrom(c, n, ucsDegrees())),
        point: (p) => target(directionOf(c, p)),
      });
      // The ribbon's Rotate: hinge → reference point → target point; an angle typed at the reference step is the turn itself.
      const hingeFirst = (): Step => ({
        prompt: `Reference point (or a rotation angle) [Copy] (${flag()})`, want: 'point', base: c,
        preview: (p) => [{ type: 'line', a: c, b: p }],
        scalar: go, point: (p) => target(directionOf(c, p)),
        keywords: { C: () => { copy = !copy; return hingeFirst(); } },
      });
      if (startWith === 'reference') return hingeFirst();
      const angle = (): Step => ({
        prompt: `Angle (degrees, or a point) [Reference/Copy] (${flag()})`, want: 'point', base: c,
        preview: (p) => [{ type: 'line', a: c, b: p }, ...turnPreview(directionOf(c, p))],
        labels: (p) => readout(directionOf(c, p))(p),
        scalar: go, point: (p) => go(directionOf(c, p)), keywords: keywords(),
      });
      return angle();
    },
  }));
}

function mirror(): Step | null | void | Promise<Step | null | void> {
  let erase = false;
  return withSelection((ids) => ({
    prompt: 'First point of the mirror line', want: 'point',
    point: (a) => {
      const second = (): Step => ({
        prompt: `Second point [Erase source: ${erase ? 'yes' : 'no'}]`, want: 'point', base: a, preview: (p) => [{ type: 'line', a, b: p }],
        point: async (b) => { await execute('element.transform', { ids, op: 'mirror', a: xy(a), b: xy(b), copy: !erase, ...frameArg(a) }); return null; },
        keywords: { E: () => { erase = !erase; return second(); } },
      });
      return second();
    },
  }));
}

function scale(): Step | null | void | Promise<Step | null | void> {
  return withSelection((ids) => ({
    prompt: 'Base point', want: 'point',
    point: (c) => ({ prompt: 'Scale factor', want: 'none', base: c, scalar: async (k) => { await execute('drafting.transform', { ids, op: 'scale', center: xy(c), factor: k }); return null; } }),
  }));
}

function erase(): Step | null | void | Promise<Step | null | void> {
  return withSelection(async (ids) => { await deleteElements(ids); select(null); return null; });
}

/**
 * OFFSET (O): a distance typed (the project's unit) or Through a point; then, again and again until Enter or Escape,
 * the shape to offset and the side it goes (lines, polylines and rectangles with mitred corners, circles, arcs). A wall, a
 * beam or a strip footing picked in a plan is copied parallel (a curved one concentric: element.offset), the distance from
 * its axis, or between its faces (Axis/Face).
 */
function offset(): Step {
  const through = () => useCad.getState().offsetThrough;
  const fromWord = () => (useCad.getState().offsetFrom === 'face' ? 'Face' : 'Axis');
  const setFrom = (from: 'axis' | 'face') => () => { useCad.setState({ offsetFrom: from }); return pickStep(); };
  const pickStep = (): Step => ({
    prompt: through()
      ? `Pick a line or an element to offset (through a point; type a distance to give one) [Axis/Face: ${fromWord()}]`
      : `Pick a line or an element to offset (distance ${len(useCad.getState().offset)}; type a distance to change) [Through/Axis/Face: ${fromWord()}]`,
    want: 'pick',
    value: (d) => { if (d > 0) useCad.setState({ offset: d, offsetThrough: false }); return pickStep(); },
    keywords: {
      T: () => { useCad.setState({ offsetThrough: !through() }); return pickStep(); }, THROUGH: () => { useCad.setState({ offsetThrough: !through() }); return pickStep(); },
      A: setFrom('axis'), AXIS: setFrom('axis'), F: setFrom('face'), FACE: setFrom('face'),
    },
    pick: (hit) => ({
      prompt: through() ? 'Through which point?' : 'Which side?', want: 'point',
      point: async (side) => {
        await execute('drafting.offset', { id: hit.id, side: xy(side), ...(through() ? { through: true } : { distance: useCad.getState().offset }) });
        return pickStep();
      },
    }),
    pickElement: (id) => {
      if (!isEditableLine(id)) { log('Offset takes drafted lines, walls, beams, strip footings, railings, MEP runs, paths and roads.'); return pickStep(); }
      return {
        prompt: through() ? 'Through which point?' : 'Which side?', want: 'point',
        point: async (side) => {
          const s = useCad.getState();
          await execute('element.offset', { id, side: xy(side), ...(through() ? { through: true } : { distance: s.offset, from: s.offsetFrom }) });
          return pickStep();
        },
      };
    },
    enter: () => null,
  });
  return pickStep();
}

/**
 * TRIM and EXTEND: drafted lines, cut at or carried on to the lines that cross them. A wall picked in a plan is trimmed at the
 * walls that cross it, or carried on to the first ahead (architecture.trimWall, extendWall; with none ahead, to the nearest
 * wall's line carried on); other elements take Trim/Extend elements (TRIMEXTEND), which brings them to a boundary picked
 * first. Boundary (forum topic 235) is that: a boundary of any kind first, then lines and elements brought to its line.
 */
function trimOrExtend(kind: 'trim' | 'extend'): Step {
  let eraseUncrossed = kind === 'trim';
  const step = (): Step => ({
    prompt: kind === 'trim'
      ? `Pick the piece to cut away [Boundary / Erase uncrossed: ${eraseUncrossed ? 'On' : 'Off'}] (Enter to finish)`
      : 'Pick the end to extend [Boundary] (Enter to finish)',
    want: 'pick',
    keywords: kind === 'trim'
      ? { B: () => trimExtendElements(), BOUNDARY: () => trimExtendElements(), E: () => { eraseUncrossed = !eraseUncrossed; return step(); }, ERASE: () => { eraseUncrossed = !eraseUncrossed; return step(); } }
      : { B: () => trimExtendElements(), BOUNDARY: () => trimExtendElements() },
    pick: async (hit, at) => {
      await execute(`drafting.${kind}`, kind === 'trim' ? { id: hit.id, at: xy(at), deleteIfNoCrossing: eraseUncrossed } : { id: hit.id, at: xy(at) });
      return step();
    },
    // The piece cut away, or the end carried on, in halftone before the click (forum topic 421, decision 1792).
    outcome: (at) => {
      const u = pickedAt(at);
      if (!u) return null;
      if ('hit' in u) return { command: `drafting.${kind}`, args: kind === 'trim' ? { id: u.hit.id, at: xy(at), deleteIfNoCrossing: eraseUncrossed } : { id: u.hit.id, at: xy(at) } };
      return nodeOf(u.element)?.type === 'IfcWall' ? { command: `architecture.${kind}Wall`, args: { id: u.element, at: xy(at) } } : null;
    },
    pickElement: async (id, at) => {
      if (nodeOf(id)?.type === 'IfcWall') await execute(`architecture.${kind}Wall`, { id, at: xy(at) });
      else log('Other elements are trimmed or extended to a boundary: Trim/Extend elements (TRIMEXTEND).');
      return step();
    },
    enter: () => null,
  });
  return step();
}

// ─── Edits on elements (audit 2026-11-15, §6) ──────────────────────────────

const nodeOf = (id: string) => useSession.getState().nodes.get(id);
/** The elements cut by a line in plan: floors and ceilings (architecture.splitOutline, trimOutline). */
const OUTLINE_CLASSES = ['IfcSlab', 'LapinCeiling'];
/** Roofs, drawn rooms, platforms and a terrain's parcel: cut by a line too (element.splitOutline, trimOutline; audit §15). */
const isOtherOutline = (id: string) => {
  const n = nodeOf(id);
  if (!n) return false;
  const has = (k: string) => Array.isArray(n.props[k]);
  return (['IfcRoof', 'IfcSpace', 'IfcEarthworksCut'].includes(n.type) && has('contour') && !has('path')) || (n.type === 'IfcGeographicElement' && has('parcel'));
};
const isOutlineElement = (id: string) => OUTLINE_CLASSES.includes(nodeOf(id)?.type ?? '') || isOtherOutline(id);
/** The command that cuts an outline element by a line: architecture's for floors and ceilings, the platform's for the rest. */
const outlineCommand = (id: string, kind: 'split' | 'trim') => (OUTLINE_CLASSES.includes(nodeOf(id)?.type ?? '') ? `architecture.${kind}Outline` : `element.${kind}Outline`);
/** Walls, beams, strip footings: elements along an axis (element.split, trimExtend, offset). */
const isAxisElement = (id: string) => { const n = nodeOf(id); return !!n && isPathElement(n.props); };
/** Railings, MEP runs, paths and roads, retaining walls and ditches: elements along a polyline (element.split, trimExtend, offset; audit §15). */
const LINE_CLASSES = ['LapinRailing', 'IfcPipeSegment', 'IfcDuctSegment', 'IfcCableSegment'];
const isLineElement = (id: string) => {
  const n = nodeOf(id);
  if (!n) return false;
  return (LINE_CLASSES.includes(n.type) && Array.isArray(n.props.points)) || Array.isArray(n.props.path);
};
/** What Split, Trim/Extend and Offset take by its line: an axis or a polyline. */
export const isEditableLine = (id: string) => isAxisElement(id) || isLineElement(id);

/**
 * The straight line of an element nearest the pick, as a boundary (forum topic 235): a railing's, a path's or an MEP run's
 * segment, else its lines in the view (a grid axis, a floor's or a column's edge).
 */
function elementLine(id: string, at: Vec2): [Vec2, Vec2] | null {
  const n = nodeOf(id);
  const run = n && (Array.isArray(n.props.points) ? n.props.points : Array.isArray(n.props.path) ? n.props.path : null);
  const pts = (run ?? []).map((p: unknown) => pt(p)).filter((p: Vec2 | null): p is Vec2 => !!p);
  const shapes: Shape[] = pts.length >= 2 ? [{ type: 'polyline', pts, closed: false }] : cadHost()?.outlinesOf?.(id) ?? [];
  return nearestLine(shapes, at);
}

/** The straight axis of an element, as two points (none when it is curved). */
function straightAxis(id: string): [Vec2, Vec2] | null {
  const n = nodeOf(id);
  const a = pt(n?.props.start), b = pt(n?.props.end);
  return a && b && !Number(n?.props.arc) ? [a, b] : null;
}

export type DraftBoundary = { line: number[][] } | { arc: { c: number[]; r: number } };

/** A drafted shape as the line or circle an element is brought to: a line, a polyline's segment nearest the pick, a circle or an arc's circle. */
export function draftBoundary(shape: Shape, at: Vec2): DraftBoundary {
  if (shape.type === 'line') return { line: [xy(shape.a), xy(shape.b)] };
  // An ellipse (audit S4): the chord of it nearest the pick, as a polyline's segment.
  if (shape.type === 'ellipse') return draftBoundary({ type: 'polyline', pts: ellipsePoints(shape), closed: false }, at);
  if (shape.type === 'spline') return draftBoundary({ type: 'polyline', pts: splinePoints(shape.pts, shape.closed), closed: false }, at);
  if (shape.type === 'polyline') {
    const n = shape.pts.length, count = shape.closed ? n : n - 1;
    let best = 0, bestD = Infinity;
    for (let i = 0; i < count; i++) {
      const a = shape.pts[i], b = shape.pts[(i + 1) % n];
      const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy;
      const t = l2 > 0 ? Math.max(0, Math.min(1, ((at.x - a.x) * dx + (at.y - a.y) * dy) / l2)) : 0;
      const d = Math.hypot(a.x + dx * t - at.x, a.y + dy * t - at.y);
      if (d < bestD) { bestD = d; best = i; }
    }
    return { line: [xy(shape.pts[best]), xy(shape.pts[(best + 1) % n])] };
  }
  return { arc: { c: xy(shape.c), r: shape.r } };
}

const faceWord = () => ({ axis: 'Axis', near: 'Near face', far: 'Far face' })[useCad.getState().trimFace];
const faceKeys = (back: () => Step): Record<string, () => Next> => {
  const set = (trimFace: 'axis' | 'near' | 'far') => () => { useCad.setState({ trimFace }); return back(); };
  return { A: set('axis'), AXIS: set('axis'), N: set('near'), NEAR: set('near'), F: set('far'), FAR: set('far') };
};

/**
 * TRIMEXTEND (TE; Modify → Trim/Extend elements), Revit's Trim/Extend: the boundary first (a wall's, beam's or footing's axis,
 * or its face near or far from the part kept; a grid axis, a railing's or a path's segment, an element's edge; or a drafted
 * line or arc), then, again and again until Enter, the elements and drafted lines to bring to it, each clicked on the part to
 * keep. The boundary's line runs on past its ends (forum topic 235): what does not meet it as it lies is carried on to its
 * line. A wall, beam or strip footing has the end on the other side (or the end nearer it) moved to the boundary, curved ones
 * round their circle (element.trimExtend); a drafted line or an open polyline likewise (drafting.trimExtend); a floor or
 * ceiling is cut along a straight boundary, the side clicked kept (architecture.trimOutline).
 */
function trimExtendElements(): Step {
  const faceOf = (boundary: { boundary: string } | DraftBoundary) => ('boundary' in boundary ? { face: useCad.getState().trimFace } : {});
  const target = (boundary: { boundary: string } | DraftBoundary, line: [Vec2, Vec2] | null): Step => ({
    prompt: `Pick an element or a line to trim or extend, on the part to keep [Axis/Near/Far: ${faceWord()}] (Enter to finish)`, want: 'pick',
    keywords: faceKeys(() => target(boundary, line)),
    // What the click brings to the boundary, in halftone first (decision 1792): the same commands as the click's.
    outcome: (at) => {
      const u = pickedAt(at);
      if (!u) return null;
      if ('hit' in u) return u.hit.shape.type === 'line' || (u.hit.shape.type === 'polyline' && !u.hit.shape.closed) ? { command: 'drafting.trimExtend', args: { id: u.hit.id, at: xy(at), ...boundary, ...faceOf(boundary) } } : null;
      const id = u.element;
      if (isOutlineElement(id)) return line ? { command: outlineCommand(id, 'trim'), args: { id, a: xy(line[0]), b: xy(line[1]), keep: xy(at) } } : null;
      return isEditableLine(id) ? { command: 'element.trimExtend', args: { id, at: xy(at), ...boundary, ...faceOf(boundary) } } : null;
    },
    pick: async (hit, at) => {
      if (hit.shape.type === 'line' || (hit.shape.type === 'polyline' && !hit.shape.closed)) await execute('drafting.trimExtend', { id: hit.id, at: xy(at), ...boundary, ...faceOf(boundary) });
      else log('Drafted lines and open polylines are trimmed or extended to a boundary; pick an element, or a line.');
      return target(boundary, line);
    },
    pickElement: async (id, at) => {
      if (isOutlineElement(id)) {
        if (line) await execute(outlineCommand(id, 'trim'), { id, a: xy(line[0]), b: xy(line[1]), keep: xy(at) });
        else log('An outline (a floor, a ceiling, a roof, a room, a platform, a parcel) is trimmed by a straight boundary.');
      } else if (isEditableLine(id)) {
        await execute('element.trimExtend', { id, at: xy(at), ...boundary, ...faceOf(boundary) });
      } else log('Trim/Extend takes walls, beams, strip footings, railings, MEP runs, paths, roads, floors, ceilings, roofs, rooms, platforms and parcels.');
      return target(boundary, line);
    },
    element: () => { log('Pick it in a plan, on the part to keep.'); return target(boundary, line); },
    enter: () => null,
  });
  const first = (): Step => ({
    prompt: `Pick the boundary: an element, a grid axis, or a drafted line or arc [Axis/Near/Far: ${faceWord()}]`, want: 'pick',
    keywords: faceKeys(first),
    pick: (hit, at) => {
      const b = draftBoundary(hit.shape, at);
      return target(b, 'line' in b ? [pt(b.line[0])!, pt(b.line[1])!] : null);
    },
    pickElement: (id, at) => {
      if (isAxisElement(id)) return target({ boundary: id }, straightAxis(id));
      // Anything else by its straight line nearest the pick: a grid axis, a railing's segment, an edge.
      const l = elementLine(id, at);
      if (!l) { log('A boundary is a wall, a beam, a strip footing, a grid axis, an element\'s straight edge, or a drafted line or arc.'); return first(); }
      return target({ line: [xy(l[0]), xy(l[1])] }, l);
    },
    enter: () => null,
  });
  return first();
}

/**
 * SPLITELEMENT (SPLIT; Modify → Split element): a wall, a beam or a strip footing clicked where it is to be cut becomes two
 * (element.split; the first keeps its GlobalId, the second is a copy of it, the openings on the part they fall on); with
 * Intersection, where another element or a drafted line crosses it. A floor or a ceiling is cut along a line of two points
 * (architecture.splitOutline; the part clicked keeps its GlobalId). Again and again until Enter.
 */
function splitElement(): Step {
  let atCrossing = false;
  const toggle = (on: boolean) => () => { atCrossing = on; return first(); };
  const first = (): Step => ({
    prompt: atCrossing
      ? 'Pick the element to split where something crosses it [Point] (Enter to finish)'
      : 'Click the element where to split it [Intersection] (Enter to finish)',
    want: 'pick', snap: true, elementsFirst: (id) => isOutlineElement(id) || isEditableLine(id),
    keywords: { I: toggle(true), INTERSECTION: toggle(true), P: toggle(false), POINT: toggle(false) },
    pick: () => { log('Pick a wall, a beam, a strip footing, a floor or a ceiling.'); return first(); },
    pickElement: async (id, at) => {
      if (isOutlineElement(id)) return splitLine(id, at);
      if (!isEditableLine(id)) { log('Split takes walls, beams, strip footings, railings, MEP runs, paths, roads, floors, ceilings, roofs, rooms and platforms.'); return first(); }
      if (atCrossing) return crossing(id, at);
      await execute('element.split', { id, at: xy(at) });
      return first();
    },
    enter: () => null,
  });
  const crossing = (id: string, at: Vec2): Step => ({
    prompt: 'Pick what crosses it: an element, or a drafted line or arc', want: 'pick',
    pick: async (hit, p) => { await execute('element.split', { id, at: xy(at), ...draftBoundary(hit.shape, p) }); return first(); },
    pickElement: async (other) => { await execute('element.split', { id, at: xy(at), with: other }); return first(); },
    enter: () => first(),
  });
  const splitLine = (id: string, keep: Vec2): Step => ({
    prompt: 'First point of the split line', want: 'point',
    point: (a) => ({
      prompt: 'Second point', want: 'point', base: a,
      preview: (c) => [{ type: 'line', a, b: c }],
      point: async (b) => { await execute(outlineCommand(id, 'split'), { id, a: xy(a), b: xy(b), keep: xy(keep) }); return first(); },
    }),
  });
  return first();
}

/**
 * FILLET (F) and CHAMFER: two drafted lines, as CAD has it; or two walls (a curved wall between them, or a straight one,
 * both trimmed or carried on to it: architecture.filletWalls), or a railing's two segments or two railings (made one round
 * the corner: architecture.filletRailings). A fillet's radius on walls is their axis's, or the inside or outside face's of
 * the bend (Axis/Inside/Outside); walls or railings that differ are filleted with the first one's when Yes is answered.
 */
function corner(kind: 'fillet' | 'chamfer', connect = false): Step {
  const fillet = kind === 'fillet';
  // CONNECT is FILLET with a radius of nothing (report #320, decision 3716): each piece cut back or carried on to where they cross,
  // the remembered radius untouched; Combine (C) then joins the two into one polyline.
  let combine = false;
  const size = () => (connect ? 0 : fillet ? useCad.getState().radius : useCad.getState().chamfer);
  const classOf = (id: string) => useSession.getState().nodes.get(id)?.type;
  const lineWord = () => ({ axis: 'Axis', inside: 'Inside', outside: 'Outside' })[useCad.getState().filletLine];
  const kinds: Record<string, 'Walls' | 'Railings'> = { IfcWall: 'Walls', LapinRailing: 'Railings' };
  const elementCorner = (a: string, atA: Vec2 | null): Next => {
    const what = kinds[classOf(a) ?? ''];
    if (!what || (connect && what !== 'Walls')) { log(connect ? 'Connect takes two lines or two walls.' : 'Fillet and chamfer take two lines, two walls or a railing.'); return first(); }
    const send = async (b: string, atB: Vec2 | null, matchFirst = false): Promise<Step | null> => {
      if (kinds[classOf(b) ?? ''] !== what) { log(what === 'Walls' ? 'Pick another wall.' : 'Pick the railing again on another segment, or another railing.'); return second; }
      const args = argsFor(b, atB);
      if (matchFirst) args.matchFirst = true;
      const done = await execute(`architecture.${kind}${what}`, args);
      const error = useSession.getState().error ?? '';
      // Of other types or heights (designs): Yes takes the first one's.
      if (done == null && !matchFirst && / differ /.test(error)) {
        const yes = () => send(b, atB, true);
        return { prompt: what === 'Walls' ? 'The walls differ: take the first wall\'s? [Yes/No]' : 'The railings differ: take the first railing\'s? [Yes/No]', want: 'none', keywords: { Y: yes, YES: yes, N: () => null, NO: () => null }, enter: yes };
      }
      return null;
    };
    const argsFor = (b: string, atB: Vec2 | null): Record<string, unknown> => {
      const args: Record<string, unknown> = { a, b, ...(atA ? { atA: xy(atA) } : {}), ...(atB ? { atB: xy(atB) } : {}), ...(fillet ? { radius: size() } : { distance: size() }) };
      if (what === 'Walls' && fillet) args.line = connect ? 'axis' : useCad.getState().filletLine;
      return args;
    };
    const second: Step = {
      prompt: what === 'Walls' ? 'Second wall' : 'The railing\'s other segment, or another railing', want: 'pick',
      elementsFirst: (id) => kinds[classOf(id) ?? ''] === what,
      // The corner made, in halftone before the click (decision 1792).
      outcome: (at) => {
        const u = pickedAt(at);
        return u && 'element' in u && kinds[classOf(u.element) ?? ''] === what ? { command: `architecture.${kind}${what}`, args: argsFor(u.element, at) } : null;
      },
      pick: () => { log(what === 'Walls' ? 'Pick another wall.' : 'Pick a railing.'); return second; },
      pickElement: (b, atB) => send(b, atB),
      element: (b) => send(b, null),
    };
    return second;
  };
  // The Polyline option (P, as CAD's FILLET P; decision 998, stage 3): every corner of one polyline at once.
  const whole = (): Step => ({
    prompt: fillet ? tp('The polyline whose every corner is rounded (radius {0})', len(size())) : tp('The polyline whose every corner is cut (distance {0})', len(size())),
    want: 'pick',
    value: (v) => { if (v > 0) useCad.setState(fillet ? { radius: v } : { chamfer: v }); return whole(); },
    pick: async (hit) => {
      if (hit.shape.type !== 'polyline') { log('Pick a polyline.'); return whole(); }
      const r = await execute(`drafting.${kind}`, fillet ? { a: hit.id, polyline: true, radius: size() } : { a: hit.id, polyline: true, d1: size(), d2: size() }) as { filleted?: number; chamfered?: number; skipped?: number } | null;
      if (r) log(fillet ? tp('{0} corners filleted, {1} skipped (too short for the radius).', String(r.filleted ?? 0), String(r.skipped ?? 0)) : tp('{0} corners chamfered, {1} skipped (too short for the distance).', String(r.chamfered ?? 0), String(r.skipped ?? 0)));
      else { const e = useSession.getState().error; if (e) log(e); }
      return null;
    },
  });
  const first = (): Step => ({
    prompt: connect
      ? `First line or wall, on the part to keep [Combine: ${combine ? 'Yes' : 'No'}]`
      : fillet
      ? `First line, wall or railing (radius ${len(size())}; type a value to change) [Polyline/Axis/Inside/Outside: ${lineWord()}]`
      : `First line, wall or railing (distance ${len(size())}; type a value to change) [Polyline]`,
    want: 'pick',
    // A terrain or an orthophoto under the click never takes it: the walls and railings under it do (forum topic 643).
    elementsFirst: (id) => classOf(id) != null && classOf(id)! in kinds,
    value: (v) => { if (!connect && v >= 0) useCad.setState(fillet ? { radius: v } : { chamfer: v }); return first(); },
    keywords: connect ? { C: () => { combine = !combine; return first(); }, COMBINE: () => { combine = !combine; return first(); } } : fillet ? {
      A: () => { useCad.setState({ filletLine: 'axis' }); return first(); }, AXIS: () => { useCad.setState({ filletLine: 'axis' }); return first(); },
      I: () => { useCad.setState({ filletLine: 'inside' }); return first(); }, INSIDE: () => { useCad.setState({ filletLine: 'inside' }); return first(); },
      O: () => { useCad.setState({ filletLine: 'outside' }); return first(); }, OUTSIDE: () => { useCad.setState({ filletLine: 'outside' }); return first(); },
      P: whole, POLYLINE: whole,
    } : { P: whole, POLYLINE: whole },
    pick: (a, atA) => {
      const argsFor = (b: string, atB: Vec2) => {
        const s = useCad.getState();
        return fillet ? { a: a.id, atA: xy(atA), b, atB: xy(atB), radius: connect ? 0 : s.radius } : { a: a.id, atA: xy(atA), b, atB: xy(atB), d1: s.chamfer, d2: s.chamfer };
      };
      return {
        prompt: 'Second line', want: 'pick',
        // The arc (or the chamfer's line) and both lines brought to it, in halftone before the click (decision 1792).
        outcome: (at) => { const u = pickedAt(at); return u && 'hit' in u ? { command: `drafting.${kind}`, args: argsFor(u.hit.id, at) } : null; },
        pick: async (b, atB) => {
          const done = await execute(`drafting.${kind}`, argsFor(b.id, atB));
          if (connect && combine && done !== null && a.id !== b.id) {
            const r = await execute('drafting.join', { ids: [a.id, b.id] }) as { joined?: number } | null;
            log(r?.joined ? 'Combined into one polyline.' : 'The two did not meet end to end: they were connected, not combined.');
          }
          return null;
        },
      };
    },
    pickElement: (id, at) => elementCorner(id, at),
    element: (id) => elementCorner(id, null),
  });
  return first();
}

/** HATCH's units as the prompt says them: the pattern's own, on paper (Drafting) or real size (report #157, decision 1263). */
const UNITS_WORD = { '': "pattern's", paper: 'drafting', model: 'real size' } as const;

/**
 * HATCH: a click inside an area fills the closed outline around it, the hatch then following that outline and its islands as they
 * are edited (GitHub issue 91, report #161, decision 1260); or Draw (D) takes its outline by points (forum, decision 1261): a closed
 * polyline carrying the hatch, its sides hidden, reshaped by its grips. Units (U) turns the size between the pattern's own,
 * Drafting (the same on paper at every scale) and Real size (following the view's scale).
 */
function hatch(byPoints = false): Step {
  const args = () => {
    const s = useCad.getState();
    return { pattern: s.pattern, scale: s.hatchScale, layer: s.layer, ...(s.hatchUnits ? { units: s.hatchUnits } : {}) };
  };
  const units = () => {
    const order = ['', 'paper', 'model'] as const;
    const cur = useCad.getState().hatchUnits ?? '';
    useCad.setState({ hatchUnits: order[(order.indexOf(cur) + 1) % order.length] || null });
  };
  const draw = (): Step => {
    const pts: Vec2[] = [];
    const finish = async () => {
      const h = host();
      if (h && pts.length >= 3) await execute('drafting.hatch', { viewId: h.viewId, pts: pts.map(xy), ...args() });
      return step();
    };
    const next = (): Step => ({
      prompt: 'Next point [Undo], Enter or C to close the hatch', want: 'point', base: pts[pts.length - 1],
      hint: 'The hatch\'s outline, point by point · Enter or C closes it (three points or more) · U takes back the last point',
      angles: true,
      preview: (c) => [{ type: 'polyline', pts: [...pts, c], closed: true } as Shape],
      point: (p) => { if (dist(p, pts[pts.length - 1]) >= 1e-12) pts.push(p); return next(); },
      keywords: {
        C: () => (pts.length >= 3 ? finish() : next()), CLOSE: () => (pts.length >= 3 ? finish() : next()),
        U: () => { pts.pop(); return pts.length ? next() : draw(); }, UNDO: () => { pts.pop(); return pts.length ? next() : draw(); },
      },
      enter: () => (pts.length >= 3 ? finish() : step()),
    });
    return { prompt: 'First point of the hatch', want: 'point', point: (p) => { pts.push(p); return next(); }, enter: () => step() };
  };
  const step = (): Step => ({
    prompt: `Click inside an area [Draw/Units] [pattern ${useCad.getState().pattern}, scale ${fmt(useCad.getState().hatchScale)}, ${UNITS_WORD[useCad.getState().hatchUnits ?? '']} size: type a pattern name or a scale]`, want: 'point',
    // Where the pointer is, not snapped (forum topic 608): a Nearest snap took a click inside a small circle onto its outline.
    raw: true,
    hint: 'A click inside fills the outline round it, and the hatch follows that outline when it is edited · D draws the hatch by its points · U: its size on paper or real',
    point: async (p) => {
      const h = host(); if (!h) return null;
      await execute('drafting.hatch', { viewId: h.viewId, at: xy(p), ...args() });
      return step();
    },
    keywords: { D: () => draw(), DRAW: () => draw(), U: () => { units(); return step(); }, UNITS: () => { units(); return step(); } },
    scalar: (v) => { if (v > 0) useCad.setState({ hatchScale: v }); return step(); },
    text: (t) => { useCad.setState({ pattern: t.trim().toUpperCase() }); return step(); },
    enter: () => null,
  });
  return byPoints ? draw() : step();
}

/**
 * TEXT's justifications (in-app report #249), by AutoCAD's names: Left, Center and Right on the first line's baseline (a text's
 * alignment), Middle and the nine points of its box (its anchor). Align and Fit lay it between two points (the engine's `to`).
 */
export const TEXT_JUSTIFY: Readonly<Record<string, { label: string; align?: 'center' | 'right'; anchor?: string }>> = {
  L: { label: 'Left' }, C: { label: 'Center', align: 'center' }, R: { label: 'Right', align: 'right' }, M: { label: 'Middle', anchor: 'middle-center' },
  TL: { label: 'TL', anchor: 'top-left' }, TC: { label: 'TC', anchor: 'top-center' }, TR: { label: 'TR', anchor: 'top-right' },
  ML: { label: 'ML', anchor: 'middle-left' }, MC: { label: 'MC', anchor: 'middle-center' }, MR: { label: 'MR', anchor: 'middle-right' },
  BL: { label: 'BL', anchor: 'bottom-left' }, BC: { label: 'BC', anchor: 'bottom-center' }, BR: { label: 'BR', anchor: 'bottom-right' },
};
/** The words a justification is typed as (LEFT, CENTER, CENTRE, RIGHT, MIDDLE, or its letters): its key in TEXT_JUSTIFY. */
export function justifyOf(word: string): string | null {
  const w = word.trim().toUpperCase();
  if (TEXT_JUSTIFY[w]) return w;
  return ({ LEFT: 'L', CENTER: 'C', CENTRE: 'C', RIGHT: 'R', MIDDLE: 'M' } as Record<string, string>)[w] ?? null;
}
/** What the next TEXT starts with, kept from the last one as AutoCAD keeps it: its justification and its text style (null: the Standard style). */
const textSetup: { justify: string; style: { id: string; name: string } | null } = { justify: 'L', style: null };

/** The arguments addText takes for a text at `at` as TEXT is set up (its justification, its style). */
export function textArgs(viewId: string, at: Vec2, body: string, justify = textSetup.justify, style = textSetup.style): Record<string, unknown> {
  const j = TEXT_JUSTIFY[justify] ?? TEXT_JUSTIFY.L;
  return { viewId, at: xy(at), text: body, ...(j.align ? { align: j.align } : {}), ...(j.anchor ? { anchor: j.anchor } : {}), ...(style ? { textStyle: style.id } : {}) };
}

function text(): Step {
  const place = (args: (body: string) => Record<string, unknown>): Step => ({
    prompt: 'Text (Enter to place)', want: 'text',
    text: async (t) => { if (t.trim() && host()) await execute('drafting.addText', args(t.trim())); return null; },
  });
  const start = (): Step => ({
    prompt: `Start point [Justify/Style/Align/Fit] <${TEXT_JUSTIFY[textSetup.justify].label}, ${textSetup.style?.name ?? 'Standard'}>`, want: 'point',
    hint: 'Click where the text starts · J justification (L, C, R, M, TL … BR) · S text style · A along two points · F fitted between two points',
    point: (p) => place((body) => textArgs(host()!.viewId, p, body)),
    keywords: {
      J: justify, JUSTIFY: justify, S: style, STYLE: style, A: () => between(false), ALIGN: () => between(false), F: () => between(true), FIT: () => between(true),
      // A justification typed straight away, as AutoCAD takes it.
      ...Object.fromEntries(['L', 'C', 'R', 'M', 'TL', 'TC', 'TR', 'ML', 'MC', 'MR', 'BL', 'BC', 'BR', 'LEFT', 'CENTER', 'CENTRE', 'RIGHT', 'MIDDLE'].map((w) => [w, () => { textSetup.justify = justifyOf(w)!; return start(); }])),
    },
    enter: () => null,
  });
  const justify = (): Step => ({
    prompt: 'Justification [Left/Center/Right/Middle/Align/Fit/TL/TC/TR/ML/MC/MR/BL/BC/BR]', want: 'text',
    text: (t) => {
      const w = t.trim().toUpperCase();
      if (w === 'A' || w === 'ALIGN') return between(false);
      if (w === 'F' || w === 'FIT') return between(true);
      const j = justifyOf(w);
      if (!j) { log(`„${t.trim()}”? Left, Center, Right, Middle, Align, Fit, or TL, TC, TR, ML, MC, MR, BL, BC, BR.`); return justify(); }
      textSetup.justify = j;
      return start();
    },
    enter: () => start(),
  });
  const style = async (): Promise<Step | null> => {
    const book = await query<{ textStyles?: { id: string; name: string; height?: number }[] }>('standards.get');
    const styles = book?.textStyles ?? [];
    const ask = (): Step => ({
      prompt: `Text style name or [?] <${textSetup.style?.name ?? 'Standard'}>`, want: 'text',
      text: (t) => {
        const w = t.trim();
        if (w === '?') { log(styles.map((x) => `${x.name}${x.height ? ` (${x.height} mm)` : ''}`).join(', ') || 'The project has no text styles.'); return ask(); }
        const hit = styles.find((x) => x.name.toLowerCase() === w.toLowerCase()) ?? styles.find((x) => x.id === w);
        if (!hit) { log(`No text style „${w}”: type ? for the project's.`); return ask(); }
        textSetup.style = hit.id === 'standard' ? null : { id: hit.id, name: hit.name };
        return start();
      },
      enter: () => start(),
    });
    return ask();
  };
  // Align: its height so that it runs from the first point to the second; Fit: the height given, between them (lower if it is longer).
  const between = (fit: boolean): Step => ({
    prompt: 'First endpoint of the text baseline', want: 'point',
    point: (a) => ({
      prompt: 'Second endpoint of the text baseline', want: 'point', base: a,
      preview: (b) => [{ type: 'line', a, b }],
      point: (b) => {
        const laid = (height: number | null) => place((body) => ({ ...textArgs(host()!.viewId, a, body, 'L'), to: xy(b), between: fit ? 'fit' : 'align', ...(height ? { textHeight: height } : {}) }));
        if (!fit) return laid(null);
        return {
          prompt: 'Height on paper, mm <the style\'s>', want: 'none',
          scalar: (h) => (h > 0 ? laid(h) : (log('A height is more than 0.'), laid(null))),
          enter: () => laid(null),
        };
      },
    }),
  });
  return start();
}

function layer(): Step {
  return {
    prompt: `Current layer ${useCad.getState().layer}: type a layer's name (a new one is made)`, want: 'text',
    text: async (t) => {
      const name = t.trim();
      if (!name) return null;
      await execute('drafting.setLayer', { name });
      useCad.setState({ layer: name });
      log(`Layer ${name}.`);
      return null;
    },
  };
}

/** What a drafted shape is for (Studio's operations find their parts by it); draft: construction lines, never printed. */
export const ROLES = ['draft', 'profile', 'hole', 'path', 'rail', 'axis', 'endProfile', 'boundary', 'riser', 'landing'] as const;
export const roleLabel = (r: string) => ({ draft: 'construction', endProfile: 'end profile' } as Record<string, string>)[r] ?? r;

export type Starter = () => Step | null | void | Promise<Step | null | void>;
/** A command: its words, its label, how it starts, and what it lets one choose while it runs (TAG's field), shown in the command line's bar. */
export interface CommandDef { names: string[]; label: string; start: Starter; options?: ComponentType; /** Its geometry methods (PLINE's Line or Arc), also in the methods palette (decision 1021). */ methods?: DrawMethods }
export const COMMANDS: CommandDef[] = [
  { names: ['LINE', 'L'], label: 'Line', start: line },
  { names: ['PLINE', 'PL'], label: 'Polyline', start: pline },
  { names: ['SPLINE', 'SPL'], label: 'Spline', start: spline },
  { names: ['RECTANGLE', 'REC', 'RECT'], label: 'Rectangle', start: rectangle },
  { names: ['CIRCLE', 'C'], label: 'Circle', start: circle },
  { names: ['ARC', 'A'], label: 'Arc', start: arc },
  { names: ['ELLIPSE', 'ELL'], label: 'Ellipse', start: ellipse },
  { names: ['POLYGON', 'POL'], label: 'Polygon', start: polygon },
  { names: ['MOVE', 'M', 'MV'], label: 'Move', start: () => moveOrCopy(false) },
  { names: ['COPY', 'CO', 'CP'], label: 'Copy', start: () => moveOrCopy(true) },
  { names: ['MOVEEDGE', 'MOVEVERTEX'], label: 'Move edge or vertex', start: moveSub },
  { names: ['ROTATE', 'RO'], label: 'Rotate', start: () => rotate() },
  // The ribbon's Rotate: the same command, starting in the Reference flow (hinge, reference point, target point).
  { names: ['ROTATEREF'], label: 'Rotate', start: () => rotate('reference') },
  // Rotate a copy: the ribbon's Rotate (ROTATEREF) with its Copy keyword already on (Ctrl+Shift+E).
  { names: ['ROTATECOPY'], label: 'Rotate a copy', start: () => rotate('reference', true) },
  { names: ['MIRROR', 'MI', 'MM'], label: 'Mirror', start: mirror },
  { names: ['SCALE', 'SC'], label: 'Scale', start: scale },
  { names: ['ERASE', 'E', 'DELETE'], label: 'Erase', start: erase },
  { names: ['OFFSET', 'O', 'OF'], label: 'Offset', start: offset },
  { names: ['TRIM', 'TR'], label: 'Trim', start: () => trimOrExtend('trim') },
  { names: ['EXTEND', 'EX'], label: 'Extend', start: () => trimOrExtend('extend') },
  { names: ['TRIMEXTEND', 'TE'], label: 'Trim/Extend elements', start: trimExtendElements },
  { names: ['SPLITELEMENT', 'SPLIT'], label: 'Split element', start: splitElement },
  { names: ['FILLET', 'F'], label: 'Fillet', start: () => corner('fillet') },
  { names: ['CHAMFER', 'CHA'], label: 'Chamfer', start: () => corner('chamfer') },
  // Connect two lines (or walls) at their intersection, trimming or extending each: FILLET with no radius (in-app idea #320, decision 3716).
  { names: ['CONNECT', 'CORNER', 'CON'], label: 'Connect', start: () => corner('fillet', true) },
  { names: ['HATCH', 'H', 'BHATCH'], label: 'Hatch', start: () => hatch() },
  { names: ['HATCHDRAW', 'HATCHPOINTS'], label: 'Hatch by points', start: () => hatch(true) },
  { names: ['TEXT', 'T', 'DT', 'MTEXT'], label: 'Text', start: text },
  { names: ['LAYER', 'LA'], label: 'Layer', start: layer },
  { names: ['MARQUEE'], label: 'Marquee', start: marquee },
  // HELP: Space ends a typed word, so the word is asked for after it (HELP ↵ SWEEP1 ↵); `HELP SWEEP1` pasted or `?SWEEP1` also work.
  { names: ['HELP', '?'], label: 'Help', start: helpStart },
];

/** Words the command line also takes for a tool of the ribbon (MEASURE, DIST: the Measure tool, as CAD users type it). */
export const TOOL_WORDS: Record<string, string> = { MEASURE: 'measure', MEA: 'measure', DIST: 'measure', DISTANCE: 'measure', ...TOOL_ALIASES };

/** What a word no command knows may still be (a keyboard shortcut's letters, ZF ↵): true when it ran something. */
let fallback: (text: string) => boolean = () => false;
export const setCommandFallback = (f: (text: string) => boolean) => { fallback = f; };

/** The user's own alias for a typed word (decision 473): a command-line command to start, or `done` when a registry command ran. */
/** Last: a word that is a command's name as the interface shows it, in its language ("testo" in Italian, in-app report #255). */
let labelFallback: (text: string) => boolean = () => false;
export const setLabelFallback = (f: typeof labelFallback) => { labelFallback = f; };
let aliasHook: (text: string) => { cad: string } | { done: true } | null = () => null;
export const setAliasHook = (f: typeof aliasHook) => { aliasHook = f; };

/**
 * Direct input (decision 3800, stage U3): a command that, in the 3D view with Direct input on, is drawn SketchUp's way instead
 * (the same word, another style of input): the hook answers what starts in its place, or null when the command runs as the CAD
 * command it is. Set by `viewport/sketch/directInput.ts`.
 */
let routeHook: (command: string) => (() => void) | null = () => null;
export const setRouteHook = (f: typeof routeHook) => { routeHook = f; };

/** What Direct input makes of a typed value that the command line's grammar would read otherwise (`1200,600` as a size, `1200<30`, `r300`). */
export type TypedAnswer = { point: Vec2; size?: { w: number; h: number }; length?: number } | { value: number } | null;
let typedHook: (o: { command: string | null; step: Step; text: string; cursor: Vec2 | null }) => TypedAnswer = () => null;
export const setTypedHook = (f: typeof typedHook) => { typedHook = f; };

/**
 * A command by one of its names; failing that, by a Rhino word of the vocabulary (decision 3800: Rhino's names are aliases beside
 * today's, never replacing one: a word a command already owns went first).
 */
export const findCommand = (name: string) => {
  const w = name.trim().toUpperCase();
  const own = COMMANDS.find((c) => c.names.includes(w));
  if (own) return own;
  const e = entryOfWord(w);
  return e && !e.tool ? COMMANDS.find((c) => c.names.includes(e.command)) : undefined;
};

/** HELP: which command's words, where it runs and what it asks (Enter alone: the list of every command). */
function helpStart(): Step {
  return { prompt: 'Command word (Enter: every command)', want: 'text', text: (w) => { helpOf(w.trim()); return null; }, enter: () => { helpOf(''); return null; } };
}

/** HELP and HELP <word> (or ?): the words of a command, where it runs and what it asks; with no word, every command's words. */
function helpOf(word: string): void {
  if (!word) { for (const l of ['Commands and their words (HELP <word> says more):', ...helpOverview()]) log(l); return; }
  const lines = helpLines(word, findCommand(word)?.names);
  for (const l of lines ?? [`„${word}” is not a command. HELP lists them.`]) log(l);
}

/** A module's own command for the command line (Studio's EXTRUDE…). */
export function registerCommand(c: CommandDef): void {
  if (!COMMANDS.some((x) => x.names[0] === c.names[0])) COMMANDS.push(c);
}

/** For a module's commands: the log, the host, ending or chaining steps. */
export const cadLog = log;
export const cadHost = host;
export { moved as movedShape };
export { draw as drawShapes };

// ─── Input ─────────────────────────────────────────────────────────────────

/**
 * Input reaches the steps one at a time: a step answers (often after an
 * engine round trip) before the next point or word is fed, so a double-click
 * goes to the step the first click made, not twice to the same one.
 */
let queue: Promise<unknown> = Promise.resolve();
function serial<A extends unknown[], R>(fn: (...a: A) => Promise<R>): (...a: A) => Promise<R> {
  return (...a) => {
    const r = queue.then(() => fn(...a));
    queue = r.catch(() => undefined);
    return r;
  };
}

export const startCommand = serial(runCommand);

/** `drafting.draw`'s own colour, pen and line type from Create similar's pen, when it is the running command's (decision 1196). */
export function penArgs(pen: CadState['pen'], command: string | null | undefined): Record<string, unknown> {
  if (!pen || !command || pen.for !== command) return {};
  return { ...(pen.color ? { color: pen.color } : {}), ...(pen.weight ? { weight: pen.weight } : {}), ...(pen.lineType ? { lineType: pen.lineType } : {}) };
}

/**
 * Create similar on a drafted shape (in-app report #235, decision 1196): its command started set up like it, its layer, role, fill,
 * own pen, a rectangle's way, a hatch's pattern and scale.
 */
export function startSimilar(s: { command: string; layer?: string; role?: string; fill?: DrawFill | null; pen?: { color?: string; weight?: number; lineType?: string }; rectRotated?: boolean; pattern?: string; hatchScale?: number }): Promise<boolean> {
  const c = findCommand(s.command);
  if (!c) return Promise.resolve(false);
  useCad.setState({
    ...(s.layer != null ? { layer: s.layer } : {}),
    ...(s.role != null ? { role: s.role } : {}),
    ...(s.fill !== undefined ? { fill: s.fill } : {}),
    ...(s.rectRotated != null ? { rectRotated: s.rectRotated } : {}),
    ...(s.pattern ? { pattern: s.pattern } : {}),
    ...(s.hatchScale ? { hatchScale: s.hatchScale } : {}),
    pen: s.pen && Object.keys(s.pen).length ? { ...s.pen, for: c.names[0] } : null,
  });
  return startCommand(c.names[0]);
}

async function runCommand(name: string): Promise<boolean> {
  const c = findCommand(name);
  if (!c) return false;
  cancel(true);
  resetRecording();
  useUi.setState({ tool: null });
  const direct = routeHook(c.names[0]);
  if (direct) { useCad.setState({ last: c.names[0], buffer: '' }); direct(); return true; }
  log(`> ${c.names[0]}`);
  // Create similar's pen stays with its command (repeated too), not with another (decision 1196).
  const pen = useCad.getState().pen;
  useCad.setState({ command: c.names[0], last: c.names[0], buffer: '', ...(pen && pen.for !== c.names[0] ? { pen: null } : {}) });
  await advance(c.start());
  return true;
}

export function cancel(quiet = false): void {
  const s = useCad.getState();
  if (s.command && !quiet) log('*Cancel*');
  if (s.step?.escape) void Promise.resolve(s.step.escape()).catch(() => undefined);
  generation++;
  resetRecording();
  if (s.step && useDatum.getState().pt) setDatum(null);
  useCad.setState({ command: null, step: null, buffer: '', snapOverride: null, snapCompound: null });
  liveEnd('cad');
  traceEnd('cad');
}

/**
 * Double-click finishes (in-app report #233, decision 1195): a step asking for the next point of something drawn point after point
 * (a polyline, a spline, a line's chain, a dimension string…) takes a double-click as Enter. Its second click lands where the first
 * did: within this many pixels and milliseconds of the point before, it is taken as that very point (which adds no side), and the
 * double-click then finishes.
 */
export const DOUBLE_CLICK = { px: 6, ms: 500 };
let lastClick: { p: Vec2; t: number } | null = null;

/** Whether a step finishes on a double-click: it asks for a point from a base and Enter finishes it. */
export const finishesOnDoubleClick = (step: Step | null | undefined): boolean => !!step && step.want === 'point' && !!step.enter && !!step.base;

/** Whether a click at `p` (time `t`) is a double-click's second one after `prev`, in a view of `pxPerMetre`. */
export function isSecondClick(prev: { p: Vec2; t: number } | null, p: Vec2, t: number, pxPerMetre: number | undefined): boolean {
  if (!prev || t - prev.t > DOUBLE_CLICK.ms || t < prev.t) return false;
  const d = Math.hypot(p.x - prev.p.x, p.y - prev.p.y);
  return pxPerMetre && pxPerMetre > 0 ? d * pxPerMetre <= DOUBLE_CLICK.px : d < 1e-9;
}

/** A double-click in a view while a step runs: what Enter does, when the step finishes on one (decision 1195); false otherwise. */
export const doubleClickStep = serial(async (): Promise<boolean> => {
  const s = useCad.getState();
  if (!finishesOnDoubleClick(s.step)) return false;
  lastClick = null;
  log(answered(s));
  await advance(s.step!.enter!());
  return true;
});

/** A point clicked in a view (already snapped). */
const feed = serial(async (p: Vec2, typed: { length?: number; angle?: number } | undefined, free: boolean, aim: Aimed | null, snapped: Vec2 | undefined, t: number): Promise<void> => {
  const s = useCad.getState();
  if (!s.step) return;
  // A double-click's second click lands on the point before it exactly: a polyline, a spline or a line's chain take no point
  // there (a dimension string ends on it, as before), and the double-click finishes (decision 1195).
  if (!typed && t > 0) {
    const second = finishesOnDoubleClick(s.step) && isSecondClick(lastClick, p, t, s.host?.pxPerMetre?.());
    if (second) p = lastClick!.p;
    lastClick = second ? null : { p, t };
  }
  useCad.setState({ lastPoint: p, snapOverride: null });
  log(answered(s));
  if (s.step.want === 'pick' && s.host) {
    const under = pickUnder(s.step, s.host, p);
    const at = s.step.snap && snapped ? snapped : p;
    if (under && 'element' in under) { await advance(s.step.pickElement!(under.element, at)); return; }
    if (!under) { log(s.step.nothing ?? (s.step.pickElement ? 'Nothing to pick there.' : 'Nothing drafted there.')); return; }
    await advance(s.step.pick?.(under.hit, at));
    return;
  }
  if (s.step.lengthIsValue && s.step.value && typed?.length != null && typed.angle == null) { await advance(s.step.value(typed.length)); return; }
  if (s.step.point) { noteFed(p, { typed, free, aim }); await advance(s.step.point(p)); }
});
/** A point clicked in a view (already snapped), or typed at its cursor (`typed`: the length and angle). How it was found, and whether Ctrl placed it free, is read now. */
export const feedPoint = (p: Vec2, typed?: { length?: number; angle?: number }, snapped?: Vec2): Promise<void> => feed(p, typed, ctrlHeld, useCad.getState().aim, snapped, typed ? 0 : performance.now());

/** The point a click gives a step: the pointer's own for a pick, a selection or a `raw` step (forum topic 608), else the aimed (snapped) one. */
export const clickPoint = (step: Pick<Step, 'want' | 'raw'>, raw: Vec2, aimed: Vec2): Vec2 =>
  step.want === 'pick' || step.want === 'select' || step.raw ? raw : aimed;

/** An element clicked in the 3D view while a step takes elements (`element`): true when it took it. */
export function feedElement(id: string): boolean {
  if (!useCad.getState().step?.element) return false;
  void serial(async () => { const step = useCad.getState().step; if (step?.element) await advance(step.element(id)); })();
  return true;
}

/** A drafted shape clicked in the 3D view while a pick step takes one there (`draftsIn3d`): true when it took it. */
export function feedPick(id: string): boolean {
  const step = useCad.getState().step;
  const n = useSession.getState().nodes.get(id);
  const shape = n?.props.shape ? fromJson(n.props.shape as Record<string, unknown>) : null;
  if (step?.want !== 'pick' || !step.pick || !shape) return false;
  void serial(async () => {
    const s = useCad.getState();
    if (s.step?.want !== 'pick' || !s.step.pick) return;
    log(answered(s));
    await advance(s.step.pick({ id, shape }, { x: 0, y: 0 }));
  })();
  return true;
}

/** A point of the model clicked in the 3D view while a step takes one (`model`): true when it took it. */
export function feedModel(hit: Parameters<NonNullable<Step['model']>>[0]): boolean {
  if (!useCad.getState().step?.model) return false;
  void serial(async () => { const step = useCad.getState().step; if (step?.model) await advance(step.model(hit)); })();
  return true;
}

/** A right-click in a view while a step runs: what Enter does (finish, accept); false when no step takes it. */
export const finishStep = serial(async (): Promise<boolean> => {
  const s = useCad.getState();
  if (!s.step?.enter) return false;
  log(answered(s));
  await advance(s.step.enter());
  return true;
});

/** Space with nothing typed: the step's own `space`, else what Enter does; false when no step is running. */
export const spaceStep = serial(async (): Promise<boolean> => {
  const s = useCad.getState();
  if (!s.step) return false;
  if (!s.step.space) { await submit(''); return true; }
  log(answered(s));
  await advance(s.step.space());
  return true;
});

/** What was typed, on Enter or Space. */
export const submit = serial(async (raw: string): Promise<void> => {
  const s = useCad.getState();
  const text = raw.trim();
  useCad.setState({ buffer: '' });
  if (!s.step) {
    if (!text) { if (s.last) await runCommand(s.last); return; }
    const alias = aliasHook(text);
    if (alias) { if ('cad' in alias) await runCommand(alias.cad); return; }
    // Pasted whole, or ?word: the word is taken at once.
    const help = /^(?:HELP\s+|\?\s*)(\S.*)$/i.exec(text);
    if (help) { helpOf(help[1].trim()); return; }
    if (!(await runCommand(text)) && !fallback(text) && !labelFallback(text)) log(`Unknown command „${text}”.`);
    return;
  }
  const step = s.step;
  if (!text) { log(answered(s)); await advance(step.enter ? step.enter() : null); return; }
  log(answered(s, text));
  // Direct input's own grammar (1200,600 as a rectangle's size, 1200<30, r300) where the command line would read it otherwise.
  const alt = step.want === 'point' ? typedHook({ command: s.command, step, text, cursor: s.cursor }) : null;
  if (alt && 'point' in alt && step.point) {
    useCad.setState({ lastPoint: alt.point });
    noteFed(alt.point, alt.size ? { typed: { size: alt.size } } : { typed: { length: alt.length } });
    await advance(step.point(alt.point));
    return;
  }
  if (alt && 'value' in alt && step.value) { await advance(step.value(alt.value)); return; }
  if (step.want === 'text' && step.text) { await advance(step.text(raw)); return; }
  const kw = text.toUpperCase();
  if (step.keywords?.[kw]) { await advance(step.keywords[kw]()); return; }
  // An option word in the language chosen (Spanish: DESHACER for UNDO); the English words and letters above keep working.
  const local = step.keywords ? keywordIn(text, Object.keys(step.keywords)) : null;
  if (local) { await advance(step.keywords![local]()); return; }
  // AutoCAD's snap codes while a point is asked (MID, END, CEN…): the next point takes only that snap. A step's own keyword of the same name went first.
  if (step.want === 'point' && SNAP_CODES[kw]) { useCad.setState({ snapOverride: SNAP_CODES[kw], snapCompound: null }); return; }
  if (step.want === 'point' && COMPOUND_CODES[kw]) { useCad.setState({ snapCompound: { kind: COMPOUND_CODES[kw], pts: [] }, snapOverride: null }); return; }
  const n = step.scalar ? parseScalar(text, step.want !== 'point') : null;
  if (n != null && step.scalar) { await advance(step.scalar(n)); return; }
  if (step.want === 'point' || step.want === 'select' || step.want === 'pick' || step.want === 'none') {
    const frame = s.host?.isPlan?.() ? ucsOf(useLocation.getState().loc) : null;
    // From's reference point (viewport/datum.ts) is where @dx,dy is measured from while it is set.
    const parsed = parseCoordinateInput(text, { last: useDatum.getState().pt ?? step.base ?? s.lastPoint, frame });
    if (parsed?.kind === 'point' && step.point) {
      useCad.setState({ lastPoint: parsed.pt });
      // A rectangle's corner typed as @width,height: its size is what was typed.
      const base = step.base, size = step.rect && base && /^@/.test(text) && text.includes(',') ? { w: Math.abs(parsed.pt.x - base.x), h: Math.abs(parsed.pt.y - base.y) } : undefined;
      noteFed(parsed.pt, size ? { typed: { size } } : {});
      await advance(step.point(parsed.pt));
      return;
    }
    if (parsed?.kind === 'distance') {
      if (step.value) { await advance(step.value(parsed.d)); return; }
      // A distance from the base toward the cursor (squared by ortho).
      if (step.base && step.point) {
        const toward = s.cursor ? (s.ortho ? applyOrtho(step.base, s.cursor, frame) : s.cursor) : { x: step.base.x + 1, y: step.base.y };
        const p = pointAlong(step.base, toward, parsed.d);
        useCad.setState({ lastPoint: p });
        noteFed(p, { typed: { length: parsed.d }, aim: s.aim });
        await advance(step.point(p));
        return;
      }
    }
    // A length with its own unit or a sum (2.4m, 240cm, 3'6", 3000+250).
    const l = step.value && !parsed ? parseLength(text) : null;
    if (l != null && step.value) { await advance(step.value(l)); return; }
  }
  if (/^[a-z][a-z0-9_.-]*$/i.test(text) && step.text) { await advance(step.text(text)); return; }
  log(`„${text}”? ${localPrompt(step.prompt)}`);
});
