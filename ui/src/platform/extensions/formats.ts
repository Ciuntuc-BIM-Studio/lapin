/**
 * The Formats tab of File → Extensions… (docs/plan-format-plugins.md, decision 3250): every file format the catalogue's
 * extensions declare (`formats` in their manifests), one row per format, with the extensions that handle it and what each
 * does (import, export, xref) and is known not to do. Built from the same catalogue as Browse: no second system.
 */

import type { FormatCapability, Manifest } from './manifest';

/** One extension's part in a format's row. */
export interface FormatProvider {
  id: string;
  name: string;
  installed: boolean;
  import: boolean;
  export: boolean;
  xref: boolean;
  limits: string[];
}

/** A format and who handles it. */
export interface FormatRow {
  /** The name as the first extension (by name) writes it. */
  name: string;
  /** Its files' extensions, from every provider, sorted. */
  extensions: string[];
  /** Whether any provider imports, exports, links it. */
  import: boolean;
  export: boolean;
  xref: boolean;
  providers: FormatProvider[];
}

const keyOf = (c: FormatCapability) => c.name.trim().toLowerCase();

/**
 * The catalogue's formats, one row per format name (case not counted), by name; each row's providers by name, the installed
 * ones first. `installedIds`: the extensions on this computer. `search` keeps the rows whose name, file extensions or
 * providers hold every word.
 */
export function formatRows(list: readonly Manifest[], installedIds: ReadonlySet<string>, search = ''): FormatRow[] {
  const rows = new Map<string, FormatRow>();
  const sorted = [...list].sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }));
  for (const m of sorted) {
    for (const c of m.formats ?? []) {
      const k = keyOf(c);
      if (!k) continue;
      let row = rows.get(k);
      if (!row) { row = { name: c.name.trim(), extensions: [], import: false, export: false, xref: false, providers: [] }; rows.set(k, row); }
      for (const x of c.extensions ?? []) if (!row.extensions.includes(x)) row.extensions.push(x);
      const p: FormatProvider = { id: m.id, name: m.name, installed: installedIds.has(m.id), import: c.import === true, export: c.export === true, xref: c.xref === true, limits: c.limits ?? [] };
      row.import ||= p.import; row.export ||= p.export; row.xref ||= p.xref;
      row.providers.push(p);
    }
  }
  const words = search.toLowerCase().split(/\s+/).filter(Boolean);
  return [...rows.values()]
    .map((r) => ({ ...r, extensions: [...r.extensions].sort(), providers: [...r.providers].sort((a, b) => Number(b.installed) - Number(a.installed)) }))
    .filter((r) => {
      const text = [r.name, ...r.extensions, ...r.providers.map((p) => p.name)].join(' ').toLowerCase();
      return words.every((w) => text.includes(w));
    })
    .sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }));
}

/** How many formats the catalogue declares (the tab's count). */
export const formatCount = (list: readonly Manifest[]): number => formatRows(list, new Set()).length;
