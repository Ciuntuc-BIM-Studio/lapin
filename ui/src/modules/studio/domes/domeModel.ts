/**
 * The dome configurator's model (docs/plan-studio-domes.md, decision 1138): the settings by group, which apply to the net chosen,
 * and the spec sent to the engine (only what differs from the defaults the engine starts from).
 */

import { create } from 'zustand';

export type DomeSpec = Record<string, unknown>;
export type FieldKind = 'length' | 'number' | 'choice' | 'text' | 'bool';

export interface DomeField {
  key: string;
  label: string;
  kind: FieldKind;
  min?: number;
  max?: number;
  integer?: boolean;
  suffix?: string;
  /** When it applies, given the settings as they stand. */
  when?: (s: DomeSpec) => boolean;
}

export interface DomeGroup { label: string; fields: DomeField[] }

const tess = (s: DomeSpec) => String(s.tessellation ?? 'geodesic');
const seeded = (s: DomeSpec) => ['goldberg', 'voronoi', 'honeycomb'].includes(tess(s));
const fill = (s: DomeSpec) => String(s.fill ?? 'all');

export const DOME_GROUPS: DomeGroup[] = [
  {
    label: 'Shape', fields: [
      { key: 'shell', label: 'Shell form', kind: 'choice' },
      { key: 'span', label: 'Span', kind: 'length', min: 0.5 },
      { key: 'spanY', label: 'Span across (elliptic plan)', kind: 'length', min: 0 },
      { key: 'rise', label: 'Dome rise', kind: 'length', min: 0.1, when: (s) => s.shell !== 'hemisphere' },
    ],
  },
  {
    label: 'Net', fields: [
      { key: 'tessellation', label: 'Tessellation', kind: 'choice' },
      { key: 'frequency', label: 'Frequency', kind: 'number', min: 1, max: 8, integer: true, when: (s) => ['geodesic', 'goldberg'].includes(tess(s)) },
      { key: 'meridians', label: 'Meridians', kind: 'number', min: 3, max: 96, integer: true, when: (s) => ['ribbed', 'schwedler', 'lamella'].includes(tess(s)) },
      { key: 'rings', label: 'Rings', kind: 'number', min: 1, max: 48, integer: true, when: (s) => ['ribbed', 'schwedler', 'lamella'].includes(tess(s)) },
      { key: 'cellCount', label: 'Cells', kind: 'number', min: 4, max: 1500, integer: true, when: (s) => tess(s) === 'voronoi' },
      { key: 'seed', label: 'Seed', kind: 'number', integer: true, when: (s) => tess(s) === 'voronoi' },
      { key: 'relax', label: 'Relaxation passes', kind: 'number', min: 0, max: 50, integer: true, when: (s) => tess(s) === 'voronoi' },
      { key: 'gradient', label: 'Denser at the base (−0.9 to 0.9)', kind: 'number', min: -0.9, max: 0.9, when: (s) => tess(s) === 'voronoi' },
      { key: 'cellSize', label: 'Cell size', kind: 'length', min: 0.2, when: (s) => tess(s) === 'honeycomb' },
    ],
  },
  {
    label: 'Planarity', fields: [
      { key: 'planarize', label: 'Planarity correction', kind: 'choice' },
      { key: 'tolerance', label: 'Tolerance', kind: 'number', min: 0.001, suffix: 'mm' },
      { key: 'closeness', label: 'Closeness to the shell (0–1)', kind: 'number', min: 0, max: 1, when: (s) => s.planarize === 'iterative' || (!seeded(s) && s.planarize !== 'none') },
      { key: 'offset', label: 'Tangent planes', kind: 'choice', when: (s) => seeded(s) && (s.planarize ?? 'tangent') === 'tangent' },
    ],
  },
  {
    label: 'Members', fields: [
      { key: 'memberSection', label: 'Section', kind: 'choice' },
      { key: 'memberDiameter', label: 'Diameter', kind: 'length', min: 0.005, when: (s) => (s.memberSection ?? 'tube') === 'tube' },
      { key: 'memberWall', label: 'Tube wall', kind: 'length', min: 0, when: (s) => (s.memberSection ?? 'tube') === 'tube' },
      { key: 'memberWidth', label: 'Width', kind: 'length', min: 0.005, when: (s) => s.memberSection === 'rect' },
      { key: 'memberDepth', label: 'Depth', kind: 'length', min: 0.005, when: (s) => s.memberSection === 'rect' },
      { key: 'memberProfile', label: 'Library profile (CHS 88.9×4)', kind: 'text', when: (s) => s.memberSection === 'library' },
      { key: 'memberMaterial', label: 'Material', kind: 'text' },
      { key: 'node', label: 'Nodes', kind: 'choice' },
      { key: 'nodeSize', label: 'Node size', kind: 'length', min: 0.01, when: (s) => s.node !== 'none' },
    ],
  },
  {
    label: 'Panels', fields: [
      { key: 'panelThickness', label: 'Thickness', kind: 'length', min: 0.002 },
      { key: 'panelInset', label: 'Inset from the centreline', kind: 'length' },
      { key: 'glassMaterial', label: 'Glass', kind: 'text' },
      { key: 'opaqueMaterial', label: 'Opaque panel', kind: 'text' },
      { key: 'markOffPlane', label: 'Mark panels off their plane', kind: 'bool' },
      { key: 'ventOpen', label: 'Vents open (°)', kind: 'number', min: 0, max: 75 },
    ],
  },
  {
    label: 'Fill', fields: [
      { key: 'fill', label: 'Rule', kind: 'choice' },
      { key: 'fillKind', label: 'Cells', kind: 'choice' },
      { key: 'fillOther', label: 'Other cells', kind: 'choice', when: (s) => fill(s) !== 'all' },
      { key: 'fillShare', label: 'Share of other cells', kind: 'number', min: 0, max: 100, suffix: '%', when: (s) => fill(s) === 'random' },
      { key: 'fillSeed', label: 'Seed', kind: 'number', integer: true, when: (s) => fill(s) === 'random' },
      { key: 'fillHeight', label: 'Other cells below', kind: 'length', when: (s) => fill(s) === 'height' },
      { key: 'fillAzimuth', label: 'Other cells facing (°, 0 north)', kind: 'number', min: 0, max: 360, when: (s) => fill(s) === 'orientation' },
      { key: 'fillSpread', label: 'Within (±°)', kind: 'number', min: 0, max: 180, when: (s) => fill(s) === 'orientation' },
    ],
  },
  {
    label: 'Entrance', fields: [
      { key: 'entranceWidth', label: 'Width (0: none)', kind: 'length', min: 0 },
      { key: 'entranceHeight', label: 'Height', kind: 'length', min: 0, when: (s) => Number(s.entranceWidth ?? 0) > 0 },
      { key: 'entranceAzimuth', label: 'Facing (°, 0 north)', kind: 'number', min: 0, max: 360, when: (s) => Number(s.entranceWidth ?? 0) > 0 },
    ],
  },
];

/** The fields that apply to the settings as they stand, group by group (empty groups left out). */
export function shownGroups(full: DomeSpec): DomeGroup[] {
  return DOME_GROUPS.map((g) => ({ ...g, fields: g.fields.filter((f) => !f.when || f.when(full)) })).filter((g) => g.fields.length > 0);
}

/** The engine's defaults under the settings being edited. */
export function fullSpec(defaults: DomeSpec, spec: DomeSpec): DomeSpec {
  const o: DomeSpec = { ...defaults };
  delete o.choices;
  for (const [k, v] of Object.entries(spec)) if (v !== undefined) o[k] = v;
  return o;
}

/** What is sent: the settings without nulls (a cleared field falls back to the engine's default). */
export function specOut(spec: DomeSpec): DomeSpec {
  const o: DomeSpec = {};
  for (const [k, v] of Object.entries(spec)) if (v !== null && v !== undefined && v !== '') o[k] = v;
  return o;
}

export const PANEL_KINDS = ['glass', 'opaque', 'open', 'vent'] as const;
export type PanelKind = typeof PANEL_KINDS[number];

/** The configurator: the dome edited (null: a new one), its settings, and the fill the Pick cells tool gives. */
export const useDomeDialog = create<{ id: string | null; spec: DomeSpec; pick: PanelKind | 'cycle' | 'rule' }>(() => ({ id: null, spec: {}, pick: 'cycle' }));

/** The report the engine gives (studio.domeReport). */
export interface DomeReport {
  problems: string[];
  notes: string[];
  method?: string;
  cells?: number;
  byKind?: Record<PanelKind, number>;
  glassArea?: number;
  opaqueArea?: number;
  members?: number;
  memberLength?: number;
  section?: string;
  nodes?: number;
  valences?: Record<string, number>;
  distinctPanels?: number;
  footprint?: number;
  surfaceArea?: number;
  volume?: number;
  planarityBefore?: number;
  planarityAfter?: number;
  shellGap?: number;
  iterations?: number;
  tolerance?: number;
  offPlane?: string[];
}

/** The valences as text: "3 × 118, 4 × 2". */
export const valenceText = (v: Record<string, number> | undefined) =>
  Object.entries(v ?? {}).map(([k, n]) => `${k} × ${n}`).join(', ');

/** How each choice reads (per field where one word means two things). */
const LABELS: Record<string, string> = {
  cap: 'Spherical cap', hemisphere: 'Hemisphere', ellipsoid: 'Half-ellipsoid',
  geodesic: 'Geodesic (triangles)', goldberg: 'Goldberg (hexagons)', ribbed: 'Ribbed (quads)', schwedler: 'Schwedler (triangles)',
  lamella: 'Lamella (diamonds)', voronoi: 'Voronoi', honeycomb: 'Honeycomb',
  iterative: 'Iterative', balanced: 'Straddling the shell',
  tube: 'Tube', rect: 'Rectangle', library: 'Library profile', sphere: 'Spheres', plate: 'Plates',
  all: 'All one kind', alternate: 'Alternating', random: 'Random share', height: 'By height', orientation: 'By orientation',
  glass: 'Glass', opaque: 'Opaque', open: 'Open (no panel)', vent: 'Vent',
};

export function choiceText(field: string, value: string): string {
  if (field === 'planarize') return value === 'tangent' ? 'Tangent planes (exact)' : value === 'none' ? 'None (on the shell)' : LABELS[value] ?? value;
  if (field === 'offset') return value === 'tangent' ? 'Touching the shell' : LABELS[value] ?? value;
  if (field === 'node' && value === 'none') return 'None';
  return LABELS[value] ?? value;
}
