/**
 * What the Lapin engine sends (engine/src/Platform/Lapin.Platform/Wire.cs).
 * An IFC entity travels as a node whose type is its IFC class; meshes arrive
 * as typed arrays (frame.ts).
 */

export type Json = null | boolean | number | string | Json[] | { [key: string]: Json };
export type Props = Record<string, Json>;

export interface NodeDto {
  id: string;
  /** The IFC class: "IfcWall". */
  type: string;
  name: string;
  /** The spatial parent: an element's storey, a storey's building. */
  parentId: string | null;
  px: number;
  py: number;
  /** The entity's attributes, metres; its predefinedType among them. */
  props: Props;
  /** False for a class no module of this product owns: shown, kept, never edited. */
  editable: boolean;
  module: string | null;
  storeyId: string | null;
}

export interface RelationDto { id: string; class: string; relating: string; related: string[] }

export interface PlanItemDto { kind: 'cut' | 'outline' | 'symbol' | string; closed: boolean; points: number[]; text?: string | null; minDetail?: number | null; maxDetail?: number | null; pattern?: string | null; /** A layered element's cut piece: its layer's role (core, finishes…), so a plan snaps only to what it draws. */ sub?: string | null; /** Sized on paper (an MEP device's symbol): its anchor and the scale its points are drawn at, [x, y, n]; a plan at 1:m draws them m/n as large round the anchor. */ paper?: number[] | null; /** The levels of development it is drawn at, [min, max] inclusive (decision 1022); none: every level. */ lods?: number[] | null }

export interface RenderPart {
  name: string;
  color: string;
  material?: string | null;
  positions: Float32Array;
  normals: Float32Array;
  indices: Int32Array;
  edges: Float32Array;
  /** The layers modes of a 3D view that leave this part out (a finish layer: both; insulation: core); none: every mode shows it (layers3d.ts). */
  hiddenBy?: ('noFinishes' | 'core' | 'coreLoadBearing')[] | null;
  /** Coarser copies for the screen, finest first (docs/plan-display-precision.md): only a part of many triangles has them. */
  lods?: RenderLod[] | null;
  /** The part's key (a layered element's layer:<n>): a look may show it apart (the 4D simulation). */
  key?: string | null;
  /** A board's grain [x, y, z] in the part's coordinates, when one is set (decision 1573): its texture is laid along it. */
  grain?: number[] | null;
  /**
   * Its soft edges (the seams between a curve's flats), 12 numbers a segment: A, B and the normals of its two faces; the 3D
   * view draws one where the faces turn differently from the camera, the surface's outline (silhouettes.ts, decision 1773).
   */
  soft?: Float32Array | null;
  /**
   * Sent as another part's render placed (a free bar set's copies, bars of one shape in other sets: decision 3472): the shared
   * mesh's part and the placement. Its arrays are that part's placed, worked out only when something reads them (partRefs.ts);
   * the 3D view draws it from the mesh's geometry placed, one geometry for every copy.
   */
  of?: PartRef | null;
  /**
   * Its texture coordinates in metres (u v a vertex), when its mapping is not the box: a material's flat, cylinder or sphere
   * projection, an element's or a wall layer's own origin or rotation (GitHub #265, #266, decision 3935). Worked out by the
   * engine as the mesh exports work them out; a texture's size divides them (textures.ts boxUvSized). None: the box, laid here.
   */
  uv?: Float32Array | null;
}

/** A part drawn as a part of a shared mesh (`SharedMesh`) placed by 12 numbers, as `RenderInstance.matrix`'s (decision 3472). */
export interface PartRef { mesh: string; part: number; matrix: Float32Array }

/** A coarser copy of a part: flat shaded, with its edges; `error`, the most it strays from the part (m). No edges: it draws the part's own (a model solid's, as the seams left them; GitHub #201, decision 2150). */
export interface RenderLod { error: number; positions: Float32Array; normals: Float32Array; indices: Int32Array; edges: Float32Array }

/** A part's caps where a section cuts it in 3D (view.caps): `part` is its index in the element's parts. */
/** Drawn as on a sheet (style "drawing"): `fill`, the cut's fill, and `hatch`, its hatch as x y z segment pairs. */
export interface CapPart { part: number; color: string; material?: string | null; positions: Float32Array; normals: Float32Array; indices: Int32Array; edges: Float32Array; fill?: string | null; hatch?: Float32Array | null }
export interface CapItem { nodeId: string; parts: CapPart[] }

export interface RenderItem {
  nodeId: string;
  type: string;
  storeyId: string | null;
  editable: boolean;
  color: string;
  positions: Float32Array;
  normals: Float32Array;
  indices: Int32Array;
  edges: Float32Array;
  plan: PlanItemDto[];
  /** Flat x,y pairs the plan snaps to. */
  snaps: number[];
  diagnostics: string[];
  parts?: RenderPart[] | null;
  /** Lines in space with no body (CAD linework with heights): x y z pairs, a segment each six numbers, in `color`. */
  lines?: Float32Array | null;
  /** True when `lines` are a ghost (a cutter's edges, decision 1233): drawn through what hides them, hidden with View → Cutters. */
  ghostLines?: boolean | null;
  /** True when the ghost `lines` are a reference (a part's driving body, decision 3180): their own colour, selected or not. */
  ghostReference?: boolean | null;
  /** Drawn as an instance of a shared mesh (docs/plan-instancing.md): its parts are the mesh's, placed by the matrix. */
  instance?: RenderInstance | null;
  /** The edges the seams took away, with the neighbours that took them (GitHub #263): drawn again while those are hidden (joints3d.ts). */
  joints?: RenderJoint[] | null;
}

/**
 * Edges of a part (its index in the item's parts, a copy's in its mesh's) that the seams took away: its surface goes on there into
 * the neighbours `by` (element ids). Six numbers a segment, in world coordinates. The 3D view draws them while every one of `by` is hidden.
 */
export interface RenderJoint { part: number; by: string[]; edges: Float32Array }

/**
 * A shared mesh's placement: 12 numbers, the images of X, Y and Z and of the origin (p ↦ O + X·x + Y·y + Z·z). `element`: drawn
 * as an element of its own (picked, lit, carried, given looks as any other; its objects the mesh's, shared by every copy), the
 * merged drawing instancing the copies (decision 2407: furniture of one type); otherwise the instance layer draws it
 * (instancing.ts: an IFC file's shared shapes, a placed Studio part) once POOL_FROM references share its mesh, and the view draws
 * fewer as copies too (engine/instances.ts `drawnAsCopy`, forum topic 391).
 */
export interface RenderInstance {
  mesh: string; matrix: Float32Array; element?: boolean | null;
  /**
   * A copy's edges where a neighbour trims them (the seams, decision 2431: windows side by side, a reveal going on into its wall's
   * render), per part of the mesh, in the mesh's own coordinates; null (or a null entry): the mesh part's own edges.
   */
  edges?: (Float32Array | null)[] | null;
  /**
   * A copy's own texture coordinates (metres, the box in the world) per part of the mesh, for a part whose texture lies in the world
   * as its wall's does (a reveal: GitHub #340, decision 4743); null (or a null entry): the mesh part's, in its own frame.
   */
  uvs?: (Float32Array | null)[] | null;
}

/** A mesh many elements are drawn with, in its own coordinates; `box`: min x y z, max x y z. */
export interface SharedMesh { id: string; parts: RenderPart[]; box: Float32Array }

export interface DocState {
  canUndo: boolean; canRedo: boolean;
  undoLabel: string | null; redoLabel: string | null;
  dirty: boolean; path: string | null; nodeCount: number; edgeCount: number;
  /** The caller's last step when Adjust last operation can do it again with other values (docs/plan-adjust-last.md); absent or null otherwise. */
  adjust?: AdjustState | null;
}

/** One value Adjust last operation offers: the argument's name, its kind (lengths in metres, angles in degrees), its value (a vector's numbers), its bounds. */
/** `choice`: one of `options` (what several regions become, R1), its index the value. */
export interface AdjustValue { name: string; kind: 'length' | 'angle' | 'count' | 'factor' | 'vector' | 'choice'; value: number[]; min?: number | null; max?: number | null; options?: string[] | null }

/** The last step Adjust last operation offers: its command, undo label, sequence number (new at each adjustment), values, and the ids it touched or was given (empty: too many). */
export interface AdjustState { command: string; label: string; seq: number; params: AdjustValue[]; ids: string[] }

export interface Diff {
  version: number;
  reset: boolean;
  nodes: NodeDto[];
  removedNodes: string[];
  render: RenderItem[];
  renderRemoved: string[];
  state: DocState;
  relations: RelationDto[];
  removedRelations: string[];
  /** Shared meshes new or changed (all of them on a reset), and those gone. */
  meshes?: SharedMesh[] | null;
  meshesRemoved?: string[] | null;
}

export interface FieldDescriptor {
  key: string; label: string;
  kind: 'number' | 'length' | 'angle' | 'text' | 'bool' | 'choice' | 'ref' | 'color' | 'table' | 'material' | 'materialRef' | 'storeyTop';
  min?: number | null; max?: number | null; choices?: string[] | null; readOnly?: boolean;
  /** An angle that is a slope (a roof's pitch, forum topic 646): kept in degrees, typed in the project's slope input unit. */
  slope?: boolean;
  /**
   * When the field applies (decision 333): alternatives, any one holding shows it, each attributes and the values they may
   * have, all holding ("!x" excludes x; a missing attribute is ""). None: always.
   */
  showIf?: Record<string, string[]>[] | null;
}

/** Whether a field applies to an entity of these attributes (a roof's deck only without framing). */
export function fieldShown(field: Pick<FieldDescriptor, 'showIf'>, props: Record<string, unknown>): boolean {
  if (!field.showIf?.length) return true;
  return field.showIf.some((all) => Object.entries(all).every(([k, values]) => {
    const raw = props[k];
    const v = raw == null ? '' : String(raw);
    const positives = values.filter((x) => !x.startsWith('!'));
    return (positives.length === 0 || positives.includes(v)) && !values.some((x) => x.startsWith('!') && x.slice(1) === v);
  }));
}

export interface ClassInfo {
  type: string; label: string; module: string; color: string;
  /** "element", "type", "resource", "spatial". */
  category: string;
  placeable: boolean;
  fields: FieldDescriptor[];
}

export interface SessionInfo {
  product: { id: string; name: string; modules: string[] };
  modules: { id: string; name: string; schemaVersion: number }[];
  nodeTypes: ClassInfo[];
  commands: { name: string; label: string }[];
  units: string;
  engineVersion: string;
  catalogs: Record<string, Json>;
  /** What the product's engine modules override of each other's (docs/overrides.md); absent when nothing is. */
  overrides?: { kind: 'command' | 'query'; name: string; module: string }[];
}
