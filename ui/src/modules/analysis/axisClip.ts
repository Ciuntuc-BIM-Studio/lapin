/**
 * A beam's axis in the 3D view, cut to what the camera sees. A point behind the camera projects to the wrong side of the screen, so an axis
 * with one end there cannot be drawn by projecting its points: each chord is clipped against the near and far planes in clip space first.
 * The view's own clipping planes (a section box, a section, the cut above the storeys) cut it before that (`clipToPlanes`).
 */

type Clip = [number, number, number, number];

/** A clipping plane as the 3D view publishes it (three.js': a point is kept where normal·p + constant ≥ 0). */
export interface KeepPlane { normal: readonly number[]; constant: number }

const EPS = 1e-9;

/**
 * Where along the segment a to b the planes keep it, as the parameters (0 at a, 1 at b) of where it enters and leaves: the part a section
 * box or a cut above the storeys leaves of it. Each plane is linear along a segment. Null when none of it is kept.
 */
export function planeSpan(a: readonly number[], b: readonly number[], planes: readonly KeepPlane[]): [number, number] | null {
  let [t0, t1] = [0, 1];
  for (const { normal: n, constant: c } of planes) {
    const ga = n[0]! * a[0]! + n[1]! * a[1]! + n[2]! * a[2]! + c;
    const gb = n[0]! * b[0]! + n[1]! * b[1]! + n[2]! * b[2]! + c;
    if (ga < -EPS && gb < -EPS) return null;
    if (ga < -EPS) t0 = Math.max(t0, ga / (ga - gb));
    else if (gb < -EPS) t1 = Math.min(t1, ga / (ga - gb));
    if (t1 < t0) return null;
  }
  return [t0, t1];
}

/** The runs of a polyline that the planes keep: a chord cut at a plane ends its run, and a chord taken away wholly starts a new one after it. */
export function clipToPlanes(points: number[][], planes: readonly KeepPlane[]): number[][][] {
  if (planes.length === 0) return points.length > 1 ? [points] : [];
  const lerp = (a: number[], b: number[], t: number) => a.map((v, k) => v + (b[k]! - v) * t);
  const runs: number[][][] = [];
  let run: number[][] = [];
  const close = () => { if (run.length > 1) runs.push(run); run = []; };
  for (let i = 0; i + 1 < points.length; i++) {
    const [a, b] = [points[i]!, points[i + 1]!];
    const span = planeSpan(a, b, planes);
    if (!span) { close(); continue; }
    if (span[0] > 0) close();
    if (run.length === 0) run.push(span[0] > 0 ? lerp(a, b, span[0]) : a);
    run.push(span[1] < 1 ? lerp(a, b, span[1]) : b);
    if (span[1] < 1) close();
  }
  close();
  return runs;
}

/** `viewProjection` is a camera's projection × inverse world matrix, column-major (three.js' `Matrix4.elements`). Returns the visible runs as normalised device coordinates. */
export function clipAxis(points: number[][], viewProjection: ArrayLike<number>): [number, number][][] {
  const m = viewProjection;
  const toClip = (p: number[]): Clip => {
    const x = p[0]!, y = p[1]!, z = p[2]!;
    return [
      m[0]! * x + m[4]! * y + m[8]! * z + m[12]!,
      m[1]! * x + m[5]! * y + m[9]! * z + m[13]!,
      m[2]! * x + m[6]! * y + m[10]! * z + m[14]!,
      m[3]! * x + m[7]! * y + m[11]! * z + m[15]!,
    ];
  };
  const ndc = (c: Clip): [number, number] => [c[0] / c[3], c[1] / c[3]];
  const at = (a: Clip, b: Clip, t: number): Clip => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t];

  const runs: [number, number][][] = [];
  let run: [number, number][] = [];
  const close = () => { if (run.length > 1) runs.push(run); run = []; };

  const clip = points.map(toClip);
  for (let i = 0; i + 1 < clip.length; i++) {
    const a = clip[i]!, b = clip[i + 1]!;
    // The visible side of the near plane is z + w ≥ 0 and of the far plane w − z ≥ 0 (z between −w and w); both are linear along the chord.
    let t0 = 0, t1 = 1;
    for (const [da, db] of [[a[2] + a[3], b[2] + b[3]], [a[3] - a[2], b[3] - b[2]]] as const) {
      if (da < 0 && db < 0) { t1 = -1; break; }
      if (da < 0) t0 = Math.max(t0, da / (da - db));
      else if (db < 0) t1 = Math.min(t1, da / (da - db));
    }
    if (t1 < t0) { close(); continue; }
    if (t0 > 0) close();
    if (run.length === 0) run.push(ndc(at(a, b, t0)));
    run.push(ndc(at(a, b, t1)));
    if (t1 < 1) close();
  }
  close();
  return runs;
}
