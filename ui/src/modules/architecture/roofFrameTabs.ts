/**
 * The new dialog frame's layout of the roof configurator (T2 of docs/plan-ui-consolidation.md): the groups of each tab and the
 * fields in each, by the same keys RoofDialog's FIELDS lists show (a field that no group names goes in a last group, "More", so
 * none is lost), and the one line each group says when collapsed. Data and pure functions; RoofDialog puts the fields in.
 */

import { mmText, summaryLine } from '../../shell/dialogFrameState';

export type RoofTabId = 'shape' | 'covering' | 'layers' | 'framing' | 'openings';
/** `extra`: a block of RoofDialog's own (the edges table, the gutter colour, the layers editor, the openings list) that closes the group. */
export interface RoofGroupDef { id: string; title: string; keys: readonly string[]; collapsed?: boolean; extra?: 'edges' | 'covering' | 'layers' | 'openings' }

export const ROOF_GROUPS: Record<RoofTabId, readonly RoofGroupDef[]> = {
  shape: [
    { id: 'form', title: 'Form', keys: ['shape', 'pitch', 'upperPitch', 'mansardInset', 'rise', 'ridgeDirection', 'shedFlip'] },
    { id: 'overhangs', title: 'Overhangs', keys: ['overhang', 'gableOverhang', 'eaveOffset', 'meetsRoofs'] },
    { id: 'edges', title: 'Edges', keys: [], extra: 'edges' },
  ],
  covering: [
    { id: 'covering', title: 'Covering', keys: ['covering', 'coveringMaterial', 'snowGuards'] },
    { id: 'gutters', title: 'Gutters and downpipes', keys: ['gutterProfile', 'gutterMaterial', 'gutterWidth', 'gutterOffset', 'gutterDrop', 'gutterFall', 'gutterEnds', 'downpipes', 'downpipeDiameter'], extra: 'covering' },
  ],
  layers: [{ id: 'layers', title: 'Layers', keys: [], extra: 'layers' }],
  framing: [
    { id: 'structure', title: 'Structure', keys: ['structure', 'rafterSection', 'rafterSpacing', 'timberGrade', 'rafterTail', 'rafterSeat', 'collarHeight', 'collarSection', 'collarFlat', 'webSection'] },
    { id: 'purlins', title: 'Purlins', keys: ['purlinPosition', 'purlins', 'purlinSpacing', 'purlinOffset', 'purlinSection', 'purlinFlat'] },
    { id: 'plates', title: 'Ridge and plates', keys: ['ridgeSection', 'ridgeFlat', 'plateSection', 'plateFlat', 'plateOffset', 'plateExtend', 'plateToVerge', 'plateTop', 'omitPlates', 'omitHips'], collapsed: true },
    // Where it is trimmed to a main roof (decisions 4311, 4312): the valley boards on the main roof's structure, the metal valley.
    { id: 'valleys', title: 'Valleys', keys: ['valleyBoardWidth', 'valleyBoardThickness', 'valleyFlashing', 'valleyFlashingWidth'], collapsed: true },
    { id: 'boards', title: 'Fascias and soffits', keys: ['fascia', 'bargeboards', 'fasciaThickness', 'fasciaHeight', 'fasciaMaterial', 'soffit', 'soffitThickness', 'soffitMaterial'], collapsed: true },
    { id: 'deck', title: 'Deck', keys: ['deckMaterial', 'deckThickness'] },
  ],
  openings: [{ id: 'openings', title: 'Openings', keys: [], extra: 'openings' }],
};

/** The groups of a tab with the keys of `shownKeys` (the fields the roof shows now) put in them; the keys no group names go in "More". Groups left empty are dropped, except those with an extra block. */
export function roofGroups(tab: RoofTabId, shownKeys: readonly string[]): (RoofGroupDef & { keys: string[] })[] {
  const named = new Set(ROOF_GROUPS[tab].flatMap((g) => g.keys));
  const groups = ROOF_GROUPS[tab].map((g) => ({ ...g, keys: g.keys.filter((k) => shownKeys.includes(k)) }));
  const rest = shownKeys.filter((k) => !named.has(k));
  if (rest.length) groups.push({ id: 'more', title: 'More', keys: rest, collapsed: true });
  return groups.filter((g) => g.keys.length > 0 || g.extra);
}

/** What a group says when collapsed: the values of its first fields, numbers and names only (a length in mm, an angle in degrees). */
export function roofSummary(keys: readonly string[], kindOf: (key: string) => string | undefined, valueOf: (key: string) => unknown, max = 3): string[] {
  const out: string[] = [];
  for (const k of keys) {
    const v = valueOf(k);
    const kind = kindOf(k);
    if (v == null || v === '' || v === false) continue;
    if (kind === 'bool') continue;
    if (typeof v === 'number') out.push(kind === 'length' ? mmText(v) ?? '' : kind === 'angle' ? `${Math.round(v * 10) / 10}°` : String(v));
    else if (typeof v === 'string') out.push(v);
    if (out.length >= max) break;
  }
  return out.filter(Boolean).map((p) => summaryLine([p]));
}
