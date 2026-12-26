/**
 * Structural analysis, stage S4 (docs/plan-fem.md §12.7): the pure parts of the design checks' interface: the engine's reports
 * (analysis.checks, .check, .walls, .designOptions), the members grouped by the element they belong to, the utilisation's colour
 * and text, the masonry walls' table, and the design values typed in the properties. Indicative, as everything here.
 */

export interface GoverningDto { key: string; name: string; clause: string; combination: string; combinationName: string; utilisation: number }
/** One axis' buckling length (docs/plan-fem.md §14.24): the one used (m), where it came from, and both candidates. */
export interface LengthAxisDto { used: number | null; source: 'given' | 'k' | 'restraints' | 'alpha' | string; how: string; kL: number; alpha?: number | null; alphaCr?: number | null; mode?: number | null }
export interface LengthsDto { fromAlpha: boolean; informative: boolean; combination?: string; combinationName?: string; y: LengthAxisDto; z: LengthAxisDto }
export interface CheckedDto {
  id: string; sourceId: string; name: string; material: string; grade?: string; kind: string; storeyId?: string | null;
  utilisation: number | null; ok: boolean; done?: boolean; governing?: GoverningDto | null; lengths?: LengthsDto | null;
  /** The standard the bar was checked by (docs/plan-aci-aisc.md §2): SR EN 1992-1-1, ACI CODE-318-25, SR EN 1993-1-1, ANSI/AISC 360-22… */
  standard?: string | null;
}
/** A design standard the project may take for a material (docs/plan-aci-aisc.md §2). */
export interface DesignStandardDto { key: string; material: string; label: string; edition: string; checks: string; notChecked: string }
export interface ReinforcementLayersDto { asxBottom: number; asyBottom: number; asxTop: number; asyTop: number }
export interface SurfaceCheckedDto extends CheckedDto { reinforcement?: ReinforcementLayersDto | null }
/** One of the project's best practices against the design (docs/plan-fem.md §12.12): advisory, never a mandatory check. */
export interface BestPracticeDto {
  key: string; name: string; source?: string | null; elementId: string; elementName: string;
  /** No value, and no verdict, where the element gives none to read: the lever arm where As,min governs (`notMeasured` says why). */
  value: number | null; limit: number; ok: boolean | null; notMeasured?: string | null; combination?: string | null; combinationName?: string | null;
}
/**
 * What a listed practice reads and what it leaves out (docs/plan-fem.md §12.12): said on every run, so that a table of passes
 * is never taken for a verdict on the elements the practice does not read yet (issue #185).
 */
export interface BestPracticeScopeDto { key: string; name: string; measured: string; notMeasured: string }
export interface ChecksDto {
  ok: boolean; indicative: boolean; ms?: number; members: CheckedDto[]; surfaces: SurfaceCheckedDto[]; walls: CheckedDto[]; notes: string[];
  /** The pad and strip footings (EN 1992-1-1 9.8.2); none from an older engine. */
  footings?: CheckedDto[];
  /** EN 1992-1-1 5.8.3.3 in X and in Y, for a building with concrete walls; none from an older engine. */
  globalSecondOrder?: SwayDto[];
  /** The standards the run took for concrete and steel. */
  standards?: { concrete: DesignStandardDto; steel: DesignStandardDto };
  /** What a module's walls must carry wherever they are shown (the experimental earth module's notice); none from an older engine. */
  notices?: string[];
  /** The practices the project's rule pack lists, and each against the design; none when it lists none. */
  bestPracticeRules?: number; bestPractices?: BestPracticeDto[]; bestPracticeScope?: BestPracticeScopeDto[];
}

export interface CheckValueDto { name: string; value: number; unit: string }
export interface CheckLineDto {
  key: string; name: string; clause: string; utilisation: number | null; ok: boolean; done?: boolean;
  combination?: string; combinationName?: string; x?: number; values?: CheckValueDto[]; note?: string;
}
/** Whether the building's global second-order effects may be ignored along one plan direction (eq. 5.18). */
export interface SwayDto extends CheckLineDto { direction: 'X' | 'Y' }
export type SwayVerdict = 'May be ignored' | 'May not be ignored' | 'Not verified';
export interface SwayRow { direction: 'X' | 'Y'; load: string; limit: string; limitUncracked: string; storeys: string; height: string; stiffness: string; utilisation: number | null; verdict: SwayVerdict }

/** The rows as the table writes them: kN, m and MN·m², a dash where a row not verified has no value. */
export function swayRows(rows: readonly SwayDto[]): SwayRow[] {
  return rows.map((r) => {
    const value = (name: string, digits: number): string => num(r.values?.find((v) => v.name === name)?.value, digits);
    const done = r.done !== false;
    return {
      direction: r.direction, load: value('FV,Ed', 0), limit: value('FV,lim', 0), limitUncracked: value('FV,lim uncracked', 0),
      storeys: value('ns', 0), height: value('L', 2), stiffness: value('ΣEcdIc', 0),
      utilisation: done ? r.utilisation : null, verdict: !done ? 'Not verified' : r.ok ? 'May be ignored' : 'May not be ignored',
    };
  });
}

export interface BarReinforcementDto { bottom?: number; top?: number; total?: number; stirrups?: number; side?: number; unit?: string }
/** A footing's bottom steel each way (cm², whole bars of the project's diameter): a strip's is across it, per metre of its run. */
export interface FootingReinforcementDto { asL: number; asB: number; barsL: number; barsB: number; unit?: string }
export interface ElementCheckDto extends CheckedDto {
  checks: CheckLineDto[]; notes?: string[]; reinforcement?: BarReinforcementDto | ReinforcementLayersDto | FootingReinforcementDto | null;
  /** A flat slab's virtual frames (a level concrete slab on columns, not a two-way slab on beams). */
  frames?: FlatSlabFramesDto | null;
}
/** One strip of a virtual frame's section: its width (m), moment (kN·m/m) and steel (cm²/m). */
export interface FrameStripDto { width: number; m: number; as: number }
/** A support (numbered from 1) or the span after it: the total moment (kN·m), the strips', and at interior supports the steel over the column (cm²/m) within halfWidth (m) of its line; limit/over: what an edge column takes (kN·m). */
export interface FrameSectionDto {
  kind: 'exterior' | 'interior' | 'span'; support: number; total: number; column: FrameStripDto; middle: FrameStripDto;
  concentrated: number | null; halfWidth: number | null; limit: number | null; over: number | null;
}
export interface FlatSlabFramesDto {
  p: number; combination: string; combinationName: string; spanish: boolean; walls: boolean; unevenSpans: boolean; reason: 'grid' | null;
  frames: { axis: 'x' | 'y'; line: number; lines: number; width: number; spans: number[]; sections: FrameSectionDto[] }[];
}
export interface ElementChecksDto { id: string; indicative: boolean; members: ElementCheckDto[]; surfaces: ElementCheckDto[]; walls: ElementCheckDto[]; footings?: ElementCheckDto[] }

/** What analysis.check answered, kept with the id it was asked for. */
export interface AskedChecks { id: string; data: ElementChecksDto | null; asked: boolean }
/** The answer for this element: another element's answer, still held while this one's is on its way, is none. */
export function checksOf(state: AskedChecks, id: string): { data: ElementChecksDto | null; asked: boolean } {
  return state.id === id ? { data: state.data, asked: state.asked } : { data: null, asked: false };
}

export interface WallForceDto { value: number; combination?: string; combinationName?: string }
export interface WallDto {
  id: string; sourceId: string; name: string; direction: 'X' | 'Y' | '–' | string; length: number; thickness: number; height: number;
  utilisation: number | null; governing?: GoverningDto | null;
  N: WallForceDto; V: WallForceDto; M: WallForceDto; mOut?: number; NRd: number; NRdMiddle?: number; VRd: number; MRd: number;
  utilisations?: Record<string, number>;
}
export interface WallSumDto { walls: number; V: number; VRd: number; area: number }
export interface WallStoreyDto { id: string; name: string; walls: WallDto[]; sums: Record<string, WallSumDto> }
export interface WallsDto { ok: boolean; indicative: boolean; storeys: WallStoreyDto[]; notes: string[] }

export interface DesignOptionsDto {
  project: Record<string, number | string> | null;
  /** The steel the project's bars take, and the fyk the rules give it (Pa; null: none known), for "fyk from the bars' steel". */
  steel?: string; steelFyk?: number | null;
  defaults: { serviceClass: number; cover: number; footingCover: number; fireResistance: number; bar: number; stirrup: number; fyk: number; fvk0: number; gammaM: number; gammaC: number; gammaS: number; alphaCc: number; gammaM0: number; gammaM1: number; gammaM2: number; gammaMSeismic: number; timberInst: number; timberFin: number; workingLife?: number; aggregate?: number; coverDurability?: number; coverFrom?: string; coverControl?: string; concreteQuality?: string; steelInteraction?: string; snowDuration?: string; bucklingLengths?: string; bracing?: string; concreteNdp?: string; steelNdp?: string; timberNdp?: string; concreteStandard?: string; steelStandard?: string; exposureClass?: string };
  /** The standards a project may take, each material's Eurocode first (the default). */
  standards?: DesignStandardDto[];
  systems: string[];
  bucklingLengths?: string[];
  /** Whether a concrete column is braced, for its effective length (EN 1992-1-1 5.8.3.2): auto, braced or unbraced. */
  bracing?: string[];
  /** The concrete exposure classes a project may name: the crack-width limit wmax is read by them (EN 1992-1-1 Table 7.1N). */
  exposureClass?: string[];
  /** Where the concrete cover comes from (the project's cover, or EN 1992-1-1 4.4.1's), the execution control that sets Δcdev and the concrete's quality control (Table 4.3N). */
  coverFrom?: string[]; coverControl?: string[]; concreteQuality?: string[];
  /** The concrete NDP profiles a project may name: the recommended one, its rule pack's, then the code's (§12.13). */
  concreteNdp?: string[];
  /** The profile a project takes when it names none (the engine's own values); the list's empty choice says so. */
  concreteNdpFallback?: string;
  /** The steel and timber NDP profiles a project may name, and the one it takes when it names none (decision 1410). */
  steelNdp?: string[];
  steelNdpFallback?: string;
  timberNdp?: string[];
  timberNdpFallback?: string;
}

// ── The buckling lengths (k·L or from αcr) ──

/** A length in metres, two decimals; nothing → "–". */
export function formatLength(v: number | null | undefined): string {
  return v == null || !Number.isFinite(v) ? '–' : v.toFixed(2);
}

/** The small marker of where a used length came from: "αcr", "5.8.3.2" (the end restraints), "k" or "given". */
export function lengthSource(a: Pick<LengthAxisDto, 'source'>): string {
  return a.source === 'alpha' ? 'αcr' : a.source === 'restraints' ? '5.8.3.2' : a.source === 'given' ? 'given' : 'k';
}

/** One axis as the tooltip tells it: k·L, the αcr one (with αcr and the mode), the one used and why. */
export function lengthAxisText(name: string, a: LengthAxisDto): string {
  const alpha = a.alpha != null && Number.isFinite(a.alpha)
    ? `${formatLength(a.alpha)} m (αcr = ${a.alphaCr != null ? +a.alphaCr.toFixed(2) : '–'}${a.mode != null ? `, mode ${a.mode}` : ''})` : '–';
  return `${name}: k·L = ${formatLength(a.kL)} m · αcr ${alpha} · used ${formatLength(a.used)} m (${lengthSource(a)})${a.how ? `\n${a.how}` : ''}`;
}

/** The tooltip of a lengths cell: both axes. */
export const lengthsTitle = (l: LengthsDto): string => `${lengthAxisText('y-y', l.y)}\n${lengthAxisText('z-z', l.z)}`;

// ── The project's best practices ──

/** A practice's verdict as the checklist words it: none where nothing was measured (As,min governs), never a Fail. */
export function practiceVerdict(ok: boolean | null | undefined): 'Pass' | 'Fail' | 'Not measured' {
  return ok == null ? 'Not measured' : ok ? 'Pass' : 'Fail';
}

/** The practices of the elements the filters leave shown: a practice of a bar the material or storey filter hides is hidden too. */
export function practicesFor(rows: BestPracticeDto[], shown: Set<string>): BestPracticeDto[] {
  return rows.filter((r) => shown.has(r.elementId));
}

/** A practice's value against its limit, three decimals: "0.972 ≤ 0.950"; with no value, why (the engine's words). */
export function practiceText(r: Pick<BestPracticeDto, 'value' | 'limit' | 'notMeasured'>): string {
  return r.value == null ? (r.notMeasured ?? 'Not measured') : `${r.value.toFixed(3)} ≤ ${r.limit.toFixed(3)}`;
}

/**
 * The line under the practice table, one for each practice the pack lists: what it reads and what it does not read yet, whether
 * the rows pass or not (issue #185). A Pass covers the rows listed and nothing else, which the caller says once after these.
 */
export function practiceScopeLines(scope: BestPracticeScopeDto[] | undefined): string[] {
  return (scope ?? []).map((s) => `${s.name} is read on ${s.measured} only. Not measured yet: ${s.notMeasured}.`);
}

// ── The utilisation: its text and its colour ──

/** 0.847 → "0.85"; nothing checked → "–". */
export function formatUtilisation(u: number | null | undefined): string {
  if (u == null || !Number.isFinite(u)) return '–';
  return u >= 10 ? '>10' : u.toFixed(2);
}

/** The colour of a utilisation: 0 green to 1 orange (through yellow), above 1 red, not checked grey. */
export function utilisationColour(u: number | null | undefined): string {
  if (u == null || !Number.isFinite(u)) return '#9aa0a6';
  if (u > 1) return '#d9202c';
  const hue = 120 - 85 * Math.max(0, u); // 120° green → 35° orange
  return `hsl(${hue.toFixed(0)}, 70%, 42%)`;
}

/** The legend's steps, from 0 to 1 and then over 1. */
export const UTILISATION_STEPS = [0, 0.25, 0.5, 0.75, 1] as const;

/** A checked one with nothing it could check is grey; what was not done is not "ok". */
export const isChecked = (c: Pick<CheckedDto, 'utilisation' | 'done'>): boolean => c.utilisation != null && c.done !== false;

// ── The members, by the element they belong to ──

export interface ElementRow {
  sourceId: string; name: string; material: string; grade: string; kind: string; storeyId: string | null; pieces: number;
  utilisation: number | null; ok: boolean; governing: GoverningDto | null; lengths: LengthsDto | null;
  /** The standard it was checked by; none from an older engine. */
  standard?: string;
}

/** Pieces of the analytical model share their element's id (sourceId): one row an element, its worst piece's utilisation, the worst
 * first, the unchecked last. A concrete column's piece with no axial check leaves its element unchecked, unless another piece fails. */
export function groupBySource(members: readonly CheckedDto[]): ElementRow[] {
  const by = new Map<string, ElementRow>();
  const open = new Map<string, CheckedDto>();
  for (const m of members) {
    const u = isChecked(m) ? m.utilisation : null;
    if (m.done === false && m.governing?.key === 'concrete.column') open.set(m.sourceId, m);
    const row = by.get(m.sourceId);
    if (!row) {
      by.set(m.sourceId, { sourceId: m.sourceId, name: m.name, material: m.material, grade: m.grade ?? '', kind: m.kind, storeyId: m.storeyId ?? null, pieces: 1, utilisation: u, ok: m.ok, governing: m.governing ?? null, lengths: m.lengths ?? null, standard: m.standard ?? undefined });
      continue;
    }
    row.pieces++;
    row.ok = row.ok && m.ok;
    if (u !== null && (row.utilisation === null || u > row.utilisation)) { row.utilisation = u; row.governing = m.governing ?? row.governing; row.lengths = m.lengths ?? row.lengths; }
    else if (!row.lengths && m.lengths) row.lengths = m.lengths;
  }
  for (const [sourceId, m] of open) {
    const row = by.get(sourceId)!;
    // Not the rounded utilisation: a piece just over 1 is sent as 1.
    if (!row.ok) continue;
    row.utilisation = null;
    row.governing = m.governing ?? null;
    row.lengths = m.lengths ?? row.lengths;
  }
  return [...by.values()].sort((a, b) => (b.utilisation ?? -1) - (a.utilisation ?? -1) || a.name.localeCompare(b.name));
}

export const MATERIALS = ['steel', 'concrete', 'timber', 'masonry'] as const;
export const MATERIAL_LABEL: Record<string, string> = { steel: 'Steel', concrete: 'Concrete', timber: 'Timber', masonry: 'Masonry' };

/** The rows kept by a material and a storey ('' keeps all). */
export function filterRows<T extends { material: string; storeyId?: string | null }>(rows: readonly T[], material: string, storeyId: string): T[] {
  return rows.filter((r) => (!material || r.material === material) && (!storeyId || r.storeyId === storeyId));
}

/** The storeys the checked ones stand on, in the order met, with their names from `names`. */
export function storeysOf(rows: readonly { storeyId?: string | null }[], names: ReadonlyMap<string, string>): { id: string; name: string }[] {
  const ids = [...new Set(rows.map((r) => r.storeyId).filter((x): x is string => !!x))];
  return ids.map((id) => ({ id, name: names.get(id) ?? id }));
}

/** How many of the rows are over 1, and the worst. */
export function summary(rows: readonly { utilisation: number | null }[]): { checked: number; over: number; worst: number | null } {
  let checked = 0, over = 0, worst: number | null = null;
  for (const r of rows) {
    if (r.utilisation == null) continue;
    checked++;
    if (r.utilisation > 1) over++;
    if (worst === null || r.utilisation > worst) worst = r.utilisation;
  }
  return { checked, over, worst };
}

/** An element's utilisation for colouring (the worst of its pieces), by its id; slabs, walls, footings and bars alike. */
export function utilisationBySource(c: ChecksDto): Map<string, number | null> {
  return new Map(groupBySource([...c.members, ...c.surfaces, ...c.walls, ...(c.footings ?? [])]).map((r) => [r.sourceId, r.utilisation]));
}

// ── The slabs' and walls' reinforcement ──

export const LAYERS = ['asxBottom', 'asyBottom', 'asxTop', 'asyTop'] as const;
export type Layer = typeof LAYERS[number];
export const LAYER_LABEL: Record<Layer, string> = { asxBottom: 'Bottom x', asyBottom: 'Bottom y', asxTop: 'Top x', asyTop: 'Top y' };

export interface SurfaceRow extends ElementRow { surfaceKind: string; layers: ReinforcementLayersDto | null }

/**
 * A footing's bottom steel as rows: bars and area each way, the whole bars and the area they must give; a strip has the one across
 * it, per metre of its run. The label is short for the narrow panel; the title says the way in full.
 */
export function footingReinforcementText(r: FootingReinforcementDto, kind: string): { label: string; value: string; title: string }[] {
  const way = (label: string, title: string, bars: number, area: number, unit: string) => (
    bars > 0 ? [{ label, title, value: `${bars} bars${unit} · ${formatArea(area)} cm²${unit} required` }] : []);
  return kind === 'strip'
    ? way('Bottom bars', 'Bottom bars across the strip (per metre)', r.barsB, r.asB, '/m')
    : [...way('Bottom bars (L)', 'Bottom bars along the length (L)', r.barsL, r.asL, ''), ...way('Bottom bars (B)', 'Bottom bars along the width (B)', r.barsB, r.asB, '')];
}

/** The slabs and walls by element: the largest required area of each layer over their pieces (cm²/m). */
export function surfaceRows(surfaces: readonly SurfaceCheckedDto[]): SurfaceRow[] {
  const rows = groupBySource(surfaces) as SurfaceRow[];
  const by = new Map<string, SurfaceCheckedDto[]>();
  for (const s of surfaces) by.set(s.sourceId, [...(by.get(s.sourceId) ?? []), s]);
  for (const r of rows) {
    const mine = by.get(r.sourceId) ?? [];
    r.surfaceKind = mine[0]?.kind ?? '';
    const withRebar = mine.filter((s) => s.reinforcement);
    r.layers = withRebar.length === 0 ? null : {
      asxBottom: Math.max(...withRebar.map((s) => s.reinforcement!.asxBottom)), asyBottom: Math.max(...withRebar.map((s) => s.reinforcement!.asyBottom)),
      asxTop: Math.max(...withRebar.map((s) => s.reinforcement!.asxTop)), asyTop: Math.max(...withRebar.map((s) => s.reinforcement!.asyTop)),
    };
  }
  return rows;
}

/** An area in cm² (or cm²/m), two decimals up to 10, then one; nothing → "–". */
export function formatArea(a: number | null | undefined): string {
  if (a == null || !Number.isFinite(a)) return '–';
  return a < 10 ? a.toFixed(2) : a.toFixed(1);
}

// ── The masonry walls' table, per storey ──

export interface WallRow {
  id: string; sourceId: string; name: string; direction: string; length: string; thickness: string;
  N: string; V: string; M: string; nTitle: string; vTitle: string; mTitle: string; NRd: string; VRd: string; MRd: string;
  utilisation: number | null; governing: string;
}
export interface WallSumRow { direction: string; walls: number; V: string; VRd: string; area: string }

const num = (v: number | null | undefined, digits = 1): string => (v == null || !Number.isFinite(v) ? '–' : v.toFixed(digits));
const combo = (f: WallForceDto | undefined): string => f?.combinationName || f?.combination || '';

/** A storey's walls as the table writes them (kN, kN·m, m), the worst first. */
export function wallRows(storey: WallStoreyDto): WallRow[] {
  return [...storey.walls].sort((a, b) => (b.utilisation ?? -1) - (a.utilisation ?? -1) || a.name.localeCompare(b.name)).map((w) => ({
    id: w.id, sourceId: w.sourceId, name: w.name, direction: w.direction, length: num(w.length, 2), thickness: num(w.thickness, 2),
    N: num(w.N?.value), V: num(w.V?.value), M: num(w.M?.value), nTitle: combo(w.N), vTitle: combo(w.V), mTitle: combo(w.M),
    NRd: num(w.NRd), VRd: num(w.VRd), MRd: num(w.MRd), utilisation: w.utilisation ?? null,
    governing: w.governing ? `${w.governing.name}${w.governing.clause ? ` (${w.governing.clause})` : ''}` : '',
  }));
}

/** The sums per direction of a storey: ΣV against ΣVRd, only the directions that have walls. */
export function wallSums(storey: WallStoreyDto): WallSumRow[] {
  return (['X', 'Y'] as const).flatMap((d) => {
    const s = storey.sums?.[d];
    return s && s.walls > 0 ? [{ direction: d, walls: s.walls, V: num(s.V), VRd: num(s.VRd), area: num(s.area, 2) }] : [];
  });
}

// ── An element's checks, in its properties ──

/** The values of a check as one line: "NEd = 120.5 kN · NRd = 340 kN". */
export function valuesText(values: readonly CheckValueDto[] | undefined): string {
  return (values ?? []).map((v) => `${v.name} = ${Number.isFinite(v.value) ? +v.value.toPrecision(4) : '–'}${v.unit ? ` ${v.unit}` : ''}`).join(' · ');
}

/** The required reinforcement of a bar as lines of text, only what the engine gave. */
export function barReinforcementText(r: BarReinforcementDto): { label: string; value: string }[] {
  const u = r.unit ?? 'cm²';
  const out: { label: string; value: string }[] = [];
  const add = (label: string, v: number | undefined, unit = u) => { if (v != null && Number.isFinite(v)) out.push({ label, value: `${formatArea(v)} ${unit}` }); };
  add('Bottom', r.bottom); add('Top', r.top); add('Total', r.total); add('Side', r.side);
  add('Stirrups', r.stirrups, `${u}/m`);
  return out;
}

// ── The design values ──

export interface OwnDesign { ky?: number; kz?: number; lcrY?: number; lcrZ?: number; llt?: number; cb?: number; serviceClass?: number; fireResistance?: number; system?: string; partitions?: string; timberInst?: number; timberFin?: number; bucklingLengths?: string; bracing?: string; ribSpacing?: number; ribWidth?: number; ribFlange?: number; ribAngle?: number; ribSpan?: number; ribTransverse?: number; ribBlocks?: string; ribWays?: string; ribSpacing2?: number; ribWidth2?: number; ribSpan2?: number; jointSurface?: string; jointWidth?: number }

/** The element's own design values as the attribute holds them (anything else dropped). */
export function ownDesign(attr: unknown): OwnDesign {
  if (!attr || typeof attr !== 'object') return {};
  const a = attr as Record<string, unknown>;
  const n = (k: string): number | undefined => (typeof a[k] === 'number' && Number.isFinite(a[k]) ? (a[k] as number) : undefined);
  return { ky: n('ky'), kz: n('kz'), lcrY: n('lcrY'), lcrZ: n('lcrZ'), llt: n('llt'), cb: n('cb'), serviceClass: n('serviceClass'), fireResistance: n('fireResistance'), system: typeof a.system === 'string' ? a.system : undefined, partitions: typeof a.partitions === 'string' ? a.partitions : undefined, timberInst: n('timberInst'), timberFin: n('timberFin'), bucklingLengths: typeof a.bucklingLengths === 'string' ? a.bucklingLengths : undefined,
    bracing: typeof a.bracing === 'string' ? a.bracing : undefined,
    ribSpacing: n('ribSpacing'), ribWidth: n('ribWidth'), ribFlange: n('ribFlange'), ribAngle: n('ribAngle'), ribSpan: n('ribSpan'), ribTransverse: n('ribTransverse'), ribBlocks: typeof a.ribBlocks === 'string' ? a.ribBlocks : undefined,
    ribWays: typeof a.ribWays === 'string' ? a.ribWays : undefined, ribSpacing2: n('ribSpacing2'), ribWidth2: n('ribWidth2'), ribSpan2: n('ribSpan2'),
    jointSurface: typeof a.jointSurface === 'string' ? a.jointSurface : undefined, jointWidth: n('jointWidth') };
}

/** A number typed: empty is null (the default again), a number as typed (a comma too), anything else undefined (not applied). */
export function parseDesignValue(text: string): number | null | undefined {
  const s = text.trim().replace(',', '.');
  if (s === '') return null;
  const v = Number(s);
  return Number.isFinite(v) ? v : undefined;
}

/** A concrete beam's joint surfaces (EN 1992-1-1 6.2.5(2)), by analysis.setDesign's words, from the smoothest. */
export const JOINT_LABEL: Record<string, string> = { verySmooth: 'Very smooth surface', smooth: 'Smooth surface', rough: 'Rough surface', indented: 'Indented surface' };

/** A typed joint width: as {@link parseDesignValue}, with a number outside what analysis.setDesign takes (0.05 to 3 m) not applied. */
export function parseJointWidth(text: string): number | null | undefined {
  const v = parseDesignValue(text);
  return v == null || (v >= 0.05 && v <= 3) ? v : undefined;
}

/** The range of each rib value of a slab that analysis.setDesign takes (DesignSettings.Numbers); the engine refuses a number outside it. */
export const RIB_RANGE = {
  ribSpacing: [0.1, 3], ribWidth: [0.02, 1], ribFlange: [0.02, 0.5], ribAngle: [0, 180], ribSpan: [0.5, 50], ribTransverse: [0.1, 50],
  ribSpacing2: [0.1, 3], ribWidth2: [0.02, 1], ribSpan2: [0.5, 50],
} as const;
export type RibKey = keyof typeof RIB_RANGE;

/** A typed rib value: as {@link parseDesignValue}, with a number outside the engine's range not applied (undefined), so the field goes back to its saved value. */
export function parseRibValue(key: RibKey, text: string): number | null | undefined {
  const v = parseDesignValue(text);
  if (v == null) return v;
  const [min, max] = RIB_RANGE[key];
  return v >= min && v <= max ? v : undefined;
}

/** The range of the fire resistance R (minutes) that analysis.setDesign takes (DesignSettings.Numbers); the engine refuses a number outside it. */
export const FIRE_RANGE = [0, 240] as const;

/**
 * A typed fire resistance R, in whole minutes: as {@link parseDesignValue}, with a number outside the engine's range, or one with a
 * fraction, not applied (undefined), so the field goes back to its saved value. The project's field shows 4 significant digits,
 * which holds a whole number of minutes up to 240 exactly and would hide a fraction.
 */
export function parseFireResistance(text: string): number | null | undefined {
  const v = parseDesignValue(text);
  if (v == null) return v;
  return Number.isInteger(v) && v >= FIRE_RANGE[0] && v <= FIRE_RANGE[1] ? v : undefined;
}

export const SYSTEM_LABEL: Record<string, string> = {
  simple: 'Simply supported', end: 'End span', interior: 'Interior span', cantilever: 'Cantilever', flat: 'Flat slab',
};
/** The classes, beyond the bars, whose properties list their design checks: slabs, walls and footings. */
export const DESIGN_CLASSES = ['IfcSlab', 'IfcWall', 'IfcWallStandardCase', 'IfcFooting'] as const;

/** The project's design values as the fields write them (mm, MPa) and back (m, Pa). */
export const PROJECT_FIELDS = [
  { key: 'cover', label: 'Cover (mm)', scale: 1000, title: 'The concrete cover to the stirrups' },
  { key: 'workingLife', label: 'Working life (years)', scale: 1, title: "The design working life (10 to 200 years) that EN 1992-1-1 Table 4.3N's structural class reads when the cover comes from the design: 100 years or more raises the class by two (50 by default)" },
  { key: 'aggregate', label: 'Aggregate (mm)', scale: 1000, title: "The nominal maximum aggregate size (EN 1992-1-1 4.4.1.2(3)): over the recommended 32 mm the bond cover cmin,b is 5 mm more (the concrete NDP profile can give other values); empty reads none" },
  { key: 'coverDurability', label: 'cmin,dur (mm)', scale: 1000, title: "The durability cover cmin,dur as you give it, in place of Table 4.4N's: needed under a national annex whose own table Lapin does not hold (the Spanish profile), and for exposure classes with no column (XA)" },
  { key: 'footingCover', label: 'Footing cover (mm)', scale: 1000, title: "The concrete cover to a footing's bottom bars (EN 1992-1-1 4.4.1): 40 mm by default; the Spanish guide takes 70 mm against the ground" },
  { key: 'fireResistance', label: 'Fire resistance R (min)', scale: 1, title: "The fire resistance R, in minutes, that a concrete beam, column, slab or wall must hold (30, 60, 90, 120, 180 or 240; 0: not checked; beams and columns of rectangular section, EN 1992-1-1), by the tabulated method of the Spanish guide (CTE DB SI Annex C); indicative" },
  { key: 'bar', label: 'Main bars (mm)', scale: 1000, title: 'The main bars\' diameter' },
  { key: 'stirrup', label: 'Stirrups (mm)', scale: 1000, title: 'The stirrups\' diameter' },
  { key: 'fyk', label: 'fyk (MPa)', scale: 1e-6, title: 'The reinforcement\'s characteristic yield strength' },
  { key: 'fvk0', label: 'fvk0 (MPa)', scale: 1e-6, title: 'The masonry\'s initial shear strength (CR 6 Table 4.5, by the mortar)' },
  { key: 'gammaM', label: 'γM (masonry)', scale: 1, title: 'The masonry\'s partial factor' },
  { key: 'gammaC', label: 'γc (concrete)', scale: 1, title: "The concrete's partial factor γc (1 to 2); indicative" },
  { key: 'gammaS', label: 'γs (reinforcement)', scale: 1, title: "The reinforcement's partial factor γs (1 to 1.5); indicative" },
  { key: 'alphaCc', label: 'αcc', scale: 1, title: "The concrete's long-term coefficient αcc (0.8 to 1); indicative" },
  { key: 'gammaM0', label: 'γM0 (steel)', scale: 1, title: "The steel's partial factor γM0, for cross-section resistance (1 to 1.5); indicative" },
  { key: 'gammaM1', label: 'γM1 (steel)', scale: 1, title: "The steel's partial factor γM1, for member buckling resistance (1 to 1.5); indicative" },
  { key: 'gammaM2', label: 'γM2 (steel)', scale: 1, title: "The steel's partial factor γM2, for net sections and connections (1 to 1.5); indicative" },
  { key: 'gammaMSeismic', label: 'γM seismic (masonry)', scale: 1, title: "The masonry's partial factor γM in seismic design situations where ag is at most 0.12 g (CR 6 2.4.2.3.1(2)) (1 to 4); indicative" },
  { key: 'timberInst', label: 'Timber deflection inst. L/', scale: 1, title: "The timber's instantaneous deflection limit as the span over this number (100 to 1000; a cantilever's span is twice its length); indicative" },
  { key: 'timberFin', label: 'Timber deflection final L/', scale: 1, title: "The timber's final deflection limit as the span over this number (100 to 1000; a cantilever's span is twice its length); indicative" },
] as const;
export type ProjectKey = typeof PROJECT_FIELDS[number]['key'];

/** A project value in the field's unit, as text (3 significant digits at most). */
export const projectText = (v: number | undefined, scale: number): string => (v === undefined ? '' : String(+(v * scale).toPrecision(4)));
/** What a typed project value sends: null (default), a value in the engine's unit, or undefined (not a number). */
export function projectValue(text: string, scale: number): number | null | undefined {
  const v = parseDesignValue(text);
  return v == null ? v : scale < 1 ? Math.round(v / scale) : v / scale;
}

/** The standards a project may take for a material ("concrete" or "steel"), the Eurocode first; an older engine's answer lists none. */
export function standardsFor(o: Pick<DesignOptionsDto, 'standards'> | null | undefined, material: 'concrete' | 'steel'): DesignStandardDto[] {
  return (o?.standards ?? []).filter((s) => s.material === material);
}

/** The line under the checks that names the standards the run took: "Concrete: ACI CODE-318-25 · Steel: SR EN 1993-1-1". */
export function standardsLine(s: ChecksDto['standards']): { concrete: string; steel: string } | null {
  return s ? { concrete: s.concrete.label, steel: s.steel.label } : null;
}
