import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { SunLight } from 'three/examples/jsm/lights/SunLight.js';
import { cameraOnlyRefit, cascadeKey, cascadeMode, chunkPatched, fitKey, NestedSunShadow, patchedChunk, sunCascadeFit, UNUSED } from './sunCascades';

/** The sun's cascaded shadows (GitHub issue #15, decision 1450). */
describe('sun cascades', () => {
  it('patches three\'s sun shadow chunk once, choosing the sharpest cascade by its tile', () => {
    expect(chunkPatched).toBe(true);
    const chunk = THREE.ShaderChunk.shadowmap_pars_fragment;
    expect(chunk).toContain('Lapin (sunCascades.ts)');
    expect(chunk.match(/float getSunShadow\(/g)).toHaveLength(1);
    // Three's choice by view depth is gone; the other shadows are as they were.
    expect(chunk).not.toContain('viewDepth');
    expect(chunk).toContain('float getPointShadow(');
    // A chunk that does not read as r187's is left alone (the view keeps its single map).
    expect(patchedChunk('float getSunShadow( sampler2D m ) { return 1.0; }\n#endif')).toBeNull();
    expect(patchedChunk('no sun here')).toBeNull();
  });

  it('is on in the medium and realistic views, the single map elsewhere, on a weak chip unless asked, and when three changed', () => {
    expect(cascadeMode('auto', 'medium', false, true)).toEqual({ mapSize: 2048, reach: 8 });
    expect(cascadeMode('auto', 'realistic', false, true)).toEqual({ mapSize: 2048, reach: 8 });
    expect(cascadeMode('sharp', 'realistic', false, true)).toEqual({ mapSize: 3072, reach: 12 });
    expect(cascadeMode('auto', 'drawing', false, true)).toBeNull();
    expect(cascadeMode('auto', 'diagram', false, true)).toBeNull();
    expect(cascadeMode('single', 'realistic', false, true)).toBeNull();
    expect(cascadeMode('auto', 'realistic', true, true)).toBeNull();
    expect(cascadeMode('cascades', 'realistic', true, true)).not.toBeNull();
    expect(cascadeMode('cascades', 'realistic', false, false)).toBeNull();
  });

  it('keeps one cascade for a model the sharp one holds, and reaches over a large site with the second', () => {
    const house = new THREE.Box3(new THREE.Vector3(0, 0, 0), new THREE.Vector3(12, 10, 8));
    const [sharp, coarse] = sunCascadeFit(house, new THREE.Vector3(6, 5, 0), 25, 8);
    expect(sharp.radius).toBeCloseTo(house.getBoundingSphere(new THREE.Sphere()).radius, 6);
    expect(coarse.radius).toBe(UNUSED.radius);

    // A site 1 km across, looked at from 20 m: 32 m sharp round the place looked at, 8 times that round it.
    const site = new THREE.Box3(new THREE.Vector3(-500, -500, 0), new THREE.Vector3(500, 500, 30));
    const target = new THREE.Vector3(100, 50, 0);
    const [near, far] = sunCascadeFit(site, target, 20, 8);
    expect(near.radius).toBeCloseTo(32, 6);
    expect(near.centre.toArray()).toEqual([100, 50, 0]);
    expect(far.radius).toBeCloseTo(256, 6);
    expect(far.centre.toArray()).toEqual([100, 50, 0]);
    // Further back the coarse one takes the whole site, round its middle.
    const [, whole] = sunCascadeFit(site, target, 200, 8);
    expect(whole.radius).toBeCloseTo(site.getBoundingSphere(new THREE.Sphere()).radius, 6);
    expect(whole.centre.toArray()).toEqual([0, 0, 15]);
  });

  it('does not change as the camera turns round the place looked at', () => {
    const site = new THREE.Box3(new THREE.Vector3(-500, -500, 0), new THREE.Vector3(500, 500, 30));
    const target = new THREE.Vector3(10, 20, 0);
    const a = cascadeKey(sunCascadeFit(site, target, 40, 8), [0.3, 0.4, 0.866]);
    const b = cascadeKey(sunCascadeFit(site, target.clone(), 40, 8), [0.3, 0.4, 0.866]);
    expect(a).toBe(b);
  });

  it('places each cascade\'s camera along the sun over its square, its tile in the atlas as the shader reads it', () => {
    const light = new SunLight(0xffffff, 1);
    const shadow = new NestedSunShadow();
    light.shadow = shadow;
    shadow.mapSize.set(2048, 2048);
    light.position.set(0, 0, 1);
    light.updateMatrixWorld();
    shadow.cascades = [{ centre: new THREE.Vector3(10, 0, 0), radius: 30 }, { centre: new THREE.Vector3(0, 0, 0), radius: 240 }];
    shadow.updateMatrices(light);
    const parts = shadow as unknown as { _cascadeData: THREE.Vector4[]; _viewports: THREE.Vector4[] };
    const [t0, t1] = parts._cascadeData;
    // Two tiles side by side, inset by a texel or two.
    expect(t0.x).toBeGreaterThan(0); expect(t0.z).toBeLessThanOrEqual(0.5);
    expect(t1.x).toBeGreaterThanOrEqual(0.5); expect(t1.z).toBeLessThan(1);
    // A point under the sharp square's middle falls in the middle of its tile; one 100 m off only in the coarse tile.
    const tileOf = (i: number, p: THREE.Vector3) => p.clone().applyMatrix4(shadow.getMatrix(i));
    const mid = tileOf(0, new THREE.Vector3(10, 0, 0));
    expect(mid.x).toBeCloseTo((t0.x + t0.z) / 2, 3);
    expect(mid.y).toBeCloseTo((t0.y + t0.w) / 2, 3);
    const off = new THREE.Vector3(110, 0, 0);
    expect(tileOf(0, off).x).toBeGreaterThan(t0.z);
    const inCoarse = tileOf(1, off);
    expect(inCoarse.x).toBeGreaterThan(t1.x); expect(inCoarse.x).toBeLessThan(t1.z);
    // The camera above the square, looking down along the sun.
    const cam = shadow.getCamera(0);
    expect(cam.position.z).toBeCloseTo(60, 6);
    expect(cam.getWorldDirection(new THREE.Vector3()).z).toBeCloseTo(-1, 6);
  });
});

describe('the cascades kept while the camera moves (orbiting, step 4)', () => {
  it('a refit that only follows the camera waits; another sun or map size does not', () => {
    const box = new THREE.Box3(new THREE.Vector3(0, 0, 0), new THREE.Vector3(200, 200, 90));
    const sun = [0.3, -0.5, 0.8];
    const drawn = fitKey(2048, sunCascadeFit(box, new THREE.Vector3(20, 20, 10), 25, 8), sun);
    // The point looked at moved (an orbit about a point under the cursor): a new key, the same size and sun.
    const next = fitKey(2048, sunCascadeFit(box, new THREE.Vector3(24, 18, 10), 25, 8), sun);
    expect(next).not.toBe(drawn);
    expect(cameraOnlyRefit(drawn, 2048, sun)).toBe(true);
    expect(cameraOnlyRefit(drawn, 3072, sun)).toBe(false);
    expect(cameraOnlyRefit(drawn, 2048, [0.3, -0.5, 0.81])).toBe(false);
    // Nothing drawn yet (or the sun just aimed): fitted at once.
    expect(cameraOnlyRefit('', 2048, sun)).toBe(false);
  });
});
