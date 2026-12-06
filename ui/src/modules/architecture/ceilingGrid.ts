/**
 * A false ceiling's grid moved or turned, its outline staying (report 184, decision 1271): the engine keeps the grid's origin
 * (`origin`, by default the outline's middle less half a cell, so the cut tiles at the edges come out even) and its own turn
 * (`gridRotation`, degrees on top of the type's rotation) apart from the outline (Ceilings.cs). In a plan a selected ceiling
 * shows a grip on the origin (drag: the grid follows) and one a cell along its first direction (drag: it turns about the
 * origin); Properties has the same as numbers, and Centre the grid takes the origin back to its default.
 */

import type { NodeDto } from '../../engine/protocol';
import type { Grip, Vec2 } from '../../platform/module';
import { fromPairs } from '../../viewport/contour';

/** What the grid needs of the ceiling's type (CeilingSpec). */
export interface GridSpec { tileWidth: number; tileLength: number; rotation: number }

export const DEFAULT_GRID: GridSpec = { tileWidth: 0.6, tileLength: 0.6, rotation: 0 };

const num = (v: unknown, d: number) => (typeof v === 'number' && Number.isFinite(v) ? v : d);

/** The type's spec as the grid reads it (the engine's defaults where it says nothing). */
export function gridSpecOf(type: NodeDto | null | undefined): GridSpec {
  const s = (type?.props.spec ?? {}) as Record<string, unknown>;
  return { tileWidth: num(s.tileWidth, 0.6), tileLength: num(s.tileLength, 0.6), rotation: num(s.rotation, 0) };
}

/** The grid as laid now: its origin (the ceiling's own, else the default), its own turn and its first direction. */
export function gridFrame(node: NodeDto, spec: GridSpec): { origin: Vec2; own: boolean; turn: number; angle: number; u: Vec2; v: Vec2 } {
  const turn = num(node.props.gridRotation, 0);
  const angle = spec.rotation + turn;
  const a = (angle * Math.PI) / 180;
  const u = { x: Math.cos(a), y: Math.sin(a) }, v = { x: -u.y, y: u.x };
  const o = Array.isArray(node.props.origin) && node.props.origin.length === 2 ? { x: Number(node.props.origin[0]), y: Number(node.props.origin[1]) } : null;
  if (o && Number.isFinite(o.x) && Number.isFinite(o.y)) return { origin: o, own: true, turn, angle, u, v };
  const pts = fromPairs(node.props.contour);
  const mid = pts.length ? { x: pts.reduce((t, p) => t + p.x, 0) / pts.length, y: pts.reduce((t, p) => t + p.y, 0) / pts.length } : { x: 0, y: 0 };
  const w = spec.tileWidth / 2, l = spec.tileLength / 2;
  return { origin: { x: mid.x - u.x * w - v.x * l, y: mid.y - u.y * w - v.y * l }, own: false, turn, angle, u, v };
}

/** A turn (degrees) kept between −180 and 180, to a tenth of a degree. */
export const normTurn = (deg: number): number => {
  let t = ((deg % 360) + 540) % 360 - 180;
  if (t === -180) t = 180;
  return Math.round(t * 10) / 10;
};

/** The grid's own turn that lays its first direction towards a point from the origin. */
export function turnTowards(origin: Vec2, to: Vec2, spec: GridSpec): number | null {
  if (Math.hypot(to.x - origin.x, to.y - origin.y) < 1e-6) return null;
  return normTurn((Math.atan2(to.y - origin.y, to.x - origin.x) * 180) / Math.PI - spec.rotation);
}

/** The grid's grips: its origin, and a cell along its first direction to turn it. */
export function ceilingGridGrips(node: NodeDto, spec: GridSpec): Grip[] {
  if (fromPairs(node.props.contour).length < 3) return [];
  const f = gridFrame(node, spec);
  const reach = Math.max(spec.tileWidth, 0.3);
  const handle = { x: f.origin.x + f.u.x * reach, y: f.origin.y + f.u.y * reach };
  return [
    {
      key: 'gridOrigin', kind: 'move', at: f.origin, yields: true,
      title: 'Grid origin: drag to move the grid (the outline stays)',
      step: (to) => ({ command: 'architecture.updateCeiling', args: { id: node.id, origin: [Math.round(to.x * 1e6) / 1e6, Math.round(to.y * 1e6) / 1e6] } }),
    },
    {
      key: 'gridTurn', kind: 'rotate', at: handle, yields: true, center: f.origin,
      title: 'Drag: turn the grid about its origin (the outline stays)',
      step: (to) => {
        const turn = turnTowards(f.origin, to, spec);
        if (turn == null || Math.abs(turn - f.turn) < 1e-9) return null;
        // The origin is kept where it is shown, so the grid turns about it even where it was the default.
        return { command: 'architecture.updateCeiling', args: { id: node.id, gridRotation: turn, ...(f.own ? {} : { origin: [f.origin.x, f.origin.y] }) } };
      },
    },
  ];
}
