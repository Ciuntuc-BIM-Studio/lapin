/**
 * Site → Terrain → Breakline (civil.setBreakline): a line the terrain's triangles must keep, a kerb's or a ditch's bottom, drawn
 * as a polyline in plan. Its heights are asked once it is drawn: the ground's as it is now at each point (the edges kept where
 * they are, so a later edit of the points does not smooth them away), or a straight grade from a height at its start to one at
 * its end, evenly along its length. The terrain under its first point takes it; its Properties list each breakline with Remove.
 */

import { Spline } from 'lucide-react';
import type { ToolDef, Vec2 } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { query, useSession } from '../../engine/session';
import { ask, choiceField, lengthField } from '../../shell/AskBox';

export type BreaklineHeights = 'ground' | 'grade';

/**
 * The breakline's points as the terrain keeps them, surveyed (a model height plus the terrain's `datum`): each the ground's
 * height there (`ground`), or the grade from `z0` at its start to `z1` at its end, by length along it (`grade`); heights in and
 * the ground's are model heights. A point with no ground under it takes the nearest one's along the line.
 */
export function breaklinePoints(pts: readonly Vec2[], ground: readonly (number | null)[], mode: BreaklineHeights, z0 = 0, z1 = 0, datum = 0): number[][] {
  const r = (z: number) => Math.round((z + datum) * 1000) / 1000;
  if (mode === 'grade') {
    const along = [0];
    for (let i = 1; i < pts.length; i++) along.push(along[i - 1] + Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y));
    const total = along[along.length - 1] || 1;
    return pts.map((p, i) => [p.x, p.y, r(z0 + (z1 - z0) * (along[i] / total))]);
  }
  const known = ground.map((z, i) => (z == null ? null : i)).filter((i): i is number => i != null);
  return pts.map((p, i) => {
    const z = ground[i] ?? (known.length ? ground[known.reduce((a, b) => (Math.abs(b - i) < Math.abs(a - i) ? b : a))]! : 0);
    return [p.x, p.y, r(z)];
  });
}

/** The project's terrains, the one selected first. */
function terrains(): string[] {
  const nodes = useSession.getState().nodes;
  const all = [...nodes.values()].filter((n) => n.type === 'IfcGeographicElement' && n.props.predefinedType === 'TERRAIN').map((n) => n.id);
  const sel = useUi.getState().selected.find((id) => all.includes(id));
  return sel ? [sel, ...all.filter((id) => id !== sel)] : all;
}

const elevation = (id: string, p: Vec2) => query<number | null>('civil.elevationAt', { id, x: p.x, y: p.y }).then((z) => (typeof z === 'number' ? z : null), () => null);

export const breakline: ToolDef = {
  id: 'civil.breakline', label: 'Breakline', icon: Spline,
  tooltip: 'A line the terrain keeps, a kerb or a ditch bottom: drawn in plan, its heights the ground\'s or a grade from its start to its end',
  gesture: { kind: 'polyline' },
  complete: async ({ points }, ctx) => {
    if (points.length < 2) return;
    let terrain: string | null = null;
    let first: number | null = null;
    for (const id of terrains()) { first = await elevation(id, points[0]); if (first != null) { terrain = id; break; } }
    if (!terrain) { notify('Draw the breakline over a terrain.'); return; }
    const ground = await Promise.all(points.map((p) => elevation(terrain!, p)));
    const last = ground[ground.length - 1] ?? first ?? 0;
    const v = await ask('Breakline', [
      choiceField('heights', 'Heights', 'ground', [{ value: 'ground', label: 'the ground\'s at each point' }, { value: 'grade', label: 'a grade from its start to its end' }]),
      { ...lengthField('z0', 'Height at its start', first ?? 0), show: (x) => x.heights === 'grade' },
      { ...lengthField('z1', 'Height at its end', last), show: (x) => x.heights === 'grade' },
    ]);
    if (!v) return;
    const mode = v.heights === 'grade' ? 'grade' : 'ground';
    const datum = Number(useSession.getState().nodes.get(terrain)?.props.datum ?? 0) || 0;
    await ctx.execute('civil.setBreakline', { id: terrain, points: breaklinePoints(points, ground, mode, Number(v.z0 ?? first ?? 0), Number(v.z1 ?? last), datum) });
  },
};
