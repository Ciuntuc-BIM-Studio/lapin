/**
 * The new dialog frame's layout of the structure type dialog (T2 of docs/plan-ui-consolidation.md): its tabs and the groups in
 * each by the kind being edited (column, beam, pile, strip, pad), and the one line each group says when collapsed. Data and
 * pure functions; StructureTypesDialog puts each of its fields in a group by the ids written here.
 */

import { mmText } from '../../shell/dialogFrameState';

export type StructureKind = 'column' | 'beam' | 'pile' | 'strip' | 'pad';
export interface StructureGroupDef { id: string; title: string; collapsed?: boolean }
export interface StructureTabDef { id: string; label: string; groups: readonly StructureGroupDef[] }

/** The tabs of a kind; `edited`: a saved type is open (a beam's lintel fields and the extensions' fields need one); `extras`: an extension adds fields. */
export function structureTabs(kind: StructureKind, edited: boolean, extras: boolean): StructureTabDef[] {
  const sectioned = kind === 'column' || kind === 'beam' || kind === 'pile';
  const tabs: StructureTabDef[] = [];
  if (sectioned) tabs.push({ id: 'shape', label: 'Shape', groups: [{ id: 'section', title: 'Section' }, { id: 'material', title: 'Material' }] });
  else tabs.push({ id: 'shape', label: 'Shape', groups: [{ id: 'foundation', title: kind === 'strip' ? 'Strip foundation' : 'Pad footing' }, { id: 'material', title: 'Material' }] });
  const build: StructureGroupDef[] = [];
  if (kind === 'column') build.push({ id: 'head', title: 'Capital and drop panel', collapsed: true }, { id: 'finish', title: 'Finish layers', collapsed: true });
  if (kind === 'pile') build.push({ id: 'pile', title: 'Pile' });
  if (kind === 'beam' && edited) build.push({ id: 'lintel', title: 'As a lintel', collapsed: true });
  if (sectioned && edited && extras) build.push({ id: 'extras', title: 'More', collapsed: true });
  if (build.length) tabs.push({ id: 'build', label: 'Construction', groups: build });
  tabs.push({ id: 'data', label: 'Data', groups: [{ id: 'identity', title: 'Identity' }, { id: 'params', title: 'Parameters', collapsed: true }] });
  return tabs;
}

export interface StructureSummaryInput {
  kind: StructureKind; shape: string; w: number; d: number; sides: number; material: string; sectionName?: string;
  pileLength: number; pileKind: string; headCapital: string; drop: boolean; wraps: number;
  stripShape: string; stem: number; fw: number; fh: number; bottom: number; steps: number;
}

/** The one line of each group, numbers and names only (the group's title says what they are); an empty list is shown as a dash. */
export function structureSummaries(i: StructureSummaryInput): Record<string, string[]> {
  const mm = (m: number) => mmText(m) ?? '';
  const section = i.shape === 'library' ? [i.sectionName ?? ''] : i.shape === 'rectangle' ? [`${mm(i.w)} × ${mm(i.d)}`] : i.shape === 'polygon' ? [`${mm(i.w)}`, String(i.sides)] : [`⌀ ${mm(i.w)}`];
  return {
    section: section.filter(Boolean),
    material: i.material.trim() ? [i.material.trim()] : [],
    head: [i.headCapital === 'flared' ? 'Flared' : i.headCapital === 'stepped' ? 'Stepped' : '', i.drop ? 'Drop panel' : ''].filter(Boolean),
    finish: i.wraps ? [String(i.wraps)] : [],
    pile: [mm(i.pileLength), i.pileKind].filter(Boolean),
    foundation: i.kind === 'pad' ? [String(i.steps), `${mm(i.bottom)}`] : i.stripShape === 'profile' ? [`${mm(i.bottom)}`] : [`${mm(i.fw)} × ${mm(i.fh)}`, `${mm(i.stem)}`],
  };
}
