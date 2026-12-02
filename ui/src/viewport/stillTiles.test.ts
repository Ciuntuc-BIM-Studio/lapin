import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { fitSize, MAX_AREA, needsTiles, planTiles, stitch, to16, viewOffsetOf, type Tile } from './stillTiles';

/**
 * A stand-in for the GPU: the colour of a pixel is a smooth function of the ray the camera sends through it (so a piece
 * seen through setViewOffset must agree with the whole picture), then a box blur of `radius` reads the neighbours inside
 * the rendered window (what a denoiser does, and what the margin is for). Read back bottom row first, as GL gives it.
 */
function render(width: number, height: number, t: Tile, radius: number, split: boolean): Uint8Array {
  const cam = new THREE.PerspectiveCamera(50, width / height, 0.1, 100);
  cam.position.set(1, 2, 3);
  cam.lookAt(0, 0, 0);
  cam.updateMatrixWorld(true);
  if (split) cam.setViewOffset(...viewOffsetOf(t, width, height));
  cam.updateProjectionMatrix();
  const { rw, rh } = split ? t : { rw: width, rh: height };
  const raw = new Float32Array(rw * rh * 3);
  for (let y = 0; y < rh; y++) {
    for (let x = 0; x < rw; x++) {
      const d = new THREE.Vector3((x + 0.5) / rw * 2 - 1, 1 - (y + 0.5) / rh * 2, 0.5).unproject(cam).sub(cam.position).normalize();
      const o = (y * rw + x) * 3;
      raw[o] = 0.5 + 0.5 * Math.sin(d.x * 40); raw[o + 1] = 0.5 + 0.5 * Math.sin(d.y * 31); raw[o + 2] = 0.5 + 0.5 * Math.cos(d.z * 23);
    }
  }
  const out = new Uint8Array(rw * rh * 4);
  for (let y = 0; y < rh; y++) {
    for (let x = 0; x < rw; x++) {
      const sum = [0, 0, 0];
      let n = 0;
      for (let j = -radius; j <= radius; j++) for (let i = -radius; i <= radius; i++) {
        const xx = x + i, yy = y + j;
        if (xx < 0 || yy < 0 || xx >= rw || yy >= rh) continue;
        for (let c = 0; c < 3; c++) sum[c] += raw[(yy * rw + xx) * 3 + c];
        n++;
      }
      const gl = ((rh - 1 - y) * rw + x) * 4;
      for (let c = 0; c < 3; c++) out[gl + c] = Math.round((sum[c] / n) * 255);
      out[gl + 3] = 255;
    }
  }
  return out;
}

function whole(width: number, height: number, radius: number): Uint8Array {
  const gl = render(width, height, { x: 0, y: 0, w: width, h: height, rx: 0, ry: 0, rw: width, rh: height }, radius, false);
  const top = new Uint8Array(width * height * 4);
  for (let y = 0; y < height; y++) top.set(gl.subarray((height - 1 - y) * width * 4, (height - y) * width * 4), y * width * 4);
  return top;
}

function tiled(width: number, height: number, side: number, margin: number, radius: number): Uint8Array {
  const picture = new Uint8Array(width * height * 4);
  for (const t of planTiles(width, height, side, margin)) stitch(picture, width, t, render(width, height, t, radius, true), 4);
  return picture;
}

describe('the plan of the pieces', () => {
  it('is one piece, with no margin, for a picture that fits', () => {
    expect(planTiles(800, 600)).toEqual([{ x: 0, y: 0, w: 800, h: 600, rx: 0, ry: 0, rw: 800, rh: 600 }]);
  });

  it('cuts a large picture into cores that cover it exactly once, within the piece side', () => {
    const W = 8192, H = 5000, side = 2048, margin = 64;
    const tiles = planTiles(W, H, side, margin);
    expect(tiles.length).toBe(5 * 3);
    let area = 0;
    for (const t of tiles) {
      area += t.w * t.h;
      expect(t.rw).toBeLessThanOrEqual(side);
      expect(t.rh).toBeLessThanOrEqual(side);
      expect(t.w).toBeLessThanOrEqual(side - 2 * margin);
      // The margin is there wherever the picture goes on, and nowhere else.
      expect(t.x - t.rx).toBe(t.x === 0 ? 0 : margin);
      expect(t.rx + t.rw - (t.x + t.w)).toBe(t.x + t.w === W ? 0 : margin);
      expect(t.y - t.ry).toBe(t.y === 0 ? 0 : margin);
      expect(t.ry + t.rh - (t.y + t.h)).toBe(t.y + t.h === H ? 0 : margin);
    }
    expect(area).toBe(W * H);
  });

  it('knows when a picture needs pieces, and holds a size to what can be written', () => {
    expect(needsTiles(4096, 2160, 16384)).toBe(true);
    expect(needsTiles(1920, 1080, 16384)).toBe(false);
    expect(needsTiles(1920, 1080, 1024)).toBe(true);
    expect(fitSize(8192, 4096)).toEqual({ width: 8192, height: 4096 });
    const f = fitSize(30000, 20000);
    expect(f.width).toBeLessThanOrEqual(16384);
    expect(f.width * f.height).toBeLessThanOrEqual(MAX_AREA);
    expect(Math.abs(f.width / f.height - 1.5)).toBeLessThan(0.01);
  });
});

describe('stitching', () => {
  it('a picture rendered in pieces equals the whole one (a blur reading its neighbours, margin enough)', () => {
    const W = 100, H = 70;
    const a = whole(W, H, 3);
    const b = tiled(W, H, 40, 8, 3);
    expect(b.length).toBe(a.length);
    let worst = 0;
    for (let i = 0; i < a.length; i++) worst = Math.max(worst, Math.abs(a[i] - b[i]));
    // The only difference allowed is what is a rounding in the projection of a piece's window.
    expect(worst).toBeLessThanOrEqual(1);
  });

  it('shows what the margin is for: without one the pieces differ along their edges', () => {
    const W = 100, H = 70;
    const a = whole(W, H, 3);
    const b = tiled(W, H, 40, 0, 3);
    let worst = 0;
    for (let i = 0; i < a.length; i++) worst = Math.max(worst, Math.abs(a[i] - b[i]));
    expect(worst).toBeGreaterThan(2);
  });

  it('puts the rows the right way up (GL gives the bottom row first) and converts to 16 bits', () => {
    const t: Tile = { x: 0, y: 0, w: 2, h: 2, rx: 0, ry: 0, rw: 2, rh: 2 };
    const piece = new Float32Array([/* bottom row */ 0, 0.25, 0.5, 1, /* top row */ 1, 0.75, 0.5, 0]);
    const out = new Uint16Array(8);
    stitch(out, 2, t, piece, 2, to16);
    expect(Array.from(out)).toEqual([to16(1), to16(0.75), to16(0.5), to16(0), to16(0), to16(0.25), to16(0.5), to16(1)]);
    expect(to16(2)).toBe(65535);
    expect(to16(-1)).toBe(0);
  });
});
