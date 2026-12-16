import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { cacheArray, cacheUniformArrays, flatInto } from './uniformArrays';

const VEC4 = 0x8b52, VEC3 = 0x8b51, MAT4 = 0x8b5c;

/** A program's array uniform as three makes it, counting what it sends. */
function uniform(type: number, size: number) {
  const sent: number[][] = [];
  const u = {
    type, size,
    setValue(_gl: unknown, v: unknown) {
      const out = new Float32Array(size * (type === VEC3 ? 3 : 4));
      flatInto(v, out, type === VEC3 ? 3 : 4);
      sent.push([...out]);
    },
  };
  return { u, sent };
}

const gl = {} as WebGL2RenderingContext;

describe('uniform arrays sent only when changed (orbiting, step 4)', () => {
  it('sends an array of vectors once while its values stay, again when one changes', () => {
    const { u, sent } = uniform(VEC4, 3);
    expect(cacheArray(u)).toBe(true);
    const v = [new THREE.Vector4(1, 2, 3, 4), new THREE.Vector4(), new THREE.Vector4(0, 0, 0, 1)];
    u.setValue(gl, v);
    u.setValue(gl, v);
    u.setValue(gl, v.map((x) => x.clone()));
    expect(sent.length).toBe(1);
    v[2].w = 0;
    u.setValue(gl, v);
    expect(sent.length).toBe(2);
    expect(sent[1].slice(8)).toEqual([0, 0, 0, 0]);
    u.setValue(gl, v);
    expect(sent.length).toBe(2);
  });

  it('compares only what the program reads of a longer shared array (a shader sized by the lights drawn)', () => {
    const { u, sent } = uniform(VEC4, 2);
    cacheArray(u);
    const boxes = new Float32Array(4 * 16);
    u.setValue(gl, boxes);
    boxes[20] = 5; // past the program's two vec4
    u.setValue(gl, boxes);
    expect(sent.length).toBe(1);
    boxes[3] = 1;
    u.setValue(gl, boxes);
    expect(sent.length).toBe(2);
  });

  it('each program keeps its own copy: one program sent the values does not spare another', () => {
    const a = uniform(VEC3, 1), b = uniform(VEC3, 1);
    cacheArray(a.u); cacheArray(b.u);
    const v = [new THREE.Vector3(1, 2, 3)];
    a.u.setValue(gl, v); b.u.setValue(gl, v); a.u.setValue(gl, v); b.u.setValue(gl, v);
    expect([a.sent.length, b.sent.length]).toEqual([1, 1]);
  });

  it('leaves other types, and values it cannot read, to three as before', () => {
    const m = { type: MAT4, size: 2, setValue: () => undefined };
    expect(cacheArray(m)).toBe(false);
    const { u, sent } = uniform(VEC4, 2);
    cacheArray(u);
    u.setValue(gl, [new THREE.Vector4()]); // too short to read: sent as three would (and not remembered)
    u.setValue(gl, [new THREE.Vector4()]);
    expect(sent.length).toBe(2);
    expect(cacheArray(u)).toBe(false); // wrapped once
  });

  it('wraps the named arrays of the renderer\'s programs once each, a program still linking later', () => {
    const probeA = uniform(VEC4, 10).u, other = uniform(VEC4, 2).u, probeB = uniform(VEC4, 10).u;
    let ready = false;
    const programs = [
      { getUniforms: () => ({ map: { probeA, someOther: other } }) },
      { isReady: () => ready, getUniforms: () => ({ map: { probeB } }) },
    ];
    const renderer = { info: { programs } } as unknown as THREE.WebGLRenderer;
    expect(cacheUniformArrays(renderer)).toBe(1);
    expect((other as { lapinCached?: boolean }).lapinCached).toBeUndefined();
    ready = true;
    expect(cacheUniformArrays(renderer)).toBe(1);
    expect(cacheUniformArrays(renderer)).toBe(0);
  });
});
