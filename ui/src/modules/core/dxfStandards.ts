/**
 * DXF layer maps and export profiles as Manage → DXF export profiles edits them (forum topic 361, decision 1517): the rows'
 * conditions as comma lists, a layer named by a template or by fixed-width fields (`agent={agent}:2 | element={element}:6 |
 * presentation=E:2`), the code tables as `[table]` sections of `key = code` lines, and the `.lapinmapping` files a map
 * (`kind: "dxf-layers"`) or a profile with its map (`kind: "dxf-profile"`) is saved to and read from. The engine checks a map
 * when it is saved (`view.dxfStandards`); these helpers only turn text into rows and back.
 */

export const CONDITIONS = ['layer', 'kind', 'category', 'ifcClass', 'pen', 'material', 'materialCategory', 'component'] as const;
export type Condition = (typeof CONDITIONS)[number];

export interface DxfField { name: string; value: string; length: number }
export interface DxfRow { when: Partial<Record<Condition, string[]>>; name?: string; fields?: DxfField[]; color?: string; weight?: number }
export interface DxfMap { id: string; name: string; note?: string; indicative?: boolean; builtIn?: boolean; rows: DxfRow[]; tables: Record<string, Record<string, string>> }
export interface DxfProfile {
  id: string; name: string; note?: string; builtIn?: boolean;
  layers: string; colors: 'hybrid' | 'bylayer' | 'byentity'; hatches: 'native' | 'lines'; xdata: boolean; content: 'all' | 'model';
  blocks?: string[]; groups?: boolean; dimensions?: 'native' | 'lines';
}

/** The categories a profile can write as blocks. */
export const BLOCK_CATEGORIES = ['doors', 'windows', 'furniture', 'columns', 'entourage'] as const;

const list = (v: unknown): string[] => (Array.isArray(v) ? v.filter((x): x is string => typeof x === 'string') : typeof v === 'string' ? [v] : []);

/** A map as the engine sends it (its rows' conditions as the keys beside name, fields, colour and weight). */
export function mapFromJson(o: Record<string, unknown>): DxfMap {
  const rows = (Array.isArray(o.rows) ? o.rows : []).map((r: Record<string, unknown>): DxfRow => {
    const when: DxfRow['when'] = {};
    for (const c of CONDITIONS) if (r[c] !== undefined) when[c] = list(r[c]);
    const fields = Array.isArray(r.fields) ? (r.fields as Record<string, unknown>[]).map((f) => ({ name: String(f.name ?? ''), value: String(f.value ?? ''), length: Number(f.length) || 0 })) : undefined;
    return {
      when, ...(typeof r.name === 'string' ? { name: r.name } : {}), ...(fields ? { fields } : {}),
      ...(r.color != null ? { color: String(r.color) } : {}), ...(typeof r.weight === 'number' ? { weight: r.weight } : {}),
    };
  });
  const tables: DxfMap['tables'] = {};
  if (o.tables && typeof o.tables === 'object') for (const [k, t] of Object.entries(o.tables as Record<string, Record<string, unknown>>)) tables[k] = Object.fromEntries(Object.entries(t ?? {}).map(([a, b]) => [a, String(b)]));
  return { id: String(o.id ?? ''), name: String(o.name ?? o.id ?? ''), ...(typeof o.note === 'string' ? { note: o.note } : {}), indicative: o.indicative === true, builtIn: o.builtIn === true, rows, tables };
}

/** A map as the engine takes it. */
export function mapToJson(m: DxfMap): Record<string, unknown> {
  const rows = m.rows.map((r) => {
    const o: Record<string, unknown> = {};
    for (const c of CONDITIONS) { const v = r.when[c]; if (v && v.length) o[c] = v.length === 1 ? v[0] : v; }
    if (r.fields && r.fields.length) o.fields = r.fields; else if (r.name) o.name = r.name;
    if (r.color) o.color = r.color;
    if (r.weight != null && Number.isFinite(r.weight)) o.weight = r.weight;
    return o;
  });
  return { id: m.id, name: m.name, ...(m.note ? { note: m.note } : {}), ...(m.indicative ? { indicative: true } : {}), rows, ...(Object.keys(m.tables).length ? { tables: m.tables } : {}) };
}

/** A profile as the engine takes it. */
export function profileToJson(p: DxfProfile): Record<string, unknown> {
  return {
    id: p.id, name: p.name, ...(p.note ? { note: p.note } : {}), layers: p.layers, colors: p.colors, hatches: p.hatches, xdata: p.xdata, content: p.content,
    ...(p.blocks && p.blocks.length ? { blocks: p.blocks } : {}), ...(p.groups ? { groups: true } : {}), ...(p.dimensions === 'native' ? { dimensions: 'native' } : {}),
  };
}

/** A condition's cell: its values as a comma list; empty: any. */
export const conditionText = (v: string[] | undefined): string => (v ?? []).join(', ');
export const parseCondition = (s: string): string[] => s.split(',').map((x) => x.trim()).filter(Boolean);

/** A row's layer cell: its template, or its fields as `name=value:length` joined by ` | `. */
export function layerText(r: DxfRow): string {
  return r.fields && r.fields.length ? r.fields.map((f) => `${f.name}=${f.value}:${f.length}`).join(' | ') : r.name ?? '';
}

const FIELD = /^\s*([A-Za-z][\w-]*)\s*=\s*(.*):(\d+)\s*$/;

/** A layer cell read back: fields when every part is `name=value:length`, else a template. */
export function parseLayer(s: string): Pick<DxfRow, 'name' | 'fields'> {
  const parts = s.split('|');
  const fields = parts.map((p) => FIELD.exec(p));
  if (s.includes('=') && fields.every((m) => m)) return { fields: fields.map((m) => ({ name: m![1], value: m![2].trim(), length: Number(m![3]) })) };
  return { name: s.trim() };
}

/** The code tables as text: a `[name]` line, then `key = code` lines, a blank line between tables. */
export function tablesText(t: DxfMap['tables']): string {
  return Object.entries(t).map(([name, rows]) => [`[${name}]`, ...Object.entries(rows).map(([k, v]) => `${k} = ${v}`)].join('\n')).join('\n\n');
}

/** The tables read back; a line outside a table, or one without `=`, is named in the error. */
export function parseTables(s: string): DxfMap['tables'] {
  const out: DxfMap['tables'] = {};
  let cur: Record<string, string> | null = null;
  s.split(/\r?\n/).forEach((raw, i) => {
    const line = raw.trim();
    if (!line || line.startsWith('#')) return;
    const head = /^\[(.+)\]$/.exec(line);
    if (head) { cur = out[head[1].trim()] = {}; return; }
    const eq = line.indexOf('=');
    if (!cur || eq < 1) throw new Error(`Line ${i + 1} of the tables: write [table] first, then key = code.`);
    cur[line.slice(0, eq).trim()] = line.slice(eq + 1).trim();
  });
  return out;
}

/** A copy of a built-in (or any) map or profile for the project to edit: an id of its own, „(copy)” after its name. */
export function copyId(id: string, taken: string[]): string {
  let n = `${id}-copy`;
  for (let i = 2; taken.includes(n); i++) n = `${id}-copy-${i}`;
  return n;
}

// ------------------------------------------------------------ files

/** A map as a .lapinmapping file. */
export function mapFileText(m: DxfMap): string {
  return `${JSON.stringify({ app: 'lapin', kind: 'dxf-layers', version: 1, map: mapToJson(m) }, null, 2)}\n`;
}

/** A profile as a .lapinmapping file, with its map (a profile of the project's own map carries it, so the file stands alone). */
export function profileFileText(p: DxfProfile, map?: DxfMap | null): string {
  return `${JSON.stringify({ app: 'lapin', kind: 'dxf-profile', version: 1, profile: profileToJson(p), ...(map ? { map: mapToJson(map) } : {}) }, null, 2)}\n`;
}

/** A .lapinmapping of a DXF map or profile read back; anything else is refused with a sentence. */
export function parseDxfFile(text: string): { map?: DxfMap; profile?: DxfProfile } {
  let o: Record<string, unknown>;
  try { o = JSON.parse(text.replace(/^﻿/, '')) as Record<string, unknown>; } catch { throw new Error('This is not a Lapin mapping file.'); }
  if (!o || o.app !== 'lapin' || (o.kind !== 'dxf-layers' && o.kind !== 'dxf-profile')) throw new Error('This mapping file is not a DXF layer map or export profile.');
  if (typeof o.version === 'number' && o.version > 1) throw new Error('This mapping file is from a newer Lapin.');
  const map = o.map && typeof o.map === 'object' ? mapFromJson(o.map as Record<string, unknown>) : undefined;
  if (map && !map.id) throw new Error('The layer map in the file has no id.');
  if (o.kind === 'dxf-layers') {
    if (!map) throw new Error('The file has no layer map.');
    return { map };
  }
  const p = o.profile as Record<string, unknown> | undefined;
  if (!p || typeof p.id !== 'string' || !p.id) throw new Error('The file has no export profile.');
  const profile: DxfProfile = {
    id: p.id, name: String(p.name ?? p.id), ...(typeof p.note === 'string' ? { note: p.note } : {}), layers: String(p.layers ?? 'classic'),
    colors: p.colors === 'bylayer' || p.colors === 'byentity' ? p.colors : 'hybrid', hatches: p.hatches === 'native' ? 'native' : 'lines',
    xdata: p.xdata === true, content: p.content === 'model' ? 'model' : 'all', blocks: list(p.blocks), groups: p.groups === true,
    ...(p.dimensions === 'native' ? { dimensions: 'native' as const } : {}),
  };
  return { profile, ...(map ? { map } : {}) };
}
