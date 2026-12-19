/**
 * The Properties panel from descriptor files (forum topic 571, Leon's proposal; docs/plan-properties-descriptors.md). Two kinds
 * of file, both data:
 *  - a registry says what each property IS, once for every class: its label, kind, unit, drag step, what it resets to, the
 *    dialog behind it, when it shows, its IFC name (`properties.json`: the shell's, and each module's);
 *  - a layout says WHERE each property goes for one class: tabs > tab > (main category: Basic / Advanced, the Model tab only)
 *    > sub-category > [names] (`wall.json`).
 * A name in a layout is a property of the registry, or `@<section id>` for a module's whole section placed there. What the
 * layout does not place still shows (a module's section under Advanced or on its own tab; a class field under Advanced), so
 * nothing a user saw goes away; an unknown name is skipped with a warning, never a crash. Pure: no React, no store.
 */

import type { PropsTab } from '../propsTabs';

export type PropertyKind = 'length' | 'angle' | 'number' | 'text' | 'choice' | 'yesno' | 'material' | 'type' | 'strip' | 'dialog' | 'table' | 'list' | 'calculated';

/** What one property is. */
export interface PropertyDescriptor {
  label: string;
  kind: PropertyKind;
  /** Its unit, for lengths and angles: what the value is typed in. */
  unit?: 'mm' | 'deg';
  /** One drag step, in its unit (Shift: a tenth, Ctrl: ten times). */
  step?: number;
  /** `type`: its value comes from the element's type; `default`: it has a default. Either way a changed value has a reset. None: the element's own. */
  resetTo?: 'type' | 'default';
  /** The default `resetTo: default` goes back to. */
  default?: unknown;
  /** The dialog behind the row (its store key). */
  opens?: string;
  /** Shown only for these values of other properties. */
  showIf?: Record<string, readonly unknown[]>;
  /** The same value's IFC name (`*`: the element's class). */
  ifc?: string;
  /** What it is, when the row has no tip of its own. */
  help?: string;
  /** The class's engine field (its FieldDescriptor key) the property is, when that differs from its name (topUnderRoof → roofTop). */
  field?: string;
}

export type PropertyRegistry = Readonly<Record<string, PropertyDescriptor>>;

/** The proposal's main categories of the Design (Model) tab. */
export type MainCategory = 'basic' | 'advanced';

/** Sub-categories by name, each its names in order. */
export type SubCategories = Readonly<Record<string, readonly string[]>>;

/** Where each property goes for one class (the proposal's `wall.json`). */
export interface ClassLayout {
  /** The object's name (Wall), for messages. */
  object: string;
  version: number;
  /** Tab name → sub-categories, or for the Design (Model) tab main category → sub-categories. */
  tabs: Readonly<Record<string, SubCategories | Readonly<Record<string, SubCategories>>>>;
  /** A picture a sub-category opens on request, and which property each letter measures. */
  pictures?: Readonly<Record<string, Readonly<Record<string, string>>>>;
}

/**
 * The proposal's tab names and today's, onto today's four tabs (decision: the tabs keep their names, so every other class keeps
 * its panel; the proposal's Design is Model (3D), Display is 2D / View, IFC goes to Data / Info, where the IFC data is).
 */
export const TAB_ALIASES: Readonly<Record<string, PropsTab>> = {
  Design: 'model', 'Model (3D)': 'model', model: 'model',
  Display: 'view', '2D / View': 'view', view: 'view',
  Data: 'data', 'Data / Info': 'data', data: 'data', IFC: 'data',
  '4D / 5D': 'plan', '4D': 'plan', '5D': 'plan', plan: 'plan',
};

const MAIN: Readonly<Record<string, MainCategory>> = { Basic: 'basic', Advanced: 'advanced' };

/** One thing in a sub-category: a property's row, or a module's section. */
export type LayoutItem =
  | { kind: 'row'; name: string; d: PropertyDescriptor; letter?: string }
  | { kind: 'field'; name: string; d: PropertyDescriptor; field: string; letter?: string }
  | { kind: 'section'; id: string };

export interface LayoutGroup {
  /** Stable id: tab, main category and sub-category (`model.basic.Geometry`), what its fold is remembered by. */
  id: string;
  label: string;
  items: LayoutItem[];
  /** The picture it opens on request (its letters on the items). */
  picture?: string;
}

export interface ResolvedTab { tab: PropsTab; /** Only on the Model tab. */ main: Partial<Record<MainCategory, LayoutGroup[]>>; groups: LayoutGroup[] }

export interface ResolvedLayout {
  tabs: Partial<Record<PropsTab, ResolvedTab>>;
  /** The sections present that the layout does not place: shown where they were (Advanced for the Model tab's). */
  unplacedSections: string[];
  /** The class fields shown that no row covers: shown under Advanced. */
  unplacedFields: string[];
  /** What was skipped and why (also sent to `warn`). */
  warnings: string[];
}

/** What the class has, to resolve against. */
export interface ResolveInput {
  /** The names a module draws a row for (its row components). */
  rows: ReadonlySet<string>;
  /** The ids of the sections present for this element now (a module's `shows` said yes). */
  sections: readonly string[];
  /** The class's engine fields this element shows (generic rows draw them). */
  fields: readonly string[];
  /** Where a warning goes (console.warn in the app). */
  warn?: (message: string) => void;
}

/** Names reserved for parts of the panel the layout may name before they are placed (the proposal's @parameters, @ifc). */
const RESERVED = new Set(['@parameters', '@ifc']);

const isMain = (v: unknown): v is Readonly<Record<string, SubCategories>> =>
  !!v && typeof v === 'object' && Object.keys(v as object).length > 0 && Object.keys(v as object).every((k) => k in MAIN);

/**
 * The layout against what the element has: each tab's groups of rows and sections in the layout's order, what it leaves out,
 * and warnings for names it does not know. A broken layout (not an object) resolves to nothing, so the caller falls back.
 */
export function resolveLayout(layout: ClassLayout | null | undefined, registry: PropertyRegistry, input: ResolveInput): ResolvedLayout {
  const warnings: string[] = [];
  const warn = (m: string) => { warnings.push(m); input.warn?.(m); };
  const out: ResolvedLayout = { tabs: {}, unplacedSections: [], unplacedFields: [], warnings };
  const placedSections = new Set<string>();
  const covered = new Set<string>();
  const present = new Set(input.sections);
  const fields = new Set(input.fields);
  if (!layout || typeof layout !== 'object' || !layout.tabs || typeof layout.tabs !== 'object') {
    if (layout != null) warn('Properties layout: not a layout, skipped.');
    out.unplacedSections = [...input.sections];
    out.unplacedFields = [...input.fields];
    return out;
  }
  const object = layout.object ?? 'object';
  const letters = new Map<string, Map<string, string>>();
  for (const [sub, pic] of Object.entries(layout.pictures ?? {})) {
    const m = new Map<string, string>();
    for (const [k, v] of Object.entries(pic ?? {})) if (k.length === 1 && typeof v === 'string') m.set(v, k);
    letters.set(sub, m);
  }
  const group = (id: string, label: string, names: unknown): LayoutGroup | null => {
    if (!Array.isArray(names)) { warn(`Properties layout ${object}: “${label}” is not a list, skipped.`); return null; }
    const items: LayoutItem[] = [];
    const lettersHere = letters.get(label);
    for (const name of names) {
      if (typeof name !== 'string') { warn(`Properties layout ${object}: an entry of “${label}” is not a name, skipped.`); continue; }
      if (name.startsWith('@')) {
        if (RESERVED.has(name)) continue;
        const sid = name.slice(1);
        if (placedSections.has(sid)) continue;
        if (present.has(sid)) { items.push({ kind: 'section', id: sid }); placedSections.add(sid); }
        // A section of a module this edition lacks, or one that does not show for this element: nothing to place.
        continue;
      }
      const d = registry[name];
      if (!d) { warn(`Properties layout ${object}: unknown property “${name}”, skipped.`); continue; }
      if (covered.has(name)) continue;
      const letter = lettersHere?.get(name);
      if (input.rows.has(name)) {
        items.push({ kind: 'row', name, d, ...(letter ? { letter } : {}) });
        covered.add(name);
        if (d.field) covered.add(d.field);
      } else if (fields.has(d.field ?? name)) {
        const field = d.field ?? name;
        items.push({ kind: 'field', name, d, field, ...(letter ? { letter } : {}) });
        covered.add(name); covered.add(field);
      }
      // A property the registry knows but this class does not have (no row, no field): not applicable, hidden.
    }
    return items.length > 0 ? { id, label, items, ...(letters.has(label) ? { picture: label } : {}) } : null;
  };
  for (const [tabName, content] of Object.entries(layout.tabs)) {
    const tab = TAB_ALIASES[tabName];
    if (!tab) { warn(`Properties layout ${object}: unknown tab “${tabName}”, skipped.`); continue; }
    const resolved: ResolvedTab = out.tabs[tab] ?? { tab, main: {}, groups: [] };
    if (tab === 'model' && isMain(content)) {
      for (const [mainName, subs] of Object.entries(content)) {
        const main = MAIN[mainName];
        const list = resolved.main[main] ?? [];
        for (const [sub, names] of Object.entries(subs ?? {})) {
          const g = group(`${tab}.${main}.${sub}`, sub, names);
          if (g) list.push(g);
        }
        if (list.length) resolved.main[main] = list;
      }
    } else if (content && typeof content === 'object') {
      for (const [sub, names] of Object.entries(content as SubCategories)) {
        // Main categories belong to the Model tab only: a Basic or Advanced elsewhere is read as its sub-categories.
        if (!Array.isArray(names) && names && typeof names === 'object') {
          for (const [sub2, names2] of Object.entries(names as unknown as SubCategories)) { const g = group(`${tab}.${sub}.${sub2}`, sub2, names2); if (g) resolved.groups.push(g); }
          continue;
        }
        const g = group(`${tab}.${sub}`, sub, names);
        if (g) resolved.groups.push(g);
      }
    } else {
      warn(`Properties layout ${object}: tab “${tabName}” is not a list of sub-categories, skipped.`);
      continue;
    }
    out.tabs[tab] = resolved;
  }
  out.unplacedSections = input.sections.filter((s) => !placedSections.has(s));
  out.unplacedFields = input.fields.filter((f) => !covered.has(f));
  return out;
}

/** The registries merged in order: a later one adds names, never replaces one already there (the shell's first). */
export function mergeRegistries(...parts: readonly (PropertyRegistry | undefined)[]): PropertyRegistry {
  const out: Record<string, PropertyDescriptor> = {};
  for (const p of parts) for (const [k, v] of Object.entries(p ?? {})) if (!(k in out) && v && typeof v === 'object' && typeof v.label === 'string') out[k] = v;
  return out;
}

/** A registry file's properties (its `properties`), or none when the file is not one. */
export function registryOf(file: unknown): PropertyRegistry {
  const p = file && typeof file === 'object' ? (file as { properties?: unknown }).properties : undefined;
  return p && typeof p === 'object' ? (p as PropertyRegistry) : {};
}

/** Whether a property shows for these values (its `showIf`): every key named has one of its values. */
export function shownFor(d: PropertyDescriptor, values: Readonly<Record<string, unknown>>): boolean {
  if (!d.showIf) return true;
  return Object.entries(d.showIf).every(([k, allowed]) => allowed.some((a) => JSON.stringify(a) === JSON.stringify(values[k] ?? null)));
}

/** One entry in the unified propertyId catalogue (forum topic 571): id, descriptor, and which classes place it. */
export interface PropertyCatalogueEntry {
  propertyId: string;
  descriptor: PropertyDescriptor;
  classes: string[];
}

/** Builds a unified catalogue of all registered propertyIds across registries and class layouts. */
export function propertyCatalogue(
  registry: PropertyRegistry,
  layouts: readonly { classes: readonly string[]; layout: ClassLayout }[],
): PropertyCatalogueEntry[] {
  const byId = new Map<string, Set<string>>();
  for (const id of Object.keys(registry)) byId.set(id, new Set());
  const collect = (node: unknown, classes: readonly string[]) => {
    if (Array.isArray(node)) {
      for (const name of node) {
        if (typeof name === 'string' && !name.startsWith('@') && byId.has(name)) {
          const set = byId.get(name)!;
          for (const c of classes) set.add(c);
        }
      }
      return;
    }
    if (node && typeof node === 'object') {
      for (const v of Object.values(node as Record<string, unknown>)) collect(v, classes);
    }
  };
  for (const def of layouts) collect(def.layout.tabs, def.classes);
  return Object.entries(registry).map(([propertyId, descriptor]) => ({
    propertyId,
    descriptor,
    classes: [...(byId.get(propertyId) ?? [])],
  }));
}
