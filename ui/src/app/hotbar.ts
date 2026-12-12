/**
 * The quick tools the user chooses (decision 259; the rail since decision 2430): slots, each a
 * tool's id or empty, one set per workspace (an architect's walls and doors,
 * an engineer's columns and beams). A workspace no one has set takes the
 * modules' own quick tools in their order. A tool stands in one slot only:
 * put in another, it leaves the first. Set by dragging a ribbon tool onto a
 * slot, by dragging one slot onto another (they swap), from a slot's menu,
 * or in View → Quick tools…; kept per user in the browser's storage.
 *
 * A slot may hold the tool with one of its types (decision 260): „Wall ·
 * Brick 285”. The type is kept by its name, since the slots are the user's
 * and the types the project's: pressed, the slot makes the project's type of
 * that name the tool's current one; a project without it leaves the tool's.
 */

import { create } from 'zustand';

/** The slots the number keys 1–9 reach; the rail may hold more (they have no key). */
export const SLOTS = 9;
/** The most slots a rail keeps. */
export const MAX_SLOTS = 40;
/** The right rail's own list, kept beside the workspaces' (it is the same for every workspace). */
export const RIGHT_RAIL = '@right';

/** What a ribbon tool carries when dragged onto a quick slot, and what a slot carries onto another. */
export const TOOL_DRAG = 'application/x-lapin-tool';
export const SLOT_DRAG = 'application/x-lapin-slot';

/** The slots, at least nine: a tool's id (with `|` and a type's name after it), or null for an empty one. */
export type Slots = (string | null)[];

/** The slots as kept: per workspace, only those the user set. */
export type Hotbars = Record<string, Slots>;

/** A slot's tool and the name of its type, if it has one. */
export function parseSlot(slot: string | null): { tool: string; type: string | null } | null {
  if (!slot) return null;
  const at = slot.indexOf('|');
  return at < 0 ? { tool: slot, type: null } : { tool: slot.slice(0, at), type: slot.slice(at + 1) || null };
}

/** A slot holding a tool, with a type's name or without. */
export const slotOf = (tool: string, type?: string | null): string => (type ? `${tool}|${type}` : tool);

/** Curated 1–9 quick-tool defaults per discipline workspace (docs/plan-ux-game-like.md, P1). */
export const WORKSPACE_HOTBAR: Record<string, readonly string[]> = {
  architecture: ['architecture.wall', 'architecture.door', 'architecture.window', 'architecture.slab', 'architecture.stair', 'architecture.roof', 'drafting.dimension', 'view.section', 'measure'],
  structure: ['drafting.grid', 'structure.column', 'structure.beam', 'architecture.wall', 'architecture.slab', 'structure.pad', 'structure.strip', 'view.section', 'measure'],
  mep: ['mep.run', 'mep.edit', 'mep.node.radiator', 'mep.node.valve', 'mep.node.basin', 'mep.node.outlet', 'mep.node.diffuser', 'view.section', 'measure'],
  site: ['civil.flatTerrain', 'civil.terrainOutline', 'civil.terrain', 'civil.spot', 'civil.parcel', 'civil.subregion', 'civil.slopeTag', 'view.section', 'measure'],
  drafting: ['cad.line', 'cad.pline', 'cad.rect', 'cad.circle', 'cad.offset', 'cad.trim', 'cad.hatch', 'drafting.dimension', 'measure'],
};

/** Default tool list for a workspace: curated discipline tools that exist in this edition, topped up from `fallback`. */
export function defaultHotbarFor(workspace: string, fallback: readonly string[], known: (id: string) => boolean): string[] {
  const curated = WORKSPACE_HOTBAR[workspace];
  if (!curated) return [...fallback];
  const out = curated.filter(known);
  for (const id of fallback) {
    if (out.length >= SLOTS) break;
    if (known(id) && !out.includes(id)) out.push(id);
  }
  return out;
}

/** The modules' quick tools laid in the slots: the first nine always there (empty if the edition has fewer), the rest as many as it has. */
export function defaultSlots(defaults: readonly (string | null)[]): Slots {
  return Array.from({ length: Math.min(MAX_SLOTS, Math.max(SLOTS, defaults.length)) }, (_, i) => defaults[i] ?? null);
}

/** Tools the left rail lists by default after the quick tools, from slot 10 on so the first nine and their keys stay (decision 2480): the Python editor and the graphs, then the annotation Text and the Table (forum topic 257: tables as one click; a rail the user saved keeps its tools, and Reset quick tools brings these back). */
export const TRAILING_DEFAULTS: readonly string[] = ['scripting.panel', 'graphs.panel', 'drafting.text', 'drafting.table'];

/** `defaults` with the trailing tools the edition has added, never inside the first nine slots (empty ones fill them) and never twice. */
export function withTrailing(defaults: readonly string[], known: (id: string) => boolean): (string | null)[] {
  const add = TRAILING_DEFAULTS.filter((id) => known(id) && !defaults.includes(id));
  if (!add.length) return [...defaults];
  const out: (string | null)[] = [...defaults];
  while (out.length < SLOTS) out.push(null);
  return [...out, ...add];
}

/** A workspace's slots: the user's, a tool this edition lacks left empty; else the modules' own. */
export function slotsOf(hotbars: Hotbars, workspace: string, defaults: readonly (string | null)[], known: (id: string) => boolean): Slots {
  const own = hotbars[workspace];
  if (!own) return defaultSlots(defaults);
  return Array.from({ length: Math.min(MAX_SLOTS, Math.max(SLOTS, own.length)) }, (_, i) => { const slot = own[i] ?? null; return slot && known(parseSlot(slot)!.tool) ? slot : null; });
}

/** A tool put in slot `i` (null empties it); the tool (with the same type) leaves any other slot it stood in. */
export function withSlot(slots: Slots, i: number, id: string | null): Slots {
  if (i < 0 || i >= MAX_SLOTS) return slots;
  const out = slots.map((s) => (id && s === id ? null : s));
  while (out.length <= i) out.push(null);
  out[i] = id;
  return out;
}

/** Slot `i`'s tool given a type by its name, or none (null). */
export function withSlotType(slots: Slots, i: number, type: string | null): Slots {
  const s = parseSlot(slots[i] ?? null);
  return s ? withSlot(slots, i, slotOf(s.tool, type)) : slots;
}

/** Two slots swapped. */
export function withSwap(slots: Slots, i: number, j: number): Slots {
  if (i === j || i < 0 || j < 0 || i >= MAX_SLOTS || j >= MAX_SLOTS) return slots;
  const out = [...slots];
  while (out.length <= Math.max(i, j)) out.push(null);
  [out[i], out[j]] = [out[j], out[i]];
  return out;
}

/** How many slots the rail lists: up to the last one holding a tool, and one empty after it to drop a tool on. */
export const reach = (slots: Slots): number => slots.reduce((n, s, i) => (s ? i + 1 : n), 0);

/** How many slots the number keys reach: the first nine, up to the last holding a tool. */
export const keyReach = (slots: Slots): number => Math.min(SLOTS, reach(slots));

/** Room for tools in a rail `height` px tall, whose buttons are `slot` px with `gap` between, and `reserved` px for its own buttons: how many fit (at least 1). */
export function fitCount(height: number, slot: number, gap: number, reserved: number): number {
  return Math.max(1, Math.floor((height - reserved + gap) / (slot + gap)));
}

/** Slots to show in `room` places: all when they fit; else the first ones, one place left for the More button. */
export function railShown(count: number, room: number): { shown: number; more: boolean } {
  return count <= room ? { shown: count, more: false } : { shown: Math.max(1, room - 1), more: true };
}

/**
 * The right rail's own tools: core's whole shared Modify group (it left the ribbon tabs but Architecture, decision 2450) and Drafting's
 * Scale. The most used are single buttons; the rest sit in three dropdowns (Transform, Edit, Element: modules/core), the solid operations
 * in their own, so the group fits a window's height. Used when the user set none, and only those the edition has; the user can put any
 * tool, a dropdown's included, in any slot, or empty one (Quick tools…).
 */
export const RIGHT_RAIL_DEFAULTS: readonly string[] = [
  'modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'cad.scale', 'modify.align', 'modify.trimExtend', 'modify.delete',
  'modify.railTransform', 'modify.railEdit', 'modify.railElement', 'modify.solidOps',
];

/** What was kept, anything unreadable left out. */
export function readHotbars(stored: unknown): Hotbars {
  const out: Hotbars = {};
  if (!stored || typeof stored !== 'object') return out;
  for (const [ws, v] of Object.entries(stored as Record<string, unknown>)) {
    if (!Array.isArray(v)) continue;
    out[ws] = Array.from({ length: Math.min(MAX_SLOTS, Math.max(SLOTS, v.length)) }, (_, i) => (typeof v[i] === 'string' ? v[i] as string : null));
  }
  return out;
}

const KEY = 'lapin.hotbar';

function readStored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useHotbars = create<Hotbars>(() => readHotbars(readStored()));

/** One workspace's slots set (null: back to the modules' own). */
export function setSlots(workspace: string, slots: Slots | null): void {
  const next = { ...useHotbars.getState() };
  if (slots) next[workspace] = slots; else delete next[workspace];
  useHotbars.setState(next, true);
  try { localStorage.setItem(KEY, JSON.stringify(next)); } catch { /* kept for this session */ }
}

/**
 * A rail's groups fold in place (decision 2460): a group (a pulldown with a list, not a split button) put in a rail is a header
 * that opens its tools right below it. Open or closed is kept per rail and group; a group never touched takes the default below,
 * and a list saved before this simply has no state (so the defaults apply).
 */
export const RAIL_FOLD_DEFAULT_OPEN: readonly string[] = ['right:modify.railTransform', 'right:modify.railEdit'];

/** The key one group's fold state is kept under. */
export const foldKey = (side: 'left' | 'right', group: string): string => `${side}:${group}`;

/** Whether a group stands open: the kept state, else the default. */
export const foldOpen = (state: Record<string, boolean>, side: 'left' | 'right', group: string): boolean => {
  const k = foldKey(side, group);
  return typeof state[k] === 'boolean' ? state[k] : RAIL_FOLD_DEFAULT_OPEN.includes(k);
};

/** What was kept, anything unreadable left out. */
export function readFold(stored: unknown): Record<string, boolean> {
  const out: Record<string, boolean> = {};
  if (!stored || typeof stored !== 'object' || Array.isArray(stored)) return out;
  for (const [k, v] of Object.entries(stored as Record<string, unknown>)) if (typeof v === 'boolean') out[k] = v;
  return out;
}

const FOLD_KEY = 'lapin.railFold';

function readFoldStored(): unknown {
  try { const raw = localStorage.getItem(FOLD_KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

export const useRailFold = create<Record<string, boolean>>(() => readFold(readFoldStored()));

/** Set the fold state of several groups at once (kept in the browser's storage). */
export function setFold(changes: Record<string, boolean>): void {
  const next = { ...useRailFold.getState(), ...changes };
  useRailFold.setState(next, true);
  try { localStorage.setItem(FOLD_KEY, JSON.stringify(next)); } catch { /* kept for this session */ }
}

/**
 * The rail's slots laid out in `room` places (rows). `sizes[i]` is slot i's rows: 1, or 1 + its tools for an open group.
 * All of them when they fit; else one place is kept for the More button and slots are taken in order while they fit whole.
 * An open group that does not fit whole is shown folded (its header only, `folded` set) if its header fits, and the list ends there;
 * a header is never shown without its tools unless folded, and a tool never splits from its header.
 */
export function railFit(sizes: readonly number[], room: number): { shown: number; more: boolean; folded: boolean } {
  const total = sizes.reduce((a, b) => a + b, 0);
  if (total <= room) return { shown: sizes.length, more: false, folded: false };
  let left = Math.max(1, room - 1);
  let shown = 0;
  for (const n of sizes) {
    if (n <= left) { shown++; left -= n; continue; }
    if (n > 1 && left >= 1) return { shown: shown + 1, more: true, folded: true };
    break;
  }
  return { shown: Math.max(1, shown), more: true, folded: false };
}
