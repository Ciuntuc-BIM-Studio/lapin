/**
 * The Modify tab (docs/plan-ui-consistency.md, U2; forum topic 661): a contextual ribbon tab that stands after the others while
 * something is selected and goes when the selection is empty. It holds every command of the one command list
 * (selectionCommands.ts) that applies to the selection, in groups. It is added, never switched to (Preferences → Interface:
 * "Go to Modify when I select" does it for those who want the toolbar to become the context), and a command that does not apply is
 * absent. The tab's groups are worked out only while it is the current tab (the command list is a function of the selection's
 * classes and the view, not kept anywhere).
 */

import { Archive, Copy, Eye, EyeOff, FlipHorizontal2, Info, Maximize, Move, PenLine, Pin, PinOff, RotateCw, Tags, Trash2, Wrench } from 'lucide-react';
import type { Icon } from '../icons';
import type { RibbonGroupDef, RibbonTabDef, ToolDef } from '../platform/module';
import { notify, useUi } from '../app/store';
import { useSession } from '../engine/session';
import { usePrefs } from '../app/prefs';
import { useScope } from '../platform/scope';
import './selectionMenu'; // registers the selection's providers
import { COMMAND_GROUPS, groupedCommands, selectionCommandList, type CommandGroupId, type SelectionCommand } from './selectionCommands';
import type { MenuItem } from './ContextMenu';

export const MODIFY_TAB_ID = 'modify.selection';

const GROUP_ICON: Record<CommandGroupId, Icon> = { move: Move, shape: PenLine, type: Tags, arrange: Archive, view: Eye, delete: Trash2 };
const LABEL_ICON: Record<string, Icon> = {
  Move: Move, Copy: Copy, Rotate: RotateCw, Mirror: FlipHorizontal2, Hide: EyeOff, Isolate: Eye, 'Zoom selection': Maximize, Delete: Trash2, Pin, Unpin: PinOff,
};

const toolOf = (id: string, item: MenuItem, fallback: Icon): ToolDef => {
  const sub = item.submenu?.filter((x) => !x.heading);
  const icon = LABEL_ICON[item.label] ?? fallback;
  const base: ToolDef = { id, label: item.label, icon, ...(item.disabled ? { enabled: () => false } : {}), ...(item.shortcut ? { shortcut: item.shortcut } : {}) };
  if (sub?.length) return { ...base, items: sub.map((x, i) => toolOf(`${id}.${i}`, x, icon)), run: () => sub[0].onSelect() };
  return { ...base, run: () => item.onSelect() };
};

/** The tab's groups for a list of commands, the empty ones left out. */
export function modifyGroups(list: readonly SelectionCommand[]): RibbonGroupDef[] {
  // Delete is one of the Modify tools and a group of its own: it stands once, in its own group.
  const own = new Set(list.filter((c) => c.group === 'delete').map((c) => c.item.label));
  return groupedCommands(list.filter((c) => c.group === 'delete' || !own.has(c.item.label))).map((g) => ({
    label: g.label,
    tools: g.commands.map((c) => toolOf(`modify.tab.${c.id}`, c.item, GROUP_ICON[g.id])),
  }));
}

/** A note group when some of the selection cannot be edited: why the editing commands are missing (they are absent, not greyed). */
function notes(): RibbonGroupDef[] {
  const { selected } = useUi.getState();
  const nodes = useSession.getState().nodes;
  if (selected.every((id) => !nodes.has(id) || nodes.get(id)?.editable)) return [];
  const why = 'Part of what is selected cannot be edited (a link, a reference or a locked element), so the commands that change it are not offered.';
  return [{ label: 'Not offered', tools: [{ id: 'modify.tab.why', label: 'Why fewer commands?', icon: Info, tooltip: why, run: () => notify(why) }] }];
}

/** Whether the tab is there now: something selected, the Modify tab not turned off, and not inside an edit scope with a tab of its own. */
export function modifyTabShown(selectedCount: number, on: boolean, scopeTab: boolean): boolean {
  return on && selectedCount > 0 && !scopeTab;
}

/** The tab as the ribbon knows it; its groups are filled only when `current` (the command list is asked for then). */
export function modifyTab(current: boolean): RibbonTabDef {
  const groups = current ? [...modifyGroups(selectionCommandList()), ...notes()] : [];
  return { id: MODIFY_TAB_ID, label: 'Modify', order: 9_000, contextual: true, icon: Wrench, groups };
}

/** The hook the ribbon reads: the tab or nothing. */
export function useModifyTab(current: string | null | undefined): RibbonTabDef | null {
  const selected = useUi((s) => s.selected.length);
  const on = usePrefs((p) => p.modifyTab);
  const scoped = useScope((s) => !!s.scope?.tab);
  // Asked again when the view or the selection changes (the groups depend on the view in front).
  useUi((s) => s.view);
  useUi((s) => s.selection);
  return modifyTabShown(selected, on, scoped) ? modifyTab(current === MODIFY_TAB_ID) : null;
}

export { COMMAND_GROUPS };
