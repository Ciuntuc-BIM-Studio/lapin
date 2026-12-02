/**
 * Camera paths and the sun's time-lapse (docs/plan-render.md, S7). A path is a few keys (where the camera stands, what it
 * looks at, its field of view, and when, in seconds); the camera between them follows a Catmull-Rom spline through the keys
 * (it passes through every key, with no overshoot to a stop at the ends), so a video is one smooth flight. The sun's track
 * is the other way to make a video: the camera stays and the day and hour run from one value to another. Pure; the frames
 * are rendered by movieRun.ts.
 */

export type V3 = [number, number, number];

/** What the camera sees one frame: where it stands, what it looks at, its vertical field of view (degrees). */
export interface Shot { position: V3; target: V3; fov: number; /** Which way is up in the picture (default: +z); a panorama's top and bottom faces need their own. */ up?: V3 }

export interface Key extends Shot { /** Seconds from the start. */ time: number }

/**
 * One segment of the Catmull-Rom curve between values p1 (at t1) and p2 (at t2), u 0–1 along it. The tangents are the
 * Catmull-Rom ones, the slope between the neighbours in time (the segment's own at the ends), so the curve is smooth in
 * time (the speed does not jump at a key) even when the keys are not evenly spaced.
 */
export function catmullRom(p0: number, p1: number, p2: number, p3: number, u: number, t0 = 0, t1 = 1, t2 = 2, t3 = 3): number {
  const dt = t2 - t1;
  const m1 = (p2 - p0) / (t2 - t0) * dt, m2 = (p3 - p1) / (t3 - t1) * dt;
  const u2 = u * u, u3 = u2 * u;
  return (2 * u3 - 3 * u2 + 1) * p1 + (u3 - 2 * u2 + u) * m1 + (-2 * u3 + 3 * u2) * p2 + (u3 - u2) * m2;
}

/** The keys in time order, each at least a millisecond after the one before. */
export function orderedKeys(keys: readonly Key[]): Key[] {
  const sorted = [...keys].sort((a, b) => a.time - b.time);
  for (let i = 1; i < sorted.length; i++) if (sorted[i].time <= sorted[i - 1].time) sorted[i] = { ...sorted[i], time: sorted[i - 1].time + 0.001 };
  return sorted;
}

/** The shot at a time: the first key's before it, the last key's after it. */
export function shotAt(keys: readonly Key[], time: number): Shot {
  const k = orderedKeys(keys);
  if (k.length === 0) throw new Error('A path needs at least one key.');
  if (k.length === 1 || time <= k[0].time) return { position: k[0].position, target: k[0].target, fov: k[0].fov };
  const last = k[k.length - 1];
  if (time >= last.time) return { position: last.position, target: last.target, fov: last.fov };
  let i = 0;
  while (k[i + 1].time < time) i++;
  // The neighbours of the segment; at the ends the segment's own end stands in (its slope is the segment's).
  const a = k[Math.max(0, i - 1)], b = k[i], c = k[i + 1], d = k[Math.min(k.length - 1, i + 2)];
  const u = (time - b.time) / (c.time - b.time);
  const t0 = a === b ? b.time - (c.time - b.time) : a.time, t3 = d === c ? c.time + (c.time - b.time) : d.time;
  const at = (get: (x: Key) => number) => {
    const p0 = a === b ? 2 * get(b) - get(c) : get(a), p3 = d === c ? 2 * get(c) - get(b) : get(d);
    return catmullRom(p0, get(b), get(c), p3, u, t0, b.time, c.time, t3);
  };
  const v3 = (get: (x: Key) => V3): V3 => [0, 1, 2].map((n) => at((x) => get(x)[n])) as V3;
  return { position: v3((x) => x.position), target: v3((x) => x.target), fov: at((x) => x.fov) };
}

/** How long a path runs, seconds. */
export const durationOf = (keys: readonly Key[]): number => (keys.length < 2 ? 0 : Math.max(...keys.map((k) => k.time)) - Math.min(...keys.map((k) => k.time)));

/** The frames of a clip: one at the start and one at the end, `fps` a second between. */
export const frameCount = (seconds: number, fps: number): number => Math.max(1, Math.round(Math.max(0, seconds) * fps) + 1);

/** A clip's seconds into it, for frame i of n (n frames spread from 0 to `seconds`). */
export const timeOfFrame = (i: number, n: number, seconds: number): number => (n <= 1 ? 0 : (i / (n - 1)) * seconds);

/** The keys moved so the first is at time 0 (a path made of keys whose times were set from the clock). */
export function fromStart(keys: readonly Key[]): Key[] {
  const k = orderedKeys(keys);
  const t0 = k[0]?.time ?? 0;
  return k.map((x) => ({ ...x, time: x.time - t0 }));
}

// ─── The sun's track ───

/** A day (YYYY-MM-DD) and an hour (0–24, decimal) at one end of the track. */
export interface SunStop { date: string; hour: number }
export interface SunTrack { from: SunStop; to: SunStop }

const dayNumber = (date: string): number => { const [y, m, d] = date.split('-').map(Number); return Date.UTC(y, (m || 1) - 1, d || 1) / 86_400_000; };
const dateOf = (n: number): string => new Date(Math.round(n) * 86_400_000).toISOString().slice(0, 10);

/** The sun's day and hour a fraction (0–1) along the track: the day and the hour each run straight from one end to the other. */
export function sunAt(track: SunTrack, f: number): SunStop {
  const k = Math.min(1, Math.max(0, f));
  const d0 = dayNumber(track.from.date), d1 = dayNumber(track.to.date);
  return { date: dateOf(d0 + (d1 - d0) * k), hour: track.from.hour + (track.to.hour - track.from.hour) * k };
}
