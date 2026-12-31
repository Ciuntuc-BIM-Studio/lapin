/** The modules of the product this build was made for (`virtual:lapin-modules`, from products/<id>.json). */

import { create } from 'zustand';
import builtIn, { product } from 'virtual:lapin-modules';
import type { ComponentType } from 'react';
import type { PlacementRequest, Vec2, Gizmo3DOps, Grip, Grip3D, GripView, LapinModule, ModuleViewDef, Overlay3DProps, PlaceSourceDef, PlanOverlayProps, DrawingOverlayProps, RefLine, RibbonTabDef, ToolDef } from './module';
import type { NodeDto } from '../engine/protocol';
import type { AssistantToolSet } from '../assistant/contract';
import type { PropertyLayoutDef } from './module';
import { mergeRegistries, registryOf, type PropertyRegistry } from '../shell/props/descriptors';
import shellProperties from '../shell/props/properties.json';
import { addModuleViews, toggleTool, useUi } from '../app/store';
import { mergeTabs } from './ribbon';
import { cancel, useCad } from '../viewport/cad/session';
import { defaultHotbarFor, withTrailing, parseSlot, RIGHT_RAIL, RIGHT_RAIL_DEFAULTS, setSlots, slotsOf, useHotbars, withSlot, withSlotType, withSwap, type Slots } from '../app/hotbar';
import { useSession } from '../engine/session';
import { typeOf } from '../engine/model';
import { useInterface } from '../app/interface';
import { usePrefs } from '../app/prefs';
import { recordToolUse, setSuggestContext } from '../app/toolSuggest';
import { addSelectionExpander } from './groups';
import { snapGrip } from '../viewport/grips';
import { askPlacement as ask } from './placement';
import { replacementsOf, replacesAny, through, withReplacedTools, type Replacement } from './replaces';
import { withDisciplines } from './discipline';
import { extraTools } from './extraTools';
import { extensionModules } from './extensions/plugins';
import { setBuiltInModules } from './builtInModules';
import { follow, onToolDefault, TYPE_PREFIX } from '../app/toolDefaults';

/**
 * The product's modules, then the extensions' (their interface plug-ins, loaded before this file is evaluated: main.tsx,
 * platform/extensions/host.ts; docs/plan-extension-modules.md §3.1). None in the browser edition.
 */
/**
 * Bumped by a module when what its property sections' `shows` read has changed outside the model (a scan check's figures), so
 * the properties panel asks them again.
 */
export const usePropertySectionsVersion = create<{ v: number }>(() => ({ v: 0 }));
export const refreshPropertySections = (): void => usePropertySectionsVersion.setState((s) => ({ v: s.v + 1 }));

setBuiltInModules(builtIn);
const loaded: readonly LapinModule[] = [...builtIn, ...extensionModules()];

/** The product's modules, with the tools some of them replace in place (docs/overrides.md); as loaded when none does. */
export const modules: readonly LapinModule[] = withDisciplines(withReplacedTools(loaded));
export const productInfo = product;
/** What the modules replace of each other's and the shell's (Help → About lists it): none in this repository's editions. */
export const replacements: readonly Replacement[] = replacementsOf(loaded);
for (const m of modules) if (m.expandSelection) addSelectionExpander(m.expandSelection);
addModuleViews([...modules.flatMap((m) => Object.keys(m.views ?? {})), ...replacements.filter((r) => r.kind === 'view').map((r) => r.id)]);

/** A replaced dialog or view, made once (a component made anew on every render would be mounted anew). */
const resolved = new Map<string, unknown>();
function replacedOnce<T>(kind: 'dialogs' | 'views', id: string, original: () => T): T {
  if (!replacesAny(loaded, kind, id)) return original();
  const key = `${kind}:${id}`;
  if (!resolved.has(key)) resolved.set(key, through(loaded, kind, id, original()));
  return resolved.get(key) as T;
}
/** What the modules show over the active model view (the planning module's card to drag the selection onto a task). */
export const overlays = (): ComponentType[] => modules.flatMap((m) => m.overlays ?? []);

/** What the modules draw over the 3D view's canvas, projected by its camera. */
export const overlays3d = (): ComponentType<Overlay3DProps>[] => modules.flatMap((m) => m.overlays3d ?? []);

/** The module that turns the elements about any axis and scales them in 3D (the gizmo), when one owns every one of them. */
export const gizmoOpsFor = (nodes: readonly NodeDto[]): Gizmo3DOps | null =>
  nodes.length ? modules.map((m) => m.gizmo3d).find((g): g is Gizmo3DOps => !!g && nodes.every((n) => g.owns(n))) ?? null : null;

/** What the modules draw inside the plan's SVG, in the plan's own coordinates. */
export const planOverlays = (): ComponentType<PlanOverlayProps>[] => modules.flatMap((m) => m.planOverlays ?? []);
export const drawingOverlays = (): ComponentType<DrawingOverlayProps>[] => modules.flatMap((m) => m.drawingOverlays ?? []);
/** The grip's drop point as the modules' `gripSnap`s keep it (the point itself when none answers). */
export const gripSnapped = (grip: Grip, to: Vec2, free: boolean): Vec2 => {
  const node = grip.owner ? useSession.getState().nodes.get(grip.owner) : undefined;
  return node ? snapGrip(modules.map((m) => m.gripSnap), node, grip, to, free) : to;
};

/** Asks the modules' `placementCheck`s whether a door or window fits there; the answer comes to `usePlacement` (platform/placement.ts). */
export const askPlacement = (req: PlacementRequest): void => ask(req, modules.flatMap((m) => (m.placementCheck ? [m.placementCheck] : [])));

export const ribbonTabs = (): RibbonTabDef[] => mergeTabs(modules, product.tabs ?? undefined);
/** The modules' own quick tools, in their order: a workspace's slots until the user sets them. */
export const defaultHotbar = (): ToolDef[] => modules.flatMap((m) => m.hotbar ?? []);
/** The panel of a part selected on its own (`owner#tag`) for its owner's class, from the first module that has one. */
export const subSelectionPanel = (ifcClass: string) => modules.map((m) => m.subSelectionPanels?.[ifcClass]).find((x) => !!x) ?? null;
/** The tag a 3D click on a part of an element selects on its own (null: the element), from the first module that answers. */
export function subSelectionTag(node: NodeDto, partKey: string): string | null {
  for (const m of modules) { const tag = m.subSelectionPick?.[node.type]?.(node, partKey); if (tag) return tag; }
  return null;
}
/** What every property is (forum topic 571): the shell's registry, then the modules', a name kept from the first that has it. */
export const propertyRegistry = (): PropertyRegistry => mergeRegistries(registryOf(shellProperties), ...modules.map((m) => m.propertyRegistry));
/** The layout a module gives this class's Properties panel, from the first that has one; null: the panel it always had. */
export const propertyLayoutOf = (ifcClass: string): PropertyLayoutDef | null => modules.flatMap((m) => m.propertyLayouts ?? []).find((l) => l.classes.includes(ifcClass)) ?? null;
export const propertySections = (ifcClass: string) => modules.flatMap((m) => m.propertySections ?? []).filter((s) => s.classes.includes(ifcClass) || s.classes.includes('*'));
/** The modules' status bar items, in the modules' order. */
export const statusItems = (): ComponentType[] => modules.flatMap((m) => m.statusItems ?? []);
/** The project browser's groups the modules add. */
export const browserSections = (): ComponentType[] => modules.flatMap((m) => m.browserSections ?? []);
/** The tools the modules give the model assistant now (module.ts `assistant`): those with something to work on. */
export const assistantToolSets = (): AssistantToolSet[] => modules.flatMap((m) => { const set = m.assistant?.(); return set ? [set] : []; });
export const backgrounds = (): ComponentType[] => modules.map((m) => m.background).filter((b): b is ComponentType => Boolean(b));
/** The dialog the store's `dialog` names: a module's, else the shell's (`shell`), as a module may replace it; null when none. */
export const dialog = (id: string, shell?: Record<string, ComponentType>): ComponentType | null =>
  replacedOnce<ComponentType | null>('dialogs', id, () => modules.map((m) => m.dialogs?.[id]).find(Boolean) ?? shell?.[id] ?? null);
/** A kind of view a module adds (the Gantt), as a module may replace it; null when no module of the product has it. */
export const moduleView = (kind: string): ModuleViewDef | null =>
  replacedOnce<ModuleViewDef | null>('views', kind, () => modules.map((m) => m.views?.[kind]).find(Boolean) ?? null);

// A pinned element shows no grips: it stays where it is (decision 449).
// `'*'`: grips any element may have besides its class's own (an array's start and end on its first item, decision 1176).
export const gripsOf = (node: NodeDto, view?: GripView): Grip[] => node.props.pinned === true ? [] : modules.flatMap((m) => [...(m.grips?.[node.type]?.(node, view) ?? []), ...(m.grips?.['*']?.(node, view) ?? [])]).map((g) => ({ owner: node.id, ...g }));
/** A selected element's grips in 3D only (Grip3D: heights and faces), none for one pinned. */
export const grips3dOf = (node: NodeDto): Grip3D[] => node.props.pinned === true ? [] : modules.flatMap((m) => m.grips3d?.[node.type]?.(node) ?? []).map((g) => ({ owner: node.id, ...g }));
/** The lines drawn over a selected element; `view` names the view they are drawn in (none: the 3D view), as for its grips. */
export const referencesOf = (node: NodeDto, view?: GripView): RefLine[] => modules.flatMap((m) => m.references?.[node.type]?.(node, view) ?? []);
export const similarOf = (cls: string) => modules.map((m) => m.similar?.[cls]).find(Boolean) ?? null;
/**
 * What Create similar does with this element: its class's `similar`, else a module's `similarFor`, else, for an element of a type,
 * the tool placing that type's class (its `typed`) set to the type (audit 2026-11-15: Create similar for every class with a placing tool).
 */
export function similarFor(node: NodeDto): (() => void) | null {
  const byClass = similarOf(node.type);
  if (byClass) return () => byClass(node);
  for (const m of modules) { const f = m.similarFor?.(node); if (f) return f; }
  const type = typeOf(useSession.getState(), node.id);
  if (!type) return null;
  const tool = allTools().filter((t) => t.typed?.cls === type.type).sort((a, b) => a.label.length - b.label.length)[0];
  if (!tool?.typed) return null;
  return () => { tool.typed!.set(type.id); if (useUi.getState().tool !== tool.id) activate(tool); };
}
export const setTypeOf = (cls: string) => modules.map((m) => m.setType?.[cls]).find(Boolean) ?? null;
/** What opens a type's own dialog on it (Edit type…), from the first module with one for its class. */
export const typeEditorOf = (cls: string) => modules.map((m) => m.editType?.[cls]).find(Boolean) ?? null;
export const typeFieldsOf = (cls: string) => modules.map((m) => m.typeFields?.[cls]).find(Boolean) ?? null;

/** The Place catalogue's sources, every module's, in their order (S15). */
export const placeSources = (): PlaceSourceDef[] => modules.flatMap((m) => m.placeSources ?? []).sort((a, b) => (a.order ?? 50) - (b.order ?? 50));

/**
 * Every tool of every module, once; then the tools added while the app runs (a script's: platform/extraTools.ts). A module's
 * pulldown (`items`: a crowded tab's tools gathered under one button, audit S14) counts its tools too, so their ids, letters,
 * My tools and Commands… work wherever they stand.
 */
export const allTools = (): ToolDef[] => {
  const seen = new Map<string, ToolDef>();
  const add = (t: ToolDef) => { seen.set(t.id, t); for (const x of t.items ?? []) if (!seen.has(x.id)) seen.set(x.id, x); };
  for (const m of modules) {
    for (const t of m.hotbar ?? []) seen.set(t.id, t);
    for (const tab of m.tabs ?? []) for (const g of tab.groups) for (const t of [...g.tools, ...(g.small ?? [])]) add(t);
    for (const g of Object.values(m.sharedGroups ?? {})) for (const t of [...g.tools, ...(g.small ?? [])]) add(t);
    for (const t of m.legacyTools ?? []) if (!seen.has(t.id)) seen.set(t.id, t);
  }
  for (const t of extraTools()) if (!seen.has(t.id)) seen.set(t.id, t);
  return [...seen.values()];
};

/**
 * A typed tool's type follows the project's type for new elements (★ Use for new, audit P13): the tools of that class start
 * with it when a project opens, and take a new one while they still show the one before.
 */
onToolDefault(TYPE_PREFIX, (value, was, opened, key) => {
  const cls = key.slice(TYPE_PREFIX.length);
  const done = new Set<() => string | null>();
  for (const t of allTools()) {
    const typed = t.typed;
    if (!typed || typed.cls !== cls || done.has(typed.get)) continue;
    done.add(typed.get);
    follow<string | null>(typed.get, typed.set, null)(value, was, opened, key);
  }
});

export const findTool = (id: string | null): ToolDef | null => (id ? allTools().find((t) => t.id === id) ?? null : null);

/**
 * The current workspace's quick tool ids, slot by slot (decision 259). The role's own defaults (plan-ux-game-like.md) only
 * once a role was picked (Preferences' roleHotbars); else the modules' quick tools, as before.
 */
export const hotbarIds = (hotbars = useHotbars.getState(), workspace = useInterface.getState().workspace, byRole = usePrefs.getState().roleHotbars): Slots => {
  const known = (id: string) => findTool(id) !== null;
  const fallback = defaultHotbar().map((t) => t.id);
  return slotsOf(hotbars, workspace, withTrailing(byRole ? defaultHotbarFor(workspace, fallback, known) : fallback, known), known);
};

/** The right rail's tool ids, slot by slot: the user's, else Modify's general tools the edition has. */
export const railIds = (hotbars = useHotbars.getState()): Slots => {
  const known = (id: string) => findTool(id) !== null;
  return slotsOf(hotbars, RIGHT_RAIL, RIGHT_RAIL_DEFAULTS.filter(known), known);
};

/** A quick slot as it stands: its tool, and its type by name with the project's type of that name (null when the project has none). */
export interface QuickSlot { tool: ToolDef; typeName: string | null; typeId: string | null }

/** The types a tool puts down in the open project, in their order. */
export const typesOf = (t: ToolDef | null): { id: string; name: string }[] => {
  if (!t?.typed) return [];
  const cls = t.typed.cls;
  return [...useSession.getState().nodes.values()].filter((n) => n.type === cls).map((n) => ({ id: n.id, name: n.name ?? '' })).filter((x) => x.name);
};

/** A slot read: its tool, its type's name and the project's type of that name. */
export function quickSlot(slot: string | null): QuickSlot | null {
  const p = parseSlot(slot);
  const tool = p ? findTool(p.tool) : null;
  if (!p || !tool) return null;
  const typeName = tool.typed ? p.type : null;
  return { tool, typeName, typeId: typeName ? typesOf(tool).find((x) => x.name === typeName)?.id ?? null : null };
}

/** The current workspace's quick tools, slot by slot; null for an empty slot. */
export const hotbarSlots = (): (QuickSlot | null)[] => hotbarIds().map(quickSlot);

/** Press a quick slot: its type (when the project has it) made the tool's current one, then the tool. */
export function activateSlot(slot: QuickSlot): void {
  if (slot.typeId) slot.tool.typed?.set(slot.typeId);
  activate(slot.tool);
}

const current = () => useInterface.getState().workspace;
/** The right rail's slots: a tool put in one, two swapped, back to the defaults. */
export const putInRail = (i: number, id: string | null) => setSlots(RIGHT_RAIL, withSlot(railIds(), i, id));
export const swapRail = (i: number, j: number) => setSlots(RIGHT_RAIL, withSwap(railIds(), i, j));
export const resetRail = () => setSlots(RIGHT_RAIL, null);
/** A tool put in a quick slot of the current workspace (null empties it). */
export const putInSlot = (i: number, id: string | null) => setSlots(current(), withSlot(hotbarIds(), i, id));
export const swapSlots = (i: number, j: number) => setSlots(current(), withSwap(hotbarIds(), i, j));
/** A quick slot's tool given one of its types by name (null: the tool's current type). */
export const typeSlot = (i: number, type: string | null) => setSlots(current(), withSlotType(hotbarIds(), i, type));
/** The current workspace's quick tools back to the modules' own. */
export const resetSlots = () => setSlots(current(), null);

/** Press a tool: a drawing tool switches on (or off), a button does its thing. */
/** Counts what changed a tool's ghost without the cursor moving (Space): the views redraw it. */
export const useToolTick = create<{ n: number }>(() => ({ n: 0 }));

export function activate(t: ToolDef): void {
  // What the user presses next, counted on this computer when Suggest tools is on (decision 1471).
  recordToolUse(t.id, usePrefs.getState().suggestTools);
  // A tool ends the drafting command that was running.
  if (useCad.getState().step) cancel(true);
  if (t.gesture) toggleTool(t.id);
  else if (t.run) { useUi.setState({ tool: null }); t.run(); }
}

// The context a suggestion is made in: the kind of the element selected, and the tool pressed before (decision 1471).
setSuggestContext((last) => {
  const id = useUi.getState().selection;
  return { sel: id ? useSession.getState().nodes.get(id)?.type ?? null : null, last };
});
