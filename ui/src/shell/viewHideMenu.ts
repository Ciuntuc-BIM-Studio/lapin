/**
 * What a right-click on a plan, a section or an elevation offers to hide and find things (forum topic 73): Hide in view
 * (kept), Hide and Isolate for now (HH, HI), Reset temporary hide/isolate (HR), Reveal hidden and, with it, Unhide in view;
 * and Quick select… (the dialog choosing elements by class, type, storey, material or a property). Its own entries, put
 * after the selection's, so the menu's other providers stay as they are. A section's marker selected: shown only in this view,
 * hidden in every view, or back in every view, kept on the section (in-app report 244, decision 1571). A grid axis or a
 * level selected: drawn in part in this view, its bubble or marker at one end, both or none, its line or not, for it or for
 * every one of the view (forum topic 552, decision 3871). A section's marker selected: its heads at one end, both or none, its
 * cut line whole, as its ends or none, in this view, for it or for every section of the view (forum topic 565). Select orphan
 * dimensions: the view's dimensions whose references are gone (drafting.orphans), selected to free or delete them.
 */

import { Eye, EyeOff, Focus, Hash, ListFilter, Paintbrush, PanelTop, RotateCcw, Ruler, ScanEye, SlidersHorizontal } from 'lucide-react';
import { createElement } from 'react';
import { notify, useUi } from '../app/store';
import { execute, query, useSession } from '../engine/session';
import { hiddenInView, hideInView, hideTemporarily, isolateTemporarily, resetTemporarily, tempOf, toggleReveal, unhideInView } from '../viewport/viewTemporary';
import type { MenuItem } from './ContextMenu';
import { t } from '../i18n';

const icon = (c: typeof Eye) => createElement(c, { size: 13 });

/** The entries for the 2D view `viewId` (none without one). */
export function viewHideItems(viewId: string | null): MenuItem[] {
  if (!viewId) return [];
  const { selected } = useUi.getState();
  const t = tempOf(viewId);
  const items: MenuItem[] = [];
  if (selected.length) {
    items.push(
      { label: 'Hide in view', icon: icon(EyeOff), onSelect: () => void hideInView(viewId) },
      { label: 'Hide for now', icon: icon(EyeOff), shortcut: 'HH', onSelect: () => hideTemporarily(viewId) },
      { label: 'Isolate for now', icon: icon(Focus), shortcut: 'HI', onSelect: () => isolateTemporarily(viewId) },
      // Its hatch, fill and lines in this view, over its material's (decision 718).
      { label: 'Graphics in this view…', icon: icon(Paintbrush), onSelect: () => useUi.setState({ dialog: 'elementGraphics' }) },
    );
    items.push(...sectionMarkerItems(viewId, selected));
    items.push(...markDisplayItems(viewId, selected));
  }
  if (t.hidden.length || t.isolated) items.push({ label: 'Reset temporary hide/isolate', icon: icon(RotateCcw), shortcut: 'HR', onSelect: () => resetTemporarily(viewId) });
  items.push(...viewSubjectItems(viewId), ...sketchPlaneItems(viewId));
  const kept = hiddenInView(viewId);
  if (kept.length || t.reveal) items.push({ label: 'Reveal hidden', icon: icon(ScanEye), checked: t.reveal, onSelect: () => toggleReveal(viewId) });
  if (t.reveal && selected.some((id) => kept.includes(id))) items.push({ label: 'Unhide in view', icon: icon(Eye), onSelect: () => void unhideInView(viewId) });
  items.push({ label: 'Quick select…', icon: icon(ListFilter), onSelect: () => useUi.setState({ dialog: 'quickSelect' }) });
  items.push({ label: 'Find by GlobalId…', icon: icon(Hash), onSelect: () => useUi.setState({ dialog: 'findById' }) });
  items.push({ label: 'Select orphan dimensions', icon: icon(Ruler), onSelect: () => void selectOrphans(viewId) });
  return items;
}

/** The ids a view keeps as its subject (its kept isolate, decision 579); none when it shows the whole model. */
export function subjectOf(viewId: string): string[] {
  const v = useSession.getState().nodes.get(viewId)?.props.subject;
  return Array.isArray(v) ? v.filter((x): x is string => typeof x === 'string') : [];
}

/**
 * A view's kept isolate (decision 579): what is isolated for now kept as the view's subject, saved with it and drawn on its
 * sheets; the rest of the model faded or left out; the whole model shown again. Only a view of its own keeps one (a level's
 * default plan is saved as its plan view by Hide in view first). Each one step (view.setSubject).
 */
export function viewSubjectItems(viewId: string): MenuItem[] {
  const view = useSession.getState().nodes.get(viewId);
  if (view?.type !== 'LapinView') return [];
  const t = tempOf(viewId);
  const subject = subjectOf(viewId);
  const items: MenuItem[] = [];
  if (t.isolated?.length) items.push({ label: 'Keep the isolate in this view', icon: icon(Focus), onSelect: () => void keepIsolate(viewId, t.isolated!) });
  if (subject.length) {
    const faded = view.props.context === 'faded';
    items.push(
      { label: 'Rest of the model faded', icon: icon(ScanEye), checked: faded, onSelect: () => void execute('view.setSubject', { viewId, context: faded ? 'none' : 'faded' }) },
      { label: 'Show the whole model again', icon: icon(Eye), onSelect: () => void execute('view.setSubject', { viewId, subject: [] }) },
    );
  }
  return items;
}

/** The isolate kept as the view's subject (one undo step), its temporary state then reset: the view now shows it as kept. */
export async function keepIsolate(viewId: string, ids: readonly string[]): Promise<void> {
  await execute('view.setSubject', { viewId, subject: [...ids] });
  if (!useSession.getState().error) resetTemporarily(viewId);
}

/**
 * An elevation whose drawing still moves with the model's bounds: its sketch plane fixed where it is drawn now (view.fixPlane,
 * one step), so what is sketched on it stands on that plane. Studio fixes it by itself at the first solid sketched there.
 */
export function sketchPlaneItems(viewId: string): MenuItem[] {
  const view = useSession.getState().nodes.get(viewId);
  if (view?.type !== 'LapinView' || view.props.kind !== 'elevation' || typeof view.props.originX === 'number') return [];
  return [{ label: 'Fix the sketch plane here', icon: icon(PanelTop), onSelect: () => void execute('view.fixPlane', { id: viewId }) }];
}

/**
 * The view's dimensions that lost what they measured (an element deleted, an edge gone): selected, so Free it in their Properties
 * or Delete takes care of them all at once; said when there are none.
 */
export async function selectOrphans(viewId: string): Promise<void> {
  const ids = await query<string[]>('drafting.orphans', { viewId });
  if (!ids?.length) { notify('No dimension of this view has lost its reference.'); return; }
  useUi.setState({ selected: ids, selection: ids[ids.length - 1] });
  notify(ids.length === 1 ? 'One dimension lost its reference: it is selected.' : `${ids.length} ${t('dimensions lost their references: they are selected.')}`);
}

/** The sections among the selection (their markers picked in a plan, a section or an elevation). */
export function selectedSections(selected: readonly string[]): string[] {
  const nodes = useSession.getState().nodes;
  return selected.filter((id) => { const n = nodes.get(id); return n?.type === 'LapinView' && n.props.kind === 'section'; });
}

/** A section's marker selected in a view: where it shows, set on the section itself (decision 1571), one undo step for them all. */
export function sectionMarkerItems(viewId: string, selected: readonly string[]): MenuItem[] {
  const sections = selectedSections(selected);
  if (!sections.length) return [];
  const nodes = useSession.getState().nodes;
  const run = (args: Record<string, unknown>) => {
    const steps = sections.map((sectionId) => ({ command: 'view.sectionMarkShownIn', args: { sectionId, ...args } }));
    void (steps.length === 1 ? execute(steps[0].command, steps[0].args) : execute('edit.batch', { steps }));
  };
  const limited = sections.some((id) => nodes.get(id)?.props.markShownIn != null);
  return [
    { label: 'Show the marker only in this view', icon: icon(Focus), onSelect: () => run({ shownIn: 'views', viewIds: [viewId] }) },
    { label: 'Hide the marker in every view', icon: icon(EyeOff), onSelect: () => run({ shownIn: 'none' }) },
    ...(limited ? [{ label: 'Show the marker in every view', icon: icon(Eye), onSelect: () => run({ shownIn: 'all' }) }] : []),
  ];
}

type MarkCategory = 'grids' | 'levels';
type MarkLook = { ends?: string; line?: boolean; cut?: string };

/** The grid axes (grid#tag) and levels among the selection, by category. */
export function selectedMarks(selected: readonly string[]): { grids: string[]; levels: string[] } {
  const nodes = useSession.getState().nodes;
  const grids = selected.filter((id) => id.includes('#') && nodes.get(id.slice(0, id.indexOf('#')))?.type === 'IfcGrid');
  const levels = selected.filter((id) => nodes.get(id)?.type === 'IfcBuildingStorey');
  return { grids, levels };
}

/** The entries of one submenu: the ends, the line, and back to the default, each one step (view.markDisplay). */
export function markDisplayEntries(category: MarkCategory, look: MarkLook, run: (args: Record<string, unknown>) => void): MenuItem[] {
  const ends: [string, string][] = category === 'grids'
    ? [['start', 'Bubble at the start'], ['end', 'Bubble at the end'], ['both', 'Bubbles at both ends'], ['none', 'No bubble']]
    : [['start', 'Marker on the left'], ['end', 'Marker on the right'], ['both', 'Markers on both sides'], ['none', 'No marker']];
  const line = look.line !== false;
  return [
    ...ends.map(([id, label]) => ({ label, checked: look.ends === id, disabled: id === 'none' && !line, onSelect: () => run({ ends: id }) })),
    { label: 'Line drawn', checked: line, disabled: line && look.ends === 'none', onSelect: () => run({ line: !line }) },
    { label: 'As drawn by default', icon: icon(RotateCcw), disabled: look.ends == null && look.line == null, onSelect: () => run({ reset: true }) },
  ];
}

/**
 * The entries of a section's submenu in a view (forum topic 565): its heads, its cut line, and back to the default, each one
 * step (view.markDisplay). In a plan its heads are at the line's start and end; in a section or an elevation it crosses, at
 * the bottom and the top of its mark.
 */
export function sectionDisplayEntries(look: MarkLook, plan: boolean, run: (args: Record<string, unknown>) => void): MenuItem[] {
  const ends: [string, string][] = plan
    ? [['start', 'Head at the start'], ['end', 'Head at the end'], ['both', 'Heads at both ends'], ['none', 'No head']]
    : [['start', 'Head at the bottom'], ['end', 'Head at the top'], ['both', 'Heads at both ends'], ['none', 'No head']];
  const cuts: [string, string][] = [['whole', 'Cut line drawn whole'], ['ends', 'Cut line at its ends only'], ['none', 'No cut line']];
  return [
    ...ends.map(([id, label]) => ({ label, checked: look.ends === id, disabled: id === 'none' && look.cut === 'none', onSelect: () => run({ ends: id }) })),
    ...cuts.map(([id, label]) => ({ label, checked: look.cut === id, disabled: id === 'none' && look.ends === 'none', onSelect: () => run({ cut: id }) })),
    { label: 'As drawn by default', icon: icon(RotateCcw), disabled: look.ends == null && look.cut == null, onSelect: () => run({ reset: true }) },
  ];
}

/**
 * A grid axis or a level selected in a view: drawn in part there (forum topic 552, decision 3871), for those
 * selected or every one of the view; levels only in sections and elevations. One undo step each.
 */
export function markDisplayItems(viewId: string, selected: readonly string[]): MenuItem[] {
  const { grids, levels } = selectedMarks(selected);
  const view = useSession.getState().nodes.get(viewId);
  const kind = (view?.props.kind as string | undefined) ?? 'plan';
  const display = (view?.props.markDisplay ?? {}) as { grids?: MarkLook; levels?: MarkLook; sections?: MarkLook; items?: Record<string, MarkLook> };
  const run = (args: Record<string, unknown>) => void execute('view.markDisplay', { viewId, ...args });
  const items: MenuItem[] = [];
  for (const [category, ids] of [['grids', grids], ['levels', kind === 'plan' ? [] : levels]] as [MarkCategory, string[]][]) {
    if (!ids.length) continue;
    const own = ids.length === 1 ? display.items?.[ids[0]] ?? {} : {};
    items.push(
      { label: category === 'grids' ? 'Axis in this view' : 'Level in this view', icon: icon(SlidersHorizontal), onSelect: () => {}, submenu: markDisplayEntries(category, own, (args) => run({ ids, ...args })) },
      { label: category === 'grids' ? 'Every axis in this view' : 'Every level in this view', icon: icon(SlidersHorizontal), onSelect: () => {}, submenu: markDisplayEntries(category, display[category] ?? {}, (args) => run({ category, ...args })) },
    );
  }
  // A section's marker (forum topic 565): its heads and its cut line in this view, for it or every section of the view.
  const sections = selectedSections(selected).filter((id) => id !== viewId);
  if (sections.length) {
    const own = sections.length === 1 ? display.items?.[sections[0]] ?? {} : {};
    const plan = kind === 'plan';
    items.push(
      { label: 'Section marker in this view', icon: icon(SlidersHorizontal), onSelect: () => {}, submenu: sectionDisplayEntries(own, plan, (args) => run({ ids: sections, ...args })) },
      { label: 'Every section marker in this view', icon: icon(SlidersHorizontal), onSelect: () => {}, submenu: sectionDisplayEntries(display.sections ?? {}, plan, (args) => run({ category: 'sections', ...args })) },
    );
  }
  return items;
}
