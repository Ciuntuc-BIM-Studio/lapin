/**
 * Groups (docs/groups.md): an IfcGroup and its members (IfcRelAssignsToGroup). A click on a member picks the
 * group, as SketchUp's and Revit's groups do; a double-click opens it (edit mode, scope.ts), and then its members
 * are picked one by one while the rest of the model is drawn faded and cannot be picked. The engine takes a group
 * id as its members (delete, move, copy, rotate, mirror).
 */

import { create } from 'zustand';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { enterScope, useScope } from './scope';
import { ARRAY, arrayItemOf, arrayMembers } from './arrays';
import { useSelectFilter } from '../app/selectFilter';

export const GROUP = 'IfcGroup';
export const ASSIGNS = 'IfcRelAssignsToGroup';

type Relations = ReadonlyMap<string, RelationDto>;

const cache = new WeakMap<Relations, Map<string, string>>();

/** Each member's group, from the relationships (kept per relationships map). */
function groupIndex(relations: Relations): Map<string, string> {
  let m = cache.get(relations);
  if (m) return m;
  m = new Map();
  for (const r of relations.values()) if (r.class === ASSIGNS) for (const id of r.related) m.set(id, r.relating);
  cache.set(relations, m);
  return m;
}

export const groupOf = (id: string, relations: Relations = useSession.getState().relations): string | undefined => groupIndex(relations).get(id);

const membersCache = new WeakMap<Relations, Map<string, string[]>>();

/**
 * Each group's members, from the relationships (kept per relationships map, as groupIndex): asked for every item a plan draws
 * while one is hovered, a walk over all the relationships each time took the plan half a second a frame on a large model
 * (in-app report #265).
 */
function membersIndex(relations: Relations): Map<string, string[]> {
  let m = membersCache.get(relations);
  if (m) return m;
  m = new Map();
  for (const r of relations.values()) if (r.class === ASSIGNS) { const l = m.get(r.relating); if (l) l.push(...r.related); else m.set(r.relating, [...r.related]); }
  membersCache.set(relations, m);
  return m;
}

export function membersOf(groupId: string, relations: Relations = useSession.getState().relations): string[] {
  return [...(membersIndex(relations).get(groupId) ?? [])];
}

/** The selection level's pick of an id below the top (set by assemblies.ts, which knows the chains of wholes), or undefined: the element. */
let levelPick: ((id: string) => string | undefined) | null = null;
export function setLevelPick(f: (id: string) => string | undefined): void { levelPick = f; }

/** What a module makes a pick of an element select instead (Studio: a part's member picks its placed part), or undefined. */
type PickRedirect = (id: string) => string | undefined;
const redirects: PickRedirect[] = [];
export function addPickRedirect(f: PickRedirect): void { if (!redirects.includes(f)) redirects.push(f); }

/**
 * What a pick of `id` selects: its array (decision 1183) or its group (or what a module redirects it to), unless a group
 * (or another scope) is open. Inside an open array, an item that is a group is picked whole.
 */
export function pickTarget(id: string | null | undefined): string | null {
  if (!id) return null;
  const scope = useScope.getState().scope;
  if (scope) {
    const it = useSession.getState().nodes.get(scope.id)?.type === ARRAY ? arrayItemOf(id) : undefined;
    return it?.array === scope.id ? it.root : id;
  }
  // The Select menu's selection level (forum topic 643): below the top, a member of a group or an array is picked at its level
  // of the chain (assemblies.ts' hook), or itself, without Edit group.
  if (useSelectFilter.getState().level !== 'top') {
    const at = levelPick?.(id);
    if (at) return at;
  } else {
    const g = groupOf(id);
    if (g) return arrayItemOf(g)?.array ?? g;
    const it = arrayItemOf(id);
    if (it) return it.array;
  }
  for (const f of redirects) { const to = f(id); if (to) return to; }
  return id;
}

/** Several picks (a box, a lasso): each as its group, once. */
export const pickTargets = (ids: readonly string[]): string[] => [...new Set(ids.map(pickTarget).filter((x): x is string => !!x))];

/**
 * What a module draws highlighted with what is selected (a task of the work schedule: its elements), by id: null when it
 * adds nothing for that id. Registered from the modules' `expandSelection`; `useExpansion`'s version moves when what they
 * would answer changes (the schedule read again), so the views draw it again.
 */
type Expander = (id: string, node: NodeDto | undefined) => readonly string[] | null;
const expanders: Expander[] = [];
export const useExpansion = create<{ version: number }>(() => ({ version: 0 }));
export function addSelectionExpander(f: Expander): void { if (!expanders.includes(f)) expanders.push(f); }
export function expansionChanged(): void { useExpansion.setState((s) => ({ version: s.version + 1 })); }

/** What a selection draws highlighted: its elements, every member of a group in it, and what the modules add (a task's elements). */
export function shownSelection(selected: readonly string[], nodes: ReadonlyMap<string, NodeDto> = useSession.getState().nodes, relations: Relations = useSession.getState().relations): Set<string> {
  const out = new Set(selected);
  for (const id of selected) {
    const node = nodes.get(id);
    if (node?.type === GROUP) for (const m of membersOf(id, relations)) out.add(m);
    // An array selected as one: every item, a group's members with it (decision 1183).
    if (node?.type === ARRAY) for (const m of arrayMembers(id, nodes, relations)) out.add(m);
    for (const f of expanders) for (const m of f(id, node) ?? []) out.add(m);
  }
  return out;
}

/**
 * A kind of group a module owns (a shell's: what it built, decision 3811): a double-click opens the module's own edit mode
 * (`open`) instead of the group's, its properties offer that as `openLabel`, Ungroup asks `ungroupConfirm` first and is called
 * `ungroupLabel`, and it takes no IFC class (`classless`). `remove`: what the module offers beside them, in the right-click menu
 * and the group's properties (a shell deleted, what it built kept: decision 3811).
 */
export interface GroupKind {
  is: (node: NodeDto) => boolean;
  open: (node: NodeDto) => void;
  openLabel: string;
  openTitle?: string;
  ungroupLabel?: string;
  ungroupConfirm?: string;
  classless?: boolean;
  remove?: { label: string; title?: string; run: (node: NodeDto) => void | Promise<void> };
}
const kinds: GroupKind[] = [];
export function addGroupKind(k: GroupKind): void { if (!kinds.includes(k)) kinds.push(k); }

/** The kind a group is of (a module's), when it is one. */
export function groupKindOf(node: NodeDto | null | undefined): GroupKind | undefined {
  return node?.type === GROUP ? kinds.find((k) => k.is(node)) : undefined;
}

/** The group opened for editing: its members picked one by one, the rest faded. */
export function openGroup(groupId: string): void {
  const node = useSession.getState().nodes.get(groupId);
  if (node?.type !== GROUP) return;
  enterScope({ id: groupId, label: node.name, kind: 'Group', includes: (n) => groupOf(n.id) === groupId });
}

/** A double-click on `id`: its group opened (a module's kind in its own edit mode), when it is in one and nothing is open. */
export function openGroupOf(id: string | null | undefined): boolean {
  if (!id || useScope.getState().scope) return false;
  const nodes = useSession.getState().nodes;
  const g = nodes.get(id)?.type === GROUP ? id : groupOf(id);
  if (!g) return false;
  const node = nodes.get(g);
  const kind = groupKindOf(node);
  if (kind && node) kind.open(node);
  else openGroup(g);
  return true;
}
