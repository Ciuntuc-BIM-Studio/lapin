/**
 * A short right-click menu for an element that has a few things of its own to offer (a north arrow: its view turned, true north
 * corrected): those first, and every general entry still there, one step away under More, instead of a list as tall as the screen.
 */

import type { NodeDto } from '../engine/protocol';
import type { MenuItem } from '../shell/ContextMenu';

/** What an element selected alone offers of its own; none: its menu is the general one. */
type Provider = (node: NodeDto) => MenuItem[];
const providers: Provider[] = [];
export function registerOwnMenu(p: Provider): void { if (!providers.includes(p)) providers.push(p); }

/** The own entries on top, then the general ones that open a list, then the others under More. */
export function shortMenu(own: MenuItem[], general: MenuItem[]): MenuItem[] {
  if (!own.length) return general;
  const more = general.filter((i) => !i.submenu);
  return [...own, ...general.filter((i) => i.submenu), ...(more.length ? [{ label: 'More', onSelect: () => {}, submenu: more }] : [])];
}

/** The menu of a selection: short for one element with entries of its own; `whole` for the Quad, which sorts the list itself. */
export function menuFor(ids: readonly string[], nodes: Map<string, NodeDto>, general: MenuItem[], whole: boolean): MenuItem[] {
  const node = ids.length === 1 ? nodes.get(ids[0]!) : undefined;
  const own = node ? providers.flatMap((p) => p(node)) : [];
  return whole ? [...own, ...general] : shortMenu(own, general);
}
