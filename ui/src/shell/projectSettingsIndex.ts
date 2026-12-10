/**
 * Project settings (T3 of docs/plan-ui-consolidation.md, step 3): one window that is an INDEX over the project's settings
 * dialogs. It stores nothing and owns no dialog: each entry opens the dialog a tool already opens (or a Drafting standards tab), by
 * the tool's id, so the ribbon buttons, Commands…, shortcuts and the guide's scenes work as before. The groups are ravk's
 * (forum topic 439); what is the user's own, kept on this computer, is in Preferences.
 */

import type { StandardsTab } from '../modules/core/standardsTab';
import { SCOPE_NOTE } from './settingsScope';

export type ProjectGroup = 'Project' | 'Drafting standards' | 'Materials and profiles' | 'Naming and rules' | 'Export and mapping' | 'Disciplines';
export const PROJECT_GROUPS: ProjectGroup[] = ['Project', 'Drafting standards', 'Materials and profiles', 'Naming and rules', 'Export and mapping', 'Disciplines'];

export interface ProjectEntry {
  group: ProjectGroup;
  /** The tool this entry runs (its label is the entry's), or null with `standards` for a tab of Drafting standards. */
  tool: string | null;
  standards?: StandardsTab;
  /** The entry's name when it has no tool: an existing phrase of the interface. */
  label?: string;
  /** Other words it is looked up by (English). */
  keywords?: string;
  /** A sentence under it: where a dialog keeps what it sets, when not simply in the project. */
  note?: string;
}

export const PROJECT_INDEX: ProjectEntry[] = [
  // Project
  { group: 'Project', tool: 'manage.projectInfo', keywords: 'name client address number title block documents' },
  { group: 'Project', tool: 'manage.location', keywords: 'base point survey point coordinates crs true north map site' },
  { group: 'Project', tool: null, standards: 'project', label: 'Units', keywords: 'rounding area volume decimals metres millimetres imperial scales project language' },
  { group: 'Project', tool: 'drafting.newLevels', keywords: 'levels storeys floors heights' },
  { group: 'Project', tool: 'phases.manage', keywords: 'existing demolished new construction' },
  { group: 'Project', tool: 'view.sun', keywords: 'shadows date time place' },
  { group: 'Project', tool: 'view.displayQuality', keywords: 'precision curves rendering resolution effects', note: SCOPE_NOTE.quality },
  // Drafting standards
  { group: 'Drafting standards', tool: 'manage.standards', keywords: 'text dimensions axes tags layers line types tables units import export' },
  { group: 'Drafting standards', tool: null, standards: 'text', label: 'Text', keywords: 'fonts height style' },
  { group: 'Drafting standards', tool: null, standards: 'dim', label: 'Dimensions', keywords: 'arrows extension lines style' },
  { group: 'Drafting standards', tool: null, standards: 'axis', label: 'Grid axes', keywords: 'bubble axis styles line' },
  { group: 'Drafting standards', tool: null, standards: 'tag', label: 'Tags', keywords: 'labels markers leader build-up' },
  { group: 'Drafting standards', tool: null, standards: 'layer', label: 'Layers', keywords: 'drafting layers pen colour line type' },
  { group: 'Drafting standards', tool: 'drafting.dimensionRules', keywords: 'automatic dimensions' },
  { group: 'Drafting standards', tool: 'manage.objectStyles', keywords: 'pens line weights cut projection hidden line' },
  { group: 'Drafting standards', tool: 'manage.hatchPatterns', keywords: 'hatch fill patterns' },
  { group: 'Drafting standards', tool: 'manage.viewStyles', keywords: 'architectural structural mep discipline' },
  { group: 'Drafting standards', tool: 'manage.viewFilters', keywords: 'visibility filters' },
  { group: 'Drafting standards', tool: 'manage.cutOrder', keywords: 'what cuts what priority' },
  // Materials and profiles
  { group: 'Materials and profiles', tool: 'manage.materials', keywords: 'colours finishes layers' },
  { group: 'Materials and profiles', tool: 'manage.materialGraphicsSets', keywords: 'hatches colours per material' },
  { group: 'Materials and profiles', tool: 'manage.materialStandards', keywords: 'norm library standard' },
  { group: 'Materials and profiles', tool: 'manage.profiles', keywords: 'sweeps reveals eaves cross-section' },
  { group: 'Materials and profiles', tool: 'manage.profileLibraries', keywords: 'sections EN AISC library' },
  { group: 'Materials and profiles', tool: 'manage.types', keywords: 'wall types door types every type' },
  { group: 'Materials and profiles', tool: 'manage.typePacks', keywords: 'lapintypes exchange file' },
  { group: 'Materials and profiles', tool: 'manage.symbols', keywords: 'library libraries symbol' },
  { group: 'Materials and profiles', tool: 'manage.titleBlocks', keywords: 'library libraries sheets' },
  { group: 'Materials and profiles', tool: 'manage.documentTemplates', keywords: 'library libraries templates' },
  // Naming and rules
  { group: 'Naming and rules', tool: 'manage.fieldAliases', keywords: 'names parameters aliases lapinaliases' },
  { group: 'Naming and rules', tool: 'manage.markRules', keywords: 'marks prefix suffix numbering' },
  { group: 'Naming and rules', tool: 'manage.classifications', keywords: 'uniclass omniclass cci keynotes' },
  { group: 'Naming and rules', tool: 'manage.rules', keywords: 'norms stair limits steels indicative' },
  { group: 'Naming and rules', tool: 'manage.projectFolder', keywords: 'folder naming' },
  // Export and mapping
  { group: 'Export and mapping', tool: 'manage.dxfProfiles', keywords: 'dxf layers lapinmapping' },
  { group: 'Export and mapping', tool: 'manage.classLayers', keywords: 'ifc class layers' },
  { group: 'Export and mapping', tool: 'manage.mapTypes', keywords: 'imported types ifc' },
  // Disciplines
  { group: 'Disciplines', tool: 'manage.thermalSettings', keywords: 'rsi rse lambda u-value' },
  { group: 'Disciplines', tool: 'rebar.settings', keywords: 'reinforcement bars cover' },
  { group: 'Disciplines', tool: 'planning.calendar', keywords: 'work calendar holidays' },
  { group: 'Disciplines', tool: 'planning.stages', keywords: 'stages sheet planning' },
  { group: 'Disciplines', tool: 'cost.prices', keywords: 'price lists estimate' },
  { group: 'Disciplines', tool: 'cost.map', keywords: 'articles estimate' },
];

const fold = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

/**
 * The entries a query asks for (every word, any order, accents ignored) among those `labelOf` names (an entry whose tool is not
 * in this edition has no label and is left out). Empty query: all of them. `translate` also searches the language shown.
 */
export function searchProject(query: string, labelOf: (e: ProjectEntry) => string | null, translate: (s: string) => string = (s) => s, entries: ProjectEntry[] = PROJECT_INDEX): ProjectEntry[] {
  const words = fold(query).split(/\s+/).filter(Boolean);
  return entries.filter((e) => {
    const label = labelOf(e);
    if (!label) return false;
    const hay = fold([label, translate(label), e.group, translate(e.group), e.keywords ?? ''].join(' '));
    return words.every((w) => hay.includes(w));
  });
}
