/**
 * Layers by IFC class (docs/plan-bimify.md stage 2, decision 1400; in-app idea #232): the rows the dialog edits (IFC class → layer
 * name), cleaned as the engine keeps them (`layers.setClassMap`), and what a property section offers. The engine reads and writes the
 * CSV file itself (`IfcClass,Layer name` a line), so a file made by hand or by another office reads the same everywhere.
 */

export interface ClassLayerRow { class: string; layer: string }

/** What `layers.classMap` answers. */
export interface ClassLayerMap { rows: ClassLayerRow[]; custom: boolean; csv: string; defaults: ClassLayerRow[]; used: Record<string, number> }

const IFC_CLASS = /^Ifc[A-Za-z0-9]+$/i;

/** Whether a row is one the engine keeps: a class of IFC's form and a layer name of 64 characters at most. */
export function validRow(row: ClassLayerRow): boolean {
  const layer = row.layer.trim();
  return IFC_CLASS.test(row.class.trim()) && layer.length > 0 && layer.length <= 64;
}

/** The rows to send: trimmed, the incomplete ones dropped, a class named twice kept once (its first row). */
export function cleanRows(rows: ClassLayerRow[]): ClassLayerRow[] {
  const seen = new Set<string>();
  const out: ClassLayerRow[] = [];
  for (const r of rows) {
    const row = { class: r.class.trim(), layer: r.layer.trim() };
    if (!validRow(row) || seen.has(row.class.toLowerCase())) continue;
    seen.add(row.class.toLowerCase());
    out.push(row);
  }
  return out;
}

/** Whether the rows edited differ from those the project holds. */
export function rowsChanged(edited: ClassLayerRow[], stored: ClassLayerRow[]): boolean {
  const a = cleanRows(edited);
  return a.length !== stored.length || a.some((r, i) => r.class !== stored[i].class || r.layer !== stored[i].layer);
}

/** The classes a row names twice (the second one is dropped on saving), for the dialog to mark. */
export function duplicateClasses(rows: ClassLayerRow[]): Set<string> {
  const seen = new Set<string>();
  const twice = new Set<string>();
  for (const r of rows) {
    const k = r.class.trim().toLowerCase();
    if (!k) continue;
    if (seen.has(k)) twice.add(k); else seen.add(k);
  }
  return twice;
}

/** Classes that never sit on a layer of their own: types, the spatial structure, openings, annotations. */
const NOT_FILED = new Set(['IfcProject', 'IfcSite', 'IfcBuilding', 'IfcBuildingStorey', 'IfcSpace', 'IfcOpeningElement', 'IfcAnnotation', 'IfcGrid', 'IfcMaterial']);

/** Whether Properties offers an element's layer: an element of IFC's (not a type, a relationship or the spatial structure). */
export function filedClass(cls: string): boolean {
  return cls.startsWith('Ifc') && !cls.endsWith('Type') && !cls.startsWith('IfcRel') && !cls.startsWith('IfcMaterial') && !NOT_FILED.has(cls);
}
