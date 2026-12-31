import { describe, expect, it } from 'vitest';
import { decodeTerrarium, flattenSea, repairElevation, resampleHeights } from './mapTiles';

// In-app report #392: the map import's terrain on the Puget Sound coast (48.0125, -122.3114) had tall spikes and the sea
// standing well above sea level. The tiles' RGB bytes were resampled before they were decoded, and the tiles' own void
// lines (-1000…-2800 m) were read as ground.

/** One Terrarium pixel's bytes for a height in metres. */
function rgb(h: number): [number, number, number, number] {
  const v = h + 32768;
  const r = Math.floor(v / 256), g = Math.floor(v - r * 256), b = Math.round((v - r * 256 - g) * 256);
  return [r, g, Math.min(255, b), 255];
}
const pixels = (hs: number[]) => Uint8Array.from(hs.flatMap(rgb));

describe('Terrarium elevation tiles (in-app report #392)', () => {
  it('decodes the Terrarium formula: R * 256 + G + B / 256 - 32768', () => {
    // 0 m is (128, 0, 0); -0.5 m is (127, 255, 128); 1234.5 m is (132, 210, 128).
    const h = decodeTerrarium(Uint8Array.from([128, 0, 0, 255, 127, 255, 128, 255, 132, 210, 128, 255]), 3);
    expect([...h]).toEqual([0, -0.5, 1234.5]);
  });

  it('reads a transparent pixel and a height no ground has as missing', () => {
    // (0, 0, 0) is -32768 m: a void in the source; alpha 0 is outside the tiles.
    const h = decodeTerrarium(Uint8Array.from([0, 0, 0, 255, 128, 10, 0, 0, 128, 10, 0, 255]), 3);
    expect(Number.isNaN(h[0])).toBe(true);
    expect(Number.isNaN(h[1])).toBe(true);
    expect(h[2]).toBe(10);
  });

  it('keeps the sea at its level when resampled: heights are blended, not their bytes', () => {
    // A calm sea's pixels on either side of 0 m: R 127 / G 255 against R 128 / G 0.
    const sea = [-0.5, 0.4, -0.3, 0.2, 0.3, -0.4, 0.1, -0.2, -0.1, 0.5, -0.5, 0.3, 0.2, -0.3, 0.4, -0.1];
    const h = decodeTerrarium(pixels(sea), 16);
    const out = resampleHeights(h, 4, 4, 0.37, 0.41, 3.1, 3.2, 7, 7);
    for (const v of out) expect(Math.abs(v)).toBeLessThanOrEqual(0.5);
    // What blending the bytes gave for the two first pixels half-way: R 127.5 → 128, G 127.5 → 128, about +128 m.
    const [a, b] = [rgb(-0.5), rgb(0.4)];
    const mixed = Math.round((a[0] + b[0]) / 2) * 256 + Math.round((a[1] + b[1]) / 2) + Math.round((a[2] + b[2]) / 2) / 256 - 32768;
    expect(mixed).toBeGreaterThan(100);
  });

  it('resamples a plane exactly and keeps the crop where drawImage put it', () => {
    const w = 8, ht = 6;
    const plane = Float32Array.from({ length: w * ht }, (_, i) => 2 * (i % w) + 3 * Math.floor(i / w));
    // Output pixel (i, j) centre is at source (sx + (i + 0.5) * sw / outW - 0.5, …).
    const out = resampleHeights(plane, w, ht, 1, 1, 4, 3, 4, 3);
    expect(out[0]).toBeCloseTo(2 * 1 + 3 * 1, 6);
    expect(out[3]).toBeCloseTo(2 * 4 + 3 * 1, 6);
    expect(out[11]).toBeCloseTo(2 * 4 + 3 * 3, 6);
  });

  it('fills a void from its neighbours', () => {
    const h = Float32Array.from([10, 10, 10, 10, NaN, 10, 10, 10, 10]);
    expect(repairElevation(h, 3, 3)).toBe(1);
    expect(h[4]).toBeCloseTo(10, 6);
  });

  it('fills a hole wider than one pixel ring by ring', () => {
    const w = 7;
    const h = Float32Array.from({ length: 49 }, (_, i) => (Math.abs((i % w) - 3) <= 1 && Math.abs(Math.floor(i / w) - 3) <= 1 ? NaN : 5));
    expect(repairElevation(h, w, w)).toBe(9);
    for (const v of h) expect(v).toBeCloseTo(5, 6);
  });

  it('removes a single spike against the local median', () => {
    const w = 7;
    const h = Float32Array.from({ length: 49 }, (_, i) => 20 + 0.5 * (i % w));
    h[24] = 160;
    expect(repairElevation(h, w, w)).toBe(1);
    expect(h[24]).toBeCloseTo(20 + 0.5 * 3, 1);
  });

  it('removes the void line the tiles carry beside the Puget Sound site, and keeps the shore', () => {
    // Heights decoded from the Terrarium tile 14/2625/5694, pixels (3…15, 6…18): one-pixel lines of -1058…-2464 m.
    const rows = [
      [1, 1, 0, 0, 2, -1866, 15, 15, 15, 14, 14, 14, 14],
      [1, 0, 0, 0, 2, -1866, 16, 15, 15, 15, 15, 15, 14],
      [1, 0, 0, 3, 3, -1759, 16, 16, 16, 15, 15, 15, 15],
      [0, 0, 4, 4, 3, -1642, 17, 16, 16, 16, 16, 16, 16],
      [0, 0, 5, 4, 4, -1525, 17, 17, 17, 17, 16, 16, 16],
      [1, 1, 6, 5, 4, -1408, 18, 18, 17, 17, 17, 17, 17],
      [0, 1, 6, 5, 5, -1291, 18, 18, 18, 18, 18, 17, 17],
      [0, 1, 7, 6, 5, -1175, -2464, 19, 18, 18, 18, 18, 18],
      [0, 1, 7, 7, 6, -1058, -2220, 19, 19, 19, 19, 19, 18],
      [0, 1, 2, 3, 4, 5, -1976, 20, 20, 19, 19, 19, 19],
      [1, 2, 2, 3, 4, 5, -1732, 20, 20, 20, 20, 20, 20],
      [1, 2, 3, 3, 4, 5, -1488, -2269, 21, 21, 20, 20, 20],
      [1, 2, 2, 3, 4, 4, -1244, -1898, 21, 21, 21, 21, 21],
    ];
    const w = 13;
    const h = Float32Array.from(rows.flat());
    const before = Float32Array.from(h);
    expect(repairElevation(h, w, w)).toBe(17);
    for (let i = 0; i < h.length; i++) {
      if (before[i] < -500) {
        expect(h[i]).toBeGreaterThan(-1);
        expect(h[i]).toBeLessThan(22);
      } else expect(h[i]).toBe(before[i]);
    }
  });

  it('removes a void line two pixels wide', () => {
    // As in tile 15/5250/11388, columns 15 and 16: about -308 m in the middle of ground near 40 m.
    const w = 12;
    const h = Float32Array.from({ length: w * w }, (_, i) => ((i % w) === 5 || (i % w) === 6 ? -308 : 40 + 0.2 * Math.floor(i / w)));
    expect(repairElevation(h, w, w)).toBe(2 * w);
    for (const v of h) expect(v).toBeGreaterThan(39);
  });

  it('keeps a cliff: its edge agrees with half its neighbours, a plateau corner with a quarter', () => {
    const w = 9;
    // A 60 m step between columns 4 and 5, and a convex corner of a plateau.
    const h = Float32Array.from({ length: 81 }, (_, i) => ((i % w) >= 5 ? 70 : 10));
    const corner = Float32Array.from({ length: 81 }, (_, i) => ((i % w) >= 4 && Math.floor(i / w) >= 4 ? 70 : 10));
    expect(repairElevation(h, w, w)).toBe(0);
    expect(repairElevation(corner, w, w)).toBe(0);
  });
  // The Terrarium tiles carry no water mask: only heights, so "the sea" is the heights below 0 m.
  it('flattens the sea: heights below 0 m become 0, land and a shore at 0 m stay', () => {
    const h = Float32Array.from([-0.5, -40, 0, 0.5, 12.5, -0.01, NaN, 3]);
    expect(flattenSea(h)).toBe(3);
    expect([...h].map((v) => (Number.isNaN(v) ? 'nan' : v))).toEqual([0, 0, 0, 0.5, 12.5, 0, 'nan', 3]);
  });

  it('flattens after the repair, so a void line is never mistaken for a sea floor', () => {
    const w = 7;
    const h = Float32Array.from({ length: 49 }, (_, i) => 4 + 0.5 * (i % w));
    h[24] = -2000; // a void in the source
    h[0] = -3; // a real height below sea level
    repairElevation(h, w, w);
    expect(h[24]).toBeGreaterThan(3);
    expect(flattenSea(h)).toBe(1);
    expect(h[0]).toBe(0);
  });
});
