/**
 * The project's units for the interface (the drafting standards' `units`):
 * lengths are shown and typed in millimetres, centimetres, metres, feet and
 * inches (12'-3 1/2") or inches. The engine keeps metres throughout; this is
 * only how the panels, the live input and the command line read and write.
 * A typed length may carry its own unit (240cm, 2.4m, 3'6", 42") and sums
 * and differences (3000+250).
 */

import { create } from 'zustand';

export type Unit = 'mm' | 'cm' | 'm' | 'ft-in' | 'in';
export const UNITS: Unit[] = ['mm', 'cm', 'm', 'ft-in', 'in'];

/** The steps a project may round the areas of its spaces to (decision 471); null: as measured. */
export type AreaStep = 0.1 | 0.5 | 1 | null;
export const AREA_STEPS: Exclude<AreaStep, null>[] = [0.1, 0.5, 1];

/** The scales a view's picker offers when the project's standards are not read yet (the engine's usual ones, decision 492). */
export const DEFAULT_VIEW_SCALES = [1, 2, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000, 2000];

/** The units areas and volumes are shown in (in-app report #229, decision 1131): the project's own, else from its length unit. */
export type AreaUnit = 'm2' | 'ft2';
export type VolumeUnit = 'm3' | 'ft3' | 'yd3';
export const AREA_UNITS: AreaUnit[] = ['m2', 'ft2'];
export const VOLUME_UNITS: VolumeUnit[] = ['m3', 'ft3', 'yd3'];

/** The scales an imperial project's views offer when it names none of its own (the engine's ScaleNotation.ImperialDefaults). */
export const IMPERIAL_VIEW_SCALES = [1, 4, 8, 12, 16, 24, 32, 48, 64, 96, 120, 128, 192, 240, 360, 480, 600, 720, 1200];

/** `slopeInput` (forum topic 646): the unit roofs' pitches are typed in, degrees or percent; the model keeps degrees. */
interface Standards { units: Unit; lineCap: 'round' | 'square'; areaRounding: AreaStep; scales: number[]; areaUnit: AreaUnit | null; volumeUnit: VolumeUnit | null; slopeInput: 'deg' | 'percent' }
export const useStandards = create<Standards>(() => ({ units: 'mm', lineCap: 'round', areaRounding: null, scales: DEFAULT_VIEW_SCALES, areaUnit: null, volumeUnit: null, slopeInput: 'deg' }));

export const unit = (): Unit => useStandards.getState().units;
/** The unit's label after a shown length ('' for imperial, which carries its own marks). */
export const unitLabel = (u: Unit = unit()): string => (u === 'ft-in' || u === 'in' ? '' : u);

/** The unit's name in a prompt: "Depth (mm)", "Depth (ft-in)". */
export const unitName = (u: Unit = unit()): string => u;

const METRIC: Record<string, number> = { mm: 0.001, cm: 0.01, dm: 0.1, m: 1 };
const INCH = 0.0254;

/** Inches with their fraction to the nearest 1/16: 3 1/2", 1/32", 0". */
function inches(totalInches: number, denominator = 16): { whole: number; frac: string } {
  const n = Math.round(totalInches * denominator);
  let num = n % denominator, den = denominator;
  const whole = (n - num) / denominator;
  while (num > 0 && num % 2 === 0) { num /= 2; den /= 2; }
  return { whole, frac: num > 0 ? `${num}/${den}` : '' };
}

/** Tenths of a millimetre in a metre: the step a metric length is kept and shown to (report #94: a 12.5 mm gypsum board). */
const TENTHS = 10_000;

/** Metres rounded to a tenth of a millimetre, then in `perMetre` units: whole values without decimals (12, not 12.0), never "-0". */
const metric = (m: number, perMetre: number) => String(Math.round(m * TENTHS) / (TENTHS / perMetre) || 0);

/**
 * A length in metres as the project shows it (no label): metric to a tenth of
 * a millimetre (12.5 mm, 1.25 cm, 0.0125 m; whole values without decimals),
 * imperial to the nearest 1/16".
 */
export function formatLength(m: number, u: Unit = unit()): string {
  if (!Number.isFinite(m)) return '';
  switch (u) {
    case 'cm': return metric(m, 100);
    case 'm': return metric(m, 1);
    case 'in': {
      const { whole, frac } = inches(Math.abs(m) / INCH);
      return `${m < 0 ? '-' : ''}${whole === 0 && frac ? '' : whole}${whole && frac ? ' ' : ''}${frac}"`;
    }
    case 'ft-in': {
      const { whole, frac } = inches(Math.abs(m) / INCH);
      const ft = Math.floor(whole / 12), inch = whole % 12;
      const inchText = `${inch === 0 && frac ? '' : inch}${inch && frac ? ' ' : ''}${frac}"`;
      return `${m < 0 ? '-' : ''}${ft > 0 ? `${ft}'-` : ''}${inchText}`;
    }
    default: return metric(m, 1000);
  }
}

/**
 * A level (metres) in the project's units (report #68): metric projects write levels in metres, as drawings do (+3.00,
 * −0.50; ±0.00 with `zero`), imperial ones in feet and inches or inches (+10'-0", ±0"), as the engine draws them.
 */
export function formatLevel(z: number, u: Unit = unit(), zero = false): string {
  if (u === 'ft-in' || u === 'in') {
    const text = formatLength(Math.abs(z), u);
    return text === '0"' ? '±0"' : `${z > 0 ? '+' : '−'}${text}`;
  }
  if (zero && Math.abs(z) < 0.005) return '±0.00';
  return `${z >= 0 ? '+' : '−'}${Math.abs(z).toFixed(2)}`;
}

/** A length with its label: "2400 mm", "12'-3 1/2"". */
export const lengthText = (m: number, u: Unit = unit()): string => `${formatLength(m, u)}${unitLabel(u) ? ` ${unitLabel(u)}` : ''}`;

/**
 * A feet-and-inches term: 12'-3 1/2", 5' 6-1/2", 3'6", 3', 42", 6 1/2", 6-1/2", 1/2", 5'6.5", 3.5' (forum topic 547: the
 * fraction after a space or a dash). Metres, or null when it is not one.
 */
export function parseImperial(text: string): number | null {
  const t = text.replace(/\s+/g, ' ').trim().replace(/″/g, '"').replace(/′/g, "'");
  if (!/['"]/.test(t)) return null;
  const m = /^([+-]?)(?:(\d+(?:\.\d+)?)')?\s*-?\s*(?:(\d+(?:\.\d+)?)?(?:\s*-\s*(\d+)\/(\d+)|\s+(\d+)\/(\d+)|(?:(\d+)\/(\d+)))?"?)?$/.exec(t);
  if (!m || (m[2] == null && m[3] == null && m[4] == null && m[6] == null && m[8] == null)) return null;
  // A dash before the fraction joins it to the inches only when they are whole (6-1/2"), never after a decimal.
  if (m[4] != null && (m[3] == null || m[3].includes('.'))) return null;
  const feet = m[2] ? Number(m[2]) : 0;
  const whole = m[3] ? Number(m[3]) : 0;
  const num = m[4] ?? m[6] ?? m[8], den = m[5] ?? m[7] ?? m[9];
  if (den != null && Number(den) === 0) return null;
  const frac = num != null ? Number(num) / Number(den) : 0;
  const total = feet * 12 + whole + frac;
  if (!Number.isFinite(total)) return null;
  return (m[1] === '-' ? -1 : 1) * total * INCH;
}

/**
 * A typed length in the project's unit (unless it says its own), sums and differences allowed, and fractions (1/2, 5 3/8,
 * 5-3/8: in feet and inches a bare number is feet); metres, or null.
 */
export function parseLength(text: string, dflt: Unit = unit()): number | null {
  const raw = text.trim();
  if (!raw) return null;
  if (/['"″′]/.test(raw)) return parseImperial(raw);
  // A whole number and its fraction (5 3/8, 5-3/8: forum topic 547) stay one term; every other space goes, as before.
  const t = raw.replace(/,/g, '.')
    .replace(/(^|[^.\d])(\d+)\s*-\s*(?=\d+\/\d)/g, '$1$2 ')
    .replace(/\s*([+-])\s*/g, '$1')
    .replace(/\s+(?!\d+\/\d)/g, '')
    .replace(/\s+/g, ' ');
  const terms = t.match(/[+-]?[^+-]+/g);
  if (!terms) return null;
  let sum = 0;
  for (const term of terms) {
    const m = /^([+-]?)(?:(\d+) (\d+)\/(\d+)|(\d+)\/(\d+)|(\d+\.?\d*|\.\d+))(mm|cm|dm|m|in|ft)?$/.exec(term);
    if (!m) return null;
    const den = Number(m[4] ?? m[6] ?? 1);
    if (den === 0) return null;
    const value = m[7] != null ? Number(m[7]) : m[2] != null ? Number(m[2]) + Number(m[3]) / den : Number(m[5]) / den;
    const u = m[8] ?? (dflt === 'ft-in' ? 'ft' : dflt);
    const factor = u === 'in' ? INCH : u === 'ft' ? 12 * INCH : METRIC[u];
    sum += (m[1] === '-' ? -1 : 1) * value * factor;
  }
  return sum;
}

const SQUARE_FEET = 10.763910417;
const CUBIC_FEET = 35.314666721;
const CUBIC_YARDS = 1.307950619;

const isImperial = (u: Unit) => u === 'ft-in' || u === 'in';

/** The unit areas are shown in: the project's own, else ft² with feet or inches, m² otherwise. */
export const areaUnit = (u: Unit = unit()): AreaUnit => useStandards.getState().areaUnit ?? (isImperial(u) ? 'ft2' : 'm2');
/** The unit volumes are shown in: the project's own, else ft³ with feet or inches, m³ otherwise. */
export const volumeUnit = (u: Unit = unit()): VolumeUnit => useStandards.getState().volumeUnit ?? (isImperial(u) ? 'ft3' : 'm3');

/** A unit's mark: m², ft², m³, ft³, yd³. */
export const quantityMark = (q: AreaUnit | VolumeUnit): string => ({ m2: 'm²', ft2: 'ft²', m3: 'm³', ft3: 'ft³', yd3: 'yd³' })[q];

/** How many of the unit make a square or cubic metre. */
export const quantityFactor = (q: AreaUnit | VolumeUnit): number => ({ m2: 1, ft2: SQUARE_FEET, m3: 1, ft3: CUBIC_FEET, yd3: CUBIC_YARDS })[q];

/**
 * A volume (m³) as the project shows it, with its mark: m³ to `decimals` (3 by default, as the panels wrote it), ft³ to the
 * tenth, yd³ to the hundredth. Presentation only: the engine keeps cubic metres.
 */
export function volumeText(m3: number, v: VolumeUnit = volumeUnit(), decimals = 3): string {
  if (!Number.isFinite(m3)) return '';
  return `${(m3 * quantityFactor(v)).toFixed(v === 'm3' ? decimals : v === 'ft3' ? 1 : 2)} ${quantityMark(v)}`;
}

/** An area (m²) with its mark in the project's area unit, to `decimals` (the panels' plain areas, not rounded to a space's step). */
export function plainAreaText(m2: number, a: AreaUnit = areaUnit(), decimals = 2): string {
  if (!Number.isFinite(m2)) return '';
  return `${(m2 * quantityFactor(a)).toFixed(a === 'm2' ? decimals : Math.max(1, decimals - 1))} ${quantityMark(a)}`;
}

/** The architectural scales: paper inches to a foot (1/4" = 1'-0" is 1:48). */
export const ARCHITECTURAL_SCALES: [string, number][] = [
  ['3"', 4], ['1 1/2"', 8], ['1"', 12], ['3/4"', 16], ['1/2"', 24], ['3/8"', 32], ['1/4"', 48], ['3/16"', 64], ['1/8"', 96], ['3/32"', 128], ['1/16"', 192],
];
/** The engineering scales: 1" to so many feet (1" = 20'-0" is 1:240). */
export const ENGINEERING_FEET = [10, 20, 30, 40, 50, 60, 100];

/**
 * A scale (its denominator) as the project writes it (decision 1131): 1:50 in a metric project; 1/4" = 1'-0" or
 * 1" = 20'-0" in an imperial one when it is one of those, else 1:n. As the engine's ScaleNotation.Text.
 */
export function scaleText(scale: number, u: Unit = unit()): string {
  if (isImperial(u)) {
    const arch = ARCHITECTURAL_SCALES.find(([, s]) => Math.abs(s - scale) < 1e-6);
    if (arch) return `${arch[0]} = 1'-0"`;
    const eng = ENGINEERING_FEET.find((f) => Math.abs(f * 12 - scale) < 1e-6);
    if (eng) return `1" = ${eng}'-0"`;
  }
  return `1:${Math.round(scale * 100) / 100}`;
}

/** Paper inches as typed: 1/4, 1 1/2, 3, 1.5; null when they do not read. */
function paperInches(s: string): number | null {
  let total = 0;
  for (const p of s.trim().split(/\s+/)) {
    const f = /^(\d+(?:\.\d+)?)\/(\d+(?:\.\d+)?)$/.exec(p);
    if (f) { if (Number(f[2]) === 0) return null; total += Number(f[1]) / Number(f[2]); continue; }
    if (!/^\d+(?:\.\d+)?$/.test(p)) return null;
    total += Number(p);
  }
  return total;
}

/**
 * A scale as typed, in either notation: 1:48, 48, 1/48; 1/4" = 1'-0", 1/4"=1', 1/4", 3/32"; 1" = 20', 1"=20'-0".
 * Its denominator, or null when it is none or outside 1:1 to 1:10000. As the engine's ScaleNotation.Parse.
 */
export function parseScaleText(text: string): number | null {
  const t = text.trim().replace(/″/g, '"').replace(/′/g, "'").replace(/,/g, '.');
  let n: number | null = null;
  const imp = /^(\d+(?:\.\d+)?(?:\s+\d+\/\d+)?|\d+\/\d+)\s*"\s*(?:=\s*(\d+(?:\.\d+)?)\s*'\s*(?:-?\s*(\d+(?:\.\d+)?)?\s*"?)?)?$/.exec(t);
  if (imp) {
    const paper = paperInches(imp[1]);
    const real = (imp[2] != null ? Number(imp[2]) : 1) * 12 + (imp[3] ? Number(imp[3]) : 0);
    if (paper && paper > 0 && real > 0) n = real / paper;
  } else {
    const r = /^(?:1\s*[:/]\s*)?(\d+(?:\.\d+)?)$/.exec(t);
    if (r) n = Number(r[1]);
  }
  return n != null && Number.isFinite(n) && n >= 1 - 1e-9 && n <= 10000 + 1e-9 ? Math.round(n * 1e6) / 1e6 : null;
}

/** The project's area step, when it is one Lapin knows (a malformed one: none). */
export const areaStep = (): AreaStep => {
  const s = useStandards.getState().areaRounding;
  return AREA_STEPS.includes(s as Exclude<AreaStep, null>) ? s : null;
};

/** A value to the nearest `step`, half up (12.25 at 0.5 is 12.5; 12.5 at 1 is 13), as the engine's AreaRounding.ToStep. */
export function toStep(v: number, step: number): number {
  const n = Math.round((Math.round(v * 1e4) / 1e4 / step) * 1e9) / 1e9;
  return Math.round(Math.floor(n + 0.5) * step * 1e9) / 1e9;
}

/**
 * The area of a space (m²) as the project shows it (report #76, decision 471): to the hundredth of a square metre (the
 * tenth of a square foot in an imperial project), or rounded half up to the project's step: 12.5 m² and 12.0 m² at 0.5,
 * 12 m² at 1. Presentation only: the engine keeps and exports the exact area.
 */
export function areaText(m2: number, step: AreaStep = areaStep(), u: Unit = unit()): string {
  if (!Number.isFinite(m2)) return '';
  // The project's area unit (decision 1131): its own, else from the length unit given.
  const imperial = (useStandards.getState().areaUnit ?? (isImperial(u) ? 'ft2' : 'm2')) === 'ft2';
  const v = imperial ? m2 * SQUARE_FEET : m2;
  const shown = step ? toStep(v, step) : v;
  const decimals = step ? (step >= 1 ? 0 : 1) : imperial ? 1 : 2;
  return `${shown.toFixed(decimals)} ${imperial ? 'ft²' : 'm²'}`;
}

/** The unit levels are written in (report #68): metres in a metric project, the project's own unit in an imperial one. */
export const levelUnit = (u: Unit = unit()): Unit => (u === 'ft-in' || u === 'in' ? u : 'm');

/** A typed level (an elevation): metres in a metric project unless it says its own unit, feet and inches in an imperial one; metres, or null. */
export const parseLevel = (text: string, u: Unit = unit()): number | null => parseLength(text, levelUnit(u));
