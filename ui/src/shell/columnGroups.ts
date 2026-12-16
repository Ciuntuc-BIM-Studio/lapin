/**
 * The tool column's groups (docs/plan-archicad-interface.md, A3): the ribbon's own tools arranged by function, so the column
 * lists the same commands as the ribbon and never a second registry. Nothing is stored here: each call reads the ribbon's tabs
 * (`ribbonTabs()` through `useRibbonTabs`), the tools the user hid with the ⚙ (`visibleGroups`) and the groups' own `shown`.
 *
 * Select: the Modify, Edit, Group and Select groups wherever they stand (they are the same shared groups on every tab).
 * Design: the modelling and drafting tabs (Draft, Architecture, Interior, Structure, Wood, Steel, Rebar, Site, MEP, Studio, and any tab
 * a module adds). Document: the Annotate tab and the View tab's Views and Cut. Organise: Manage, Construction, and the rest of View.
 */

import type { RibbonGroupDef, RibbonTabDef, ToolDef } from '../platform/module';
import { visibleGroups } from '../app/hiddenTools';

export type ColumnGroupId = 'select' | 'design' | 'document' | 'organise';

/** The groups in order, with their names (English; the i18n tables translate them). */
export const COLUMN_GROUPS: readonly { id: ColumnGroupId; label: string }[] = [
  { id: 'select', label: 'Select' },
  { id: 'design', label: 'Design' },
  { id: 'document', label: 'Document' },
  { id: 'organise', label: 'Organise' },
];

/** A run of tools of one ribbon group, under its name. */
export interface ColumnSection { key: string; label: string; tools: ToolDef[] }
export interface ColumnGroup {
  id: ColumnGroupId; label: string; sections: ColumnSection[];
  /** The label of the ribbon tab each tool comes from, to tell two commands of one name apart in a tip. */
  origin: Record<string, string>;
}

/** The ribbon groups that are about selecting and changing what is there, whichever tab carries them. */
const SELECT_LABELS = new Set(['Select', 'Modify', 'Edit', 'Group']);
const DOCUMENT_TABS = new Set(['annotate']);
const ORGANISE_TABS = new Set(['manage', 'construction']);
/** The View tab: these groups are about what a drawing shows (Document), the others about the project's display and settings (Organise). */
const VIEW_DOCUMENT_LABELS = new Set(['Views', 'Cut']);

/** Where a ribbon group goes. */
export function groupOf(tabId: string, label: string): ColumnGroupId {
  if (SELECT_LABELS.has(label)) return 'select';
  if (tabId === 'view') return VIEW_DOCUMENT_LABELS.has(label) ? 'document' : 'organise';
  if (DOCUMENT_TABS.has(tabId)) return 'document';
  if (ORGANISE_TABS.has(tabId)) return 'organise';
  return 'design';
}

/** The tool column's groups from the ribbon's tabs: the tools of every group once, a section of one name merged across tabs, empty groups left out. */
export function columnGroups(tabs: readonly RibbonTabDef[], hidden: ReadonlySet<string>): ColumnGroup[] {
  const seenId = new Set<string>();
  const out = new Map<ColumnGroupId, ColumnSection[]>();
  const origin: Record<string, string> = {};
  for (const tab of tabs) {
    for (const g of visibleGroups(tab.groups.filter((x: RibbonGroupDef) => x.shown?.() ?? true), hidden)) {
      const id = groupOf(tab.id, g.label);
      const sections = out.get(id) ?? out.set(id, []).get(id)!;
      // The ribbon already keeps a tab free of twins; the same tool on several tabs (Remove from group) is shown once. A command of
      // the same name on another tab is another command (Move on Draft moves drawn shapes), so it stays, its tab named in its tip.
      const fresh = [...g.tools, ...(g.small ?? [])].filter((t) => !seenId.has(t.id));
      for (const t of fresh) { seenId.add(t.id); origin[t.id] = tab.label; }
      if (!fresh.length) continue;
      const at = sections.find((s) => s.label === g.label);
      if (at) at.tools.push(...fresh);
      else sections.push({ key: `${id}/${g.label}`, label: g.label, tools: fresh });
    }
  }
  return COLUMN_GROUPS.flatMap((c) => (out.get(c.id)?.length ? [{ ...c, sections: out.get(c.id)!, origin }] : []));
}

/** The key a tool shows: its first binding, else the letters it was given. */
export const columnToolKey = (tl: ToolDef, bindings: string): string => bindings.split(', ')[0] || tl.shortcut || '';

/**
 * Whether a section of an open group shows its tools: the user's own choice, else the group's first section, else the section that
 * holds the tool that is on now (a pulldown's tools count), so the active tool is always found.
 */
export function sectionOpen(group: ColumnGroup, index: number, chosen: Record<string, boolean>, active: string | null): boolean {
  const s = group.sections[index];
  if (!s) return false;
  const c = chosen[s.key];
  if (typeof c === 'boolean') return c;
  if (index === 0) return true;
  return !!active && s.tools.some((t) => t.id === active || !!t.items?.some((x) => x.id === active));
}
