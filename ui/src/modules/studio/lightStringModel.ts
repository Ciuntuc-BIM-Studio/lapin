/**
 * The rules of Modify → Light string (the Christmas model's gap 3): the dialog's answers made the arguments of
 * `studio.lightString`, its fields shown by the line chosen, and what is wrong said by its field. The line is points clicked in a
 * plan (at a height), a line or 3D path clicked, or a spiral round an upright axis (a tree's garland); the copies by spacing or
 * by count; a sag between the points (or hooks every so far) for scallops; an optional thin cable.
 */

export type LineBy = 'points' | 'along' | 'spiral';
export type Answers = Record<string, string | number>;

/** Which fields the dialog shows for the answers as typed. */
export function lightFieldShown(key: string, v: Record<string, string>): boolean {
  const by = v.line as LineBy | undefined;
  switch (key) {
    case 'spacing': return v.by !== 'count';
    case 'count': return v.by === 'count';
    case 'z': return by === 'points';
    case 'sag': case 'sagEvery': case 'sagShape': return by !== 'spiral';
    case 'cx': case 'cy': case 'sz': case 'height': case 'turns': case 'radius': case 'radiusTop': return by === 'spiral';
    default: return true;
  }
}

/** What is wrong with the answers, by its field; null when nothing is. */
export function checkLight(a: Answers): { key: string; message: string } | null {
  if (a.by === 'count' && !(Number(a.count) >= 2)) return { key: 'count', message: 'A string has two copies at least.' };
  if (a.by !== 'count' && !(Number(a.spacing) > 0)) return { key: 'spacing', message: 'The spacing must be more than nothing.' };
  if (Number(a.sag) < 0) return { key: 'sag', message: 'The sag is 0 or more.' };
  if (a.line === 'spiral') {
    if (!(Number(a.turns) > 0)) return { key: 'turns', message: 'A spiral turns more than nothing.' };
    if (!(Number(a.radius) >= 0) || !(Number(a.radiusTop) >= 0) || Number(a.radius) + Number(a.radiusTop) <= 0) return { key: 'radius', message: 'A spiral needs a radius at its bottom, at its top, or both.' };
  }
  if (Number(a.cable) < 0) return { key: 'cable', message: 'The cable\'s radius is 0 (none) or more.' };
  return null;
}

/** The rule's arguments from the answers (the line's own added by the caller: points, along, or the spiral here). */
export function lightArgs(a: Answers): Record<string, unknown> {
  const o: Record<string, unknown> = {};
  if (a.by === 'count') o.count = Math.round(Number(a.count)); else o.spacing = Number(a.spacing);
  if (a.line !== 'spiral' && Number(a.sag) > 0) {
    o.sag = Number(a.sag);
    if (Number(a.sagEvery) > 0) o.sagEvery = Number(a.sagEvery);
    o.sagShape = a.sagShape === 'parabola' ? 'parabola' : 'catenary';
  }
  if (a.line === 'points') o.z = Number(a.z);
  if (a.line === 'spiral') {
    o.spiral = { center: [Number(a.cx), Number(a.cy)], z: Number(a.sz), height: Number(a.height), turns: Number(a.turns), radius: Number(a.radius), radiusTop: Number(a.radiusTop) };
  }
  if (Number(a.cable) > 0) o.cable = Number(a.cable);
  return o;
}

/** Points clicked in a plan at the string's height: [[x, y, z]…]. */
export const clickedPoints = (pts: { x: number; y: number }[], z: number): number[][] => pts.map((p) => [p.x, p.y, z]);
