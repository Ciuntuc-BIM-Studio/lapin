/**
 * A spiral's or curved stair's size (in-app report #323), as the engine's StairSpec.RoundSize works it out: by its inner radius
 * and width (as before), its outer radius and width (the inner radius what is left, never under 30 mm), or both radii (the width
 * between them). Shown in the stair configurator beside the two values given.
 */
export interface RoundSpec { width: number; innerRadius?: number; radiusBy?: 'inner' | 'outer' | 'both'; outerRadius?: number }

export function roundSize(spec: RoundSpec): { inner: number; width: number } {
  const inner = Math.max(0.03, spec.innerRadius ?? 0.1);
  const outer = spec.outerRadius ?? 0;
  if (spec.radiusBy === 'outer' && outer > 0) {
    const i = Math.max(0.03, outer - spec.width);
    return { inner: i, width: Math.max(0.1, outer - i) };
  }
  if (spec.radiusBy === 'both' && outer > 0) return { inner, width: Math.max(0.1, outer - inner) };
  return { inner, width: spec.width };
}
