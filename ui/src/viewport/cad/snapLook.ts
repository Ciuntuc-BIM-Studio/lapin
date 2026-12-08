/**
 * How the snap markers and their callouts look (forum topic 403): the callout's text size, colour and weight, an outline round
 * its letters (its thickness, colour and opacity) for reading it over a busy drawing, and the marker's size, line thickness and
 * colour. Kept in Preferences → Grid and snaps; the defaults are the look there was (10 px green text in plans, 11 px in 3D,
 * a 10 px marker drawn 2 px wide), so nothing changes until it is set.
 */

export interface SnapLook {
  /** The callout's text size (screen px); null: as before (10 in plans, 11 in 3D). */
  textSize: number | null;
  /** The callout's text colour; null: the marker's. */
  textColor: string | null;
  bold: boolean;
  /** The outline round the callout's letters (px); 0: none. */
  outline: number;
  outlineColor: string;
  /** Its opacity, 0 to 1. */
  outlineOpacity: number;
  /** The marker's size as a share of the usual (1: 10 px across). */
  markerSize: number;
  /** The marker's line thickness (px). */
  lineWidth: number;
  /** The marker's colour (and the callout's when it has none of its own); null: the usual green. */
  markerColor: string | null;
}

export const SNAP_GREEN = '#1f9d55';

export const DEFAULT_SNAP_LOOK: SnapLook = {
  textSize: null, textColor: null, bold: false, outline: 0, outlineColor: '#ffffff', outlineOpacity: 1, markerSize: 1, lineWidth: 2, markerColor: null,
};

export const SNAP_LIMITS = { textSize: [6, 40], outline: [0, 8], markerSize: [0.5, 4], lineWidth: [0.5, 8] } as const;

const colour = (v: unknown): string | null => (typeof v === 'string' && /^#[0-9a-f]{6}$/i.test(v) ? v.toLowerCase() : null);
const within = (v: unknown, [lo, hi]: readonly [number, number], d: number): number => (typeof v === 'number' && Number.isFinite(v) ? Math.min(hi, Math.max(lo, v)) : d);

/** What was kept, anything unreadable at its default. */
export function readSnapLook(v: unknown): SnapLook {
  const o = (v && typeof v === 'object' ? v : {}) as Partial<Record<keyof SnapLook, unknown>>;
  const d = DEFAULT_SNAP_LOOK;
  return {
    textSize: typeof o.textSize === 'number' && Number.isFinite(o.textSize) ? within(o.textSize, SNAP_LIMITS.textSize, 10) : null,
    textColor: colour(o.textColor),
    bold: o.bold === true,
    outline: within(o.outline, SNAP_LIMITS.outline, d.outline),
    outlineColor: colour(o.outlineColor) ?? d.outlineColor,
    outlineOpacity: within(o.outlineOpacity, [0, 1], d.outlineOpacity),
    markerSize: within(o.markerSize, SNAP_LIMITS.markerSize, d.markerSize),
    lineWidth: within(o.lineWidth, SNAP_LIMITS.lineWidth, d.lineWidth),
    markerColor: colour(o.markerColor),
  };
}

/** A colour with an opacity, as CSS takes it. */
export function withOpacity(hex: string, opacity: number): string {
  const n = parseInt(hex.slice(1), 16);
  return `rgba(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}, ${Math.round(opacity * 100) / 100})`;
}

/**
 * The CSS custom properties the look sets on the page (the plans' SVG callouts and the 3D views' HTML ones read them); a
 * property left at its default is absent, so each callout keeps its own usual size.
 */
export function snapLookVars(l: SnapLook): Record<string, string | null> {
  const marker = l.markerColor ?? SNAP_GREEN;
  return {
    '--snap-text-size': l.textSize != null ? `${l.textSize}px` : null,
    '--snap-text-color': l.textColor ?? (l.markerColor ? marker : null),
    '--snap-text-weight': l.bold ? '700' : null,
    '--snap-outline-width': l.outline > 0 ? `${l.outline * 2}px` : null,
    '--snap-outline-color': l.outline > 0 ? withOpacity(l.outlineColor, l.outlineOpacity) : null,
    '--snap-marker-color': l.markerColor,
    '--snap-marker-width': l.lineWidth !== DEFAULT_SNAP_LOOK.lineWidth ? `${l.lineWidth}px` : null,
  };
}

/** The look put on the page's root: each property set, or taken off when it is back at its default. */
export function applySnapLook(l: SnapLook, root: { style: { setProperty(k: string, v: string): void; removeProperty(k: string): void } } | null = typeof document !== 'undefined' ? document.documentElement : null): void {
  if (!root) return;
  for (const [k, v] of Object.entries(snapLookVars(l))) { if (v == null) root.style.removeProperty(k); else root.style.setProperty(k, v); }
}
