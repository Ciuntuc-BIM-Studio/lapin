/**
 * The underlay of a plan: another storey's drawing under this one's, faded,
 * not picked or edited, but snapped to (a wall over the one below). Chosen
 * per storey shown and remembered in this browser; not part of the project.
 */

import { create } from 'zustand';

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

export const DEFAULT_UNDERLAY_STYLE: UnderlayStyle = { color: null, opacity: 0.32 };

const STYLE_KEY = 'lapin.underlay.style';

function readStyles(): Record<string, UnderlayStyle> {
  try { return JSON.parse(localStorage.getItem(STYLE_KEY) ?? '{}') as Record<string, UnderlayStyle>; } catch { return {}; }
}

/** The looks of the underlays, per plan (its view, or its level), remembered in this browser. */
export const useUnderlayStyle = create<{ of: Record<string, UnderlayStyle> }>(() => ({ of: readStyles() }));

/** A style read back safely: a colour as #rrggbb, an opacity within 5-100 %. */
export function normalizeUnderlayStyle(s: Partial<UnderlayStyle> | undefined): UnderlayStyle {
  const color = typeof s?.color === 'string' && /^#[0-9a-f]{6}$/i.test(s.color) ? s.color.toLowerCase() : null;
  const o = typeof s?.opacity === 'number' && Number.isFinite(s.opacity) ? s.opacity : DEFAULT_UNDERLAY_STYLE.opacity;
  return { color, opacity: Math.min(1, Math.max(0.05, o)) };
}

export function setUnderlayStyle(key: string, patch: Partial<UnderlayStyle>): void {
  const of = { ...useUnderlayStyle.getState().of };
  of[key] = normalizeUnderlayStyle({ ...normalizeUnderlayStyle(of[key]), ...patch });
  useUnderlayStyle.setState({ of });
  try { localStorage.setItem(STYLE_KEY, JSON.stringify(of)); } catch { /* the look lasts this session */ }
}

/** The feColorMatrix values that paint every drawn pixel of the underlay in one colour, keeping its alpha. */
export function tintMatrix(color: string): string {
  const n = (i: number) => (parseInt(color.slice(i, i + 2), 16) / 255).toFixed(4);
  return `0 0 0 0 ${n(1)} 0 0 0 0 ${n(3)} 0 0 0 0 ${n(5)} 0 0 0 1 0`;
}
