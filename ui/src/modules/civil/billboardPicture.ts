/**
 * A billboard's picture made ready (in-app idea #312, decision 3727): a colour of it made see-through (picked on the preview, with a
 * tolerance for its near shades), its name from the file's, and its size in the model from its group's usual height and the
 * picture's proportion. The dialog (EntourageKindsDialog) draws and asks; these are its rules.
 */

/** A group's usual height (m): what a new picture kind of it stands as, before the user changes it. */
export const GROUP_HEIGHT: Record<string, number> = { person: 1.75, car: 1.5, plant: 6, animal: 0.8, other: 1.75 };

export const groupHeight = (group: string): number => GROUP_HEIGHT[group] ?? 1.75;

/** The width (m) a picture of this proportion (its height over its width) has at that height, kept within the engine's limits. */
export const widthFor = (height: number, aspect: number): number =>
  Math.min(40, Math.max(0.1, Math.round((height / Math.max(0.05, aspect)) * 1000) / 1000));

/** A file's name without its extension (a pasted picture has none: "Picture"). */
export const nameOf = (file: string | undefined): string => (file ? file.replace(/\.[^.]+$/, '').trim() : '') || 'Picture';

/**
 * The pixels within `tolerance` (0–255, the largest of the three channels' differences) of `key` made see-through, in place; a
 * pixel a little further (up to twice the tolerance) half see-through, so the cut leaves no hard fringe. Returns how many it cleared.
 */
export function keyOut(px: Uint8ClampedArray, key: readonly [number, number, number], tolerance: number): number {
  const tol = Math.max(0, Math.min(255, tolerance));
  let cleared = 0;
  for (let i = 0; i + 3 < px.length; i += 4) {
    const d = Math.max(Math.abs(px[i] - key[0]), Math.abs(px[i + 1] - key[1]), Math.abs(px[i + 2] - key[2]));
    if (d <= tol) { px[i + 3] = 0; cleared++; }
    else if (tol > 0 && d <= 2 * tol) px[i + 3] = Math.min(px[i + 3], Math.round((255 * (d - tol)) / tol));
  }
  return cleared;
}

/** `#rrggbb` of a pixel. */
export const hexOf = (r: number, g: number, b: number): string => `#${[r, g, b].map((v) => v.toString(16).padStart(2, '0')).join('')}`;
