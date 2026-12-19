import { describe, expect, it } from 'vitest';
import { edgesShown, guessLook, lookOf, LOOK_RANGES, PLAIN, rotateUv } from './look';
import { reliefArgs, reliefOf, sizeOf, textureOf } from './textures';
import { freeName, matches, PRESETS, presetArgs } from '../modules/core/materialLibrary';
import type { NodeDto } from '../engine/protocol';

const mat = (name: string, props: Record<string, unknown> = {}): NodeDto => ({ id: 'm', type: 'IfcMaterial', name, props } as unknown as NodeDto);

describe('a material’s look (report #76)', () => {
  it('comes from its name as the engine guesses it', () => {
    expect(guessLook('Oak parquet').roughness).toBe(0.45);
    expect(guessLook('Laminate').roughness).toBe(0.45);
    expect(guessLook('Glass blue')).toMatchObject({ transparency: 0.6, transmission: 0.9, ior: 1.52 });
    expect(guessLook('Glass wool').transmission).toBe(0);
    expect(guessLook('Aluminium anodised')).toMatchObject({ metalness: 1, roughness: 0.3 });
    expect(guessLook('Aluminium RAL 7016')).toMatchObject({ metalness: 0.1, roughness: 0.45 });
    expect(guessLook('Sticlă').transmission).toBe(0.9);
    expect(guessLook('Something else')).toEqual(PLAIN);
  });

  it('keeps what the material sets and takes the rest from the name', () => {
    const l = lookOf(mat('Glass blue', { roughness: 0.2, emissive: '' }));
    expect(l.roughness).toBe(0.2);
    expect(l.transparency).toBe(0.6);
    expect(l.emissive).toBeNull();
    expect(lookOf(undefined)).toEqual(PLAIN);
  });

  it('reads a bare metal darker than any bare metal as a painted sheet, which would draw black fully metallic', () => {
    // A roof's Metal sheet in its anthracite: painted; the same name in a metal's grey, or made metallic by the user, keeps its look.
    expect(lookOf(mat('Metal sheet', { color: '#3c4247' }))).toMatchObject({ metalness: 0.1, roughness: 0.45 });
    expect(lookOf(mat('Metal sheet', { color: '#9a9fa6' }))).toMatchObject({ metalness: 1, roughness: 0.35 });
    expect(lookOf(mat('Metal sheet', { color: '#3c4247', metalness: 1 })).metalness).toBe(1);
    expect(lookOf(mat('Chrome', { color: '#202020' })).metalness).toBe(1);
    expect(lookOf(mat('Clay tile', { color: '#3c4247' })).metalness).toBe(0);
  });

  it('turns texture coordinates as the exports do', () => {
    const [u, v] = rotateUv(1, 0, 90);
    expect(u).toBeCloseTo(0);
    expect(v).toBeCloseTo(-1);
    expect(rotateUv(2, 3, 0)).toEqual([2, 3]);
  });

  it('sees parquet and laminate as wood', () => {
    expect(textureOf(mat('Parquet'))).toBe('wood');
    expect(textureOf(mat('Laminate flooring'))).toBe('wood');
    expect(textureOf(mat('Parchet stejar'))).toBe('wood');
  });
});

describe('the material library', () => {
  it('has unique names and values in the engine’s ranges', () => {
    expect(new Set(PRESETS.map((p) => p.name)).size).toBe(PRESETS.length);
    for (const p of PRESETS) {
      expect(p.color).toMatch(/^#[0-9a-f]{6}$/);
      for (const k of ['roughness', 'metalness', 'transparency', 'transmission', 'ior'] as const)
        if (p[k] !== undefined) { expect(p[k]).toBeGreaterThanOrEqual(LOOK_RANGES[k][0]); expect(p[k]).toBeLessThanOrEqual(LOOK_RANGES[k][1]); }
    }
    expect(PRESETS.some((p) => p.name === 'Aluminium RAL 7016 anthracite')).toBe(true);
    expect(PRESETS.filter((p) => p.group === 'Glass').every((p) => (p.transmission ?? 0) > 0)).toBe(true);
  });

  it('adds a preset under a name the project does not have', () => {
    const glass = PRESETS.find((p) => p.name === 'Glass blue tinted')!;
    expect(presetArgs(glass)).toMatchObject({ name: 'Glass blue tinted', transparency: 0.6, transmission: 0.9 });
    expect(freeName('Glass blue tinted', ['glass blue tinted'])).toBe('Glass blue tinted 2');
    expect(freeName('Oak', ['Walnut'])).toBe('Oak');
  });

  it('finds materials by every word searched', () => {
    expect(matches('Aluminium RAL 7016 anthracite', 'ral alu')).toBe(true);
    expect(matches('Sticlă albastră', 'sticla')).toBe(true);
    expect(matches('Brick', 'glass')).toBe(false);
  });
});

describe('a material’s relief (report #76)', () => {
  it('reads its normal and bump strengths, 1 when unset, within the engine’s range', () => {
    expect(lookOf(mat('Oak', { normalStrength: 0.4 }))).toMatchObject({ normalStrength: 0.4, bumpStrength: 1 });
    expect(PLAIN.normalStrength).toBe(1);
    expect(LOOK_RANGES.normalStrength).toEqual([0, 10]);
    expect(LOOK_RANGES.bumpStrength).toEqual([0, 10]);
  });

  it('finds its maps by their own attributes and lays them at the texture’s size', () => {
    const nodes = new Map<string, NodeDto>([
      ['n', { id: 'n', type: 'LapinImage', name: 'n.png', props: { mime: 'image/png', data: 'AAAA' } } as unknown as NodeDto],
    ]);
    const m = mat('Stone', { normalImage: 'n', textureSize: [2, 0.5] });
    const r = reliefOf(m, nodes);
    expect(r.normal).toMatchObject({ id: 'n', width: 2, height: 0.5 });
    expect(r.bump).toBeNull();
    expect(sizeOf(mat('Stone'))).toEqual([1, 1]);
  });

  it('gives a first map the size its picture asks, and keeps a size the material has', () => {
    expect(reliefArgs('normalImage', 'img', 0.5, undefined)).toEqual({ normalImage: 'img', textureSize: [1, 0.5] });
    expect(reliefArgs('bumpImage', 'img', 0.5, [2, 2])).toEqual({ bumpImage: 'img' });
  });
});

describe('a wholly transparent material in the 3D (GitHub issue #238)', () => {
  it('draws no edges; any other, glass included, keeps them', () => {
    expect(edgesShown(mat('Ar', { transparency: 1 }))).toBe(false);
    expect(edgesShown(mat('Ar', { transparency: 0.95 }))).toBe(true);
    expect(edgesShown(mat('Glass'))).toBe(true);
    expect(edgesShown(mat('Brick'))).toBe(true);
    expect(edgesShown(undefined)).toBe(true);
  });
});
