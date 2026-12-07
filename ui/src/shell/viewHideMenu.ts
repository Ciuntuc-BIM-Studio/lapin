/**
 * What a right-click on a plan, a section or an elevation offers to hide and find things (forum topic 73): Hide in view
 * (kept), Hide and Isolate for now (HH, HI), Reset temporary hide/isolate (HR), Reveal hidden and, with it, Unhide in view;
 * and Quick select… (the dialog choosing elements by class, type, storey, material or a property). Its own entries, put
 * after the selection's, so the menu's other providers stay as they are. A section's marker selected: shown only in this view,
 * hidden in every view, or back in every view, kept on the section (in-app report 244, decision 1571).
 */

import { Eye, EyeOff, Focus, Hash, ListFilter, Paintbrush, RotateCcw, ScanEye } from 'lucide-react';
import { createElement } from 'react';
import { useUi } from '../app/store';
import { execute, useSession } from '../engine/session';
import { hiddenInView, hideInView, hideTemporarily, isolateTemporarily, resetTemporarily, tempOf, toggleReveal, unhideInView } from '../viewport/viewTemporary';
import type { MenuItem } from './ContextMenu';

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
  }
  if (t.hidden.length || t.isolated) items.push({ label: 'Reset temporary hide/isolate', icon: icon(RotateCcw), shortcut: 'HR', onSelect: () => resetTemporarily(viewId) });
  const kept = hiddenInView(viewId);
  if (kept.length || t.reveal) items.push({ label: 'Reveal hidden', icon: icon(ScanEye), checked: t.reveal, onSelect: () => toggleReveal(viewId) });
  if (t.reveal && selected.some((id) => kept.includes(id))) items.push({ label: 'Unhide in view', icon: icon(Eye), onSelect: () => void unhideInView(viewId) });
  items.push({ label: 'Quick select…', icon: icon(ListFilter), onSelect: () => useUi.setState({ dialog: 'quickSelect' }) });
  items.push({ label: 'Find by GlobalId…', icon: icon(Hash), onSelect: () => useUi.setState({ dialog: 'findById' }) });
  return items;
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
