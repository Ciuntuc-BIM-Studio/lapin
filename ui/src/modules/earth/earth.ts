/**
 * Earth buildings, experimental (docs/plan-earth-buildings.md, stage S1): what earth.checks, earth.settings and earth.materials
 * answer, and the pure parts of the interface (a rule's verdict and text, the walls' summary, a technique's indicative values,
 * the indicative wall types). Everything here is indicative; the notice says so wherever results are shown.
 */

/** The notice every earth table, report and colouring carries (the user's decision of 06.12.2026), as the engine words it. */
export const EARTH_NOTICE = 'Experimental. Indicative values and public methods; not a substitute for a design by a qualified engineer; Ciuntuc BIM Studio accepts no responsibility for the results.';

export interface EarthRuleDto { key: string; name: string; value: number | null; unit: string; limit: number | null; kind: 'min' | 'max'; ok: boolean | null; note: string }
export interface EarthCheckDto { key: string; name: string; clause: string; utilisation: number; ok: boolean; done: boolean; combination?: string; combinationName?: string; values: { name: string; value: number; unit: string }[]; note?: string | null }
export interface EarthWallDto {
  id: string; name: string; storeyId: string | null; storey: string | null; materialId: string; material: string; technique: string; direction: string;
  thickness: number; length: number; height: number; rules: EarthRuleDto[]; rulesOk: boolean; checks: EarthCheckDto[];
  utilisation: number | null; governing: { key: string; name: string; clause: string; utilisation: number } | null; ok: boolean; notes: string[];
}
export interface EarthStoreyDto { id: string | null; name: string | null; areaX: number; areaY: number; floor: number; floorSource: string; densityX: number | null; densityY: number | null }
export interface EarthChecksDto { experimental: boolean; indicative: boolean; notice: string; analysis?: boolean; walls: EarthWallDto[]; storeys: EarthStoreyDto[]; notes: string[] }

export interface EarthTechniqueDto { key: string; label: string; structural: boolean; fc: number | null; fcSource: string | null; density: number | null; densitySource: string }
export interface EarthMaterialDto {
  id: string; name: string; technique: string; structural: boolean; fc: number | null; fcSource: string; ft: number; c: number; mu: number; E: number | null; eSource: string;
  density: number; densitySource: string; stabiliser?: string | null; stabiliserPercent?: number | null; strengthClass?: string | null; applicationClass?: string | null; tested: boolean; moisture?: string | null; own: boolean;
}
export interface EarthMaterialsDto { materials: EarthMaterialDto[]; notice: string; techniques: EarthTechniqueDto[] }
export interface EarthSettingsDto {
  project: Record<string, unknown> | null; experimental: boolean; notice: string;
  defaults: { format: string; phiMethod: string; gammaM: number; KE: number; alpha: number; crossWallMin: number };
  formats: string[]; phiMethods: string[];
  numbers: { key: string; min: number; max: number; what: string }[];
  rules: { key: string; label: string; unit: string; max: boolean; min: number; hi: number }[];
  techniques: EarthTechniqueDto[];
}

/** The techniques' names, as the engine's keys say them. */
export const TECHNIQUE_LABEL: Record<string, string> = {
  rammedEarth: 'Rammed earth', adobe: 'Adobe', cob: 'Cob', cseb: 'Compressed earth blocks (CSEB)', lightEarth: 'Light earth', wattleDaub: 'Wattle and daub', earthPlaster: 'Earth plaster',
};
export const FORMAT_LABEL: Record<string, string> = { partialFactors: 'Partial factors (f / γM)', capacityReduction: 'Capacity reduction (φ · f)', allowable: 'Allowable stress (f / FS)' };
export const PHI_LABEL: Record<string, string> = { annexG: 'Elastic buckling (as masonry)', simplified: 'Simplified: a − b (h/t)²', table: 'Your k table' };

/** A rule's verdict as the table writes it: Pass, Fail, or a dash when it has no limit (or nothing to measure). */
export function ruleVerdict(r: Pick<EarthRuleDto, 'ok'>): 'Pass' | 'Fail' | '–' {
  return r.ok == null ? '–' : r.ok ? 'Pass' : 'Fail';
}

/** A rule's measure against its limit: "6.11 ≤ 6", "0.50 m ≥ 0.30 m"; the bond beam yes or no; nothing measured "–". */
export function ruleText(r: Pick<EarthRuleDto, 'key' | 'value' | 'unit' | 'limit' | 'kind'>): string {
  if (r.key === 'bondBeam') return r.value === 1 ? 'yes' : 'no';
  if (r.value == null || !Number.isFinite(r.value)) return '–';
  const u = r.unit ? ` ${r.unit}` : '';
  const v = `${+r.value.toFixed(2)}${u}`;
  return r.limit == null ? v : `${v} ${r.kind === 'max' ? '≤' : '≥'} ${+r.limit.toFixed(3)}${u}`;
}

/** How many walls fail a rule or a check, and the worst utilisation. */
export function earthSummary(walls: readonly EarthWallDto[]): { walls: number; failing: number; worst: number | null } {
  let failing = 0, worst: number | null = null;
  for (const w of walls) {
    if (!w.ok) failing++;
    if (w.utilisation != null && (worst === null || w.utilisation > worst)) worst = w.utilisation;
  }
  return { walls: walls.length, failing, worst };
}

/** A number typed in a field: empty null (the default again), a number (a comma too), anything else undefined (not applied). */
export function parseNumber(text: string): number | null | undefined {
  const s = text.trim().replace(',', '.');
  if (s === '') return null;
  const v = Number(s);
  return Number.isFinite(v) ? v : undefined;
}

/** What a technique's preset sets on a material: its indicative fc (none for a non-structural one) and density, the user's own numbers kept when asked. */
export function presetArgs(t: EarthTechniqueDto, id: string): Record<string, unknown> {
  const a: Record<string, unknown> = { id, technique: t.key, density: t.density };
  if (t.fc != null) a.fc = t.fc;
  return a;
}

/**
 * The indicative wall types (docs/plan-earth-buildings.md S1), as architecture.createWallType takes them: rammed earth on a
 * concrete plinth with a bond beam, adobe with earth plaster, cob, CSEB with lime plaster. Thicknesses in metres.
 */
export function indicativeWallTypes(): Record<string, unknown>[] {
  const layer = (material: string, thickness: number, core = false) => ({ material, thickness, core });
  return [
    {
      name: 'Rammed earth 450 on concrete plinth', layers: [layer('Rammed earth', 0.45, true)],
      zones: [
        { name: 'Plinth', role: 'concrete', height: 0.5, material: 'Concrete C25/30' },
        { name: 'Rammed earth', role: 'masonry', height: 'rest', material: 'Rammed earth' },
        { name: 'Bond beam', role: 'ringBeam', height: 0.2, material: 'Reinforced concrete' },
      ],
    },
    { name: 'Adobe 400 + earth plaster 2 × 20', layers: [layer('Earth plaster', 0.02), layer('Adobe', 0.4, true), layer('Earth plaster', 0.02)] },
    { name: 'Cob 500', layers: [layer('Cob', 0.5, true)] },
    { name: 'CSEB 300 + lime plaster', layers: [layer('Lime plaster', 0.02), layer('CSEB', 0.3, true), layer('Lime plaster', 0.02)] },
  ];
}
