/** Thermal resistance and U-value (EN ISO 6946): what the engine's `thermal.of` and `thermal.settings` return, and how the interface shows it. */

export interface ThermalLayer {
  index: number; name: string; material: string | null; materialId: string | null; thickness: number;
  lambda: number | null; source: 'declared' | 'material' | 'indicative' | 'air' | 'none' | 'skipped'; as: string | null; r: number | null;
  /** The material's own ρ (kg/m³), c (J/(kg·K)) and μ (one value, or IFC's upper and lower when they differ); sd = μ·d (m), one per μ. Never indicative. */
  density: number | null; specificHeat: number | null; mu: number[]; sd: number[];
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
}

export interface ThermalCase { id: string; label: string; flow: 'horizontal' | 'upward' | 'downward'; rsi: number; rse: number; defaultRsi: number; defaultRse: number; own: boolean }
export interface ThermalSettings { indicative: boolean; cases: ThermalCase[] }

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
