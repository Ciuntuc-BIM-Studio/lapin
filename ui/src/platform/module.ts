/**
 * What a Lapin module brings to the interface: its ribbon tabs, the quick
 * tools of the hotbar, panels and property sections. A product
 * (products/<id>.json) lists its modules, and a build bundles only those
 * (`virtual:lapin-modules`), so a client gets exactly the modules it has.
 * The engine side of a module (C#) is loaded the same way, by id.
 */

import type { ComponentType, ReactNode } from 'react';
import type * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import type { Icon } from '../icons';
import type { DrawMethods } from './drawMethods';
import type { AssistantToolSet } from '../assistant/contract';
import type { ClassLayout, PropertyDescriptor, PropertyRegistry } from '../shell/props/descriptors';

export interface Vec2 { x: number; y: number }

/** How a tool takes its input in a view: the gesture, then one engine command. */
export type Gesture =
  | { kind: 'twoPoints'; /** Chained: the end of one is the start of the next (walls). */ repeat?: boolean;
    /** Measuring (Scale image, forum 143): the second point is the cursor's, and a length typed is the true distance between the two (the tool's `typed`). */ measure?: boolean;
    /** What the path drawn would build, as lines on the plan (metres), drawn with it as the cursor moves (a wall's body on the side of the line it goes, decision 692). */ body?: (path: { a: Vec2; b: Vec2; rise: number }) => Vec2[][];
    /** In a plan, the gesture is a drag: pressed at the first point, let go at the second (a contour dragged, site grading T2); `body` previews it while the button is down. */
    drag?: boolean;
    /** Before the first point (with `drag`): what the press would take, as lines on the plan (metres), drawn as the cursor moves; `redraw` asks for the plan to be drawn again once the answer is in. */
    hover?: (at: Vec2, redraw: () => void) => Vec2[][];
    /** What the hint over the view says the tool asks for, after its name (a contour dragged: press on it and drag); else the two points' own. */
    hint?: string }
  /** `ghost`: what the click would put there, as lines on the plan (metres), redrawn as the cursor moves (a family's outline, turned and mirrored). */
  | { kind: 'point'; ghost?: (at: Vec2) => Vec2[][] }
  | { kind: 'rectangle' }
  /** Two points, then a third (a dimension's line; with `arc`, a point the arc passes through, or extended arc modes: forum topic 293). */
  | {
    kind: 'threePoints'; arc?: boolean;
    /** With `arc`, a chain tool's arc (wall, beam…): the chain goes on from its end like from a straight piece, and C closes it (forum topic 477). */
    chain?: boolean;
    /** Extended arc drawing mode (forum topic 293): 3pt (default), center (centre+start+end, double-click start = circle), tangent (tangent to previous/existing element), tanTanPt (2 tangent lines + point). */
    arcMode?: '3pt' | 'center' | 'tangent' | 'tanTanPt';
    /** Where the next point may go, given the points placed (a detour's points kept on the leg picked): the aimed point moved onto what is allowed. */
    constrain?: (placed: Vec2[], aimed: Vec2) => Vec2;
    /** What the tool would make, drawn as the cursor moves (a detour's bypass); null: the gesture's own preview. */
    preview?: (placed: Vec2[], aimed: Vec2) => Vec2[] | null;
    /** With `arc`: what the arc drawn would build, as `twoPoints`' `body`. */
    body?: (path: { a: Vec2; b: Vec2; rise: number }) => Vec2[][];
    /** What the hint over the view says the tool asks for, after its name (a section: its start, its end, the side it looks to). */
    hint?: string;
  }
  /** `shapes` (forum topic 97): in a plan, its bar's shape (viewport/outlineShape: polygon with arcs, rectangle, circle, inside walls) is drawn. */
  | { kind: 'polygon'; shapes?: boolean;
    /** With `shapes`: this shape drawn, whatever the bar's (the Wall tool's Rectangle, Circle, Ellipse: GitHub #68). */
    shape?: 'rectangle' | 'rotated' | 'circle' | 'ellipse' }
  /** `constrain`: where the next point may go, given the points placed (a pipe of copper turns only by 45°): the aimed point moved onto what is allowed. */
  | { kind: 'polyline'; constrain?: (placed: Vec2[], aimed: Vec2) => Vec2;
    /** In a plan, the edges may be arcs (the bar's Arcs, Space: viewport/outlineShape), each going on tangent from the edge before; the tool gets their rises as `arcs`, one per edge (n − 1). */
    arcs?: boolean;
    /** A click back on the first point (from three points on) closes the chain: the tool gets the first point again as the last (Measure's loop, forum topic 360). */
    closes?: boolean;
    /** The smooth curve through the points shown as they are placed (the Wall tool's Spline, GitHub #68), not straight legs. */
    smooth?: boolean }
  | {
    kind: 'pick'; /** IFC classes it can be used on. */ types: string[];
    /** How near (screen px) the nearest of them is taken, so the cursor can stand beside it (a door's side of a thin wall); else under the cursor only. */
    reach?: number;
    /** What the click would put there, as lines on the plan (metres), redrawn as the cursor moves. */
    ghost?: (entity: NodeDto, at: Vec2) => Vec2[][];
    /**
     * What the click would put on the element (a door or window: its size and type), so the modules' `placementCheck`s
     * are asked as the cursor moves; null: nothing to check here.
     */
    placing?: (entity: NodeDto, at: Vec2) => PlacingWhat | null;
    /**
     * In 3D, what the click on this element would make, asked of the engine while the cursor is over it (an Attach tool's
     * `element.attachPreview`): the answer's `elements[].outline` (model points) drawn as a ghost, its `problems` said by the
     * view (viewport/pickGhost.tsx); null: nothing to show over this one.
     */
    hover3d?: (entity: NodeDto) => { query: string; args: Record<string, unknown> } | null;
  }
  /**
   * An element picked, then a point (a bar cut: one end of the lap on the bar, then the other): the first click's point and the
   * element, then the second point; a length typed after the first click comes as `typed`. Enter after the first
   * click completes with that click alone; Esc drops it (viewport/gestureKeys.ts). In 3D the pick alone completes.
   */
  | { kind: 'pickThenPoint'; /** IFC classes it can be used on. */ types: string[]; /** What the HUD says the tool asks for. */ hint?: string }
  /**
   * A face of an element (a floor's soffit, a beam's side): in 3D the face under the cursor lights up; in plan, an edge or the outline picked.
   * `query`: the engine query that names the face under the cursor (default core.faceAt, the named faces; Studio's studio.faceAt, any flat face of the body).
   */
  | { kind: 'face'; /** IFC classes it can be used on; '*': any element. */ types: string[]; query?: string;
    /** In 3D, completes with the click's ray (`ToolInput.ray`) even where no element is hit: a tool that finds what it picks itself (a part's driving body, drawn as a ghost: decision 3182). */
    ray?: boolean;
    /** What the HUD says the tool asks for, after its label (Align in 3D: the reference face, then the face to move). */
    hint?: string };

/** Where a face pick landed: the point (model x, y, z; in plan x, y only) and, in 3D, the normal of the triangle hit. */
/** Where a ray hit a face: the point, the triangle's normal, and (for a face tool, on a mesh) the flat face's outline from its coplanar neighbours. */
export interface FaceHit { point: number[]; normal?: number[]; outline?: number[][] }

export interface ToolInput {
  points: Vec2[]; entity?: NodeDto; face?: FaceHit;
  /** In 3D, the keys held on a face or pick tool's click (Ctrl/Shift on Align's pick: one element after another, decision 4151). */
  mods?: { shift: boolean; ctrl: boolean; alt: boolean };
  /** In 3D, the click's ray in the world (a face tool's, decision 3182): where it starts and the unit direction it runs. */
  ray?: { origin: number[]; dir: number[] };
  /** The length typed in the live input (m) when the last point came from it, so a tool may measure along its own path rather than the screen. */
  typed?: number;
  /** An outline drawn with curved edges (forum topic 97): each edge's rise off its chord, edge i from point i to the next (the last back to the first), left of it positive. */
  arcs?: number[];
  /** An outline with edges along an ellipse (audit S4): each edge's ellipse or null, as the engine's `ellipses` takes them. */
  ellipses?: unknown[];
  /** In the 3D view, the height (m) of each point as clicked (a snap on a ridge, a corner above the level); a tool that measures in space reads it, the others work on the level. */
  heights?: number[];
  /** Screen rotation of the active 2D view (degrees, counter-clockwise): text tools align to the screen X-axis (forum #110). */
  rotation?: number;
  /** In a section or an elevation, the view's frame: (x, y) is origin + right·x + up·y in the model (metres); clip is its visible interval along dir from origin (from the cut to a finite far limit, or to null when open; absent: no clip). */
  frame?: { origin: number[]; right: number[]; up: number[]; dir?: number[]; depth?: number; clip?: { from: number; to: number | null }; x0?: number; x1?: number };
  /** True when a centre-start-end arc gesture completed as a full circle (e.g. double-click on start point: forum topic 293). */
  fullCircle?: boolean;
}

/** What a tool's completion can use: the storey it draws on, and the engine. */
export interface ToolContext {
  storeyId: string;
  /** The view the tool works in (annotations go on it). */
  viewId: string;
  execute: (command: string, args?: Record<string, unknown>) => Promise<unknown>;
}

export interface ToolDef {
  id: string;
  label: string;
  /** A lucide icon, or one of Lapin's own (`ui/src/icons`). */
  icon: Icon;
  /** The discipline its icon is tinted by when Icon colours is on (platform/discipline.ts); without it, the owning module's. */
  discipline?: 'architecture' | 'structure' | 'mechanical' | 'electrical' | 'plumbing' | 'civil' | 'fire' | 'telecom';
  /** Two-letter shortcut, as in Revit (WA, DR…). */
  shortcut?: string;
  /** Other names for what this tool does, so a tab that already has one of them in its own group of the same label does not show this one too (Delete: Erase). */
  alsoCalled?: string[];
  /** What its button says when hovered, after its name (a script's tool: its header's or lapin.ui.tool's tooltip, shown as written). */
  tooltip?: string;
  /** A tool drawn in a view: its gesture and what it does at the end. */
  gesture?: Gesture;
  complete?: (input: ToolInput, ctx: ToolContext) => Promise<void> | void;
  /** A button: what it does when pressed (a tool with a gesture is switched on instead). */
  run?: () => void;
  /**
   * A pulldown (decision 528: a script's `lapin.ui.menu`): its button in the ribbon and in My tools opens a list of these
   * tools (shell/pulldown.ts), each pressed as itself. Elsewhere (Commands…, a quick slot) its `run` is pressed, which
   * should open the same list.
   */
  items?: readonly ToolDef[];
  /**
   * With `items`: a split button (forum topic 439, decision 2421). Its button presses the tool it shows (the first of `items`,
   * or the one picked or on last), and a small arrow beside it opens the list. Without it a pulldown's button opens the list.
   */
  split?: boolean;
  /** In a pulldown's list: what the entry says when it is not the button's own label (the smart Dimension: Smart). */
  menuLabel?: string;
  /** In a pulldown's list: the typed command shown at the entry's right (Angle: DAN). */
  command?: string;
  /** A button that stays lit while it is true (a choice among buttons: the shell's Built model); asked again with `refreshRibbon`. */
  lit?: () => boolean;
  /** A button that works only for some selections (Create similar): false greys it out; asked as the selection changes. */
  enabled?: () => boolean;
  /** The mode the tool is in now (a chain tool's Line or Arc): its gesture follows it, so a change starts the gesture over. */
  mode?: () => string;
  /** What Space does while the tool is on and nothing is typed (a door's other hand). */
  space?: () => void;
  /** What Space does now, in a few words, for the hint over the view (a wall: the line on the other side). */
  spaceHint?: () => string | null;
  /**
   * Letters the tool takes as its options once its gesture has a point placed (an MEP run's planes: F, C, W, and E for a typed
   * elevation), as a CAD command's options are typed while it asks for input: not the start of a shortcut then. `keys`: the
   * letters (upper case) it takes now; `take`: what one does.
   */
  letters?: { keys: () => string; take: (key: string) => void };
  /**
   * In the 3D view, its points are drawn where they were snapped, at their heights, not on the level (Measure on a point cloud);
   * `liveInfo` says what the points so far and the cursor's measure (x, y, z each), shown in the tool's chip (a running total, an area).
   */
  inSpace?: boolean;
  liveInfo?: (points: readonly { x: number; y: number; z: number }[]) => string | null;
  /** A plan and the 3D view write each leg's length at its middle while the points are placed, the running `liveInfo` beside the cursor (Measure, forum topic 360). */
  legLabels?: boolean;
  /**
   * The points placed so far, each time they change (a click, Backspace, a new start): in the model's coordinates, `z` given where
   * the view knows the height (the 3D view; a section's or an elevation's point on its plane), left out in a plan or a drafting
   * view. Measure writes each new point's coordinates on the command line (in-app report #261, decision 2191).
   */
  pointsPlaced?: (points: readonly { x: number; y: number; z?: number }[], where: 'plan' | 'drawing' | '3d') => void;
  /** What the tool says beside the cursor while a segment is drawn, after its length and angle (an MEP run: its plane and elevation). */
  cursorInfo?: ComponentType;
  /** What the tool lets one choose while it is on (the line a wall is drawn on), shown in the command line's bar. */
  options?: ComponentType;
  /** Its geometry methods (a wall's Line or Arc kinds), shown in the bar and in the floating methods palette (decision 1021); a bar of the outline tools gives them itself. */
  methods?: DrawMethods;
  /** What it puts down, shown in Properties while it is on (the type a wall is drawn with), before the first click. */
  properties?: ComponentType;
  /** The types it puts down: their class, and its current one read and set, so a quick slot holds the tool with a type (decision 260). */
  typed?: TypedTool;
  /** Points it snaps to in a plan besides what the plan shows, given the plan's storey (a pad footing: the columns of the storey above, decision 507). */
  snapPoints?: (storeyId: string | null) => Vec2[];
  /**
   * Points that win over every other snap within reach while its gesture is on, in plans and in 3D, taken even where something
   * stands in front of them in 3D (an MEP run's ports, forum topic 451): each its place in the model, the name its marker shows
   * and its storey (a plan offers those of its own storey, and those of none).
   */
  priorityPoints?: () => readonly PriorityPoint[];
  /** The tool places by an insertion anchor (forum topic 226): all nine points of the element's box, or the three along a wall (a door, a window). F4 steps it; its selector is in the bar. */
  anchor?: 'box' | 'along';
  /** The tool whose anchor this one places by, when not its own: the Opening tool's, the kind it puts (a door's, a wall opening's), so F4 steps what the bar shows. */
  anchorTool?: string;
}

/** A point a tool snaps to before anything else (ToolDef.priorityPoints): where it is in the model, its marker's name, its storey. */
export interface PriorityPoint { at: { x: number; y: number; z: number }; label: string; storeyId?: string | null }

/** A tool's types, for a quick slot holding the tool with one of them and for the catalog (decision 263). */
export interface TypedTool {
  cls: string;
  get: () => string | null;
  set: (id: string | null) => void;
  /** The dialog its types are edited in. */
  dialog?: string;
  /** A type drawn small for the catalog: its layers, its elevation, its profile. */
  thumb?: ComponentType<{ type: NodeDto }>;
  /** A type in a few words (its layers and thickness, a door's size). */
  about?: (type: NodeDto) => string | null;
  /** The tool offers No type besides its types (walls and floors, forum chat, Akani 18.12.2026): chosen, `get` gives NO_TYPE (app/noType.ts). */
  noType?: boolean;
}

/**
 * A source of the Place catalogue (audit 2026-11-15, S15; docs/plan-user-extensibility.md §4.1): what a module lets one put in a
 * view (symbols, components, parts, furniture, MEP equipment), shown with the other sources' in one dialog with one search.
 */
export interface PlaceSourceDef {
  id: string;
  label: string;
  /** Its place among the sources (lower first). */
  order?: number;
  /** Its entries, read while the catalogue is open (a React hook: it may read stores and ask the engine). */
  useEntries: () => PlaceEntry[];
  /** The dialog its entries are made and edited in (Symbols…, Families…), opened from the catalogue. */
  manage?: { label: string; run: () => void };
}

export interface PlaceEntry {
  key: string;
  name: string;
  /** Where it is kept or what kind it is (Built-in, This project, This computer; Seating, Heating…), its heading in the list. */
  group?: string;
  /** A few words on it (its size, its uses). */
  about?: string;
  /** It drawn small. */
  thumb?: ReactNode;
  /** Starts placing it (the catalogue has closed). */
  place: () => void | Promise<void>;
}

export interface RibbonGroupDef {
  label: string; tools: ToolDef[]; small?: ToolDef[];
  /**
   * For a group drawn as small buttons only (the Draft tab's low band, decision 2570): how many of the first `small` tools stand as large
   * buttons with their names when the ribbon shows names (Comfortable, "Large with names"; decision 2780); the icon band of the
   * dense modes keeps them all small. See app/ribbonLayout.ts.
   */
  named?: number;
  /** Another module's group on the same tab this one goes after (the gates after the Site tab's Landscape); else in module order. */
  after?: string;
  /** Shown only while this holds (the scripting module's Developer group: Preferences → Developer extras on). The ribbon draws again when a preference changes. */
  shown?: () => boolean;
  /**
   * Worked out when the tabs are merged (platform/ribbon.ts), never set by a module: the discipline whose module owns the group, or
   * of the tab for a general module's group in a discipline's tab. Its general tools are tinted by it (Icon colours); the Modify and
   * Group groups, and the tabs that are not a discipline's (Manage, View, Annotate, Draft), have none.
   */
  discipline?: 'architecture' | 'structure' | 'mechanical' | 'electrical' | 'plumbing' | 'civil' | 'fire' | 'telecom';
}

export interface RibbonTabDef {
  id: string;
  label: string;
  groups: RibbonGroupDef[];
  /** Shared groups another module offers (core's "modify"), shown after this tab's own. */
  include?: string[];
  /** Lower comes first (Architecture before Annotate). */
  order: number;
  /** The context its label is translated in, when the same English word means something else elsewhere (Planning: the schedule, not urbanism). */
  i18nCtx?: string;
  /**
   * A contextual tab (decision 3676): shown only while the edit scope that carries it is on (`Scope.tab`), after the others,
   * coloured apart, and the current tab while it is shown. Never listed in a workspace.
   */
  contextual?: boolean;
  /** Its icon on the ribbon's rail (a tab has none of its own, the first tool's stands in): the Modify tab's. */
  icon?: Icon;
}

/** A kind of view a module adds to the panes (the planning module's Gantt): its tab's label and what draws it. */
export interface ModuleViewDef { label: string; component: ComponentType }

/** One engine command a grip asks for; several grips dragged together go as one edit (edit.batch). */
export interface GripStep { command: string; args: Record<string, unknown> }

/**
 * A handle shown on a selected element, to drag: a wall's axis ends, a
 * slab's vertices and edge middles, a circle's radius. Grips of several
 * selected elements at one point become one grip that moves them all.
 */
/** The keys held with a grip's drag (`Grip.step`). */
export interface GripMods { alt?: boolean; ctrl?: boolean; shift?: boolean }

export interface Grip {
  /** Unique within its element. */
  key: string;
  at: Vec2;
  /** `anchor`: a rebar's anchor standing the cover outside the bar, dragged onto the formwork's face (decision 226). `slope`: a roof edge's slope/gable indicator. `height`: a whole wall's height, in another colour than a layer's grip (forum topic 460). */
  kind?: 'end' | 'vertex' | 'edgeMid' | 'centre' | 'radius' | 'move' | 'rotate' | 'flip' | 'anchor' | 'slope' | 'control' | 'height';
  /** A flip arrow's or slope indicator's direction (model units); drawn a little way out/in from `at` along it. */
  dir?: Vec2;
  /** Arc or circle centre for radial / angular grip drags (forum topic 293): live input measures radius and angle from this centre. */
  center?: Vec2;
  /**
   * Stretch (GitHub #130, decision 1370): how the grip takes part when a crossing window takes it. `false`: never (a circle's
   * quadrant, a corner two walls share). Grips of one element with the same `set` move together by one command (an outline's
   * corners inside the window, the rest staying); without one, a grip alone inside moves by its own `step`.
   */
  stretch?: false | { set: string; move: (keys: string[], by: Vec2) => GripStep | null };
  /** A flip arrow, a slope indicator or a placed symbol's control (decision 1373): what a click does. */
  click?: () => GripStep | null;
  /** A slope indicator's label (e.g. `30°` or `G`). */
  label?: string;
  /** A roof edge's resolved kind and whether it has an explicit per-edge override. */
  slope?: { kind: 'eave' | 'gable'; override?: boolean };
  /** What the grip does, shown over it. */
  title?: string;
  /**
   * Gives way to another grip under the pointer: picked only when no other grip is in reach (the hatch origin, which by default
   * sits on an outline's first corner and would else take that corner's drag and right-click).
   */
  yields?: boolean;
  /** The element it belongs to (gripsOf fills it in). */
  owner?: string;
  /** The view it is drawn in, when it belongs to one (a drafted shape's view); else every 2D view. */
  view?: string;
  /**
   * What dragging it to a point does, as one engine command; `alt`: Alt was held at the drop (a wall's end then joins nothing,
   * decision 1076); `ctrl`: Ctrl/⌘ was held (an arc's end keeps its radius, its middle its centre: issue #189, decision 1132);
   * `shift`: Shift was held when the drag began (a grid axis's end: every end lined up with it moves, forum topic 421 §5a).
   */
  step?: (to: Vec2, mods?: GripMods) => GripStep | null;
  /**
   * An end of an arc (issue #189, decision 1132): its circle. A drag moves the end alone, the arc redrawn through its other end
   * and its middle as they are (a three-point arc); Ctrl/⌘ held while dragging keeps the end on this circle (the radius kept,
   * only the length changes), as the Extension snap on the arc's own circle does.
   */
  round?: { c: Vec2; r: number };
  /** A point of a drafted shape: its sketch, where a constrained sketch follows the drag (`studio.dragSketch`, previewed live). */
  sketch?: { viewId: string; shape: string; part: string };
  /**
   * An end of a straight element (decision 865): the fixed other end and the unit direction from it to this end. Ctrl/⌘ held
   * while dragging keeps the point on that line (the element lengthens or shortens along its own angle); with polar on, the
   * line is always offered as the "own angle" guide.
   */
  along?: { from: Vec2; dir: Vec2 };
  /**
   * The points a dragged grip is held horizontal or vertical to (forum topic 421, decision 1790): an outline corner's neighbours.
   * None: its `along.from` (the other end), else where the drag started.
   */
  square?: Vec2[];
  /** The element's line as the drag would make it, drawn while it is dragged (a wall's top in an elevation; forum topic 392). */
  trace?: (at: Vec2) => Vec2[] | null;
  /** Where a drag puts it, kept to its own angles (a tag's knee, decision 331); `free` while Shift is held. */
  constrain?: (to: Vec2, free: boolean) => Vec2;
  /**
   * A guide shown while it is dragged to `at` (a dimension line stacked at the set distance from a parallel one, forum topic
   * 236: that line, and what the distance is); null: none there.
   */
  guide?: (at: Vec2, mods?: { alt?: boolean }) => { a: Vec2; b: Vec2; label?: string } | null;
  /** For grips that are not one command: do it. */
  move?: (to: Vec2) => Promise<unknown> | void;
  /** Ctrl/⌘-click: insert a vertex here (an edge's middle). */
  insert?: () => GripStep | null;
  /** Ctrl/⌘-drag (with `insert`): insert a vertex where the grip is dropped; a Ctrl/⌘-click still does `insert`. */
  insertAt?: (to: Vec2) => GripStep | null;
  /** Ctrl/⌘-click: take this vertex out. */
  remove?: () => GripStep | null;
  /**
   * An outline's edge (its two ends) with `addCornerAt`: a right-click near the edge of a selected element offers "Add corner here",
   * which puts a vertex on the edge at the point clicked (forum topic 97). A vertex grip's `remove` is offered as "Remove corner".
   */
  edge?: Vec2[];
  addCornerAt?: (to: Vec2) => GripStep | null;
  /** An outline's edge that may be curved (forum topic 97, stage 2): a right-click near it offers "Make arc" (straight) or "Make straight" (curved). */
  bend?: () => GripStep | null;
  straighten?: () => GripStep | null;
  /**
   * An outline's corner that may be rounded or cut (forum topic 97): a right-click on it offers "Fillet corner…" and "Chamfer
   * corner…", the radius or distance typed; `straight` says whether both its edges are straight (else they are offered disabled).
   * A railing's corner offers them too, and a wall's end joined to another wall (its grip's right-click): the two walls filleted.
   */
  corner?: { straight: boolean; fillet: (radius: number) => GripStep | null; chamfer: (distance: number) => GripStep | null };
  /** Alt-click (a click, not a drag) does `remove` as well, as Ctrl/⌘-click does (a dimension's point, forum topic 74); a drag with Alt still moves it alone. */
  altRemove?: boolean;
  /** Ctrl/⌘-click: continue from here (a dimension line's end: the next clicks add points beyond it, forum topic 74). Runs before `insert` and `remove`. */
  extend?: () => void;
  /**
   * What `remove` takes out when it is a thing of its own (a roof window on its roof: "Remove roof window"): offered on a
   * right-click on the grip, and Delete over the grip does it instead of deleting the selection (decision 280).
   */
  removeLabel?: string;
  /** More a right-click on the grip offers (a wall's end: "Don't join at this end", decision 546), each one engine command. */
  menu?: { label: string; run: () => GripStep | null }[];
  /**
   * An outline's edge middle: the whole outline offset at once, every edge (Archicad's "Offset all edges"; decision 609).
   * Shift-drag on the grip offsets it live by the distance the cursor is out along `normal` (outward, unit), typed too;
   * "Offset outline…" in the selection's right-click menu asks the distance (+ outward, − inward). The engine works the
   * offset out (`outline.offset`) and `save` writes it as the element's own update, one undo step.
   */
  offsetAll?: OutlineOffsetGrip;
  /**
   * The side of an outline or a chain this grip stands for (its middle diamond, a wall's or a beam's arc grip), for the edge
   * palette a click on it opens (forum topic 375, decision 1135): Insert new node, Curve edge, Edit segment using tangent, Make
   * straight, Offset edge, Offset all edges. Each one command, one undo step.
   */
  side?: GripSide;
  /**
   * A short text drawn beside the grip (forum topic 230, decision 1171): a hardscape corner's number, a picked terrain point's
   * elevation, "kerb" on a hardscape's edge that has one.
   */
  badge?: string;
  /**
   * A corner or a point with a height of its own (forum topic 230, decisions 1171–1172): a click on its grip opens the edge
   * palette with its elevation written, relative to ±0.00 or as an altitude (Preferences → Coordinates), and "Elevation" to
   * type a new one. `z` is the model height; `set` the one command a new model height makes.
   */
  elevation?: { z: number; set: (z: number) => GripStep | null };
  /**
   * An on or off the edge palette offers on this side (forum topic 230, decision 1170: a hardscape edge's kerb): its name, what
   * it does, whether it is on now, and the one command that switches it.
   */
  edgeSwitch?: { label: string; title: string; on: boolean; toggle: () => GripStep | null };
}

/** A side as the edge palette (forum topic 375) edits it; what it cannot do is left out. */
export interface GripSide {
  /** The side from its first end to its second, an arc rising `rise` off its chord (to the left when positive), straight at 0. */
  arc: { a: Vec2; b: Vec2; rise: number };
  /** The way the side before it runs into its first end, and the way the side after it leaves its second (unit); none at a chain's free end. */
  before?: Vec2;
  after?: Vec2;
  /** The side bent to this rise (0: straight). */
  bendTo?: (rise: number) => GripStep | null;
  /** A node put on the side at the point (a wall or a beam split there). */
  insertAt?: (at: Vec2) => GripStep | null;
  /** The side moved parallel to itself through the point (an outline's ends slide along their neighbours; a wall moves whole). */
  offsetTo?: (to: Vec2) => GripStep | null;
}

/**
 * What an outline's edge grip lends to "Offset outline": the outline as it is (with its elliptical edges, audit S4: the engine
 * lays the curve at the distance from an ellipse in chords), its outward normal at that edge, and its update.
 */
export interface OutlineOffsetGrip {
  outline: { pts: Vec2[]; arcs?: number[]; edges?: unknown[]; ellipses?: unknown[] };
  normal: Vec2;
  save: (next: { pts: Vec2[]; arcs?: number[]; edges?: unknown[] }) => GripStep | null;
}

/** A point in the model (m), z up. */
export interface Vec3 { x: number; y: number; z: number }

/**
 * A handle shown on a selected element in 3D only, dragged along a line through it (decision 610): a wall's top up and down
 * (its height, or its top's offset when the top goes to a storey), a wall's face across it (the wall moved sideways, a
 * curved wall's radius about its centre), a floor's top (its offset from the storey), a roof's eave (its wall plate). A
 * vertical one is dragged on a plane through it facing the camera; the other elements' corners, edges and faces give the
 * point it goes to (their height, or their place across), and the distance can be typed.
 */
/** A module's free turns and scales for the 3D view's gizmo (`ModuleUi.gizmo3d`). */
export interface Gizmo3DOps {
  /** Whether this element is the module's to turn about any axis and to scale. */
  owns: (node: NodeDto) => boolean;
  /** Turned by `degrees` (right-handed) about `axis` through `centre`, all in the model. */
  turn: (ids: string[], centre: Vec3, axis: Vec3, degrees: number) => Promise<unknown>;
  /** Scaled by `factor` about `centre`, every way, or along `axis` alone. */
  scale?: (ids: string[], centre: Vec3, factor: number, axis: Vec3 | null) => Promise<unknown>;
}

export interface Grip3D {
  /** Unique within its element. */
  key: string;
  at: Vec3;
  /** The line it moves along, a unit vector: up (0, 0, 1) for a height. */
  dir: Vec3;
  kind: 'height' | 'face';
  /** What dragging it, and its title. */
  title?: string;
  /** The element it belongs to (grips3dOf fills it in). */
  owner?: string;
  /**
   * A second way it moves (a unit vector across `dir`): dragged on the plane of the two, `along` metres this way (a wall's top
   * point along the wall and up; forum topic 392, decision 1219). Shift held keeps `by` at 0 (the point keeps its height).
   */
  across?: Vec3;
  /** What moving it `by` metres along `dir` (and `along` metres along `across`) does, as one engine command; null: nothing (refused before asking). */
  step: (by: number, along?: number) => GripStep | null;
  /**
   * The element as the move would make it, while it is dragged (forum topic 392): an engine query answering `{parts: [{positions,
   * indices, edges}]}` (the wall built with the dragged top), drawn as a ghost; asked again as the grip moves, one at a time.
   */
  preview?: (by: number, along: number) => { query: string; args: Record<string, unknown> } | null;
  /** What a click on it (pressed and let go without moving it) does, as one engine command; none: nothing. */
  click?: () => GripStep | null;
  /** Drawn filled: one of a set the user chose (a terrain's control points). */
  marked?: boolean;
  /** A short text drawn beside it (a hardscape corner's number, a picked terrain point's elevation; forum topic 230). */
  badge?: string;
  /**
   * How far `at` lies along `dir` from where its distances are counted (a curtain wall's grid line from the wall's start or base;
   * forum topic 401): the snap step rounds that distance, not the move. None: the move is rounded.
   */
  measure?: number;
  /** Drawn whichever side the camera is on (a curtain wall's grid line, moved along the wall, not across a face; forum topic 401). */
  bothSides?: boolean;
  /** Its right-click menu (forum topic 401: a grid line removed or given back to its rule), each item one engine command. */
  menu?: { label: string; run: () => GripStep | null }[];
  /**
   * Temporary dimensions while it is dragged, and once it was let go or clicked (forum topic 401): for the grip moved `by` metres,
   * each from `a` to `b` (model points), drawn `out` (a unit vector) off them, its value typed to move the grip (one engine command).
   */
  dims?: (by: number) => GripDim3[];
}

/** A 3D grip's temporary dimension (forum topic 401): its ends, the side it is drawn on, its value and what typing it does. */
export interface GripDim3 { key: string; a: Vec3; b: Vec3; out: Vec3; value: number; set?: (value: number) => GripStep | null; title?: string }

/** A mark the engine drew: an annotation's points as drawn now, and what it tells of itself in `data`. */
/** A drawing's mark: an annotation, or (pick) an element's own pick lines from the drawing, never drawn. data.of: the element a tag marks. */
/** behind: drafting sent behind the model (decision 339), picked only where the model has nothing under the point. */
/** hit: the area a click inside takes (a hatch, a filled shape: even-odd loops x, y, …); solid: opaque, over the model drawn under it. */
export interface MarkDto { id: string; segments: number[]; snaps?: number[]; data?: Record<string, unknown>; pick?: boolean; behind?: boolean; hit?: { solid: boolean; loops: number[][] } }

/**
 * What a 2D view lends an entity's grips: the mark the engine drew it with (its own id), every mark of its (the owner's id or
 * `${owner}:…`: a type's stirrups on a beam, a bar seen in another view), and the view they are drawn in.
 */
export interface GripView {
  mark?: MarkDto; marks?: MarkDto[]; view?: string;
  /** A section's or an elevation's frame (a drawing point (x, y) is origin + right·x + up·y; dir looks into it), its kind, and whether it is developed (forum topic 89: a layer's edges placed in it). */
  frame?: { origin: number[]; right: number[]; up: number[]; dir: number[] } | null; kind?: string | null; developed?: boolean;
}

/** A line drawn over a selected element: its axis (walls, beams), its outline (slabs, roofs), its sketch (Studio). */
export interface RefLine {
  points: Vec2[]; closed: boolean; /** reference: a wall's kept reference line (decision 685). */ kind: 'axis' | 'outline' | 'sketch' | 'reference'; view?: string; /** A grid axis's tag: drawn only when that axis is selected. */ tag?: string;
  /** A wall's axis: an arrowhead the way it was drawn and its faces' letters, R on its right, L on its left (report #79; viewport/faceMarks.ts). */
  faces?: boolean;
}

/** A section of the properties panel for a selected entity of some IFC classes. */
export interface PropertySectionDef {
  id: string;
  label: string;
  /** The IFC classes it is for; '*': any (with `shows` to say for which). */
  classes: string[];
  /** Whether it shows for this entity at all (a section for any class that only some entities need). */
  shows?: (node: NodeDto) => boolean;
  component: ComponentType<{ node: NodeDto }>;
  /** True when the section shows this node's own fields itself, so the panel leaves out the class's generic ones. */
  replacesFields?: (node: NodeDto) => boolean;
  /** The keys of the class's fields this node shows, when one class holds entities of different kinds (a pipe segment is a run or a stack); null: all of them. */
  fieldKeys?: (node: NodeDto) => string[] | null;
}

/** What a row of a panel built from descriptor files is given (forum topic 571): the element, the property and its descriptor. */
export interface PropRowProps {
  node: NodeDto;
  name: string;
  d: PropertyDescriptor;
  /** The letter of the picture its sub-category shows, while the picture is open. */
  letter?: string;
}

/**
 * A class's Properties panel built from descriptor files (forum topic 571; docs/plan-properties-descriptors.md): where its
 * properties go (`layout`, data) and the rows that draw them, by property name (a row draws nothing where the property does
 * not apply). The panel places the modules' sections the layout names (`@id`) and puts the others where they were. A class
 * without one keeps the panel it had.
 */
export interface PropertyLayoutDef {
  classes: string[];
  layout: ClassLayout;
  rows: Record<string, ComponentType<PropRowProps>>;
  /** The ids of the sections its rows stand in for (the wall's Wall section): not shown while the layout is. */
  replaces?: string[];
  /** The element's tools (Flip, Reverse…), which are not properties: a strip at the top of its Model tab. */
  tools?: ComponentType<{ node: NodeDto }>;
}

/** One action of the File menu (shell/fileActions.ts), by its stable id ("file.save"): what a module may replace. */
export interface FileAction {
  id: string;
  label: string;
  run: () => unknown;
  /** The keyboard command whose keys the menu shows beside it (app.save). */
  keys?: string;
  /** Shown only while this holds (Share session: not in the browser). */
  shown?: () => boolean;
  /** The item's data-menu attribute, what the user guide's scenes find it by. */
  menu?: string;
}

/** The File menu's submenus a module may add entries to (shell/fileActions.ts, `hostSections`). */
export type FileMenuSection = 'import' | 'export' | 'collaborate';

/**
 * A File-menu entry a module adds (decision 952: an extension's connector, File → Collaborate → Converge IFC: Send…), after
 * the menu's own entries of that submenu. Its id is the module's (`convergeifc.send`); an id the menu has already is left out.
 */
export interface ModuleFileAction extends FileAction { section: FileMenuSection }

/**
 * What a module replaces of the others' (docs/overrides.md), by id: each gets what it replaces (the next module's
 * replacement wraps this one's, in load order) and returns what stands in its place. A tool keeps its id; a dialog or
 * a view may stand where nothing was (its original is null then). Nothing in the editions of this repository uses it.
 */
export interface Replaces {
  /** By ToolDef id (architecture.wall): wherever the tool is, its tabs, shared groups and quick tools. */
  tools?: Record<string, (original: ToolDef) => ToolDef>;
  /** By the store's `dialog` key (a module's, or the shell's: share, palette…). */
  dialogs?: Record<string, (original: ComponentType | null) => ComponentType>;
  /** By a pane's module view kind (gantt). */
  views?: Record<string, (original: ModuleViewDef | null) => ModuleViewDef>;
  /** By the File menu's action id (file.save); the keyboard's New, Open, Save and Save as run the same. */
  fileActions?: Record<string, (original: FileAction) => FileAction>;
}

/** What a door or window being placed asks of the modules: where along its host's axis (m from its start), how wide, of which type. */
export interface PlacementRequest { kind: 'door' | 'window' | 'opening'; host: NodeDto; along: number; width: number; typeId: string | null }
/** What a door or window tool says of what it would put (`placing`): its size and type, and how far along the wall its centre lies from the cursor's place (the insertion anchor and the grid). */
/** What is placed along a host: a door, a window, or an opening of a shape with nothing in it (forum topic 528: no type). */
export type PlacingWhat = { kind: 'door' | 'window' | 'opening'; width: number; typeId: string | null; shift?: number };
/** The answer: whether it fits, the reason when it does not (a sentence, shown by the cursor), and the place along the host's axis where it does. */
export interface PlacementVerdict { ok: boolean; message?: string; snapAlong?: number }

/**
 * What a module's plan overlay is given: the plan's own transform (the view's pan, zoom and true-north turn), so it can
 * draw in model coordinates inside the plan's SVG and read where the pointer is in the model.
 */
/** What a 3D overlay is given: the view's camera and canvas, its scene and how to ask it to draw again. */
export interface Overlay3DProps {
  camera: React.RefObject<THREE.Camera | null>;
  canvas: React.RefObject<HTMLElement | null>;
  scene?: React.RefObject<THREE.Scene | null>;
  invalidate?: React.RefObject<() => void>;
}

export interface PlanOverlayProps {
  /** A model point (metres) as the plan shows it, in SVG pixels. */
  toScreen: (p: Vec2) => { x: number; y: number };
  /** An SVG point (pixels, from the plan's top left) as a model point. */
  toWorld: (x: number, y: number) => Vec2;
  /** Pixels per metre. */
  scale: number;
  /** The plan turned on screen (radians; true north up), 0 otherwise. */
  rotation: number;
  /** The plan: its view's id when it has one (else null) and its storey's. */
  view: { id: string | null; storeyId: string | null };
}

/**
 * What a module's section or elevation overlay is given (decision 511): the view's transform (a drawing point in metres, x
 * along the view and y up, as the view shows it), the view's id, and its drawing's frame and marks: where the drawing lies
 * in the model ((x, y) is origin + right·x + up·y; `developed`: a jogged or curved section of several pieces).
 */
export interface DrawingOverlayProps {
  toScreen: (p: Vec2) => { x: number; y: number };
  toWorld: (x: number, y: number) => Vec2;
  /** Pixels per metre. */
  scale: number;
  view: { id: string | null };
  drawing: {
    kind?: string; frame?: { origin: number[]; right: number[]; up: number[]; dir: number[] }; depth?: number;
    clip?: { from: number; to: number | null };
    frames?: { origin: number[]; right: number[]; up: number[]; dir: number[]; x0: number; x1: number; clip?: { from: number; to: number | null } | null }[];
    developed: boolean; marks?: MarkDto[];
  } | null;
}

export interface LapinModule {
  id: string;
  name: string;
  /** One line for the about / product pages. */
  summary: string;
  /** Tabs; a tab with the id of another module's tab adds its groups to it (phases into Manage). */
  tabs?: RibbonTabDef[];
  /** Groups other modules' tabs can include by id (core's "modify": move, copy, rotate…). */
  sharedGroups?: Record<string, RibbonGroupDef>;
  /**
   * Tools whose button went into another tool (audit 2026-11-15, stage 2: three Mitre buttons became one Joins group): off the ribbon,
   * but still tools, so a quick slot, My tools, a user's shortcut or a saved interface naming the id keeps working, as do the tool's
   * own default letters (found by findTool, listed with the commands under Other).
   */
  legacyTools?: ToolDef[];
  /** Tools for the viewport hotbar (1–9), in order. */
  hotbar?: ToolDef[];
  /**
   * Tools it gives the model assistant (assistant/contract.ts; the scan module's, Scan to BIM S3), asked for each question:
   * null when they have nothing to work on now (no point cloud linked). The desktop's only: a module leaves it out of the web
   * build (`import.meta.env.VITE_ENGINE !== 'worker'`), as the assistant is.
   */
  assistant?: () => AssistantToolSet | null;
  propertySections?: PropertySectionDef[];
  /** What its properties are (forum topic 571): added to the shell's registry, a name already there kept as it was. */
  propertyRegistry?: PropertyRegistry;
  /** Classes whose Properties panel it builds from a layout (forum topic 571). */
  propertyLayouts?: PropertyLayoutDef[];
  /**
   * The properties panel of a part of an element selected on its own (`owner#tag`, as a grid's axis is: a stair's railing,
   * `stairId#railing:left`), by the owner's IFC class; null when it does not show that tag.
   */
  subSelectionPanels?: Record<string, ComponentType<{ owner: NodeDto; tag: string; id: string }>>;
  /**
   * The part of an element a click in 3D selects on its own, from the key of the part it met (a stair's `railing:left` → its
   * tag `railing:left`, selected as `stairId#railing:left`), by the element's IFC class; null: the element.
   */
  subSelectionPick?: Record<string, (node: NodeDto, partKey: string) => string | null>;
  /** Kinds of view the module adds, by the pane's `view` (the Gantt): shown in a pane, a tab, a window of their own. */
  views?: Record<string, ModuleViewDef>;
  /** Dialogs the module opens (by the store's `dialog`). */
  dialogs?: Record<string, ComponentType>;
  /** Mounted (invisible) while the workspace is open: what keeps a module's state in step with the model. */
  background?: ComponentType;
  /** Drawn in the status bar, after the project's own items (Archicad's "model changed"): each draws nothing when it has nothing to say. */
  statusItems?: ComponentType[];
  /** The grips of a selected entity, by IFC class (with what the view drew of it, when it draws it itself). */
  grips?: Record<string, (node: NodeDto, view?: GripView) => Grip[]>;
  /** The grips of a selected entity in 3D only (heights, faces; Grip3D), by IFC class. */
  grips3d?: Record<string, (node: NodeDto) => Grip3D[]>;
  /** The lines drawn over a selected entity (its axis, its outline), by IFC class. */
  references?: Record<string, (node: NodeDto, view?: GripView) => RefLine[]>;
  /** Create Similar (CS): the tool that builds this class, set up like the element (its type, its style). */
  similar?: Record<string, (node: NodeDto) => void>;
  /**
   * Create Similar for elements a class alone does not tell apart (MEP nodes of many classes by their role, Studio's placed parts):
   * what starts the tool like the element, or null when this module does not make it. Asked after `similar`.
   */
  similarFor?: (node: NodeDto) => (() => void) | null;
  /** What this module offers the Place catalogue (S15). */
  placeSources?: PlaceSourceDef[];
  /** Match Type (MA): elements of this class given another type. */
  setType?: Record<string, (ids: string[], typeId: string) => Promise<unknown>>;
  /** Edit type… (decision 735): the types dialog opened on this type, by the type's class (else the dialog of the tool placing it). */
  editType?: Record<string, (typeId: string) => void>;
  /** What a type's configurator sets, shown and edited under Type parameters on its elements, by the type's class. */
  typeFields?: Record<string, ComponentType<{ type: NodeDto; node: NodeDto }>>;
  /** What the views draw highlighted with an entity selected (a task: its elements); null when nothing for it. */
  expandSelection?: (id: string, node: NodeDto | undefined) => readonly string[] | null;
  /** Shown over the active pane's model view (not over a module's own view): a card the selection is dragged from. */
  overlays?: ComponentType[];
  /** Groups of the project browser's Project tab the module adds (the ideation boards), after the documents, in the Other segment. */
  browserSections?: ComponentType[];
  /**
   * Drawn over every 3D view's canvas, projected by the camera it is given (the structural analysis' diagrams), or put in its
   * scene (the shells' contours: objects that take no ray, the view asked to draw again after). Nothing in it takes the pointer.
   */
  overlays3d?: ComponentType<Overlay3DProps>[];
  /**
   * What the 3D view's gizmo may do to this module's elements beyond the platform's move and turn about an upright axis
   * (element.transform): turn them about any axis and scale them (viewport/gizmoModel.ts; in-app idea #322, forum topic 541).
   * Asked only when every element selected is one `owns` accepts; each call is one undo step.
   */
  gizmo3d?: Gizmo3DOps;
  /**
   * Drawn inside every plan view's SVG, over its elements and grips, in the plan's own coordinates (`PlanOverlayProps`).
   * Nothing in it takes the pointer unless it asks: an element that should be clicked carries `data-overlay-hit` (and
   * `pointer-events: all`), and a press on it does not start a selection, a grip or a tool in the plan underneath.
   */
  planOverlays?: ComponentType<PlanOverlayProps>[];
  /** Drawn inside every section's and elevation's SVG, over its drawing and grips (`DrawingOverlayProps`), clicked as plan overlays are (`data-overlay-hit`). */
  drawingOverlays?: ComponentType<DrawingOverlayProps>[];
  /**
   * Where a grip of an element this module does not own would land (a grid axis of a generated block, kept to 10 mm):
   * asked while the grip is dragged, after the owner's own `constrain`, for every module in turn; the first to answer
   * with a point wins. Not asked while Shift is held (`free`), nor for a grip dragged along with others.
   */
  gripSnap?: (element: NodeDto, grip: Grip, to: Vec2, free: boolean) => Vec2 | undefined;
  /**
   * Whether a door or window fits where the cursor is, for hosts this module drives: asked (throttled) as the cursor moves
   * over a host while the Door or Window tool is on; null leaves the host to the next module and the engine. A refusal
   * (`ok: false`) draws the preview as an error with its `message` by the cursor, and `snapAlong` (m along the host's axis)
   * is where the click goes when the cursor is within a metre of it. The engine still has the last word at the click.
   */
  placementCheck?: (req: PlacementRequest) => Promise<PlacementVerdict | null> | PlacementVerdict | null;
  /** What it replaces of the other modules' and the shell's (an edition of its own; docs/overrides.md). */
  replaces?: Replaces;
  /** Entries it adds to the File menu's Import, Export or Collaborate submenu (an extension's plug-in has no other way in). */
  fileActions?: ModuleFileAction[];
  /**
   * What this module offers extensions' interface plug-ins, read through `@lapin/sdk`'s `module(id)`
   * (docs/plan-extension-modules.md §6.3): helpers a plug-in would otherwise import by path, which it cannot.
   */
  exports?: Record<string, unknown>;
  /** The version of `exports`, raised when something in it changes or goes away (as `"api"` in the engine's module.json). */
  api?: number;
}
