/**
 * The new dialog frame's layout of the furniture type dialog (T2 of docs/plan-ui-consolidation.md): its tabs, the groups in
 * each, and the one line each group says when collapsed. Data and pure functions; FurnitureTypesDialog puts each row of its
 * one list of fields in a group by the ids written here.
 */

import { mmText } from '../../shell/dialogFrameState';

export interface FurnitureGroupDef { id: string; title: string; collapsed?: boolean }
export interface FurnitureTabDef { id: string; label: string; groups: readonly FurnitureGroupDef[] }

/** The tabs; `parts`: the kind has its own editor (a kitchen's units, casework, an imported model's stretch zones). */
export function furnitureTabs(parts: boolean): FurnitureTabDef[] {
  return [
    { id: 'size', label: 'Size', groups: [{ id: 'size', title: 'Size' }, { id: 'params', title: 'Parameters' }] },
    { id: 'symbols', label: 'Symbols', groups: [{ id: 'plan', title: 'Plan' }, { id: 'views', title: 'Symbols by view', collapsed: true }] },
    { id: 'materials', label: 'Materials', groups: [{ id: 'materials', title: 'Materials' }] },
    ...(parts ? [{ id: 'parts', label: 'Parts', groups: [{ id: 'parts', title: 'Parts' }] }] : []),
  ];
}

export interface FurnitureSummaryInput {
  name: string; width?: number | null; depth?: number | null; height?: number | null; paramCount: number;
  planSymbol: string | null; mask: boolean; fill: boolean; viewSymbols: number; materials: string[];
}

/** The one line of each group: sizes in millimetres, names and counts (the group's title says what they are). */
export function furnitureSummaries(i: FurnitureSummaryInput): Record<string, string[]> {
  const size = [i.width, i.depth, i.height].map((m) => mmText(m ?? null));
  return {
    size: [i.name, size.every(Boolean) ? size.join(' × ') : ''].filter(Boolean),
    params: i.paramCount ? [String(i.paramCount)] : [],
    plan: [i.planSymbol ?? '', i.mask ? '' : 'No mask', i.fill ? 'Plan fill' : ''].filter(Boolean),
    views: i.viewSymbols ? [String(i.viewSymbols)] : [],
    materials: i.materials.filter(Boolean).slice(0, 3),
  };
}
