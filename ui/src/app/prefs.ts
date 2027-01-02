/**
 * The user's preferences (File → Preferences…, Ctrl+,): kept on this computer, the same for every project, read
 * when the app starts. The theme (light, dark, or as the system is), the 2D views' grid (adaptive: its step follows
 * the zoom; or fixed: one step, drawn and snapped to, whatever the zoom), the object snaps a cursor takes (as
 * AutoCAD's OSNAP settings), polar tracking's angle, and which coordinates the status line reads at the cursor
 * (the plan's own, the project base point's, the survey point's map coordinates, or the UCS's), and the project template a
 * new project starts from (decision 470), and Developer extras (decision 489: the Script panel, the Python it runs, the editor
 * a script opens in; off by default, as in Blender). On the desktop they are also kept in the user's folder (app/userSettings.ts). The display's own
 * switches (thin lines, the 3D view's navigation) stay in app/display.ts; the dialog shows them too.
 */

import { create } from 'zustand';
import { readBar } from './selectionBar';
import { readUserLayouts, type UserLayout } from '../shell/props/userLayout';
import { NAME_WIDTH_MAX, NAME_WIDTH_MIN } from '../shell/props/columns';
import type { SnapMode } from '../viewport/cad/snaps';
import { DEFAULT_SNAP_LOOK, readSnapLook, type SnapLook } from '../viewport/cad/snapLook';
import { DIM_REFS, OPENING_DIM_REFS, type DimRef, type OpeningDimRef } from '../viewport/lineDims';
import { DEFAULT_NAV_STYLE, NAV_STYLE_IDS, type NavStyleId } from './navStyle';
import { REVIEW_MODES, type ReviewMode } from '../viewport/impactReview';

/** The looks the interface wears: paper and graphite (Lapin's own), classic (a neutral grey desktop look), contrast (high contrast). */
export type ThemeName = 'paper' | 'graphite' | 'classic' | 'contrast';
export type LightTheme = Exclude<ThemeName, 'graphite'>;
export const LIGHT_THEMES: readonly LightTheme[] = ['paper', 'classic', 'contrast'];
export const THEME_NAMES: readonly ThemeName[] = ['paper', 'graphite', 'classic', 'contrast'];
export type ThemeChoice = ThemeName | 'system';
/** The look of the drawing areas (3D, plans, sections, sheets) apart from the panels: as the panels (the default), or paper or graphite whatever they wear. */
export type ViewportTheme = 'same' | 'paper' | 'graphite';
export const VIEWPORT_THEMES: readonly ViewportTheme[] = ['same', 'paper', 'graphite'];
export type IconColours = 'off' | 'discipline';
export type IconPalette = 'default' | 'safe';
export type GridMode = 'adaptive' | 'fixed';
export type CoordSystem = 'internal' | 'project' | 'survey' | 'ucs';

export interface Prefs {
  theme: ThemeChoice;
  /** The drawing areas' own look (forum request): `same` follows the panels' theme. */
  viewportTheme: ViewportTheme;
  /** The light look the sun/moon button goes back to from dark: the last light theme chosen. */
  lastLight: LightTheme;
  gridMode: GridMode;
  /** The fixed grid's step, metres. */
  gridStep: number;
  /** Every how many steps a line is drawn heavier. */
  gridMajor: number;
  /** Points snap to the grid where no object snap takes them. */
  gridSnap: boolean;
  snapModes: SnapMode[];
  /**
   * The object snaps there were when these settings were kept (forum topic 151): one added since is on when it is on by default,
   * whatever the snaps kept, and one turned off since stays off.
   */
  snapModesKnown: SnapMode[];
  /** Polar tracking's increment, degrees. */
  polarStep: number;
  coords: CoordSystem;
  /** The profile standards the pickers leave out for this user (decision 457): a standard added later shows. */
  profileStandardsHidden: string[];
  /** The profiles this user marked as favourites in the profile manager (docs/plan-profile-manager.md): `favouriteKey(library, name)`. */
  profileFavourites: string[];
  /** The profile standards a new project offers (null: all); the project keeps only the profiles its types use. */
  newProjectProfileStandards: string[] | null;
  /** The project template File → New starts from (decision 470): a template's id on this computer; null, Lapin's default. */
  defaultTemplate: string | null;
  /** The material standard a new project applies after it is made (stage 3 of the material graphics): a built-in standard's id; null, Lapin's own. Never taken from the language or the country. */
  newProjectMaterialStandard: string | null;
  /** Developer extras (decision 489): the Script panel (Python) on View → Developer, and the Python page. On by default (decision 2480); off: nothing of it shows. */
  developerExtras: boolean;
  /** The user switched Developer extras themselves: until then they are on, whatever settings kept from before they were on by default say (decision 2480). */
  developerChosen: boolean;
  /** The Python the Script panel runs (a path or a command); null: the one found on this computer. */
  pythonPath: string | null;
  /** The editor "Open in external editor" uses (a command: code, subl…); null: the system's text editor. */
  externalEditor: string | null;
  /** The mouse navigation style (decision 516): Lapin's own, or as Revit, AutoCAD, ArchiCAD, SketchUp, Blender or Rhino do it (app/navStyle.ts). */
  navStyle: NavStyleId;
  /** In the AutoCAD-like style a plain click adds to the selection (AutoCAD's PICKADD = 2; Shift removes); off: it replaces it (in-app report #304, decision 3479). */
  clickAdds: boolean;
  /** Pressing on an element that is not selected and dragging moves it at once, with no click to select it first (reports #275 and #313, Vectorworks'); off by default. */
  dragMoves: boolean;
  /** Lock view between plans (forum topic 561, decision 3869): switching to another plan keeps the same point at the centre and the same zoom on screen; off by default. */
  lockPlanViews: boolean;
  /** The plan views that keep their own camera under the lock (a detail plan), by view key. */
  lockPlanOptOut: string[];
  /**
   * How fast a drag orbits the 3D view (forum topic 405, decision 2190): the part of a full turn a drag across the pane's height
   * makes (1: a full turn, as three's orbit controls; 0.5 by default, a half turn, nearer SketchUp's).
   */
  orbitSpeed: number;
  /** The orbit turns more gently when the point it turns about is near the camera (navigate3d.ts closeOrbitFactor); on by default. */
  orbitSlowerClose: boolean;
  /** Drawing in a sketch records what the inference found as constraints (decision 520, C2); Ctrl on a click places that point free. */
  constrainWhileDrawing: boolean;
  /**
   * Record constraints in plain Draft (decision 3804, plan-unified-modelling.md §4.5): a plan's, section's, elevation's or reference
   * plane's drafts that are no sketch yet (no constraints, no role, no solid built from them) record what the inference found too.
   * Off by default (§10 answer 9), so a CAD drawing does not fill with constraints; sketches keep `constrainWhileDrawing`.
   */
  recordConstraintsDraft: boolean;
  /** What an opening's "Along the wall" measures (Properties): from the wall's start, the meeting wall's face or its core face, to the opening's start, centre or end. */
  openingAlong: { from: 'start' | 'face' | 'core'; point: 'start' | 'centre' | 'end' };
  /** A click outside the input box takes what is typed in it, as Enter does (forum 155); off: it stays pending, as before. Esc and a right click throw it away. */
  clickOutAccepts: boolean;
  /** A double click on an element opens its edit mode (forum topic 383, decision 1167): a floor's sketch, a roof's configurator…; off: only a group, a view and a dimension open as before. */
  doubleClickEdits: boolean;
  /**
   * A click on a permanent dimension's value asks for it (forum topic 404, post 8; decision 4947), the selection kept: with an
   * element selected at one end of the segment, that element moves and the other end stays. Off: a double click, as before.
   */
  dimensionValueClick: boolean;
  /** Properties unfolds when something is selected or a tool with settings starts (report 185, decision 1272); off: it stays as the user left it. */
  openPropsOnSelect: boolean;
  /**
   * Where temporary dimensions in plan measure from and to (decision 733, the old Lapin's "Wall dimension snap"): core faces,
   * faces (finish), axis / centre, the centre of the core (decision 738), or the reference line (a wall's kept line, else its
   * axis, to the other's near face: as before).
   * For walls, columns and beams, selected or being drawn; a dimension's dot still cycles that one dimension. The reference line
   * by default (GitHub #379, decision 4944; the faces of core before).
   */
  tempDimRef: DimRef;
  /**
   * Whether the user chose `tempDimRef` (Preferences, Annotate → Temporary dimensions…, a dot's "make this the default"): kept
   * preferences that still hold the old default, the faces of core, unchosen, take the reference line.
   */
  tempDimRefChosen: boolean;
  /**
   * Where a door's, a window's or an opening's temporary dimensions measure from (decision 738, the Temporary Dimension
   * Properties' "Doors and windows"): its edges (openings) or its centre (centrelines); a dot still switches one dimension.
   */
  tempDimOpeningRef: OpeningDimRef;
  /** The Division snap's cuts (forum topic 226): each edge into this many equal parts, one number per cut (3: thirds, 4: quarters). */
  snapDivisions: number[];
  /** The Distance snap's distance (m): a point this far in from each end of an edge. */
  snapDistance: number;
  /** A crosshair across the whole drawing area, as AutoCAD's cursor (forum topic 226); off by default. */
  crosshair: boolean;
  /** Temporary dimensions (walls, columns, beams, doors, windows, grid axes, angles) shown over the views and typed into; on by default (forum chat Akani, 06.12.2026). */
  tempDimsOn: boolean;
  /** The cursor over an element in 3D and over a temporary dimension: the pointing hand (as before) or the arrow only. */
  objectCursor: 'pointer' | 'arrow';
  /** The cursor while a tool is on in a plan: the system crosshair (as before) or a thin precise cross. */
  toolCursor: 'crosshair' | 'thin';
  /** Dynamic input box at the cursor while drawing or moving (forum topic 295, F12); off sends typing to the command line. */
  dynamicInput: boolean;
  /** A right click on a selection opens the Quad (a panel of its properties and commands at the cursor) instead of the context menu (in-app idea #296); off: the context menu. */
  quadOnRightClick: boolean;
  /** The Quad opens small near the pointer and widens as the pointer stays or hovers (decision 3950); off: every command at once, as before. */
  quadHoverLevels: boolean;
  /** The Quad orders its commands by how often each was chosen, per class (counts stay on this computer); off: the set's own order. */
  quadLearn: boolean;
  /** Permanently show circle and arc centerpoints with snapping (forum topic 293); off shows them on hover/selection. */
  showArcCenters: boolean;
  /** How the snap markers and their callouts look (forum topic 403): text size, colour, bold, outline, marker size and line. */
  snapLook: SnapLook;
  /**
   * The drawing methods palette (forum topic 352, decision 1021): while a tool with geometry methods is on (a wall's Line or Arc
   * kinds, a floor's shapes, PLINE's), their icons float over the view. Shown or not; fixed where it was dragged (`methodPalettePos`,
   * window pixels; null: the view's top left) or beside the last point clicked (`methodPaletteFollow`); folded to one icon.
   */
  methodPalette: boolean;
  methodPaletteFollow: boolean;
  methodPaletteFolded: boolean;
  /** The floating toolbar also shows the tools used most next after what is selected or the last tool, learned on this computer (decision 1471). */
  suggestTools: boolean;
  /** …and a small bar of them opens near the cursor when something is selected (decision 1472). */
  suggestNearCursor: boolean;
  /** Icon colours (forum topic 439, decision 2510): `off` keeps the icons as they are (the default); `discipline` tints the stroke of a tool's icon by its discipline (platform/discipline.ts). */
  iconColours: IconColours;
  /** The compact Properties panel (forum topic 439, T5, decision 2660): rows of 18 px, groups that fold with a one-line summary, a dot and a reset where a value differs from its type. Off keeps the panel as it was (the default). */
  compactProps: boolean;
  /** The Properties panel's divider between the names and the values, as a percentage of a row (forum topic 571, decision 5180); null: the panel's own default. Kept on this computer. */
  propsNameWidth: number | null;
  /** The Properties panel as the user arranged it, per IFC class: only what differs from the default layout (My properties, moved and hidden rows, drag steps; decision 5181). */
  propsUser: Record<string, UserLayout>;
  /** The Modify tab (docs/plan-ui-consistency.md, U2): a contextual tab beside the others while something is selected, with every command that applies. On by default; off keeps the ribbon as it was. */
  modifyTab: boolean;
  /** …and selecting something goes to it (for those who want the toolbar to become the context). Off by default: the tab only appears. */
  modifyTabGo: boolean;
  /** The tints: `default`, or `safe` (told apart by people who see colour differently). */
  iconPalette: IconPalette;
  methodPalettePos: { x: number; y: number } | null;
  /** The arrow keys' nudge step, metres (forum topic 212): 0 follows the zoom (about four pixels), else this one; Shift is ten times as far. */
  nudgeStep: number;
  /** Subtle synthetic tactile sounds on snap, placement, undo and mission completion (docs/plan-ux-game-like.md, P9); off by default. */
  tactileSounds: boolean;
  /** macOS desktop app only (decision 3945): the menus (File, Edit, …) are in the system's menu bar, not in the window; on by default there. */
  nativeMenu: boolean;
  /**
   * The Flow extras (docs/plan-ux-game-like.md): on by default (the user's decision of 26.11.2026); the start screen's
   * Flow extras switch turns them all off or on, Preferences → Flow extras switches each, and the Flow preset turns them on.
   */
  viewCube: boolean;
  selectionToolbar: boolean;
  /** The selection toolbar's own list (app/selectionBar.ts, U3): the fixed commands and dividers before the suggested ones; null is the default (Move, Copy, Rotate, Mirror, Delete, Properties). */
  selectionBar: string[] | null;
  /** The old arrangement (kept a release, docs/plan-ui-consistency.md): the selection toolbar with its seven fixed buttons, and Suggest tools on the floating toolbar, apart. Off: one merged toolbar. */
  classicBars: boolean;
  /** The edge the docked Quick tools rail stands at (docs/plan-ui-consistency.md, U4): the left (default) or the right, beside the window's edge; never over the drawing. */
  quickToolsEdge: 'left' | 'right';
  healthRadar: boolean;
  microTips: boolean;
  quickWalkSplit: boolean;
  keycapHints: boolean;
  ghostPreview: boolean;
  xrayPeek: boolean;
  scrubFields: boolean;
  roleCards: boolean;
  /** The 3D cursor pill, equal-spacing magnets, animated ribbon tooltips, the hold ring and right-click + WASD flight (docs/plan-ux-game-like.md, phase 4). */
  precisionTools: boolean;
  /** The quick tools chosen for the workspace (architecture, structure, MEP, site, drafting): on only once a role card was picked, or here. */
  roleHotbars: boolean;
  /** The user chose the Flow extras (any of them switched): until then they are all on, whatever settings kept from before they were on by default say. */
  flowChosen: boolean;
  /** The interface style chosen at the first start or in Preferences (issue #112, app/interfaceStyle.ts); null: none chosen. */
  interfaceStyle: InterfaceStyleId | null;
  /** The first-start choice of an interface style was shown (chosen or skipped), or this profile is older than it: never asked again. */
  styleAsked: boolean;
  /** How much of each ribbon group shows (audit P27): its large tools and one More ▾ with the small ones (Essentials), or everything (All, the default). */
  ribbonDensity: RibbonDensity;
  /** The user picked the density themselves (Preferences → Interface): a role card no longer sets it. */
  ribbonDensityChosen: boolean;
  /** The program the user is used to (audit P37, app/usedTo.ts): its words rank first in Commands…; null: none. */
  usedTo: UsedToId | null;
  /** The first-wall strip over an empty plan (audit P9, shell/FirstSteps.tsx) was dismissed or the first wall was drawn: never shown again. */
  firstStepsDone: boolean;
  /** File → Share session… through a relay of the user's own (decision 1115; wss://…/relay); null: Lapin's (or LAPIN_RELAY when set). */
  shareRelay: string | null;
  /** The port File → Share session… on this local network tries first (the next free when taken). */
  shareLanPort: number;
  /**
   * Autosave (forum chat, Akani 06.12.2026; decision 1304): every this many minutes a project with unsaved changes is saved to
   * its file, on the desktop, once it has one; 0, off (the default: only the recovery journal keeps the work between saves).
   */
  autosaveMinutes: number;
  /**
   * How many steps undo keeps (forum topic 555, decision 3872): past it the oldest are dropped from the engine's
   * history and their memory freed; 0, every step (the default, as before). Sent to this computer's engine, never a host's.
   */
  undoSteps: number;
  /**
   * How much memory the steps undo keeps may hold, MB (decision 4347, confirmed by the user 23.12.2026): past it the oldest are
   * dropped as by the steps limit, the last always kept; 64 by default; 0, no limit (as the steps limit's 0). Sent with it.
   */
  undoMemoryMb: number;
  /**
   * A level moved (its elevation or height typed, its mark moved in a section or an elevation) reviewed in 3D before it is made
   * (forum topic 404, viewport/impactReview.ts): `auto` when it would remove something, leave a problem or reshape many elements;
   * `always` whenever it touches anything; `off` never.
   */
  reviewLevelMoves: ReviewMode;
  /** The interface's text size, per cent (View → Interface…, Ctrl+= / Ctrl+- / Ctrl+0): the chrome scales (app/uiTextSize.ts), the drawing does not; 100 is the interface as it always was. */
  uiTextSize: number;
}

/** The interface text sizes: 90 % to 150 % in steps of 5; 100 is today's look. */
export const UI_TEXT_MIN = 90;
export const UI_TEXT_MAX = 150;
export const UI_TEXT_STEP = 5;
export const UI_TEXT_DEFAULT = 100;
/** A size kept or typed, as the nearest step within the range; anything else is 100. */
export function clampUiTextSize(v: unknown): number {
  if (typeof v !== 'number' || !Number.isFinite(v)) return UI_TEXT_DEFAULT;
  return Math.min(UI_TEXT_MAX, Math.max(UI_TEXT_MIN, Math.round(v / UI_TEXT_STEP) * UI_TEXT_STEP));
}

/** The interface styles offered at the first start (issue #112): what each sets is in app/interfaceStyle.ts. */
export const INTERFACE_STYLE_IDS = ['beginner', 'revit', 'autocad', 'sketchup'] as const;
export type InterfaceStyleId = (typeof INTERFACE_STYLE_IDS)[number];
/** The ribbon's densities (audit P27). */
export const RIBBON_DENSITIES = ['all', 'essentials'] as const;
export type RibbonDensity = (typeof RIBBON_DENSITIES)[number];
/** The programs a user can say they are used to (audit P37). */
export const USED_TO_IDS = ['revit', 'archicad', 'autocad', 'sketchup', 'vectorworks'] as const;
export type UsedToId = (typeof USED_TO_IDS)[number];
/** The intervals Autosave offers, minutes (0: off). */
export const AUTOSAVE_MINUTES: readonly number[] = [0, 5, 10, 15, 30];
/** The undo step limits Preferences offers (0: every step, the default). */
export const UNDO_STEPS: readonly number[] = [0, 20, 50, 100, 200, 500, 1000];
/** The undo history's memory by default, MB (the engine's History.DefaultByteBudget). */
export const UNDO_MEMORY_DEFAULT = 64;
/** The most Preferences takes, MB (a terabyte, the engine's too). */
export const UNDO_MEMORY_MAX = 1_048_576;
/** A memory kept or typed, as whole MB: empty or 0 is no limit, a number in range rounded, anything else the default. */
export function undoMemoryOf(v: unknown): number {
  if (v === '' || v === null) return 0;
  const n = typeof v === 'string' ? Number(v.trim().replace(',', '.')) : v;
  if (typeof n !== 'number' || !Number.isFinite(n) || n < 0 || n > UNDO_MEMORY_MAX) return UNDO_MEMORY_DEFAULT;
  return Math.round(n);
}

/** The extras the Flow preset turns on, in the order Preferences shows them (tactile sounds and the role's quick tools stay their own choice). */
export const FLOW_EXTRAS = ['viewCube', 'selectionToolbar', 'healthRadar', 'microTips', 'quickWalkSplit', 'keycapHints', 'ghostPreview', 'xrayPeek', 'scrubFields', 'roleCards', 'precisionTools'] as const;
export type FlowExtra = (typeof FLOW_EXTRAS)[number];

/** Extension (issue #189, decision 1133): on by default, as AutoCAD's; it offers nothing until an end is acquired by resting on it. */
/** Origin (GitHub #230): the internal origin and the project's base and survey points, on by default. */
export const SNAP_MODES: readonly SnapMode[] = ['host', 'endpoint', 'midpoint', 'intersection', 'center', 'quadrant', 'perpendicular', 'tangent', 'nearest', 'extension', 'wallAxis', 'gridAxis', 'origin', 'division', 'distance'];
/** The object snaps before forum topic 151 added Tangent and Wall axis: what settings kept with no list of known snaps knew. */
const FIRST_SNAP_MODES: readonly SnapMode[] = ['endpoint', 'midpoint', 'intersection', 'center', 'quadrant', 'perpendicular', 'nearest'];
/** The object snaps on by default (all of them but the Division and Distance, which add points along every edge: none takes a point ahead of the drawn lines' ends and crossings). */
const SNAP_MODES_ON: readonly SnapMode[] = SNAP_MODES.filter((m) => m !== 'division' && m !== 'distance');
/** The orbit speeds Preferences offers (forum topic 405): the part of a full turn a drag across the 3D pane's height makes. */
export const ORBIT_SPEEDS: readonly number[] = [0.25, 0.35, 0.5, 0.75, 1, 1.5, 2];
export const POLAR_STEPS: readonly number[] = [5, 10, 15, 22.5, 30, 45, 90];
export const DEFAULT_PREFS: Prefs = {
  theme: 'paper', viewportTheme: 'same', lastLight: 'paper', gridMode: 'adaptive', gridStep: 1, gridMajor: 5, gridSnap: true,
  snapModes: [...SNAP_MODES_ON], snapModesKnown: [...SNAP_MODES], polarStep: 45, coords: 'internal',
  profileStandardsHidden: [], profileFavourites: [], newProjectProfileStandards: null, defaultTemplate: null, newProjectMaterialStandard: null,
  developerExtras: true, developerChosen: false, pythonPath: null, externalEditor: null, navStyle: DEFAULT_NAV_STYLE, clickAdds: false, dragMoves: false, lockPlanViews: false, lockPlanOptOut: [], orbitSpeed: 0.5, orbitSlowerClose: true, constrainWhileDrawing: true, recordConstraintsDraft: false,
  openingAlong: { from: 'start', point: 'centre' },
  clickOutAccepts: false,
  doubleClickEdits: true,
  dimensionValueClick: true,
  openPropsOnSelect: true,
  tempDimRef: 'reference',
  tempDimRefChosen: false,
  tempDimOpeningRef: 'openings',
  nudgeStep: 0,
  snapDivisions: [3, 4],
  snapDistance: 0.5,
  crosshair: false,
  tempDimsOn: true,
  objectCursor: 'pointer',
  toolCursor: 'crosshair',
  dynamicInput: true,
  quadOnRightClick: false,
  quadHoverLevels: false,
  quadLearn: false,
  showArcCenters: false,
  snapLook: DEFAULT_SNAP_LOOK,
  methodPalette: true,
  methodPaletteFollow: false,
  methodPaletteFolded: false,
  suggestTools: false,
  suggestNearCursor: false,
  iconColours: 'off',
  compactProps: false,
  propsNameWidth: null,
  propsUser: {},
  modifyTab: true,
  selectionBar: null,
  classicBars: false,
  quickToolsEdge: 'left',
  modifyTabGo: false,
  iconPalette: 'default',
  methodPalettePos: null,
  tactileSounds: false,
  nativeMenu: true,
  viewCube: true, selectionToolbar: true, healthRadar: true, microTips: true, quickWalkSplit: true,
  keycapHints: true, ghostPreview: true, xrayPeek: true, scrubFields: true, roleCards: true, precisionTools: true, roleHotbars: false,
  flowChosen: false,
  interfaceStyle: null,
  styleAsked: false,
  ribbonDensity: 'all', ribbonDensityChosen: false, usedTo: null, firstStepsDone: false,
  shareRelay: null,
  shareLanPort: 47830,
  autosaveMinutes: 0,
  undoSteps: 0,
  undoMemoryMb: UNDO_MEMORY_DEFAULT,
  reviewLevelMoves: 'auto',
  uiTextSize: UI_TEXT_DEFAULT,
};

const names = (v: unknown): string[] | null => (Array.isArray(v) ? [...new Set(v.filter((x): x is string => typeof x === 'string' && !!x.trim()).map((x) => x.trim()))] : null);

/** The cuts a list holds: whole numbers from 2 to 64, each once, in order. */
const divisionsOf = (v: unknown): number[] | null => (Array.isArray(v) ? [...new Set(v.filter((n): n is number => Number.isInteger(n) && n >= 2 && n <= 64))].sort((a, b) => a - b) : null);

const KEY = 'lapin.prefs';
const pick = <T,>(v: unknown, allowed: readonly T[], fallback: T): T => (allowed.includes(v as T) ? (v as T) : fallback);

/** What was kept, anything unreadable at its default. */
export function readPrefs(stored: unknown): Prefs {
  const o = (stored && typeof stored === 'object' ? stored : {}) as Partial<Record<keyof Prefs, unknown>>;
  const d = DEFAULT_PREFS;
  const step = typeof o.gridStep === 'number' && Number.isFinite(o.gridStep) && o.gridStep > 0 ? Math.min(1000, Math.max(0.001, o.gridStep)) : d.gridStep;
  const major = typeof o.gridMajor === 'number' && Number.isInteger(o.gridMajor) && o.gridMajor >= 1 && o.gridMajor <= 100 ? o.gridMajor : d.gridMajor;
  const known: readonly unknown[] = Array.isArray(o.snapModesKnown) ? o.snapModesKnown : FIRST_SNAP_MODES;
  const modes = Array.isArray(o.snapModes)
    ? SNAP_MODES.filter((m) => (o.snapModes as unknown[]).includes(m) || (!known.includes(m) && SNAP_MODES_ON.includes(m)))
    : d.snapModes;
  return {
    theme: pick(o.theme, [...THEME_NAMES, 'system'] as const, d.theme),
    viewportTheme: pick(o.viewportTheme, VIEWPORT_THEMES, d.viewportTheme),
    lastLight: pick(o.lastLight ?? (LIGHT_THEMES.includes(o.theme as LightTheme) ? o.theme : undefined), LIGHT_THEMES, d.lastLight),
    gridMode: pick(o.gridMode, ['adaptive', 'fixed'] as const, d.gridMode),
    gridStep: step, gridMajor: major,
    gridSnap: o.gridSnap !== false,
    snapModes: modes,
    snapModesKnown: [...SNAP_MODES],
    polarStep: pick(o.polarStep, POLAR_STEPS, d.polarStep),
    coords: pick(o.coords, ['internal', 'project', 'survey', 'ucs'] as const, d.coords),
    profileStandardsHidden: names(o.profileStandardsHidden) ?? [],
    profileFavourites: names(o.profileFavourites) ?? [],
    newProjectProfileStandards: names(o.newProjectProfileStandards),
    defaultTemplate: typeof o.defaultTemplate === 'string' && o.defaultTemplate.trim() ? o.defaultTemplate : null,
    newProjectMaterialStandard: typeof o.newProjectMaterialStandard === 'string' && /^[a-z0-9][a-z0-9._-]*$/i.test(o.newProjectMaterialStandard) && o.newProjectMaterialStandard !== 'lapin' ? o.newProjectMaterialStandard : null,
    developerExtras: o.developerChosen === true ? o.developerExtras === true : true,
    developerChosen: o.developerChosen === true,
    pythonPath: typeof o.pythonPath === 'string' && o.pythonPath.trim() ? o.pythonPath.trim() : null,
    externalEditor: typeof o.externalEditor === 'string' && o.externalEditor.trim() ? o.externalEditor.trim() : null,
    navStyle: pick(o.navStyle, NAV_STYLE_IDS, d.navStyle),
    clickAdds: o.clickAdds === true,
    dragMoves: o.dragMoves === true,
    lockPlanViews: o.lockPlanViews === true,
    lockPlanOptOut: Array.isArray(o.lockPlanOptOut) ? o.lockPlanOptOut.filter((k): k is string => typeof k === 'string') : [],
    orbitSpeed: pick(o.orbitSpeed, ORBIT_SPEEDS, d.orbitSpeed),
    orbitSlowerClose: o.orbitSlowerClose !== false,
    constrainWhileDrawing: o.constrainWhileDrawing !== false,
    recordConstraintsDraft: o.recordConstraintsDraft === true,
    clickOutAccepts: o.clickOutAccepts === true,
    doubleClickEdits: o.doubleClickEdits !== false,
    dimensionValueClick: o.dimensionValueClick !== false,
    openPropsOnSelect: o.openPropsOnSelect !== false,
    ...tempDimRefOf(o),
    tempDimOpeningRef: pick(o.tempDimOpeningRef, OPENING_DIM_REFS, d.tempDimOpeningRef),
    nudgeStep: typeof o.nudgeStep === 'number' && Number.isFinite(o.nudgeStep) && o.nudgeStep > 0 ? Math.min(1, Math.max(0.001, o.nudgeStep)) : 0,
    snapDivisions: divisionsOf(o.snapDivisions) ?? d.snapDivisions,
    snapDistance: typeof o.snapDistance === 'number' && Number.isFinite(o.snapDistance) && o.snapDistance > 0 ? Math.min(1000, o.snapDistance) : d.snapDistance,
    crosshair: o.crosshair === true,
    tempDimsOn: o.tempDimsOn !== false,
    objectCursor: pick(o.objectCursor, ['pointer', 'arrow'] as const, d.objectCursor),
    toolCursor: pick(o.toolCursor, ['crosshair', 'thin'] as const, d.toolCursor),
    dynamicInput: o.dynamicInput !== false,
    quadOnRightClick: o.quadOnRightClick === true,
    quadHoverLevels: o.quadHoverLevels === true,
    quadLearn: o.quadLearn === true,
    showArcCenters: o.showArcCenters === true,
    snapLook: readSnapLook(o.snapLook),
    methodPalette: o.methodPalette !== false,
    methodPaletteFollow: o.methodPaletteFollow === true,
    methodPaletteFolded: o.methodPaletteFolded === true,
    suggestTools: o.suggestTools === true,
    suggestNearCursor: o.suggestNearCursor === true,
    compactProps: o.compactProps === true,
    propsNameWidth: readNameWidth(o.propsNameWidth),
    propsUser: readUserLayouts(o.propsUser),
    modifyTab: o.modifyTab !== false,
    selectionBar: readBar(o.selectionBar),
    classicBars: o.classicBars === true,
    quickToolsEdge: o.quickToolsEdge === 'right' ? 'right' : 'left',
    modifyTabGo: o.modifyTabGo === true,
    iconColours: pick(o.iconColours, ['off', 'discipline'] as const, d.iconColours),
    iconPalette: pick(o.iconPalette, ['default', 'safe'] as const, d.iconPalette),
    methodPalettePos: palettePos(o.methodPalettePos),
    tactileSounds: o.tactileSounds === true,
    nativeMenu: o.nativeMenu !== false,
    // Until the user chose them, the Flow extras are on: settings kept while they were off by default hold false for each.
    ...(Object.fromEntries(FLOW_EXTRAS.map((k) => [k, o.flowChosen === true ? o[k] === true : true])) as Record<FlowExtra, boolean>),
    // One selection toolbar (U3): Suggest tools used to be on its own, so either on means the merged toolbar is on.
    ...(o.suggestTools === true ? { selectionToolbar: true } : {}),
    roleHotbars: o.roleHotbars === true,
    flowChosen: o.flowChosen === true,
    interfaceStyle: pick<InterfaceStyleId | null>(o.interfaceStyle, INTERFACE_STYLE_IDS, null),
    // Preferences kept before the choice existed are a profile already in use: it is not asked there (Preferences offers it).
    styleAsked: o.styleAsked === true || (stored != null && typeof stored === 'object' && !('styleAsked' in stored)),
    ribbonDensity: pick(o.ribbonDensity, RIBBON_DENSITIES, 'all'),
    ribbonDensityChosen: o.ribbonDensityChosen === true,
    usedTo: pick<UsedToId | null>(o.usedTo, USED_TO_IDS, null),
    // A profile kept from before the strip existed is in use already: it never sees the strip.
    firstStepsDone: o.firstStepsDone === true || (stored != null && typeof stored === 'object' && !('firstStepsDone' in stored)),
    shareRelay: typeof o.shareRelay === 'string' && /^wss?:\/\/\S+$/i.test(o.shareRelay.trim()) ? o.shareRelay.trim() : null,
    shareLanPort: typeof o.shareLanPort === 'number' && Number.isInteger(o.shareLanPort) && o.shareLanPort >= 1024 && o.shareLanPort <= 65535 ? o.shareLanPort : d.shareLanPort,
    autosaveMinutes: pick(o.autosaveMinutes, AUTOSAVE_MINUTES, d.autosaveMinutes),
    undoSteps: pick(o.undoSteps, UNDO_STEPS, d.undoSteps),
    undoMemoryMb: o.undoMemoryMb === undefined ? d.undoMemoryMb : undoMemoryOf(o.undoMemoryMb),
    reviewLevelMoves: pick(o.reviewLevelMoves, REVIEW_MODES, d.reviewLevelMoves),
    uiTextSize: clampUiTextSize(o.uiTextSize),
    openingAlong: {
      from: pick((o.openingAlong as { from?: unknown } | undefined)?.from, ['start', 'face', 'core'] as const, d.openingAlong.from),
      point: pick((o.openingAlong as { point?: unknown } | undefined)?.point, ['start', 'centre', 'end'] as const, d.openingAlong.point),
    },
  };
}

/**
 * The temporary dimensions' reference and whether the user chose it (GitHub #379, decision 4944). Kept with the flag: as kept,
 * the default when not chosen. Kept before the flag existed, when the faces of core were the default: any other reference was
 * the user's choice, the faces of core the default they never changed, now the reference line.
 */
function tempDimRefOf(o: Partial<Record<keyof Prefs, unknown>>): Pick<Prefs, 'tempDimRef' | 'tempDimRefChosen'> {
  const kept = DIM_REFS.includes(o.tempDimRef as DimRef) ? (o.tempDimRef as DimRef) : null;
  const chosen = 'tempDimRefChosen' in o ? o.tempDimRefChosen === true && kept != null : kept != null && kept !== 'core';
  return { tempDimRef: chosen && kept ? kept : DEFAULT_PREFS.tempDimRef, tempDimRefChosen: chosen };
}

/** The Properties divider: a percentage between the least and the most the names may take, else the default (null). */
function readNameWidth(v: unknown): number | null {
  return typeof v === 'number' && Number.isFinite(v) ? Math.min(NAME_WIDTH_MAX, Math.max(NAME_WIDTH_MIN, Math.round(v))) : null;
}

/** A palette's kept position: two finite numbers, else none. */
function palettePos(v: unknown): { x: number; y: number } | null {
  const p = v as { x?: unknown; y?: unknown } | null;
  return p && typeof p.x === 'number' && typeof p.y === 'number' && Number.isFinite(p.x) && Number.isFinite(p.y) ? { x: p.x, y: p.y } : null;
}

function read(): Prefs {
  try { return readPrefs(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return readPrefs(null); }
}

export const usePrefs = create<Prefs>(() => read());

/** Read again from the storage (main.tsx, once the desktop's settings are back and safe mode is decided: this file loads before). */
export const reloadPrefs = (): void => usePrefs.setState(read(), true);

export function setPrefs(patch: Partial<Prefs>): void {
  const lastLight = LIGHT_THEMES.includes(patch.theme as LightTheme) ? { lastLight: patch.theme as LightTheme } : {};
  // A Flow extra switched is the user's choice from then on.
  const chosen = FLOW_EXTRAS.some((k) => k in patch) ? { flowChosen: true } : {};
  const devChosen = 'developerExtras' in patch ? { developerChosen: true } : {};
  const dimChosen = 'tempDimRef' in patch && !('tempDimRefChosen' in patch) ? { tempDimRefChosen: true } : {};
  usePrefs.setState(readPrefs({ ...usePrefs.getState(), ...patch, ...lastLight, ...chosen, ...devChosen, ...dimChosen }));
  try { localStorage.setItem(KEY, JSON.stringify(usePrefs.getState())); } catch { /* kept for this session */ }
}

/** The Flow preset's extras switched on together (picking the preset; each stays switchable in Preferences). */
export const turnOnFlowExtras = (): void => setPrefs(Object.fromEntries(FLOW_EXTRAS.map((k) => [k, true])) as Partial<Prefs>);
/** Every Flow extra switched off together (the start screen's switch, Preferences' Turn all off): the classic interface. */
export const turnOffFlowExtras = (): void => setPrefs(Object.fromEntries(FLOW_EXTRAS.map((k) => [k, false])) as Partial<Prefs>);

/** What the sun/moon button switches to: a light theme goes to dark (the choice is kept as the last light one), dark returns to it. */
export function quickToggleTheme(current: ThemeName, lastLight: LightTheme): ThemeName {
  return current === 'graphite' ? lastLight : 'graphite';
}

/** The theme a choice shows now (the system's: dark when it asks for dark). */
export function resolveTheme(choice: ThemeChoice): ThemeName {
  if (choice !== 'system') return choice;
  try { return window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'graphite' : 'paper'; } catch { return 'paper'; }
}

/** The look the drawing areas wear: the panels' theme, or the viewport's own choice over it. */
export function resolveViewTheme(panel: ThemeName, choice: ViewportTheme): ThemeName {
  const theme = choice === 'same' ? panel : choice;
  // A name that is no theme (a stale state, a script's "dark") must not reach the tables indexed by theme: the 3D view's grid threw on it (decision 5393).
  return THEME_NAMES.includes(theme) ? theme : 'paper';
}

/** The theme the app starts in: the one kept (before decision 445 nothing was kept and every start was light). */
export const startTheme = (): ThemeName => resolveTheme(usePrefs.getState().theme);

/** The 2D grid's step at a zoom (pixels per metre): the fixed one, or the adaptive series' first that is 12 px or more. */
export function gridStepAt(scale: number, p: Pick<Prefs, 'gridMode' | 'gridStep'> = usePrefs.getState()): number {
  if (p.gridMode === 'fixed') return p.gridStep;
  return [1, 5, 25, 100, 500, 2500, 10000, 50000].find((st) => st * scale >= 12) ?? 50000;
}

/** The step the cursor snaps to on the grid (0: none): the fixed grid's own, else the adaptive rule the plan always had. */
export function gridSnapStep(scale: number, p: Pick<Prefs, 'gridMode' | 'gridStep' | 'gridSnap'> = usePrefs.getState()): number {
  if (!p.gridSnap) return 0;
  return p.gridMode === 'fixed' ? p.gridStep : scale > 30 ? 0.05 : 0.5;
}

/** The zoom (pixels per metre) of the plan being drawn in: what the adaptive grid's snap step follows; the plan writes it, the status line reads it. */
export const useGridScale = create<{ scale: number }>(() => ({ scale: 50 }));

/** The steps the snap menu offers for a fixed grid (m); Preferences takes any. */
export const GRID_STEPS: readonly number[] = [0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1];

/** Snapping to a fixed step (the step chosen, snapping on), or back to the adaptive grid that follows the zoom. */
export function chooseGridStep(step: number | 'adaptive'): void {
  setPrefs(step === 'adaptive' ? { gridMode: 'adaptive', gridSnap: true } : { gridMode: 'fixed', gridStep: step, gridSnap: true });
}
