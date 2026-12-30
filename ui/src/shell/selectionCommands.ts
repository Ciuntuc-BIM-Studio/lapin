/**
 * One list of what can be done with the selection (docs/plan-ui-consistency.md, U1): the right-click menu, the Modify tab, the
 * pie menu and the Quad all read it, so they cannot disagree. Each provider answers for one kind of command from the selection's
 * class set, the view in front and the mix (it returns nothing when it does not apply: an inapplicable command is absent, not
 * greyed); a provider belongs to one group of the Modify tab. The providers are registered by `selectionMenu.ts` in the order
 * the right-click menu has always had; the tab sorts them by group. Nothing here searches the model per element: the providers
 * work from the selected ids and their classes, as the menu always did.
 */

import type { MenuItem } from './ContextMenu';

/** The Modify tab's groups, in order. */
export const COMMAND_GROUPS = [
  { id: 'move', label: 'Move and copy' },
  { id: 'shape', label: 'Shape and edit' },
  { id: 'type', label: 'Properties and type' },
  { id: 'arrange', label: 'Arrange and group' },
  { id: 'view', label: 'View and visibility' },
  { id: 'delete', label: 'Delete' },
] as const;

export type CommandGroupId = (typeof COMMAND_GROUPS)[number]['id'];

export interface SelectionProvider {
  /** Stable name (the Quad asks for providers by it). */
  id: string;
  group: CommandGroupId;
  /** The commands that apply to the selection now, none when they do not. */
  items: () => MenuItem[];
  /** In the right-click menu too (default true). Hide, Isolate and Delete are not: the menu has its own ways to them. */
  menu?: boolean;
  /** In the right-click menu its commands are one submenu of this name (Modify), while the Modify tab lists them one by one. */
  submenu?: string;
}

export interface SelectionCommand {
  /** `provider:label`, stable for a command of a provider. */
  id: string;
  group: CommandGroupId;
  provider: string;
  item: MenuItem;
  menu: boolean;
  submenu?: string;
}

const providers: SelectionProvider[] = [];

/** Registers a provider after those already there; a provider registered again under its id replaces the old one in its place. */
export function registerSelectionProvider(p: SelectionProvider): void {
  const i = providers.findIndex((x) => x.id === p.id);
  if (i >= 0) providers[i] = p; else providers.push(p);
}

export function selectionProviders(): readonly SelectionProvider[] { return providers; }

/** Every command that applies to the selection, in the order the providers were registered. A provider that fails offers nothing. */
export function selectionCommandList(only?: readonly string[]): SelectionCommand[] {
  const out: SelectionCommand[] = [];
  for (const p of providers) {
    if (only && !only.includes(p.id)) continue;
    let items: MenuItem[] = [];
    try { items = p.items(); } catch { items = []; }
    for (const item of items) if (!item.heading) out.push({ id: `${p.id}:${item.label}`, group: p.group, provider: p.id, item, menu: p.menu !== false, ...(p.submenu ? { submenu: p.submenu } : {}) });
  }
  return out;
}

/** The commands by group, in the groups' order, the empty groups left out. */
export function groupedCommands(list: readonly SelectionCommand[] = selectionCommandList()): { id: CommandGroupId; label: string; commands: SelectionCommand[] }[] {
  return COMMAND_GROUPS
    .map((g) => ({ id: g.id, label: g.label, commands: list.filter((c) => c.group === g.id) }))
    .filter((g) => g.commands.length > 0);
}

/** What the right-click menu lists: the commands whose provider is in the menu, in registration order. */
export function menuItems(): MenuItem[] {
  const out: MenuItem[] = [];
  const open = new Map<string, MenuItem[]>();
  for (const c of selectionCommandList()) {
    if (!c.menu) continue;
    if (!c.submenu) { out.push(c.item); continue; }
    let sub = open.get(c.provider);
    if (!sub) { sub = []; open.set(c.provider, sub); out.push({ label: c.submenu, submenu: sub, onSelect: () => undefined }); }
    sub.push(c.item);
  }
  return out;
}

/** What the selection is made of: its classes and count, worked out once per selection (never per element in the commands). */
export function classSet(selected: readonly string[], typeOf: (id: string) => string | undefined): { classes: string[]; count: number } {
  const set = new Set<string>();
  for (const id of selected) { const t = typeOf(id); if (t) set.add(t); }
  return { classes: [...set].sort(), count: selected.length };
}
