/**
 * The greenhouses' pure parts (stage G2a, lapin-pro decision 1137): a greenhouse type as the engine sends it
 * (garden.greenhouseTypes), the fields each kind shows, a profile's sizes in millimetres, the type library file, where a
 * greenhouse stands (its footprint, the rectangle drawn while it is placed) and the grips that change its length and width.
 * Nothing here talks to the engine or the store, so it is tested in vitest.
 */

import { pairs, type Pt } from './garden';

export const GREENHOUSE_CLASS = 'LapinGreenhouse';
export const TYPES_DIALOG = 'garden.greenhouses';

export type GreenhouseKind = 'tunnel' | 'gothic' | 'gable' | 'leanto';
export const KINDS: readonly GreenhouseKind[] = ['tunnel', 'gothic', 'gable', 'leanto'];
export const KIND_LABELS: Record<GreenhouseKind, string> = { tunnel: 'Polytunnel, round arch', gothic: 'Polytunnel, gothic arch', gable: 'Gable greenhouse', leanto: 'Lean-to greenhouse' };
export const COVERINGS = ['film', 'polycarbonate', 'glass'] as const;
export const COVERING_LABELS: Record<string, string> = { film: 'Polyethylene film', polycarbonate: 'Polycarbonate', glass: 'Glass' };
export const DOOR_KINDS = ['hinged', 'sliding'] as const;
export const DOOR_LABELS: Record<string, string> = { hinged: 'Hinged', sliding: 'Sliding' };
export const ANCHORS = ['stakes', 'baseRail', 'footing'] as const;
export const ANCHOR_LABELS: Record<string, string> = { stakes: 'Ground stakes', baseRail: 'Base rail on stakes', footing: 'Concrete strip footing' };
export const SHAPES = ['round', 'rect', 'timber'] as const;
export const SHAPE_LABELS: Record<string, string> = { round: 'Round tube', rect: 'Rectangular tube', timber: 'Timber' };
/** The configurator's groups of fields, in their order. */
export const FIELD_GROUP_LABELS: Record<string, string> = { Size: 'Size', Frames: 'Frames', Covering: 'Covering', Doors: 'Doors', Ventilation: 'Ventilation', Anchoring: 'Anchoring' };
/** What each member's profile is called in the configurator. */
export const PROFILE_LABELS: Record<string, string> = { frame: 'Hoops or frames', purlin: 'Purlins, rails and door frames', brace: 'Bracing and vent frames' };

/** A member's section, in metres (garden's Profile): a round tube d × t, a rectangular tube b × h × t, timber b × h. */
export interface Profile { shape: 'round' | 'rect' | 'timber'; d?: number; t?: number; b?: number; h?: number }

/** A greenhouse type as garden.greenhouseTypes sends it (GreenhouseTypes.ToJson). */
export interface GreenhouseType {
  key: string; name: string; ro: string; kind: GreenhouseKind;
  width: number; length: number; height: number; side: number; apex: number; spacing: number;
  frame: Profile; purlin: Profile; brace: Profile; purlins: number; bracing: number;
  covering: 'film' | 'polycarbonate' | 'glass'; layers: number; thickness: number; sheetWidth: number; sheetLength: number; bury: number; overlap: number;
  doorsFront: number; doorsBack: number; doorWidth: number; doorHeight: number; doorKind: 'hinged' | 'sliding';
  rollUp: number; roofVents: number; endVents: number;
  anchor: 'stakes' | 'baseRail' | 'footing'; stakeDepth: number; footingWidth: number; footingDepth: number;
  source?: 'shipped' | 'changed' | 'project';
}

/** What garden.greenhouse says of one: its values, what it measures (indicative), the beds under it. */
export interface GreenhouseSummary {
  id: string; type: string | null; spec: GreenhouseType; kindLabel: string;
  frames: number; frameLength: number; spacing: number; weight: number; footprint: number; volume: number; coverNet: number;
  coverLength: number; endArea: number; filmArea: number; filmSheetWidth: number; filmRoll: number | null; panels: number; sheets: number;
  doors: number; roofVents: number; endVents: number; rollUpLength: number; stakes: number; railLength: number; footingLength: number; footingVolume: number;
  members: { role: string; profile: string; count: number; length: number; weight: number }[];
  beds: { id: string; name: string; area: number }[];
  notes: string[];
}

/** A type's name in the interface's language: its Romanian name in Romanian, else its English one. */
export const typeName = (c: Pick<GreenhouseType, 'name' | 'ro'>, lang: string): string => (lang === 'ro' && c.ro ? c.ro : c.name);

/** The library by kind, in the kinds' order, each by name in the language. */
export function groupTypes(types: readonly GreenhouseType[], lang: string): [GreenhouseKind, GreenhouseType[]][] {
  const out: [GreenhouseKind, GreenhouseType[]][] = [];
  for (const k of KINDS) {
    const list = types.filter((c) => c.kind === k).sort((a, b) => typeName(a, lang).localeCompare(typeName(b, lang), lang));
    if (list.length) out.push([k, list]);
  }
  return out;
}

/** A numeric field of a type: its key, its label, its unit, its bounds, and the kinds (and coverings) it applies to. */
export interface TypeField {
  key: keyof GreenhouseType; label: string; unit?: string; min: number; max: number; step?: number; whole?: boolean;
  kinds?: readonly GreenhouseKind[]; coverings?: readonly string[]; group: string;
}

const TUNNELS = ['tunnel', 'gothic'] as const;
const HOUSES = ['gable', 'leanto'] as const;

/** The fields the configurator shows, by group; each only for the kinds and coverings it applies to (the engine's bounds). */
export const TYPE_FIELDS: readonly TypeField[] = [
  { key: 'width', label: 'Width', unit: 'm', min: 1, max: 30, group: 'Size' },
  { key: 'length', label: 'Length', unit: 'm', min: 1, max: 200, group: 'Size' },
  { key: 'height', label: 'Height at the top', unit: 'm', min: 0.5, max: 12, group: 'Size', kinds: ['tunnel', 'gothic', 'gable'] },
  { key: 'height', label: 'Height at the back (the wall)', unit: 'm', min: 0.5, max: 12, group: 'Size', kinds: ['leanto'] },
  { key: 'side', label: 'Straight legs', unit: 'm', min: 0, max: 6, group: 'Size', kinds: TUNNELS },
  { key: 'side', label: 'Side walls', unit: 'm', min: 0, max: 6, group: 'Size', kinds: ['gable'] },
  { key: 'side', label: 'Front wall', unit: 'm', min: 0, max: 6, group: 'Size', kinds: ['leanto'] },
  { key: 'apex', label: 'Pitch at the apex', unit: '°', min: 0, max: 45, group: 'Size', kinds: ['gothic'] },
  { key: 'spacing', label: 'Hoop spacing', unit: 'm', min: 0.3, max: 6, group: 'Frames', kinds: TUNNELS },
  { key: 'spacing', label: 'Frame spacing', unit: 'm', min: 0.3, max: 6, group: 'Frames', kinds: HOUSES },
  { key: 'purlins', label: 'Purlins (the ridge one included)', min: 0, max: 15, whole: true, group: 'Frames', kinds: TUNNELS },
  { key: 'purlins', label: 'Purlins on each pitch (besides the eaves and ridge)', min: 0, max: 15, whole: true, group: 'Frames', kinds: HOUSES },
  { key: 'bracing', label: 'Braced bays at each end', min: 0, max: 10, whole: true, group: 'Frames' },
  { key: 'layers', label: 'Layers', min: 1, max: 2, whole: true, group: 'Covering', coverings: ['film'] },
  { key: 'thickness', label: 'Thickness', unit: 'mm', min: 0.05, max: 40, group: 'Covering' },
  { key: 'sheetWidth', label: 'Sheet width', unit: 'm', min: 0.2, max: 6, group: 'Covering', coverings: ['polycarbonate'] },
  { key: 'sheetLength', label: 'Sheet length', unit: 'm', min: 0.2, max: 12, group: 'Covering', coverings: ['polycarbonate'] },
  { key: 'sheetWidth', label: 'Pane width', unit: 'm', min: 0.2, max: 6, group: 'Covering', coverings: ['glass'] },
  { key: 'sheetLength', label: 'Pane height', unit: 'm', min: 0.2, max: 12, group: 'Covering', coverings: ['glass'] },
  { key: 'bury', label: 'Buried at the foot', unit: 'm', min: 0, max: 1, group: 'Covering', coverings: ['film'] },
  { key: 'overlap', label: 'Wrapped round the end frames', unit: 'm', min: 0, max: 2, group: 'Covering', coverings: ['film'] },
  { key: 'doorsFront', label: 'Doors in the front end', min: 0, max: 3, whole: true, group: 'Doors' },
  { key: 'doorsBack', label: 'Doors in the back end', min: 0, max: 3, whole: true, group: 'Doors' },
  { key: 'doorWidth', label: 'Door width', unit: 'm', min: 0.5, max: 4, group: 'Doors' },
  { key: 'doorHeight', label: 'Door height', unit: 'm', min: 1.5, max: 4, group: 'Doors' },
  { key: 'rollUp', label: 'Roll-up sides up to (0: none)', unit: 'm', min: 0, max: 3, group: 'Ventilation' },
  { key: 'roofVents', label: 'Roof vents', min: 0, max: 40, whole: true, group: 'Ventilation' },
  { key: 'endVents', label: 'Vents in each end', min: 0, max: 4, whole: true, group: 'Ventilation' },
  { key: 'stakeDepth', label: 'Stakes into the ground', unit: 'm', min: 0.2, max: 2, group: 'Anchoring' },
  { key: 'footingWidth', label: 'Footing width', unit: 'm', min: 0.1, max: 1, group: 'Anchoring' },
  { key: 'footingDepth', label: 'Footing depth', unit: 'm', min: 0.1, max: 1.5, group: 'Anchoring' },
];

/** Whether a field applies to a type (its kind, its covering, the anchoring it has). */
export function fieldApplies(f: TypeField, t: Pick<GreenhouseType, 'kind' | 'covering' | 'anchor'>): boolean {
  if (f.kinds && !f.kinds.includes(t.kind)) return false;
  if (f.coverings && !f.coverings.includes(t.covering)) return false;
  if (f.key === 'stakeDepth') return t.anchor !== 'footing';
  if (f.key === 'footingWidth' || f.key === 'footingDepth') return t.anchor === 'footing';
  return true;
}

/** A field's value as the form shows it (a thickness in millimetres). */
export const shown = (f: TypeField, v: number): number => (f.unit === 'mm' ? Math.round(v * 1e5) / 100 : v);
/** A value typed into a field as the engine takes it (millimetres back to metres, a count whole), bounded. */
export function taken(f: TypeField, typed: number): number {
  const v = Math.min(f.max, Math.max(f.min, f.whole ? Math.round(typed) : typed));
  return f.unit === 'mm' ? v / 1000 : v;
}

/** A profile's sizes in millimetres for its fields: d, t for a round tube, b, h, t for a rectangular one, b, h for timber. */
export function profileFields(p: Profile): ('d' | 'b' | 'h' | 't')[] {
  return p.shape === 'round' ? ['d', 't'] : p.shape === 'rect' ? ['b', 'h', 't'] : ['b', 'h'];
}

/** A profile with one size changed (millimetres typed), or its shape changed (sizes kept, the missing ones the usual). */
export function setProfile(p: Profile, change: { shape?: Profile['shape']; mm?: Partial<Record<'d' | 'b' | 'h' | 't', number>> }): Profile {
  const next: Profile = { ...p };
  if (change.shape && change.shape !== p.shape) {
    next.shape = change.shape;
    if (change.shape === 'round') { next.d ??= next.b ?? 0.032; next.t ??= 0.0015; }
    else { next.b ??= next.d ?? 0.04; next.h ??= next.d ?? 0.04; if (change.shape === 'rect') next.t ??= 0.0015; }
  }
  for (const [k, mm] of Object.entries(change.mm ?? {}) as ['d' | 'b' | 'h' | 't', number][]) if (Number.isFinite(mm) && mm > 0) next[k] = mm / 1000;
  return next;
}

/** A profile written as a list says it: Ø40×1.5, 40×40×2, timber 50×100 (mm). */
export function profileLabel(p: Profile): string {
  const mm = (m?: number) => String(Math.round((m ?? 0) * 10000) / 10);
  return p.shape === 'round' ? `Ø${mm(p.d)}×${mm(p.t)}` : p.shape === 'rect' ? `${mm(p.b)}×${mm(p.h)}×${mm(p.t)}` : `timber ${mm(p.b)}×${mm(p.h)}`;
}

/** The format of a greenhouse type library file (Export… / Import… in the configurator). */
export const TYPES_FORMAT = 'lapin-garden-greenhouses';

/** The project's own types and its changes to Lapin's, as a file another project or computer can read. */
export function writeTypes(types: readonly GreenhouseType[]): string {
  const own = types.filter((c) => c.source === 'project' || c.source === 'changed').map(({ source: _s, ...c }) => c);
  return JSON.stringify({ format: TYPES_FORMAT, version: 1, indicative: true, types: own }, null, 2) + '\n';
}

/** A greenhouse type library file read: its types (each with a name or a key), or the reason it cannot be read. */
export function readTypes(text: string): { types: Record<string, unknown>[] } | { error: string } {
  let data: unknown;
  try { data = JSON.parse(text); } catch { return { error: 'This is not a greenhouse type file (it is not JSON).' }; }
  const d = data as { format?: unknown; version?: unknown; types?: unknown };
  if (!d || d.format !== TYPES_FORMAT) return { error: 'This is not a greenhouse type file.' };
  if (typeof d.version !== 'number' || d.version > 1) return { error: 'This greenhouse type file is from a newer Lapin.' };
  const named = (c: unknown) => !!c && typeof c === 'object' && ['name', 'key'].some((k) => typeof (c as Record<string, unknown>)[k] === 'string' && !!((c as Record<string, string>)[k]).trim());
  const types = Array.isArray(d.types) ? d.types.filter(named) as Record<string, unknown>[] : [];
  if (!types.length) return { error: 'This greenhouse type file has no types.' };
  return { types };
}

// ---- Where a greenhouse stands ----

/** A greenhouse's placement from its props: its first end's middle, the direction its length runs (degrees), its length and width. */
export interface Placed { start: Pt; angle: number; length: number; width: number }

export function placedOf(props: Record<string, unknown>): Placed {
  const s = Array.isArray(props.start) ? props.start as number[] : [0, 0];
  const num = (v: unknown, d: number) => (typeof v === 'number' && Number.isFinite(v) ? v : d);
  return { start: { x: num(s[0], 0), y: num(s[1], 0) }, angle: num(props.angle, 0), length: Math.max(1, num(props.length, 20)), width: Math.max(1, num(props.width, 6)) };
}

const axes = (deg: number) => { const a = (deg * Math.PI) / 180; return { u: { x: Math.cos(a), y: Math.sin(a) }, v: { x: -Math.sin(a), y: Math.cos(a) } }; };

/** A point s along a greenhouse and t across it (its left positive). */
export function at(p: Placed, s: number, t: number): Pt {
  const { u, v } = axes(p.angle);
  return { x: p.start.x + u.x * s + v.x * t, y: p.start.y + u.y * s + v.y * t };
}

/** Its footprint, counter-clockwise from its first end's right corner (Greenhouses.Placement.Corners). */
export const corners = (p: Placed): Pt[] => [at(p, 0, -p.width / 2), at(p, p.length, -p.width / 2), at(p, p.length, p.width / 2), at(p, 0, p.width / 2)];

/**
 * The rectangle drawn while a greenhouse is placed: two points along one of its long sides, then the cursor on the side it stands,
 * the rectangle closed back to the first point (null before the second point: the gesture's own line).
 */
export function placingRectangle(placed: readonly Pt[], aimed: Pt): Pt[] | null {
  if (placed.length < 2) return null;
  const [a, b] = placed;
  const dx = b.x - a.x, dy = b.y - a.y;
  const len = Math.hypot(dx, dy);
  if (len < 1e-9) return null;
  // The cursor's distance from the side, square to it, on its side.
  const nx = -dy / len, ny = dx / len;
  const d = (aimed.x - a.x) * nx + (aimed.y - a.y) * ny;
  const c = { x: b.x + nx * d, y: b.y + ny * d }, e = { x: a.x + nx * d, y: a.y + ny * d };
  return [a, b, c, e, a];
}

type Step = { command: string; args: Record<string, unknown> };

/**
 * A greenhouse's grips: each end's middle (its length, the other end staying) and each long side's middle (its width, the other
 * side staying); what dragging one to `to` sends (garden.updateGreenhouse), nothing under a metre.
 */
export function greenhouseGrips(id: string, p: Placed): { key: string; at: Pt; step: (to: Pt) => Step | null }[] {
  const { u, v } = axes(p.angle);
  const along = (to: Pt) => (to.x - p.start.x) * u.x + (to.y - p.start.y) * u.y;
  const across = (to: Pt) => (to.x - p.start.x) * v.x + (to.y - p.start.y) * v.y;
  const send = (start: Pt, length: number, width: number): Step | null =>
    length < 1 || width < 1 ? null : { command: 'garden.updateGreenhouse', args: { id, start: pairs([start])[0], length, width } };
  const shift = (s: number, t: number): Pt => ({ x: p.start.x + u.x * s + v.x * t, y: p.start.y + u.y * s + v.y * t });
  return [
    { key: 'end0', at: at(p, 0, 0), step: (to) => { const s = along(to); return send(shift(s, 0), p.length - s, p.width); } },
    { key: 'end1', at: at(p, p.length, 0), step: (to) => send(p.start, along(to), p.width) },
    { key: 'side0', at: at(p, p.length / 2, -p.width / 2), step: (to) => { const lo = across(to), hi = p.width / 2; return send(shift(0, (lo + hi) / 2), p.length, hi - lo); } },
    { key: 'side1', at: at(p, p.length / 2, p.width / 2), step: (to) => { const lo = -p.width / 2, hi = across(to); return send(shift(0, (lo + hi) / 2), p.length, hi - lo); } },
  ];
}

/** A weight in kilograms, whole above 100. */
export const kgText = (kg: number): string => `${kg < 100 ? Math.round(kg * 10) / 10 : Math.round(kg)} kg`;
