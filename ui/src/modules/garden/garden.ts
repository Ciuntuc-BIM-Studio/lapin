/**
 * The garden module's pure parts: crops as the engine sends them (garden.crops), their names in the interface's language,
 * the library grouped, a bed's zones edited, a crop library file read and written, the grips on a bed's outline or a row's
 * path. Nothing here talks to the engine or the store, so it is tested in vitest.
 */

export const MODULE_ID = 'garden';
export const BED_CLASS = 'LapinGardenBed';
export const LIBRARY_DIALOG = 'garden.library';

export type CropGroup = 'vegetable' | 'herb' | 'flower' | 'field' | 'fruit';
export const GROUPS: readonly CropGroup[] = ['vegetable', 'herb', 'flower', 'field', 'fruit'];
export const GROUP_LABELS: Record<CropGroup, string> = { vegetable: 'Vegetables', herb: 'Herbs', flower: 'Flowers', field: 'Field crops', fruit: 'Fruit' };
export const HABITS = ['vegetable', 'maize', 'flower', 'grain'] as const;
export const HABIT_LABELS: Record<string, string> = { vegetable: 'Leafy plant', maize: 'Maize', flower: 'Flower', grain: 'Sown grain' };
export const FROMS = ['sow', 'transplant', 'plant', 'perennial'] as const;
export const FROM_LABELS: Record<string, string> = { sow: 'from sowing', transplant: 'from transplanting', plant: 'from planting', perennial: 'perennial' };
export const SUNS = ['full', 'partial', 'shade'] as const;
export const SUN_LABELS: Record<string, string> = { full: 'Full sun', partial: 'Partial shade', shade: 'Shade' };
export const FROSTS = ['tender', 'half-hardy', 'hardy'] as const;
export const FROST_LABELS: Record<string, string> = { tender: 'Tender', 'half-hardy': 'Half-hardy', hardy: 'Hardy' };

/** A crop as garden.crops sends it (Crops.ToJson). */
export interface Crop {
  key: string; name: string; ro: string; latin: string | null; family: string; group: CropGroup; habit: string;
  height: number; spread: number; inRow: number; between: number;
  days: number | null; from: string; sun: string; frost: string; phMin: number; phMax: number;
  color: string; bloom: string | null;
  /** Lapin's own (shipped), Lapin's changed by the project (changed), or the project's own (project). */
  source?: 'shipped' | 'changed' | 'project';
}

/** A bed's zone as kept (its `zones`): its crop, its share of the bed's width, its own spacing when it has one. */
export interface Zone { crop: string; share: number; inRow?: number; between?: number }

/** A zone as garden.bed lays it out. */
export interface ZoneOut { crop: string; name: string; ro: string; share: number; inRow: number; between: number; rows: number; plants: number; area: number; length: number; harvest: string | null }
export interface BedSummary {
  id: string; kind: 'bed' | 'row' | 'plot'; plants: number; area: number; angle: number; planted: string | null; zones: ZoneOut[];
  /** Under a greenhouse (its middle inside the footprint): worked out by the engine, never stored. */
  protected?: boolean; cover?: { id: string; name: string } | null;
}

/** A crop's name in the interface's language: its Romanian name in Romanian, else its English one. */
export function cropName(c: Pick<Crop, 'name' | 'ro'>, lang: string): string {
  return lang === 'ro' && c.ro ? c.ro : c.name;
}

/** The library by group, in the groups' order, each by name in the language. */
export function groupCrops(crops: readonly Crop[], lang: string): [CropGroup, Crop[]][] {
  const out: [CropGroup, Crop[]][] = [];
  for (const g of GROUPS) {
    const list = crops.filter((c) => (GROUPS.includes(c.group) ? c.group : 'vegetable') === g)
      .sort((a, b) => cropName(a, lang).localeCompare(cropName(b, lang), lang));
    if (list.length) out.push([g, list]);
  }
  return out;
}

/** Crops whose name (either language), Latin name or family has every word of `text`. */
export function searchCrops(crops: readonly Crop[], text: string): Crop[] {
  const words = text.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').split(/\s+/).filter(Boolean);
  if (!words.length) return [...crops];
  const flat = (s: string | null) => (s ?? '').toLowerCase().normalize('NFD').replace(/\p{M}/gu, '');
  return crops.filter((c) => { const hay = `${flat(c.name)} ${flat(c.ro)} ${flat(c.latin)} ${flat(c.family)}`; return words.every((w) => hay.includes(w)); });
}

/** The zones kept on a bed (its props), at least one. */
export function zonesOf(props: Record<string, unknown>): Zone[] {
  const raw = Array.isArray(props.zones) ? props.zones as Record<string, unknown>[] : [];
  const z = raw.filter((x) => x && typeof x.crop === 'string' && x.crop).map((x) => ({
    crop: String(x.crop), share: typeof x.share === 'number' && x.share > 0 ? x.share : 1,
    ...(typeof x.inRow === 'number' ? { inRow: x.inRow } : {}), ...(typeof x.between === 'number' ? { between: x.between } : {}),
  }));
  return z.length ? z : [{ crop: 'lettuce', share: 1 }];
}

/** A zone changed (its crop, share or spacing); a spacing set to null goes back to its crop's. A new crop drops the old crop's spacing. */
export function setZone(zones: readonly Zone[], i: number, change: { crop?: string; share?: number; inRow?: number | null; between?: number | null }): Zone[] {
  return zones.map((z, k) => {
    if (k !== i) return z;
    const next: Zone = { ...z };
    if (change.crop && change.crop !== z.crop) { next.crop = change.crop; delete next.inRow; delete next.between; }
    if (change.share !== undefined && change.share > 0) next.share = change.share;
    for (const f of ['inRow', 'between'] as const) {
      const v = change[f];
      if (v === null) delete next[f];
      else if (typeof v === 'number' && v >= 0.01) next[f] = v;
    }
    return next;
  });
}

/** Another zone beside the last, as wide as the average one, of `crop`. */
export function addZone(zones: readonly Zone[], crop: string): Zone[] {
  const avg = zones.length ? zones.reduce((a, z) => a + z.share, 0) / zones.length : 1;
  return [...zones, { crop, share: Math.round(avg * 1000) / 1000 || 1 }];
}

/** A zone taken out (the last one stays). */
export function removeZone(zones: readonly Zone[], i: number): Zone[] {
  return zones.length <= 1 ? [...zones] : zones.filter((_, k) => k !== i);
}

/** A share as a percentage of the bed's width. */
export function sharePercent(zones: readonly Zone[], i: number): number {
  const total = zones.reduce((a, z) => a + z.share, 0);
  return total > 0 ? Math.round((zones[i].share / total) * 1000) / 10 : 0;
}

/** A count with thin spaces between thousands (12 500), the way the panel shows plants. */
export const countText = (n: number): string => Math.round(n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, ' ');

/** An area: m² with one or two decimals below 100, whole above; hectares from 10 000 m². */
export function areaText(m2: number): string {
  if (m2 >= 10000) return `${(m2 / 10000).toFixed(2)} ha`;
  return `${m2 < 100 ? Math.round(m2 * 100) / 100 : Math.round(m2)} m²`;
}

/** The format of a crop library file (Export… / Import… in the library). */
export const LIBRARY_FORMAT = 'lapin-garden-crops';

/** The project's own crops and its changes to Lapin's, as a file another project or computer can read. */
export function writeLibrary(crops: readonly Crop[]): string {
  const own = crops.filter((c) => c.source === 'project' || c.source === 'changed').map(({ source: _s, ...c }) => c);
  return JSON.stringify({ format: LIBRARY_FORMAT, version: 1, indicative: true, crops: own }, null, 2) + '\n';
}

/** A crop library file read: its crops (each with a name at least), or the reason it cannot be read. */
export function readLibrary(text: string): { crops: Record<string, unknown>[] } | { error: string } {
  let data: unknown;
  try { data = JSON.parse(text); } catch { return { error: 'This is not a crop library file (it is not JSON).' }; }
  const d = data as { format?: unknown; version?: unknown; crops?: unknown };
  if (!d || d.format !== LIBRARY_FORMAT) return { error: 'This is not a crop library file.' };
  if (typeof d.version !== 'number' || d.version > 1) return { error: 'This crop library file is from a newer Lapin.' };
  if (!Array.isArray(d.crops)) return { error: 'This crop library file has no crops.' };
  const crops = d.crops.filter((c): c is Record<string, unknown> => !!c && typeof c === 'object' && typeof (c as { name?: unknown }).name === 'string' && !!(c as { name: string }).name.trim());
  if (!crops.length) return { error: 'This crop library file has no crops.' };
  return { crops };
}

export interface Pt { x: number; y: number }

/** A bed's points (its outline, or a row's path) from its props. */
export function pointsOf(props: Record<string, unknown>, kind: string): Pt[] {
  const raw = kind === 'row' ? props.path : props.contour;
  return Array.isArray(raw) ? (raw as unknown[]).filter((p): p is number[] => Array.isArray(p) && p.length >= 2).map((p) => ({ x: Number(p[0]), y: Number(p[1]) })) : [];
}

/** The engine's form of points. */
export const pairs = (pts: readonly Pt[]): number[][] => pts.map((p) => [p.x, p.y]);

/** What dragging a bed's vertex to `to` sends (garden.updateBed); a Ctrl-click on a vertex takes it out while enough are left. */
export function vertexGrips(id: string, kind: string, pts: readonly Pt[]): { key: string; at: Pt; step: (to: Pt) => { command: string; args: Record<string, unknown> }; remove?: () => { command: string; args: Record<string, unknown> } | null }[] {
  const min = kind === 'row' ? 2 : 3;
  return pts.map((p, i) => ({
    key: `v${i}`,
    at: p,
    step: (to: Pt) => ({ command: 'garden.updateBed', args: { id, points: pairs(pts.map((q, k) => (k === i ? to : q))) } }),
    remove: () => (pts.length > min ? { command: 'garden.updateBed', args: { id, points: pairs(pts.filter((_, k) => k !== i)) } } : null),
  }));
}

/** The first harvest's date in a few words (2027-06-09 → 9 Jun 2027), in the language. */
export function dateText(iso: string | null, lang: string): string {
  if (!iso) return '—';
  const d = new Date(`${iso}T00:00:00Z`);
  if (Number.isNaN(d.getTime())) return iso;
  try { return d.toLocaleDateString(lang, { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' }); } catch { return iso; }
}
