/**
 * A parcel's setbacks in the terrain's inspector (forum topic 384, decision 1168): what `civil.setbacks` gives, and the
 * arguments `civil.setSetbacks` takes for one change. The setback lines themselves are the engine's, worked out each time.
 */

export const SETBACK_ROLES = ['front', 'side', 'rear'] as const;
export type SetbackRole = (typeof SETBACK_ROLES)[number];

/** The role names the inspector shows. */
export const ROLE_LABELS: Record<SetbackRole, string> = { front: 'Front', side: 'Side', rear: 'Rear' };

export interface SetbackEdge { index: number; length: number; role: SetbackRole | null; own: number | null; distance: number; label: string | null; text: string | null }
export interface Setbacks {
  id: string;
  roles: Partial<Record<SetbackRole, number>>;
  labels: boolean;
  edges: SetbackEdge[];
  lines: { id: string; edge: number; text: string; points: [number, number][] }[];
  area: number | null;
}

/** One change as `civil.setSetbacks` takes it: a role's distance (null clears it). */
export const roleArgs = (terrainId: string, role: SetbackRole, distance: number | null) => ({ terrainId, roles: { [role]: distance } });

/** One edge's field changed (null or '' clears it: the role's distance, the role's name). */
export function edgeArgs(terrainId: string, edge: number, field: 'role' | 'distance' | 'label', value: string | number | null) {
  const v = value === '' || value === 'none' ? null : value;
  return { terrainId, edge, [field]: v };
}

/** The edges given each a role by their direction from the parcel's middle: the one facing `front` (a compass direction or an edge) is the front, the one opposite the rear, the rest the sides. */
export function guessRoles(points: [number, number][], front: number): (SetbackRole | null)[] {
  const n = points.length;
  if (n < 3 || front < 0 || front >= n) return points.map(() => null);
  const mid = (k: number) => { const a = points[k], b = points[(k + 1) % n]; return [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2]; };
  const c = points.reduce((s, p) => [s[0] + p[0] / n, s[1] + p[1] / n], [0, 0]);
  const f = mid(front);
  const fd = [f[0] - c[0], f[1] - c[1]];
  const fl = Math.hypot(fd[0], fd[1]) || 1;
  return points.map((_, k) => {
    if (k === front) return 'front';
    const m = mid(k);
    const d = [m[0] - c[0], m[1] - c[1]];
    const cos = (d[0] * fd[0] + d[1] * fd[1]) / ((Math.hypot(d[0], d[1]) || 1) * fl);
    return cos < -0.7 ? 'rear' : 'side';
  });
}
