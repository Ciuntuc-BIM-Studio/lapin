import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import type { ProbeRoom, Vec3 } from './probes';
import {
  atlasSize, giActive, giBudget, giGrid, GiQueue, GI_ROOMS, GI_SIDE, inBox, lightBoxes, nearRooms, nightJump, NIGHT_JUMP, ROOM_FADE, ROOM_MARGIN, roomTable,
  shIrradiance, shPack, shProject, slotOrigin, SH_E0, SH_E1,
} from './roomLight';
import { installRoomLight, RoomLight, ROOM_UNIFORMS } from './roomLight3d';
import { glowShare, GLOW_CEILING, GLOW_THRESHOLD } from './glow';
import { LIVE_DEFAULT, readLiveLight } from './render3d';
import { fixtureGlow, LUX_UNIT } from './lights3d';

const room = (id: string, x0: number, y0: number, x1: number, y1: number, z0 = 0, z1 = 3, inside?: ProbeRoom['inside']): ProbeRoom => ({ id, min: [x0, y0, z0], max: [x1, y1, z1], inside });

describe('lamps kept to their rooms', () => {
  const living = room('living', 0, 0, 6, 4.5), study = room('study', 6.25, 0, 10, 4.5);
  const rooms = [living, study];

  it('gives an unshadowed lamp its room’s box, a little wider', () => {
    const lo = new Float32Array(8), hi = new Float32Array(8);
    lightBoxes([{ position: [5.2, 2.2, 2.7], shadowed: false }, { position: [8, 2, 2.7], shadowed: false }], rooms, lo, hi);
    expect([...lo.slice(0, 4)]).toEqual([-ROOM_MARGIN, -ROOM_MARGIN, -ROOM_MARGIN, 1].map(Math.fround));
    expect(hi[0]).toBeCloseTo(6 + ROOM_MARGIN, 5);
    expect(lo[4]).toBeCloseTo(6.25 - ROOM_MARGIN, 5);
  });

  it('leaves a shadowed lamp, a lamp outside every room and an empty place alone', () => {
    const lo = new Float32Array(12).fill(9), hi = new Float32Array(12).fill(9);
    lightBoxes([{ position: [2, 2, 2.7], shadowed: true }, { position: [20, 2, 2.7], shadowed: false }, null], rooms, lo, hi);
    expect([...lo]).toEqual(new Array(12).fill(0));
    expect([...hi]).toEqual(new Array(12).fill(0));
  });

  it('lights a wall’s room face, not its outer face nor the floor above', () => {
    const lo = new Float32Array(4), hi = new Float32Array(4);
    lightBoxes([{ position: [5.2, 2.2, 2.7], shadowed: false }], rooms, lo, hi);
    const L = [...lo], H = [...hi];
    expect(inBox([6, 2, 1.5], L, H)).toBe(1); // the partition's face in the living room
    expect(inBox([6.25, 2, 1.5], L, H)).toBe(0); // its face in the study, 25 cm on
    expect(inBox([6 + ROOM_MARGIN + ROOM_FADE / 2, 2, 1.5], L, H)).toBeCloseTo(0.5, 5);
    expect(inBox([3, 2, 3.25], L, H)).toBe(0); // the next floor's top, over a 25 cm slab
    expect(inBox([3, 2, 0], L, H)).toBe(1); // the floor
  });

  it('is every light’s whole light when it is not kept (lo.w 0)', () => {
    expect(inBox([100, 100, 100], [0, 0, 0, 0], [0, 0, 0, 0])).toBe(1);
  });
});

describe('the rooms’ probes', () => {
  it('are a grid about the spacing apart, at most eight a side, at 1.6 m over the floor', () => {
    const g = giGrid(room('r', 0, 0, 6, 4.5, 0, 3), 1.5);
    expect([g.nx, g.ny]).toEqual([4, 3]);
    expect(g.z).toBeCloseTo(1.5, 6); // half of a 3 m room
    expect(giGrid(room('r', 0, 0, 6, 4.5, 0, 4), 1.5).z).toBeCloseTo(1.6, 6);
    const hall = giGrid(room('hall', 0, 0, 40, 3, 0, 5), 1.5);
    expect([hall.nx, hall.ny]).toEqual([GI_SIDE, 2]);
    expect(giGrid(room('wc', 0, 0, 1, 1.2), 1.5)).toMatchObject({ nx: 1, ny: 1 });
  });

  it('bake an L-shaped room’s corner cells from the nearest cell inside', () => {
    // An L: the box 6 × 6 without its north-east quarter.
    const L = room('L', 0, 0, 6, 6, 0, 3, (x, y) => !(x > 3 && y > 3));
    const g = giGrid(L, 1.5);
    expect([g.nx, g.ny]).toEqual([4, 4]);
    const cell = (i: number, j: number) => g.at[j * g.nx + i];
    expect(cell(3, 3)).toEqual([5.25, 2.25, 1.5]); // the corner's cell (5.25, 5.25) is outside: the nearest inside, 3 m south
    expect(L.inside!(cell(3, 3)[0], cell(3, 3)[1])).toBe(true);
    expect(cell(0, 0)).toEqual([0.75, 0.75, 1.5]);
  });

  it('lay their rooms in the atlas eight to a row', () => {
    expect(slotOrigin(0)).toEqual([0, 0]);
    expect(slotOrigin(9)).toEqual([GI_SIDE, GI_SIDE]);
    expect(atlasSize(16)).toEqual([64, 16, 3]);
    expect(atlasSize(6)).toEqual([48, 8, 3]);
  });

  it('are on with a mode, a profile and (lamps only) lamps drawn', () => {
    expect(giBudget('drawing', false)).toBeNull();
    expect(giBudget('diagram', false)).toBeNull();
    expect(giBudget('realistic', false)).toMatchObject({ rooms: GI_ROOMS, passes: 2 });
    expect(giBudget('realistic', true)!.rooms).toBeLessThan(giBudget('medium', false)!.rooms);
    const b = giBudget('medium', false);
    expect(giActive('lamps', b, 0)).toBe(false); // a project without lamps looks as before
    expect(giActive('lamps', b, 3)).toBe(true);
    expect(giActive('all', b, 0)).toBe(true);
    expect(giActive('off', b, 3)).toBe(false);
    expect(giActive('all', null, 3)).toBe(false);
  });

  it('give the shader the baked rooms, smallest first', () => {
    const big = room('big', 0, 0, 10, 10), small = room('small', 2, 2, 4, 4);
    const lo = new Float32Array(4 * GI_ROOMS), hi = new Float32Array(4 * GI_ROOMS), grid = new Float32Array(4 * GI_ROOMS);
    const n = roomTable([{ room: big, slot: 0, grid: giGrid(big, 1.5) }, { room: small, slot: 3, grid: giGrid(small, 1.5) }], lo, hi, grid);
    expect(n).toBe(2);
    expect([...lo.slice(0, 3)]).toEqual([2, 2, 0]);
    expect([...grid.slice(0, 4)]).toEqual([3 * GI_SIDE, 0, 1, 1]);
    expect([...grid.slice(4, 8)]).toEqual([0, 0, 7, 7]);
  });

  it('serve the rooms nearest the eye', () => {
    const rooms = [room('far', 50, 0, 55, 5), room('here', 0, 0, 5, 5), room('next', 6, 0, 10, 5)];
    expect(nearRooms(rooms, [2, 2, 1.5], 2).map((r) => r.id)).toEqual(['here', 'next']);
  });
});

describe('the bake’s order', () => {
  const eye: Vec3 = [0, 0, 1.5];

  it('bakes a few probes a frame, a room to its end, the nearest first, each room its passes', () => {
    const q = new GiQueue(2);
    q.set(0, [20, 0, 1.5], 3);
    q.set(1, [2, 0, 1.5], 2);
    expect(q.next(eye, 3)).toEqual([{ slot: 1, cell: 0 }, { slot: 1, cell: 1 }, { slot: 0, cell: 0 }]);
    expect(q.baked(1)).toBe(true); // its first pass is done: shown
    expect(q.baked(0)).toBe(false);
    // The unbaked room before the second pass of the baked one.
    expect(q.next(eye, 2)).toEqual([{ slot: 0, cell: 1 }, { slot: 0, cell: 2 }]);
    expect(q.next(eye, 10).length).toBe(5); // both second passes
    expect(q.pending).toBe(false);
    expect(q.next(eye, 4)).toEqual([]);
  });

  it('bakes again when stale, keeping what it shows', () => {
    const q = new GiQueue(1);
    q.set(0, [1, 0, 1.5], 2);
    q.next(eye, 2);
    expect(q.pending).toBe(false);
    q.stale();
    expect(q.pending).toBe(true);
    expect(q.baked(0)).toBe(true);
    expect(q.counts()).toEqual({ baked: 1, waiting: 1 });
    q.next(eye, 1);
    q.stale(); // in the middle of a pass: that pass, then a whole one
    expect(q.next(eye, 10).length).toBe(1 + 2);
  });

  it('forgets a slot emptied or given another room', () => {
    const q = new GiQueue(1);
    q.set(0, [1, 0, 1.5], 2);
    q.next(eye, 2);
    q.set(0, null);
    expect(q.baked(0)).toBe(false);
    expect(q.pending).toBe(false);
  });
});

describe('the L1 harmonics', () => {
  /** Directions over the sphere (a fine cube's texels) with their solid angles, as the bake's shader samples them. */
  const sphere = (radiance: (d: Vec3) => Vec3, n = 24) => {
    const out: { dir: Vec3; rgb: Vec3; weight: number }[] = [];
    let total = 0;
    for (let f = 0; f < 6; f++) for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) {
      const a = ((i + 0.5) / n) * 2 - 1, b = ((j + 0.5) / n) * 2 - 1;
      const d: Vec3 = f === 0 ? [1, a, b] : f === 1 ? [-1, a, b] : f === 2 ? [a, 1, b] : f === 3 ? [a, -1, b] : f === 4 ? [a, b, 1] : [a, b, -1];
      const l = Math.hypot(...d), w = 1 / (l * l * l);
      const u: Vec3 = [d[0] / l, d[1] / l, d[2] / l];
      out.push({ dir: u, rgb: radiance(u), weight: w });
      total += w;
    }
    for (const s of out) s.weight *= (4 * Math.PI) / total;
    return out;
  };

  it('give an even light’s irradiance, π times its radiance, on every face', () => {
    const c = shProject(sphere(() => [0.2, 0.4, 0.8]));
    for (const n of [[0, 0, 1], [0, 0, -1], [1, 0, 0], [0, -1, 0]] as Vec3[]) {
      const e = shIrradiance(c, n);
      expect(e[0]).toBeCloseTo(Math.PI * 0.2, 3);
      expect(e[2]).toBeCloseTo(Math.PI * 0.8, 3);
    }
  });

  it('light a ceiling from a lit floor, and not the floor from it', () => {
    // A floor lit below (radiance 1 from the lower half), a dark ceiling.
    const c = shProject(sphere((d) => (d[2] < 0 ? [1, 1, 1] : [0, 0, 0])));
    const ceiling = shIrradiance(c, [0, 0, -1])[0], floor = shIrradiance(c, [0, 0, 1])[0], wall = shIrradiance(c, [1, 0, 0])[0];
    expect(ceiling).toBeGreaterThan(2.5); // π for the whole half, L1 rounds it
    expect(ceiling).toBeLessThan(Math.PI * 1.1);
    expect(floor).toBeLessThan(0.3);
    expect(wall).toBeCloseTo(Math.PI / 2, 1);
  });

  it('fold the cosine lobe in as the shader does, and pack into three texels', () => {
    expect(SH_E0).toBeCloseTo(0.886227, 5);
    expect(SH_E1).toBeCloseTo(1.023328, 5);
    const c: [Vec3, Vec3, Vec3, Vec3] = [[1, 2, 3], [4, 5, 6], [7, 8, 9], [10, 11, 12]];
    expect(shPack(c)).toEqual([[1, 2, 3, 4], [5, 6, 7, 8], [9, 10, 11, 12]]);
  });
});

describe('the shader’s additions', () => {
  it('go into three’s chunks once, and every lit material shares the boxes', () => {
    expect(installRoomLight()).toBe(true);
    expect(installRoomLight()).toBe(true);
    const C = THREE.ShaderChunk as unknown as Record<string, string>;
    expect(C.lights_fragment_begin.split('lapinInBox( lapinWorld, lapinPointLo[ i ]').length).toBe(2);
    expect(C.lights_fragment_begin.split('lapinInBox( lapinWorld, lapinSpotLo[ i ]').length).toBe(2);
    expect(C.lights_fragment_begin.split('lapinInBox( lapinWorld, lapinRectLo[ i ]').length).toBe(2);
    expect(C.lights_fragment_begin).toContain('lapinRoomIrradiance');
    expect(C.lights_fragment_begin).not.toContain('getLightProbeGridIrradiance');
    expect(C.lights_fragment_end.startsWith('#if defined( RE_IndirectDiffuse ) && defined( LAPIN_LIGHTS )\n\tiblIrradiance *= lapinSkyKeep;')).toBe(true);
    // The mark that the end chunk's read of lapinSkyKeep waits for, defined where it is declared.
    expect(C.lights_fragment_begin).toContain('#define LAPIN_LIGHTS\nvec3 lapinWorld');
    expect(C.lights_pars_begin).toContain('float lapinInBox(');
    // A material's uniforms are a clone of its kind's: the boxes must stay the same arrays (shared), not copies.
    for (const id of ['standard', 'physical', 'lambert', 'phong']) {
      const u = THREE.UniformsUtils.clone((THREE.ShaderLib as unknown as Record<string, { uniforms: Record<string, THREE.IUniform> }>)[id].uniforms);
      expect(u.lapinSpotLo.value).toBe(ROOM_UNIFORMS.lapinSpotLo);
      expect(u.lapinGI.value).toBe(ROOM_UNIFORMS.lapinGI);
    }
  });
});

describe('the glow', () => {
  it('takes nothing of a sunlit wall nor of a lamp under the threshold', () => {
    expect(glowShare(0.85)).toBe(0);
    expect(glowShare(GLOW_THRESHOLD)).toBe(0);
  });

  it('eases in past the threshold and holds a bare lamp to its ceiling', () => {
    expect(glowShare(GLOW_THRESHOLD + 0.1)).toBeGreaterThan(0);
    expect(glowShare(GLOW_THRESHOLD + 0.1)).toBeLessThan(0.01);
    expect(glowShare(GLOW_THRESHOLD + 4)).toBeGreaterThan(glowShare(GLOW_THRESHOLD + 2));
    expect(glowShare(700) * 700).toBeCloseTo(GLOW_CEILING, 6);
  });

  it('keeps its settings, a bad one falling back', () => {
    expect(readLiveLight(null)).toEqual(LIVE_DEFAULT);
    expect(LIVE_DEFAULT).toEqual({ glow: true, bounce: 'lamps', vegetation: true, shadows: 'auto' });
    expect(readLiveLight({ glow: false, bounce: 'all' })).toEqual({ glow: false, bounce: 'all', vegetation: true, shadows: 'auto' });
    expect(readLiveLight({ shadows: 'sharp' }).shadows).toBe('sharp');
    expect(readLiveLight({ shadows: 'many' }).shadows).toBe('auto');
    expect(readLiveLight({ vegetation: false }).vegetation).toBe(false);
    expect(readLiveLight({ glow: 'yes', bounce: 'sky' })).toEqual(LIVE_DEFAULT);
  });
});

describe('a light fixture’s own glow', () => {
  it('is its lumens out of its biggest face, in the view’s units', () => {
    // A 700 lm downlight 20 cm across: 700 / (π · 0.04) ≈ 5 570 nits.
    expect(fixtureGlow(700, [0.2, 0.2, 0.1]) / LUX_UNIT).toBeCloseTo(700 / (Math.PI * 0.04), 6);
    expect(fixtureGlow(700, [0.01, 0.01, 0.01]) / LUX_UNIT).toBeCloseTo(700 / (Math.PI * 0.01), 6); // at least 1 dm²
    expect(fixtureGlow(0, [1, 1, 1])).toBe(0);
    expect(fixtureGlow(700, [Number.NaN, 0.2, 0.2])).toBeGreaterThan(0);
  });
});

describe('the bounced light after day to night', () => {
  it('lets the old light go when the night moves past a small step, and bakes over it below', () => {
    expect(nightJump(0, 1)).toBe(true);
    expect(nightJump(1, 0)).toBe(true);
    expect(nightJump(0.6, 0.62)).toBe(false);
    expect(nightJump(0.5, 0.5 + NIGHT_JUMP * 1.5)).toBe(true);
    expect(nightJump(0, 0)).toBe(false);
  });

  it('restart forgets every room and shows none until baked again', () => {
    const light = new RoomLight({} as THREE.WebGLRenderer, new THREE.Scene()) as unknown as { slots: (string | null)[]; queue: GiQueue; restart(): void };
    light.slots = ['a', null, 'b'];
    light.queue = new GiQueue(2);
    light.queue.set(0, [0, 0, 1], 4);
    light.queue.set(2, [5, 0, 1], 4);
    ROOM_UNIFORMS.lapinGI[0] = 2;
    light.restart();
    expect(light.slots).toEqual([null, null, null]);
    expect(light.queue.baked(0)).toBe(false);
    expect(light.queue.baked(2)).toBe(false);
    expect(ROOM_UNIFORMS.lapinGI[0]).toBe(0);
  });
});
