/** A copy's parts (copies3d.ts): its mesh's, with the edges the seams trimmed where a neighbour trims them (decision 2431). */

import { describe, expect, it } from 'vitest';
import type { RenderItem, RenderPart, SharedMesh } from '../engine/protocol';
import { copyOf, copyShown } from './copies3d';

const part = (key: string, hiddenBy?: RenderPart['hiddenBy']): RenderPart => ({
  name: key, color: '#cccccc', positions: new Float32Array(9), normals: new Float32Array(9), indices: new Int32Array([0, 1, 2]),
  edges: new Float32Array([0, 0, 0, 1, 0, 0, 1, 0, 0, 1, 1, 0]), key, hiddenBy,
} as RenderPart);

const mesh: SharedMesh = { id: 'joinery:1', parts: [part('frame'), part('reveal:outside', ['noFinishes', 'core', 'coreLoadBearing']), part('glass')], box: new Float32Array(6) };
const meshes = new Map([[mesh.id, mesh]]);
const item = (edges?: (Float32Array | null)[]): RenderItem => ({
  nodeId: 'w1', type: 'IfcWindow', storeyId: null, editable: true, color: '#ccc', positions: new Float32Array(0), normals: new Float32Array(0),
  indices: new Int32Array(0), edges: new Float32Array(0), plan: [], snaps: [], diagnostics: [], parts: [],
  instance: { mesh: mesh.id, matrix: new Float32Array([1, 0, 0, 0, 1, 0, 0, 0, 1, 5, 0, 0]), element: true, edges },
} as unknown as RenderItem);

describe('a copy\'s parts', () => {
  it('are its mesh\'s, shared, when no neighbour trims it', () => {
    const c = copyOf(copyShown(item(), meshes, 'all')!)!;
    expect(c.parts).toBe(mesh.parts);
    expect(c.ownEdges.size).toBe(0);
  });

  it('carry the trimmed edges of the parts a neighbour trims, as its own; the others are the mesh\'s', () => {
    const trimmed = new Float32Array([0, 0, 0, 1, 0, 0]);
    const c = copyOf(copyShown(item([null, trimmed, null]), meshes, 'all')!)!;
    expect(c.parts.map((p) => p.key)).toEqual(['frame', 'reveal:outside', 'glass']);
    expect(c.parts[1].edges).toBe(trimmed);
    expect(c.parts[1].positions).toBe(mesh.parts[1].positions);
    expect(c.parts[0]).toBe(mesh.parts[0]);
    expect([...c.ownEdges]).toEqual([trimmed]);
  });

  it('keep each part\'s own trimmed edges when a layers mode leaves some parts out', () => {
    const trimmed = new Float32Array([0, 0, 0, 2, 0, 0]);
    const c = copyOf(copyShown(item([null, new Float32Array(6), trimmed]), meshes, 'core')!)!;
    expect(c.parts.map((p) => p.key)).toEqual(['frame', 'glass']);
    expect(c.parts[1].edges).toBe(trimmed);
  });
});
