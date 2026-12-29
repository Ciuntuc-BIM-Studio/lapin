/** Thermal resistance and U-value (EN ISO 6946): what the engine's `thermal.of` and `thermal.settings` return, and how the interface shows it. */

export interface ThermalLayer {
  index: number; name: string; material: string | null; materialId: string | null; thickness: number;
  lambda: number | null; source: 'declared' | 'material' | 'indicative' | 'air' | 'none' | 'skipped'; as: string | null; r: number | null;
  /** The material's own ρ (kg/m³), c (J/(kg·K)) and μ (one value, or IFC's upper and lower when they differ); sd = μ·d (m), one per μ. Never indicative. */
  density: number | null; specificHeat: number | null; mu: number[]; sd: number[];
  /** Whether sd is the one declared for the layer in its build-up (issue #262), over μ·d. */
  sdDeclared?: boolean;
  /** The studs bridging it (forum topic 412): their width, spacing and fraction (derived, or typed as the fallback), their λ and R, from the layer or a timber frame; metal ones flagged. */
  bridge?: ThermalBridge | null;
}

export interface ThermalBridge {
  material: string | null; materialId: string | null; width: number | null; spacing: number | null; fraction: number | null; fractionTyped: boolean;
  lambda: number | null; source: 'material' | 'indicative' | 'none'; as: string | null; r: number | null; from: 'layer' | 'framing'; metal: boolean;
}

export interface Thermal {
  id: string; kind: 'wall' | 'floor' | 'roof'; case: string; caseOwn: string | null; from: 'type' | 'element';
  rsi: number; rse: number; layers: ThermalLayer[]; rLayers: number; rTotal: number; u: number | null; complete: boolean;
  missing: string[]; typed: number | null; effective: number | null; indicative: boolean; notes: string[];
  /** With studs (EN ISO 6946 § 6.7.2): the upper and lower limits R'T and R''T (R total is their mean) and the relative error e. */
  bridged?: boolean; rUpper?: number | null; rLower?: number | null; error?: number | null;
  /** Its behaviour under a daily temperature swing (EN ISO 13786, issue #290). */
  dynamic?: ThermalDynamics | null;
}

/**
 * The dynamic characteristics over 24 h: |Yie| (W/m²K), the decrement factor, the time shift (h), the areal heat capacities κ1 (inside)
 * and κ2 (outside) (kJ/m²K) and the surface mass (kg/m²); null while a layer's data is missing (named in `missing`, `massMissing`).
 */
export interface ThermalDynamics {
  yie: number | null; decrement: number | null; timeShift: number | null; kappa1: number | null; kappa2: number | null; surfaceMass: number | null;
  complete: boolean; missing: string[]; massMissing: string[]; asResistance: string[];
}

/** |Yie| or f to three decimals; one that would read 0.000 is shown as under 0.001 (something always comes through). */
export const fmtYie = (y: number) => (y < 0.0005 ? '< 0.001' : y.toFixed(3));
/** A time shift as hours and minutes (12.22 h: "12 h 13 min"). */
export function fmtShift(h: number): string {
  const min = Math.round(h * 60);
  return `${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')} min`;
}
/** Whether a missing item is data the user can give the material (not a layer bridged by studs, which is not computed). */
export const isMaterialData = (missing: string) => /\((λ|ρ|c)\)$/.test(missing);

export interface ThermalCase { id: string; label: string; flow: 'horizontal' | 'upward' | 'downward'; rsi: number; rse: number; defaultRsi: number; defaultRse: number; own: boolean }
/** A condensation check's design condition (issue #262): θ in °C, relative humidity in %, the surface check's Rsi in m²K/W. */
export interface CondensationConditions { thetaI: number; rhI: number; thetaE: number; rhE: number; rsiSurface: number }
export interface ThermalSettings {
  indicative: boolean; cases: ThermalCase[];
  /** The project's design condition over Lapin's indicative one (`own` when the project set a field). */
  condensation?: { conditions: CondensationConditions; defaults: CondensationConditions; own: boolean };
  /** The project's monthly climate for the monthly method (EN ISO 13788 § 6); null without one. */
  climate?: MonthlyClimate | null;
}

/** The Glaser check (EN ISO 13788 § 6) the engine's `thermal.condensation` returns: layers and interfaces from inside to outside. */
export interface GlaserLayer { index: number; name: string; thickness: number; r: number; mu: number | null; muSource: 'declared' | 'material' | 'indicative' | 'air' | 'none' | 'skipped'; muAs: string | null; sd: number | null }
export interface GlaserInterface { position: number; inside: number; outside: number; s: number; theta: number; pSat: number; p: number | null; condenses: boolean; rate: number | null }
export interface CondensationCheck {
  id: string; case: string; conditions: CondensationConditions; conditionsOwn: boolean; conditionsFrom: 'element' | 'type' | 'project' | 'lapin';
  layers: GlaserLayer[]; interfaces: GlaserInterface[]; pI: number; pE: number; rTotal: number; complete: boolean; missing: string[];
  condenses: boolean; rate: number; perHour: number; perDay: number; fRsi: number | null; fRsiMin: number | null; thetaSiMin: number | null;
  mouldRisk: boolean; surfaceCondensation: boolean; indicative: boolean; notes: string[];
}

/** A temperature in °C, one decimal. */
export const fmtTheta = (t: number) => t.toFixed(1);
/** A pressure in Pa, whole. */
export const fmtPa = (p: number) => String(Math.round(p));
/** A rate of condensate in g/(m²·h): three decimals. */
export const fmtRate = (gPerHour: number) => gPerHour.toFixed(3);

/** The interface's name: the layers on either side, the room and outside at the ends. */
export function interfaceLabel(c: CondensationCheck, i: GlaserInterface): string {
  const name = (idx: number) => c.layers.find((l) => l.index === idx)?.name ?? '';
  if (i.inside < 0) return 'Inner surface';
  if (i.outside < 0) return 'Outer surface';
  return `${name(i.inside)} | ${name(i.outside)}`;
}

/** A number typed in a condition box (a comma is a decimal point, a minus sign either kind); null when it is not one. */
export function parseSigned(text: string): number | null {
  const s = text.trim().replace(',', '.').replace('−', '-');
  if (!/^-?(\d+(\.\d+)?|\.\d+)$/.test(s)) return null;
  const v = Number(s);
  return Number.isFinite(v) ? v : null;
}

/**
 * The Glaser diagram's polylines in a box of width w and height h over s′ (m) and pressure (Pa): p_sat and p through the interfaces,
 * the layer boundaries, the scale's top. A wall with no sd gives the interfaces evenly spaced.
 */
export function glaserPaths(c: CondensationCheck, w: number, h: number) {
  const total = c.interfaces[c.interfaces.length - 1]?.s ?? 0;
  const top = Math.max(c.pI, ...c.interfaces.map((i) => i.pSat)) * 1.05 || 1;
  const n = Math.max(1, c.interfaces.length - 1);
  const x = (i: GlaserInterface) => (total > 0 ? (i.s / total) * w : (i.position / n) * w);
  const y = (p: number) => h - (p / top) * h;
  const pt = (xx: number, yy: number) => `${xx.toFixed(1)},${yy.toFixed(1)}`;
  return {
    top,
    pSat: c.interfaces.map((i) => pt(x(i), y(i.pSat))).join(' '),
    p: c.complete ? c.interfaces.filter((i) => i.p != null).map((i) => pt(x(i), y(i.p!))).join(' ') : '',
    bounds: c.interfaces.map((i) => x(i)),
    planes: c.interfaces.filter((i) => i.condenses).map((i) => ({ x: x(i), y: y(i.pSat) })),
  };
}

/** The classes the section and the command work on. */
export const THERMAL_CLASSES = ['IfcWall', 'IfcSlab', 'IfcRoof', 'IfcWallType', 'IfcSlabType'];

/** U in W/m²K, three decimals. */
export const fmtU = (u: number) => u.toFixed(3);
/** R in m²K/W, three decimals. */
export const fmtR = (r: number) => r.toFixed(3);
/** λ in W/mK: up to three decimals, trailing zeros dropped (0.04, 2.3, 0.135). */
export const fmtLambda = (l: number) => String(Number(l.toFixed(3)));
/** A fraction as a percentage, one decimal at most: 0.075 → "7.5 %" (a bridged layer's studs, the relative error). */
export const fmtPercent = (f: number) => `${Number((f * 100).toFixed(1))} %`;
/** A thickness in metres as millimetres, one decimal at most (10, 15, 7.5). */
export const fmtMm = (m: number) => String(Math.round(m * 10000) / 10);

/** Density in kg/m³ and specific heat capacity in J/(kg·K): whole numbers; '' when the material has none. */
export const fmtWhole = (v: number | null) => (v == null ? '' : String(Math.round(v)));
/** μ, or sd in metres: up to two (μ) or three (sd) decimals, zeros dropped, upper and lower joined by a slash; '' when there is none. */
export const fmtMu = (mu: number[]) => mu.map((v) => String(Number(v.toFixed(2)))).join(' / ');
/** An sd under a millimetre (a thin membrane's) by its first two significant digits, never as 0: 0.0001, 0.00025. */
const sdText = (v: number) => (v !== 0 && Math.abs(v) < 0.001 ? Number(v.toPrecision(2)).toFixed(Math.min(20, 2 - Math.floor(Math.log10(Math.abs(v))))).replace(/0+$/, '') : String(Number(v.toFixed(3))));
export const fmtSd = (sd: number[]) => sd.map(sdText).join(' / ');

/** A surface resistance typed in a box: a number of 0 or more (a comma is a decimal point); null when it is not one. */
export function parseResistance(text: string): number | null {
  const s = text.trim().replace(',', '.');
  if (!/^\d+(\.\d+)?$|^\.\d+$/.test(s)) return null;
  const v = Number(s);
  return Number.isFinite(v) && v < 10 ? v : null;
}

/** The case a node falls under, for the select: its own when set, else '' (by its kind). */
export const caseChoice = (t: Thermal) => t.caseOwn ?? '';

/** The label of the case a node is worked out with. */
export const caseLabel = (cases: ThermalCase[], id: string) => cases.find((c) => c.id === id)?.label ?? id;

/** Whether a layer's λ is Lapin's own guess by name. */
export const isIndicative = (l: ThermalLayer) => l.source === 'indicative';

// ─── the monthly method (EN ISO 13788 § 6; issue #262 stage 2)

/** One month of a climate as kept: outside θe (°C) and φe (%), and optionally the inside's and the month's days. */
export interface ClimateMonth { thetaE: number; rhE: number; thetaI?: number; rhI?: number; days?: number }
/** The project's monthly climate (Manage → Thermal settings): the user's own, twelve months from January. */
export interface MonthlyClimate { name?: string; months: ClimateMonth[] }

/** One month of `thermal.condensationMonthly`: amounts in g/m² (in all and per interface, 0 the inner surface), the rate in kg/(m²·s). */
export interface MonthlyRow {
  month: number; conditions: CondensationConditions; days: number; rate: number; change: number; amount: number; perInterface: number[];
  mouldRisk: boolean; fRsi: number | null; fRsiMin: number | null;
}
export interface MonthlyCheck {
  id: string; startMonth: number | null; condenses: boolean; driesOut: boolean; maxAmount: number; maxMonth: number | null;
  complete: boolean; missing: string[]; indicative: boolean; months: MonthlyRow[]; climate?: 'given' | 'project'; climateName?: string;
}

/** The months' short names, from January. */
export const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'] as const;

/** A month of the Thermal settings' table as typed: five texts (θe, φe, θi, φi, days), the last three may stay empty. */
export type ClimateDraftRow = [string, string, string, string, string];

const cell = (v: number | undefined) => (v == null ? '' : String(v));

/** The table's twelve rows from the project's climate (empty rows without one). */
export function climateDraft(c: MonthlyClimate | null | undefined): ClimateDraftRow[] {
  return Array.from({ length: 12 }, (_, i) => {
    const m = c?.months[i];
    return m ? [cell(m.thetaE), cell(m.rhE), cell(m.thetaI), cell(m.rhI), cell(m.days)] : ['', '', '', '', ''];
  });
}

/**
 * Rows pasted from a spreadsheet (cells by tab, else by semicolon, else by spaces; a comma may be the decimal point): a row
 * without a number (a header) is left out, and a first cell that is not a number (the month's name) too. Up to five numbers per row,
 * in the table's order: θe, φe, θi, φi, days.
 */
export function parseClimatePaste(text: string): ClimateDraftRow[] {
  const rows: ClimateDraftRow[] = [];
  for (const line of text.split(/\r?\n/)) {
    if (!line.trim()) continue;
    let cells = line.includes('\t') ? line.split('\t') : line.includes(';') ? line.split(';') : line.trim().split(/\s+/);
    cells = cells.map((c) => c.trim());
    if (cells.length && parseSigned(cells[0]) == null && cells[0] !== '') cells = cells.slice(1);
    if (!cells.some((c) => parseSigned(c) != null)) continue;
    const five = [...cells.slice(0, 5), '', '', '', '', ''].slice(0, 5).map((c) => (parseSigned(c) == null ? '' : String(parseSigned(c)))) as ClimateDraftRow;
    rows.push(five);
  }
  return rows;
}

/** The rows typed made into the twelve months the engine keeps, or the first problem (the month and what is wrong). */
export function climateMonths(rows: ClimateDraftRow[]): { months: ClimateMonth[] } | { error: string; month: number } {
  const months: ClimateMonth[] = [];
  for (let i = 0; i < 12; i++) {
    const r = rows[i] ?? ['', '', '', '', ''];
    const [te, he, ti, hi, d] = r.map((t) => (t.trim() === '' ? undefined : parseSigned(t)));
    if (r.some((t, k) => t.trim() !== '' && [te, he, ti, hi, d][k] == null)) return { error: 'A value is not a number.', month: i + 1 };
    if (te == null || he == null) return { error: 'Each month needs θe and φe.', month: i + 1 };
    if ([te, ti].some((t) => t != null && (t < -60 || t > 60))) return { error: 'A temperature is from −60 to 60 °C.', month: i + 1 };
    if ([he, hi].some((h) => h != null && (h < 1 || h > 100))) return { error: 'A relative humidity is from 1 to 100 %.', month: i + 1 };
    if (d != null && (d < 1 || d > 31)) return { error: 'Days are from 1 to 31.', month: i + 1 };
    const m: ClimateMonth = { thetaE: te, rhE: he };
    if (ti != null) m.thetaI = ti;
    if (hi != null) m.rhI = hi;
    if (d != null) m.days = d;
    months.push(m);
  }
  return { months };
}

/** The interfaces (by position) where condensate lies in some month: the monthly table's columns. */
export const wetInterfaces = (m: MonthlyCheck): number[] =>
  [...new Set(m.months.flatMap((r) => r.perInterface.map((x, k) => (x > 0 ? k : -1)).filter((k) => k >= 0)))].sort((a, b) => a - b);

/** The monthly chart's bars in a box of width w and height h: each month's condensate at its end (g/m²), from January, over the year's most. */
export function monthlyBars(m: MonthlyCheck, w: number, h: number) {
  const top = Math.max(...m.months.map((r) => r.amount), 0) || 1;
  const slot = w / 12;
  return {
    top,
    bars: m.months.map((r, i) => {
      const bh = (r.amount / top) * h;
      return { month: r.month, x: i * slot + 1, w: slot - 2, y: h - bh, h: bh, amount: r.amount };
    }),
  };
}

/** An amount of condensate in g/m², whole above 10, one decimal under. */
export const fmtGrams = (g: number) => (Math.abs(g) >= 10 ? String(Math.round(g)) : g.toFixed(1));
