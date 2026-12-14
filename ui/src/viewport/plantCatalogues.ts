/**
 * Plant catalogues (SDK 1.5, docs/plan-plant-providers.md S5, decision 3471): an extension adds its species to the planting
 * library's picker (a planting's Properties → More species…), searched by name, Latin name, region and type. A species chosen
 * is copied into the project as Lapin's own (name, Latin name, type, height, crown, colour, the family Lapin draws it by) with the
 * catalogue's tag (`provider`: the catalogue's id, the extension's; `ref`: its name there), so plans, sections and quantities
 * never need the extension, and without it the 3D view draws it with Lapin's own generator. A project whose plantings carry a tag
 * no catalogue or plant provider here answers to says so once, with a way to the extension in the store (`missingProviders`).
 */

import { create } from 'zustand';

/** A species as a catalogue offers it. */
export interface CatalogueSpecies {
  name: string;
  latin?: string;
  /** Lapin's type: a tree, a bush or grass (ground cover). */
  type: 'tree' | 'bush' | 'grass';
  /** Its height and crown (m), its leaves' colour (#rrggbb). */
  height: number;
  crown: number;
  color: string;
  /** The family Lapin draws it by without the extension (PlantSymbols: broadleaf, fruit, fir, pine, shrub, hedge, ground). */
  family: string;
  /** Its name in the catalogue (the `ref` the project keeps). */
  ref: string;
  /** What it is in its catalogue (its own words: tree, shrub, flower…), and where it grows, for the list and the filters. */
  kind?: string;
  regions?: readonly string[];
}

export interface CatalogueQuery { text: string; region: string | null; kind: string | null; limit: number }

/** An extension's catalogue (SDK 1.5). */
export interface PlantCatalogue {
  /** The extension's id: the tag its species carry in a project, and where the store has it. */
  id: string;
  /** Its name as the picker shows it (TreeGen). */
  name: string;
  /** Its species matching a query, at most `limit`. */
  search(query: CatalogueQuery): readonly CatalogueSpecies[];
  /** The regions and kinds it can be filtered by. */
  regions?(): readonly string[];
  kinds?(): readonly string[];
}

export const useCatalogues = create<{ list: PlantCatalogue[] }>(() => ({ list: [] }));

/** SDK 1.5: adds a catalogue to the planting library's picker; returns what takes it out. A second with the same id is refused. */
export function addPlantCatalogue(catalogue: PlantCatalogue): () => void {
  if (!catalogue || typeof catalogue.id !== 'string' || !/^[\w.-]{1,80}$/.test(catalogue.id)) throw new Error('A plant catalogue has an id (the extension\'s).');
  if (typeof catalogue.name !== 'string' || !catalogue.name.trim() || typeof catalogue.search !== 'function') throw new Error(`The plant catalogue "${catalogue.id}" needs a name and search().`);
  if (useCatalogues.getState().list.some((c) => c.id === catalogue.id)) throw new Error(`There is a plant catalogue "${catalogue.id}" already.`);
  useCatalogues.setState((s) => ({ list: [...s.list, catalogue] }));
  let gone = false;
  return () => {
    if (gone) return;
    gone = true;
    useCatalogues.setState((s) => ({ list: s.list.filter((c) => c !== catalogue) }));
  };
}

const FAMILIES = new Set(['broadleaf', 'fruit', 'fir', 'pine', 'shrub', 'hedge', 'ground']);
const hex = (c: unknown) => (typeof c === 'string' && /^#[0-9a-f]{6}$/i.test(c) ? c : '#5a9440');
const num = (v: unknown, lo: number, hi: number, d: number) => (typeof v === 'number' && Number.isFinite(v) ? Math.min(hi, Math.max(lo, v)) : d);

/** A catalogue's species as the planting keeps it (engine Plantings.Species: the copy, its share, the tag). */
export function speciesCopy(c: PlantCatalogue, s: CatalogueSpecies): Record<string, unknown> {
  const type = s.type === 'bush' || s.type === 'grass' ? s.type : 'tree';
  return {
    name: String(s.name).trim() || s.ref, ...(s.latin ? { latin: s.latin } : {}), type,
    height: num(s.height, 0.05, 150, 5), crown: num(s.crown, 0.1, 60, 3), color: hex(s.color), share: 1,
    family: FAMILIES.has(s.family) ? s.family : type === 'grass' ? 'ground' : type === 'bush' ? 'shrub' : 'broadleaf',
    provider: c.id, ref: s.ref,
  };
}

/** A catalogue's species found, never failing the picker (a catalogue that throws finds nothing). */
export function searchCatalogue(c: PlantCatalogue, q: CatalogueQuery): readonly CatalogueSpecies[] {
  try { return (c.search(q) ?? []).slice(0, q.limit); } catch (err) { console.warn(`Lapin: the plant catalogue "${c.id}" failed on search()`, err); return []; }
}

/**
 * The tags of a project's species that nothing here answers to (no catalogue and no plant provider of that id): `species` the
 * plantings' species lists, `here` the ids of the catalogues and providers this Lapin has.
 */
export function missingProviders(species: Iterable<unknown>, here: ReadonlySet<string>): string[] {
  const out = new Set<string>();
  for (const list of species) {
    if (!Array.isArray(list)) continue;
    for (const s of list) {
      const p = (s as { provider?: unknown } | null)?.provider;
      if (typeof p === 'string' && p.trim() && !here.has(p)) out.add(p);
    }
  }
  return [...out].sort();
}
