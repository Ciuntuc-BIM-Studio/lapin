/**
 * The detailed vegetation's pictures (vegetation.ts), drawn by Lapin's own code on a canvas when first needed: no image
 * file, nothing to license. A 1024 px atlas of 4 × 4 cells (CELLS): for each kind a near cluster (a twig with its
 * leaves, a fir's flat spray, a pine's needle tufts, a thuja's scale-like fronds) and a far clump (many small leaves in
 * a blob); and a bark to tile round trunks. Drawn light and nearly neutral: the species' colour tints them (the
 * instances' colour), so one atlas serves every species. The see-through pixels take the leaves' mean colour, so the
 * mip levels do not darken the cards' edges.
 */

import * as THREE from 'three';
import { ATLAS_GRID, CELLS, random } from './vegetation';

const SIZE = 1024;
const CELL = SIZE / ATLAS_GRID;

type Ctx = CanvasRenderingContext2D;

/** A leaf's light colour: a green lighter or darker, warmer or cooler (the species' colour multiplies it). */
function leafColour(rnd: () => number, light = 1): string {
  const l = (0.7 + 0.3 * rnd()) * light;
  const warm = (rnd() - 0.5) * 0.18;
  const r = Math.round(255 * Math.min(1, l * (0.9 + warm)));
  const g = Math.round(255 * Math.min(1, l));
  const b = Math.round(255 * Math.min(1, l * (0.78 - warm * 0.6)));
  return `rgb(${r},${g},${b})`;
}

/** An ovate leaf from its stalk at (0, 0) along +x, `l` long, `w` wide: its blade, a lighter midrib. */
function leaf(ctx: Ctx, l: number, w: number, rnd: () => number, light = 1, lobed = false) {
  ctx.beginPath();
  ctx.moveTo(0, 0);
  if (lobed) {
    // A maple's: five points.
    const pts: [number, number][] = [[0.1, 0.25], [0.35, 0.55], [0.45, 0.3], [0.75, 0.45], [0.7, 0.15], [1, 0], [0.7, -0.15], [0.75, -0.45], [0.45, -0.3], [0.35, -0.55], [0.1, -0.25]];
    for (const [x, y] of pts) ctx.lineTo(x * l, y * w * 1.6);
  } else {
    ctx.bezierCurveTo(l * 0.15, w * 0.62, l * 0.6, w * 0.58, l, 0);
    ctx.bezierCurveTo(l * 0.6, -w * 0.58, l * 0.15, -w * 0.62, 0, 0);
  }
  ctx.closePath();
  const g = ctx.createLinearGradient(0, -w / 2, 0, w / 2);
  const c = leafColour(rnd, light);
  g.addColorStop(0, c);
  g.addColorStop(0.5, leafColour(rnd, light * 1.08));
  g.addColorStop(1, c);
  ctx.fillStyle = g;
  ctx.fill();
  ctx.strokeStyle = 'rgba(40,60,20,0.35)';
  ctx.lineWidth = Math.max(0.6, w * 0.04);
  ctx.stroke();
  ctx.beginPath();
  ctx.moveTo(l * 0.05, 0);
  ctx.lineTo(l * 0.92, 0);
  ctx.strokeStyle = 'rgba(255,255,230,0.45)';
  ctx.lineWidth = Math.max(0.6, w * 0.06);
  ctx.stroke();
}

/** A cell's frame: its origin at the cell's corner, clipped to it. */
function inCell(ctx: Ctx, cell: number, draw: () => void) {
  const cx = (cell % ATLAS_GRID) * CELL, cy = Math.floor(cell / ATLAS_GRID) * CELL;
  ctx.save();
  // The atlas's v runs up from its bottom row (a texture's flipY off: row 0 of the data is v = 0).
  ctx.translate(cx, cy);
  ctx.beginPath();
  ctx.rect(1, 1, CELL - 2, CELL - 2);
  ctx.clip();
  draw();
  ctx.restore();
}

/** A twig across the cell with leaves along it and at its end: a broadleaf's (or a fruit tree's, rounder and smaller) cluster. */
function cluster(ctx: Ctx, seed: number, o: { leaves: number; size: number; round: number; lobed?: boolean }) {
  const rnd = random(seed);
  const c = CELL / 2;
  // Twigs from the middle, out to the edges, each with leaves along it.
  const twigs = 3 + Math.floor(rnd() * 2);
  for (let t = 0; t < twigs; t++) {
    const a = (t / twigs) * Math.PI * 2 + rnd() * 0.8;
    const L = CELL * (0.3 + 0.12 * rnd());
    ctx.strokeStyle = 'rgb(120,105,85)';
    ctx.lineWidth = 2.2;
    ctx.beginPath(); ctx.moveTo(c, c); ctx.lineTo(c + Math.cos(a) * L, c + Math.sin(a) * L); ctx.stroke();
  }
  for (let k = 0; k < o.leaves; k++) {
    const a = rnd() * Math.PI * 2;
    const d = CELL * 0.36 * Math.sqrt(rnd());
    const x = c + Math.cos(a) * d * 0.9, y = c + Math.sin(a) * d * 0.9;
    const l = CELL * o.size * (0.75 + 0.5 * rnd());
    const turn = a + (rnd() - 0.5) * 1.6;
    // Kept inside the cell (its farthest point a leaf's length from its stalk).
    const tx = x + Math.cos(turn) * l, ty = y + Math.sin(turn) * l;
    if (tx < 4 || ty < 4 || tx > CELL - 4 || ty > CELL - 4) { k--; if (rnd() < 0.02) break; continue; }
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(turn);
    leaf(ctx, l, l * o.round, rnd, 0.85 + 0.3 * (d / (CELL * 0.36)), o.lobed);
    ctx.restore();
  }
}

/** Many small leaves in a ragged blob: a far clump. */
function clump(ctx: Ctx, seed: number, o: { leaves: number; size: number; round: number; needle?: boolean }) {
  const rnd = random(seed);
  const c = CELL / 2;
  for (let k = 0; k < o.leaves; k++) {
    const a = rnd() * Math.PI * 2;
    const d = CELL * 0.42 * Math.pow(rnd(), 0.6) * (0.8 + 0.2 * Math.sin(a * 5 + seed));
    const x = c + Math.cos(a) * d, y = c + Math.sin(a) * d;
    const l = CELL * o.size * (0.7 + 0.6 * rnd());
    ctx.save();
    ctx.translate(x, y);
    ctx.rotate(rnd() * Math.PI * 2);
    // Darker towards the clump's lower half (its own shade), lighter on its edge.
    const light = 0.75 + 0.3 * (1 - d / (CELL * 0.42)) * 0.4 + 0.25 * ((c - y) / CELL + 0.5);
    if (o.needle) {
      ctx.strokeStyle = leafColour(rnd, light);
      ctx.lineWidth = 1.6;
      ctx.beginPath(); ctx.moveTo(-l / 2, 0); ctx.lineTo(l / 2, 0); ctx.stroke();
    } else leaf(ctx, l, l * o.round, rnd, light);
    ctx.restore();
  }
}

/** A fir's flat spray: a twig along the cell's middle, needles each side, side shoots. */
function spray(ctx: Ctx, seed: number, dense: number) {
  const rnd = random(seed);
  const y0 = CELL / 2;
  const x0 = 6, x1 = CELL - 8;
  const shoot = (xa: number, ya: number, xb: number, yb: number, needle: number, light: number) => {
    const n = Math.round(Math.hypot(xb - xa, yb - ya) / (3.2 / dense));
    const dx = (xb - xa) / n, dy = (yb - ya) / n;
    const nx = -dy / Math.hypot(dx, dy), ny = dx / Math.hypot(dx, dy);
    ctx.lineWidth = 2.4;
    for (let k = 0; k < n; k++) {
      const x = xa + dx * k, y = ya + dy * k;
      const taper = 1 - 0.55 * (k / n);
      for (const s of [-1, 1]) {
        const l = needle * taper * (0.8 + 0.4 * rnd());
        ctx.strokeStyle = leafColour(rnd, light * (0.9 + 0.2 * rnd()));
        ctx.beginPath(); ctx.moveTo(x, y);
        ctx.lineTo(x + (nx * s * 0.9 + dx * 0.5 / Math.hypot(dx, dy)) * l, y + (ny * s * 0.9 + dy * 0.5 / Math.hypot(dx, dy)) * l);
        ctx.stroke();
      }
    }
    ctx.strokeStyle = 'rgb(140,120,90)';
    ctx.lineWidth = 1.6;
    ctx.beginPath(); ctx.moveTo(xa, ya); ctx.lineTo(xb, yb); ctx.stroke();
  };
  // Side shoots first (under), the main twig over them.
  const sides = 5 + Math.floor(rnd() * 3);
  for (let k = 0; k < sides; k++) {
    const x = x0 + (x1 - x0) * ((k + 0.5) / sides) * 0.85;
    const s = k % 2 ? 1 : -1;
    const l = (x1 - x) * (0.35 + 0.25 * rnd());
    shoot(x, y0, x + l * 0.75, y0 + s * Math.min(CELL * 0.18, l * 0.55), 13 * (1 - 0.3 * (x / CELL)), 0.92);
  }
  shoot(x0, y0, x1, y0 + (rnd() - 0.5) * 8, 15, 1.05);
}

/** A pine's tufts: bundles of long needles radiating from short shoots. */
function tufts(ctx: Ctx, seed: number, bundles: number) {
  const rnd = random(seed);
  const c = CELL / 2;
  for (let b = 0; b < bundles; b++) {
    const a = rnd() * Math.PI * 2, d = CELL * 0.22 * Math.sqrt(rnd());
    const x = c + Math.cos(a) * d, y = c + Math.sin(a) * d;
    const L = CELL * (0.16 + 0.08 * rnd());
    ctx.strokeStyle = 'rgb(150,110,80)';
    ctx.lineWidth = 3;
    ctx.beginPath(); ctx.moveTo(c, c); ctx.lineTo(x, y); ctx.stroke();
    const n = 40 + Math.floor(rnd() * 20);
    for (let k = 0; k < n; k++) {
      const t = a + (rnd() - 0.5) * 2.6;
      const l = L * (0.7 + 0.4 * rnd());
      ctx.strokeStyle = leafColour(rnd, 0.95);
      ctx.lineWidth = 1.5;
      ctx.beginPath(); ctx.moveTo(x, y);
      ctx.quadraticCurveTo(x + Math.cos(t) * l * 0.5, y + Math.sin(t) * l * 0.5 - 3, x + Math.cos(t) * l, y + Math.sin(t) * l);
      ctx.stroke();
    }
  }
}

/** A thuja's fronds: flat fans of small overlapping scales. */
function fronds(ctx: Ctx, seed: number) {
  const rnd = random(seed);
  const c = CELL / 2;
  for (let f = 0; f < 9; f++) {
    const a = rnd() * Math.PI * 2, d = CELL * 0.2 * Math.sqrt(rnd());
    const x0 = c + Math.cos(a) * d, y0 = c + Math.sin(a) * d;
    const dir = a + (rnd() - 0.5);
    const len = CELL * (0.2 + 0.1 * rnd());
    for (let k = 0; k < 26; k++) {
      const t = k / 26;
      const branch = (k % 4) - 1.5;
      const x = x0 + Math.cos(dir) * len * t + Math.cos(dir + Math.PI / 2) * branch * 7 * t;
      const y = y0 + Math.sin(dir) * len * t + Math.sin(dir + Math.PI / 2) * branch * 7 * t;
      ctx.save();
      ctx.translate(x, y);
      ctx.rotate(dir + branch * 0.4);
      ctx.beginPath();
      ctx.ellipse(0, 0, 6.5 * (1 - 0.4 * t), 3.2 * (1 - 0.3 * t), 0, 0, Math.PI * 2);
      ctx.fillStyle = leafColour(rnd, 0.9 + 0.2 * rnd());
      ctx.fill();
      ctx.restore();
    }
  }
}

/** The see-through pixels coloured as the leaves on average (alpha 0 still), so the mip levels keep the cards' edges green. */
function bleed(data: Uint8ClampedArray) {
  let r = 0, g = 0, b = 0, n = 0;
  for (let i = 0; i < data.length; i += 4) if (data[i + 3] > 128) { r += data[i]; g += data[i + 1]; b += data[i + 2]; n++; }
  if (!n) return;
  r /= n; g /= n; b /= n;
  for (let i = 0; i < data.length; i += 4) if (data[i + 3] === 0) { data[i] = r; data[i + 1] = g; data[i + 2] = b; }
}

let ATLAS: THREE.DataTexture | null = null;
let BARK: THREE.DataTexture | null = null;

function canvas(size: number): Ctx | null {
  if (typeof document === 'undefined') return null;
  const c = document.createElement('canvas');
  c.width = c.height = size;
  return c.getContext('2d', { willReadFrequently: true });
}

function texture(ctx: Ctx, size: number, wrap: THREE.Wrapping): THREE.DataTexture {
  const img = ctx.getImageData(0, 0, size, size);
  bleed(img.data);
  // Rows top first in the canvas, bottom first in the texture: flipped as they are copied.
  const out = new Uint8Array(size * size * 4);
  for (let y = 0; y < size; y++) out.set(img.data.subarray((size - 1 - y) * size * 4, (size - y) * size * 4), y * size * 4);
  const t = new THREE.DataTexture(out, size, size, THREE.RGBAFormat);
  t.colorSpace = THREE.SRGBColorSpace;
  t.wrapS = t.wrapT = wrap;
  t.generateMipmaps = true;
  t.minFilter = THREE.LinearMipmapLinearFilter;
  t.magFilter = THREE.LinearFilter;
  t.anisotropy = 4;
  t.needsUpdate = true;
  t.userData.shared = true;
  return t;
}

/** The foliage atlas (made once; null where there is no canvas). */
export function foliageAtlas(): THREE.DataTexture | null {
  if (ATLAS) return ATLAS;
  const ctx = canvas(SIZE);
  if (!ctx) return null;
  // The cell's rows: row k of the canvas from its top is the atlas's row (GRID − 1 − k) from its bottom; drawn by cell index.
  const at = (cell: number, draw: (c: Ctx) => void) => {
    const cx = cell % ATLAS_GRID, cy = Math.floor(cell / ATLAS_GRID);
    inCell(ctx, cx + (ATLAS_GRID - 1 - cy) * ATLAS_GRID, () => draw(ctx));
  };
  at(CELLS.broadleaf, (c) => cluster(c, 11, { leaves: 48, size: 0.15, round: 0.55 }));
  at(CELLS.broadleafB, (c) => cluster(c, 12, { leaves: 34, size: 0.17, round: 0.6, lobed: true }));
  at(CELLS.broadleafFar, (c) => clump(c, 13, { leaves: 420, size: 0.055, round: 0.6 }));
  at(CELLS.fruit, (c) => cluster(c, 21, { leaves: 56, size: 0.12, round: 0.62 }));
  at(CELLS.fruitB, (c) => cluster(c, 22, { leaves: 62, size: 0.11, round: 0.5 }));
  at(CELLS.fruitFar, (c) => clump(c, 23, { leaves: 460, size: 0.05, round: 0.6 }));
  at(CELLS.fir, (c) => spray(c, 31, 1.2));
  at(CELLS.firFar, (c) => spray(c, 32, 0.9));
  at(CELLS.pine, (c) => tufts(c, 41, 7));
  at(CELLS.pineFar, (c) => clump(c, 42, { leaves: 900, size: 0.07, round: 0.1, needle: true }));
  at(CELLS.shrub, (c) => cluster(c, 51, { leaves: 80, size: 0.1, round: 0.55 }));
  at(CELLS.shrubFar, (c) => clump(c, 52, { leaves: 520, size: 0.045, round: 0.6 }));
  at(CELLS.hedge, (c) => clump(c, 61, { leaves: 380, size: 0.06, round: 0.6 }));
  at(CELLS.thuja, (c) => fronds(c, 62));
  at(CELLS.hedgeFar, (c) => clump(c, 63, { leaves: 700, size: 0.045, round: 0.7 }));
  at(CELLS.grass, (c) => clump(c, 71, { leaves: 300, size: 0.08, round: 0.1, needle: true }));
  ATLAS = texture(ctx, SIZE, THREE.ClampToEdgeWrapping);
  return ATLAS;
}

/** A bark to tile round trunks and limbs: grey-brown furrows running up, light and neutral (tinted per kind). */
export function barkTexture(): THREE.DataTexture | null {
  if (BARK) return BARK;
  const size = 256;
  const ctx = canvas(size);
  if (!ctx) return null;
  const rnd = random(5);
  ctx.fillStyle = 'rgb(170,160,148)';
  ctx.fillRect(0, 0, size, size);
  // Furrows: dark wavy lines up the bark, drawn three times across so they tile round.
  for (let k = 0; k < 70; k++) {
    const x = rnd() * size, w = 1 + rnd() * 3, l = 0.5 + 0.5 * size * rnd();
    const y = rnd() * size;
    const d = 60 + rnd() * 50;
    ctx.strokeStyle = `rgb(${d},${d * 0.92},${d * 0.82})`;
    ctx.lineWidth = w;
    for (const ox of [-size, 0, size]) for (const oy of [-size, 0, size]) {
      ctx.beginPath();
      ctx.moveTo(x + ox, y + oy);
      ctx.bezierCurveTo(x + ox + (rnd() - 0.5) * 10, y + oy + l * 0.33, x + ox + (rnd() - 0.5) * 10, y + oy + l * 0.66, x + ox + (rnd() - 0.5) * 6, y + oy + l);
      ctx.stroke();
    }
  }
  // Lighter plates between them.
  for (let k = 0; k < 120; k++) {
    const x = rnd() * size, y = rnd() * size, g = 170 + rnd() * 50;
    ctx.fillStyle = `rgba(${g},${g * 0.95},${g * 0.88},0.35)`;
    ctx.fillRect(x, y, 2 + rnd() * 4, 6 + rnd() * 16);
  }
  BARK = texture(ctx, size, THREE.RepeatWrapping);
  return BARK;
}

/** An image's pixels as a renderer's file takes them: RGBA, rows top first (docs/plan-render-bridge.md R5). */
export interface Pixels { width: number; height: number; rgba: Uint8Array }

/** A texture of this file's (bottom row first, as made above) as pixels top first; null where there is no canvas. */
function pixelsOf(t: THREE.DataTexture | null): Pixels | null {
  if (!t) return null;
  const { data, width, height } = t.image as { data: Uint8Array; width: number; height: number };
  const out = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++) out.set(data.subarray((height - 1 - y) * width * 4, (height - y) * width * 4), y * width * 4);
  return { width, height, rgba: out };
}

/** The foliage atlas's pixels (the leaves' see-through pixels in their mean colour, as the view has them), for a render link's file. */
export const atlasPixels = (): Pixels | null => pixelsOf(foliageAtlas());

/** The bark's pixels, for a render link's file. */
export const barkPixels = (): Pixels | null => pixelsOf(barkTexture());
