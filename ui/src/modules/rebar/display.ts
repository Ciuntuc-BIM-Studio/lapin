/**
 * Which bars of a distribution a view draws (docs/plan-rebar-symbolic.md, decision 3480): all, the ends (the first, the middle and
 * the last), one (the middle one, or the one chosen), some in the middle, or a list. The engine keeps it as `display` on the
 * distribution, the rebar set or the free bar set (an old `show` reads as its mode), on a view over the element, and by kind in
 * the project's settings. Indices are counted from 0 in the engine and from 1 in the interface.
 */

export type DisplayMode = 'all' | 'ends' | 'one' | 'middle' | 'list';
export const DISPLAY_MODES: DisplayMode[] = ['all', 'ends', 'one', 'middle', 'list'];
export interface BarDisplay { mode: DisplayMode; index?: number; count?: number; indices?: number[] }
export type DisplayKind = 'runs' | 'sets' | 'freeSets';

/** What each kind shows when nothing says otherwise: a distribution all its bars, a rebar set its middle one, a free set all. */
export const DEFAULT_DISPLAY: Record<DisplayKind, BarDisplay> = { runs: { mode: 'all' }, sets: { mode: 'one' }, freeSets: { mode: 'all' } };

const isMode = (v: unknown): v is DisplayMode => typeof v === 'string' && (DISPLAY_MODES as string[]).includes(v);

/** A display read from what is kept: an object, or a mode alone (an old `show`); null when it is neither. */
export function readDisplay(v: unknown): BarDisplay | null {
  if (isMode(v)) return { mode: v };
  if (v && typeof v === 'object' && isMode((v as BarDisplay).mode)) {
    const o = v as BarDisplay;
    const d: BarDisplay = { mode: o.mode };
    if (typeof o.index === 'number') d.index = o.index;
    if (typeof o.count === 'number') d.count = o.count;
    if (Array.isArray(o.indices)) d.indices = o.indices.filter((x) => typeof x === 'number');
    return d;
  }
  return null;
}

/** An element's display and whether it is its own: its `display`, else its old `show`, else the project's for its kind, else the default. */
export function displayOf(props: Record<string, unknown>, kind: DisplayKind, project?: Partial<Record<DisplayKind, unknown>>): { display: BarDisplay; own: boolean } {
  const own = readDisplay(props.display) ?? readDisplay(props.show);
  if (own) return { display: own, own: true };
  return { display: readDisplay(project?.[kind]) ?? DEFAULT_DISPLAY[kind], own: false };
}

/** A display switched to another mode: what the new mode needs, from the old where it can (a list starts from the one shown). */
export function withMode(d: BarDisplay, mode: DisplayMode): BarDisplay {
  switch (mode) {
    case 'one': return d.mode === 'list' && d.indices?.length ? { mode, index: d.indices[0] } : { mode };
    case 'middle': return { mode, count: d.count ?? 3 };
    case 'list': return { mode, indices: d.mode === 'one' && d.index != null ? [d.index] : d.indices ?? [] };
    default: return { mode };
  }
}

/** Indices typed as numbers from 1 ("1 4 9", "1, 4; 9") as the engine counts them (from 0); null when something typed is not one. */
export function parseIndices(text: string): number[] | null {
  const parts = text.split(/[\s,;]+/).filter(Boolean);
  const out: number[] = [];
  for (const p of parts) {
    if (!/^\d+$/.test(p)) return null;
    const n = Number(p);
    if (n < 1) return null;
    if (!out.includes(n - 1)) out.push(n - 1);
  }
  return out.sort((a, b) => a - b);
}

/** The engine's indices (from 0) written as the interface counts them (from 1). */
export const indicesText = (indices: number[] | undefined): string => (indices ?? []).map((i) => i + 1).join(' ');
