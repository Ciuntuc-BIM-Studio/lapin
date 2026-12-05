/**
 * Roof cut-outs (decision 1149, docs/plan-roof-cutout.md): a recessed balcony cut into a slope, a roof opening of a kind of its
 * own beside roof windows and dormers. Its settings as the roof keeps them, the presets the configurator and the tool offer, the
 * settings the next one is put with, and which one the configurator is open on.
 */
import { create } from 'zustand';
import { useUi } from '../../app/store';
import type { Vec2 } from '../../platform/module';

export interface CutoutFields {
  width?: number; depth?: number; front?: 'setback' | 'eave'; floorMode?: 'parapet' | 'level'; floorValue?: number;
  floorTypeId?: string | null; floorThickness?: number; fall?: number; wallTypeId?: string | null; wallThickness?: number;
  backWall?: 'wall' | 'part'; guard?: 'railing' | 'parapet' | 'none'; guardHeight?: number; railStyle?: string; flashing?: boolean; covered?: number;
}

/** The defaults the engine writes out on a new cut-out (RoofCutouts, CutoutFields). */
export const CUTOUT_DEFAULTS: Required<Omit<CutoutFields, 'floorTypeId' | 'wallTypeId'>> = {
  width: 2.5, depth: 2.0, front: 'setback', floorMode: 'parapet', floorValue: 1.0, floorThickness: 0.2, fall: 1.5, wallThickness: 0.2,
  backWall: 'wall', guard: 'railing', guardHeight: 1.0, railStyle: 'bar', flashing: true, covered: 0,
};

export const RAIL_STYLES = ['bar', 'balusters', 'glass', 'cable', 'panel'] as const;

/** A few ready settings: the common roof cut-outs. */
export const CUTOUT_PRESETS: { id: string; label: string; fields: CutoutFields }[] = [
  { id: 'loggia', label: 'Behind a roof parapet', fields: { front: 'setback', floorMode: 'parapet', floorValue: 1.0, guard: 'railing', guardHeight: 1.0, covered: 0 } },
  { id: 'eave', label: 'Open to the eave, railing', fields: { front: 'eave', floorMode: 'level', floorValue: 0, guard: 'railing', guardHeight: 1.0, railStyle: 'bar', covered: 0 } },
  { id: 'eaveGlass', label: 'Open to the eave, glass', fields: { front: 'eave', floorMode: 'level', floorValue: 0, guard: 'railing', guardHeight: 1.0, railStyle: 'glass', covered: 0 } },
  { id: 'eaveParapet', label: 'Open to the eave, parapet', fields: { front: 'eave', floorMode: 'level', floorValue: 0, guard: 'parapet', guardHeight: 1.0, covered: 0 } },
  { id: 'covered', label: 'Part under the roof', fields: { front: 'setback', floorMode: 'parapet', floorValue: 1.0, guard: 'railing', guardHeight: 1.0, depth: 2.6, covered: 0.8 } },
];

/** The settings the Roof cut-out tool puts the next one with. */
export const useCutoutTool = create<CutoutFields>(() => ({ width: CUTOUT_DEFAULTS.width, depth: CUTOUT_DEFAULTS.depth, front: 'setback', guard: 'railing' }));

/** The cut-out the configurator is open on. */
export const useCutoutDialog = create<{ roofId: string | null; id: string | null }>(() => ({ roofId: null, id: null }));

export function openCutout(roofId: string, id: string): void {
  useCutoutDialog.setState({ roofId, id });
  useUi.setState({ dialog: 'roofCutout' });
}

/** A cut-out's frame as the roof tells it (`openingFrames`): the eave's direction, up the slope, and its front line's middle. */
export interface CutoutFrame { d: [number, number]; n: [number, number]; c?: [number, number] }

const round = (v: number) => Math.round(v * 1e4) / 1e4;

/** Its outline in plan: the front line (on the eave when it opens onto it) and the back wall's face. */
export function cutoutOutline(o: { x?: number; y?: number; width?: number; depth?: number }, f: CutoutFrame): Vec2[] {
  const c = f.c ? { x: f.c[0], y: f.c[1] } : { x: o.x ?? 0, y: o.y ?? 0 };
  const a = (o.width ?? CUTOUT_DEFAULTS.width) / 2, b = o.depth ?? CUTOUT_DEFAULTS.depth;
  return ([[-1, 0], [1, 0], [1, 1], [-1, 1]] as const).map(([su, sv]) => ({ x: c.x + f.d[0] * a * su + f.n[0] * b * sv, y: c.y + f.d[1] * a * su + f.n[1] * b * sv }));
}

/**
 * A side dragged (su −1 or 1) or the back (su 0) to `to`: the new width with its middle moved so the other side stays, or the
 * new depth from the front; null when it would be under 800 mm.
 */
export function resizeCutout(o: { x?: number; y?: number; width?: number; depth?: number }, f: CutoutFrame, su: -1 | 0 | 1, to: Vec2): { x?: number; y?: number; width?: number; depth?: number } | null {
  const c = f.c ? { x: f.c[0], y: f.c[1] } : { x: o.x ?? 0, y: o.y ?? 0 };
  const u = (to.x - c.x) * f.d[0] + (to.y - c.y) * f.d[1];
  if (su === 0) {
    const depth = (to.x - c.x) * f.n[0] + (to.y - c.y) * f.n[1];
    return depth < 0.8 - 1e-9 ? null : { depth: round(depth) };
  }
  const a = (o.width ?? CUTOUT_DEFAULTS.width) / 2;
  const width = su * u + a;
  if (width < 0.8 - 1e-9) return null;
  const cu = (u - su * a) / 2;
  return { x: round((o.x ?? 0) + f.d[0] * cu), y: round((o.y ?? 0) + f.d[1] * cu), width: round(width) };
}
