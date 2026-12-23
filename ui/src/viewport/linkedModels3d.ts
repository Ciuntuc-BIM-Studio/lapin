/**
 * Linked projects held apart in the 3D view (docs/plan-federation-chunks.md, S2; decisions 4376, 4379): a link whose source the
 * engine holds as a model of its own (`options.separate`) brings nothing into the project's nodes; its 3D is the source's render
 * merged by colour (`link.meshes`), asked for once per source (its hash) and drawn by every link of that source under its own
 * matrix, the geometries shared. Halftone at 35 % opacity, hidden as the link is. Not picked yet: selecting and snapping by
 * (linkId, GlobalId) come with S2b.
 */

import * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import { floatsOf, bytesOf } from './underlays3d';

/** One batch as the engine sends it: a colour's triangles and edges, base64 (float32, uint32), and its elements' index ranges. */
export interface LinkBatch {
  color: string; vertices: number; triangles: number;
  positions: string; normals: string; indices: string; edges: string;
  elements: [string, number, number][];
}

/** A separate link's 3D as `link.meshes` answers. */
export interface LinkMeshes { id: string; hash: string | null; visible: boolean; halftone: boolean; matrix: number[]; seed?: string; missing?: boolean; batches: LinkBatch[] }

/** A link held apart, as the view places it. */
export interface SeparateLink { id: string; hash: string; visible: boolean; halftone: boolean; key: string; matrix: number[] }

/** The project's links held apart (a link's options carry `separate` and the source's `hash`). */
export function separateLinks(nodes: ReadonlyMap<string, NodeDto>): SeparateLink[] {
  const out: SeparateLink[] = [];
  for (const n of nodes.values()) {
    if (n.type !== 'LapinLink') continue;
    const o = n.props.options as Record<string, unknown> | undefined;
    if (!o || o.separate !== true || typeof o.hash !== 'string') continue;
    const visible = n.props.visible !== false, halftone = n.props.halftone === true;
    out.push({ id: n.id, hash: o.hash, visible, halftone, key: JSON.stringify([n.id, o.hash, o.x, o.y, o.rotation, o.mirror, o.z, visible, halftone]), matrix: placement(o) });
  }
  return out;
}

const num = (v: unknown): number => (typeof v === 'number' && Number.isFinite(v) ? v : 0);

/**
 * A link's matrix from its options, as the engine places it (LinkedModels.Placement): mirrored about its origin (x to −x), turned,
 * moved, raised by its z; twelve numbers, the images of X, Y, Z and the origin.
 */
export function placement(o: Record<string, unknown>): number[] {
  const a = (num(o.rotation) * Math.PI) / 180, c = Math.cos(a), s = Math.sin(a), mx = o.mirror === true ? -1 : 1;
  return [mx * c, mx * s, 0, -s, c, 0, 0, 0, 1, num(o.x), num(o.y), num(o.z)];
}

/** What the view shows of the links, as one string: asked again only when it changes. */
export const linksKey = (links: readonly SeparateLink[]): string => links.map((l) => l.key).join('|');

/** A matrix of twelve numbers (the images of X, Y, Z and the origin) as three.js's. */
export function matrixOf(m: readonly number[]): THREE.Matrix4 {
  const o = new THREE.Matrix4();
  o.set(m[0], m[3], m[6], m[9], m[1], m[4], m[7], m[10], m[2], m[5], m[8], m[11], 0, 0, 0, 1);
  return o;
}

function uintsOf(b64: string): Uint32Array {
  const b = bytesOf(b64);
  const o = new Uint32Array(Math.floor(b.length / 4));
  const v = new DataView(b.buffer, b.byteOffset, b.byteLength);
  for (let i = 0; i < o.length; i++) o[i] = v.getUint32(i * 4, true);
  return o;
}

const NO_RAYCAST = () => undefined;

/** A source's geometries, built once and shared by each link of it. */
interface SourceGeometry { faces: { geometry: THREE.BufferGeometry; color: string }[]; edges: THREE.BufferGeometry | null }

/**
 * The layer of links held apart in a scene: `sync` places each link (asking the engine for a source's batches the first time),
 * `dispose` frees it. One group (`linked-models`) holds a group a link, its matrix the link's.
 */
export class LinkedModelsLayer {
  readonly group = new THREE.Group();
  private sources = new Map<string, SourceGeometry>();
  private pending = new Map<string, Promise<SourceGeometry | null>>();
  private materials = new Map<string, THREE.Material>();
  private edgeMaterial = new THREE.LineBasicMaterial({ color: 0x404040, transparent: true, opacity: 0.5 });

  constructor(private fetch: (linkId: string) => Promise<LinkMeshes | null>, private changed: () => void) {
    this.group.name = 'linked-models';
  }

  private material(color: string, halftone: boolean): THREE.Material {
    const k = `${color}/${halftone}`;
    let m = this.materials.get(k);
    if (!m) {
      m = new THREE.MeshLambertMaterial({ color: new THREE.Color(color), transparent: halftone, opacity: halftone ? 0.35 : 1, depthWrite: !halftone, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 });
      this.materials.set(k, m);
    }
    return m;
  }

  private build(batches: readonly LinkBatch[]): SourceGeometry {
    const faces: SourceGeometry['faces'] = [];
    const edges: number[][] = [];
    for (const b of batches) {
      if (b.triangles > 0) {
        const g = new THREE.BufferGeometry();
        g.setAttribute('position', new THREE.BufferAttribute(floatsOf(b.positions), 3));
        g.setAttribute('normal', new THREE.BufferAttribute(floatsOf(b.normals), 3));
        g.setIndex(new THREE.BufferAttribute(uintsOf(b.indices), 1));
        g.computeBoundingSphere();
        faces.push({ geometry: g, color: b.color });
      }
      if (b.edges) edges.push(Array.from(floatsOf(b.edges)));
    }
    const all = edges.flat();
    let e: THREE.BufferGeometry | null = null;
    if (all.length) { e = new THREE.BufferGeometry(); e.setAttribute('position', new THREE.BufferAttribute(new Float32Array(all), 3)); }
    return { faces, edges: e };
  }

  /** The source of a link, asked for once per hash. */
  private source(link: SeparateLink): Promise<SourceGeometry | null> {
    const have = this.sources.get(link.hash);
    if (have) return Promise.resolve(have);
    let p = this.pending.get(link.hash);
    if (!p) {
      p = this.fetch(link.id).then((m) => {
        if (!m || m.missing) return null;
        const s = this.build(m.batches);
        this.sources.set(link.hash, s);
        return s;
      }).catch(() => null).finally(() => this.pending.delete(link.hash));
      this.pending.set(link.hash, p);
    }
    return p;
  }

  /** Each link placed as it is now; a source no link places any more freed. */
  async sync(links: readonly SeparateLink[]): Promise<void> {
    const sources = await Promise.all(links.map((l) => this.source(l)));
    for (const c of [...this.group.children]) this.group.remove(c);
    for (let i = 0; i < links.length; i++) {
      const l = links[i], src = sources[i], m = l.matrix;
      if (!src) continue;
      const at = new THREE.Group();
      at.name = `link:${l.id}`;
      at.userData.linkId = l.id;
      at.matrixAutoUpdate = false;
      at.matrix.copy(matrixOf(m));
      at.visible = l.visible;
      for (const f of src.faces) {
        const mesh = new THREE.Mesh(f.geometry, this.material(f.color, l.halftone));
        mesh.raycast = NO_RAYCAST;
        at.add(mesh);
      }
      if (src.edges && !l.halftone) { const e = new THREE.LineSegments(src.edges, this.edgeMaterial); e.raycast = NO_RAYCAST; at.add(e); }
      this.group.add(at);
    }
    const used = new Set(links.map((l) => l.hash));
    for (const [h, s] of this.sources) if (!used.has(h)) { for (const f of s.faces) f.geometry.dispose(); s.edges?.dispose(); this.sources.delete(h); }
    this.changed();
  }

  dispose(): void {
    for (const s of this.sources.values()) { for (const f of s.faces) f.geometry.dispose(); s.edges?.dispose(); }
    this.sources.clear();
    for (const m of this.materials.values()) m.dispose();
    this.edgeMaterial.dispose();
  }
}
