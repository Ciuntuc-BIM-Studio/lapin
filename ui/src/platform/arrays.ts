/**
 * Arrays as parametric groups (decision 1183, docs/plan-array-groups.md): a `LapinArray` beside its items (the original
 * first, then each copy). Outside its edit mode a click on any item picks the array, one unit drawn with all its items, as
 * a group's member picks its group (groups.ts' pickTarget); the engine takes the array's id as its items (move, copy,
 * rotate, mirror, delete). A double-click opens it (an edit scope, scope.ts): its items are picked one by one, the rest
 * faded; a command that edits only the source is sent as `array.editSource`, so its new place and shape reach every copy
 * without an override; a copy edited on its own keeps the change (an override), said in the status bar.
 */

import type { ComponentType } from 'react';
import type { NodeDto, RelationDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { notify, select } from '../app/store';
import { enterScope, useScope } from './scope';
import { GROUP, membersOf } from './groups';

export const ARRAY = 'LapinArray';

export interface ArrayItem { ids: string[]; at?: number[]; cell?: number[]; overrides?: string[] }

type Nodes = ReadonlyMap<string, NodeDto>;
type Relations = ReadonlyMap<string, RelationDto>;

export const itemsOf = (n: NodeDto | undefined): ArrayItem[] => (n && Array.isArray(n.props.items) ? (n.props.items as unknown as ArrayItem[]) : []);

const cache = new WeakMap<Nodes, { relations: Relations; index: Map<string, { array: string; index: number; root: string }> }>();

/** Each item's ids and its groups' members: the array, the item's place in it and the item's own id (a group's for its members). */
function arrayIndex(nodes: Nodes, relations: Relations) {
  const had = cache.get(nodes);
  if (had && had.relations === relations) return had.index;
  const index = new Map<string, { array: string; index: number; root: string }>();
  for (const n of nodes.values()) {
    if (n.type !== ARRAY) continue;
    itemsOf(n).forEach((item, i) => {
      for (const id of item.ids ?? []) {
        index.set(id, { array: n.id, index: i, root: id });
        if (nodes.get(id)?.type === GROUP) for (const m of membersOf(id, relations)) index.set(m, { array: n.id, index: i, root: id });
      }
    });
  }
  cache.set(nodes, { relations, index });
  return index;
}

/** The array an element is in (an item, or a member of an item's group), which item (0: the source) and the item's own id. */
export function arrayItemOf(id: string, nodes: Nodes = useSession.getState().nodes, relations: Relations = useSession.getState().relations) {
  return arrayIndex(nodes, relations).get(id);
}

/** Everything an array is: its items and their groups' members. */
export function arrayMembers(arrayId: string, nodes: Nodes = useSession.getState().nodes, relations: Relations = useSession.getState().relations): string[] {
  const out: string[] = [];
  for (const item of itemsOf(nodes.get(arrayId))) for (const id of item.ids ?? []) {
    out.push(id);
    if (nodes.get(id)?.type === GROUP) out.push(...membersOf(id, relations));
  }
  return out;
}

/** The array whose edit mode is open, or null. */
export function openArrayId(): string | null {
  const s = useScope.getState().scope;
  return s && useSession.getState().nodes.get(s.id)?.type === ARRAY ? s.id : null;
}

/** What a module adds to the array's edit bar (the breadcrumb's item), set by the core module. */
export const arrayScopeParts: { bar?: ComponentType } = {};

let watching: (() => void) | null = null;

/** The array's edit mode: its items picked one by one, the rest faded and out of reach; `pick` selected in it. */
export function openArray(arrayId: string, pick?: string | null): void {
  const node = useSession.getState().nodes.get(arrayId);
  if (node?.type !== ARRAY) return;
  enterScope({
    id: arrayId, label: node.name, kind: 'Array', bar: arrayScopeParts.bar,
    includes: (n) => n.id === arrayId || arrayItemOf(n.id)?.array === arrayId,
  });
  if (pick) select(pick);
  watchOverrides(arrayId);
}

/** A double-click on an element of an array (or the array itself): its edit mode opened, the item clicked selected. */
export function openArrayOf(id: string | null | undefined): boolean {
  if (!id || useScope.getState().scope) return false;
  const nodes = useSession.getState().nodes;
  if (nodes.get(id)?.type === ARRAY) { openArray(id); return true; }
  const it = arrayItemOf(id);
  if (!it) return false;
  openArray(it.array, it.root);
  return true;
}

/**
 * While the array is open, a copy that comes to differ from it is said in the status bar (open question 3 of the plan):
 * "Item 5 now differs from the array". Read from the array's items' overrides as the engine keeps them.
 */
function watchOverrides(arrayId: string): void {
  watching?.();
  const counts = () => itemsOf(useSession.getState().nodes.get(arrayId)).map((i) => i.overrides?.length ?? 0);
  let before = counts();
  const offNodes = useSession.subscribe((s, prev) => {
    if (s.nodes === prev.nodes) return;
    const now = counts();
    const grew = now.findIndex((c, i) => i > 0 && c > (before[i] ?? 0));
    before = now;
    if (grew > 0) notify(`Item ${grew + 1} now differs from the array`);
  });
  const offScope = useScope.subscribe((s) => { if (s.scope?.id !== arrayId) stop(); });
  const stop = () => { offNodes(); offScope(); if (watching === stop) watching = null; };
  watching = stop;
}

/** The ids a command names as what it edits (`id`, `ids`; a batch's steps' together); null when one of them names none. */
function targetsOf(command: string, args: Record<string, unknown>): string[] | null {
  if (command === 'edit.batch') {
    const steps = Array.isArray(args.steps) ? (args.steps as { command?: string; args?: Record<string, unknown> }[]) : [];
    const all: string[] = [];
    for (const s of steps) {
      const t = s.command ? targetsOf(s.command, s.args ?? {}) : null;
      if (!t) return null;
      all.push(...t);
    }
    return all.length ? all : null;
  }
  const out: string[] = [];
  if (typeof args.id === 'string') out.push(args.id);
  if (Array.isArray(args.ids)) for (const x of args.ids) if (typeof x === 'string') out.push(x);
  return out.length ? out : null;
}

/** Commands never sent as an edit of the source: the array's own, a new array, a deletion (the next item becomes the source). */
const NOT_SOURCE_EDITS = /^(array\.|element\.array$|element\.delete$|element\.rename$)/;

/**
 * A command sent while an array is open that edits only its source (decision 1183, stage 2): sent as `array.editSource`, so
 * what it changes of the source's place and shape reaches every copy without an override of its own; null for any other.
 */
export function sourceEdit(command: string, args: Record<string, unknown>): { command: string; args: Record<string, unknown> } | null {
  const arrayId = openArrayId();
  if (!arrayId || NOT_SOURCE_EDITS.test(command)) return null;
  const st = useSession.getState();
  const source = itemsOf(st.nodes.get(arrayId))[0];
  if (!source?.ids?.length) return null;
  const mine = new Set<string>();
  for (const id of source.ids) { mine.add(id); if (st.nodes.get(id)?.type === GROUP) for (const m of membersOf(id, st.relations)) mine.add(m); }
  const targets = targetsOf(command, args);
  if (!targets || !targets.every((t) => mine.has(t))) return null;
  return { command: 'array.editSource', args: { id: arrayId, command, args } };
}
