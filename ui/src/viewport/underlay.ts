/**
 * The underlay of a plan: another storey's drawing under this one's, faded,
 * not picked or edited, but snapped to (a wall over the one below). Chosen
 * per storey shown and remembered in this browser when the plan has no view of
 * its own (a plan view keeps its reference level). Its look, a tint colour and an
 * opacity, is kept with the plan's view in the project (decision 2591).
 */

import { create } from 'zustand';
import { execute } from '../engine/session';

const KEY = 'lapin.underlay';

function read(): Record<string, string> {
  try { return JSON.parse(localStorage.getItem(KEY) ?? '{}') as Record<string, string>; } catch { return {}; }
}

export const useUnderlay = create<{ of: Record<string, string> }>(() => ({ of: read() }));

/** Shows <paramref name="under"/> beneath the plan of <paramref name="storeyId"/> (null: none). */
export function setUnderlay(storeyId: string, under: string | null): void {
  const of = { ...useUnderlay.getState().of };
  if (under) of[storeyId] = under; else delete of[storeyId];
  useUnderlay.setState({ of });
  try { localStorage.setItem(KEY, JSON.stringify(of)); } catch { /* the choice lasts this session */ }
}

/** How an underlay is drawn: a tint colour (null: the drawing in grey) and its opacity. */
export interface UnderlayStyle { color: string | null; opacity: number }

/** The engine's default too (Views.DefaultUnderlayOpacity): the faded grey drawn before the look could be chosen. */
export const DEFAULT_UNDERLAY_STYLE: UnderlayStyle = { color: null, opacity: 0.32 };

/** Where builds before decision 2591 kept each plan's look in the browser (by its view's id, else its level's): read, never written. */
export const LEGACY_STYLE_KEY = 'lapin.underlay.style';

function readStyles(): Record<string, UnderlayStyle> {
  try { return JSON.parse(localStorage.getItem(LEGACY_STYLE_KEY) ?? '{}') as Record<string, UnderlayStyle>; } catch { return {}; }
}

/** The looks a browser remembered per plan before they were kept with the view (decision 2591): a plan's fallback until it is changed. */
export const useUnderlayStyle = create<{ of: Record<string, UnderlayStyle> }>(() => ({ of: readStyles() }));

/** A style read back safely: a colour as #rrggbb, an opacity within 5-100 %. */
export function normalizeUnderlayStyle(s: Partial<UnderlayStyle> | undefined): UnderlayStyle {
  const color = typeof s?.color === 'string' && /^#[0-9a-f]{6}$/i.test(s.color) ? s.color.toLowerCase() : null;
  const o = typeof s?.opacity === 'number' && Number.isFinite(s.opacity) ? s.opacity : DEFAULT_UNDERLAY_STYLE.opacity;
  return { color, opacity: Math.min(1, Math.max(0.05, o)) };
}

/**
 * A plan's underlay look (decision 2591): the one its view keeps (`underlayStyle`, saved with the project), else the one this
 * browser remembered for the plan before (adopted into the view at its first change), else the default.
 */
export function viewUnderlayStyle(viewStyle: unknown, legacy: Partial<UnderlayStyle> | undefined): UnderlayStyle {
  if (viewStyle && typeof viewStyle === 'object') return normalizeUnderlayStyle(viewStyle as Partial<UnderlayStyle>);
  return normalizeUnderlayStyle(legacy);
}

/**
 * Changes a plan's underlay look, one undo step: the whole look as shown with the change, so a look a browser remembered goes
 * into the view whole. A level's default plan (`plan:<storey>`) is saved as its plan view with it, `underlay` (the reference
 * level this browser chose for it) going along. The id of the view that keeps it.
 */
export async function setViewUnderlayStyle(viewId: string, shown: UnderlayStyle, patch: Partial<UnderlayStyle>, underlay?: string | null): Promise<string | null> {
  const next = normalizeUnderlayStyle({ ...shown, ...patch });
  const r = (await execute('view.setUnderlayStyle', { id: viewId, color: next.color, opacity: next.opacity, ...(underlay ? { underlay } : {}) })) as { id?: string } | null;
  return r?.id ?? null;
}

/** The feColorMatrix values that paint every drawn pixel of the underlay in one colour, keeping its alpha. */
export function tintMatrix(color: string): string {
  const n = (i: number) => (parseInt(color.slice(i, i + 2), 16) / 255).toFixed(4);
  return `0 0 0 0 ${n(1)} 0 0 0 0 ${n(3)} 0 0 0 0 ${n(5)} 0 0 0 1 0`;
}
