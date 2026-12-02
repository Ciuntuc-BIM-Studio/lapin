/**
 * Still images on tiles (docs/plan-render.md, S5): a picture larger than the GPU's textures is rendered in pieces, each the
 * whole camera seen through `camera.setViewOffset`, and stitched. Pure (the plan of the pieces, the stitching, the camera's
 * window) so the stitching is tested without a GPU.
 *
 * Each piece is rendered a margin larger than the part of it that is kept: the denoiser (à-trous, five passes) and the
 * guides read pixels around a pixel, and at a piece's edge those would be missing; the margin gives them real neighbours,
 * and only the core is copied into the picture, so no edge of a piece is ever in it. At the picture's own edge there is no
 * margin (nothing is beyond it).
 */

export interface Tile {
  /** The core, kept: its place in the picture (px, from the top left) and size. */
  x: number; y: number; w: number; h: number;
  /** What is rendered: the core and its margin (clipped to the picture). */
  rx: number; ry: number; rw: number; rh: number;
}

/** The side of a piece rendered, margin included, and the margin: 2048 − 2 × 64 = 1920 px kept per piece. */
export const TILE_SIDE = 2048;
export const TILE_MARGIN = 64;

/** The largest side of a picture (px) and its largest area (px²: 16384 × 16384 is 1 GB as 8-bit RGBA). */
export const MAX_SIDE = 16384;
export const MAX_AREA = 16384 * 16384;

/** A picture's size held to what Lapin can write: the sides to MAX_SIDE, the area to MAX_AREA, the ratio kept. */
export function fitSize(width: number, height: number): { width: number; height: number } {
  let k = Math.min(1, MAX_SIDE / Math.max(width, height), Math.sqrt(MAX_AREA / (width * height)));
  if (!(k > 0)) k = 1;
  return { width: Math.max(1, Math.floor(width * k)), height: Math.max(1, Math.floor(height * k)) };
}

/** Whether a picture needs pieces for a GPU whose textures reach `maxTexture` px. */
export function needsTiles(width: number, height: number, maxTexture: number, side = TILE_SIDE): boolean {
  return Math.max(width, height) > Math.min(side, maxTexture);
}

/**
 * The pieces of a picture, row by row. A picture that fits in one piece is one (core = all, no margin). The cores share
 * the picture evenly (no sliver of a piece at the end) and never exceed `side − 2 × margin`.
 */
export function planTiles(width: number, height: number, side = TILE_SIDE, margin = TILE_MARGIN): Tile[] {
  if (width <= side && height <= side) return [{ x: 0, y: 0, w: width, h: height, rx: 0, ry: 0, rw: width, rh: height }];
  const core = Math.max(16, side - 2 * margin);
  const cut = (total: number): [number, number][] => {
    if (total <= side) return [[0, total]];
    const n = Math.ceil(total / core);
    const out: [number, number][] = [];
    for (let i = 0; i < n; i++) { const a = Math.round((i * total) / n), b = Math.round(((i + 1) * total) / n); out.push([a, b - a]); }
    return out;
  };
  const tiles: Tile[] = [];
  for (const [y, h] of cut(height)) {
    for (const [x, w] of cut(width)) {
      const rx = Math.max(0, x - margin), ry = Math.max(0, y - margin);
      const rx2 = Math.min(width, x + w + margin), ry2 = Math.min(height, y + h + margin);
      tiles.push({ x, y, w, h, rx, ry, rw: rx2 - rx, rh: ry2 - ry });
    }
  }
  return tiles;
}

/** The arguments of `camera.setViewOffset(fullWidth, fullHeight, x, y, width, height)` for the piece's rendered window. */
export function viewOffsetOf(t: Tile, width: number, height: number): [number, number, number, number, number, number] {
  return [width, height, t.rx, t.ry, t.rw, t.rh];
}

/**
 * Copies a piece's core into the picture. `piece` is what a GL read-back gives (bottom row first, `channels` values per
 * pixel (`pieceChannels`, the picture's `channels` of them kept), the piece's rendered window `rw × rh`), `picture` the whole
 * image top row first.
 */
export function stitch(picture: Uint8Array | Uint16Array, width: number, t: Tile, piece: Uint8Array | Uint16Array | Float32Array, channels: number, convert?: (v: number) => number, pieceChannels = channels): void {
  const dx = t.x - t.rx, dy = t.y - t.ry;
  for (let row = 0; row < t.h; row++) {
    // Row `row` of the core, from the top of the picture, is row dy + row from the top of the piece: from the bottom, rh − 1 − (dy + row).
    const from = (t.rh - 1 - (dy + row)) * t.rw * pieceChannels + dx * pieceChannels;
    const to = ((t.y + row) * width + t.x) * channels;
    if (pieceChannels === channels && !convert) { picture.set((piece as Uint8Array).subarray(from, from + t.w * channels), to); continue; }
    // A piece read back as RGBA into a picture of RGB: the channels it keeps, converted if need be.
    for (let px = 0; px < t.w; px++) for (let c = 0; c < channels; c++) { const v = piece[from + px * pieceChannels + c]; picture[to + px * channels + c] = convert ? convert(v) : v; }
  }
}

/** A float in 0–1 (sRGB-encoded) as a 16-bit value. */
export const to16 = (v: number): number => Math.max(0, Math.min(65535, Math.round(v * 65535)));
