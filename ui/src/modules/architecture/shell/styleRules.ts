/**
 * The Look step's style cards (docs/plan-shell-simple.md item 7, decision 3849): each style (Modern, Traditional, Brick, the
 * project's own) as a card with a picture drawn from its own rules, and three fields under the one chosen (the shell walls'
 * thickness, the roof, the frames' colour) mapped onto the style's rules: a change saves the project's copy of the style, as
 * *Edit styles…* does (a built-in one saved becomes the project's own of the same name, which wins over it). The JSON stays
 * under Advanced. Pure: `StyleCards.tsx` draws them.
 *
 * Why a drawn picture and not a rendered one: it is made from the style's rules every time (its walls' finish, its roof, its
 * frames), so it follows each change on the card and is never stale or retaken; it needs no image files, works the same in the
 * desktop app and the browser, and costs nothing to draw. A rendered thumbnail would have to be retaken whenever a style changes.
 */

import type { LayoutStyle } from './StylesDialog';

type Rules = Record<string, unknown>;
const obj = (v: unknown): Record<string, unknown> | null => (v && typeof v === 'object' && !Array.isArray(v) ? v as Record<string, unknown> : null);

/** Lapin's shell walls when a style does not say (LayoutBuild.DefaultThickness). */
export const DEFAULT_WALL = 0.3;

interface Layer { material?: string; thickness?: number; core?: boolean }
const layersOf = (rules: Rules): Layer[] | null => {
  const shell = obj(obj(rules.types)?.shell);
  return Array.isArray(shell?.layers) ? shell!.layers as Layer[] : null;
};

/** The shell walls' thickness a style builds (m): a thickness, a type's layers summed; null for a wall type named by name. */
export function wallThickness(rules: Rules): number | null {
  const shell = obj(rules.types)?.shell;
  if (typeof shell === 'number') return shell;
  if (typeof shell === 'string') return null;
  const layers = layersOf(rules);
  if (layers) return Math.round(layers.reduce((s, l) => s + (l.thickness ?? 0), 0) * 1e6) / 1e6;
  const t = obj(shell)?.thickness;
  return typeof t === 'number' ? t : DEFAULT_WALL;
}

/**
 * The rules with the shell walls `t` m thick: a type with layers keeps its layers, its core taking the difference, and is named
 * again by its new thickness (`Rendered clay block 485`), so the build makes it as a new type; otherwise a thickness.
 */
export function withWallThickness(rules: Rules, t: number): Rules {
  const types = { ...(obj(rules.types) ?? {}) };
  const layers = layersOf(rules);
  const shell = obj(types.shell);
  if (layers && shell) {
    const core = Math.max(0, layers.findIndex((l) => l.core));
    const rest = layers.reduce((s, l, i) => (i === core ? s : s + (l.thickness ?? 0)), 0);
    const coreT = Math.round((t - rest) * 1e6) / 1e6;
    if (coreT > 0.01) {
      const name = typeof shell.name === 'string' ? shell.name.replace(/\s*\d+$/, '') : 'Shell wall';
      types.shell = { ...shell, name: `${name} ${Math.round(t * 1000)}`, layers: layers.map((l, i) => (i === core ? { ...l, thickness: coreT } : l)) };
      return { ...rules, types };
    }
  }
  types.shell = t;
  return { ...rules, types };
}

/** The roof kinds a card offers, with their rules (pitches and eaves indicative). */
export const ROOF_KINDS = ['flat', 'gable', 'hipped', 'none'] as const;
export type RoofKind = (typeof ROOF_KINDS)[number];
export const ROOF_LABELS: Record<RoofKind, string> = { flat: 'Flat, with a parapet', gable: 'Gable', hipped: 'Hipped', none: 'No roof' };

/** The roof a style's rules ask for, in the card's words (shed and others read as their nearest). */
export function roofKind(roof: unknown): RoofKind {
  if (roof == null || roof === false) return 'none';
  const kind = typeof roof === 'string' ? roof : (obj(roof)?.kind as string | undefined) ?? 'hipped';
  const k = kind.toLowerCase();
  return k === 'flat' ? 'flat' : k === 'gable' || k === 'gabled' ? 'gable' : 'hipped';
}

/** The rules with the roof of that kind: its pitch and eaves kept from the style when it had a sloped roof. */
export function withRoof(rules: Rules, kind: RoofKind): Rules {
  const was = obj(rules.roof);
  const next = { ...rules };
  if (kind === 'none') { delete next.roof; return next; }
  if (kind === 'flat') next.roof = { kind: 'flat', parapet: typeof was?.parapet === 'number' ? was.parapet : 0.6 };
  else next.roof = { kind, pitch: typeof was?.pitch === 'number' ? was.pitch : kind === 'gable' ? 40 : 35, overhang: typeof was?.overhang === 'number' ? was.overhang : 0.5 };
  return next;
}

/** The rules with their windows' and outside doors' frames that colour. */
export const withFrame = (rules: Rules, colour: string): Rules => ({ ...rules, frame: colour });

/** What the picture shows: the walls' finish colour, the roof, its parapet, the frames. */
export interface Picture { wall: string; roof: RoofKind; frame: string; label: string }

/** A wall's finish by its outer layer's material: brick red, timber brown, concrete grey, else a light render. */
export function finishOf(rules: Rules): { colour: string; label: string } {
  const outer = (layersOf(rules)?.[0]?.material ?? (obj(obj(rules.types)?.shell)?.material as string | undefined) ?? '').toLowerCase();
  if (/brick|cărămid/.test(outer)) return { colour: '#a8553a', label: 'brick' };
  if (/timber|wood|lemn/.test(outer)) return { colour: '#9b7653', label: 'timber' };
  if (/concrete|beton/.test(outer)) return { colour: '#a7a9a8', label: 'concrete' };
  if (/lime|var/.test(outer)) return { colour: '#efe7d6', label: 'lime render' };
  return { colour: '#f1f0ec', label: 'render' };
}

/** A style's picture, from its rules: what its card draws. */
export function pictureOf(style: Pick<LayoutStyle, 'rules'> & { frame?: string }): Picture {
  const f = finishOf(style.rules);
  return { wall: f.colour, roof: roofKind(style.rules.roof), frame: style.frame ?? (typeof style.rules.frame === 'string' ? style.rules.frame : '#f2f2f2'), label: f.label };
}

/** The command a field's change runs: the style saved with its new rules (a built-in one as the project's copy of the same name). */
export function saveArgs(style: LayoutStyle, rules: Rules): { id: string; name: string; rules: Rules } {
  return { id: style.id, name: style.name, rules };
}

/** The cards in order: Lapin's built-in styles first (Modern, Traditional, Brick), then the project's own, by name. */
export function cardOrder(styles: LayoutStyle[]): LayoutStyle[] {
  const builtIn = ['Modern', 'Traditional', 'Brick'];
  const rank = (s: LayoutStyle) => { const i = builtIn.findIndex((n) => n.toLowerCase() === s.name.toLowerCase()); return i >= 0 ? i : builtIn.length; };
  return [...styles].sort((a, b) => rank(a) - rank(b) || a.name.localeCompare(b.name));
}
