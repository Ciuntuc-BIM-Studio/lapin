/**
 * A pile's cage (decision 1035), on its pile type as `bars`, the way a column type's bars are: so many longitudinal bars round the
 * section, their cover, steel and anchorage into the footing (the user's, else by the code: NP 123 9.4.4.1 at least 25 cm for a pinned
 * head, 9.4.4.2 by calculation, SR EN 1992-1-1 8.4.4, at least 20 Ø ribbed or 40 Ø plain for a fixed one), and the spiral of a round
 * pile (the hoops of a rectangular one). What rebar.setPileBars is sent, and rebar.pileBars's answer read for Properties.
 */

export interface PileSpiral { enabled: boolean; diameter: number; pitch: number; mark: number }
export interface PileBars {
  enabled: boolean;
  count: number;
  diameter: number;
  cover: number;
  steel: string;
  /** Into the footing (m); null: by the code. */
  anchorage: number | null;
  mark: number;
  spiral: PileSpiral;
}

/** The engine's defaults: 8 × Ø16, 75 mm cover (a bored pile's, SR EN 1536), B500C, the spiral Ø8 at 200 mm. */
export const PILE_BARS: PileBars = {
  enabled: false, count: 8, diameter: 0.016, cover: 0.075, steel: 'B500C', anchorage: null, mark: 0,
  spiral: { enabled: true, diameter: 0.008, pitch: 0.2, mark: 0 },
};

/** The steels a pile's bars may be (the engine's list); OB37 is plain, the rest ribbed. */
export const PILE_STEELS = ['B500C', 'B500B', 'BST 500S', 'PC52', 'OB37'] as const;

const num = (v: unknown, fallback: number) => (typeof v === 'number' && Number.isFinite(v) ? v : fallback);

/** A type's stored `bars` with the defaults for what it does not say. */
export function pileBarsOf(v: unknown): PileBars {
  const o = (v && typeof v === 'object' ? v : {}) as Record<string, unknown>;
  const s = (o.spiral && typeof o.spiral === 'object' ? o.spiral : {}) as Record<string, unknown>;
  const d = PILE_BARS;
  return {
    enabled: typeof o.enabled === 'boolean' ? o.enabled : d.enabled,
    count: num(o.count, d.count), diameter: num(o.diameter, d.diameter), cover: num(o.cover, d.cover),
    steel: typeof o.steel === 'string' ? o.steel : d.steel,
    anchorage: typeof o.anchorage === 'number' && Number.isFinite(o.anchorage) ? o.anchorage : null,
    mark: num(o.mark, 0),
    spiral: { enabled: typeof s.enabled === 'boolean' ? s.enabled : d.spiral.enabled, diameter: num(s.diameter, d.spiral.diameter), pitch: num(s.pitch, d.spiral.pitch), mark: num(s.mark, 0) },
  };
}

/** The limits rebar.setPileBars holds to (the fields keep to them too). */
export const PILE_LIMITS = { count: [4, 60], diameter: [0.008, 0.04], cover: [0.02, 0.2], anchorage: [0.1, 3], spiralDiameter: [0.006, 0.02], pitch: [0.05, 0.5] } as const;

/** Ribbed bars: every steel but OB37. */
export const ribbed = (steel: string) => steel !== 'OB37';

/**
 * The anchorage left to the code, for a head pinned or fixed, before a footing is known: pinned, at least 25 cm (NP 123 9.4.4.1); fixed,
 * by calculation (lbd, SR EN 1992-1-1 8.4.4, with the footing's concrete) but at least 20 Ø ribbed or 40 Ø plain, `least` that in metres.
 */
export function codeAnchorage(connection: string | undefined, b: Pick<PileBars, 'diameter' | 'steel'>): { kind: 'pinned'; least: number; clause: string } | { kind: 'fixed'; times: number; least: number; clause: string } {
  if (connection !== 'fixed') return { kind: 'pinned', least: 0.25, clause: 'NP 123 9.4.4.1' };
  const times = ribbed(b.steel) ? 20 : 40;
  return { kind: 'fixed', times, least: Math.round(times * b.diameter * 1e4) / 1e4, clause: 'NP 123 9.4.4.2' };
}

/** rebar.pileBars's answer: a pile's cage as laid. */
export interface PileCage {
  bars: number;
  diameter: number;
  barLength: number;
  anchorage: number;
  rule: string;
  spiral?: { diameter: number; pitch: number; length: number; hoops: number } | null;
}

/** The anchorage's rule as the engine says it, in parts the panel translates (the numbers kept). */
export type CageRule =
  | { kind: 'own' }
  | { kind: 'pinned'; clause: string }
  | { kind: 'fixed'; lbd: number; fck: number; times: number; least: number; clause: string }
  | { kind: 'other'; text: string };

export function cageRule(rule: string): CageRule {
  if (rule === "the type's own") return { kind: 'own' };
  if (/^NP 123 9\.4\.4\.1\b/.test(rule)) return { kind: 'pinned', clause: 'NP 123 9.4.4.1' };
  const m = /^NP 123 9\.4\.4\.2: by calculation, lbd = (\d+) mm \(SR EN 1992-1-1 8\.4\.4, fck (\d+) MPa\), at least (\d+) Ø = (\d+) mm/.exec(rule);
  if (m) return { kind: 'fixed', lbd: Number(m[1]), fck: Number(m[2]), times: Number(m[3]), least: Number(m[4]), clause: 'NP 123 9.4.4.2' };
  return { kind: 'other', text: rule };
}

/** A diameter as its mark writes it (Ø16). */
export const phi = (m: number) => `Ø${Math.round(m * 1000 * 10) / 10}`;
