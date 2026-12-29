/**
 * The new dialog frame's layout of the wall, floor and stair type dialogs (T2 of docs/plan-ui-consolidation.md): their tabs, the
 * groups in each, and the one line each group says when collapsed. Data and pure functions; the dialogs put each of their
 * fields in a group by the ids written here.
 */

import { layerSummary, type StackLayer } from '../../shell/layerStackOps';
import { mmText } from '../../shell/dialogFrameState';
import type { FrameTabDef } from './joineryFrameTabs';

export const WALL_TABS: readonly FrameTabDef[] = [
  { id: 'layers', label: 'Layers', groups: [
    { id: 'layers', title: 'Layers' },
    { id: 'zones', title: 'Zones in height', collapsed: true },
    { id: 'sweeps', title: 'Sweeps and reveals', collapsed: true },
  ] },
  { id: 'geometry', label: 'Geometry', groups: [
    { id: 'floor', title: 'Floor and ends' },
    { id: 'lean', title: 'Lean and taper', collapsed: true },
    { id: 'top', title: 'Top', collapsed: true },
  ] },
  { id: 'openings', label: 'Openings', groups: [
    { id: 'closure', title: 'Closure' },
    { id: 'lintels', title: 'Lintels', collapsed: true },
  ] },
  { id: 'data', label: 'Data', groups: [
    { id: 'identity', title: 'Identity' },
    { id: 'assembly', title: 'Assembly data' },
    { id: 'params', title: 'Parameters', collapsed: true },
  ] },
];

export const SLAB_TABS: readonly FrameTabDef[] = [
  { id: 'layers', label: 'Layers', groups: [
    { id: 'kind', title: 'Kind' },
    { id: 'layers', title: 'Layers' },
  ] },
  { id: 'data', label: 'Data', groups: [
    { id: 'identity', title: 'Identity' },
    { id: 'params', title: 'Parameters', collapsed: true },
  ] },
];

/** What a layers group says: how many, the total in mm, the core's material. */
export const layersSummary = (rows: readonly StackLayer[]): string[] => layerSummary(rows);

export interface WallSummaryInput {
  rows: readonly StackLayer[]; zones: readonly { name: string }[]; sweeps: readonly unknown[];
  finishedFloor: number | null; endShape: { shape: string } | null; topShape: { shape: string } | null; bottomShape: { shape: string } | null;
  lean: { lean: number | null }; taper: { thicknessTop: number | null };
}

/** The one line of each collapsible group of the wall type dialog (an empty list: nothing set, shown as a dash); numbers and names only, the group's title says what they count. */
export function wallSummaries(i: WallSummaryInput): Record<string, string[]> {
  const ff = mmText(i.finishedFloor);
  const top = mmText(i.taper.thicknessTop);
  return {
    layers: layersSummary(i.rows),
    zones: i.zones.map((z) => z.name).filter(Boolean).slice(0, 4),
    sweeps: i.sweeps.length ? [String(i.sweeps.length)] : [],
    floor: ff ? [`${ff} mm`] : [],
    lean: [i.lean.lean ? `${i.lean.lean}°` : '', top ? `${top} mm` : ''].filter(Boolean),
  };
}

export const STAIR_TABS: readonly FrameTabDef[] = [
  { id: 'shape', label: 'Shape', groups: [
    { id: 'shape', title: 'Shape' },
    { id: 'plan', title: 'In plan', collapsed: true },
    { id: 'climbs', title: 'Climbs', collapsed: true },
  ] },
  { id: 'rules', label: 'Rules', groups: [
    { id: 'ruleset', title: 'Rule set' },
    { id: 'proportions', title: 'Risers and treads' },
    { id: 'limits', title: 'Limits', collapsed: true },
  ] },
  { id: 'construction', label: 'Construction', groups: [
    { id: 'structure', title: 'Structure' },
    { id: 'finish', title: 'Finish', collapsed: true },
    { id: 'railing', title: 'Railing', collapsed: true },
  ] },
  { id: 'data', label: 'Data', groups: [
    { id: 'identity', title: 'Identity' },
    { id: 'params', title: 'Parameters', collapsed: true },
  ] },
];

/** The part of a stair or ramp spec the summaries read. */
export interface StairSummarySpec {
  width: number; rise?: number | null; slope: number; kind: string;
  rules: { set: string; riserMin: number; riserMax: number; treadMin: number; treadMax: number; minWidth: number };
  construction: { waist: number; footingDepth?: number | null };
  finish: { treadThickness: number; treadMaterial: string; topTread?: boolean };
  railing: { sides: string; height: number };
  symbols?: { numbers: boolean; label: boolean; up: boolean } | null;
}

/** The one line of each collapsible group of the stair type dialog; `words` are the labels the dialog already shows for the shape, the construction and the railing design (so the translator finds each in its own span). */
export function stairSummaries(s: StairSummarySpec, words: { shape: string; built: string; railing: string; storey: string }): Record<string, string[]> {
  const mm = (m: number | null | undefined) => { const t = mmText(m); return t ? `${t} mm` : ''; };
  const range = (a: number, b: number) => `${mmText(a)}–${mmText(b)}`;
  const on = s.symbols ? [s.symbols.numbers && 'numbered', s.symbols.label && 'labelled', s.symbols.up && 'UP'].filter(Boolean) as string[] : [];
  return {
    shape: [words.shape, mm(s.width)].filter(Boolean),
    plan: on,
    climbs: [s.rise != null ? mm(s.rise) : words.storey],
    ruleset: [s.rules.set],
    proportions: s.kind === 'ramp' ? [`${Math.round(s.slope * 1000) / 10} %`] : [range(s.rules.riserMin, s.rules.riserMax), range(s.rules.treadMin, s.rules.treadMax)],
    limits: [mm(s.rules.minWidth)].filter(Boolean),
    structure: [words.built, mm(s.construction.waist)].filter(Boolean),
    finish: [mm(s.finish.treadThickness) || '—', s.finish.treadMaterial].filter(Boolean),
    railing: [words.railing, mm(s.railing.height)].filter(Boolean),
  };
}
