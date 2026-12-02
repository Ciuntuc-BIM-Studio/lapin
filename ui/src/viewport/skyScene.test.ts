import { describe, expect, it } from 'vitest';
import {
  CLOUD_LOOKS, cloudExposureEv, cloudSunFactor, DEFAULT_SKY, LAND_BOTTOM, LAND_HEIGHT, LAND_TOP, paintLandscape, readSkySettings,
  ridgelines, seeded, skyIsPlain, skySettingsOf, sunThroughClouds,
} from './skyScene';
import type { NodeDto } from '../engine/protocol';

describe('the sky and landscape settings', () => {
  it('a project that never chose keeps the clear sky and no landscape', () => {
    expect(readSkySettings({})).toEqual(DEFAULT_SKY);
    expect(readSkySettings(undefined)).toEqual(DEFAULT_SKY);
    expect(skyIsPlain(readSkySettings({ displayQuality: 'fast' }))).toBe(true);
    const nodes = new Map<string, NodeDto>([['p', { id: 'p', type: 'IfcProject', name: 'P', props: {} } as unknown as NodeDto]]);
    expect(skySettingsOf(nodes)).toEqual(DEFAULT_SKY);
    expect(skySettingsOf(new Map())).toEqual(DEFAULT_SKY);
  });

  it('reads what the project keeps, a bad value falling back to its default', () => {
    const s = readSkySettings({ skyClouds: 'overcast', landscape: 'hills', landscapeHaze: 0.8, landscapeTurn: 90, skyCloudSeed: 3, landscapeSeed: 7 });
    expect(s).toMatchObject({ clouds: 'overcast', landscape: 'hills', haze: 0.8, turn: 90, cloudSeed: 3, landscapeSeed: 7 });
    expect(readSkySettings({ skyClouds: 'stormy', landscape: 7, landscapeHaze: 4 })).toMatchObject({ clouds: 'clear', landscape: 'none', haze: 1 });
    // A picture of one's own without its picture: as if none was chosen.
    expect(readSkySettings({ skyClouds: 'image', landscape: 'image' })).toMatchObject({ clouds: 'clear', landscape: 'none' });
    expect(readSkySettings({ skyClouds: 'image', skyImage: 'img1' })).toMatchObject({ clouds: 'image', skyImage: 'img1' });
  });
});

describe('the clouds and the sun', () => {
  it('a clear sky lets the whole sun through, an overcast one a tenth', () => {
    expect(cloudSunFactor(0)).toBe(1);
    expect(cloudSunFactor(1)).toBeCloseTo(0.1, 6);
    expect(cloudSunFactor(NaN)).toBe(1);
    const f = (c: keyof typeof CLOUD_LOOKS) => cloudSunFactor(CLOUD_LOOKS[c].cover);
    expect(f('clear')).toBe(1);
    expect(f('scattered')).toBeGreaterThan(0.8);
    expect(f('cloudy')).toBeLessThan(f('scattered'));
    expect(f('cloudy')).toBeGreaterThan(0.4);
    expect(f('overcast')).toBeLessThan(0.15);
    for (let c = 0; c < 1; c += 0.05) expect(cloudSunFactor(c + 0.05)).toBeLessThan(cloudSunFactor(c));
  });

  it('a cloud before the sun weakens it further, never to nothing', () => {
    expect(sunThroughClouds(0.3, 0)).toBe(cloudSunFactor(0.3));
    expect(sunThroughClouds(0.3, 1)).toBeCloseTo(cloudSunFactor(0.3) * 0.35, 6);
    expect(sunThroughClouds(0.3, 1)).toBeGreaterThan(0);
  });

  it('the exposure opens under clouds: nothing clear, a stop overcast', () => {
    expect(cloudExposureEv(0)).toBe(0);
    expect(cloudExposureEv(1)).toBeCloseTo(1, 6);
  });
});

describe('the landscapes drawn by code', () => {
  it('a seed gives the same numbers every time', () => {
    const a = seeded(42), b = seeded(42), c = seeded(43);
    const xs = [a(), a(), a()];
    expect([b(), b(), b()]).toEqual(xs);
    expect(c()).not.toBe(xs[0]);
    for (const x of xs) { expect(x).toBeGreaterThanOrEqual(0); expect(x).toBeLessThan(1); }
  });

  it('the same seed draws the same ridges; another seed others', () => {
    for (const kind of ['hills', 'forest', 'mountains'] as const) {
      const one = ridgelines(kind, 5, 1024), two = ridgelines(kind, 5, 1024), other = ridgelines(kind, 6, 1024);
      expect(one.length).toBeGreaterThan(1);
      one.forEach((r, i) => expect(Array.from(r.heights)).toEqual(Array.from(two[i].heights)));
      expect(Array.from(one[0].heights)).not.toEqual(Array.from(other[0].heights));
    }
  });

  it('round the horizon the last column meets the first (no seam), within the band, the far ridges behind', () => {
    for (const kind of ['hills', 'forest', 'mountains'] as const) {
      const ridges = ridgelines(kind, 1, 2048);
      ridges.forEach((r) => {
        const h = r.heights;
        let typical = 0;
        for (let i = 1; i < h.length; i++) typical = Math.max(typical, Math.abs(h[i] - h[i - 1]));
        // The wrap is no larger a step than the largest between neighbours (a tree's crown may stand on either side).
        expect(Math.abs(h[0] - h[h.length - 1])).toBeLessThanOrEqual(typical + 1e-6);
        for (const x of h) { expect(x).toBeGreaterThan(0); expect(x).toBeLessThan(LAND_TOP); }
      });
      for (let i = 1; i < ridges.length; i++) expect(ridges[i].far).toBeLessThan(ridges[i - 1].far);
    }
  });

  it('a painted landscape covers the band under its ridges and leaves the sky above clear', () => {
    const W = 512, H = LAND_HEIGHT;
    const ridges = ridgelines('hills', 2, W);
    const { colour, far } = paintLandscape(ridges, W, H);
    expect(colour.length).toBe(W * H * 4);
    expect(far.length).toBe(W * H);
    const rowOf = (deg: number) => Math.floor(((deg - LAND_BOTTOM) / (LAND_TOP - LAND_BOTTOM)) * H);
    for (let x = 0; x < W; x += 37) {
      // At and under the horizon: covered, by the nearest ridge (the least far).
      expect(colour[(rowOf(-1) * W + x) * 4 + 3]).toBe(255);
      expect(far[rowOf(-1) * W + x]).toBe(Math.round(ridges[ridges.length - 1].far * 255));
      // Above every ridge: nothing.
      const top = Math.max(...ridges.map((r) => r.heights[x]));
      expect(colour[((rowOf(top) + 2) * W + x) * 4 + 3]).toBe(0);
    }
  });
});
