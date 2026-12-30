/**
 * Project settings (T3 of docs/plan-ui-consolidation.md, step 3): one window that is an INDEX over the project's settings
 * dialogs. It stores nothing and owns no dialog: each entry opens the dialog a tool already opens (or a Drafting standards tab), by
 * the tool's id, so the ribbon buttons, Commands…, shortcuts and the guide's scenes work as before. The groups are ravk's
 * (forum topic 439); what is the user's own, kept on this computer, is in Preferences.
 */

import type { StandardsTab } from '../modules/core/standardsTab';

/** The key an entry is told apart by: its tool, else its Drafting standards tab with its name (one tab holds several entries). */
export const entryKey = (e: ProjectEntry): string => e.tool ?? `standards:${e.standards}:${e.label}`;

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
  /** A named part of its group (T3 step 6: "Lines and markers" under Drafting standards); shown under its own heading and searched by. */
  section?: string;
  /** A sentence under it: where a dialog keeps what it sets, when not simply in the project. */
  note?: string;
}

export const PROJECT_INDEX: ProjectEntry[] = [
  // Project
  { group: 'Project', tool: 'manage.projectInfo', keywords: 'name client address number title block documents' },
  { group: 'Project', tool: 'manage.location', keywords: 'base point survey point coordinates crs true north map site' },
  { group: 'Project', tool: null, standards: 'project', label: 'Units', keywords: 'rounding area volume decimals metres millimetres imperial scales project language' },
  { group: 'Project', tool: 'manage.levels', keywords: 'levels storeys floors rename names elevation height cut plane view depth range' },
  { group: 'Project', tool: 'drafting.newLevels', keywords: 'levels storeys floors heights' },
  // Files and documents of the project (T3 step 5): what the Manage ribbon's small groups held that is a setting or a list kept in the project.
  { group: 'Project', tool: 'manage.links', keywords: 'linked files ifc dxf xref' },
  { group: 'Project', tool: 'manage.components', keywords: 'catalogue component library' },
  { group: 'Project', tool: 'manage.versions', keywords: 'history snapshots restore' },
  { group: 'Project', tool: 'manage.documents', keywords: 'written documents reports templates' },
  { group: 'Project', tool: 'manage.references', keywords: 'certificates permits studies consultants cde' },
  { group: 'Project', tool: 'phases.manage', keywords: 'existing demolished new construction' },
  { group: 'Project', tool: 'options.manage', keywords: 'design options alternatives scheme variant primary option set' },
  // The day and hour a 3D view shows when it chose none; each 3D view keeps its own sun (View → Sun and shadows; decisions 2630-2631).
  { group: 'Project', tool: 'manage.sunDefaults', keywords: 'sun shadows date day time hour place 3d view' },
  // Out of View → Display quality, whose rendering, resolution and effects are this computer's (decision 2633).
  { group: 'Project', tool: 'manage.displayPrecision', keywords: 'display quality precision curves fast balanced precise far parts 3d' },
  // Drafting standards
  { group: 'Drafting standards', tool: 'manage.standards', keywords: 'text dimensions axes tags layers line types tables units import export' },
  { group: 'Drafting standards', tool: null, standards: 'text', label: 'Text', keywords: 'fonts height style' },
  { group: 'Drafting standards', tool: null, standards: 'dim', label: 'Dimensions', keywords: 'arrows extension lines style' },
  { group: 'Drafting standards', tool: null, standards: 'axis', label: 'Grid axes', keywords: 'bubble axis styles line' },
  { group: 'Drafting standards', tool: null, standards: 'tag', label: 'Tags', keywords: 'labels markers leader build-up' },
  { group: 'Drafting standards', tool: null, standards: 'sheets', label: 'Sheet numbering', keywords: 'sheet number discipline prefix series plan elevation section detail renumber' },
  // Lines and markers (T3 step 6): every place that sets how a line is drawn or what a marker looks like, side by side. The dialogs stay where they were.
  { group: 'Drafting standards', section: 'Lines and markers', tool: 'manage.objectStyles', keywords: 'pens line weights cut projection hidden line thickness' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'layer', label: 'Layers', keywords: 'drafting layers pen colour line type weight' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'lines', label: 'Line types', keywords: 'dashes gaps dotted lin linetype' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'project', label: 'Line ends', keywords: 'caps round square mitred corners weight', note: 'On the Project tab.' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'project', label: 'Frame lines', keywords: 'callout inset outline border', note: 'On the Project tab.' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'project', label: 'Marker symbols', keywords: 'section elevation level marker size text height symbol', note: 'On the Project tab.' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'tag', label: 'Door and window markers', keywords: 'marker tag shape number', note: 'In Tags, with each tag type.' },
  { group: 'Drafting standards', section: 'Lines and markers', tool: null, standards: 'axis', label: 'Axis bubbles', keywords: 'grid bubble line marker', note: 'In Grid axes.' },
  { group: 'Drafting standards', tool: 'drafting.dimensionRules', keywords: 'automatic dimensions' },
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
  { group: 'Disciplines', tool: 'civil.surveyCodes', keywords: 'gnss rw5 points terrain surface preset' },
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
    const hay = fold([label, translate(label), e.group, translate(e.group), e.section ?? '', e.section ? translate(e.section) : '', e.keywords ?? ''].join(' '));
    return words.every((w) => hay.includes(w));
  });
}
