/**
 * Sheet numbering by discipline and kind of drawing (in-app report #289): the project's scheme as the engine keeps it
 * (`sheetNumbering.get` / `sheetNumbering.set`, Lapin.Platform/SheetNumbering.cs), and what the interface builds from it:
 * the New sheet menu's kinds with their next numbers, new rows for its tables. Off (the default), sheets are numbered as before.
 */

import type { NodeDto } from '../../engine/protocol';

export type SheetDiscipline = { name: string; code: string };
export type DrawingType = { id: string; name: string; code: string; series: number; step: number };
export type SheetScheme = { on: boolean; pattern: string; width: number; seqWidth: number; disciplines: SheetDiscipline[]; types: DrawingType[] };
/** The engine's answer: the scheme as it applies, Lapin's tables, whether the project keeps one, and each kind's next number. */
export type SheetNumberingInfo = { scheme: SheetScheme; defaults: SheetScheme; stored: boolean; next?: Record<string, string> };
export type RenumberRow = { id: string; name: string; from: string | null; to: string };

/** Whether the project numbers its sheets by discipline and kind (read from the project's own attributes, no query). */
export function numberingOn(nodes: ReadonlyMap<string, NodeDto>): boolean {
  for (const n of nodes.values()) {
    if (n.type !== 'IfcProject') continue;
    const s = n.props.sheetNumbering as { on?: unknown } | undefined;
    return !!s && typeof s === 'object' && s.on === true;
  }
  return false;
}

/** A kind's id made from its name, as the engine makes it (Fire strategy → fire-strategy), one no other kind has. */
export function typeIdFor(name: string, taken: readonly string[]): string {
  const base = name.trim().toLowerCase().replace(/[^\p{L}\p{N}]+/gu, '-').replace(/^-+|-+$/g, '') || 'type';
  const used = new Set(taken.map((t) => t.toLowerCase()));
  if (!used.has(base)) return base;
  for (let k = 2; ; k++) if (!used.has(`${base}-${k}`)) return `${base}-${k}`;
}

/** A new kind at the end of the table: the next free hundred after the last series. */
export function withTypeAdded(s: SheetScheme, name = 'New kind'): SheetScheme {
  const series = s.types.reduce((m, t) => Math.max(m, t.series), 0) + 100;
  const id = typeIdFor(name, s.types.map((t) => t.id));
  return { ...s, types: [...s.types, { id, name: s.types.some((t) => t.name === name) ? id : name, code: '', series, step: 1 }] };
}

/** A new discipline at the end of the table, named so as not to repeat one. */
export function withDisciplineAdded(s: SheetScheme, name = 'Discipline'): SheetScheme {
  const names = new Set(s.disciplines.map((d) => d.name.toLowerCase()));
  let n = name;
  for (let k = 2; names.has(n.toLowerCase()); k++) n = `${name} ${k}`;
  return { ...s, disciplines: [...s.disciplines, { name: n, code: '' }] };
}

/** The New sheet menu's entries: each kind with the number the next sheet of it would take (A-101), in the table's order. */
export function newSheetEntries(info: SheetNumberingInfo): { id: string; label: string; number: string | null }[] {
  return info.scheme.types.map((t) => ({ id: t.id, label: t.name, number: info.next?.[t.id] ?? null }));
}
