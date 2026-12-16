/**
 * The drafting fill chosen before drawing (in-app report #226, decision 1124): like the current layer, it stays for the session,
 * and every polyline (open or closed), rectangle, circle, ellipse or spline drawn while it is on takes it, in the same undo step
 * as the shape (`drafting.draw`'s `infill`). Solid fills in its colour (none: the line's), a hatch is its pattern, scale, angle
 * and background.
 */

export interface DrawFill {
  /** SOLID, or a hatch pattern's name. */
  pattern: string;
  scale?: number;
  angle?: number;
  /** A solid fill's colour, or a hatch's background (#rrggbb); none: the line's colour, a transparent background. */
  background?: string | null;
  /** A hatch's size: on paper (the same at every scale) or real (following the view's scale); none: as its pattern is (report #157, decision 1263). */
  units?: 'paper' | 'model' | null;
  /** The fill's opacity, 0–100 % (a solid fill's colour, a hatch's background; in-app report #257, decision 2180); none: opaque. */
  fillOpacity?: number | null;
  /** A wipeout (in-app report #310): the paper's colour, covering what is under it; Create similar on a wipeout carries it. */
  wipeout?: boolean;
  /** A wipeout's own frame: Always on; none: by WIPEOUTFRAME. */
  frame?: 'on' | null;
}

/**
 * The fill with its units set to `units` (null: the pattern's own), its scale turned by the view's (1:`viewScale`) so the hatch
 * looks as it did at this scale: 1 on paper at 1:50 is 50 real (as `drafting.updateDraft` does, decision 711). `was` is the
 * units the hatch was drawn in before (its own, else its pattern's).
 */
export function withFillUnits(fill: DrawFill, units: 'paper' | 'model' | null, was: 'paper' | 'model', now: 'paper' | 'model', viewScale: number): DrawFill {
  const s0 = fill.scale ?? 1;
  const scale = was === now ? s0 : Math.round((now === 'model' ? s0 * viewScale : s0 / viewScale) * 1e9) / 1e9;
  return { ...fill, units, scale };
}

/** The commands whose shapes take the fill: those that draw shapes able to carry one. */
export const FILL_COMMANDS: ReadonlySet<string> = new Set(['PLINE', 'RECTANGLE', 'CIRCLE', 'ELLIPSE', 'POLYGON', 'SPLINE', 'FREEHAND']);

export const isSolid = (f: DrawFill | null | undefined) => !!f && f.pattern.toUpperCase() === 'SOLID';

/** `drafting.draw`'s `infill` for what `command` draws with the fill `fill`; null: none (no fill, or a command whose shapes take none). */
export function drawFillArgs(command: string | null | undefined, fill: DrawFill | null | undefined): Record<string, unknown> | null {
  if (!fill || !command || !FILL_COMMANDS.has(command.toUpperCase())) return null;
  const pattern = fill.pattern.trim().toUpperCase() || 'SOLID';
  const o: Record<string, unknown> = { pattern };
  if (pattern !== 'SOLID') {
    if (fill.scale != null && fill.scale > 0) o.scale = fill.scale;
    if (fill.angle != null && Number.isFinite(fill.angle)) o.angle = fill.angle;
    if (fill.units) o.units = fill.units;
  }
  if (fill.background) o.background = fill.background;
  if (fill.fillOpacity != null && Number.isFinite(fill.fillOpacity) && fill.fillOpacity < 100) o.fillOpacity = Math.max(0, fill.fillOpacity);
  if (fill.wipeout) { o.wipeout = true; if (fill.frame === 'on') o.frame = 'on'; }
  return o;
}

/** The fill after choosing none, solid or hatch in the bar: a hatch keeps the pattern it had (LINES45 at first), solid its colour. */
export function withFillKind(fill: DrawFill | null, kind: 'none' | 'solid' | 'hatch', lastPattern = 'LINES45'): DrawFill | null {
  if (kind === 'none') return null;
  if (kind === 'solid') return { pattern: 'SOLID', background: isSolid(fill) ? fill!.background ?? null : null };
  return { pattern: fill && !isSolid(fill) ? fill.pattern : lastPattern, scale: fill?.scale ?? 1, angle: fill?.angle ?? 0, background: isSolid(fill) ? null : fill?.background ?? null };
}

/** What the bar shows the fill as: none, solid or hatch. */
export const fillKind = (f: DrawFill | null | undefined): 'none' | 'solid' | 'hatch' => (!f ? 'none' : isSolid(f) ? 'solid' : 'hatch');
